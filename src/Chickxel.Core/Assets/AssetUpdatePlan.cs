using Chickxel.Core.IO;

namespace Chickxel.Core.Assets;

/// <summary>
/// 상점 업데이트를 저절로 확인하는 때(하루에 한 번): 앱을 켤 때·에셋 관리자를 열 때·만들기 화면들은 받아 둔 목록(cache)을 쓰고, 마지막으로 확인한 때에서
/// <see cref="Interval"/>이 지났을 때만 온라인 목록을 받는다. 사용자가 누르는 "지금 확인"은 이와 관계없이 받는다.
/// 시계가 거꾸로 갔으면(마지막 확인이 지금보다 뒤) 그 차이도 지난 시간으로 본다(시계를 고친 뒤 영영 확인하지 않는 일이 없게).
/// </summary>
public static class AssetUpdateSchedule
{
    public static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    /// <summary>저절로 확인할 때인지: 아직 확인한 적이 없거나(<paramref name="lastCheckUtc"/> = default) 마지막 확인에서 <see cref="Interval"/> 이상 지났다.</summary>
    public static bool IsDue(DateTime lastCheckUtc, DateTime nowUtc)
        => lastCheckUtc == default || (nowUtc - lastCheckUtc).Duration() >= Interval;
}

/// <summary>
/// 찾은 업데이트(<see cref="RemoteAssetClient.FindUpdates"/>)를 "모두 업데이트"·자동 업데이트가 설치할 것과 건너뛸 것으로 나눈 것.
/// <list type="bullet">
/// <item><see cref="Incompatible"/>: 이 앱 버전에서 설치할 수 없는 새 버전(하나씩 업데이트에서도 단추가 꺼짐 — <see cref="RemoteCatalogEntry.IncompatibleReason"/>).</item>
/// <item><see cref="Modified"/>: 그 상점 패키지에서 받은 에셋 중 하나라도 받은 뒤 고친 것(<see cref="AssetEntry.Modified"/>). 설치하면 고친 내용이 새 버전으로 바뀌므로
/// 한꺼번에·저절로는 설치하지 않고 사용자가 하나씩 업데이트한다.</item>
/// <item><see cref="Install"/>: 나머지(찾은 차례).</item>
/// </list>
/// </summary>
public sealed record AssetUpdatePlan(IReadOnlyList<RemoteUpdate> Install, IReadOnlyList<RemoteUpdate> Modified, IReadOnlyList<RemoteUpdate> Incompatible)
{
    public static readonly AssetUpdatePlan Empty = new([], [], []);

    /// <summary>찾은 업데이트 수(설치할 것 + 건너뛸 것).</summary>
    public int Count => Install.Count + Modified.Count + Incompatible.Count;

    /// <summary><paramref name="updates"/>를 나눈다(<paramref name="appVersion"/> null = 개발 빌드, 앱 버전을 보지 않음).</summary>
    public static AssetUpdatePlan For(AssetCatalog catalog, IReadOnlyList<RemoteUpdate> updates, SemVersion? appVersion)
    {
        if (updates.Count == 0) return Empty;
        List<RemoteUpdate> install = [], modified = [], incompatible = [];
        foreach (var update in updates)
        {
            if (update.Remote.IncompatibleReason(appVersion) is not null) incompatible.Add(update);
            else if (catalog.FromPackage(update.Remote.Id).Any(entry => entry.Modified)) modified.Add(update);
            else install.Add(update);
        }
        return new AssetUpdatePlan(install, modified, incompatible);
    }
}
