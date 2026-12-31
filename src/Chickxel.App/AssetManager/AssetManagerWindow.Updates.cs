using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;

namespace Chickxel.App;

/// <summary>
/// 에셋 관리자의 상점 업데이트(<see cref="StoreUpdates"/>): 목록 위 업데이트 줄(찾은 업데이트 수 · 모두 업데이트 · 자동 업데이트 · 지금 확인), 새 버전이 있는 줄의 표시,
/// 상세의 업데이트 칸(설치됨 → 새 버전, 업데이트 단추). 목록은 받아 둔 것을 쓰고 하루 한 번만 저절로 새로 받는다(지금 확인은 바로).
/// 모두 업데이트는 고친 에셋·이 앱에서 설치할 수 없는 새 버전을 건너뛰고(<see cref="AssetUpdatePlan"/>), 하나씩 업데이트는 고친 에셋도 바꾼다(상세에 알림).
/// 내려받는 동안 그 자리에 진행 막대와 취소 단추를 둔다(SHA-256이 맞을 때만 저장소에 설치). 상점 목록은 앱 안에서 보이지 않고 홈페이지에서 둘러본다(<see cref="StoreWebsiteUrl"/>).
/// </summary>
public sealed partial class AssetManagerWindow
{
    private readonly CancellationTokenSource _closing = new();
    /// <summary>이 창이 하는 설치(하나씩 업데이트 또는 모두 업데이트 — 취소 단추가 이것을 취소)와 하나씩 업데이트하는 패키지 ID, 그 진행.</summary>
    private CancellationTokenSource? _download;
    private string? _downloadId;
    private double _downloadFraction;
    private DownloadProgressRow? _downloadRow;
    /// <summary>모두 업데이트하는 중(업데이트 줄에 진행 막대) · 그 결과 글(다음 확인·모두 업데이트까지 상태 글 앞에 둠).</summary>
    private bool _updatingAll;
    private string? _updateResult;

    private readonly Border _updateBar = new()
    {
        Background = AppTheme.InputBrush,
        BorderBrush = AppTheme.BorderBrush,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(4),
        Padding = new Thickness(8, 4),
        Margin = new Thickness(0, 0, 0, 6),
    };
    private readonly TextBlock _updateStatus = new()
    {
        Foreground = AppTheme.DimTextBrush,
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
        MaxWidth = 520,
    };
    private readonly ProgressBar _updateProgress = new()
    {
        Minimum = 0, Maximum = 1, Width = 160, Height = 4, MinHeight = 4, Foreground = AppTheme.AccentBrush, VerticalAlignment = VerticalAlignment.Center,
    };
    private Button _updateAll = null!, _checkNow = null!;
    private Control _updateProgressRow = null!;

