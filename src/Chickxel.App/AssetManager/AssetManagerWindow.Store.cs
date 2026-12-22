using System.Globalization;
using Avalonia.VisualTree;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;

namespace Chickxel.App;

/// <summary>
/// 에셋 관리자의 상점·업데이트 탭(계획 4단계): 온라인 카탈로그(<see cref="AppAssets.Remote"/>)를 처음 그 탭을 열 때 받는다.
/// 받기 전에는 마지막으로 받은 목록(cache)을 먼저 보이고, 받지 못하면 그 목록과 까닭을 보인다(설치한 에셋은 그대로 쓸 수 있음).
/// 검색·종류·태그 거르기는 메모리 목록에서 하고, 미리보기는 상세에 보일 때만 받는다. 설치·업데이트는 사용자가 누를 때만 하고,
/// 내려받는 동안 그 자리에 진행 막대와 취소 단추를 둔다(SHA-256이 맞을 때만 저장소에 설치).
/// </summary>
public sealed partial class AssetManagerWindow
{
    private readonly ListBox _remoteList = NewList();
    private readonly StackPanel _remoteDetail = new() { Spacing = 6 };
    private readonly TabStrip _remoteFilter = new(TabStripKind.Segmented, UiStrings.Assets_FilterEffects, UiStrings.Assets_FilterGradients, UiStrings.Assets_FilterShapeSets,
        UiStrings.Assets_FilterBrushes);
    private readonly TextBox _remoteSearch = new() { Width = 180, Watermark = UiStrings.Assets_Search };
    private readonly ComboBox _tagFilter = new() { MinWidth = 130 };
    private readonly TextBlock _remoteStatus = StatusText(), _updatesStatus = StatusText();
    private readonly StackPanel _updatesList = new() { Spacing = 8 };
    private readonly CancellationTokenSource _closing = new();
    /// <summary>내려받는 동안 보이는 진행 막대들(상세와 업데이트 탭에 하나씩 있을 수 있음).</summary>
    private readonly List<(ProgressBar Bar, TextBlock Text)> _downloadViews = [];
    private TabItem? _updatesTab;
    private RemoteCatalogSnapshot _snapshot = RemoteCatalogSnapshot.Empty(null);
    private bool _remoteStarted, _remoteLoading, _remoteRefreshing;
    private string? _remoteSelectId;
    /// <summary>홈페이지 링크로 고를 패키지: 목록을 다 받을 때까지 고르려 한다(그 사이 사용자가 고르면 버림).</summary>
    private string? _wantedPackageId;
    /// <summary>링크로 고르려 했지만 받은 목록에 없던 패키지(상태 줄에 알림).</summary>
    private string? _missingPackageId;
    private CancellationTokenSource? _download;
    private string? _downloadId;
    private double _downloadFraction;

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

    private static TextBlock StatusText() => new()
    {
        TextWrapping = TextWrapping.Wrap,
        Foreground = AppTheme.DimTextBrush,
        Margin = new Thickness(0, 0, 0, 6),
    };

    private static SemVersion? AppVersion => AppAssets.Options.AppVersion;

    /// <summary>대상 도움말(F1)의 에셋 관리자 가이드 쪽.</summary>
    private const string HelpPage = "screen-asset-manager";

