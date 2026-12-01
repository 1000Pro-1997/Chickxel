using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;
using Xunit;

namespace Chickxel.Core.Tests;

public class PixelModelPrimitiveEditsTests
{
    private static readonly Color32 Red = new(200, 40, 40), Blue = new(40, 40, 200), Green = new(40, 200, 40);

    private static PixelModelPrimitive Box() => new() { X = 7, Y = 8, Z = 9, Width = 3, Height = 4, Thickness = 5, Color = Color32.White };

    [Fact]
    public void Rendered_box_shows_the_color_painted_from_each_view()
    {
        var shape = new PixelModelPrimitive { Width = 5, Height = 5, Thickness = 5, Color = Color32.White };
        var views = new (PixelModelSide Side, int Yaw, int Pitch, Color32 Color)[]
        {
            (PixelModelSide.Front, 0, 0, Red), (PixelModelSide.Back, 180, 0, Blue),
            (PixelModelSide.Left, -90, 0, Green), (PixelModelSide.Right, 90, 0, new Color32(255, 255, 0)),
            (PixelModelSide.Top, 0, 90, new Color32(0, 255, 255)),
            (PixelModelSide.Bottom, 0, -90, new Color32(255, 0, 255)),
        };
        foreach (var (side, _, _, color) in views)
            shape = shape.EditProjection(side, [(2, 2, 2, color)]);

        var model = new PixelModel(new PixelImage(5, 5), 5);
        model.Primitives.Add(shape);
        var mesh = model.Build().Mesh();
        var fit = ModelRenderer.Bounds(mesh);
        foreach (var (_, yaw, pitch, color) in views)
        {
            var layers = ModelRenderer.RenderLayers(mesh, new ModelRenderSettings { Width = 65, Height = 65, Yaw = yaw, Pitch = pitch }, fit);
            Assert.Equal(color, layers.Albedo[32 * 65 + 32]);
            Assert.Equal(Color32.White, layers.Albedo[32 * 65 + 40]);
        }
    }

    [Fact]
    public void Intersecting_tunnels_open_along_all_three_axes_but_keep_the_smooth_shell()
    {
        var shape = new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Sphere, Width = 7, Height = 7, Thickness = 7, Color = Color32.White };
        foreach (var side in new[] { PixelModelSide.Front, PixelModelSide.Left, PixelModelSide.Top })
            shape = shape.EditProjection(side, [(3, 3, 3, Color32.Transparent)]);

