using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;

namespace Chickxel.App;

/// <summary>에셋 관리자의 탭(탭 칸 차례와 같음).</summary>
public enum AssetManagerTab
{
    Installed,
    Store,
    Updates,
}

/// <summary>
/// 에셋 관리자(계획 8장): 설치됨·상점·업데이트 탭. 설치됨 탭은 왼쪽에 에셋 목록(내 에셋 — <see cref="AppAssets.IsMine"/> — 과 받은 에셋),
/// 오른쪽에 고른 에셋의 상세(미리보기, 작성자, 라이선스, 상점 ID·버전, 출처)와 동작(즐겨찾기, 고치기, 복사, 내보내기, 올리기, 삭제 …)을 둔다.
/// 종류 거르기(효과·그라데이션·모양 펜)와 이름 검색은 메모리 카탈로그에서 한다. 모양 펜 거르기의 내 에셋은 모양 펜 세트 모음의 내 세트(<c>.ShapeSets</c>)다.
/// 상점·업데이트는 온라인 카탈로그(<c>.Store</c>)를 쓴다.
/// 모달이며, 효과 창·그라데이션 프리셋 창·모양 펜 세트 줄에서도 종류 거르기와 처음 탭을 정해 연다. 저장소가 바뀌면(<see cref="AppAssets.Changed"/>)
/// 또는 세트 모음이 바뀌면(<see cref="EditorContext.ShapeSetsChanged"/>) 목록을 다시 만든다.
/// </summary>
public sealed partial class AssetManagerWindow : DialogBase
{
    private readonly ListBox _list = NewList();
    private readonly StackPanel _detail = new() { Spacing = 6 };
    private readonly TabStrip _filter;
    private readonly TextBox _search;
    private readonly TabControl _tabs = new();
    private readonly Action _onChanged;
    /// <summary>다시 만든 뒤 고를 항목(<see cref="AssetKey"/>).</summary>
    private string? _selectKey;
    private bool _refreshing;

    /// <summary>목록 한 줄의 고를 키.</summary>
    private static string AssetKey(string id) => "asset:" + id;

    /// <summary>열려 있는 에셋 관리자(모달이라 하나뿐). 없으면 null — 홈페이지 링크·패키지 파일이 열려 있는 창으로 가게.</summary>
    private static AssetManagerWindow? s_current;

    /// <summary>
    /// 에셋 관리자를 연다. <paramref name="kind"/>는 처음 종류 거르기(<see cref="AssetKinds"/>, null = 고를 에셋의 종류 — 설치됨·상점 탭이 같이 씀),
    /// <paramref name="selectAssetId"/>는 처음 고를 에셋, <paramref name="tab"/>은 처음 보일 탭(상점·업데이트면 온라인 목록을 바로 받는다).
    /// </summary>
    public static void Open(Window owner, string? kind = null, string? selectAssetId = null, AssetManagerTab tab = AssetManagerTab.Installed)
    {
        AppAssets.ShowProblems(owner);
        new AssetManagerWindow(kind, selectAssetId, tab, MainOf(owner)).ShowDialog(owner);
    }

    /// <summary>
    /// 홈페이지 "Chickxel에서 열기": 상점 탭에서 온라인 목록을 새로 받아 패키지 <paramref name="packageId"/>를 고른다(거르기·검색은 비움).
    /// 설치는 사용자가 상세의 설치 단추로 한다. 에셋 관리자가 이미 열려 있으면 그 창에서 보인다.
    /// </summary>
    public static void ShowRemotePackage(Window owner, string packageId)
    {
        if (s_current is { } open)
        {
            open.ShowRemotePackage(packageId);
            open.Activate();
            return;
        }
        AppAssets.ShowProblems(owner);
        var window = new AssetManagerWindow(null, null, AssetManagerTab.Store, MainOf(owner));
        window.ShowRemotePackage(packageId);
        window.ShowDialog(owner);
    }

