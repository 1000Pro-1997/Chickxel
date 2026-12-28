using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Chickxel.Core.Edit;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>
/// 쓴 인덱스 PNG 요약: 비트 깊이(1·2·4·8), PLTE 칸 수(투명 칸 포함), 투명 칸을 넣었는지, 팔레트에 맞추느라 바뀐 픽셀 수
/// (반투명이었거나 팔레트에 없던 색 — 레이어 효과·불투명도가 만든 색).
/// </summary>
public readonly record struct IndexedPngInfo(int BitDepth, int Entries, bool Transparent, long Snapped);

// 인덱스 PNG(색 형식 3): 쓰기와 팔레트 읽기.
public static partial class PngIO
{
    /// <summary>
    /// 인덱스 PNG(색 형식 3)로 쓴다. PLTE는 <paramref name="palette"/>의 칸 차례 그대로이고, 그림에 투명 픽셀이 있으면 그 뒤에 투명 칸 하나를 더하고
    /// tRNS를 쓴다(팔레트 칸 번호가 투명 때문에 밀리지 않는다). 비트 깊이는 칸 수에 맞는 가장 작은 값(2칸 이하 1, 4칸 이하 2, 16칸 이하 4, 그 밖 8).
    /// 픽셀은 <see cref="IndexedPalette"/>의 규칙으로 칸을 고른다: 알파가 문턱 아래면 투명, 아니면 그 색(팔레트에 없으면 가장 가까운 색)의 칸.
    /// 팔레트가 256색이면서 투명 픽셀이 있으면 칸이 모자라 <see cref="InvalidOperationException"/>(<see cref="TrySaveIndexed"/>는 false).
    /// </summary>
    public static IndexedPngInfo SaveIndexed(PixelImage image, IReadOnlyList<Color32> palette, Stream stream)
    {
        var p = new IndexedPalette(palette);
        if (!TrySaveIndexed(image, p, stream, null, out var info)) throw new InvalidOperationException(DomainStrings.FormatIndexed_PngNoRoom(colors: p.Count));
        return info;
    }

