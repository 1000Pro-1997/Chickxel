using Chickxel.Core.Assets;
using Chickxel.Core.Edit;

namespace Chickxel.Core.Tests;

public class OfficialBrushesTests
{
    [Fact]
    public void Default_brushes_are_installed_as_received_brushes_with_the_default_values()
    {
        using var dir = new TempDir();
        var store = AssetStore.Open(Path.Combine(dir.Path, "Assets"));

        Assert.Empty(BundledPackages.Sync(store).Errors);

        var brushes = store.Catalog.Brushes;
        Assert.Equal(OfficialBrushes.Items.Select(OfficialBrushes.PackageId).Order(StringComparer.Ordinal),
            brushes.Select(e => e.Store!.PackageId).Order(StringComparer.Ordinal));
        Assert.All(brushes, e => Assert.Equal(AssetSources.Bundled, e.Source));
        var defaults = BrushPreset.Defaults(["", "", "", "", "", "", ""]);
        for (int i = 0; i < OfficialBrushes.Items.Count; i++)
        {
            var item = OfficialBrushes.Items[i];
            var entry = brushes.Single(e => e.Store!.PackageId == OfficialBrushes.PackageId(item));
            Assert.Equal(defaults[i].Normalized() with { Id = "", Name = "" }, entry.Brush!.Normalized() with { Id = "", Name = "" });
        }
        // 지운 기본 브러시는 다시 넣지 않고, 브러시 되돌리기만 다시 넣는다
        store.Remove(brushes[0].Id);
        Assert.False(BundledPackages.Sync(store).Changed);
        Assert.Equal(OfficialBrushes.Items.Count - 1, store.Catalog.Brushes.Count);
        Assert.Single(BundledPackages.Sync(store, AssetKinds.Brush).Installed);
        Assert.Equal(OfficialBrushes.Items.Count, store.Catalog.Brushes.Count);
    }

    [Fact]
    public void Old_default_copy_is_recognized_only_while_unchanged()
    {
        var item = OfficialBrushes.Items[1];
        var old = item.Brush with { Id = "abc", Name = "가늘어지는 펜" };
        Assert.True(OfficialBrushes.MatchesDefault(old, item, "가늘어지는 펜"));
        Assert.True(OfficialBrushes.MatchesDefault(old with { Name = item.Name }, item, "x"));
        Assert.False(OfficialBrushes.MatchesDefault(old with { Size = old.Size + 1 }, item, "가늘어지는 펜"));
        Assert.False(OfficialBrushes.MatchesDefault(old with { Name = "내 펜" }, item, "가늘어지는 펜"));
        Assert.False(OfficialBrushes.MatchesDefault(old, OfficialBrushes.Items[0], "가늘어지는 펜"));
    }
}
