using System.Globalization;
using Avalonia.Platform.Storage;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;
using static Chickxel.App.EditorLayout;

namespace Chickxel.App;

/// <summary>애니메이션에 넣을 수 있는 열린 문서 하나: 탭 이름, 목록 썸네일(첫 프레임), 그 문서(레이어 그대로 넣음 — <see cref="AnimProjectImport"/>).</summary>
internal sealed record AnimationSource(string Name, Func<PixelImage> Cover, Func<SpriteProject> Project);

/// <summary>파일에서 읽은 것: Chickxel 문서면 문서(레이어 그대로 넣음), 그 밖에는 프레임(합친 그림)과 프레임 길이.</summary>
internal sealed record AnimationImport(string Name, SpriteProject? Project, IReadOnlyList<PixelImage> Frames, IReadOnlyList<int> Durations);

/// <summary>
/// 애니메이션 작업 화면(유니티 애니메이션처럼): 그림 파일·열린 문서를 오브젝트로 무대에 놓고, 위치(X·Y·Z)·회전(X·Y·Z)·크기·불투명도를 키프레임으로 움직인다.
/// 그림은 픽셀 격자에 맞추지 않고 매끄럽게 움직이며 돌리면 픽셀도 함께 돈다(<see cref="AnimRenderer"/> — 출력은 그림 픽셀 하나를 여러 픽셀로 키워 그림).
/// 칸: 왼쪽 오브젝트 목록 | 무대 / 재생 줄 · 타임라인 | 오른쪽 인스펙터(선택한 오브젝트 · 장면 · 그림으로 만들기).
/// 값을 바꾸면: 그 값에 키가 있거나 녹화 중이면 지금 프레임에 키, 아니면 기본값(<see cref="AnimObject.Set"/>). 실행 취소는 장면 사본으로.
/// </summary>
internal sealed class AnimationEditor : DialogBase
{
    private AnimScene _scene = new();
    private readonly Func<Visual, string, bool, AnimationImport?> _loadFile;
    private readonly Func<IReadOnlyList<AnimationSource>> _documents;
    private readonly Action<IReadOnlyList<PixelImage>, IReadOnlyList<int>, string> _openAsDocument;
    private readonly Func<string?> _folder;

