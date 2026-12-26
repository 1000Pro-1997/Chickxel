using Chickxel.Core.Assets;
using Chickxel.Core.IO;

namespace Chickxel.Core.Tests;

/// <summary>상점 업데이트를 저절로 확인하는 때(하루 한 번)와 모두 업데이트·자동 업데이트가 설치할 것을 고르는 규칙.</summary>
public sealed class AssetUpdatePlanTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Schedule_ChecksOnFirstRun_ThenAtMostOnceADay()
    {
        Assert.True(AssetUpdateSchedule.IsDue(default, Now));
        Assert.False(AssetUpdateSchedule.IsDue(Now, Now));
        Assert.False(AssetUpdateSchedule.IsDue(Now.AddHours(-23).AddMinutes(-59), Now));
        Assert.True(AssetUpdateSchedule.IsDue(Now.AddDays(-1), Now));
        Assert.True(AssetUpdateSchedule.IsDue(Now.AddDays(-30), Now));
    }

    /// <summary>시계를 거꾸로 돌렸으면(마지막 확인이 미래) 그 차이도 지난 시간으로 본다 — 조금 어긋난 건 그대로, 하루 넘게 어긋나면 다시 확인.</summary>
    [Fact]
    public void Schedule_ClockMovedBack_DoesNotBlockChecksForever()
    {
        Assert.False(AssetUpdateSchedule.IsDue(Now.AddHours(2), Now));
        Assert.True(AssetUpdateSchedule.IsDue(Now.AddDays(3), Now));
    }

    private static AssetEntry Gradient(string id, string packageId, string version, bool modified = false)
    {
        var data = new GradientAsset(id, AssetSamples.Gradient(id));
        string hash = AssetContent.Hash(AssetKinds.Gradient, data);
        return new AssetEntry(id, AssetKinds.Gradient, data)
        {
            Source = AssetSources.Remote,
            Store = new AssetStoreLink
            {
                PackageId = packageId, AssetId = packageId + "." + id, Version = version, Name = id,
                // 받은 뒤 고친 에셋: 지금 내용이 받을 때의 내용 해시와 다르다
                ContentHash = modified ? new string('0', 64) : hash,
            },
        };
    }

    private static RemoteCatalogEntry Remote(string id, string version, string minApp = "1.0.0") => new()
    {
        Id = id, Version = version, Name = id, Summary = "", Tags = [],
        Author = new AssetAuthor("author", "Author"), License = "CC0-1.0",
        Kinds = new Dictionary<string, int> { [AssetKinds.Gradient] = 1 },
        MinAppVersion = minApp, Package = new RemoteFile("packages/" + id + ".chickxel-asset", 10, new string('a', 64)),
        Published = new DateOnly(2026, 10, 1), Updated = new DateOnly(2026, 12, 1), Review = RemoteReview.Reviewed,
    };

    /// <summary>
    /// 모두 업데이트는 고치지 않은 에셋의 설치할 수 있는 새 버전만 설치한다: 받은 뒤 고친 에셋(패키지의 에셋 중 하나라도)은 하나씩 업데이트로 남기고,
    /// 이 앱 버전보다 새 앱이 필요한 새 버전은 빼며(고쳤어도 설치할 수 없는 쪽으로), 차례는 찾은 차례 그대로.
    /// </summary>
    [Fact]
    public void Plan_InstallsOnlyUnmodifiedCompatibleUpdates()
    {
        var catalog = new AssetCatalog(
        [
            Gradient("plain", "a.plain", "1.0.0"),
            Gradient("other", "a.other", "1.0.0"),
            Gradient("edited", "a.edited", "1.0.0", modified: true),
            // 한 패키지의 두 에셋 중 하나만 고쳐도 그 패키지는 건너뛴다
            Gradient("pair-1", "a.pair", "1.0.0"),
            Gradient("pair-2", "a.pair", "1.0.0", modified: true),
            Gradient("future", "a.future", "1.0.0"),
            Gradient("future-edited", "a.future-edited", "1.0.0", modified: true),
            Gradient("current", "a.current", "2.0.0"),
        ]);
        var remote = new[]
        {
            Remote("a.plain", "1.1.0"), Remote("a.other", "2.0.0"), Remote("a.edited", "1.1.0"), Remote("a.pair", "1.1.0"),
            Remote("a.future", "1.1.0", minApp: "9.0.0"), Remote("a.future-edited", "1.1.0", minApp: "9.0.0"), Remote("a.current", "2.0.0"),
        };
        var updates = RemoteAssetClient.FindUpdates(catalog, remote);
        Assert.True(SemVersion.TryParse("1.5.0", out var app));

        var plan = AssetUpdatePlan.For(catalog, updates, app);
        Assert.Equal(["a.plain", "a.other"], plan.Install.Select(u => u.Remote.Id));
        Assert.Equal(["a.edited", "a.pair"], plan.Modified.Select(u => u.Remote.Id));
        Assert.Equal(["a.future", "a.future-edited"], plan.Incompatible.Select(u => u.Remote.Id));
        Assert.Equal(6, plan.Count);

        // 개발 빌드(앱 버전 없음)는 필요한 앱 버전을 보지 않는다
        var dev = AssetUpdatePlan.For(catalog, updates, appVersion: null);
        Assert.Equal(["a.plain", "a.other", "a.future"], dev.Install.Select(u => u.Remote.Id));
        Assert.Empty(dev.Incompatible);
    }

    [Fact]
    public void Plan_NoUpdates_IsEmpty()
    {
        var catalog = new AssetCatalog([Gradient("plain", "a.plain", "1.0.0")]);
        var plan = AssetUpdatePlan.For(catalog, RemoteAssetClient.FindUpdates(catalog, [Remote("a.plain", "1.0.0")]), null);
        Assert.Equal(0, plan.Count);
        Assert.Empty(plan.Install);
    }
}
