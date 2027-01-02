using System.Drawing;
using Chickxel.Core.Model;
using Chickxel.Core.Rig;

namespace Chickxel.Core.Tests;

public class RigSketchTests
{
    private static (PixelImage Image, SpriteRig Rig) Hero()
    {
        var image = RigArt.Hero(1, true);
        var rig = RigAutoFit.Fit(image, RigKind.Biped, false);
        Assert.NotNull(rig);
        return (image, rig!);
    }

    [Theory, InlineData(RigKind.Biped), InlineData(RigKind.Quadruped)]
    public void PartNamesAndCodesReadBack(RigKind kind)
    {
        foreach (var part in RigSketch.PartsOf(kind))
        {
            Assert.Equal(part, RigSketch.Parse(RigSketch.NameOf(part, kind), kind));
            Assert.Equal(part, RigSketch.FromCode(RigSketch.CodeOf(part), kind));
        }
        Assert.Equal(kind == RigKind.Quadruped ? RigPart.Tail : null, RigSketch.Parse("tail", kind));
        Assert.Null(RigSketch.Parse("wing", kind));
    }

    [Fact]
    public void RowsShowEveryPixelsPart()
    {
        var (image, rig) = Hero();
        var rows = RigSketch.Rows(rig, new Rectangle(0, 0, image.Width, image.Height));
        for (int i = 0; i < image.Pixels.Length; i++)
            Assert.Equal(rig.Parts[i], RigSketch.FromCode(rows[i / image.Width][i % image.Width], RigKind.Biped) ?? RigPart.None);
    }

    /// <summary>그림에 없던 팔을 몸에 칠하면 뼈가 생기고, 먼 팔도 따라 생긴다. 그대로 걸어도 된다.</summary>
    [Fact]
    public void PaintingAMissingArmMakesItsBones()
    {
        var (image, rig) = Hero();
        // 팔을 몸으로 되돌리고 뼈도 없앤 뒤 같은 칸을 다시 칠한다
        int[] arm = [.. Enumerable.Range(0, rig.Parts.Count).Where(i => rig.Parts[i] == RigPart.NearFore)];
        Assert.NotEmpty(arm);
        var bare = rig.Paint(arm, RigPart.Body) with { Chains = [.. rig.Chains.Where(c => c.Part is not (RigPart.NearFore or RigPart.FarFore))] };
        var painted = RigSketch.PaintParts(bare, [(RigPart.NearFore, arm)], out var boneless);
        Assert.Empty(boneless);
        Assert.NotNull(painted.Chain(RigPart.NearFore));
        Assert.NotNull(painted.Chain(RigPart.FarFore));
        Assert.NotEmpty(SpriteWalk.Render(image, painted, WalkOptions.For(RigKind.Biped, 12)).Images);

        RigSketch.PaintParts(bare, [(RigPart.NearFore, arm[..1])], out boneless);
        Assert.Equal([RigPart.NearFore], boneless);
    }

    [Fact]
    public void OverlayAndSheetKeepTheirLayout()
    {
        var (image, rig) = Hero();
        var overlay = RigSketch.Overlay(image, rig, 4);
        Assert.Equal((image.Width * 4, image.Height * 4), (overlay.Width, overlay.Height));
        PixelImage Solid(byte v) { var o = new PixelImage(3, 2); o.Clear(new Color32(v, 0, 0)); return o; }
        var sheet = RigSketch.Sheet([Solid(1), Solid(2), Solid(3)], 2);
        Assert.Equal((7, 5), (sheet.Width, sheet.Height));
        Assert.Equal(new Color32(2, 0, 0), sheet.Get(4, 0));
        Assert.Equal(new Color32(3, 0, 0), sheet.Get(0, 3));
        Assert.Equal(0, sheet.Get(4, 3).A);
    }
}
