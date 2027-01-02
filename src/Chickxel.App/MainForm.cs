using Avalonia.Input.Platform;
using Chickxel.App.PlayTest;
using Chickxel.Core.Community;
using Chickxel.Core.Edit;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Tiles;
using Chickxel.Core.Model;
using Chickxel.Core.Rig;
using static Chickxel.App.EditorLayout;

namespace Chickxel.App;

/// <summary>
/// Chickxel 메인 창(Aseprite식 배치): 메뉴, 도구 옵션 막대(위), 세로 도구 막대(왼쪽 끝), 팔레트·색 열,
/// 캔버스(가운데), 타임라인(아래), 미리보기·Unity/내보내기 독(오른쪽), 접을 수 있는 파일 브라우저(맨 왼쪽), 상태 표시줄.
/// .chickxel 프로젝트 열기/저장(+시트 내보내기), 단축키, 설정 저장을 맡는다.
/// </summary>
public sealed partial class MainForm : Window, Ai.IAiHost
{
    private enum KeyScope
    {
        /// <summary>어디에 포커스가 있어도 동작.</summary>
        Global,
        /// <summary>글자 입력란에 포커스가 있으면 그 입력란이 키를 받는다.</summary>
        NotInText,
        /// <summary>캔버스에 포커스가 있을 때만.</summary>
        Canvas,
    }

    private static readonly (ToolKind Tool, string Id, string Name, string Key, string Hint)[] ToolDefs =
    [
        (ToolKind.Pencil, "연필", MainStrings.Tool_Pencil_Name, "B", MainStrings.Tool_Pencil_Hint),
        (ToolKind.Brush, "브러시", MainStrings.Tool_Brush_Name, "", MainStrings.Tool_Brush_Hint),
        (ToolKind.GradientPencil, "그라데이션 연필", MainStrings.Tool_GradientPencil_Name, "Shift+B", MainStrings.Tool_GradientPencil_Hint),
        (ToolKind.ShapePen, "모양 펜", MainStrings.Tool_ShapePen_Name, "", MainStrings.Tool_ShapePen_Hint),
        (ToolKind.CurvePen, "곡선 펜", MainStrings.Tool_CurvePen_Name, "Shift+L", MainStrings.Tool_CurvePen_Hint),
        (ToolKind.Eraser, "지우개", MainStrings.Tool_Eraser_Name, "E", MainStrings.Tool_Eraser_Hint),
        (ToolKind.Fill, "채우기", MainStrings.Tool_Fill_Name, "G", MainStrings.Tool_Fill_Hint),
        (ToolKind.LassoFill, "올가미 채우기", MainStrings.Tool_LassoFill_Name, "", MainStrings.Tool_LassoFill_Hint),
        (ToolKind.Gradient, "그라데이션", MainStrings.Tool_Gradient_Name, "F", MainStrings.Tool_Gradient_Hint),
        (ToolKind.Picker, "스포이드", MainStrings.Tool_Picker_Name, "I", MainStrings.Tool_Picker_Hint),
        (ToolKind.Shape, "도형", MainStrings.Tool_Shape_Name, "R", MainStrings.Tool_Shape_Hint),
        (ToolKind.Text, "글씨", MainStrings.Tool_Text_Name, "T", MainStrings.Tool_Text_Hint),
        (ToolKind.Select, "사각 선택", MainStrings.Tool_Select_Name, "", MainStrings.Tool_Select_Hint),
        (ToolKind.EllipseSelect, "원 선택", MainStrings.Tool_EllipseSelect_Name, "", MainStrings.Tool_EllipseSelect_Hint),
        (ToolKind.Lasso, "자유 선택", MainStrings.Tool_Lasso_Name, "Q", MainStrings.Tool_Lasso_Hint),
        (ToolKind.MagicWand, "스마트 선택", MainStrings.Tool_MagicWand_Name, "W", MainStrings.Tool_MagicWand_Hint),
        (ToolKind.Move, "이동", MainStrings.Tool_Move_Name, "V", MainStrings.Tool_Move_Hint),
        (ToolKind.Dodge, "밝게/어둡게", MainStrings.Tool_Dodge_Name, "D", MainStrings.Tool_Dodge_Hint),
        (ToolKind.Smudge, "문지르기", MainStrings.Tool_Smudge_Name, "", MainStrings.Tool_Smudge_Hint),
        (ToolKind.Dither, "디더링", MainStrings.Tool_Dither_Name, "", MainStrings.Tool_Dither_Hint),
        (ToolKind.ReplaceBrush, "색 바꾸기 브러시", MainStrings.Tool_ReplaceBrush_Name, "C", MainStrings.Tool_ReplaceBrush_Hint),
        (ToolKind.Pivot, "피벗", MainStrings.Tool_Pivot_Name, "K", MainStrings.Tool_Pivot_Hint),
        (ToolKind.Slice, "9-slice", "9-slice", "S", MainStrings.Ui_035),
        (ToolKind.Region, "영역", MainStrings.Tool_Region_Name, "", MainStrings.Tool_Region_Hint),
    ];

    /// <summary>
    /// 도구 막대 칸(위에서부터). 한 칸의 도구는 서로 바꿔 쓰는 변형이다: 연필(연필·브러시·그라데이션 연필·모양 펜·곡선 펜), 채우기(채우기·올가미 채우기·그라데이션), 선택(사각·원·자유·스마트), 밝게/어둡게(밝게/어둡게·문지르기).
    /// 칸은 마지막으로 고른 도구를 보이고, 길게 누르거나 오른쪽 클릭하면 옆에 펼쳐 바꾼다(<see cref="ToolSlotButton"/>).
    /// </summary>
    private static readonly ToolKind[][] ToolSlots =
    [
        [ToolKind.Pencil, ToolKind.Brush, ToolKind.GradientPencil, ToolKind.ShapePen, ToolKind.CurvePen], [ToolKind.Eraser], [ToolKind.Fill, ToolKind.LassoFill, ToolKind.Gradient], [ToolKind.Picker],
        [ToolKind.Shape], [ToolKind.Text],
        [ToolKind.Select, ToolKind.EllipseSelect, ToolKind.Lasso, ToolKind.MagicWand],
        [ToolKind.Move], [ToolKind.Dodge, ToolKind.Smudge], [ToolKind.Dither], [ToolKind.ReplaceBrush], [ToolKind.Pivot], [ToolKind.Slice],
        [ToolKind.Region],
    ];

    /// <summary>도구 막대 칸(<see cref="ToolSlots"/>)에서 <paramref name="keep"/>인 도구만 남긴 칸들(빈 칸은 뺌) — 다른 창의 작은 도구 막대가 쓴다.</summary>
    internal static IReadOnlyList<IReadOnlyList<(ToolKind Tool, string Name)>> ToolSlotTools(Func<ToolKind, bool> keep)
        => [.. ToolSlots.Select(s => (IReadOnlyList<(ToolKind, string)>)[.. s.Where(keep).Select(t => (t, ToolName(t)))]).Where(s => s.Count > 0)];

    /// <summary>도구 이름(예: "연필").</summary>
    internal static string ToolName(ToolKind tool) => ToolDefs.First(d => d.Tool == tool).Name;
    /// <summary>도구 설명(도구 막대 묶음 목록의 풍선).</summary>
    internal static string ToolHint(ToolKind tool) => ToolDefs.First(d => d.Tool == tool).Hint;
    /// <summary>도구 막대 풍선에서 도구 이름 아래 보일 짧은 한 줄(없으면 null).</summary>
    internal static string? ToolTipNote(ToolKind tool) => tool switch
    {
        ToolKind.Move => MainStrings.Tool_Move_Tip,
        ToolKind.Dodge => MainStrings.Tool_Dodge_Tip,
        _ => null,
    };

    /// <summary>단축키를 바꿀 수 있는 명령들(메뉴를 만들 때 등록, <see cref="ApplyShortcuts"/>가 키 표를 만든다).</summary>
    private readonly List<CommandEntry> _commands = new();
    /// <summary>지금 만드는 위 메뉴 이름(명령 분류).</summary>
    private string _cmdCategory = "";
    private string _cmdCategoryDisplay = "";
    private readonly Dictionary<KeyChord, (KeyScope Scope, Func<bool> Action)> _keys = new();

    /// <summary>단축키의 "Ctrl" 자리(macOS = ⌘).</summary>
    private static readonly KeyModifiers Ctrl = Platform.CommandModifier;
    private const KeyModifiers Shift = KeyModifiers.Shift;
    private const KeyModifiers Alt = KeyModifiers.Alt;
    private const KeyModifiers NoMods = KeyModifiers.None;

    private readonly AppSettings _settings;
    /// <summary>공용 편집 화면 배치(나눔 막대 칸들 — 아래 _split·_col·_row 필드가 그 칸).</summary>
    private readonly EditorLayout _layout;
    /// <summary>파일을 닫아도 남는 실행취소 기록.</summary>
    private readonly UndoHistoryKeeper _history;
    /// <summary>그림 편집과 팔레트 변경을 한 줄로 세운 실행취소 순서.</summary>
    private readonly UndoTimeline _undoOrder = new();
    private readonly StartupArgs _args;
    private readonly EditorContext _ctx = new();

    private readonly PixelCanvas _canvas;
    private readonly StartPanel _start;
    private readonly FileBrowserPanel _browser;
    private readonly ColorPanel _colors;
    private readonly ToolOptionsPanel _toolOptions;
    private readonly TimelinePanel _timeline;
    private readonly PreviewPanel _preview;
    /// <summary>메뉴 줄 오른쪽 갤러리 단추(계정 단추 왼쪽).</summary>
    private readonly GalleryButton _galleryButton;
    /// <summary>로그인한 채 켜 둔 시간 경험치(10분마다 세고 한 시간마다 서버에 알림).</summary>
    private readonly UptimeXp _uptimeXp;
    private readonly UsageStats _usage;
    /// <summary>마지막 입력 시각(<see cref="_running"/> 기준 — 익명 사용 통계의 "쓰는 중").</summary>
    private TimeSpan _lastInput;
    private readonly System.Diagnostics.Stopwatch _running = System.Diagnostics.Stopwatch.StartNew();
    /// <summary>Discord 활동 상태("Chickxel 하는 중", 켜 둔 시간은 앱을 켠 때부터 — <see cref="UpdateDiscord"/>).</summary>
    private readonly DiscordPresence _discord = new();
    private readonly DateTimeOffset _discordStart = DateTimeOffset.UtcNow;

    // 나눔 막대(Grid + GridSplitter): 고정되는 쪽의 열/행만 픽셀 크기, 나머지는 *.
    private readonly Grid _splitFiles, _splitPalette, _splitRight, _splitTimeline, _splitRightDock;
    private readonly ColumnDefinition _colFiles, _colPalette, _colRight;
    private readonly RowDefinition _rowBottom, _rowPreview;
    private readonly GridSplitter _filesSplitter, _previewSplitter;
    private int _expandedPreviewHeight;
    private readonly List<ToolSlotButton> _toolSlots = new();
    private ToggleButton _tbFiles = null!;
    /// <summary>도구 막대 위 팔레트 칸 접기·펴기 단추(켜짐 = 펴져 있음).</summary>
    private ToggleButton _tbPalette = null!;
    /// <summary>도구 막대 아래 끝 저장·되돌리기 단추(<see cref="UpdateSaveButtons"/>가 켜고 끈다).</summary>
    private Button _tbSave = null!, _tbRevert = null!;
    private TextBlock _cbToolName = null!, _cbHint = null!;
    /// <summary>확대율 숫자 상자(%): 클릭 = 직접 입력, 좌우로 끌기 = 바꾸기, 우클릭 = 화면에 맞추기·대표 배율 목록.</summary>
    private NumericUpDown _cbZoom = null!;
    private bool _syncingZoom;
    private ToggleButton _cbGrid = null!, _cbTiles = null!, _cbTiled = null!, _cbPivot = null!, _cbOnion = null!, _cbFocus = null!, _cbEffects = null!, _cbFit = null!;
    /// <summary>캔버스 밖 그림 표시와 타일맵 층 보기 선택.</summary>
    private ViewModeButton _cbOutside = null!, _cbTileView = null!;
    /// <summary>타일맵 레이어를 골랐을 때만 보이는 위 막대 보기 단추: 칸 격자, 타일 움직임 재생.</summary>
    private ToggleButton _cbTileCells = null!, _cbTileAnim = null!;
    /// <summary>위 막대 오른쪽 보기 단추 줄(타일맵 모드에서 단추를 바꿔 보일 때 그 칸을 찾음).</summary>
    private StackPanel _cbRight = null!;
    /// <summary>보기 단추들과 AI 단추 사이 구분선(보기 단추가 숨는 그리기 밖 화면에서는 같이 숨김).</summary>
    private Border _cbAiSeparator = null!;
    /// <summary>새 버전이 있을 때만 보이는 위 막대 단추(누르면 업데이트 창).</summary>
    private Button _cbUpdate = null!;

    private MenuItem _miUndo = null!, _miRedo = null!, _miRecentFolders = null!, _miRecentFiles = null!;
    private MenuItem _miGrid = null!, _miTiles = null!, _miTiled = null!, _miPivot = null!, _miOnion = null!, _miFocus = null!, _miEffects = null!, _miFiles = null!;
    private MenuItem _miTileCells = null!, _miTileAnim = null!;
    private MenuItem _miPixelPerfect = null!, _miFilled = null!, _miGlobalFill = null!, _miMirrorX = null!, _miMirrorY = null!,
        _miMirrorAtPivot = null!, _miRightErase = null!, _miWrap = null!, _miSelectTools = null!;
    private readonly List<MenuItem> _docItems = new();
    private MenuItem _miPlayTest = null!, _miRevert = null!;
    private readonly Dictionary<ToolKind, MenuItem> _toolMenuItems = new();

