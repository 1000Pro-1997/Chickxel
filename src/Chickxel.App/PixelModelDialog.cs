using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App;

/// <summary>
/// 픽셀로 3D 만들기: 정면을 그리면 왼쪽·오른쪽·위에서 드러나는 면마다 캔버스가 생기고(<see cref="PixelModel"/>), 그 면들을 그리면 3D 덩어리가 되어
/// 오른쪽 미리보기(3D 모델 가져오기와 같은 고리·축·빛 손잡이)에서 돌려 볼 수 있다. 그리기는 메인 편집기와 같은 캔버스(<see cref="PixelCanvas"/>)와
/// 색 패널(<see cref="ColorPanel"/>)로 한다 — 창만의 편집 상태(<see cref="EditorContext"/>)에 고른 캔버스 하나를 작은 프로젝트로 열어
/// (옆면·윗면이면 아래에 흐린 자동 모양, 위에 면이 지나지 않는 줄을 가린 잠긴 레이어) 그린 것을 모델로 옮긴다.
/// '3D로 그리기'로 닫으면 부른 쪽이 3D 모델 가져오기 창으로 넘긴다. 창을 어떻게 닫든 그린 것은 <see cref="Model"/>에 남는다.
/// </summary>
public sealed partial class PixelModelDialog : DialogBase, IWorkspaceUndo
{
    /// <summary>흐린 자동 모양 레이어·가린 줄 레이어의 불투명도.</summary>
    private const byte GuideOpacity = 90, BlockedOpacity = 170;
    private static readonly Color32 BlockedColor = new(16, 16, 20);

    private PixelModel _model;
    /// <summary>지금 캔버스: −1 = 정면, 0 이상 = <see cref="PixelModel.Faces"/> 안 번호.</summary>
    private int _selected = -1;
    /// <summary>'문서 그림을 정면으로'가 고를 열린 문서들(문서 기능이 없으면 null — 단추를 숨김).</summary>
    private readonly Func<IReadOnlyList<DocumentFront>>? _documents;
    /// <summary>메인 창과 같은 캔버스 단축키(도구·브러시 크기 등 — 키, 이 편집 상태, 쓸 수 있는 도구 → 처리했는지). null이면 없음.</summary>
    private readonly Func<KeyEventArgs, EditorContext, Func<ToolKind, bool>, bool>? _canvasKeys;
    private readonly ListBox _list;
    private readonly EditorContext _ctx = new();
    private readonly PixelCanvas _canvas;
    private readonly ColorPanel _colors;
    private readonly FrontSpotView _guide = new() { Width = 214, Height = 150 };
    /// <summary>캔버스 전개도(목록 대신 보기 — 누르면 그 캔버스를 고름).</summary>
    private readonly FaceNetView _net = new() { Height = 260 };
    /// <summary>전개도에서 가리킨 캔버스(−1 = 정면, null = 없음) — 3D 미리보기에 그 면 테두리.</summary>
    private int? _netHover;
    /// <summary>몫(맡는 칸) 창을 연 캔버스(−1 = 정면, null = 닫힘) — 열려 있는 동안 3D 미리보기에 나누는 곳을 그린다.</summary>
    private int? _shareDivider;
    /// <summary>캔버스를 전개도로 보는지(앱을 끌 때까지 다음 창도 그대로).</summary>
    private static bool s_showNet;
    private readonly GroupBox _guideBox;
    private readonly ModelImportDialog.ModelPreview _preview;
    /// <summary>정면 가로 × 세로(사슬 = 비율 고정, 공용 <see cref="SizeField"/>).</summary>
    private readonly SizeField _size;
    private readonly NumericUpDown _depth;
    private readonly ComboBox _shape;
    /// <summary>고른 캔버스의 벡터 모양 목록(원 도형·곡선 펜으로 그린 선 — 고르면 캔버스에 노랗게, 줄마다 지우기).</summary>
    private readonly ListBox _guideList;
    private readonly TextBlock _guidesEmpty;
    /// <summary>캔버스 제목 옆 정보박스(그 캔버스 설명 · 캔버스 크기 단축키).</summary>
    private readonly InfoBadge _canvasInfo;
    /// <summary>목록에서 고른 벡터 모양(없으면 −1).</summary>
    private int _selectedGuide = -1;
    /// <summary>이번 그리기에서 벡터 모양을 더했다(그림이 그대로여도 실행 취소 한 단계로).</summary>
    private bool _guideAdded;
    /// <summary>생략한 면의 최대 두께(0 = 깊이 전체).</summary>
    private readonly NumericUpDown _autoDepth;
    /// <summary>캔버스에서 마우스가 가리키는 칸(캔버스 좌표, 밖이면 null)과 미리보기 그림을 그린 설정·맞춤 범위 — 3D에 노란 상자로 보인다.</summary>
    private Point? _hoverCell;
    private (ModelRenderSettings Settings, ModelBounds Fit)? _shown;
    private readonly TextBlock _canvasTitle, _summary;
    private readonly Button _autoFill, _clear, _undo, _redo, _spin;
    /// <summary>'색만 칠하기': 켜면 칠해도 모양이 그대로인 곳(파란 테두리 안)만 칠해진다(그 영역을 선택으로 둠).</summary>
    private readonly ToggleButton _colorOnly;
    /// <summary>'면 표시': 켜면(처음엔 켜짐) 목록에서 고른 면의 3D 테두리를 미리보기에 보인다.</summary>
    private readonly ToggleButton _faceOutline;
    /// <summary>'3D 원본': 켜면 미리보기를 픽셀로 다듬기 전의 부드러운 3D 모습으로 본다(같은 각도·빛 — 만드는 그림은 그대로 픽셀).</summary>
    private readonly ToggleButton _smoothView;
    /// <summary>3D 미리보기 칸 한 변(DIP).</summary>
    private const int PreviewSide = 330;
    /// <summary>캔버스 옆 작은 도구 막대(메인 도구 막대와 같은 칸 — 글씨·피벗·9-slice는 뺌).</summary>
    private readonly List<ToolSlotButton> _toolSlots = [];
    private readonly ToolOptionsPanel _toolOptions;
    /// <summary>도구 설정 테두리(3D 도형 도구를 켜면 숨고 도형 설정이 그 자리에 보임).</summary>
    private readonly Border _toolOptionsHost;
    /// <summary>캔버스 크기 모드(Ctrl+Alt+C)에서 원래 그림이 놓일 자리(새 캔버스 좌표) — 적용할 때 옆면·윗면을 같이 옮기려고.</summary>
    private Rectangle _resizeImage;
    private readonly PixelModelHistory _history = new();
    /// <summary>마지막으로 확정한 모델 사본(캔버스에서 그린 것이 확정되면 그 전 상태로 실행 취소 목록에 들어감).</summary>
    private PixelModel _committed;
    /// <summary>캔버스에 연 프로젝트와 그리는 레이어·자동 모양 레이어 번호(정면이면 자동 모양 레이어 없음 = −1).</summary>
    private SpriteProject? _project;
    private int _drawLayer, _guideLayer = -1;
    /// <summary>미리보기를 만든 때의 모델 사본과 그 덩어리(흐린 자동 모양도 이것으로).</summary>
    private (PixelModel Model, PixelModelSolid Solid)? _built;
    /// <summary>모델을 고친 판 번호(<see cref="ScheduleBuild"/>마다 늘어남)와 <see cref="_built"/>를 만든 판 번호 — 같으면 _built가 지금 모델 그대로.</summary>
    private int _modelVersion, _builtVersion = -1;
    /// <summary>고른 면의 3D 테두리(<see cref="PixelModel.FaceOutline"/>)와 그것을 만든 덩어리·면 — 마우스가 움직일 때마다 다시 세지 않으려고.</summary>
    private (PixelModelSolid Solid, PixelModelFace Face, IReadOnlyList<(System.Numerics.Vector3 A, System.Numerics.Vector3 B, int Group)> Lines)? _outline;
    /// <summary>그리지 않은(자동) 면을 열었을 때 그리는 레이어에 칠해 둔 자동 모양 — 그대로면 면은 자동, 고치면 null(그 그림이 면의 그림). 정면·그린 면이면 null.</summary>
    private PixelImage? _autoGhost;
    private PosedMesh? _mesh;
    private ModelBounds _fit;
    private bool _building, _buildAgain, _rendering, _renderAgain, _syncing;
    /// <summary>캔버스 크기 모드를 적용해 모델에 옮기기를 기다리는 중(그 사이 캔버스 그림을 모델로 읽지 않음 — 옆면이 두 번 밀리지 않게).</summary>
    private bool _resizePending;
    private double _yaw = 30, _pitch = 20, _roll;
    /// <summary>빛 자리(3D 모델 가져오기와 같음): 원기둥 위 앞뒤 막대 자리(0 = 앞 끝 ~ 180 = 뒤 끝)와 노란 원 안 비율·방향(라디안).</summary>
    private double _lightPlane = 45, _lightFraction = 1, _lightTurn = Math.PI / 2;
    private double _lightYaw, _lightPitch;
    private bool _lightBack;
    private readonly DispatcherTimer _spinTimer;
    /// <summary>미리보기의 픽셀 다듬기·외곽선(3D 모델 가져오기와 같은 설정 — '3D로 그리기'로 넘기면 가져오기 창도 이 값으로 시작).</summary>
    private readonly ComboBox _smooth, _outlineObjects, _outlineColorMode, _lightMode;
    private readonly NumericUpDown _colorCount, _crease, _colorEdge, _outlineWidth, _darken;
    private readonly CheckBox _hardAlpha, _outer, _outside, _inner, _creaseOn, _colorEdgeOn;
    private readonly Button _outlineColor;
    private Color32 _outlineColorValue;
    /// <summary>지난번 창의 다듬기·외곽선(앱을 끌 때까지 다음 창의 처음 값).</summary>
    private static ModelRenderSettings s_lastLook = new() { Supersample = 1, OutlineOuter = true };
    /// <summary>가장자리 다듬기 단계(콤보 순서) — 3D 모델 가져오기와 같음.</summary>
    private static readonly int[] SmoothLevels = [1, 2, 4, 8];

