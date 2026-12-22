using System.Drawing;
using Chickxel.Core.Model;

namespace Chickxel.Core.Edit;

/// <summary>그라데이션 도구의 모양: 끈 방향(시작점 → 끝점)으로 위치를 재는 방법.</summary>
public enum GradientShape
{
    /// <summary>시작점에서 끝점으로 곧게.</summary>
    Linear = 0,
    /// <summary>시작점을 가운데로 양쪽 대칭(거울).</summary>
    Reflected = 1,
    /// <summary>시작점을 가운데로 둥글게(끌어 놓은 길이 = 반지름).</summary>
    Radial = 2,
    /// <summary>시작점을 가운데로 마름모(끈 방향으로 돌아감).</summary>
    Diamond = 3,
    /// <summary>시작점을 가운데로 네모(끈 방향으로 돌아감).</summary>
    Square = 4,
    /// <summary>시작점을 돌며 한 바퀴(끈 방향이 처음).</summary>
    Angle = 5,
}

/// <summary>더티 그라데이션의 얼룩 무늬.</summary>
public enum GradientDirtStyle
{
    /// <summary>칸마다 따로 흔들리는 거친 알갱이.</summary>
    Grain = 0,
    /// <summary>부드럽게 이어지는 구름 얼룩.</summary>
    Cloud = 1,
    /// <summary>끈 방향으로 길게 그은 긁힘 줄.</summary>
    Scratch = 2,
}

/// <summary>칠할 곳.</summary>
public enum GradientArea
{
    /// <summary>캔버스 전체(선택 영역이 있으면 그 안).</summary>
    Everywhere = 0,
    /// <summary>끈 시작점과 끝점을 모서리로 한 사각형 안만.</summary>
    DragBox = 1,
}

/// <summary>
/// 그라데이션 도구의 칠하기 효과(색 정지점과 따로): 모양, 반복·거울·뒤집기, 띠로 나누기(딱딱 끊기), 칸 크기(픽셀 블록), 더티(얼룩 세기·크기·무늬·씨앗),
/// 칠할 곳(전체·끈 사각형), 투명한 곳 두기, 아래 그림 위에 섞기. 값은 <see cref="Normalized"/>로 범위 안에 맞춘다. 칠하기는 <see cref="GradientFill.Apply"/>.
/// </summary>
public sealed record GradientFillOptions
{
    public const int MaxRepeat = 16, MaxBands = 64, MaxBlockSize = 32, MaxDirtSize = 64;

    public static GradientFillOptions Default { get; } = new();

    public GradientShape Shape { get; init; }
    /// <summary>그라데이션을 끈 길이 안에서 몇 번 되풀이할지(1 = 한 번).</summary>
    public int Repeat { get; init; } = 1;
    /// <summary>되풀이할 때 갔다 오기(거울 — 이음매가 끊기지 않음).</summary>
    public bool Mirror { get; init; }
    /// <summary>색 차례를 거꾸로.</summary>
    public bool Reverse { get; init; }
    /// <summary>띠 수(0 = 끔, 2~<see cref="MaxBands"/>): 위치를 그만큼의 칸으로 딱딱 끊어 칸마다 한 색.</summary>
    public int Bands { get; init; }
    /// <summary>칸 크기(px, 1 = 픽셀마다): 이만한 네모 블록마다 한 색(모자이크).</summary>
    public int BlockSize { get; init; } = 1;
    /// <summary>더티 세기(%, 0 = 끔): 위치를 얼룩 무늬만큼 흔든다(100 = 그라데이션 길이의 절반까지).</summary>
    public int DirtStrength { get; init; }
    /// <summary>얼룩 크기(px).</summary>
    public int DirtSize { get; init; } = 2;
    public GradientDirtStyle DirtStyle { get; init; }
    /// <summary>얼룩 씨앗(같은 값 = 같은 무늬).</summary>
    public int DirtSeed { get; init; } = 1;
    public GradientArea Area { get; init; }
    /// <summary>투명한 칸은 칠하지 않고, 반투명한 칸은 그 불투명도를 지킨다(알파 잠금).</summary>
    public bool OpaqueOnly { get; init; }
    /// <summary>바꿔 넣지 않고 아래 그림 위에 섞는다(반투명 정지점이 아래를 지우지 않음).</summary>
    public bool BlendOver { get; init; }

