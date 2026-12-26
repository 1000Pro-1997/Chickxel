using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;

namespace Chickxel.App;

/// <summary>
/// 상점 업데이트: 하루 한 번 확인, 모두 업데이트, 자동 업데이트. UI 스레드에서 쓴다.
/// <list type="bullet">
/// <item>확인 횟수: 저절로 하는 확인 — 앱을 켤 때(<see cref="StartDaily"/>, 백그라운드), 에셋 관리자를 열 때, 만들기 화면의 최신 버전 메뉴
/// (<see cref="AppAssets.WarmLatest"/>), 효과 만들기 창 — 은 모두 <see cref="CheckAsync"/>(force: false)를 거친다. 마지막으로 확인한 때
/// (<see cref="AppSettings.AssetUpdateCheckUtc"/>)에서 하루(<see cref="AssetUpdateSchedule.Interval"/>)가 지나지 않았으면 받지 않고 받아 둔 목록(cache)을 쓴다.
/// 받지 못하면(연결 안 됨) 시각을 적지 않고, 이번 실행에서는 저절로 다시 받지 않는다(다음 실행이나 사용자가 누르는 확인에서).
/// 사용자가 누르는 확인(에셋 관리자의 지금 확인, 효과 창의 모든 효과 업데이트 확인)은 force로 바로 받는다.
/// AI 상점 도구(검색·권하기)는 사용자가 시킨 일이라 이와 따로 그때 목록을 받는다(<see cref="RemoteAssetClient.FetchCatalogAsync"/>).</item>
/// <item>모두 업데이트(<see cref="InstallAsync"/>)와 자동 업데이트는 <see cref="AssetUpdatePlan"/>의 설치할 것만 설치한다(고친 에셋·이 앱에서 설치할 수 없는 새 버전은 건너뜀).</item>
/// <item>자동 업데이트(<see cref="AppSettings.AssetAutoUpdate"/>, 기본 꺼짐)가 켜져 있으면 확인에 성공한 뒤 묻지 않고 설치하고, 무엇을 업데이트했는지 메인 창 상태 줄과 앱 알림으로 알린다.</item>
/// </list>
/// </summary>
internal static class StoreUpdates
{
    private static RemoteCatalogSnapshot? s_snapshot;
    private static Dictionary<string, RemoteCatalogEntry>? s_byId;
    private static Task<RemoteCatalogSnapshot>? s_check;
    /// <summary>이번 실행에서 이미 확인을 시작했는지(받지 못했어도 저절로는 다시 받지 않음).</summary>
    private static bool s_tried;

    /// <summary>알고 있는 목록·확인 중·설치 중이 바뀌었다(에셋 관리자의 업데이트 줄이 다시 그림).</summary>
    public static event Action? Changed;

    /// <summary>알고 있는 온라인 목록(처음엔 받아 둔 cache, 그것도 없으면 빈 목록). 확인하면 받은 목록(받지 못했으면 cache와 <see cref="RemoteCatalogSnapshot.Error"/>)으로 바뀐다.</summary>
    public static RemoteCatalogSnapshot Snapshot => s_snapshot ??= AppAssets.Remote.LoadCache() ?? RemoteCatalogSnapshot.Empty(null);

    /// <summary>알고 있는 목록에서 패키지 <paramref name="packageId"/>의 최신 버전 줄(모르면 null).</summary>
    public static RemoteCatalogEntry? Find(string packageId)
    {
        if (s_byId is null)
        {
            var map = new Dictionary<string, RemoteCatalogEntry>(StringComparer.Ordinal);
            foreach (var entry in Snapshot.Packages) map.TryAdd(entry.Id, entry);
            s_byId = map;
        }
        return s_byId.GetValueOrDefault(packageId);
    }

    /// <summary>마지막으로 확인에 성공한 때(UTC, 아직 없으면 default).</summary>
    public static DateTime LastCheckUtc => App.Settings.AssetUpdateCheckUtc;

    /// <summary>저절로 확인할 때인지: 하루가 지났고 이번 실행에서 아직 확인하지 않았다.</summary>
    public static bool IsDue => !s_tried && AssetUpdateSchedule.IsDue(LastCheckUtc, DateTime.UtcNow);

    public static bool Checking => s_check is not null;

    /// <summary>모두 업데이트·자동 업데이트가 설치하는 중(그동안 다른 모두 업데이트·하나씩 업데이트는 기다림).</summary>
    public static bool Installing { get; private set; }

    /// <summary>알고 있는 목록에서 찾은 업데이트를 나눈 것(설치할 것·고친 것·설치할 수 없는 것).</summary>
    public static AssetUpdatePlan Plan()
        => AssetUpdatePlan.For(AppAssets.Catalog, RemoteAssetClient.FindUpdates(AppAssets.Catalog, Snapshot.Packages), AppAssets.Options.AppVersion);

