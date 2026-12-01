using Chickxel.Core.Model;

namespace Chickxel.Core.Scene3D;

public sealed partial record PixelModelPrimitive
{
    // 칠한 그림은 면마다 따로 두고, 같은 축에서 마주 보는 두 면은 구멍 그림을 나눠 쓴다.
    // 그림은 실행 취소 사본과 공유하므로 고칠 때만 복사한다.
    public PixelImage? BackPaint { get; init; }
    public PixelImage? LeftPaint { get; init; }
    public PixelImage? RightPaint { get; init; }
    public PixelImage? TopPaint { get; init; }
    public PixelImage? BottomPaint { get; init; }
    public PixelImage? HorizontalHoles { get; init; }
    public PixelImage? VerticalHoles { get; init; }

    /// <summary>해당 방향에서 직접 칠한 색. 그 칸을 칠하지 않았으면 null.</summary>
    public Color32? ProjectedPaintAt(PixelModelSide side, int x, int y, int z)
    {
        if (PaintProjection(side) is not { } paint) return null;
        var (u, v, width, height) = ProjectionPoint(side, x - X, y - Y, z - Z);
        var color = SampleProjection(paint, u, v, width, height);
        return color.A > 0 ? color.WithAlpha(255) : null;
    }

    /// <summary>해당 방향의 색. 그 칸을 칠하지 않았으면 정면의 색, 정면에도 없으면 도형의 기본 색.</summary>
    public Color32 ColorAt(PixelModelSide side, int x, int y, int z)
        => ProjectedPaintAt(side, x, y, z)
            ?? (side != PixelModelSide.Front ? ProjectedPaintAt(PixelModelSide.Front, x, y, z) : null)
            ?? Color.WithAlpha(255);

    /// <summary>해당 방향의 축으로 이 칸을 뚫었는지.</summary>
    public bool ProjectionHoleAt(PixelModelSide side, int x, int y, int z)
    {
        if (HoleProjection(side) is not { } holes) return false;
        var (u, v, width, height) = ProjectionPoint(side, x - X, y - Y, z - Z);
        return SampleProjection(holes, u, v, width, height).A > 0;
    }

    /// <summary>도형 상자 안의 이 칸이 어느 축으로든 뚫렸는지.</summary>
    public bool IsCut(int x, int y, int z)
    {
        if (Holes is null && HorizontalHoles is null && VerticalHoles is null) return false;
        x -= X;
        y -= Y;
        z -= Z;
        if (!IsLocalCell(x, y, z)) return false;
        return (Holes is { } front && ProjectionPixel(front, x, y, Width, Height).A > 0)
            || (HorizontalHoles is { } horizontal && ProjectionPixel(horizontal, z, y, Thickness, Height).A > 0)
            || (VerticalHoles is { } vertical && ProjectionPixel(vertical, x, z, Width, Thickness).A > 0);
    }

    /// <summary>모델 좌표의 칸을 한 방향에서 고친다. 투명이면 축을 따라 뚫고, 아니면 그 축의 구멍만 메우고 이 면을 칠한다.</summary>
    public PixelModelPrimitive EditProjection(PixelModelSide side, IReadOnlyList<(int X, int Y, int Z, Color32 Color)> edits)
    {
        var paint = PaintProjection(side);
        var holes = HoleProjection(side);
        PixelImage? editedPaint = null, editedHoles = null;
        bool clearedHole = false;
        for (int i = 0; i < edits.Count; i++)
        {
            var (x, y, z, color) = edits[i];
            x -= X;
            y -= Y;
            z -= Z;
            if (!IsLocalCell(x, y, z)) continue;
            var (u, v, width, height) = ProjectionPoint(side, x, y, z);
            int index = v * width + u;
            bool cut = color.A == 0;
            if ((SampleProjection(editedHoles ?? holes, u, v, width, height).A > 0) != cut)
            {
                (editedHoles ??= CopyProjection(holes, width, height)).Pixels[index] = cut ? Color32.Black : Color32.Transparent;
                clearedHole = !cut;
            }
            if (!cut)
            {
                color = color.WithAlpha(255);
                if (SampleProjection(editedPaint ?? paint, u, v, width, height) != color)
                    (editedPaint ??= CopyProjection(paint, width, height)).Pixels[index] = color;
            }
        }
        if (editedPaint is null && editedHoles is null) return this;
        paint = editedPaint ?? paint;
        if (editedHoles is not null)
            holes = clearedHole && editedHoles.IsRegionEmpty(editedHoles.Bounds) ? null : editedHoles;
        return side switch
        {
            PixelModelSide.Back => this with { BackPaint = paint, Holes = holes },
            PixelModelSide.Left => this with { LeftPaint = paint, HorizontalHoles = holes },
            PixelModelSide.Right => this with { RightPaint = paint, HorizontalHoles = holes },
            PixelModelSide.Top => this with { TopPaint = paint, VerticalHoles = holes },
            PixelModelSide.Bottom => this with { BottomPaint = paint, VerticalHoles = holes },
            _ => this with { Paint = paint, Holes = holes },
        };
    }

    private PixelImage? PaintProjection(PixelModelSide side) => side switch
    {
        PixelModelSide.Back => BackPaint,
        PixelModelSide.Left => LeftPaint,
        PixelModelSide.Right => RightPaint,
        PixelModelSide.Top => TopPaint,
        PixelModelSide.Bottom => BottomPaint,
        _ => Paint,
    };

    private PixelImage? HoleProjection(PixelModelSide side) => side switch
    {
        PixelModelSide.Left or PixelModelSide.Right => HorizontalHoles,
        PixelModelSide.Top or PixelModelSide.Bottom => VerticalHoles,
        _ => Holes,
    };

    private bool IsLocalCell(int x, int y, int z)
        => x >= 0 && x < Width && y >= 0 && y < Height && z >= 0 && z < Thickness;

    // 방향을 뒤집지 않고 도형 상자의 좌표를 그대로 저장한다.
    private (int U, int V, int Width, int Height) ProjectionPoint(PixelModelSide side, int x, int y, int z) => side switch
    {
        PixelModelSide.Left or PixelModelSide.Right => (z, y, Thickness, Height),
        PixelModelSide.Top or PixelModelSide.Bottom => (x, z, Width, Thickness),
        _ => (x, y, Width, Height),
    };

    private static int ProjectionIndex(int p, int size, int imageSize)
        => size == imageSize ? p : (int)((long)p * imageSize / size);

    private static Color32 ProjectionPixel(PixelImage image, int u, int v, int width, int height)
        => image.Pixels[ProjectionIndex(v, height, image.Height) * image.Width + ProjectionIndex(u, width, image.Width)];

    private static Color32 SampleProjection(PixelImage? image, int u, int v, int width, int height)
        => image is not null && u >= 0 && u < width && v >= 0 && v < height
            ? ProjectionPixel(image, u, v, width, height) : Color32.Transparent;

    private static PixelImage CopyProjection(PixelImage? image, int width, int height)
    {
        if (image is not null && image.Width == width && image.Height == height) return image.Clone();
        var copy = new PixelImage(width, height);
        if (image is not null)
            for (int v = 0; v < height; v++)
            {
                int srcRow = ProjectionIndex(v, height, image.Height) * image.Width, dstRow = v * width;
                for (int u = 0; u < width; u++)
                    copy.Pixels[dstRow + u] = image.Pixels[srcRow + ProjectionIndex(u, width, image.Width)];
            }
        return copy;
    }
}