        var model = new PixelModel(new PixelImage(7, 7), 7);
        model.Primitives.Add(shape);
        var mesh = model.Build().Mesh();
        var fit = ModelRenderer.Bounds(mesh);
        PixelImage Render(int yaw, int pitch) => ModelRenderer.Render(mesh,
            new ModelRenderSettings { Width = 65, Height = 65, Yaw = yaw, Pitch = pitch }, fit);
        foreach (var (yaw, pitch) in new[] { (0, 0), (90, 0), (0, 90), (180, 0), (-90, 0), (0, -90) })
        {
            var image = Render(yaw, pitch);
            Assert.Equal(0, image.Get(32, 32).A);
            Assert.Equal(255, image.Get(40, 32).A);
            Assert.Equal(0, image.Get(49, 49).A);
        }
        Assert.Equal(255, Render(45, 0).Get(32, 32).A);
    }

    [Fact]
    public void All_six_paint_projections_are_independent_and_survive_a_file_round_trip()
    {
        var shape = Box().EditProjection(PixelModelSide.Front, [(8, 10, 12, Red)]);
        Assert.Null(shape.ProjectedPaintAt(PixelModelSide.Back, 8, 10, 12));
        Assert.Equal(Red, shape.ColorAt(PixelModelSide.Back, 8, 10, 12));
        Assert.Equal(Color32.White, shape.ColorAt(PixelModelSide.Left, 7, 10, 12));

        Color32 cyan = new(0, 255, 255), yellow = new(255, 255, 0);
        var otherSides = new (PixelModelSide Side, Color32 Paint)[]
        {
            (PixelModelSide.Back, Blue), (PixelModelSide.Left, Green), (PixelModelSide.Right, Color32.Black),
            (PixelModelSide.Top, cyan), (PixelModelSide.Bottom, yellow),
        };
        foreach (var (side, paint) in otherSides)
            shape = shape.EditProjection(side, [(8, 10, 12, paint)]);

        Assert.Equal(Red, shape.Paint![1, 2]);
        Assert.Equal(Blue, shape.BackPaint![1, 2]);
        Assert.Equal(Green, shape.LeftPaint![3, 2]);
        Assert.Equal(Color32.Black, shape.RightPaint![3, 2]);
        Assert.Equal(cyan, shape.TopPaint![1, 3]);
        Assert.Equal(yellow, shape.BottomPaint![1, 3]);

        var repainted = shape.EditProjection(PixelModelSide.Left, [(7, 10, 12, Red)]);
        Assert.Equal(Red, repainted.ProjectedPaintAt(PixelModelSide.Left, 9, 10, 12));
        Assert.Equal(Green, shape.ProjectedPaintAt(PixelModelSide.Left, 9, 10, 12));
        Assert.Same(shape.RightPaint, repainted.RightPaint);

        shape = shape.EditProjection(PixelModelSide.Front, [(7, 8, 9, Color32.Transparent)])
            .EditProjection(PixelModelSide.Left, [(7, 8, 9, Color32.Transparent)])
            .EditProjection(PixelModelSide.Top, [(7, 8, 9, Color32.Transparent)]);
        var model = new PixelModel(new PixelImage(10, 12), 14);
        model.Primitives.Add(shape);
        var path = Path.Combine(Path.GetTempPath(), $"pixel3d-{Guid.NewGuid():N}{PixelModelFile.Extension}");
        try
        {
            PixelModelFile.Save(model, path);
            var restored = PixelModelFile.Load(path);
            Assert.All(otherSides, entry => Assert.Contains(restored.Faces, f => f.Side == entry.Side && f.Layer == 0));
            var loaded = restored.Primitives.Single();
            Assert.Equal(Red, loaded.ColorAt(PixelModelSide.Front, 8, 10, 12));
            foreach (var (side, paint) in otherSides)
                Assert.Equal(paint, loaded.ColorAt(side, 8, 10, 12));
            foreach (var (expected, actual) in new (PixelImage? Expected, PixelImage? Actual)[]
            {
                (shape.Paint, loaded.Paint), (shape.BackPaint, loaded.BackPaint), (shape.LeftPaint, loaded.LeftPaint),
                (shape.RightPaint, loaded.RightPaint), (shape.TopPaint, loaded.TopPaint), (shape.BottomPaint, loaded.BottomPaint),
                (shape.Holes, loaded.Holes), (shape.HorizontalHoles, loaded.HorizontalHoles), (shape.VerticalHoles, loaded.VerticalHoles),
            })
                Assert.True(expected is not null && actual is not null && expected.ContentEquals(actual));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Erasing_cuts_through_each_axis_and_refilling_only_clears_the_shared_axis()
    {
        var edit = new[] { (8, 10, 12, Color32.Transparent) };
        var shape = Box().EditProjection(PixelModelSide.Back, edit)
            .EditProjection(PixelModelSide.Right, edit)
            .EditProjection(PixelModelSide.Bottom, edit);

        Assert.All(Enumerable.Range(9, 5), z => Assert.False(shape.Contains(8, 10, z)));
        Assert.All(Enumerable.Range(7, 3), x => Assert.False(shape.Contains(x, 10, 12)));
        Assert.All(Enumerable.Range(8, 4), y => Assert.False(shape.Contains(8, y, 12)));
        Assert.True(shape.Contains(7, 9, 11));

        Assert.True(shape.ProjectionHoleAt(PixelModelSide.Front, 8, 10, 9));
        Assert.True(shape.ProjectionHoleAt(PixelModelSide.Left, 7, 10, 12));
        Assert.True(shape.ProjectionHoleAt(PixelModelSide.Top, 8, 8, 12));
        Assert.False(shape.ProjectionHoleAt(PixelModelSide.Left, 8, 10, 9));

        var refillZ = shape.EditProjection(PixelModelSide.Front, [(8, 10, 9, Red)]);
        Assert.True(refillZ.Contains(8, 10, 9));
        Assert.False(refillZ.Contains(8, 10, 12));
        Assert.True(shape.IsCut(8, 10, 9));

        var refillX = refillZ.EditProjection(PixelModelSide.Left, [(7, 10, 12, Blue)]);
        Assert.True(refillX.Contains(7, 10, 12));
        Assert.False(refillX.Contains(8, 10, 12));
        Assert.True(refillZ.IsCut(7, 10, 12));

        var refillY = refillX.EditProjection(PixelModelSide.Top, [(8, 8, 12, Green)]);
        Assert.True(refillY.Contains(8, 10, 12));
        Assert.True(refillX.IsCut(8, 8, 12));
        Assert.Null(refillY.Holes);
        Assert.Null(refillY.HorizontalHoles);
        Assert.Null(refillY.VerticalHoles);
        Assert.Equal(Green, refillY.ColorAt(PixelModelSide.Top, 8, 10, 12));
        Assert.Null(refillY.ProjectedPaintAt(PixelModelSide.Bottom, 8, 10, 12));
    }

    [Fact]
    public void Moved_projections_follow_the_box_and_edits_resample_a_resized_box_without_mutating_undo()
    {
        var original = new PixelModelPrimitive { X = 1, Y = 2, Z = 3, Width = 3, Height = 2, Thickness = 4 };
        original = original.EditProjection(PixelModelSide.Left, [(2, 3, 4, Red)])
            .EditProjection(PixelModelSide.Top, [(2, 2, 4, Color32.Transparent)]);
        var moved = original with { X = 6, Y = 7, Z = 8 };
        Assert.Equal(Red, moved.ProjectedPaintAt(PixelModelSide.Left, 6, 8, 9));
        Assert.True(moved.IsCut(7, 7, 9));
        Assert.False(moved.IsCut(2, 2, 4));

        var resized = moved with { Width = 6, Height = 4, Thickness = 8 };
        Assert.Equal(Red, resized.ProjectedPaintAt(PixelModelSide.Left, 6, 9, 10));
        Assert.Equal(Red, resized.ProjectedPaintAt(PixelModelSide.Left, 6, 10, 11));
        Assert.Null(resized.ProjectedPaintAt(PixelModelSide.Left, 6, 8, 10));
        Assert.True(resized.IsCut(8, 7, 10));
        Assert.False(resized.IsCut(7, 7, 10));

        var edited = resized.EditProjection(PixelModelSide.Left, [(6, 9, 10, Blue), (6, 8, 11, Green)])
            .EditProjection(PixelModelSide.Bottom, [(8, 7, 10, Green)]);
        Assert.Equal((8, 4), (edited.LeftPaint!.Width, edited.LeftPaint.Height));
        Assert.Equal((6, 8), (edited.VerticalHoles!.Width, edited.VerticalHoles.Height));
        Assert.Equal(Blue, edited.ProjectedPaintAt(PixelModelSide.Left, 6, 9, 10));
        Assert.Equal(Green, edited.ProjectedPaintAt(PixelModelSide.Left, 6, 8, 11));
        Assert.Equal(Red, edited.ProjectedPaintAt(PixelModelSide.Left, 6, 10, 11));
        Assert.False(edited.IsCut(8, 7, 10));
        Assert.True(edited.IsCut(8, 7, 11));
        Assert.Equal(Red, resized.ProjectedPaintAt(PixelModelSide.Left, 6, 9, 10));
        Assert.True(resized.IsCut(8, 7, 10));
    }

    [Theory]
    [InlineData(PixelModelSide.Front, false)]
    [InlineData(PixelModelSide.Front, true)]
    [InlineData(PixelModelSide.Left, true)]
    [InlineData(PixelModelSide.Top, true)]
    public void Erasing_every_visible_cell_of_a_half_leaves_no_curved_slivers_at_its_edge(PixelModelSide side, bool directional)
    {
        // 축이 보는 쪽인 원기둥: 그 쪽에서 보면 원 — 원 가장자리 칸은 가운데가 원 밖이라 지울 수 없어도 곡면이 걸친다
        var direction = side switch { PixelModelSide.Left => PixelModelDirection.Left, PixelModelSide.Top => PixelModelDirection.Up, _ => PixelModelDirection.Front };
        var shape = new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Cylinder, Width = 24, Height = 24, Thickness = 24, Direction = direction, Color = Color32.White };
        if (directional) shape = shape.EditProjection(PixelModelSide.Back, [(0, 0, 23, Red)]);
        // 그 쪽에서 보이는 칸 가운데 절반(앞·옆에서는 아래 y ≥ 12, 위에서는 뒤 z ≥ 12)을 모두 지움 — 지우면 축을 따라 뚫림
        var edits = new List<(int X, int Y, int Z, Color32 Color)>();
        for (int z = 0; z < 24; z++)
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                    if (shape.Covers(x, y, z) && (side == PixelModelSide.Top ? z : y) >= 12) edits.Add((x, y, z, Color32.Transparent));
        shape = shape.EditProjection(side, edits);

        var model = new PixelModel(new PixelImage(24, 24), 24);
        model.Primitives.Add(shape);
        var mesh = model.Build().Mesh();
        // 메시 좌표: 가운데 원점, +Y 위, 정면 +Z — 지운 절반(y < 0, 위에서 지웠으면 z < 0)에 남은 겉면이 없어야 함
        foreach (var prim in mesh.Primitives)
            for (int i = 0; i < prim.Indices.Length; i += 3)
            {
                var c = (prim.Positions[prim.Indices[i]] + prim.Positions[prim.Indices[i + 1]] + prim.Positions[prim.Indices[i + 2]]) / 3;
                Assert.False((side == PixelModelSide.Top ? -c.Z : -c.Y) > 0.05f, $"surface left at {c}");
            }
    }
}
