namespace Chickxel.Core.Model;

/// <summary>
/// 런타임용 그림 버퍼: Chickxel.Core의 <c>PixelImage</c> 가운데 VFX 시뮬레이션이 쓰는 것만(가로·세로·픽셀 ARGB 배열). 픽셀은 줄마다 왼쪽에서 오른쪽, 위에서 아래.
/// </summary>
public sealed class PixelImage
{
    public const int MaxSize = 16384;

    public PixelImage(int width, int height)
    {
        if (width < 1 || height < 1 || width > MaxSize || height > MaxSize) throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Height = height;
        Pixels = new Color32[width * height];
    }

    public PixelImage(int width, int height, Color32[] pixels)
    {
        if (pixels is null) throw new ArgumentNullException(nameof(pixels));
        if (width < 1 || height < 1 || pixels.Length != width * height) throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }
    public int Height { get; }
    public Color32[] Pixels { get; }

    public bool Contains(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height;

    public Color32 Get(int x, int y) => Contains(x, y) ? Pixels[y * Width + x] : Color32.Transparent;

    public bool Set(int x, int y, Color32 color)
    {
        if (!Contains(x, y)) return false;
        Pixels[y * Width + x] = color;
        return true;
    }

    public PixelImage Clone() => new(Width, Height, (Color32[])Pixels.Clone());

    public void Clear(Color32 color = default) => Array.Fill(Pixels, color);
}
