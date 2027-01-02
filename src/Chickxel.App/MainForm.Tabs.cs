using Avalonia.VisualTree;
using Chickxel.App.Localization;
using static Chickxel.App.EditorLayout;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 문서 탭과 좌우 나눔(VS Code 편집기 묶음처럼 최대 2개).
// 열린 문서(OpenDocument)마다 프로젝트 인스턴스 하나와 탭(DocumentTab) 하나 — 한 문서는 한 탭에서만 연다(이미 열린 문서를 다시 열면 그 탭으로).
// 탭은 보기 상태(확대율·위치·프레임·레이어·선택)를 기억한다.
// 편집기(EditorContext·캔버스·타임라인·미리보기·패널)는 하나: 포커스된 묶음이 고른 탭의 문서를 싣고, 캔버스는 그 묶음 칸으로 옮겨 간다.
// 다른 묶음 칸은 그 묶음이 고른 탭을 그리기만 한다(DocumentPaneView) — 누르면 그 묶음에 포커스가 간다.
public sealed partial class MainForm
{
    private enum TabDrop { None, SplitRight, OtherGroup }

    private readonly TabGroups<DocumentTab> _tabs = new();
    private readonly DocumentPane[] _panes = [new(), new()];
    private readonly Grid _paneArea = new() { Background = AppTheme.BackBrush };
    private readonly ColumnDefinition _paneCol0 = new(1, GridUnitType.Star) { MinWidth = 120 };
    private readonly ColumnDefinition _paneCol1 = new(0, GridUnitType.Pixel);
    private readonly GridSplitter _paneSplitter = Splitter(GridResizeDirection.Columns);
    /// <summary>탭을 캔버스 쪽으로 끄는 동안 놓을 자리(오른쪽 반 = 나누기, 다른 묶음 = 옮기기) 강조(<see cref="BuildPaneArea"/>가 만듦).</summary>
    private Border _tabDropHint = null!;
    private readonly TextBlock _tabDropText = new()
    {
        Foreground = AppTheme.TextBrush,
        FontWeight = FontWeight.SemiBold,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>편집기에 실린 탭(포커스된 묶음이 고른 탭). 탭이 없으면 null.</summary>
    private DocumentTab? _activeTab;
    /// <summary>캔버스 쪽으로 끄는 중인 탭(끌기를 시작할 때 잡아 둔다 — 놓기 전에 순서가 바뀌어도 같은 탭).</summary>
    private DocumentTab? _draggedTab;
    /// <summary>열린 미리보기 탭(하나만, 없으면 null — <see cref="OpenPreviewTab"/>).</summary>
    private DocumentTab? _previewTab;

    /// <summary>지금 문서(편집기에 실린 탭의 문서).</summary>
    private OpenDocument? CurrentDoc => _activeTab?.Doc;

    /// <summary>열린 문서들(탭 순서 — 한 문서는 탭 하나에서만 연다).</summary>
    private List<OpenDocument> OpenDocs => _tabs.All.Select(t => t.Doc).OfType<OpenDocument>().ToList();

    /// <summary>캔버스 자리: 묶음 칸 둘(나누지 않으면 하나)과 사이 나눔 막대, 시작 화면, 탭 끌기 강조.</summary>
    private Control BuildPaneArea()
    {
        _paneArea.ColumnDefinitions.Add(_paneCol0);
        _paneArea.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        _paneArea.ColumnDefinitions.Add(_paneCol1);
        for (int i = 0; i < _panes.Length; i++)
        {
            int g = i;
            var pane = _panes[i];
            var strip = pane.Strip;
            strip.TabPressed += index => { if (TabAt(g, index) is { } t) ActivateTab(t); };
            strip.CloseRequested += index => { if (TabAt(g, index) is { } t) Dispatcher.UIThread.Post(() => CloseTab(t)); };
            strip.NewRequested += () =>
            {
                FocusGroup(g);
                Dispatcher.UIThread.Post(() => NewProject(null));
            };
            strip.SplitRequested += () => { if (_tabs.Active(g) is { } t) MoveTabToOtherPane(t); };
            strip.Reordered += (from, to) =>
            {
                if (g >= _tabs.GroupCount) return;
                _tabs.Move(g, from, to);
                RefreshPanes();
            };
            strip.TabDragMoved += (index, e) => DragTabOver(g, index, e);
            strip.TabDragEnded += (_, e) => DropTab(e);
            strip.MenuFor = index => TabAt(g, index) is { } t ? TabMenu(t) : null;
            // 다른 묶음 칸을 누르면 그 묶음에 포커스(탭 줄은 탭을 누른 처리가 맡는다). 미리보기 탭을 보이는 칸은 편집 대상이 아니라 그대로(그림 끌기·휠 확대만).
            pane.AddHandler(PointerPressedEvent, (_, e) =>
            {
                if (e.Source is Visual v && v.FindAncestorOfType<DocumentTabStrip>(includeSelf: true) is not null) return;
                if (g < _tabs.GroupCount && _tabs.Active(g) is { IsPreview: true }) return;
                FocusGroup(g);
            }, RoutingStrategies.Tunnel, handledEventsToo: true);
            Grid.SetColumn(pane, i * 2);
            _paneArea.Children.Add(pane);
        }
        _panes[1].IsVisible = false;
        _paneSplitter.IsVisible = false;
        Grid.SetColumn(_paneSplitter, 1);
        _paneArea.Children.Add(_paneSplitter);
        _panes[0].Content.Children.Add(_canvas);
        _panes[0].Passive.IsVisible = false;

        var accent = AppTheme.AccentColor;
        _tabDropHint = new Border
        {
            Background = AppTheme.Brush(Color.FromArgb(48, accent.R, accent.G, accent.B)),
            BorderBrush = AppTheme.AccentBrush,
            BorderThickness = new Thickness(2),
            IsHitTestVisible = false,
            IsVisible = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            ZIndex = 50,
            Child = _tabDropText,
        };
        Grid.SetColumnSpan(_tabDropHint, 3);
        _paneArea.Children.Add(_tabDropHint);
        // 시작 화면은 왼쪽 묶음 칸의 그림 자리(탭 줄 아래)를 덮는다 — 탭이 없어도 탭 줄의 "+"로 새 문서를 만들 수 있게.
        _start.ZIndex = 100;
        _panes[0].Content.Children.Add(_start);
        // 처음에는 탭이 없다(시작 화면) — 옮기기 단추는 탭이 생기면 보인다(RefreshPanes).
        _panes[0].Strip.SplitButtonVisible = false;
        AttachCanvasDrop(_paneArea);
        return _paneArea;
    }

    private DocumentTab? TabAt(int group, int index)
        => group < _tabs.GroupCount && index >= 0 && index < _tabs.Tabs(group).Count ? _tabs.Tabs(group)[index] : null;

    /// <summary>탭 줄의 풍선 도움말(단축키 표기가 바뀌면 다시).</summary>
    private void ApplyTabTips()
    {
        foreach (var pane in _panes)
            pane.Strip.SetTips(KeyHint(MainStrings.Tabs_Close, "파일/닫기"), KeyHint(MainStrings.Tabs_New, "파일/새 프로젝트…"), MainStrings.Tabs_SplitTip);
    }

    // ───────────── 열기·고르기 ─────────────

    /// <summary>경로(프로젝트 파일 또는 연 PNG)의 열린 문서(없으면 null).</summary>
    private OpenDocument? FindDoc(string path) => OpenDocs.Find(d => d.Matches(path));

    /// <summary>
    /// 문서를 포커스된 묶음의 새 탭으로 연다(고른 탭 바로 뒤). 한 문서는 탭 하나에서만 열므로 이미 탭이 있으면 그 탭을 고른다(<see cref="ShowDocument"/>).
    /// </summary>
    private void OpenInNewTab(OpenDocument doc)
    {
        if (TabOf(doc) is { } open)
        {
            ActivateTab(open);
            return;
        }
        doc.Project.DirtyChanged += OnDocumentDirtyChanged;
        StartTimelapse(doc);
        _tabs.Add(new DocumentTab(doc), _tabs.Focused);
        ShowActiveTab();
    }

    /// <summary>문서의 탭(어느 묶음이든, 없으면 null).</summary>
    private DocumentTab? TabOf(OpenDocument doc) => _tabs.All.FirstOrDefault(t => ReferenceEquals(t.Doc, doc));

    /// <summary>열린 문서의 탭을 고르고 그 묶음에 포커스를 준다(탭이 없으면 새 탭으로 엶).</summary>
    private void ShowDocument(OpenDocument doc)
    {
        if (TabOf(doc) is { } tab) ActivateTab(tab);
        else OpenInNewTab(doc);
    }

    /// <summary>
    /// 메모리 속 프로젝트를 저장하지 않는 문서(<see cref="OpenDocument.IsDetached"/> — 효과 만들기의 미리보기 장면)로 새 탭에 열고 메인 창을 앞으로.
    /// 탭 제목은 <paramref name="title"/>, 탭이 닫히면(문서를 놓을 때) <paramref name="closed"/>를 부른다. 닫을 때 저장을 묻지 않는다.
    /// </summary>
    internal void OpenDetachedDocument(SpriteProject project, string title, Action closed)
    {
        OpenInNewTab(new OpenDocument(project, null) { DetachedTitle = title, Closed = closed });
        Activate();
    }

    /// <summary><paramref name="project"/>를 연 탭이 있으면 고르고 메인 창을 앞으로 가져온다. 탭이 없으면 false.</summary>
    internal bool ShowDetachedDocument(SpriteProject project)
    {
        if (_tabs.All.FirstOrDefault(t => ReferenceEquals(t.Doc?.Project, project)) is not { } tab) return false;
        ActivateTab(tab);
        Activate();
        return true;
    }

    /// <summary><paramref name="project"/>를 연 저장하지 않는 문서의 탭을 닫는다(묻지 않음, 탭이 없으면 아무것도 안 함).</summary>
    internal void CloseDetachedDocument(SpriteProject project)
    {
        if (_tabs.All.FirstOrDefault(t => t.Doc is { IsDetached: true } d && ReferenceEquals(d.Project, project)) is { } tab) CloseTab(tab);
    }

    private void ActivateTab(DocumentTab tab)
    {
        if (!_tabs.Activate(tab)) return;
        ShowActiveTab();
    }

    /// <summary>묶음에 포커스를 준다(그 묶음이 고른 탭이 편집기에 실리고 캔버스가 그 칸으로 간다).</summary>
    private void FocusGroup(int group)
    {
        if (group == _tabs.Focused || group >= _tabs.GroupCount) return;
        _tabs.Focus(group);
        ShowActiveTab();
        _canvas.Focus();
    }

    /// <summary>Ctrl+Tab / Ctrl+Shift+Tab: 포커스된 묶음의 다음·이전 탭(미리보기 탭은 건너뜀). 탭이 없으면 false.</summary>
    private bool CycleTab(int delta)
    {
        if (_tabs.Tabs(_tabs.Focused).Count == 0) return false;
        _tabs.Cycle(delta);
        if (_tabs.FocusedActive is { IsPreview: true }) _tabs.Cycle(delta);
        ShowActiveTab();
        return true;
    }

    /// <summary>
    /// 미리보기 제목 줄 "탭으로 열기": 미리보기 탭을 연다(이미 있으면 그 탭을 보인다 — 하나만). 처음 열 때만 편집하지 않는 쪽 묶음(보통 오른쪽)에,
    /// 나누지 않았으면 오른쪽에 새 묶음을 만들어 나눠 연다 — 그다음부터는 보통 탭처럼 끌어 옮기거나 합칠 수 있다. 크게 보기 창은 닫는다(큰 미리보기는 하나만).
    /// </summary>
    private void OpenPreviewTab()
    {
        if (CurrentDoc is null) return;
        _preview.CloseZoom();
        if (_previewTab is { } open && _tabs.GroupOf(open) >= 0) _tabs.Activate(open);
        else
        {
            _previewTab = DocumentTab.NewPreview();
            _tabs.Add(_previewTab, _tabs.OtherGroup(_tabs.Focused), index: _tabs.IsSplit ? _tabs.Tabs(_tabs.OtherGroup(_tabs.Focused)).Count : 0);
        }
        ShowActiveTab();
    }

    /// <summary>
    /// 미리보기 탭은 편집 대상이 아니다(<see cref="ShowActiveTab"/>가 먼저 부름): 나눈 상태에서 포커스된 묶음이 미리보기 탭을 고르고 있으면 다른 쪽 묶음에
    /// 포커스를 준다(한 묶음에는 미리보기 탭이 하나뿐이라 다른 쪽이 고른 탭은 문서 탭). 나누지 않았으면 그 칸에 미리보기를 보이고 편집기는 하던 문서를 그대로 싣는다.
    /// 문서 탭이 하나도 없으면 미리보기 탭을 닫는다.
    /// </summary>
    private void KeepPreviewAside()
    {
        if (_previewTab is not { } preview) return;
        if (_tabs.GroupOf(preview) < 0) { _previewTab = null; return; }
        if (!_tabs.All.Any(t => !t.IsPreview))
        {
            _tabs.Remove(preview);
            _previewTab = null;
            return;
        }
        if (ReferenceEquals(_tabs.FocusedActive, preview) && _tabs.IsSplit) _tabs.Focus(_tabs.OtherGroup(_tabs.GroupOf(preview)));
    }

    /// <summary>
    /// 편집기를 포커스된 묶음의 고른 탭에 맞춘다: 떠나는 탭의 보기 상태를 저장하고, 새 탭의 문서를 싣고 보기 상태를 되돌린 뒤
    /// 캔버스를 그 묶음 칸으로 옮긴다. 탭 줄·다른 묶음 칸·제목·상태 표시줄도 맞춘다.
    /// </summary>
    private void ShowActiveTab()
    {
        KeepPreviewAside();
        // 미리보기 탭을 보이는 한 칸(나누지 않음)이면 편집기는 하던 문서(없으면 첫 문서 탭)를 그대로 싣는다.
        var target = _tabs.FocusedActive is { IsPreview: true }
            ? _activeTab is { } editing && _tabs.GroupOf(editing) >= 0 ? editing : _tabs.All.FirstOrDefault(t => !t.IsPreview)
            : _tabs.FocusedActive;
        // 실린 탭을 닫으면 _activeTab은 이미 null이라 같아 보여도, 편집기에 그 문서가 남아 있으면 바꾼다(마지막 탭을 닫으면 문서 없음 → 시작 화면).
        bool changed = !ReferenceEquals(target, _activeTab) || !ReferenceEquals(_ctx.Project, target?.Doc?.Project);
        if (changed)
        {
            StoreActiveView();
            _activeTab = target;
        }
        MoveCanvasTo(_tabs.Focused);
        if (changed)
        {
            if (target is null)
            {
                // 마지막 탭을 닫음: 문서 없음 → 시작 화면(앱을 처음 켤 때와 같음, Unity 프로젝트 목록도 새로).
                if (_ctx.Project is not null) _ctx.SetProject(null);
                _start.LoadHub();
            }
            else LoadTab(target);
            _browser.SelectFile(CurrentTilePath);
        }
        RefreshPanes();
        SyncShapeSetSide();
        UpdateAll();
        SyncUnsaved();
    }

    /// <summary>편집기에 실린 탭의 보기 상태(레이어·프레임·확대율·위치·선택)를 탭에 저장한다. 떠 있는 선택은 먼저 내려놓는다.</summary>
    private void StoreActiveView()
    {
        if (_activeTab?.Doc is not { } doc || !ReferenceEquals(_ctx.Project, doc.Project)) return;
        var tab = _activeTab;
        _ctx.CommitFloating();
        tab.View = new DocumentView(_ctx.CurrentLayer, _ctx.CurrentFrame, _canvas.View);
        tab.Selection = _ctx.Selection.HasSelection ? _ctx.Selection.Save() : null;
        // 저장 안 한 문서는 파일 목록에 메모리 속 그림을 보인다.
        if (doc.Project.IsDirty) doc.RefreshThumbnail(_ctx.EffectCache, SyncUnsaved);
    }

    private static readonly SelectionState NoSelection = new(Rectangle.Empty, null, null);

    /// <summary>탭의 문서를 편집기에 싣고 탭의 보기 상태를 되돌린다(처음 보이는 탭은 화면에 맞춤).</summary>
    private void LoadTab(DocumentTab tab)
    {
        if (tab.Doc is not { } doc) return;
        // 안 보이는 동안 밖에서 바뀐 파일: 수정이 없으면 디스크에서 다시 읽는다.
        if (doc.ChangedOnDisk)
        {
            doc.ChangedOnDisk = false;
            if (!doc.Project.IsDirty && doc.DiskPath is { } disk && File.Exists(disk) && ReloadDocument(doc, disk, interactive: false, out _))
                ShowMessage(MainStrings.FormatTabs_Reloaded(name: Path.GetFileName(disk)));
        }
        if (!ReferenceEquals(_ctx.Project, doc.Project)) _ctx.SetProject(doc.Project);
        else _ctx.Selection.Restore(NoSelection);
        if (tab.View is { } v)
        {
            _ctx.SetCurrent(v.Layer, v.Frame);
            _canvas.RestoreView(v.Canvas);
        }
        if (tab.Selection is { } s && new Rectangle(0, 0, doc.Project.Width, doc.Project.Height).Contains(s.Bounds))
            _ctx.Selection.Restore(s);
    }

    /// <summary>캔버스를 묶음 칸으로 옮긴다(그 묶음이 미리보기 탭을 보이면 캔버스는 내려 둠 — 칸에는 미리보기가 달림). 다른 묶음 칸의 그림은 <see cref="RefreshPanes"/>가 맞춘다.</summary>
    private void MoveCanvasTo(int group)
    {
        if (_tabs.Active(group) is { IsPreview: true })
        {
            (_canvas.Parent as Panel)?.Children.Remove(_canvas);
            return;
        }
        var host = _panes[group].Content;
        if (_canvas.Parent is Panel old && !ReferenceEquals(old, host))
        {
            bool focused = _canvas.IsFocused;
            old.Children.Remove(_canvas);
            host.Children.Add(_canvas);
            if (focused) _canvas.Focus();
        }
        else if (_canvas.Parent is null) host.Children.Add(_canvas);
    }

    /// <summary>탭 줄들(제목·저장 안 한 점·고른 탭·포커스)과 나눔 배치, 다른 묶음 칸의 그림을 맞춘다.</summary>
    private void RefreshPanes()
    {
        bool split = _tabs.IsSplit;
        // 탭이 없으면(시작 화면) 탭 줄은 "+"만 보인다 — 옮길 탭이 없으니 옮기기 단추는 숨긴다.
        _panes[0].Strip.SplitButtonVisible = !_tabs.IsEmpty;
        if (_panes[1].IsVisible != split)
        {
            _panes[1].IsVisible = split;
            _paneSplitter.IsVisible = split;
            // 나눌 때마다 반씩.
            _paneCol1.Width = split ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            _paneCol0.Width = new GridLength(1, GridUnitType.Star);
            _paneCol1.MinWidth = split ? 120 : 0;
            // 맞추기가 켜져 있으면 나누고 풀 때 칸마다 다시 맞춘다(그리기만 하는 칸은 저장한 보기를 "전체가 보임"으로, 캔버스는 배치가 끝난 뒤 맞춤).
            // 꺼져 있으면 캔버스는 크기가 바뀔 때 보던 자리를 새 칸 가운데에 둔다(PixelCanvas.ApplyView).
            if (_canvas.AutoFit)
            {
                foreach (var tab in _tabs.All)
                    if (tab.View is { } v) tab.View = v with { Canvas = v.Canvas with { WholeVisible = true } };
                Dispatcher.UIThread.Post(_canvas.FitToWindow, DispatcherPriority.Loaded);
            }
        }
        // 미리보기 탭이 고른 탭인 묶음 칸에는 미리보기 그림을 단다(하나뿐이라 그 칸으로 옮겨 단다).
        var previewView = _preview.TabView;
        Panel? previewHost = null;
        // 문서 막대는 한 칸에만 달 수 있다 — 바뀌는 칸에서 먼저 떼고 고른 탭의 막대를 단다.
        Control? BarOf(int g) => g < _tabs.GroupCount ? _tabs.Active(g)?.Doc?.Bar : null;
        for (int g = 0; g < _panes.Length; g++)
            if (!ReferenceEquals(_panes[g].Bar.Content, BarOf(g))) _panes[g].Bar.Content = null;
        for (int g = 0; g < _panes.Length; g++)
        {
            var pane = _panes[g];
            bool exists = g < _tabs.GroupCount;
            var tabs = exists ? _tabs.Tabs(g) : [];
            pane.Strip.SetTabs(tabs.Select(TabInfo).ToList(), exists ? _tabs.ActiveIndex(g) : -1);
            bool focused = g == _tabs.Focused;
            bool preview = exists && _tabs.Active(g) is { IsPreview: true };
            if (preview) previewHost = pane.Content;
            pane.Strip.SetFocus(focused, split && focused);
            pane.Passive.IsVisible = !focused && !preview;
            pane.Passive.AutoFit = _canvas.AutoFit;
            pane.Passive.Tab = focused || preview || !exists ? null : _tabs.Active(g);
            if (!focused && !preview) pane.Passive.Refresh();
            var bar = BarOf(g);
            pane.Bar.Content = bar;
            pane.Bar.IsVisible = bar is not null;
        }
        if (!ReferenceEquals(previewView.Parent, previewHost))
        {
            (previewView.Parent as Panel)?.Children.Remove(previewView);
            previewHost?.Children.Add(previewView);
        }
        _preview.TabOpen = _previewTab is not null;
    }

    private static DocumentTabInfo TabInfo(DocumentTab tab)
    {
        if (tab.Doc is not { } doc) return new DocumentTabInfo(UiStrings.S_PreviewPanel_PreviewPanel_015AD8431D, MainStrings.Tabs_PreviewTip, false, Preview: true);
        // 저장하지 않는 문서(미리보기 장면)는 주인이 정한 제목, 수정됨 점 없음
        bool dirty = doc.Project.IsDirty && !doc.IsDetached;
        var path = doc.DiskPath;
        // 저장한 적 없는 새 프로젝트는 임시 제목(없으면 "새 프로젝트" — SpriteProject.DisplayName)
        var title = doc.DetachedTitle ?? (path is null ? doc.Project.DisplayName : Path.GetFileName(path));
        var tip = path ?? title;
        if (dirty) tip += "\n" + MainStrings.Tabs_UnsavedTip;
        return new DocumentTabInfo(title, tip, dirty);
    }

    /// <summary>열린 문서의 수정됨 표시가 바뀜: 저장했으면 메모리 썸네일을 버리고 탭 점·파일 목록 점을 맞춘다.</summary>
    private void OnDocumentDirtyChanged(object? sender, EventArgs e)
    {
        if (sender is SpriteProject { IsDirty: false } p && OpenDocs.Find(d => ReferenceEquals(d.Project, p)) is { } doc) doc.Thumbnail = null;
        RefreshPanes();
        SyncUnsaved();
    }

    /// <summary>
    /// 문서의 프로젝트를 새 인스턴스로 바꾼다(되돌리기·다시 읽기·프레임 나누기). 편집기에 실린 문서면 바로 싣고,
    /// <paramref name="keepView"/>면 레이어·프레임·확대율·위치를 그대로 둔다.
    /// </summary>
    private void ReplaceProject(OpenDocument doc, SpriteProject project, bool keepView = true)
    {
        var old = doc.Project;
        old.DirtyChanged -= OnDocumentDirtyChanged;
        // 저장한 적 없는 문서를 새 인스턴스로 바꿔도(프레임 나누기 등) 임시 제목은 그대로
        if (project.Path is null && old.Path is null) project.TempTitle ??= old.TempTitle;
        doc.Project = project;
        StartTimelapse(doc);
        project.DirtyChanged += OnDocumentDirtyChanged;
        if (ReferenceEquals(_ctx.Project, old))
        {
            var (layer, frame, view) = (_ctx.CurrentLayer, _ctx.CurrentFrame, _canvas.View);
            _ctx.SetProject(project);
            if (keepView)
            {
                _ctx.SetCurrent(layer, frame);
                _canvas.RestoreView(view);
            }
        }
        RefreshPanes();
        SyncUnsaved();
    }

    /// <summary>
    /// 디스크 파일을 다시 읽어 문서의 프로젝트를 바꾼다(수정·실행취소 기록은 버림 — 남겨 둔 기록이 있으면 이어 받음). 못 읽으면 false(문서는 그대로).
    /// </summary>
    private bool ReloadDocument(OpenDocument doc, string path, bool interactive, out string message)
    {
        FinishAutoSave(); // 자동 저장이 이 파일을 쓰는 중이면 끝난 뒤의 파일을 읽는다
        if (ReadProject(path, interactive, out message) is not { } result) return false;
        if (!result.Imported) _history.Restore(result.Project);
        doc.SourcePath = result.Imported ? result.SourcePngPath : null;
        doc.Thumbnail = null;
        doc.ChangedOnDisk = false;
        ReplaceProject(doc, result.Project);
        doc.DiskStamp = doc.DiskPath is { } disk ? SafeStamp(disk) : default;
        return true;
    }

    // ───────────── 닫기 ─────────────

    /// <summary>
    /// 탭을 닫는다(그 문서도 닫음). 저장 안 한 변경이 있으면 저장·저장 안 함·취소를 묻는다(<see cref="UnsavedChangesDialog"/>).
    /// 닫았으면 true.
    /// </summary>
    private bool CloseTab(DocumentTab tab)
    {
        if (_tabs.GroupOf(tab) < 0) return false;
        if (tab.Doc is not { } doc)
        {
            // 미리보기 탭: 문서가 없어 묻지 않고 닫는다(묶음이 비면 나눔이 풀림).
            _tabs.Remove(tab);
            _previewTab = null;
            ShowActiveTab();
            return true;
        }
        if (ReferenceEquals(tab, _activeTab)) _ctx.CommitFloating();
        if (doc.Project.IsDirty && !doc.IsDetached && !ConfirmCloseDocument(doc)) return false;
        if (doc.IsDetached && doc.ConfirmClose is { } confirm && !confirm()) return false;
        if (ReferenceEquals(tab, _activeTab)) _activeTab = null;
        _tabs.Remove(tab);
        ForgetDocument(doc);
        ShowActiveTab();
        if (_activeTab is null) _browser.SelectFile(null);
        return true;
    }

    /// <summary>Ctrl+W: 지금 탭을 닫는다.</summary>
    private void CloseActiveTab()
    {
        if (_activeTab is { } tab) CloseTab(tab);
    }

    /// <summary>같은 묶음의 다른 탭을 모두 닫는다(저장 안 한 문서는 하나씩 묻고, 취소하면 멈춤).</summary>
    private void CloseOtherTabs(DocumentTab keep)
    {
        int g = _tabs.GroupOf(keep);
        if (g < 0) return;
        foreach (var tab in _tabs.Tabs(g).Where(t => !ReferenceEquals(t, keep)).ToList())
            if (!CloseTab(tab)) return;
        ActivateTab(keep);
    }

    /// <summary>모든 탭을 닫는다(저장 안 한 문서는 한 창에 모아 묻는다 — <see cref="ConfirmCloseAll"/>). 닫았으면 true.</summary>
    private bool CloseAllTabs()
    {
        if (!ConfirmCloseAll()) return false;
        _ctx.CommitFloating();
        var docs = OpenDocs;
        _activeTab = null;
        _tabs.Clear();
        foreach (var doc in docs) ForgetDocument(doc);
        ShowActiveTab();
        _browser.SelectFile(null);
        return true;
    }

    /// <summary>저장 안 한 문서를 닫기 전에 묻는다. 저장(실패하면 닫지 않음)·저장 안 함이면 true, 취소면 false.</summary>
    private bool ConfirmCloseDocument(OpenDocument doc)
    {
        var p = doc.Project;
        var dlg = new UnsavedChangesDialog([DescribeUnsaved(p, doc.SourcePath, doc.Thumbnail ?? p.Flatten(0))]);
        // 묻는 동안 자동 저장이 "저장 안 함"으로 고를 문서를 써 버리지 않게 멈춘다.
        _autoSave.Stop();
        switch (dlg.ShowDialog(this))
        {
            case DialogResult.No:
                return true;
            case DialogResult.Yes:
                if (dlg.Checked.Count == 0 || Save(p)) return true;
                RestartAutoSave();
                return false;
            default:
                RestartAutoSave();
                return false;
        }
    }

    /// <summary>
    /// 마지막 탭을 닫은 문서: 저장한 그대로면 실행취소 기록을 남기고 수정됨 알림을 끊고, 복구 사본을 정리하고(<see cref="ForgetRecovery"/>),
    /// 문서 주인(<see cref="OpenDocument.Closed"/>)에게 알린다.
    /// </summary>
    private void ForgetDocument(OpenDocument doc)
    {
        doc.Project.DirtyChanged -= OnDocumentDirtyChanged;
        _history.Leaving(doc.Project);
        ForgetRecovery(doc);
        doc.Closed?.Invoke();
    }

    // ───────────── 나누기 ─────────────

    /// <summary>
    /// 탭을 다른 쪽 묶음 끝으로 옮긴다(나누지 않았으면 오른쪽에 새 묶음을 만들어 나눔). 한 문서는 탭 하나에서만 연다.
    /// 나눈 상태에서 묶음의 마지막 탭을 옮기면 그 묶음이 없어져 하나로 합쳐진다. 나누지 않은 하나뿐인 탭은 옮기지 않는다 — <see cref="CanMoveTab"/>.
    /// </summary>
    private void MoveTabToOtherPane(DocumentTab tab)
    {
        if (!CanMoveTab(tab)) return;
        StoreActiveView();
        _tabs.MoveToGroup(tab, _tabs.OtherGroup(_tabs.GroupOf(tab)));
        ShowActiveTab();
    }

    /// <summary>
    /// 탭을 다른 쪽으로 옮길 수 있는지(미리보기 탭도 같음): 나눈 상태(마지막 탭이면 합치기)거나, 그 묶음에 다른 탭도 있어야 한다(나누면 빈 쪽이 생기지 않게).
    /// </summary>
    private bool CanMoveTab(DocumentTab tab) => _tabs.GroupOf(tab) is var g and >= 0 && (_tabs.IsSplit || _tabs.Tabs(g).Count > 1);

    /// <summary>탭 우클릭 메뉴: (저장한 적 없는 새 프로젝트면) 임시 제목·닫기·다른 탭 닫기·캔버스 크기·다른 쪽으로 옮기기. 미리보기 탭은 닫기·다른 쪽으로 옮기기만.</summary>
    private IEnumerable<object> TabMenu(DocumentTab tab)
    {
        int g = _tabs.GroupOf(tab);
        var close = MenuAction(KeyHint(MainStrings.Tabs_Close, "파일/닫기"), () => CloseTab(tab), VectorIcon.X);
        var moveItem = MenuAction(MainStrings.Tabs_MoveToOther, () => MoveTabToOtherPane(tab), VectorIcon.Columns2);
        moveItem.IsEnabled = CanMoveTab(tab);
        if (tab.Doc is not { } doc) return [close, new Separator(), moveItem];
        var others = MenuAction(MainStrings.Tabs_CloseOthers, () => CloseOtherTabs(tab));
        others.IsEnabled = g >= 0 && _tabs.Tabs(g).Count > 1;
        // 그 탭을 먼저 보인 뒤 캔버스 크기 모드로 들어간다.
        var resize = MenuAction(CanvasResizeMenuText, () => { ActivateTab(tab); BeginCanvasResize(); });
        resize.Icon = IconImage(Icons.CanvasSize, 16);
        if (!doc.CanHaveTempTitle) return [close, others, new Separator(), resize, new Separator(), moveItem];
        var titleItem = MenuAction(MainStrings.Tabs_TempTitle, () => EditTempTitle(doc), VectorIcon.Pencil);
        return [titleItem, new Separator(), close, others, new Separator(), resize, new Separator(), moveItem];
    }

    /// <summary>
    /// 탭 메뉴 "임시 제목…": 저장한 적 없는 새 프로젝트의 임시 제목을 묻는다(비우면 지워 "새 프로젝트"로).
    /// 임시 제목은 탭·창 제목에 보이고 처음 저장할 때 제안하는 파일 이름이 된다.
    /// </summary>
    private void EditTempTitle(OpenDocument doc)
    {
        if (!doc.CanHaveTempTitle || TabOf(doc) is null) return;
        var dlg = new InputDialog(MainStrings.Tabs_TempTitle_DialogTitle, MainStrings.Tabs_TempTitle_Prompt, doc.Project.TempTitle ?? "");
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        // 묻는 동안 탭이 닫혔거나 문서에 파일이 생겼으면 그대로 둔다
        if (!doc.CanHaveTempTitle || TabOf(doc) is null) return;
        doc.Project.TempTitle = dlg.Value;
        // 지금 문서면 프로젝트 변경 알림이 탭·창 제목을 맞추지만, 다른 탭의 문서는 여기서
        RefreshPanes();
    }

    private static MenuItem MenuAction(string text, Action action, VectorIcon? icon = null)
    {
        var mi = new MenuItem { Header = text };
        if (icon is { } i) mi.Icon = Ui.Icon(i, 14);
        // 메뉴가 닫힌 뒤 실행한다(저장 확인 창을 띄워도 메뉴가 남지 않게).
        mi.Click += (_, _) => Dispatcher.UIThread.Post(action);
        return mi;
    }

    // ───────────── 탭을 캔버스 쪽으로 끌어 놓기 ─────────────

    /// <summary>끄는 탭이 놓일 자리: 나누지 않았으면 캔버스 오른쪽 끝(탭 줄 아래) = 오른쪽으로 옮겨 나누기, 나눴으면 다른 묶음 칸 = 그리로 옮기기.</summary>
    private TabDrop TabDropAt(int group, Avalonia.Point p, out Rect area)
    {
        area = default;
        var size = _paneArea.Bounds.Size;
        if (p.X < 0 || p.Y < 0 || p.X > size.Width || p.Y > size.Height) return TabDrop.None;
        double stripBottom = _panes[0].Strip.Bounds.Height;
        if (_tabs.IsSplit)
        {
            var other = _panes[1 - group].Bounds;
            if (!other.Contains(p)) return TabDrop.None;
            area = new Rect(other.X, other.Y + stripBottom, other.Width, Math.Max(0, other.Height - stripBottom));
            return TabDrop.OtherGroup;
        }
        // 탭 줄 바로 아래(순서 바꾸기로 놓이는 띠)는 빼고, 오른쪽 40%.
        if (p.Y < stripBottom + 32 || p.X < size.Width * 0.6) return TabDrop.None;
        area = new Rect(size.Width / 2, stripBottom, size.Width / 2, Math.Max(0, size.Height - stripBottom));
        return TabDrop.SplitRight;
    }

    private void DragTabOver(int group, int index, PointerEventArgs e)
    {
        _draggedTab ??= TabAt(group, index);
        if (_draggedTab is null) return;
        // 나누지 않은 하나뿐인 탭은 옮기지 않으므로 놓을 자리도 보이지 않는다.
        Rect area = default;
        var drop = CanMoveTab(_draggedTab) ? TabDropAt(group, e.GetPosition(_paneArea), out area) : TabDrop.None;
        _tabDropHint.IsVisible = drop != TabDrop.None;
        if (drop == TabDrop.None) return;
        _tabDropHint.Margin = new Thickness(area.X, area.Y, 0, 0);
        _tabDropHint.Width = area.Width;
        _tabDropHint.Height = area.Height;
        _tabDropText.Text = drop == TabDrop.SplitRight ? MainStrings.Tabs_DropSplit : MainStrings.Tabs_DropMove;
    }

    private void DropTab(PointerEventArgs? e)
    {
        var tab = _draggedTab;
        _draggedTab = null;
        _tabDropHint.IsVisible = false;
        if (tab is null || e is null || _tabs.GroupOf(tab) is var g && g < 0) return;
        if (TabDropAt(g, e.GetPosition(_paneArea), out _) == TabDrop.None) return;
        // 끌기(순서 바꾸기 취소 애니메이션 포함)가 끝난 뒤에 옮긴다.
        Dispatcher.UIThread.Post(() => MoveTabToOtherPane(tab));
    }

    // ───────────── 다시 열기(세션) ─────────────

    /// <summary>지난번에 열어 둔 탭(묶음·순서·고른 탭·포커스)을 다시 연다. 없어진 파일은 건너뛴다. 저장한 적 없는 새 문서는 남기지 않는다.</summary>
    private void RestoreSession()
    {
        if (_settings.OpenTabs?.Normalized() is not { Groups.Count: > 0 } session) return;
        int opened = 0, missing = 0, converted = 0, group = 0, focus = 0;
        for (int g = 0; g < session.Groups.Count; g++)
        {
            var paths = session.Groups[g];
            DocumentTab? active = null;
            bool any = false;
            for (int i = 0; i < paths.Count; i++)
            {
                string full;
                try { full = Path.GetFullPath(paths[i]); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { missing++; continue; }
                if (!File.Exists(full)) { missing++; continue; }
                // 한 문서는 탭 하나에서만 연다(세션에 같은 파일이 두 번 있으면 앞의 것만).
                if (FindDoc(full) is not null) continue;
                var doc = LoadDocument(full, interactive: false, out _, out _, out _);
                if (doc is null) { missing++; continue; }
                doc.Project.DirtyChanged += OnDocumentDirtyChanged;
                StartTimelapse(doc);
                if (doc.Project.ConvertedFromVersion is not null) converted++;
                var tab = new DocumentTab(doc);
                _tabs.Add(tab, group, index: group < _tabs.GroupCount ? _tabs.Tabs(group).Count : 0);
                opened++;
                any = true;
                if (i <= session.Active[g]) active = tab;
            }
            if (!any) continue;
            if (active is not null) _tabs.Activate(active);
            if (g == session.Focused) focus = group;
            group++;
        }
        if (opened == 0) return;
        _tabs.Focus(focus);
        // 지금 문서가 없던 처음 상태이므로 다른 묶음의 고른 탭도 먼저 실어 보기 상태(화면 맞춤)를 잡아 둘 필요는 없다(그리기만 하는 칸은 맞춰 그림).
        ShowActiveTab();
        ShowMessage(MainStrings.FormatTabs_Restored(count: opened) + (missing > 0 ? MainStrings.FormatTabs_RestoredMissing(count: missing) : "")
            + (converted > 0 ? MainStrings.FormatTabs_RestoredConverted(count: converted) : ""));
    }
}