    private Control StoreTab(int kindIndex)
    {
        _remoteFilter.SelectedIndex = kindIndex;
        _remoteFilter.SelectionChanged += (_, _) => Dispatcher.UIThread.Post(RefreshRemote);
        _remoteSearch.TextChanged += (_, _) => RefreshRemote();
        _tagFilter.SelectionChanged += (_, _) =>
        {
            if (!_remoteRefreshing) RefreshRemote();
        };
        var refresh = Ui.Button(VectorIcon.Refresh, UiStrings.Assets_Refresh, (_, _) => LoadRemote());
        var website = Ui.Button(VectorIcon.ExternalLink, UiStrings.Assets_OpenWebsite, (_, _) => AppCommunity.Open(this, StoreWebsiteUrl()))
            .Tip(UiStrings.Assets_OpenWebsiteTip);
        var toolbar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 6) };
        toolbar.Children.AddRange([_remoteFilter, _remoteSearch, _tagFilter, refresh, website]);
        foreach (var child in toolbar.Children)
        {
            child.Margin = new Thickness(0, 0, 8, 0);
            child.HelpAt("screen-asset-manager-store", anchor: "The online list is downloaded");
        }

        _remoteList.SelectionChanged += (_, _) =>
        {
            if (_remoteRefreshing) return;
            _remoteSelectId = SelectedRemote?.Id;
            _wantedPackageId = null;
            if (_missingPackageId is not null)
            {
                _missingPackageId = null;
                UpdateStatus(_remoteStatus);
            }
            ShowRemoteDetail();
        };
        _remoteList.HelpAt("screen-asset-manager-store", anchor: "Each row shows the name");
        var split = new Grid { ColumnDefinitions = new ColumnDefinitions("340,*"), Children = { _remoteList, DetailScroller(_remoteDetail).HelpAt("screen-asset-manager-store", anchor: "Preview image, short description") } };
        var panel = new DockPanel().HelpAt("screen-asset-manager-store", anchor: "Store tab");
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(_remoteStatus, Dock.Top);
        panel.Children.AddRange([toolbar, _remoteStatus, split]);
        return panel;
    }

    /// <summary>홈페이지의 에셋 목록 쪽(상점 종류 거르기의 탭 — 효과·그라데이션·모양 펜 세트 <c>?kind=shape-set</c>).</summary>
    private Uri StoreWebsiteUrl() => AppCommunity.Client.PackagesPageUrl(_remoteFilter.SelectedIndex switch
    {
        1 => "gradient",
        2 => AssetKinds.ShapeSet,
        3 => AssetKinds.Brush,
        _ => "effect",
    });

    private Control UpdatesTab()
    {
        var check = Ui.Button(VectorIcon.Refresh, UiStrings.Assets_CheckUpdates, (_, _) => LoadRemote()).HelpAt("screen-asset-manager-store", anchor: "Check for updates downloads");
        var note = new TextBlock { Text = UiStrings.Assets_UpdatesNote, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.DimTextBrush, Margin = new Thickness(0, 0, 0, 6) };
        var top = new StackPanel { Margin = new Thickness(0, 8, 0, 0), Children = { check, note, _updatesStatus } };
        check.HorizontalAlignment = HorizontalAlignment.Left;
        check.Margin = new Thickness(0, 0, 0, 8);
        var scroll = new ScrollViewer { Content = _updatesList, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var panel = new DockPanel().HelpAt("screen-asset-manager-store", anchor: "Updates tab");
        DockPanel.SetDock(top, Dock.Top);
        panel.Children.AddRange([top, scroll]);
        return panel;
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

    // ───────────── 목록 받기 ─────────────

    /// <summary>
    /// 원격 목록을 받는다. 처음이면 cache 목록을 먼저 보인다. 받지 못하면 <see cref="RemoteCatalogSnapshot.Error"/>와 함께 cache 목록이 남는다.
    /// 창을 닫으면 요청을 취소한다.
    /// </summary>
    private async void LoadRemote()
    {
        if (_remoteLoading) return;
        _remoteLoading = true;
        if (!_remoteStarted)
        {
            _remoteStarted = true;
            if (AppAssets.Remote.LoadCache() is { } cached) _snapshot = cached;
        }
        RefreshRemoteViews();
        try
        {
            _snapshot = await AppAssets.Remote.FetchCatalogAsync(_closing.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            _remoteLoading = false;
        }
        RefreshRemoteViews();
    }

    private void RefreshRemoteViews()
    {
        if (_closing.IsCancellationRequested) return;
        RefreshRemote();
        RefreshUpdates();
    }

    /// <summary>목록 상태 글: 받는 중, 받은 시각, 또는 연결 실패와 보이는 목록이 언제 것인지. 링크로 연 패키지가 목록에 없으면 그 알림.</summary>
    private void UpdateStatus(TextBlock status)
    {
        status.Foreground = AppTheme.DimTextBrush;
        if (_remoteLoading) status.Text = UiStrings.Assets_RemoteLoading;
        else if (_snapshot.Error is { } error)
        {
            status.Foreground = AppTheme.WarningBrush;
            status.Text = _snapshot.Packages.Count > 0
                ? F(UiStrings.Assets_RemoteOffline, FetchedText(), error.Message)
                : F(UiStrings.Assets_RemoteOfflineEmpty, error.Message);
        }
        else status.Text = _remoteStarted ? F(UiStrings.Assets_RemoteStatus, _snapshot.Packages.Count, FetchedText()) : "";
        if (status == _remoteStatus && _missingPackageId is { } missing)
        {
            status.Foreground = AppTheme.WarningBrush;
            status.Text = F(UiStrings.Assets_LinkNotFound, missing) + (status.Text.Length > 0 ? "\n" + status.Text : "");
        }
    }

    /// <summary>
    /// 상점 탭에서 패키지 <paramref name="packageId"/>를 고른다(홈페이지 링크): 검색·태그를 비우고 온라인 목록을 새로 받는다
    /// (막 올린 패키지도 보이게 — 종류 칸은 찾은 패키지의 종류로 바꿈). 받은 목록에도 없으면 상태 줄에 알린다.
    /// </summary>
    private void ShowRemotePackage(string packageId)
    {
        _wantedPackageId = packageId;
        _missingPackageId = null;
        // 받기를 먼저 시작한다: 받는 동안의 다시 그리기는 아직 없다고 판단하지 않고, 받은 뒤에 고르거나 없다고 알린다.
        LoadRemote();
        _tabs.SelectedIndex = (int)AssetManagerTab.Store;
        _remoteSearch.Text = "";
        _tagFilter.SelectedIndex = 0;
        RefreshRemote();
    }

    private string FetchedText() => _snapshot.FetchedUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);

    // ───────────── 상점 ─────────────

    private RemoteCatalogEntry? SelectedRemote => (_remoteList.SelectedItem as ListBoxItem)?.Tag as RemoteCatalogEntry;

    private string[] RemoteKindFilter => FilterKinds(_remoteFilter.SelectedIndex);

    private string? TagFilter => _tagFilter.SelectedIndex > 0 ? _tagFilter.SelectedItem as string : null;

    private bool RemoteMatches(RemoteCatalogEntry entry)
    {
        if (!RemoteKindFilter.Any(entry.Kinds.ContainsKey)) return false;
        if (TagFilter is { } tag && !entry.Tags.Contains(tag)) return false;
        string query = _remoteSearch.Text?.Trim() ?? "";
        return query.Length == 0
               || entry.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
               || entry.DisplayName.Contains(query, StringComparison.CurrentCultureIgnoreCase)
               || entry.Summary.Contains(query, StringComparison.CurrentCultureIgnoreCase)
               || entry.DisplaySummary.Contains(query, StringComparison.CurrentCultureIgnoreCase)
               || entry.Author.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
               || entry.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
               || entry.Tags.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    private void RefreshRemote()
    {
        _remoteRefreshing = true;
        try
        {
            // 태그 칸: 받은 목록의 태그(고른 태그는 남긴다).
            string? tag = TagFilter;
            var tags = _snapshot.Packages.SelectMany(e => e.Tags).Distinct().Order(StringComparer.Ordinal).ToList();
            _tagFilter.ItemsSource = new[] { UiStrings.Assets_AllTags }.Concat(tags).ToArray();
            _tagFilter.SelectedIndex = tag is not null && tags.IndexOf(tag) is int index and >= 0 ? index + 1 : 0;

            // 링크로 연 패키지가 지금 종류 칸에 없으면 그 패키지의 종류 칸으로 바꾼다.
            if (_wantedPackageId is { } linked && _snapshot.Packages.FirstOrDefault(e => e.Id == linked) is { } linkedEntry && !RemoteMatches(linkedEntry))
                _remoteFilter.SelectedIndex = FilterIndex(linkedEntry.Kinds.Keys);
            _remoteList.Items.Clear();
            var shown = _snapshot.Packages.Where(RemoteMatches)
                .OrderBy(e => e.Review == RemoteReview.Official ? 0 : 1)
                .ThenBy(e => e.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach (var entry in shown)
                _remoteList.Items.Add(new ListBoxItem { Content = RemoteRow(entry), Tag = entry, HorizontalContentAlignment = HorizontalAlignment.Stretch });
            if (shown.Count == 0)
            {
                Control empty = _remoteLoading ? LoadingRow(UiStrings.Assets_RemoteLoading)
                    : Ui.Label(_snapshot.Packages.Count > 0 ? UiStrings.Assets_BrowseNoMatch : UiStrings.Assets_BrowseNothing);
                _remoteList.Items.Add(new ListBoxItem { Content = empty, IsEnabled = false });
            }
            var rows = _remoteList.Items.OfType<ListBoxItem>().Where(item => item.Tag is RemoteCatalogEntry).ToList();
            string? want = _wantedPackageId ?? _remoteSelectId;
            var wanted = rows.FirstOrDefault(item => ((RemoteCatalogEntry)item.Tag!).Id == want);
            // 링크로 연 패키지가 아직 받는 중인 목록에 없으면 다른 항목을 고르지 않고 상세 칸에 불러오는 중을 보인다
            var target = wanted ?? (_wantedPackageId is not null && _remoteLoading ? null : rows.FirstOrDefault());
            _remoteList.SelectedItem = target;
            _remoteSelectId = (target?.Tag as RemoteCatalogEntry)?.Id;
            // 링크로 연 패키지: 목록을 다 받은 뒤에도 없으면 알리고 그만 찾는다.
            if (_wantedPackageId is { } link && !_remoteLoading)
            {
                if (wanted is null) _missingPackageId = link;
                _wantedPackageId = null;
            }
            if (wanted is not null) _remoteList.ScrollIntoView(wanted);
        }
        finally { _remoteRefreshing = false; }
        UpdateStatus(_remoteStatus);
        ShowRemoteDetail();
    }

    /// <summary>들어 있는 종류만 "효과 레시피 3개, 그라데이션 8개"처럼(앱이 모르는 종류는 kind 값 그대로).</summary>
    private static string RemoteContents(RemoteCatalogEntry entry)
        => string.Join(", ", entry.Kinds.OrderBy(pair => KindOrder(pair.Key))
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => pair.Key switch
            {
                AssetKinds.EffectRecipe => F(UiStrings.Assets_ContentsRecipes, pair.Value),
                AssetKinds.Gradient => F(UiStrings.Assets_ContentsGradients, pair.Value),
                AssetKinds.EffectScript => F(UiStrings.Assets_ContentsScripts, pair.Value),
                AssetKinds.ShapeSet => F(UiStrings.Assets_ContentsShapeSets, pair.Value),
                AssetKinds.Brush => F(UiStrings.Assets_ContentsBrushes, pair.Value),
                AssetKinds.BrushTip => F(UiStrings.Assets_ContentsBrushTips, pair.Value),
                _ => F(UiStrings.Assets_ContentsOther, pair.Key, pair.Value),
            }));

    /// <summary>상점 항목이 에셋 하나인지(지금 상점은 모두 그렇다 — 여럿이면 종류마다 개수로 보인다).</summary>
    private static bool IsSingleAsset(RemoteCatalogEntry entry) => entry.Kinds.Count == 1 && entry.Kinds.First().Value == 1;

    /// <summary>상점 항목의 종류 글: 에셋 하나면 그 종류("스크립트 효과"), 여럿이면 <see cref="RemoteContents"/>.</summary>
    private static string RemoteKindText(RemoteCatalogEntry entry) => IsSingleAsset(entry) ? KindText(entry.Kinds.First().Key) : RemoteContents(entry);

    /// <summary>상점 항목의 아이콘: 에셋 하나면 그 종류 아이콘, 여럿이면 묶음(패키지) 아이콘.</summary>
    private static VectorIcon RemoteIcon(RemoteCatalogEntry entry) => IsSingleAsset(entry) ? KindIcon(entry.Kinds.First().Key) : VectorIcon.Package;

    /// <summary>이 상점 패키지에서 받은(또는 그 ID로 올린) 첫 에셋(없으면 null).</summary>
    private static AssetEntry? InstalledFrom(RemoteCatalogEntry entry) => AppAssets.Catalog.FromPackage(entry.Id).FirstOrDefault();

    /// <summary>설치 상태 한 줄: 설치 안 됨(null), 같은 버전 설치됨, 새 버전 있음, 설치할 수 없음.</summary>
    private static (string Text, IBrush Brush)? RemoteState(RemoteCatalogEntry entry)
    {
        if (entry.IncompatibleReason(AppVersion) is not null) return (UiStrings.Assets_CannotInstall, AppTheme.WarningBrush);
        if (InstalledFrom(entry)?.Store is not { } installed) return null;
        return entry.SemanticVersion > installed.SemanticVersion
            ? (F(UiStrings.Assets_UpdateAvailable, entry.Version), AppTheme.AccentBrush)
            : (F(UiStrings.Assets_InstalledVersion, installed.Version), AppTheme.DimTextBrush);
    }

    private static Control RemoteRow(RemoteCatalogEntry entry)
    {
        var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        name.Children.Add(Ui.Icon(RemoteIcon(entry), 14));
        name.Children.Add(Ui.Label(entry.DisplayName, bold: true));
        var by = IdentityBadge.Author(entry.Author, 16, dim: true, fontSize: AppTheme.SmallFontSize,
            caption: string.Join(" · ", entry.Version, RemoteKindText(entry)), level: entry.AuthorLevel, rewards: entry.AuthorRewards);
        var panel = new StackPanel { Children = { name, by } };
        if (RemoteState(entry) is { } state)
        {
            var line = Dim(state.Text);
            line.Foreground = state.Brush;
            panel.Children.Add(line);
        }
        return panel;
    }

    /// <summary>도는 로딩 아이콘과 글 한 줄(목록 칸 — 받는 동안).</summary>
    private static Control LoadingRow(string text) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        Children = { new BusySpinner(14) { VerticalAlignment = VerticalAlignment.Center }, Ui.Label(text) },
    };

    private void ShowRemoteDetail()
    {
        _remoteDetail.Children.Clear();
        if (SelectedRemote is not { } entry)
        {
            // 받는 중이면(홈페이지 링크로 열었으면 그 패키지를) 불러오는 중이라고 보인다
            if (_remoteLoading)
            {
                var busy = BusySpinner.Busy(_wantedPackageId is { } id ? F(UiStrings.Assets_LinkLoading, id) : UiStrings.Assets_RemoteLoading);
                busy.Margin = new Thickness(0, 80, 0, 0);
                _remoteDetail.Children.Add(busy);
            }
            else _remoteDetail.Children.Add(Dim(UiStrings.Assets_SelectHint));
            return;
        }
        _remoteDetail.Children.Add(TitleText(entry.DisplayName));
        if (entry.Preview is not null) _remoteDetail.Children.Add(new RemotePreviewView(entry));
        _remoteDetail.Children.Add(new TextBlock { Text = entry.DisplaySummary, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.TextBrush });
        var installed = InstalledFrom(entry)?.Store;
        _remoteDetail.Children.Add(FactsGrid(
            (UiStrings.Assets_Id, entry.Id),
            (UiStrings.Assets_Version, entry.Version),
            (UiStrings.Assets_InstalledColumn, installed?.Version),
            (UiStrings.Assets_Author, IdentityBadge.Author(entry.Author, 16, level: entry.AuthorLevel, rewards: entry.AuthorRewards)),
            (UiStrings.Assets_License, entry.License),
            (IsSingleAsset(entry) ? UiStrings.Assets_Kind : UiStrings.Assets_Contents, RemoteKindText(entry)),
            (UiStrings.Assets_MinApp, entry.MinAppVersion),
            (UiStrings.Assets_Size, SizeText(entry.Package.Size)),
            (UiStrings.Assets_Published, entry.Published.ToString("d", CultureInfo.CurrentCulture)),
            (UiStrings.Assets_Updated, entry.Updated.ToString("d", CultureInfo.CurrentCulture)),
            (UiStrings.Assets_Review, entry.Review switch
            {
                RemoteReview.Official => UiStrings.Assets_ReviewOfficial,
                RemoteReview.Community => UiStrings.Assets_ReviewCommunity,
                _ => UiStrings.Assets_ReviewReviewed,
            }),
            (UiStrings.Assets_Tags, string.Join(", ", entry.Tags))));
        if (entry.IncompatibleReason(AppVersion) is { } reason)
            _remoteDetail.Children.Add(new TextBlock { Text = F(UiStrings.Assets_Incompatible, reason), Foreground = AppTheme.WarningBrush, TextWrapping = TextWrapping.Wrap });

        var web = entry.Author.Url is { } url ? Ui.Button(VectorIcon.ExternalLink, UiStrings.Assets_WebPage, (_, _) => Updater.OpenUrl(this, url)).Tip(url) : null;
        if (_downloadId == entry.Id)
        {
            _remoteDetail.Children.Add(DownloadRow());
            _remoteDetail.Children.Add(ActionPanel(web));
            return;
        }
        Control? main;
        if (installed is null) main = InstallButton(entry, VectorIcon.Download, UiStrings.Assets_Install);
        else if (entry.SemanticVersion > installed.SemanticVersion)
            main = InstallButton(entry, VectorIcon.Download, F(UiStrings.Assets_UpdateTo, entry.Version));
        else main = Ui.Button(RemoteIcon(entry), UiStrings.Assets_ShowInstalled, (_, _) => ShowInstalled(entry));
        _remoteDetail.Children.Add(ActionPanel(main, web));
    }

    private Button InstallButton(RemoteCatalogEntry entry, VectorIcon icon, string text)
    {
        var button = Ui.Button(icon, text, (_, _) => InstallRemote(entry));
        button.IsEnabled = _download is null && entry.IncompatibleReason(AppVersion) is null;
        return button;
    }

    private static string SizeText(long bytes)
        => bytes < 1024 ? F(UiStrings.Assets_SizeBytes, bytes) : F(UiStrings.Assets_SizeKilobytes, Math.Ceiling(bytes / 1024.0));

    /// <summary>설치됨 탭에서 이 상점 패키지에서 받은 첫 에셋을 고른다(검색은 비우고 종류 칸은 그 에셋의 종류로).</summary>
    private void ShowInstalled(RemoteCatalogEntry entry)
    {
        if (InstalledFrom(entry) is { } installed)
        {
            _selectKey = AssetKey(installed.Id);
            _filter.SelectedIndex = FilterIndex(installed.Kind);
        }
        _search.Text = "";
        if (_tabs is not null) _tabs.SelectedIndex = 0;
        Refresh();
    }

    // ───────────── 업데이트 ─────────────

    private void RefreshUpdates()
    {
        _updatesList.Children.Clear();
        UpdateStatus(_updatesStatus);
        var updates = RemoteAssetClient.FindUpdates(AppAssets.Catalog, _snapshot.Packages);
        if (_updatesTab is not null)
            _updatesTab.Header = updates.Count > 0 ? F(UiStrings.Assets_TabUpdatesCount, updates.Count) : UiStrings.Assets_TabUpdates;
        if (updates.Count == 0)
        {
            if (!_remoteLoading && _snapshot.Error is null && _remoteStarted) _updatesList.Children.Add(Dim(UiStrings.Assets_NoUpdates));
            return;
        }
        foreach (var update in updates)
        {
            var remote = update.Remote;
            var info = new StackPanel { Spacing = 2 };
            var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { Ui.Icon(RemoteIcon(remote), 14), Ui.Label(remote.DisplayName, bold: true) } };
            info.Children.Add(name);
            info.Children.Add(Dim(F(UiStrings.Assets_UpdateRow, update.Installed.Store!.Version, remote.Version)));
            info.Children.Add(new TextBlock { Text = remote.DisplaySummary, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.TextBrush });
            if (remote.IncompatibleReason(AppVersion) is { } reason)
                info.Children.Add(new TextBlock { Text = F(UiStrings.Assets_Incompatible, reason), Foreground = AppTheme.WarningBrush, TextWrapping = TextWrapping.Wrap });
            Control action = _downloadId == remote.Id ? DownloadRow() : InstallButton(remote, VectorIcon.Download, F(UiStrings.Assets_UpdateTo, remote.Version));
            action.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(action, 1);
            _updatesList.Children.Add(new Border
            {
                Background = AppTheme.InputBrush,
                BorderBrush = AppTheme.BorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 8),
                Child = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { info, action } },
            }.HelpAt("screen-asset-manager-store", anchor: "Check for updates downloads"));
        }
    }

    // ───────────── 설치·업데이트 ─────────────

    /// <summary>진행 막대 + 퍼센트 + 취소 단추(내려받는 동안 상세와 업데이트 탭에 보임).</summary>
    private Control DownloadRow()
    {
        var bar = new ProgressBar { Minimum = 0, Maximum = 1, Width = 220, MinWidth = 220, Height = 4, MinHeight = 4, Foreground = AppTheme.AccentBrush, Value = _downloadFraction };
        var text = new TextBlock { Text = DownloadText(), Foreground = AppTheme.TextBrush, VerticalAlignment = VerticalAlignment.Center };
        _downloadViews.Add((bar, text));
        var cancel = Ui.Button(VectorIcon.X, UiStrings.Assets_CancelDownload, (_, _) => _download?.Cancel());
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 4, 0, 0),
            Children = { bar, text, cancel },
        }.HelpAt("screen-asset-manager-store", anchor: "Clicking Install shows a progress bar");
    }

    private string DownloadText() => F(UiStrings.Assets_Downloading, (int)Math.Floor(_downloadFraction * 100));

    private void ReportDownload(double fraction)
    {
        _downloadFraction = fraction;
        _downloadViews.RemoveAll(view => view.Bar.GetVisualRoot() is null);
        foreach (var (bar, text) in _downloadViews)
        {
            bar.Value = fraction;
            text.Text = DownloadText();
        }
    }

    /// <summary>
    /// 패키지를 내려받아(SHA-256 확인) 에셋을 저장소에 넣는다(<see cref="AppAssets.InstallRemoteAsync"/>). 내려받는 동안 진행 막대와 취소 단추를 보이고,
    /// 넣으면 설치됨 탭에서 고를 항목을 처음 들어간 에셋으로 둔다.
    /// </summary>
    private async void InstallRemote(RemoteCatalogEntry entry)
    {
        if (_download is not null) return;
        if (entry.IncompatibleReason(AppVersion) is { } reason)
        {
            Ui.Warn(this, reason, UiStrings.Assets_Title);
            return;
        }
        var cancel = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
        _download = cancel;
        _downloadId = entry.Id;
        _downloadFraction = 0;
        RefreshRemoteViews();
        try
        {
            if (await AppAssets.InstallRemoteAsync(this, entry, new Progress<double>(ReportDownload), cancel.Token) is [var first, ..])
                _selectKey = AssetKey(first.Id);
        }
        finally
        {
            _download = null;
            _downloadId = null;
            _downloadViews.Clear();
            cancel.Dispose();
            RefreshRemoteViews();
        }
    }
}
