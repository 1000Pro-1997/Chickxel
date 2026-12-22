using System.Drawing;
using System.Text;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

public class BrushTipTests
{
    /// <summary>10×10 그림 가운데 4×2 모양: 왼쪽 두 칸은 반투명.</summary>
    private static PixelImage Art()
    {
        var img = new PixelImage(10, 10);
        for (int x = 3; x < 7; x++)
            for (int y = 4; y < 6; y++)
                img.Set(x, y, new Color32(255, 0, 0, x < 5 ? (byte)128 : (byte)255));
        return img;
    }

    [Fact]
    public void Tip_is_trimmed_and_masks_follow_the_alpha_setting()
    {
        var tip = BrushTip.FromImage(Art())!;
        Assert.Equal((4, 2), (tip.Image.Width, tip.Image.Height));
        var withAlpha = tip.Mask(4, alpha: true);
        Assert.Equal(8, withAlpha.Count);
        Assert.Contains(withAlpha, c => Math.Abs(c.Coverage - 128 / 255f) < 1e-3);
        Assert.All(tip.Mask(4, alpha: false), c => Assert.Equal(1f, c.Coverage));
        // 긴 변 8로 키우면 8×4 칸.
        Assert.Equal(32, tip.Mask(8, alpha: true).Count);
        Assert.Null(BrushTip.FromImage(new PixelImage(4, 4)));
    }

    [Fact]
    public void Big_pictures_shrink_to_the_max_side_and_png_round_trips()
    {
        var big = new PixelImage(200, 100);
        for (int i = 0; i < big.Pixels.Length; i++) big.Pixels[i] = new Color32(0, 0, 0);
        var tip = BrushTip.FromImage(big)!;
        Assert.Equal((64, 32), (tip.Image.Width, tip.Image.Height));
        Assert.Equal(tip, BrushTip.FromPng(tip.Png));
    }

    [Fact]
    public void Brush_with_a_tip_round_trips_and_strict_reading_rejects_bad_tips()
    {
        var tip = BrushTip.FromImage(Art())!;
        var brush = new BrushPreset { Name = "Leaf", Size = 8, Tip = tip, TipAlpha = false };
        var file = BrushFormat.SerializeFile(brush);
        var read = BrushFormat.ReadFile(Encoding.UTF8.GetBytes(file), new AssetReadContext("brush", strict: true), "x")!;
        Assert.Equal(tip, read.Tip);
        Assert.False(read.TipAlpha);
        var plain = BrushFormat.SerializeFile(new BrushPreset { Name = "Plain" });
        Assert.DoesNotContain("\"tip\"", plain);
        var bad = file.Replace(Convert.ToBase64String(tip.Png), "bm90IGEgcG5n");
        var context = new AssetReadContext("brush", strict: true);
        Assert.Null(BrushFormat.ReadFile(Encoding.UTF8.GetBytes(bad), context, "x"));
        Assert.Contains(context.Issues, i => i.Message.Contains("tip"));
    }

    [Fact]
    public void Tip_asset_round_trips_and_needs_the_newer_app()
    {
        var asset = new BrushTipAsset("", "Leaf", BrushTip.FromImage(Art())!);
        var read = BrushTipFormat.Read(BrushTipFormat.Write(asset), new AssetReadContext("tip", strict: true))!;
        Assert.Equal("Leaf", read.Name);
        Assert.Equal(asset.Tip, read.Tip);
        var manifest = new AssetManifest { MinAppVersion = "1.0.0", Assets = [new AssetManifestEntry("a", AssetKinds.BrushTip, "assets/brush-tips/a.json")] };
        Assert.Equal(AssetKinds.BrushTipMinAppVersion, AssetKinds.RequiredAppVersion(manifest));
    }

    [Fact]
    public void Stroke_with_a_tip_stamps_the_tip_shape()
    {
        var tip = BrushTip.FromImage(Art())!;
        var stroke = new BrushStroke(new BrushPreset { Tip = tip, Size = 4 }, seed: 1);
        stroke.MoveTo(new BrushInput(10, 10));
        var img = new PixelImage(20, 20);
        BrushPaint.Paint(img, stroke, new Color32(0, 0, 255), new Color32(0, 0, 255));
        Assert.Equal(8, img.Pixels.Count(p => p.A != 0));
        Assert.Contains(img.Pixels, p => p.A == 128);
    }

    [Fact]
    public void Saved_tip_is_listed_and_survives_reopen()
    {
        using var dir = new TempDir();
        var root = Path.Combine(dir.Path, "Assets");
        var tip = BrushTip.FromImage(Art())!;
        var store = AssetStore.Open(root);
        var saved = store.SaveBrushTip(null, "My leaf", tip);
        Assert.Equal(AssetKinds.BrushTip, saved.Kind);
        var entry = Assert.Single(AssetStore.Open(root).Catalog.BrushTips);
        Assert.Equal("My leaf", entry.Name);
        Assert.Equal(tip, entry.BrushTip);
        Assert.Throws<InvalidDataException>(() => store.SaveBrushTip(null, " ", tip));
    }

    [Fact]
    public void Pencil_footprint_from_a_tip_keeps_cells_and_coverage()
    {
        var tip = BrushTip.FromImage(Art())!;
        var withAlpha = tip.Footprint(4, alpha: true);
        Assert.True(withAlpha.IsCustom);
        Assert.Equal(8, withAlpha.Offsets.Count);
        Assert.NotNull(withAlpha.Coverages);
        Assert.All(withAlpha.Offsets, o => Assert.True(withAlpha.Contains(o.X, o.Y)));
        Assert.Null(tip.Footprint(4, alpha: false).Coverages);
        Assert.Same(withAlpha, tip.Footprint(4, alpha: true));
    }

    [Fact]
    public void Official_tips_are_installed_by_default_and_a_deleted_one_stays_deleted()
    {
        using var dir = new TempDir();
        var store = AssetStore.Open(Path.Combine(dir.Path, "Assets"));

        Assert.Empty(BundledPackages.Sync(store).Errors);

        var tips = store.Catalog.BrushTips;
        Assert.Equal(OfficialBrushTips.Items.Select(OfficialBrushTips.PackageId), tips.Select(e => e.Store!.PackageId));
        Assert.All(tips, e => Assert.Equal(AssetSources.Bundled, e.Source));
        Assert.All(tips, e => Assert.NotNull(e.BrushTip));
        store.Remove(tips[0].Id);
        Assert.False(BundledPackages.Sync(store).Changed);
        Assert.Equal(OfficialBrushTips.Items.Count - 1, store.Catalog.BrushTips.Count);
    }
}