    /// <param name="model">그릴 모델(창이 고쳐 쓴다 — 닫은 뒤 <see cref="Model"/>).</param>
    /// <param name="primary">처음 기본색.</param>
    /// <param name="recentColors">처음 최근 색.</param>
    /// <param name="palettes">처음 색 패널 팔레트(메인과 같은 것).</param>
    /// <param name="pickerMode">색 고르기 방식.</param>
    /// <param name="toolKeyText">도구 단축키 표기(도구 막대 풍선).</param>
    /// <param name="documents">'문서 그림을 정면으로'가 고를 열린 문서 탭들(null이면 단추를 숨김).</param>
    /// <param name="canvasKeys">메인 창과 같은 캔버스 단축키를 이 편집 상태에 적용(<c>MainForm.RunCanvasShortcut</c>).</param>
    /// <param name="exportPixels">'픽셀로 내보내기': 지금 미리보기 그림을 새 문서로 연다(null이면 단추 없음 — 튜토리얼 연습 등).</param>
    /// <param name="addLayer">'레이어로 넣기': 지금 모델을 문서의 3D 오브젝트 레이어로 넣는다(null이면 단추 없음).</param>
    public PixelModelDialog(PixelModel model, Color32 primary, IEnumerable<Color32> recentColors, IEnumerable<NamedPalette> palettes,
        ColorPickerMode pickerMode, Func<ToolKind, string> toolKeyText, Func<IReadOnlyList<DocumentFront>>? documents,
        Func<KeyEventArgs, EditorContext, Func<ToolKind, bool>, bool>? canvasKeys = null, Action<PixelModelDialog>? exportPixels = null,
        Action<PixelModelDialog>? addLayer = null)
        : base(UiStrings.PixelModel_Title, UiStrings.PixelModel_Render)
    {
        _model = model;
        _committed = model.Clone();
        _documents = documents;
        _canvasKeys = canvasKeys;
        CancelButtonControl.Content = UiStrings.S_Ui_CloseOnly_11312F9A81;
        // 창 크기를 바꿀 수 있다(최대화 포함) — 캔버스 칸이 남는 자리를 채운다.
        CanResize = true;
        SizeToContent = SizeToContent.Manual;
        Width = 1500;
        Height = 880;
        MinWidth = 1250;
        MinHeight = 660;

        // ── 왼쪽: 캔버스 목록 · 정면에서 이 면 · 크기 · 생략한 면 ──
        _list = new ListBox { Height = 230, Width = 214 };
        _list.SelectionChanged += (_, _) =>
        {
            if (_syncing || _list.SelectedItem is not ListBoxItem { Tag: int index }) return;
            _selected = index;
            ShowCanvas();
        };
        // 목록 ↔ 전개도: 전개도의 캔버스를 누르면 목록에서 고른 것과 같다
        _net.Picked += SelectFace;
        // 전개도에서 가리킨 면은 3D 미리보기에도 테두리로
        _net.MarksFor = NetMarks;
        _net.Hovered += index =>
        {
            _netHover = index;
            UpdateHighlight();
        };
        var netToggle = new ToggleButton { Content = Ui.IconLabel(VectorIcon.Cube, UiStrings.PixelModel_Net), IsChecked = s_showNet }.Tip(UiStrings.PixelModel_NetTip);
        _list.IsVisible = !s_showNet;
        _net.IsVisible = s_showNet;
        netToggle.IsCheckedChanged += (_, _) =>
        {
            s_showNet = netToggle.IsChecked == true;
            _list.IsVisible = !s_showNet;
            _net.IsVisible = s_showNet;
            UpdateNet();
        };
        _size = new SizeField(1, PixelModel.MaxSize, model.Width, model.Height, 60, unit: null);
        _depth = Ui.Num(1, PixelModel.MaxSize, model.Depth, 60).Presets(4, 8, 12, 16, 24, 32).Tip(UiStrings.PixelModel_DepthTip);
        _size.Changed += (_, _) => Resize();
        _depth.ValueChanged += (_, _) =>
        {
            if (_syncing || (int)_depth.NumValue() == _model.Depth) return;
            PushUndo();
            _model.SetDepth((int)_depth.NumValue());
            ModelEdited(listChanged: false);
        };
        // 순서 = PixelModelShape 값 순서
        _shape = Ui.Combo(180, UiStrings.PixelModel_ShapeAuto, UiStrings.PixelModel_ShapeStraight, UiStrings.PixelModel_ShapeRound);
        _shape.SelectionChanged += (_, _) =>
        {
            if (_syncing || (PixelModelShape)Math.Max(0, _shape.SelectedIndex) == _model.Shape) return;
            PushUndo();
            _model.Shape = (PixelModelShape)Math.Max(0, _shape.SelectedIndex);
            ModelEdited(listChanged: false, refreshCanvas: false);
        };
        _autoDepth = Ui.Num(0, PixelModel.MaxSize, model.AutoDepth, 60).ZeroIsUnlimited(0, 2, 4, 6, 8, 12, 16).Tip(UiStrings.PixelModel_AutoDepthTip);
        _autoDepth.ValueChanged += (_, _) =>
        {
            if (_syncing || (int)_autoDepth.NumValue() == _model.AutoDepth) return;
            PushUndo();
            _model.AutoDepth = (int)_autoDepth.NumValue();
            ModelEdited(listChanged: false, refreshCanvas: false);
        };

        Grid Rows(params (string Label, Control Content)[] rows)
        {
            var grid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = "label" }, new ColumnDefinition(GridLength.Star) } };
            foreach (var (label, content) in rows)
            {
                int row = grid.RowDefinitions.Count;
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var l = Ui.Label(label);
                l.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(l, row);
                Grid.SetRow(content, row);
                Grid.SetColumn(content, 1);
                content.HorizontalAlignment = HorizontalAlignment.Left;
                grid.Children.Add(l);
                grid.Children.Add(content);
            }
            return grid;
        }
        _guideBox = Ui.Group(UiStrings.PixelModel_GuideTitle, _guide);
        var left = new StackPanel
        {
            Spacing = 2,
            Margin = new Thickness(6, 4, 6, 4),
            Children =
            {
                BuildCanvasesGroup(new StackPanel
                {
                    Spacing = 2,
                    Children = { Ui.Row(Ui.Label(UiStrings.PixelModel_CanvasesLead), Ui.InfoBadge(UiStrings.PixelModel_CanvasesInfo), netToggle), _list, _net },
                }),
                _guideBox,
                Ui.Group(UiStrings.PixelModel_GroupSize, Rows(
                    (UiStrings.PixelModel_FrontSize, _size),
                    (UiStrings.PixelModel_Depth, _depth))),
                Ui.Group(UiStrings.PixelModel_GroupAuto, new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        Ui.Row(_shape, Ui.InfoBadge(UiStrings.PixelModel_ShapeInfo)),
                        Ui.Row(Ui.Label(UiStrings.PixelModel_AutoDepth), _autoDepth),
                    },
                }),
            },
        };
        Grid.SetIsSharedSizeScope(left, true);

        // ── 가운데: 색 패널 · 작은 도구 막대 · 메인과 같은 캔버스 ──
        _ctx.Primary = primary;
        _ctx.RecentColors.AddRange(recentColors.Take(EditorContext.MaxRecentColors));
        _colors = new ColorPanel(_ctx);
        _colors.SetPalettes(palettes);
        _colors.PickerMode = pickerMode;
        // 피벗 표시는 메인 창의 설정 — 면 캔버스에는 피벗이 없으므로 끔(레이어 이름 표시가 캔버스 가운데를 가림)
        _canvas = new PixelCanvas(_ctx) { ShowPivot = false };
        _canvas.VectorDrawn += OnVectorDrawn;
        _canvas.HoverChanged += (_, p) =>
        {
            _hoverCell = p;
            UpdateHighlight();
        };
        _ctx.ProjectChanged += (_, e) =>
        {
            if (_syncing) return;
            // 캔버스 크기 모드를 적용함: 정면·깊이를 같이 바꾼다
            if (e.Change.HasFlag(ProjectChange.Canvas))
            {
                _resizePending = true;
                Dispatcher.UIThread.Post(ResizeFromCanvas);
                return;
            }
            // 끄는 동안의 알림은 미리 옮기기만, 획을 확정(스트로크가 닫힘)할 때 실행 취소 한 단계
            if (e.Change.HasFlag(ProjectChange.Pixels)) ReadCanvas(commit: _project is not { IsStrokeActive: true });
        };
        // 끄는 동안에도 미리보기가 따라오게(그린 셀이 바뀐 때만)
        _ctx.ViewChanged += (_, _) =>
        {
            if (!_syncing) ReadCanvas(commit: false);
        };
        _ctx.CanvasResizeChanged += (_, _) =>
        {
            if (_ctx.IsCanvasResizing) _resizeImage = _ctx.CanvasResizeImage;
        };
        _ctx.ToolChanged += (_, _) =>
        {
            StopShapeTool();
            SyncTools();
        };
        var toolStack = new StackPanel { Orientation = Orientation.Vertical, Spacing = 1 };
        // 맨 위: 왼쪽 칸·팔레트 칸 접기·펴기(그리기 화면의 파일 단추처럼)
        toolStack.Children.Add(BuildFoldButtons());
        foreach (var slotTools in MainForm.ToolSlotTools(ToolAllowed))
        {
            var slot = new ToolSlotButton(slotTools, toolKeyText);
            slot.ToolPicked += t =>
            {
                StopShapeTool();
                _ctx.Tool = t;
                SyncTools();
                _canvas.Focus();
            };
            _toolSlots.Add(slot);
            toolStack.Children.Add(slot);
        }
        // 맨 아래: 3D 도형 도구(베타 — 도구 설정 자리에 도형 설정)
        (var shapeButton, _shapePanel) = BuildShapeTool();
        toolStack.Children.Add(shapeButton);
        // 메인 창과 같은 도구 막대 틀(32px 아이콘)
        var toolBar = EditorLayout.ToolBar(toolStack);
        _undo = Ui.IconButton(VectorIcon.Undo2, UiStrings.PixelModel_Undo, (_, _) => Undo());
        _redo = Ui.IconButton(VectorIcon.Redo2, UiStrings.PixelModel_Redo, (_, _) => Redo());
        _autoFill = Ui.Button(VectorIcon.Sparkles, UiStrings.PixelModel_AutoFill, (_, _) => AutoFill()).Tip(UiStrings.PixelModel_AutoFillTip);
        _clear = Ui.Button(VectorIcon.Trash, UiStrings.PixelModel_Clear, (_, _) => ClearCanvas()).Tip(UiStrings.PixelModel_ClearTip);
        _colorOnly = new ToggleButton { Content = Ui.IconLabel(VectorIcon.Brush, UiStrings.PixelModel_ColorOnly) }.Tip(UiStrings.PixelModel_ColorOnlyTip);
        _colorOnly.IsCheckedChanged += (_, _) => ApplyColorOnly();
        // 옆 아래 화살표: 같이 칠할 면(보이는 면만 · 옆면도 · 반대면도 · 지나는 모든 면)
        var colorOnly = Ui.WithMenuArrow(_colorOnly, UiStrings.PixelModel_PaintLinkTip, anchor => PopupMenus.Show(anchor, PaintLinkFlyout()));
        _colorOnly.ContextRequested += (_, e) =>
        {
            e.Handled = true;
            PopupMenus.Show(colorOnly, PaintLinkFlyout());
        };
        _canvasTitle = Ui.Label("", bold: true);
        _canvasInfo = Ui.InfoBadge("");
        var head = new StackPanel
        {
            Spacing = 4,
            Margin = new Thickness(0, 0, 0, 4),
            Children = { Ui.Row(_canvasTitle, _canvasInfo), Ui.Row(_undo, _redo, _autoFill, _clear, colorOnly) },
        };
        _guideList = new ListBox { Height = 104 };
        _guideList.SelectionChanged += (_, _) =>
        {
            if (_syncing) return;
            _selectedGuide = _guideList.SelectedItem is ListBoxItem { Tag: int i } ? i : -1;
            UpdateGuideLines();
            if (_selectedGuide >= 0) _canvas.Focus();
        };
        _guidesEmpty = Ui.Label(UiStrings.PixelModel_GuidesEmpty);
        _guidesEmpty.Foreground = AppTheme.DimTextBrush;
        _guidesEmpty.TextWrapping = TextWrapping.Wrap;
        // 캔버스 아래: 곧은 선 | 3D 도형(둘 다 줄마다 지우기)
        var guidesBox = Ui.Group(UiStrings.PixelModel_Guides, new StackPanel
        {
            Spacing = 2,
            Children = { Ui.Row(Ui.Label(UiStrings.PixelModel_GuidesLead), Ui.InfoBadge(UiStrings.PixelModel_GuidesInfo)), _guidesEmpty, _guideList },
        });
        Grid.SetColumn(_shapeFoot, 1);
        var foot = new Border
        {
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), Children = { guidesBox, _shapeFoot } },
        };
        DockPanel.SetDock(head, Dock.Top);
        // 캔버스 칸: 위 줄(면 이름·실행 취소·자동 모양 넣기 등) + 캔버스. 아래 칸(곧은 선 | 3D 도형)은 메인 창의 타임라인 자리.
        var middle = new DockPanel
        {
            Background = AppTheme.BackBrush,
            Children = { head, _canvas },
        };
        head.Margin = new Thickness(6, 4, 6, 4);
        foot.Margin = new Thickness(6, 4, 6, 4);
        // 대화상자 둘레 여백 없이 메인 창처럼 칸을 끝까지(단추 줄만 안쪽 여백)
        UseEdgeToEdgeLayout();

        // ── 오른쪽: 3D 미리보기(3D 모델 가져오기와 같은 돌리기·빛 손잡이) ──
        _preview = new ModelImportDialog.ModelPreview { SinglePane = true, Width = PreviewSide, Height = PreviewSide };
        // 끄는 쪽으로 모델이 돈다(3D 모델 가져오기와 같음, Shift = 15° 칸)
        _preview.Angles = () => (_yaw, _pitch, _roll);
        _preview.Turned += (yaw, pitch, roll) =>
        {
            (_yaw, _pitch, _roll) = (Wrap(yaw), pitch, Wrap(roll));
            RenderPreview();
        };
        _preview.Faced += (yaw, pitch) =>
        {
            (_yaw, _pitch, _roll) = (yaw, pitch, 0);
            RenderPreview();
        };
        _preview.LightMoved += (x, y) =>
        {
            ModelOrbitGizmo.MoveSun(x, y, ref _lightFraction, ref _lightTurn);
            PlaceLight();
        };
        _preview.LightDepthMoved += degrees =>
        {
            _lightPlane = Math.Clamp(degrees, 0, 180);
            PlaceLight();
        };
        _spin = Ui.IconButton(VectorIcon.Play, UiStrings.PixelModel_Spin, (_, _) => ToggleSpin());
        _spinTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _spinTimer.Tick += (_, _) =>
        {
            _yaw = Wrap(_yaw + 3);
            RenderPreview();
        };
        _faceOutline = new ToggleButton { Content = Ui.IconLabel(VectorIcon.Eye, UiStrings.PixelModel_FaceOutline), IsChecked = true }.Tip(UiStrings.PixelModel_FaceOutlineTip);
        _faceOutline.IsCheckedChanged += (_, _) => UpdateHighlight();
        _smoothView = new ToggleButton { Content = Ui.IconLabel(VectorIcon.Cube, UiStrings.PixelModel_SmoothView) }.Tip(UiStrings.PixelModel_SmoothViewTip);
        _smoothView.IsCheckedChanged += (_, _) =>
        {
            _preview.Smooth = _smoothView.IsChecked == true;
            RenderPreview();
        };
        _summary = Ui.Label("");
        var right = Ui.Group(UiStrings.PixelModel_Preview, new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new Border { BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(1), Child = _preview, HorizontalAlignment = HorizontalAlignment.Left },
                Ui.Row(Ui.Button(UiStrings.PixelModel_ViewFront, (_, _) => Face(0, 0)), Ui.Button(UiStrings.PixelModel_ViewAngle, (_, _) => Face(30, 20)),
                    Ui.Button(UiStrings.PixelModel_ViewSide, (_, _) => Face(90, 0)), Ui.Button(UiStrings.PixelModel_ViewTop, (_, _) => Face(0, 90)), _spin,
                    Ui.InfoBadge(UiStrings.PixelModel_PreviewHint)),
                Ui.Row(_faceOutline, _smoothView, _summary),
            },
        });
        right.Margin = new Thickness(4);

        // 왼쪽 칸 아래: 3D 모델 가져오기와 같은 픽셀 다듬기·외곽선(접을 수 있음)
        var look = s_lastLook;
        _smooth = Ui.Combo(120, UiStrings.Model_SmoothOff, "2×2", "4×4", "8×8").Tip(UiStrings.Model_SmoothTip);
        // 빛 쓰는 방식(순서 = ModelLightMode 값 순서) — 3D 레이어로 넣거나 반영하면 그 레이어의 빛 방식이 된다
        _lightMode = Ui.Combo(0, UiStrings.Model3D_LightOwn, UiStrings.Model3D_LightGlobal, UiStrings.Model3D_LightNone).Tip(UiStrings.Model3D_LightModeTip);
        // 좁은 왼쪽 칸에서 글이 잘리지 않게 칸 폭만큼
        _lightMode.Width = double.NaN;
        _lightMode.HorizontalAlignment = HorizontalAlignment.Stretch;
        _lightMode.SelectedIndex = (int)look.LightMode;
        _smooth.SelectedIndex = Math.Max(0, Array.IndexOf(SmoothLevels, look.Supersample));
        _colorCount = Ui.Num(0, 64, look.Colors, 60).Presets(0, 4, 8, 12, 16, 24, 32).Tip(UiStrings.Model_ColorsTip);
        _hardAlpha = Ui.Check(UiStrings.Model_HardAlpha, look.HardAlpha).Tip(UiStrings.Model_HardAlphaTip);
        _outer = Ui.Check(UiStrings.Model_OutlineOuter, look.OutlineOuter).Tip(UiStrings.Model_OutlineOuterTip);
        _outside = Ui.Check(UiStrings.Model_OutlineOutside, look.OutlineOutside).Tip(UiStrings.Model_OutlineOutsideTip);
        _inner = Ui.Check(UiStrings.Model_OutlineInner, look.OutlineInner).Tip(UiStrings.Model_OutlineInnerTip);
        _creaseOn = Ui.Check(UiStrings.Model_OutlineCrease, look.OutlineCrease > 0).Tip(UiStrings.Model_OutlineCreaseTip);
        _crease = Ui.Num(1, 179, look.OutlineCrease > 0 ? (decimal)look.OutlineCrease : 60, 60, increment: 5).Unit("°").Tip(UiStrings.Model_OutlineCreaseTip);
        _colorEdgeOn = Ui.Check(UiStrings.Model_OutlineColorEdge, look.OutlineColorEdge > 0).Tip(UiStrings.Model_OutlineColorEdgeTip);
        _colorEdge = Ui.Num(1, 100, look.OutlineColorEdge > 0 ? (decimal)look.OutlineColorEdge : 15, 60, increment: 5).Presets(5, 10, 15, 25, 40).Tip(UiStrings.Model_OutlineColorEdgeTip);
        // 순서 = ModelOutlineObjects 값 순서
        _outlineObjects = Ui.Combo(140, UiStrings.Model_OutlineObjectsOff, UiStrings.Model_OutlineObjectsNodes, UiStrings.Model_OutlineObjectsConnected)
            .Tip(UiStrings.Model_OutlineObjectsTip);
        _outlineObjects.SelectedIndex = (int)look.OutlineObjects;
        _outlineWidth = Ui.Num(1, 3, look.OutlineWidth, 50).Unit("px");
        _outlineColorMode = Ui.Combo(145, UiStrings.Model_OutlineFixed, UiStrings.Model_OutlineDarken).Tip(UiStrings.Model_OutlineColorTip);
        _outlineColorMode.SelectedIndex = look.OutlineColorMode == ModelOutlineColor.Darken ? 1 : 0;
        _outlineColor = Ui.Button("", (_, _) => Dispatcher.UIThread.Post(PickOutlineColor)).Tip(UiStrings.Model_OutlineColorPick);
        SetOutlineColor(look.OutlineColor);
        _darken = Ui.Num(0, 100, (decimal)Math.Round(look.OutlineDarken * 100), 60, increment: 5).Unit("%").Tip(UiStrings.Model_OutlineDarkenTip);
        foreach (var c in new[] { _smooth, _outlineObjects, _outlineColorMode, _lightMode }) c.SelectionChanged += (_, _) => LookChanged();
        foreach (var n in new[] { _colorCount, _crease, _colorEdge, _outlineWidth, _darken }) n.ValueChanged += (_, _) => LookChanged();
        foreach (var c in new[] { _hardAlpha, _outer, _outside, _inner, _creaseOn, _colorEdgeOn }) c.IsCheckedChanged += (_, _) => LookChanged();
        // 왼쪽 칸(좁음)에 넣으므로 한 줄에 다 안 들어가는 것은 줄을 바꿔 늘어놓는다
        static WrapPanel Flow(params Control[] controls)
        {
            var wrap = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 4, LineSpacing = 2 };
            foreach (var c in controls) wrap.Children.Add(c);
            return wrap;
        }
        var tidyBox = Ui.Foldable(Ui.Group(UiStrings.Model_PixelTidy, Rows(
            (UiStrings.Model_Smooth, _smooth),
            (UiStrings.Model_Colors, Flow(_colorCount, _hardAlpha)))));
        var outlineBox = Ui.Foldable(Ui.Group(UiStrings.Model_Outline, Rows(
            (UiStrings.Model_OutlineShape, Flow(_outer, _outside, _inner)),
            (UiStrings.Model_OutlineObjects, _outlineObjects),
            (UiStrings.Model_OutlineSurface, Flow(Ui.Row(_creaseOn, _crease), Ui.Row(_colorEdgeOn, _colorEdge))),
            (UiStrings.Model_OutlineLook, Flow(Ui.Row(Ui.Label(UiStrings.Model_OutlineWidth), _outlineWidth), Ui.Row(_outlineColorMode, _outlineColor), _darken)))));
        var lightBox = Ui.Foldable(Ui.Group(UiStrings.Model_GroupLight, Rows((UiStrings.Model3D_LightMode, _lightMode))));
        // 빛·픽셀 다듬기·외곽선은 왼쪽 칸의 생략한 면 아래(이름 칸 폭은 이 상자들끼리만 맞춤 — 크기 상자 이름 칸이 넓어지지 않게)
        var lookBoxes = new StackPanel { Spacing = 2, Children = { lightBox, tidyBox, outlineBox } };
        Grid.SetIsSharedSizeScope(lookBoxes, true);
        left.Children.Add(lookBoxes);
        SyncLook();

        // 미리보기 아래: 메인 창과 같은 도구 설정(지금 도구의 브러시 크기·도형·채우기 등). 브러시 도구의 브러시 모음은 메인 창과 같이 쓴다(고치면 메인 창이 저장).
        if (MainForm.Current?.ShapeSetContext is { } main)
        {
            _ctx.Brushes = main.Brushes;
            _ctx.InstalledBrushes = main.InstalledBrushes;
            _ctx.BrushPresetId = main.BrushPresetId;
            _ctx.BrushesChanged += (_, _) => main.NotifyBrushesEdited();
        }
        _toolOptions = new ToolOptionsPanel(_ctx);
        var toolOptions = new Grid
        {
            // 창 오른쪽 끝에 붙지 않게(튜토리얼이 비추는 도형 설정 칸의 둘레가 잘리지 않게)
            Margin = new Thickness(0, 0, 8, 0),
            Children =
            {
                (_toolOptionsHost = new Border { Child = _toolOptions }),
                _shapePanel,
            },
        };

        // 칸: 메인 창과 같은 공용 배치 — 왼쪽(캔버스 목록·크기·다듬기·외곽선) | 도구 막대 · 팔레트·색 | 캔버스 / 곧은 선·3D 도형 | 3D 미리보기 / 도구 설정.
        // 왼쪽 칸이 높이를 넘으면(면을 골라 '정면에서 이 면'이 보일 때 등) 세로로 굴린다. 3D 미리보기는 칸이 낮으면 굴린다.
        left.VerticalAlignment = VerticalAlignment.Top;
        var leftScroll = new ScrollViewer { Content = left, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var previewScroll = new ScrollViewer { Content = right, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto };
        _layout = new EditorLayout(leftScroll, toolBar, _colors, middle, foot, previewScroll, toolOptions, LoadLayoutSizes());
        // 왼쪽 칸은 내용(크기 칸·외곽선 줄)이 좁아지면 잘리므로 최소 폭을 둔다
        _layout.LeftColumn.MinWidth = 220;
        _layout.RightColumn.MinWidth = 360;
        // 지난번에 접어 둔 왼쪽 칸은 접힌 채로(최소 폭을 정한 뒤 — 펼 때 되돌림). 팔레트 칸은 늘 펼친 채로 연다.
        if (App.Settings.PixelModelLeftHidden) _layout.SetLeftShown(false);
        SyncFoldButtons();
        var root = (DockPanel)Content!;
        root.Children.Remove((Control)Body.Parent!);
        root.Children.Add(_layout.Root);
        // 캔버스 상자를 따로 뜬 창으로 쓰는 동안: 이 도구가 보이는 동안만 띄운다(다른 탭으로 가면 숨김)
        OnScreenChanged += SyncCanvasesWindow;

        var open = Ui.Button(VectorIcon.FolderOpen, UiStrings.PixelModel_Open, (_, _) => Dispatcher.UIThread.Post(OpenFile));
        var save = Ui.Button(VectorIcon.Save, UiStrings.PixelModel_Save, (_, _) => Dispatcher.UIThread.Post(SaveFile));
        // 초기화: 정면·옆면·윗면 그림과 생략한 면 설정을 비운다(크기·깊이는 그대로, 실행 취소로 되돌림)
        var reset = Ui.Button(VectorIcon.Refresh, UiStrings.PixelModel_Reset, (_, _) => Dispatcher.UIThread.Post(ResetModel)).Tip(UiStrings.PixelModel_ResetTip);
        reset.Background = AppTheme.UnsavedBrush;
        reset.Foreground = Brushes.White;
        if (reset.Content is StackPanel { Children: [IconView icon, ..] }) icon.Foreground = Brushes.White;
        Ui.KeepFillOnHover(reset);
        var footer = Ui.Row(open, save, reset);
        if (documents is not null)
        {
            Button? fromDocument = null;
            fromDocument = Ui.Button(VectorIcon.Image, UiStrings.PixelModel_FromDocument, (_, _) => PickDocument(fromDocument!)).Tip(UiStrings.PixelModel_FromDocumentTip);
            footer.Children.Add(fromDocument);
        }
        AddFooterLeft(footer);

        OkButton.Click += (_, _) =>
        {
            if (CurrentSolid().Count > 0) return;
            DialogResult = DialogResult.None;
            Ui.Info(this, UiStrings.PixelModel_Empty);
        };
        // '3D로 그리기' 옆: 지금 모델을 3D 파일(GLB)로 저장(창은 그대로), 지금 미리보기 그림 그대로 새 문서로(가져오기 창을 거치지 않음)
        var exportGlb = Ui.Button(UiStrings.PixelModel_ExportGlb, (_, _) => Dispatcher.UIThread.Post(ExportGlb)).Tip(UiStrings.PixelModel_ExportGlbTip);
        AddFooter(exportGlb, OkButton);
        // '3D 세부 설정…'·레이어에 반영 글이 길어도(번역 포함) 잘리지 않게(기본 단추는 너비가 정해져 있음)
        OkButton.Width = double.NaN;
        OkButton.MinWidth = 90;
        // 같은 단추는 '3D 모델' 탭과 같은 차례로: 3D 파일로 저장… · 3D 레이어로 넣기 · 픽셀로 넣기 · (기본 단추)
        if (addLayer is not null)
            AddFooter(Ui.Button(VectorIcon.Cube, UiStrings.Model3D_AddLayerButton, (_, _) => Dispatcher.UIThread.Post(() =>
            {
                if (CurrentSolid().Count == 0) Ui.Info(this, UiStrings.PixelModel_Empty);
                else addLayer(this);
            })).Tip(UiStrings.Model3D_AddLayerFromPixelModelTip), OkButton);
        if (exportPixels is not null)
            AddFooter(Ui.Button(VectorIcon.ImageDown, UiStrings.PixelModel_ExportPixels, (_, _) => Dispatcher.UIThread.Post(() =>
            {
                if (CurrentSolid().Count == 0) Ui.Info(this, UiStrings.PixelModel_Empty);
                else exportPixels(this);
            })).Tip(UiStrings.PixelModel_ExportPixelsTip), OkButton);
        // 실행 취소·다시 실행·도구 키는 캔버스가 받기 전에(메인 창에서는 메인 창이 받는 키 — 본 창 탭 안이면 그 탭 안에서)
        AddRootHandler(KeyDownEvent, OnPreviewKey, RoutingStrategies.Tunnel);
        Closed += (_, _) =>
        {
            _spinTimer.Stop();
            var sizes = _layout.Sizes;
            App.Settings.PixelModelLayout = [sizes.Left, sizes.Palette, sizes.Right, sizes.Bottom, sizes.Preview];
            App.Settings.PixelModelLeftHidden = !_layout.LeftShown;
            _canvasesWindow?.Close();
            // 창마다 만든 편집 상태: 문서를 내려놓고 정적 알림·타이머를 뗀다(닫힌 창이 남아 다시 그리지 않게)
            _ctx.Dispose();
        };

        PlaceLight();
        _ctx.Tool = ToolKind.Pencil;
        SyncTools();
        ModelEdited(listChanged: true);
    }

    /// <summary>지금 모델(창을 닫은 뒤에도 — 실행 취소로 바뀐 사본일 수 있음).</summary>
    public PixelModel Model => _model;

    /// <summary>3D 오브젝트 레이어의 모델을 고치는 창으로 쓴다: '3D로 그리기' 단추 글을 <paramref name="okText"/>로(누르면 레이어에 반영).</summary>
    public void ForLayer(string okText) => OkButton.Content = okText;

    /// <summary>빛 쓰는 방식(3D 레이어를 다시 열 때 그 레이어 것으로 시작).</summary>
    public ModelLightMode LightMode
    {
        get => (ModelLightMode)Math.Max(0, _lightMode.SelectedIndex);
        set => _lightMode.SelectedIndex = (int)value;
    }

    /// <summary>만들기의 편집 상태와 색 패널(메인 편집기와 색·최근 색·팔레트를 실시간으로 맞출 때 — MainForm.LinkColors).</summary>
    internal EditorContext EditorContext => _ctx;
    internal ColorPanel ColorPanel => _colors;

    private PixelModelFace? SelectedFace => _selected >= 0 && _selected < _model.Faces.Count ? _model.Faces[_selected] : null;

    private static double Wrap(double degrees) => (degrees % 360 + 540) % 360 - 180;

    // ───────────── 도구 ─────────────

    /// <summary>도구 막대 아이콘 크기(메인 도구 막대와 같음 — 3D 도형 단추).</summary>
    private const int ToolIconSize = Icons.Size;

    /// <summary>공용 편집 화면 배치(메인 창과 같은 칸 — 크기는 앱 설정에 따로 기억).</summary>
    private readonly EditorLayout _layout;

    /// <summary>지난번 칸 크기(없으면 기본: 왼쪽 280 · 팔레트 214 · 오른쪽 440 · 아래 칸 170 · 3D 미리보기 430).</summary>
    private static EditorLayoutSizes LoadLayoutSizes()
        => App.Settings.PixelModelLayout is [var left, var palette, var right, var bottom, var preview]
            ? new EditorLayoutSizes(left, palette, right, bottom, preview)
            : new EditorLayoutSizes(280, 214, 440, 170, 430);

    /// <summary>도구 막대 칸이 지금 도구를 보이게(묶음 칸은 그 도구로 바뀜).</summary>
    private void SyncTools()
    {
        foreach (var slot in _toolSlots)
        {
            slot.SetCurrent(_ctx.Tool);
            slot.IsChecked = slot.Current == _ctx.Tool;
        }
    }

    // ───────────── 캔버스 크기(Ctrl+Alt+C) ─────────────

    /// <summary>
    /// 캔버스 크기 모드를 적용한 뒤: 정면이면 정면 크기, 옆면이면 깊이(가로)·정면 높이(세로), 윗면이면 정면 너비(가로)·깊이(세로)를 바꾸고,
    /// 정면을 늘린 쪽에 맞춰 옆면·윗면도 옮긴 다음 그 캔버스를 크기 바꾼 그림으로 둔다. 깊이는 정면 쪽에서 잰 자리를 지킨다(옆면은 정면 반대쪽으로 늘리면 그대로 이어짐).
    /// 칸 수가 1~<see cref="PixelModel.MaxSize"/> 밖이면 알리고 되돌린다.
    /// </summary>
    private void ResizeFromCanvas()
    {
        _resizePending = false;
        if (_project is not { } p || _ctx.Project != p) return;
        var face = SelectedFace;
        int nw = p.Width, nh = p.Height;
        if (_resizeImage.Location.IsEmpty && (face is null ? nw == _model.Width && nh == _model.Height : nw == face.Canvas.Width && nh == face.Canvas.Height))
            return;
        // 안쪽 면은 덩어리를 만든 뒤 생기는 색 칠하기 캔버스 — 크기는 정면·뒷면에서 바꿈
        if (face is { IsInner: true })
        {
            ShowCanvas();
            return;
        }
        if (nw > PixelModel.MaxSize || nh > PixelModel.MaxSize)
        {
            Ui.Info(this, UiStrings.FormatPixelModel_SizeLimit(max: PixelModel.MaxSize));
            ShowCanvas();
            return;
        }
        var cel = p.GetCel(_drawLayer, 0)?.Clone() ?? new PixelImage(nw, nh);
        var (ox, oy) = (_resizeImage.X, _resizeImage.Y);
        PushUndo(_committed);
        if (face is null) _model.SetFront(cel, ox, oy);
        else
        {
            var (side, number) = (face.Side, face.Number);
            if (face.IsBack)
            {
                // 뒷면 = 정면 크기를 뒤에서 본 것: 캔버스에서 늘린 쪽은 정면에서 좌우가 바뀐 쪽
                int fx = nw - _model.Width - ox;
                if (nw != _model.Width || nh != _model.Height || fx != 0 || oy != 0)
                {
                    var front = new PixelImage(nw, nh);
                    front.Blit(_model.Front, fx, oy);
                    _model.SetFront(front, fx, oy);
                }
            }
            else
            {
                bool vertical = face.IsVertical;
                // 정면 쪽 길이(옆면 = 높이, 윗면·아랫면 = 너비)
                if (vertical ? nw != _model.Width || ox != 0 : nh != _model.Height || oy != 0)
                {
                    var front = new PixelImage(vertical ? nw : _model.Width, vertical ? _model.Height : nh);
                    front.Blit(_model.Front, vertical ? ox : 0, vertical ? 0 : oy);
                    _model.SetFront(front, vertical ? ox : 0, vertical ? 0 : oy);
                }
                int depth = vertical ? nh : nw;
                if (depth != _model.Depth) _model.SetDepth(depth);
            }
            if (_model.Faces.FirstOrDefault(f => f.Side == side && f.Number == number) is { } now && now.Canvas.Width == nw && now.Canvas.Height == nh)
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                        now.Canvas.Set(x, y, now.Accepts(x, y) ? cel.Get(x, y) : Color32.Transparent);
        }
        ModelEdited(listChanged: true);
    }

    // ───────────── 실행 취소 ─────────────

    private void PushUndo() => PushUndo(_model.Clone());

    private void PushUndo(PixelModel before)
    {
        _history.Push(before);
        UpdateUndoButtons();
    }

    private void Undo() => Step(redo: false);

    private void Redo() => Step(redo: true);

    bool IWorkspaceUndo.UndoStep()
    {
        if (!_history.CanUndo) return false;
        Undo();
        return true;
    }

    bool IWorkspaceUndo.RedoStep()
    {
        if (!_history.CanRedo) return false;
        Redo();
        return true;
    }

    private void Step(bool redo)
    {
        if (_project is { IsStrokeActive: true } || (redo ? _history.Redo(_model) : _history.Undo(_model)) is not { } next) return;
        var face = SelectedFace;
        if (next.Primitives.Count != _model.Primitives.Count)
        {
            StopMoveShape();
            _selectedShape = -1;
        }
        _model = next;
        if (face is not null)
        {
            _selected = -1;
            for (int i = 0; i < _model.Faces.Count; i++)
                if (_model.Faces[i] is var f && f.Side == face.Side && f.Number == face.Number)
                {
                    _selected = i;
                    break;
                }
        }
        ModelEdited(listChanged: true);
    }

    private void UpdateUndoButtons()
    {
        _undo.IsEnabled = _history.CanUndo;
        _redo.IsEnabled = _history.CanRedo;
    }

    // ───────────── 모델 바꾸기 ─────────────

    /// <summary>정면 크기 칸: 정면을 아래 가운데에 붙여 늘리거나 줄인다(옆면·윗면도 같이 옮김).</summary>
    private void Resize()
    {
        if (_syncing) return;
        var (w, h) = (_size.Size.Width, _size.Size.Height);
        if (w == _model.Width && h == _model.Height) return;
        PushUndo();
        var (dx, dy) = PixelImage.AnchorOffset(_model.Width, _model.Height, w, h, Anchor.BottomCenter);
        _model.SetFront(_model.Front.ResizeCanvas(w, h, Anchor.BottomCenter), dx, dy);
        ModelEdited(listChanged: true);
    }

    /// <summary>
    /// '그리기 탭에 열린 그림 가져오기': 그리기 화면에 열린 문서 탭들의 그림을 카드로 보이고(스킨 칩 메뉴의 미리보기처럼 — <see cref="PreviewCards"/>),
    /// 고르면 그 그림으로 정면을 바꾼다. 비었거나 너무 큰 그림은 흐린 카드(풍선에 까닭).
    /// </summary>
    private void PickDocument(Control anchor)
    {
        var docs = _documents?.Invoke() ?? [];
        if (docs.Count == 0)
        {
            Ui.Info(this, UiStrings.PixelModel_NoDocuments);
            return;
        }
        var cards = docs.Select(d =>
        {
            var (image, error) = d.Read();
            return new PreviewCards.Card(d.Name, image, image is null ? null : () => UseFront(image), Tip: image is null ? error ?? UiStrings.PixelModel_DocumentEmpty : d.Name);
        }).ToList();
        PopupMenus.Show(anchor, [PreviewCards.Grid(cards, thumb: 64, columns: 5)], PlacementMode.TopEdgeAlignedLeft);
    }

    private void UseFront(PixelImage image)
    {
        PushUndo();
        _model.SetFront(image, (image.Width - _model.Width) / 2, image.Height - _model.Height);
        ModelEdited(listChanged: true);
    }

    private void AutoFill()
    {
        if (SelectedFace is not { } face || Ghost() is not { } view) return;
        PushUndo();
        for (int y = 0; y < view.Height; y++)
            for (int x = 0; x < view.Width; x++)
                if (face.Accepts(x, y) && face.Canvas.Get(x, y).A == 0 && view.Get(x, y).A > 0)
                    face.Canvas.Set(x, y, view.Get(x, y));
        ModelEdited(listChanged: false);
        RefreshList();
    }

    private void ClearCanvas()
    {
        var image = SelectedFace?.Canvas ?? _model.Front;
        if (image.IsRegionEmpty(image.Bounds)) return;
        PushUndo();
        image.Clear();
        (SelectedFace?.Guides ?? _model.FrontGuides).Clear();
        ModelEdited(listChanged: _selected < 0, frontEdited: _selected < 0);
        RefreshList();
    }

    /// <summary>
    /// 캔버스 프로젝트의 그린 셀을 모델로 옮긴다(면이 지나지 않는 줄은 빼고). <paramref name="commit"/>이면 그리기가 확정된 것 —
    /// 그 전 상태를 실행 취소 목록에 넣는다. 끄는 동안(확정 전)에는 바뀐 때만 미리보기를 다시 만든다.
    /// </summary>
    private void ReadCanvas(bool commit)
    {
        if (_project is null || _ctx.Project != _project || _resizePending || _ctx.IsCanvasResizing) return;
        if (_shapeLayer >= 0 && _ctx.CurrentLayer == _shapeLayer)
        {
            ReadShapeStroke(commit);
            return;
        }
        // 그리지 않은 면에 칠해 둔 자동 모양 그대로면 모델은 그대로(자동) — 한 칸이라도 고치면 그 그림 전체가 이 면의 그림이 된다
        // 처음 고친 자동 면은 칠해 둔 자동 모양을 고치기 전 모양으로 본다(맞은편 면 연동이 자동 모양 전체를 새로 그린 것으로 여기지 않게)
        PixelImage? before = null;
        if (_autoGhost is not null)
        {
            var now = _project.GetCel(_drawLayer, 0);
            if (now is null ? _autoGhost.IsRegionEmpty(_autoGhost.Bounds) : now.ContentEquals(_autoGhost)) return;
            before = _autoGhost;
            _autoGhost = null;
            _autoFill.IsEnabled = true;
        }
        var cel = _project.GetCel(_drawLayer, 0);
        var face = SelectedFace;
        var target = face?.Canvas ?? _model.Front;
        if (target.Width != _project.Width || target.Height != _project.Height) return;
        // 채움 ↔ 빔이 바뀐 칸: 맞은편 면과 둘 다 따르는 칸(정한 몫 사이)이 있으면 맞은편도 같이 비우거나 채운다 — 몫이 반반처럼 빈틈없이 나누면 각자 맡은 칸만
        // 색만 칠하기로 바꾼 색은 고른 대로 다른 면에도(획을 확정할 때 — 그 전 그림과 비교)
        var old = before ?? (face is null ? _committed.Front : _selected < _committed.Faces.Count ? _committed.Faces[_selected].Canvas : null);
        bool changed = _model.ApplyCanvas(face, cel, before);
        if (commit && cel is not null && old is not null) changed |= PaintLinked(face, cel, old);
        if (commit)
        {
            // 지운 칸은 벡터 모양에서도 영영 뺀다(다른 그림으로 그 칸을 다시 칠해도 선이 다시 이어지지 않게) — 칸이 다 지워진 모양은 없앰
            _selectedGuide = _model.PruneGuides(face, _selectedGuide);
            // 확정 전에 옮겨 둔 변경도 이 한 단계로 묶는다(끄는 동안 미리 옮겼어도 확정 전 사본은 그대로)
            if (changed || _guideAdded || !_model.SameCanvas(_committed, face)) PushUndo(_committed);
            _guideAdded = false;
            ModelEdited(listChanged: true, frontEdited: face is null || face.IsBack, refreshCanvas: false);
        }
        // 뒷면은 정면 밖에도 그려 덩어리 모양(면 나누기)을 바꾸므로 정면처럼 다시 나눈다
        else if (changed) ModelEdited(listChanged: false, frontEdited: face is null || face.IsBack, refreshCanvas: false, live: true);
    }

    /// <summary>
    /// 모델을 고친 뒤: 정면을 고쳤으면 면을 다시 나누고, 숫자 칸·목록을 맞추고, <paramref name="refreshCanvas"/>면 캔버스를 다시 열고, 미리보기를 다시 만든다.
    /// <paramref name="live"/>가 아니면(확정) 지금 모델을 확정 사본으로 남긴다.
    /// </summary>
    private void ModelEdited(bool listChanged, bool frontEdited = false, bool refreshCanvas = true, bool live = false, bool primitiveFacesChanged = false)
    {
        var selectedFace = SelectedFace;
        if (frontEdited || primitiveFacesChanged)
        {
            int before = _model.Faces.Count;
            _model.FrontChanged();
            listChanged |= primitiveFacesChanged || before != _model.Faces.Count;
        }
        _syncing = true;
        try
        {
            _size.Size = new PixelSize(_model.Width, _model.Height);
            _depth.Value = _model.Depth;
            _shape.SelectedIndex = (int)_model.Shape;
            _autoDepth.Value = _model.AutoDepth;
        }
        finally
        {
            _syncing = false;
        }
        if (listChanged) RefreshList(selectedFace);
        if (refreshCanvas) ShowCanvas();
        else
        {
            UpdateGuide();
            UpdateGuides();
            UpdateShapeLayer();
            if (primitiveFacesChanged) UpdateShapeGuide();
        }
        if (!live) UpdateShapeList();
        if (!live) _committed = _model.Clone();
        UpdateUndoButtons();
        ScheduleBuild();
    }

    // ───────────── 캔버스 목록·보이기 ─────────────

    /// <summary>캔버스 이름: 그 쪽에서 바로 보이는 면은 "왼쪽", 숨은 겹은 "왼쪽 · 안쪽 1"처럼 겹 차례.</summary>
    private static string FaceName(PixelModelFace f)
    {
        var name = f.Side switch
        {
            PixelModelSide.Front => UiStrings.PixelModel_Front,
            PixelModelSide.Back => UiStrings.PixelModel_FaceBack,
            PixelModelSide.Left => UiStrings.PixelModel_FaceLeft,
            PixelModelSide.Right => UiStrings.PixelModel_FaceRight,
            PixelModelSide.Top => UiStrings.PixelModel_FaceTop,
            _ => UiStrings.PixelModel_FaceBottom,
        };
        return f.Layer > 0 ? name + " · " + UiStrings.FormatPixelModel_FaceInner(number: f.Layer) : name;
    }

    /// <summary>목록을 다시 채운다(고른 캔버스는 같은 쪽·번호의 면으로 이어감, 없으면 정면 — 바뀌면 캔버스도 다시 엶).</summary>
    private void RefreshList() => RefreshList(SelectedFace);

    private void RefreshList(PixelModelFace? selectedFace)
    {
        var keep = selectedFace is { } sel ? (sel.Side, sel.Number) : default((PixelModelSide, int)?);
        int was = _selected;
        _syncing = true;
        try
        {
            _list.Items.Clear();
            var brushes = ShareBrushes();
            _list.Items.Add(Item(UiStrings.PixelModel_Front, null, -1, null,
                _model.FrontShare() is { } frontShare && brushes.TryGetValue(-1, out var frontBrush) ? ShareChip(-1, frontShare, frontBrush) : null));
            int select = 0;
            // 대표 면(뒤·왼쪽·오른쪽·위·아래마다 그 쪽에서 바로 보이는 첫 면)을 정면 다음 위에 모으고, 나머지(같은 쪽의 다른 면·숨은 겹·안쪽 면·3D 도형)는 그 아래 모델 차례로
            bool Main(PixelModelFace f) => f.Layer == 0 && !f.IsInner && f.First >= 0 && _model.Faces.First(o => o.Side == f.Side && o.Layer == 0 && !o.IsInner && o.First >= 0) == f;
            var order = Enumerable.Range(0, _model.Faces.Count).OrderBy(i => Main(_model.Faces[i]) ? 0 : 1);
            foreach (int i in order)
            {
                var f = _model.Faces[i];
                string? tip = f.First < 0 ? UiStrings.PixelModel_PaintShapesTip : f.IsVertical
                    ? UiStrings.FormatPixelModel_ColumnsTip(first: f.First + 1, last: f.Last + 1)
                    : UiStrings.FormatPixelModel_RowsTip(first: f.First + 1, last: f.Last + 1);
                _list.Items.Add(Item(FaceName(f), f.First < 0 ? UiStrings.PixelModel_Shape3D : f.IsDrawn ? UiStrings.PixelModel_StateDrawn : UiStrings.PixelModel_StateAuto, i, tip,
                    _model.Share(f) is { } share && brushes.TryGetValue(i, out var brush) ? ShareChip(i, share, brush) : null));
                if (keep is { } k && f.Side == k.Item1 && f.Number == k.Item2) select = i + 1;
            }
            SelectFace(select - 1);
            _selected = select - 1;
        }
        finally
        {
            _syncing = false;
        }
        if (_selected != was || keep is not null && SelectedFace is null) ShowCanvas();
        else UpdateNet();
    }

    /// <summary>목록에서 면 <paramref name="index"/>(−1 = 정면)의 줄을 고른다(목록 차례는 면 번호와 다름 — 대표 면이 위).</summary>
    private void SelectFace(int index)
        => _list.SelectedItem = _list.Items.OfType<ListBoxItem>().FirstOrDefault(item => item.Tag is int i && i == index) ?? _list.Items.OfType<ListBoxItem>().FirstOrDefault();

    private static ListBoxItem Item(string name, string? state, int index, string? tip, Control? chip = null)
    {
        var row = new DockPanel();
        if (state is not null)
        {
            var s = Ui.Label(state);
            s.Foreground = AppTheme.DimTextBrush;
            DockPanel.SetDock(s, Dock.Right);
            row.Children.Add(s);
        }
        if (chip is not null)
        {
            DockPanel.SetDock(chip, Dock.Right);
            row.Children.Add(chip);
        }
        row.Children.Add(Ui.Label(name));
        return new ListBoxItem { Content = row, Tag = index, Padding = new Thickness(6, 2) }.Tip(tip);
    }

    /// <summary>서로 나눠 맡는 면끼리 같은 색인 몫 태그 색(묶음마다 다른 색, 목록 차례로 돌려 씀).</summary>
    private static readonly IBrush[] ShareBrushPalette =
    [
        new SolidColorBrush(Color.FromRgb(58, 120, 200)),
        new SolidColorBrush(Color.FromRgb(200, 112, 40)),
        new SolidColorBrush(Color.FromRgb(60, 150, 80)),
        new SolidColorBrush(Color.FromRgb(150, 80, 200)),
        new SolidColorBrush(Color.FromRgb(30, 150, 160)),
        new SolidColorBrush(Color.FromRgb(200, 70, 130)),
        new SolidColorBrush(Color.FromRgb(160, 140, 40)),
        new SolidColorBrush(Color.FromRgb(190, 60, 60)),
    ];

    /// <summary>
    /// 몫 태그 색: 서로 나눠 맡는 면(<see cref="PixelModel.SharePairs"/>)을 이어 묶고, 묶음마다 다른 색을 목록 차례(정면 → 면 차례)로 준다. 키 = 면 번호(−1 = 정면).
    /// </summary>
    private Dictionary<int, IBrush> ShareBrushes()
    {
        var parent = new Dictionary<int, int>();
        int Find(int a)
        {
            while (parent.TryGetValue(a, out int p) && p != a) a = p;
            return a;
        }
        foreach (var (a, b) in _model.SharePairs())
        {
            parent.TryAdd(a, a);
            parent.TryAdd(b, b);
            int ra = Find(a), rb = Find(b);
            if (ra != rb) parent[Math.Max(ra, rb)] = Math.Min(ra, rb);
        }
        var colorOf = new Dictionary<int, IBrush>();
        var result = new Dictionary<int, IBrush>();
        foreach (int i in parent.Keys.Order())
        {
            int root = Find(i);
            if (!colorOf.TryGetValue(root, out var brush)) colorOf[root] = brush = ShareBrushPalette[colorOf.Count % ShareBrushPalette.Length];
            result[i] = brush;
        }
        return result;
    }

    /// <summary>목록 줄의 몫(<paramref name="index"/> = 면 번호, −1 = 정면): 정한 칸 수(null = 자동)와 지금 맡는 칸 수.</summary>
    private int? ReachOf(int index) => index < 0 ? _model.FrontReach : _model.Faces[index].Reach;

    private int? ShareOf(int index) => index < 0 ? _model.FrontShare() : index < _model.Faces.Count ? _model.Share(_model.Faces[index]) : null;

    /// <summary>
    /// 맞은편 면과 함께 그린 면의 몫 태그("N칸" — 정한 값이면 채우고 자동이면 테두리만). <paramref name="index"/>는 면 번호(−1 = 정면). 누르면 몫을 바꾸는 작은 창.
    /// </summary>
    private Border ShareChip(int index, int share, IBrush brush)
    {
        var text = Ui.Label("");
        text.FontSize = 11;
        var chip = new Border
        {
            Child = text,
            Tag = index,
            BorderBrush = brush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(5, 0),
            Margin = new Thickness(0, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        StyleChip(chip, share);
        chip.Tip(UiStrings.PixelModel_ShareTip);
        chip.PointerPressed += (_, e) =>
        {
            e.Handled = true;
            // 열린 그 태그의 창을 이 누르기가 방금 닫았으면 다시 열지 않는다(태그 = 여닫기 전환, 다른 태그면 그 태그 창을 엶)
            if (_shareJustClosed == index) return;
            EditShare(chip, index);
        };
        return chip;
    }

    private void StyleChip(Border chip, int share)
    {
        int index = (int)chip.Tag!;
        var brush = chip.BorderBrush;
        bool set = ReachOf(index) is not null;
        chip.Background = set ? brush : Brushes.Transparent;
        var text = (TextBlock)chip.Child!;
        text.Text = UiStrings.FormatPixelModel_ShareCells(cells: share);
        text.Foreground = set ? Brushes.White : AppTheme.TextBrush;
    }

    /// <summary>방금(이번 누르기 동안) 닫힌 몫 창의 면 번호 — 같은 태그를 다시 누르면 닫기만 하게.</summary>
    private int? _shareJustClosed;

    /// <summary>목록을 다시 만들지 않고 몫 태그만 지금 값으로(맞은편 몫도 같이 바뀌므로 모두).</summary>
    private void UpdateShareChips()
    {
        foreach (var item in _list.Items.OfType<ListBoxItem>())
            if (item.Content is DockPanel row && row.Children.OfType<Border>().FirstOrDefault() is { Tag: int i } chip && ShareOf(i) is { } share)
                StyleChip(chip, share);
    }

    /// <summary>
    /// 몫 태그를 누름: 칸 수(0 ~ 나누는 길이 — 옆면은 정면 너비, 윗면·아랫면은 높이, 정면·뒷면은 깊이)와 '자동' 단추가 있는 작은 창 — 바꾸는 즉시 적용(실행 취소 됨).
    /// </summary>
    private void EditShare(Control anchor, int index)
    {
        if (ShareOf(index) is not { } share) return;
        var face = index < 0 ? null : _model.Faces[index];
        // 칸 수는 0 ~ 맞은편과 나누는 길이(그보다 크게 정해도 그만큼만 맡음)
        int max = _model.ShareLength(face) ?? face switch
        {
            null or { IsBack: true } => _model.Depth,
            { IsVertical: true } => _model.Height,
            _ => _model.Width,
        };
        var cells = Ui.Num(0, max, share, 60);
        void Apply(int? reach)
        {
            if (index < 0)
            {
                if (_model.FrontReach == reach) return;
                PushUndo();
                _model.FrontReach = reach;
            }
            else
            {
                // 실행 취소·다시 실행으로 모델이 바뀌었으면 같은 자리의 면
                if (index >= _model.Faces.Count || _model.Faces[index] is not { } f || f.Side != face!.Side || f.Number != face.Number || f.Reach == reach) return;
                PushUndo();
                f.Reach = reach;
            }
            // 맞은편에도 칸 수를 정해 둘이 합쳐 나누는 길이를 넘으면 지금 고친 쪽이 이김: 맞은편은 남은 만큼으로 줄인다
            if (reach is { } r && _model.ShareLength(index < 0 ? null : _model.Faces[index]) is { } length)
                foreach (int p in _model.SharePairs().Where(p => p.A == index || p.B == index).Select(p => p.A == index ? p.B : p.A))
                {
                    int? other = p < 0 ? _model.FrontReach : _model.Faces[p].Reach;
                    if (other is not { } o || o + r <= length) continue;
                    int rest = Math.Max(0, length - r);
                    if (p < 0) _model.FrontReach = rest;
                    else _model.Faces[p].Reach = rest;
                }
            ModelEdited(listChanged: false, refreshCanvas: false);
            UpdateShareChips();
        }
        cells.ValueChanged += (_, _) =>
        {
            if (!_syncing) Apply((int)cells.NumValue());
        };
        var auto = Ui.Button(VectorIcon.Refresh, UiStrings.PixelModel_ShareAuto, (_, _) =>
        {
            Apply(null);
            if (ShareOf(index) is { } now)
            {
                _syncing = true;
                try { cells.Value = now; }
                finally { _syncing = false; }
            }
        }).Tip(UiStrings.PixelModel_ShareAutoTip);
        var lead = Ui.Label(UiStrings.PixelModel_ShareLead);
        lead.TextWrapping = TextWrapping.Wrap;
        lead.MaxWidth = 260;
        lead.Foreground = AppTheme.DimTextBrush;
        Flyout? flyout = null;
        var close = Ui.IconButton(VectorIcon.X, UiStrings.S_Ui_CloseOnly_11312F9A81, (_, _) => flyout?.Hide());
        var head = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);
        head.Children.Add(Ui.Row(Ui.Label(UiStrings.PixelModel_ShareCellsLabel), cells, auto));
        var body = new StackPanel { Spacing = 6, Margin = new Thickness(4), Children = { head } };
        // 옆면·위·아래: 나누는 기준(평평하게 = 함께 그린 범위 전체에서 한 자리, 면 끝 따라 = 덩어리마다 그 끝에서) — 맞은편 면도 같이 바꿈
        if (face is { IsBack: false })
        {
            var mode = new TabStrip(TabStripKind.Segmented) { Focusable = false, IsTabStop = false, Margin = default };
            mode.Add(UiStrings.PixelModel_ShareFlat, tip: UiStrings.PixelModel_ShareFlatTip);
            mode.Add(UiStrings.PixelModel_ShareFollowEdge, tip: UiStrings.PixelModel_ShareFollowEdgeTip);
            mode.SelectedIndex = face.FollowEdge ? 1 : 0;
            mode.SelectionChanged += (_, _) =>
            {
                if (mode.SelectedIndex < 0 || index >= _model.Faces.Count || _model.Faces[index] is not { } f || f.Side != face.Side || f.Number != face.Number) return;
                bool follow = mode.SelectedIndex == 1;
                var pair = _model.SharePairs().Where(p => p.A == index || p.B == index).Select(p => p.A == index ? p.B : p.A).Where(i => i >= 0).Append(index).ToList();
                if (pair.All(i => _model.Faces[i].FollowEdge == follow)) return;
                PushUndo();
                foreach (int i in pair) _model.Faces[i].FollowEdge = follow;
                ModelEdited(listChanged: false, refreshCanvas: false);
                UpdateShareChips();
                if (ShareOf(index) is { } now)
                {
                    _syncing = true;
                    try { cells.Value = now; }
                    finally { _syncing = false; }
                }
            };
            body.Children.Add(Ui.Row(Ui.Label(UiStrings.PixelModel_ShareMode), mode));
        }
        body.Children.Add(lead);
        // 기준은 목록(태그는 덩어리를 다시 만들 때 목록과 함께 새로 생겨 떼어지면 창이 닫히므로) — 태그 높이에 맞춰 목록 오른쪽에 띄운다
        flyout = new Flyout
        {
            Placement = PlacementMode.RightEdgeAlignedTop,
            VerticalOffset = anchor.TranslatePoint(default, _list)?.Y ?? 0,
            Content = body,
        };
        PopupMenus.Show(_list, flyout, toggle: false);
        // 열려 있는 동안 3D 미리보기에 나누는 곳을 그린다
        _shareDivider = index;
        flyout.Closed += (_, _) =>
        {
            _shareJustClosed = index;
            Dispatcher.UIThread.Post(() => _shareJustClosed = null, DispatcherPriority.Background);
            if (_shareDivider != index) return;
            _shareDivider = null;
            UpdateHighlight();
        };
        UpdateHighlight();
    }

    /// <summary>
    /// 고른 캔버스를 작은 프로젝트로 캔버스에 연다: 정면이면 그리는 레이어 하나, 옆면·윗면이면 아래 흐린 자동 모양(잠김) · 그리는 레이어 ·
    /// 위 면이 지나지 않는 줄 가림(잠김). 크기가 같으면 보기 확대·자리는 그대로.
    /// </summary>
    private void ShowCanvas()
    {
        var face = SelectedFace;
        if (face is not null && ShapeToolOn) _shapeTool.IsChecked = false;
        bool shapeView = HasShapeView;
        if (!shapeView) StopMoveShape();
        var image = face?.Canvas ?? _model.Front;
        bool sameSize = _project is { } old && old.Width == image.Width && old.Height == image.Height;
        SpriteProject p;
        if (face is null)
        {
            p = SpriteProject.FromImage(image, UiStrings.PixelModel_LayerDraw);
            _shapeLayer = 1;
            p.AddLayer(null, UiStrings.PixelModel_LayerShapes);
            _drawLayer = 0;
            _guideLayer = -1;
            _autoGhost = null;
        }
        else
        {
            // 그리지 않은 면은 자동 모양을 그리는 레이어에 칠해 둔다(지우개로 깎고 연필로 더하기 — 고치기 전까지는 자동 그대로), 그린 면은 아래에 흐리게
            bool auto = !face.IsDrawn;
            var ghost = Ghost();
            p = SpriteProject.FromImage(auto ? new PixelImage(image.Width, image.Height) : ghost ?? new PixelImage(image.Width, image.Height), UiStrings.PixelModel_LayerGuide);
            p.Layers[0].Locked = true;
            p.Layers[0].Opacity = GuideOpacity;
            p.AddLayer(null, UiStrings.PixelModel_LayerDraw);
            var draw = auto ? ghost : image;
            p.SetCel(1, 0, draw is null || draw.IsRegionEmpty(draw.Bounds) ? null : draw.Clone());
            _autoGhost = auto ? ghost?.Clone() ?? new PixelImage(image.Width, image.Height) : null;
            var blocked = new PixelImage(image.Width, image.Height);
            for (int y = 0; y < image.Height; y++)
                for (int x = 0; x < image.Width; x++)
                    if (!face.Accepts(x, y)) blocked.Set(x, y, BlockedColor);
            var cover = p.AddLayer(null, UiStrings.PixelModel_LayerBlocked);
            cover.Locked = true;
            cover.Opacity = BlockedOpacity;
            if (!blocked.IsRegionEmpty(blocked.Bounds)) p.SetCel(2, 0, blocked);
            _drawLayer = 1;
            _shapeLayer = -1;
            if (shapeView)
            {
                _shapeLayer = 3;
                p.AddLayer(null, UiStrings.PixelModel_LayerShapes);
            }
            _guideLayer = 0;
        }
        if (_shapeLayer >= 0) p.Layers[_shapeLayer].Opacity = ShapeLayerOpacity;
        p.History.Clear();
        _syncing = true;
        try
        {
            _project = p;
            _ctx.SetProject(p);
            _ctx.SetCurrentLayer(_drawLayer);
        }
        finally
        {
            _syncing = false;
        }
        if (!sameSize) Dispatcher.UIThread.Post(_canvas.FitToWindow, DispatcherPriority.Background);
        UpdateShapeLayer();
        _canvasTitle.Text = face is null ? UiStrings.PixelModel_Front : FaceName(face);
        _canvasInfo.Tip = (face switch
        {
            null => UiStrings.PixelModel_HintFront,
            { IsInner: true } => UiStrings.PixelModel_HintInner,
            { Side: PixelModelSide.Back } => UiStrings.PixelModel_HintBack,
            { Side: PixelModelSide.Left } => UiStrings.PixelModel_HintLeft,
            { Side: PixelModelSide.Right } => UiStrings.PixelModel_HintRight,
            { Side: PixelModelSide.Top } => UiStrings.PixelModel_HintTop,
            _ => UiStrings.PixelModel_HintBottom,
        }) + (face is { IsInner: true } ? "" : "\n\n" + UiStrings.PixelModel_CanvasSizeHint);
        _autoFill.IsEnabled = face is { First: >= 0 } && _autoGhost is null;
        UpdateShapeGuide();
        _selectedGuide = -1;
        UpdateGuides();
        UpdateGuide();
        UpdateHighlight();
        UpdateNet();
    }

    /// <summary>
    /// 전개도를 다시 그린다(보일 때만): 면마다 지금 덩어리를 그 쪽에서 본 모습(마지막으로 만든 미리보기 기준 — 면이 달라졌으면 그 캔버스 그림), 정면은 정면 그림.
    /// </summary>
    private void UpdateNet()
    {
        if (!_net.IsVisible) return;
        var built = _built is { } b && b.Model.Faces.Count == _model.Faces.Count ? b : default((PixelModel Model, PixelModelSolid Solid)?);
        var faces = new List<FaceNetView.Face>();
        for (int i = 0; i < _model.Faces.Count; i++)
        {
            var f = _model.Faces[i];
            var image = f.Canvas;
            if (built is { } m && m.Model.Faces[i] is var bf && bf.Side == f.Side && bf.Layer == f.Layer
                && bf.Canvas.Width == f.Canvas.Width && bf.Canvas.Height == f.Canvas.Height)
                image = m.Model.View(m.Solid, bf);
            if (f.Layer == 0 && !f.IsInner) image = WithShapes(image, f.Side);
            faces.Add(new FaceNetView.Face(i, f.Side, f.Layer, FaceName(f), image));
        }
        _net.Show(WithShapes(_model.Front, PixelModelSide.Front), UiStrings.PixelModel_Front, faces, _selected);

        PixelImage WithShapes(PixelImage body, PixelModelSide side)
        {
            if (_model.Primitives.Count == 0) return body;
            var (shapes, _) = ShapePixels(side, body.Width, body.Height);
            for (int i = 0; i < shapes.Pixels.Length; i++)
                if (shapes.Pixels[i].A == 0) shapes.Pixels[i] = body.Pixels[i];
            return shapes;
        }
    }

    /// <summary>
    /// 전개도에서 캔버스(−1 = 정면)를 가리켰을 때 다른 캔버스마다 칠할 칸: 그 캔버스 칸이 가리키는 3D 칸(<see cref="PixelModel.Pick"/>)이
    /// 다른 캔버스에서도 그대로 보이는 칸(그 쪽에서 본 칸이 같은 3D 칸 — 가려진 곳은 칠하지 않음). 마지막으로 만든 덩어리 기준, 면이 달라졌으면 없음.
    /// </summary>
    private IReadOnlyDictionary<int, IReadOnlyList<(int X, int Y)>> NetMarks(int index)
    {
        var result = new Dictionary<int, IReadOnlyList<(int X, int Y)>>();
        if (_built is not { } built || built.Model.Faces.Count != _model.Faces.Count || index >= built.Model.Faces.Count) return result;
        var (model, solid) = built;
        HashSet<(int X, int Y, int Z)> Seen(PixelModelFace? face, List<(int X, int Y)>? hits, HashSet<(int X, int Y, int Z)>? within)
        {
            var canvas = face?.Canvas ?? model.Front;
            var seen = new HashSet<(int X, int Y, int Z)>();
            for (int cy = 0; cy < canvas.Height; cy++)
                for (int cx = 0; cx < canvas.Width; cx++)
                    if (model.Pick(solid, face, cx, cy) is { } v && solid.Filled(v.X, v.Y, v.Z) && (within is null || within.Contains(v)))
                    {
                        seen.Add(v);
                        hits?.Add((cx, cy));
                    }
            return seen;
        }
        var cells = Seen(index < 0 ? null : model.Faces[index], null, null);
        if (cells.Count == 0) return result;
        for (int i = -1; i < model.Faces.Count; i++)
        {
            if (i == index) continue;
            var hits = new List<(int X, int Y)>();
            Seen(i < 0 ? null : model.Faces[i], hits, cells);
            if (hits.Count > 0) result[i] = hits;
        }
        return result;
    }

    /// <summary>'정면에서 이 면': 정면 그림 위에 고른 면이 드러나는 칸(정면을 고르면 상자를 숨김).</summary>
    private void UpdateGuide()
    {
        var face = SelectedFace;
        _guideBox.IsVisible = face is not null;
        if (face is null) return;
        var marks = _model.EdgeCells(face);
        var surfaces = SurfaceGroups(face);
        _guide.Show(_model.Front, marks,
            [.. _model.FacesOf(face.Side).Where(f => f != face).SelectMany(_model.EdgeCells)],
            surfaces.Count == 0 ? null : [.. marks.Select(m => surfaces.FirstOrDefault(s => s.Lines[face.IsVertical ? m.X : m.Y]).Color)]);
    }

    /// <summary>한 캔버스 안의 높이가 다른 면 테두리 색(파랑·노랑과 겹치지 않게, 묶음 차례로 돌려 씀).</summary>
    private static readonly Color[] SurfaceColors =
    [
        Color.FromRgb(240, 130, 40),
        Color.FromRgb(70, 200, 90),
        Color.FromRgb(235, 90, 180),
        Color.FromRgb(165, 105, 240),
        Color.FromRgb(40, 200, 200),
        Color.FromRgb(235, 70, 70),
        Color.FromRgb(175, 215, 60),
    ];

    /// <summary>고른 면을 드러나는 자리가 같은 줄끼리 나눈 묶음(<see cref="PixelModel.Surfaces"/>)과 묶음마다 색 — 묶음이 하나뿐이면 빈 목록.</summary>
    private List<(bool[] Lines, Color Color)> SurfaceGroups(PixelModelFace face)
        => [.. _model.Surfaces(face).Select((lines, i) => (lines, SurfaceColors[i % SurfaceColors.Length]))];

    /// <summary>고른 면 쪽에서 본 지금 덩어리(마지막으로 만든 미리보기 기준 — 면이 달라졌으면 없음).</summary>
    private PixelImage? Ghost()
    {
        if (_selected < 0 || _built is not { } built || built.Model.Faces.Count != _model.Faces.Count) return null;
        var face = built.Model.Faces[_selected];
        var mine = _model.Faces[_selected];
        if (face.Side != mine.Side || face.Canvas.Width != mine.Canvas.Width || face.Canvas.Height != mine.Canvas.Height) return null;
        return built.Model.View(built.Solid, face);
    }

    /// <summary>
    /// 캔버스의 자동 모양을 새 덩어리로 바꾼다(그리는 중이면 다음에): 아직 고치지 않은 면이면 그리는 레이어에 칠해 둔 자동 모양을, 그린 면이면 아래 흐린 레이어를.
    /// </summary>
    private void UpdateGhostLayer()
    {
        if (_guideLayer < 0 || _project is not { } p || p.IsStrokeActive || _ctx.Project != p) return;
        var ghost = Ghost();
        if (ghost is null) return;
        int layer = _autoGhost is not null ? _drawLayer : _guideLayer;
        if (p.GetCel(layer, 0) is { } now ? now.ContentEquals(ghost) : ghost.IsRegionEmpty(ghost.Bounds)) return;
        _syncing = true;
        try
        {
            p.SetCel(layer, 0, ghost.IsRegionEmpty(ghost.Bounds) ? null : ghost.Clone());
            p.History.Clear();
            if (_autoGhost is not null) _autoGhost = ghost;
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>
    /// 칠해도 모양이 그대로인 곳(정면은 칠한 칸, 옆면·윗면은 지금 덩어리를 그 쪽에서 본 칸 — 덩어리가 아직 안 맞으면 없음)을
    /// 캔버스에 파란 테두리로 보이고, '색만 칠하기'가 켜져 있으면 그 영역을 선택으로 둔다.
    /// </summary>
    private void UpdateShapeGuide()
    {
        var image = SelectedFace is null ? _model.Front : Ghost();
        PixelMask? mask = null;
        if (image is not null)
        {
            var bits = new bool[image.Width * image.Height];
            bool any = false;
            for (int y = 0; y < image.Height; y++)
                for (int x = 0; x < image.Width; x++)
                    if (image.Get(x, y).A > 0) any = bits[y * image.Width + x] = true;
            if (any) mask = new PixelMask(image.Bounds, bits);
        }
        _canvas.GuideRegion = mask;
        // 3D 도형을 골랐으면 그 도형 테두리만(면 높이·깊이 층·다른 도형 테두리는 숨김)
        if (HasShapeView && ChosenShape is not null && _project is { } chosenView)
        {
            _canvas.GuideSurfaces = ShapeOutlines(chosenView.Width, chosenView.Height, onlySelected: true);
            ApplyColorOnly();
            return;
        }
        // 한 캔버스에 높이가 다른 면이 섞이면 같은 면 줄끼리 같은 색 테두리(덩어리가 맞으면 그 모양 안만)
        List<(PixelMask, Color)>? surfaces = null;
        if (SelectedFace is { } face && _project is { } p && p.Width == face.Canvas.Width && p.Height == face.Canvas.Height)
            foreach (var (lines, color) in SurfaceGroups(face))
            {
                var bits = new bool[p.Width * p.Height];
                bool any = false;
                for (int y = 0; y < p.Height; y++)
                    for (int x = 0; x < p.Width; x++)
                        if (face.Accepts(x, y) && lines[face.FromCanvas(x, y).Line] && (image is null || image.Get(x, y).A > 0))
                            any = bits[y * p.Width + x] = true;
                if (any) (surfaces ??= []).Add((new PixelMask(new Rectangle(0, 0, p.Width, p.Height), bits), color));
            }
        // 정면·뒷면: 평면 그림으로는 같아 보여도 깊이가 다른 층(뒷면에만 칠해 튀어나온 곳 등)마다 다른 색 테두리
        if ((SelectedFace is null || SelectedFace.IsBack) && _project is { } fp && _built is { } built && built.Model.Faces.Count == _model.Faces.Count)
        {
            var builtFace = SelectedFace is null ? null : built.Model.Faces[_selected];
            int w = builtFace?.Canvas.Width ?? built.Model.Width, h = builtFace?.Canvas.Height ?? built.Model.Height;
            if (fp.Width == w && fp.Height == h)
                foreach (var (cells, i) in built.Model.Layers(built.Solid, builtFace).Select((c, i) => (c, i)))
                    (surfaces ??= []).Add((new PixelMask(new Rectangle(0, 0, w, h), cells), SurfaceColors[i % SurfaceColors.Length]));
        }
        if (HasShapeView && _model.Primitives.Count != 0 && _project is { } sp)
            (surfaces ??= []).AddRange(ShapeOutlines(sp.Width, sp.Height));
        _canvas.GuideSurfaces = surfaces;
        ApplyColorOnly();
    }

    /// <summary>고른 캔버스의 곧은 선(정면이면 정면의 것).</summary>
    private List<PixelModelGuide> CurrentGuides => SelectedFace?.Guides ?? _model.FrontGuides;

    /// <summary>선 도형으로 그을 때: 그 선을 고른 캔버스의 곧은 선으로 더한다(다시 연 선이면 그 자리를 바꿈 — 그리기와 같은 실행 취소 한 단계).</summary>
    private void OnVectorDrawn(PixelCanvas.DrawnVector v)
    {
        // 안쪽 면은 색만 칠하므로 곧은 선은 두지 않음
        if (_project is null || _ctx.Project != _project || SelectedFace is { IsInner: true } || PaintingShape) return;
        var guides = CurrentGuides;
        var guide = new PixelModelGuide(v.A, v.B, v.Width, [.. v.Cells.Select(c => (c.X, c.Y))]);
        int at = v.Edits is null ? -1 : guides.FindIndex(g => ReferenceEquals(g, v.Edits));
        if (at >= 0) guides[at] = guide;
        else guides.Add(guide);
        _guideAdded = true;
        _selectedGuide = at >= 0 ? at : guides.Count - 1;
        // 그림이 그대로면(이미 칠한 칸 위에 그음) 그리기 확정이 오지 않으므로, 획이 끝난 뒤 여기서 실행 취소 한 단계로
        Dispatcher.UIThread.Post(() =>
        {
            if (!_guideAdded) return;
            _guideAdded = false;
            PushUndo(_committed);
            ModelEdited(listChanged: false, refreshCanvas: false);
        }, DispatcherPriority.Background);
    }

    /// <summary>목록에서 고른 곧은 선을 캔버스에서 곡선 펜 손잡이(양 끝 점)로 다시 연다 — 확정하면 예전 칸을 지우고 고친 선을 그때 색으로 다시 칠함.</summary>
    private void EditGuide(int index)
    {
        if (index < 0 || index >= CurrentGuides.Count || _project is not { } p || _ctx.Project != p || p.IsStrokeActive) return;
        var g = CurrentGuides[index];
        var image = SelectedFace?.Canvas ?? _model.Front;
        var color = g.Cells.Select(c => image.Contains(c.X, c.Y) ? image.Get(c.X, c.Y) : default).FirstOrDefault(c => c.A > 0);
        if (color.A == 0) color = _ctx.Primary;
        _canvas.EditVectorPath(g.A, g.B, g.Width, [.. g.Cells.Select(c => new System.Drawing.Point(c.X, c.Y))], color, g);
        _canvas.Focus();
    }

    /// <summary>곧은 선 하나를 지운다(그림은 그대로, 실행 취소 한 단계).</summary>
    private void DeleteGuide(int index)
    {
        if (index < 0 || index >= CurrentGuides.Count || _project is { IsStrokeActive: true }) return;
        PushUndo();
        CurrentGuides.RemoveAt(index);
        _selectedGuide = -1;
        ModelEdited(listChanged: false, refreshCanvas: false);
    }

    /// <summary>곧은 선 목록(번호, 줄마다 지우기 단추)과 캔버스 위 선을 지금 캔버스 것으로.</summary>
    private void UpdateGuides()
    {
        var guides = CurrentGuides;
        if (_selectedGuide >= guides.Count) _selectedGuide = -1;
        _syncing = true;
        try
        {
            _guideList.Items.Clear();
            for (int i = 0; i < guides.Count; i++)
            {
                int index = i;
                var delete = Ui.IconButton(VectorIcon.Trash, UiStrings.PixelModel_GuideDelete, (_, _) => DeleteGuide(index));
                var row = new DockPanel();
                DockPanel.SetDock(delete, Dock.Right);
                row.Children.Add(delete);
                row.Children.Add(Ui.IconLabel(VectorIcon.LineDiagonal, UiStrings.FormatPixelModel_GuideLine(number: i + 1)));
                var item = new ListBoxItem { Content = row, Tag = i, Padding = new Thickness(6, 1) };
                // 줄을 누르면(지우기 단추 말고) 캔버스에서 손잡이로 다시 엶 — 이미 고른 줄도
                item.Tapped += (_, e) =>
                {
                    if (e.Source is Avalonia.Visual v && Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Button>(v, includeSelf: true) is not null) return;
                    EditGuide(index);
                };
                _guideList.Items.Add(item);
            }
            _guideList.SelectedIndex = _selectedGuide;
        }
        finally
        {
            _syncing = false;
        }
        _guidesEmpty.IsVisible = guides.Count == 0;
        _guideList.IsVisible = guides.Count > 0;
        UpdateGuideLines();
    }

    /// <summary>캔버스 위 곧은 선 — 칠한 칸을 지운 곳은 빼고 남은 토막만(<see cref="PixelModelGuide.Remaining"/>).</summary>
    private void UpdateGuideLines()
    {
        var image = SelectedFace?.Canvas ?? _model.Front;
        bool Painted(int x, int y) => image.Contains(x, y) && image.Get(x, y).A > 0;
        _canvas.VectorGuides = [.. CurrentGuides.SelectMany((g, i) => g.Remaining(Painted)
            .Select(r => ((IReadOnlyList<System.Numerics.Vector2>)[r.From, r.To], false, i == _selectedGuide)))];
    }

    /// <summary>색만 칠하기에서 같이 칠할 면.</summary>
    private static PixelModelPaintLink PaintLink
    {
        get => Enum.IsDefined((PixelModelPaintLink)App.Settings.PixelModelPaintLink) ? (PixelModelPaintLink)App.Settings.PixelModelPaintLink : PixelModelPaintLink.Visible;
        set => App.Settings.PixelModelPaintLink = (int)value;
    }

    /// <summary>'색만 칠하기' 옆 화살표 팝업: 같이 칠할 면 하나 고르기(고르면 색만 칠하기를 켬).</summary>
    private Flyout PaintLinkFlyout()
    {
        var panel = new StackPanel { Spacing = 2, Children = { Ui.Label(UiStrings.PixelModel_PaintLinkTitle, bold: true) } };
        foreach (var (link, text, tip) in new[]
                 {
                     (PixelModelPaintLink.Visible, UiStrings.PixelModel_PaintLinkVisible, UiStrings.PixelModel_PaintLinkVisibleTip),
                     (PixelModelPaintLink.Sides, UiStrings.PixelModel_PaintLinkSides, UiStrings.PixelModel_PaintLinkSidesTip),
                     (PixelModelPaintLink.Opposite, UiStrings.PixelModel_PaintLinkOpposite, UiStrings.PixelModel_PaintLinkOppositeTip),
                     (PixelModelPaintLink.All, UiStrings.PixelModel_PaintLinkAll, UiStrings.PixelModel_PaintLinkAllTip),
                 })
        {
            var choice = new RadioButton { Content = text, GroupName = "pixelmodel-paintlink", Foreground = AppTheme.TextBrush, IsChecked = PaintLink == link }.Tip(tip);
            var value = link;
            choice.IsCheckedChanged += (_, _) =>
            {
                if (choice.IsChecked != true) return;
                PaintLink = value;
                _colorOnly.IsChecked = true;
            };
            panel.Children.Add(choice);
        }
        return new Flyout { Placement = PlacementMode.BottomEdgeAlignedLeft, Content = panel };
    }

    /// <summary>
    /// 색만 칠하기로 바꾼 칸(<paramref name="old"/> → <paramref name="cel"/>, 둘 다 칠한 칸만)을 고른 다른 면(<see cref="PaintLink"/>)에도 칠한다 — 그 면에서도 칠한 칸만
    /// (모양은 그대로). 아직 그리지 않은(자동) 면은 먼저 자동 모양을 넣고(<see cref="AutoFill"/>와 같음) 칠한다. 다른 면을 바꿨으면 true.
    /// </summary>
    private bool PaintLinked(PixelModelFace? face, PixelImage cel, PixelImage old)
    {
        var link = PaintLink;
        if (_colorOnly.IsChecked != true || link == PixelModelPaintLink.Visible || _built is not { } built || built.Model.Faces.Count != _model.Faces.Count) return false;
        var builtFace = face is null ? null : built.Model.Faces[_selected];
        if (builtFace is not null && builtFace.Side != face!.Side) return false;
        // 그린 면인지 이미 본(또는 자동 모양을 넣은) 면
        var drawn = new HashSet<int>();
        var views = new Dictionary<int, PixelImage>();
        bool any = false;
        for (int y = 0; y < cel.Height; y++)
            for (int x = 0; x < cel.Width; x++)
            {
                var c = cel.Get(x, y);
                if (c.A == 0 || !old.Contains(x, y) || old.Get(x, y) is var o && (o.A == 0 || o == c)) continue;
                foreach (var (fi, tx, ty) in built.Model.LinkedCells(built.Solid, builtFace, x, y, link))
                {
                    PixelImage target;
                    if (fi < 0) target = _model.Front;
                    else
                    {
                        var mine = _model.Faces[fi];
                        var theirs = built.Model.Faces[fi];
                        if (mine.Side != theirs.Side || mine.Canvas.Width != theirs.Canvas.Width || mine.Canvas.Height != theirs.Canvas.Height) continue;
                        target = mine.Canvas;
                        // 자동 면은 그 칸이 자동 모양 안일 때 처음 한 번 자동 모양을 넣어 둔다(한 칸만 그린 면이 되어 모양이 바뀌지 않게)
                        if (!drawn.Contains(fi))
                        {
                            if (!mine.IsDrawn)
                            {
                                var view = views.TryGetValue(fi, out var seen) ? seen : views[fi] = built.Model.View(built.Solid, theirs);
                                if (!view.Contains(tx, ty) || view.Get(tx, ty).A == 0) continue;
                                for (int vy = 0; vy < view.Height; vy++)
                                    for (int vx = 0; vx < view.Width; vx++)
                                        if (mine.Accepts(vx, vy) && view.Get(vx, vy).A > 0) target.Set(vx, vy, view.Get(vx, vy));
                                any = true;
                            }
                            drawn.Add(fi);
                        }
                    }
                    if (!target.Contains(tx, ty) || target.Get(tx, ty) is var t && (t.A == 0 || t == c)) continue;
                    target.Set(tx, ty, c);
                    any = true;
                }
            }
        return any;
    }

    /// <summary>'색만 칠하기'를 캔버스 선택으로: 켜져 있으면 파란 테두리 안을 선택(그리기가 그 안으로만), 꺼지면 선택 해제. 그리는 중이면 다음에.</summary>
    private void ApplyColorOnly()
    {
        if (_project is not { } p || _ctx.Project != p || p.IsStrokeActive) return;
        var sel = _ctx.Selection;
        _syncing = true;
        try
        {
            if (PaintingShape && _shapePaintMask is { } mask) sel.Select(_ctx.EditImageOrEmpty, mask);
            else if (_colorOnly.IsChecked == true && _canvas.GuideRegion is { } region) sel.Select(_ctx.EditImageOrEmpty, region);
            else if (sel.HasSelection) sel.Deselect(_ctx.EditImageOrEmpty);
        }
        finally
        {
            _syncing = false;
        }
    }

    // ───────────── 미리보기 ─────────────

    /// <summary>덩어리와 삼각형 묶음을 뒤에서 다시 만든다(만드는 중이면 끝난 뒤 한 번 더).</summary>
    private void ScheduleBuild()
    {
        // 모델을 고치면 늘 여기로 온다 — 판 번호가 같으면 뒤에서 만든 덩어리가 지금 모델 그대로(CurrentSolid)
        _modelVersion++;
        if (_building)
        {
            _buildAgain = true;
            return;
        }
        _building = true;
        var snapshot = _model.Clone();
        int version = _modelVersion;
        Task.Run(() =>
        {
            var solid = snapshot.Build();
            return (snapshot, solid, solid.Mesh(), snapshot.InnerLayers(solid));
        }).ContinueWith(t => Dispatcher.UIThread.Post(() =>
        {
            _building = false;
            if (t.IsCompletedSuccessfully)
            {
                var (model, solid, mesh, inner) = t.Result;
                _built = (model, solid);
                _builtVersion = version;
                _mesh = mesh;
                // 맞춤 범위 = 칸 상자 전체(정면·깊이 그대로 — 그리는 동안 크기가 흔들리지 않게)
                _fit = new ModelBounds(new System.Numerics.Vector3(-model.Width / 2f, -model.Height / 2f, -model.Depth / 2f),
                    new System.Numerics.Vector3(model.Width / 2f, model.Height / 2f, model.Depth / 2f));
                _summary.Text = UiStrings.FormatPixelModel_Summary(cells: solid.Count, faces: model.Faces.Count);
                // 정면·뒷면 안쪽 면(깊이 가운데를 파내 생긴 숨은 앞·뒤 면)은 덩어리를 만든 뒤 정해진다 — 바뀌면 목록을 고치고 한 번 더 만든다
                if (_project is not { IsStrokeActive: true } && model.Width == _model.Width && model.Height == _model.Height && model.Depth == _model.Depth
                    && _model.ApplyInner(inner))
                {
                    RefreshList();
                    _committed = _model.Clone();
                    _buildAgain = true;
                }
                UpdateGhostLayer();
                UpdateShapeGuide();
                UpdateNet();
                RenderPreview();
            }
            if (_buildAgain)
            {
                _buildAgain = false;
                ScheduleBuild();
            }
        }), TaskScheduler.Default);
    }

    private void Face(double yaw, double pitch)
    {
        (_yaw, _pitch, _roll) = (yaw, pitch, 0);
        RenderPreview();
    }

    /// <summary>빛을 단면 자리 쪽으로 둔다(3D 모델 가져오기와 같은 계산 — 방향이 없으면 그대로).</summary>
    private void PlaceLight()
    {
        if (ModelOrbitGizmo.LightAngles(_lightPlane, _lightFraction, _lightTurn) is { } light)
            (_lightYaw, _lightPitch, _lightBack) = light;
        RenderPreview();
    }

    private void ToggleSpin()
    {
        if (_spinTimer.IsEnabled) _spinTimer.Stop();
        else _spinTimer.Start();
        _spin.Content = Ui.Icon(_spinTimer.IsEnabled ? VectorIcon.Pause : VectorIcon.Play, 14);
    }

    /// <summary>
    /// 미리보기 그리기 설정 전부: 크기·보는 각도·빛·밝기와 픽셀 다듬기·외곽선 — '3D로 그리기'로 3D 모델 가져오기 창에 그대로 넘겨(<see cref="ModelImportDialog.ApplyLook"/>,
    /// 맞춤 범위는 <see cref="Fit"/>) 미리보기와 같은 그림으로 시작한다.
    /// </summary>
    public ModelRenderSettings Look => new()
    {
        // 칸 하나가 결과 2~3픽셀쯤(픽셀 그림처럼 또렷하게)
        Width = PreviewSize,
        Height = PreviewSize,
        Projection = ModelProjection.Orthographic,
        Zoom = 1,
        Yaw = (float)_yaw,
        Pitch = (float)_pitch,
        Roll = (float)_roll,
        LightYaw = (float)_lightYaw,
        LightPitch = (float)_lightPitch,
        LightBack = _lightBack,
        LightMode = LightMode,
        Ambient = 0.5f,
        LightStrength = 0.7f,
        ShadeSteps = 0,
        Textures = true,
        Supersample = SmoothLevels[Math.Clamp(_smooth.SelectedIndex, 0, SmoothLevels.Length - 1)],
        HardAlpha = _hardAlpha.On(),
        Colors = (int)_colorCount.NumValue() == 1 ? 2 : (int)_colorCount.NumValue(),
        OutlineOuter = _outer.On(),
        OutlineOutside = _outside.On(),
        OutlineInner = _inner.On(),
        OutlineCrease = _creaseOn.On() ? (float)_crease.NumValue() : 0,
        OutlineColorEdge = _colorEdgeOn.On() ? (float)_colorEdge.NumValue() : 0,
        OutlineObjects = (ModelOutlineObjects)Math.Max(0, _outlineObjects.SelectedIndex),
        OutlineWidth = (int)_outlineWidth.NumValue(),
        OutlineColorMode = _outlineColorMode.SelectedIndex == 1 ? ModelOutlineColor.Darken : ModelOutlineColor.Fixed,
        OutlineColor = _outlineColorValue,
        OutlineDarken = (float)_darken.NumValue() / 100f,
    };

    private int PreviewSize => Math.Clamp((int)Math.Ceiling(_fit.Radius * 2 * 2.4), 48, 320);

    /// <summary>미리보기의 맞춤 범위(칸 상자 전체 — 3D로 그릴 때도 이 범위로 맞춰 미리보기와 같은 크기·자리).</summary>
    public ModelBounds Fit => _fit;

    /// <summary>다듬기·외곽선 칸이 바뀜: 쓸 수 없는 칸을 끄고, 다음 창의 처음 값으로 남기고, 다시 그린다.</summary>
    private void LookChanged()
    {
        SyncLook();
        s_lastLook = Look;
        RenderPreview();
    }

    /// <summary>켠 외곽선에 따라 딸린 칸을 켜고 끈다(3D 모델 가져오기와 같음).</summary>
    private void SyncLook()
    {
        bool outline = _outer.On() || _inner.On() || _creaseOn.On() || _colorEdgeOn.On() || _outlineObjects.SelectedIndex > 0;
        _outside.IsEnabled = _outer.On();
        _crease.IsEnabled = _creaseOn.On();
        _colorEdge.IsEnabled = _colorEdgeOn.On();
        _outlineWidth.IsEnabled = _outlineColorMode.IsEnabled = outline;
        _outlineColor.IsEnabled = outline && _outlineColorMode.SelectedIndex == 0;
        _darken.IsEnabled = outline && _outlineColorMode.SelectedIndex == 1;
    }

    private void PickOutlineColor()
    {
        if (Ui.PickColor(this, _outlineColorValue, UiStrings.Model_OutlineColorPick) is not { } c) return;
        SetOutlineColor(c.WithAlpha(255));
        LookChanged();
    }

    private void SetOutlineColor(Color32 c)
    {
        _outlineColorValue = c;
        _outlineColor.Content = new Border
        {
            Width = 28,
            Height = 14,
            CornerRadius = new CornerRadius(2),
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            Background = AppTheme.Brush(c.ToColor()),
        };
    }

    private void RenderPreview()
    {
        var fit = _fit;
        var look = Look;
        _preview.SetOrientation(look);
        _preview.ShowLight = look.LightMode != ModelLightMode.None;
        // '3D 원본'이면 같은 각도·빛으로 미리보기 칸 크기에 맞춰 부드럽게(겹쳐 그리는 테두리도 이 설정으로 비춤)
        bool smooth = _smoothView.IsChecked == true;
        var settings = smooth ? ModelImportDialog.OriginalSettings(look, PreviewSide, 4) : look;
        _preview.SetLightPlane(_lightPlane, _lightFraction, _lightTurn);
        if (_mesh is not { } mesh) return;
        if (_rendering)
        {
            _renderAgain = true;
            return;
        }
        _rendering = true;
        Task.Run(() => smooth ? ModelRenderer.RenderLayers(mesh, settings, fit).Image : ModelRenderer.Render(mesh, settings, fit)).ContinueWith(t => Dispatcher.UIThread.Post(() =>
        {
            _rendering = false;
            if (t.IsCompletedSuccessfully)
            {
                _preview.Show(t.Result);
                _shown = (settings, fit);
                UpdateHighlight();
            }
            if (_renderAgain)
            {
                _renderAgain = false;
                RenderPreview();
            }
        }), TaskScheduler.Default);
    }

    /// <summary>상자 모서리 12개(꼭짓점 번호 쌍 — 번호의 비트 0·1·2 = x·y·z 쪽).</summary>
    private static readonly (int A, int B)[] BoxEdges = [(0, 1), (2, 3), (4, 5), (6, 7), (0, 2), (1, 3), (4, 6), (5, 7), (0, 4), (1, 5), (2, 6), (3, 7)];

    /// <summary>
    /// 미리보기에 겹칠 선: 캔버스에서 가리키는 칸이 3D의 어느 칸인지 노란 테두리 상자로, 가리키는 칸이 없으면 고른 면이 3D에서 차지하는 곳의 테두리를
    /// '정면에서 이 면'·캔버스와 같은 색(묶음이 하나면 파랑, 높이가 다른 면마다 묶음 색)으로('면 표시'를 끄면 없음). 아직 미리보기가 없으면 지움.
    /// </summary>
    private void UpdateHighlight()
    {
        _preview.SetLabels([]);
        if (_shown is not { } shown || _built is not { } built || _selected >= built.Model.Faces.Count)
        {
            _preview.SetHighlight([]);
            return;
        }
        var face = _selected < 0 ? null : built.Model.Faces[_selected];
        System.Numerics.Vector2 Project(System.Numerics.Vector3 p) => ModelRenderer.ProjectOrthographic(p, shown.Settings, shown.Fit);
        if (_hoverCell is not { } cell || built.Model.Pick(built.Solid, face, cell.X, cell.Y) is not { } v)
        {
            // 몫 창이 열려 있으면 맞은편 면과 나누는 곳(몫 태그와 같은 색)
            if (_shareDivider is { } share && share < built.Model.Faces.Count)
            {
                var color = ShareBrushes().GetValueOrDefault(share) is ISolidColorBrush b ? b.Color : AppTheme.FavoriteColor;
                _preview.SetHighlight([.. built.Model.ShareDivider(share).Select(l => (Project(l.A), Project(l.B), (Color?)color))]);
                // 나눠 맡는 두 면의 이름과 칸 수를 각자 맡은 칸 가운데에(예: "위 · 3칸", "아래 · 5칸")
                _preview.SetLabels([.. built.Model.ShareLabels(share)
                    .Select(l => (Face: l.Face, At: Project(l.At), Cells: l.Face < 0 ? built.Model.FrontShare() : built.Model.Share(built.Model.Faces[l.Face])))
                    .Where(l => l.Cells is > 0)
                    .Select(l => (l.At, (l.Face < 0 ? UiStrings.PixelModel_Front : FaceName(built.Model.Faces[l.Face])) + " · "
                        + UiStrings.FormatPixelModel_ShareCells(cells: l.Cells!.Value), color))]);
                return;
            }
            // 전개도에서 가리킨 면이 있으면 그 면(면 표시가 꺼져 있어도), 아니면 고른 면
            if (_netHover is >= 0 and var netFace && netFace < built.Model.Faces.Count) face = built.Model.Faces[netFace];
            else if (_faceOutline.IsChecked != true) face = null;
            if (face is not null && (_outline is not { } o || o.Solid != built.Solid || o.Face != face))
                _outline = (built.Solid, face, built.Model.FaceOutline(built.Solid, face));
            _preview.SetHighlight(face is null || _outline is not { } outline ? [] : [.. outline.Lines
                .Select(l => (Project(l.A), Project(l.B), (Color?)(l.Group < 0 ? AppTheme.AccentColor : SurfaceColors[l.Group % SurfaceColors.Length])))]);
            return;
        }
        var box = built.Solid.CellBox(v.X, v.Y, v.Z);
        var corners = new System.Numerics.Vector2[8];
        for (int i = 0; i < 8; i++)
            corners[i] = Project(new System.Numerics.Vector3((i & 1) == 0 ? box.Min.X : box.Max.X, (i & 2) == 0 ? box.Min.Y : box.Max.Y, (i & 4) == 0 ? box.Min.Z : box.Max.Z));
        _preview.SetHighlight([.. BoxEdges.Select(e => (corners[e.A], corners[e.B], (Color?)null))]);
    }

    // ───────────── 파일 ─────────────

    private static FileFilter Filter => new(UiStrings.PixelModel_FileFilter, "*" + PixelModelFile.Extension);

    private void ResetModel()
    {
        if (Ui.Ask(this, UiStrings.PixelModel_ResetQuestion, UiStrings.PixelModel_Reset, MessageButtons.OKCancel, MessageIcon.Warning) != DialogResult.OK) return;
        StopShapeTool();
        _selectedShape = -1;
        PushUndo();
        _model = new PixelModel(new PixelImage(_model.Width, _model.Height), _model.Depth);
        _selected = -1;
        ModelEdited(listChanged: true);
    }

    private void OpenFile()
    {
        if (Ui.OpenFile(this, UiStrings.PixelModel_Open, null, Filter) is not { } path) return;
        try
        {
            var loaded = PixelModelFile.Load(path);
            StopShapeTool();
            _selectedShape = -1;
            PushUndo();
            _model = loaded;
            _selected = -1;
            ModelEdited(listChanged: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Ui.Error(this, UiStrings.FormatPixelModel_OpenFailed(message: ex.Message));
        }
    }

    private void SaveFile()
    {
        if (Ui.SaveFile(this, UiStrings.PixelModel_Save, null, "model" + PixelModelFile.Extension, PixelModelFile.Extension, Filter) is not { } path) return;
        try
        {
            PixelModelFile.Save(_model, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, UiStrings.FormatPixelModel_SaveFailed(message: ex.Message));
        }
    }

    /// <summary>
    /// 지금 모델의 덩어리: 뒤에서 만든 것(<see cref="ScheduleBuild"/>)이 지금 모델 그대로면 그것을, 아니면 사본을 작업 스레드에서 만든다(오래 걸리면 덮개).
    /// 덩어리는 모델 사본에서 만든 것이라 작업 스레드에서 읽어도 된다.
    /// </summary>
    private PixelModelSolid CurrentSolid()
    {
        if (_built is { } built && _builtVersion == _modelVersion) return built.Solid;
        var snapshot = _model.Clone();
        return WorkOverlay.Run(this, UiStrings.Busy_Exporting, _ => snapshot.Build());
    }

    /// <summary>지금 모델을 GLB(glTF 2.0 바이너리)로 저장한다: 미리보기·'3D로 그리기'와 같은 메시(1칸 = 1단위, 칸 색은 꼭짓점 색, 칠한 3D 도형은 텍스처).</summary>
    private void ExportGlb()
    {
        var solid = CurrentSolid();
        if (solid.Count == 0)
        {
            Ui.Info(this, UiStrings.PixelModel_Empty);
            return;
        }
        if (Ui.SaveFile(this, UiStrings.PixelModel_ExportGlb, null, "model" + GltfWriter.Extension, GltfWriter.Extension,
                new FileFilter(UiStrings.PixelModel_GlbFilter, "*" + GltfWriter.Extension)) is not { } path) return;
        try
        {
            // 장면 만들기·쓰기는 작업 스레드에서(오래 걸리면 덮개 — 그동안 편집을 막는다)
            string name = Path.GetFileNameWithoutExtension(path);
            WorkOverlay.Run(this, UiStrings.Busy_Exporting, _ => GltfWriter.Write(solid.Scene(name), path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, UiStrings.FormatPixelModel_SaveFailed(message: ex.Message));
        }
    }

    // ───────────── 키 ─────────────

    private void OnPreviewKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled || e.Source is TextBox) return;
        bool cmd = Ui.HasCommand(e.KeyModifiers), shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift), alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        // 캔버스 크기·변형 모드: Enter = 적용, Esc = 취소(창을 닫지 않음) — 메인 창과 같음
        if (_ctx.IsCanvasResizing || _ctx.IsTransforming)
        {
            if (e.Key == Key.Enter && !cmd && !shift)
            {
                _ctx.CommitFloating();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Escape)
            {
                if (_ctx.IsCanvasResizing) _ctx.CancelCanvasResize();
                else _ctx.CancelTransform();
                e.Handled = true;
                return;
            }
        }
        switch (e.Key)
        {
            case Key.C when cmd && alt:
                if (_ctx.BeginCanvasResize() is null) _canvas.Focus();
                break;
            case Key.Z when cmd && !shift:
                if (_ctx.IsCanvasResizing) _ctx.CancelCanvasResize();
                else Undo();
                break;
            case Key.Z when cmd && shift:
            case Key.Y when cmd:
                Redo();
                break;
            default:
                // 도구·브러시 크기·대칭·색 바꾸기 등은 메인 창과 같은 단축키(사용자가 바꾼 키 포함 — MainForm.RunCanvasShortcut). 이 만들기에 없는 도구 키는 넘긴다.
                if (_canvasKeys?.Invoke(e, _ctx, ToolAllowed) != true) return;
                break;
        }
        e.Handled = true;
    }

    /// <summary>이 만들기의 도구 막대에 있는 도구(글씨·피벗·자르기는 면 캔버스에 쓰지 않음).</summary>
    private static bool ToolAllowed(ToolKind tool) => tool is not (ToolKind.Text or ToolKind.Pivot or ToolKind.Slice or ToolKind.Region);
}

/// <summary>'정면에서 이 면': 정면 그림을 흐리게 크게 보이고, 고른 면이 드러나는 칸을 파란 테두리로 표시한다.</summary>
internal sealed class FrontSpotView : Control
{
    private WriteableBitmap? _bmp;
    private IReadOnlyList<(int X, int Y)> _marks = [], _others = [];
    private IReadOnlyList<Color>? _markColors;

    /// <param name="marks">고른 면이 드러나는 칸(파랑).</param>
    /// <param name="others">같은 쪽 다른 겹의 칸(노랑).</param>
    /// <param name="markColors">칸마다 색(<paramref name="marks"/>와 같은 차례 — 한 캔버스 안의 높이가 다른 면을 캔버스 테두리와 같은 색으로), null이면 모두 파랑.</param>
    public void Show(PixelImage front, IReadOnlyList<(int X, int Y)> marks, IReadOnlyList<(int X, int Y)> others, IReadOnlyList<Color>? markColors = null)
    {
        if (_bmp is { } old && old.PixelSize.Width == front.Width && old.PixelSize.Height == front.Height) ImageUtil.CopyToBitmap(front, old);
        else
        {
            _bmp?.Dispose();
            _bmp = ImageUtil.ToBitmap(front);
        }
        _marks = marks;
        _others = others;
        _markColors = markColors;
        InvalidateVisual();
    }

    /// <summary>칸마다 상자를 긋지 않고, 같은 색 칸 묶음을 한 면처럼 옅게 칠하고 묶음 바깥 테두리만 긋는다.</summary>
    public override void Render(DrawingContext g)
    {
        g.FillRectangle(AppTheme.BackBrush, new Rect(Bounds.Size));
        if (_bmp is null) return;
        Rect dest;
        using (g.PushOpacity(0.6))
            dest = ImageUtil.DrawFitted(g, _bmp, new Rectangle(0, 0, _bmp.PixelSize.Width, _bmp.PixelSize.Height), new Rect(Bounds.Size).Deflate(4), checker: true);
        double s = dest.Width / _bmp.PixelSize.Width;
        Rect Cell(int x, int y) => new(dest.X + x * s, dest.Y + y * s, s, s);
        CellRegion.Draw(g, _others, Cell, AppTheme.FavoriteColor, 70, 1.5);
        foreach (var group in _marks.Select((m, i) => (m, Color: _markColors is { } c && i < c.Count ? c[i] : AppTheme.AccentColor)).GroupBy(t => t.Color))
            CellRegion.Draw(g, group.Select(t => t.m), Cell, group.Key, 150, 2);
    }
}

/// <summary>'문서 그림을 정면으로'가 고를 열린 문서 하나: 탭 이름과 그 문서 그림(빈 둘레를 잘라 냄 — 없거나 너무 크면 null과 알림 글)을 읽는 함수.</summary>
public sealed record DocumentFront(string Name, Func<(PixelImage? Image, string? Error)> Read);