    private readonly TextBlock _stPos, _stColor, _stSize, _stFrame, _stZoom, _stDirty, _stMessage;
    /// <summary>상태 표시줄 "수정됨" 앞의 점.</summary>
    private readonly IconView _stDirtyDot = new(VectorIcon.Dot, AppTheme.WarningBrush)
    {
        Width = 8,
        Height = 8,
        Filled = true,
        IsVisible = false,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 4, 0),
    };
    /// <summary>상태 표시줄 오른쪽 끝의 외부 AI 연결 표시(켜져 있을 때만 — <see cref="ShowExternalActivity"/>).</summary>
    private readonly Border _stExternal;
    private readonly TextBlock _stExternalText = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
    private readonly IconView _stExternalIcon = new(VectorIcon.Plug) { Width = 12, Height = 12, VerticalAlignment = VerticalAlignment.Center };
    /// <summary>외부 AI가 도구를 부른 뒤 표시를 평소대로 되돌리는 타이머.</summary>
    private readonly DispatcherTimer _externalIdle = new() { Interval = TimeSpan.FromSeconds(4) };

    private PlayTestForm? _play;
    /// <summary>움직임 테스트 창: 편집이 잠시(400ms) 멈추면 문서를 다시 읽게 한다.</summary>
    private readonly UiDebouncer _playRefresh;
    /// <summary>편집이 잠시 멈추면 지금 문서의 메모리 썸네일을 파일 목록에 다시 보인다(AI가 MCP로 고칠 때도 바로 보이게).</summary>
    private readonly UiDebouncer _thumbRefresh;
    /// <summary>자동 저장: 편집할 때마다 다시 재는 한 번짜리 타이머(<see cref="RestartAutoSave"/>, <see cref="AutoSaveTick"/>).</summary>
    private readonly DispatcherTimer _autoSave = new();
    private bool _settingsApplied;
    /// <summary>켤 때 지난번 탭을 다시 열었다(<see cref="LoadStartupContent"/>) — 그 전에 닫히면 저장한 탭 목록을 그대로 둔다.</summary>
    private bool _startupLoaded;
    private bool _closeConfirmed, _closePending;
    private Ai.McpServer? _mcp;
    /// <summary>대상 도움말을 고르기 전 상태 표시줄 글(고르기를 마치면 되돌림).</summary>
    private string? _helpPreviousMessage;
    private Control _helpMenuRow = null!, _helpContextBar = null!, _helpStatus = null!;
    private Ai.ChatWindow? _chat;
    /// <summary>위 막대 오른쪽의 AI 채팅 단추(Claude 아이콘, 튜토리얼 'AI로 그리기'가 비춤).</summary>
    private Button _tbChat = null!;
    /// <summary>AI 참고 자료 보관소(처음 쓸 때 연다, 폴더 설정을 바꾸면 다시 연다).</summary>
    private Chickxel.Core.References.ReferenceLibrary? _refs;
    private ReferenceManagerWindow? _refsWindow;
    private readonly Updater _updater;
    /// <summary>최대화 전 일반 창 위치·크기(설정 저장용).</summary>
    private PixelPoint _normalPosition;
    private Avalonia.Size _normalSize;

    public MainForm(StartupArgs args, AppSettings settings)
    {
        _args = args;
        _settings = settings;
        _playRefresh = new UiDebouncer(TimeSpan.FromMilliseconds(400), () => _play?.DocumentChanged());
        _thumbRefresh = new UiDebouncer(TimeSpan.FromMilliseconds(500), RefreshCurrentThumbnail);
        // 사용자가 더한 글꼴은 앱 설정 폴더의 Fonts에만 둔다(글씨를 그리기 전에 정해야 프로젝트의 글꼴 이름을 찾음).
        Chickxel.Core.Text.FontLibrary.UserFolder = Path.Combine(Platform.AppFolder, "Fonts");
        // 저장하는 프로젝트에 상점에서 받은 스크립트 효과의 패키지 ID를 적는다(받는 사람이 라이브러리에 없으면 상점에서 받게)
        ProjectIO.ScriptStoreOf = EffectUpdates.StorePackageOf;
        _history = new UndoHistoryKeeper(_settings);
        _history.Failed += m => Dispatcher.UIThread.Post(() => ShowMessage(MainStrings.FormatMessage_336(m: m)));
        _updater = new Updater(_settings, this, ShowMessage, ShowUpdateButton, ConfirmCloseAll, ExitForUpdate);
        Title = "Chickxel";
        Background = AppTheme.BackBrush;
        Foreground = AppTheme.TextBrush;
        FontFamily = AppTheme.FontFamily;
        FontSize = AppTheme.FontSize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Width = 1280;
        Height = 800;
        MinWidth = 1000;
        MinHeight = 600;

        LoadShapeSets();
        LoadBrushes();

        // ── 패널
        _canvas = new PixelCanvas(_ctx);
        _start = new StartPanel();
        _browser = new FileBrowserPanel();
        _colors = new ColorPanel(_ctx);
        _tilesetPanel = new TilesetPanel(_ctx) { IsVisible = false };
        _toolOptions = new ToolOptionsPanel(_ctx);
        _preview = new PreviewPanel(_ctx);
        _timeline = new TimelinePanel(_ctx, _preview);
        _ctx.SelectedStrokeLayers = _timeline.SelectedLayersForStroke;
        _ctx.TileImageFootprint = p => TileImageEditOf(p) is { } edit && edit.Owner.Tilesets.TryGetValue(edit.TilesetKey, out var ts) && ts.Find(edit.TileId) is { } def
            ? new Size(def.Width * ts.CellWidth, def.Height * ts.CellHeight) : null;

        var canvasHost = BuildPaneArea();
        AttachWindowDrop();

        var s0 = _settings;
        _expandedPreviewHeight = s0.PreviewHeight;
        _preview.CollapsedChanged += (_, _) => SetPreviewCollapsed(_preview.Collapsed);
        // 왼쪽 패널 자리: 색 패널, 타일맵 레이어를 고르면 타일셋 패널(UpdateTileMode)
        var palettePane = new Panel { Children = { _colors, _tilesetPanel } };
        // 공용 편집 화면 배치(픽셀로 3D와 같음): 맨 왼쪽 칸 = 파일 브라우저(F8)·효과 목록(도구 막대 효과 단추 — 둘 다 켜면 위아래로 나눔, MainForm.EffectList.cs)
        var toolBar = BuildToolBar();
        _layout = new EditorLayout(BuildLeftDock(), toolBar, palettePane, canvasHost, _timeline, _preview, _toolOptions,
            new EditorLayoutSizes(s0.LeftWidth, s0.PaletteWidth, s0.RightWidth, s0.BottomHeight, s0.PreviewHeight));
        (_splitFiles, _colFiles, _filesSplitter) = (_layout.SplitLeft, _layout.LeftColumn, _layout.LeftSplitter);
        (_splitPalette, _colPalette, _splitRight, _colRight) = (_layout.SplitPalette, _layout.PaletteColumn, _layout.SplitRight, _layout.RightColumn);
        (_splitTimeline, _rowBottom, _splitRightDock, _rowPreview, _previewSplitter) = (_layout.SplitBottom, _layout.BottomRow, _layout.SplitRightDock, _layout.PreviewRow, _layout.PreviewSplitter);

        // ── 상태 표시줄
        var statusBar = new DockPanel { Height = 22, LastChildFill = true };
        _stPos = StatusLabel(statusBar, 80);
        _stColor = StatusLabel(statusBar, 100);
        _stSize = StatusLabel(statusBar, 90);
        _stFrame = StatusLabel(statusBar, 180);
        _stZoom = StatusLabel(statusBar, 60);
        _stDirty = StatusLabel(statusBar, 80);
        var dirtyCell = (Border)_stDirty.Parent!;
        dirtyCell.Child = null;
        dirtyCell.Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _stDirtyDot, _stDirty } };
        // 알림 글은 오른쪽(외부 AI 표시 왼쪽)에 글 길이만큼, 남는 가운데는 지금 도구 이름과 사용법
        _stMessage = new TextBlock
        {
            Foreground = AppTheme.DimTextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 420,
            Margin = new Thickness(6, 0, 6, 0),
        };
        _cbToolName = new TextBlock
        {
            Text = MainStrings.Ui_056,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
        };
        _cbHint = new TextBlock
        {
            Foreground = AppTheme.DimTextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(8, 0, 6, 0),
        };
        // 잘린 사용법은 마우스를 올리면 다 보인다
        _cbHint.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBlock.TextProperty) ToolTip.SetTip(_cbHint, string.IsNullOrEmpty(_cbHint.Text) ? null : _cbHint.Text);
        };
        _stExternal = new Border
        {
            IsVisible = false,
            Background = Brushes.Transparent,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1, 0, 0, 0),
            Padding = new Thickness(6, 0, 6, 0),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { _stExternalIcon, _stExternalText } },
        }.Tip(UiStrings.ExternalMcp_StatusTip).HelpAt("ai-external", shot: "ai-external-2");
        DockPanel.SetDock(_stExternal, Dock.Right);
        statusBar.Children.Add(_stExternal);
        _externalIdle.Tick += (_, _) => ShowExternalActivity(null);
        DockPanel.SetDock(_stMessage, Dock.Right);
        statusBar.Children.Add(_stMessage);
        DockPanel.SetDock(_cbToolName, Dock.Left);
        statusBar.Children.Add(_cbToolName);
        statusBar.Children.Add(_cbHint);
        var status = new Border
        {
            Background = AppTheme.PanelBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = statusBar,
        };

        // 메뉴 줄: 왼쪽 메뉴, 오른쪽 끝 계정 단추(로그인·계정 전환)와 그 왼쪽 갤러리 단추(갤러리에 올리기 — 손으로 저장하면 반짝여 공유를 권함),
        // 그 왼쪽 튜토리얼 단추(학사모 — 튜토리얼 창을 다시 엶)
        var account = new AccountButton(this);
        _galleryButton = new GalleryButton(UploadToGallery);
        var tutorial = BuildTutorialButton();
        var menuRow = new DockPanel { Background = AppTheme.PanelBrush };
        DockPanel.SetDock(account, Dock.Right);
        DockPanel.SetDock(_galleryButton, Dock.Right);
        DockPanel.SetDock(tutorial, Dock.Right);
        menuRow.Children.Add(account);
        menuRow.Children.Add(_galleryButton);
        menuRow.Children.Add(tutorial);
        menuRow.Children.Add(BuildMenu());
        var contextBar = BuildContextBar();
        _helpMenuRow = menuRow;
        _helpContextBar = contextBar;
        _helpStatus = status;
        var root = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(menuRow, Dock.Top);
        DockPanel.SetDock(contextBar, Dock.Top);
        DockPanel.SetDock(status, Dock.Bottom);
        root.Children.Add(menuRow);
        root.Children.Add(contextBar);
        root.Children.Add(status);
        root.Children.Add(BuildWorkspaceArea());
        Content = root;

        KeyState.Attach(this);
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnSpaceKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyUpEvent, OnSpaceKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, (_, _) => _spaceTapStart = null, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerPressedEvent, OnShortcutPointerPressed, RoutingStrategies.Tunnel);
        Deactivated += (_, _) => (_spaceTapStart, _spaceHeld) = (null, false);
        // 숫자·글자 입력란(도구 설정의 크기 등) 밖을 누르면 입력 상태를 끝내고 캔버스로 포커스를 돌린다(공통 모듈).
        TextFocusRelease.SetFallback(this, WorkspaceFocusTarget);
        Opened += (_, _) => OnShown();
        Closing += OnWindowClosing;
        _uptimeXp = new UptimeXp(ShowMessage);
        // 익명 사용 통계: 앱 창이 앞에 있고 최근 5분 안에 입력이 있었으면(이 창 밖 — 대화상자·떼어 낸 창 — 을 쓰는 중이면 입력과 관계없이) 쓰는 중
        AddHandler(PointerMovedEvent, (_, _) => _lastInput = _running.Elapsed, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(KeyDownEvent, (_, _) => _lastInput = _running.Elapsed, RoutingStrategies.Tunnel, handledEventsToo: true);
        _usage = new UsageStats(_settings, () => IsActive ? _running.Elapsed - _lastInput < TimeSpan.FromMinutes(5) : OwnedWindows.Any(w => w.IsActive));
        Closed += (_, _) =>
        {
            _uptimeXp.Stop();
            _usage.Stop();
            CloseWorkspaceTools();
            _discord.Dispose();
        };
        // Windows는 최대화할 때 WindowState가 바뀌기 전에 위치·크기 이벤트가 오므로 상태가 정해진 뒤에 기록한다.
        PositionChanged += (_, _) => Dispatcher.UIThread.Post(RememberNormalBounds);
        SizeChanged += (_, _) => Dispatcher.UIThread.Post(RememberNormalBounds);

        WireEvents();
        ApplySettingsBeforeShow();
        UpdateAll();
    }

    // ───────────── 구성 ─────────────

    /// <summary>접으면 제목 줄만 남기고 도구 설정에 자리를 돌려준다. 펼치면 접기 전 높이를 복원한다.</summary>
    private void SetPreviewCollapsed(bool collapsed)
    {
        if (collapsed)
        {
            if (!_previewSplitter.IsVisible) return;
            _expandedPreviewHeight = (int)Math.Round(_rowPreview.ActualHeight);
            if (_expandedPreviewHeight < MinPanelSize) _expandedPreviewHeight = _settings.PreviewHeight;
            _previewSplitter.IsVisible = false;
            _rowPreview.Height = new GridLength(MinPanelSize);
        }
        else
        {
            _previewSplitter.IsVisible = true;
            SetSplit(_rowPreview, _splitRightDock, _expandedPreviewHeight);
        }
    }


    private static TextBlock StatusLabel(DockPanel host, int width)
    {
        var text = new TextBlock
        {
            Foreground = AppTheme.TextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var cell = new Border
        {
            Width = width,
            // 대상 도움말(F1)이 글자 밖 빈 곳에서도 이 칸을 찾게.
            Background = Brushes.Transparent,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(4, 0, 4, 0),
            Child = text,
        };
        DockPanel.SetDock(cell, Dock.Left);
        host.Children.Add(cell);
        return text;
    }

    internal static Image IconImage(Bitmap bitmap, double size)
    {
        var img = new Image { Source = bitmap, Width = size, Height = size, Stretch = Stretch.Uniform };
        // 원래 크기 이상은 점 그대로, 메뉴처럼 줄일 때는 부드럽게(점이 빠지지 않게).
        RenderOptions.SetBitmapInterpolationMode(img, size >= bitmap.PixelSize.Width ? BitmapInterpolationMode.None : BitmapInterpolationMode.HighQuality);
        return img;
    }

    /// <summary>왼쪽 끝 세로 도구 막대(점 그림 아이콘, 도움말에 단축키). 아래 끝에는 저장·되돌리기 단추가 붙어 있고 도구 칸만 스크롤된다.</summary>
    private Control BuildToolBar()
    {
        var stack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1 };
        _tbFiles = ToolBarButton(Icons.Folder, MainStrings.Ui_036);
        _tbFiles.Margin = new Thickness(1);
        _tbFiles.Click += (_, _) => SetFilesVisible(!_filesShown, animate: true);
        stack.Children.Add(_tbFiles);
        var effects = BuildEffectListButton();
        effects.Margin = new Thickness(1);
        stack.Children.Add(effects);
        // 팔레트 칸 접기·펴기(픽셀로 3D 만들기 도구 막대와 같은 단추 — 캔버스를 넓게 쓸 때)
        _tbPalette = new ToggleButton
        {
            Content = new IconView(VectorIcon.Palette) { Width = Icons.Size, Height = Icons.Size },
            Padding = new Thickness(2),
            Margin = new Thickness(1, 1, 1, 6),
            MinWidth = 0,
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Center,
            Focusable = false,
            IsChecked = true,
        }.Tip(UiStrings.PixelModel_FoldPaletteTip);
        _tbPalette.Click += (_, _) => SetPaletteVisible(!_layout.PaletteShown, animate: true);
        stack.Children.Add(_tbPalette);
        foreach (var slotTools in ToolSlots)
        {
            var slot = new ToolSlotButton(slotTools.Select(t => ToolDefs.First(d => d.Tool == t)).Select(d => (d.Tool, d.Name)).ToList(), ToolKeyText);
            slot.ToolPicked += t => { _ctx.Tool = t; UpdateToolUi(); _canvas.Focus(); };
            _toolSlots.Add(slot);
            stack.Children.Add(slot);
        }
        stack.Children.Add(BuildTileToolBar());
        stack.Children.Add(BuildModelToolBar());
        var sizes = BuildSizeButtons();
        stack.Children.Add(sizes);
        ShowWhenRoom(stack, sizes);
        _tbSave = ToolBarAction(Icons.Save, MainStrings.Ui_037, () => SaveByCommand(Save()));
        _tbRevert = ToolBarAction(Icons.Revert, MainStrings.Ui_038, RevertToSaved);
        var actions = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1, Margin = new Thickness(0, 6, 0, 0) };
        actions.Children.Add(_tbSave);
        actions.Children.Add(_tbRevert);
        return EditorLayout.ToolBar(stack, actions);
    }

    private static ToggleButton ToolBarButton(Bitmap icon, string tip) => new ToggleButton
    {
        Content = IconImage(icon, Icons.Size),
        Padding = new Thickness(2),
        Margin = new Thickness(1),
        MinWidth = 0,
        MinHeight = 0,
        HorizontalAlignment = HorizontalAlignment.Center,
        Focusable = false,
    }.Tip(tip);

    /// <summary>도구 막대 아래 명령 단추(저장·되돌리기). 켜고 끄기는 <see cref="SetToolBarActionEnabled"/>(꺼지면 아이콘이 흐려짐).</summary>
    private static Button ToolBarAction(Bitmap icon, string tip, Action onClick)
    {
        var b = new Button
        {
            Content = IconImage(icon, Icons.Size),
            Padding = new Thickness(2),
            Margin = new Thickness(1),
            MinWidth = 0,
            MinHeight = 0,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Center,
            Focusable = false,
        }.Tip(tip);
        ToolTip.SetShowOnDisabled(b, true);
        b.Click += (_, _) => onClick();
        return b;
    }

    private static void SetToolBarActionEnabled(Button b, bool on)
    {
        b.IsEnabled = on;
        if (b.Content is Image icon) icon.Opacity = on ? 1 : 0.35;
    }

    /// <summary>메뉴 아래 막대: 왼쪽 작업 화면 탭, 오른쪽 보기 옵션·확대율(그리기 화면에서만). 도구 이름·사용법은 상태 표시줄에.</summary>
    private Control BuildContextBar()
    {
        var bar = new DockPanel { LastChildFill = true };

        // 오른쪽 정렬: (새 버전 알림) 보기·확대
        var right = _cbRight = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
        DockPanel.SetDock(right, Dock.Right);
        _cbUpdate = BarButton(right, MainStrings.Ui_039, MainStrings.Ui_040, () =>
        {
            if (_updater.Available is { } release) _updater.ShowUpdateDialog(release);
        });
        _cbUpdate.Background = AppTheme.AccentBrush;
        _cbUpdate.Foreground = Brushes.White;
        _cbUpdate.FontWeight = FontWeight.Bold;
        _cbUpdate.Margin = new Thickness(1, 1, 6, 1);
        _cbUpdate.IsVisible = false;
        _cbGrid = Toggle(right, MainStrings.Ui_041, MainStrings.Ui_042, () => SetPixelGrid(!_canvas.ShowPixelGrid));
        _cbTiles = Toggle(right, MainStrings.Ui_043, MainStrings.Ui_044, () => SetTileGrid(!_canvas.ShowTileGrid));
        _cbTiled = Toggle(right, MainStrings.Ui_045, MainStrings.Ui_046, () => SetTiledMode(!_canvas.TiledMode));
        _cbTileCells = Toggle(right, UiStrings.TileOptions_Grid, UiStrings.TileOptions_GridTip, () => _ctx.ShowTileCells = !_ctx.ShowTileCells);
        _cbTileAnim = Toggle(right, UiStrings.TileView_Animate, UiStrings.TileView_AnimateTip, () => _ctx.TileAnimationPlaying = !_ctx.TileAnimationPlaying);
        _cbTileView = new ViewModeButton(
            [UiStrings.TileView_FloorsAll, UiStrings.TileView_FloorsDim, UiStrings.TileView_FloorsOnly],
            () => (int)_ctx.TileViewMode,
            index => _ctx.TileViewMode = (TileFloorViewMode)index,
            UiStrings.TileView_FloorsMenuTip,
            descriptions: [UiStrings.TileView_FloorsAllTip, UiStrings.TileView_FloorsDimTip, UiStrings.TileView_FloorsOnlyTip])
        { Margin = new Thickness(4, 1, 1, 1) };
        right.Children.Add(_cbTileView);
        _cbTileCells.IsVisible = _cbTileAnim.IsVisible = _cbTileView.IsVisible = false;
        _cbPivot = Toggle(right, MainStrings.Ui_047, MainStrings.Ui_048, () => SetShowPivot(!_canvas.ShowPivot));
        _cbRegions = Toggle(right, MainStrings.Bar_Regions, MainStrings.Bar_RegionsTip, () => SetShowRegions(!_canvas.ShowRegions));
        _cbOnion = Toggle(right, MainStrings.Ui_049, MainStrings.Ui_050, () => _ctx.OnionSkin = !_ctx.OnionSkin);
        _cbFocus = Toggle(right, UiStrings.FocusLayer_Bar, UiStrings.FocusLayer_Tip, ToggleFocusLayer);
        _cbEffects = Toggle(right, MainStrings.Ui_CanvasEffects, MainStrings.Ui_CanvasEffectsTip, ToggleCanvasEffects);
        string[] outsideLabels = [UiStrings.OutsideView_Opaque, UiStrings.OutsideView_Translucent, UiStrings.OutsideView_Hidden];
        string[] outsideShort = [UiStrings.OutsideView_ShortOpaque, UiStrings.OutsideView_ShortTranslucent, UiStrings.OutsideView_ShortHidden];
        _cbOutside = new ViewModeButton(outsideLabels, () => (int)_canvas.OutsideView,
            index => _canvas.OutsideView = (OutsideImageView)index, UiStrings.OutsideView_Tip,
            index => string.Format(UiStrings.OutsideView_Bar, outsideShort[index]));
        right.Children.Add(_cbOutside);
        // 설정이 있는 보기: 단추 오른쪽에 붙인 아래 삼각형을 누르거나 단추를 우클릭하면 그 보기의 설정 팝업(바꾸면 바로 적용, 꺼져 있으면 켬)
        foreach (var (button, flyout) in new (ToggleButton, Func<Flyout>)[] { (_cbGrid, PixelGridFlyout), (_cbTiles, TileGridFlyout), (_cbTiled, TiledModeFlyout), (_cbOnion, OnionFlyout), (_cbFocus, FocusLayerFlyout) })
            WithSettingsArrow(right, button, flyout);
        right.Children.Add(BarSeparator());
        BarButton(right, BarIcon(VectorIcon.Minus), MainStrings.Ui_051, () => _canvas.ZoomStep(-1));
        right.Children.Add(_cbZoom = ZoomBox());
        BarButton(right, BarIcon(VectorIcon.Plus), MainStrings.Ui_052, () => _canvas.ZoomStep(1));
        _cbFit = Toggle(right, MainStrings.Ui_053, MainStrings.Ui_054, () =>
        {
            _canvas.AutoFit = !_canvas.AutoFit;
            if (_canvas.AutoFit) _canvas.FitToWindow();
        });
        bar.Children.Add(right);

        // AI 채팅 단추: 작업 화면 탭(그리기·애니메이션·…) 어디서나 보이게 맨 오른쪽에 따로(채팅은 따로 뜨는 창)
        var ai = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0 };
        DockPanel.SetDock(ai, Dock.Right);
        _cbAiSeparator = BarSeparator();
        ai.Children.Add(_cbAiSeparator);
        var claude = _tbChat = BarButton(ai, Ui.IconLabel(VectorIcon.Bot, "AI", 14), MainStrings.Ui_055, AiButtonClick);
        claude.Padding = new Thickness(6, 2, 7, 2);
        bar.Children.Insert(0, ai);
        // AI 단추 왼쪽: 탭 안 도구의 옵션 막대(애니메이션 배경 그림·스냅 — IWorkspaceBar)
        DockPanel.SetDock(_workspaceBarHost, Dock.Right);
        bar.Children.Insert(1, _workspaceBarHost);

        // 왼쪽: 작업 화면 탭(그리기 · 효과 만들기 — MainForm.Workspaces.cs)
        bar.Children.Add(BuildWorkspaceTabs());

        return new Border
        {
            Background = AppTheme.PanelBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, 2, 6, 2),
            Child = bar,
        };
    }

    /// <summary>
    /// 확대율 숫자 상자(100%~6400%, 캔버스 배율은 정수 배라 가까운 배율로 맞춤): 클릭하면 직접 입력, 좌우로 끌면 한 배씩,
    /// 우클릭하면 "화면에 맞추기"와 대표 배율 목록(공통 숫자 상자 메뉴).
    /// </summary>
    private NumericUpDown ZoomBox()
    {
        var box = Ui.Num(100, 6400, _canvas.Zoom * 100, 70, increment: 100);
        box.Margin = new Thickness(1);
        box.TextConverter = new PercentConverter();
        box.VerticalAlignment = VerticalAlignment.Center;
        box.Tip(MainStrings.Ui_057);
        box.Presets([100, 200, 400, 800, 1600, 3200, 6400],
            [new NumberAction(MainStrings.Ui_058, () => _canvas.FitToWindow(), new KeyGesture(Key.D0, Ctrl))],
            v => $"{v:0}%");
        box.ValueChanged += (_, _) =>
        {
            if (_syncingZoom || box.Value is not { } v) return;
            _canvas.SetZoom((int)Math.Round(v / 100m, MidpointRounding.AwayFromZero));
            // 정수 배가 아니면(예: 150%) 실제 배율로 고쳐 보인다.
            if (v != _canvas.Zoom * 100) Dispatcher.UIThread.Post(UpdateToolUi);
        };
        return box;
    }

    /// <summary>
    /// 숫자 상자 글자 변환(NumericUpDown.TextConverter는 Convert = 글자 → 값, ConvertBack = 값 → 글자): "1600%" ↔ 1600, 입력 때 % 기호는 있어도 없어도 됨.
    /// </summary>
    private sealed class PercentConverter : Avalonia.Data.Converters.IValueConverter
    {
        public object? Convert(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
            => decimal.TryParse((value as string)?.Replace("%", "").Trim(), System.Globalization.NumberStyles.Number, culture, out var d) ? d : null;

        public object? ConvertBack(object? value, Type targetType, object? parameter, System.Globalization.CultureInfo culture)
            => value is decimal d ? $"{d:0}%" : "";
    }

    private static void AddLeft(DockPanel bar, Control c)
    {
        DockPanel.SetDock(c, Dock.Left);
        c.VerticalAlignment = VerticalAlignment.Center;
        bar.Children.Add(c);
    }

    private static Border BarSeparator() => new()
    {
        Width = 1,
        Background = AppTheme.BorderBrush,
        Margin = new Thickness(5, 3, 5, 3),
    };

    /// <summary>켜고 끄는 글자 단추. 눌린 상태는 <see cref="UpdateToolUi"/>가 실제 값으로 맞춘다.</summary>
    private ToggleButton Toggle(Panel host, string text, string tip, Action onClick)
    {
        var b = new ToggleButton
        {
            Content = text,
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(1),
            MinHeight = 0,
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center,
        }.Tip(tip);
        b.Click += (_, _) => { onClick(); UpdateToolUi(); };
        host.Children.Add(b);
        return b;
    }

    /// <summary>
    /// 보기 단추 <paramref name="toggle"/>을 오른쪽 끝 작은 아래 화살표 칸과 한 단추처럼 붙인 묶음(<see cref="Ui.WithMenuArrow"/>)으로 바꾼다(같은 자리).
    /// 화살표를 누르거나 단추를 우클릭하면 설정 팝업(<paramref name="flyout"/>)을 묶음 아래에 연다.
    /// </summary>
    private static void WithSettingsArrow(Panel host, ToggleButton toggle, Func<Flyout> flyout)
    {
        int index = host.Children.IndexOf(toggle);
        host.Children.RemoveAt(index);
        toggle.Padding = new Thickness(6, 2, 4, 2);
        var group = Ui.WithMenuArrow(toggle, UiStrings.ViewOption_SettingsTip, anchor => PopupMenus.Show(anchor, flyout()));
        host.Children.Insert(index, group);
        toggle.ContextRequested += (_, e) =>
        {
            e.Handled = true;
            PopupMenus.Show(group, flyout());
        };
    }

    /// <summary>위쪽 막대 단추 안 아이콘(글자 단추와 같은 높이).</summary>
    private static IconView BarIcon(VectorIcon icon)
    {
        var v = Ui.Icon(icon, 12);
        v.Margin = new Thickness(0, 2);
        return v;
    }

    private static Button BarButton(Panel host, object content, string tip, Action onClick)
    {
        var b = new Button
        {
            Content = content,
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(1),
            MinHeight = 0,
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center,
        }.Tip(tip);
        b.Click += (_, _) => onClick();
        host.Children.Add(b);
        return b;
    }

    private Menu BuildMenu()
    {
        var menu = new Menu { Background = AppTheme.PanelBrush };

        // 파일
        var file = TopMenu("파일(_F)", MainStrings.Menu_File);
        _miRecentFolders = new MenuItem { Header = MenuHeader(MainStrings.Ui_061, null) };
        _miRecentFiles = new MenuItem { Header = MenuHeader(MainStrings.Ui_062, null) };
        _miRecentFolders.SubmenuOpened += (_, _) => FillRecent(_miRecentFolders, _settings.RecentFolders, SetRootFolder);
        _miRecentFiles.SubmenuOpened += (_, _) => FillRecent(_miRecentFiles, _settings.RecentFiles, p => OpenFile(p));
        _miRecentFolders.Items.Add(EmptyItem());
        _miRecentFiles.Items.Add(EmptyItem());
        AddItems(file,
            Cmd("새 프로젝트…", MainStrings.Menu_File_NewProject_063, () => NewProject(null), "Ctrl+N", KeyScope.Global, (Key.N, Ctrl)),
            Cmd("열기(.chickxel / PNG 가져오기)…", MainStrings.Menu_File_OpenFileDialogCmd_065, OpenFileDialogCmd, "Ctrl+O", KeyScope.Global, (Key.O, Ctrl)),
            Cmd("폴더 열기…", MainStrings.Menu_File_OpenFolder_067, OpenFolder, "Ctrl+Shift+O", KeyScope.Global, (Key.O, Ctrl | Shift)),
            Cmd("Unity 프로젝트 열기…", MainStrings.Menu_File_OpenUnityProject_069, OpenUnityProject, "Ctrl+Shift+U", KeyScope.Global, (Key.U, Ctrl | Shift)),
            _miRecentFolders,
            _miRecentFiles,
            new Separator(),
            DocCmd("저장(+ 시트 내보내기)", MainStrings.Menu_File_Save_071, () => SaveByCommand(Save()), "Ctrl+S", KeyScope.Global, (Key.S, Ctrl)),
            DocCmd("다른 이름으로 저장…", MainStrings.Menu_File_SaveAs_073, () => SaveByCommand(SaveAs()), "Ctrl+Shift+S", KeyScope.Global, (Key.S, Ctrl | Shift)),
            _miRevert = Cmd("저장한 내용으로 되돌리기", MainStrings.Menu_File_Command_075, RevertToSaved),
            DocCmd("내보내기…", MainStrings.Menu_File_OpenExportDialog_077, OpenExportDialog, "Ctrl+E", KeyScope.Global, (Key.E, Ctrl)),
            Cmd("폴더 일괄 내보내기…", UiStrings.BatchExport_Menu, ShowBatchExport),
            DocCmd("타임랩스 내보내기…", MainStrings.Timelapse_Menu, ExportTimelapse),
            WithIcon(DocCmd("갤러리에 올리기…", UiStrings.Gallery_Menu, UploadToGallery), VectorIcon.Upload),
            DocCmd("닫기", MainStrings.Menu_File_CloseProject_081, CloseActiveTab, "Ctrl+W", KeyScope.Global, (Key.W, Ctrl)),
            new Separator(),
            WithIcon(Cmd("앱 휴지통 보기…", UiStrings.S_FileBrowserPanel_ListMenu_5FC61831E6, () => _browser.ShowTrash()), VectorIcon.Trash),
            Cmd("복구 저장 문서 보기…", UiStrings.Recovery_Menu, () => ShowRecovery()),
            Cmd("시작 화면", MainStrings.Menu_File_Command_083, ShowStart),
            // 끝내기 단축키는 OS가 처리한다(Windows Alt+F4, macOS 앱 메뉴의 ⌘Q).
            Cmd("끝내기", MainStrings.Menu_File_Close_085, Close, Platform.IsMac ? "Ctrl+Q" : "Alt+F4"));

        // 편집
        var edit = TopMenu("편집(_E)", MainStrings.Menu_Edit);
        _miUndo = Cmd("실행취소", MainStrings.Menu_Edit_Undo_089, Undo, "Ctrl+Z", KeyScope.NotInText, (Key.Z, Ctrl));
        _miRedo = Cmd("다시 실행", MainStrings.Menu_Edit_Redo_091, RedoCommand, "Ctrl+Y", KeyScope.NotInText, (Key.Y, Ctrl), (Key.Z, Ctrl | Shift));
        (Key, KeyModifiers)[] deleteKeys = Platform.IsMac ? [(Key.Delete, NoMods), (Key.Back, NoMods)] : [(Key.Delete, NoMods)];
        AddItems(edit,
            _miUndo,
            _miRedo,
            new Separator(),
            DocCmd("잘라내기", MainStrings.Menu_Edit_Cut_093, Cut, "Ctrl+X", KeyScope.NotInText, (Key.X, Ctrl)),
            DocCmd("복사", MainStrings.Menu_Edit_Copy_095, Copy, "Ctrl+C", KeyScope.NotInText, (Key.C, Ctrl)),
            PixelDocCmd("이미지만 복사", MainStrings.Menu_Edit_CopyImagesOnly, CopyImagesOnly, "Ctrl+Shift+C", KeyScope.NotInText, (Key.C, Ctrl | Shift)),
            DocCmd("붙여넣기", MainStrings.Menu_Edit_Paste_097, Paste, "Ctrl+V", KeyScope.NotInText, (Key.V, Ctrl)),
            DocKeyCmd("지우기", MainStrings.Menu_Edit_DeleteSelection_099, DeleteSelection, DeleteSelectionKey, "Delete", KeyScope.NotInText, deleteKeys),
            new Separator(),
            DocCmd("모두 선택", MainStrings.Menu_Edit_SelectAll_101, SelectAll, "Ctrl+A", KeyScope.NotInText, (Key.A, Ctrl)),
            DocCmd("선택 해제", MainStrings.Menu_Edit_Deselect_103, Deselect, "Ctrl+D", KeyScope.NotInText, (Key.D, Ctrl)),
            new Separator(),
            DocCmd("좌우 뒤집기(선택/셀)", MainStrings.Menu_Edit_Flip_105, () => Flip(true), "Shift+H", KeyScope.NotInText, (Key.H, Shift)),
            DocCmd("상하 뒤집기(선택/셀)", MainStrings.Menu_Edit_Flip_107, () => Flip(false), "Shift+V", KeyScope.NotInText, (Key.V, Shift)),
            DocCmd("90° 회전(선택/캔버스)", MainStrings.Menu_Edit_Rotate_109, () => Rotate(true), "Ctrl+R", KeyScope.NotInText, (Key.R, Ctrl)),
            DocCmd("-90° 회전(선택/캔버스)", MainStrings.Menu_Edit_Rotate_111, () => Rotate(false), "Ctrl+Shift+R", KeyScope.NotInText, (Key.R, Ctrl | Shift)),
            PixelDocCmd("변형(회전·크기)…", MainStrings.Menu_Edit_BeginTransform_113, BeginTransform, "Ctrl+T", KeyScope.NotInText, (Key.T, Ctrl)),
            new Separator(),
            PixelDocCmd("외곽선 추가(기본색)", MainStrings.Menu_Edit_AddOutline_115, () => AddOutline(false), "Ctrl+Alt+O", KeyScope.NotInText, (Key.O, Ctrl | Alt)),
            PixelDocCmd("외곽선 추가(대각 포함)", MainStrings.Menu_Edit_AddOutline_117, () => AddOutline(true)),
            PixelDocCmd("색 바꾸기…", MainStrings.Menu_Edit_ReplaceColor_119, ReplaceColor, "Ctrl+Alt+R", KeyScope.NotInText, (Key.R, Ctrl | Alt)),
            _miLineArt = WithIcon(PixelDocCmd("선 정리…", UiStrings.LineArt_Menu, CleanUpLines), VectorIcon.Curve),
            _miRig = WithIcon(PixelDocCmd("뼈 심어 움직이기…", UiStrings.Rig_Menu, RigAndWalk), VectorIcon.Bone),
            new Separator(),
            DocCmd("캔버스 크기…", MainStrings.Menu_Edit_BeginCanvasResize_121, BeginCanvasResize, "Ctrl+Alt+C", KeyScope.Global, (Key.C, Ctrl | Alt)),
            PixelDocCmd("레이어 크기…", MainStrings.Menu_Edit_BeginLayerResize, BeginLayerTransform, "Alt+Shift+C", KeyScope.NotInText, (Key.C, Alt | Shift)),
            DocCmd("캔버스 전체 좌우 뒤집기(모든 프레임)", MainStrings.Menu_Edit_Structural_123, () => _ctx.Structural(() => _ctx.Project!.FlipCanvasHorizontal())),
            DocCmd("캔버스 전체 상하 뒤집기(모든 프레임)", MainStrings.Menu_Edit_Structural_125, () => _ctx.Structural(() => _ctx.Project!.FlipCanvasVertical())),
            BuildColorModeMenu(),
            PixelDocCmd("이미지에서 팔레트 만들기", MainStrings.Menu_Edit_Command_127, _colors.PaletteFromImage),
            PixelDocCmd("팔레트 색으로 변환…", MainStrings.Menu_Edit_Command_129, _colors.ConvertImageToActivePalette),
            new Separator(),
            Cmd("환경 설정…", MainStrings.Menu_Edit_ShowPreferences_131, ShowPreferences, "Ctrl+,", KeyScope.Global, (Key.OemComma, Ctrl)));
        // 선 정리는 지금 셀에 그림이 있을 때만 — 메뉴를 열 때 맞추고, 못 쓰면 까닭을 풍선으로.
        edit.SubmenuOpened += (_, _) =>
        {
            UpdateLineArtItem();
            UpdateRigItem();
        };
        Bind("편집", "선택 내려놓기", MainStrings.ShortcutCategory_Edit, MainStrings.Shortcut_CommitSelection, KeyScope.Canvas, () =>
        {
            bool transforming = _ctx.IsTransforming;
            if (_canvas.CommitCurve()) return true;
            _ctx.CommitFloating();
            if (transforming) ShowMessage(MainStrings.Message_133);
            return true;
        }, (Key.Enter, NoMods));
        Bind("편집", "선택 해제(캔버스)", MainStrings.ShortcutCategory_Edit, MainStrings.Shortcut_DeselectCanvas, KeyScope.Canvas, () =>
        {
            if (_canvas.CancelCurve()) return true;
            if (!CancelMode()) Deselect();
            return true;
        }, (Key.Escape, NoMods));
        // ←→(수정자 없음)는 프레임 이동(아래 "이전·다음 프레임(방향키)") — 옮기기 모드에서만 그쪽이 1px 옮기기를 부른다.
        foreach (var (k, dx, dy, dir, displayDir) in new[] { (Key.Left, -1, 0, "왼쪽으로", MainStrings.Ui_134), (Key.Right, 1, 0, "오른쪽으로", MainStrings.Ui_135), (Key.Up, 0, -1, "위로", MainStrings.Ui_136), (Key.Down, 0, 1, "아래로", MainStrings.Ui_137) })
        {
            Bind("편집", $"1px {dir} 옮기기", MainStrings.ShortcutCategory_Edit, MainStrings.FormatShortcut_NudgeOne(direction: displayDir), KeyScope.Canvas, () => _canvas.Nudge(dx, dy),
                dx == 0 ? [(k, NoMods), (k, Ctrl | Shift)] : [(k, Ctrl | Shift)]);
            Bind("편집", $"8px {dir} 옮기기", MainStrings.ShortcutCategory_Edit, MainStrings.FormatShortcut_NudgeEight(direction: displayDir), KeyScope.Canvas, () => _canvas.Nudge(dx * 8, dy * 8), (k, Shift));
        }

        // 보기
        var view = TopMenu("보기(_V)", MainStrings.Menu_View);
        _miGrid = Checkable(Cmd("픽셀 격자", MainStrings.Menu_View_SetPixelGrid_140, () => SetPixelGrid(!_canvas.ShowPixelGrid), "Ctrl+G", KeyScope.Global, (Key.G, Ctrl)));
        _miTiles = Checkable(Cmd("타일 격자", MainStrings.Menu_View_SetTileGrid_142, () => SetTileGrid(!_canvas.ShowTileGrid), "Ctrl+Shift+G", KeyScope.Global, (Key.G, Ctrl | Shift)));
        _miTiled = Checkable(Cmd("타일 모드(반복해 보기)", MainStrings.Menu_View_SetTiledMode_144, () => SetTiledMode(!_canvas.TiledMode), "Ctrl+Shift+T", KeyScope.Global, (Key.T, Ctrl | Shift)));
        _miPivot = Checkable(Cmd("피벗 표시", MainStrings.Menu_View_SetShowPivot_146, () => SetShowPivot(!_canvas.ShowPivot)));
        _miOnion = Checkable(DocCmd("양파 껍질", MainStrings.Menu_View_OnionSkin_148, () => _ctx.OnionSkin = !_ctx.OnionSkin, "Ctrl+J", KeyScope.Global, (Key.J, Ctrl)));
        _miFocus = Checkable(Cmd("다른 레이어 흐리게", UiStrings.FocusLayer_Menu, ToggleFocusLayer, "`", KeyScope.NotInText, (Key.OemTilde, NoMods)));
        _miEffects = Checkable(DocCmd("캔버스에 효과 보기", MainStrings.Menu_View_CanvasEffects, ToggleCanvasEffects, "Ctrl+Shift+E", KeyScope.NotInText, (Key.E, Ctrl | Shift)));
        _miTileCells = Checkable(DocCmd("타일맵 칸 격자", UiStrings.TileView_MenuCells, () => { _ctx.ShowTileCells = !_ctx.ShowTileCells; UpdateToolUi(); }));
        _miTileAnim = Checkable(DocCmd("움직이는 타일 재생", UiStrings.TileView_MenuAnimate, () => { _ctx.TileAnimationPlaying = !_ctx.TileAnimationPlaying; UpdateToolUi(); }));
        _miFiles = Checkable(Cmd("파일 브라우저", MainStrings.Menu_View_SetFilesVisible_150, () => SetFilesVisible(!_filesShown, animate: true), "F8", KeyScope.Global, (Key.F8, NoMods)));
        AddItems(view,
            Cmd("확대", MainStrings.Menu_View_ZoomStep_152, () => _canvas.ZoomStep(1), "Ctrl+=", KeyScope.NotInText, (Key.OemPlus, Ctrl), (Key.Add, Ctrl)),
            Cmd("축소", MainStrings.Menu_View_ZoomStep_154, () => _canvas.ZoomStep(-1), "Ctrl+-", KeyScope.NotInText, (Key.OemMinus, Ctrl), (Key.Subtract, Ctrl)),
            Cmd("화면에 맞추기", MainStrings.Menu_View_FitToWindow_156, _canvas.FitToWindow, "Ctrl+0", KeyScope.Global, (Key.D0, Ctrl), (Key.NumPad0, Ctrl)),
            Cmd("실제 크기(1배)", MainStrings.Menu_View_SetZoom_158, () => _canvas.SetZoom(1), "Ctrl+1", KeyScope.Global, (Key.D1, Ctrl), (Key.NumPad1, Ctrl)),
            new Separator(),
            _miGrid, _miTiles, _miTiled, _miPivot, _miOnion, _miFocus, _miEffects, _miTileCells, _miTileAnim,
            Cmd("격자 설정…", MainStrings.Menu_View_Command_160, GridSettings),
            new Separator(),
            DocCmd("다음 탭", MainStrings.Tabs_Next, () => CycleTab(1), "Ctrl+Tab", KeyScope.Global, (Key.Tab, Ctrl)),
            DocCmd("이전 탭", MainStrings.Tabs_Previous, () => CycleTab(-1), "Ctrl+Shift+Tab", KeyScope.Global, (Key.Tab, Ctrl | Shift)),
            WithIcon(DocCmd("다른 쪽으로 옮기기", MainStrings.Tabs_MoveToOther, () => { if (_activeTab is { } t) MoveTabToOtherPane(t); }), VectorIcon.Columns2),
            new Separator(),
            _miFiles,
            new Separator(),
            _miPlayTest = DocCmd("움직임 테스트", MainStrings.Menu_Test_ShowPlayTest_224, ShowPlayTest, "F5", KeyScope.Global, (Key.F5, NoMods)));
        // 누르고 있는 동안 이전 프레임 보기(키를 떼면 캔버스가 끈다 — PixelCanvas.PeekKey)
        Bind("보기", "이전 프레임 보기(누르고 있기)", MainStrings.ShortcutCategory_View, MainStrings.Shortcut_PeekPrevious, KeyScope.NotInText, () => { if (_ctx.HasProject) _canvas.PeekPrevious = true; return true; }, (Key.H, NoMods));

        // 프레임·레이어
        var frame = TopMenu("프레임·레이어(_R)", MainStrings.Menu_FrameLayer);
        AddItems(frame,
            DocCmd("재생 / 정지", MainStrings.Menu_FrameLayer_TogglePlay_164, _preview.TogglePlay, "Shift+Enter", KeyScope.Global, (Key.Enter, Shift)),
            DocCmd("이전 프레임", MainStrings.Menu_FrameLayer_StepFrame_166, () => _timeline.StepFrame(-1), ",", KeyScope.NotInText, (Key.OemComma, NoMods)),
            DocCmd("다음 프레임", MainStrings.Menu_FrameLayer_StepFrame_168, () => _timeline.StepFrame(1), ".", KeyScope.NotInText, (Key.OemPeriod, NoMods)),
            DocCmd("첫 프레임", MainStrings.Menu_FrameLayer_SetCurrentFrame_170, () => _ctx.SetCurrentFrame(0), "Home", KeyScope.Canvas, (Key.Home, NoMods)),
            DocCmd("마지막 프레임", MainStrings.Menu_FrameLayer_SetCurrentFrame_172, () => _ctx.SetCurrentFrame(_ctx.FrameCount - 1), "End", KeyScope.Canvas, (Key.End, NoMods)),
            new Separator(),
            DocCmd("새 빈 프레임", MainStrings.Menu_FrameLayer_NewEmptyFrame_174, _timeline.NewEmptyFrame, "Alt+N", KeyScope.Global, (Key.N, Alt)),
            DocCmd("프레임 복제", MainStrings.Menu_FrameLayer_DuplicateFrame_176, _timeline.DuplicateFrame, "Alt+D", KeyScope.Global, (Key.D, Alt)),
            DocCmd("프레임 삭제", MainStrings.Menu_FrameLayer_Command_178, _timeline.DeleteFrame),
            new Separator(),
            DocCmd("새 레이어", MainStrings.Menu_FrameLayer_AddLayer_180, _timeline.AddLayer, "Shift+N", KeyScope.NotInText, (Key.N, Shift)),
            DocCmd("새 빈 레이어", MainStrings.Menu_FrameLayer_AddEmptyLayer, _timeline.AddEmptyLayer, "Ctrl+Shift+N", KeyScope.Global, (Key.N, Ctrl | Shift)),
            DocCmd("새 자식 레이어…", MainStrings.Menu_FrameLayer_AddChildLayer, _timeline.AddChildLayer, "Shift+P", KeyScope.NotInText, (Key.P, Shift)),
            WithIcon(DocCmd("새 타일맵 레이어…", UiStrings.Tile_MenuAddLayer, _timeline.AddTilemapLayer, "Alt+Shift+N", KeyScope.NotInText, (Key.N, Alt | Shift)), VectorIcon.Grid3x3),
            DocCmd("타일맵을 레이어로 변환", UiStrings.Tile_MenuConvert, () => _timeline.ConvertTilemap(_ctx.CurrentLayer)),
            WithIcon(DocCmd("새 3D 오브젝트 레이어…", UiStrings.Model3D_MenuAddLayer, _timeline.AddModelLayer), VectorIcon.Cube),
            DocCmd("3D 모델 다시 열기…", UiStrings.Model3D_MenuReopen, () =>
            {
                if (_ctx.CurrentModelLayer is { } layer) ReopenModelLayer(layer);
                else ShowMessage(UiStrings.Model3D_NotSelected);
            }),
            DocCmd("3D 오브젝트를 픽셀 레이어로 바꾸기", UiStrings.Model3D_MenuToPixels, () =>
            {
                if (_ctx.CurrentModelLayer is { } layer) _timeline.ConvertModelToPixels(layer);
                else ShowMessage(UiStrings.Model3D_NotSelected);
            }),
            DocCmd("부위 크기…", MainStrings.Menu_FrameLayer_Command_186, _timeline.ResizePart),
            // 파일 탐색기에 포커스가 있으면 F2는 탐색기의 파일 이름 바꾸기가 받는다(창의 미리 받기가 먼저 돌아 레이어 이름 바꾸기가 가로채지 않게).
            DocKeyCmd("레이어 이름 바꾸기", MainStrings.Menu_FrameLayer_BeginRenameLayer_188, _timeline.BeginRenameLayer,
                () => { if (_browser.IsKeyboardFocusWithin) return false; _timeline.BeginRenameLayer(); return true; }, "F2", KeyScope.NotInText, (Key.F2, NoMods)),
            BuildBlendMenu(),
            DocCmd("이전 스킨(현재 그룹)", MainStrings.Menu_FrameLayer_StepSkin_190, () => StepSkin(-1), "Alt+[", KeyScope.NotInText, (Key.OemOpenBrackets, Alt)),
            DocCmd("다음 스킨(현재 그룹)", MainStrings.Menu_FrameLayer_StepSkin_192, () => StepSkin(1), "Alt+]", KeyScope.NotInText, (Key.OemCloseBrackets, Alt)),
            DocCmd("스킨 관리…", MainStrings.Menu_FrameLayer_OpenSkinManager_194, () => _timeline.OpenSkinManager(null)),
            new Separator(),
            DocCmd("새 태그(애니메이션)…", MainStrings.Menu_FrameLayer_Command_196, _timeline.NewTag),
            new Separator(),
            DocCmd("격자로 나눠 프레임 만들기(시트 → 프레임)…", MainStrings.Menu_FrameLayer_Command_198, SplitIntoFrames));
        // ←→ = 이전·다음 프레임(글자 입력란 밖이면 어디서든 — 팔레트 등을 만진 뒤에도). ArrowStepFrame이 타임라인 표·캔버스 옮기기 모드를 가른다.
        foreach (var (k, delta, name, display) in new[] { (Key.Left, -1, "이전 프레임(방향키)", MainStrings.Shortcut_StepFrameArrowPrevious), (Key.Right, 1, "다음 프레임(방향키)", MainStrings.Shortcut_StepFrameArrowNext) })
            Bind("프레임·레이어", name, MainStrings.ShortcutCategory_FrameLayer, display, KeyScope.NotInText, () => ArrowStepFrame(delta), (k, NoMods));

        AddRegionCommands(view, frame);

        // 도구: 선택 도구 넷은 "선택" 아래, 그리기 옵션과 브러시 명령은 "그리기 옵션" 아래에 넣어 메뉴를 짧게 둔다.
        var tools = TopMenu("도구(_T)", MainStrings.Menu_Tools);
        _miSelectTools = new MenuItem { Header = MenuHeader(MainStrings.Menu_Tools_Selection, null), ToggleType = MenuItemToggleType.CheckBox, Icon = IconImage(Icons.For(ToolKind.Select), 16) };
        foreach (var (tool, id, name, key, _) in ToolDefs)
        {
            var t = tool;
            // 이미 고른 도구를 다시 눌러도 메뉴 체크가 풀린 채로 남지 않게 UI를 다시 맞춘다.
            (Key, KeyModifiers)[] keys = Shortcuts.Parse(key) is { } chord ? [(chord.Key, chord.Mods)] : [];
            var mi = Checkable(Cmd(id, name, () => PickTool(t), null, KeyScope.NotInText, keys));
            mi.Icon = IconImage(Icons.For(tool), 16);
            _toolMenuItems[tool] = mi;
            if (!EditorContext.IsSelectionTool(tool)) tools.Items.Add(mi);
            else
            {
                if (_miSelectTools.Items.Count == 0) tools.Items.Add(_miSelectTools);
                _miSelectTools.Items.Add(mi);
            }
        }
        // M = 선택 칸: 칸의 지금 선택 도구, 이미 선택 도구면 다음 선택 도구.
        Bind("도구", SelectCycleName, MainStrings.ShortcutCategory_Tools, MainStrings.Shortcut_CycleSelection, KeyScope.NotInText, () => { CycleSelectionTool(); return true; }, (Key.M, NoMods));
        // L = 도형 도구의 선(예전 선 도구 자리, 같은 명령 이름이라 바꾼 키도 이어짐).
        Bind("도구", "선", MainStrings.ShortcutCategory_Tools, MainStrings.Shortcut_ShapeLine, KeyScope.NotInText,
            () => { if (_ctx.IsTilemapSelected) { PickTool(ToolKind.Shape); return true; } _ctx.Tool = ToolKind.Shape; _ctx.ShapeKind = ShapeKind.Line; UpdateToolUi(); return true; }, (Key.L, NoMods));
        _miFilled = Checkable(Cmd("도형 채움", MainStrings.Menu_Tools_ShapeFilled_202, () => _ctx.ShapeFilled = !_ctx.ShapeFilled, "U", KeyScope.NotInText, (Key.U, NoMods)));
        _miGlobalFill = Checkable(Cmd("채우기: 같은 색 전체", MainStrings.Menu_Tools_FillContiguous_204, () => _ctx.FillContiguous = !_ctx.FillContiguous, "Shift+G", KeyScope.NotInText, (Key.G, Shift)));
        _miPixelPerfect = Checkable(Cmd("픽셀 퍼펙트", MainStrings.Menu_Tools_PixelPerfect_206, () => _ctx.PixelPerfect = !_ctx.PixelPerfect, "P", KeyScope.NotInText, (Key.P, NoMods)));
        _miMirrorX = Checkable(Cmd("좌우 대칭 그리기", MainStrings.Menu_Tools_MirrorX_208, () => _ctx.MirrorX = !_ctx.MirrorX, "Shift+X", KeyScope.NotInText, (Key.X, Shift)));
        _miMirrorY = Checkable(Cmd("상하 대칭 그리기", MainStrings.Menu_Tools_MirrorY_210, () => _ctx.MirrorY = !_ctx.MirrorY, "Shift+Y", KeyScope.NotInText, (Key.Y, Shift)));
        _miMirrorAtPivot = Checkable(Cmd("대칭: 피벗 기준", MainStrings.Menu_Tools_MirrorAtPivot, () => _ctx.MirrorAtPivot = !_ctx.MirrorAtPivot));
        _miRightErase = Checkable(Cmd("오른쪽 버튼 = 지우개", MainStrings.Menu_Tools_RightButtonErases_212, () => _ctx.RightButtonErases = !_ctx.RightButtonErases));
        _miWrap = Checkable(Cmd("이동: 순환", MainStrings.Menu_Tools_MoveWrap_214, () => _ctx.MoveWrap = !_ctx.MoveWrap));
        var drawOptions = WithIcon(new MenuItem { Header = MenuHeader(MainStrings.Menu_Tools_DrawOptions, null) }, VectorIcon.SlidersHorizontal);
        AddItems(drawOptions,
            _miFilled, _miGlobalFill, _miPixelPerfect, _miMirrorX, _miMirrorY, _miMirrorAtPivot, _miRightErase, _miWrap,
            new Separator(),
            Cmd("브러시 크게", MainStrings.Menu_Tools_BrushSize_216, () => _ctx.BrushSize++, "]", KeyScope.NotInText, (Key.OemCloseBrackets, NoMods)),
            Cmd("브러시 작게", MainStrings.Menu_Tools_BrushSize_218, () => _ctx.BrushSize--, "[", KeyScope.NotInText, (Key.OemOpenBrackets, NoMods)),
            Cmd("기본색 ↔ 보조색", MainStrings.Menu_Tools_SwapColors_220, () => { if (_ctx.IsTilemapSelected) TurnTileStamp(TileTransform.FlipX); else _ctx.SwapColors(); }, "X", KeyScope.NotInText, (Key.X, NoMods)));
        Bind("도구", "타일 붓 상하 뒤집기", MainStrings.ShortcutCategory_Tools, UiStrings.Tile_ShortcutFlipY, KeyScope.NotInText,
            () => { if (!_ctx.IsTilemapSelected) return false; TurnTileStamp(TileTransform.FlipY); return true; }, (Key.Y, NoMods));
        Bind("도구", "타일 붓 돌리기", MainStrings.ShortcutCategory_Tools, UiStrings.Tile_ShortcutRotate, KeyScope.NotInText,
            () => { if (!_ctx.IsTilemapSelected) return false; TurnTileStamp(TileTransform.Rotate90); return true; }, (Key.Z, NoMods));
        AddItems(tools, new Separator(), drawOptions);
        // 그라데이션 프리셋은 에셋 관리자에서 보고 고친다(그라데이션 편집기의 관리 단추는 프리셋 창을 그대로 연다).
        AddItems(tools, new Separator(), WithIcon(Cmd("에셋 관리자", UiStrings.Assets_Menu, () => AssetManagerWindow.Open(this)), VectorIcon.Package));


        // AI
        var ai = TopMenu("AI(_A)", MainStrings.Menu_Category_Ai);
        var refs = Cmd("참고 자료", MainStrings.Menu_Ai_References, ShowReferences);
        refs.Icon = Ui.Icon(VectorIcon.BookImage, 14);
        AddItems(ai,
            Cmd("AI 채팅", MainStrings.Menu_Ai_ToggleChat_226, ToggleChat, "Ctrl+L", KeyScope.Global, (Key.L, Ctrl)),
            WithIcon(Cmd("AI 상태 열기…", UiStrings.AiStatus_OpenMenu, () => OpenAiStatus(this)), VectorIcon.Info),
            WithIcon(Cmd("외부 AI 연결…", UiStrings.ExternalMcp_OpenMenu, ShowExternalAi), VectorIcon.Plug),
            refs,
            new Separator(),
            WithIcon(Cmd("AI 그림 픽셀로 정리…", MainStrings.Menu_Ai_Pixelate, () => ShowPixelate(null)), VectorIcon.Grid3x3),
            WithIcon(DocCmd("현재 레이어를 픽셀로 정리…", MainStrings.Menu_Ai_PixelateLayer, PixelateCurrentLayer), VectorIcon.Grid3x3),
            // 효과 만들기는 AI 칸과 함께 쓰는 창이라 AI 메뉴에 둔다(효과 넣기 흐름과는 따로).
            new Separator(),
            WithIcon(Cmd("효과 만들기", UiStrings.EffectMaker_Menu, () => EffectMakerWindow.Open(this, _ctx)), VectorIcon.Sparkles));

        // 3D: 3D 모델과 3D 효과
        var threeD = TopMenu("3D(_D)", MainStrings.Menu_3D);
        AddItems(threeD,
            WithIcon(Cmd("3D 모델 열기…", MainStrings.Menu_3D_OpenModel, OpenModelWindow), VectorIcon.Cube),
            WithIcon(Cmd("픽셀로 3D 만들기…", MainStrings.Menu_3D_PixelModel, ShowPixelModel), VectorIcon.Cube));

        // 도움말
        var help = TopMenu("도움말(_H)", MainStrings.Menu_Help);
        var website = Cmd("홈페이지", MainStrings.Menu_Help_Website, () => Updater.OpenUrl(this, AppInfo.LocalizedWebsiteUrl));
        website.Icon = Ui.Icon(VectorIcon.Globe, 14);
        var discord = Cmd("Discord에 제보·아이디어", MainStrings.Menu_Help_Discord, () => Updater.OpenUrl(this, AppInfo.DiscordUrl));
        // 로고와 글자를 Discord 색으로(머리글은 단축키를 바꿀 때 다시 만들어지므로 항목 글자색으로 물려준다)
        discord.Foreground = AppTheme.DiscordBrush;
        discord.Icon = new IconView(VectorIcon.Discord, AppTheme.DiscordBrush) { Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center };
        AddItems(help,
            Cmd("대상 도움말", UiStrings.Help_SelectTarget, () => HelpPicker.Toggle(this), "F1", KeyScope.Global, (Key.F1, NoMods)),
            Cmd("사용 가이드", MainStrings.Menu_Help_Guide, () => HelpWindow.Open(this)),
            WithIcon(Cmd("튜토리얼", MainStrings.Menu_Help_Tutorial, () => TutorialWindow.Open(this, _settings)), VectorIcon.GraduationCap),
            website,
            WithIcon(Cmd("Chickxel 계정", UiStrings.Account_Menu, () => AccountDialog.Show(this)), VectorIcon.CircleUser),
            Cmd("단축키 목록", MainStrings.Menu_Help_ShowShortcuts_230, ShowShortcuts),
            Cmd("설정 파일 위치 열기", MainStrings.Menu_Help_Command_232, OpenSettingsFolder),
            Cmd("오류 로그 폴더 열기", MainStrings.Menu_Help_Command_234, OpenLogFolder),
            discord,
            new Separator(),
            Cmd("업데이트 확인…", MainStrings.Menu_Help_CheckAsync_236, () => _ = _updater.CheckAsync(manual: true)),
            Cmd("Chickxel 정보…", MainStrings.Menu_Help_AboutDialog_238, () => new AboutDialog().ShowDialog(this)));

        foreach (var top in new[] { file, edit, view, frame, tools, ai, threeD, help }) menu.Items.Add(top);
        return menu;
    }

    /// <summary>위 메뉴. 이어서 만드는 명령의 단축키 분류(예: "편집")가 된다.</summary>
    private MenuItem TopMenu(string id, string text)
    {
        _cmdCategory = id[..(id.IndexOf('(') is var i and > 0 ? i : id.Length)];
        _cmdCategoryDisplay = _cmdCategory switch
        {
            "파일" => MainStrings.ShortcutCategory_File,
            "편집" => MainStrings.ShortcutCategory_Edit,
            "보기" => MainStrings.ShortcutCategory_View,
            "프레임·레이어" => MainStrings.ShortcutCategory_FrameLayer,
            "도구" => MainStrings.ShortcutCategory_Tools,
            "테스트" => MainStrings.ShortcutCategory_Test,
            "AI" => MainStrings.ShortcutCategory_Ai,
            "3D" => MainStrings.ShortcutCategory_3D,
            "도움말" => MainStrings.ShortcutCategory_Help,
            _ => throw new InvalidOperationException(id),
        };
        return new MenuItem { Header = text };
    }

    private static void AddItems(MenuItem parent, params Control[] items)
    {
        foreach (var it in items) parent.Items.Add(it);
    }

    /// <summary>메뉴 글자 + 오른쪽 단축키 표기(OS 표기로 바꿈). 밑줄(_)이 접근 키로 바뀌지 않게 TextBlock으로 그린다.</summary>
    private static Grid MenuHeader(string text, string? keyText)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        g.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        if (keyText is not null)
        {
            var k = new TextBlock
            {
                Text = Ui.Shortcut(keyText),
                Foreground = AppTheme.DimTextBrush,
                Margin = new Thickness(24, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(k, 1);
            g.Children.Add(k);
        }
        return g;
    }

    private static void SetMenuText(MenuItem mi, string text)
    {
        if (mi.Header is Grid g && g.Children.Count > 0 && g.Children[0] is TextBlock t) t.Text = text;
        else mi.Header = text;
    }

    private static MenuItem Checkable(MenuItem mi)
    {
        mi.ToggleType = MenuItemToggleType.CheckBox;
        return mi;
    }

    private static MenuItem EmptyItem() => new() { Header = MenuHeader(MainStrings.Ui_240, null), IsEnabled = false };

    /// <summary>
    /// 메뉴 명령 + 단축키 등록(<see cref="Register"/>). 단축키 표기는 지금 단축키(사용자 설정)로 메뉴에 보이고,
    /// <paramref name="keyText"/>는 등록된 키가 없을 때만 보인다(OS가 처리하는 끝내기 등).
    /// </summary>
    private MenuItem Cmd(string id, string text, Action action, string? keyText = null, KeyScope scope = KeyScope.Global, params (Key, KeyModifiers)[] keys)
    {
        var mi = new MenuItem { Header = MenuHeader(text, keyText) };
        // 메뉴가 닫힌 뒤 실행한다(대화상자를 띄워도 메뉴가 남지 않게).
        mi.Click += (_, _) => Dispatcher.UIThread.Post(action);
        Register(_cmdCategory, id, _cmdCategoryDisplay, text, scope, () => { action(); return true; }, keys, mi, keys.Length == 0 ? keyText : null);
        return mi;
    }

    /// <summary>프로젝트가 있어야 쓸 수 있는 명령(없으면 비활성).</summary>
    private MenuItem DocCmd(string id, string text, Action action, string? keyText = null, KeyScope scope = KeyScope.Global, params (Key, KeyModifiers)[] keys)
    {
        var mi = Cmd(id, text, () => { if (_ctx.HasProject) action(); }, keyText, scope, keys);
        _docItems.Add(mi);
        return mi;
    }

    /// <summary>
    /// 프로젝트가 있어야 쓸 수 있는 명령인데, 단축키는 <paramref name="keyAction"/>이 true일 때만 키를 먹는다(false면 포커스된 컨트롤이 키를 받음).
    /// 메뉴로 고르면 <paramref name="action"/>을 그대로 한다.
    /// </summary>
    private MenuItem DocKeyCmd(string id, string text, Action action, Func<bool> keyAction, string keyText, KeyScope scope, params (Key, KeyModifiers)[] keys)
    {
        var mi = new MenuItem { Header = MenuHeader(text, keyText) };
        mi.Click += (_, _) => Dispatcher.UIThread.Post(() => { if (_ctx.HasProject) action(); });
        Register(_cmdCategory, id, _cmdCategoryDisplay, text, scope, () => _ctx.HasProject && keyAction(), keys, mi, keys.Length == 0 ? keyText : null);
        _docItems.Add(mi);
        return mi;
    }

    /// <summary>메뉴 없는 단축키 명령. <paramref name="action"/>이 false면 키를 처리하지 않은 것으로 본다.</summary>
    private void Bind(string category, string name, string categoryDisplay, string nameDisplay, KeyScope scope, Func<bool> action, params (Key, KeyModifiers)[] keys)
        => Register(category, name, categoryDisplay, nameDisplay, scope, action, keys, null, null);

    private void Register(string category, string name, string categoryDisplay, string nameDisplay, KeyScope scope, Func<bool> action, (Key, KeyModifiers)[] keys, MenuItem? item, string? fixedKeyText)
    {
        var id = $"{category}/{name}";
        if (_commands.Any(c => c.Info.Id == id)) throw new InvalidOperationException(MainStrings.FormatShortcut_DuplicateId(id: id));
        var defaults = keys.Select(k => new KeyChord(k.Item1, k.Item2)).ToArray();
        _commands.Add(new CommandEntry(new ShortcutCommand(id, categoryDisplay, nameDisplay, defaults), scope, action, item, fixedKeyText) { Keys = defaults.ToList() });
    }

    /// <summary>단축키를 바꿀 수 있는 명령(등록 순서 = 메뉴 순서).</summary>
    private sealed class CommandEntry(ShortcutCommand info, KeyScope scope, Func<bool> action, MenuItem? item, string? fixedKeyText)
    {
        public ShortcutCommand Info { get; } = info;
        public KeyScope Scope { get; } = scope;
        public Func<bool> Action { get; } = action;
        public MenuItem? Item { get; } = item;
        public string? FixedKeyText { get; } = fixedKeyText;
        public List<KeyChord> Keys { get; set; } = new();
    }

    /// <summary>
    /// 설정의 사용자 단축키(<see cref="AppSettings.Shortcuts"/>, 기본값과 다른 것만)를 적용한다: 키 표를 다시 만들고
    /// 메뉴·도구 막대·이전 프레임 보기 키를 맞춘다. 같은 키가 여럿이면 나중 명령이 이긴다(환경 설정 창은 겹치지 않게 함).
    /// </summary>
    private void ApplyShortcuts()
    {
        _keys.Clear();
        foreach (var c in _commands)
        {
            c.Keys = _settings.Shortcuts is { } map && map.TryGetValue(c.Info.Id, out var custom)
                ? custom.Select(Shortcuts.Parse).OfType<KeyChord>().Distinct().ToList()
                : c.Info.Defaults.ToList();
            foreach (var k in c.Keys) _keys[k] = (c.Scope, c.Action);
            if (c.Item is { } mi)
                mi.Header = MenuHeader(MenuText(mi), c.Keys.Count > 0 ? Shortcuts.Format(c.Keys[0]) : c.FixedKeyText);
        }
        _canvas.PeekKey = Command("보기/이전 프레임 보기(누르고 있기)").Keys.Where(k => !k.IsMouse).Select(k => (Key?)k.Key).FirstOrDefault();
        HelpWindow.Shortcuts = id => _commands.FirstOrDefault(c => c.Info.Id == id)?.Keys;
        HelpWindow.RefreshShortcuts();
        foreach (var slot in _toolSlots) slot.RefreshTip();
        RefreshSizeButtonTips();
        _preview.CanvasResizeText = CanvasResizeMenuText;
        _canvas.TransformKeys = (KeyText("편집/변형(회전·크기)…"), KeyText(LayerSizeCommand));
        if (_tbFiles is not null) _tbFiles.Tip(KeyHint(MainStrings.Ui_241, "보기/파일 브라우저"));
        ApplyTabTips();
        UpdateToolUi();
    }

    private CommandEntry Command(string id) => _commands.First(c => c.Info.Id == id);

    /// <summary>메뉴 항목의 글자(단축키 표기 제외).</summary>
    private static string MenuText(MenuItem mi) => mi.Header is Grid g && g.Children.Count > 0 && g.Children[0] is TextBlock t ? t.Text ?? "" : mi.Header?.ToString() ?? "";

    /// <summary>명령의 첫 단축키 표기(없으면 빈 문자열).</summary>
    private string KeyText(string id) => _commands.FirstOrDefault(c => c.Info.Id == id)?.Keys is { Count: > 0 } k ? Shortcuts.Format(k[0]) : "";

    /// <summary>"설명 (단축키)" — 단축키가 없으면 설명만.</summary>
    private string KeyHint(string text, string id) => KeyText(id) is { Length: > 0 } k ? $"{text} ({k})" : text;

    private const string SelectCycleName = "선택 칸(다음 선택 도구)";

    /// <summary>도구 단축키 표기. 자기 키가 없는 선택 도구(사각·원)는 선택 칸 키(M).</summary>
    private string ToolKeyText(ToolKind tool)
    {
        var own = KeyText($"도구/{ToolDefs.First(d => d.Tool == tool).Id}");
        if (own.Length > 0 || !EditorContext.IsSelectionTool(tool)) return own;
        return KeyText($"도구/{SelectCycleName}");
    }

    private void FillRecent(MenuItem parent, List<string> list, Action<string> open)
    {
        parent.Items.Clear();
        foreach (var p in list)
        {
            var path = p;
            var mi = new MenuItem { Header = MenuHeader(p, null) };
            mi.Click += (_, _) => Dispatcher.UIThread.Post(() => open(path));
            parent.Items.Add(mi);
        }
        if (list.Count == 0) parent.Items.Add(EmptyItem());
        else
        {
            parent.Items.Add(new Separator());
            var clear = new MenuItem { Header = MenuHeader(MainStrings.Ui_242, null) };
            clear.Click += (_, _) => list.Clear();
            parent.Items.Add(clear);
        }
    }

    // ───────────── 이벤트 연결 ─────────────

    private void WireEvents()
    {
        _ctx.ProjectReplaced += (_, _) =>
        {
            _undoOrder.Track(_ctx.Project?.History);
            _play?.DocumentChanged();
            UpdateAll();
            SyncUnsaved();
        };
        _ctx.DirtyChanged += (_, _) =>
        {
            UpdateTitle();
            UpdateStatus();
        };
        _ctx.ProjectChanged += (_, e) =>
        {
            if ((e.Change & (ProjectChange.Canvas | ProjectChange.Path | ProjectChange.Frames | ProjectChange.Layers)) != 0) { UpdateTitle(); UpdateStatus(); }
            // 이름·경로가 바뀌면(다른 이름으로 저장 등) 탭 제목과 파일 목록 점도.
            if ((e.Change & ProjectChange.Path) != 0) { RefreshPanes(); SyncUnsaved(); }
            // 움직임 테스트 창은 편집이 잠시 멈추면 다시 읽는다(스트로크 중에는 미룸).
            if (_play is not null && !_ctx.Project!.IsStrokeActive) _playRefresh.Restart();
            // 파일 목록의 썸네일도(저장 안 한 문서는 메모리 속 그림)
            if (!_ctx.Project!.IsStrokeActive) _thumbRefresh.Restart();
        };
        _ctx.CurrentChanged += (_, _) => { UpdateStatus(); UpdateToolUi(); };
        // 실행취소 기록이 바뀔 때마다(편집·실행취소·다시 실행, 문서 바꿈) 자동 저장 타이머를 처음부터 다시 잰다.
        _ctx.UndoChanged += (_, _) => { UpdateUndoItems(); RestartAutoSave(); _thumbRefresh.Restart(); };
        _autoSave.Tick += (_, _) => AutoSaveTick();
        InitRecovery();
        _ctx.ToolChanged += (_, _) => UpdateToolUi();
        _ctx.ToolOptionsChanged += (_, _) => UpdateToolUi();
        _ctx.OnionSkinChanged += (_, _) => UpdateToolUi();
        // 캔버스 크기 모드를 적용하면(확인·Enter, 다른 편집 전 자동 적용) 새 크기를 화면에 맞춘다.
        _ctx.CanvasResized += (_, message) =>
        {
            _canvas.FitToWindow();
            ShowMessage(message);
        };
        _toolOptions.StatusMessage += (_, message) => ShowMessage(message);

        _canvas.ZoomChanged += (_, _) => { _settings.Zoom = _canvas.Zoom; UpdateStatus(); };
        _canvas.HoverChanged += (_, p) => UpdateHover(p);
        _canvas.Message += (_, m) => ShowMessage(m);
        _timeline.Message += (_, m) => ShowMessage(m);
        _timeline.CanvasSizeRequested += (_, _) => BeginCanvasResize();
        // 캔버스 칩의 글자: 피벗 도구로 캔버스 피벗을 고친다(레이어 행을 누르면 다시 레이어 피벗).
        _timeline.CanvasPivotRequested += (_, _) =>
        {
            _ctx.Tool = ToolKind.Pivot;
            _ctx.SetPivotCanvasTarget(true);
            UpdateToolUi();
        };
        // 타임라인에서 효과 하나를 고르면 오른쪽 독 도구 설정 아래에 그 효과 설정을 보인다.
        _timeline.EffectFocusChanged += (_, focus) => _toolOptions.ShowEffect(focus?.Layer, focus?.Index ?? -1);
        _toolOptions.EffectDialogRequested += (layer, index) => _timeline.OpenEffect(layer, index);
        // 이동 도구는 타임라인에서 고른 셀들을 함께 옮긴다.
        _ctx.SelectedCels = _timeline.SelectedCelTargets;
        _preview.Message += (_, m) => ShowMessage(m);
        // 프레임 화면 그림(캔버스 크기)은 프레임 (0,0)에 있던 그림으로 본다.
        _preview.CopyRequested += (_, img) => PutImageOnClipboard(img, FrameImageOrigin(img));
        _timeline.ImageCopyRequested += (_, img) => PutImageOnClipboard(img, FrameImageOrigin(img));
        _timeline.ModelLayerAddRequested += AddModelLayerFromFile;
        _timeline.ModelReopenRequested += ReopenModelLayer;
        _toolOptions.ModelSettingsRequested += () =>
        {
            if (_ctx.CurrentModelLayer is { } layer) ReopenModelLayer(layer);
        };
        _preview.GifExportRequested += (_, _) => OpenExportDialog(ExportFormat.Gif);
        // 크게 보기 창에서 골랐어도 캔버스가 있는 본 창으로 온다.
        _preview.CanvasResizeRequested += (_, _) => { Activate(); BeginCanvasResize(); };
        _preview.FileSaved += (_, path) => _browser.RefreshFile(path);
        _preview.TabRequested += (_, _) => OpenPreviewTab();

        _browser.SpriteDefaults = () => new SpriteSettings { PixelsPerUnit = _settings.LastPpu, Mode = SpriteMode.Multiple };
        _browser.FindOpenDocument = path => TryGetOpenDocument(path, out var doc) ? doc : null;
        _browser.TrashPolicy = () => _settings.TrashPolicy;
        _browser.TrashPolicyChanged += policy => _settings.TrashPolicy = policy;
        _browser.Message += (_, m) => ShowMessage(m);
        // 보관 기간이 지났거나 용량을 넘친 휴지통 항목은 시작할 때 영구 삭제한다.
        _browser.Trash.Purge(_settings.TrashPolicy);
        // 남긴 실행취소 기록도: 원래 파일이 없어졌거나 밖에서 바뀌었거나 오래 안 썼거나 용량을 넘친 것(백그라운드).
        _history.Cleanup();
        _browser.FileActivated += (_, path) =>
        {
            // 목록 선택 이벤트가 끝난 뒤 연다(대화상자·선택 되돌리기를 안전하게).
            Dispatcher.UIThread.Post(() => { if (!OpenFile(path)) _browser.SelectFile(CurrentTilePath); });
        };
        _browser.NewImageRequested += (_, folder) => NewProject(folder);
        _browser.PixelateRequested += (_, path) => PixelateFile(path);
        _browser.ExportSettingsRequested += (_, r) =>
        {
            if (OpenFile(r.Path)) OpenExportDialog(r.Entry < 0 ? ExportFormat.Image : ExportFormat.Gif, r.Entry);
        };
        _browser.FileRenamed += (_, r) => OnFileRenamed(r.OldPath, r.NewPath);
        _browser.FileDeleted += (_, path) => OnFileDeleted(path);
        // 저장·열기 중(자동 저장 포함)에 온 파일 감시 알림은 끝난 뒤(문서의 디스크 시각을 갱신한 뒤)에 본다 — 자기 저장을 "밖에서 바뀜"으로 묻지 않게.
        _browser.FilesChanged += (_, paths) => OnFilesChangedWhenIdle(paths);

        // 시작 화면 줄(최근·즐겨찾기·엔진 프로젝트)을 열 때 없는 경로면 알리고 최근·즐겨찾기에서 뺀다.
        _start.FolderChosen += (_, folder) => OpenStartEntry(new StartPanel.StartEntry(folder, false));
        _start.FileChosen += (_, file) => OpenStartEntry(new StartPanel.StartEntry(file, true));
        _start.OpenFolderRequested += (_, _) => OpenFolder();
        _start.NewImageRequested += (_, _) => NewProject(null);
        _start.FavoriteToggled += (_, entry) => ToggleFavorite(entry);

        _colors.PalettesChanged += (_, _) => _settings.Palettes = _colors.Palettes.Select(PaletteSetting.From).ToList();
        _colors.PaletteEdited += (before, after) => _undoOrder.PushPalette(before, after);
        _undoOrder.Changed += (_, _) => UpdateUndoItems();
        _colors.Message += (_, m) => ShowMessage(m);
        _tilesetPanel.Message += (_, m) => ShowMessage(m);
        _tilesetPanel.EditTileImageRequested += EditTileImageOnCanvas;
        _ctx.ToolChanged += (_, _) => { if (_ctx.IsTilemapSelected) UpdateToolUi(); };

        // 모든 색 고르기 창: 팔레트·최근 색·스포이드(현재 프레임 합성).
        Func<ColorPickSources?> pickSources = () => new ColorPickSources(
            _colors.Palettes, _ctx.RecentColors.ToList(),
            () => _ctx.Project is { } p ? p.Flatten(_ctx.CurrentFrame) : null,
            _colors.PickerMode, mode => _colors.PickerMode = mode);
        ColorPickerEditor.Sources = pickSources;

        // 앱이 끝나는 예외에서 비상 저장할 수정된 문서(열린 모든 탭의 문서 — 저장하지 않는 미리보기 장면은 빼고).
        CrashGuard.UnsavedProjects = () => OpenDocs.Where(d => d.Project.IsDirty && !d.IsDetached).Select(d => d.Project);

        // 숫자 상자를 끄는 동안의 값 변화(프로젝트 설정 등)는 실행취소 한 단계로 묶는다. Claude 차례처럼 이미 열린 묶음이 있으면 그 안에 둔다.
        SpriteProject? scrubProject = null;
        EventHandler<NumericUpDown> scrubStarted = (_, _) =>
        {
            if (_ctx.Project is not { } p || p.History.InGroup) return;
            p.History.BeginGroup(null);
            scrubProject = p;
        };
        EventHandler<NumericUpDown> scrubEnded = (_, _) =>
        {
            if (scrubProject is not { } p) return;
            scrubProject = null;
            p.History.EndGroup();
        };
        NumberScrub.Started += scrubStarted;
        NumberScrub.Ended += scrubEnded;
        // 창이 닫히면 정적 알림·색 고르기 출처를 뗀다(다른 창이 이미 바꿔 넣었으면 그대로)
        Closed += (_, _) =>
        {
            NumberScrub.Started -= scrubStarted;
            NumberScrub.Ended -= scrubEnded;
            if (ColorPickerEditor.Sources == pickSources) ColorPickerEditor.Sources = null;
        };
    }

    // ───────────── 설정 ─────────────

    private void ApplySettingsBeforeShow()
    {
        var s = _settings;
        _ctx.UndoCapacity = s.UndoSteps;
        ApplyShortcuts();
        double winW = Math.Max(MinWidth, s.WindowWidth), winH = Math.Max(MinHeight, s.WindowHeight);
        Width = winW;
        Height = winH;
        _normalSize = new Avalonia.Size(winW, winH);
        var bounds = new PixelRect(s.WindowX, s.WindowY, (int)winW, (int)winH);
        if (s.WindowX >= 0 && Screens.All.Any(sc => sc.WorkingArea.Intersects(bounds)))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(s.WindowX, s.WindowY);
            _normalPosition = Position;
        }
        if (s.Maximized) WindowState = WindowState.Maximized;

        _timeline.NameWidth = s.TimelineNameWidth;
        _canvas.InitZoom(s.Zoom);
        ApplyEditorSettings();
        foreach (var hex in s.RecentColors.AsEnumerable().Reverse())
            if (Color32.TryParseHex(hex, out var c)) _ctx.PushRecentColor(c);
        _colors.SetRecent(_ctx.RecentColors);
        var palettes = s.Palettes ?? [new PaletteSetting { Name = AppSettings.DefaultPaletteName, Colors = [.. AppSettings.DefaultPalette] }];
        _colors.SetPalettes(palettes.Select(p => p.ToPalette()));
        _start.SetRecent(s.RecentFolders, s.RecentFiles, s.FavoriteFolders, s.FavoriteFiles);
    }

    /// <summary>
    /// 설정의 보기·도구·색·미리보기 값을 화면과 편집 상태에 맞춘다(켤 때, 설정 초기화 뒤). 창 배치·확대율·팔레트·최근 목록은
    /// 다루지 않는다(<see cref="AppSettings.ResetToDefaults"/>가 그대로 두는 값).
    /// </summary>
    private void ApplyEditorSettings()
    {
        var s = _settings;
        _timeline.Thumbnails = s.TimelineThumbnails;
        _canvas.ShowPixelGrid = s.ShowPixelGrid;
        _canvas.ShowPivot = s.ShowPivot;
        _canvas.ShowRegions = s.ShowRegions;
        _canvas.ShowTileGrid = s.ShowTileGrid;
        _canvas.OutsideView = s.OutsideView;
        _ctx.TileListByFloor = s.TileListByFloor;
        _ctx.TileListHideAutoTiles = s.TileListHideAutoTiles;
        _ctx.TileShowAutoParts = s.TileShowAutoParts;
        _ctx.TileSlotSize = s.TileSlotSize;
        _canvas.TiledMode = s.TiledMode;
        _canvas.TileSize = new Size(s.TileWidth, s.TileHeight);
        _canvas.PixelGridColor = ColorParse.ParseOr(s.PixelGridColor, new Color32(255, 255, 255, 48)).ToColor();
        _canvas.TileGridColor = ColorParse.ParseOr(s.TileGridColor, new Color32(90, 200, 255, 150)).ToColor();
        _ctx.OnionSkin = s.OnionSkin;
        _canvas.PixelGridMinZoom = s.PixelGridMinZoom;
        _canvas.TileRepeat = s.TileRepeat;
        _canvas.TileDim = s.TileDim;
        _canvas.OnionBefore = s.OnionBefore;
        _canvas.OnionAfter = s.OnionAfter;
        _canvas.OnionOpacity = s.OnionOpacity;
        _canvas.OnionTint = s.OnionTint;
        _canvas.FocusLayer = s.FocusLayer;
        _canvas.FocusOpacity = s.FocusLayerOpacity;
        _ctx.PencilBrush = (s.BrushSize, s.BrushShape);
        _ctx.EraserBrush = (s.EraserBrushSize, s.EraserBrushShape);
        _ctx.PencilTip = s.PencilTip is { Length: > 0 } tipPng ? Chickxel.Core.IO.BrushFormat.ParseTip(tipPng) : null;
        _ctx.PencilTipAlpha = s.PencilTipAlpha;
        _ctx.FillTolerance = s.FillTolerance;
        _ctx.FillColorMode = s.FillColorMode;
        _ctx.FillDiagonal = s.FillDiagonal;
        _ctx.WandMode = s.WandMode;
        _ctx.WandPreview = s.WandPreview;
        _ctx.WandPreviewLimit = s.WandPreviewLimit;
        _ctx.FillSampleVisible = s.FillSampleVisible;
        _ctx.PickerSampleVisible = s.PickerSampleVisible;
        _ctx.DodgeStrength = s.DodgeStrength;
        _ctx.DodgeMode = s.DodgeMode;
        _ctx.EraserStrength = s.EraserStrength;
        (_ctx.EraserRed, _ctx.EraserGreen, _ctx.EraserBlue) = (s.EraserRed, s.EraserGreen, s.EraserBlue);
        _ctx.DitherPattern = s.DitherPattern;
        (_ctx.StrokeFramesBefore, _ctx.StrokeFramesAfter) = (s.StrokeFramesBefore, s.StrokeFramesAfter);
        _ctx.TextStyle = s.TextStyle ?? new();
        _ctx.PixelPerfect = s.PixelPerfect;
        _ctx.FillContiguous = s.FillContiguous;
        _ctx.ShapeFilled = s.ShapeFilled;
        _ctx.ShapeKind = s.ShapeKind;
        _ctx.ShapeSides = s.ShapeSides;
        _ctx.StarPoints = s.StarPoints;
        _ctx.SpiralTurns = s.SpiralTurns;
        _ctx.ShapeOrthogonal = s.ShapeOrthogonal;
        _ctx.PencilOrthogonal = s.PencilOrthogonal;
        _ctx.RightButtonErases = s.RightButtonErases;
        _ctx.TileEraseAllFloors = s.TileEraseAllFloors;
        _ctx.MoveWrap = s.MoveWrap;
        _ctx.TransformResample = s.TransformResample;
        _ctx.GradientStops = ParseGradientStops(s.GradientStops) ?? EditorContext.DefaultGradientStops;
        _ctx.GradientAlphaStops = ParseGradientAlphaStops(s.GradientAlphaStops) ?? EditorContext.DefaultGradientAlphaStops;
        _ctx.GradientInterpolation = s.GradientInterpolation;
        _ctx.GradientDither = s.GradientDither;
        _ctx.GradientColorSpace = s.GradientColorSpace ?? GradientColorSpace.Rgb;
        _ctx.PencilGradient = new GradientPreset
        {
            Stops = ParseGradientStops(s.PencilGradientStops) ?? [.. EditorContext.DefaultPencilGradient.Stops],
            AlphaStops = ParseGradientAlphaStops(s.PencilGradientAlphaStops) ?? [.. EditorContext.DefaultPencilGradient.AlphaStops],
            Interpolation = Enum.IsDefined(s.PencilGradientInterpolation) ? s.PencilGradientInterpolation : GradientInterpolation.Smooth,
            Dither = Enum.IsDefined(s.PencilGradientDither) ? s.PencilGradientDither : GradientDither.None,
            ColorSpace = Enum.IsDefined(s.PencilGradientColorSpace) ? s.PencilGradientColorSpace : GradientColorSpace.OkLch,
        };
        _ctx.PencilGradientMode = s.PencilGradientMode;
        _ctx.PencilGradientInterval = s.PencilGradientInterval;
        _ctx.ShapePenSetId = s.ShapePenSet;
        _ctx.ShapePenTint = s.ShapePenTint;
        _ctx.ShapePenSpacing = s.ShapePenSpacing;
        _ctx.ShapePenOptimizedSpacing = s.ShapePenOptimizedSpacing;
        _ctx.ShapePenOrder = s.ShapePenOrder;
        _ctx.CurvePenMode = s.CurvePenMode;
        _ctx.CurvePenTolerance = s.CurvePenTolerance;
        _ctx.CurvePenCornerAngle = s.CurvePenCornerAngle;
        _ctx.CurvePenPixelPerfect = s.CurvePenPixelPerfect;
        _ctx.BrushPresetId = s.BrushPreset;
        _ctx.Stabilizer = s.Stabilizer;
        _ctx.SmudgeMode = s.SmudgeMode;
        _ctx.SmudgeStrength = s.SmudgeStrength;
        _ctx.GradientFill = s.GradientFill ?? GradientFillOptions.Default;
        _ctx.SmudgeSize = s.SmudgeSize;
        _ctx.MirrorAtPivot = s.MirrorAtPivot;
        _ctx.Primary = ColorParse.ParseOr(s.PrimaryColor, Color32.Black);
        _ctx.Secondary = ColorParse.ParseOr(s.SecondaryColor, Color32.Transparent);
        _colors.PickerMode = s.ColorPickerMode;
        _colors.LayerColorsCollapsed = s.LayerColorsCollapsed;
        _colors.ColorCollapsed = s.ColorCollapsed;
        _colors.RecentColorsCollapsed = s.RecentColorsCollapsed;
        _colors.LospecSort = s.LospecSort ?? LospecPaletteDialog.DefaultSortKey;
        _browser.IncludeSubfolders = s.IncludeSubfolders;
        _canvas.AutoFit = s.AutoFit;
        _preview.ZoomSetting = s.PreviewZoom;
        _preview.FpsSetting = s.PreviewFps;
        _preview.LoopSetting = s.PreviewLoop;
        _preview.LoopCountSetting = s.PreviewLoopCount;
        _preview.LoopPauseSetting = s.PreviewLoopPauseMs;
        _preview.BackgroundSetting = s.PreviewBackground;
    }

    /// <summary>일반(최대화·최소화 아닌) 상태의 창 위치·크기를 기억한다(WinForms RestoreBounds 대신).</summary>
    private void RememberNormalBounds()
    {
        if (WindowState != WindowState.Normal || !IsVisible) return;
        _normalPosition = Position;
        _normalSize = ClientSize;
    }

    private void OnShown()
    {
        var s = _settings;
        SetSplit(_colFiles, _splitFiles, s.LeftWidth);
        SetSplit(_colPalette, _splitPalette, s.PaletteWidth);
        if (s.PaletteHidden) _layout.SetPaletteShown(false);
        SetSplit(_colRight, _splitRight, s.RightWidth);
        SetSplit(_rowBottom, _splitTimeline, s.BottomHeight);
        SetSplit(_rowPreview, _splitRightDock, s.PreviewHeight);
        _preview.Collapsed = s.PreviewCollapsed;
        _browser.TreeHeight = s.BrowserTreeHeight;
        SetLeftPanes(s.FilesVisible, s.EffectListVisible);
        _settingsApplied = true;
        RememberNormalBounds();
        if (s.ChatOpen) Dispatcher.UIThread.Post(ToggleChat);
        _canvas.Focus();
        _updater.OnStartup();
        StartAccount();
        UpdateDiscord();
        ApplyExternalMcpInBackground();
        // AI 도구용 편집기 MCP 서버는 첫 화면 뒤 백그라운드에서 미리 켠다(시작이 몇 초 걸릴 수 있어 — AI 채팅·효과 만들기 AI 칸을 기다림 없이 열게)
        Dispatcher.UIThread.Post(() => StartMcp(), DispatcherPriority.ApplicationIdle);
        // 불러오는 것(Unity Hub 목록·파일 브라우저 폴더·지난번 탭·명령줄 파일)은 첫 화면을 그린 다음에 — 탭이 많아도 창이 바로 뜬다.
        RequestAnimationFrame(_ => Dispatcher.UIThread.Post(LoadStartupContent, DispatcherPriority.Background));
    }

    /// <summary>켤 때 불러오는 것: 첫 화면을 그린 뒤 한 번(<see cref="OnShown"/>).</summary>
    private void LoadStartupContent()
    {
        _start.LoadHub();
        var folder = _args.OpenFolder ?? _settings.LastFolder;
        if (folder is not null && Directory.Exists(folder)) SetRootFolder(folder);
        else if (_args.OpenFolder is not null) Ui.Error(this, MainStrings.FormatMessage_337(openFolder: _args.OpenFolder));
        RestoreSession();
        _startupLoaded = true;
        if (_args.OpenFile is not null) OpenFile(_args.OpenFile);
        StartRecovery();
        // 에셋 저장소를 열어 첫 실행의 예전 프리셋 migration을 끝내고, 손상된 상태 파일이 있으면 한 번 알린다.
        Dispatcher.UIThread.Post(() => AppAssets.ShowProblems(this), DispatcherPriority.Background);
        // 상점 업데이트 확인: 마지막 확인에서 하루가 지났을 때만 백그라운드로(자동 업데이트가 켜져 있으면 그 뒤 설치하고 알림 — StoreUpdates).
        Dispatcher.UIThread.Post(StoreUpdates.StartDaily, DispatcherPriority.Background);
        // OS가 넘긴 주소·패키지·프로젝트 파일은 지난번 탭을 연 뒤에 처리한다(그 뒤에 온 것도 바로 — 그 파일이 앞 탭이 되게).
        Dispatcher.UIThread.Post(() => AppActivation.SetHandler(HandleActivation), DispatcherPriority.Background);
        // 튜토리얼 창은 지난번 탭을 다 연 뒤에(그 위에 뜨게).
        Dispatcher.UIThread.Post(ShowTutorialAtStartup, DispatcherPriority.Background);
    }

    /// <summary>
    /// 마지막으로 쓴 계정을 백그라운드에서 한 번 확인해 내 정보(이름·프로필 그림·레벨)를 채우고 — 계정 단추·갤러리 올리기 창이 처음부터 확인된 계정을 보인다 —
    /// 하루 출석(+10 XP)을 한다(받았으면 상태 표시줄에 알림, 레벨이 오르면 레벨 업도). 로그인하지 않았으면 아무것도 하지 않고,
    /// 연결이 안 되면 저장해 둔 정보 그대로(끝난 세션이면 목록에서 빠짐).
    /// </summary>
    private async void StartAccount()
    {
        if (await AppCommunity.VerifyQuietlyAsync() != true) return;
        int before = AppCommunity.Client.User?.Level ?? 0;
        if (await AppCommunity.CheckInQuietlyAsync() is not { Granted: true } checkIn) return;
        ShowMessage(before > 0 && checkIn.Level > before
            ? UiStrings.Level_CheckInStatus + " · " + string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.Level_UpStatus, checkIn.Level)
            : UiStrings.Level_CheckInStatus);
    }

    /// <summary>
    /// Discord 활동 상태를 설정에 맞춘다: 켜져 있으면 "Chickxel 하는 중"과 앱을 켠 때부터 지난 시간(병아리 그림, 풍선 = 앱 버전) — 문서에 대한 것은 보내지 않는다.
    /// 꺼져 있으면 지운다(<see cref="AppSettings.DiscordPresence"/>).
    /// </summary>
    private void UpdateDiscord()
        => _discord.Show(_settings.DiscordPresence
            ? new DiscordActivity(_discordStart, AppInfo.WebsiteUrl + "static/chickxel.png", "Chickxel " + AppInfo.VersionText)
            : null);

    /// <summary>
    /// OS가 넘긴 일: 창을 앞으로 가져오고, 홈페이지 링크(Chickxel에서 열기)는 상점 패키지 창에서, 패키지 파일은 에셋 관리자에서, 프로젝트는 문서 탭에서 연다.
    /// 다른 대화상자가 떠 있으면 패키지 창은 그 위에 연다.
    /// </summary>
    private void HandleActivation(Activation activation)
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        var owner = (Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Windows.LastOrDefault(w => w.IsVisible) ?? this;
        owner.Activate();
        switch (activation)
        {
            case Activation.OpenPackage open:
                StorePackageWindow.Show(owner, open.Id);
                break;
            case Activation.InstallFile install:
                AssetManagerWindow.InstallPackageFile(owner, install.Path);
                break;
            case Activation.OpenProject project:
                OpenFile(project.Path);
                break;
        }
    }

    /// <summary>설정의 그라데이션 정지점("위치:#색")을 읽는다. 없거나 2개보다 적게 읽히면 null(기본값 유지).</summary>
    private static List<GradientStop>? ParseGradientStops(List<string>? texts)
    {
        if (texts is null) return null;
        var stops = new List<GradientStop>();
        foreach (var text in texts)
        {
            int colon = text.IndexOf(':');
            if (colon <= 0) continue;
            if (double.TryParse(text[..colon], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var pos)
                && Color32.TryParseHex(text[(colon + 1)..].Trim(), out var color))
                stops.Add(new GradientStop(Math.Clamp(pos, 0, 1), color));
        }
        return stops.Count >= 2 ? stops : null;
    }

    /// <summary>설정의 불투명도 정지점("위치:0~255")을 읽는다. 없거나 2개보다 적게 읽히면 null(기본값 유지).</summary>
    private static List<GradientAlphaStop>? ParseGradientAlphaStops(List<string>? texts)
    {
        if (texts is null) return null;
        var stops = new List<GradientAlphaStop>();
        foreach (var text in texts)
        {
            int colon = text.IndexOf(':');
            if (colon <= 0) continue;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (double.TryParse(text[..colon], System.Globalization.NumberStyles.Float, inv, out var pos)
                && int.TryParse(text[(colon + 1)..].Trim(), System.Globalization.NumberStyles.Integer, inv, out var alpha))
                stops.Add(new GradientAlphaStop(Math.Clamp(pos, 0, 1), (byte)Math.Clamp(alpha, 0, 255)));
        }
        return stops.Count >= 2 ? stops : null;
    }

    private void SaveSettings()
    {
        var s = _settings;
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        s.UsageSeconds += (long)System.Diagnostics.Stopwatch.GetElapsedTime(_usageCountedAt, now).TotalSeconds;
        _usageCountedAt = now;
        s.Maximized = WindowState == WindowState.Maximized;
        RememberNormalBounds();
        (s.WindowX, s.WindowY, s.WindowWidth, s.WindowHeight) =
            (_normalPosition.X, _normalPosition.Y, (int)Math.Round(_normalSize.Width), (int)Math.Round(_normalSize.Height));
        if (_settingsApplied)
        {
            s.FilesVisible = _filesShown;
            s.EffectListVisible = _effectListShown;
            if (LeftShown && _filesAnim is null) s.LeftWidth = (int)Math.Round(_colFiles.ActualWidth);
            s.PaletteWidth = _layout.Sizes.Palette;
            s.PaletteHidden = !_layout.PaletteShown;
            s.RightWidth = (int)Math.Round(_colRight.ActualWidth);
            s.BottomHeight = (int)Math.Round(_rowBottom.ActualHeight);
            s.PreviewHeight = _preview.Collapsed ? _expandedPreviewHeight : (int)Math.Round(_rowPreview.ActualHeight);
            s.PreviewCollapsed = _preview.Collapsed;
            s.BrowserTreeHeight = _browser.TreeHeight;
        }
        s.TimelineThumbnails = _timeline.Thumbnails;
        s.TimelineNameWidth = _timeline.NameWidth;
        s.Zoom = _canvas.Zoom;
        s.ShowPixelGrid = _canvas.ShowPixelGrid;
        s.ShowPivot = _canvas.ShowPivot;
        s.ShowRegions = _canvas.ShowRegions;
        s.ShowTileGrid = _canvas.ShowTileGrid;
        s.OutsideView = _canvas.OutsideView;
        s.TileListByFloor = _ctx.TileListByFloor;
        s.TileListHideAutoTiles = _ctx.TileListHideAutoTiles;
        s.TileShowAutoParts = _ctx.TileShowAutoParts;
        s.TileSlotSize = _ctx.TileSlotSize;
        s.TiledMode = _canvas.TiledMode;
        s.TileWidth = _canvas.TileSize.Width;
        s.TileHeight = _canvas.TileSize.Height;
        s.PixelGridColor = _canvas.PixelGridColor.ToColor32().ToHex();
        s.TileGridColor = _canvas.TileGridColor.ToColor32().ToHex();
        s.OnionSkin = _ctx.OnionSkin;
        s.PixelGridMinZoom = _canvas.PixelGridMinZoom;
        s.TileRepeat = _canvas.TileRepeat;
        s.TileDim = _canvas.TileDim;
        s.OnionBefore = _canvas.OnionBefore;
        s.OnionAfter = _canvas.OnionAfter;
        s.OnionOpacity = _canvas.OnionOpacity;
        s.OnionTint = _canvas.OnionTint;
        s.FocusLayer = _canvas.FocusLayer;
        s.FocusLayerOpacity = _canvas.FocusOpacity;
        (s.BrushSize, s.BrushShape) = _ctx.PencilBrush;
        (s.EraserBrushSize, s.EraserBrushShape) = _ctx.EraserBrush;
        s.PencilTip = _ctx.PencilTip is { } pencilTip ? Convert.ToBase64String(pencilTip.Png) : null;
        s.PencilTipAlpha = _ctx.PencilTipAlpha;
        s.FillTolerance = _ctx.FillTolerance;
        s.FillColorMode = _ctx.FillColorMode;
        s.FillDiagonal = _ctx.FillDiagonal;
        s.WandMode = _ctx.WandMode;
        s.WandPreview = _ctx.WandPreview;
        s.WandPreviewLimit = _ctx.WandPreviewLimit;
        s.FillSampleVisible = _ctx.FillSampleVisible;
        s.PickerSampleVisible = _ctx.PickerSampleVisible;
        s.DodgeStrength = _ctx.DodgeStrength;
        s.DodgeMode = _ctx.DodgeMode;
        s.EraserStrength = _ctx.EraserStrength;
        (s.EraserRed, s.EraserGreen, s.EraserBlue) = (_ctx.EraserRed, _ctx.EraserGreen, _ctx.EraserBlue);
        s.DitherPattern = _ctx.DitherPattern;
        (s.StrokeFramesBefore, s.StrokeFramesAfter) = (_ctx.StrokeFramesBefore, _ctx.StrokeFramesAfter);
        s.TextStyle = _ctx.TextStyle;
        s.PixelPerfect = _ctx.PixelPerfect;
        s.FillContiguous = _ctx.FillContiguous;
        s.ShapeFilled = _ctx.ShapeFilled;
        s.ShapeKind = _ctx.ShapeKind;
        s.ShapeSides = _ctx.ShapeSides;
        s.StarPoints = _ctx.StarPoints;
        s.SpiralTurns = _ctx.SpiralTurns;
        s.ShapeOrthogonal = _ctx.ShapeOrthogonal;
        s.PencilOrthogonal = _ctx.PencilOrthogonal;
        s.RightButtonErases = _ctx.RightButtonErases;
        s.TileEraseAllFloors = _ctx.TileEraseAllFloors;
        s.MoveWrap = _ctx.MoveWrap;
        s.TransformResample = _ctx.TransformResample;
        s.GradientStops = _ctx.GradientStops.Select(g => FormattableString.Invariant($"{g.Position:0.####}:{g.Color.ToHex()}")).ToList();
        s.GradientAlphaStops = _ctx.GradientAlphaStops.Select(g => FormattableString.Invariant($"{g.Position:0.####}:{g.Alpha}")).ToList();
        s.GradientInterpolation = _ctx.GradientInterpolation;
        s.GradientDither = _ctx.GradientDither;
        s.GradientColorSpace = _ctx.GradientColorSpace;
        var pencilGradient = _ctx.PencilGradient;
        s.PencilGradientStops = pencilGradient.Stops.Select(g => FormattableString.Invariant($"{g.Position:0.####}:{g.Color.ToHex()}")).ToList();
        s.PencilGradientAlphaStops = pencilGradient.AlphaStops.Select(g => FormattableString.Invariant($"{g.Position:0.####}:{g.Alpha}")).ToList();
        s.PencilGradientInterpolation = pencilGradient.Interpolation;
        s.PencilGradientDither = pencilGradient.Dither;
        s.PencilGradientColorSpace = pencilGradient.ColorSpace;
        s.PencilGradientMode = _ctx.PencilGradientMode;
        s.PencilGradientInterval = _ctx.PencilGradientInterval;
        s.ShapePenSet = _ctx.ShapePenSetId;
        s.ShapePenTint = _ctx.ShapePenTint;
        s.ShapePenSpacing = _ctx.ShapePenSpacing;
        s.ShapePenOptimizedSpacing = _ctx.ShapePenOptimizedSpacing;
        s.ShapePenOrder = _ctx.ShapePenOrder;
        s.CurvePenMode = _ctx.CurvePenMode;
        s.CurvePenTolerance = _ctx.CurvePenTolerance;
        s.CurvePenCornerAngle = _ctx.CurvePenCornerAngle;
        s.CurvePenPixelPerfect = _ctx.CurvePenPixelPerfect;
        s.BrushPreset = _ctx.BrushPresetId;
        s.Stabilizer = _ctx.Stabilizer;
        s.SmudgeMode = _ctx.SmudgeMode;
        s.SmudgeStrength = _ctx.SmudgeStrength;
        s.GradientFill = _ctx.GradientFill;
        s.SmudgeSize = _ctx.SmudgeSize;
        s.MirrorAtPivot = _ctx.MirrorAtPivot;
        s.PrimaryColor = _ctx.Primary.ToHex();
        s.SecondaryColor = _ctx.Secondary.ToHex();
        s.RecentColors = _ctx.RecentColors.Select(c => c.ToHex()).ToList();
        s.Palettes = _colors.Palettes.Select(PaletteSetting.From).ToList();
        s.ColorPickerMode = _colors.PickerMode;
        s.LayerColorsCollapsed = _colors.LayerColorsCollapsed;
        s.ColorCollapsed = _colors.ColorCollapsed;
        s.RecentColorsCollapsed = _colors.RecentColorsCollapsed;
        s.LospecSort = _colors.LospecSort;
        s.IncludeSubfolders = _browser.IncludeSubfolders;
        s.LastFolder = _browser.RootFolder ?? s.LastFolder;
        s.AutoFit = _canvas.AutoFit;
        s.PreviewZoom = _preview.ZoomSetting;
        s.PreviewFps = _preview.FpsSetting;
        s.PreviewLoop = _preview.LoopSetting;
        s.PreviewLoopCount = _preview.LoopCountSetting;
        s.PreviewLoopPauseMs = _preview.LoopPauseSetting;
        s.PreviewBackground = _preview.BackgroundSetting;
        // 다음에 켤 때 다시 열 탭(프로젝트 경로가 없는 문서 — 저장한 적 없는 새 문서·영상 등에서 만든 문서 — 와 미리보기 탭은 빼고).
        // 켜자마자 지난번 탭을 열기 전에 닫혔으면 저장한 목록 그대로.
        if (_startupLoaded) s.OpenTabs = _tabs.ToSession(t => t.Doc is not { } d || d.Project.Path is null ? null : d.DiskPath);
        s.Save();
    }

    /// <summary>
    /// 창 닫기: 대화상자는 Closing 처리 중에 띄울 수 없으므로, 저장 안 한 문서(지금 문서 + 메모리)가 있으면 닫기를 일단 취소하고
    /// 처리가 끝난 뒤 한 창에 모아 물어서(<see cref="ConfirmCloseAll"/>) 계속해도 되면 다시 닫는다.
    /// </summary>
    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_closeConfirmed) return;
        // 저장·열기 중에는 닫지 않고 끝난 뒤 다시 닫는다(저장 안 한 문서 확인도 그때).
        if (WorkOverlay.IsActive)
        {
            e.Cancel = true;
            WorkOverlay.CloseWhenIdle(this);
            return;
        }
        // 자동 저장이 쓰는 중이면 끝나고 결과를 반영한 뒤 다시 닫는다(쓰다 만 내보내기 파일을 남기지 않게).
        if (_autoSaving is { } saving)
        {
            e.Cancel = true;
            saving.Task.ContinueWith(_ => Dispatcher.UIThread.Post(() =>
            {
                FinishAutoSave();
                Close();
            }), TaskScheduler.Default);
            return;
        }
        // 본 창 안에 넣은 효과 만들기: 고친 것을 버릴지 먼저 묻고 닫는다(아니라고 하면 앱도 닫지 않음).
        if (!CloseDockedWorkspaces())
        {
            e.Cancel = true;
            return;
        }
        _ctx.CommitFloating();
        if (UnsavedCount == 0)
        {
            _play?.Close();
            ShutdownChat();
            ShutdownHistory();
            SaveSettings();
            return;
        }
        e.Cancel = true;
        if (_closePending) return;
        _closePending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _closePending = false;
            if (!ConfirmCloseAll())
            {
                App.RestartOnExit = false;
                return;
            }
            _closeConfirmed = true;
            _play?.Close();
            ShutdownChat();
            ShutdownHistory();
            SaveSettings();
            Close();
        });
    }

    /// <summary>위 막대 "업데이트" 단추: 알릴 새 버전이 있을 때만 보인다.</summary>
    private void ShowUpdateButton(ReleaseInfo? release)
    {
        _cbUpdate.IsVisible = release is not null;
        if (release is not null) _cbUpdate.Content = MainStrings.FormatMessage_338(version: release.Version);
    }

    /// <summary>업데이트 설치 스크립트를 띄운 뒤 앱을 끝낸다(저장 여부는 <see cref="ConfirmCloseAll"/>로 이미 물었다).</summary>
    private void ExitForUpdate()
    {
        _closeConfirmed = true;
        _play?.Close();
        ShutdownChat();
        ShutdownHistory();
        SaveSettings();
        Close();
    }

    /// <summary>앱을 다시 시작한다: 평소처럼 닫고(저장 안 한 문서는 묻고, 취소하면 그대로 둠) 끝난 뒤 새로 띄운다(<see cref="Program"/>).</summary>
    private void RestartApp()
    {
        App.RestartOnExit = true;
        Close();
    }

    /// <summary>끝내기 전에: 열린 문서 중 저장한 그대로인 것의 실행취소 기록을 남기고, 기다리던 기록 쓰기가 끝나기를 잠깐 기다린다.</summary>
    private void ShutdownHistory()
    {
        foreach (var p in OpenProjects) _history.Leaving(p);
        _history.Flush(TimeSpan.FromSeconds(10));
    }

    private void OpenSettingsFolder()
    {
        var dir = Path.GetDirectoryName(AppSettings.FilePath)!;
        SaveSettings();
        // 저장은 배경에서 하므로 폴더를 열기 전에 파일까지 써 둔다(바로 settings.json을 열어 볼 수 있게)
        AppSettings.Flush();
        try { Platform.OpenFolder(dir); }
        catch (IOException ex)
        {
            Ui.Error(this, ex.Message);
        }
    }

    private void OpenLogFolder()
    {
        try { CrashGuard.OpenLogFolder(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, ex.Message);
        }
    }

    // ───────────── 키 처리 ─────────────

    /// <summary>창 전체 키 미리 받기(터널): 포커스된 컨트롤보다 먼저 단축키 표를 본다.</summary>
    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        // 저장·열기 덮개가 떠 있는 동안은 단축키도 막는다(덮개가 키를 먹기 전에 이 처리기가 먼저 돈다).
        if (WorkOverlay.IsActive)
        {
            e.Handled = true;
            return;
        }
        // 단축키가 시작한 변형·붙여넣기가 ⌘를 뗄 때의 도구 되돌리기에 적용(취소)되지 않게.
        _canvas.EndTempMoveForShortcut(e.Key);
        if (e.Handled) return;
        var mods = Shortcuts.ChordMods(e.KeyModifiers);
        if (_keys.TryGetValue(new KeyChord(e.Key, mods), out var entry) && CanRun(entry.Scope, mods) && entry.Action())
            e.Handled = true;
    }

    /// <summary>
    /// 창 전체 마우스 미리 받기(터널): 마우스 4·5번 단추(+ 수정자)에 단축키를 정했으면 키 단축키처럼 실행하고 누름을 먹는다.
    /// 정하지 않았으면 그대로 흘려 보낸다(앱은 이 단추에 따로 하는 일이 없음). 다른 단추·휠은 보지 않는다.
    /// </summary>
    private void OnShortcutPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var button = Shortcuts.BindableMouse(e.GetCurrentPoint(this).Properties.PointerUpdateKind);
        if (button == MouseButton.None || WorkOverlay.IsActive || HelpPicker.IsActive(this)) return;
        var mods = Shortcuts.ChordMods(e.KeyModifiers);
        if (_keys.TryGetValue(new KeyChord(Key.None, mods, button), out var entry) && CanRun(entry.Scope, mods) && entry.Action())
            e.Handled = true;
    }

    private bool CanRun(KeyScope scope, KeyModifiers mods)
    {
        // 그리기가 아닌 작업 화면(효과 만들기 등)에서는 편집기 단축키를 돌리지 않는다(그 화면이 키를 받음).
        if (_workspace != Workspace.Draw) return false;
        var focus = FocusManager?.GetFocusedElement();
        // 캔버스에서 글씨를 치는 중이면 키는 캔버스가 받는다 — Ctrl(⌘)과 함께 누르는 전역 단축키(저장 등 — 고치던 글씨를 먼저 확정)만 돈다.
        if (_canvas.IsEditingText && ReferenceEquals(focus, _canvas))
            return scope == KeyScope.Global && (mods & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        if (scope == KeyScope.Global) return true;
        if (scope == KeyScope.Canvas) return ReferenceEquals(focus, _canvas);
        // 글자 입력란(숫자 상자·편집 가능한 콤보 상자 안쪽 입력란 포함)이면 그 입력란이 키를 받는다.
        return focus is not TextBox;
    }

    /// <summary>
    /// ←→ 프레임 이동. 타임라인 표에 포커스가 있으면 표가 제 방향키(셀 선택 이동)로 처리하게 넘기고, 캔버스가 옮기기 모드
    /// (이동 도구·변형·캔버스 크기·그룹 부위 배치)면 1px 옮긴다. 선택 도구로 고른 영역은 옮기지 않는다(Ctrl+Shift+방향키·Shift+방향키는 그대로 옮김).
    /// </summary>
    private bool ArrowStepFrame(int delta)
    {
        if (!_ctx.HasProject || _timeline.IsGridFocused) return false;
        if (ReferenceEquals(FocusManager?.GetFocusedElement(), _canvas) && _canvas.ArrowsMoveContent) return _canvas.Nudge(delta, 0);
        _timeline.StepFrame(delta);
        return true;
    }

    /// <summary>Space를 이만큼 안에 눌렀다 떼면 미리보기 재생/정지(더 오래 누르면 화면 이동만 하려던 것으로 본다).</summary>
    private const long SpaceTapMs = 400;
    /// <summary>재생/정지로 칠 수 있는 Space를 누른 때(<see cref="Environment.TickCount64"/>). 다른 키·마우스 단추를 누르면(Space+끌기 = 화면 이동) null.</summary>
    private long? _spaceTapStart;
    /// <summary>Space가 눌려 있는지(길게 누를 때 반복해서 오는 누름을 새 누름으로 보지 않음).</summary>
    private bool _spaceHeld;

    /// <summary>
    /// Space 누름: 글자 입력란·단추(Space가 그 단추를 누름)·콤보 상자에 포커스가 없을 때만 재생/정지 후보로 둔다. 길게 눌러 끄는 화면 이동(캔버스)은 그대로다.
    /// 다른 키를 누르면 후보에서 뺀다.
    /// </summary>
    private void OnSpaceKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space)
        {
            _spaceTapStart = null;
            return;
        }
        if (_spaceHeld) return;
        _spaceHeld = true;
        var focus = FocusManager?.GetFocusedElement();
        if (e.KeyModifiers != KeyModifiers.None || !_ctx.HasProject || WorkOverlay.IsActive || !CanRun(KeyScope.NotInText, KeyModifiers.None)
            || focus is Button or ComboBox)
            return;
        _spaceTapStart = Environment.TickCount64;
    }

    private void OnSpaceKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space) return;
        _spaceHeld = false;
        if (_spaceTapStart is not { } start) return;
        _spaceTapStart = null;
        if (Environment.TickCount64 - start > SpaceTapMs || !_ctx.HasProject) return;
        _preview.TogglePlay();
        e.Handled = true;
    }

    // ───────────── 화면 갱신 ─────────────

    private void UpdateAll()
    {
        bool has = _ctx.HasProject;
        _start.IsVisible = !has;
        if (!has) RefreshStartLists();
        _canvas.IsVisible = has;
        foreach (var item in _docItems) item.IsEnabled = has;
        UpdateTileMode();
        UpdateModelMode();
        SyncSizeButtons();
        _miPlayTest.IsEnabled = has;
        UpdateGalleryButton();
        UpdateTitle();
        UpdateStatus();
        UpdateUndoItems();
        UpdateSaveButtons();
        UpdateToolUi();
    }

    private void UpdateTitle()
    {
        var p = _ctx.Project;
        // 저장하지 않는 문서(효과 만들기의 미리보기 장면)는 주인이 정한 제목, 수정됨 표시 없음
        if (_activeTab?.Doc is { DetachedTitle: { } detached } doc && ReferenceEquals(doc.Project, p))
        {
            Title = $"{detached} — Chickxel";
            return;
        }
        Title = p is null
            ? "Chickxel"
            : $"{p.DisplayName}{(p.IsDirty ? " ●" : "")} — Chickxel" + (p.Path is { } path ? $"  ({Path.GetDirectoryName(path)})" : "");
    }

    private void UpdateStatus()
    {
        var p = _ctx.Project;
        _stSize.Text = p is null ? "" : $"{_ctx.CanvasWidth} × {_ctx.CanvasHeight}";
        _stFrame.Text = p is null ? "" : StatusFrameText(p);
        _stZoom.Text = $"{_canvas.Zoom * 100}%";
        _syncingZoom = true;
        _cbZoom.Value = _canvas.Zoom * 100;
        _syncingZoom = false;
        _stDirtyDot.IsVisible = p?.IsDirty == true;
        if (p is null) _stDirty.Text = "";
        else
        {
            _stDirty.Text = p.IsDirty ? MainStrings.Ui_243 : MainStrings.Ui_244;
            _stDirty.Foreground = p.IsDirty ? AppTheme.WarningBrush : AppTheme.TextBrush;
        }
    }

    /// <summary>상태 표시줄의 "프레임 i/n · L k 이름" (자리 있는 레이어면 크기도).</summary>
    private string StatusFrameText(SpriteProject p)
    {
        var text = MainStrings.FormatMessage_339(value: _ctx.CurrentFrame + 1, count: p.Frames.Count, value2: _ctx.CurrentLayer + 1);
        if (_ctx.CurrentLayerObject is { } layer)
        {
            text += $" {layer.Name}";
            if (layer.IsPart) text += $" ({layer.PartSize.Width}×{layer.PartSize.Height})";
        }
        return text;
    }

    private void UpdateHover(Point? pt)
    {
        if (!_ctx.HasProject || pt is not { } p)
        {
            _stPos.Text = "";
            _stColor.Text = "";
            return;
        }
        _stPos.Text = $"{p.X}, {p.Y}";
        var c = _ctx.CompositeColorAt(p.X, p.Y, exact: false);
        _stColor.Text = c.A == 0 ? MainStrings.Ui_246 : c.ToHex();
    }

    private void UpdateUndoItems()
    {
        var h = _ctx.Project?.History;
        var undo = _undoOrder.NextUndo;
        var redo = _undoOrder.NextRedo;
        string? undoLabel = undo == UndoTimeline.Side.Palette ? UiStrings.Palette_UndoLabel : undo == UndoTimeline.Side.Document ? h?.UndoLabel : null;
        string? redoLabel = redo == UndoTimeline.Side.Palette ? UiStrings.Palette_UndoLabel : redo == UndoTimeline.Side.Document ? h?.RedoLabel : null;
        _miUndo.IsEnabled = undo != UndoTimeline.Side.None;
        _miRedo.IsEnabled = redo != UndoTimeline.Side.None;
        SetMenuText(_miUndo, undoLabel is { } u ? MainStrings.FormatMessage_340(u: u) : MainStrings.Menu_Edit_Undo_089);
        SetMenuText(_miRedo, redoLabel is { } r ? MainStrings.FormatMessage_341(r: r) : MainStrings.Menu_Edit_Redo_091);
    }

    /// <summary>M을 이만큼 안에 다시 눌러야 선택 칸의 다음 도구로 넘어간다.</summary>
    private static readonly TimeSpan SelectCycleWindow = TimeSpan.FromSeconds(10);
    private DateTime _lastSelectCycleKey = DateTime.MinValue;

    /// <summary>
    /// M: 선택 칸의 도구(마지막에 고른 선택 도구)를 고른다. 이미 선택 도구를 쓰는 중이고 직전 M이 10초 안이면 칸 안의 다음 도구로(사각 → 원 → 자유 → 스마트).
    /// 10초가 지났으면 바로 바꾸지 않고, 10초 안에 한 번 더 누르면 바꾼다. 다른 도구를 쓰는 중이면 선택 칸 도구로만 바꾼다.
    /// </summary>
    private void CycleSelectionTool()
    {
        if (_ctx.IsTilemapSelected) { PickTool(ToolKind.Select); return; }
        var slot = _toolSlots.First(s => s.Contains(ToolKind.Select));
        var now = DateTime.UtcNow;
        bool recent = now - _lastSelectCycleKey <= SelectCycleWindow;
        _lastSelectCycleKey = now;
        if (!slot.Contains(_ctx.Tool)) _ctx.Tool = slot.Current;
        else if (recent) _ctx.Tool = slot.Next(_ctx.Tool);
        else ShowMessage(Ui.Shortcut(MainStrings.FormatShortcut_CycleAgain(tool: ToolDefs.First(d => d.Tool == _ctx.Tool).Name, shortcut: KeyText($"도구/{SelectCycleName}"))));
        UpdateToolUi();
    }

    private void UpdateToolUi()
    {
        UpdateTileMode();
        UpdateModelMode();
        SyncSizeButtons();
        var tool = _ctx.Tool;
        // 단축키·메뉴로 고른 묶음 도구도 그 칸에 보이게 바꾼다.
        foreach (var slot in _toolSlots)
        {
            slot.SetCurrent(tool);
            slot.IsChecked = slot.Current == tool;
        }
        foreach (var (t, mi) in _toolMenuItems) mi.IsChecked = t == tool;
        _miSelectTools.IsChecked = EditorContext.IsSelectionTool(tool);
        var def = ToolDefs.First(d => d.Tool == tool);
        _cbToolName.Text = Ui.Shortcut(ToolKeyText(tool) is { Length: > 0 } key ? $"{def.Name} ({key})" : def.Name);
        _cbHint.Text = Ui.Shortcut(def.Hint);
        _miPixelPerfect.IsChecked = _ctx.PixelPerfect;
        _miFilled.IsChecked = _ctx.ShapeFilled;
        _miGlobalFill.IsChecked = !_ctx.FillContiguous;
        _miRightErase.IsChecked = _ctx.RightButtonErases;
        _miWrap.IsChecked = _ctx.MoveWrap;
        _miMirrorX.IsChecked = _ctx.MirrorX;
        _miMirrorY.IsChecked = _ctx.MirrorY;
        _miMirrorAtPivot.IsChecked = _ctx.MirrorAtPivot;
        _cbGrid.IsChecked = _miGrid.IsChecked = _canvas.ShowPixelGrid;
        _cbTiles.IsChecked = _miTiles.IsChecked = _canvas.ShowTileGrid;
        _cbTiled.IsChecked = _miTiled.IsChecked = _canvas.TiledMode;
        _cbOutside.Refresh();
        _cbPivot.IsChecked = _miPivot.IsChecked = _canvas.ShowPivot;
        SyncRegionView();
        _cbOnion.IsChecked = _miOnion.IsChecked = _ctx.OnionSkin;
        _cbFocus.IsChecked = _miFocus.IsChecked = _canvas.FocusLayer;
        _cbEffects.IsChecked = _miEffects.IsChecked = _ctx.CanvasEffects;
        _cbTileCells.IsChecked = _miTileCells.IsChecked = _ctx.ShowTileCells;
        _cbTileAnim.IsChecked = _miTileAnim.IsChecked = _ctx.TileAnimationPlaying;
        _cbTileView.Refresh();
        _cbFit.IsChecked = _canvas.AutoFit;
        _tbFiles.IsChecked = _miFiles.IsChecked = _filesShown;
        _tbPalette.IsChecked = _layout.PaletteShown;
        _tbEffects.IsChecked = _effectListShown;
        if (!UpdateTileToolUi()) UpdateModelToolUi();
    }

    /// <summary>상태 줄 왼쪽에 알릴 글을 보인다(다음 알림까지 남음).</summary>
    internal void ShowMessage(string text) => _stMessage.Text = text;

    private void SetPixelGrid(bool on) { _canvas.ShowPixelGrid = on; UpdateToolUi(); }
    private void SetTileGrid(bool on) { _canvas.ShowTileGrid = on; UpdateToolUi(); }
    private void SetShowPivot(bool on) { _canvas.ShowPivot = on; UpdateToolUi(); }

    /// <summary>캔버스에 레이어 효과 보기를 켜고 끈다(끄면 고칠 그림 그대로 — 미리보기·타임라인·내보내기는 그대로). 앱을 켜 둔 동안만 기억.</summary>
    private void ToggleCanvasEffects()
    {
        _ctx.CanvasEffects = !_ctx.CanvasEffects;
        UpdateToolUi();
        ShowMessage(_ctx.CanvasEffects ? MainStrings.Message_CanvasEffectsOn : MainStrings.Message_CanvasEffectsOff);
    }

    private void SetTiledMode(bool on)
    {
        _canvas.TiledMode = on;
        UpdateToolUi();
        ShowMessage(on ? MainStrings.Message_248 : MainStrings.Message_249);
    }

    private bool _filesShown = true;
    private DispatcherTimer? _filesAnim;

    /// <summary>맨 왼쪽 칸에 보이는 것이 있는지(파일 브라우저나 효과 목록).</summary>
    private bool LeftShown => _filesShown || _effectListShown;

    /// <summary>파일 브라우저 보이기/숨기기(효과 목록은 그대로) — <see cref="SetLeftPanes"/>.</summary>
    private void SetFilesVisible(bool visible, bool animate = false) => SetLeftPanes(visible, _effectListShown, animate);

    /// <summary>팔레트 칸(색·팔레트)을 접거나 편다 — 접으면 캔버스가 그만큼 넓어짐(폭은 기억했다가 펼 때 씀).</summary>
    private void SetPaletteVisible(bool visible, bool animate = false)
    {
        _layout.SetPaletteShown(visible, animate);
        UpdateToolUi();
    }

    /// <summary>
    /// 맨 왼쪽 칸의 파일 브라우저·효과 목록 보이기/숨기기. 둘 다 켜면 위아래로 나누고(사이 막대로 높이 조절), 하나만 켜면 그것이 칸을 채운다.
    /// 칸이 처음 열리거나 마지막 것이 닫힐 때만 칸과 나눔 막대를 펴고 접는다 — <paramref name="animate"/>면 폭이 부드럽게 늘고 준다(약 0.18초);
    /// 도중에 다시 누르면 지금 폭에서 반대로 간다.
    /// </summary>
    private void SetLeftPanes(bool files, bool effects, bool animate = false)
    {
        bool wasShown = LeftShown, visible = files || effects;
        if (!visible && wasShown && _leftDock.IsVisible && _settingsApplied && _filesAnim is null)
            _settings.LeftWidth = (int)Math.Round(_colFiles.ActualWidth);
        // 칸이 닫히는 동안은 안의 패널을 그대로 두고(접히며 사라지게) 다 닫힌 뒤 맞춘다
        // 칸이 이미 열려 있으면 위아래 나눔이 부드럽게 움직이고, 칸이 새로 열리면 폭이 펴지므로 안은 바로 맞춘다
        if (visible) ArrangeLeftDock(files, effects, animate && wasShown && _leftDock.IsVisible && _filesAnim is null);
        _filesShown = files;
        _effectListShown = effects;
        UpdateToolUi();
        if (visible == wasShown && _leftDock.IsVisible == visible && _filesAnim is null) return;
        _filesAnim?.Stop();
        _filesAnim = null;
        double target = visible ? ClampSplit(_settings.LeftWidth, _splitFiles.Bounds.Width) : 0;
        void Finish()
        {
            if (!visible) ArrangeLeftDock(false, false);
            _leftDock.IsVisible = visible;
            _filesSplitter.IsVisible = visible;
            _colFiles.MinWidth = visible ? MinPanelSize : 0;
            if (!visible) _colFiles.Width = new GridLength(0);
            else if (_settingsApplied || _colFiles.Width.Value == 0) SetSplit(_colFiles, _splitFiles, _settings.LeftWidth);
        }
        if (!animate || _splitFiles.Bounds.Width <= 0)
        {
            Finish();
            return;
        }
        // 움직이는 동안은 칸을 보이게 두고 최소 폭을 풀어 0까지 줄 수 있게 한다.
        _leftDock.IsVisible = true;
        _leftDock.ClipToBounds = true;
        _filesSplitter.IsVisible = true;
        _colFiles.MinWidth = 0;
        double from = _colFiles.ActualWidth;
        var start = DateTime.UtcNow;
        const double DurationMs = 180;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(15) };
        timer.Tick += (_, _) =>
        {
            double t = Math.Min(1, (DateTime.UtcNow - start).TotalMilliseconds / DurationMs);
            double eased = 1 - Math.Pow(1 - t, 3);
            _colFiles.Width = new GridLength(Math.Max(0, from + (target - from) * eased));
            if (t < 1) return;
            timer.Stop();
            if (ReferenceEquals(_filesAnim, timer)) _filesAnim = null;
            Finish();
        };
        _filesAnim = timer;
        timer.Start();
    }

    private void GridSettings()
    {
        var dlg = new GridSettingsDialog(_canvas.PixelGridColor.ToColor32(), _canvas.TileSize, _canvas.TileGridColor.ToColor32());
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _canvas.PixelGridColor = dlg.PixelGridColor.ToColor();
        _canvas.TileGridColor = dlg.TileGridColor.ToColor();
        _canvas.TileSize = dlg.TileSize;
        UpdateToolUi();
    }

    private static Flyout SettingsFlyout(string title, params Control[] rows)
    {
        var panel = new StackPanel { Spacing = 2, Children = { Ui.Label(title, bold: true) } };
        foreach (var r in rows) panel.Children.Add(r);
        return new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight, Content = panel };
    }

    /// <summary>"격자" 단추 우클릭 팝업: 픽셀 격자 색(알파 = 진하기)과 보이기 시작하는 배율.</summary>
    private Flyout PixelGridFlyout()
    {
        var color = new ColorField(_canvas.PixelGridColor.ToColor32());
        var zoom = new ComboBox { ItemsSource = new[] { MainStrings.Ui_250, MainStrings.Ui_251, MainStrings.Ui_252, MainStrings.Ui_253, MainStrings.Ui_254, MainStrings.Ui_255 }, MinWidth = 80 };
        int[] zooms = [2, 4, 6, 8, 12, 16];
        zoom.SelectedIndex = Math.Max(0, Array.IndexOf(zooms, _canvas.PixelGridMinZoom) is var zi && zi >= 0 ? zi : 2);
        void Apply()
        {
            _canvas.PixelGridColor = color.Color.ToColor();
            _canvas.PixelGridMinZoom = zooms[Math.Max(0, zoom.SelectedIndex)];
            if (!_canvas.ShowPixelGrid) SetPixelGrid(true);
            UpdateToolUi();
        }
        color.ColorChanged += (_, _) => Apply();
        zoom.SelectionChanged += (_, _) => Apply();
        return SettingsFlyout(MainStrings.Ui_256,
            Ui.Row(Ui.Label(MainStrings.Message_257), color, Ui.InfoBadge(MainStrings.Message_258)),
            Ui.Row(Ui.Label(MainStrings.Message_259), zoom));
    }

    /// <summary>"타일 모드" 단추 우클릭 팝업: 반복 크기(자동·3×3·5×5·7×7)와 주변 어둡게.</summary>
    private Flyout TiledModeFlyout()
    {
        var repeat = new TabStrip(TabStripKind.Segmented, MainStrings.Ui_260, "3×3", "5×5", "7×7") { SelectedIndex = _canvas.TileRepeat };
        repeat.SetTip(0, MainStrings.Ui_261);
        var dim = Ui.Check(MainStrings.Message_262, _canvas.TileDim);
        void Apply()
        {
            _canvas.TileRepeat = Math.Max(0, repeat.SelectedIndex);
            _canvas.TileDim = dim.On();
            if (!_canvas.TiledMode) SetTiledMode(true);
            UpdateToolUi();
        }
        repeat.SelectionChanged += (_, _) => Apply();
        dim.IsCheckedChanged += (_, _) => Apply();
        return SettingsFlyout(MainStrings.Message_263, Ui.Row(Ui.Label(MainStrings.Message_264), repeat), dim);
    }

    /// <summary>"양파" 단추 우클릭 팝업: 앞·뒤 프레임 수, 진하기, 색 물들이기.</summary>
    /// <summary>다른 레이어 흐리게를 켜고 끈다(화면에만 — 지금 레이어만 또렷이).</summary>
    private void ToggleFocusLayer()
    {
        _canvas.FocusLayer = !_canvas.FocusLayer;
        UpdateToolUi();
    }

    /// <summary>"강조" 단추 우클릭 팝업: 다른 레이어 불투명도(바꾸면 바로 적용, 꺼져 있으면 켬).</summary>
    private Flyout FocusLayerFlyout()
    {
        var opacity = Ui.Num(5, 90, _canvas.FocusOpacity, 56).Presets(10, 15, 20, 25, 30, 40, 50, 66, 75, 90).Unit("%").RecentKey("focus.opacity");
        opacity.ValueChanged += (_, _) =>
        {
            _canvas.FocusOpacity = (int)opacity.NumValue();
            if (!_canvas.FocusLayer) _canvas.FocusLayer = true;
            UpdateToolUi();
        };
        return SettingsFlyout(UiStrings.FocusLayer_Menu, Ui.Row(Ui.Label(UiStrings.FocusLayer_Opacity), opacity));
    }

    private Flyout OnionFlyout()
    {
        var before = Ui.Num(0, 5, _canvas.OnionBefore, 56).Presets(0, 1, 2, 3, 4, 5).Unit(MainStrings.Message_265).RecentKey("onion.frames");
        var after = Ui.Num(0, 5, _canvas.OnionAfter, 56).Presets(0, 1, 2, 3, 4, 5).Unit(MainStrings.Message_266).RecentKey("onion.frames");
        var opacity = Ui.Num(5, 90, _canvas.OnionOpacity, 56).Presets(10, 15, 20, 25, 33, 40, 50, 66, 75, 90).Unit("%").RecentKey("onion.opacity");
        var tint = Ui.Check(MainStrings.Message_267, _canvas.OnionTint);
        void Apply()
        {
            _canvas.OnionBefore = (int)before.NumValue();
            _canvas.OnionAfter = (int)after.NumValue();
            _canvas.OnionOpacity = (int)opacity.NumValue();
            _canvas.OnionTint = tint.On();
            if (!_ctx.OnionSkin) _ctx.OnionSkin = true;
            UpdateToolUi();
        }
        before.ValueChanged += (_, _) => Apply();
        after.ValueChanged += (_, _) => Apply();
        opacity.ValueChanged += (_, _) => Apply();
        tint.IsCheckedChanged += (_, _) => Apply();
        return SettingsFlyout(MainStrings.Ui_268,
            Ui.Row(Ui.Label(MainStrings.Message_269), before, Ui.Label(MainStrings.Message_270), after, Ui.Label(MainStrings.Message_271)),
            Ui.Row(Ui.Label(MainStrings.Message_272), opacity, Ui.Label(MainStrings.Message_273)),
            tint);
    }

    /// <summary>"타일 격자" 단추 우클릭 팝업: 타일 가로·세로·색을 바로 바꾼다(꺼져 있으면 켬). 값은 격자 설정 창과 같이 앱 설정에 저장.</summary>
    private Flyout TileGridFlyout()
    {
        var size = _canvas.TileSize;
        var w = Ui.Num(1, 4096, size.Width, 64).Presets(Ui.TileSizes).Unit("px").RecentKey("tile.size");
        var h = Ui.Num(1, 4096, size.Height, 64).Presets(Ui.TileSizes).Unit("px").RecentKey("tile.size");
        var color = new ColorField(_canvas.TileGridColor.ToColor32());
        void Apply()
        {
            _canvas.TileSize = new Size((int)w.NumValue(), (int)h.NumValue());
            _canvas.TileGridColor = color.Color.ToColor();
            if (!_canvas.ShowTileGrid) SetTileGrid(true);
            UpdateToolUi();
        }
        w.ValueChanged += (_, _) => Apply();
        h.ValueChanged += (_, _) => Apply();
        color.ColorChanged += (_, _) => Apply();
        var presets = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        foreach (int n in new[] { 8, 16, 32, 64 })
            presets.Children.Add(Ui.Button($"{n}×{n}", (_, _) => { w.Value = n; h.Value = n; }).Tip(MainStrings.FormatMessage_342(n: n, n2: n)));
        return SettingsFlyout(MainStrings.Ui_274,
            Ui.Row(Ui.Label(MainStrings.Message_275), w, Ui.Label(MainStrings.Message_276), h, Ui.Label("px")),
            presets,
            Ui.Row(Ui.Label(MainStrings.Message_277), color, Ui.InfoBadge(MainStrings.Message_278)));
    }

    /// <summary>환경 설정(화면 언어·실행취소 횟수·실행취소 기록 남기기·자동 저장·앱 휴지통 보관 기간·업데이트 자동 확인·단축키·AI 참고 자료, 설정 초기화).</summary>
    private async void ShowPreferences()
    {
        var dlg = new PreferencesDialog(_settings.Language ?? UiLanguage.Current, _settings.UndoSteps, _settings.UndoHistoryEnabled, _settings.UndoHistoryPolicy, _history,
            _settings.AutoSave, _settings.AutoSaveIdleSeconds, _settings.RecoverySave, _settings.RecoveryKeepDays,
            _settings.TrashPolicy, _settings.UpdateCheck, _settings.DiscordPresence, _settings.UsageStats,
            _commands.Select(c => c.Info).ToList(), _commands.ToDictionary(c => c.Info.Id, c => c.Keys.ToList()),
            _settings.ReferencesFolder, _settings.ReferencesShowExamples, _settings.FfmpegPath, OpenAiStatus,
            _settings.NotifyEnabled, _settings.NotifySound, _settings.NotifyWhenActive);
        dlg.RecordTimelapse = _settings.RecordTimelapse;
        var result = dlg.ShowDialog(this);
        if (dlg.ResetRequested)
        {
            await ResetSettings();
            return;
        }
        if (result != DialogResult.OK) return;
        // 화면 언어는 다시 시작해야 바뀐다(정적 필드에 담긴 문구도 있음).
        bool languageChanged = !string.Equals(dlg.Language, _settings.Language, StringComparison.OrdinalIgnoreCase);
        _settings.Language = dlg.Language;
        _settings.UndoSteps = dlg.UndoSteps;
        bool turnedOff = _settings.UndoHistoryEnabled && !dlg.UndoHistoryEnabled;
        _settings.UndoHistoryEnabled = dlg.UndoHistoryEnabled;
        _settings.UndoHistoryPolicy = dlg.UndoHistoryPolicy;
        // 끄면 새로 쓰지 않는다. 이미 남긴 기록은 지울지 묻고, 두면 보관 기간·용량 정리가 맡는다.
        if (turnedOff && _history.Usage() is { Files: > 0 } usage
            && Ui.Ask(this, MainStrings.FormatMessage_343(bytes: AppTrash.FormatSize(usage.Bytes), files: usage.Files),
                MainStrings.Ui_280, MessageButtons.YesNo, MessageIcon.Question) == DialogResult.Yes)
            _history.Clear();
        _history.Cleanup();
        _settings.TrashPolicy = dlg.TrashPolicy;
        _settings.UpdateCheck = dlg.UpdateCheck;
        _settings.DiscordPresence = dlg.DiscordPresence;
        _settings.UsageStats = dlg.UsageStats;
        _settings.RecordTimelapse = dlg.RecordTimelapse;
        _settings.NotifyEnabled = dlg.Notify;
        _settings.NotifySound = dlg.NotifySound;
        _settings.NotifyWhenActive = dlg.NotifyWhenActive;
        UpdateDiscord();
        _settings.FfmpegPath = dlg.FfmpegPath;
        _settings.RenderReleaseMemory = dlg.RenderReleaseMemory;
        _settings.RenderWorkers = dlg.RenderWorkers;
        _settings.RenderDiskCache = dlg.RenderDiskCache;
        _settings.RenderDiskCacheMegabytes = dlg.RenderDiskCacheMegabytes;
        _settings.ApplyRenderTuning();
        // 끄면 기다리던 자동 저장도 바로 멈춘다. 바꾼 시간은 다음 편집부터.
        _settings.AutoSave = dlg.AutoSave;
        _settings.AutoSaveIdleSeconds = dlg.AutoSaveIdleSeconds;
        if (!_settings.AutoSave) _autoSave.Stop();
        _settings.RecoverySave = dlg.RecoverySave;
        _settings.RecoveryKeepDays = dlg.RecoveryKeepDays;
        ApplyRecoverySettings();
        _ctx.UndoCapacity = dlg.UndoSteps;
        _browser.Trash.Purge(dlg.TrashPolicy);
        // 참고 자료 폴더를 바꾸면 다음에 쓸 때 새 폴더를 연다(열린 자료 창은 닫음).
        if (!string.Equals(dlg.ReferencesFolder ?? "", _settings.ReferencesFolder ?? "", StringComparison.Ordinal))
        {
            _settings.ReferencesFolder = dlg.ReferencesFolder;
            _refs = null;
            _refsWindow?.Close();
        }
        _settings.ReferencesShowExamples = dlg.ReferencesShowExamples;
        if (_refs is { } refs && refs.ShowBuiltIns != dlg.ReferencesShowExamples)
        {
            refs.ShowBuiltIns = dlg.ReferencesShowExamples;
            _refsWindow?.Reload();
        }
        // 기본값과 다른 명령만 저장한다(나중에 기본 단축키가 바뀌어도 고치지 않은 명령은 따라감).
        var custom = _commands
            .Where(c => dlg.Keys.TryGetValue(c.Info.Id, out var k) && !k.SequenceEqual(c.Info.Defaults))
            .ToDictionary(c => c.Info.Id, c => dlg.Keys[c.Info.Id].Select(Shortcuts.Format).ToList());
        _settings.Shortcuts = custom.Count > 0 ? custom : null;
        ApplyShortcuts();
        _settings.Save();
        if ((languageChanged || dlg.CurrentLanguageImported)
            && Ui.Ask(this, UiStrings.Language_RestartNotice, "Chickxel", MessageButtons.YesNo, MessageIcon.Question,
                UiStrings.Language_RestartNow, UiStrings.Language_RestartLater) == DialogResult.Yes)
            RestartApp();
    }

    /// <summary>
    /// 환경 설정의 "설정 초기화": 설정을 처음 값으로 되돌리고(<see cref="AppSettings.ResetToDefaults"/> — 최근 목록·창 배치·팔레트 등은 그대로)
    /// 바로 적용한다. 열린 문서는 건드리지 않는다. 화면 언어는 컴퓨터 언어로 돌아가며, 지금 언어와 다르면 다시 시작해야 바뀐다.
    /// </summary>
    private async Task ResetSettings()
    {
        var oldRefsFolder = _settings.ReferencesFolder;
        _settings.ResetToDefaults();
        _settings.Language = UiLanguage.Detect(UiLanguage.SystemCulture, UiLanguage.Available());
        // 실행취소 단계 수를 줄이면 열린 문서의 기록이 잘리므로, 줄어드는 값은 다음 시작부터 쓴다.
        if (_settings.UndoSteps >= _ctx.UndoCapacity) _ctx.UndoCapacity = _settings.UndoSteps;
        if (!_settings.AutoSave) _autoSave.Stop();
        if (oldRefsFolder is not null)
        {
            _refs = null;
            _refsWindow?.Close();
        }
        if (_refs is { } refs && refs.ShowBuiltIns != _settings.ReferencesShowExamples)
        {
            refs.ShowBuiltIns = _settings.ReferencesShowExamples;
            _refsWindow?.Reload();
        }
        ApplyEditorSettings();
        _settings.ApplyRenderTuning();
        await ApplyExternalMcpAsync();
        _mcp?.SetChatTools(Ai.McpToolAccess.From(_settings.AiChatAssist));
        ApplyShortcuts();
        _settings.Save();
        if (!string.Equals(_settings.Language, UiLanguage.Current, StringComparison.OrdinalIgnoreCase))
        {
            if (Ui.Ask(this, UiStrings.Prefs_ResetSettings_DoneRestart, UiStrings.Prefs_ResetSettings_Title, MessageButtons.YesNo, MessageIcon.Question,
                    UiStrings.Language_RestartNow, UiStrings.Language_RestartLater) == DialogResult.Yes)
                RestartApp();
        }
        else ShowMessage(UiStrings.Prefs_ResetSettings_Done);
    }

    /// <summary>시작 화면: 모든 탭을 닫는다(저장 안 한 문서는 한 창에 모아 묻는다 — <see cref="CloseAllTabs"/>). 마지막 탭이 닫히면 시작 화면이 Unity 목록을 새로 읽는다.</summary>
    private void ShowStart()
    {
        bool hadTabs = !_tabs.IsEmpty;
        if (!CloseAllTabs()) return;
        if (!hadTabs) _start.LoadHub();
    }

    private void ShowShortcuts()
    {
        var dlg = new ShortcutHelpDialog();
        dlg.ShowDialog(this);
    }

    /// <summary>
    /// 움직임 테스트: 캐릭터는 연 때의 탭으로 고정하고(창에서 다른 탭으로 바꿀 수 있음), 그 프로젝트의 태그를 시트 문서로 만들어 넘긴다(편집하면 잠시 뒤 다시 읽음).
    /// 깔 수 있게 열린 문서의 타일맵 레이어도 넘긴다.
    /// </summary>
    private void ShowPlayTest()
    {
        if (_play is { IsClosed: false })
        {
            if (_play.WindowState == WindowState.Minimized) _play.WindowState = WindowState.Normal;
            _play.Activate();
            return;
        }
        var play = new PlayTestForm(PlayCharacterSources, CurrentDoc, PlayMapSources);
        play.Closed += (_, _) => { if (ReferenceEquals(_play, play)) _play = null; };
        _play = play;
        play.Show();
    }

    /// <summary>움직임 테스트의 캐릭터로 고를 수 있는 열린 문서(탭)마다 이름과 지금 내용으로 만든 시트 문서.</summary>
    private IReadOnlyList<PlayTest.PlayCharacterSource> PlayCharacterSources()
        => OpenDocs.Select(d => new PlayTest.PlayCharacterSource(d, d.Project.DisplayName,
            () => ProjectExport.BuildDocument(d.Project, d.Project.BaseName, allFrames: true))).ToList();

    /// <summary>
    /// 움직임 테스트에 깔 수 있는 타일맵: 열린 문서(저장하지 않는 장면 빼고)의 타일맵 레이어마다 "문서 · 레이어". 읽을 때 지금 내용을 쓰고,
    /// 문서가 다시 읽혀 레이어 객체가 바뀌었으면 같은 이름의 타일맵 레이어를 찾는다.
    /// </summary>
    private IReadOnlyList<PlayTest.PlayMapSource> PlayMapSources()
    {
        var list = new List<PlayTest.PlayMapSource>();
        foreach (var doc in OpenDocs.Where(d => !d.IsDetached))
            foreach (var layer in doc.Project.Layers.Where(l => l.IsTilemap))
            {
                var d = doc;
                var l = layer;
                list.Add(new PlayTest.PlayMapSource(doc.Project.DisplayName + " · " + layer.Name, () =>
                {
                    var p = d.Project;
                    var now = p.Layers.Contains(l) ? l : p.Layers.FirstOrDefault(x => x.IsTilemap && x.Name == l.Name);
                    return now?.Tiles is { } data && p.TilesetOf(now) is { } ts ? new PlayTest.PlayMap(ts, data) : null;
                }));
            }
        return list;
    }

    // ───────────── 파일 ─────────────

    private static DateTime SafeStamp(string path)
    {
        try { return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return default; }
    }

    // ───────────── 열린 문서(탭) ─────────────

    /// <summary>저장 안 한 변경이 있는 열린 문서 수(저장하지 않는 미리보기 장면은 빼고).</summary>
    private int UnsavedCount => OpenDocs.Count(d => d.Project.IsDirty && !d.IsDetached);

    /// <summary>상태 표시줄 문구에 덧붙일 " · 저장 안 한 파일 N개"(없으면 빈 문자열).</summary>
    private string UnsavedSuffix => UnsavedCount is var n and > 0 ? MainStrings.FormatMessage_344(n: n) : "";

    /// <summary>파일 목록에서 지금 문서를 가리키는 칸: 프로젝트 파일이 있으면 그것, 아니면 연 PNG.</summary>
    private string? CurrentTilePath => CurrentDoc?.DiskPath;

    /// <summary>
    /// 경로(프로젝트 경로나 가져온 PNG)의 열린 문서. 없으면 false.
    /// 돌려준 인스턴스는 편집 중인 문서다(합치기 등은 읽기만).
    /// </summary>
    internal bool TryGetOpenDocument(string path, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out SpriteProject? project)
    {
        project = null;
        string full;
        try { full = Path.GetFullPath(path); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
        project = FindDoc(full)?.Project;
        return project is not null;
    }

    /// <summary>지금 문서가 저장 안 한 상태면 첫 프레임 그림을 다시 만들어 파일 목록 썸네일로 보인다(획 중이면 다음에).</summary>
    private void RefreshCurrentThumbnail()
    {
        if (CurrentDoc is not { Project: { IsDirty: true } project } doc) return;
        if (project.IsStrokeActive)
        {
            _thumbRefresh.Restart();
            return;
        }
        doc.RefreshThumbnail(_ctx.EffectCache, SyncUnsaved);
    }

    /// <summary>파일 목록의 빨간 점(저장 안 한 변경)과 메모리 썸네일, 도구 막대의 저장·되돌리기 단추를 맞춘다.</summary>
    private void SyncUnsaved()
    {
        var files = new Dictionary<string, PixelImage?>(StringComparer.OrdinalIgnoreCase);
        foreach (var doc in OpenDocs)
            if (doc.Project.IsDirty)
                foreach (var path in doc.Paths) files[path] = doc.Thumbnail;
        _browser.SetUnsaved(files);
        UpdateSaveButtons();
    }

    /// <summary>저장 단추는 지금 문서에 저장 안 한 수정이 있을 때만, 되돌리기(단추·메뉴)는 거기에 더해 디스크에 되돌릴 파일이 있을 때만 켠다.</summary>
    private void UpdateSaveButtons()
    {
        bool revert = RevertPath is not null;
        SetToolBarActionEnabled(_tbSave, _ctx.Project is { IsDirty: true });
        SetToolBarActionEnabled(_tbRevert, revert);
        _miRevert.IsEnabled = revert;
    }

    /// <summary>"저장한 내용으로 되돌리기"로 다시 읽을 파일: 수정된 지금 문서의 프로젝트 파일(아직 없으면 가져온 PNG). 수정이 없거나 디스크에 파일이 없으면 null.</summary>
    private string? RevertPath
        => _ctx.Project is not { IsDirty: true } p ? null
            : p.Path is { } path && File.Exists(path) ? path
            : CurrentDoc?.SourcePath is { } source && source.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && File.Exists(source) ? source
            : null;

    /// <summary>
    /// 저장한 내용으로 되돌리기: 확인한 뒤 지금 문서의 수정·실행취소 기록을 버리고 파일을 다시 읽는다(<see cref="ReloadDocument"/>).
    /// 레이어·프레임·확대율·위치는 그대로 둔다. 다시 읽지 못하면(가져오기 취소·읽기 오류) 수정한 문서를 그대로 둔다.
    /// </summary>
    private void RevertToSaved()
    {
        if (CurrentDoc is not { } doc || RevertPath is not { } path) return;
        var name = Path.GetFileName(path);
        // 묻는 동안 자동 저장이 버릴 수정을 파일에 써 버리지 않게 멈춘다.
        _autoSave.Stop();
        if (Ui.Ask(this, MainStrings.FormatMessage_347(name: name),
                MainStrings.Ui_284, MessageButtons.YesNo, MessageIcon.Question) != DialogResult.Yes
            || !ReloadDocument(doc, path, interactive: true, out _))
        {
            RestartAutoSave();
            return;
        }
        _browser.SelectFile(CurrentTilePath);
        ShowMessage(MainStrings.FormatMessage_348(name: name, unsavedSuffix: UnsavedSuffix));
    }

    /// <summary>
    /// 끝내기·모든 탭 닫기 전에: 저장 안 한 변경이 있는 열린 문서를 한 창에 모아 묻는다(<see cref="UnsavedChangesDialog"/>).
    /// "선택한 파일 저장"은 체크한 문서를 Ctrl+S와 같이 저장하고(저장한 적 없는 새 문서는 저장 위치를 물음), 하나라도 저장하지 못하면 알리고 멈춘다.
    /// 저장하지 않는 문서 중 주인이 닫기 전에 묻는 것(<see cref="OpenDocument.ConfirmClose"/> — 모양 펜 세트 고치기)은 먼저 하나씩 묻는다.
    /// 계속해도 되면 true.
    /// </summary>
    private bool ConfirmCloseAll()
    {
        _ctx.CommitFloating();
        foreach (var doc in OpenDocs)
            if (doc.IsDetached && doc.ConfirmClose is { } confirm && !confirm()) return false;
        var files = OpenDocs.Where(d => d.Project.IsDirty && !d.IsDetached)
            .Select(d => DescribeUnsaved(d.Project, d.SourcePath, d.Thumbnail ?? d.Project.Flatten(0))).ToList();
        if (files.Count == 0) return true;
        var dlg = new UnsavedChangesDialog(files);
        // 묻는 동안 자동 저장이 "저장 안 함"으로 고를 문서를 써 버리지 않게 멈춘다(취소하면 다시 잰다).
        _autoSave.Stop();
        switch (dlg.ShowDialog(this))
        {
            case DialogResult.No:
                return true;
            case DialogResult.Yes:
                break;
            default:
                RestartAutoSave();
                return false;
        }
        foreach (var p in dlg.Checked)
        {
            bool saved = Save(p);
            if (saved) continue;
            ShowMessage(MainStrings.FormatMessage_349(displayName: p.DisplayName, unsavedSuffix: UnsavedSuffix));
            return false;
        }
        return true;
    }

    private static UnsavedFile DescribeUnsaved(SpriteProject p, string? source, PixelImage thumbnail)
    {
        var shown = source ?? p.Path;
        if (shown is null) return new UnsavedFile(p, p.DisplayName, null, thumbnail, MainStrings.Ui_287);
        string? note = p.Path is { } path && !string.Equals(path, shown, StringComparison.OrdinalIgnoreCase)
            ? MainStrings.FormatMessage_350(value: Path.GetFileName(path)) : null;
        return new UnsavedFile(p, Path.GetFileName(shown), Path.GetDirectoryName(shown), thumbnail, note);
    }

    private void SetRootFolder(string folder)
    {
        if (!Directory.Exists(folder))
        {
            Ui.Error(this, MainStrings.FormatMessage_351(folder: folder));
            _settings.RecentFolders.Remove(folder);
            RefreshStartLists();
            return;
        }
        folder = Path.GetFullPath(folder);
        _browser.SetRoot(folder);
        // 애니메이션 탭의 파일 브라우저도 같은 폴더를 본다(열 때 한 번 맞춘 뒤로 따로 놀지 않게)
        if (WorkspaceTool(Workspace.Animation) is AnimationEditor anim) anim.Browser.SetRoot(folder);
        if (!_filesShown) SetFilesVisible(true, animate: true);
        _settings.LastFolder = folder;
        AppSettings.PushRecent(_settings.RecentFolders, folder);
        RefreshStartLists();
        var unityRoot = UnityProjectLocator.FindProjectRoot(folder);
        ShowMessage(unityRoot is null ? MainStrings.FormatMessage_352(folder: folder) : MainStrings.FormatMessage_353(value: Path.GetFileName(unityRoot)));
    }

    /// <summary>시작 화면의 즐겨찾기 · 최근 폴더 · 최근 파일을 설정에서 다시 채운다.</summary>
    private void RefreshStartLists() => _start.SetRecent(_settings.RecentFolders, _settings.RecentFiles, _settings.FavoriteFolders, _settings.FavoriteFiles);

    private static bool SamePath(string a, string b)
        => string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>시작 화면 폴더·파일 줄의 별: 즐겨찾기에 있으면 빼고, 없으면 끝에 넣는다(저장).</summary>
    private void ToggleFavorite(StartPanel.StartEntry entry)
    {
        var list = entry.IsFile ? _settings.FavoriteFiles : _settings.FavoriteFolders;
        if (list.RemoveAll(f => SamePath(f, entry.Path)) == 0) list.Add(entry.Path);
        _settings.Save();
        RefreshStartLists();
    }

    /// <summary>시작 화면 줄을 연다. 폴더·파일이 없어졌으면 "경로가 없습니다"를 알리고 최근·즐겨찾기 목록에서 뺀다(저장).</summary>
    private void OpenStartEntry(StartPanel.StartEntry entry)
    {
        bool exists = entry.IsFile ? File.Exists(entry.Path) : Directory.Exists(entry.Path);
        if (!exists)
        {
            Ui.Error(this, StartStrings.FormatPathMissing(path: entry.Path));
            var (recent, favorites) = entry.IsFile ? (_settings.RecentFiles, _settings.FavoriteFiles) : (_settings.RecentFolders, _settings.FavoriteFolders);
            recent.RemoveAll(f => SamePath(f, entry.Path));
            favorites.RemoveAll(f => SamePath(f, entry.Path));
            _settings.Save();
            RefreshStartLists();
            return;
        }
        if (entry.IsFile) OpenFile(entry.Path);
        else SetRootFolder(entry.Path);
    }

    private void OpenFolder()
    {
        var path = Ui.PickFolder(this, MainStrings.Message_289, _browser.RootFolder ?? _settings.LastFolder);
        if (path is not null) SetRootFolder(UnityHubDialog.ResolveAssets(path));
    }

    private void OpenUnityProject()
    {
        var dlg = new UnityHubDialog();
        if (dlg.ShowDialog(this) == DialogResult.OK && dlg.SelectedFolder is { } folder) SetRootFolder(folder);
    }

    /// <summary>.chickxel을 열거나 PNG를 가져온다(같은 이름 .chickxel이 있으면 그것). 다른 그림·움직이는 그림·영상은 프레임으로 푼 새 문서. 취소·실패하면 false.</summary>
    private bool OpenFile(string path) => OpenFile(path, interactive: true, out _);

    /// <summary>
    /// 파일 열기: 새 탭으로 연다. 이미 열린 문서면(프로젝트 파일이나 가져온 PNG가 같으면) 그 탭을 고른다 — 저장 안 한 수정·실행취소 기록 그대로.
    /// <paramref name="interactive"/>가 false면(AI 도구) 대화상자를 띄우지 않는다: 칸 크기가 모두 같은 시트는 애니메이션으로 가져오며,
    /// 결과·오류는 <paramref name="message"/>로 돌려준다.
    /// </summary>
    private bool OpenFile(string path, bool interactive, out string message)
    {
        message = "";
        string full;
        try { full = Path.GetFullPath(path); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            message = MainStrings.FormatMessage_354(path: path);
            if (interactive) Ui.Error(this, message);
            return false;
        }
        // 애니메이션 파일은 애니메이션 탭에서 연다
        if (full.EndsWith(Chickxel.Core.Animation.AnimSceneFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            OpenWorkspace(Workspace.Animation);
            return WorkspaceTool(Workspace.Animation) is AnimationEditor animation && animation.OpenPath(full);
        }
        // 게임 엔진의 애니메이션 파일(Unity 프리팹·클립, Godot 씬)도 애니메이션 탭에서 새 애니메이션으로 연다
        if (Chickxel.Core.Animation.AnimEngineImport.IsEngineFile(full))
        {
            OpenWorkspace(Workspace.Animation);
            return WorkspaceTool(Workspace.Animation) is AnimationEditor engineHost && engineHost.OpenEnginePath(full);
        }
        var target = !SpriteProject.IsProjectFile(full) && ProjectImport.FindProjectForImage(full, App.PathCipher) is { } owner
            ? owner
            : full;
        // 그림(PNG 아닌 것·움직이는 PNG)·영상은 프레임으로 풀어 새 문서로(MainForm.OpenFormats.cs). 프로젝트가 내보낸 파일이면 위에서 그 프로젝트를 고름.
        if (ReferenceEquals(target, full) && IsMediaFile(full)) return OpenMediaFile(full, interactive, out message);
        if (FindDoc(target) is { } open)
        {
            ShowDocument(open);
            AppSettings.PushRecent(_settings.RecentFiles, open.DiskPath ?? target);
            message = MainStrings.FormatMessage_355(value: Path.GetFileName(open.DiskPath ?? target)) + UnsavedSuffix;
            ShowMessage(message);
            return true;
        }
        if (!File.Exists(full))
        {
            message = MainStrings.FormatMessage_357(full: full);
            if (interactive) Ui.Error(this, message);
            _settings.RecentFiles.Remove(path);
            return false;
        }
        if (LoadDocument(full, interactive, out var result, out message, out var historyNote) is not { } doc) return false;
        OpenInNewTab(doc);
        var p = doc.Project;
        AppSettings.PushRecent(_settings.RecentFiles, result!.Imported ? full : p.Path ?? full);
        _browser.SelectFile(p.Path is { } pp && File.Exists(pp) ? pp : full);
        var contents = MainStrings.FormatMessage_359(count: p.Frames.Count, count2: p.Tags.Count);
        message = result.Imported
            ? MainStrings.FormatMessage_361(value: Path.GetFileName(full), contents: contents, path: Path.GetFileName(p.Path))
            : MainStrings.FormatMessage_362(displayName: p.DisplayName, count: p.Layers.Count, contents: contents);
        // 예전 형식 파일이면 새 형식으로 바꿔 읽었음을 알린다(그룹 → 자식이 있는 레이어 등 — 저장하면 새 형식).
        if (!result.Imported && p.ConvertedFromVersion is { } oldVersion) message += " " + MainStrings.FormatMessage_ConvertedProject(version: oldVersion);
        message += historyNote + UnsavedSuffix;
        ShowMessage(message);
        if (result.Warning is { } w)
        {
            if (interactive) Ui.Warn(this, w);
            else message += "\n" + w;
        }
        return true;
    }

    /// <summary>
    /// .chickxel을 읽거나 PNG를 가져온다(가져오기 방식을 물을 수 있음 — <paramref name="interactive"/>가 false면 프레임으로). 취소·실패하면 null
    /// (실패 문구는 <paramref name="message"/>, 대화형이면 오류 창도).
    /// </summary>
    private ProjectOpenResult? ReadProject(string full, bool interactive, out string message)
    {
        message = "";
        try
        {
            var defaults = new SpriteSettings { PixelsPerUnit = _settings.LastPpu, Mode = SpriteMode.Multiple };
            var analysis = WorkOverlay.Run(this, UiStrings.Busy_Opening, _ => ProjectImport.Analyze(full, App.PathCipher, defaults));
            ImportMode? mode = null;
            if (analysis.NeedsModeChoice)
            {
                if (interactive)
                {
                    var size = analysis.Document!.Slices.Select(s => Rectangle.Intersect(s.Rect, analysis.Document.Image.Bounds).Size)
                        .FirstOrDefault(s => s.Width > 0 && s.Height > 0);
                    mode = ImportKindDialog.Ask(this, Path.GetFileName(full), analysis.SliceCount, size);
                    if (mode is null) return null;
                }
                else mode = ImportMode.Frames;
            }
            var result = WorkOverlay.Run(this, UiStrings.Busy_Opening, progress => ProjectImport.Import(analysis, App.PathCipher, mode, progress));
            // 스크립트 효과는 첫 실행이 느려서 작업 스레드에서 미리 해석하고 실행기를 띄운다
            if (result.Project.ScriptHashes() is { Count: > 0 } scripts) Task.Run(() => Chickxel.Core.Scripting.ScriptLibrary.Prewarm(scripts));
            return result;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException
                                       or System.Text.Json.JsonException)
        {
            message = MainStrings.FormatMessage_358(full: full, message: ex.Message);
            if (interactive) Ui.Error(this, message);
            return null;
        }
    }

    /// <summary>
    /// 파일을 읽어 열린 문서를 만든다(탭은 열지 않음 — <see cref="OpenInNewTab"/>). 디스크에서 연 프로젝트 파일이면 남겨 둔 실행취소 기록을 이어 받는다
    /// (<paramref name="historyNote"/> = 알림 글). 취소·실패하면 null.
    /// </summary>
    private OpenDocument? LoadDocument(string full, bool interactive, out ProjectOpenResult? result, out string message, out string? historyNote)
    {
        historyNote = null;
        result = ReadProject(full, interactive, out message);
        if (result is null) return null;
        historyNote = result.Imported ? null : _history.Restore(result.Project);
        var doc = new OpenDocument(result.Project, result.Imported ? result.SourcePngPath : null);
        doc.DiskStamp = doc.DiskPath is { } disk ? SafeStamp(disk) : default;
        return doc;
    }

    /// <summary>새 이미지 창을 여는 중(클립보드를 읽는 동안 겹쳐 열지 않게).</summary>
    private bool _newProjectOpening;

    /// <summary>새 프로젝트(새 이미지 창)를 새 탭으로 만든다. <paramref name="folder"/>가 있으면 그 폴더에 바로 저장한다(파일 브라우저).</summary>
    private async void NewProject(string? folder)
    {
        var defaults = _ctx.HasProject ? (_ctx.CanvasWidth, _ctx.CanvasHeight) : (32, 32);
        // 클립보드 그림이 있으면 그것으로 시작할 수 있게(캔버스 한도를 넘는 그림은 빼고)
        if (_newProjectOpening) return;
        PixelImage? read;
        _newProjectOpening = true;
        try { read = await ReadClipboardAsync(); }
        finally { _newProjectOpening = false; }
        var clip = read is { Width: <= PixelImage.MaxSize, Height: <= PixelImage.MaxSize } c ? c : null;
        var dlg = new NewImageDialog(defaults.Item1, defaults.Item2, folder is null ? null : "new_sprite", clip);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        string? path = null;
        if (folder is not null)
        {
            var name = SpriteProject.IsProjectFile(dlg.FileName) ? dlg.FileName : dlg.FileName + SpriteProject.FileExtension;
            path = Path.Combine(folder, name);
            if (File.Exists(path))
            {
                Ui.Error(this, MainStrings.FormatMessage_363(path: path));
                return;
            }
        }
        var p = BuildProject(dlg.ImageWidth, dlg.ImageHeight, dlg.Transparent ? null : _ctx.Secondary, dlg.PasteImage);
        OpenInNewTab(new OpenDocument(p, null));
        if (path is null)
        {
            p.IsDirty = true;
            ShowMessage(Ui.Shortcut(MainStrings.Message_294));
            return;
        }
        if (SaveTo(path)) _browser.RefreshFile(path);
        _browser.SelectFile(path);
    }

    /// <summary>
    /// 새 프로젝트(기록 없음). <paramref name="background"/>가 있으면 첫 레이어 셀을 그 색으로 채운다.
    /// <paramref name="startImage"/>가 있으면 첫 레이어 왼쪽 위에 그 그림을 놓는다(배경색 위에 겹쳐서, 캔버스 밖은 잘림).
    /// </summary>
    private SpriteProject BuildProject(int width, int height, Color32? background, PixelImage? startImage = null)
    {
        var p = new SpriteProject(width, height);
        p.Edit(MainStrings.Ui_295, ProjectChange.Settings | ProjectChange.Pixels, () =>
        {
            p.Sprite.PixelsPerUnit = _settings.LastPpu;
            if (background is not null || startImage is not null)
            {
                var cel = new PixelImage(p.Width, p.Height);
                if (background is { } c) cel.Clear(c);
                if (startImage is not null) cel.Composite(startImage);
                p.SetCel(0, 0, cel);
            }
        });
        p.History.Clear();
        return p;
    }

    /// <summary>Ctrl+S: 지금 문서 저장(모양 펜 세트·타일 그림을 고치는 문서면 세트·타일에 저장 — <see cref="SaveShapeSetEdit"/>, <see cref="SaveTileImageEdit"/>).</summary>
    private bool Save() => _ctx.Project is { } p && (ShapeSetEditOf(p) is { } edit ? SaveShapeSetEdit(edit)
        : TileImageEditOf(p) is { } tile ? SaveTileImageEdit(tile) : Save(p));

    /// <summary>
    /// .chickxel 저장 + (켜져 있으면) 시트·메타 내보내기. 저장한 적 없는 문서는 저장 위치를 묻는다. 저장했으면 true.
    /// 손으로 하는 저장(Ctrl+S, 닫을 때 묻는 저장)이라 갤러리 단추가 공유를 권할 수 있다(자동 저장은 이 길을 거치지 않음).
    /// </summary>
    private bool Save(SpriteProject p)
    {
        if (p.Path is null) return SaveAs(p);
        // PNG를 가져온 프로젝트는 아직 .chickxel 파일이 없다 — 제안된 경로에 그대로 저장한다.
        if (!SaveDocument(p, p.Path, interactive: true, out _)) return false;
        SavedByHand(p);
        return true;
    }

    /// <summary>손으로 저장했다: 지금 문서면 갤러리 단추가 반짝여 공유를 권한다(그림이 있고 이번 실행에서 처음일 때).</summary>
    private void SavedByHand(SpriteProject p) => _galleryButton.Saved(p, ReferenceEquals(p, _ctx.Project));

    /// <summary>앱을 켜 둔 시간을 <see cref="AppSettings.UsageSeconds"/>에 마지막으로 더한 때(<see cref="SaveSettings"/>).</summary>
    private long _usageCountedAt = System.Diagnostics.Stopwatch.GetTimestamp();

    /// <summary>
    /// 저장 명령(Ctrl+S·다른 이름으로 저장·도구 막대 저장)으로 저장했으면 GitHub 별 부탁 창을 한 번만 띄운다: AI 그림 픽셀로 정리를 3번 적용했거나 앱을 모두 30분 넘게 썼을 때.
    /// 닫을 때 묻는 저장·자동 저장은 이 길을 거치지 않고, 닫는 중·튜토리얼 중에는 띄우지 않는다.
    /// </summary>
    private void SaveByCommand(bool saved)
    {
        const int PixelateUses = 3;
        const long UsageSeconds = 30 * 60;
        var s = _settings;
        if (!saved || s.StarPromptShown || _closeConfirmed || _closePending || TutorialSpotlight.IsRunning) return;
        long used = s.UsageSeconds + (long)System.Diagnostics.Stopwatch.GetElapsedTime(_usageCountedAt).TotalSeconds;
        if (s.PixelateApplyCount < PixelateUses && used < UsageSeconds) return;
        s.StarPromptShown = true;
        SaveSettings();
        Dispatcher.UIThread.Post(() =>
        {
            if (!_closeConfirmed && !_closePending && IsVisible) StarPromptDialog.Ask(this);
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// 파일 > 갤러리에 올리기(메뉴 줄 갤러리 단추도): 타임라인에서 고른 프레임을 넘겨 창을 열고, 올렸으면 다음 저장 때 다시 권할 수 있게 한다.
    /// 애니메이션 탭이면 그 애니메이션을, 올릴 수 있는 도구 탭(VFX·기능 제작 — <see cref="IWorkspacePublish"/>)이면 그 도구의 올리기를 한다.
    /// </summary>
    private void UploadToGallery()
    {
        // 애니메이션 탭: 고른 애니메이션을 그린 프레임을 올린다
        if (_workspace == Workspace.Animation && WorkspaceTool(Workspace.Animation) is AnimationEditor animation)
        {
            animation.UploadToGallery();
            return;
        }
        if (_workspace != Workspace.Draw)
        {
            if (DockedPublish?.PublishButton is { IsEffectivelyEnabled: true } publish) publish.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            return;
        }
        if (_ctx.Project is not { } p) return;
        if (GalleryUploadDialog.Run(_ctx, this, _timeline.SelectedFrames())) _galleryButton.Uploaded(p);
    }

    /// <summary>지금 보는 탭에 넣은 도구가 올리기를 두었으면 그 도구(따로 뜬 창이면 null — 본 창은 그리기 화면).</summary>
    private IWorkspacePublish? DockedPublish => _workspace != Workspace.Draw && _slots[_workspace] is { Content: not null, Tool: IWorkspacePublish publish } ? publish : null;

    /// <summary>갤러리 단추가 켜짐·꺼짐을 지켜보는 도구 올리기 단추.</summary>
    private Button? _watchedPublish;

    /// <summary>
    /// 갤러리 단추: 그리기는 열린 문서가 있을 때, 애니메이션 탭은 늘, 올릴 수 있는 도구 탭은 그 도구의 올리기 단추가 켜져 있을 때(풍선도 그 올리기 설명), 다른 도구 탭은 꺼짐.
    /// </summary>
    internal void UpdateGalleryButton()
    {
        var tool = DockedPublish;
        var publish = tool?.PublishButton;
        if (!ReferenceEquals(publish, _watchedPublish))
        {
            if (_watchedPublish is { } old) old.PropertyChanged -= OnPublishChanged;
            _watchedPublish = publish;
            if (publish is not null) publish.PropertyChanged += OnPublishChanged;
        }
        _galleryButton.IsEnabled = _workspace switch
        {
            Workspace.Draw => _ctx.HasProject,
            Workspace.Animation => true,
            _ => publish is { IsEffectivelyEnabled: true },
        };
        _galleryButton.SetTip(tool?.PublishTip);
    }

    private void OnPublishChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == IsEffectivelyEnabledProperty) UpdateGalleryButton();
    }

    /// <summary>자동 저장 타이머를 처음부터 다시 잰다(편집할 때마다 — 편집이 멈춘 지 정한 시간이 지나야 저장). 꺼져 있으면 멈춘다.</summary>
    private void RestartAutoSave()
    {
        _autoSave.Stop();
        if (!_settings.AutoSave || !_ctx.HasProject) return;
        _autoSave.Interval = _settings.AutoSaveDelay;
        _autoSave.Start();
    }

    /// <summary>
    /// 자동 저장: 지금 문서를 Ctrl+S와 같이(내보내기 포함) 묻지 않고 저장한다. 디스크에 프로젝트 파일이 이미 있는 문서만 —
    /// 저장한 적 없는 새 프로젝트·아직 .chickxel이 없는 PNG 가져오기는 저장하지 않는다. 그리는 중·끄는 중·떠 있는 선택·변형·캔버스 글씨 편집·묶음 기록(값 끌기, AI 차례) 중이면
    /// 다시 기다린다. 결과·실패는 상태 표시줄에만 알린다.
    /// 지금 상태의 사본을 작업 스레드에서 쓰므로 저장하는 동안에도 편집을 막지 않는다(<see cref="StartAutoSave"/>). 셀이 아주 크면(사본 메모리가
    /// <see cref="MaxAutoSaveSnapshotBytes"/>를 넘음) 사본 없이 덮개를 띄우고 저장한다.
    /// </summary>
    private void AutoSaveTick()
    {
        _autoSave.Stop();
        if (!_settings.AutoSave || _ctx.Project is not { IsDirty: true, Path: { } path } p || !File.Exists(path)) return;
        if (WorkOverlay.IsActive || _autoSaving is not null || p.IsStrokeActive || p.History.InGroup || _canvas.IsDragging || _canvas.IsEditingText
            || _ctx.Selection.IsFloating || _ctx.IsTransforming || _ctx.IsCanvasResizing)
        {
            _autoSave.Start();
            return;
        }
        if (ProjectIO.CelBytes(p) <= MaxAutoSaveSnapshotBytes)
        {
            StartAutoSave(p, path);
            return;
        }
        ShowMessage(SaveTo(path, interactive: false, out var message) ? AutoSavedMessage(path) : AutoSaveFailedMessage(path, message));
    }

    /// <summary>자동 저장이 사본을 만들어 작업 스레드에서 쓰는 셀 크기 한도(넘으면 사본 대신 덮개를 띄우고 저장 — 사본이 이만큼 메모리를 더 씀).</summary>
    private const long MaxAutoSaveSnapshotBytes = 768L << 20;

    /// <summary>작업 스레드에서 쓰는 중인 자동 저장(원래 프로젝트의 사본을 씀). 없으면 null.</summary>
    private (SpriteProject Project, string Path, ProjectSaveJob Job, DateTime StampBefore, Task Task)? _autoSaving;

    /// <summary>자동 저장 결과를 반영하면 끝나는 작업(그동안 온 파일 감시 알림은 이것을 기다림 — 자기 저장을 "밖에서 바뀜"으로 묻지 않게).</summary>
    private TaskCompletionSource? _autoSaved;

    private string AutoSavedMessage(string path) => MainStrings.FormatMessage_365(name: Path.GetFileName(path), unsavedSuffix: UnsavedSuffix);

    private static string AutoSaveFailedMessage(string path, string message)
        => MainStrings.FormatMessage_366(name: Path.GetFileName(path)) + string.Join(" ", message.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>지금 상태의 사본을 만들고(UI 스레드, 셀 복사) 작업 스레드에서 쓴다. 끝나면 UI 스레드에서 결과를 반영한다(<see cref="FinishAutoSave"/>).</summary>
    private void StartAutoSave(SpriteProject p, string path)
    {
        path = Chickxel.Core.IO.FileNames.Nfc(path); // 한글 이름은 NFC로 저장(macOS NFD 이름도 이번 저장에 바뀜)
        var stampBefore = SafeStamp(path);
        ProjectSaveJob job;
        try
        {
            job = ProjectIO.BeginSave(p, App.PathCipher, path, snapshot: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                       or InvalidOperationException or System.Security.SecurityException)
        {
            SaveFailed(p, path, stampBefore, ex, interactive: false, out var message);
            ShowMessage(AutoSaveFailedMessage(path, message));
            return;
        }
        var task = Task.Run(() => job.Run());
        _autoSaving = (p, path, job, stampBefore, task);
        _autoSaved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        task.ContinueWith(_ => Dispatcher.UIThread.Post(FinishAutoSave), TaskScheduler.Default);
    }

    /// <summary>
    /// 쓰는 중인 자동 저장의 결과를 반영한다. 아직 쓰는 중이면(다른 저장·내보내기·되돌리기·닫기 전) 덮개를 띄우고 끝날 때까지 기다린다.
    /// 자동 저장이 없으면 아무것도 하지 않는다.
    /// </summary>
    private void FinishAutoSave()
    {
        if (_autoSaving is not { } saving) return;
        _autoSaving = null; // 기다리는 동안 끝나 올라온 반영 호출이 두 번 반영하지 않게
        if (!saving.Task.IsCompleted) WorkOverlay.Run(this, UiStrings.Busy_Saving, _ => saving.Task.Wait());
        ShowMessage(CompleteSave(saving.Project, saving.Path, saving.Job, saving.StampBefore, interactive: false, out var message)
            ? AutoSavedMessage(saving.Path)
            : AutoSaveFailedMessage(saving.Path, message));
        var done = _autoSaved;
        _autoSaved = null;
        done?.TrySetResult();
    }

    /// <summary>다른 이름으로 저장(<paramref name="p"/>가 없으면 지금 문서). 저장했으면 true.</summary>
    private bool SaveAs(SpriteProject? p = null)
    {
        p ??= _ctx.Project;
        if (p is null) return false;
        var folder = p.Path is null ? _browser.CurrentFolder ?? _settings.LastFolder : Path.GetDirectoryName(p.Path);
        // 저장한 적 없는 프로젝트는 임시 제목(없으면 "sprite")을 대화상자가 열릴 폴더에 없는 이름으로(겹치면 _1, _2 …).
        var name = p.Path is null ? ProjectFileName.Suggest(p.TempTitle, folder) : Path.ChangeExtension(Path.GetFileName(p.Path), SpriteProject.FileExtension);
        var path = Ui.SaveFile(this, MainStrings.Message_296, folder, name, SpriteProject.FileExtension,
            new FileFilter(MainStrings.Ui_297, "*" + SpriteProject.FileExtension));
        if (path is null) return false;
        if (!SaveDocument(p, path, interactive: true, out _)) return false;
        SavedByHand(p);
        return true;
    }

    private bool SaveTo(string path) => SaveTo(path, interactive: true, out _);

    /// <summary>지금 문서 저장(+내보내기). <paramref name="interactive"/>가 false면 실패를 대화상자 대신 <paramref name="message"/>로 돌려준다.</summary>
    private bool SaveTo(string path, bool interactive, out string message) => SaveDocument(_ctx.Project!, path, interactive, out message);

    /// <summary>
    /// 문서 저장(+내보내기, Ctrl+S와 같음). 지금 문서가 아니어도(다른 탭) 화면을 바꾸지 않고 저장한다 —
    /// 내보내기 설정·경로는 프로젝트에 들어 있다. <paramref name="interactive"/>가 false면 실패를 대화상자 대신 <paramref name="message"/>로 돌려준다.
    /// </summary>
    private bool SaveDocument(SpriteProject p, string path, bool interactive, out string message)
    {
        path = Chickxel.Core.IO.FileNames.Nfc(path); // 한글 이름은 NFC로 저장(macOS NFD 이름도 이번 저장에 바뀜)
        FinishAutoSave(); // 자동 저장이 같은 파일을 쓰는 중이면 끝난 뒤에
        if (ReferenceEquals(p, _ctx.Project)) _ctx.CommitFloating();
        var stampBefore = SafeStamp(path);
        ProjectSaveJob job;
        try
        {
            // 지금 문서면 화면이 계산해 둔 첫 프레임 합성을 썸네일로(무거운 효과를 다시 계산하지 않게)
            job = ProjectIO.BeginSave(p, App.PathCipher, path, thumbnail: ReferenceEquals(p, _ctx.Project) ? _ctx.ReadyFrameImage(0) : null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                       or InvalidOperationException or System.Security.SecurityException)
        {
            return SaveFailed(p, path, stampBefore, ex, interactive, out message);
        }
        WorkOverlay.Run(this, UiStrings.Busy_Saving, progress => job.Run(progress), cancellable: true);
        return CompleteSave(p, path, job, stampBefore, interactive, out message);
    }

    /// <summary>
    /// 쓴 저장의 결과를 프로젝트·화면에 반영한다(<see cref="ProjectSaveJob.Finish"/>, 최근 파일, 실행취소 기록, 파일 목록, 제목).
    /// 쓰는 동안 프로젝트가 바뀌었으면(자동 저장 중 편집) 수정됨이 남고 실행취소 기록은 쓰지 않는다(기록이 파일과 맞지 않으므로).
    /// </summary>
    private bool CompleteSave(SpriteProject p, string path, ProjectSaveJob job, DateTime stampBefore, bool interactive, out string message)
    {
        bool current = ReferenceEquals(p, _ctx.Project);
        var doc = OpenDocs.Find(d => ReferenceEquals(d.Project, p));
        ProjectSaveResult result;
        try
        {
            result = job.Finish();
        }
        catch (OperationCanceledException)
        {
            // 덮개에서 취소: 파일은 그대로, 문서는 수정됨 그대로
            message = "";
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                       or InvalidOperationException or System.Security.SecurityException)
        {
            return SaveFailed(p, path, stampBefore, ex, interactive, out message);
        }
        AppSettings.PushRecent(_settings.RecentFiles, result.ProjectPath);
        if (!p.IsDirty) _history.Saved(p);
        message = MainStrings.FormatMessage_369(projectPath: Path.GetFileName(result.ProjectPath)) + ExportSummary(result.Export) + TrashStale(result.Export);
        _browser.RefreshFile(result.ProjectPath);
        if (doc is not null)
        {
            // 가져온 PNG는 이제 프로젝트의 내보내기 결과다 — 문서는 프로젝트 파일로 가리킨다.
            doc.SourcePath = null;
            doc.Thumbnail = null;
            doc.DiskStamp = SafeStamp(result.ProjectPath);
        }
        if (current)
        {
            _browser.SelectFile(result.ProjectPath);
            _play?.DocumentChanged();
            UpdateTitle();
            UpdateStatus();
        }
        RefreshPanes();
        SyncUnsaved();
        ShowMessage(message + UnsavedSuffix);
        return true;
    }

    /// <summary>저장 실패 알림. .chickxel은 저장했고 내보내기(PNG·사이드카·메타)만 실패했으면 파일 감시가 자기 저장을 "밖에서 바뀜"으로 보지 않게 표시를 맞춘다.</summary>
    private bool SaveFailed(SpriteProject p, string path, DateTime stampBefore, Exception ex, bool interactive, out string message)
    {
        bool current = ReferenceEquals(p, _ctx.Project);
        var doc = OpenDocs.Find(d => ReferenceEquals(d.Project, p));
        bool projectSaved = SafeStamp(path) is var stamp && stamp != default && stamp != stampBefore && string.Equals(p.Path, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);
        if (projectSaved)
        {
            if (!p.IsDirty) _history.Saved(p);
            if (doc is not null) doc.DiskStamp = SafeStamp(p.Path!);
            if (current)
            {
                UpdateTitle();
                UpdateStatus();
            }
            _browser.RefreshFile(p.Path!);
        }
        message = projectSaved
            ? MainStrings.FormatMessage_367(path: path, message: ex.Message)
            : MainStrings.FormatMessage_368(path: path, message: ex.Message);
        if (interactive) Ui.Error(this, message, MainStrings.Message_298);
        return false;
    }

    /// <summary>저장/내보내기 결과 요약: 프레임 시트·부위 아틀라스·Sprite Library 각각(파일이 여러 개면 파일 수와 칸·라벨 합계).</summary>
    private static string ExportSummary(ProjectExportResult? e)
    {
        if (e is null || e.IsEmpty) return MainStrings.Ui_299;
        static string One(string label, IReadOnlyList<ExportResult> files, string? unit = null)
        {
            unit ??= MainStrings.Ui_300;
            var meta = files.Any(r => r.MetaWritten) ? " + .meta" : "";
            return files.Count == 1
                ? MainStrings.FormatMessage_370(label: label, imagePath: Path.GetFileName(files[0].ImagePath), unit: unit, spriteCount: files[0].SpriteCount, meta: meta)
                : MainStrings.FormatMessage_371(label: label, count: files.Count, unit: unit, spriteCount: files.Sum(r => r.SpriteCount), meta: meta);
        }
        var parts = new List<string>(3);
        if (e.Frames.Count > 0) parts.Add(One(MainStrings.Ui_301, e.Frames));
        if (e.Parts.Count > 0) parts.Add(One(MainStrings.Ui_302, e.Parts));
        if (e.Libraries.Count > 0) parts.Add(One("Sprite Library", e.Libraries, MainStrings.Ui_303));
        if (e.Engine.Count > 0) parts.Add(UiStrings.FormatExport_EngineFilesSummary(count: e.Engine.Count));
        // 저장할 때 만든 애니메이션 줄: 파일 이름(프레임마다 PNG는 첫 파일 + 개수)
        foreach (var a in e.Animations)
            parts.Add(a.SpriteCount == 1 ? Path.GetFileName(a.ImagePath) : UiStrings.FormatFileInfo_ExportMany(first: Path.GetFileName(a.ImagePath), count: a.SpriteCount - 1));
        return " → " + string.Join(" · ", parts);
    }

    /// <summary>
    /// 지난번에 이 프로젝트가 내보냈지만 이번에 만들지 않은 옛 결과(이미지·.meta)를 앱 휴지통으로 옮기고 요약 문구를 돌려준다.
    /// 옮기지 못해도 내보내기는 성공으로 두고 알리기만 한다.
    /// </summary>
    private string TrashStale(ProjectExportResult? e)
    {
        if (e is null || e.Stale.Count == 0) return "";
        var first = Path.GetFileName(e.Stale[0]);
        var label = e.Stale.Count == 1 ? MainStrings.FormatExport_TrashOne(name: first)
            : MainStrings.FormatExport_TrashMany(name: first, count: e.Stale.Count - 1);
        string text;
        try
        {
            var entry = _browser.Trash.Add(e.Stale, label);
            text = MainStrings.FormatMessage_372(value: entry?.Files.Count ?? 0);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            text = MainStrings.FormatMessage_373(message: ex.Message);
        }
        return text;
    }

    /// <summary>Ctrl+E: 내보내기 창(목록의 첫 줄을 고름).</summary>
    private void OpenExportDialog() => OpenExportDialog(ExportFormat.Image);

    /// <summary>
    /// 내보내기 창을 <paramref name="format"/>으로 연다. 이미지 시트에서 파란 "내보내기"를 누르면 창을 닫고 지금 설정대로 내보내고,
    /// 애니메이션·프레임을 내보냈으면 그 결과를 상태 표시줄에 보이고 파일 목록을 새로 고친다.
    /// </summary>
    private void OpenExportDialog(ExportFormat format, int? entry = null)
    {
        if (!_ctx.HasProject) return;
        var dlg = new ExportDialog(_ctx, _settings, format, v => _settings.LastPpu = v, entry);
        var result = dlg.ShowDialog(this);
        if (dlg.ResultMessage is { } message) ShowMessage(message);
        foreach (var path in dlg.ExportedPaths) _browser.RefreshFile(path);
        if (result == DialogResult.OK) ExportNow(dlg.SheetEntry);
    }

    /// <param name="entry">내보내기 목록의 그 시트 줄만(null = 프로젝트의 시트).</param>
    private void ExportNow(int? entry = null)
    {
        FinishAutoSave(); // 자동 저장이 같은 내보내기 파일을 쓰는 중이면 끝난 뒤에
        var p = _ctx.Project!;
        if (p.Path is null && !SaveAs()) return;
        try
        {
            var plan = ProjectExport.BeginExport(p, entry);
            var e = WorkOverlay.Run(this, UiStrings.Busy_Exporting, progress => ProjectExport.Write(p, plan, progress), cancellable: true);
            ShowMessage(MainStrings.Message_304 + ExportSummary(e).TrimStart(' ', '→') + TrashStale(e));
            foreach (var r in e.All) _browser.RefreshFile(r.ImagePath);
        }
        catch (OperationCanceledException)
        {
            // 덮개에서 취소
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                       or InvalidOperationException or System.Security.SecurityException)
        {
            Ui.Error(this, MainStrings.FormatMessage_374(message: ex.Message), MainStrings.Export_FailureTitle);
        }
    }

    /// <summary>파일 목록에서 이름을 바꿈: 열린 문서들의 경로(프로젝트 파일 또는 가져온 PNG)를 따라 바꾼다.</summary>
    private void OnFileRenamed(string oldPath, string newPath)
    {
        foreach (var recent in new[] { _settings.RecentFiles, _settings.AnimRecentFiles })
        {
            int i = recent.FindIndex(p => string.Equals(p, oldPath, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) recent[i] = newPath;
        }
        foreach (var doc in OpenDocs)
        {
            var source = doc.SourcePath;
            if (!RemapDocument(doc.Project, ref source, oldPath, newPath)) continue;
            doc.SourcePath = source;
            doc.DiskStamp = doc.DiskPath is { } disk ? SafeStamp(disk) : default;
            if (ReferenceEquals(doc, CurrentDoc)) ShowMessage(MainStrings.FormatMessage_375(value: Path.GetFileName(newPath)));
        }
        RefreshPanes();
        SyncUnsaved();
        _history.Renamed(oldPath, newPath, OpenProjects);
    }

    /// <summary>열린 프로젝트(모든 탭의 문서).</summary>
    private IEnumerable<SpriteProject> OpenProjects => OpenDocs.Select(d => d.Project);

    /// <summary>
    /// 이름이 바뀐 파일이 문서의 프로젝트 파일이면 프로젝트 경로(+내보내기 기록)를, 가져온 PNG면 그 경로와 제안된 프로젝트 경로를 바꾼다. 바꿨으면 true.
    /// </summary>
    private static bool RemapDocument(SpriteProject p, ref string? source, string oldPath, string newPath)
    {
        if (string.Equals(p.Path, oldPath, StringComparison.OrdinalIgnoreCase))
        {
            p.Path = newPath;
            p.ExportedFiles = ProjectIO.RemapExportRecord(p.ExportedFiles, oldPath, newPath);
            return true;
        }
        if (!string.Equals(source, oldPath, StringComparison.OrdinalIgnoreCase)) return false;
        source = newPath;
        if (string.Equals(p.Path, ProjectImport.GetProjectPathForPng(oldPath), StringComparison.OrdinalIgnoreCase))
            p.Path = ProjectImport.GetProjectPathForPng(newPath);
        return true;
    }

    /// <summary>파일 목록에서 휴지통으로 보냄: 열린 문서의 파일이면 수정됨으로 둔다(탭은 그대로 — 저장하면 다시 만듦).</summary>
    private void OnFileDeleted(string path)
    {
        _settings.RecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        _settings.AnimRecentFiles.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        _history.Deleted(path);
        foreach (var doc in OpenDocs.Where(d => d.Matches(path)))
        {
            doc.Project.IsDirty = true;
            ShowMessage(MainStrings.FormatMessage_376(value: Path.GetFileName(path)));
        }
        UpdateSaveButtons();
    }

    /// <summary>저장·열기 덮개나 자동 저장이 끝난 뒤(문서의 디스크 시각을 갱신한 뒤) <see cref="OnFilesChanged"/>를 부른다. 둘 다 없으면 바로.</summary>
    private void OnFilesChangedWhenIdle(IReadOnlyCollection<string> paths)
    {
        if (!WorkOverlay.IsActive && _autoSaved is null)
        {
            OnFilesChanged(paths);
            return;
        }
        Task.WhenAll(WorkOverlay.WhenIdle(), _autoSaved?.Task ?? Task.CompletedTask)
            .ContinueWith(_ => OnFilesChangedWhenIdle(paths), TaskScheduler.FromCurrentSynchronizationContext());
    }

    /// <summary>
    /// 파일 감시: 지금 문서의 프로젝트 파일이 밖에서 바뀌었으면 다시 불러올지 묻는다.
    /// 다른 탭의 문서는 저장 안 한 변경이 있으면 그대로 두고 알리기만 하고(저장하면 덮어씀), 없으면 다음에 고를 때 다시 읽는다.
    /// </summary>
    private void OnFilesChanged(IReadOnlyCollection<string> paths)
    {
        var current = CurrentDoc;
        foreach (var doc in OpenDocs)
        {
            if (ReferenceEquals(doc, current)) continue;
            if (doc.DiskPath is not { } disk || !paths.Any(x => string.Equals(x, disk, StringComparison.OrdinalIgnoreCase)) || !File.Exists(disk)) continue;
            var diskStamp = SafeStamp(disk);
            if (diskStamp == doc.DiskStamp) continue;
            doc.DiskStamp = diskStamp;
            if (doc.Project.IsDirty) ShowMessage(MainStrings.FormatMessage_378(value: Path.GetFileName(disk)));
            else doc.ChangedOnDisk = true;
        }
        if (current is null) return;
        var p = current.Project;
        if (p.Path is not { } path || !paths.Any(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase))) return;
        // 파일이 없어졌으면 되돌릴 것도 없다(되돌리기 단추를 끈다).
        if (!File.Exists(path)) { UpdateSaveButtons(); return; }
        var stamp = SafeStamp(path);
        if (stamp == current.DiskStamp) return;
        current.DiskStamp = stamp;
        var message = p.IsDirty
            ? MainStrings.FormatMessage_379(displayName: p.DisplayName)
            : MainStrings.FormatMessage_380(displayName: p.DisplayName);
        // 묻는 동안 자동 저장이 밖에서 바뀐 파일을 덮어쓰지 않게 멈춘다.
        _autoSave.Stop();
        if (Ui.Ask(this, message, MainStrings.Message_308, MessageButtons.YesNo, MessageIcon.Question) != DialogResult.Yes)
        {
            ShowMessage(MainStrings.Message_309);
            RestartAutoSave();
            return;
        }
        ReloadDocument(current, path, interactive: true, out _);
    }

    // ───────────── 편집 ─────────────

    private void Undo()
    {
        // 그리기가 아닌 작업 화면이 보이면 그 화면 것만(보이지 않는 그리기 문서는 되돌리지 않음)
        if (_workspace != Workspace.Draw)
        {
            if (WorkspaceTool(_workspace) is IWorkspaceUndo tool) tool.UndoStep();
            return;
        }
        // 파일 브라우저에 포커스가 있으면 마지막 파일 삭제를 되살린다(앱 휴지통).
        if (_browser.IsKeyboardFocusWithin)
        {
            _browser.RestoreLastDeleted();
            return;
        }
        UndoEdit();
    }

    /// <summary>
    /// 다른 창(스킨 관리 창)에서 누른 키가 실행취소·다시 실행 단축키(사용자가 바꾼 키 포함)면 메인 창과 같이 문서·팔레트를 되돌린다
    /// (파일 브라우저의 삭제 되살리기는 메인 창에서만). 처리했으면 true.
    /// </summary>
    public bool RunUndoKey(KeyEventArgs e)
    {
        if (WorkOverlay.IsActive) return false;
        var chord = new KeyChord(e.Key, Shortcuts.ChordMods(e.KeyModifiers));
        if (Command("편집/실행취소").Keys.Contains(chord)) UndoEdit();
        else if (Command("편집/다시 실행").Keys.Contains(chord)) Redo();
        else return false;
        return true;
    }

    /// <summary>문서·팔레트 실행취소(휘던 곡선·변형·캔버스 크기 모드면 그것만 취소).</summary>
    private void UndoEdit()
    {
        // 휘던 곡선은 버리고, 변형·캔버스 크기 모드면 시작 전으로 되돌린다(Esc와 같음).
        if (_canvas.CancelCurve() || CancelMode()) return;
        switch (_undoOrder.NextUndo)
        {
            case UndoTimeline.Side.Palette:
                _colors.RestorePalettes(_undoOrder.UndoPalette().Before);
                ShowMessage(MainStrings.FormatMessage_381(label: UiStrings.Palette_UndoLabel));
                break;
            case UndoTimeline.Side.Document:
                var label = _ctx.Project?.History.UndoLabel;
                if (_ctx.UndoStep()) ShowMessage(MainStrings.FormatMessage_381(label: label));
                break;
        }
    }

    /// <summary>변형·캔버스 크기 모드면 취소하고 알린다(Esc·Ctrl+Z). 모드가 아니었으면 false.</summary>
    private bool CancelMode()
    {
        if (_ctx.IsTransforming)
        {
            _ctx.CancelTransform();
            ShowMessage(MainStrings.Message_310);
            return true;
        }
        if (!_ctx.IsCanvasResizing) return false;
        _ctx.CancelCanvasResize();
        ShowMessage(MainStrings.Message_311);
        return true;
    }

    /// <summary>편집 > 다시 실행: 그리기가 아닌 작업 화면이 보이면 그 화면 것만(보이지 않는 그리기 문서는 다시 하지 않음).</summary>
    private void RedoCommand()
    {
        if (_workspace != Workspace.Draw)
        {
            if (WorkspaceTool(_workspace) is IWorkspaceUndo tool) tool.RedoStep();
            return;
        }
        Redo();
    }

    private void Redo()
    {
        switch (_undoOrder.NextRedo)
        {
            case UndoTimeline.Side.Palette:
                _colors.RestorePalettes(_undoOrder.RedoPalette().After);
                ShowMessage(MainStrings.FormatMessage_382(label: UiStrings.Palette_UndoLabel));
                break;
            case UndoTimeline.Side.Document:
                var label = _ctx.Project?.History.RedoLabel;
                if (_ctx.RedoStep()) ShowMessage(MainStrings.FormatMessage_382(label: label));
                break;
        }
    }

    private void Copy()
    {
        // 타임라인에 포커스가 있으면 셀/프레임 대상
        if (_timeline.IsGridFocused) { _timeline.CopySelection(false); ShowMessage(MainStrings.Message_312); return; }
        if (_ctx.IsTilemapSelected) { ShowMessage(_ctx.CopyTileSelection(cut: false) ? UiStrings.Tile_CopiedMessage : UiStrings.Tile_SelectFirst); return; }
        PixelImage? clip;
        Point origin;
        if (_ctx.Selection.HasSelection)
        {
            clip = _ctx.Selection.Copy(_ctx.EditImageOrEmpty);
            origin = _canvas.ToFramePoint(_ctx.Selection.Bounds.Location);
        }
        else
        {
            // 선택이 없으면 부위는 그 부위 셀, 그 밖에는 현재 프레임 합성 그림 전체를 복사한다.
            clip = _ctx.CurrentPart is not null ? _ctx.EditImageOrEmpty.Clone() : _ctx.Project!.Flatten(_ctx.CurrentFrame);
            origin = _canvas.ToFramePoint(Point.Empty);
        }
        if (clip is null) return;
        PutImageOnClipboard(clip, origin);
        ShowMessage(MainStrings.FormatMessage_383(width: clip.Width, height: clip.Height));
    }

    /// <summary>
    /// 이미지만 복사(Ctrl/⌘+Shift+C): 타임라인에 포커스가 있으면 고른 셀/프레임의 그림만 링크 없이 복사한다(붙인 셀이 따로 논다).
    /// 캔버스 복사는 원래 그림만이므로 그 밖에서는 복사와 같다.
    /// </summary>
    private void CopyImagesOnly()
    {
        if (!_timeline.IsGridFocused) { Copy(); return; }
        _timeline.CopySelection(false, links: false);
        ShowMessage(MainStrings.Message_TimelineCopyImagesOnly);
    }

    private void Cut()
    {
        // 타임라인에 포커스가 있으면 셀/프레임 대상
        if (_timeline.IsGridFocused) { _timeline.CopySelection(true); ShowMessage(MainStrings.Message_313); return; }
        if (_ctx.IsTilemapSelected) { ShowMessage(_ctx.CopyTileSelection(cut: true) ? UiStrings.Tile_CutMessage : UiStrings.Tile_SelectFirst); return; }
        if (!_ctx.Selection.HasSelection)
        {
            ShowMessage(MainStrings.Message_314);
            return;
        }
        if (!_ctx.CanEdit) { ShowMessage(MainStrings.Message_315); return; }
        _ctx.BeginSelectionEdit();
        var origin = _canvas.ToFramePoint(_ctx.Selection.Bounds.Location);
        var clip = _ctx.Selection.Cut(_ctx.EditImage!)!;
        _ctx.NotifyPixels();
        _ctx.CommitFloating();
        PutImageOnClipboard(clip, origin);
        ShowMessage(MainStrings.FormatMessage_384(width: clip.Width, height: clip.Height));
    }

    /// <summary>시스템 클립보드에 PNG로 올린다(다른 그림 프로그램에 붙여넣기용). 실패하면 앱 내부 클립보드만 쓴다.</summary>
    private void PutOnSystemClipboard(PixelImage clip) => _systemCopy = ImageActions.CopyAsync(this, clip);

    /// <summary>마지막 시스템 클립보드 올리기(곧바로 붙여넣으면 끝나기를 기다려 새 그림을 읽게).</summary>
    private Task? _systemCopy;

    /// <summary>마지막으로 앱에서 복사한 그림과 그 그림이 프레임에서 있던 자리(붙일 때 같은 자리에 두려고). 자리를 모르면 null.</summary>
    private (PixelImage Image, Point Origin)? _copiedAt;

    /// <summary>
    /// 그림을 앱·시스템 클립보드에 올린다. <paramref name="origin"/> = 그 그림이 프레임에서 있던 자리(모르면 null). 다음 붙여넣기가 이 그림이 되도록
    /// 타임라인 셀·효과 복사는 비운다.
    /// </summary>
    private void PutImageOnClipboard(PixelImage image, Point? origin)
    {
        _ctx.Clipboard = image;
        _copiedAt = origin is { } o ? (image, o) : null;
        _timeline.ForgetCopy();
        PutOnSystemClipboard(image);
    }

    /// <summary>프레임 화면 그림이면(캔버스 크기) 프레임 (0,0), 아니면 자리를 모름.</summary>
    private Point? FrameImageOrigin(PixelImage image) => _ctx.Project is { } p && image.Size == p.Size ? Point.Empty : null;

    /// <summary>클립보드를 거쳐 온 그림이 앱에서 복사한 그림과 같은지(PNG를 거치며 투명 픽셀의 색은 바뀔 수 있어 투명끼리는 같다고 봄).</summary>
    private static bool SamePicture(PixelImage a, PixelImage b)
    {
        if (a.Width != b.Width || a.Height != b.Height) return false;
        var pa = a.Pixels;
        var pb = b.Pixels;
        for (int i = 0; i < pa.Length; i++)
            if (pa[i] != pb[i] && (pa[i].A != 0 || pb[i].A != 0)) return false;
        return true;
    }

    /// <summary>시스템 클립보드 그림을 읽는다(PNG 풀기는 작업 스레드). 읽을 수 없으면 앱 내부 클립보드.</summary>
    private async Task<PixelImage?> ReadClipboardAsync()
    {
        if (_systemCopy is { } copying) await copying;
        if (Clipboard is { } cb)
        {
            try
            {
                if (await cb.TryGetValueAsync(ImageActions.PngClipboardFormat) is { Length: > 0 } bytes)
                    return await Task.Run(() =>
                    {
                        using var png = new MemoryStream(bytes, writable: false);
                        return PngIO.Load(png);
                    });
                using var bmp = await cb.TryGetBitmapAsync();
                if (bmp is not null)
                {
                    var ms = new MemoryStream();
                    bmp.Save(ms);
                    ms.Position = 0;
                    return await Task.Run(() =>
                    {
                        using (ms) return PngIO.Load(ms);
                    });
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // 읽을 수 없는 클립보드 내용이면 앱 내부 클립보드를 쓴다.
            }
        }
        return _ctx.Clipboard;
    }

    /// <summary>붙여넣기가 클립보드를 읽는 중(겹쳐 붙이지 않게).</summary>
    private bool _pasting;

    private async void Paste()
    {
        if (_pasting) return;
        // 타임라인에 포커스가 있으면 셀/프레임 대상
        if (_timeline.IsGridFocused && _timeline.PasteSelection()) { ShowMessage(MainStrings.Message_316); return; }
        // 마지막 복사가 레이어 통째면(그림을 복사하면 비워짐) 캔버스에서 붙여도 레이어로 — 다른 문서로 옮겨 붙일 때 타임라인을 다시 누르지 않아도 되게
        if (TimelineClipboard.Cels is { SourceLayers.Count: > 0 } && _timeline.PasteSelection()) { ShowMessage(MainStrings.Message_316); return; }
        if (_ctx.IsTilemapSelected)
        {
            // 타일맵: 복사한 칸 묶음이 붓에 들어 있으므로 붓으로 바꿔 찍게 한다.
            if (_ctx.TileStamp is null) { ShowMessage(UiStrings.Tile_SelectFirst); return; }
            _ctx.TileTool = TileTool.Brush;
            UpdateToolUi();
            ShowMessage(UiStrings.Tile_PasteMessage);
            return;
        }
        PixelImage? clip;
        _pasting = true;
        try { clip = await ReadClipboardAsync(); }
        finally { _pasting = false; }
        if (clip is null)
        {
            ShowMessage(MainStrings.Message_317);
            return;
        }
        if (!_ctx.CanEdit) { ShowMessage(MainStrings.Message_318); return; }
        // 끌어 옮길 수 있는 선택 도구(사각·원·자유)는 그대로 두고, 그 밖이면 사각 선택으로.
        if (_ctx.Tool is not (ToolKind.Select or ToolKind.EllipseSelect or ToolKind.Lasso)) _ctx.Tool = ToolKind.Select;
        _ctx.CommitFloating();
        _ctx.BeginSelectionEdit();
        // 앱에서 복사한 그림이면 복사한 자리(프레임 기준)에 — 선택이 있으면 선택 자리가 먼저.
        Point? copiedAt = _copiedAt is { } copied && SamePicture(copied.Image, clip) ? copied.Origin : null;
        _ctx.Selection.Paste(_ctx.EditImage!, clip, _canvas.PasteLocation(copiedAt));
        _ctx.NotifyPixels();
        ShowMessage(MainStrings.FormatMessage_385(width: clip.Width, height: clip.Height));
        _canvas.Focus();
    }

    /// <summary>
    /// 지우기 키: 캔버스에 포커스가 있거나, 캔버스에 선택이 있는 채 타임라인 표에 포커스가 있으면(프레임을 누른 뒤) 선택 내용만 지운다.
    /// 그 밖(선택 없는 타임라인 = 프레임·레이어·셀 지우기, 파일 목록 등)은 포커스된 컨트롤이 키를 받는다.
    /// </summary>
    private bool DeleteSelectionKey()
    {
        if (ReferenceEquals(FocusManager?.GetFocusedElement(), _canvas))
        {
            // 곡선 펜: 마우스가 올라간 고정점이 있으면 그 점을 뺀다.
            if (!_canvas.DeleteCurvePenAnchor()) DeleteSelection();
            return true;
        }
        if (!_timeline.IsGridFocused || !_ctx.Selection.HasSelection) return false;
        DeleteSelection();
        return true;
    }

    private void DeleteSelection()
    {
        if (_ctx.IsTilemapSelected) { _ctx.DeleteTileSelection(); return; }
        if (!_ctx.Selection.HasSelection || !_ctx.CanEdit) return;
        _ctx.BeginSelectionEdit();
        _ctx.Selection.Delete(_ctx.EditImage!);
        _ctx.NotifyPixels();
        _ctx.CommitFloating();
    }

    private void SelectAll()
    {
        if (_ctx.IsTilemapSelected) { SelectAllTiles(); return; }
        if (!EditorContext.IsSelectionTool(_ctx.Tool) && _ctx.Tool != ToolKind.Move) _ctx.Tool = ToolKind.Select;
        _ctx.CommitFloating();
        _ctx.Selection.SelectAll(_ctx.EditImageOrEmpty);
    }

    private void Deselect()
    {
        if (!_ctx.HasProject || _canvas.ClearPartSelection()) return;
        if (_ctx.IsTilemapSelected) { _ctx.TileSelection = null; return; }
        _ctx.CommitFloating();
        _ctx.Selection.Deselect(_ctx.EditImageOrEmpty);
    }

    /// <summary>선택이 있으면 선택 내용, 없으면 현재 셀을 뒤집는다.</summary>
    private void Flip(bool horizontal)
    {
        if (_ctx.IsTilemapSelected) { TurnTileStamp(horizontal ? TileTransform.FlipX : TileTransform.FlipY); return; }
        if (!_ctx.CanEdit) { ShowMessage(MainStrings.Message_319); return; }
        string displayLabel = horizontal ? MainStrings.Ui_320 : MainStrings.Ui_321;
        if (_ctx.Selection.HasSelection)
        {
            _ctx.BeginSelectionEdit();
            if (horizontal) _ctx.Selection.FlipHorizontal(_ctx.EditImage!);
            else _ctx.Selection.FlipVertical(_ctx.EditImage!);
            _ctx.NotifyPixels();
            ShowMessage(MainStrings.FormatMessage_386(label: displayLabel));
            return;
        }
        _ctx.CommitFloating();
        _ctx.BeginStroke();
        var img = _ctx.EditImage!;
        img.CopyFrom(horizontal ? ImageTransform.FlipHorizontal(img) : ImageTransform.FlipVertical(img));
        _ctx.NotifyPixels();
        _ctx.CommitStroke(displayLabel);
        ShowMessage(MainStrings.FormatMessage_387(label: displayLabel));
    }

    /// <summary>선택이 있으면 선택 내용, 없으면 캔버스 전체(모든 프레임)를 90° 회전.</summary>
    private void Rotate(bool clockwise)
    {
        if (_ctx.IsTilemapSelected)
        {
            // 붓 돌리기: 시계 방향 = 90°, 반대 = 270°(90° 세 번)
            TurnTileStamp(clockwise ? TileTransform.Rotate90 : TileTransform.Rotate90.Then(TileTransform.Rotate90).Then(TileTransform.Rotate90));
            return;
        }
        if (_ctx.Selection.HasSelection)
        {
            if (!_ctx.CanEdit) { ShowMessage(MainStrings.Message_322); return; }
            _ctx.BeginSelectionEdit();
            _ctx.Selection.Rotate90(_ctx.EditImage!, clockwise);
            _ctx.NotifyPixels();
            ShowMessage(MainStrings.Message_323);
            return;
        }
        _ctx.Structural(() => _ctx.Project!.RotateCanvas90(clockwise));
        _canvas.FitToWindow();
        ShowMessage(MainStrings.Message_324);
    }

    /// <summary>
    /// 지금 셀 변형(Ctrl+T, 파란 상자): 지금 셀 하나의 선택 영역(없으면 칠한 픽셀 전체)을 손잡이로 회전·크기·옮기기, Ctrl+손잡이 = 자유 변형,
    /// 우클릭 = 회전·뒤집기 메뉴, 우클릭 끌기 = 그림만 옮기기·여백. Enter 적용, Esc·Ctrl+Z 취소.
    /// </summary>
    private void BeginTransform()
    {
        if (_ctx.BeginTransform(wholeLayer: false) is { } error)
        {
            ShowMessage(error);
            return;
        }
        ShowMessage(MainStrings.Message_325);
        _canvas.Focus();
    }

    /// <summary>선택 영역(없으면 현재 셀 전체)의 불투명 픽셀 둘레에 기본색으로 1픽셀 외곽선.</summary>
    private void AddOutline(bool diagonal)
    {
        if (!_ctx.CanEdit) { ShowMessage(MainStrings.Message_326); return; }
        _ctx.CommitFloating();
        PixelMask region = _ctx.Selection.HasSelection ? _ctx.Selection.Region : new Rectangle(0, 0, _ctx.CanvasWidth, _ctx.CanvasHeight);
        _ctx.BeginStroke();
        int n = PixelOps.AddOutline(_ctx.EditImage!, region, _ctx.Primary, diagonal);
        _ctx.NotifyPixels();
        _ctx.CommitStroke(MainStrings.Edit_AddOutline);
        ShowMessage(n > 0 ? MainStrings.FormatMessage_388(n: n) : MainStrings.Message_NoOutlinePixels);
    }

    private void ReplaceColor()
    {
        if (!_ctx.CanEdit) { ShowMessage(MainStrings.Message_327); return; }
        _ctx.CommitFloating();
        var dlg = new ReplaceColorDialog(_ctx.Primary, _ctx.Secondary, _ctx.Selection.HasSelection);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        PixelMask? clip = dlg.SelectionOnly ? _ctx.Selection.Region : null;
        _ctx.BeginStroke();
        int n = Raster.ReplaceColor(_ctx.EditImage!, dlg.From, dlg.To, clip);
        _ctx.NotifyPixels();
        _ctx.CommitStroke(MainStrings.Edit_ReplaceColor);
        ShowMessage(MainStrings.FormatMessage_389(n: n));
    }

    /// <summary>편집 메뉴의 선 정리 항목(<see cref="UpdateLineArtItem"/>이 메뉴를 열 때 켜고 끔).</summary>
    private MenuItem _miLineArt = null!;

    /// <summary>선 정리 항목: 프로젝트가 있고 타일맵이 아니면, 지금 셀에 정리할 그림이 있을 때만 켜고 아니면 까닭을 풍선으로 보인다.</summary>
    private void UpdateLineArtItem()
    {
        if (!_ctx.HasProject || _ctx.IsTilemapSelected) return;
        var why = LineArtDialog.Blocker(_ctx);
        _miLineArt.IsEnabled = why is null;
        ToolTip.SetTip(_miLineArt, why);
        ToolTip.SetShowOnDisabled(_miLineArt, true);
    }

    /// <summary>선 정리(<see cref="LineArtDialog"/>): 지금 레이어의 지금 셀(선택 영역이 있으면 그 안, 창에서 고르면 모든 프레임)의 선을 1px로 다듬는다.</summary>
    private void CleanUpLines()
    {
        if (LineArtDialog.Run(_ctx, this) is { } message) ShowMessage(message);
    }

    /// <summary>편집 메뉴의 뼈 심기 항목(메뉴를 열 때 켜고 끔 — 선 정리와 같음).</summary>
    private MenuItem _miRig = null!;

    private void UpdateRigItem()
    {
        if (!_ctx.HasProject) return;
        // 타일맵·3D 레이어에서는 픽셀 전용 메뉴가 따로 흐려진다
        if (_ctx.IsTilemapSelected || _ctx.IsModelSelected)
        {
            ToolTip.SetTip(_miRig, null);
            return;
        }
        var why = SpriteRigDialog.Blocker(_ctx);
        _miRig.IsEnabled = why is null;
        ToolTip.SetTip(_miRig, why);
        ToolTip.SetShowOnDisabled(_miRig, true);
    }

    /// <summary>뼈 심어 움직이기(<see cref="SpriteRigDialog"/>): 지금 그림으로 만든 동작을 idle·walk·run 태그(플레이 테스트가 찾는 이름)가 달린 새 문서 탭으로 연다.</summary>
    private void RigAndWalk()
    {
        var made = SpriteRigDialog.Run(_ctx, this, out string? message);
        if (made is null)
        {
            if (message is not null) ShowMessage(message);
            return;
        }
        var sheet = SpriteWalk.Join(made);
        OpenMadeDocument(SpriteProject.FromFrames(sheet.Images, sheet.DurationsMs, null, sheet.Tags));
        ShowMessage(SpriteRigDialog.DoneMessage(made));
    }

    /// <summary>만든 문서를 저장하지 않은 새 탭으로 열고 그리기 탭을 보인다.</summary>
    private void OpenMadeDocument(SpriteProject doc)
    {
        OpenInNewTab(new OpenDocument(doc, null));
        doc.IsDirty = true;
        ShowWorkspace(Workspace.Draw);
    }

    void Ai.IAiHost.OpenDocument(SpriteProject project, string? title)
    {
        project.TempTitle = title;
        OpenMadeDocument(project);
        ShowMessage(UiStrings.FormatRig_Done(frames: project.Frames.Count));
    }

    /// <summary>현재 레이어의 스킨을 앞뒤로 바꾼다(실행취소 기록 없음).</summary>
    private void StepSkin(int delta)
    {
        if (_ctx.CurrentLayerObject is not { IsTilemap: false } layer)
        {
            ShowMessage(MainStrings.Message_328);
            return;
        }
        if (_ctx.StepSkin(layer, delta)) ShowMessage(MainStrings.FormatMessage_390(name: layer.Name, name2: layer.ActiveSkin!.Name));
        else ShowMessage(MainStrings.FormatMessage_391(name: layer.Name));
    }

    /// <summary>현재 프레임 그림(시트)을 격자/자동으로 나눠 칸마다 프레임 하나인 프로젝트로 바꾼다.</summary>
    private void SplitIntoFrames()
    {
        var p = _ctx.Project!;
        _ctx.CommitFloating();
        var image = p.Flatten(_ctx.CurrentFrame);
        var dlg = new SplitFramesDialog(image, 16, 16);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var rects = dlg.Rects;
        if (p.Frames.Count > 1 && Ui.Ask(this,
                MainStrings.FormatMessage_392(count: p.Frames.Count, count2: rects.Count),
                MainStrings.Ui_331, MessageButtons.OKCancel, MessageIcon.Warning) != DialogResult.OK) return;
        var doc = new Document(image);
        doc.Sprite.CopyFrom(p.Sprite);
        doc.Sprite.Mode = SpriteMode.Multiple;
        doc.Slices.AddRange(Chickxel.Core.Slicing.NamingRules.CreateSlices(rects,
            new Chickxel.Core.Slicing.NamingOptions { BaseName = p.BaseName }, p.Sprite.DefaultPivot));
        var split = ProjectImport.FromDocument(doc);
        split.Export.CopyFrom(p.Export);
        split.ExportedFiles = p.ExportedFiles;
        split.Path = p.Path;
        split.History.Clear();
        split.Timelapse.CopyFrom(p.Timelapse);
        split.IsDirty = true;
        if (CurrentDoc is { } current) ReplaceProject(current, split, keepView: false);
        ShowMessage(MainStrings.FormatMessage_393(count: split.Frames.Count, width: split.Width, height: split.Height));
    }

    /// <summary>
    /// 캔버스 크기 모드(Ctrl+Alt+C): 캔버스 손잡이와 도구 설정 숫자로 새 크기, 그림 자리·크기를 정한다. Enter·확인 = 적용, Esc·Ctrl+Z = 취소.
    /// 부위 화면이면 그 부위 크기를 바꾼다(같은 손잡이·숫자, 모든 프레임·스킨).
    /// </summary>
    private void BeginCanvasResize()
    {
        if (_ctx.BeginCanvasResize() is { } error)
        {
            ShowMessage(error);
            return;
        }
        ShowMessage(_ctx.CanvasResizeIsPart ? UiStrings.CanvasResize_PartBegin : MainStrings.Message_332);
        _canvas.Focus();
    }

    /// <summary>
    /// 레이어 전체 변형(Alt+Shift+C, 주황 상자): 지금 레이어의 모든 프레임(부위는 모든 스킨)을 같은 손잡이로 바꾼다 — 선택 영역이 있으면 그 자리만, 회전은 프레임마다
    /// 그 프레임의 피벗을 중심으로. 같은 레이어의 다른 프레임으로 가도 이어지고 다른 레이어를 고르면 취소된다. Enter·확인 = 적용, Esc·Ctrl+Z = 취소.
    /// </summary>
    private void BeginLayerTransform()
    {
        if (_ctx.BeginTransform(wholeLayer: true) is { } error)
        {
            ShowMessage(error);
            return;
        }
        ShowMessage(MainStrings.Message_LayerTransform);
        _canvas.Focus();
    }

    // ───────────── AI 채팅(Claude·Codex, AI 도구 호스트) ─────────────

    /// <summary>시작 중인 MCP 서버(끝나면 서버 또는 실패 까닭 — 실패하면 비워 다음에 다시 시도).</summary>
    private Task<(Ai.McpServer? Server, Exception? Error)>? _mcpStart;

    /// <summary>
    /// MCP 서버를 작업 스레드에서 시작한다(여러 번 불러도 한 번). HttpListener의 주소 등록(<c>http://127.0.0.1:포트/</c>)이 macOS에서 이 컴퓨터 이름을 찾느라
    /// 몇 초(측정: 5초) 걸릴 수 있어 UI 스레드에서 하지 않는다.
    /// </summary>
    private Task<(Ai.McpServer? Server, Exception? Error)> StartMcp()
    {
        if (_mcpStart is { } running) return running;
        var server = new Ai.McpServer(new Ai.PixelTools(this));
        return _mcpStart = Task.Run<(Ai.McpServer?, Exception?)>(() =>
        {
            try
            {
                server.Start();
                return (server, null);
            }
            catch (Exception ex) when (ex is System.Net.HttpListenerException or System.Net.Sockets.SocketException or InvalidOperationException)
            {
                server.Dispose();
                return (null, ex);
            }
        });
    }

    /// <summary>시작을 마친 MCP 서버를 쓰기 시작한다(이미 있으면 그대로). 실패했으면 알리고 다음에 다시 시도하게 비운다.</summary>
    private bool AdoptMcp((Ai.McpServer? Server, Exception? Error) started, Visual owner)
    {
        if (_mcp is not null) return true;
        if (started.Server is not { } server)
        {
            _mcpStart = null;
            Ui.Error(owner, MainStrings.FormatMessage_394(message: started.Error?.Message ?? ""));
            return false;
        }
        server.ExternalToolCalled += name => ShowExternalActivity(name);
        server.SetChatTools(Ai.McpToolAccess.From(_settings.AiChatAssist));
        _mcp = server;
        return true;
    }

    /// <summary>
    /// 외부 AI 연결(<see cref="AppSettings.AiExternalMcp"/>)을 설정에 맞춘다: 켜져 있으면 MCP 서버를 시작해 잠금 파일을 쓰고(허락한 도구도 맞춤),
    /// 꺼져 있으면 외부 토큰을 버리고 파일을 지운다. 켜지 못하면 알리고 설정을 끈다. 상태 표시줄 표시도 따라간다.
    /// </summary>
    private async Task ApplyExternalMcpAsync()
    {
        // 서버 시작을 기다리는 동안 다시 부르면(설정 변경) 뒤의 적용만 결과를 쓴다.
        int version = ++_externalApplyVersion;
        var server = _settings.AiExternalMcp ? await EnsureAiServerAsync(this) : null;
        if (version != _externalApplyVersion) return;
        if (!_settings.AiExternalMcp)
            _mcp?.SetExternal(null);
        else if (server is not null)
        {
            try
            {
                _mcp!.SetExternal(Ai.McpToolAccess.From(_settings.AiExternalAssist), Ai.AiCli.ExternalInstructions(_settings));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _mcp!.SetExternal(null);
                _settings.AiExternalMcp = false;
                Ui.Error(this, UiStrings.FormatExternalMcp_StartFailed(message: ex.Message));
            }
        }
        else _settings.AiExternalMcp = false;
        _stExternal.IsVisible = _mcp?.ExternalEnabled == true;
        ShowExternalActivity(null);
    }

    /// <summary>마지막 <see cref="ApplyExternalMcpAsync"/> 차례(먼저 시작한 적용이 늦게 끝나 설정을 되돌리지 않게).</summary>
    private int _externalApplyVersion;

    /// <summary>기다리지 않고 외부 AI 연결을 적용한다(시작할 때 — 예외는 CrashGuard로).</summary>
    private async void ApplyExternalMcpInBackground() => await ApplyExternalMcpAsync();

    /// <summary>외부 AI 연결 창(AI 메뉴): 확인하면 허락·도구·그리기 프롬프트 설정을 넣고 바로 적용해 저장한다.</summary>
    private async void ShowExternalAi()
    {
        var dlg = new Ai.ExternalAiDialog(_settings);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _settings.AiExternalMcp = dlg.ExternalMcp;
        _settings.AiExternalAssist = dlg.Assist;
        _settings.AiGuideTexts = dlg.GuideTexts;
        await ApplyExternalMcpAsync();
        SaveSettings();
    }

    /// <summary>상태 표시줄의 외부 AI 연결 표시: 도구 이름이 있으면 강조색으로 "외부 AI: 도구"를 잠깐 보이고, null이면 평소(흐린 "외부 AI").</summary>
    private void ShowExternalActivity(string? tool)
    {
        _externalIdle.Stop();
        var brush = tool is null ? AppTheme.DimTextBrush : AppTheme.AccentBrush;
        _stExternalIcon.Foreground = brush;
        _stExternalText.Foreground = brush;
        _stExternalText.Text = tool is null ? UiStrings.ExternalMcp_Status : UiStrings.FormatExternalMcp_StatusTool(tool: tool);
        if (tool is not null) _externalIdle.Start();
    }

    /// <summary>AI 상태 창을 여는 중(MCP 시작을 기다리는 동안 겹쳐 열지 않게).</summary>
    private bool _aiStatusOpening;

    /// <summary>AI 상태 창을 기다리지 않고 연다(메뉴·환경 설정 단추).</summary>
    private async void OpenAiStatus(Window owner) => await ShowAiStatusAsync(owner);

    /// <summary>AI 설치·버전·로그인·MCP 연결 상태 창을 연다. 채팅 진입이면 확인 단추가 채팅을 이어 열겠다고 표시한다.</summary>
    private async Task<DialogResult> ShowAiStatusAsync(Window owner, bool continueToAi = false)
    {
        if (_aiStatusOpening) return DialogResult.Cancel;
        _aiStatusOpening = true;
        try
        {
            if (await EnsureAiServerAsync(owner) is null || !owner.IsVisible) return DialogResult.Cancel;
            var result = new Ai.AiStatusDialog(_mcp!, _settings, continueToAi).ShowDialog(owner);
            SaveSettings();
            return result;
        }
        finally { _aiStatusOpening = false; }
    }

    /// <summary>AI 채팅 창을 연다(이미 열려 있으면 앞으로). 첫 사용·앱/CLI 변경 뒤에는 상태 점검 창을 먼저 보인다.</summary>
    private async void ToggleChat() => await OpenChatAsync();

    /// <summary>여는 중인 채팅 창(MCP 시작·상태 점검을 기다리는 동안 다시 부르면 같은 작업을 기다림).</summary>
    private Task<Ai.ChatWindow?>? _chatOpening;

    /// <summary>AI 채팅 창을 열어(이미 열려 있으면 앞으로) 돌려준다. 열지 못하면(MCP 실패·상태 점검 취소) null.</summary>
    private Task<Ai.ChatWindow?> OpenChatAsync()
    {
        if (_chat is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            if (_settings.ChatCenterOnOpen) open.CenterOn(this);
            open.Activate();
            return Task.FromResult<Ai.ChatWindow?>(open);
        }
        if (_chatOpening is { IsCompleted: false } pending) return pending;
        return _chatOpening = CreateChatAsync();
    }

    private async Task<Ai.ChatWindow?> CreateChatAsync()
    {
        if (await EnsureAiServerAsync(this) is null) return null;
        if (Ai.AiStatusProbe.ShouldShow(_settings) && await ShowAiStatusAsync(this, continueToAi: true) != DialogResult.OK) return null;
        if (_chat is { } open) return open;
        if (_mcp is null) return null;
        var chat = new Ai.ChatWindow(_ctx, _mcp, _settings);
        chat.Closed += (_, _) => { if (ReferenceEquals(_chat, chat)) _chat = null; };
        _chat = chat;
        chat.Show(this);
        return chat;
    }

    /// <summary>
    /// 효과 만들기의 AI 칸이 쓰는 편집기 MCP 서버(처음이면 백그라운드에서 만들어 시작 — 기다리는 동안 칸은 준비 중 표시). 시작하지 못하면 <paramref name="owner"/>에 알리고 null.
    /// </summary>
    internal async Task<Ai.McpServer?> EnsureAiServerAsync(Visual owner)
    {
        if (_mcp is not null) return _mcp;
        var started = await StartMcp();
        return AdoptMcp(started, owner) ? _mcp : null;
    }

    /// <summary>AI 채팅 창을 그 AI의 확인·로그인 화면으로 연다(도구 AI 칸에서 CLI 설치·로그인을 하러 갈 때 — 로그인하면 그 AI로 대화).</summary>
    internal async void ShowAiChat(Ai.AiProvider provider)
    {
        if (await OpenChatAsync() is { } chat) chat.ShowLogin(provider);
    }

    /// <summary>AI 참고 자료 창을 연다(이미 열려 있으면 앞으로). 자료 폴더를 열 수 없으면 알린다.</summary>
    private void ShowReferences()
    {
        if (_refsWindow is { } open)
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        Chickxel.Core.References.ReferenceLibrary lib;
        try { lib = ((Ai.IAiHost)this).References; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, UiStrings.FormatRefs_OpenFailed(folder: AppReferences.FolderOf(_settings), message: ex.Message));
            return;
        }
        var window = new ReferenceManagerWindow(lib, _ctx, CaptionWithAi);
        window.Closed += (_, _) => { if (ReferenceEquals(_refsWindow, window)) _refsWindow = null; };
        _refsWindow = window;
        window.Show(this);
    }

    /// <summary>"AI로 설명 붙이기": 채팅 창을 열고 보이는 탭의 입력란에 부탁을 넣는다(보내지는 않음).</summary>
    private async void CaptionWithAi(string request)
    {
        if (await OpenChatAsync() is { } chat) chat.PrefillInput(request);
    }

    /// <summary>앱을 닫을 때: 채팅이 열려 있었는지 기억하고 AI 프로세스·MCP 서버를 끝낸다.</summary>
    private void ShutdownChat()
    {
        _settings.ChatOpen = _chat is not null;
        if (_chat is { } chat)
        {
            _chat = null;
            chat.Shutdown();
            chat.Close();
        }
        _mcp?.Dispose();
        _mcp = null;
        // 미리 켜 두었지만 쓰지 않은 서버(StartMcp)도 닫는다
        if (_mcpStart is { IsCompletedSuccessfully: true } started) started.Result.Server?.Dispose();
        _mcpStart = null;
    }

    EditorContext Ai.IAiHost.Context => _ctx;

    string? Ai.IAiHost.CurrentFolder => _browser.CurrentFolder ?? _browser.RootFolder;

    string? Ai.IAiHost.RootFolder => _browser.RootFolder;

    IReadOnlyList<Color32> Ai.IAiHost.Palette => _colors.ActivePalette;

    void Ai.IAiHost.SetPalette(IReadOnlyList<Color32> colors) => _colors.SetActivePalette(colors);

    bool Ai.IAiHost.CreateProject(int width, int height, string? fileName, string? title, Color32? background, out string message)
    {
        if (width < 1 || height < 1 || width > PixelImage.MaxSize || height > PixelImage.MaxSize)
        {
            message = MainStrings.FormatMessage_395(maxSize: PixelImage.MaxSize, width: width, height: height);
            return false;
        }
        string? path = null;
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            var folder = _browser.CurrentFolder ?? _browser.RootFolder;
            if (folder is null)
            {
                message = MainStrings.Message_333;
                return false;
            }
            var name = Path.GetFileName(fileName.Trim());
            if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                message = MainStrings.FormatMessage_396(fileName: fileName);
                return false;
            }
            if (!SpriteProject.IsProjectFile(name)) name += SpriteProject.FileExtension;
            path = Path.Combine(folder, name);
            if (File.Exists(path))
            {
                message = MainStrings.FormatMessage_397(path: path);
                return false;
            }
        }
        var p = BuildProject(width, height, background);
        // 파일 없이 만들면 임시 제목(탭에 보이고, 저장할 때 파일 이름으로 제안)
        if (path is null) p.TempTitle = title;
        OpenInNewTab(new OpenDocument(p, null));
        if (path is null)
        {
            p.IsDirty = true;
            message = p.TempTitle is { } t
                ? MainStrings.FormatAi_NewProjectTitled(title: t, width: width, height: height)
                : MainStrings.FormatMessage_398(width: width, height: height);
            ShowMessage(message);
            return true;
        }
        if (!SaveTo(path, interactive: false, out var saveMessage))
        {
            message = MainStrings.FormatMessage_399(saveMessage: saveMessage);
            return true;
        }
        _browser.RefreshFile(path);
        _browser.SelectFile(path);
        message = MainStrings.FormatMessage_400(width: width, height: height, path: path);
        return true;
    }

    bool Ai.IAiHost.SetDocumentTitle(string? title, out string message)
    {
        if (CurrentDoc is not { } doc)
        {
            message = MainStrings.Message_334;
            return false;
        }
        if (!doc.CanHaveTempTitle)
        {
            message = doc.IsDetached ? MainStrings.Ai_TempTitle_Detached : MainStrings.FormatAi_TempTitle_HasFile(name: doc.Project.DisplayName);
            return false;
        }
        doc.Project.TempTitle = title;
        message = doc.Project.TempTitle is { } t ? MainStrings.FormatAi_TempTitle_Set(title: t) : MainStrings.Ai_TempTitle_Cleared;
        return true;
    }

    bool Ai.IAiHost.SaveProject(out string message)
    {
        if (_ctx.Project is not { } p)
        {
            message = MainStrings.Message_334;
            return false;
        }
        if (p.Path is null)
        {
            message = MainStrings.Message_335;
            return false;
        }
        return SaveTo(p.Path, interactive: false, out message);
    }

    bool Ai.IAiHost.OpenFile(string path, out string message) => OpenFile(path, interactive: false, out message);

    Chickxel.Core.References.ReferenceLibrary Ai.IAiHost.References => _refs ??= AppReferences.Open(_settings);

    AppSettings Ai.IAiHost.Settings => _settings;
}
