using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// 장을 하나씩 만들어 쓰는 GIF(타임랩스처럼 장이 수천 개일 때): 모든 장을 메모리에 두지 않고 두 번 훑는다(색 모으기 → 쓰기).
public static partial class GifWriter
{
    /// <summary>
    /// 장을 하나씩 받아 <paramref name="path"/>에 GIF로 쓴다(<see cref="WriteSequence"/>). 임시 파일에 쓴 뒤 바꿔치기한다(<see cref="Save"/>와 같음).
    /// </summary>
    public static GifInfo SaveSequence(int count, Func<int, PixelImage> image, Func<int, int> durationMs, string path, GifOptions options,
        Action? step = null, CancellationToken cancel = default)
    {
        var full = Path.GetFullPath(path);
        var temp = full + ".chickxel-tmp";
        try
        {
            GifInfo info;
            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                info = WriteSequence(count, image, durationMs, fs, options, step, cancel);
            FileReplace.Commit(temp, full);
            return info;
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    /// <summary>
    /// 같은 크기의 장 <paramref name="count"/>개를 <paramref name="image"/>로 하나씩 받아 GIF로 쓴다. 장마다 두 번 부른다(색 모으기, 쓰기 — 색 모으기는
    /// 전역 팔레트로 안 되는 것이 정해지면 그만둠). 팔레트·투명·지연·반복 규칙은 <see cref="Write(IReadOnlyList{GifFrame}, Stream, GifOptions)"/>와 같다.
    /// 투명이 없으면(배경색이 있거나 모든 장이 불투명) 둘째 장부터는 앞 장과 달라진 네모만 쓴다(앞 그림을 그대로 둠) — 조금씩 바뀌는 그림의 파일이 훨씬 작다.
    /// </summary>
    /// <param name="step">장을 한 번 훑을 때마다 부른다(모두 <c>2 × count</c>번 이하).</param>
    public static GifInfo WriteSequence(int count, Func<int, PixelImage> image, Func<int, int> durationMs, Stream stream, GifOptions options,
        Action? step = null, CancellationToken cancel = default)
    {
        if (count < 1) throw new ArgumentException(DomainStrings.Gif_NoFrames, nameof(count));
        int scale = Math.Clamp(options.Scale, 1, GifOptions.MaxScale);

        // 1) 색 모으기: 전역 팔레트(무손실)로 되는지, 투명이 있는지
        var first = image(0);
        int w = first.Width, h = first.Height;
        int sw = w * scale, sh = h * scale;
        if (sw > ushort.MaxValue || sh > ushort.MaxValue) throw new ArgumentException(DomainStrings.FormatGif_SizeTooLarge(max: ushort.MaxValue, width: sw, height: sh), nameof(options));
        var all = new HashSet<uint>();
        bool transparent = false, overflow = false;
        for (int i = 0; i < count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            var px = Flatten(SameSize(i == 0 ? first : image(i), w, h), options.Background);
            foreach (var c in px)
            {
                if (c == 0) transparent = true;
                else if (!overflow && all.Add(c) && all.Count > 256) overflow = true;
            }
            step?.Invoke();
            // 배경색이 있으면 투명은 없다 — 색이 넘친 것만 알면 된다
            if (overflow && (transparent || options.Background is not null)) break;
        }
        int limit = transparent ? 255 : 256;
        bool exact = !overflow && all.Count <= limit;
        uint[]? global = exact ? BuildExactPalette(all, transparent) : null;

        var delays = DelaysCs(Enumerable.Range(0, count).Select(i => options.Timing.DurationMs(durationMs(i))));
        var bw = new BinaryWriter(stream);
        bw.Write("GIF89a"u8);
        WriteU16(bw, sw);
        WriteU16(bw, sh);
        if (global is not null)
        {
            bw.Write((byte)(0x80 | 0x70 | (TableBits(global.Length) - 1)));
            bw.Write((byte)0);
            bw.Write((byte)0);
            WriteTable(bw, global);
        }
        else
        {
            bw.Write((byte)0x70);
            bw.Write((byte)0);
            bw.Write((byte)0);
        }
        if (options.PlayCount != 1)
        {
            bw.Write((byte)0x21);
            bw.Write((byte)0xFF);
            bw.Write((byte)11);
            bw.Write("NETSCAPE2.0"u8);
            bw.Write((byte)3);
            bw.Write((byte)1);
            WriteU16(bw, options.PlayCount <= 0 ? 0 : Math.Min(options.PlayCount - 1, ushort.MaxValue));
            bw.Write((byte)0);
        }

        // 2) 쓰기
        int maxColors = global?.Length ?? 0;
        uint[]? previous = null;
        for (int i = 0; i < count; i++)
        {
            cancel.ThrowIfCancellationRequested();
            var px = Flatten(SameSize(image(i), w, h), options.Background);
            // 달라진 네모(투명이 있으면 장마다 지우고 통째로 그린다)
            var (x0, y0, rw, rh) = transparent || previous is null ? (0, 0, w, h) : ChangedRect(previous, px, w, h);
            var part = rw == w && rh == h ? px : Crop(px, w, x0, y0, rw, rh);
            uint[] table;
            if (global is not null) table = global;
            else
            {
                var colors = new Dictionary<uint, int>();
                foreach (var c in part)
                    if (c != 0) colors[c] = colors.GetValueOrDefault(c) + 1;
                table = colors.Count <= limit ? BuildExactPalette(colors.Keys, transparent) : MedianCut(colors, limit, transparent);
                maxColors = Math.Max(maxColors, table.Length - (transparent ? 1 : 0));
            }
            var indices = new byte[part.Length];
            MapIndices(part, table, transparent, indices);

            bw.Write((byte)0x21);
            bw.Write((byte)0xF9);
            bw.Write((byte)4);
            bw.Write((byte)((transparent ? 2 : 1) << 2 | (transparent ? 1 : 0)));
            WriteU16(bw, delays[i]);
            bw.Write((byte)0);
            bw.Write((byte)0);

            bw.Write((byte)0x2C);
            WriteU16(bw, x0 * scale);
            WriteU16(bw, y0 * scale);
            WriteU16(bw, rw * scale);
            WriteU16(bw, rh * scale);
            int bits = TableBits(table.Length);
            if (global is null)
            {
                bw.Write((byte)(0x80 | (bits - 1)));
                WriteTable(bw, table);
            }
            else bw.Write((byte)0);
            int minCodeSize = Math.Max(2, bits);
            bw.Write((byte)minCodeSize);
            bw.Flush();
            LzwEncode(Scaled(indices, rw, rh, scale), minCodeSize, stream);
            previous = px;
            step?.Invoke();
        }
        bw.Write((byte)0x3B);
        bw.Flush();
        if (global is not null) maxColors = all.Count;
        return new GifInfo(sw, sh, count, delays.Sum() * 10, maxColors, exact, transparent);
    }

    private static PixelImage SameSize(PixelImage image, int w, int h)
        => image.Width == w && image.Height == h ? image : throw new ArgumentException(DomainStrings.Gif_FrameSizeMismatch, nameof(image));

    /// <summary>두 장에서 달라진 픽셀을 모두 담는 가장 작은 네모. 같으면 왼쪽 위 한 칸.</summary>
    private static (int X, int Y, int Width, int Height) ChangedRect(uint[] before, uint[] after, int w, int h)
    {
        int top = 0, bottom = h - 1;
        while (top < h && before.AsSpan(top * w, w).SequenceEqual(after.AsSpan(top * w, w))) top++;
        if (top == h) return (0, 0, 1, 1);
        while (before.AsSpan(bottom * w, w).SequenceEqual(after.AsSpan(bottom * w, w))) bottom--;
        int left = w - 1, right = 0;
        for (int y = top; y <= bottom; y++)
        {
            int row = y * w;
            for (int x = 0; x < left; x++)
                if (before[row + x] != after[row + x]) left = x;
            for (int x = w - 1; x > right; x--)
                if (before[row + x] != after[row + x]) right = x;
        }
        return (left, top, right - left + 1, bottom - top + 1);
    }

    private static uint[] Crop(uint[] px, int w, int x0, int y0, int rw, int rh)
    {
        var part = new uint[rw * rh];
        for (int y = 0; y < rh; y++) px.AsSpan((y0 + y) * w + x0, rw).CopyTo(part.AsSpan(y * rw, rw));
        return part;
    }
}