    public GradientFillOptions Normalized() => this with
    {
        Shape = Enum.IsDefined(Shape) ? Shape : GradientShape.Linear,
        Repeat = Math.Clamp(Repeat, 1, MaxRepeat),
        Bands = Bands < 2 ? 0 : Math.Min(Bands, MaxBands),
        BlockSize = Math.Clamp(BlockSize, 1, MaxBlockSize),
        DirtStrength = Math.Clamp(DirtStrength, 0, 100),
        DirtSize = Math.Clamp(DirtSize, 1, MaxDirtSize),
        DirtStyle = Enum.IsDefined(DirtStyle) ? DirtStyle : GradientDirtStyle.Grain,
        Area = Enum.IsDefined(Area) ? Area : GradientArea.Everywhere,
    };
}

/// <summary>그라데이션 도구 칠하기: <see cref="Gradient"/>의 색 고르기에 <see cref="GradientFillOptions"/>의 모양·반복·띠·칸·더티·칠할 곳을 더한다.</summary>
public static class GradientFill
{
    /// <summary>
    /// 점 (<paramref name="x"/>, <paramref name="y"/>)의 모양 위치(0~1, 반복·뒤집기 전). 시작점이 0, 끝점까지의 거리가 1. 두 점이 같으면 0.
    /// </summary>
    public static double Position(GradientShape shape, Point start, Point end, double x, double y)
    {
        double dx = end.X - start.X, dy = end.Y - start.Y;
        double len = Math.Sqrt(dx * dx + dy * dy);
        if (len == 0) return 0;
        double px = x - start.X, py = y - start.Y;
        // 끈 방향 축(u)과 그에 수직인 축(v), 끈 길이를 1로.
        double u = (px * dx + py * dy) / (len * len), v = (py * dx - px * dy) / (len * len);
        double t = shape switch
        {
            GradientShape.Reflected => Math.Abs(u),
            GradientShape.Radial => Math.Sqrt(u * u + v * v),
            GradientShape.Diamond => Math.Abs(u) + Math.Abs(v),
            GradientShape.Square => Math.Max(Math.Abs(u), Math.Abs(v)),
            GradientShape.Angle => (Math.Atan2(v, u) / (2 * Math.PI) + 1) % 1,
            _ => u,
        };
        return Math.Clamp(t, 0, 1);
    }

    /// <summary>반복(거울이면 갔다 오기)·뒤집기·띠 나누기를 거친 최종 위치(0~1).</summary>
    public static double Shape(double t, GradientFillOptions o)
    {
        if (o.Repeat > 1)
        {
            double s = t * o.Repeat;
            if (o.Mirror)
            {
                double f = s % 2;
                t = f <= 1 ? f : 2 - f;
            }
            else t = s >= o.Repeat ? 1 : s - Math.Floor(s);
        }
        if (o.Reverse) t = 1 - t;
        if (o.Bands >= 2) t = Math.Min(Math.Floor(t * o.Bands), o.Bands - 1) / (o.Bands - 1);
        return Math.Clamp(t, 0, 1);
    }

    /// <summary>
    /// 얼룩 값(-0.5~0.5): 무늬마다 <paramref name="size"/>px 격자의 해시 값(알갱이), 그 사이를 부드럽게 이은 두 겹(구름), 끈 방향으로 늘린 것(긁힘).
    /// <paramref name="ux"/>, <paramref name="uy"/>는 끈 방향 단위 벡터.
    /// </summary>
    public static double Dirt(GradientDirtStyle style, int size, int seed, double x, double y, double ux, double uy)
    {
        switch (style)
        {
            case GradientDirtStyle.Cloud:
                return (ValueNoise(x / (size * 2.0), y / (size * 2.0), seed) * 0.65 + ValueNoise(x / size, y / size, seed + 7919) * 0.35) - 0.5;
            case GradientDirtStyle.Scratch:
            {
                double along = x * ux + y * uy, across = y * ux - x * uy;
                return ValueNoise(along / (size * 12.0), Math.Floor(across / Math.Max(1, size / 2.0)), seed) * 0.8
                       + Hash((int)Math.Floor(along / size), (int)Math.Floor(across), seed + 31) * 0.2 - 0.5;
            }
            default:
                return Hash((int)Math.Floor(x / size), (int)Math.Floor(y / size), seed) - 0.5;
        }
    }

