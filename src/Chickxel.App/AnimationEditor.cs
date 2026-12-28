using System.Globalization;
using Vector3 = System.Numerics.Vector3;
using Avalonia.Platform.Storage;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;
using static Chickxel.App.EditorLayout;

namespace Chickxel.App;

/// <summary>
/// 애니메이션에 넣을 수 있는 열린 문서 하나: 탭 이름, 목록 썸네일(첫 프레임), 그 문서(레이어 그대로 넣음 — <see cref="AnimProjectImport"/>),
/// 디스크 파일(저장한 적 없으면 null — 배경 그림을 다음에 다시 읽을 경로).
/// </summary>
internal sealed record AnimationSource(string Name, Func<PixelImage> Cover, Func<SpriteProject> Project, string? Path);

/// <summary>파일에서 읽은 것: Chickxel 문서면 문서(레이어 그대로 넣음), 그 밖에는 프레임(합친 그림)과 프레임 길이.</summary>
internal sealed record AnimationImport(string Name, SpriteProject? Project, IReadOnlyList<PixelImage> Frames, IReadOnlyList<int> Durations);

/// <summary>
/// 애니메이션 작업 화면(유니티 애니메이션처럼): 그림 파일·열린 문서를 오브젝트로 무대에 놓고, 위치(X·Y·Z)·회전(X·Y·Z)·크기·불투명도를 키프레임으로 움직인다.
/// 그림은 픽셀 격자에 맞추지 않고 매끄럽게 움직이며 돌리면 픽셀도 함께 돈다(<see cref="AnimRenderer"/> — 출력은 그림 픽셀 하나를 여러 픽셀로 키워 그림).
/// 칸: 왼쪽 오브젝트 목록 | 무대 / 재생 줄 · 타임라인 | 오른쪽 인스펙터(선택한 오브젝트 · 장면 · 그림으로 만들기).
/// 값을 바꾸면: 그 값에 키가 있거나 녹화 중이면 지금 프레임에 키, 아니면 기본값(<see cref="AnimObject.Set"/>). 실행 취소는 장면 사본으로.
/// </summary>
internal sealed partial class AnimationEditor : DialogBase, IWorkspaceUndo, IWorkspaceBar
{
    private AnimScene _scene = new();
    private readonly Func<Visual, string, bool, AnimationImport?> _loadFile;
    private readonly Func<IReadOnlyList<AnimationSource>> _documents;
    private readonly Action<string, string?> _openInDraw;
    private readonly Action<IReadOnlyList<PixelImage>, IReadOnlyList<int>, string> _openAsDocument;
    private readonly Func<string?> _folder;

