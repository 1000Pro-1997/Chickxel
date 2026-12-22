using System.Drawing;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

public class GradientFillTests
{
    private static readonly GradientStop[] BlackToWhite = [new(0, new Color32(0, 0, 0)), new(1, new Color32(255, 255, 255))];

    private static PixelImage Fill(GradientFillOptions o, int w = 32, int h = 8, Point? start = null, Point? end = null, PixelImage? onto = null)
    {
        var img = onto ?? new PixelImage(w, h);
        GradientFill.Apply(img, start ?? new Point(0, 0), end ?? new Point(w - 1, 0), BlackToWhite, GradientInterpolation.Smooth, GradientDither.None,
            null, null, GradientColorSpace.Rgb, o);
        return img;
    }

    [Fact]
    public void Default_options_paint_the_same_as_the_plain_gradient()
    {
        var plain = new PixelImage(32, 8);
        Gradient.Apply(plain, new Point(0, 0), new Point(31, 0), BlackToWhite, colorSpace: GradientColorSpace.Rgb);
        Assert.Equal(plain.Pixels, Fill(GradientFillOptions.Default).Pixels);
    }

    [Fact]
    public void Bands_cut_into_that_many_hard_steps()
    {
        var img = Fill(GradientFillOptions.Default with { Bands = 4 });
        Assert.Equal(4, img.Pixels.Distinct().Count());
        Assert.Equal(new Color32(0, 0, 0), img.Get(0, 0));
        Assert.Equal(new Color32(255, 255, 255), img.Get(31, 0));
    }

    [Fact]
    public void Blocks_paint_one_color_per_square_block()
    {
        var img = Fill(GradientFillOptions.Default with { BlockSize = 4 });
        for (int bx = 0; bx < 8; bx++)
            for (int by = 0; by < 2; by++)
            {
                var c = img.Get(bx * 4, by * 4);
                for (int y = 0; y < 4; y++)
                    for (int x = 0; x < 4; x++) Assert.Equal(c, img.Get(bx * 4 + x, by * 4 + y));
            }
    }

    [Fact]
    public void Drag_box_paints_only_between_press_and_release()
    {
        var img = Fill(GradientFillOptions.Default with { Area = GradientArea.DragBox }, start: new Point(4, 2), end: new Point(10, 5));
        Assert.Equal(Color32.Transparent, img.Get(3, 3));
        Assert.Equal(Color32.Transparent, img.Get(6, 6));
        Assert.NotEqual(Color32.Transparent, img.Get(4, 2));
        Assert.NotEqual(Color32.Transparent, img.Get(10, 5));
    }

    [Fact]
    public void Keep_transparent_paints_only_existing_art_and_keeps_its_opacity()
    {
        var art = new PixelImage(32, 8);
        art.Set(10, 3, new Color32(255, 0, 0, 128));
        var img = Fill(GradientFillOptions.Default with { OpaqueOnly = true }, onto: art);
        Assert.Equal(1, img.Pixels.Count(p => p.A != 0));
        Assert.Equal(128, img.Get(10, 3).A);
        Assert.NotEqual((byte)255, img.Get(10, 3).R);
    }

    [Fact]
    public void Dirt_is_repeatable_by_seed_and_changes_with_it()
    {
        var o = GradientFillOptions.Default with { DirtStrength = 60, DirtSize = 2 };
        Assert.Equal(Fill(o).Pixels, Fill(o).Pixels);
        Assert.NotEqual(Fill(GradientFillOptions.Default).Pixels, Fill(o).Pixels);
        Assert.NotEqual(Fill(o).Pixels, Fill(o with { DirtSeed = 99 }).Pixels);
    }

    [Fact]
    public void Radial_starts_at_the_press_point_and_mirror_repeat_returns()
    {
        var radial = Fill(GradientFillOptions.Default with { Shape = GradientShape.Radial }, 17, 17, new Point(8, 8), new Point(16, 8));
        Assert.Equal(new Color32(0, 0, 0), radial.Get(8, 8));
        Assert.Equal(radial.Get(0, 8), radial.Get(16, 8));
        Assert.Equal(radial.Get(8, 0), radial.Get(16, 8));
        Assert.Equal(0.5, GradientFill.Shape(0.75, GradientFillOptions.Default with { Repeat = 2, Mirror = true }), 6);
        Assert.Equal(0.5, GradientFill.Shape(0.75, GradientFillOptions.Default with { Repeat = 2 }), 6);
        Assert.Equal(1, GradientFill.Shape(0.5, GradientFillOptions.Default with { Repeat = 2, Mirror = true }), 6);
        Assert.Equal(0, GradientFill.Shape(0.5, GradientFillOptions.Default with { Repeat = 2, Mirror = true, Reverse = true }), 6);
    }
}