    /// <inheritdoc cref="SaveIndexed(PixelImage, IReadOnlyList{Color32}, Stream)"/>
    /// <remarks>같은 폴더의 임시 파일에 먼저 쓴 뒤 바꿔치기한다(<see cref="Save(PixelImage, string)"/>와 같음).</remarks>
    public static IndexedPngInfo SaveIndexed(PixelImage image, IReadOnlyList<Color32> palette, string path)
    {
        var full = Path.GetFullPath(path);
        var temp = full + ".chickxel-tmp";
        try
        {
            IndexedPngInfo info;
            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                info = SaveIndexed(image, palette, fs);
            FileReplace.Commit(temp, full);
            return info;
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    /// <summary>
    /// <see cref="SaveIndexed(PixelImage, IReadOnlyList{Color32}, Stream)"/>와 같되, 칸이 모자라면(256색 + 투명 픽셀) 아무것도 쓰지 않고 false.
    /// </summary>
    /// <param name="stage">진행(단위: 픽셀, 모두 <c>Width × Height</c>).</param>
    internal static bool TrySaveIndexed(PixelImage image, IndexedPalette palette, Stream stream, WorkStage? stage, out IndexedPngInfo info)
    {
        int w = image.Width, h = image.Height, count = palette.Count;
        var px = image.Pixels;
        var indices = new byte[px.Length];
        bool transparent = false;
        long snapped = 0;
        // 같은 색이 이어지는 일이 많아 바로 앞 결과를 다시 쓴다.
        uint last = 0;
        int lastIndex = -1;
        bool lastExact = true;
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            if (c.Argb != last)
            {
                last = c.Argb;
                lastIndex = palette.SnapIndex(c);
                lastExact = c.A == 0 || (c.A == 255 && palette.Contains(c));
            }
            if (!lastExact) snapped++;
            if (lastIndex < 0)
            {
                if (count >= IndexedPalette.MaxColors)
                {
                    info = default;
                    return false;
                }
                transparent = true;
                indices[i] = (byte)count;
            }
            else indices[i] = (byte)lastIndex;
        }

        int entries = count + (transparent ? 1 : 0);
        int depth = entries <= 2 ? 1 : entries <= 4 ? 2 : entries <= 16 ? 4 : 8;
        stream.Write(Signature);
        Span<byte> ihdr = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, w);
        BinaryPrimitives.WriteInt32BigEndian(ihdr[4..], h);
        ihdr[8] = (byte)depth;
        ihdr[9] = 3; // 팔레트
        ihdr[10] = 0;
        ihdr[11] = 0;
        ihdr[12] = 0;
        WriteChunk(stream, "IHDR", ihdr);

        var plte = new byte[entries * 3];
        for (int i = 0; i < count; i++)
        {
            var c = palette.Colors[i];
            plte[i * 3] = c.R;
            plte[i * 3 + 1] = c.G;
            plte[i * 3 + 2] = c.B;
        }
        WriteChunk(stream, "PLTE", plte);
        if (transparent)
        {
            var trns = new byte[entries];
            trns.AsSpan(0, count).Fill(255);
            WriteChunk(stream, "tRNS", trns);
        }

        // 줄마다 필터 없음(0) + 왼쪽 픽셀이 높은 비트부터 채운 칸 번호. 팔레트 그림은 필터를 쓰지 않는 것이 잘 줄어든다(PNG 규격 권고).
        int rowBytes = (w * depth + 7) / 8;
        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            var row = new byte[1 + rowBytes];
            for (int y = 0; y < h; y++)
            {
                int start = y * w;
                if (depth == 8) indices.AsSpan(start, w).CopyTo(row.AsSpan(1));
                else
                {
                    row.AsSpan(1).Clear();
                    for (int x = 0; x < w; x++)
                    {
                        int bit = x * depth;
                        row[1 + (bit >> 3)] |= (byte)(indices[start + x] << (8 - depth - (bit & 7)));
                    }
                }
                z.Write(row);
                stage?.Step(w);
            }
        }
        WriteChunk(stream, "IDAT", compressed.GetBuffer().AsSpan(0, (int)compressed.Length));
        WriteChunk(stream, "IEND", ReadOnlySpan<byte>.Empty);
        info = new IndexedPngInfo(depth, entries, transparent, snapped);
        return true;
    }

    /// <summary>
    /// PNG가 팔레트 PNG(색 형식 3)이면 그 팔레트를 칸 차례대로 읽는다(tRNS가 있으면 그 알파, 없는 칸은 불투명). 팔레트 PNG가 아니면 null.
    /// 그림 데이터는 풀지 않는다. 형식이 잘못되면(서명·덩어리 길이·PLTE 크기) <see cref="InvalidDataException"/>.
    /// </summary>
    public static Color32[]? ReadPalette(Stream stream)
    {
        Span<byte> sig = stackalloc byte[8];
        ReadExactly(stream, sig);
        if (!sig.SequenceEqual(Signature)) throw new InvalidDataException(CoreStrings.Png_InvalidFile);
        byte[]? plte = null, trns = null;
        bool sawHeader = false;
        Span<byte> head = stackalloc byte[8];
        while (TryReadExactly(stream, head))
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(head);
            if (length < 0) throw new InvalidDataException(CoreStrings.Png_InvalidChunkLength);
            string type = Encoding.ASCII.GetString(head[4..8]);
            // 팔레트와 투명 표는 그림 데이터보다 앞에 온다.
            if (type is "IDAT" or "IEND") break;
            // 선언된 길이를 믿고 할당하지 않는다: 헤더는 13바이트, 팔레트는 256칸(768바이트), 투명 표는 256바이트까지다.
            int max = type switch { "IHDR" => 13, "PLTE" => IndexedPalette.MaxColors * 3, "tRNS" => IndexedPalette.MaxColors, _ => -1 };
            if (max < 0)
            {
                Skip(stream, length + 4L);
                continue;
            }
            if (length > max || (type == "IHDR" && length < 13) || (type == "PLTE" && (length == 0 || length % 3 != 0)))
                throw new InvalidDataException(type == "IHDR" ? CoreStrings.Png_InvalidHeader : CoreStrings.Png_InvalidChunkLength);
            var data = new byte[length];
            ReadExactly(stream, data);
            Skip(stream, 4); // CRC
            switch (type)
            {
                case "IHDR":
                    if (data[9] != 3) return null;
                    sawHeader = true;
                    break;
                case "PLTE":
                    plte = data;
                    break;
                default:
                    trns = data;
                    break;
            }
        }
        if (!sawHeader) throw new InvalidDataException(CoreStrings.Png_HeaderMissing);
        if (plte is null) throw new InvalidDataException(CoreStrings.Png_PaletteMissing);
        var colors = new Color32[plte.Length / 3];
        for (int i = 0; i < colors.Length; i++)
            colors[i] = new Color32(plte[i * 3], plte[i * 3 + 1], plte[i * 3 + 2], trns is not null && i < trns.Length ? trns[i] : (byte)255);
        return colors;
    }

    /// <inheritdoc cref="ReadPalette(Stream)"/>
    public static Color32[]? ReadPalette(string path)
    {
        using var fs = File.OpenRead(path);
        return ReadPalette(fs);
    }
}