    private readonly AnimationStage _stage;
    private readonly AnimationTimeline _timeline;
    private readonly AnimationHierarchy _hierarchy;
    private readonly ToggleButton _loop;
    private readonly Dictionary<AnimTool, ToggleButton> _toolButtons = new();
    private readonly Button _play;
    private readonly NumericUpDown _frameBox, _fps;
    /// <summary>길이(마지막 키 다음 칸까지 — 정하지 않고 키에서 나옴): "16프레임 · 0.67초".</summary>
    private readonly TextBlock _lengthText = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = AppTheme.DimTextBrush };
    private readonly DispatcherTimer _timer = new();

    // 인스펙터
    private readonly StackPanel _objectPanel = new() { Spacing = 2 };
    private readonly TextBox _name = Ui.Text("", 160);
    private readonly CheckBox _visible = Ui.Check(UiStrings.Anim_Visible, true);
    private readonly ComboBox _parent = new() { Width = 160, Margin = new Thickness(3) };
    private readonly Dictionary<AnimProperty, (NumericUpDown Box, KeyMark Mark)> _fields = new();
    private readonly NumericUpDown _pivotX, _pivotY;
    private readonly TextBlock _frameInfo = new() { Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, MaxWidth = 260 };
    private readonly NumericUpDown _ppu;
    private readonly CheckBox _perspective;
    private readonly NumericUpDown _camera, _exportScale;
    private readonly CheckBox _exportSmooth;
    private readonly Button _background;
    private readonly TextBlock _exportInfo = new() { Foreground = AppTheme.DimTextBrush, TextWrapping = TextWrapping.Wrap, MaxWidth = 260 };

    private string? _selectedId;
    private bool _syncing, _dirty, _confirmedClose;
    private string? _path;
    private readonly List<AnimScene> _undo = new(), _redo = new();
    private string? _mergeKey;
    private long _mergeTime;
    private const int UndoLimit = 200;

    /// <param name="loadFile">파일을 읽는다(경로, 묻는 창·알림을 띄울지 — Chickxel 문서는 문서로, 그림·움직이는 그림은 프레임으로, 못 읽으면 null).</param>
    /// <param name="documents">넣을 수 있는 열린 문서들.</param>
    /// <param name="openAsDocument">그린 프레임을 새 문서 탭으로 연다(프레임, 프레임 길이 ms, 이름).</param>
    /// <param name="folder">파일 고르기를 시작할 폴더.</param>
    /// <param name="browser">가져오기 칸의 파일 브라우저(두 번 누른 파일·끌어 온 파일을 넣음 — 메인 창이 만들어 이름 바꾸기·지우기 알림을 이어 줌).</param>
    public AnimationEditor(Func<Visual, string, bool, AnimationImport?> loadFile,
        Func<IReadOnlyList<AnimationSource>> documents, Action<IReadOnlyList<PixelImage>, IReadOnlyList<int>, string> openAsDocument, Func<string?> folder,
        FileBrowserPanel browser)
        : base(UiStrings.Anim_Title)
    {
        _loadFile = loadFile;
        _documents = documents;
        _openAsDocument = openAsDocument;
        _folder = folder;
        _browser = browser;
        CloseOnly();
        CanResize = true;
        SizeToContent = SizeToContent.Manual;
        Width = 1560;
        Height = 860;
        MinWidth = 1100;
        MinHeight = 620;
        UseEdgeToEdgeLayout();
        this.HelpAt("animation");

        // ── 왼쪽: 오브젝트 계층(유니티 계층 창처럼 — 위 → 아래가 그리는 차례, 끌어 놓아 부모·차례 바꾸기)
        _hierarchy = new AnimationHierarchy(this);
        var add = Ui.Button(VectorIcon.Plus, UiStrings.Anim_Add, null).Tip(UiStrings.Anim_AddTip);
        add.Click += (_, _) => ShowAddMenu(add);
        var duplicate = Ui.IconButton(VectorIcon.Copy, UiStrings.Anim_Duplicate, (_, _) => DuplicateSelected());
        var remove = Ui.IconButton(VectorIcon.Trash, UiStrings.Anim_Remove, (_, _) => RemoveSelected());
        var up = Ui.IconButton(VectorIcon.ChevronUp, UiStrings.Anim_MoveUp, (_, _) => MoveSelected(-1));
        var down = Ui.IconButton(VectorIcon.ChevronDown, UiStrings.Anim_MoveDown, (_, _) => MoveSelected(1));
        // 제목 줄(이름·정보박스), 그 아래 '그림 넣기'(남는 폭) | 복제·위로·아래로·지우기
        var listButtons = Ui.Row(duplicate, up, down, remove);
        var listTitle = Ui.Row(Ui.Label(UiStrings.Anim_Objects, bold: true), Ui.InfoBadge(UiStrings.Anim_ObjectsInfo));
        listTitle.Margin = new Thickness(6, 6, 6, 0);
        var listTools = new DockPanel { Margin = new Thickness(4, 4, 4, 2) };
        DockPanel.SetDock(listButtons, Dock.Right);
        listTools.Children.Add(listButtons);
        add.HorizontalAlignment = HorizontalAlignment.Stretch;
        add.HorizontalContentAlignment = HorizontalAlignment.Center;
        listTools.Children.Add(add);
        DockPanel.SetDock(listTitle, Dock.Top);
        DockPanel.SetDock(listTools, Dock.Top);
        var left = new DockPanel { Background = AppTheme.PanelBrush, Children = { listTitle, listTools, new Border { Margin = new Thickness(2), Child = _hierarchy } } };

        // ── 가운데: 무대, 아래 재생 줄 + 타임라인
        _stage = new AnimationStage(this);
        _timeline = new AnimationTimeline(this);
        _play = Ui.IconButton(VectorIcon.Play, UiStrings.Anim_Play, (_, _) => TogglePlay());
        _loop = new ToggleButton { Content = new IconView(VectorIcon.Repeat) { Width = 14, Height = 14 }, Padding = new Thickness(5, 4), IsChecked = true, Focusable = false }
            .Tip(UiStrings.Anim_LoopTip);
        _frameBox = Ui.Num(0, 100000, 0, 64);
        _frameBox.ValueChanged += (_, _) =>
        {
            if (!_syncing) SetFrame((int)_frameBox.NumValue());
        };
        _fps = Ui.Num(1, 120, _scene.Fps, 56).Presets(8, 12, 15, 24, 30, 60).Tip(UiStrings.Anim_FpsTip);
        _fps.ValueChanged += (_, _) =>
        {
            if (_syncing) return;
            Change("fps", () => _scene.Fps = (int)_fps.NumValue());
            if (_timer.IsEnabled) _timer.Interval = TimeSpan.FromSeconds(1.0 / _scene.Fps);
        };
        var transport = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(4, 3),
            Children =
            {
                Ui.IconButton(VectorIcon.SkipBack, UiStrings.Anim_First, (_, _) => SetFrame(0)),
                Ui.IconButton(VectorIcon.ChevronLeft, UiStrings.Anim_PrevKey, (_, _) => JumpKey(-1)),
                _play,
                Ui.IconButton(VectorIcon.ChevronRight, UiStrings.Anim_NextKey, (_, _) => JumpKey(1)),
                Ui.IconButton(VectorIcon.SkipForward, UiStrings.Anim_Last, (_, _) => SetFrame(_scene.Length - 1)),
                _loop,
                Gap(),
                Ui.Label(UiStrings.Anim_Frame), _frameBox,
                Gap(),
                Ui.Label(UiStrings.Anim_Length), _lengthText, Ui.InfoBadge(UiStrings.Anim_LengthInfo),
                Gap(),
                Ui.Label(UiStrings.Anim_Fps), _fps,
            },
        };
        foreach (var c in transport.Children) c.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(transport, Dock.Top);
        var bottom = new DockPanel { Background = AppTheme.PanelBrush, Children = { transport, _timeline } };
        var stageHost = new DockPanel { Background = AppTheme.BackBrush, ClipToBounds = true };
        var toolBar = BuildToolBar();
        DockPanel.SetDock(toolBar, Dock.Left);
        stageHost.Children.Add(toolBar);
        stageHost.Children.Add(_stage);
        var (center, _, _) = MakeRowSplit(stageHost, bottom, fixedFirst: false, 230);

        // ── 오른쪽: 인스펙터
        _name.LostFocus += (_, _) => RenameSelected();
        _name.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            RenameSelected();
            _stage.Focus();
        };
        _visible.IsCheckedChanged += (_, _) =>
        {
            if (!_syncing && Selected is { } o) Change(null, () => o.Visible = _visible.On());
        };
        _parent.SelectionChanged += (_, _) => SetParentFromCombo();
        _pivotX = Ui.Num(-100000, 100000, 0, 70, decimals: 1, increment: 0.5m);
        _pivotY = Ui.Num(-100000, 100000, 0, 70, decimals: 1, increment: 0.5m);
        _pivotX.ValueChanged += (_, _) => SetPivot();
        _pivotY.ValueChanged += (_, _) => SetPivot();
        var pivotCenter = Ui.Button(UiStrings.Anim_PivotCenter, (_, _) => PivotPreset(0.5f, 0.5f));
        var pivotFoot = Ui.Button(UiStrings.Anim_PivotFoot, (_, _) => PivotPreset(0.5f, 1f));

        Grid Rows(params (string Label, Control Content)[] rows)
        {
            var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = "animLabel" }, new ColumnDefinition(GridLength.Star) } };
            foreach (var (label, content) in rows)
            {
                int row = grid.RowDefinitions.Count;
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var l = Ui.Label(label);
                l.VerticalAlignment = VerticalAlignment.Center;
                l.Margin = new Thickness(0, 0, 8, 0);
                Grid.SetRow(l, row);
                Grid.SetRow(content, row);
                Grid.SetColumn(content, 1);
                content.HorizontalAlignment = HorizontalAlignment.Left;
                grid.Children.Add(l);
                grid.Children.Add(content);
            }
            return grid;
        }
        Control Field(AnimProperty p, decimal min, decimal max, int decimals, decimal increment, string? unit = null)
        {
            var box = Ui.Num(min, max, (decimal)AnimObject.DefaultValue(p) * (p == AnimProperty.Opacity ? 100 : 1), 76, decimals, increment);
            if (unit is not null) box.Unit(unit);
            var mark = new KeyMark();
            var key = new Button { Content = mark, Padding = new Thickness(3), MinWidth = 0, MinHeight = 0, Background = Brushes.Transparent, Focusable = false }.Tip(UiStrings.Anim_KeyTip);
            key.Click += (_, _) => ToggleKey(p);
            box.ValueChanged += (_, _) =>
            {
                if (_syncing || Selected is not { } o) return;
                float v = (float)box.NumValue();
                if (p == AnimProperty.Opacity) v /= 100f;
                SetValue(o, p, v, "field:" + p);
            };
            _fields[p] = (box, mark);
            return Ui.Row(box, key);
        }
        var objectBox = Ui.Group(UiStrings.Anim_GroupObject, Rows(
            (UiStrings.Anim_Name, _name),
            (UiStrings.Anim_Parent, Ui.Row(_parent, Ui.InfoBadge(UiStrings.Anim_ParentInfo))),
            ("", _visible)));
        var positionBox = Ui.Group(UiStrings.Anim_GroupPosition, Rows(
            ("X", Field(AnimProperty.PositionX, -100000, 100000, 2, 1)),
            ("Y", Field(AnimProperty.PositionY, -100000, 100000, 2, 1)),
            ("Z", Field(AnimProperty.PositionZ, -100000, 100000, 2, 1))));
        var rotationBox = Ui.Group(UiStrings.Anim_GroupRotation, Rows(
            ("X", Field(AnimProperty.RotationX, -36000, 36000, 1, 5, "°")),
            ("Y", Field(AnimProperty.RotationY, -36000, 36000, 1, 5, "°")),
            ("Z", Field(AnimProperty.RotationZ, -36000, 36000, 1, 5, "°"))));
        var scaleBox = Ui.Group(UiStrings.Anim_GroupScale, Rows(
            (UiStrings.Anim_ScaleX, Field(AnimProperty.ScaleX, -100, 100, 2, 0.1m)),
            (UiStrings.Anim_ScaleY, Field(AnimProperty.ScaleY, -100, 100, 2, 0.1m)),
            (UiStrings.Anim_Opacity, Field(AnimProperty.Opacity, 0, 100, 0, 5, "%"))));
        var pivotBox = Ui.Group(UiStrings.Anim_GroupPivot, Rows(
            ("X", _pivotX),
            ("Y", _pivotY),
            ("", Ui.Row(pivotCenter, pivotFoot, Ui.InfoBadge(UiStrings.Anim_PivotInfo))),
            ("", _frameInfo)));
        _objectPanel.Children.AddRange([objectBox, positionBox, rotationBox, scaleBox, pivotBox]);

        _ppu = Ui.Num(0.01m, 10000, (decimal)_scene.PixelsPerUnit, 76, decimals: 2).Presets(1, 8, 16, 32, 64, 100).Tip(UiStrings.Anim_PpuTip);
        _ppu.ValueChanged += (_, _) =>
        {
            if (!_syncing) Change("ppu", () => _scene.PixelsPerUnit = (float)_ppu.NumValue());
        };
        _background = Ui.Button("", (_, _) => Dispatcher.UIThread.Post(PickBackground)).Tip(UiStrings.Anim_BackgroundTip);
        _background.Width = 64;
        _background.Height = 22;
        _perspective = Ui.Check(UiStrings.Anim_Perspective, true).Tip(UiStrings.Anim_PerspectiveTip);
        _perspective.IsCheckedChanged += (_, _) =>
        {
            if (!_syncing) Change(null, () => _scene.Perspective = _perspective.On());
        };
        _camera = Ui.Num(10, 100000, 400, 76, increment: 50).Tip(UiStrings.Anim_CameraTip);
        _camera.ValueChanged += (_, _) =>
        {
            if (!_syncing) Change("camera", () => _scene.CameraDistance = (float)_camera.NumValue());
        };
        var sceneBox = Ui.Group(UiStrings.Anim_GroupScene, Rows(
            (UiStrings.Anim_Ppu, _ppu),
            (UiStrings.Anim_Background, _background),
            (UiStrings.Anim_Camera, Ui.Row(_perspective, _camera, Ui.InfoBadge(UiStrings.Anim_CameraInfo)))));
        _exportScale = Ui.Num(1, 32, _scene.ExportScale, 60).Presets(1, 2, 4, 8, 16).Unit("×").Tip(UiStrings.Anim_ExportScaleTip);
        _exportScale.ValueChanged += (_, _) =>
        {
            if (_syncing) return;
            Change("exportScale", () => _scene.ExportScale = (int)_exportScale.NumValue());
            UpdateExportInfo();
        };
        _exportSmooth = Ui.Check(UiStrings.Anim_ExportSmooth, true).Tip(UiStrings.Anim_ExportSmoothTip);
        _exportSmooth.IsCheckedChanged += (_, _) =>
        {
            if (!_syncing) Change(null, () => _scene.ExportSmooth = _exportSmooth.On());
        };
        var export = Ui.Button(VectorIcon.Film, UiStrings.Anim_Export, (_, _) => Dispatcher.UIThread.Post(Export)).Tip(UiStrings.Anim_ExportTip);
        var exportBox = Ui.Group(UiStrings.Anim_GroupExport, Rows(
            (UiStrings.Anim_ExportScale, _exportScale),
            ("", _exportSmooth),
            ("", _exportInfo),
            ("", export)));
        // 게임 엔진으로: 오브젝트 나무·스프라이트 아틀라스·키 곡선 그대로(유니티 프리팹·클립, 고도 씬)
        var engineBox = Ui.Group(UiStrings.Anim_GroupEngine, Rows(
            ("", Ui.Row(
                Ui.Button(UiStrings.Anim_ExportUnity, (_, _) => Dispatcher.UIThread.Post(() => ExportEngine(AnimEngine.Unity))),
                Ui.Button(UiStrings.Anim_ExportGodot, (_, _) => Dispatcher.UIThread.Post(() => ExportEngine(AnimEngine.Godot))),
                Ui.InfoBadge(UiStrings.Anim_EngineInfo)))));
        var inspector = new StackPanel { Spacing = 2, Margin = new Thickness(6, 4, 8, 4), Children = { _objectPanel, sceneBox, engineBox, exportBox } };
        Grid.SetIsSharedSizeScope(inspector, true);
        var right = new ScrollViewer { Content = inspector, Background = AppTheme.PanelBrush, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

        var (inner, _, _) = MakeColumnSplit(center, right, fixedFirst: false, 330);
        var (objectsAndStage, _, _) = MakeColumnSplit(left, inner, fixedFirst: true, 270);
        var (columns, _, _) = MakeColumnSplit(BuildImportPane(), objectsAndStage, fixedFirst: true, 250);
        var root = (DockPanel)Content!;
        root.Children.Remove((Control)Body.Parent!);
        root.Children.Add(columns);

        // 단추 줄 왼쪽: 새로 만들기 · 열기 · 저장
        AddFooterLeft(Ui.Row(
            Ui.Button(VectorIcon.FilePlus, UiStrings.Anim_New, (_, _) => Dispatcher.UIThread.Post(NewScene)),
            Ui.Button(VectorIcon.FolderOpen, UiStrings.Anim_Open, (_, _) => Dispatcher.UIThread.Post(OpenFile)),
            Ui.Button(VectorIcon.Save, UiStrings.Anim_Save, (_, _) => Dispatcher.UIThread.Post(() => SaveFile(false))),
            Ui.Button(UiStrings.Anim_SaveAs, (_, _) => Dispatcher.UIThread.Post(() => SaveFile(true)))));

        // 그림 파일 끌어 놓기(창·탭 어디든) = 오브젝트로 넣기. 무대 위에서는 놓을 자리에 반투명 미리보기를 보이고 그 자리에 넣는다
        DragDrop.SetAllowDrop(this, true);
        AddRootHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.Handled = true;
            var files = DroppedFiles(e);
            e.DragEffects = files.Count > 0 ? DragDropEffects.Copy : DragDropEffects.None;
            ShowDropPreview(files, StagePoint(e));
        });
        AddRootHandler(DragDrop.DragLeaveEvent, (_, _) => ClearDropPreview());
        AddRootHandler(DragDrop.DropEvent, (_, e) =>
        {
            e.Handled = true;
            ClearDropPreview();
            var files = DroppedFiles(e);
            // 무대에 놓으면 놓은 자리에, 다른 곳이면 무대 가운데
            var at = StagePoint(e) is { } p ? _stage.ScenePoint(p) : (Vector?)null;
            if (files.Count > 0) Dispatcher.UIThread.Post(() => AddFiles(files, at));
        });
        AddRootHandler(KeyDownEvent, OnKey);
        Closing += (_, e) =>
        {
            if (!ConfirmDiscard()) e.Cancel = true;
        };
        Closed += (_, _) => _timer.Stop();
        _timer.Tick += (_, _) => Tick();

        RefreshAll();
    }

    private static Control Gap() => new Border { Width = 1, Height = 18, Background = AppTheme.BorderBrush, Margin = new Thickness(6, 0) };

    // ───────────── 상태 ─────────────

    internal AnimScene Scene => _scene;
    internal int Frame { get; private set; }
    internal AnimObject? Selected => _scene.Find(_selectedId);
    /// <summary>무대 도구(옮기기·돌리기·크기·피벗 — W·E·R·P).</summary>
    internal AnimTool Tool { get; private set; }

    internal void SetTool(AnimTool tool)
    {
        Tool = tool;
        foreach (var (t, b) in _toolButtons) b.IsChecked = t == tool;
        _stage.InvalidateVisual();
    }

    /// <summary>무대 왼쪽 세로 도구 막대(메인 그리기 화면과 같은 점 그림 아이콘 칸).</summary>
    private Control BuildToolBar()
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1 };
        foreach (var (tool, icon, tip) in new[]
                 {
                     (AnimTool.Move, Icons.For(ToolKind.Move), UiStrings.Anim_ToolMove),
                     (AnimTool.Rotate, Icons.AnimRotate, UiStrings.Anim_ToolRotate),
                     (AnimTool.Scale, Icons.AnimScale, UiStrings.Anim_ToolScale),
                     (AnimTool.Pivot, Icons.For(ToolKind.Pivot), UiStrings.Anim_ToolPivot),
                 })
        {
            var button = new ToggleButton
            {
                Content = MainForm.IconImage(icon, Icons.Size),
                Padding = new Thickness(2),
                Margin = new Thickness(1),
                MinWidth = 0,
                MinHeight = 0,
                HorizontalAlignment = HorizontalAlignment.Center,
                Focusable = false,
                IsChecked = tool == Tool,
            }.Tip(tip);
            button.Click += (_, _) => SetTool(tool);
            _toolButtons[tool] = button;
            stack.Children.Add(button);
        }
        return EditorLayout.ToolBar(stack);
    }

    /// <summary>타임라인에서 고른 키(오브젝트 id, 값 — null이면 오브젝트 줄의 그 프레임 키 모두, 프레임).</summary>
    internal (string ObjectId, AnimProperty? Property, int Frame)? SelectedKey { get; set; }

    /// <summary>고친 것이 있는지(저장하지 않음).</summary>
    internal bool Dirty => _dirty;

    internal void Select(AnimObject? o)
    {
        _selectedId = o?.Id;
        if (SelectedKey is { } k && k.ObjectId != _selectedId) SelectedKey = null;
        RefreshList();
        RefreshInspector();
        _stage.InvalidateVisual();
        _timeline.Rebuild();
    }

    /// <summary>접은 오브젝트(계층 목록과 타임라인이 같이 씀 — 접으면 둘 다 자손을 감춤).</summary>
    internal HashSet<string> Collapsed { get; } = new();

    internal void ToggleCollapsed(AnimObject o)
    {
        if (!Collapsed.Remove(o.Id)) Collapsed.Add(o.Id);
        _hierarchy.Rebuild();
        _timeline.Rebuild();
    }

    /// <summary>사용자가 고른 프레임으로 옮긴다. 재생 중이면 멈춰, 재생이 고른 프레임을 다른 프레임으로 바꾸지 않게 한다.</summary>
    internal void SetFrame(int frame)
    {
        StopPlayback();
        ShowFrame(frame);
    }

    /// <summary>재생 상태는 그대로 두고 프레임만 보인다(재생 진행·실행 취소).</summary>
    private void ShowFrame(int frame)
    {
        // 끝(마지막 키 다음 칸) 뒤로도 옮길 수 있다 — 거기서 값을 바꾸면 새 키가 생겨 길이가 늘어남
        Frame = Math.Clamp(frame, 0, MaxFrame);
        _syncing = true;
        try { _frameBox.Value = Frame; }
        finally { _syncing = false; }
        RefreshInspector();
        _stage.InvalidateVisual();
        _timeline.InvalidateVisual();
    }

    /// <summary>지금 프레임으로 옮길 수 있는 끝(타임라인 눈금 끝과 같음).</summary>
    internal const int MaxFrame = 99999;

    /// <summary>
    /// 장면을 고치기 전에 실행 취소 사본을 남긴다. <paramref name="merge"/>가 바로 앞과 같고 잠깐(1.5초) 안이면 남기지 않는다(숫자 상자를 끌거나 이어 치는 동안 한 단계).
    /// </summary>
    internal void PushUndo(string? merge = null)
    {
        long now = Environment.TickCount64;
        if (merge is not null && merge == _mergeKey && now - _mergeTime < 1500)
        {
            _mergeTime = now;
            return;
        }
        _mergeKey = merge;
        _mergeTime = now;
        _undo.Add(_scene.Clone());
        if (_undo.Count > UndoLimit) _undo.RemoveAt(0);
        _redo.Clear();
    }

    /// <summary>장면을 고쳤다: 고친 것으로 표시하고 모든 칸을 다시 그린다.</summary>
    internal void Edited()
    {
        _dirty = true;
        UpdateTitle();
        RefreshAll();
    }

    internal void Change(string? merge, Action mutate)
    {
        PushUndo(merge);
        mutate();
        Edited();
    }

    /// <summary>값을 바꾼다(키가 있거나 녹화 중이면 지금 프레임에 키 — <see cref="AnimObject.Set"/>).</summary>
    internal void SetValue(AnimObject o, AnimProperty p, float value, string? merge)
    {
        PushUndo(merge is null ? null : merge + o.Id);
        o.Set(p, value, Frame);
        Edited();
    }

    private void Undo() => Swap(_undo, _redo);

    private void Redo() => Swap(_redo, _undo);

    private void Swap(List<AnimScene> from, List<AnimScene> to)
    {
        if (from.Count == 0) return;
        to.Add(_scene);
        _scene = from[^1];
        from.RemoveAt(from.Count - 1);
        _mergeKey = null;
        SelectedKey = null;
        _dirty = true;
        UpdateTitle();
        ShowFrame(Frame);
        RefreshAll();
    }

    private void RefreshAll()
    {
        RefreshList();
        RefreshInspector();
        _stage.InvalidateVisual();
        _timeline.Rebuild();
    }

    private void UpdateTitle()
        => Title = UiStrings.Anim_Title + (_path is null ? "" : " — " + Path.GetFileName(_path)) + (_dirty ? " *" : "");

    // ───────────── 목록 ─────────────

    /// <summary>목록을 마지막으로 만든 상태(오브젝트·이름·보이기·부모·그림) — 같으면 고른 줄만 맞춘다(끄는 동안 매번 다시 만들지 않게).</summary>
    private string _listSignature = "";

    private void RefreshList()
    {
        var signature = string.Join("|", _scene.Objects.Select(o => $"{o.Id}:{o.Name}:{o.Visible}:{o.ParentId}:{o.Frames.FirstOrDefault()?.GetHashCode()}"));
        if (signature != _listSignature)
        {
            _listSignature = signature;
            _hierarchy.Rebuild();
        }
        if (Selected is { } o) _hierarchy.Reveal(o);
        _hierarchy.InvalidateVisual();
    }

    /// <summary>그림 없는 오브젝트를 만든다(<paramref name="parent"/>의 자식으로 — 원점에, null이면 무대 가운데) — 여러 오브젝트를 묶어 옮기고 돌리는 손잡이.</summary>
    internal void AddEmpty(AnimObject? parent)
    {
        var o = new AnimObject { Name = UniqueName(UiStrings.Anim_EmptyName), ParentId = parent?.Id };
        Change(null, () => _scene.Objects.Add(o));
        Select(o);
    }

    /// <summary>인스펙터의 이름 칸으로 가서 다 고른다(계층에서 두 번 누르기·이름 바꾸기).</summary>
    internal void FocusName()
    {
        _name.Focus();
        _name.SelectAll();
    }

    private void ShowAddMenu(Control anchor)
    {
        var items = new List<object>();
        var fromFile = new MenuItem { Header = UiStrings.Anim_AddFile, Icon = Ui.Icon(VectorIcon.FolderOpen, 14) };
        fromFile.Click += (_, _) => Dispatcher.UIThread.Post(AddFromFile);
        items.Add(fromFile);
        var docs = _documents();
        var fromDoc = new MenuItem { Header = UiStrings.Anim_AddDocument, Icon = Ui.Icon(VectorIcon.Image, 14), IsEnabled = docs.Count > 0 };
        foreach (var d in docs)
        {
            var item = new MenuItem { Header = d.Name };
            item.Click += (_, _) => AddProject(d.Project(), null);
            fromDoc.Items.Add(item);
        }
        items.Add(fromDoc);
        items.Add(new Separator());
        var empty = new MenuItem { Header = UiStrings.Anim_CreateEmpty, Icon = Ui.Icon(VectorIcon.Package, 14) };
        empty.Click += (_, _) => AddEmpty(null);
        items.Add(empty);
        PopupMenus.Show(anchor, items, PlacementMode.BottomEdgeAlignedLeft);
    }

    private void AddFromFile()
    {
        var paths = Ui.OpenFiles(this, UiStrings.Anim_AddFile, _folder(),
            new FileFilter(UiStrings.Anim_ImageFilter, "*.png", "*.gif", "*.webp", "*.apng", "*.jpg", "*.jpeg", "*.bmp", "*.chickxel"));
        AddFiles(paths);
    }

    /// <summary>파일들을 오브젝트로 넣는다. <paramref name="at"/>(장면 좌표)이 있으면 그 자리에(여럿이면 조금씩 비껴 — <see cref="DropOffset"/>).</summary>
    private void AddFiles(IReadOnlyList<string> paths, Vector? at = null)
    {
        int n = 0;
        foreach (var path in paths)
        {
            if (_loadFile(this, path, true) is not { } loaded || ImportObjects(loaded) is not { Count: > 0 } objects) continue;
            if (at is { } p) Place(Roots(objects, DropOffset(n)), p);
            n++;
            AddImported(objects, loaded.Project);
        }
    }

    /// <summary>여러 파일을 한 번에 놓을 때 <paramref name="index"/>번째 파일을 비끼는 거리(장면 좌표).</summary>
    private static Vector DropOffset(int index) => new(index * 4, index * 4);

    private static List<string> DroppedFiles(DragEventArgs e)
        => e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>()
            .Where(p => Path.GetExtension(p).ToLowerInvariant() is ".png" or ".gif" or ".webp" or ".apng" or ".jpg" or ".jpeg" or ".bmp" or ".chickxel").ToList() ?? [];

    /// <summary>
    /// 읽은 파일을 넣을 오브젝트로 만든다(장면에는 아직 넣지 않음). Chickxel 문서는 레이어 그대로(<see cref="AnimProjectImport"/> — 맨 위 단계 레이어마다
    /// 뿌리 오브젝트, 그 아래 레이어 나무 그대로, 캔버스 피벗이 장면 원점), 그림은 오브젝트 하나(피벗 = 그림 가운데, 위치 = 장면 원점).
    /// </summary>
    private static List<AnimObject> ImportObjects(AnimationImport loaded)
    {
        if (loaded.Project is { } project) return AnimProjectImport.FromProject(project);
        var frames = loaded.Frames;
        if (frames.Count == 0) return [];
        return
        [
            new AnimObject
            {
                Name = loaded.Name,
                Frames = [.. frames],
                FrameDurations = [.. Enumerable.Range(0, frames.Count).Select(i => i < loaded.Durations.Count ? Math.Max(1, loaded.Durations[i]) : 100)],
                PivotX = frames[0].Width / 2f,
                PivotY = frames[0].Height / 2f,
            },
        ];
    }

    /// <summary>뿌리 오브젝트와 놓기 전 위치(+ <paramref name="offset"/>) — <see cref="Place"/>로 놓을 자리만큼 옮긴다.</summary>
    private static List<(AnimObject Root, Vector Base)> Roots(IEnumerable<AnimObject> objects, Vector offset)
        => [.. objects.Where(o => o.ParentId is null)
            .Select(o => (o, new Vector(o.BaseValue(AnimProperty.PositionX), o.BaseValue(AnimProperty.PositionY)) + offset))];

    /// <summary>뿌리 오브젝트를 <paramref name="at"/>(장면 좌표)으로 옮긴다: 그림은 피벗이, 문서는 캔버스 피벗이 그 자리에 온다.</summary>
    private static void Place(IEnumerable<(AnimObject Root, Vector Base)> roots, Vector at)
    {
        foreach (var (root, start) in roots)
        {
            root.Values[AnimProperty.PositionX] = (float)Math.Round(start.X + at.X, 1);
            root.Values[AnimProperty.PositionY] = (float)Math.Round(start.Y + at.Y, 1);
        }
    }

    /// <summary>
    /// 만든 오브젝트를 장면 맨 앞에 넣고 첫 뿌리를 고른다. 그림 오브젝트 이름은 겹치지 않게 바꾼다. 문서이고 장면이 비어 있었으면 유닛당 픽셀을 그 문서 값으로.
    /// </summary>
    private void AddImported(List<AnimObject> objects, SpriteProject? project)
    {
        if (project is null)
            foreach (var o in objects) o.Name = UniqueName(o.Name);
        bool first = _scene.Objects.Count == 0;
        Change(null, () =>
        {
            _scene.Objects.AddRange(objects);
            if (first && project is not null) _scene.PixelsPerUnit = project.Sprite.PixelsPerUnit;
        });
        Select(objects.First(o => o.ParentId is null));
    }

    /// <summary>열린 문서를 레이어 그대로 넣는다(문서의 캔버스 피벗이 <paramref name="at"/>, 없으면 장면 원점에).</summary>
    private void AddProject(SpriteProject project, Vector? at)
    {
        var objects = AnimProjectImport.FromProject(project);
        if (objects.Count == 0) return;
        if (at is { } p) Place(Roots(objects, default), p);
        AddImported(objects, project);
    }

    // ───────────── 끌어 놓기 미리보기 ─────────────

    /// <summary>미리보기를 만든 파일 목록(줄바꿈으로 이음 — 같으면 다시 읽지 않음)과 그 뿌리 오브젝트(놓기 전 위치).</summary>
    private string? _dropKey;
    private List<(AnimObject Root, Vector Base)> _dropRoots = [];

    /// <summary>끄는 자리의 무대 좌표(무대 밖이면 null).</summary>
    private Avalonia.Point? StagePoint(DragEventArgs e)
        => e.GetPosition(_stage) is var p && new Rect(_stage.Bounds.Size).Contains(p) ? p : null;

    /// <summary>
    /// 끄는 파일이 무대 위에 있으면 놓을 때와 같은 오브젝트를 그 자리에 반투명으로 보인다(<see cref="AddFiles"/>와 같은 만들기·자리). 파일은 처음 한 번만
    /// 묻지 않고 읽는다(<c>interactive: false</c>). 무대 밖이면 미리보기를 지운다.
    /// </summary>
    private void ShowDropPreview(IReadOnlyList<string> files, Avalonia.Point? onStage)
    {
        if (onStage is not { } screen || files.Count == 0)
        {
            ClearDropPreview();
            return;
        }
        var key = string.Join('\n', files);
        if (key != _dropKey)
        {
            _dropKey = key;
            var objects = new List<AnimObject>();
            _dropRoots = [];
            int n = 0;
            foreach (var path in files)
            {
                if (_loadFile(this, path, false) is not { } loaded || ImportObjects(loaded) is not { Count: > 0 } imported) continue;
                _dropRoots.AddRange(Roots(imported, DropOffset(n)));
                n++;
                objects.AddRange(imported);
            }
            _stage.DropPreview = objects;
        }
        Place(_dropRoots, _stage.ScenePoint(screen));
        _stage.InvalidateVisual();
    }

    private void ClearDropPreview()
    {
        if (_dropKey is null) return;
        _dropKey = null;
        _dropRoots = [];
        _stage.DropPreview = null;
    }

    // ───────────── 가져오기 칸(파일 · 열린 문서) ─────────────

    private readonly FileBrowserPanel _browser;
    private readonly ListBox _docList = new() { Margin = new Thickness(2), Background = AppTheme.InputBrush };

    /// <summary>
    /// 맨 왼쪽 가져오기 칸: 위 단추로 '파일'(메인 창과 같은 파일 브라우저 — 두 번 누르거나 무대로 끌어 놓으면 넣음)과 '열린 문서'(탭 목록 — 두 번 누르거나 '넣기')를 바꿔 본다.
    /// </summary>
    private Control BuildImportPane()
    {
        _browser.FileActivated += (_, path) => Dispatcher.UIThread.Post(() => AddFiles([path]));
        _docList.DoubleTapped += (_, _) => AddSelectedDocument();
        var addDoc = Ui.Button(VectorIcon.Plus, UiStrings.Anim_AddSelected, (_, _) => AddSelectedDocument());
        var refresh = Ui.IconButton(VectorIcon.Refresh, UiStrings.Anim_RefreshDocuments, (_, _) => RefreshDocuments());
        var docTools = new DockPanel { Margin = new Thickness(4, 2) };
        DockPanel.SetDock(refresh, Dock.Right);
        docTools.Children.Add(refresh);
        docTools.Children.Add(addDoc);
        DockPanel.SetDock(docTools, Dock.Bottom);
        var docs = new DockPanel { Children = { docTools, _docList } };

        var host = new Border { Child = _browser };
        var files = new ToggleButton { Content = Ui.IconLabel(VectorIcon.FolderOpen, UiStrings.Anim_ImportFiles), IsChecked = true, Focusable = false };
        var opened = new ToggleButton { Content = Ui.IconLabel(VectorIcon.Image, UiStrings.Anim_ImportDocuments), Focusable = false };
        void Show(bool showFiles)
        {
            files.IsChecked = showFiles;
            opened.IsChecked = !showFiles;
            host.Child = showFiles ? _browser : docs;
            if (!showFiles) RefreshDocuments();
        }
        files.Click += (_, _) => Show(true);
        opened.Click += (_, _) => Show(false);
        var head = Ui.Row(files, opened, Ui.InfoBadge(UiStrings.Anim_ImportInfo));
        head.Margin = new Thickness(4, 4, 4, 2);
        DockPanel.SetDock(head, Dock.Top);
        return new DockPanel { Background = AppTheme.PanelBrush, Children = { head, host } };
    }

    /// <summary>열린 문서 목록을 다시 만든다(문서 탭이 바뀌었을 수 있음).</summary>
    private void RefreshDocuments()
    {
        _docList.Items.Clear();
        foreach (var d in _documents())
        {
            var thumb = MainForm.IconImage(ImageUtil.MakeThumbnail(d.Cover(), 40), 40);
            var name = new TextBlock { Text = d.Name, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(6, 0, 0, 0) };
            DockPanel.SetDock(thumb, Dock.Left);
            _docList.Items.Add(new ListBoxItem { Content = new DockPanel { Children = { thumb, name } }, Tag = d, Padding = new Thickness(3) });
        }
        if (_docList.Items.Count == 0)
            _docList.Items.Add(new ListBoxItem { Content = Ui.Label(UiStrings.PixelModel_NoDocuments), IsEnabled = false });
    }

    private void AddSelectedDocument()
    {
        if (_docList.SelectedItem is not ListBoxItem { Tag: AnimationSource d }) return;
        AddProject(d.Project(), null);
    }

    private string UniqueName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) name = UiStrings.Anim_ObjectDefault;
        if (_scene.Objects.All(o => o.Name != name)) return name;
        for (int i = 2; ; i++)
            if (_scene.Objects.All(o => o.Name != $"{name} {i}")) return $"{name} {i}";
    }

    internal void DuplicateSelected()
    {
        if (Selected is not { } o) return;
        var copy = o.Clone(newId: true);
        copy.Name = UniqueName(o.Name);
        Change(null, () => _scene.Objects.Insert(_scene.Objects.IndexOf(o) + 1, copy));
        Select(copy);
    }

    internal void RemoveSelected()
    {
        if (Selected is not { } o) return;
        Change(null, () =>
        {
            // 자식은 지운 오브젝트의 부모 아래로 옮긴다(화면 자리는 바뀔 수 있음)
            foreach (var c in _scene.Objects.Where(c => c.ParentId == o.Id)) c.ParentId = o.ParentId;
            _scene.Objects.Remove(o);
        });
        Select(null);
    }

    /// <summary>형제 사이에서 차례를 옮긴다(-1 = 위로 — 뒤에 그림, +1 = 아래로 — 앞에 그림).</summary>
    private void MoveSelected(int delta)
    {
        if (Selected is not { } o) return;
        var siblings = _scene.Objects.Where(s => s.ParentId == o.ParentId).ToList();
        int i = siblings.IndexOf(o), j = i + delta;
        if (j < 0 || j >= siblings.Count) return;
        // 아래로면 다음 형제의 그다음 앞, 위로면 앞 형제 앞
        var before = delta < 0 ? siblings[j] : j + 1 < siblings.Count ? siblings[j + 1] : null;
        Change(null, () => _scene.Move(o, _scene.Find(o.ParentId), before, Frame));
    }

    // ───────────── 인스펙터 ─────────────

    private void RefreshInspector()
    {
        _syncing = true;
        try
        {
            var o = Selected;
            _objectPanel.IsVisible = o is not null;
            if (o is not null)
            {
                if (!_name.IsFocused) _name.Text = o.Name;
                _visible.IsChecked = o.Visible;
                _parent.Items.Clear();
                _parent.Items.Add(new ComboBoxItem { Content = UiStrings.Anim_ParentNone, Tag = null });
                foreach (var p in _scene.Objects)
                    if (p != o && _scene.CanParent(o, p)) _parent.Items.Add(new ComboBoxItem { Content = p.Name, Tag = p.Id });
                _parent.SelectedItem = _parent.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string?)i.Tag == o.ParentId);
                foreach (var (p, (box, mark)) in _fields)
                {
                    float v = o.Evaluate(p, Frame);
                    box.Value = (decimal)Math.Round(p == AnimProperty.Opacity ? v * 100 : v, 3);
                    mark.State = o.TrackOf(p) is not { } t ? KeyMark.None : t.At(Frame) is not null ? KeyMark.Keyed : KeyMark.Animated;
                }
                _pivotX.Value = (decimal)o.PivotX;
                _pivotY.Value = (decimal)o.PivotY;
                _frameInfo.Text = o.Frames.FirstOrDefault() is { } f
                    ? string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_FrameInfo, f.Width, f.Height, o.Frames.Count)
                    : UiStrings.Anim_EmptyObject;
            }
            _ppu.Value = (decimal)_scene.PixelsPerUnit;
            _perspective.IsChecked = _scene.Perspective;
            _camera.IsEnabled = _scene.Perspective;
            _camera.Value = (decimal)_scene.CameraDistance;
            _background.Background = _scene.Background.A == 0 ? AppTheme.InputBrush : new SolidColorBrush(_scene.Background.ToColor());
            _background.Content = _scene.Background.A == 0 ? UiStrings.Anim_BackgroundNone : "";
            _fps.Value = _scene.Fps;
            _lengthText.Text = string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_LengthValue, _scene.Length, _scene.Length / (double)_scene.Fps);
            _exportScale.Value = _scene.ExportScale;
            _exportSmooth.IsChecked = _scene.ExportSmooth;
            UpdateExportInfo();
        }
        finally { _syncing = false; }
    }

    private void UpdateExportInfo()
        => _exportInfo.Text = string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_ExportInfo, _scene.Length, _scene.Fps);

    private void RenameSelected()
    {
        if (_syncing || Selected is not { } o) return;
        var name = (_name.Text ?? "").Trim();
        if (name.Length == 0 || name == o.Name) return;
        Change(null, () => o.Name = name);
    }

    private void SetParentFromCombo()
    {
        if (_syncing || Selected is not { } o || _parent.SelectedItem is not ComboBoxItem item) return;
        var id = (string?)item.Tag;
        if (id == o.ParentId) return;
        var parent = _scene.Find(id);
        if (!_scene.CanParent(o, parent)) return;
        Change(null, () => _scene.Move(o, parent, null, Frame));
    }

    private void SetPivot()
    {
        if (_syncing || Selected is not { } o) return;
        Change("pivot" + o.Id, () => (o.PivotX, o.PivotY) = ((float)_pivotX.NumValue(), (float)_pivotY.NumValue()));
    }

    private void PivotPreset(float fx, float fy)
    {
        if (Selected is not { Frames: [var first, ..] } o) return;
        Change(null, () => (o.PivotX, o.PivotY) = (first.Width * fx, first.Height * fy));
    }

    private void PickBackground()
    {
        if (Ui.PickColor(this, _scene.Background.A == 0 ? Color32.White : _scene.Background, UiStrings.Anim_Background) is { } c)
            Change(null, () => _scene.Background = c);
    }

    // ───────────── 키 ─────────────

    /// <summary>값 옆 키 단추: 지금 프레임에 키가 있으면 지우고, 없으면 지금 값으로 키를 넣는다.</summary>
    private void ToggleKey(AnimProperty p)
    {
        if (Selected is not { } o) return;
        Change(null, () =>
        {
            var track = o.Tracks.TryGetValue(p, out var t) ? t : o.Tracks[p] = new AnimTrack();
            if (track.At(Frame) is not null)
            {
                // 마지막 키를 지우면 그 값(지금 보이던 값)을 기본값으로 남긴다
                float now = o.Evaluate(p, Frame);
                track.Remove(Frame);
                if (track.Keys.Count == 0)
                {
                    o.Tracks.Remove(p);
                    o.Values[p] = now;
                }
            }
            else track.Set(new AnimKey(Frame, o.Evaluate(p, Frame)));
        });
    }

    /// <summary>고른 오브젝트의 모든 값에 지금 프레임 키를 넣는다(K).</summary>
    private void KeyAll()
    {
        if (Selected is not { } o) return;
        Change(null, () =>
        {
            foreach (var p in Enum.GetValues<AnimProperty>())
            {
                float v = o.Evaluate(p, Frame);
                var track = o.Tracks.TryGetValue(p, out var t) ? t : o.Tracks[p] = new AnimTrack();
                track.Set(new AnimKey(Frame, v, track.At(Frame)?.Ease ?? AnimEase.Linear));
            }
        });
    }

    /// <summary>타임라인에서 고른 키를 지운다(오브젝트 줄이면 그 프레임의 키 모두).</summary>
    internal void DeleteSelectedKey()
    {
        if (SelectedKey is not { } k || _scene.Find(k.ObjectId) is not { } o) return;
        Change(null, () =>
        {
            foreach (var (p, t) in o.Tracks.ToList())
            {
                if (k.Property is { } only && only != p) continue;
                float now = o.Evaluate(p, k.Frame);
                if (t.Remove(k.Frame) && t.Keys.Count == 0)
                {
                    o.Tracks.Remove(p);
                    o.Values[p] = now;
                }
            }
        });
        SelectedKey = null;
        _timeline.InvalidateVisual();
    }

    /// <summary>키의 모양(다음 키까지 바뀌는 모양)을 바꾼다(오브젝트 줄이면 그 프레임의 키 모두).</summary>
    internal void SetEase(AnimObject o, AnimProperty? property, int frame, AnimEase ease)
        => Change(null, () =>
        {
            foreach (var (p, t) in o.Tracks)
                if ((property is null || property == p) && t.At(frame) is { } key) t.Set(key with { Ease = ease });
        });

    /// <summary>앞(-1)·뒤(+1)의 키 프레임으로(고른 오브젝트가 있으면 그 오브젝트 키, 없으면 모든 키).</summary>
    private void JumpKey(int dir)
    {
        var objects = Selected is { } o ? [o] : _scene.Objects;
        var frames = objects.SelectMany(x => x.Tracks.Values).SelectMany(t => t.Keys).Select(k => k.Frame).Distinct().OrderBy(f => f).ToList();
        int? target = dir < 0 ? frames.LastOrDefault(f => f < Frame, -1) is var p and >= 0 ? p : null
            : frames.FirstOrDefault(f => f > Frame, -1) is var n and >= 0 ? n : null;
        if (target is { } t) SetFrame(t);
    }

    // ───────────── 재생 ─────────────

    private void TogglePlay()
    {
        if (_timer.IsEnabled)
        {
            StopPlayback();
            return;
        }
        if (Frame >= _scene.Length - 1) ShowFrame(0);
        _timer.Interval = TimeSpan.FromSeconds(1.0 / Math.Max(1, _scene.Fps));
        _timer.Start();
        _play.Content = new IconView(VectorIcon.Pause) { Width = 14, Height = 14 };
    }

    private void StopPlayback()
    {
        if (!_timer.IsEnabled) return;
        _timer.Stop();
        _play.Content = new IconView(VectorIcon.Play) { Width = 14, Height = 14 };
    }

    private void Tick()
    {
        if (Frame + 1 < _scene.Length) ShowFrame(Frame + 1);
        else if (_loop.On()) ShowFrame(0);
        else StopPlayback();
    }

    // ───────────── 키보드 ─────────────

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled || HostWindow.FocusManager?.GetFocusedElement() is TextBox) return;
        bool cmd = Ui.HasCommand(e.KeyModifiers), shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        switch (e.Key)
        {
            case Key.Z when cmd && !shift: Undo(); break;
            case Key.W when !cmd: SetTool(AnimTool.Move); break;
            case Key.E when !cmd: SetTool(AnimTool.Rotate); break;
            case Key.R when !cmd: SetTool(AnimTool.Scale); break;
            case Key.P when !cmd: SetTool(AnimTool.Pivot); break;
            case Key.Z when cmd && shift:
            case Key.Y when cmd: Redo(); break;
            case Key.S when cmd: SaveFile(shift); break;
            case Key.Space when !cmd: TogglePlay(); break;
            case Key.Left when !cmd: SetFrame(Frame - (shift ? 10 : 1)); break;
            case Key.Right when !cmd: SetFrame(Frame + (shift ? 10 : 1)); break;
            case Key.OemComma when !cmd: JumpKey(-1); break;
            case Key.OemPeriod when !cmd: JumpKey(1); break;
            case Key.K when !cmd: KeyAll(); break;
            case Key.D when cmd: DuplicateSelected(); break;
            case Key.Delete or Key.Back when !cmd:
                if (SelectedKey is not null) DeleteSelectedKey();
                else RemoveSelected();
                break;
            default: return;
        }
        e.Handled = true;
    }

    // ───────────── 파일 ─────────────

    /// <summary>고친 것이 있으면 저장할지 묻는다. 계속해도 되면 true(저장했거나 버림).</summary>
    internal bool ConfirmDiscard()
    {
        if (!_dirty || _confirmedClose || _scene.Objects.Count == 0) return true;
        var answer = Ui.Ask(this, UiStrings.Anim_UnsavedQuestion, UiStrings.Anim_Title, MessageButtons.YesNoCancel, MessageIcon.Question);
        if (answer == DialogResult.Cancel) return false;
        if (answer == DialogResult.Yes && !SaveFile(false)) return false;
        return true;
    }

    /// <summary>앱을 닫기 전(본 창이 물어봄): 물었으면 닫힐 때 다시 묻지 않는다.</summary>
    internal bool ConfirmCloseForApp()
    {
        if (!ConfirmDiscard()) return false;
        _confirmedClose = true;
        return true;
    }

    private void NewScene()
    {
        if (!ConfirmDiscard()) return;
        ReplaceScene(new AnimScene(), null);
    }

    private void OpenFile()
    {
        if (!ConfirmDiscard()) return;
        if (Ui.OpenFile(this, UiStrings.Anim_Open, _folder(), new FileFilter(UiStrings.Anim_FileFilter, "*" + AnimSceneFile.Extension)) is not { } path) return;
        try
        {
            ReplaceScene(AnimSceneFile.Load(path), path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or FormatException)
        {
            Ui.Error(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_OpenFailed, ex.Message));
        }
    }

    private void ReplaceScene(AnimScene scene, string? path)
    {
        _scene = scene;
        _path = path;
        _dirty = false;
        _undo.Clear();
        _redo.Clear();
        _selectedId = null;
        SelectedKey = null;
        UpdateTitle();
        SetFrame(0);
        _stage.Fit();
        RefreshAll();
    }

    private bool SaveFile(bool saveAs)
    {
        var path = _path;
        if (saveAs || path is null)
        {
            path = Ui.SaveFile(this, UiStrings.Anim_Save, _folder(), (_scene.Objects.FirstOrDefault()?.Name ?? "animation") + AnimSceneFile.Extension,
                AnimSceneFile.Extension, new FileFilter(UiStrings.Anim_FileFilter, "*" + AnimSceneFile.Extension));
            if (path is null) return false;
        }
        try
        {
            AnimSceneFile.Save(_scene, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_SaveFailed, ex.Message));
            return false;
        }
        _path = path;
        _dirty = false;
        UpdateTitle();
        return true;
    }

    // ───────────── 그림으로 만들기 ─────────────

    /// <summary>모든 프레임을 내보내기 배율로 그려(진행 창) 새 문서 탭으로 연다(그 뒤 내보내기는 여느 문서와 같음).</summary>
    private void Export()
    {
        if (_scene.Objects.Count == 0)
        {
            Ui.Info(this, UiStrings.Anim_ExportEmpty, UiStrings.Anim_Title);
            return;
        }
        var scene = _scene.Clone();
        // 캔버스가 없으니 모든 프레임에서 그림이 닿는 범위 크기로
        if (AnimRenderer.ContentBounds(scene) is not { } area)
        {
            Ui.Info(this, UiStrings.Anim_ExportEmpty, UiStrings.Anim_Title);
            return;
        }
        int scale = scene.ExportScale, w = area.Width * scale, h = area.Height * scale;
        if (w > PixelImage.MaxSize || h > PixelImage.MaxSize)
        {
            Ui.Info(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_ExportTooLarge, PixelImage.MaxSize), UiStrings.Anim_Title);
            return;
        }
        var frames = ProgressDialog<List<PixelImage>>.Run(this, UiStrings.Anim_Export, UiStrings.Anim_ExportProgress, scene.Length, (progress, token) =>
        {
            var list = new List<PixelImage>();
            var view = AnimView.Of(area, scale);
            for (int f = 0; f < scene.Length; f++)
            {
                token.ThrowIfCancellationRequested();
                var image = new PixelImage(w, h);
                AnimRenderer.Render(scene, f, image, view, scene.ExportSmooth ? 3 : 1);
                list.Add(image);
                progress.Report(f + 1);
            }
            return list;
        });
        if (frames is null) return;
        int ms = (int)Math.Round(1000.0 / scene.Fps);
        var name = _path is null ? UiStrings.Anim_Title : Path.GetFileNameWithoutExtension(_path);
        _openAsDocument(frames, [.. Enumerable.Repeat(Math.Max(1, ms), frames.Count)], name);
    }

    /// <summary>
    /// 게임 엔진 파일로 내보낸다(<see cref="AnimEngineExport"/>): 폴더를 고르고(엔진 프로젝트의 그림 폴더 등), 이미 있는 파일이면 덮어쓸지 묻는다.
    /// 이름은 저장한 애니메이션 파일 이름(없으면 맨 위 오브젝트 이름).
    /// </summary>
    private void ExportEngine(AnimEngine engine)
    {
        if (_scene.Objects.Count == 0)
        {
            Ui.Info(this, UiStrings.Anim_ExportEmpty, UiStrings.Anim_Title);
            return;
        }
        var title = engine == AnimEngine.Unity ? UiStrings.Anim_ExportUnity : UiStrings.Anim_ExportGodot;
        if (Ui.PickFolder(this, title, _engineFolder ?? _folder()) is not { } folder) return;
        _engineFolder = folder;
        var raw = _path is null ? _scene.Tree()[0].Object.Name : Path.GetFileNameWithoutExtension(_path);
        var name = string.Concat(raw.Split(Path.GetInvalidFileNameChars())).Trim();
        if (name.Length == 0) name = UiStrings.Anim_Title;
        var existing = AnimEngineExport.OutputPaths(folder, name, engine).Where(File.Exists).ToList();
        if (existing.Count > 0 && Ui.Ask(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_EngineOverwrite, string.Join("\n", existing.Select(Path.GetFileName))),
                title, MessageButtons.OKCancel, MessageIcon.Warning) != DialogResult.OK)
            return;
        try
        {
            var written = AnimEngineExport.Export(_scene.Clone(), folder, name, engine);
            Ui.Info(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_EngineDone, folder, string.Join("\n", written.Select(Path.GetFileName))), title);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, ex.Message);
        }
    }

    /// <summary>마지막으로 게임 엔진 파일을 내보낸 폴더(이 창이 열려 있는 동안).</summary>
    private string? _engineFolder;

    /// <summary>
    /// 값 옆 키 표시(마름모): 없음 = 흐린 테두리, 키가 있는 값 = 파란 테두리, 지금 프레임에 키 = 채운 파랑.
    /// </summary>
    internal sealed class KeyMark : Control
    {
        public const int None = 0, Animated = 1, Keyed = 2;
        private int _state;

        public KeyMark()
        {
            Width = Height = 12;
        }

        public int State
        {
            get => _state;
            set
            {
                if (_state == value) return;
                _state = value;
                InvalidateVisual();
            }
        }

        public override void Render(DrawingContext g)
            => VectorIcons.Draw(g, VectorIcon.Diamond, new Rect(Bounds.Size), Math.Min(Bounds.Width, Bounds.Height),
                _state == None ? AppTheme.DimTextBrush : AppTheme.AccentBrush, 2.2, filled: _state == Keyed);
    }
}
