using Chickxel.Core.Assets;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

public class OfficialVfxTests
{
    [Fact]
    public void Every_preset_is_an_official_vfx_package_that_validates_strictly()
    {
        Assert.Equal(VfxPresets.All.Select(p => p.Id), OfficialVfx.Items.Select(i => i.Id));
        foreach (var item in OfficialVfx.Items)
        {
            var bytes = OfficialVfx.Build(item);
            Assert.Equal(bytes, OfficialVfx.Build(item));
            var package = AssetPackageValidator.Read(new MemoryStream(bytes), new AssetValidationOptions(AppVersion: null));
            Assert.Equal(OfficialVfx.PackageId(item), package.Manifest.Id);
            Assert.Equal(OfficialBrushes.Languages.Length, package.Manifest.Translations.Count);
            Assert.All(package.Manifest.Translations.Values, t => Assert.False(string.IsNullOrWhiteSpace(t.Name)));
            Assert.IsType<VfxAsset>(Assert.Single(package.Items).Data);
        }
    }

    [Fact]
    public void Default_vfx_are_installed_as_received_vfx_and_restored_by_kind()
    {
        using var dir = new TempDir();
        var store = AssetStore.Open(Path.Combine(dir.Path, "Assets"));

        Assert.Empty(BundledPackages.Sync(store).Errors);

        var vfx = store.Catalog.VfxEffects;
        Assert.Equal(OfficialVfx.Items.Select(OfficialVfx.PackageId).Order(StringComparer.Ordinal),
            vfx.Select(e => e.Store!.PackageId).Order(StringComparer.Ordinal));
        Assert.All(vfx, e => Assert.Equal(AssetSources.Bundled, e.Source));
        var explosion = vfx.Single(e => e.Store!.PackageId == "chickxel.vfx.explosion");
        Assert.Equal("Explosion", explosion.Vfx!.Name);
        Assert.Equal(VfxPresets.Find("explosion")!.Create().Emitters.Count, explosion.Vfx.Emitters.Count);

        store.Remove(vfx[0].Id);
        Assert.False(BundledPackages.Sync(store, AssetKinds.Brush).Changed);
        Assert.Single(BundledPackages.Sync(store, AssetKinds.Vfx).Installed);
        Assert.Equal(OfficialVfx.Items.Count, store.Catalog.VfxEffects.Count);
    }
}