    /// <summary>에셋 <paramref name="entry"/>가 온 상점 패키지의 더 새 버전(알고 있는 목록 기준, 없으면 null).</summary>
    public static RemoteCatalogEntry? NewerFor(AssetEntry entry)
        => entry.Store is { } store && Find(store.PackageId) is { } remote && remote.SemanticVersion > store.SemanticVersion ? remote : null;

    /// <summary>하루가 지났으면 백그라운드로 확인한다(앱을 켤 때, 에셋 관리자를 열 때 — 아니면 아무것도 안 함).</summary>
    public static void StartDaily()
    {
        if (IsDue) _ = CheckAsync(force: false);
    }

    /// <summary>
    /// 업데이트를 확인한다: <paramref name="force"/>가 아니면 하루가 지나지 않은 동안(<see cref="IsDue"/>) 받지 않고 <see cref="Snapshot"/>을 돌려준다.
    /// 받는 중이면 그 확인을 함께 기다린다. 받지 못하면 예외 대신 <see cref="RemoteCatalogSnapshot.Error"/>가 있는 목록. 부르는 쪽의 취소만 예외다.
    /// </summary>
    public static Task<RemoteCatalogSnapshot> CheckAsync(bool force, CancellationToken cancellationToken = default)
    {
        if (s_check is { } running) return running.WaitAsync(cancellationToken);
        if (!force && !IsDue) return Task.FromResult(Snapshot);
        s_tried = true;
        var task = RunAsync();
        // 막 받은 목록을 그대로 쓰면(RemoteClientOptions.CatalogReuse) 바로 끝난다 — 그때는 받는 중으로 두지 않는다
        if (!task.IsCompleted)
        {
            s_check = task;
            Changed?.Invoke();
        }
        return task.WaitAsync(cancellationToken);
    }

    private static async Task<RemoteCatalogSnapshot> RunAsync()
    {
        RemoteCatalogSnapshot snapshot;
        try
        {
            snapshot = await AppAssets.Remote.FetchCatalogAsync();
        }
        finally
        {
            s_check = null;
        }
        s_snapshot = snapshot;
        s_byId = null;
        if (snapshot.Error is null)
        {
            App.Settings.AssetUpdateCheckUtc = DateTime.UtcNow;
            App.Settings.Save();
        }
        Changed?.Invoke();
        if (snapshot.Error is null && App.Settings.AssetAutoUpdate) AutoUpdate();
        return snapshot;
    }

    /// <summary>
    /// 업데이트들을 차례로 설치한다(이미 설치하는 중이면 아무것도 안 하고 빈 목록). <paramref name="owner"/>가 있으면 하나씩 업데이트와 같이 설치하고
    /// (<see cref="AppAssets.InstallRemoteAsync"/> — 실패는 그 창에 알림), 없으면(자동 업데이트) 묻거나 알리지 않는다(<see cref="AppAssets.InstallRemoteQuietlyAsync"/>).
    /// <paramref name="progress"/>는 (몇 번째, 그 패키지의 내려받기 0~1). 취소하면 남은 것은 두고 멈춘다. 설치한 새 버전들을 돌려준다.
    /// </summary>
    public static async Task<IReadOnlyList<RemoteCatalogEntry>> InstallAsync(IReadOnlyList<RemoteUpdate> updates, Visual? owner, Action<int, double>? progress,
        CancellationToken cancellationToken)
    {
        if (Installing || updates.Count == 0) return [];
        Installing = true;
        Changed?.Invoke();
        var done = new List<RemoteCatalogEntry>();
        try
        {
            for (int k = 0; k < updates.Count && !cancellationToken.IsCancellationRequested; k++)
            {
                var remote = updates[k].Remote;
                int index = k;
                progress?.Invoke(index, 0);
                bool installed = owner is not null
                    ? await AppAssets.InstallRemoteAsync(owner, remote, progress is null ? null : new Progress<double>(f => progress(index, f)), cancellationToken) is not null
                    : await AppAssets.InstallRemoteQuietlyAsync(remote, cancellationToken);
                if (installed) done.Add(remote);
            }
        }
        finally
        {
            Installing = false;
            Changed?.Invoke();
        }
        return done;
    }

    /// <summary>자동 업데이트: 설치할 것(고치지 않은 에셋)을 묻지 않고 설치하고, 설치한 것을 메인 창 상태 줄과 앱 알림으로 알린다.</summary>
    private static async void AutoUpdate()
    {
        var install = Plan().Install;
        if (Installing || install.Count == 0) return;
        var done = await InstallAsync(install, owner: null, progress: null, CancellationToken.None);
        if (done.Count == 0 || MainForm.Current is not { } main) return;
        string message = string.Format(CultureInfo.CurrentCulture, UiStrings.Assets_AutoUpdated,
            string.Join(", ", done.Select(remote => remote.DisplayName + " " + remote.Version)));
        main.ShowMessage(message);
        AppNotifications.Show(main, UiStrings.Assets_Title, message);
    }
}