    private static ListBox NewList()
    {
        var list = new ListBox
        {
            SelectionMode = SelectionMode.Single,
            Background = AppTheme.InputBrush,
            Foreground = AppTheme.TextBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        return list;
    }

    private static ScrollViewer DetailScroller(Control content)
    {
        var right = new ScrollViewer
        {
            Content = content,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(12, 0, 0, 0),
            Padding = new Thickness(0, 0, 8, 0),
        };
        Grid.SetColumn(right, 1);
        return right;
    }

    private static SemVersion? AppVersion => AppAssets.Options.AppVersion;

    /// <summary>대상 도움말(F1)의 에셋 관리자 가이드 쪽.</summary>
    private const string HelpPage = "screen-asset-manager";

    /// <summary>상점 둘러보기: 홈페이지의 에셋 목록 쪽(종류 거르기의 탭 — 효과·그라데이션·모양 펜 세트 <c>?kind=shape-set</c>·브러시·VFX).</summary>
    private Uri StoreWebsiteUrl() => AppCommunity.Client.PackagesPageUrl(_filter.SelectedIndex switch
    {
        1 => "gradient",
        2 => AssetKinds.ShapeSet,
        3 => AssetKinds.Brush,
        4 => AssetKinds.Vfx,
        _ => "effect",
    });

    /// <summary>업데이트 줄: 왼쪽에 상태 글(찾은 업데이트 · 확인 중 · 최신 · 받지 못함)과 모두 업데이트(하는 동안 진행 막대·취소), 오른쪽에 자동 업데이트와 지금 확인.</summary>
    private Control UpdateBar()
    {
        _updateAll = LayerEffectsDialog.AccentButton(VectorIcon.Download, UiStrings.EffectUpdates_UpdateAll, UpdateAll);
        var cancel = Ui.IconButton(VectorIcon.X, UiStrings.Assets_CancelDownload, (_, _) => _download?.Cancel());
        _updateProgressRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, IsVisible = false, Children = { _updateProgress, cancel } };
        var autoUpdate = Ui.Check(UiStrings.Assets_AutoUpdate, App.Settings.AssetAutoUpdate).Tip(UiStrings.Assets_AutoUpdateTip);
        autoUpdate.VerticalAlignment = VerticalAlignment.Center;
        autoUpdate.IsCheckedChanged += (_, _) =>
        {
            App.Settings.AssetAutoUpdate = autoUpdate.On();
            App.Settings.Save();
        };
        _checkNow = Ui.ActionButton(VectorIcon.Refresh, UiStrings.Assets_CheckUpdates, (_, _) => CheckNow()).Tip(UiStrings.Assets_CheckUpdatesTip);
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { autoUpdate, _checkNow } };
        DockPanel.SetDock(right, Dock.Right);
        var icon = Ui.Icon(VectorIcon.Download, 14);
        icon.VerticalAlignment = VerticalAlignment.Center;
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { icon, _updateStatus, _updateAll, _updateProgressRow } };
        _updateBar.Child = new DockPanel { Children = { right, left } };
        return _updateBar.HelpAt("screen-asset-manager-store", anchor: "Update all skips assets you changed");
    }

    /// <summary>업데이트 줄을 지금 상태(알고 있는 목록, 확인·설치 중, 이 창의 설치)에 맞춘다. 모두 업데이트하는 동안 상태 글은 진행이 쓴다.</summary>
    private void RefreshUpdates()
    {
        var plan = StoreUpdates.Plan();
        _updateAll.IsVisible = plan.Install.Count > 0 && !_updatingAll;
        _updateAll.IsEnabled = _download is null && !StoreUpdates.Installing;
        _updateProgressRow.IsVisible = _updatingAll;
        _checkNow.IsEnabled = !StoreUpdates.Checking && !_updatingAll;
        _updateBar.BorderBrush = plan.Count > 0 ? AppTheme.AccentBrush : AppTheme.BorderBrush;
        if (_updatingAll) return;
        var parts = new List<string>(4);
        if (_updateResult is { } result) parts.Add(result);
        bool warning = false;
        if (StoreUpdates.Checking) parts.Add(UiStrings.EffectUpdates_Checking);
        else
        {
            if (plan.Count > 0)
            {
                parts.Add(F(UiStrings.EffectUpdates_Found, plan.Count));
                if (plan.Modified.Count > 0) parts.Add(F(UiStrings.Assets_UpdateSkipsModified, plan.Modified.Count));
                if (plan.Incompatible.Count > 0) parts.Add(F(UiStrings.EffectUpdates_NeedsNewerApp, plan.Incompatible.Count));
            }
            if (StoreUpdates.Snapshot.Error is { } error)
            {
                parts.Add(F(UiStrings.EffectUpdates_FetchFailed, error.Message));
                warning = plan.Count == 0;
            }
            else if (plan.Count == 0 && StoreUpdates.LastCheckUtc != default)
                parts.Add(UiStrings.Assets_NoUpdates + " · " + F(UiStrings.Assets_LastChecked,
                    StoreUpdates.LastCheckUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)));
        }
        _updateStatus.Text = string.Join(" ", parts);
        _updateStatus.Foreground = warning ? AppTheme.WarningBrush : AppTheme.DimTextBrush;
        ToolTip.SetTip(_updateStatus, _updateStatus.Text.Length > 0 ? _updateStatus.Text : null);
    }

    /// <summary>지금 확인: 하루 한 번 제한과 관계없이 온라인 목록을 받는다(끝나면 <see cref="StoreUpdates.Changed"/>로 다시 그림).</summary>
    private async void CheckNow()
    {
        _updateResult = null;
        try
        {
            await StoreUpdates.CheckAsync(force: true, _closing.Token);
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>
    /// 모두 업데이트: 설치할 것(<see cref="AssetUpdatePlan.Install"/> — 고친 에셋·설치할 수 없는 새 버전은 건너뜀)을 차례로 설치한다. 업데이트 줄에 전체 진행 막대와
    /// 취소 단추를 두고, 취소하면 남은 것은 두고 멈춘다. 끝나면 몇 개를 업데이트했는지 상태 글 앞에 적는다.
    /// </summary>
    private async void UpdateAll()
    {
        if (_download is not null || StoreUpdates.Installing) return;
        var updates = StoreUpdates.Plan().Install;
        if (updates.Count == 0) return;
        var cancel = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
        _download = cancel;
        _updatingAll = true;
        _updateResult = null;
        _updateProgress.Value = 0;
        _updateStatus.Foreground = AppTheme.DimTextBrush;
        RefreshUpdates();
        ShowDetail();
        IReadOnlyList<RemoteCatalogEntry> done = [];
        try
        {
            done = await StoreUpdates.InstallAsync(updates, this, (index, fraction) =>
            {
                if (!_updatingAll) return;
                _updateProgress.Value = (index + fraction) / updates.Count;
                _updateStatus.Text = F(UiStrings.EffectUpdates_Updating, index + 1, updates.Count, updates[index].Remote.DisplayName);
            }, cancel.Token);
        }
        finally
        {
            _download = null;
            _updatingAll = false;
            cancel.Dispose();
        }
        if (_closing.IsCancellationRequested) return;
        _updateResult = F(UiStrings.EffectUpdates_Done, done.Count);
        RefreshUpdates();
        ShowDetail();
    }

    /// <summary>목록 줄의 새 버전 표시(강조색 내려받기 아이콘 + "새 버전 X").</summary>
    private static Control UpdateBadge(RemoteCatalogEntry newer)
    {
        var icon = Ui.Icon(VectorIcon.Download, 11);
        icon.Foreground = AppTheme.AccentBrush;
        icon.VerticalAlignment = VerticalAlignment.Center;
        var text = Dim(F(UiStrings.Assets_UpdateAvailable, newer.Version));
        text.Foreground = AppTheme.AccentBrush;
        return new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(0, 2, 0, 0), Children = { icon, text } };
    }

    /// <summary>
    /// 상세의 업데이트 칸(그 에셋이 온 상점 패키지에 새 버전이 있을 때만): 설치됨 → 새 버전, 설치할 수 없으면 그 까닭, 고친 에셋이면 업데이트하면 고친 내용이 바뀐다는 알림,
    /// 업데이트 단추(내려받는 동안 진행 막대·취소).
    /// </summary>
    private void AddUpdateSection(AssetEntry entry)
    {
        if (entry.Store is not { } store || StoreUpdates.NewerFor(entry) is not { } newer) return;
        var section = new StackPanel { Spacing = 4 };
        section.Children.Add(new TextBlock
        {
            Text = F(UiStrings.Assets_UpdateRow, store.Version, newer.Version), Foreground = AppTheme.AccentBrush, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap,
        });
        string? reason = newer.IncompatibleReason(AppVersion);
        string? note = reason is not null ? F(UiStrings.Assets_Incompatible, reason) : entry.Modified ? UiStrings.Assets_UpdateReplacesChanges : null;
        if (note is not null) section.Children.Add(new TextBlock { Text = note, Foreground = AppTheme.WarningBrush, TextWrapping = TextWrapping.Wrap });
        if (_downloadId == newer.Id) section.Children.Add(DownloadRow());
        else
        {
            var update = Ui.Button(VectorIcon.Download, F(UiStrings.Assets_UpdateTo, newer.Version), (_, _) => InstallUpdate(newer));
            update.IsEnabled = reason is null && _download is null && !StoreUpdates.Installing;
            update.HorizontalAlignment = HorizontalAlignment.Left;
            section.Children.Add(update);
        }
        _detail.Children.Add(section.HelpAt("screen-asset-manager-store", anchor: "downloads the online list and checks right away"));
    }

    /// <summary>진행 막대 + 퍼센트 + 취소 단추(하나씩 업데이트하는 동안 상세에 보임).</summary>
    private Control DownloadRow()
    {
        _downloadRow = new DownloadProgressRow(_downloadFraction, () => _download?.Cancel());
        return _downloadRow.HelpAt("screen-asset-manager-store", anchor: "Clicking Install shows a progress bar");
    }

    private void ReportDownload(double fraction)
    {
        _downloadFraction = fraction;
        _downloadRow?.Report(fraction);
    }

    /// <summary>
    /// 하나씩 업데이트: 새 버전 패키지를 내려받아(SHA-256 확인) 저장소에 넣는다(<see cref="AppAssets.InstallRemoteAsync"/> — 연결된 에셋은 고친 내용도 바꿈).
    /// 내려받는 동안 상세에 진행 막대와 취소 단추를 보이고, 넣으면 처음 들어간 에셋을 고른다.
    /// </summary>
    private async void InstallUpdate(RemoteCatalogEntry entry)
    {
        if (_download is not null || StoreUpdates.Installing) return;
        if (entry.IncompatibleReason(AppVersion) is { } reason)
        {
            Ui.Warn(this, reason, UiStrings.Assets_Title);
            return;
        }
        var cancel = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
        _download = cancel;
        _downloadId = entry.Id;
        _downloadFraction = 0;
        ShowDetail();
        RefreshUpdates();
        try
        {
            if (await AppAssets.InstallRemoteAsync(this, entry, new Progress<double>(ReportDownload), cancel.Token) is [var first, ..])
                _selectKey = AssetKey(first.Id);
        }
        finally
        {
            _download = null;
            _downloadId = null;
            _downloadRow = null;
            cancel.Dispose();
        }
        if (_closing.IsCancellationRequested) return;
        Refresh();
        RefreshUpdates();
    }

    /// <summary>에셋 <paramref name="assetId"/>를 고른다(검색은 비우고 종류 칸은 그 에셋의 종류로).</summary>
    private void SelectAsset(string assetId)
    {
        _selectKey = AssetKey(assetId);
        _search.Text = "";
        if (AppAssets.Catalog.Find(assetId) is { } entry) _filter.SelectedIndex = FilterIndex(entry.Kind);
        Refresh();
    }
}