    /// <summary>
    /// <paramref name="image"/>에 그라데이션을 칠한다(<paramref name="clip"/>이 있으면 그 안만). 그림의 지금 색이 아래 그림이다(섞기·투명한 곳 두기에 씀).
    /// 두 점이 같으면 아무것도 안 한다. 바뀐 픽셀 수.
    /// </summary>
    public static int Apply(PixelImage image, Point start, Point end, IEnumerable<GradientStop> stops, GradientInterpolation mode, GradientDither dither,
        PixelMask? clip, IEnumerable<GradientAlphaStop>? alphaStops, GradientColorSpace colorSpace, GradientFillOptions options)
    {
        if (start == end) return 0;
        var o = options.Normalized();
        var sorted = Gradient.Sorted(stops);
        if (sorted.Count == 0) throw new ArgumentException(Chickxel.Core.Localization.DomainStrings.Gradient_EmptyStops, nameof(stops));
        var alpha = Gradient.SortedAlpha(alphaStops ?? []);
        var area = Rectangle.Intersect(clip?.Bounds ?? image.Bounds, image.Bounds);
        if (o.Area == GradientArea.DragBox)
            area = Rectangle.Intersect(area, Rectangle.FromLTRB(Math.Min(start.X, end.X), Math.Min(start.Y, end.Y), Math.Max(start.X, end.X) + 1, Math.Max(start.Y, end.Y) + 1));
        double dx = end.X - start.X, dy = end.Y - start.Y, len = Math.Sqrt(dx * dx + dy * dy);
        double ux = dx / len, uy = dy / len;
        int b = o.BlockSize;
        int changed = 0;
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                if (clip is { IsRectangle: false } c && !c.Contains(x, y)) continue;
                var below = image.Get(x, y);
                if (o.OpaqueOnly && below.A == 0) continue;
                // 칸 크기: 시작점에 맞춘 블록의 가운데 한 점으로 블록 전체의 색을 정한다(디더링 무늬도 블록 단위).
                int bx = FloorDiv(x - start.X, b), by = FloorDiv(y - start.Y, b);
                double sx = b == 1 ? x : start.X + bx * b + (b - 1) / 2.0, sy = b == 1 ? y : start.Y + by * b + (b - 1) / 2.0;
                double t = Position(o.Shape, start, end, sx, sy);
                if (o.DirtStrength > 0) t = Math.Clamp(t + Dirt(o.DirtStyle, o.DirtSize, o.DirtSeed, sx, sy, ux, uy) * o.DirtStrength / 100.0, 0, 1);
                t = Shape(t, o);
                int dxCell = b == 1 ? x : bx, dyCell = b == 1 ? y : by;
                var color = Gradient.Sample(sorted, alpha, t, mode, dither, dxCell, dyCell, colorSpace);
                if (o.OpaqueOnly) color = color.A == 0 ? Color32.Transparent : color.WithAlpha((byte)((color.A * below.A + 127) / 255));
                if (o.BlendOver) color = Color32.BlendOver(below, color);
                if (image.Set(x, y, color)) changed++;
            }
        return changed;
    }

    private static int FloorDiv(int a, int b) => (int)Math.Floor(a / (double)b);

    /// <summary>정수 격자 칸의 해시 값(0~1).</summary>
    private static double Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (double)0x1000000;
        }
    }

    /// <summary>격자 해시를 부드럽게(smoothstep) 이은 값(0~1).</summary>
    private static double ValueNoise(double x, double y, int seed)
    {
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        double fx = x - x0, fy = y - y0;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        double a = Hash(x0, y0, seed), b = Hash(x0 + 1, y0, seed), c = Hash(x0, y0 + 1, seed), d = Hash(x0 + 1, y0 + 1, seed);
        return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
    }
}
