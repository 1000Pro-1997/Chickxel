using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

public class StoreSearchTests
{
    private static RemoteCatalogEntry P(string id, string name, string summary, string kind, params string[] tags) => new()
    {
        Id = id, Name = name, Summary = summary, Tags = tags, Kinds = new Dictionary<string, int> { [kind] = 1 },
    };

    private static readonly RemoteCatalogEntry[] Catalog =
    [
        P("a.glow", "Soft Glow", "A gentle light around the sprite.", AssetKinds.EffectScript, "light"),
        P("a.spray", "Spray", "Random speckles like a spray can.", AssetKinds.Brush, "texture"),
        P("a.outline", "Outline", "Draws an outline; adds glow optionally.", AssetKinds.EffectScript),
        P("a.leaf", "Leaf Scatter", "Scatters leaves.", AssetKinds.Brush, "nature") with
        {
            Translations = new Dictionary<string, AssetTranslation> { ["ko"] = new("잎 흩뿌리기", "잎을 흩뿌립니다.") },
        },
    ];

    [Fact]
    public void Name_matches_rank_above_summary_matches()
        => Assert.Equal(["a.glow", "a.outline"], StoreSearch.Find(Catalog, "glow", [], 10).Select(p => p.Id));

    [Fact]
    public void Kind_filter_and_translated_names_work()
    {
        Assert.Equal(["a.spray"], StoreSearch.Find(Catalog, "spray glow", [AssetKinds.Brush], 10).Select(p => p.Id));
        Assert.Equal(["a.leaf"], StoreSearch.Find(Catalog, "잎", [], 10).Select(p => p.Id));
        Assert.Empty(StoreSearch.Find(Catalog, "water", [], 10));
    }

    [Fact]
    public void Packages_this_app_cannot_read_are_left_out()
    {
        var future = P("a.future", "Glow Plus", "", AssetKinds.EffectScript) with { MinAppVersion = "9.0.0" };
        Assert.DoesNotContain(StoreSearch.Find([.. Catalog, future], "glow", [], 10, new SemVersion(1, 14, 170)), p => p.Id == "a.future");
    }
}

public class BrushPaintTests
{
    [Fact]
    public void Paints_over_existing_pixels_without_building_up_within_the_stroke()
    {
        var image = new PixelImage(12, 5);
        var white = new Color32(255, 255, 255);
        for (int i = 0; i < image.Pixels.Length; i++) image.Pixels[i] = white;
        var stroke = new BrushStroke(new BrushPreset { Size = 3, Opacity = 50 }, seed: 1);
        // 같은 자리를 오가는 획: 겹쳐도 한 번 칠한 것과 같아야 한다.
        foreach (var x in new[] { 2.0, 9, 2, 9 }) stroke.MoveTo(new BrushInput(x, 2, 1, 0));
        int changed = BrushPaint.Paint(image, stroke, new Color32(0, 0, 0), new Color32(0, 0, 0));
        Assert.True(changed > 0);
        var center = image.Get(5, 2);
        Assert.Equal(image.Get(3, 2), center);
        Assert.InRange(center.R, 120, 135);
        Assert.Equal(white, image.Get(5, 0));
    }
}