    private readonly AnimationStage _stage;
    private readonly AnimationTimeline _timeline;
    private readonly AnimationHierarchy _hierarchy;
    private readonly ToggleButton _loop, _graph;
    /// <summary>타임라인을 창 폭 전체로 넓히기(켜면 양옆 칸 아래까지 — <see cref="AppSettings.AnimWideTimeline"/>).</summary>
    private readonly ToggleButton _wide;
    /// <summary>프레임 사이도 이어 그리며 재생(<see cref="AppSettings.AnimSmoothPlayback"/>).</summary>
    private readonly CheckBox _smooth = Ui.Check(UiStrings.Anim_Smooth, App.Settings.AnimSmoothPlayback);
    private readonly Dictionary<AnimTool, ToggleButton> _toolButtons = new();
    private readonly Button _play;
    /// <summary>녹화 단추(<see cref="Recording"/>).</summary>
    private readonly Button _record = new() { Padding = new Thickness(7, 5), Focusable = false, BorderThickness = new Thickness(1) };
    private readonly NumericUpDown _frameBox, _fps;
    /// <summary>프레임 하나 길이(초 — 1 ÷ 초당 프레임). 넣으면 가장 가까운 정수 초당 프레임으로 바뀌고 이 칸도 그 값에 맞춰짐.</summary>
    private readonly NumericUpDown _frameSeconds;
    /// <summary>길이(마지막 키 다음 칸까지 — 정하지 않고 키에서 나옴): "16프레임 · 0.67초". 시계 단추 풍선 안에 보인다.</summary>
    private readonly TextBlock _lengthText = new() { VerticalAlignment = VerticalAlignment.Center, Foreground = AppTheme.DimTextBrush };
    /// <summary>재생 줄의 시계 단추: 누르면 길이·초당 프레임 풍선(<see cref="_timingFlyout"/>), 마우스를 올리면 둘 다 보임.</summary>
    private readonly Button _timing;
    private readonly Flyout _timingFlyout;
    private readonly DispatcherTimer _timer = new();
    /// <summary>재생 시계: 시작(또는 초당 프레임·이어 그리기를 바꾼) 때부터 흐른 시간 × 초당 프레임 = 나아간 프레임.</summary>
    private readonly System.Diagnostics.Stopwatch _clock = new();
    private double _playStart;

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
    private readonly CheckBox _exportSmooth, _exportInBetween;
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
    /// <param name="browser">가져오기 칸의 파일 브라우저(끌어 온 파일을 넣음 — 메인 창이 만들어 이름 바꾸기·지우기 알림을 이어 줌).</param>
    /// <param name="openInDraw">그리기 화면으로 가서 연다(파일 경로 또는 열린 문서 탭 이름, 고를 레이어 이름 — 없으면 null).</param>
    /// <param name="sourceProject">넣어 온 곳(파일 경로나 열린 문서 이름)의 열린 문서. 열려 있지 않으면 null, 두 번째 값이 true면 문서 파일을 그리기 탭으로 열어서.</param>
    public AnimationEditor(Func<Visual, string, bool, AnimationImport?> loadFile,
        Func<IReadOnlyList<AnimationSource>> documents, Action<IReadOnlyList<PixelImage>, IReadOnlyList<int>, string> openAsDocument, Func<string?> folder,
        FileBrowserPanel browser, Action<string, string?> openInDraw, Func<string, bool, SpriteProject?> sourceProject)
        : base(UiStrings.Anim_Title)
    {
        _loadFile = loadFile;
        _documents = documents;
        _openAsDocument = openAsDocument;
        _folder = folder;
        _browser = browser;
        _openInDraw = openInDraw;
        _sourceProject = sourceProject;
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
        _record.Click += (_, _) => SetRecording(!Recording);
        SetRecording(true);
        _loop = new ToggleButton { Content = new IconView(VectorIcon.Repeat) { Width = 14, Height = 14 }, Padding = new Thickness(5, 4), IsChecked = true, Focusable = false }
            .Tip(UiStrings.Anim_LoopTip);
        _smooth.Focusable = false;
        _smooth.Tip(UiStrings.Anim_SmoothTip);
        _smooth.IsCheckedChanged += (_, _) =>
        {
            App.Settings.AnimSmoothPlayback = _smooth.On();
            App.Settings.Save();
            if (_timer.IsEnabled) StartClock(Frame);
        };
        _graph = new ToggleButton { Content = new IconView(VectorIcon.ChartSpline) { Width = 14, Height = 14 }, Padding = new Thickness(5, 4), Focusable = false }
            .Tip(UiStrings.Anim_GraphTip);
        _graph.IsCheckedChanged += (_, _) =>
        {
            if (_timeline.GraphMode != _graph.On()) _timeline.ShowGraph(_graph.On());
        };
        _wide = new ToggleButton { Content = new IconView(VectorIcon.MoveHorizontal) { Width = 14, Height = 14 }, Padding = new Thickness(5, 4), Focusable = false }
            .Tip(UiStrings.Anim_WideTimelineTip);
        _wide.Click += (_, _) => SetWide(_wide.On());
        _popOut = new ToggleButton { Content = new IconView(VectorIcon.ExternalLink) { Width = 14, Height = 14 }, Padding = new Thickness(5, 4), Focusable = false }
            .Tip(UiStrings.Anim_TimelineWindowTip);
        _popOut.Click += (_, _) => SetTimelineWindow(_popOut.On());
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
            if (_timer.IsEnabled) StartClock(ViewFrame);
        };
        _frameSeconds = Ui.Num(0.0083m, 1, FrameSeconds(_scene.Fps), 76, decimals: 4, increment: 0.01m)
            .Presets(0.125m, 0.0833m, 0.0667m, 0.0417m, 0.0333m, 0.0167m).Unit(UiStrings.FrameLength_SecondsUnit).Tip(UiStrings.Anim_FrameSecondsTip);
        _frameSeconds.ValueChanged += (_, _) =>
        {
            if (_syncing || _frameSeconds.NumValue() <= 0) return;
            int fps = (int)Math.Clamp(Math.Round(1 / _frameSeconds.NumValue()), 1, 120);
            if (fps != _scene.Fps) _fps.Value = fps;
            else _frameSeconds.Value = FrameSeconds(fps);
        };
        _timingFlyout = TimingFlyout();
        _timing = Ui.IconButton(VectorIcon.Clock, null, (s, _) => PopupMenus.Show((Control)s!, _timingFlyout));
        var transport = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(4, 3),
            Children =
            {
                BuildActionBar(),
                Gap(),
                _record,
                Ui.IconButton(VectorIcon.SkipBack, UiStrings.Anim_First, (_, _) => SetFrame(0)),
                Ui.IconButton(VectorIcon.ChevronLeft, UiStrings.Anim_PrevKey, (_, _) => JumpKey(-1)),
                _play,
                Ui.IconButton(VectorIcon.ChevronRight, UiStrings.Anim_NextKey, (_, _) => JumpKey(1)),
                Ui.IconButton(VectorIcon.SkipForward, UiStrings.Anim_Last, (_, _) => SetFrame(_scene.Length - 1)),
                _loop, _smooth,
                Gap(),
                Ui.Label(UiStrings.Anim_Frame), _frameBox,
                _timing,
                Gap(),
                BuildEventBar(),
                Gap(),
                _graph, _wide, _popOut,
            },
        };
        foreach (var c in transport.Children) c.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(transport, Dock.Top);
        var bottom = new DockPanel { Background = AppTheme.PanelBrush, Children = { transport, _timeline } };
        _bottom = bottom;
        var stageHost = new DockPanel { Background = AppTheme.BackBrush, ClipToBounds = true };
        var toolBar = BuildToolBar();
        DockPanel.SetDock(toolBar, Dock.Left);
        stageHost.Children.Add(toolBar);
        // 도구 막대 오른쪽 위: 애니메이션 파일 탭 줄, 그 오른쪽 끝에 배경 그림·스냅 막대(본 창 탭에 넣으면 본 창 위 막대 AI 단추 옆으로 옮겨 감 — IWorkspaceBar)
        _snapRow = BuildSnapBar();
        _snapSlot.Child = _snapRow;
        DockPanel.SetDock(_snapSlot, Dock.Right);
        var stageTop = new DockPanel { Background = AppTheme.PanelBrush, Children = { _snapSlot, _tabStrip } };
        DockPanel.SetDock(stageTop, Dock.Top);
        InitTabs();
        stageHost.Children.Add(stageTop);
        stageHost.Children.Add(BuildStageArea(_stage));
        (_center, _centerRow, _centerSplitter) = MakeRowSplit(stageHost, bottom, fixedFirst: false, 230);
        var center = _center;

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
            if (!_syncing && Selected is { } o) SetActive(o, _visible.On());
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
                SetField(o, p, v);
            };
            _fields[p] = (box, mark);
            return Ui.Row(box, key);
        }
        var objectBox = Ui.Group(UiStrings.Anim_GroupObject, Rows(
            (UiStrings.Anim_Name, _name),
            (UiStrings.Anim_Parent, Ui.Row(_parent, Ui.InfoBadge(UiStrings.Anim_ParentInfo))),
            ("", _visible)));
        var positionBox = Ui.Group(UiStrings.Anim_GroupPosition, Rows(
            ("", SpaceToggle(FieldGroup.Position)),
            ("X", Field(AnimProperty.PositionX, -100000, 100000, 2, 1)),
            ("Y", Field(AnimProperty.PositionY, -100000, 100000, 2, 1)),
            ("Z", Field(AnimProperty.PositionZ, -100000, 100000, 2, 1))));
        var rotationBox = Ui.Group(UiStrings.Anim_GroupRotation, Rows(
            ("", SpaceToggle(FieldGroup.Rotation)),
            ("X", Field(AnimProperty.RotationX, -36000, 36000, 1, 5, "°")),
            ("Y", Field(AnimProperty.RotationY, -36000, 36000, 1, 5, "°")),
            ("Z", Field(AnimProperty.RotationZ, -36000, 36000, 1, 5, "°"))));
        var scaleBox = Ui.Group(UiStrings.Anim_GroupScale, Rows(
            ("", SpaceToggle(FieldGroup.Scale)),
            (UiStrings.Anim_ScaleX, Field(AnimProperty.ScaleX, -100, 100, 2, 0.1m)),
            (UiStrings.Anim_ScaleY, Field(AnimProperty.ScaleY, -100, 100, 2, 0.1m)),
            (UiStrings.Anim_Opacity, Field(AnimProperty.Opacity, 0, 100, 0, 5, "%"))));
        var pivotBox = Ui.Group(UiStrings.Anim_GroupPivot, Rows(
            ("X", _pivotX),
            ("Y", _pivotY),
            ("", Ui.Row(pivotCenter, pivotFoot, Ui.InfoBadge(UiStrings.Anim_PivotInfo))),
            ("", _frameInfo)));
        var clipBox = BuildClipBox(Rows);
        _objectPanel.Children.AddRange([objectBox, positionBox, rotationBox, scaleBox, clipBox, pivotBox]);

        _ppu = Ui.Num(0.01m, 10000, (decimal)_scene.PixelsPerUnit, 76, decimals: 2).Presets(1, 8, 16, 32, 64, 100).Tip(UiStrings.Anim_PpuTip);
        _ppu.ValueChanged += (_, _) =>
        {
            if (!_syncing) Change("ppu", () => _scene.PixelsPerUnit = (float)_ppu.NumValue());
        };
        _background = Ui.Button("", (_, _) => Dispatcher.UIThread.Post(PickBackground)).Tip(UiStrings.Anim_BackgroundTip);
        _background.Width = 64;
        _background.Height = 22;
        _perspective = Ui.Check(UiStrings.Anim_Perspective, false).Tip(UiStrings.Anim_PerspectiveTip);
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
        _exportSmooth = Ui.Check(UiStrings.Anim_ExportSmooth, false).Tip(UiStrings.Anim_ExportSmoothTip);
        _exportSmooth.IsCheckedChanged += (_, _) =>
        {
            if (!_syncing) Change(null, () => _scene.ExportSmooth = _exportSmooth.On());
        };
        _exportInBetween = Ui.Check(UiStrings.Anim_ExportInBetween, true).Tip(UiStrings.Anim_ExportInBetweenTip);
        _exportInBetween.IsCheckedChanged += (_, _) =>
        {
            if (!_syncing) Change(null, () => _scene.ExportInBetween = _exportInBetween.On());
        };
        var export = Ui.Button(VectorIcon.Film, UiStrings.Anim_Export, (_, _) => Dispatcher.UIThread.Post(Export)).Tip(UiStrings.Anim_ExportTip);
        var exportBox = Ui.Group(UiStrings.Anim_GroupExport, Rows(
            (UiStrings.Anim_ExportScale, _exportScale),
            ("", _exportSmooth),
            ("", _exportInBetween),
            ("", _exportInfo),
            ("", export)));
        BuildVfxInspector(Rows);
        BuildEventInspector(Rows);
        var inspector = new StackPanel { Spacing = 2, Margin = new Thickness(6, 4, 8, 4), Children = { _eventPanel, _vfxEffectPanel, _objectPanel, sceneBox, exportBox } };
        Grid.SetIsSharedSizeScope(inspector, true);
        var right = new ScrollViewer { Content = inspector, Background = AppTheme.PanelBrush, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

        var (inner, _, _) = MakeColumnSplit(center, BuildRightColumn(right), fixedFirst: false, 330);
        var (objectsAndStage, _, _) = MakeColumnSplit(left, inner, fixedFirst: true, 270);
        // 왼쪽 끝 칸(그리기와 같음): 가져오기 칸(파일 단추, 위) · 나눔 막대 · 효과 목록(효과 단추, 아래) — 따로 켜고 끄고, 둘 다면 위아래로 나눔
        _importPane = BuildImportPane();
        _effectsPane = BuildEffectsPane();
        _leftSplitter.IsVisible = false;
        _leftHost.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star) { MinHeight = EditorLayout.MinPanelSize });
        _leftHost.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _leftHost.RowDefinitions.Add(new RowDefinition(0, GridUnitType.Pixel));
        Grid.SetRow(_importPane, 0);
        Grid.SetRow(_leftSplitter, 1);
        Grid.SetRow(_effectsPane, 2);
        _leftHost.Children.Add(_importPane);
        _leftHost.Children.Add(_leftSplitter);
        _leftHost.Children.Add(_effectsPane);
        var (columns, importColumn, importSplitter) = MakeColumnSplit(_leftHost, objectsAndStage, fixedFirst: true, 250);
        _importFold = new EditorLayout.Fold(importColumn, columns, _leftHost, importSplitter) { Saved = 250 };
        SetLeftPanes(App.Settings.AnimFilesVisible, App.Settings.AnimEffectsVisible, animate: false);
        var root = (DockPanel)Content!;
        root.Children.Remove((Control)Body.Parent!);
        // 칸들 아래: 넓힌 타임라인 자리(켜면 재생 줄·타임라인이 가운데 칸에서 여기로 옮겨 와 양옆으로 펼쳐짐)
        _shell.RowDefinitions.Add(new RowDefinition(1, GridUnitType.Star));
        _shell.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _shell.RowDefinitions.Add(new RowDefinition(0, GridUnitType.Pixel));
        Grid.SetRow(_shellSplitter, 1);
        Grid.SetRow(_wideHost, 2);
        _shellSplitter.IsVisible = false;
        _shell.Children.Add(columns);
        _shell.Children.Add(_shellSplitter);
        _shell.Children.Add(_wideHost);
        root.Children.Add(_shell);
        if (App.Settings.AnimWideTimeline) SetWide(true, animate: false);

        // 단추 줄 왼쪽: 새로 만들기 · 열기 · 저장
        AddFooterLeft(Ui.Row(
            Ui.Button(VectorIcon.FilePlus, UiStrings.Anim_New, (_, _) => Dispatcher.UIThread.Post(NewScene)),
            Ui.Button(VectorIcon.FolderOpen, UiStrings.Anim_Open, (_, _) => Dispatcher.UIThread.Post(OpenFile)),
            EngineOpenButton(),
            Ui.Button(VectorIcon.Save, UiStrings.Anim_Save, (_, _) => Dispatcher.UIThread.Post(() => SaveFile(false))),
            Ui.Button(UiStrings.Anim_SaveAs, (_, _) => Dispatcher.UIThread.Post(() => SaveFile(true)))));
        // 단추 줄 오른쪽: 내보내기(Ctrl+E — 움직이는 그림·영상·Unity·Godot)
        AddFooter(Ui.Button(VectorIcon.Download, UiStrings.Anim_FileExport, (_, _) => Dispatcher.UIThread.Post(ExportFiles)).Tip(UiStrings.Anim_FileExportTip),
            CancelButtonControl);

        // 그림 파일 끌어 놓기(창·탭 어디든) = 오브젝트로 넣기. 무대 위에서는 놓을 자리에 반투명 미리보기를 보이고 그 자리에 넣는다
        DragDrop.SetAllowDrop(this, true);
        AddRootHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.Handled = true;
            // 효과 칸에서 끈 VFX: 오브젝트 효과(Alt·계층 줄 = 자식 VFX 오브젝트)
            if (_dragVfx is not null)
            {
                e.DragEffects = VfxDragOver(e) ? DragDropEffects.Copy : DragDropEffects.None;
                return;
            }
            // 열린 문서 목록에서 끈 문서
            if (_dragDoc is { } doc)
            {
                e.DragEffects = DragDropEffects.Copy;
                ShowDocumentPreview(doc, StagePoint(e));
                return;
            }
            var files = DroppedFiles(e);
            e.DragEffects = files.Count > 0 || DroppedEngineFiles(e).Count > 0 ? DragDropEffects.Copy : DragDropEffects.None;
            ShowDropPreview(files, StagePoint(e));
        });
        AddRootHandler(DragDrop.DragLeaveEvent, (_, _) =>
        {
            ClearDropPreview();
            _timeline.ShowEffectDrop(null);
            _hierarchy.ShowVfxDrop(null);
        });
        AddRootHandler(DragDrop.DropEvent, (_, e) =>
        {
            e.Handled = true;
            ClearDropPreview();
            if (_dragVfx is { } vfx)
            {
                VfxDrop(e, vfx);
                return;
            }
            // 무대에 놓으면 놓은 자리에, 다른 곳이면 무대 가운데
            var at = StagePoint(e) is { } p ? _stage.ScenePoint(p) : (Vector?)null;
            if (_dragDoc is { } doc)
            {
                _dragDoc = null;
                Dispatcher.UIThread.Post(() => AddProject(doc.Project(), doc.Path ?? doc.Name, at));
                return;
            }
            // 엔진 애니메이션 파일(Unity·Godot)은 오브젝트로 넣지 않고 새 애니메이션으로 연다
            var engineFiles = DroppedEngineFiles(e);
            if (engineFiles.Count > 0) Dispatcher.UIThread.Post(() => engineFiles.ForEach(f => OpenEnginePath(f)));
            var files = DroppedFiles(e);
            if (files.Count > 0) Dispatcher.UIThread.Post(() => AddFiles(files, at));
        });
        AddRootHandler(KeyDownEvent, OnKey);
        Closing += (_, e) =>
        {
            if (!ConfirmDiscardAll()) e.Cancel = true;
        };
        Closed += (_, _) =>
        {
            _timer.Stop();
            _timelineWindow?.Close();
        };
        // 작업 화면 탭을 바꾸면 떼어 낸 타임라인 창도 숨기고, 돌아오면 다시 띄운다
        OnScreenChanged += () =>
        {
            if (_timelineWindow is { } w && IsOnScreen != w.IsVisible)
            {
                if (IsOnScreen) w.Show(HostWindow);
                else w.Hide();
            }
        };
        // 애니메이션 탭으로 돌아오면 넣어 온 문서에서 바뀐 그림·피벗을 가져온다
        OnScreenChanged += () =>
        {
            if (IsOnScreen) Dispatcher.UIThread.Post(SyncSources);
        };
        _sourceTimer.Tick += (_, _) =>
        {
            _sourceTimer.Stop();
            SyncSources();
        };
        _timer.Tick += (_, _) => Tick();

        RefreshAll();
        RefreshTabs();
        RestoreTabs();
    }

    private static Control Gap() => new Border { Width = 1, Height = 18, Background = AppTheme.BorderBrush, Margin = new Thickness(6, 0) };

    /// <summary>시계 단추 풍선: 길이(프레임 · 초, 정하지 않고 키에서 나옴 — 정보박스), 초당 프레임 칸과 같은 값을 초로 넣는 프레임 길이 칸.</summary>
    private Flyout TimingFlyout()
    {
        var length = Ui.Row(_lengthText, Ui.InfoBadge(UiStrings.Anim_LengthInfo));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), ColumnSpacing = 8, RowSpacing = 6 };
        void Add(Control label, Control content, int row)
        {
            label.VerticalAlignment = content.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(label, row);
            Grid.SetRow(content, row);
            Grid.SetColumn(content, 1);
            grid.Children.Add(label);
            grid.Children.Add(content);
        }
        Add(Ui.Label(UiStrings.Anim_Length), length, 0);
        Add(Ui.Label(UiStrings.Anim_Fps), _fps, 1);
        Add(Ui.Label(UiStrings.Anim_FrameSeconds), _frameSeconds, 2);
        return new Flyout { Placement = PlacementMode.TopEdgeAlignedLeft, Content = grid };
    }

    /// <summary>초당 프레임 <paramref name="fps"/>의 프레임 하나 길이(초, 넷째 자리까지).</summary>
    private static decimal FrameSeconds(int fps) => Math.Round(1m / Math.Max(1, fps), 4);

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

    /// <summary>무대 손잡이 좌표계(유니티 Global·Local — X): true = 로컬(고른 오브젝트의 회전을 따른 축), false = 글로벌(장면 가로·세로).</summary>
    internal bool LocalSpace { get; private set; } = App.Settings.AnimLocalSpace;

    private readonly Button _spaceButton = new()
    {
        Padding = new Thickness(2),
        Margin = new Thickness(1),
        MinWidth = 0,
        MinHeight = 0,
        HorizontalAlignment = HorizontalAlignment.Center,
        Focusable = false,
    };

    internal void ToggleSpace()
    {
        LocalSpace = !LocalSpace;
        App.Settings.AnimLocalSpace = LocalSpace;
        UpdateSpaceButton();
        _stage.InvalidateVisual();
    }

    private void UpdateSpaceButton()
    {
        _spaceButton.Content = MainForm.IconImage(LocalSpace ? Icons.AnimLocal : Icons.AnimGlobal, Icons.Size);
        ToolTip.SetTip(_spaceButton, LocalSpace ? UiStrings.Anim_SpaceLocal : UiStrings.Anim_SpaceGlobal);
    }

    /// <summary>무대 왼쪽 세로 도구 막대(메인 그리기 화면과 같은 점 그림 아이콘 칸).</summary>
    /// <summary>왼쪽 가져오기 칸(파일·열린 문서) 접기·펴기 — 그리기 화면의 파일 칸처럼 도구 막대 맨 위 폴더 단추로.</summary>
    private EditorLayout.Fold? _importFold;

    private readonly ToggleButton _filesButton = new()
    {
        Content = MainForm.IconImage(Icons.Folder, Icons.Size),
        Padding = new Thickness(2),
        Margin = new Thickness(1),
        MinWidth = 0,
        MinHeight = 0,
        HorizontalAlignment = HorizontalAlignment.Center,
        Focusable = false,
        IsChecked = true,
    };

    /// <summary>왼쪽 끝 칸: 가져오기 칸(위) · 나눔 막대 · 효과 목록(아래).</summary>
    private readonly Grid _leftHost = new() { Background = AppTheme.PanelBrush };
    private readonly GridSplitter _leftSplitter = Splitter(GridResizeDirection.Rows);
    private Control _importPane = null!, _effectsPane = null!;
    /// <summary>둘 다 보일 때의 위·아래 높이(하나를 숨겼다 다시 켜면 되살림).</summary>
    private (GridLength Files, GridLength Effects) _leftRows = (new(1, GridUnitType.Star), new(1, GridUnitType.Star));

    /// <summary>도구 막대 효과 단추(그리기 도구 막대의 효과 목록 단추와 같은 그림): 왼쪽 끝 칸 아래에 애니메이션 효과 목록.</summary>
    private readonly ToggleButton _effectsButton = new()
    {
        Content = MainForm.IconImage(Icons.Effects, Icons.Size),
        Padding = new Thickness(2),
        Margin = new Thickness(1),
        MinWidth = 0,
        MinHeight = 0,
        HorizontalAlignment = HorizontalAlignment.Center,
        Focusable = false,
    };

    /// <summary>
    /// 왼쪽 끝 칸 안에 가져오기 칸(<paramref name="files"/>)과 효과 목록(<paramref name="effects"/>)을 켜고 끈다(그리기의 파일·효과 목록 칸과 같음):
    /// 켠 것만 보이고 둘 다면 위아래로 나누며(나눈 높이는 기억), 둘 다 끄면 칸을 접는다. 앱 설정에 남는다.
    /// </summary>
    private void SetLeftPanes(bool files, bool effects, bool animate)
    {
        var rows = _leftHost.RowDefinitions;
        // 둘 다 보이던 나눔은 기억(다시 둘 다 켜면 되살림)
        if (_leftSplitter.IsVisible && _importFold is { Shown: true }) _leftRows = (rows[0].Height, rows[2].Height);
        bool any = files || effects;
        if (any)
        {
            _importPane.IsVisible = files;
            _effectsPane.IsVisible = effects;
            _leftSplitter.IsVisible = files && effects;
            var fill = new GridLength(1, GridUnitType.Star);
            rows[0].Height = files ? (effects ? _leftRows.Files : fill) : new GridLength(0);
            rows[2].Height = effects ? (files ? _leftRows.Effects : fill) : new GridLength(0);
            rows[0].MinHeight = files ? EditorLayout.MinPanelSize : 0;
            rows[2].MinHeight = effects ? EditorLayout.MinPanelSize : 0;
        }
        _importFold?.Set(any, animate);
        _filesButton.IsChecked = files;
        _effectsButton.IsChecked = effects;
        var s = App.Settings;
        if (s.AnimFilesVisible == files && s.AnimEffectsVisible == effects) return;
        s.AnimFilesVisible = files;
        s.AnimEffectsVisible = effects;
        s.Save();
    }

    private Control BuildToolBar()
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1 };
        _filesButton.Tip(Localization.MainStrings.Ui_241);
        _filesButton.Click += (_, _) => SetLeftPanes(_filesButton.On(), _effectsButton.On(), animate: true);
        stack.Children.Add(_filesButton);
        _effectsButton.Tip(UiStrings.AnimFx_PaneTip);
        _effectsButton.Click += (_, _) => SetLeftPanes(_filesButton.On(), _effectsButton.On(), animate: true);
        stack.Children.Add(_effectsButton);
        stack.Children.Add(new Border { Height = 1, Margin = new Thickness(4, 3), Background = AppTheme.BorderBrush });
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
        // 도구 아래: 손잡이 좌표계(글로벌·로컬) 바꾸기
        stack.Children.Add(new Border { Height = 1, Margin = new Thickness(4, 3), Background = AppTheme.BorderBrush });
        _spaceButton.Click += (_, _) => ToggleSpace();
        UpdateSpaceButton();
        stack.Children.Add(_spaceButton);
        return EditorLayout.ToolBar(stack);
    }

    /// <summary>
    /// 무대 위 옵션 막대(메인 그리기 화면의 위 막대처럼): 옮기기·회전·크기 스냅 켜고 끄기 단추와 그 오른쪽 아래 화살표(우클릭도) = 간격 설정 팝업.
    /// 간격을 바꾸면 그 스냅이 켜진다. 설정은 앱 설정에 남는다.
    /// </summary>
    private Control BuildSnapBar()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        void Add(string text, string tip, string title, string unit, decimal min, decimal max, int decimals, decimal[] presets,
            Func<bool> get, Action<bool> set, Func<float> getStep, Action<float> setStep)
        {
            var toggle = new ToggleButton
            {
                Content = text,
                Padding = new Thickness(6, 2, 4, 2),
                MinHeight = 0,
                Focusable = false,
                VerticalAlignment = VerticalAlignment.Center,
                IsChecked = get(),
            }.Tip(tip);
            toggle.Click += (_, _) =>
            {
                set(toggle.On());
                App.Settings.Save();
            };
            Flyout Settings()
            {
                var step = Ui.Num(min, max, (decimal)getStep(), 70, decimals, decimals == 0 ? 1 : 0.25m).Presets(presets).Unit(unit);
                step.ValueChanged += (_, _) =>
                {
                    setStep((float)step.NumValue());
                    set(true);
                    toggle.IsChecked = true;
                    App.Settings.Save();
                };
                var panel = new StackPanel { Spacing = 4, Children = { Ui.Label(title, bold: true), Ui.Row(Ui.Label(UiStrings.Anim_SnapStep), step) } };
                return new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight, Content = panel };
            }
            var group = Ui.WithMenuArrow(toggle, UiStrings.ViewOption_SettingsTip, anchor => PopupMenus.Show(anchor, Settings()));
            toggle.ContextRequested += (_, e) =>
            {
                e.Handled = true;
                PopupMenus.Show(group, Settings());
            };
            row.Children.Add(group);
        }
        var s = App.Settings;
        // VFX 모습(Chickxel·Unity·Godot): 무대·미리보기의 VFX를 그 엔진으로 내보낸 모습으로(VFX 탭과 같은 설정 — 내보내기·그림으로 만들기와는 상관없음)
        row.Children.Add(VfxLookPicker.Create(_ =>
        {
            _stage.InvalidateVisual();
            _preview?.Invalidate();
        }));
        row.Children.Add(new Border { Width = 1, Height = 16, Margin = new Thickness(4, 0), Background = AppTheme.BorderBrush, VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(BuildBackdropToggle());
        row.Children.Add(new Border { Width = 1, Height = 16, Margin = new Thickness(4, 0), Background = AppTheme.BorderBrush, VerticalAlignment = VerticalAlignment.Center });
        Add(UiStrings.Anim_SnapMove, UiStrings.Anim_SnapMoveTip, UiStrings.Anim_SnapMoveTitle, "px", 0.01m, 1000, 2, [0.5m, 1, 2, 4, 8, 16],
            () => s.AnimSnapMove, v => s.AnimSnapMove = v, () => s.AnimSnapMoveStep, v => s.AnimSnapMoveStep = v);
        Add(UiStrings.Anim_SnapRotate, UiStrings.Anim_SnapRotateTip, UiStrings.Anim_SnapRotateTitle, "°", 0.1m, 180, 1, [1, 5, 10, 15, 30, 45, 90],
            () => s.AnimSnapRotate, v => s.AnimSnapRotate = v, () => s.AnimSnapRotateStep, v => s.AnimSnapRotateStep = v);
        Add(UiStrings.Anim_SnapScale, UiStrings.Anim_SnapScaleTip, UiStrings.Anim_SnapScaleTitle, "×", 0.01m, 10, 2, [0.05m, 0.1m, 0.25m, 0.5m, 1],
            () => s.AnimSnapScale, v => s.AnimSnapScale = v, () => s.AnimSnapScaleStep, v => s.AnimSnapScaleStep = v);
        return row;
    }

    /// <summary>배경 그림·스냅 막대(<see cref="BuildSnapBar"/>)와 창 안의 그 자리(탭 줄 오른쪽 끝 — 본 창 탭에 넣으면 비고 본 창 위 막대로 감).</summary>
    private readonly Control _snapRow;
    private readonly Border _snapSlot = new() { Padding = new Thickness(6, 2), BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(0, 0, 0, 2) };

    Control IWorkspaceBar.TakeBar()
    {
        _snapSlot.Child = null;
        _snapSlot.IsVisible = false;
        return _snapRow;
    }

    void IWorkspaceBar.ReturnBar()
    {
        _snapSlot.Child = _snapRow;
        _snapSlot.IsVisible = true;
    }

    // ───────────── 타임라인 넓히기(재생 줄 오른쪽 끝 단추) ─────────────

    private const int WideAnimationMs = 220;
    private readonly DockPanel _bottom;
    private readonly Grid _center;
    private readonly RowDefinition _centerRow;
    private readonly GridSplitter _centerSplitter;
    /// <summary>칸들(위) · 나눔 막대 · 넓힌 타임라인 자리(아래)로 나눈 창 내용.</summary>
    private readonly Grid _shell = new() { Background = AppTheme.PanelBrush };
    private readonly GridSplitter _shellSplitter = Splitter(GridResizeDirection.Rows);
    private readonly Border _wideHost = new() { Background = AppTheme.PanelBrush, ClipToBounds = true };
    /// <summary>화면 그리기에 맞춰 한 걸음씩 움직이는 중인지(<see cref="TopLevel.RequestAnimationFrame"/>).</summary>
    private bool _wideAnimating;
    private readonly System.Diagnostics.Stopwatch _wideClock = new();
    private Thickness _wideFrom, _wideTo;
    private double _wideMs;
    /// <summary>움직임이 끝나면 할 일(좁히기 = 타임라인을 가운데 칸으로 되돌림). 없으면 null.</summary>
    private Action? _wideDone;

    /// <summary>
    /// 타임라인 넓히기를 켜고 끈다. 켜면 재생 줄·타임라인을 지금 높이 그대로 창 아래 칸으로 옮기고, 가운데 칸 자리에서 양옆 칸 아래까지
    /// <see cref="WideAnimationMs"/>에 걸쳐 펼친다(빠르게 시작해 천천히 멈춤 — 무대 높이는 그대로, 양옆 칸만 그만큼 짧아짐).
    /// 끄면 거꾸로 가운데 칸 폭으로 접은 뒤 가운데 칸 아래로 되돌린다. 움직이는 중에 다시 누르면 지금 자리에서 되돌아간다.
    /// </summary>
    private void SetWide(bool wide, bool animate = true)
    {
        _wide.IsChecked = wide;
        if (App.Settings.AnimWideTimeline != wide)
        {
            App.Settings.AnimWideTimeline = wide;
            App.Settings.Save();
        }
        bool moved = ReferenceEquals(_bottom.Parent, _wideHost);
        if (wide)
        {
            _wideDone = null;
            if (!moved)
            {
                // 가운데 칸 안 자리(창 아래 칸 기준 좌우 여백)에서 시작한다
                var from = CenterInset();
                double height = TakeTimelineFromCenter();
                _shell.RowDefinitions[2].Height = new GridLength(height);
                _shellSplitter.IsVisible = true;
                _bottom.Margin = animate ? from : default;
                _wideHost.Child = _bottom;
            }
            AnimateWide(_bottom.Margin, default, animate);
        }
        else if (moved)
        {
            _wideDone = ReturnTimeline;
            AnimateWide(_bottom.Margin, CenterInset(), animate);
        }
    }

    /// <summary>창 아래 칸에서 가운데 칸 바깥(양옆 칸·나눔 막대)의 좌우 폭 — 타임라인을 가운데 칸 폭으로 보일 여백.</summary>
    private Thickness CenterInset()
    {
        if (_center.TranslatePoint(default, _shell) is not { } at || _shell.Bounds.Width <= 0) return default;
        return new Thickness(Math.Max(0, at.X), 0, Math.Max(0, _shell.Bounds.Width - at.X - _center.Bounds.Width), 0);
    }

    private void AnimateWide(Thickness from, Thickness to, bool animate)
    {
        _wideFrom = from;
        _wideTo = to;
        double span = Math.Max(Math.Abs(to.Left - from.Left), Math.Abs(to.Right - from.Right));
        double full = Math.Max(1, _shell.Bounds.Width - _center.Bounds.Width);
        // 움직일 거리에 비례(중간에 되돌리면 남은 만큼만)
        _wideMs = animate ? WideAnimationMs * Math.Min(1, span / full) : 0;
        _wideClock.Restart();
        // 작업 화면 탭에 넣었으면 내용이 메인 창에 있으므로 이 창이 아니라 내용의 창에서 그리기 차례를 받는다
        var top = _wideMs > 0 ? TopLevel.GetTopLevel(_shell) : null;
        if (top is null)
        {
            _wideAnimating = false;
            _wideMs = 0;
            StepWide();
            return;
        }
        if (_wideAnimating) return;
        _wideAnimating = true;
        top.RequestAnimationFrame(_ => StepWide());
    }

    /// <summary>움직임 한 걸음(화면을 그릴 때마다): 걸린 시간으로 여백을 정하고(ease-out), 끝나면 멈추고 남은 일을 한다.</summary>
    private void StepWide()
    {
        double t = _wideMs <= 0 ? 1 : Math.Min(1, _wideClock.Elapsed.TotalMilliseconds / _wideMs);
        double e = 1 - Math.Pow(1 - t, 3);
        _bottom.Margin = new Thickness(_wideFrom.Left + (_wideTo.Left - _wideFrom.Left) * e, 0, _wideFrom.Right + (_wideTo.Right - _wideFrom.Right) * e, 0);
        if (t < 1 && TopLevel.GetTopLevel(_shell) is { } top)
        {
            top.RequestAnimationFrame(_ => StepWide());
            return;
        }
        if (t < 1) _bottom.Margin = _wideTo;
        _wideAnimating = false;
        var done = _wideDone;
        _wideDone = null;
        done?.Invoke();
    }

    /// <summary>좁히기가 끝남: 재생 줄·타임라인을 창 아래 칸의 높이 그대로 가운데 칸 아래로 되돌린다.</summary>
    private void ReturnTimeline() => PutTimelineInCenter(TakeTimelineFromWide());

    /// <summary>넓힌 자리(창 아래 칸)에서 재생 줄·타임라인을 빼고 그 칸을 접는다. 돌려주는 값 = 있던 높이.</summary>
    private double TakeTimelineFromWide()
    {
        double height = _wideHost.Bounds.Height > 0 ? _wideHost.Bounds.Height : _shell.RowDefinitions[2].Height.Value;
        _wideHost.Child = null;
        _bottom.Margin = default;
        _shell.RowDefinitions[2].Height = new GridLength(0);
        _shellSplitter.IsVisible = false;
        return height;
    }

    /// <summary>가운데 칸에서 재생 줄·타임라인을 빼고 그 줄을 접는다. 돌려주는 값 = 있던 높이.</summary>
    private double TakeTimelineFromCenter()
    {
        double height = _bottom.Bounds.Height > 0 ? _bottom.Bounds.Height : _centerRow.Height.Value;
        _center.Children.Remove(_bottom);
        _centerSplitter.IsVisible = false;
        _centerRow.MinHeight = 0;
        _centerRow.Height = new GridLength(0);
        return height;
    }

    /// <summary>재생 줄·타임라인을 가운데 칸 아래(높이 <paramref name="height"/>)로 넣는다.</summary>
    private void PutTimelineInCenter(double height)
    {
        _centerRow.MinHeight = MinPanelSize;
        _centerRow.Height = new GridLength(Math.Max(MinPanelSize, height));
        _centerSplitter.IsVisible = true;
        Grid.SetRow(_bottom, 2);
        _center.Children.Add(_bottom);
    }

    // ───────────── 타임라인 창으로 떼기(재생 줄 오른쪽 끝 단추) ─────────────

    private readonly ToggleButton _popOut;
    /// <summary>재생 줄·타임라인을 담은 따로 창(떼어 냈을 때만, 아니면 null).</summary>
    private Window? _timelineWindow;
    /// <summary>떼어 낸 창 크기(앱을 켜 있는 동안 기억).</summary>
    private static Avalonia.Size s_timelineWindowSize = new(1280, 520);

    /// <summary>
    /// 재생 줄·타임라인을 따로 창으로 떼어 크게 보거나(무대는 가운데 칸을 다 씀) 창을 닫아 제자리로 되돌린다.
    /// 떼어 낸 동안 넓히기 단추는 쓰지 않고, 닫으면 넓히기 설정대로 돌아간다. 창 안의 단축키는 이 편집기 단축키 그대로.
    /// </summary>
    private void SetTimelineWindow(bool open)
    {
        _popOut.IsChecked = open;
        if (open == _timelineWindow is not null)
        {
            if (open) _timelineWindow!.Activate();
            return;
        }
        if (!open)
        {
            _timelineWindow!.Close();
            return;
        }
        // 넓히는 중이면 멈추고, 넓힌 자리나 가운데 칸에서 뺀다
        _wideDone = null;
        _wideMs = 0;
        _wideTo = default;
        double height = ReferenceEquals(_bottom.Parent, _wideHost) ? TakeTimelineFromWide() : TakeTimelineFromCenter();
        _wide.IsEnabled = false;
        var w = new Window
        {
            Title = UiStrings.Anim_TimelineWindow,
            Width = s_timelineWindowSize.Width,
            Height = s_timelineWindowSize.Height,
            MinWidth = 480,
            MinHeight = 200,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = AppTheme.PanelBrush,
            Content = _bottom,
        };
        w.HelpAt("animation");
        w.AddHandler(KeyDownEvent, OnKey);
        w.Closing += (_, _) => s_timelineWindowSize = w.ClientSize;
        w.Closed += (_, _) =>
        {
            _timelineWindow = null;
            w.Content = null;
            _popOut.IsChecked = false;
            _wide.IsEnabled = true;
            PutTimelineInCenter(height);
            if (_wide.On()) SetWide(true, animate: false);
        };
        _timelineWindow = w;
        w.Show(HostWindow);
    }

    // ───────────── 배경 그림(장면에서만 보는 참고용 — 그림으로 만들기·엔진 내보내기에는 들어가지 않음) ─────────────

    /// <summary>장면 뒤에 깔아 보는 참고 그림(설정의 경로에서 읽음 — 못 읽거나 없으면 null).</summary>
    internal PixelImage? Backdrop { get; private set; }

    /// <summary>배경 그림의 이름(파일 이름이나 고른 탭 이름 — 설정 팝업에 보임). 없으면 null.</summary>
    private string? _backdropName;

    /// <summary>배경 그림 파일을 읽는다(앱을 켤 때·다시 고를 때 — Chickxel 문서면 첫 프레임을 합친 그림). 못 읽으면 false.</summary>
    private bool LoadBackdrop(string? path, bool interactive)
    {
        Backdrop = null;
        _backdropName = null;
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
        if (_loadFile(this, path, interactive) is not { } loaded) return false;
        Backdrop = loaded.Project is { } project ? project.Flatten(0) : loaded.Frames.FirstOrDefault();
        if (Backdrop is not null) _backdropName = Path.GetFileName(path);
        return Backdrop is not null;
    }

    /// <summary>배경 그림 파일을 고른다(고르면 보이게 켬). 골랐으면 true.</summary>
    private bool PickBackdrop()
    {
        var path = Ui.OpenFile(this, UiStrings.Anim_BackdropPick, App.Settings.AnimBackdropPath is { } old ? Path.GetDirectoryName(old) : _folder(),
            new FileFilter(UiStrings.Anim_ImageFilter, "*.png", "*.gif", "*.webp", "*.apng", "*.jpg", "*.jpeg", "*.bmp", "*.chickxel"));
        if (path is null || !LoadBackdrop(path, true)) return false;
        App.Settings.AnimBackdropPath = path;
        App.Settings.AnimBackdropShown = true;
        App.Settings.Save();
        return true;
    }

    /// <summary>
    /// 열린 문서(탭)의 첫 프레임 합성을 배경 그림으로 쓴다(고르면 보이게 켬). 그 탭에 디스크 파일이 있으면 경로를 남겨 다음에 켤 때 다시 읽고,
    /// 저장한 적 없는 문서면 이번 작업 동안만 보인다(경로를 남기지 않음).
    /// </summary>
    private void PickBackdropFrom(AnimationSource source)
    {
        Backdrop = source.Cover();
        _backdropName = source.Name;
        App.Settings.AnimBackdropPath = source.Path;
        App.Settings.AnimBackdropShown = true;
        App.Settings.Save();
    }

    /// <summary>
    /// 배경 그림을 어디서 가져올지 고르는 메뉴(<paramref name="anchor"/> 아래): 파일에서…, 열린 문서에서(탭 목록). 열린 문서가 없으면 바로 파일 고르기.
    /// 골랐으면 <paramref name="picked"/>를 부른다.
    /// </summary>
    private void ShowBackdropSources(Control anchor, Action picked)
    {
        var docs = _documents();
        if (docs.Count == 0)
        {
            Dispatcher.UIThread.Post(() => { if (PickBackdrop()) picked(); });
            return;
        }
        var fromFile = new MenuItem { Header = UiStrings.Anim_AddFile, Icon = Ui.Icon(VectorIcon.FolderOpen, 14) };
        fromFile.Click += (_, _) => Dispatcher.UIThread.Post(() => { if (PickBackdrop()) picked(); });
        var fromDoc = new MenuItem { Header = UiStrings.Anim_AddDocument, Icon = Ui.Icon(VectorIcon.Image, 14) };
        foreach (var d in docs)
        {
            var item = new MenuItem { Header = d.Name };
            item.Click += (_, _) =>
            {
                PickBackdropFrom(d);
                picked();
            };
            fromDoc.Items.Add(item);
        }
        PopupMenus.Show(anchor, new List<object> { fromFile, fromDoc }, PlacementMode.BottomEdgeAlignedLeft);
    }

    /// <summary>
    /// 옵션 막대 "배경 그림" 단추: 켜고 끄기(그림이 아직 없으면 고르기부터), 화살표·우클릭 = 그림 바꾸기·불투명도·크기·위치·빼기 팝업.
    /// 그림은 장면 원점 기준 그림 픽셀 단위로 깔려 확대·화면 옮기기를 함께 따른다.
    /// </summary>
    private Control BuildBackdropToggle()
    {
        var s = App.Settings;
        if (s.AnimBackdropShown && !LoadBackdrop(s.AnimBackdropPath, false)) s.AnimBackdropShown = false;
        var toggle = new ToggleButton
        {
            Content = UiStrings.Anim_Backdrop,
            Padding = new Thickness(6, 2, 4, 2),
            MinHeight = 0,
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center,
            IsChecked = s.AnimBackdropShown,
        }.Tip(UiStrings.Anim_BackdropTip);
        toggle.Click += (_, _) =>
        {
            bool on = toggle.On();
            if (on && Backdrop is null && !LoadBackdrop(s.AnimBackdropPath, true))
            {
                // 그림이 없으면 어디서 가져올지부터 고른다(고르면 켜짐)
                toggle.IsChecked = false;
                ShowBackdropSources(toggle, () =>
                {
                    toggle.IsChecked = true;
                    _stage.InvalidateVisual();
                });
                return;
            }
            toggle.IsChecked = s.AnimBackdropShown = on;
            s.Save();
            _stage.InvalidateVisual();
        };
        Flyout Settings()
        {
            var name = new TextBlock
            {
                Text = Backdrop is not null ? _backdropName : UiStrings.Anim_BackdropNone,
                Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 200, TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Button? pick = null;
            pick = Ui.Button(UiStrings.Anim_BackdropPick, (_, _) => ShowBackdropSources(pick!, () =>
            {
                name.Text = _backdropName;
                toggle.IsChecked = true;
                _stage.InvalidateVisual();
            }));
            var opacity = Ui.Num(5, 100, s.AnimBackdropOpacity, 64).Presets(25, 50, 75, 100).Unit("%");
            var scale = Ui.Num(0.05m, 64, (decimal)s.AnimBackdropScale, 64, 2, 0.25m).Presets(0.5m, 1, 2, 4).Unit("×");
            var x = Ui.Num(-100000, 100000, (decimal)s.AnimBackdropX, 64, 1);
            var y = Ui.Num(-100000, 100000, (decimal)s.AnimBackdropY, 64, 1);
            void Apply()
            {
                s.AnimBackdropOpacity = (int)opacity.NumValue();
                s.AnimBackdropScale = (float)scale.NumValue();
                s.AnimBackdropX = (float)x.NumValue();
                s.AnimBackdropY = (float)y.NumValue();
                s.Save();
                _stage.InvalidateVisual();
            }
            foreach (var n in new[] { opacity, scale, x, y }) n.ValueChanged += (_, _) => Apply();
            var remove = Ui.Button(VectorIcon.Trash, UiStrings.Anim_BackdropRemove, (_, _) =>
            {
                Backdrop = null;
                _backdropName = null;
                s.AnimBackdropPath = null;
                s.AnimBackdropShown = false;
                s.Save();
                toggle.IsChecked = false;
                name.Text = UiStrings.Anim_BackdropNone;
                _stage.InvalidateVisual();
            });
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), ColumnSpacing = 8, RowSpacing = 4 };
            void Cell(Control c, int r, int col) { Grid.SetRow(c, r); Grid.SetColumn(c, col); grid.Children.Add(c); }
            Cell(Ui.Label(UiStrings.Anim_BackdropOpacity), 0, 0);
            Cell(opacity, 0, 1);
            Cell(Ui.Label(UiStrings.Anim_BackdropScale), 1, 0);
            Cell(scale, 1, 1);
            Cell(Ui.Label(UiStrings.Anim_BackdropCenter), 2, 0);
            Cell(Ui.Row(Ui.Label("X"), x, Ui.Label("Y"), y), 2, 1);
            var panel = new StackPanel
            {
                Spacing = 6,
                Children = { Ui.Row(Ui.Label(UiStrings.Anim_Backdrop, bold: true), Ui.InfoBadge(UiStrings.Anim_BackdropInfo)), Ui.Row(pick, name), grid, remove },
            };
            return new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight, Content = panel };
        }
        var group = Ui.WithMenuArrow(toggle, UiStrings.ViewOption_SettingsTip, anchor => PopupMenus.Show(anchor, Settings()));
        toggle.ContextRequested += (_, e) =>
        {
            e.Handled = true;
            PopupMenus.Show(group, Settings());
        };
        return group;
    }

    /// <summary>타임라인에서 고른 키들(고른 오브젝트 것만 — 다른 오브젝트를 고르면 그 오브젝트 키만 남김).</summary>
    internal HashSet<KeyRef> SelectedKeys { get; } = new();

    /// <summary>그 줄(값 — null이면 오브젝트의 모든 값)의 키들, <paramref name="frame"/>이 있으면 그 프레임 것만.</summary>
    internal static IEnumerable<KeyRef> KeysOf(AnimObject o, AnimProperty? property, int? frame = null)
        => o.Tracks.Where(t => property is null || t.Key == property)
            .SelectMany(t => t.Value.Keys.Where(k => frame is null || k.Frame == frame).Select(k => new KeyRef(o.Id, t.Key, k.Frame)));

    /// <summary>타임라인 그래프 보기 단추를 그래프 보기 상태에 맞춘다.</summary>
    internal void SyncGraphButton() => _graph.IsChecked = _timeline.GraphMode;

    /// <summary>고친 것이 있는지(저장하지 않음).</summary>
    internal bool Dirty => _dirty;

    /// <summary>계층 목록에서 함께 고른 오브젝트(Ctrl·Shift+누르기 — <see cref="Selected"/>도 들어 있음). 지우기·끌어 옮기기가 모두에 닿는다.</summary>
    private readonly HashSet<string> _selection = new();

    /// <summary>계층 목록에서 골랐는지(여럿 고르기 포함).</summary>
    internal bool IsSelected(AnimObject o) => o.Id == _selectedId || _selection.Contains(o.Id);

    /// <summary>고른 오브젝트 모두(목록 차례 — 지운 것은 빠짐).</summary>
    internal IReadOnlyList<AnimObject> SelectedObjects => [.. _scene.Objects.Where(IsSelected)];

    internal void Select(AnimObject? o) => SetSelection(o is null ? [] : [o], o);

    /// <summary>
    /// 여럿을 고른다: <paramref name="primary"/>가 인스펙터·무대·타임라인이 보이는 오브젝트(<see cref="Selected"/>), <paramref name="objects"/>는 계층 목록에서 함께 고른 것.
    /// </summary>
    internal void SetSelection(IEnumerable<AnimObject> objects, AnimObject? primary)
    {
        _selection.Clear();
        foreach (var o in objects) _selection.Add(o.Id);
        if (primary is not null) _selection.Add(primary.Id);
        _selectedId = primary?.Id;
        SelectedKeys.RemoveWhere(k => k.ObjectId != _selectedId);
        if (SelectedEffect is { } fx && fx.ObjectId != _selectedId) _selectedEffectId = null;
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
        ViewFrame = Frame;
        _syncing = true;
        try { _frameBox.Value = Frame; }
        finally { _syncing = false; }
        RefreshInspector();
        _stage.InvalidateVisual();
        _timeline.InvalidateVisual();
        // 켜짐 체크가 프레임마다 다를 수 있음
        _hierarchy.InvalidateVisual();
    }

    /// <summary>무대에 보이는 시점(프레임, 이어 그리며 재생하는 동안은 소수 — 아니면 <see cref="Frame"/>).</summary>
    internal double ViewFrame { get; private set; }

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

    private bool _refreshQueued;

    /// <summary>
    /// 끄는 동안 고쳤다: 무대는 바로 다시 그리고, 계층·인스펙터·타임라인은 쌓인 입력을 다 처리한 뒤 한 번만 맞춘다(마우스가 움직일 때마다 칸을 다시 만들지 않게).
    /// </summary>
    internal void EditedLive()
    {
        _dirty = true;
        _stage.InvalidateVisual();
        _preview.Invalidate();
        if (_refreshQueued) return;
        _refreshQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            _refreshQueued = false;
            UpdateTitle();
            RefreshAll();
        }, DispatcherPriority.Background);
    }

    internal void Change(string? merge, Action mutate)
    {
        PushUndo(merge);
        mutate();
        Edited();
    }

    /// <summary>
    /// 스킨을 입힌다(넣어 온 레이어의 스킨 중 이름이 <paramref name="name"/>인 것). <paramref name="o"/>가 고른 것 중 하나면 그 이름의 스킨이 있는 고른 것 모두에.
    /// 키가 아니라 오브젝트 설정(모든 애니메이션에 같음).
    /// </summary>
    internal void SetSkin(AnimObject o, string name)
    {
        var targets = (IsSelected(o) ? SelectedObjects.ToList() : [o]).Where(t => t.Skins.Any(k => k.Name == name)).ToList();
        Change(null, () =>
        {
            foreach (var t in targets) t.SetSkin(t.Skins.FindIndex(k => k.Name == name));
        });
    }

    /// <summary>
    /// 켜고 끈다(유니티 게임 오브젝트 켜기처럼 — 녹화 중이면 지금 프레임에 켜짐 키, 아니면 처음 상태). <paramref name="o"/>가 고른 것 중 하나면 고른 것 모두를.
    /// </summary>
    internal void SetActive(AnimObject o, bool on)
    {
        var targets = IsSelected(o) ? SelectedObjects.ToList() : [o];
        Change(null, () =>
        {
            foreach (var t in targets) Put(t, AnimProperty.Active, on ? 1 : 0);
        });
    }

    /// <summary>값을 바꾼다(<see cref="Put"/> — 녹화 중이면 지금 프레임에 키, 아니면 처음 상태).</summary>
    internal void SetValue(AnimObject o, AnimProperty p, float value, string? merge)
    {
        PushUndo(merge is null ? null : merge + o.Id);
        Put(o, p, value);
        Edited();
    }

    /// <summary>
    /// 녹화(재생 줄의 빨간 원 단추 — 유니티 녹화처럼). 켜져 있으면 무대·인스펙터에서 바꾼 값이 지금 프레임의 키가 되고, 꺼져 있으면 키 없이 처음 상태를 바꾼다
    /// (<see cref="AnimObject.SetUnrecorded"/>). 탭을 열 때마다 켜진 채로 시작한다.
    /// </summary>
    internal bool Recording { get; private set; } = true;

    /// <summary>무대·인스펙터의 값 바꾸기 하나: 녹화 중이면 지금 프레임에 키, 아니면 처음 상태(움직임은 그만큼 같이 옮겨 모양 유지).</summary>
    internal void Put(AnimObject o, AnimProperty p, float value)
    {
        if (Recording) o.Set(p, value, Frame);
        else o.SetUnrecorded(p, value, Frame);
    }

    private void SetRecording(bool on)
    {
        Recording = on;
        _record.Content = RecordMark(on);
        if (on) _record.BorderBrush = RecordBrush;
        else _record.ClearValue(BorderBrushProperty);
        _record.Tip(on ? UiStrings.Anim_RecordOnTip : UiStrings.Anim_RecordOffTip);
    }

    private static readonly IBrush RecordBrush = new SolidColorBrush(Color.FromRgb(229, 72, 77));

    /// <summary>녹화 단추 그림: 켜짐 = 빨간 동그라미, 꺼짐 = 회색 테두리 동그라미.</summary>
    private static Control RecordMark(bool on) => new Avalonia.Controls.Shapes.Ellipse
    {
        Width = 12,
        Height = 12,
        Fill = on ? RecordBrush : null,
        Stroke = on ? null : AppTheme.DimTextBrush,
        StrokeThickness = 1.6,
    };

    // ───────────── 인스펙터 값 기준(로컬·글로벌) ─────────────

    private enum FieldGroup { None = -1, Position, Rotation, Scale }

    private static FieldGroup GroupOf(AnimProperty p) => p switch
    {
        AnimProperty.PositionX or AnimProperty.PositionY or AnimProperty.PositionZ => FieldGroup.Position,
        AnimProperty.RotationX or AnimProperty.RotationY or AnimProperty.RotationZ => FieldGroup.Rotation,
        AnimProperty.ScaleX or AnimProperty.ScaleY or AnimProperty.Opacity => FieldGroup.Scale,
        _ => FieldGroup.None,
    };

    /// <summary>그 묶음의 값을 글로벌(장면 기준)로 보이고 고치는지 — 묶음마다 설정에 남김.</summary>
    private static bool IsGlobal(FieldGroup g) => g switch
    {
        FieldGroup.Position => App.Settings.AnimGlobalPosition,
        FieldGroup.Rotation => App.Settings.AnimGlobalRotation,
        FieldGroup.Scale => App.Settings.AnimGlobalScale,
        _ => false,
    };

    private static void SetGlobal(FieldGroup g, bool on)
    {
        switch (g)
        {
            case FieldGroup.Position: App.Settings.AnimGlobalPosition = on; break;
            case FieldGroup.Rotation: App.Settings.AnimGlobalRotation = on; break;
            case FieldGroup.Scale: App.Settings.AnimGlobalScale = on; break;
        }
    }

    /// <summary>묶음 맨 위의 로컬·글로벌 단추(무대 손잡이 좌표계 단추와 같은 그림): 누르면 바꾸고 숫자 칸을 그 기준 값으로 다시 채운다.</summary>
    private Control SpaceToggle(FieldGroup g)
    {
        var button = new Button { Padding = new Thickness(4, 1), MinWidth = 0, MinHeight = 0, Focusable = false };
        void Update()
        {
            bool global = IsGlobal(g);
            var icon = MainForm.IconImage(global ? Icons.AnimGlobal : Icons.AnimLocal, Icons.Size);
            icon.Width = icon.Height = 16;
            var label = Ui.Label(global ? UiStrings.Anim_FieldsGlobal : UiStrings.Anim_FieldsLocal);
            label.VerticalAlignment = VerticalAlignment.Center;
            button.Content = Ui.Row(icon, label);
            ToolTip.SetTip(button, global ? UiStrings.Anim_FieldsGlobalTip : UiStrings.Anim_FieldsLocalTip);
        }
        button.Click += (_, _) =>
        {
            SetGlobal(g, !IsGlobal(g));
            Update();
            RefreshInspector();
        };
        Update();
        return button;
    }

    private static readonly AnimProperty[] PositionAxes = [AnimProperty.PositionX, AnimProperty.PositionY, AnimProperty.PositionZ];
    private static readonly AnimProperty[] RotationAxes = [AnimProperty.RotationX, AnimProperty.RotationY, AnimProperty.RotationZ];

    /// <summary>위치·회전 속성의 축 번호(X = 0, Y = 1, Z = 2).</summary>
    private static int AxisOf(AnimProperty p) => Array.IndexOf(PositionAxes, p) is >= 0 and var i ? i : Array.IndexOf(RotationAxes, p);

    private static float Axis(Vector3 v, AnimProperty p) => AxisOf(p) switch { 0 => v.X, 1 => v.Y, _ => v.Z };

    private static Vector3 WithAxis(Vector3 v, AnimProperty p, float value)
        => AxisOf(p) switch { 0 => v with { X = value }, 1 => v with { Y = value }, _ => v with { Z = value } };

    /// <summary>숫자 칸에 보일 값: 그 묶음이 글로벌이면 장면 기준 값(불투명도는 0~1).</summary>
    private float ShownValue(AnimObject o, AnimProperty p)
    {
        var g = GroupOf(p);
        if (!IsGlobal(g)) return o.Evaluate(p, Frame);
        return p switch
        {
            AnimProperty.Opacity => _scene.OpacityOf(o, Frame),
            AnimProperty.ScaleX => _scene.GlobalScale(o, Frame).X,
            AnimProperty.ScaleY => _scene.GlobalScale(o, Frame).Y,
            _ => Axis(g == FieldGroup.Position ? _scene.GlobalPosition(o, Frame) : _scene.GlobalRotation(o, Frame), p),
        };
    }

    /// <summary>
    /// 숫자 칸에서 고친 값을 넣는다. 로컬이면 그 값 그대로, 글로벌이면 장면 기준 값을 부모 기준으로 바꿔 넣는다
    /// (부모가 돌아 있으면 한 축을 고쳐도 다른 축 값이 같이 바뀜 — 실제로 바뀐 값만 넣음). 한 번에 되돌림.
    /// </summary>
    private void SetField(AnimObject o, AnimProperty p, float value)
    {
        var g = GroupOf(p);
        if (!IsGlobal(g))
        {
            SetValue(o, p, value, "field:" + p);
            return;
        }
        (AnimProperty Property, float Value)[] values;
        if (p == AnimProperty.Opacity) values = [(p, _scene.LocalOpacity(o, value, Frame))];
        else if (g == FieldGroup.Scale)
        {
            var s = _scene.GlobalScale(o, Frame);
            var local = _scene.LocalScale(o, p == AnimProperty.ScaleX ? s with { X = value } : s with { Y = value }, Frame);
            values = [(AnimProperty.ScaleX, local.X), (AnimProperty.ScaleY, local.Y)];
        }
        else
        {
            var axes = g == FieldGroup.Position ? PositionAxes : RotationAxes;
            var local = g == FieldGroup.Position
                ? _scene.LocalPosition(o, WithAxis(_scene.GlobalPosition(o, Frame), p, value), Frame)
                : _scene.LocalRotation(o, WithAxis(_scene.GlobalRotation(o, Frame), p, value), Frame);
            values = [(axes[0], local.X), (axes[1], local.Y), (axes[2], local.Z)];
        }
        var changed = values.Select(v => (v.Property, Value: MathF.Round(v.Value, 4)))
            .Where(v => MathF.Abs(v.Value - o.Evaluate(v.Property, Frame)) >= 1e-4f).ToList();
        if (changed.Count == 0)
        {
            RefreshInspector();
            return;
        }
        PushUndo("field:" + p + o.Id);
        foreach (var (property, v) in changed) Put(o, property, v);
        Edited();
    }

    private void Undo() => Swap(_undo, _redo);

    private void Redo() => Swap(_redo, _undo);

    bool IWorkspaceUndo.UndoStep()
    {
        if (_undo.Count == 0) return false;
        Undo();
        return true;
    }

    bool IWorkspaceUndo.RedoStep()
    {
        if (_redo.Count == 0) return false;
        Redo();
        return true;
    }

    private void Swap(List<AnimScene> from, List<AnimScene> to)
    {
        if (from.Count == 0) return;
        to.Add(_scene);
        _scene = from[^1];
        from.RemoveAt(from.Count - 1);
        _mergeKey = null;
        SelectedKeys.Clear();
        SelectedEvents.Clear();
        _dirty = true;
        UpdateTitle();
        ShowFrame(Frame);
        RefreshAll();
    }

    private void RefreshAll()
    {
        _preview.Invalidate();
        RefreshActions();
        RefreshList();
        RefreshInspector();
        _stage.InvalidateVisual();
        _timeline.Rebuild();
    }

    private void UpdateTitle()
    {
        Title = UiStrings.Anim_Title + (_path is null ? "" : " — " + Path.GetFileName(_path)) + (_dirty ? " *" : "");
        RefreshTabs();
    }

    // ───────────── 목록 ─────────────

    /// <summary>
    /// 목록을 마지막으로 만든 장면과 상태(오브젝트·이름·보이기·부모·그림) — 같으면 고른 줄만 맞춘다(끄는 동안 매번 다시 만들지 않게). 장면이 바뀌면(실행 취소·열기 —
    /// 오브젝트가 사본으로 바뀜) 글자가 같아도 다시 만든다(목록이 옛 오브젝트를 들고 있으면 고른 줄이 칠해지지 않음).
    /// </summary>
    private string _listSignature = "";
    private AnimScene? _listScene;

    private void RefreshList()
    {
        var signature = string.Join("|", _scene.Objects.Select(o => $"{o.Id}:{o.Name}:{o.Visible}:{o.ParentId}:{o.Frames.FirstOrDefault()?.GetHashCode()}"));
        if (signature != _listSignature || _scene != _listScene)
        {
            _listSignature = signature;
            _listScene = _scene;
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
            item.Click += (_, _) => AddProject(d.Project(), d.Path ?? d.Name, null);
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
            new FileFilter(UiStrings.Anim_ImageFilter, [.. InsertExtensions.Select(ext => "*" + ext)]));
        AddFiles(paths);
    }

    /// <summary>파일들을 오브젝트로 넣는다. <paramref name="at"/>(장면 좌표)이 있으면 그 자리에(여럿이면 조금씩 비껴 — <see cref="DropOffset"/>).</summary>
    private void AddFiles(IReadOnlyList<string> paths, Vector? at = null)
    {
        int n = 0;
        foreach (var path in paths)
        {
            if (_loadFile(this, path, true) is not { } loaded || ImportObjects(loaded) is not { Count: > 0 } objects) continue;
            if (at is { } p) Place(Roots(objects, DropOffset(n) + CenterOffset(loaded)), p);
            n++;
            AddImported(objects, loaded.Project, path);
            MarkRecent(path);
        }
    }

    /// <summary>여러 파일을 한 번에 놓을 때 <paramref name="index"/>번째 파일을 비끼는 거리(장면 좌표).</summary>
    private static Vector DropOffset(int index) => new(index * 4, index * 4);

    /// <summary>놓을 자리에 문서는 캔버스 가운데가 오게(뿌리 위치가 캔버스 피벗 기준이므로 피벗에서 가운데까지 거꾸로 옮김). 그림은 피벗이 이미 가운데.</summary>
    private static Vector CenterOffset(AnimationImport loaded) => loaded.Project is { } project ? CenterOffset(project) : default;

    /// <summary>문서의 캔버스 피벗에서 캔버스 가운데까지(놓을 자리에 문서 가운데가 오게 — 파일로 끌어 넣을 때와 같음).</summary>
    private static Vector CenterOffset(SpriteProject project)
    {
        var pivot = project.GetFramePivot(0);
        return new Vector(project.Width * (pivot.X - 0.5), project.Height * (0.5 - pivot.Y));
    }

    /// <summary>오브젝트로 넣을 수 있는 파일(그림·움직이는 그림·Chickxel 문서)의 확장자 — 파일 고르기 창·끌어 놓기·최근 사용 목록이 같이 쓴다.</summary>
    private static readonly string[] InsertExtensions = [".png", ".gif", ".webp", ".apng", ".jpg", ".jpeg", ".bmp", ".chickxel"];

    private static bool IsInsertable(string path) => InsertExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private static List<string> DroppedFiles(DragEventArgs e)
        => e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().Where(IsInsertable).ToList() ?? [];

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

    /// <summary>뿌리 오브젝트를 <paramref name="at"/>(장면 좌표)으로 옮긴다: 뿌리의 놓기 전 위치(장면 원점 기준)만큼 떨어져 놓인다.</summary>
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
    /// 넣어 온 곳(<paramref name="source"/> — 파일 경로나 문서 이름)을 오브젝트마다 적는다(계층 목록의 색 띠).
    /// </summary>
    private void AddImported(List<AnimObject> objects, SpriteProject? project, string source)
    {
        foreach (var o in objects) o.Source = source;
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

    /// <summary>
    /// 열린 문서(<paramref name="source"/> = 문서 파일 경로, 저장 안 한 문서는 탭 이름 — 그 문서와 이어짐)를 레이어 그대로 넣는다: <paramref name="at"/>(끌어 놓은 자리)이 있으면 파일처럼 문서 가운데가 그 자리에, 없으면 캔버스 피벗이 장면 원점에.
    /// </summary>
    private void AddProject(SpriteProject project, string source, Vector? at)
    {
        var objects = AnimProjectImport.FromProject(project);
        if (objects.Count == 0) return;
        if (at is { } p) Place(Roots(objects, CenterOffset(project)), p);
        AddImported(objects, project, source);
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
        var key = "files\n" + string.Join('\n', files);
        if (key != _dropKey)
        {
            _dropKey = key;
            var objects = new List<AnimObject>();
            _dropRoots = [];
            int n = 0;
            foreach (var path in files)
            {
                if (_loadFile(this, path, false) is not { } loaded || ImportObjects(loaded) is not { Count: > 0 } imported) continue;
                _dropRoots.AddRange(Roots(imported, DropOffset(n) + CenterOffset(loaded)));
                n++;
                objects.AddRange(imported);
            }
            _stage.DropPreview = objects;
        }
        Place(_dropRoots, _stage.ScenePoint(screen));
        _stage.InvalidateVisual();
    }

    /// <summary>끄는 열린 문서를 무대 위 놓을 자리에 반투명으로 보인다(<see cref="AddProject"/>와 같은 만들기·자리). 무대 밖이면 지운다.</summary>
    private void ShowDocumentPreview(AnimationSource doc, Avalonia.Point? onStage)
    {
        if (onStage is not { } screen)
        {
            ClearDropPreview();
            return;
        }
        var key = "doc\n" + doc.Name;
        if (key != _dropKey)
        {
            _dropKey = key;
            var objects = AnimProjectImport.FromProject(doc.Project());
            _dropRoots = Roots(objects, CenterOffset(doc.Project()));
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

    // ───────────── 가져오기 칸(파일 · 열린 문서 · 최근 사용) ─────────────

    private readonly FileBrowserPanel _browser;

    /// <summary>가져오기 칸의 파일 브라우저(메인 창이 폴더를 바꾸면 같이 바꾼다).</summary>
    internal FileBrowserPanel Browser => _browser;
    private readonly ListBox _docList = new() { Margin = new Thickness(2), Background = AppTheme.InputBrush };
    private readonly ListBox _recentList = new() { Margin = new Thickness(2), Background = AppTheme.InputBrush };

    /// <summary>가져오기 칸 머리 탭(탭 차례 그대로).</summary>
    private enum ImportKind { Files, Animations, Documents, Recent }

    /// <summary>
    /// 맨 왼쪽 가져오기 칸: 머리 탭(그림만 — 이름·설명은 풍선)으로 '파일'(메인 창과 같은 파일 브라우저 — 두 번 누르면 열고 무대로 끌어 놓으면 넣음),
    /// '애니메이션'(같은 브라우저에서 애니메이션 파일만), '열린 문서'(탭 목록 — 두 번 누르거나 '넣기', 무대로 끌어 놓기), '최근 사용'(<see cref="BuildRecentPane"/>)을 바꿔 본다.
    /// </summary>
    private Control BuildImportPane()
    {
        _browser.FileActivated += (_, path) => Dispatcher.UIThread.Post(() => ActivateFile(path));
        _docList.DoubleTapped += (_, _) => AddSelectedDocument();
        // 문서를 무대(또는 창 어디든)로 끌어 놓으면 넣는다 — 무대에 놓으면 놓은 자리에
        _docList.AddHandler(PointerPressedEvent, (_, e) =>
        {
            _docPress = e.GetCurrentPoint(_docList).Properties.IsLeftButtonPressed && DocumentAt(e.Source) is { } d ? (d, e.GetPosition(_docList)) : null;
        }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        _docList.AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (_docPress is not { } press || _dragDoc is not null) return;
            var at = e.GetPosition(_docList);
            if (Math.Abs(at.X - press.At.X) + Math.Abs(at.Y - press.At.Y) < 6) return;
            _docPress = null;
            StartDocumentDrag(e, press.Doc);
        }, handledEventsToo: true);
        _docList.AddHandler(PointerReleasedEvent, (_, _) => _docPress = null, handledEventsToo: true);
        var addDoc = Ui.Button(VectorIcon.Plus, UiStrings.Anim_AddSelected, (_, _) => AddSelectedDocument());
        var refresh = Ui.IconButton(VectorIcon.Refresh, UiStrings.Anim_RefreshDocuments, (_, _) => RefreshDocuments());
        var docTools = new DockPanel { Margin = new Thickness(4, 2) };
        DockPanel.SetDock(refresh, Dock.Right);
        docTools.Children.Add(refresh);
        docTools.Children.Add(addDoc);
        DockPanel.SetDock(docTools, Dock.Bottom);
        var docs = new DockPanel { Children = { docTools, _docList } };
        var recent = BuildRecentPane();

        var host = new Border { Child = _browser };
        var kinds = new TabStrip(TabStripKind.Compact);
        kinds.Add(VectorIcon.FolderOpen, UiStrings.Anim_ImportFiles);
        kinds.Add(VectorIcon.Film, UiStrings.Anim_ImportAnimations, UiStrings.Anim_ImportAnimationsTip);
        kinds.Add(VectorIcon.Image, UiStrings.Anim_ImportDocuments);
        kinds.Add(VectorIcon.Clock, UiStrings.Anim_ImportRecent, UiStrings.Anim_ImportRecentTip);
        kinds.SelectionChanged += (_, _) =>
        {
            var kind = (ImportKind)kinds.SelectedIndex;
            // 파일·애니메이션은 같은 파일 브라우저(애니메이션 = 애니메이션 파일만)
            if (kind is ImportKind.Files or ImportKind.Animations) _browser.AnimationsOnly = kind == ImportKind.Animations;
            host.Child = kind switch
            {
                ImportKind.Documents => docs,
                ImportKind.Recent => recent,
                _ => _browser,
            };
            _recentShown = kind == ImportKind.Recent;
            if (kind == ImportKind.Documents) RefreshDocuments();
            else if (_recentShown) RefreshRecent();
        };
        kinds.SelectedIndex = (int)ImportKind.Files;
        // 다른 화면에서 파일을 열거나 지우고 돌아오면 최근 사용 목록도 그 사이 바뀐 대로
        OnScreenChanged += () =>
        {
            if (IsOnScreen && _recentShown) RefreshRecent();
        };
        // 머리 줄: 탭(왼쪽) + 정보박스(오른쪽 끝). 칸이 아주 좁으면 탭이 먼저 자리를 잡고 정보박스가 잘린다
        var info = Ui.InfoBadge(UiStrings.Anim_ImportInfo);
        info.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(info, Dock.Right);
        var head = new DockPanel { Margin = new Thickness(4, 4, 4, 2), LastChildFill = false, Children = { kinds, info } };
        DockPanel.SetDock(head, Dock.Top);
        return new DockPanel { Background = AppTheme.PanelBrush, Children = { head, host } };
    }

    private static bool IsAnimationFile(string path) => path.EndsWith(AnimSceneFile.Extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 가져오기 칸에서 두 번 누른 파일(파일·최근 사용 탭): 애니메이션 파일·엔진 애니메이션 파일은 여기서 열고, 그림·문서는 그리기 화면에서 연다
    /// (오브젝트로 넣기는 무대로 끌어 놓기·'넣기'·'그림 넣기').
    /// </summary>
    private void ActivateFile(string path)
    {
        if (IsAnimationFile(path)) OpenPath(path);
        else if (AnimEngineImport.IsEngineFile(path)) OpenEnginePath(path);
        else _openInDraw(path, null);
    }

    // ── 최근 사용

    private const int RecentThumbSize = 40;

    /// <summary>'최근 사용' 탭을 보고 있는지(쓴 파일이 바뀌면 목록을 다시 만듦).</summary>
    private bool _recentShown;
    /// <summary>최근 사용 줄의 썸네일(경로 → 파일을 고친 시각과 그림 — 파일이 그대로면 목록을 다시 만들 때 다시 읽지 않음).</summary>
    private readonly Dictionary<string, (DateTime Stamp, WriteableBitmap Thumb)> _recentThumbs = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>뒤에서 도는 최근 사용 썸네일 읽기(목록을 다시 만들면 취소).</summary>
    private CancellationTokenSource? _recentLoading;

    /// <summary>
    /// '최근 사용' 탭: 최근에 쓴 파일 줄(<see cref="RefreshRecent"/>)과 아래 '넣기'. 파일 탭처럼 두 번 누르면 열고(<see cref="ActivateFile"/>),
    /// 무대로 끌어 놓으면 넣는다(파일 탭에서 끈 파일과 같은 파일 끌어 놓기 — 창의 놓기 처리가 그대로 받음).
    /// </summary>
    private Control BuildRecentPane()
    {
        _recentList.DoubleTapped += (_, e) =>
        {
            if (RecentAt(e.Source) is { } path) Dispatcher.UIThread.Post(() => ActivateFile(path));
        };
        (string Path, Avalonia.Point At)? press = null;
        _recentList.AddHandler(PointerPressedEvent, (_, e) =>
        {
            press = e.GetCurrentPoint(_recentList).Properties.IsLeftButtonPressed && RecentAt(e.Source) is { } path ? (path, e.GetPosition(_recentList)) : null;
        }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        _recentList.AddHandler(PointerMovedEvent, (_, e) =>
        {
            if (press is not { } start) return;
            var at = e.GetPosition(_recentList);
            if (Math.Abs(at.X - start.At.X) + Math.Abs(at.Y - start.At.Y) < 6) return;
            press = null;
            StartRecentDrag(e, start.Path);
        }, handledEventsToo: true);
        _recentList.AddHandler(PointerReleasedEvent, (_, _) => press = null, handledEventsToo: true);
        // 넣기: 고른 줄이 오브젝트로 넣을 수 있는 파일일 때만(애니메이션 파일은 두 번 눌러 엶)
        string? Insertable() => _recentList.SelectedItem is ListBoxItem { Tag: string path } && IsInsertable(path) ? path : null;
        var add = Ui.Button(VectorIcon.Plus, UiStrings.Anim_AddSelected, (_, _) =>
        {
            if (Insertable() is { } path) AddFiles([path]);
        });
        add.IsEnabled = false;
        _recentList.SelectionChanged += (_, _) => add.IsEnabled = Insertable() is not null;
        Closed += (_, _) => _recentLoading?.Cancel();
        var tools = new DockPanel { Margin = new Thickness(4, 2), Children = { add } };
        DockPanel.SetDock(tools, Dock.Bottom);
        return new DockPanel { Children = { tools, _recentList } };
    }

    private static string? RecentAt(object? source)
        => (source as Visual) is { } v ? Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<ListBoxItem>(v, includeSelf: true)?.Tag as string : null;

    /// <summary>최근 사용 줄을 끌어 낸다(파일 탭에서 끌 때와 같은 파일 끌어 놓기 — 무대에 놓으면 그 자리에 넣음).</summary>
    private async void StartRecentDrag(PointerEventArgs e, string path)
    {
        e.Pointer.Capture(null);
        if (TopLevel.GetTopLevel(_recentList)?.StorageProvider is not { } storage || await storage.TryGetFileFromPathAsync(path) is not { } file) return;
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateFile(file));
        await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Copy);
    }

    /// <summary>
    /// 애니메이션 탭에서 쓴 파일(오브젝트로 넣은 그림·문서, 열거나 저장한 애니메이션 파일)을 최근 사용 목록 맨 앞에 둔다.
    /// '최근 사용' 탭을 보고 있으면 목록도 다시 만든다.
    /// </summary>
    private void MarkRecent(string path)
    {
        AppSettings.PushRecent(App.Settings.AnimRecentFiles, Path.GetFullPath(path));
        if (_recentShown) RefreshRecent();
    }

    /// <summary>줄의 둘째 글: 파일이 든 폴더 이름(드라이브 뿌리는 그대로).</summary>
    private static string FolderName(string path)
    {
        if (Path.GetDirectoryName(path) is not { Length: > 0 } dir) return "";
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(dir));
        return name.Length > 0 ? name : dir;
    }

    /// <summary>
    /// 최근 사용 목록을 다시 만든다: 애니메이션 탭에서 쓴 파일(<see cref="AppSettings.AnimRecentFiles"/>) 다음에 그리기 화면에서 최근에 연 파일
    /// (<see cref="AppSettings.RecentFiles"/>) — 지금 있고 여기서 쓸 수 있는 파일만, 겹치면 앞의 것. 줄 = 썸네일(파일 탭과 같은 그림, 뒤에서 읽음)·이름·폴더 이름, 풍선 = 전체 경로.
    /// </summary>
    private void RefreshRecent()
    {
        _recentLoading?.Cancel();
        _recentLoading = null;
        var selected = (_recentList.SelectedItem as ListBoxItem)?.Tag as string;
        _recentList.Items.Clear();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var paths = App.Settings.AnimRecentFiles.Concat(App.Settings.RecentFiles)
            .Where(p => seen.Add(p) && (IsInsertable(p) || IsAnimationFile(p) || AnimEngineImport.IsEngineFile(p)) && File.Exists(p)).ToList();
        // 목록에서 빠진 파일의 썸네일은 버린다
        foreach (var gone in _recentThumbs.Keys.Except(paths, StringComparer.OrdinalIgnoreCase).ToList())
        {
            _recentThumbs.Remove(gone, out var old);
            old.Thumb.Dispose();
        }
        if (paths.Count == 0)
        {
            _recentList.Items.Add(new ListBoxItem { Content = Ui.Label(UiStrings.Anim_RecentEmpty), IsEnabled = false });
            return;
        }
        var pending = new List<(string Path, DateTime Stamp, Image Image)>();
        foreach (var path in paths)
        {
            var image = new Image { Width = RecentThumbSize, Height = RecentThumbSize };
            RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
            var tile = new Panel { Width = RecentThumbSize, Height = RecentThumbSize, VerticalAlignment = VerticalAlignment.Center };
            // 그림이 아닌 파일(애니메이션·엔진 파일)은 썸네일이 오기 전·없을 때 필름 그림
            if (!IsInsertable(path)) tile.Children.Add(new IconView(VectorIcon.Film, AppTheme.DimTextBrush, 1.6) { Width = 22, Height = 22, IsHitTestVisible = false });
            tile.Children.Add(image);
            var stamp = FileBrowserPanel.SafeStamp(path);
            if (_recentThumbs.TryGetValue(path, out var cached) && cached.Stamp == stamp) image.Source = cached.Thumb;
            else pending.Add((path, stamp, image));
            var name = new TextBlock { Text = Path.GetFileName(path), TextTrimming = TextTrimming.CharacterEllipsis };
            var folder = new TextBlock { Text = FolderName(path), FontSize = AppTheme.SmallFontSize, Foreground = AppTheme.DimTextBrush, TextTrimming = TextTrimming.CharacterEllipsis };
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), Children = { name, folder } };
            DockPanel.SetDock(tile, Dock.Left);
            var item = new ListBoxItem { Content = new DockPanel { Children = { tile, text } }, Tag = path, Padding = new Thickness(3) };
            ToolTip.SetTip(item, path);
            _recentList.Items.Add(item);
            if (string.Equals(path, selected, StringComparison.OrdinalIgnoreCase)) _recentList.SelectedItem = item;
        }
        if (pending.Count == 0) return;
        var loading = _recentLoading = new CancellationTokenSource();
        var token = loading.Token;
        var ffmpeg = new Lazy<string?>(() => FfmpegTool.Locate(App.Settings));
        Task.Run(() =>
        {
            foreach (var (path, stamp, image) in pending)
            {
                if (token.IsCancellationRequested) return;
                WriteableBitmap thumb;
                try
                {
                    if (FileBrowserPanel.PreviewImage(path, ffmpeg, token) is not { } picture) continue;
                    thumb = ImageUtil.MakeThumbnail(picture, RecentThumbSize);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
                {
                    continue;
                }
                Dispatcher.UIThread.Post(() =>
                {
                    // 그 사이 목록을 다시 만들었으면 이 줄은 이미 없다(새 읽기가 따로 돈다)
                    if (token.IsCancellationRequested)
                    {
                        thumb.Dispose();
                        return;
                    }
                    if (_recentThumbs.Remove(path, out var old)) old.Thumb.Dispose();
                    _recentThumbs[path] = (stamp, thumb);
                    image.Source = thumb;
                });
            }
        }, token);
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

    /// <summary>열린 문서 목록에서 누른 문서와 자리(끌기 시작 판정), 끄는 중인 문서.</summary>
    private (AnimationSource Doc, Avalonia.Point At)? _docPress;
    private AnimationSource? _dragDoc;

    private static AnimationSource? DocumentAt(object? source)
        => (source as Visual) is { } v ? Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<ListBoxItem>(v, includeSelf: true)?.Tag as AnimationSource : null;

    private async void StartDocumentDrag(PointerEventArgs e, AnimationSource doc)
    {
        _dragDoc = doc;
        try
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(DataFormat.Text, doc.Name));
            await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Copy);
        }
        finally
        {
            _dragDoc = null;
            ClearDropPreview();
        }
    }

    private void AddSelectedDocument()
    {
        if (_docList.SelectedItem is not ListBoxItem { Tag: AnimationSource d }) return;
        AddProject(d.Project(), d.Path ?? d.Name, null);
    }

    private string UniqueName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) name = UiStrings.Anim_ObjectDefault;
        if (_scene.Objects.All(o => o.Name != name)) return name;
        for (int i = 2; ; i++)
            if (_scene.Objects.All(o => o.Name != $"{name} {i}")) return $"{name} {i}";
    }

    /// <summary>
    /// 그리기에서 편집(우클릭): 오브젝트를 넣어 온 파일·열린 문서를 그리기 화면에서 열고 같은 이름 레이어를 고른다.
    /// 넣어 온 곳을 찾을 수 없으면(지운 파일·닫은 문서·직접 만든 그림) 그 그림 프레임을 새 문서 탭으로, 그림도 없는 오브젝트(빈 오브젝트)면 새 빈 그림(32×32)을 연다.
    /// </summary>
    internal void EditInDraw(AnimObject o)
    {
        if (o.Source is { } source)
        {
            if (File.Exists(source))
            {
                _openInDraw(source, o.Name);
                return;
            }
            if (_documents().FirstOrDefault(d => d.Name == source) is { } doc)
            {
                _openInDraw(doc.Path is { } p && File.Exists(p) ? p : doc.Name, o.Name);
                return;
            }
        }
        if (o.Frames.Count > 0) _openAsDocument([.. o.Frames], [.. o.FrameDurations.Count == o.Frames.Count ? o.FrameDurations : Enumerable.Repeat(100, o.Frames.Count)], o.Name);
        else _openAsDocument([new PixelImage(32, 32)], [100], o.Name);
    }

    /// <summary>고른 오브젝트(여럿 고르기 포함)를 자손까지 지운다(한 번에 되돌림).</summary>
    internal void RemoveSelected()
    {
        var chosen = SelectedObjects;
        if (chosen.Count == 0) return;
        var gone = chosen.Select(o => o.Id).ToHashSet();
        // 자손도 함께(부모가 지워지는 오브젝트는 모두)
        for (bool grew = true; grew;)
        {
            grew = false;
            foreach (var o in _scene.Objects)
                if (o.ParentId is { } parent && gone.Contains(parent) && gone.Add(o.Id)) grew = true;
        }
        Change(null, () => _scene.Objects.RemoveAll(o => gone.Contains(o.Id)));
        Select(null);
    }

    /// <summary>
    /// 고른 오브젝트(여럿이면 고른 조상이 없는 것만, 목록 차례)를 <paramref name="parent"/> 아래 <paramref name="before"/> 앞으로 옮긴다(화면 자리는 그대로, 한 번에 되돌림).
    /// 하나라도 그 부모 아래로 갈 수 없으면(자기나 자손 아래) 아무것도 옮기지 않는다.
    /// </summary>
    internal void MoveSelection(AnimObject dragged, AnimObject? parent, AnimObject? before)
    {
        var chosen = IsSelected(dragged) ? SelectedObjects : [dragged];
        var ids = chosen.Select(o => o.Id).ToHashSet();
        var moving = chosen.Where(o => !HasSelectedAncestor(o)).ToList();
        if (moving.Count == 0 || moving.Any(o => !_scene.CanParent(o, parent))) return;
        // 놓을 자리가 옮기는 오브젝트면 그 뒤의 옮기지 않는 형제 앞으로
        while (before is not null && ids.Contains(before.Id)) before = NextSiblingOf(before);
        Change(null, () =>
        {
            foreach (var o in moving) _scene.Move(o, parent, before, Frame);
        });

        bool HasSelectedAncestor(AnimObject o)
        {
            for (var p = _scene.Find(o.ParentId); p is not null; p = _scene.Find(p.ParentId))
                if (ids.Contains(p.Id)) return true;
            return false;
        }
    }

    /// <summary>목록에서 같은 부모를 둔 다음 오브젝트(없으면 null).</summary>
    internal AnimObject? NextSiblingOf(AnimObject o)
    {
        var list = _scene.Objects;
        for (int i = list.IndexOf(o) + 1; i < list.Count; i++)
            if (list[i].ParentId == o.ParentId) return list[i];
        return null;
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

    /// <summary>부모 목록을 마지막으로 만든 상태(고른 오브젝트·고를 수 있는 부모 id와 이름).</summary>
    private string _parentKey = "";

    private void RefreshInspector()
    {
        _syncing = true;
        try
        {
            RefreshEffectInspector();
            RefreshEventInspector();
            var o = Selected;
            _objectPanel.IsVisible = o is not null;
            if (o is not null)
            {
                if (!_name.IsFocused) _name.Text = o.Name;
                _visible.IsChecked = o.IsActiveAt(Frame);
                var parents = _scene.Objects.Where(p => p != o && _scene.CanParent(o, p)).ToList();
                // 고를 수 있는 부모가 그대로면 목록을 다시 만들지 않는다(끄는 동안 매번 만들면 느림)
                var parentKey = o.Id + "\n" + string.Join("\n", parents.Select(p => p.Id + ":" + p.Name));
                if (parentKey != _parentKey)
                {
                    _parentKey = parentKey;
                    _parent.Items.Clear();
                    _parent.Items.Add(new ComboBoxItem { Content = UiStrings.Anim_ParentNone, Tag = null });
                    foreach (var p in parents) _parent.Items.Add(new ComboBoxItem { Content = p.Name, Tag = p.Id });
                }
                if ((_parent.SelectedItem as ComboBoxItem)?.Tag as string != o.ParentId || _parent.SelectedItem is null)
                    _parent.SelectedItem = _parent.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (string?)i.Tag == o.ParentId);
                foreach (var (p, (box, mark)) in _fields)
                {
                    float v = ShownValue(o, p);
                    box.Value = (decimal)Math.Round(p == AnimProperty.Opacity ? v * 100 : v, 3);
                    mark.State = o.TrackOf(p) is not { } t ? KeyMark.None : t.At(Frame) is not null ? KeyMark.Keyed : KeyMark.Animated;
                }
                RefreshClip(o);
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
            _frameSeconds.Value = FrameSeconds(_scene.Fps);
            var lengthText = string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_LengthValue, _scene.Length, _scene.Length / (double)_scene.Fps);
            _lengthText.Text = lengthText;
            ToolTip.SetTip(_timing, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_TimingTip, lengthText, _scene.Fps));
            _exportScale.Value = _scene.ExportScale;
            _exportSmooth.IsChecked = _scene.ExportSmooth;
            _exportInBetween.IsChecked = _scene.ExportInBetween;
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
        PushPivotToSource(o);
    }

    private void PivotPreset(float fx, float fy)
    {
        if (Selected is not { Frames: [var first, ..] } o) return;
        Change(null, () => (o.PivotX, o.PivotY) = (first.Width * fx, first.Height * fy));
        PushPivotToSource(o);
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
            else if (p != AnimProperty.Active) track.Insert(Frame, o.Evaluate(p, Frame));
            else track.Set(new AnimKey(Frame, o.Evaluate(p, Frame), AnimEase.Step));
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
                // 그림 애니메이션 키는 수가 아님 — 그 칸(애니메이션 묶음)에서 따로
                if (p == AnimProperty.Clip) continue;
                // 켜짐은 키가 이미 있을 때만(모든 K에 켜짐 트랙이 생기지 않게)
                if (p == AnimProperty.Active && o.TrackOf(p) is null) continue;
                float v = o.Evaluate(p, Frame);
                var track = o.Tracks.TryGetValue(p, out var t) ? t : o.Tracks[p] = new AnimTrack();
                // 있던 키는 값만(모양 그대로), 새 키는 곡선 위에(앞 키의 모양을 이어 씀)
                if (track.At(Frame) is { } old) track.Set(old with { Value = v });
                else track.Insert(Frame, v);
            }
        });
    }

    /// <summary>고른 키를 지운다.</summary>
    internal void DeleteSelectedKeys()
    {
        if (SelectedKeys.Count == 0) return;
        var keys = SelectedKeys.ToList();
        SelectedKeys.Clear();
        Change(null, () => DeleteKeys(keys));
    }

    /// <summary>그 줄(값 — null이면 오브젝트의 모든 값)의 키를 지운다. <paramref name="frame"/>이 있으면 그 프레임 키만.</summary>
    internal void DeleteRowKeys(AnimObject o, AnimProperty? property, int? frame)
    {
        var keys = KeysOf(o, property, frame).ToList();
        if (keys.Count == 0) return;
        SelectedKeys.ExceptWith(keys);
        Change(null, () => DeleteKeys(keys));
    }

    /// <summary>키를 지운다. 키가 모두 없어진 값은 지금 프레임에 보이던 값을 기본값으로 남긴다.</summary>
    private void DeleteKeys(IEnumerable<KeyRef> keys)
    {
        foreach (var group in keys.GroupBy(k => (k.ObjectId, k.Property)))
        {
            var (id, p) = group.Key;
            if (_scene.Find(id) is not { } o || o.TrackOf(p) is not { } track) continue;
            float now = o.Evaluate(p, Frame);
            var clipNow = p == AnimProperty.Clip ? ClipAt(o).Clip : null;
            foreach (var k in group) track.Remove(k.Frame);
            if (track.Keys.Count > 0) continue;
            o.Tracks.Remove(p);
            // 마지막 키를 지우면 지금 보이던 것을 기본으로 남긴다(위치 값처럼 — 그림 애니메이션은 트던 것)
            if (clipNow is not null) o.BaseClip = clipNow;
            else o.Values[p] = now;
        }
    }

    /// <summary>그 줄(값 — null이면 오브젝트의 모든 값)의 키를 모두 고른다.</summary>
    internal void SelectRowKeys(AnimObject o, AnimProperty? property)
    {
        Select(o);
        SelectedKeys.Clear();
        SelectedKeys.UnionWith(KeysOf(o, property));
        _timeline.InvalidateVisual();
    }

    /// <summary>키들의 모양(다음 키까지 바뀌는 모양)을 바꾼다. 직접 다듬은 모양은 없어진다.</summary>
    internal void SetEase(IReadOnlyCollection<KeyRef> keys, AnimEase ease)
        => Change(null, () =>
        {
            foreach (var k in keys)
                if (k.Property != AnimProperty.Clip && _scene.Find(k.ObjectId)?.TrackOf(k.Property) is { } t && t.At(k.Frame) is { } key) t.Set(key with { Ease = ease, Shape = null });
        });

    /// <summary>
    /// 키 묶음(<paramref name="originals"/> — 처음 자리의 키)을 프레임 <paramref name="frameDelta"/>, 값 <paramref name="valueDelta"/>만큼 옮긴 자리에 둔다
    /// (지금은 처음 자리에서 <paramref name="currentDelta"/>프레임 옮긴 자리에 있음). 옮길 자리에 묶음 밖 키가 있거나 0 프레임 앞으로 나가면 false(그대로).
    /// 옮기면 <paramref name="pushUndo"/>일 때 먼저 실행 취소 사본을 남기고, 고른 키를 새 자리로 바꾼다. 다시 그리기는 부르는 쪽이.
    /// </summary>
    internal bool PlaceKeys(IReadOnlyList<(KeyRef Ref, AnimKey Key)> originals, int currentDelta, int frameDelta, float valueDelta, bool pushUndo)
    {
        if (originals.Count == 0 || originals.Any(x => x.Key.Frame + frameDelta < 0)) return false;
        var groups = new List<(AnimTrack Track, List<(KeyRef Ref, AnimKey Key)> Keys)>();
        foreach (var group in originals.GroupBy(x => (x.Ref.ObjectId, x.Ref.Property)))
        {
            if (_scene.Find(group.Key.ObjectId)?.TrackOf(group.Key.Property) is not { } track) return false;
            var moving = group.Select(x => x.Key.Frame + currentDelta).ToHashSet();
            if (group.Any(x => !moving.Contains(x.Key.Frame + frameDelta) && track.At(x.Key.Frame + frameDelta) is not null)) return false;
            groups.Add((track, group.ToList()));
        }
        if (pushUndo) PushUndo();
        SelectedKeys.Clear();
        foreach (var (track, keys) in groups)
        {
            foreach (var x in keys) track.Remove(x.Key.Frame + currentDelta);
            foreach (var x in keys)
            {
                int frame = x.Key.Frame + frameDelta;
                track.Set(x.Key with { Frame = frame, Value = valueDelta == 0 ? x.Key.Value : MathF.Round(x.Key.Value + valueDelta, 3) });
                SelectedKeys.Add(x.Ref with { Frame = frame });
            }
        }
        return true;
    }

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
        StartClock(Frame);
        StartEventPreview(Frame);
        _timer.Start();
        _play.Content = new IconView(VectorIcon.Pause) { Width = 14, Height = 14 };
    }

    /// <summary>재생 시계를 <paramref name="from"/>(프레임)에서 다시 잰다(재생 시작·초당 프레임이나 이어 그리기를 바꿈).</summary>
    private void StartClock(double from)
    {
        _playStart = from;
        _clock.Restart();
        // 이어 그리면 화면 새로 고침 빠르기로, 아니면 한 프레임마다
        _timer.Interval = TimeSpan.FromSeconds(_smooth.On() ? 1.0 / 60 : 1.0 / Math.Max(1, _scene.Fps));
    }

    /// <param name="cutSound">틀던 소리 마커의 소리도 멈추는지(끝까지 가서 멈췄으면 마지막 소리는 끝까지 들려줌).</param>
    private void StopPlayback(bool cutSound = true)
    {
        if (!_timer.IsEnabled) return;
        _timer.Stop();
        StopEventPreview(cutSound);
        _play.Content = new IconView(VectorIcon.Play) { Width = 14, Height = 14 };
        if (ViewFrame == Frame) return;
        ViewFrame = Frame;
        _stage.InvalidateVisual();
    }

    /// <summary>
    /// 재생 한 걸음: 시계로 지금 시점(프레임, 소수)을 셈 — 반복이면 길이마다 처음으로, 아니면 마지막 프레임에서 멈춤.
    /// 이어 그리면 무대는 그 시점 그대로(키 사이 값), 프레임 칸·타임라인은 그 시점이 든 프레임. 아니면 프레임 하나씩.
    /// </summary>
    private void Tick()
    {
        int length = Math.Max(1, _scene.Length);
        double at = _playStart + _clock.Elapsed.TotalSeconds * Math.Max(1, _scene.Fps);
        PreviewEvents(_loop.On() ? at % length : Math.Min(at, length - 1));
        if (!_loop.On() && at >= length - 1)
        {
            ShowFrame(length - 1);
            StopPlayback(cutSound: false);
            return;
        }
        at %= length;
        if (!_smooth.On()) at = Math.Floor(at);
        if ((int)at != Frame) ShowFrame((int)at);
        if (ViewFrame == at) return;
        ViewFrame = at;
        _stage.InvalidateVisual();
    }

    // ───────────── 키보드 ─────────────

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled || ((sender as TopLevel)?.FocusManager ?? HostWindow.FocusManager)?.GetFocusedElement() is TextBox) return;
        bool cmd = Ui.HasCommand(e.KeyModifiers), shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        switch (e.Key)
        {
            case Key.Z when cmd && !shift: Undo(); break;
            case Key.W when !cmd: SetTool(AnimTool.Move); break;
            case Key.E when !cmd: SetTool(AnimTool.Rotate); break;
            case Key.R when !cmd: SetTool(AnimTool.Scale); break;
            case Key.P when !cmd: SetTool(AnimTool.Pivot); break;
            case Key.X when !cmd: ToggleSpace(); break;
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
            case Key.E when cmd && !shift: ExportFiles(); break;
            case Key.C when cmd && !shift: Copy(); break;
            case Key.X when cmd && !shift: Cut(); break;
            case Key.V when cmd && !shift: Paste(); break;
            case Key.A when cmd:
                if (Selected is { } all) SelectRowKeys(all, null);
                break;
            case Key.Delete or Key.Back when !cmd:
                if (SelectedKeys.Count > 0 || SelectedEvents.Count > 0) DeleteSelectedKeysAndEvents();
                else if (SelectedEffect is { } fx) DeleteEffect(fx);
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
        if (!ConfirmDiscardAll()) return false;
        _confirmedClose = true;
        return true;
    }

    private void NewScene() => OpenScene(new AnimScene(), null);

    private void OpenFile()
    {
        if (Ui.OpenFile(this, UiStrings.Anim_Open, _folder(), new FileFilter(UiStrings.Anim_FileFilter, "*" + AnimSceneFile.Extension)) is { } path) OpenPath(path);
    }

    private bool SaveFile(bool saveAs)
    {
        var path = _path;
        if (saveAs || path is null)
        {
            path = Ui.SaveFile(this, UiStrings.Anim_Save, _folder(), ExportBaseName() + AnimSceneFile.Extension,
                AnimSceneFile.Extension, new FileFilter(UiStrings.Anim_FileFilter, "*" + AnimSceneFile.Extension));
            if (path is null) return false;
        }
        // 한글 파일 이름은 NFC로 저장(예전에 macOS가 NFD로 준 이름으로 저장한 파일도 이번 저장에 NFC로 바뀜 — Unity에서 자모가 흩어져 보이지 않게)
        path = Chickxel.Core.IO.FileNames.Nfc(path);
        // 기본 이름(저장 전 이름·옛 파일 이름)을 그대로 쓰던 내보내기 줄은 새 파일 이름을 따라감(그리기 내보내기가 문서 이름을 따르는 것과 같게)
        string oldBase = ExportBaseName(), newBase = ExportBaseName(path);
        if (oldBase != newBase)
            foreach (var e in _scene.Exports.Where(e => string.Equals(e.Name.Normalize(), oldBase, StringComparison.Ordinal)))
                e.Name = newBase;
        try
        {
            AnimSceneFile.Save(_scene, path);
            Chickxel.Core.IO.FileNames.FixStored([path]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_SaveFailed, ex.Message));
            return false;
        }
        _path = path;
        MarkRecent(path);
        _dirty = false;
        UpdateTitle();
        SaveOpenTabs();
        // 내보내기 목록에서 '저장할 때' 체크한 줄을 같이 만든다(그리기 저장과 같음 — 못 쓰면 알리고 저장은 그대로)
        if (_scene.Exports.Where(e => e.OnSave).ToList() is { Count: > 0 } onSave) RunExport(onSave, this);
        return true;
    }

    // ───────────── 그림으로 만들기 ─────────────

    /// <summary>
    /// 지금 애니메이션의 모든 프레임을 파일 내보내기와 같게(내보내기 배율·가장자리 부드럽게·키 사이 이어 그리기) 그려(진행 창) 새 문서 탭으로 연다
    /// (그 뒤 내보내기는 여느 문서와 같음).
    /// </summary>
    private void Export()
    {
        if (_scene.Objects.Count == 0)
        {
            Ui.Info(this, UiStrings.Anim_ExportEmpty, UiStrings.Anim_Title);
            return;
        }
        var scene = _scene.Clone();
        if (AnimFileExport.Area(scene, scene.ActiveAction, out bool tooLarge) is null || tooLarge)
        {
            Ui.Info(this, tooLarge ? string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_ExportTooLarge, PixelImage.MaxSize) : UiStrings.Anim_ExportEmpty, UiStrings.Anim_Title);
            return;
        }
        var frames = ProgressDialog<AnimFrames>.Run(this, UiStrings.Anim_Export, UiStrings.Anim_ExportProgress, AnimFileExport.FrameCount(scene, scene.ActiveAction),
            (progress, token) => AnimFileExport.Render(scene, scene.ActiveAction, progress.Report, token)!);
        if (frames is null) return;
        var name = _path is null ? UiStrings.Anim_Title : Path.GetFileNameWithoutExtension(_path);
        if (_scene.Actions.Count > 1) name += " — " + ActionName(_scene.Action);
        _openAsDocument(frames.Images, [.. Enumerable.Repeat(frames.FrameMs, frames.Images.Count)], name);
    }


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
