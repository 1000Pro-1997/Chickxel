using System.Collections.Concurrent;
using System.Drawing;
using System.Security.Cryptography;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Edit;

/// <summary>
/// 사용자 브러시 모양(커스텀 도장): 투명하지 않은 칸만 꼭 맞게 자른 그림(한 변 최대 <see cref="MaxSide"/>px). 브러시는 이 그림을 도장 크기에 맞게
/// 키우거나 줄여(계단 그대로) 찍고, 칸마다 덮는 정도는 그림의 불투명도(투명도 쓰기) 또는 칸이 있는지만(투명도 안 씀)이다 — 색은 브러시 색.
/// 같은 PNG면 같은 모양(<see cref="Equals(BrushTip?)"/>).
/// </summary>
public sealed class BrushTip : IEquatable<BrushTip>
{
    public const int MaxSide = 64;
    /// <summary>PNG 바이트 상한(엄격 읽기).</summary>
    public const int MaxPngBytes = 64 * 1024;

    private readonly ConcurrentDictionary<(int Size, bool Alpha), (Point Offset, float Coverage)[]> _masks = new();

    private BrushTip(PixelImage image, byte[] png)
    {
        Image = image;
        Png = png;
        Hash = Convert.ToHexStringLower(SHA256.HashData(png));
    }

    /// <summary>모양 그림(꼭 맞게 자른 것).</summary>
    public PixelImage Image { get; }
    /// <summary>그림의 PNG(파일·에셋에 넣는 값).</summary>
    public byte[] Png { get; }
    /// <summary>PNG의 SHA-256(같은 모양인지 견줄 때).</summary>
    public string Hash { get; }

    /// <summary>
    /// 그림에서 모양을 만든다: 투명하지 않은 칸만 꼭 맞게 자르고, 한 변이 <see cref="MaxSide"/>보다 크면 비율을 지켜 줄인다(가장 가까운 칸). 다 투명하면 null.
    /// </summary>
    public static BrushTip? FromImage(PixelImage source)
    {
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (int y = 0; y < source.Height; y++)
            for (int x = 0; x < source.Width; x++)
                if (source.Pixels[y * source.Width + x].A != 0)
                {
                    minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                    minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                }
        if (maxX < 0) return null;
        int w = maxX - minX + 1, h = maxY - minY + 1;
        double scale = Math.Min(1, MaxSide / (double)Math.Max(w, h));
        int tw = Math.Max(1, (int)Math.Round(w * scale)), th = Math.Max(1, (int)Math.Round(h * scale));
        var image = new PixelImage(tw, th);
        for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
                image.Pixels[y * tw + x] = source.Pixels[(minY + Math.Min(h - 1, (int)((y + 0.5) * h / th))) * source.Width + minX + Math.Min(w - 1, (int)((x + 0.5) * w / tw))];
        using var stream = new MemoryStream();
        PngIO.Save(image, stream);
        return new BrushTip(image, stream.ToArray());
    }

    /// <summary>
    /// PNG에서 모양을 읽는다. 그림이 아니거나, 한 변이 <see cref="MaxSide"/>보다 크거나, 다 투명하면 null.
    /// 꼭 맞게 잘리지 않은 그림은 잘라서 다시 쓴다(같은 모양이면 같은 PNG가 되게).
    /// </summary>
    public static BrushTip? FromPng(ReadOnlySpan<byte> png)
    {
        if (png.Length == 0 || png.Length > MaxPngBytes) return null;
        PixelImage image;
        try
        {
            using var stream = new MemoryStream(png.ToArray(), writable: false);
            image = PngIO.Load(stream);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or ArgumentException or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
        if (image.Width > MaxSide || image.Height > MaxSide) return null;
        return FromImage(image);
    }

    /// <summary>
    /// 한 변 <paramref name="size"/>px 도장의 칸(도장 가운데 기준 오프셋)과 덮는 정도: 모양을 긴 변이 <paramref name="size"/>가 되게 키우거나 줄인다(가장 가까운 칸).
    /// <paramref name="alpha"/>면 덮는 정도 = 그림 불투명도, 아니면 칸이 있으면 1. 크기마다 한 번 계산해 둔다.
    /// </summary>
    public IReadOnlyList<(Point Offset, float Coverage)> Mask(int size, bool alpha) => _masks.GetOrAdd((Math.Max(1, size), alpha), key =>
    {
        int w = Image.Width, h = Image.Height;
        double scale = key.Size / (double)Math.Max(w, h);
        int tw = Math.Max(1, (int)Math.Round(w * scale)), th = Math.Max(1, (int)Math.Round(h * scale));
        int ox = (tw - 1) / 2, oy = (th - 1) / 2;
        var cells = new List<(Point, float)>();
        for (int y = 0; y < th; y++)
            for (int x = 0; x < tw; x++)
            {
                var c = Image.Pixels[Math.Min(h - 1, (int)((y + 0.5) * h / th)) * w + Math.Min(w - 1, (int)((x + 0.5) * w / tw))];
                if (c.A == 0) continue;
                cells.Add((new Point(x - ox, y - oy), key.Alpha ? c.A / 255f : 1f));
            }
        return [.. cells];
    });

    private readonly ConcurrentDictionary<(int Size, bool Alpha), BrushFootprint> _footprints = new();

    /// <summary>한 변 <paramref name="size"/>px 도장으로 쓰는 도장 모양(연필 쪽 도구 — <see cref="Mask"/>와 같은 칸). 크기마다 한 번 만든다.</summary>
    public BrushFootprint Footprint(int size, bool alpha)
        => _footprints.GetOrAdd((Math.Clamp(size, 1, BrushFootprint.MaxSize), alpha), key => new BrushFootprint(Mask(key.Size, key.Alpha)));

    public bool Equals(BrushTip? other) => other is not null && (ReferenceEquals(this, other) || Hash == other.Hash);

    public override bool Equals(object? obj) => Equals(obj as BrushTip);

    public override int GetHashCode() => Hash.GetHashCode(StringComparison.Ordinal);
}