    /// <summary>
    /// 패키지 파일 더블클릭: 에셋 관리자 설치됨 탭에서 <paramref name="path"/>의 에셋을 가져오고(가져오기와 같음 — <see cref="AppAssets.InstallFile"/>)
    /// 처음 들어간 에셋을 고른다. 에셋 관리자가 이미 열려 있으면 그 창에서 한다.
    /// </summary>
    public static void InstallPackageFile(Window owner, string path)
    {
        if (s_current is { } open)
        {
            open.Activate();
            open.InstallFile(path);
            return;
        }
        AppAssets.ShowProblems(owner);
        var window = new AssetManagerWindow(null, null, AssetManagerTab.Installed, MainOf(owner));
        // 창이 뜬 뒤에 가져와 묻는 창·오류 상자가 에셋 관리자 위에 뜨게 한다.
        window.Opened += (_, _) => Dispatcher.UIThread.Post(() => window.InstallFile(path));
        window.ShowDialog(owner);
    }

    private AssetManagerWindow(string? kind, string? selectAssetId, AssetManagerTab tab, MainForm? main) : base(UiStrings.Assets_Title)
    {
        s_current = this;
        _shapeCtx = main?.ShapeSetContext;
        _main = main;
        CloseOnly();
        CanResize = true;
        SizeToContent = SizeToContent.Manual;
        Width = 980;
        Height = 660;
        MinWidth = 720;
        MinHeight = 460;
        _selectKey = selectAssetId is null ? null : AssetKey(selectAssetId);

        _filter = new TabStrip(TabStripKind.Segmented, UiStrings.Assets_FilterEffects, UiStrings.Assets_FilterGradients, UiStrings.Assets_FilterShapeSets,
            UiStrings.Assets_FilterBrushes)
        {
            // 처음 종류: 준 종류, 없으면 고를 에셋의 종류, 그것도 없으면 효과.
            SelectedIndex = FilterIndex(kind ?? (selectAssetId is null ? null : AppAssets.Catalog.Find(selectAssetId)?.Kind)),
        };
        _filter.SelectionChanged += (_, _) =>
        {
            ShowToolbarFor();
            Dispatcher.UIThread.Post(Refresh);
        };
        _search = new TextBox { Width = 180, Watermark = UiStrings.Assets_Search };
        _search.TextChanged += (_, _) => Refresh();
        var import = Ui.Button(VectorIcon.Download, UiStrings.Assets_Import, (_, _) => Import()).Tip(UiStrings.Assets_ImportTip);
        var export = Ui.Button(VectorIcon.Upload, UiStrings.Assets_ExportShown, (_, _) => ExportShown()).Tip(UiStrings.Assets_ExportShownTip);
        var publish = Ui.Button(VectorIcon.Globe, UiStrings.Assets_Publish, (_, _) => PublishSelected()).Tip(UiStrings.Assets_PublishTip);
        _restoreEffects = Ui.Button(VectorIcon.Undo2, UiStrings.Assets_RestoreOfficial,
            async (sender, _) => await RestoreDefaults((Control)sender!, AssetKinds.EffectScript, UiStrings.Assets_RestoreOfficial)).Tip(UiStrings.Assets_RestoreOfficialTip);
        _restoreGradients = Ui.Button(VectorIcon.Undo2, UiStrings.Assets_RestoreGradients,
            async (sender, _) => await RestoreDefaults((Control)sender!, AssetKinds.Gradient, UiStrings.Assets_RestoreGradients)).Tip(UiStrings.Assets_RestoreGradientsTip);
        _restoreSets = Ui.Button(VectorIcon.Undo2, UiStrings.ShapePen_RestoreDefaultsTip,
            async (sender, _) => await RestoreDefaults((Control)sender!, AssetKinds.ShapeSet, UiStrings.ShapePen_RestoreDefaultsTip)).Tip(UiStrings.Assets_RestoreSetsTip);
        _newBrush = Ui.Button(VectorIcon.Plus, UiStrings.Brush_NewTip, (_, _) =>
        {
            if (_shapeCtx is { } brushCtx && BrushActions.New(this, brushCtx) is { } added) SelectBrush(added);
        });
        _restoreBrushes = Ui.Button(VectorIcon.Undo2, UiStrings.Assets_RestoreBrushes, (_, _) =>
        {
            if (_shapeCtx is { } brushCtx) Ui.Info(this, BrushActions.RestoreDefaults(brushCtx), UiStrings.Assets_RestoreBrushes);
        }).Tip(UiStrings.Brush_RestoreTip);
        _newSetFromCanvas = Ui.Button(VectorIcon.Film, UiStrings.Assets_NewSetFromCanvas, (_, _) => NewShapeSetFromCanvas()).Tip(UiStrings.Assets_NewSetFromCanvasTip);
        var toolbar = new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 6) };
        toolbar.Children.AddRange([
            _filter.HelpAt(HelpPage, anchor: "Filter by Effects"), _search.HelpAt(HelpPage, anchor: "Filter by Effects"),
            import.HelpAt(HelpPage, anchor: "Import from File"), export.HelpAt(HelpPage, anchor: "Import from File"),
            publish.HelpAt(HelpPage, anchor: "Import from File"), _restoreEffects.HelpAt(HelpPage, anchor: "Import from File"),
            _restoreGradients.HelpAt(HelpPage, anchor: "Import from File"),
            _newSetFromCanvas.HelpAt("screen-asset-manager-shapes", anchor: "New set from canvas"), _restoreSets.HelpAt("screen-asset-manager-shapes", anchor: "New set from canvas"),
            _newBrush, _restoreBrushes,
        ]);
        ShowToolbarFor();
        foreach (var child in toolbar.Children) child.Margin = new Thickness(0, 0, 8, 0);

        _list.SelectionChanged += (_, _) =>
        {
            if (_refreshing) return;
            _selectKey = Selected is { } entry ? AssetKey(entry.Id) : SelectedSet is { } set ? ShapeSetKey(set.Id)
                : SelectedBrush is { } brush ? BrushKey(brush.Id) : null;
            ShowDetail();
        };
        _list.HelpAt(HelpPage, anchor: "The list shows My assets");
        var split = new Grid { ColumnDefinitions = new ColumnDefinitions("340,*"), Children = { _list, DetailScroller(_detail).HelpAt(HelpPage, anchor: "Shows the selected asset's preview") } };
        var installed = new DockPanel().HelpAt(HelpPage, anchor: "Installed tab");
        DockPanel.SetDock(toolbar, Dock.Top);
        installed.Children.Add(toolbar);
        installed.Children.Add(split);

        // 탭 머리(①)는 탭 칸 설명으로, 탭 안은 각 탭 절로.
        _updatesTab = new TabItem { Header = UiStrings.Assets_TabUpdates, Content = UpdatesTab() }.HelpAt(HelpPage, anchor: "There are Installed");
        _tabs.Items.Add(new TabItem { Header = UiStrings.Assets_TabInstalled, Content = installed }.HelpAt(HelpPage, anchor: "There are Installed"));
        _tabs.Items.Add(new TabItem { Header = UiStrings.Assets_TabStore, Content = StoreTab(_filter.SelectedIndex) }.HelpAt(HelpPage, anchor: "There are Installed"));
        _tabs.Items.Add(_updatesTab);
        this.HelpAt(HelpPage);
        // 온라인 목록은 상점·업데이트 탭을 처음 열 때 받는다(관리자를 열기만 해서는 요청하지 않음).
        _tabs.SelectionChanged += (_, _) =>
        {
            if (_tabs.SelectedIndex > 0 && !_remoteStarted) LoadRemote();
        };
        _tabs.SelectedIndex = (int)tab;
        if (tab != AssetManagerTab.Installed && !_remoteStarted) LoadRemote();

        var root = (DockPanel)Content!;
        root.Children.Remove(Body);
        root.Children.Add(_tabs);

        _onChanged = () => Dispatcher.UIThread.Post(() =>
        {
            Refresh();
            RefreshRemoteViews();
        });
        AppAssets.Changed += _onChanged;
        EventHandler onShapeSetsChanged = (_, _) => Dispatcher.UIThread.Post(Refresh);
        if (_shapeCtx is not null)
        {
            _shapeCtx.ShapeSetsChanged += onShapeSetsChanged;
            _shapeCtx.BrushesChanged += onShapeSetsChanged;
        }
        Closed += (_, _) =>
        {
            AppAssets.Changed -= _onChanged;
            if (_shapeCtx is not null)
            {
                _shapeCtx.ShapeSetsChanged -= onShapeSetsChanged;
                _shapeCtx.BrushesChanged -= onShapeSetsChanged;
            }
            _closing.Cancel();
            if (s_current == this) s_current = null;
        };
        Refresh();
    }

    /// <summary>
    /// 기본 효과·기본 그라데이션·기본 세트 되돌리기: 그 종류의 지운 공식 패키지를 다시 넣고, 낮은 버전(고치지 않은 것)은 앱에 든 버전으로 올린다
    /// (<see cref="AppAssets.RestoreDefaultsAsync"/> — 목록은 <see cref="AppAssets.Changed"/>로 다시 만들어진다).
    /// </summary>
    private Task RestoreDefaults(Control button, string kind, string title)
        => AppAssets.RestoreDefaultsAsync(this, kind, title, button, () => _closing.IsCancellationRequested);

    private AssetEntry? Selected => (_list.SelectedItem as ListBoxItem)?.Tag as AssetEntry;

    /// <summary>종류 거르기 칸 번호의 에셋 종류: 0 = 효과(효과 레시피와 스크립트 효과), 1 = 그라데이션, 2 = 모양 펜 세트, 3 = 브러시. 상점 탭도 같은 칸을 쓴다.</summary>
    private static string[] FilterKinds(int index) => index switch
    {
        1 => [AssetKinds.Gradient],
        2 => [AssetKinds.ShapeSet],
        3 => [AssetKinds.Brush, AssetKinds.BrushTip],
        _ => [AssetKinds.EffectRecipe, AssetKinds.EffectScript],
    };

    /// <summary>에셋 종류가 보이는 종류 거르기 칸 번호(모르는 종류는 효과 칸).</summary>
    private static int FilterIndex(string? kind) => kind switch
    {
        AssetKinds.Gradient => 1,
        AssetKinds.ShapeSet => 2,
        AssetKinds.Brush or AssetKinds.BrushTip => 3,
        _ => 0,
    };

    /// <summary>패키지가 보이는 종류 거르기 칸 번호(처음 나오는 효과·그라데이션·모양 펜 세트 에셋 기준).</summary>
    private static int FilterIndex(IEnumerable<string> kinds)
        => FilterIndex(kinds.FirstOrDefault(k => k is AssetKinds.Gradient or AssetKinds.EffectRecipe or AssetKinds.EffectScript or AssetKinds.ShapeSet
            or AssetKinds.Brush or AssetKinds.BrushTip));

    private string[] KindFilter => FilterKinds(_filter.SelectedIndex);

    /// <summary>종류 거르기에 맞고 검색어가 이름(보이는 이름·원래 이름), 작성자 이름, 상점 목록 이름 중 하나에 들었는지.</summary>
    private bool Matches(AssetEntry entry)
    {
        if (!KindFilter.Contains(entry.Kind)) return false;
        string query = _search.Text?.Trim() ?? "";
        return query.Length == 0 || entry.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                                 || entry.DisplayName.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                                 || (entry.Author?.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ?? false)
                                 || (entry.Store?.DisplayName.Contains(query, StringComparison.CurrentCultureIgnoreCase) ?? false);
    }

    /// <summary>목록에 보이는 에셋(거르기·검색에 맞는 것, 저장소 순서).</summary>
    private List<AssetEntry> Shown() => AppAssets.Catalog.All.Where(Matches).ToList();

    /// <summary>
    /// 카탈로그에서 목록(내 에셋, 받은 에셋)을 다시 만들고 <see cref="_selectKey"/>를 고른다(없으면 첫 항목).
    /// 모양 펜 거르기는 <see cref="AddShapeSetRows"/>(내 에셋 = 세트 모음의 내 세트).
    /// </summary>
    private void Refresh()
    {
        string? handle = AppAssets.MyHandle;
        _refreshing = true;
        try
        {
            _list.Items.Clear();
            var shown = Shown();
            if (IsShapeSetFilter) AddShapeSetRows(shown);
            else if (IsBrushFilter) AddBrushRows(shown);
            else
                // 내 것·받은 것을 나누지 않는다(내 것이 먼저) — 기본으로 넣은 공식 에셋도 받아 둔 에셋일 뿐
                foreach (var entry in shown.Where(entry => entry.IsOwnedBy(handle)).Concat(shown.Where(entry => !entry.IsOwnedBy(handle))))
                    AddRow(entry, AssetRow(entry, mine: entry.IsOwnedBy(handle)));
            if (_list.Items.Count == 0)
                _list.Items.Add(new ListBoxItem { Content = Ui.Label(UiStrings.Assets_EmptyInstalled), IsEnabled = false });

            var rows = _list.Items.OfType<ListBoxItem>().Where(item => item.Tag is AssetEntry or StampSet or Chickxel.Core.Edit.BrushPreset).ToList();
            var target = rows.FirstOrDefault(item => RowKey(item) == _selectKey) ?? rows.FirstOrDefault();
            _list.SelectedItem = target;
            _selectKey = target is null ? null : RowKey(target);
        }
        finally { _refreshing = false; }
        ShowDetail();
        if (_list.SelectedItem is { } selectedItem) _list.ScrollIntoView(selectedItem);
    }

    /// <summary>목록 줄의 고를 키(에셋 = <see cref="AssetKey"/>, 내 모양 펜 세트 = <see cref="ShapeSetKey"/>).</summary>
    private static string? RowKey(ListBoxItem item) => item.Tag switch
    {
        AssetEntry entry => AssetKey(entry.Id),
        StampSet set => ShapeSetKey(set.Id),
        Chickxel.Core.Edit.BrushPreset brush => BrushKey(brush.Id),
        _ => null,
    };

    private void AddRow(AssetEntry entry, Control content)
        => _list.Items.Add(new ListBoxItem { Content = content, Tag = entry, HorizontalContentAlignment = HorizontalAlignment.Stretch });

    private static TextBlock Dim(string text) => new()
    {
        Text = text,
        Foreground = AppTheme.DimTextBrush,
        FontSize = AppTheme.SmallFontSize,
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    /// <summary>
    /// 에셋 줄: 즐겨찾기 별, 종류 아이콘, 이름(그라데이션은 띠). 아래에는 작성자 배지(받은 에셋만 프로필 그림)와
    /// 받은 에셋의 상점 버전 또는 올린 내 에셋의 버전·고침 상태, 들어온 길(상점·기본 설치·파일 — <see cref="AppAssets.SourceTag"/>)을 보인다.
    /// </summary>
    private static Control AssetRow(AssetEntry entry, bool mine)
    {
        var icons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        if (entry.Favorite) icons.Children.Add(Ui.Icon(VectorIcon.Star, 12, filled: true));
        icons.Children.Add(entry.ShapeSet is { } shapeSet
            ? new ToolOptionsPanel.StampView { Image = shapeSet.Shapes.FirstOrDefault(), Width = 16, Height = 16 }
            : entry.BrushTip is { } tip
                ? new ToolOptionsPanel.StampView { Image = tip.Image, Width = 16, Height = 16 }
                : Ui.Icon(KindIcon(entry.Kind), 13));
        var name = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,6,*") };
        name.Children.Add(icons);
        var title = new TextBlock { Text = entry.DisplayName, Foreground = AppTheme.TextBrush, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(title, 2);
        name.Children.Add(title);
        var panel = new StackPanel { Children = { name } };
        if (entry.Gradient is { } gradient)
            panel.Children.Add(new GradientSwatch { Preset = gradient, Height = 10, Margin = new Thickness(0, 3, 0, 1) });
        string authorName = entry.Author?.Name ?? (entry.Store is null ? UiStrings.Assets_SourceLocal : "");
        string? shapeCount = entry.ShapeSet is { } set ? F(UiStrings.Assets_ShapeCount, set.Shapes.Count) : null;
        string?[] parts = mine
            ? [shapeCount, entry.Store is { } store ? F(UiStrings.Assets_PublishedVersion, store.Version) : null, entry.Modified ? UiStrings.Assets_ModifiedNote : null,
               AppAssets.SourceTag(entry.Source)]
            : [shapeCount, entry.Store?.Version, AppAssets.SourceTag(entry.Source)];
        panel.Children.Add(IdentityBadge.Author(entry.Store is not null ? entry.Author : null, 16, fallback: authorName, dim: true,
            fontSize: AppTheme.SmallFontSize, caption: string.Join(" · ", parts.Where(s => !string.IsNullOrEmpty(s)))));
        return panel;
    }

    /// <summary>에셋 종류 아이콘(그라데이션, 스크립트 효과, 모양 펜 세트, 효과 프리셋).</summary>
    internal static VectorIcon KindIcon(string kind) => kind switch
    {
        AssetKinds.Gradient => VectorIcon.SlidersHorizontal,
        AssetKinds.EffectScript => VectorIcon.Code,
        AssetKinds.ShapeSet => VectorIcon.Diamond,
        AssetKinds.Brush => VectorIcon.Brush,
        AssetKinds.BrushTip => VectorIcon.Image,
        _ => VectorIcon.Sparkles,
    };
}
