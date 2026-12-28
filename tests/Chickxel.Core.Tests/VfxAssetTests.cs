using System.Text;
using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

public class VfxAssetTests
{
    private static VfxEffect Sample(string name = "Spark Burst")
    {
        var frames = new List<PixelImage>();
        for (int i = 0; i < 3; i++)
        {
            var img = new PixelImage(4, 4);
            img[i, i] = new Color32(255, (byte)(80 * i), 0);
            frames.Add(img);
        }
        var fx = new VfxEffect { Name = name, Duration = 1.5, Loop = false, PixelsPerUnit = 32 };
        fx.Textures.Add(VfxTexture.FromFrames("tex1", "Sparks", frames));
        fx.Emitters.Add(new VfxEmitter { Name = "core", Texture = "tex1", Rate = 30 });
        fx.Emitters.Add(new VfxEmitter { Name = "glow", Texture = "builtin:soft", Blend = VfxBlend.Additive });
        return fx;
    }

    private static VfxAsset? ReadBytes(ReadOnlyMemory<byte> data, bool strict, List<AssetIssue>? issues = null)
        => (VfxAsset?)AssetKinds.Find(AssetKinds.Vfx)!.Read(data, new AssetReadContext("assets/vfx/x.json", strict, issues: issues));

    [Fact]
    public void WriteRead_RoundTripsIdAndContent()
    {
        var fx = Sample();
        var bytes = AssetKinds.Find(AssetKinds.Vfx)!.Write(new VfxAsset("", fx), "author.pack.spark");
        var read = ReadBytes(bytes, strict: true);
        Assert.NotNull(read);
        Assert.Equal("author.pack.spark", read.Id);
        Assert.Equal(VfxJson.Serialize(fx), VfxJson.Serialize(read.Effect));
    }

    [Fact]
    public void Strict_RejectsUnknownKeys_LenientReadsThem()
    {
        var o = VfxAssetFormat.Write("a", Sample());
        o["bogus"] = 1;
        ((JsonObject)o["emitters"]![0]!)["wat"] = true;
        var bytes = Encoding.UTF8.GetBytes(o.ToJsonString());
        var issues = new List<AssetIssue>();
        Assert.Null(ReadBytes(bytes, strict: true, issues));
        Assert.Contains(issues, i => i.Code == AssetIssueCode.InvalidField && i.Detail == "bogus");
        Assert.Contains(issues, i => i.Code == AssetIssueCode.InvalidField && i.Detail!.Contains("wat"));
        Assert.NotNull(ReadBytes(bytes, strict: false));
    }

    [Fact]
    public void Strict_RejectsOutOfRangeValues()
    {
        var o = VfxAssetFormat.Write("a", Sample());
        o["duration"] = 999;
        var issues = new List<AssetIssue>();
        Assert.Null(ReadBytes(Encoding.UTF8.GetBytes(o.ToJsonString()), strict: true, issues));
        Assert.NotEmpty(issues);
        Assert.Throws<InvalidDataException>(() => VfxAssetFormat.Validate(new VfxEffect { Name = "x", Duration = 999 }));
    }

    [Fact]
    public void EmbeddedTexture_RoundTripsPixels()
    {
        var fx = Sample();
        var read = ReadBytes(AssetKinds.Find(AssetKinds.Vfx)!.Write(new VfxAsset("", fx), "id"), strict: true)!;
        var a = fx.Textures.Single();
        var b = read.Effect.Textures.Single();
        Assert.Equal((a.Id, a.Name, a.FrameWidth, a.FrameHeight, a.Columns, a.Rows, a.FrameCount), (b.Id, b.Name, b.FrameWidth, b.FrameHeight, b.Columns, b.Rows, b.FrameCount));
        for (int i = 0; i < a.FrameCount; i++)
        {
            PixelImage fa = a.Frame(i), fb = b.Frame(i);
            for (int y = 0; y < fa.Height; y++)
                for (int x = 0; x < fa.Width; x++)
                    Assert.Equal(fa[x, y], fb[x, y]);
        }
    }

    [Fact]
    public void LargeTexture_PassesStringLimit()
    {
        // 4096자 글 한도보다 긴 PNG base64도 그림 자리에서는 받는다.
        var noise = new PixelImage(128, 128);
        var rng = new Random(3);
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
                noise[x, y] = new Color32((byte)rng.Next(256), (byte)rng.Next(256), (byte)rng.Next(256));
        var fx = Sample();
        fx.Textures.Add(VfxTexture.FromFrames("big", "Big", [noise]));
        var bytes = AssetKinds.Find(AssetKinds.Vfx)!.Write(new VfxAsset("", fx), "id");
        Assert.True(bytes.Length > AssetPackageLimits.Default.MaxStringLength * 4);
        Assert.NotNull(ReadBytes(bytes, strict: true));
    }

    [Fact]
    public void Package_WithVfx_BuildsAndValidates_WithMinAppVersion()
    {
        var fx = Sample();
        var builder = new AssetPackageBuilder(AssetSamples.Header());
        var asset = new VfxAsset("", fx);
        builder.Add(AssetKinds.Vfx, asset, AssetPreview.Package(asset));
        builder.AddDocument("LICENSE.txt", "CC0");
        using var stream = new MemoryStream();
        builder.Write(stream);
        stream.Position = 0;

        var package = AssetPackageValidator.Read(stream);
        var item = Assert.Single(package.Items);
        Assert.Equal(AssetKinds.Vfx, item.Entry.Kind);
        Assert.StartsWith(AssetKinds.VfxFolder, item.Entry.Path);
        Assert.Equal(VfxJson.Serialize(fx), VfxJson.Serialize(((VfxAsset)item.Data).Effect));
        Assert.Equal(AssetKinds.VfxMinAppVersion, package.Manifest.MinAppVersion);
        Assert.NotNull(item.Entry.Preview);
    }

    [Fact]
    public void SaveVfx_UpdateKeepsId_AndStoresACopy()
    {
        using var dir = new TempDir();
        var store = AssetStore.Open(Path.Combine(dir.Path, "Assets"));
        var fx = Sample();
        var saved = store.SaveVfx(null, fx);
        Assert.StartsWith(AssetStore.LocalIdPrefix, saved.Id);
        fx.Name = "Changed outside";
        Assert.Equal("Spark Burst", store.Catalog.Find(saved.Id)!.Vfx!.Name);

        var edited = saved.Vfx!.Clone();
        edited.Name = "Renamed";
        edited.Duration = 2;
        var updated = store.SaveVfx(saved.Id, edited);
        Assert.Equal(saved.Id, updated.Id);

        var reopened = AssetStore.Open(store.Root);
        var entry = Assert.Single(reopened.Catalog.VfxEffects);
        Assert.Equal((saved.Id, "Renamed", 2.0), (entry.Id, entry.Vfx!.Name, entry.Vfx.Duration));
        Assert.Single(entry.Vfx.Textures);
    }
}
