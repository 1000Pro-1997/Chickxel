using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>받은 그대로인 에셋(내보내기를 막는 것): 고치지 않은 받은 에셋과, 그것을 이름만 바꿔 복사한 내 것.</summary>
public class AssetReceivedAsIsTests
{
    private static readonly BrushPreset Spray = new() { Name = "Spray", Size = 9, Spacing = 2, Texture = BrushTexture.Noise, Density = 18 };

    private static AssetEntry Received(string id, BrushPreset preset, string author = "bob", BrushPreset? original = null)
    {
        var data = BrushAsset.From(preset, id);
        return new AssetEntry(id, AssetKinds.Brush, data)
        {
            Author = new AssetAuthor(author, author),
            Source = AssetSources.Remote,
            Store = new AssetStoreLink { PackageId = "bob.spray", AssetId = id, ContentHash = AssetContent.Hash(AssetKinds.Brush, BrushAsset.From(original ?? preset, id)) },
        };
    }

    private static AssetEntry Local(string id, BrushPreset preset) => new(id, AssetKinds.Brush, BrushAsset.From(preset, id));

    [Fact]
    public void Unchanged_received_asset_and_its_renamed_copy_are_as_is()
    {
        var received = Received("bob.spray.spray", Spray);
        var copy = Local("mine", Spray with { Name = "My spray" });
        var catalog = new AssetCatalog([received, copy]);
        Assert.True(catalog.IsReceivedAsIs(received, "me"));
        Assert.True(catalog.IsReceivedAsIs(copy, "me"));
    }

    [Fact]
    public void Changed_received_asset_or_changed_copy_can_be_exported()
    {
        var changed = Received("bob.spray.spray", Spray with { Size = 10 }, original: Spray);
        var pristine = Received("bob.other.spray", Spray);
        var copy = Local("mine", Spray with { Density = 30 });
        var catalog = new AssetCatalog([changed, pristine, copy]);
        Assert.False(catalog.IsReceivedAsIs(changed, "me"));
        Assert.False(catalog.IsReceivedAsIs(copy, "me"));
    }

    [Fact]
    public void My_own_published_asset_and_personal_exports_are_mine()
    {
        var own = Received("me.spray.spray", Spray, author: "me");
        var personal = Received("personal.x.spray", Spray with { Size = 4 }, author: AssetStore.PersonalAuthorId);
        var copyOfOwn = Local("mine", Spray with { Name = "Again" });
        var catalog = new AssetCatalog([own, personal, copyOfOwn]);
        Assert.False(catalog.IsReceivedAsIs(own, "me"));
        Assert.False(catalog.IsReceivedAsIs(personal, "me"));
        Assert.False(catalog.IsReceivedAsIs(copyOfOwn, "me"));
    }

    [Fact]
    public void Renamed_copy_of_a_received_shape_set_is_as_is()
    {
        var shape = new PixelImage(2, 2);
        shape.Pixels[0] = new Color32(255, 0, 0);
        var set = new StampSet { Id = "bob.leaves.leaves", Name = "Leaves" };
        set.Shapes.Add(shape);
        var mine = new StampSet { Name = "My leaves" };
        mine.Shapes.Add(shape);
        var received = new AssetEntry(set.Id, AssetKinds.ShapeSet, new ShapeSetAsset(set.Id, set)) { Author = new AssetAuthor("bob", "Bob"), Source = AssetSources.File };
        var catalog = new AssetCatalog([received]);
        Assert.True(catalog.IsCopyOfReceived(AssetKinds.ShapeSet, new ShapeSetAsset("", mine), "me"));
        mine.Shapes.Add(shape);
        Assert.False(catalog.IsCopyOfReceived(AssetKinds.ShapeSet, new ShapeSetAsset("", mine), "me"));
    }
}
