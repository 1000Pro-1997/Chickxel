using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App;

/// <summary>
/// 캔버스 보기 상태(화면 크기와 무관): 확대율, 화면 가운데가 가리키는 그림 좌표(캔버스 좌표 — 부위 화면이면 부위 기준), 그림 전체가 화면 안에 보였는지.
/// </summary>
public readonly record struct CanvasView(int Zoom, double CenterX, double CenterY, bool WholeVisible);

/// <summary>캔버스 경계 밖 그림의 화면 표시. 저장된 픽셀이나 내보내기에는 영향이 없다.</summary>
public enum OutsideImageView { Opaque, Translucent, Hidden }

/// <summary>
/// 픽셀 캔버스: 현재 프레임 한 장(보이는 레이어 합성)을 정수 배율(1~64)로 보여 주고, 현재 레이어의 셀에 그린다.
/// 체커 배경, 픽셀/타일 격자, 타일 모드(5×5, 큰 그림은 3×3 반복), 대칭 안내선, 피벗, 9-slice 안내선(부위), 선택 영역, 양파 껍질,
/// H 누르는 동안 이전 프레임 보기, 변형 모드(Ctrl+T)의 주황 테두리·손잡이(옮기기·크기·자유 변형·회전·회전 중심 끌기, 우클릭 = 회전·뒤집기 메뉴·그림만 옮기기·여백),
/// 캔버스 크기 모드(Ctrl+Alt+C)의 하늘색 캔버스 테두리·손잡이(가장자리, Ctrl = 그림 크기도 함께)와 그림 옮기기,
/// 레이어 크기 모드(Alt+Shift+C)의 같은 테두리·손잡이(레이어 자리에 붙어 지금 레이어만 늘이고 줄임)와 레이어 옮기기.
/// <para>
/// 부위를 고르면 캔버스 = 그 부위(부위 크기, 부위 안 좌표로 그림)이고 프레임의 나머지는 흐리게 둘레에 보인다.
/// 그룹을 고르면 프레임 합성을 보며 부위를 배치한다: 올린 부위 테두리·이름, 끌어서 옮기기(놓으면 실행취소 한 단계),
/// 방향키로 1px(Shift 8px) 옮기기, 더블클릭으로 그 부위 고르기.
/// </para>
/// </summary>
public sealed partial class PixelCanvas : Control
{
    public static readonly int[] ZoomLevels = [1, 2, 3, 4, 5, 6, 8, 10, 12, 16, 20, 24, 32, 40, 48, 64];

    private enum DragMode { None, Pan, Stroke, Shape, Gradient, Fill, Picker, Marquee, Lasso, LassoFill, MoveSelection, MoveLayer, MoveText, Pivot, Arrange, Slice,
        TransformMove, TransformScale, TransformMargin, TransformImageMove, TransformRotate, TransformPivot, TransformGizmo, CanvasResizeEdge, CanvasResizeMove,
        TextCreate, TextSelect, TextResize, TextMoveBox, Tile, CurvePen, CurvePenHandle, Box, Model3D, Region }

    /// <summary>변형 모드에서 화면 위치가 가리키는 것.</summary>
    private enum TransformHit { None, Move, Scale, Rotate, Pivot }

    /// <summary>9-slice 도구로 끄는 테두리 선.</summary>
    private enum SliceEdge { None, Left, Top, Right, Bottom }

    private static readonly ImmutableDashStyle Dash = new([4.0, 2.0], 0);
    private static readonly IPen BorderPen = AppTheme.Pen(AppTheme.BorderColor);
    private static readonly IPen MirrorPen = AppTheme.Pen(Color.FromArgb(200, 255, 90, 160), 1.5, Dash);
    private static readonly IPen SliceBorderPen = AppTheme.Pen(Color.FromArgb(220, 90, 220, 120), 1, Dash);
    /// <summary>9-slice 도구: Unity 스프라이트 편집기처럼 초록 실선과 손잡이.</summary>
    private static readonly IPen SliceEditPen = AppTheme.Pen(Color.FromArgb(255, 60, 230, 90), 1);
    private static readonly IPen SliceEditActivePen = AppTheme.Pen(Color.FromArgb(255, 160, 255, 170), 2);
    private static readonly IBrush SliceHandleBrush = AppTheme.Brush(Color.FromArgb(255, 60, 230, 90));
    private static readonly IPen SliceHandlePen = AppTheme.Pen(Color.FromArgb(255, 10, 40, 15), 1);
    private static readonly IPen FrameBoundsPen = AppTheme.Pen(Color.FromArgb(110, 255, 255, 255), 1, Dash);
    private static readonly IPen PartFaintPen = AppTheme.Pen(Color.FromArgb(90, 255, 255, 255), 1, Dash);
    private static readonly IPen PartHoverPen = AppTheme.Pen(AppTheme.AccentColor, 1.5, Dash);
    private static readonly IPen PartSelectedPen = AppTheme.Pen(AppTheme.AccentColor, 2);
    /// <summary>자유 선택: 지금 놓으면 선택될 영역 테두리(파란 점선, 어두운 바탕선 위).</summary>
    private static readonly IPen LassoPreviewPen = AppTheme.Pen(Color.FromRgb(90, 170, 255), 1.5, Dash);
    private static readonly IPen LassoPreviewBackPen = AppTheme.Pen(Color.FromArgb(150, 0, 0, 0), 2.5);
    /// <summary><see cref="GuideRegion"/> 테두리(파란 실선, 어두운 바탕선 위).</summary>
    private static readonly IPen GuideRegionPen = AppTheme.Pen(Color.FromRgb(70, 160, 255), 1.5);
    /// <summary><see cref="VectorGuides"/> 선(강조색, 고른 것은 노랑).</summary>
    private static readonly IPen VectorGuidePen = AppTheme.Pen(AppTheme.AccentColor, 1.5);
    private static readonly IPen VectorGuideSelectedPen = AppTheme.Pen(AppTheme.FavoriteColor, 2.5);
    /// <summary>파일 끌어 오기: 캔버스 둘레 강조(강조색)와 그림이 들어갈 자리(강조색 점선, 옅게 채움).</summary>
    private static readonly IPen DropHighlightPen = AppTheme.Pen(Color.FromArgb(200, AppTheme.AccentColor.R, AppTheme.AccentColor.G, AppTheme.AccentColor.B), 2);
    private static readonly IPen DropGhostPen = AppTheme.Pen(AppTheme.AccentColor, 1.5, Dash);
    private static readonly IBrush DropGhostBrush = AppTheme.Brush(Color.FromArgb(40, AppTheme.AccentColor.R, AppTheme.AccentColor.G, AppTheme.AccentColor.B));
    /// <summary>
    /// 변형 모드: 변형한 사각형 테두리(점선, 어두운 바탕선 위)·손잡이·회전 중심 — 지금 셀 변형(Ctrl+T)은 파랑, 레이어 전체 변형(Alt+Shift+C)은 주황.
    /// 선택 개미 줄·올가미 미리보기(옅은 파랑 점선)와 구별된다.
    /// </summary>
    private static readonly Color TransformCelColor = Color.FromRgb(40, 140, 255);
    private static readonly Color TransformLayerColor = Color.FromRgb(255, 168, 0);
    private static readonly ImmutableDashStyle TransformDash = new([5.0, 3.0], 0);
    private static readonly IPen TransformCelPen = AppTheme.Pen(TransformCelColor, 1.5, TransformDash);
    private static readonly IPen TransformLayerPen = AppTheme.Pen(TransformLayerColor, 1.5, TransformDash);
    private static readonly IPen TransformBackPen = AppTheme.Pen(Color.FromArgb(170, 0, 0, 0), 3);
    private static readonly IBrush TransformCelBrush = AppTheme.Brush(TransformCelColor);
    private static readonly IBrush TransformLayerBrush = AppTheme.Brush(TransformLayerColor);
    private static readonly IPen TransformHandlePen = AppTheme.Pen(Color.FromArgb(230, 20, 12, 0), 1);
    /// <summary>캔버스 크기 모드: 새 캔버스 테두리(하늘색 점선)와 흰 손잡이 — 변형 모드(색으로 채운 작은 손잡이)와 구별된다.</summary>
    private static readonly IPen CanvasResizePen = AppTheme.Pen(Color.FromRgb(60, 210, 255), 1.5, new ImmutableDashStyle([5.0, 3.0], 0));
    private static readonly IBrush CanvasResizeHandleBrush = AppTheme.Brush(Colors.White);
    private static readonly IPen CanvasResizeHandlePen = AppTheme.Pen(Color.FromRgb(0, 120, 170), 1.5);
    /// <summary>캔버스 크기 모드에서 손잡이를 우클릭으로 끄는 동안(여백 = 캔버스 가장자리만): 노란 점선 테두리와 바깥쪽 화살표 손잡이.</summary>
    private static readonly Color CanvasResizeMarginColor = Color.FromRgb(255, 210, 60);
    private static readonly IPen CanvasResizeMarginPen = AppTheme.Pen(CanvasResizeMarginColor, 1.5, new ImmutableDashStyle([5.0, 3.0], 0));
    private static readonly IBrush CanvasResizeMarginBrush = AppTheme.Brush(CanvasResizeMarginColor);
    private static readonly IPen CanvasResizeArrowPen = new ImmutablePen(AppTheme.Brush(Color.FromRgb(90, 60, 0)), 1.2, lineJoin: PenLineJoin.Miter);
    private static readonly IBrush LabelBrush = AppTheme.Brush(Color.FromArgb(200, 0, 0, 0));
    private static readonly IPen PivotActivePen = AppTheme.Pen(Colors.White, 1.5);
    private static readonly IPen PivotPen = AppTheme.Pen(Color.FromArgb(255, 255, 120, 80), 1.5);
    /// <summary>그룹 화면에서 부위마다의 피벗(파란색, 프레임 피벗보다 작게).</summary>
    private static readonly IPen PartPivotPen = AppTheme.Pen(Color.FromRgb(90, 170, 255), 1.5);
    private static readonly IBrush PartPivotBrush = AppTheme.Brush(Color.FromRgb(90, 170, 255));
    /// <summary>피벗 보기에서 대상이 아닌 일반 레이어·그룹·캔버스 피벗의 점(테두리는 <see cref="PivotPen"/>과 같은 주황).</summary>
    private static readonly IBrush OtherPivotBrush = AppTheme.Brush(Color.FromArgb(255, 255, 120, 80));
    private static readonly IPen PivotBackPen = AppTheme.Pen(Color.FromArgb(160, 0, 0, 0), 3.5);
    private static readonly IPen WhitePen = AppTheme.Pen(Colors.White);
    private static readonly IPen CursorWhitePen = AppTheme.Pen(Color.FromArgb(200, 255, 255, 255));
    private static readonly IPen CursorBlackPen = AppTheme.Pen(Color.FromArgb(200, 0, 0, 0));
    private static readonly IPen CursorOutlineBackPen = new ImmutablePen(AppTheme.Brush(Color.FromArgb(200, 0, 0, 0)), 3, null, PenLineCap.Square);
    private static readonly IPen CursorOutlineFrontPen = new ImmutablePen(AppTheme.Brush(Color.FromArgb(220, 255, 255, 255)), 1, null, PenLineCap.Square);
    /// <summary>대칭 유령 커서: 실제 커서보다 옅은 회색 윤곽.</summary>
    private static readonly IPen GhostOutlineBackPen = new ImmutablePen(AppTheme.Brush(Color.FromArgb(90, 0, 0, 0)), 3, null, PenLineCap.Square);
    private static readonly IPen GhostOutlineFrontPen = new ImmutablePen(AppTheme.Brush(Color.FromArgb(150, 200, 200, 200)), 1, null, PenLineCap.Square);
    private static readonly IBrush DimBrush = AppTheme.Brush(Color.FromArgb(70, 0, 0, 0));
    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);
    private static readonly Cursor SizeAllCursor = new(StandardCursorType.SizeAll);
    private static readonly Cursor CrossCursor = new(StandardCursorType.Cross);
    private static readonly Cursor ArrowCursor = new(StandardCursorType.Arrow);
    private static readonly Cursor SizeWeCursor = new(StandardCursorType.SizeWestEast);
    private static readonly Cursor SizeNsCursor = new(StandardCursorType.SizeNorthSouth);
    private static readonly Cursor SizeNwseCursor = new(StandardCursorType.TopLeftCorner);
    private static readonly Cursor SizeNeswCursor = new(StandardCursorType.TopRightCorner);
    private static readonly Cursor IbeamCursor = new(StandardCursorType.Ibeam);
    private static readonly Lazy<Cursor> RotateCursor = new(BuildRotateCursor);
    /// <summary>선택 도구 십자 커서(<see cref="SelectionCombine"/> 순서, <see cref="BuildSelectCursor"/>).</summary>
    private static readonly Lazy<Cursor>[] SelectCursors = [.. Enum.GetValues<SelectionCombine>().Select(m => new Lazy<Cursor>(() => BuildSelectCursor(m)))];
    /// <summary>스포이드 커서(<see cref="BuildPickerCursor"/>) — 픽셀로 정리 창의 "원본에서 색 추가"도 쓴다.</summary>
    internal static readonly Lazy<Cursor> PickerCursor = new(BuildPickerCursor);

    private readonly EditorContext _ctx;
    private WriteableBitmap? _floatingBmp;
    /// <summary>양파 껍질 사본(프레임 거리 −5~+5마다 재사용).</summary>
    private readonly Dictionary<int, OnionGhost> _ghosts = new();
    /// <summary>
    /// 보이는 그림(<see cref="EditorContext.ViewBitmap"/>)의 내용이 바뀌었을 수 있으면 늘어남. 렌더 결과는 무효화 뒤 다시 계산하거나 작업 결과가 와야만 바뀌고
    /// 그때마다 생성자에서 받는 이벤트(프로젝트·보기·현재·선택 변경, 타일 시계, 결과 도착)가 오므로, 같은 값이면 양파 껍질을 다시 물들이지 않는다.
    /// </summary>
    private int _viewStamp;
    private int _zoom = 8;
    private Point _offset;
    private readonly DispatcherTimer _antsTimer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private readonly DispatcherTimer _peekTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    /// <summary>합성 계산 중 로딩 아이콘을 돌리려고 다시 그리는 타이머(덮개가 보일 때만 돈다).</summary>
    private readonly DispatcherTimer _busyTimer = new() { Interval = RenderOverlay.FrameInterval };
    /// <summary>계산 중 덮개 위에 효과 없이 바로 보이는 그리는 중인 셀.</summary>
    private WriteableBitmap? _strokeBmp;
    private int _antsPhase;
    /// <summary>개미 줄 펜(무늬 위치 <see cref="_antsPhase"/> 0~7마다 하나).</summary>
    private static readonly IPen[] AntsPens = [.. Enumerable.Range(0, 8).Select(i => (IPen)AppTheme.Pen(Colors.Black, 1, new ImmutableDashStyle([4.0, 4.0], i)))];
    private bool _pendingCenter;
    /// <summary>가운데 놓기 예약 번호: <see cref="RestoreView"/>가 올리면 미뤄 둔 가운데 놓기는 건너뛴다.</summary>
    private int _centerVersion;

    // 드래그 상태
    private DragMode _drag;
    private MouseButton _dragButton;
    private Point _dragStartScreen, _lastScreen;
    private Point _startPx, _lastPx;
    private PixelImage? _strokeBase;
    /// <summary>
    /// 이동 도구로 일반 레이어 셀을 끄는 중(순환 끔): 캔버스 밖 그림까지 합친 셀 전체와 그 왼쪽 위(캔버스 좌표). 끄는 동안 셀 = 이 그림을 옮긴 자리의 캔버스 부분.
    /// </summary>
    private (PixelImage Image, Point Origin)? _moveFull;
    /// <summary>이동 도구(Ctrl을 누르는 동안의 임시 이동 도구 포함)를 우클릭으로 끄는 중: 그림만 옮기고 레이어 피벗은 제자리.</summary>
    private bool _moveKeepPivot;
    /// <summary>캔버스 밖 그림 비트맵(레이어마다): 원본 그림과 작업 그림 번호가 같으면 다시 채우지 않는다. 그리지 않게 된 레이어 것은 그릴 때 버린다.</summary>
    private readonly Dictionary<Layer, (PixelImage Source, int Version, WriteableBitmap Bitmap)> _outsideBmps = new(ReferenceEqualityComparer.Instance);
    /// <summary>이번 획이 캔버스 밖(지금 일반 레이어 셀의 캔버스 밖 그림)에도 칠하는 범위(캔버스 좌표, 칠하지 않으면 빈 사각형 — 누를 때 정함).</summary>
    private Rectangle _strokeOutside;
    private PixelPerfectStroke? _ppStroke;
    /// <summary>이번 획을 ㄱ자 4방향 선으로 잇는지(연필·그라데이션 연필·지우개 + 픽셀 잇기 ㄱ자 — 누를 때 정해 끝까지 쓴다).</summary>
    private bool _strokeOrthogonal;
    /// <summary>그라데이션 연필로 칠하는 획(오른쪽 버튼 지우개면 null — 연필처럼 지움). 그라데이션·모드·간격은 누를 때 정해 끝까지 쓴다.</summary>
    private GradientStroke? _gradientStroke;
    private Chickxel.Core.IO.GradientPreset _strokeGradient = EditorContext.DefaultPencilGradient;
    private GradientStrokeMode _strokeGradientMode;
    private int _strokeGradientInterval = GradientStroke.DefaultInterval;
    private Color32 _strokeColor, _strokeColor2, _replaceTarget;
    private bool _strokeLighten;
    private HashSet<Point>? _visited;
    /// <summary>이번 획이 강도·채널 지우기인지(<see cref="PartialErase"/>, 픽셀마다 한 번 — <see cref="_visited"/>로 셈).</summary>
    private bool _partialErase;
    private ToolKind _strokeTool;
    /// <summary>도형 도구 획의 모양(누를 때 정해 끝까지 씀).</summary>
    private ShapeStyle _strokeShape;
    /// <summary>
    /// 곡선: 끌어서 양 끝(A·B)을 정한 뒤 휘는 중(버튼은 떼어 있음, 그림에는 아직 안 칠하고 미리보기만).
    /// 처음 버튼으로 클릭(또는 Enter) = 확정, 반대 버튼·Esc·Ctrl+Z = 취소. 휘는 점 = <see cref="_curveThrough"/>(곡선 가운데가 지남).
    /// </summary>
    private (Point A, Point B, MouseButton Button)? _curve;
    private Point _curveThrough;
    private Pivot _pivotBefore;
    private SliceEdge _sliceEdge;
    /// <summary>9-slice 도구로 끄는 동안의 테두리(놓을 때 실행취소 한 단계로 반영).</summary>
    private SpriteBorder? _sliceDraft;
    /// <summary>끄는 9-slice의 대상(그룹 화면의 부위, 아니면 null = 현재 대상)과 그 이미지 좌표 사각형.</summary>
    private Layer? _slicePart;
    private Rectangle _sliceRect;
    private bool _dragMoved;
    private bool _altUsed;
    private KeyModifiers _mods;
    private Point? _hoverPx;
    /// <summary>브러시 커서를 보일 픽셀: 캔버스 안, 또는 캔버스 밖에도 그릴 수 있으면 그 범위 안(<see cref="_hoverPx"/>는 캔버스 안만).</summary>
    private Point? _cursorPx;
    private Point? _lastStrokeEnd;
    private Point _mouseScreen;
    /// <summary>자유 선택으로 끄는 중인 올가미 꼭짓점(이미지 좌표, 이어진 점들).</summary>
    private readonly List<Point> _lassoPath = new();
    /// <summary>올가미를 지금 놓으면 선택될 영역의 테두리 선분(이미지 좌표). 점이 늘면 버리고 그릴 때 다시 만든다.</summary>
    private List<(Point A, Point B)>? _lassoPreview;
    /// <summary>사각·원·자유 선택을 끄는 동안 새 영역을 합칠 방법(누를 때의 Shift·Alt로 정함).</summary>
    private SelectionCombine _selCombine;
    /// <summary>사각·원·자유 선택을 시작할 때의 선택 영역(끄는 동안 새 영역을 이것과 합침).</summary>
    private PixelMask _selBase;
    /// <summary>누를 때 Shift를 더하기·겹친 곳에 썼는지. 한 번 떼고 다시 눌러야 정사각형·정원 고정이 된다.</summary>
    private bool _selShiftForMode;
    /// <summary>스마트 선택 미리보기(마우스를 올린 칸·합치기마다): 누르면 새로 선택될 칸과 빠질 칸(이미지 좌표, 가로 구간). 선택·그림·설정이 바뀌면 버린다.</summary>
    private (Point At, SelectionCombine Combine, List<Rectangle> Added, List<Rectangle> Removed)? _wandPreview;
    /// <summary>스마트 선택 미리보기가 색을 재는 그림(보이는 레이어 기준이면 합성 사본을 한 번만 만든다).</summary>
    private PixelImage? _wandSource;
    private static readonly IBrush WandAddBrush = new SolidColorBrush(Color.FromArgb(110, 80, 170, 255));
    private static readonly IBrush WandRemoveBrush = new SolidColorBrush(Color.FromArgb(110, 255, 80, 80));
    /// <summary>모양 선택의 테두리 선분(이미지 좌표, 픽셀 모서리). 선택이 바뀌면 다시 만든다.</summary>
    private List<(Point A, Point B)>? _selectionOutline;
    /// <summary><see cref="_selectionOutline"/>을 화면 좌표로 그린 선(윤곽·확대·위치가 같으면 다시 쓴다 — 개미 줄 타이머는 펜 무늬만 바꾼다).</summary>
    private (List<(Point A, Point B)> Outline, int Zoom, Point Offset, StreamGeometry Geometry)? _selectionGeometry;
    /// <summary>원·마름모 브러시 커서 윤곽(중심 칸 왼쪽 위 모서리 기준 화면 좌표). 도장(모양·크기마다 하나)과 확대가 같으면 다시 쓴다.</summary>
    private (BrushFootprint Brush, int Zoom, StreamGeometry Geometry)? _brushOutline;
    private PixelMask? _guideRegion;
    private List<(Point A, Point B)>? _guideOutline;

    /// <summary>캔버스 위에 파란 실선 테두리로 보일 안내 영역(이미지 좌표, null이면 없음) — 픽셀로 3D 만들기의 '칠해도 모양이 그대로인 곳'.</summary>
    public PixelMask? GuideRegion
    {
        get => _guideRegion;
        set
        {
            _guideRegion = value;
            _guideOutline = null;
            InvalidateVisual();
        }
    }
    private IReadOnlyList<(PixelMask Region, Color Color)>? _guideSurfaces;
    private List<(List<(Point A, Point B)> Outline, PixelMask Region, IPen Pen)>? _guideSurfaceOutlines;

    /// <summary>
    /// 캔버스 위에 영역마다 그 색 실선 테두리로 보일 안내 영역들(이미지 좌표, 테두리는 영역 안쪽으로 조금 들여 그려 맞닿은 영역도 둘 다 보임, null이면 없음)
    /// — 픽셀로 3D 만들기에서 한 캔버스 안의 높이가 다른 면.
    /// </summary>
    public IReadOnlyList<(PixelMask Region, Color Color)>? GuideSurfaces
    {
        get => _guideSurfaces;
        set
        {
            _guideSurfaces = value;
            _guideSurfaceOutlines = null;
            InvalidateVisual();
        }
    }
    private IReadOnlyList<(IReadOnlyList<System.Numerics.Vector2> Points, bool Closed, bool Selected)>? _vectorGuides;

    /// <summary>캔버스 위에 가는 선으로 보일 벡터 모양들(이미지 좌표 꺾은선, 고른 것은 굵은 노랑, null이면 없음) — 픽셀로 3D 만들기의 곧은 선.</summary>
    public IReadOnlyList<(IReadOnlyList<System.Numerics.Vector2> Points, bool Closed, bool Selected)>? VectorGuides
    {
        get => _vectorGuides;
        set
        {
            _vectorGuides = value;
            InvalidateVisual();
        }
    }

    /// <summary>
    /// 설정하면 왼쪽 끌기가 도구 대신 사각형 고르기가 된다: 끄는 동안 사각형을 보이고, 떼면 고른 칸 사각형(이미지 좌표, 캔버스 밖으로 나가도 됨 — Shift = 정사각형)으로 부른다.
    /// 픽셀로 3D 만들기의 3D 도형 도구.
    /// </summary>
    public Action<Rectangle>? BoxPicked
    {
        get => _boxPicked;
        set
        {
            _boxPicked = value;
            UpdateCursor();
            InvalidateVisual();
        }
    }
    private Action<Rectangle>? _boxPicked;
    /// <summary>사각형 고르기에서 지금 끈 끝 칸.</summary>
    private Point _boxEnd;

    /// <summary>사각형 고르기 중 미리 볼 모양: 고른 사각형 → 칠해질 칸(이미지 좌표, null이면 사각형만) — 3D 도형을 정면에 비춘 모양.</summary>
    public Func<Rectangle, PixelMask?>? BoxPreview { get; set; }

    /// <summary>
    /// 설정하면 왼쪽 끌기가 도구 대신 칸 끌기가 된다: 누른 칸과 뗀 칸(이미지 좌표, 같으면 누르기만 함)으로 부른다 — 끄는 동안 <see cref="CellDragPreview"/> 모양을 보임.
    /// 픽셀로 3D 만들기의 3D 도형 옮기기. <see cref="BoxPicked"/>보다 먼저.
    /// </summary>
    public Action<Point, Point>? CellDragged
    {
        get => _cellDragged;
        set
        {
            _cellDragged = value;
            UpdateCursor();
            InvalidateVisual();
        }
    }
    private Action<Point, Point>? _cellDragged;

    /// <summary>칸 끌기 중 미리 볼 모양: 누른 칸·지금 칸 → 칸(이미지 좌표, null이면 없음).</summary>
    public Func<Point, Point, PixelMask?>? CellDragPreview { get; set; }

    /// <summary>칸 끌기의 기준점(움직이는 중이면 시작·끝 칸을 받아 새 기준점을 표시).</summary>
    internal Func<Point?, Point?, Avalonia.Point?>? CellDragCenter { get; set; }

    /// <summary>캔버스 끌기를 도구 대신 받는 중인지(사각형 고르기·칸 끌기).</summary>
    private bool DragTakenOver => _boxPicked is not null || _cellDragged is not null;

    /// <summary>칠하는 색으로 그은 선 도형이 칠해진 직후(실행 취소 단계가 닫히기 전) — 양 끝과 칠한 칸. 다른 도형·곡선은 알리지 않음.</summary>
    public event Action<DrawnVector>? VectorDrawn;

    /// <summary>
    /// 그은 곧은 선: 양 끝 칸 가운데(이미지 좌표), 선 두께, 칠한 칸, 다시 연 선이면 그때 넘긴 표(<see cref="EditVectorPath"/>, 아니면 null).
    /// </summary>
    public readonly record struct DrawnVector(System.Numerics.Vector2 A, System.Numerics.Vector2 B, float Width, IReadOnlyList<Point> Cells, object? Edits);

    /// <summary>그리는 곧은 선(선 도형, 연필 Shift+클릭 직선)의 시작·끝점(Shift 각도 고정 반영)·칠한 칸(획을 마칠 때 곧은 선으로 알림).</summary>
    private (Point Start, Point End, List<Point> Cells)? _shapeVector;
    /// <summary>그라데이션 도구로 끄는 중인 끝점(이미지 좌표, Shift 각도 고정 반영).</summary>
    private Point _gradientEnd;

    // 변형 모드 끌기: 시작할 때의 값, 잡은 손잡이(원본 기준 -1/0/1), 시작점(이미지 좌표), 회전 시작 각(라디안)과 회전 기준점(이미지 좌표, 왼쪽 = 회전 중심, 오른쪽 = 상자 가운데)
    private TransformParams _tfStart;
    private int _tfHx, _tfHy;
    private Avalonia.Point _tfStartImg;
    // 크기 끌기를 Ctrl로 자유 변형할 때 시작 꼭짓점(왼쪽 위, 오른쪽 위, 오른쪽 아래, 왼쪽 아래). 그림만 옮기기(우클릭 끌기): 이미 옮긴 양(px).
    private (double X, double Y)[] _tfStartCorners = [];
    private (double X, double Y) _tfImageMoved;
    private double _tfStartAngle;
    private (double X, double Y) _tfRotateCenter;

    // 캔버스 크기 모드 끌기: 잡은 손잡이(-1/0/1), 시작점(이미지 좌표), 시작할 때의 캔버스·그림 사각형,
    // 우클릭(여백 = 캔버스 가장자리만)인지, Ctrl(테두리 꼭짓점을 마음대로)인지와 그때 시작 꼭짓점(원래 프레임 좌표)
    private int _crHx, _crHy;
    private Avalonia.Point _crStartImg;
    private Rectangle _crStartCanvas, _crStartImage;
    private bool _crMargin;
    // Ctrl로 꼭짓점을 마음대로 옮길 때 시작 꼭짓점(원래 프레임 좌표): 여백 모양 / 원근 변형 모양과 원근 변형의 기준(캔버스·그림 사각형, 그림만 옮긴 양)
    private (double X, double Y)[] _crStartMarginQuad = [], _crStartWarpQuad = [];
    private (Rectangle Canvas, Rectangle Image, System.Drawing.Point Shift) _crWarpBase;
    // 그림 옮기기(그림 안쪽 끌기): 이미 옮긴 양(px)
    private System.Drawing.Point _crImageMoved;

    // 그룹 화면(부위 배치)
    private Layer? _arrangePart, _hoverPart;
    /// <summary>그룹 화면에서 클릭해 고른 부위(파란 실선, 방향키로 옮김). 빈 곳을 누르면 풀린다.</summary>
    private Layer? _selectedPart;
    private Point _arrangeStart, _arrangeOffset;

    public PixelCanvas(EditorContext ctx)
    {
        _ctx = ctx;
        Focusable = true;
        ClipToBounds = true;
        _antsTimer.Tick += (_, _) =>
        {
            _antsPhase = (_antsPhase + 1) % 8;
            if (_ctx.Selection.HasSelection) InvalidateVisual();
        };
        _peekTimer.Tick += (_, _) =>
        {
            if (PeekKey is { } key && KeyState.IsDown(key)) return;
            _peekTimer.Stop();
            PeekPrevious = false;
        };
        _busyTimer.Tick += (_, _) => InvalidateVisual();
        ctx.RenderUpdated += (_, _) => InvalidateVisual();
        // 렌더 결과를 무효로 하거나 바꾸는 길마다 오는 이벤트: 양파 껍질을 다시 물들이게 한다(_viewStamp).
        ctx.RenderUpdated += (_, _) => _viewStamp++;
        ctx.ProjectReplaced += (_, _) => _viewStamp++;
        ctx.ProjectChanged += (_, _) => _viewStamp++;
        ctx.ViewChanged += (_, _) => _viewStamp++;
        ctx.CurrentChanged += (_, _) => _viewStamp++;
        ctx.Selection.Changed += (_, _) => _viewStamp++;
        ctx.TileClockTick += () => _viewStamp++;

        ctx.ProjectReplaced += (_, _) =>
        {
            UpdateFloatingBitmap();
            _lastStrokeEnd = null;
            _curve = null;
            DropCurvePen();
            // 프로젝트가 열리며 캔버스가 막 보이게 된 경우 배치가 끝난 뒤 가운데 놓는다.
            CenterImage();
            PostCenterImage();
            InvalidateVisual();
        };
        ctx.ViewChanged += (_, _) =>
        {
            if (_ctx.HasProject) SyncShownView();
            _groupOutsideKey = null;
            if (!_ctx.IsArrangeParentSelected) _hoverPart = null;
            ResetWandPreview();
            InvalidateVisual();
        };
        ctx.Selection.Changed += (_, _) => { _selectionOutline = null; ResetWandPreview(); UpdateFloatingBitmap(); InvalidateVisual(); };
        ctx.OnionSkinChanged += (_, _) => InvalidateVisual();
        // 모양 펜: 다음 모양·(물들이기면) 기본색이 바뀌면 커서 미리보기를 다시 그린다.
        ctx.ShapePenChanged += (_, _) => { if (_ctx.Tool == ToolKind.ShapePen) InvalidateVisual(); };
        ctx.ColorsChanged += (_, _) => { if (_ctx.Tool == ToolKind.ShapePen && _ctx.ShapePenTint || _curvePen is not null) InvalidateVisual(); };
        ctx.ToolChanged += (_, _) => { CommitCurve(); UpdateCursor(); InvalidateVisual(); };
        // 곡선 펜: 레이어·프레임 바꾸기·저장·실행취소 같은 편집 확정 앞에 미리 보던 선을 지금 셀에 칠한다.
        ctx.CommittingEdits += (_, _) => CommitCurvePen();
        ctx.ToolOptionsChanged += (_, _) =>
        {
            // 휘는 중에 다른 모양을 고르면 지금 곡선을 확정한다.
            if (_ctx.ShapeKind != ShapeKind.Curve) CommitShapeCurve();
            // 곡선 펜: 손잡이로 고치지 않은 미리 보기는 새 허용치·모서리 각도로 다시 맞춘다.
            RefitCurvePen();
            ResetWandPreview();
            InvalidateVisual();
        };
        // 다른 셀로 가면 휘던 곡선은 버린다(그릴 셀이 바뀜). 곡선 펜의 미리 보기는 바꾸기 앞(CommittingEdits)에 칠하므로, 그 길을 거치지 않고 셀이 바뀐 경우만 버린다.
        ctx.CurrentChanged += (_, _) => { ResetWandPreview(); DropMovedCurvePen(); if (_curve is null) return; _curve = null; InvalidateVisual(); };
        ctx.TransformChanged += (_, _) =>
        {
            if (_drag == DragMode.None) UpdateCursor();
            InvalidateVisual();
        };
        ctx.CanvasResizeChanged += (_, _) =>
        {
            if (_drag == DragMode.None) UpdateCursor();
            InvalidateVisual();
        };
        ctx.TileStateChanged += (_, _) => InvalidateVisual();
        // 움직이는 타일: 보이는 그림이 바뀌면(합성은 이미 무효가 됨) 다시 그린다.
        ctx.TileClockTick += InvalidateVisual;
        ctx.TileMessage += (_, text) => Message?.Invoke(this, text);
        InitTextEditing();
    }

    /// <summary>키·창 비활성 처리기를 단 창(캔버스를 다른 칸으로 옮기면 떼었다 다시 단다 — 탭 묶음 나누기).</summary>
    private TopLevel? _keyTop;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _antsTimer.Start();
        // Alt를 누르고 떼면(캔버스에 포커스가 없어도) 커서를 스포이드로 바꾸거나 되돌린다. Ctrl(⌘)은 누르는 동안 임시 이동 도구.
        if (TopLevel.GetTopLevel(this) is { } top)
        {
            _keyTop = top;
            top.AddHandler(KeyDownEvent, OnWindowKey, RoutingStrategies.Tunnel, handledEventsToo: true);
            top.AddHandler(KeyUpEvent, OnWindowKey, RoutingStrategies.Tunnel, handledEventsToo: true);
            if (top is Window window) window.Deactivated += OnWindowDeactivated;
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        EndTempMove();
        SetCommandHeld(false);
        FinishTextEditing();
    }

    private void OnWindowKey(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.LeftAlt or Key.RightAlt && IsPointerOver)
            Dispatcher.UIThread.Post(UpdateCursor); // KeyState가 먼저 갱신된 뒤에
        // Alt를 임시 스포이드나 끌기(가운데 기준 등)에 쓰고 떼면 창의 단축 글자 처리가 메뉴를 열어(다음 Enter가 메뉴를 고름) 바로 닫고 캔버스로 돌아온다 —
        // 그 처리가 이 처리기보다 먼저 돌 수 있어 막을 수 없으므로 닫는다.
        if (e.Key is Key.LeftAlt or Key.RightAlt && e.RoutedEvent == KeyUpEvent && _altUsed)
        {
            _altUsed = false;
            Dispatcher.UIThread.Post(() =>
            {
                if (TopLevel.GetTopLevel(this) is not { } top) return;
                foreach (var menu in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(top).OfType<Menu>())
                    if (menu.IsOpen) menu.Close();
                Focus();
            });
        }
        // Shift+클릭 직선 미리보기·곡선의 원호(Shift)를 켜고 끈다.
        if (e.Key is Key.LeftShift or Key.RightShift && IsPointerOver && _drag == DragMode.None && (_lastStrokeEnd is not null || _curve is not null))
            Dispatcher.UIThread.Post(InvalidateVisual);
        // 곡선 펜: 끄는 중 Shift(시작–끝 직선)를 누르거나 떼면 자국을 다시 그린다.
        if (e.Key is Key.LeftShift or Key.RightShift && _drag == DragMode.CurvePen)
            Dispatcher.UIThread.Post(InvalidateVisual);
        if (IsCommandKey(e.Key))
        {
            SetCommandHeld(e.RoutedEvent == KeyDownEvent);
            if (e.RoutedEvent == KeyDownEvent) { if (IsPointerOver) BeginTempMove(); }
            else EndTempMove();
        }
        // 선택 도구: Shift·Alt를 누르거나 떼면 선택 안쪽 커서(옮기기 ↔ 새 선택 합치기)를 마우스를 움직이지 않아도 바꾼다.
        if (e.Key is Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt && _drag == DragMode.None && IsPointerOver
            && _ctx.HasProject && EditorContext.IsSelectionTool(_ctx.Tool) && ModifierOf(e.Key) is { } held)
        {
            _mods = e.RoutedEvent == KeyDownEvent ? _mods | held : _mods & ~held;
            UpdateCursor(ScreenToPixel(_mouseScreen));
            if (_ctx.Tool == ToolKind.MagicWand) InvalidateVisual();   // 미리보기가 합치기에 따라 바뀜
        }
        // 타일맵: Alt를 누르거나 떼면 마우스를 움직이지 않아도 바로 스포이드(커서·칸 미리보기)로 바꾼다.
        if (e.Key is Key.LeftAlt or Key.RightAlt && _drag == DragMode.None && IsPointerOver && _ctx.IsTilemapSelected)
        {
            _mods = e.RoutedEvent == KeyDownEvent ? _mods | KeyModifiers.Alt : _mods & ~KeyModifiers.Alt;
            InvalidateVisual();
        }
        // 변형·캔버스 크기를 끄는 도중 Ctrl(⌘)·Alt·Shift를 누르거나 떼면 마우스를 움직이지 않아도 바로 다시 센다(처음부터 그 키를 누르고 끈 것처럼).
        if (ModifierOf(e.Key) is { } modifier && _drag is DragMode.TransformScale or DragMode.TransformMargin or DragMode.TransformRotate or DragMode.CanvasResizeEdge)
        {
            _mods = e.RoutedEvent == KeyDownEvent ? _mods | modifier : _mods & ~modifier;
            if (modifier == KeyModifiers.Alt) _altUsed = true;   // 끄는 데 쓴 Alt를 떼도 메뉴가 열리지 않게
            if (_drag == DragMode.CanvasResizeEdge) DragCanvasResize(_mouseScreen);
            else DragTransform(_mouseScreen);
            InvalidateVisual();
        }
    }

    /// <summary>수정 키(Ctrl·⌘·Alt·Shift)면 그 수정자, 아니면 null.</summary>
    private static KeyModifiers? ModifierOf(Key key) => key switch
    {
        Key.LeftCtrl or Key.RightCtrl => KeyModifiers.Control,
        Key.LWin or Key.RWin => KeyModifiers.Meta,
        Key.LeftAlt or Key.RightAlt => KeyModifiers.Alt,
        Key.LeftShift or Key.RightShift => KeyModifiers.Shift,
        _ => null,
    };

    /// <summary>Ctrl(⌘)이 눌려 있는지(창 키·포인터 수정자로 갱신, 창이 비활성화되면 뗀 것으로) — 변형·캔버스 크기 모드 손잡이 위 커서용.</summary>
    private bool _commandHeld;

    private void SetCommandHeld(bool held)
    {
        if (_commandHeld == held) return;
        _commandHeld = held;
        // 변형·캔버스 크기 모드: 손잡이 위 커서가 자유롭게 옮기기(화살표)로 바뀐다.
        if ((_ctx.IsTransforming || _ctx.IsCanvasResizing) && _drag == DragMode.None && IsPointerOver) Dispatcher.UIThread.Post(UpdateCursor);
    }

    /// <summary>캔버스 크기 모드에서 손잡이를 우클릭으로 끌어 여백(캔버스 가장자리만)을 바꾸는 중인지 — 테두리가 노랗고 손잡이가 바깥쪽 화살표.</summary>
    private bool CanvasResizeMarginLook => _drag == DragMode.CanvasResizeEdge && _crMargin;

    /// <summary>변형 모드에서 손잡이를 우클릭으로 끌어 여백(상자 가장자리만)을 바꾸는 중인지 — 손잡이가 바깥쪽 화살표로 보인다.</summary>
    private bool TransformMarginLook => _drag == DragMode.TransformMargin;

    // ───────────── 임시 이동 도구(Ctrl/⌘를 누르는 동안) ─────────────

    /// <summary>Ctrl(⌘)을 누르기 전 도구(임시 이동 중이 아니면 null).</summary>
    private ToolKind? _tempMoveFrom;
    /// <summary>끄는 중에 Ctrl(⌘)을 뗐으면 끌기가 끝난 뒤 되돌린다.</summary>
    private bool _tempMoveEndPending;

    private static bool IsCommandKey(Key key)
        => Platform.IsMac ? key is Key.LWin or Key.RWin : key is Key.LeftCtrl or Key.RightCtrl;

    /// <summary>
    /// Ctrl(⌘)을 누르는 동안 이동 도구로 바꾼다(도구 막대의 이동 단추도 눌린 모습, 커서 = 이동). 떼면 원래 도구로.
    /// 그룹 화면·변형 중·캔버스 크기 모드(Ctrl = 그림 크기도 함께)·글자 입력 중(캔버스 글씨 편집 포함)·끄는 중이거나 이미 이동 도구면 바꾸지 않는다.
    /// </summary>
    private void BeginTempMove()
    {
        if (_tempMoveFrom is not null || !_ctx.HasProject || _drag != DragMode.None || _ctx.IsArrangeParentSelected || _ctx.IsTilemapSelected || _ctx.IsModelSelected || _ctx.IsTransforming || _ctx.IsCanvasResizing
            || _ctx.Tool == ToolKind.Move || _text is not null || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox)
            return;
        _tempMoveFrom = _ctx.Tool;
        _ctx.Tool = ToolKind.Move;
    }

    private void EndTempMove()
    {
        if (_tempMoveFrom is not { } previous) return;
        if (_drag != DragMode.None) { _tempMoveEndPending = true; return; }
        _tempMoveFrom = null;
        _tempMoveEndPending = false;
        // 그동안 다른 도구를 골랐거나 변형·캔버스 크기 모드면(도구를 바꾸면 적용돼 버림) 그대로 둔다.
        if (_ctx.Tool == ToolKind.Move && !_ctx.IsTransforming && !_ctx.IsCanvasResizing) _ctx.Tool = previous;
    }

    /// <summary>
    /// Ctrl(⌘)을 누른 채 다른 키를 누름(⌘T·⌘V 같은 단축키): 단축키가 실행되기 전에 임시 이동 도구를 원래 도구로 되돌린다.
    /// 끄는 중이면 그대로 둔다. MainForm의 단축키 처리 맨 앞에서 부른다.
    /// </summary>
    public void EndTempMoveForShortcut(Key key)
    {
        if (_tempMoveFrom is null || _drag != DragMode.None
            || key is Key.LeftCtrl or Key.RightCtrl or Key.LWin or Key.RWin or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt)
            return;
        EndTempMove();
    }

    /// <summary>스포이드 도구 아이콘을 2배로 키우고 어두운 테두리를 두른 커서(끝이 집는 점).</summary>
    private static Cursor BuildPickerCursor()
    {
        PixelImage icon;
        using (var s = AssetLoader.Open(new Uri("avares://Chickxel.App/Assets/Tools/picker.png")))
            icon = Chickxel.Core.IO.PngIO.Load(s);
        const int scale = 2, size = 16 * scale + 2;
        var img = new PixelImage(size, size);
        bool Lit(int x, int y) => icon.Get(x, y).A > 100;
        var outline = new Color32(20, 20, 24, 255);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int sx = (x - 1) / scale, sy = (y - 1) / scale;
                if (x >= 1 && y >= 1 && Lit(sx, sy)) { img.Set(x, y, new Color32(255, 255, 255, 255)); continue; }
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 1 && ny >= 1 && Lit((nx - 1) / scale, (ny - 1) / scale)) { img.Set(x, y, outline); goto next; }
                    }
                next:;
            }
        // 집는 점 = 아이콘의 가장 아래 왼쪽 픽셀
        var tip = new PixelPoint(0, size - 1);
        for (int y = 15; y >= 0 && tip.X == 0; y--)
            for (int x = 0; x < 16; x++)
                if (Lit(x, y)) { tip = new PixelPoint(1 + x * scale, 1 + y * scale + scale - 1); break; }
        return new Cursor(ImageUtil.ToBitmap(img), tip);
    }

    /// <summary>
    /// 변형 모드의 회전 커서(Avalonia에 없어서 만든다): 위가 트인 둥근 화살표(양 끝 화살촉)를 흰색으로, 어두운 테두리를 두른다.
    /// 가리키는 점 = 가운데.
    /// </summary>
    private static Cursor BuildRotateCursor()
    {
        const int size = 25;
        const double c = 12, inner = 5.4, outer = 7.6, gapFrom = -125, gapTo = -55;
        var lit = new bool[size * size];
        // 화살촉: 호 끝(각 φ)에서 호를 따라 바깥(트인 쪽)으로 향한 삼각형
        var heads = new List<(double X, double Y)[]>();
        foreach (var (deg, dir) in new[] { (gapTo, -1.0), (gapFrom + 360, 1.0) })
        {
            double phi = deg * Math.PI / 180, r = (inner + outer) / 2;
            double ex = c + r * Math.Cos(phi), ey = c + r * Math.Sin(phi);
            double tx = -Math.Sin(phi) * dir, ty = Math.Cos(phi) * dir;    // 호를 따라 바깥으로
            double nx = Math.Cos(phi), ny = Math.Sin(phi);                  // 지름 방향
            heads.Add([(ex + tx * 4.5, ey + ty * 4.5), (ex + nx * 4.2, ey + ny * 4.2), (ex - nx * 4.2, ey - ny * 4.2)]);
        }
        static bool InTriangle((double X, double Y)[] t, double x, double y)
        {
            double Cross((double X, double Y) a, (double X, double Y) b) => (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);
            double d1 = Cross(t[0], t[1]), d2 = Cross(t[1], t[2]), d3 = Cross(t[2], t[0]);
            return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
        }
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                double px = x + 0.5 - c, py = y + 0.5 - c;
                double d = Math.Sqrt(px * px + py * py), a = Math.Atan2(py, px) * 180 / Math.PI;
                bool ring = d >= inner && d <= outer && !(a > gapFrom && a < gapTo);
                lit[y * size + x] = ring || heads.Any(h => InTriangle(h, x + 0.5, y + 0.5));
            }
        var img = new PixelImage(size, size);
        var white = new Color32(255, 255, 255, 255);
        var outline = new Color32(20, 20, 24, 255);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                if (lit[y * size + x]) { img.Set(x, y, white); continue; }
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx >= 0 && ny >= 0 && nx < size && ny < size && lit[ny * size + nx]) { img.Set(x, y, outline); goto next; }
                    }
                next:;
            }
        // 가운데 점(가리키는 곳)
        img.Set((int)c, (int)c, white);
        foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) }) img.Set((int)c + dx, (int)c + dy, outline);
        return new Cursor(ImageUtil.ToBitmap(img), new PixelPoint((int)c, (int)c));
    }

    /// <summary>
    /// 선택 도구 십자 커서: 은색 테두리 안의 1px 심이 합치기를 보인다 — 바꾸기 = 회색, 더하기 = 십자 전체 노랑,
    /// 빼기 = 가로 막대만 노랑, 겹친 곳만 = 가운데 작은 십자만 노랑. 밝은 그림 위에서도 보이게 바깥에 어두운 테두리를 두른다. 가리키는 점 = 가운데.
    /// </summary>
    private static Cursor BuildSelectCursor(SelectionCombine mode)
    {
        var img = SelectCursorImage(mode);
        return new Cursor(ImageUtil.ToBitmap(img), new PixelPoint(img.Width / 2, img.Height / 2));
    }

    /// <summary><see cref="BuildSelectCursor"/>의 그림(가운데 = 가리키는 점). 가이드 그림(GuideShots)도 이것으로 커서를 그린다.</summary>
    private static PixelImage SelectCursorImage(SelectionCombine mode)
    {
        const int arm = 8, c = arm + 2, size = 2 * c + 1, small = 3;
        var img = new PixelImage(size, size);
        var dark = new Color32(20, 20, 24, 255);
        var silver = new Color32(200, 202, 210, 255);
        var gray = new Color32(118, 120, 128, 255);
        var yellow = new Color32(255, 212, 40, 255);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int dx = Math.Abs(x - c), dy = Math.Abs(y - c);
                // 가로·세로 심 선분까지의 칸 거리(체비쇼프): 0 = 심, 1 = 은색 테두리, 2 = 어두운 테두리
                int toH = Math.Max(dy, Math.Max(0, dx - arm)), toV = Math.Max(dx, Math.Max(0, dy - arm));
                int d = Math.Min(toH, toV);
                if (d == 2) img.Set(x, y, dark);
                else if (d == 1) img.Set(x, y, silver);
                else if (d == 0)
                {
                    bool lit = mode switch
                    {
                        SelectionCombine.Add => true,
                        SelectionCombine.Subtract => toH == 0,
                        SelectionCombine.Intersect => Math.Max(dx, dy) <= small,
                        _ => false,
                    };
                    img.Set(x, y, lit ? yellow : gray);
                }
            }
        return img;
    }

    private static Cursor SelectCursor(SelectionCombine mode) => SelectCursors[(int)mode].Value;

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _antsTimer.Stop();
        _peekTimer.Stop();
        if (_keyTop is { } top)
        {
            _keyTop = null;
            top.RemoveHandler(KeyDownEvent, OnWindowKey);
            top.RemoveHandler(KeyUpEvent, OnWindowKey);
            if (top is Window window) window.Deactivated -= OnWindowDeactivated;
        }
    }

    // ───────────── 보기 옵션 ─────────────

    private bool _showPixelGrid = true, _showPivot = true, _showTileGrid, _tiledMode, _peekPrevious;
    private OutsideImageView _outsideView = OutsideImageView.Translucent;
    private Size _shownFrameSize;
    private Point _shownOrigin;
    private Size _tileSize = new(16, 16);
    private Color _pixelGridColor = Color.FromArgb(64, 255, 255, 255), _tileGridColor = Color.FromArgb(150, 90, 200, 255);

    public bool ShowPixelGrid { get => _showPixelGrid; set { _showPixelGrid = value; InvalidateVisual(); } }
    public bool ShowPivot { get => _showPivot; set { _showPivot = value; InvalidateVisual(); } }
    public bool ShowTileGrid { get => _showTileGrid; set { _showTileGrid = value; InvalidateVisual(); } }
    /// <summary>캔버스 밖 그림 보기: 진하게, 반투명, 숨김. 편집 내용은 바꾸지 않는다.</summary>
    public OutsideImageView OutsideView { get => _outsideView; set { _outsideView = value is OutsideImageView.Opaque or OutsideImageView.Hidden ? value : OutsideImageView.Translucent; InvalidateVisual(); } }
    /// <summary>프로젝트를 열 때마다 화면에 맞춘다(맞추기 토글).</summary>
    public bool AutoFit { get; set; } = true;
    /// <summary>타일 모드: 그림을 반복해 보여 주고(크지 않으면 5×5, 한 변이 <see cref="LargeTileSize"/>px 넘으면 3×3), 가장자리를 넘는 그리기는 반대편으로 이어진다.</summary>
    public bool TiledMode { get => _tiledMode; set { _tiledMode = value; InvalidateVisual(); } }
    public Size TileSize { get => _tileSize; set { _tileSize = new Size(Math.Max(1, value.Width), Math.Max(1, value.Height)); InvalidateVisual(); } }
    public Color PixelGridColor { get => _pixelGridColor; set { _pixelGridColor = value; InvalidateVisual(); } }
    public Color TileGridColor { get => _tileGridColor; set { _tileGridColor = value; InvalidateVisual(); } }
    private int _pixelGridMinZoom = 6, _tileRepeat;
    private bool _tileDim = true;
    /// <summary>픽셀 격자를 이 배율 이상에서만 그린다(2~16).</summary>
    public int PixelGridMinZoom { get => _pixelGridMinZoom; set { _pixelGridMinZoom = Math.Clamp(value, 2, 16); InvalidateVisual(); } }
    /// <summary>타일 모드 반복 겹 수: 0 = 자동(큰 그림 3×3, 그 밖 5×5), 1 = 3×3, 2 = 5×5, 3 = 7×7.</summary>
    public int TileRepeat { get => _tileRepeat; set { _tileRepeat = Math.Clamp(value, 0, 3); InvalidateVisual(); } }
    /// <summary>타일 모드에서 가운데(편집하는 칸) 둘레를 어둡게.</summary>
    public bool TileDim { get => _tileDim; set { _tileDim = value; InvalidateVisual(); } }
    private int _onionBefore = 1, _onionAfter = 1, _onionOpacity = 30;
    private bool _onionTint = true;
    /// <summary>양파 껍질: 앞 프레임 수(0~5).</summary>
    public int OnionBefore { get => _onionBefore; set { _onionBefore = Math.Clamp(value, 0, 5); InvalidateVisual(); } }
    /// <summary>양파 껍질: 뒤 프레임 수(0~5).</summary>
    public int OnionAfter { get => _onionAfter; set { _onionAfter = Math.Clamp(value, 0, 5); InvalidateVisual(); } }
    /// <summary>양파 껍질 불투명도(가장 가까운 프레임, %). 멀어질수록 옅어진다.</summary>
    public int OnionOpacity { get => _onionOpacity; set { _onionOpacity = Math.Clamp(value, 5, 90); InvalidateVisual(); } }
    /// <summary>양파 껍질 색 물들이기(앞 = 빨강, 뒤 = 파랑). 끄면 원래 색.</summary>
    public bool OnionTint { get => _onionTint; set { _onionTint = value; InvalidateVisual(); } }
    private bool _focusLayer;
    private int _focusOpacity = 30;
    /// <summary>
    /// 다른 레이어 흐리게: 지금 레이어(그룹이면 그 부위들까지)만 또렷이, 나머지 레이어는 <see cref="FocusOpacity"/>로 흐리게 보인다(지금 레이어를 맨 위에).
    /// 화면에만 쓰고 그림·내보내기는 그대로. 부위 화면(부위 크기 모드 포함)도 같게 — 다른 레이어를 흐리게, 부위를 맨 위에(<see cref="DrawPartContext"/>).
    /// </summary>
    public bool FocusLayer { get => _focusLayer; set { _focusLayer = value; InvalidateVisual(); } }
    /// <summary>다른 레이어 흐리게의 다른 레이어 불투명도(%, 5~90).</summary>
    public int FocusOpacity { get => _focusOpacity; set { _focusOpacity = Math.Clamp(value, 5, 90); InvalidateVisual(); } }

    /// <summary>"이전 프레임 보기"에 쓰는 키(누르고 있는 동안 보임, 사용자 단축키). 없으면 null.</summary>
    public Key? PeekKey { get; set; } = Key.H;

    /// <summary>H를 누르고 있는 동안 이전 프레임을 보여 준다.</summary>
    public bool PeekPrevious
    {
        get => _peekPrevious;
        set
        {
            if (_peekPrevious == value) return;
            _peekPrevious = value;
            if (value) _peekTimer.Start();
            InvalidateVisual();
        }
    }

    public int Zoom => _zoom;

    /// <summary>확대율이 바뀜.</summary>
    public event EventHandler? ZoomChanged;
    /// <summary>커서 아래 픽셀 좌표가 바뀜(그림 밖이면 null).</summary>
    public event EventHandler<Point?>? HoverChanged;
    /// <summary>상태 표시줄에 보일 짧은 알림.</summary>
    public event EventHandler<string>? Message;

    private int W => _ctx.CanvasWidth;
    private int H => _ctx.CanvasHeight;
    private int ClientWidth => (int)Bounds.Width;
    private int ClientHeight => (int)Bounds.Height;

    // ───────────── 좌표·확대 ─────────────

    private Rectangle ImageScreenRect => new(_offset.X, _offset.Y, W * _zoom, H * _zoom);

    private static Point ToInt(Avalonia.Point p) => new((int)Math.Floor(p.X), (int)Math.Floor(p.Y));

    private static Rect ToRect(Rectangle r) => new(r.X, r.Y, r.Width, r.Height);

    private Point ScreenToPixel(Point p) => new(FloorDiv(p.X - _offset.X, _zoom), FloorDiv(p.Y - _offset.Y, _zoom));

    private Avalonia.Point ScreenToImageF(Point p) => new((p.X - _offset.X) / (double)_zoom, (p.Y - _offset.Y) / (double)_zoom);

    private Avalonia.Point ImageToScreen(double x, double y) => new(_offset.X + x * _zoom, _offset.Y + y * _zoom);

    private Rectangle ImageToScreen(Rectangle r) => new(_offset.X + r.X * _zoom, _offset.Y + r.Y * _zoom, r.Width * _zoom, r.Height * _zoom);

    private static int FloorDiv(int a, int b) => (int)Math.Floor(a / (double)b);

    /// <summary>타일 모드면 그림 밖 좌표를 안으로 감는다.</summary>
    /// <summary>이보다 큰(한 변이라도) 그림은 타일 모드에서 3×3, 아니면 5×5로 반복한다.</summary>
    private const int LargeTileSize = 128;

    /// <summary>타일 모드에서 가운데 칸 둘레로 몇 겹 반복하는지(꺼짐 0, 큰 그림 1 = 3×3, 그 밖 2 = 5×5).</summary>
    private int TileRadius => !_tiledMode ? 0 : _tileRepeat > 0 ? _tileRepeat : W > LargeTileSize || H > LargeTileSize ? 1 : 2;

    private Point Wrap(Point p) => _tiledMode && W > 0 && H > 0 ? new Point(PixelOps.Mod(p.X, W), PixelOps.Mod(p.Y, H)) : p;

    public void SetZoom(int zoom, Point? anchor = null)
    {
        zoom = Math.Clamp(zoom, 1, 64);
        if (zoom == _zoom) return;
        var a = anchor ?? new Point(ClientWidth / 2, ClientHeight / 2);
        double ix = (a.X - _offset.X) / (double)_zoom, iy = (a.Y - _offset.Y) / (double)_zoom;
        _zoom = zoom;
        _offset = new Point((int)Math.Round(a.X - ix * zoom), (int)Math.Round(a.Y - iy * zoom));
        ZoomChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    public void ZoomStep(int direction, Point? anchor = null)
    {
        int next = direction > 0
            ? ZoomLevels.FirstOrDefault(z => z > _zoom, 64)
            : ZoomLevels.LastOrDefault(z => z < _zoom, 1);
        SetZoom(next, anchor);
    }

    /// <summary>화면에 맞추기(Ctrl+0).</summary>
    public void FitToWindow()
    {
        if (!_ctx.HasProject) return;
        int n = TileRadius * 2 + 1;
        int fit = (int)Math.Floor(Math.Min((ClientWidth - 24) / (double)(W * n), (ClientHeight - 24) / (double)(H * n)));
        _zoom = Math.Clamp(fit, 1, 64);
        CenterOffset();
        ZoomChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>
    /// 프레임 좌표 사각형 <paramref name="rect"/>이 화면 가운데에 가장 크게 보이도록 확대율과 위치를 맞춘다. 둘레에 사각형 크기의 1/8씩 여백을 남겨
    /// 손잡이를 바깥으로 끌 자리를 둔다(레이어 크기 모드에 들어갈 때). 화면 크기가 아직 없으면 그대로.
    /// </summary>
    public void FitToRect(Rectangle rect)
    {
        if (!_ctx.HasProject || rect.Width < 1 || rect.Height < 1 || ClientWidth <= 0 || ClientHeight <= 0) return;
        int fit = (int)Math.Floor(Math.Min((ClientWidth - 24) / (rect.Width * 1.25), (ClientHeight - 24) / (rect.Height * 1.25)));
        _zoom = Math.Clamp(fit, 1, 64);
        _centerVersion++;
        _pendingCenter = false;
        _pendingView = null;
        var origin = ShownOrigin;
        double cx = rect.X - origin.X + rect.Width / 2.0, cy = rect.Y - origin.Y + rect.Height / 2.0;
        _offset = new Point((int)Math.Round(ClientWidth / 2.0 - cx * _zoom), (int)Math.Round(ClientHeight / 2.0 - cy * _zoom));
        ZoomChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>프로젝트를 연 직후: <see cref="AutoFit"/>이면 화면에 맞추고, 아니면 현재 확대율로 가운데 놓되 화면보다 크면 맞춘다.</summary>
    private void CenterImage()
    {
        if (!_ctx.HasProject) return;
        _shownFrameSize = _ctx.Project!.Size;
        _shownOrigin = ShownOrigin;
        _pendingView = null;
        if (ClientWidth <= 0 || ClientHeight <= 0)
        {
            // 아직 배치 전: 크기가 정해지면 가운데 놓는다.
            _pendingCenter = true;
            return;
        }
        _pendingCenter = false;
        if (AutoFit || W * _zoom > ClientWidth - 24 || H * _zoom > ClientHeight - 24)
        {
            FitToWindow();
            return;
        }
        CenterOffset();
        InvalidateVisual();
    }

    private void CenterOffset()
        => _offset = new Point((ClientWidth - W * _zoom) / 2, (ClientHeight - H * _zoom) / 2);

    /// <summary>캔버스 (0,0)이 프레임에서 놓인 곳: 부위 화면이면 지금 프레임의 부위 위치, 아니면 (0,0).</summary>
    private Point ShownOrigin => _ctx.CurrentPart is { } part ? FrameOffsetOf(part) : Point.Empty;

    /// <summary>부위의 지금 프레임 위치(프레임마다 옮긴 거리 포함 — <see cref="SpriteProject.GetPartOffset"/>).</summary>
    private Point FrameOffsetOf(Layer part) => _ctx.Project?.GetPartOffset(part, _ctx.CurrentFrame) ?? part.PartOffset;

    /// <summary>부위의 지금 프레임 영역(캔버스 좌표).</summary>
    private Rectangle FrameRectOf(Layer part) => new(FrameOffsetOf(part), part.PartSize);

    /// <summary>
    /// 문서 캔버스(프레임)의 화면 사각형 — 프레임 화면이면 <see cref="ImageScreenRect"/>와 같고, 부위 화면(3D 레이어 포함)이면 부위 위치만큼 옮긴 프레임 자리.
    /// 캔버스 밖 그림(<see cref="DrawCelOutside"/>)은 어느 화면에서나 이 사각형 밖만 보기 설정대로 그린다.
    /// </summary>
    private Rect DocCanvasScreen
    {
        get
        {
            if (_ctx.Project is not { } p) return ToRect(ImageScreenRect);
            var o = ShownOrigin;
            return ToRect(ImageToScreen(new Rectangle(-o.X, -o.Y, p.Width, p.Height)));
        }
    }

    /// <summary>
    /// 보이는 대상이 바뀜: 프레임 크기가 바뀌면 가운데 다시 놓고, 부위 ↔ 프레임(또는 부위 위치)이 바뀌면
    /// 프레임 그림이 화면에서 그 자리에 머물도록 옮긴다.
    /// </summary>
    private void SyncShownView()
    {
        if (_ctx.Project!.Size != _shownFrameSize)
        {
            CenterImage();
            return;
        }
        var origin = ShownOrigin;
        if (origin == _shownOrigin) return;
        _offset.Offset((origin.X - _shownOrigin.X) * _zoom, (origin.Y - _shownOrigin.Y) * _zoom);
        _shownOrigin = origin;
    }

    /// <summary>배치가 끝난 뒤 가운데 놓는다(그사이 <see cref="RestoreView"/>로 보기를 되돌렸으면 건너뜀).</summary>
    private void PostCenterImage()
    {
        int version = ++_centerVersion;
        _centerQueued = true;
        Dispatcher.UIThread.Post(() =>
        {
            if (version != _centerVersion) return;
            _centerQueued = false;
            CenterImage();
        }, DispatcherPriority.Loaded);
    }

    /// <summary>가운데 놓기를 미뤄 둔 중(<see cref="PostCenterImage"/>) — 그동안의 보기 상태는 "전체가 보임"으로 본다.</summary>
    private bool _centerQueued;

    /// <summary>
    /// 지금 보기 상태(화면 크기와 무관 — 탭에 기억했다가 <see cref="RestoreView"/>로 되돌림): 확대율, 화면 가운데가 가리키는 그림 좌표, 그림 전체가 보이는지.
    /// 아직 가운데 놓기·보기 되돌리기를 미뤄 둔 중이면 그 결과(가운데 놓기 = 전체가 보임, 되돌릴 보기 = 그 보기)를 돌려준다.
    /// </summary>
    public CanvasView View
        => _pendingView ?? (_pendingCenter || _centerQueued ? new CanvasView(_zoom, W / 2.0, H / 2.0, true) : ViewFor(ClientWidth, ClientHeight));

    private CanvasView ViewFor(double width, double height)
    {
        var r = ImageScreenRect;
        bool whole = width > 0 && height > 0 && r.X >= 0 && r.Y >= 0 && r.Right <= width && r.Bottom <= height;
        return new CanvasView(_zoom, (width / 2 - _offset.X) / _zoom, (height / 2 - _offset.Y) / _zoom, whole);
    }

    /// <summary>마우스로 끄는 중인지(그리기·선택·이동·화면 이동 등 — 자동 저장은 끝날 때까지 미룬다).</summary>
    public bool IsDragging => _drag != DragMode.None;

    /// <summary>아직 크기가 정해지지 않아 미뤄 둔 보기 상태(크기가 정해지면 <see cref="ApplyView"/>).</summary>
    private CanvasView? _pendingView;

    /// <summary>
    /// 보기 상태를 되돌린다(프로젝트를 바꾸고 현재 레이어·프레임을 정한 뒤 부른다). 미뤄 둔 가운데 놓기는 취소한다.
    /// 화면 크기가 달라도 맞게 놓는다(<see cref="ApplyView"/>).
    /// </summary>
    public void RestoreView(CanvasView view)
    {
        if (!_ctx.HasProject) return;
        _centerVersion++;
        _pendingCenter = false;
        _centerQueued = false;
        _shownFrameSize = _ctx.Project!.Size;
        _shownOrigin = ShownOrigin;
        ApplyView(view);
    }

    /// <summary>
    /// 보기 상태를 지금 화면 크기에 맞춰 놓는다: 그림 전체가 보이던 보기면 다시 화면에 맞추고(<see cref="AutoFit"/>가 꺼져 있으면 확대율을 두고
    /// 가운데 놓되 화면보다 크면 맞춤), 아니면 확대율을 두고 가리키던 그림 좌표를 화면 가운데에 둔다. 크기가 아직 없으면 미룬다.
    /// </summary>
    private void ApplyView(CanvasView view)
    {
        _zoom = Math.Clamp(view.Zoom, 1, 64);
        if (ClientWidth <= 0 || ClientHeight <= 0)
        {
            _pendingView = view;
            return;
        }
        _pendingView = null;
        if (view.WholeVisible)
        {
            if (AutoFit || W * _zoom > ClientWidth - 24 || H * _zoom > ClientHeight - 24)
            {
                FitToWindow();
                return;
            }
            CenterOffset();
        }
        else _offset = new Point((int)Math.Round(ClientWidth / 2.0 - view.CenterX * _zoom), (int)Math.Round(ClientHeight / 2.0 - view.CenterY * _zoom));
        ZoomChanged?.Invoke(this, EventArgs.Empty);
        InvalidateVisual();
    }

    /// <summary>설정에서 읽은 확대율을 그대로 적용한다(이벤트 없음).</summary>
    public void InitZoom(int zoom) => _zoom = Math.Clamp(zoom, 1, 64);

    /// <summary>화면 위치(이 컨트롤 좌표) 아래 픽셀의 프레임 좌표(부위 화면이면 부위 위치만큼 옮김, 타일 모드면 가운데 칸으로 감음).</summary>
    public Point FramePixelAt(Avalonia.Point screen)
    {
        var px = Wrap(ScreenToPixel(ToInt(screen)));
        var origin = ShownOrigin;
        return new Point(px.X + origin.X, px.Y + origin.Y);
    }

    private IReadOnlyList<Rectangle>? _dropHint;

    /// <summary>
    /// 파일을 끌어 오는 중의 표시: 캔버스 둘레 강조 + 놓으면 그림이 들어갈 사각형(프레임 좌표, 비어 있어도 됨). null = 끔.
    /// </summary>
    public void SetDropHint(IReadOnlyList<Rectangle>? ghosts)
    {
        if (_dropHint is null && ghosts is null) return;
        _dropHint = ghosts;
        InvalidateVisual();
    }

    private void DrawDropHint(DrawingContext g)
    {
        if (_dropHint is not { } ghosts) return;
        var origin = ShownOrigin;
        foreach (var r in ghosts)
        {
            var s = ImageToScreen(new Rectangle(r.X - origin.X, r.Y - origin.Y, r.Width, r.Height));
            var rect = new Rect(s.X + 0.5, s.Y + 0.5, Math.Max(0, s.Width - 1), Math.Max(0, s.Height - 1));
            g.DrawRectangle(DropGhostBrush, LassoPreviewBackPen, rect);
            g.DrawRectangle(null, DropGhostPen, rect);
        }
        g.DrawRectangle(null, DropHighlightPen, new Rect(1, 1, Math.Max(0, Bounds.Width - 2), Math.Max(0, Bounds.Height - 2)));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty && IsVisible && _ctx.HasProject)
            PostCenterImage();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (_pendingCenter) CenterImage();
        else if (_pendingView is { } pending) ApplyView(pending);
        // 화면 크기가 바뀌면(창 크기, 좌우 나누기·풀기, 다른 칸으로 옮김) 보던 그림 자리를 새 화면 가운데 기준으로 다시 놓는다.
        else if (_ctx.HasProject && e.PreviousSize.Width > 0 && e.PreviousSize.Height > 0 && _drag == DragMode.None)
            ApplyView(ViewFor(e.PreviousSize.Width, e.PreviousSize.Height));
    }

    // ───────────── 그리기 ─────────────

    private void UpdateFloatingBitmap()
    {
        _floatingBmp?.Dispose();
        _floatingBmp = _ctx.Selection.Floating is { } f ? ImageUtil.ToBitmap(f) : null;
    }

    public override void Render(DrawingContext g)
    {
        g.FillRectangle(AppTheme.BackBrush, new Rect(Bounds.Size));
        if (!_ctx.HasProject) return;
        if (_ctx.IsCanvasResizing)
        {
            DrawCanvasResize(g);
            DrawHandleHint(g);
            return;
        }
        if (_ctx.LayerTransformPreview is { } transformPreview)
        {
            DrawLayerTransform(g, transformPreview);
            DrawHandleHint(g);
            return;
        }
        int frame = _ctx.CurrentFrame;
        var view = _ctx.DisplayView;
        Bitmap? bmp = view.Bitmap;
        bool peek = _peekPrevious && frame > 0;
        if (peek)
        {
            bmp = _ctx.ViewBitmap(frame - 1);
            view = RenderView.None;
        }
        // 그룹 화면에서 부위를 끄는 중: 그 부위를 뺀 합성 위에 옮긴 자리로 그린다.
        var dragged = _drag == DragMode.Arrange && !peek ? _arrangePart : null;
        if (dragged is not null) bmp = _ctx.ContextBitmap(frame, dragged);
        // 부위 화면에서 효과 보기: 그림은 그 부위만 효과까지 입힌 프레임 크기 그림이라 부위 위치만큼 옮겨 그린다(주변 레이어와 같은 자리).
        // 바둑판 보기는 부위 칸을 되풀이하므로 효과 없이 부위 셀 그대로
        bool partFrame = _ctx.PartEffectsShown;
        if (partFrame && _tiledMode)
        {
            bmp = _ctx.CelView(_ctx.CurrentLayer, peek ? frame - 1 : frame, RenderPriority.Current).Bitmap;
            partFrame = false;
        }
        using (ImageUtil.Pixelated(g))
        {
            // 부위 화면: 일반 레이어처럼 프레임 전체를 레이어 순서대로 — 체커 → 부위보다 아래 레이어 → 부위 그림 → 부위보다 위 레이어
            // (다른 레이어 흐리게면 위 레이어도 부위 앞에 그려 부위가 맨 위).
            // 조상에 자식까지 합친 그림 효과가 있으면 그 효과는 자식을 모두 합친 그림에 들므로 나눠 그리지 않고 프레임 합성을 그대로 그린다(흐리게 보기는 빼고).
            bool partView = _ctx.CurrentPart is not null && !_tiledMode;
            int partFrameIndex = peek ? frame - 1 : frame;
            bool partComposite = partView && partFrame && !_focusLayer && dragged is null && _ctx.Project is { } pp && _ctx.CurrentPart is { } shownPart
                                 && pp.IsLayerVisible(shownPart) && pp.AncestorsOf(shownPart).Any(a => LayerEffects.AnyActive(pp.SubtreeEffectsOf(a), partFrameIndex));
            if (partComposite)
            {
                var composite = _ctx.CanvasCompositeView(partFrameIndex);
                bmp = composite.Bitmap;
                view = peek ? RenderView.None : composite;
            }
            if (partView)
            {
                DrawBitmapAt(g, null, 0, 0, W, H, checker: true);
                if (!partComposite) DrawPartContext(g, _ctx.CurrentPart!, partFrameIndex, above: false);
                if (_focusLayer) DrawPartContext(g, _ctx.CurrentPart!, partFrameIndex, above: true);
            }
            if (_tiledMode)
            {
                int r = TileRadius;
                for (int ty = -r; ty <= r; ty++)
                    for (int tx = -r; tx <= r; tx++)
                    {
                        if (tx == 0 && ty == 0) continue;
                        DrawImageAt(g, bmp, tx * W, ty * H);
                    }
                // 가운데(편집하는 칸)가 구분되도록 둘레를 살짝 어둡게(끌 수 있음).
                if (_tileDim)
                {
                    var all = ImageToScreen(new Rectangle(-W * r, -H * r, W * (2 * r + 1), H * (2 * r + 1)));
                    var c = ImageScreenRect;
                    g.FillRectangle(DimBrush, new Rect(all.X, all.Y, all.Width, c.Y - all.Y));
                    g.FillRectangle(DimBrush, new Rect(all.X, c.Bottom, all.Width, all.Bottom - c.Bottom));
                    g.FillRectangle(DimBrush, new Rect(all.X, c.Y, c.X - all.X, c.Height));
                    g.FillRectangle(DimBrush, new Rect(c.Right, c.Y, all.Right - c.Right, c.Height));
                }
            }
            if (partComposite) DrawPartComposite(g, bmp, partFrameIndex);
            else if (partView && partFrame) DrawPartFrame(g, bmp);
            else if (partView)
            {
                // 부위 셀 중 캔버스 밖으로 나간 부분은 다른 레이어처럼 캔버스 밖 그림(아래)으로 — 여기서는 캔버스 안만
                using (g.PushClip(DocCanvasScreen)) DrawBitmapAt(g, bmp, 0, 0, W, H, checker: false);
            }
            else if (_focusLayer && !peek && dragged is null && _ctx.Project is { Layers.Count: > 1 }) DrawFocused(g, bmp, frame);
            else DrawImageAt(g, bmp, 0, 0);
            if (partView && !partComposite && !_focusLayer) DrawPartContext(g, _ctx.CurrentPart!, partFrameIndex, above: true);
            // 캔버스 밖 그림은 보기 설정에 따라 보이는 모든 레이어의 것을 따로 표시한다(프레임 화면·부위 화면·3D 레이어 모두 같은 그리기).
            if (!peek && !_tiledMode && _outsideView != OutsideImageView.Hidden) DrawCelOutside(g);
            // 계산 중(작업 스레드)이면 회색 덮개 아래 중간 결과를 보이고, 그리는 중인 셀은 효과 없이 덮개 위에 바로 보인다.
            if (view.Overlay && dragged is null) DrawPendingFrame(g);
            if (dragged is not null) DrawDraggedPart(g, dragged, frame);
            // 숨긴 일반 레이어도 그릴 수 있으므로, 현재 레이어가 숨김이면 그 셀을 반투명하게 위에 얹어 그리는 것이 보이게 한다(합성·내보내기는 그대로 숨김).
            if (!peek && !_tiledMode && _ctx.Project is { } hp && _ctx.CurrentPart is null && !_ctx.IsArrangeParentSelected
                && !hp.IsLayerVisible(_ctx.CurrentLayer) && _ctx.CelBitmap(_ctx.CurrentLayer, frame) is { } hiddenCel)
                using (g.PushOpacity(0.6))
                    DrawBitmapAt(g, hiddenCel, 0, 0, W, H, checker: false);
            if (_floatingBmp is not null && !_peekPrevious) DrawFloating(g, _floatingBmp, _ctx.Selection.Bounds, clipToCanvas: !_tiledMode);
            if (!_peekPrevious) DrawOnionSkin(g);
        }

        var src = VisibleSourceRect(0, 0);
        if (_showPixelGrid && _zoom >= _pixelGridMinZoom) DrawPixelGrid(g, src);
        if (_showTileGrid) DrawTileGrid(g, src);
        if (_ctx.IsTilemapSelected) DrawTileOverlay(g);
        DrawTileImageFootprint(g);
        var imgRect = ImageScreenRect;
        g.DrawRectangle(null, BorderPen, new Rect(imgRect.X - 0.5, imgRect.Y - 0.5, imgRect.Width + 1, imgRect.Height + 1));
        DrawSymmetryGuides(g);
        bool slicing = _ctx.Tool == ToolKind.Slice && !_peekPrevious;
        if (!slicing) DrawPartBorder(g);
        if (_ctx.IsArrangeParentSelected && !_peekPrevious) DrawPartOutlines(g);
        if (slicing) DrawSliceEditor(g);
        // 피벗 보기: 보이는 모든 레이어·캔버스 피벗(이름 붙임), 그 위에 피벗 대상을 크게. 보기를 끈 피벗 도구는 대상(+ 그룹 화면의 부위 피벗)만.
        // 타일맵 화면은 피벗 단추가 숨고 피벗 도구도 없으므로 그리지 않는다.
        bool pivots = _showPivot && !_ctx.IsTilemapSelected;
        if (pivots && !_peekPrevious) DrawAllPivots(g);
        else if (_ctx.Tool == ToolKind.Pivot && _ctx.IsArrangeParentSelected && !_peekPrevious) DrawPartPivots(g);
        if (pivots || _ctx.Tool == ToolKind.Pivot && !_ctx.IsTilemapSelected) DrawPivot(g);
        if ((_showRegions || RegionTool) && !_peekPrevious) DrawRegions(g);
        if (_vectorGuides is { Count: > 0 } vectors && !_ctx.IsTransforming) DrawVectorGuides(g, vectors);
        if (_guideSurfaces is { Count: > 0 } surfaces && !_ctx.IsTransforming) DrawGuideSurfaces(g, surfaces);
        if (_guideRegion is { } guideRegion && !_ctx.IsTransforming) DrawGuideRegion(g, guideRegion);
        if (_ctx.IsTransforming) { if (!_peekPrevious) DrawTransform(g); }
        else if (_ctx.Selection.HasSelection) DrawSelection(g);
        if (_ctx.IsModelSelected && !_ctx.IsTransforming && !_peekPrevious) DrawModelGizmo(g);
        if (!_peekPrevious) DrawMoveGizmo(g);
        DrawWandPreview(g);
        if (_drag is DragMode.Lasso or DragMode.LassoFill) DrawLasso(g);
        if (_drag == DragMode.Gradient) DrawGradientGuide(g);
        if (_drag == DragMode.Box) DrawBoxPick(g);
        if (CellDragCenter?.Invoke(_drag == DragMode.Box ? _startPx : null, _drag == DragMode.Box ? _boxEnd : null) is { } center)
            DrawPivotMark(g, ImageToScreen(center.X, center.Y), PivotActivePen);
        DrawStrokeLinePreview(g);
        DrawTextEditing(g);
        DrawCurvePreview(g);
        DrawCurvePen(g);
        DrawBrushCursor(g);
        DrawShapePenGhost(g);
        DrawDropHint(g);
        if (_ctx.IsTransforming && !_peekPrevious) DrawHandleHint(g);
        else if (ShowsSelectionHint) DrawSelectionHint(g);
        if (view.Overlay) RenderOverlay.DrawBusy(g, ToRect(ImageScreenRect).Intersect(new Rect(Bounds.Size)), view.Progress);
        if (view.Overlay != _busyTimer.IsEnabled)
        {
            if (view.Overlay) _busyTimer.Start();
            else _busyTimer.Stop();
        }
        if (_peekPrevious)
            AppTheme.DrawText(g, _ctx.CurrentFrame > 0 ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_Render_28FC63DF57,_ctx.CurrentFrame) : UiStrings.S_PixelCanvas_Render_5D74D360AD,
                new Avalonia.Point(8, 8), AppTheme.WarningBrush, bold: true);
        // 캔버스 아래 안내는 그릴 수 없을 때(잠금) 경고와 크기·변형 모드의 손잡이 안내(DrawHandleHint), 선택했을 때의 변형 단축키 안내(DrawSelectionHint)만 — 다른 사용법 설명은 도움말·상태 표시줄에.
        if (!_ctx.IsArrangeParentSelected && !_ctx.IsTransforming && !_ctx.CanEdit && !(_ctx.IsTilemapSelected && _ctx.TileEditBlocker() is null)
            && !(_ctx.IsModelSelected && !_ctx.Project!.IsLayerLocked(_ctx.CurrentLayer)))
            AppTheme.DrawText(g, UiStrings.S_PixelCanvas_Render_77C8A3EDEF, new Avalonia.Point(8, Bounds.Height - 24), AppTheme.WarningBrush);
    }

    /// <summary>
    /// 지금 프레임 합성을 작업 스레드에서 계산하는 중: 보이는 그림(이전 결과·중간 그림) 위에 회색 덮개를 씌우고,
    /// 스트로크 중이면 그리는 셀을 효과 없이(레이어 불투명도로 — 부위 화면의 효과 그림이면 부위 셀 그대로) 덮개 위에 바로 보이게 한다.
    /// </summary>
    private void DrawPendingFrame(DrawingContext g)
    {
        RenderOverlay.DrawVeil(g, ToRect(ImageScreenRect).Intersect(new Rect(Bounds.Size)));
        bool part = _ctx.CurrentPart is not null;
        if (_ctx.Project is not { IsStrokeActive: true } p || part && !_ctx.PartEffectsShown || _ctx.EditImage is not { } cel
            || cel.Width != W || cel.Height != H)
            return;
        if (_strokeBmp is null || _strokeBmp.PixelSize.Width != W || _strokeBmp.PixelSize.Height != H)
        {
            _strokeBmp?.Dispose();
            _strokeBmp = ImageUtil.NewBitmap(W, H);
        }
        ImageUtil.CopyToBitmap(cel, _strokeBmp);
        using (g.PushOpacity(part ? 1 : p.Layers[_ctx.CurrentLayer].Opacity / 255.0))
            DrawBitmapAt(g, _strokeBmp, 0, 0, W, H, checker: false);
    }

    /// <summary>캔버스 밖 그림의 화면 불투명도(레이어 불투명도는 별도로 곱한다).</summary>
    private double OutsideOpacity => _outsideView switch { OutsideImageView.Opaque => 1, OutsideImageView.Hidden => 0, _ => 0.4 };

    /// <summary>
    /// 지금 레이어가 캔버스 밖까지 그리는 일반 레이어인지: 그리기 도구·스포이드이고 타일 모드·변형·캔버스 크기 모드가 아닐 때.
    /// 이때 그 셀의 캔버스 밖 그림은 칠하는 중인 작업 그림으로 보이고, 그 위에 그리고 색을 집는다.
    /// </summary>
    private bool EditsOutside
        => !_tiledMode && !_ctx.IsTransforming && !_ctx.IsCanvasResizing && (EditorContext.IsPaintTool(_ctx.Tool) || _ctx.Tool == ToolKind.Picker)
           && _ctx.Project is { } p && p.Layers[_ctx.CurrentLayer].Kind == LayerKind.Normal;

    /// <summary>
    /// 보이는 모든 일반·타일맵·자리 있는(3D 포함) 레이어의 캔버스 밖 그림을 레이어 순서대로 그린다 — 어느 레이어를 골라도(부위 화면이어도) 같은 그리기로,
    /// 문서 캔버스(<see cref="DocCanvasScreen"/>) 밖만. 보기 설정(진하게·반투명)은 합친 그림 전체에, 레이어·그룹 불투명도는 레이어마다 적용한다.
    /// 숨긴 지금 레이어는 캔버스 안처럼 옅게 보인다. 지금 레이어는 옮기는 중·칠하는 중인 그림을 쓴다.
    /// 자식 배치 중인 빈 부모면 그 자식들이 캔버스 밖으로 나간 부분(<see cref="DrawGroupOutside"/>).
    /// </summary>
    private void DrawCelOutside(DrawingContext g)
    {
        if (_ctx.Project is { } gp && _ctx.IsArrangeParentSelected && gp.Layers[_ctx.CurrentLayer] is var group)
        {
            DrawGroupOutside(g, gp, group);
            return;
        }
        if (_ctx.Project is not { } p) return;
        var shown = new List<(WriteableBitmap Bitmap, Rectangle At, double Opacity)>();
        var used = new HashSet<Layer>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < p.Layers.Count; i++)
        {
            var layer = p.Layers[i];
            if (layer.Kind is not (LayerKind.Normal or LayerKind.Tilemap or LayerKind.Part)) continue;
            bool current = i == _ctx.CurrentLayer, visible = p.IsLayerVisible(i);
            if (!visible && !current) continue;
            if (OutsideOf(p, i, layer, current) is not { } o) continue;
            int version = current ? p.StrokeOutsideVersion : 0;
            if (!_outsideBmps.TryGetValue(layer, out var cached) || !ReferenceEquals(cached.Source, o.Image) || cached.Version != version)
            {
                // 칠하는 중인 작업 그림은 같은 그림이 바뀌므로 번호로 알아채고, 크기가 같으면 비트맵을 다시 만들지 않고 채운다.
                var bmp = cached.Bitmap;
                if (bmp is null || bmp.PixelSize.Width != o.Image.Width || bmp.PixelSize.Height != o.Image.Height)
                {
                    bmp?.Dispose();
                    bmp = ImageUtil.NewBitmap(o.Image.Width, o.Image.Height);
                }
                ImageUtil.CopyToBitmap(o.Image, bmp);
                cached = (o.Image, version, bmp);
                _outsideBmps[layer] = cached;
            }
            used.Add(layer);
            shown.Add((cached.Bitmap, new Rectangle(o.At, o.Image.Size), TreeOpacity(layer) * (visible ? 1 : 0.6)));
        }
        foreach (var gone in _outsideBmps.Keys.Where(l => !used.Contains(l)).ToList())
        {
            _outsideBmps[gone].Bitmap.Dispose();
            _outsideBmps.Remove(gone);
        }
        if (shown.Count == 0) return;
        // 부위 화면이면 화면의 그림 좌표 (0,0)이 프레임의 부위 위치라 그만큼 당겨 그린다
        var origin = ShownOrigin;
        var view = new Rect(Bounds.Size);
        var outside = new GeometryGroup { FillRule = FillRule.EvenOdd };
        outside.Children.Add(new RectangleGeometry(view));
        outside.Children.Add(new RectangleGeometry(DocCanvasScreen));
        using (g.PushGeometryClip(outside))
        using (g.PushOpacity(OutsideOpacity))
            foreach (var (bmp, at, opacity) in shown)
            {
                var dest = ToRect(ImageToScreen(new Rectangle(at.X - origin.X, at.Y - origin.Y, at.Width, at.Height)));
                if (opacity <= 0 || dest.Intersect(view) is { Width: <= 0 } or { Height: <= 0 }) continue;
                using (g.PushOpacity(opacity))
                    g.DrawImage(bmp, new Rect(0, 0, bmp.PixelSize.Width, bmp.PixelSize.Height), dest);
            }
    }

    /// <summary>
    /// 레이어 하나의 캔버스 밖 그림과 왼쪽 위(캔버스 좌표), 없으면 null. 타일맵은 화면 시계로(지금 레이어는 층 보기도). 지금 레이어는 옮기는 중이면 옮긴 자리의 셀 전체,
    /// 칠하는 중이면 작업 그림이고, 변형·캔버스 크기 모드에서는 그 미리보기가 따로 그리므로 null.
    /// </summary>
    private (PixelImage Image, Point At)? OutsideOf(SpriteProject p, int index, Layer layer, bool current)
    {
        int frame = _ctx.CurrentFrame;
        if (current && (_ctx.IsTransforming || _ctx.IsCanvasResizing)) return null;
        // 3D 레이어를 끄는 중이면(미리 보기가 그려졌으면) 그 미리 보기(DrawModelGizmo)가 캔버스 밖까지 그린다
        if (current && _modelDrag is { Overflow: not null }) return null;
        if (layer.IsTilemap)
            return _ctx.WithTileClock(() => p.GetCelOverflow(index, frame), current ? layer : null) is { } tiles ? (tiles.Image, tiles.Origin) : null;
        if (current && _drag == DragMode.MoveLayer && _moveFull is { } full)
            return (full.Image, new Point(full.Origin.X + _lastPx.X - _startPx.X, full.Origin.Y + _lastPx.Y - _startPx.Y));
        if (layer.IsPart)
        {
            // 자리 있는 레이어(3D 레이어 포함): 캔버스 밖으로 나간 셀을 일반 레이어처럼(셀 전체를 넘기고 캔버스 안은 잘라 그림)
            var rect = FrameRectOf(layer);
            if (new Rectangle(0, 0, p.Width, p.Height).Contains(rect)) return null;
            return p.GetCel(layer, p.Frames[frame]) is { } partCel ? (partCel, rect.Location) : null;
        }
        var cel = current && EditsOutside ? p.GetCelOverflowLive(index, frame) : p.GetCelOverflow(index, frame);
        return cel is { } c ? (c.Image, c.Origin) : null;
    }

    /// <summary>레이어 불투명도에 그 위 그룹들의 불투명도를 곱한 값(0~1).</summary>
    private static double TreeOpacity(Layer layer)
    {
        double opacity = 1;
        for (Layer? l = layer; l is not null; l = l.Parent) opacity *= l.Opacity / 255.0;
        return opacity;
    }

    private WriteableBitmap? _groupOutsideBmp;
    /// <summary>그룹 밖 그림 비트맵이 무엇을 그렸는지(그룹·프레임·자리). 화면이 바뀌면(<see cref="EditorContext.ViewChanged"/>) 비운다.</summary>
    private (Layer Group, int Frame, Rectangle Bounds)? _groupOutsideKey;

    /// <summary>
    /// 자식 배치 화면: 보이는 자식들이 캔버스 밖으로 나간 부분을 보기 설정대로 그린다(부모를 한 레이어처럼 — 캔버스 안은 이미 합성에 있음).
    /// 부위 자리를 모두 감싸는 곳의 그룹 합성을 그리며, 스크립트 효과가 있으면(계산이 길 수 있음) 그리지 않는다.
    /// </summary>
    private void DrawGroupOutside(DrawingContext g, SpriteProject p, Layer group)
    {
        int frame = _ctx.CurrentFrame;
        var bounds = Rectangle.Empty;
        foreach (var part in p.DescendantsOf(group))
        {
            if (!p.IsLayerVisible(p.IndexOf(part)) || part.PartSize.Width < 1 || part.PartSize.Height < 1) continue;
            var r = FrameRectOf(part);
            bounds = bounds.IsEmpty ? r : Rectangle.Union(bounds, r);
        }
        if (bounds.IsEmpty || new Rectangle(0, 0, W, H).Contains(bounds)) return;
        var key = (group, frame, bounds);
        if (_groupOutsideKey != key || _groupOutsideBmp is null)
        {
            var plan = p.PlanSubtree(group, frame);
            if (plan.RunsScripts) return;
            var image = plan.Cropped(bounds).Render();
            if (_groupOutsideBmp is null || _groupOutsideBmp.PixelSize.Width != image.Width || _groupOutsideBmp.PixelSize.Height != image.Height)
            {
                _groupOutsideBmp?.Dispose();
                _groupOutsideBmp = ImageUtil.NewBitmap(image.Width, image.Height);
            }
            ImageUtil.CopyToBitmap(image, _groupOutsideBmp);
            _groupOutsideKey = key;
        }
        DrawOutsideCanvas(g, _groupOutsideBmp, bounds, p.IsLayerVisible(_ctx.CurrentLayer) ? 1 : 0.6);
    }

    /// <summary>
    /// 다른 레이어 흐리게(<see cref="FocusLayer"/>): 지금 레이어(그룹이면 그 부위들)를 뺀 합성을 흐리게 그리고, 그 위에 지금 레이어를 또렷이 얹는다.
    /// 칠하는 중이면 지금 셀은 작업 그림 그대로(효과 없이). 다른 레이어 합성이 아직 계산 중이면 평소 합성을 그린다. 숨긴 지금 레이어는 뒤에서 반투명으로 얹는다.
    /// </summary>
    private void DrawFocused(DrawingContext g, Bitmap? bmp, int frame)
    {
        var p = _ctx.Project!;
        int index = _ctx.CurrentLayer;
        var layer = p.Layers[index];
        if (_ctx.ContextBitmap(frame, layer) is not { } others)
        {
            DrawImageAt(g, bmp, 0, 0);
            return;
        }
        DrawBitmapAt(g, null, 0, 0, W, H, checker: true);
        using (g.PushOpacity(_focusOpacity / 100.0)) DrawBitmapAt(g, others, 0, 0, W, H, checker: false);
        if (!p.IsLayerVisible(index)) return;
        Bitmap? mine;
        if (!_ctx.IsArrangeParentSelected && p.IsStrokeActive && _ctx.EditImage is { } cel && cel.Width == W && cel.Height == H)
        {
            if (_strokeBmp is null || _strokeBmp.PixelSize.Width != W || _strokeBmp.PixelSize.Height != H)
            {
                _strokeBmp?.Dispose();
                _strokeBmp = ImageUtil.NewBitmap(W, H);
            }
            ImageUtil.CopyToBitmap(cel, _strokeBmp);
            mine = _strokeBmp;
        }
        else mine = _ctx.CelBitmap(index, frame);
        if (mine is null) return;
        using (g.PushOpacity(_ctx.IsArrangeParentSelected ? 1 : layer.Opacity / 255.0)) DrawBitmapAt(g, mine, 0, 0, W, H, checker: false);
    }

    /// <summary>떠 있는 픽셀: 캔버스 안은 그대로, 캔버스 밖으로 나간 부분은 보기 설정에 따름(<paramref name="clipToCanvas"/>가 아니면 모두 그대로).</summary>
    private void DrawFloating(DrawingContext g, Bitmap bmp, Rectangle bounds, bool clipToCanvas)
    {
        var src = new Rect(0, 0, bmp.PixelSize.Width, bmp.PixelSize.Height);
        var dest = ToRect(ImageToScreen(bounds));
        if (!clipToCanvas || new Rectangle(0, 0, W, H).Contains(bounds))
        {
            g.DrawImage(bmp, src, dest);
            return;
        }
        using (g.PushClip(ToRect(ImageScreenRect))) g.DrawImage(bmp, src, dest);
        DrawOutsideCanvas(g, bmp, bounds);
    }

    /// <summary>그림을 이미지 좌표 <paramref name="at"/>에 그리되 캔버스 밖 부분만 보기 설정과 <paramref name="opacity"/>로 그린다.</summary>
    private void DrawOutsideCanvas(DrawingContext g, Bitmap bmp, Rectangle at, double opacity = 1)
    {
        opacity *= OutsideOpacity;
        if (opacity <= 0) return;
        var dest = ToRect(ImageToScreen(at));
        var view = new Rect(Bounds.Size);
        var visible = dest.Intersect(view);
        if (visible.Width <= 0 || visible.Height <= 0) return;
        var outside = new GeometryGroup { FillRule = FillRule.EvenOdd };
        outside.Children.Add(new RectangleGeometry(view));
        outside.Children.Add(new RectangleGeometry(ToRect(ImageScreenRect)));
        using (g.PushGeometryClip(outside))
        using (g.PushOpacity(opacity))
            g.DrawImage(bmp, new Rect(0, 0, bmp.PixelSize.Width, bmp.PixelSize.Height), dest);
    }

    /// <summary>캔버스 크기의 그림을 (ox,oy) 이미지 좌표만큼 옮긴 위치에 체커 배경과 함께 보이는 부분만 그린다(그림이 없으면 체커만).</summary>
    private void DrawImageAt(DrawingContext g, Bitmap? bmp, int ox, int oy) => DrawBitmapAt(g, bmp, ox, oy, W, H, checker: true);

    /// <summary><paramref name="w"/>×<paramref name="h"/> 그림을 (ox,oy) 이미지 좌표에 보이는 부분만 그린다.</summary>
    private void DrawBitmapAt(DrawingContext g, Bitmap? bmp, int ox, int oy, int w, int h, bool checker)
    {
        var src = VisibleSourceRect(ox, oy, w, h);
        if (src.Width <= 0 || src.Height <= 0) return;
        var dest = ToRect(ImageToScreen(new Rectangle(src.X + ox, src.Y + oy, src.Width, src.Height)));
        if (checker) AppTheme.DrawChecker(g, dest.Intersect(new Rect(Bounds.Size)), 8);
        if (bmp is not null) g.DrawImage(bmp, ToRect(src), dest);
    }

    private Rectangle VisibleSourceRect(int ox, int oy) => VisibleSourceRect(ox, oy, W, H);

    private Rectangle VisibleSourceRect(int ox, int oy, int w, int h)
    {
        var tl = ScreenToPixel(Point.Empty);
        var br = ScreenToPixel(new Point(ClientWidth, ClientHeight));
        return Rectangle.Intersect(Rectangle.FromLTRB(tl.X - ox, tl.Y - oy, br.X + 1 - ox, br.Y + 1 - oy), new Rectangle(0, 0, w, h));
    }

    /// <summary>
    /// 부위 화면(부위 크기 모드 포함): 프레임의 다른 레이어를 부위 위치만큼 옮겨 레이어 순서대로 그린다 — 부위보다 아래 레이어(<paramref name="above"/> 아님)는
    /// 프레임 칸 체커와 함께 부위 앞에, 위 레이어는 부위 뒤에 그리고 프레임 경계를 점선으로. 다른 레이어 흐리게가 켜져 있으면 그 불투명도로.
    /// </summary>
    private void DrawPartContext(DrawingContext g, Layer part, int frame, bool above)
    {
        if (_ctx.Project is not { } p) return;
        var at = p.GetPartOffset(part, frame);
        int ox = -at.X, oy = -at.Y;
        if (!above) DrawBitmapAt(g, null, ox, oy, p.Width, p.Height, checker: true);
        if (_ctx.PartContextBitmap(frame, part, above) is { } layers)
            using (g.PushOpacity(_focusLayer ? _focusOpacity / 100.0 : 1))
                DrawBitmapAt(g, layers, ox, oy, p.Width, p.Height, checker: false);
        if (!above) return;
        var r = ImageToScreen(new Rectangle(ox, oy, p.Width, p.Height));
        g.DrawRectangle(null, FrameBoundsPen, new Rect(r.X - 0.5, r.Y - 0.5, r.Width + 1, r.Height + 1));
    }

    /// <summary>부위 화면의 효과 그림(<see cref="EditorContext.PartFrameView"/> — 프레임 크기)을 부위 위치만큼 옮겨 그린다(부위 칸 밖으로 나간 효과도 보임).</summary>
    private void DrawPartFrame(DrawingContext g, Bitmap? bmp)
    {
        if (_ctx.Project is not { } p || _ctx.CurrentPart is not { } part) return;
        var at = FrameOffsetOf(part);
        DrawBitmapAt(g, bmp, -at.X, -at.Y, p.Width, p.Height, checker: false);
    }

    /// <summary>
    /// 그룹에 효과가 있는 부위 화면: 프레임 합성(<paramref name="composite"/> — 그룹 효과가 부위를 모두 합친 그림에 든 모습)을 부위 위치만큼 옮겨
    /// 프레임 칸 체커 위에 그리고 프레임 경계를 점선으로.
    /// </summary>
    private void DrawPartComposite(DrawingContext g, Bitmap? composite, int frame)
    {
        if (_ctx.Project is not { } p || _ctx.CurrentPart is not { } part) return;
        var at = p.GetPartOffset(part, frame);
        DrawBitmapAt(g, null, -at.X, -at.Y, p.Width, p.Height, checker: true);
        DrawBitmapAt(g, composite, -at.X, -at.Y, p.Width, p.Height, checker: false);
        var r = ImageToScreen(new Rectangle(-at.X, -at.Y, p.Width, p.Height));
        g.DrawRectangle(null, FrameBoundsPen, new Rect(r.X - 0.5, r.Y - 0.5, r.Width + 1, r.Height + 1));
    }

    /// <summary>자식 배치 화면에서 끄는 레이어를 옮긴 자리에 그린다(조상·자식 불투명도 반영). 자식을 배치하는 부모면 자손까지 합친 그림째.</summary>
    private void DrawDraggedPart(DrawingContext g, Layer part, int frame)
    {
        if (_ctx.Project is not { } p || !p.IsLayerVisible(part) || _ctx.CelBitmap(p.IndexOf(part), frame) is not { } cel) return;
        if (_ctx.IsArrangeParent(part))
        {
            // 자손까지 합친 그림은 프레임 크기(자기 불투명도 포함)라 옮긴 거리만큼 밀어 그린다.
            var shift = DragShiftOf(part);
            using (g.PushOpacity(p.AncestorsOf(part).Aggregate(1.0, (o, a) => o * a.Opacity / 255.0)))
                DrawBitmapAt(g, cel, shift.X, shift.Y, p.Width, p.Height, checker: false);
            return;
        }
        double opacity = p.AncestorsOf(part).Aggregate(part.Opacity / 255.0, (o, a) => o * a.Opacity / 255.0);
        using (g.PushOpacity(opacity))
            DrawBitmapAt(g, cel, _arrangeOffset.X, _arrangeOffset.Y, part.PartSize.Width, part.PartSize.Height, checker: false);
    }

    /// <summary>그룹 화면에서 끄는 중 <paramref name="layer"/>가 옮겨 보일 거리: 끄는 레이어 자신이나 그 자손이면 끈 거리, 아니면 0.</summary>
    private Point DragShiftOf(Layer layer)
    {
        if (_arrangePart is not { } dragged || _ctx.Project is not { } p || !(ReferenceEquals(layer, dragged) || p.IsAncestorOf(dragged, layer))) return Point.Empty;
        var from = FrameOffsetOf(dragged);
        return new Point(_arrangeOffset.X - from.X, _arrangeOffset.Y - from.Y);
    }

    /// <summary>부위의 지금 프레임 영역, 끄는 중이면 옮겨 보일 자리(<see cref="DragShiftOf"/>).</summary>
    private Rectangle ShownPartRect(Layer part)
    {
        var rect = FrameRectOf(part);
        rect.Offset(DragShiftOf(part));
        return rect;
    }

    /// <summary>
    /// 그룹 화면: 보이는 부위마다 흐린 테두리, 올리거나 끄는 부위는 밝은 테두리 + 이름·크기(끄는 중이면 위치).
    /// 이동 도구면 그룹 전체를 옮기므로 그룹 영역을 밝은 테두리로(끄는 중이면 자식째 옮긴 자리).
    /// </summary>
    private void DrawPartOutlines(DrawingContext g)
    {
        if (_ctx.Project is not { } p || _ctx.CurrentArrangeParent is not { } group) return;
        bool whole = _ctx.Tool == ToolKind.Move;
        var selected = whole ? null : SelectedPartIn(p, group);
        var hover = whole ? null : _arrangePart ?? _hoverPart;
        foreach (var part in p.ChildrenOf(group))
        {
            if (ReferenceEquals(part, hover) || ReferenceEquals(part, selected) || !p.IsLayerVisible(p.IndexOf(part))) continue;
            var r = ImageToScreen(ShownPartRect(part));
            g.DrawRectangle(null, PartFaintPen, new Rect(r.X + 0.5, r.Y + 0.5, Math.Max(0, r.Width - 1), Math.Max(0, r.Height - 1)));
        }
        Rect ScreenRectOf(Layer part)
        {
            var sr = ImageToScreen(ShownPartRect(part));
            return new Rect(sr.X + 0.5, sr.Y + 0.5, Math.Max(0, sr.Width - 1), Math.Max(0, sr.Height - 1));
        }
        // 고른 부위(이동 도구면 그룹): 파란 실선(늘 보임). 마우스가 올라간 다른 부위: 파란 점선.
        if (whole) g.DrawRectangle(null, PartSelectedPen, ScreenRectOf(group));
        if (selected is not null) g.DrawRectangle(null, PartSelectedPen, ScreenRectOf(selected));
        if (hover is not null && !ReferenceEquals(hover, selected) && ReferenceEquals(hover.Parent, group))
            g.DrawRectangle(null, PartHoverPen, ScreenRectOf(hover));
        var active = whole ? group : hover is not null && ReferenceEquals(hover.Parent, group) ? hover : selected;
        if (active is null) return;
        var rect = ShownPartRect(active);
        var s = ImageToScreen(rect);
        var label = $"{active.Name}  {rect.Width}×{rect.Height}" + (whole || ReferenceEquals(active, _arrangePart) || ReferenceEquals(active, selected) ? $"  ({rect.X}, {rect.Y})" : "");
        var size = AppTheme.MeasureText(label, AppTheme.SmallFontSize);
        double ly = s.Y - size.Height - 3 >= 0 ? s.Y - size.Height - 3 : s.Bottom + 2;
        g.FillRectangle(LabelBrush, new Rect(s.X, ly, size.Width + 6, size.Height + 2));
        AppTheme.DrawText(g, label, new Avalonia.Point(s.X + 3, ly + 1), Brushes.White, AppTheme.SmallFontSize);
    }

    private void DrawPixelGrid(DrawingContext g, Rectangle src)
    {
        var c = _pixelGridColor;
        var pen = AppTheme.Pen(_zoom >= 12 ? c : Color.FromArgb((byte)Math.Max(16, c.A * 3 / 4), c.R, c.G, c.B));
        for (int x = src.Left; x <= src.Right; x++)
        {
            double sx = _offset.X + x * _zoom + 0.5;
            g.DrawLine(pen, new Avalonia.Point(sx, _offset.Y + src.Top * _zoom), new Avalonia.Point(sx, _offset.Y + src.Bottom * _zoom));
        }
        for (int y = src.Top; y <= src.Bottom; y++)
        {
            double sy = _offset.Y + y * _zoom + 0.5;
            g.DrawLine(pen, new Avalonia.Point(_offset.X + src.Left * _zoom, sy), new Avalonia.Point(_offset.X + src.Right * _zoom, sy));
        }
    }

    private void DrawTileGrid(DrawingContext g, Rectangle src)
    {
        var pen = AppTheme.Pen(_tileGridColor);
        int tw = _tileSize.Width, th = _tileSize.Height;
        for (int x = src.Left / tw * tw; x <= src.Right; x += tw)
        {
            double sx = _offset.X + x * _zoom + 0.5;
            g.DrawLine(pen, new Avalonia.Point(sx, _offset.Y + src.Top * _zoom), new Avalonia.Point(sx, _offset.Y + src.Bottom * _zoom));
        }
        for (int y = src.Top / th * th; y <= src.Bottom; y += th)
        {
            double sy = _offset.Y + y * _zoom + 0.5;
            g.DrawLine(pen, new Avalonia.Point(_offset.X + src.Left * _zoom, sy), new Avalonia.Point(_offset.X + src.Right * _zoom, sy));
        }
    }

    /// <summary>대칭 축 안내선(캔버스 가운데, 피벗 기준이면 피벗을 지나는 선).</summary>
    private void DrawSymmetryGuides(DrawingContext g)
    {
        if (!_ctx.MirrorX && !_ctx.MirrorY) return;
        var r = ImageScreenRect;
        var axes = _ctx.MirrorAxes;
        var c = ImageToScreen(axes.X, axes.Y);
        if (_ctx.MirrorX)
            g.DrawLine(MirrorPen, new Avalonia.Point(c.X, r.Top - 10), new Avalonia.Point(c.X, r.Bottom + 10));
        if (_ctx.MirrorY)
            g.DrawLine(MirrorPen, new Avalonia.Point(r.Left - 10, c.Y), new Avalonia.Point(r.Right + 10, c.Y));
    }

    /// <summary>부위 화면: 현재 부위의 9-slice 테두리 안내선(점선).</summary>
    private void DrawPartBorder(DrawingContext g)
    {
        if (_ctx.CurrentPart is not { } part || part.PartBorder.IsNone) return;
        var r = ImageScreenRect;
        var b = part.PartBorder;
        void Line(double x1, double y1, double x2, double y2)
            => g.DrawLine(SliceBorderPen, new Avalonia.Point(x1, y1), new Avalonia.Point(x2, y2));
        if (b.Left > 0) Line(r.Left + b.Left * _zoom + 0.5, r.Top, r.Left + b.Left * _zoom + 0.5, r.Bottom);
        if (b.Right > 0) Line(r.Right - b.Right * _zoom + 0.5, r.Top, r.Right - b.Right * _zoom + 0.5, r.Bottom);
        if (b.Top > 0) Line(r.Left, r.Top + b.Top * _zoom + 0.5, r.Right, r.Top + b.Top * _zoom + 0.5);
        if (b.Bottom > 0) Line(r.Left, r.Bottom - b.Bottom * _zoom + 0.5, r.Right, r.Bottom - b.Bottom * _zoom + 0.5);
    }

    /// <summary>9-slice 대상 하나: 그룹 화면의 부위(아니면 null = 현재 대상), 이미지 좌표 사각형, 테두리.</summary>
    private readonly record struct SliceTarget(Layer? Part, Rectangle Rect, SpriteBorder Border);

    /// <summary>9-slice 도구로 보이는 대상들: 그룹 화면이면 보이는 부위 전부(끄는 부위는 옮긴 자리), 아니면 현재 대상(부위 또는 프레임) 하나.</summary>
    private IEnumerable<SliceTarget> SliceTargets()
    {
        if (_ctx.Project is not { } p) yield break;
        if (!_ctx.IsArrangeParentSelected)
        {
            yield return new SliceTarget(null, new Rectangle(0, 0, W, H), _ctx.SliceBorder);
            yield break;
        }
        if (_ctx.CurrentArrangeParent is not { } group) yield break;
        foreach (var part in p.ChildrenOf(group))
        {
            if (!p.IsLayerVisible(p.IndexOf(part))) continue;
            yield return new SliceTarget(part, ShownPartRect(part), part.PartBorder);
        }
    }

    private bool IsDraggedSlice(SliceTarget t)
        => _drag == DragMode.Slice && ReferenceEquals(t.Part, _slicePart) && t.Rect == _sliceRect;

    /// <summary>9-slice 도구: 대상마다 네 테두리 선(0이면 가장자리)을 초록 실선으로, 가운데에 끄는 손잡이를 그린다.</summary>
    private void DrawSliceEditor(DrawingContext g)
    {
        foreach (var t in SliceTargets())
        {
            bool dragged = IsDraggedSlice(t);
            var r = ImageToScreen(t.Rect);
            var b = dragged && _sliceDraft is { } d ? d : t.Border;
            double left = r.Left + b.Left * _zoom + 0.5, right = r.Right - b.Right * _zoom - 0.5;
            double top = r.Top + b.Top * _zoom + 0.5, bottom = r.Bottom - b.Bottom * _zoom - 0.5;
            IPen PenFor(SliceEdge edge) => dragged && _sliceEdge == edge ? SliceEditActivePen : SliceEditPen;
            g.DrawLine(PenFor(SliceEdge.Left), new Avalonia.Point(left, r.Top), new Avalonia.Point(left, r.Bottom));
            g.DrawLine(PenFor(SliceEdge.Right), new Avalonia.Point(right, r.Top), new Avalonia.Point(right, r.Bottom));
            g.DrawLine(PenFor(SliceEdge.Top), new Avalonia.Point(r.Left, top), new Avalonia.Point(r.Right, top));
            g.DrawLine(PenFor(SliceEdge.Bottom), new Avalonia.Point(r.Left, bottom), new Avalonia.Point(r.Right, bottom));
            double cx = (r.Left + r.Right) / 2.0, cy = (r.Top + r.Bottom) / 2.0;
            void Handle(double x, double y) => g.DrawRectangle(SliceHandleBrush, SliceHandlePen, new Rect(x - 4, y - 4, 8, 8));
            Handle(left, cy);
            Handle(right, cy);
            Handle(cx, top);
            Handle(cx, bottom);
        }
    }

    /// <summary>화면 위치에서 가장 가까운 9-slice 선(6px 안)과 그 대상. 없으면 null.</summary>
    private (SliceTarget Target, SliceEdge Edge)? SliceHitAt(Point screen)
    {
        const double Grab = 6;
        (SliceTarget Target, SliceEdge Edge)? best = null;
        double bestDistance = Grab;
        foreach (var t in SliceTargets())
        {
            var r = ImageToScreen(t.Rect);
            var b = t.Border;
            bool inX = screen.X >= r.Left - Grab && screen.X <= r.Right + Grab;
            bool inY = screen.Y >= r.Top - Grab && screen.Y <= r.Bottom + Grab;
            void Try(SliceEdge edge, bool inRange, double distance)
            {
                if (!inRange || distance > bestDistance) return;
                bestDistance = distance;
                best = (t, edge);
            }
            Try(SliceEdge.Left, inY, Math.Abs(screen.X - (r.Left + b.Left * _zoom)));
            Try(SliceEdge.Right, inY, Math.Abs(screen.X - (r.Right - b.Right * _zoom)));
            Try(SliceEdge.Top, inX, Math.Abs(screen.Y - (r.Top + b.Top * _zoom)));
            Try(SliceEdge.Bottom, inX, Math.Abs(screen.Y - (r.Bottom - b.Bottom * _zoom)));
        }
        return best;
    }

    /// <summary>9-slice 선을 잡았으면 끌기를 시작하고 true.</summary>
    private bool BeginSliceDrag(Point screen)
    {
        if (SliceHitAt(screen) is not { } hit) return false;
        _slicePart = hit.Target.Part;
        _sliceRect = hit.Target.Rect;
        _sliceEdge = hit.Edge;
        _sliceDraft = hit.Target.Border;
        _drag = DragMode.Slice;
        return true;
    }

    /// <summary>끄는 선을 마우스 위치의 가장 가까운 픽셀 경계로 옮긴다(반대쪽 선을 넘지 않음).</summary>
    private void DragSlice(Point screen)
    {
        if (_sliceDraft is not { } b) return;
        int w = _sliceRect.Width, h = _sliceRect.Height;
        int x = (int)Math.Round((screen.X - _offset.X) / (double)_zoom) - _sliceRect.X;
        int y = (int)Math.Round((screen.Y - _offset.Y) / (double)_zoom) - _sliceRect.Y;
        var next = _sliceEdge switch
        {
            SliceEdge.Left => b with { Left = Math.Clamp(x, 0, w - b.Right) },
            SliceEdge.Right => b with { Right = Math.Clamp(w - x, 0, w - b.Left) },
            SliceEdge.Top => b with { Top = Math.Clamp(y, 0, h - b.Bottom) },
            SliceEdge.Bottom => b with { Bottom = Math.Clamp(h - y, 0, h - b.Top) },
            _ => b,
        };
        if (next == b) return;
        _sliceDraft = next;
        InvalidateVisual();
    }

    /// <summary>
    /// 그룹 화면: 보이는 부위마다 그 부위의 피벗(부위 아틀라스용)을 파란 표시로(끄는 부위는 옮긴 자리 기준). 효과 보기면 부위·그룹 효과가 그림을 옮긴 만큼 옮긴 자리
    /// (<see cref="EditorContext.EffectPivotShift"/>).
    /// </summary>
    private void DrawPartPivots(DrawingContext g)
    {
        if (_ctx.Project is not { } p || _ctx.CurrentArrangeParent is not { } group) return;
        foreach (var part in p.ChildrenOf(group))
        {
            if (!p.IsLayerVisible(p.IndexOf(part))) continue;
            var offset = ShownPartRect(part).Location;
            var (lx, ly) = p.GetLayerPivot(part, _ctx.CurrentFrame).ToLocalPixel(part.PartSize.Width, part.PartSize.Height);
            var shift = _ctx.EffectPivotShift(part, _ctx.CurrentFrame);
            var c = ImageToScreen(offset.X + lx + shift.X, offset.Y + ly + shift.Y);
            DrawSmallPivotMark(g, c, PartPivotPen, PartPivotBrush);
        }
    }

    /// <summary>
    /// 피벗 보기(<see cref="ShowPivot"/>): 보이는 레이어(일반·그룹·부위)마다 지금 프레임 피벗을 작은 표시와 레이어 이름으로, 대표 레이어가 없으면 캔버스 자신의 피벗도
    /// "캔버스"로 그린다(대표 레이어면 이름 뒤에 붙임). 피벗 대상은 <see cref="DrawPivot"/>가 크게 그리므로 빼고, 화면에서 같은 자리의 것은 이름을 묶는다.
    /// 부위는 파란색, 그 밖에는 주황색. 효과 보기면 효과가 그림을 옮긴 만큼 옮긴 자리(<see cref="EditorContext.EffectPivotShift"/>), 끄는 부위는 옮긴 자리.
    /// </summary>
    private void DrawAllPivots(DrawingContext g)
    {
        if (_ctx.Project is not { } p) return;
        int frame = _ctx.CurrentFrame;
        var origin = ShownOrigin;
        var target = _ctx.PivotTargetLayer;
        var marks = new List<(Avalonia.Point At, bool Part, List<string> Names)>();
        void Add(double x, double y, bool part, string name)
        {
            var at = ImageToScreen(x - origin.X, y - origin.Y);
            foreach (var m in marks)
                if (Math.Abs(m.At.X - at.X) < 2 && Math.Abs(m.At.Y - at.Y) < 2)
                {
                    m.Names.Add(name);
                    return;
                }
            marks.Add((at, part, [name]));
        }
        for (int i = 0; i < p.Layers.Count; i++)
        {
            var layer = p.Layers[i];
            if (ReferenceEquals(layer, target) || !p.IsLayerVisible(i)) continue;
            var at = p.LayerPivotPixel(layer, frame);
            var drag = DragShiftOf(layer);
            at = new System.Drawing.PointF(at.X + drag.X, at.Y + drag.Y);
            var shift = _ctx.EffectPivotShift(layer, frame);
            Add(at.X + shift.X, at.Y + shift.Y, layer.IsPart, ReferenceEquals(layer, p.PivotLayer) ? $"{layer.Name} ({UiStrings.Canvas_PivotCanvas})" : layer.Name);
        }
        // 대표 레이어가 없으면 캔버스 피벗은 캔버스 자신의 값(캔버스가 피벗 대상이면 DrawPivot이 그림)
        if (p.PivotLayer is null && !_ctx.IsPivotCanvasTarget)
        {
            var (cx, cy) = p.GetCanvasOwnPivot(frame).ToLocalPixel(p.Width, p.Height);
            Add(cx, cy, false, UiStrings.Canvas_PivotCanvas);
        }
        foreach (var (at, part, _) in marks)
            DrawSmallPivotMark(g, at, part ? PartPivotPen : PivotPen, part ? PartPivotBrush : OtherPivotBrush);
        foreach (var (at, _, names) in marks)
        {
            var label = names.Count <= 3 ? string.Join(", ", names) : UiStrings.FormatCanvas_PivotMore(names: string.Join(", ", names.Take(2)), count: names.Count - 2);
            var size = AppTheme.MeasureText(label, AppTheme.SmallFontSize);
            g.FillRectangle(LabelBrush, new Rect(at.X + 8, at.Y + 4, size.Width + 6, size.Height + 2));
            AppTheme.DrawText(g, label, new Avalonia.Point(at.X + 11, at.Y + 5), Brushes.White, AppTheme.SmallFontSize);
        }
    }

    /// <summary>작은 피벗 표시(채운 점 + 짧은 십자) — 부위 피벗·피벗 보기의 대상이 아닌 피벗.</summary>
    private static void DrawSmallPivotMark(DrawingContext g, Avalonia.Point c, IPen pen, IBrush brush)
    {
        const double r = 3, arm = 3;
        g.DrawEllipse(null, PivotBackPen, c, r, r);
        g.DrawEllipse(brush, null, c, r - 1, r - 1);
        g.DrawLine(pen, new Avalonia.Point(c.X - r - arm, c.Y), new Avalonia.Point(c.X - r, c.Y));
        g.DrawLine(pen, new Avalonia.Point(c.X + r, c.Y), new Avalonia.Point(c.X + r + arm, c.Y));
        g.DrawLine(pen, new Avalonia.Point(c.X, c.Y - r - arm), new Avalonia.Point(c.X, c.Y - r));
        g.DrawLine(pen, new Avalonia.Point(c.X, c.Y + r), new Avalonia.Point(c.X, c.Y + r + arm));
    }

    /// <summary>효과가 옮기기 전 피벗(피벗 도구가 고치는 자리)과 옮긴 피벗을 잇는 점선.</summary>
    private static readonly IPen PivotTrailPen = AppTheme.Pen(Color.FromArgb(200, 255, 255, 255), 1, new ImmutableDashStyle([2.0, 2.0], 0));

    /// <summary>
    /// 피벗 표시: 피벗 대상(<see cref="EditorContext.PivotTargetLayer"/> — 지금 레이어의 피벗, 캔버스 대상이면 캔버스 피벗)의 지금 프레임 피벗(캔버스 픽셀 —
    /// 부위 화면이면 부위 기준으로 옮겨 그림). 레이어 피벗이고 효과 보기면 그 레이어(부위면 그룹 효과까지)의 효과가 이 프레임에 그림을 옮긴 만큼 옮긴 자리에 그린다
    /// (<see cref="EditorContext.EffectPivotShift"/> — 회전 같은 뒤 효과가 실제로 도는 중심). 피벗 도구로 고치는 것은 옮기기 전 피벗이라, 피벗 도구일 때는 그 자리를
    /// 작은 원과 점선으로 함께 보인다.
    /// </summary>
    private void DrawPivot(DrawingContext g)
    {
        var at = _ctx.PivotPixel;
        var origin0 = ShownOrigin;
        float px = at.X - origin0.X, py = at.Y - origin0.Y;
        // 이동 도구로 지금 레이어를 왼쪽 끌기 하는 중이면 피벗도 함께 옮겨지므로(놓을 때 CommitCelShift가 옮김) 끄는 만큼 따라 그린다.
        if (_drag == DragMode.MoveLayer && _moveFull is not null && !_moveKeepPivot && ReferenceEquals(_ctx.PivotTargetLayer, _ctx.CurrentLayerObject))
        {
            px += _lastPx.X - _startPx.X;
            py += _lastPx.Y - _startPx.Y;
        }
        var shift = _ctx.PivotTargetLayer is { } layer ? _ctx.EffectPivotShift(layer, _ctx.CurrentFrame) : System.Drawing.PointF.Empty;
        var p = ImageToScreen(px + shift.X, py + shift.Y);
        var pen = _ctx.Tool == ToolKind.Pivot ? PivotActivePen : PivotPen;
        if (!shift.IsEmpty && _ctx.Tool == ToolKind.Pivot)
        {
            var origin = ImageToScreen(px, py);
            g.DrawLine(PivotTrailPen, origin, p);
            g.DrawEllipse(null, PivotBackPen, origin, 2.5, 2.5);
            g.DrawEllipse(null, PivotTrailPen, origin, 2.5, 2.5);
        }
        DrawPivotMark(g, p, pen);
    }

    /// <summary>피벗 표시 하나(화면 좌표 <paramref name="p"/>): 원 + 십자.</summary>
    private static void DrawPivotMark(DrawingContext g, Avalonia.Point p, IPen pen)
    {
        const double r = 5;
        g.DrawEllipse(null, PivotBackPen, p, r, r);
        g.DrawEllipse(null, pen, p, r, r);
        g.DrawLine(pen, new Avalonia.Point(p.X - r - 4, p.Y), new Avalonia.Point(p.X + r + 4, p.Y));
        g.DrawLine(pen, new Avalonia.Point(p.X, p.Y - r - 4), new Avalonia.Point(p.X, p.Y + r + 4));
    }

    private void DrawMarquee(DrawingContext g, Rectangle r)
    {
        var black = AntsPen();
        var rect = new Rect(r.X + 0.5, r.Y + 0.5, r.Width - 1, r.Height - 1);
        g.DrawRectangle(null, WhitePen, rect);
        g.DrawRectangle(null, black, rect);
    }

    private IPen AntsPen() => AntsPens[_antsPhase];

    /// <summary>선택 영역 개미 줄: 사각형이면 테두리, 모양이면 들어간 칸과 안 들어간 칸 사이 모서리.</summary>
    private void DrawSelection(DrawingContext g)
    {
        var sel = _ctx.Selection;
        if (sel.IsRectangle)
        {
            DrawMarquee(g, ImageToScreen(sel.Bounds));
            return;
        }
        var outline = _selectionOutline ??= MaskOutline(sel.Region);
        if (_selectionGeometry is not { } cached || !ReferenceEquals(cached.Outline, outline) || cached.Zoom != _zoom || cached.Offset != _offset)
        {
            var geo = new StreamGeometry();
            using (var c = geo.Open())
                foreach (var (a, b) in outline)
                {
                    c.BeginFigure(OutlinePoint(a), false);
                    c.LineTo(OutlinePoint(b));
                    c.EndFigure(false);
                }
            _selectionGeometry = cached = (outline, _zoom, _offset, geo);
        }
        g.DrawGeometry(null, WhitePen, cached.Geometry);
        g.DrawGeometry(null, AntsPen(), cached.Geometry);

        // 픽셀 모서리를 화면 픽셀 가운데로(1px 선이 번지지 않게).
        Avalonia.Point OutlinePoint(Point p) => new(_offset.X + p.X * _zoom + 0.5, _offset.Y + p.Y * _zoom + 0.5);
    }

    /// <summary><see cref="VectorGuides"/>: 꺾은선마다 어두운 바탕선 위에 강조색(고른 것은 노랑) 선.</summary>
    private void DrawVectorGuides(DrawingContext g, IReadOnlyList<(IReadOnlyList<System.Numerics.Vector2> Points, bool Closed, bool Selected)> vectors)
    {
        foreach (var (points, closed, selected) in vectors.OrderBy(v => v.Selected))
        {
            if (points.Count < 2) continue;
            var geo = new StreamGeometry();
            using (var c = geo.Open())
            {
                Avalonia.Point Screen(System.Numerics.Vector2 p) => new(_offset.X + p.X * _zoom, _offset.Y + p.Y * _zoom);
                c.BeginFigure(Screen(points[0]), false);
                for (int i = 1; i < points.Count; i++) c.LineTo(Screen(points[i]));
                c.EndFigure(closed);
            }
            g.DrawGeometry(null, LassoPreviewBackPen, geo);
            g.DrawGeometry(null, selected ? VectorGuideSelectedPen : VectorGuidePen, geo);
        }
    }

    /// <summary>
    /// 칠하는 색으로 그은 곧은 선(선 도형, 연필·그라데이션 연필의 Shift+클릭 직선)이면 획을 마치기 직전에 양 끝 칸 가운데를 잇는 곧은 선으로 알린다
    /// (점 하나면 알리지 않음, 다른 도형은 그냥 픽셀).
    /// </summary>
    private void NotifyShapeVector()
    {
        if (_shapeVector is not { } e || VectorDrawn is null || _strokeColor.A == 0 || e.End == e.Start) return;
        VectorDrawn(new DrawnVector(new(e.Start.X + 0.5f, e.Start.Y + 0.5f), new(e.End.X + 0.5f, e.End.Y + 0.5f), _ctx.BrushSize, e.Cells, null));
    }

    /// <summary>다시 연 곧은 선(<see cref="EditVectorPath"/>)을 칠한 뒤 고친 양 끝으로 알린다.</summary>
    private void NotifyEditedVector(CurvePenDraft draft, List<Point> pixels)
    {
        if (VectorDrawn is null || draft.Edits is null || draft.Nodes.Count < 2) return;
        var (a, b) = (draft.Nodes[0].Point, draft.Nodes[^1].Point);
        VectorDrawn(new DrawnVector(new((float)a.X, (float)a.Y), new((float)b.X, (float)b.Y), draft.Width, pixels, draft.Edits));
    }

    /// <summary><see cref="GuideSurfaces"/>: 영역마다 그 색 테두리를 영역 안쪽으로 조금 들여서(맞닿은 두 영역의 테두리가 겹치지 않게).</summary>
    private void DrawGuideSurfaces(DrawingContext g, IReadOnlyList<(PixelMask Region, Color Color)> surfaces)
    {
        _guideSurfaceOutlines ??= [.. surfaces.Select(s => (MaskOutline(s.Region), s.Region, (IPen)AppTheme.Pen(s.Color, 1.5)))];
        double inset = Math.Min(3, _zoom / 4);
        foreach (var (outline, region, pen) in _guideSurfaceOutlines)
        {
            var geo = new StreamGeometry();
            using (var c = geo.Open())
                foreach (var (a, b) in outline)
                {
                    // 안쪽: 가로 선분은 시작 칸이 들어 있으면 아래, 세로 선분은 시작 칸이 들어 있으면 오른쪽
                    double d = region.Contains(a.X, a.Y) ? inset : -inset;
                    bool across = a.Y == b.Y;
                    double ox = across ? 0 : d, oy = across ? d : 0;
                    c.BeginFigure(new Avalonia.Point(_offset.X + a.X * _zoom + ox + 0.5, _offset.Y + a.Y * _zoom + oy + 0.5), false);
                    c.LineTo(new Avalonia.Point(_offset.X + b.X * _zoom + ox + 0.5, _offset.Y + b.Y * _zoom + oy + 0.5));
                    c.EndFigure(false);
                }
            g.DrawGeometry(null, LassoPreviewBackPen, geo);
            g.DrawGeometry(null, pen, geo);
        }
    }

    /// <summary><see cref="GuideRegion"/>의 테두리를 파란 실선으로.</summary>
    private void DrawGuideRegion(DrawingContext g, PixelMask region)
    {
        _guideOutline ??= MaskOutline(region);
        var geo = new StreamGeometry();
        using (var c = geo.Open())
            foreach (var (a, b) in _guideOutline)
            {
                c.BeginFigure(new Avalonia.Point(_offset.X + a.X * _zoom + 0.5, _offset.Y + a.Y * _zoom + 0.5), false);
                c.LineTo(new Avalonia.Point(_offset.X + b.X * _zoom + 0.5, _offset.Y + b.Y * _zoom + 0.5));
                c.EndFigure(false);
            }
        g.DrawGeometry(null, LassoPreviewBackPen, geo);
        g.DrawGeometry(null, GuideRegionPen, geo);
    }

    /// <summary>영역 테두리: 안팎이 갈리는 픽셀 모서리를 가로·세로로 이어 붙인 선분들(이미지 좌표).</summary>
    private static List<(Point A, Point B)> MaskOutline(PixelMask m)
    {
        var segs = new List<(Point, Point)>();
        var r = m.Bounds;
        for (int y = r.Top; y <= r.Bottom; y++)
        {
            int start = int.MinValue;
            for (int x = r.Left; x <= r.Right; x++)
            {
                bool edge = x < r.Right && m.Contains(x, y - 1) != m.Contains(x, y);
                if (edge && start == int.MinValue) start = x;
                else if (!edge && start != int.MinValue)
                {
                    segs.Add((new Point(start, y), new Point(x, y)));
                    start = int.MinValue;
                }
            }
        }
        for (int x = r.Left; x <= r.Right; x++)
        {
            int start = int.MinValue;
            for (int y = r.Top; y <= r.Bottom; y++)
            {
                bool edge = y < r.Bottom && m.Contains(x - 1, y) != m.Contains(x, y);
                if (edge && start == int.MinValue) start = y;
                else if (!edge && start != int.MinValue)
                {
                    segs.Add((new Point(x, start), new Point(x, y)));
                    start = int.MinValue;
                }
            }
        }
        return segs;
    }

    /// <summary>
    /// 자유 선택으로 끄는 중: 지금 놓으면 실제로 선택될 픽셀 영역(시작점으로 닫은 다각형, <see cref="PixelMask.Polygon"/>)을
    /// 파란 점선으로, 그 위에 끈 자취(픽셀 중심을 이은 개미 줄)를 보인다.
    /// </summary>
    private void DrawLasso(DrawingContext g)
    {
        if (_lassoPath.Count < 2) return;
        _lassoPreview ??= MaskOutline(PixelMask.Polygon(_lassoPath));
        var area = new StreamGeometry();
        using (var c = area.Open())
            foreach (var (a, b) in _lassoPreview)
            {
                c.BeginFigure(new Avalonia.Point(_offset.X + a.X * _zoom + 0.5, _offset.Y + a.Y * _zoom + 0.5), false);
                c.LineTo(new Avalonia.Point(_offset.X + b.X * _zoom + 0.5, _offset.Y + b.Y * _zoom + 0.5));
                c.EndFigure(false);
            }
        g.DrawGeometry(null, LassoPreviewBackPen, area);
        g.DrawGeometry(null, LassoPreviewPen, area);

        var geo = new StreamGeometry();
        using (var c = geo.Open())
        {
            c.BeginFigure(ImageToScreen(_lassoPath[0].X + 0.5, _lassoPath[0].Y + 0.5), false);
            for (int i = 1; i < _lassoPath.Count; i++) c.LineTo(ImageToScreen(_lassoPath[i].X + 0.5, _lassoPath[i].Y + 0.5));
            c.EndFigure(true);
        }
        g.DrawGeometry(null, WhitePen, geo);
        g.DrawGeometry(null, AntsPen(), geo);
    }

    private static bool UsesBrush(ToolKind t)
        => t is ToolKind.Pencil or ToolKind.Brush or ToolKind.GradientPencil or ToolKind.Eraser or ToolKind.Shape
            or ToolKind.Dodge or ToolKind.Dither or ToolKind.ReplaceBrush or ToolKind.Smudge;

    /// <summary>Shift+클릭이 마지막 점에서 직선을 긋는 브러시 도구(연필·브러시·그라데이션 연필·지우개·밝게/어둡게·디더링·색 바꾸기).</summary>
    private static bool IsStrokeTool(ToolKind t)
        => t is ToolKind.Pencil or ToolKind.Brush or ToolKind.GradientPencil or ToolKind.Eraser or ToolKind.Dodge or ToolKind.Dither or ToolKind.ReplaceBrush;

    /// <summary>이 도구의 획을 ㄱ자 4방향 선으로 잇는지: 연필·그라데이션 연필·지우개이고 픽셀 잇기가 ㄱ자이며 픽셀 퍼펙트가 꺼졌을 때(켜면 대각선으로 이음).</summary>
    private bool OrthogonalStroke(ToolKind t) => _ctx.PencilOrthogonal && !_ctx.PixelPerfect && t is ToolKind.Pencil or ToolKind.GradientPencil or ToolKind.Eraser;

    /// <summary>획의 두 점을 잇는 브러시 중심들(양 끝 포함): ㄱ자면 4방향, 아니면 대각선도 쓰는 브레젠험.</summary>
    private static List<Point> StrokeLine(Point a, Point b, bool orthogonal) => orthogonal ? Raster.Line4(a, b) : Raster.Line(a, b);

    /// <summary>
    /// 브러시 도구에서 Shift를 누르고 있으면 클릭했을 때 그어질 직선(마지막 획 끝 → 포인터, 브러시 두께·대칭 포함)을
    /// 반투명하게 미리 보인다. 연필은 기본색, 그 밖의 도구는 흰색.
    /// </summary>
    private void DrawStrokeLinePreview(DrawingContext g)
    {
        if (_drag != DragMode.None || _cursorPx is null || _lastStrokeEnd is not { } from || !IsStrokeTool(_ctx.Tool)
            || !(KeyState.IsDown(Key.LeftShift) || KeyState.IsDown(Key.RightShift))
            || _ctx.IsArrangeParentSelected || _ctx.IsTransforming || _ctx.IsCanvasResizing || !_ctx.CanEdit) return;
        var to = ScreenToPixel(_mouseScreen);
        var cells = new HashSet<Point>();
        var brush = CursorBrush;
        foreach (var p in StrokeLine(from, to, OrthogonalStroke(_ctx.Tool)))
            foreach (var o in brush.Offsets) cells.Add(new Point(p.X + o.X, p.Y + o.Y));
        var c = _ctx.Tool is ToolKind.Pencil or ToolKind.Brush && _ctx.Primary.A != 0 ? _ctx.Primary : Color32.White;
        FillCells(g, Targets(cells), new SolidColorBrush(Color.FromArgb(150, c.R, c.G, c.B)));
    }

    private static bool ShiftDown => KeyState.IsDown(Key.LeftShift) || KeyState.IsDown(Key.RightShift);

    /// <summary>휘는 중인 곡선의 점(Shift = 원호, 선 잇기 설정 따름).</summary>
    private List<Point> CurvePoints((Point A, Point B, MouseButton Button) curve)
        => Shapes.Curve(curve.A, curve.B, _curveThrough, arc: ShiftDown, orthogonal: _ctx.ShapeOrthogonal);

    /// <summary>버튼으로 칠할 색: 왼쪽 = 기본색, 오른쪽 = 보조색(오른쪽 버튼 = 지우개면 투명).</summary>
    private Color32 StrokePreviewColor(MouseButton button)
        => button == MouseButton.Right ? _ctx.RightButtonErases ? Color32.Transparent : _ctx.Secondary : _ctx.Primary;

    /// <summary>미리보기 칸을 칠할 붓: 칠할 색, 지우는 색이면 반투명 흰색.</summary>
    private IBrush StrokePreviewBrush(MouseButton button)
    {
        var c = StrokePreviewColor(button);
        return new SolidColorBrush(c.A == 0 ? Color.FromArgb(150, 255, 255, 255) : c.ToColor());
    }

    /// <summary>휘는 중인 곡선을 칠할 색으로 미리 보인다(지우는 색이면 반투명 흰색). 브러시 두께·대칭·선택 영역 포함.</summary>
    private void DrawCurvePreview(DrawingContext g)
    {
        if (_curve is not { } curve) return;
        var clip = _ctx.Selection.Clip;
        FillCells(g, Targets(WithBrush(CurvePoints(curve))).Where(m => clip is null || clip.Value.Contains(m)), StrokePreviewBrush(curve.Button));
    }

    /// <summary>칠할 수 있는 픽셀 칸들(<see cref="PaintArea"/> 안)을 한 색으로 칠한다(미리보기).</summary>
    private void FillCells(DrawingContext g, IEnumerable<Point> cells, IBrush brush)
    {
        var area = PaintArea;
        foreach (var m in cells)
        {
            if (!area.Contains(m)) continue;
            var r = ImageToScreen(new Rectangle(m.X, m.Y, 1, 1));
            g.FillRectangle(brush, new Rect(r.X, r.Y, r.Width, r.Height));
        }
    }

    /// <summary>그리기 도구가 칠할 수 있는 칸의 범위(캔버스 좌표): 캔버스, 캔버스 밖까지 그리면(<see cref="EditsOutside"/>, 선택 영역 없음) 캔버스 밖 그림을 남기는 범위까지.</summary>
    private Rectangle PaintArea => EditsOutside && _ctx.Selection.Clip is null ? _ctx.Project!.OverflowBounds : new Rectangle(0, 0, W, H);

    private void DrawBrushCursor(DrawingContext g)
    {
        if (_cursorPx is not { } p || _drag == DragMode.Pan || DragTakenOver || !UsesBrush(_ctx.Tool) || _ctx.IsArrangeParentSelected || _ctx.IsTilemapSelected || _ctx.IsModelSelected || _ctx.IsTransforming) return;
        var brush = CursorBrush;
        if (_ctx.MirrorX || _ctx.MirrorY) DrawMirrorGhosts(g, new HashSet<Point>(brush.Offsets.Select(o => new Point(p.X + o.X, p.Y + o.Y))));
        int size = brush.Size, start = brush.Start;
        if (!brush.IsCustom && (brush.Shape == BrushShape.Square || size <= 2))
        {
            var r = ImageToScreen(new Rectangle(p.X - start, p.Y - start, size, size));
            g.DrawRectangle(null, CursorBlackPen, new Rect(r.X - 0.5, r.Y - 0.5, r.Width + 1, r.Height + 1));
            g.DrawRectangle(null, CursorWhitePen, new Rect(r.X + 0.5, r.Y + 0.5, r.Width - 1, r.Height - 1));
            return;
        }
        // 원·마름모: 도장 바깥 경계선(칸 모서리를 따라)을 검은 테두리 위에 흰 선으로. 윤곽은 도장·확대마다 한 번 만들어 커서 자리로 옮겨 그린다.
        var outline = BrushOutline(brush);
        using (g.PushTransform(Matrix.CreateTranslation(_offset.X + p.X * _zoom + 0.5, _offset.Y + p.Y * _zoom + 0.5)))
        {
            g.DrawGeometry(null, CursorOutlineBackPen, outline);
            g.DrawGeometry(null, CursorOutlineFrontPen, outline);
        }
    }

    /// <summary>원·마름모 도장의 바깥 경계선(중심 칸 왼쪽 위 모서리 기준 화면 좌표). <see cref="_brushOutline"/>에 담아 둔다.</summary>
    private StreamGeometry BrushOutline(BrushFootprint brush)
    {
        if (_brushOutline is { } cached && ReferenceEquals(cached.Brush, brush) && cached.Zoom == _zoom) return cached.Geometry;
        var geo = CellOutlineGeometry(brush.Offsets, o => brush.Contains(o.X, o.Y), 0, 0);
        _brushOutline = (brush, _zoom, geo);
        return geo;
    }

    /// <summary>
    /// 대칭 그리기 중: 브러시 자리(<paramref name="cells"/>)를 대칭 축으로 뒤집은 자리(좌우·상하, 둘 다면 대각선도)에
    /// 회색 반투명 윤곽(유령 커서)을 그려 대칭 획이 칠해질 곳을 보인다. 칠할 수 없는 칸(<see cref="PaintArea"/> 밖)과 실제 커서와 겹치는 자리는 뺀다.
    /// </summary>
    private void DrawMirrorGhosts(DrawingContext g, HashSet<Point> cells)
    {
        bool mx = _ctx.MirrorX, my = _ctx.MirrorY;
        var axes = _ctx.MirrorAxes;
        var area = PaintArea;
        var shown = new List<HashSet<Point>> { cells };
        foreach (var (fx, fy) in new[] { (true, false), (false, true), (true, true) })
        {
            if ((fx && !mx) || (fy && !my)) continue;
            var ghost = new HashSet<Point>();
            foreach (var c in cells)
            {
                var m = Wrap(axes.Flip(c, fx, fy));
                if (area.Contains(m)) ghost.Add(m);
            }
            if (ghost.Count == 0 || shown.Any(s => s.SetEquals(ghost))) continue;
            shown.Add(ghost);
            DrawCellOutline(g, ghost, GhostOutlineBackPen, GhostOutlineFrontPen);
        }
    }

    /// <summary>픽셀 칸 묶음의 바깥 경계선(칸 모서리를 따라)을 뒤 펜 위에 앞 펜으로 그린다.</summary>
    private void DrawCellOutline(DrawingContext g, HashSet<Point> cells, IPen back, IPen front)
    {
        var geo = CellOutlineGeometry(cells, cells.Contains, _offset.X + 0.5, _offset.Y + 0.5);
        g.DrawGeometry(null, back, geo);
        g.DrawGeometry(null, front, geo);
    }

    /// <summary>
    /// 픽셀 칸 묶음의 바깥 경계선(칸 모서리를 따라, 이웃은 <paramref name="contains"/>로 본다). 칸 (x, y)의 왼쪽 위 모서리는 화면 (<paramref name="ox"/> + x·확대, <paramref name="oy"/> + y·확대).
    /// </summary>
    private StreamGeometry CellOutlineGeometry(IEnumerable<Point> cells, Func<Point, bool> contains, double ox, double oy)
    {
        var geo = new StreamGeometry();
        using (var c = geo.Open())
        {
            void Seg(double x0, double y0, double x1, double y1)
            {
                c.BeginFigure(new Avalonia.Point(x0, y0), false);
                c.LineTo(new Avalonia.Point(x1, y1));
                c.EndFigure(false);
            }
            foreach (var m in cells)
            {
                double x0 = ox + m.X * _zoom, y0 = oy + m.Y * _zoom;
                double x1 = x0 + _zoom, y1 = y0 + _zoom;
                if (!contains(new Point(m.X, m.Y - 1))) Seg(x0, y0, x1, y0);
                if (!contains(new Point(m.X, m.Y + 1))) Seg(x0, y1, x1, y1);
                if (!contains(new Point(m.X - 1, m.Y))) Seg(x0, y0, x0, y1);
                if (!contains(new Point(m.X + 1, m.Y))) Seg(x1, y0, x1, y1);
            }
        }
        return geo;
    }

    private void DrawOnionSkin(DrawingContext g)
    {
        if (!_ctx.OnionSkin) return;
        int i = _ctx.CurrentFrame;
        // 부위 화면의 효과 그림은 프레임 크기라 부위 위치만큼 옮겨 그린다
        var at = Point.Empty;
        if (_ctx.PartEffectsShown && _ctx.CurrentPart is { } part)
        {
            var o = FrameOffsetOf(part);
            at = new Point(-o.X, -o.Y);
        }
        // 먼 프레임부터 그려 가까운 프레임이 위에 오게. 멀어질수록 옅게(가장 먼 프레임 = 가까운 것의 약 40%).
        void Ghost(int d, int count)
        {
            int f = i + d;
            if (f < 0 || f >= _ctx.FrameCount || _ctx.ViewBitmap(f) is not { } bmp) return;
            int k = Math.Abs(d);
            float alpha = _onionOpacity / 100f * (count <= 1 ? 1f : 1f - 0.6f * (k - 1) / (count - 1));
            var (r, gr, b) = !_onionTint ? (1f, 1f, 1f) : d < 0 ? (1f, 0.45f, 0.45f) : (0.45f, 0.75f, 1f);
            DrawGhost(g, bmp, d, r, gr, b, alpha, at);
        }
        for (int d = _onionBefore; d >= 1; d--) Ghost(-d, _onionBefore);
        for (int d = _onionAfter; d >= 1; d--) Ghost(d, _onionAfter);
    }

    /// <summary>양파 껍질 사본 하나: 물들인 비트맵과 그것을 만든 바탕(원본 비트맵·<see cref="_viewStamp"/>·색·불투명도).</summary>
    private sealed class OnionGhost(WriteableBitmap bitmap)
    {
        public WriteableBitmap Bitmap { get; } = bitmap;
        public WriteableBitmap? Source;
        public int Stamp;
        public (float R, float G, float B, float Alpha) Tint;
    }

    /// <summary>
    /// 색을 물들이고 <paramref name="alpha"/> 불투명도로 만든 사본을 이미지 좌표 <paramref name="at"/>(그림 왼쪽 위)에 그린다(사본 비트맵은 프레임 거리마다 재사용).
    /// 원본 비트맵·<see cref="_viewStamp"/>·색·불투명도가 지난번과 같으면 다시 물들이지 않는다.
    /// </summary>
    private void DrawGhost(DrawingContext g, WriteableBitmap bmp, int key, float r, float gr, float b, float alpha, Point at)
    {
        var src = VisibleSourceRect(at.X, at.Y, bmp.PixelSize.Width, bmp.PixelSize.Height);
        if (src.IsEmpty) return;
        if (!_ghosts.TryGetValue(key, out var ghost) || ghost.Bitmap.PixelSize != bmp.PixelSize)
        {
            ghost?.Bitmap.Dispose();
            ghost = new OnionGhost(ImageUtil.NewBitmap(bmp.PixelSize.Width, bmp.PixelSize.Height));
            _ghosts[key] = ghost;
        }
        var tint = (r, gr, b, alpha);
        if (!ReferenceEquals(ghost.Source, bmp) || ghost.Stamp != _viewStamp || ghost.Tint != tint)
        {
            Tint(bmp, ghost.Bitmap, r, gr, b, alpha);
            ghost.Source = bmp;
            ghost.Stamp = _viewStamp;
            ghost.Tint = tint;
        }
        g.DrawImage(ghost.Bitmap, ToRect(src), ToRect(ImageToScreen(new Rectangle(src.X + at.X, src.Y + at.Y, src.Width, src.Height))));
    }

    private static unsafe void Tint(WriteableBitmap source, WriteableBitmap dest, float r, float gr, float b, float alpha)
    {
        using var s = source.Lock();
        using var d = dest.Lock();
        int w = s.Size.Width, h = s.Size.Height;
        for (int y = 0; y < h; y++)
        {
            byte* sp = (byte*)s.Address + y * s.RowBytes;
            byte* dp = (byte*)d.Address + y * d.RowBytes;
            for (int x = 0; x < w; x++, sp += 4, dp += 4)
            {
                // BGRA(직선 알파)
                dp[0] = (byte)(sp[0] * b);
                dp[1] = (byte)(sp[1] * gr);
                dp[2] = (byte)(sp[2] * r);
                dp[3] = (byte)(sp[3] * alpha);
            }
        }
    }

    // ───────────── 입력 ─────────────

    private double _wheelAccum;

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (!_ctx.HasProject || e.Delta.Y == 0) return;
        e.Handled = true;
        // 트랙패드(macOS)는 작은 값을 잇달아 보내므로 한 눈금(1.0)이 모일 때마다 한 단계씩 확대한다.
        if (Math.Sign(_wheelAccum) != Math.Sign(e.Delta.Y)) _wheelAccum = 0;
        _wheelAccum += e.Delta.Y;
        if (Math.Abs(_wheelAccum) < 1) return;
        int step = Math.Sign(_wheelAccum);
        _wheelAccum -= step;
        // Ctrl/⌘+휠 = 브러시(펜) 크기, 그냥 휠 = 확대·축소.
        if (Ui.HasCommand(e.KeyModifiers))
        {
            _ctx.BrushSize += step;
            Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_OnPointerWheelChanged_D2CFBB82A7,_ctx.BrushSize));
            InvalidateVisual();
            return;
        }
        ZoomStep(step, ToInt(e.GetPosition(this)));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (!_ctx.HasProject) return;
        var pt = e.GetCurrentPoint(this);
        if (_drag != DragMode.None)
        {
            if (TryCancelByOtherButton(pt, e.Pointer)) e.Handled = true;
            return;
        }
        // 곡선을 휘는 중: 처음 버튼 = 확정, 반대 버튼 = 취소(가운데 버튼·Space 끌기는 화면 이동).
        if (_curve is { } curve && pt.Properties.PointerUpdateKind is PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.RightButtonPressed
            && !(pt.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed && KeyState.IsDown(Key.Space)))
        {
            bool same = (curve.Button == MouseButton.Left) == (pt.Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed);
            if (same) CommitShapeCurve();
            else CancelShapeCurve();
            e.Handled = true;
            return;
        }
        var button = pt.Properties.PointerUpdateKind switch
        {
            PointerUpdateKind.LeftButtonPressed => MouseButton.Left,
            PointerUpdateKind.RightButtonPressed => MouseButton.Right,
            PointerUpdateKind.MiddleButtonPressed => MouseButton.Middle,
            _ => MouseButton.None,
        };
        var loc = ToInt(pt.Position);
        _mods = e.KeyModifiers;
        SetCommandHeld(Ui.HasCommand(_mods));
        _dragButton = button;
        _dragStartScreen = _lastScreen = _mouseScreen = loc;
        _dragMoved = false;
        var px = ScreenToPixel(loc);
        _startPx = _lastPx = px;
        _moveGizmoDrag = false;
        e.Handled = true;

        if (button == MouseButton.Middle || (button == MouseButton.Left && KeyState.IsDown(Key.Space)))
        {
            _drag = DragMode.Pan;
            Cursor = SizeAllCursor;
            e.Pointer.Capture(this);
            return;
        }
        if (button is not (MouseButton.Left or MouseButton.Right)) return;
        if (_ctx.IsCanvasResizing)
        {
            // 캔버스 크기 모드: 캔버스 손잡이·그림 안쪽만 끈다(그리기는 막음).
            if (BeginCanvasResizeDrag(loc, button)) e.Pointer.Capture(this);
            return;
        }
        if (_ctx.IsTransforming)
        {
            // 변형 모드: 손잡이·안쪽·바깥 띠만 끈다(도구는 쓰지 않음). 우클릭은 손잡이 = 여백, 안쪽 = 그림만 옮기기(끌지 않고 떼면 메뉴), 바깥 띠 = 상자 가운데 기준 회전.
            if (BeginTransformDrag(loc, e.ClickCount, button)) e.Pointer.Capture(this);
            return;
        }
        if (_ctx.IsTilemapSelected)
        {
            // 타일맵 화면: 타일 도구(픽셀 도구는 쓰지 않음).
            if (BeginTileDrag(button, px, e.KeyModifiers)) e.Pointer.Capture(this);
            return;
        }
        if (_ctx.IsModelSelected)
        {
            // 3D 오브젝트 레이어 화면: 3D 도구(픽셀 도구는 쓰지 않음).
            if (BeginModelDrag(button, loc)) e.Pointer.Capture(this);
            return;
        }
        if (RegionTool)
        {
            // 영역 도구: 어느 레이어 화면에서든 영역을 잡거나 새로 끈다(그리기는 하지 않음).
            if (BeginRegionDrag(button, loc)) e.Pointer.Capture(this);
            return;
        }
        if (_ctx.IsArrangeParentSelected)
        {
            // 그룹 화면: 9-slice 도구로 부위의 초록 선을 잡으면 그 선을, 이동 도구면 그룹 전체(자손째), 아니면 어떤 도구든 부위 배치.
            if (button == MouseButton.Left && _ctx.Tool == ToolKind.Slice && BeginSliceDrag(loc)) { }
            else if (button == MouseButton.Left && _ctx.Tool == ToolKind.Move)
            {
                BeginMoveGizmo(loc);
                BeginMoveGroup();
            }
            else if (button == MouseButton.Left) BeginArrange(px, e.ClickCount);
            if (_drag is DragMode.Arrange or DragMode.Slice) e.Pointer.Capture(this);
            return;
        }

        if (DragTakenOver)
        {
            if (button != MouseButton.Left) return;
            _boxEnd = px;
            _drag = DragMode.Box;
            e.Pointer.Capture(this);
            InvalidateVisual();
            return;
        }
        var mods = e.KeyModifiers;
        // Ctrl(⌘)을 캔버스 밖에서 누르고 들어와 누른 경우도 임시 이동 도구로
        if (Ui.HasCommand(mods)) BeginTempMove();
        var tool = _ctx.Tool;
        bool alt = (mods & KeyModifiers.Alt) != 0;
        // Alt+클릭: 임시 스포이드(곡선 펜의 고정점·손잡이 위면 곡선 펜이 받음 — 모서리 바꾸기·손잡이 끊기)
        if (EditorContext.IsPaintTool(tool) && alt && !(button == MouseButton.Left && CurvePenTakesAlt(loc)))
        {
            tool = ToolKind.Picker;
            _altUsed = true;
        }
        if (EditorContext.IsPaintTool(tool) && !_ctx.CanEdit)
        {
            Message?.Invoke(this, UiStrings.S_PixelCanvas_OnPointerPressed_F29C349441);
            return;
        }
        e.Pointer.Capture(this);
        TrackPointer(pt, e.Pointer, reset: true);
        var imageAt = new Avalonia.Point((pt.Position.X - _offset.X) / _zoom, (pt.Position.Y - _offset.Y) / _zoom);
        switch (tool)
        {
            case ToolKind.Pencil:
            case ToolKind.GradientPencil:
            case ToolKind.Eraser:
            case ToolKind.Dodge:
            case ToolKind.Dither:
            case ToolKind.ReplaceBrush:
                BeginPixelStroke(tool, button, Wrap(px));
                // Shift+클릭: 마지막 점에서 직선
                var strokeFrom = (mods & KeyModifiers.Shift) != 0 && _lastStrokeEnd is { } from ? from : px;
                if (_gradientStroke is not null) StartGradientStroke(strokeFrom, px);
                else foreach (var p in StrokeLine(strokeFrom, px, _strokeOrthogonal)) StampAt(p);
                // Shift+클릭 직선은 선 도형과 같이 곧은 선으로(픽셀로 3D 만들기)
                if (strokeFrom != px && tool is ToolKind.Pencil or ToolKind.GradientPencil)
                    _shapeVector = (strokeFrom, px, [.. StrokeLine(strokeFrom, px, _strokeOrthogonal).SelectMany(p => BrushCells(p))]);
                _ctx.NotifyPixels();
                BeginStrokeTracking(px, imageAt);
                _drag = DragMode.Stroke;
                break;
            case ToolKind.Brush:
            {
                BeginPixelStroke(tool, button, Wrap(px));
                // Shift+클릭: 마지막 점(칸 가운데)에서 직선
                var brushFrom = (mods & KeyModifiers.Shift) != 0 && _lastStrokeEnd is { } last ? new Avalonia.Point(last.X + 0.5, last.Y + 0.5) : imageAt;
                BeginBrushStroke(button, brushFrom, imageAt);
                BeginStrokeTracking(_strokePx, imageAt);
                _drag = DragMode.Stroke;
                break;
            }
            case ToolKind.Smudge:
                BeginPixelStroke(tool, button, Wrap(px));
                BeginSmudge(px);
                BeginStrokeTracking(px, imageAt);
                _drag = DragMode.Stroke;
                break;
            case ToolKind.LassoFill:
                BeginPixelStroke(tool, button, px);
                _lassoPath.Clear();
                _lassoPreview = null;
                _lassoPath.Add(px);
                _drag = DragMode.LassoFill;
                break;
            case ToolKind.CurvePen:
                BeginCurvePen(button, loc, e.ClickCount);
                break;
            case ToolKind.ShapePen:
                if (!BeginShapeStamps(button, px)) break;
                _ctx.NotifyPixels();
                BeginStrokeTracking(px, imageAt);
                _drag = DragMode.Stroke;
                break;
            case ToolKind.Shape:
                BeginPixelStroke(tool, button, px);
                DrawShape(px);
                _drag = DragMode.Shape;
                break;
            case ToolKind.Fill:
                BeginPixelStroke(tool, button, px);
                FillAt(Wrap(px));
                _drag = DragMode.Fill;
                break;
            case ToolKind.Gradient:
                if (button != MouseButton.Left) break;
                BeginPixelStroke(tool, button, px);
                _gradientEnd = px;
                _drag = DragMode.Gradient;
                break;
            case ToolKind.Picker:
                PickAt(Wrap(px), button);
                _drag = DragMode.Picker;
                break;
            case ToolKind.Select:
            case ToolKind.EllipseSelect:
                if (button == MouseButton.Right) { DeselectByRightClick(); break; }
                if (button != MouseButton.Left) break;
                if (CombineOf(mods) == SelectionCombine.Replace && _ctx.Selection.IsInside(px)) BeginMoveSelection();
                else
                {
                    BeginSelectionDrag(mods);
                    _strokeTool = tool;
                    _drag = DragMode.Marquee;
                }
                break;
            case ToolKind.Lasso:
                if (button == MouseButton.Right) { DeselectByRightClick(); break; }
                if (button != MouseButton.Left) break;
                if (CombineOf(mods) == SelectionCombine.Replace && _ctx.Selection.IsInside(px)) BeginMoveSelection();
                else
                {
                    BeginSelectionDrag(mods);
                    _lassoPath.Clear();
                    _lassoPreview = null;
                    _lassoPath.Add(px);
                    _drag = DragMode.Lasso;
                }
                break;
            case ToolKind.MagicWand:
                if (button == MouseButton.Right) DeselectByRightClick();
                else if (button == MouseButton.Left) WandAt(Wrap(px), CombineOf(mods));
                break;
            case ToolKind.Move:
                // 우클릭 끌기 = 그림만 옮기기(레이어 피벗은 제자리), 왼쪽은 피벗도 함께.
                _moveKeepPivot = button == MouseButton.Right;
                BeginMoveGizmo(loc);
                if (_ctx.Selection.HasSelection) BeginMoveSelection();
                else if (!BeginMoveText()) BeginMoveLayer();
                break;
            case ToolKind.Text:
                if (button == MouseButton.Left) TextPointerPressed(loc, px, e.ClickCount, (mods & KeyModifiers.Shift) != 0);
                break;
            case ToolKind.Slice:
                if (button == MouseButton.Left) BeginSliceDrag(loc);
                break;
            case ToolKind.Pivot:
                if (button != MouseButton.Left) break;
                _pivotBefore = _ctx.Pivot;
                _drag = DragMode.Pivot;
                DragPivot(loc);
                break;
        }
        if (_drag == DragMode.None) e.Pointer.Capture(null);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        // 다른 버튼을 누른 채 또 누르면(화음) 플랫폼에 따라 이동 이벤트로 온다.
        if (TryCancelByOtherButton(e.GetCurrentPoint(this), e.Pointer)) return;
        var loc = ToInt(e.GetPosition(this));
        _mouseScreen = loc;
        _mods = e.KeyModifiers;
        SetCommandHeld(Ui.HasCommand(_mods));
        if (!_ctx.HasProject) return;
        var px = ScreenToPixel(loc);
        var wrapped = Wrap(px);
        Point? hover = wrapped.X >= 0 && wrapped.Y >= 0 && wrapped.X < W && wrapped.Y < H ? wrapped : null;
        Point? cursor = hover ?? (PaintArea.Contains(wrapped) ? wrapped : null);
        if (cursor != _cursorPx)
        {
            _cursorPx = cursor;
            if (_drag == DragMode.None) InvalidateVisual();
        }
        if (hover != _hoverPx)
        {
            _hoverPx = hover;
            HoverChanged?.Invoke(this, hover);
            if (_drag == DragMode.None) InvalidateVisual();
        }
        if (_curve is not null && _drag == DragMode.None && px != _curveThrough)
        {
            _curveThrough = px;
            InvalidateVisual();
        }
        if (Math.Abs(loc.X - _dragStartScreen.X) + Math.Abs(loc.Y - _dragStartScreen.Y) > 3) _dragMoved = true;
        // 이동 도구: 잡은 축 손잡이(또는 Shift)대로 한 축에 묶음
        px = ConstrainMovePx(px);

        switch (_drag)
        {
            case DragMode.None:
                if (_ctx.IsArrangeParentSelected) UpdateHoverPart(px);
                if (_ctx.IsTilemapSelected) UpdateTileHover(px);
                if (_ctx.IsModelSelected) UpdateModelHover(loc);
                UpdateCurvePenHover(loc);
                UpdateCursor(px);
                UpdateMoveHover(loc);
                return;
            case DragMode.CurvePen:
                ContinueCurvePen(loc);
                break;
            case DragMode.CurvePenHandle:
                DragCurvePenHandle(loc);
                break;
            case DragMode.Tile:
                DragTile(px);
                break;
            case DragMode.Model3D:
                DragModel(loc);
                return;
            case DragMode.Pan:
                _offset.Offset(loc.X - _lastScreen.X, loc.Y - _lastScreen.Y);
                _lastScreen = loc;
                InvalidateVisual();
                return;
            case DragMode.Stroke:
                // 펜이 보낸 사이 점도 모두(빠른 획의 필압·모양을 살림). 손떨림 보정을 켰으면 보정한 점까지 잇는다.
                foreach (var ip in e.GetIntermediatePoints(this))
                {
                    TrackPointer(ip, e.Pointer, reset: false);
                    ContinueStroke(new Avalonia.Point((ip.Position.X - _offset.X) / _zoom, (ip.Position.Y - _offset.Y) / _zoom));
                }
                break;
            case DragMode.Shape:
                if (px == _lastPx) return;
                DrawShape(px);
                break;
            case DragMode.Box:
                if (px == _boxEnd) return;
                _boxEnd = px;
                InvalidateVisual();
                break;
            case DragMode.Gradient:
                if (px == _lastPx) return;
                DrawGradient(px);
                break;
            case DragMode.Picker:
                PickAt(wrapped, _dragButton);
                break;
            case DragMode.Marquee:
                if (_dragMoved)
                {
                    // 누를 때 더하기·겹친 곳에 쓴 Shift는 한 번 뗀 뒤에야 정사각형·정원 고정이 된다.
                    bool shift = (_mods & KeyModifiers.Shift) != 0;
                    if (!shift) _selShiftForMode = false;
                    var r = Raster.RectFromPoints(_startPx, px, shift && !_selShiftForMode);
                    var shape = _strokeTool == ToolKind.EllipseSelect ? PixelMask.Ellipse(r) : r;
                    _ctx.Selection.Select(_ctx.EditImageOrEmpty, _selBase.Combine(shape, _selCombine));
                }
                break;
            case DragMode.Lasso:
            case DragMode.LassoFill:
                if (px == _lastPx) return;
                // 빠르게 끌어도 빈틈없이 이어진 점들로.
                foreach (var p in Raster.Line(_lassoPath[^1], px).Skip(1)) _lassoPath.Add(p);
                _lassoPreview = null;
                InvalidateVisual();
                break;
            case DragMode.MoveSelection:
                if (px == _lastPx) return;
                _ctx.Selection.MoveBy(_ctx.EditImageOrEmpty, px.X - _lastPx.X, px.Y - _lastPx.Y);
                _ctx.NotifyPixels();
                break;
            case DragMode.MoveLayer:
                if (px == _lastPx) return;
                if (_moveFull is { } full)
                {
                    var cel = _ctx.EditImage!;
                    cel.Clear();
                    cel.Blit(full.Image, full.Origin.X + px.X - _startPx.X, full.Origin.Y + px.Y - _startPx.Y);
                }
                else PixelOps.Shift(_strokeBase!, _ctx.EditImage!, new Rectangle(0, 0, W, H), px.X - _startPx.X, px.Y - _startPx.Y, _ctx.MoveWrap);
                _ctx.NotifyPixels();
                break;
            case DragMode.MoveText:
                if (px == _lastPx) return;
                PreviewTextMove(px.X - _startPx.X, px.Y - _startPx.Y);
                break;
            case DragMode.TextCreate:
                if (px == _lastPx) return;
                InvalidateVisual();
                break;
            case DragMode.TextSelect:
                if (px == _lastPx) return;
                DragTextSelect(px);
                break;
            case DragMode.TextResize:
            case DragMode.TextMoveBox:
                if (px == _lastPx) return;
                DragTextBox(px);
                break;
            case DragMode.Pivot:
                DragPivot(loc);
                break;
            case DragMode.Region:
                DragRegion(loc);
                break;
            case DragMode.Slice:
                DragSlice(loc);
                break;
            case DragMode.TransformMove:
            case DragMode.TransformScale:
            case DragMode.TransformMargin:
            case DragMode.TransformImageMove:
            case DragMode.TransformRotate:
            case DragMode.TransformPivot:
                DragTransform(loc);
                break;
            case DragMode.TransformGizmo:
                DragTransformGizmo(loc);
                break;
            case DragMode.CanvasResizeEdge:
            case DragMode.CanvasResizeMove:
                DragCanvasResize(loc);
                break;
            case DragMode.Arrange:
            {
                var offset = new Point(_arrangeStart.X + px.X - _startPx.X, _arrangeStart.Y + px.Y - _startPx.Y);
                if (offset != _arrangeOffset)
                {
                    _arrangeOffset = offset;
                    InvalidateVisual();
                }
                break;
            }
        }
        _lastPx = px;
        _lastScreen = loc;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_drag == DragMode.None || e.InitialPressMouseButton != _dragButton) return;
        e.Handled = true;
        EndDrag(ToInt(e.GetPosition(this)));
        e.Pointer.Capture(null);
        // 끄는 중에 Ctrl(⌘)을 뗐으면 이제 원래 도구로
        if (_tempMoveEndPending) EndTempMove();
    }

    private void EndDrag(Point location)
    {
        var mode = _drag;
        _drag = DragMode.None;
        if (!_ctx.HasProject) return;
        switch (mode)
        {
            case DragMode.Pan:
                UpdateCursor(ScreenToPixel(location));
                break;
            case DragMode.Tile:
                EndTileDrag();
                break;
            case DragMode.Model3D:
                EndModelDrag();
                break;
            case DragMode.Stroke:
                FinishStrokeTracking();
                _lastStrokeEnd = Wrap(_strokePx);
                NotifyShapeVector();
                _shapeVector = null;
                EndPixelStroke();
                break;
            case DragMode.Shape:
                // 곡선: 양 끝을 정했으면 놓은 뒤 휘기로(끌지 않고 뗐으면 점 하나로 확정).
                if (_strokeTool == ToolKind.Shape && _strokeShape.Kind == ShapeKind.Curve && _lastPx != _startPx)
                {
                    BeginCurveBend();
                    break;
                }
                if (_strokeTool == ToolKind.Shape) NotifyShapeVector();
                _shapeVector = null;
                EndPixelStroke();
                break;
            case DragMode.Fill:
                EndPixelStroke();
                break;
            case DragMode.CurvePen:
                FinishCurvePen();
                break;
            case DragMode.CurvePenHandle:
                FinishCurvePenHandle();
                UpdateCurvePenHover(location);
                UpdateCursor(ScreenToPixel(location));
                break;
            case DragMode.Box:
                InvalidateVisual();
                if (_cellDragged is { } dragged) dragged(_startPx, _boxEnd);
                else _boxPicked?.Invoke(BoxPickRect());
                break;
            case DragMode.Gradient:
                if (_gradientEnd == _startPx)
                {
                    // 끌지 않고 뗐으면 방향이 없으므로 아무것도 칠하지 않는다.
                    _ctx.CancelStroke();
                    _strokeBase = null;
                    Message?.Invoke(this, UiStrings.S_PixelCanvas_EndDrag_E0D2C0AAD2);
                }
                else EndPixelStroke();
                InvalidateVisual();
                break;
            case DragMode.MoveLayer:
                ShowCelShift(_ctx.CommitCelShift(UiStrings.S_PixelCanvas_EndDrag_685B820F08, _lastPx.X - _startPx.X, _lastPx.Y - _startPx.Y, _ctx.MoveWrap, movePivot: !_moveKeepPivot));
                _strokeBase = null;
                _moveFull = null;
                break;
            case DragMode.MoveText:
                EndTextMove(_lastPx.X - _startPx.X, _lastPx.Y - _startPx.Y);
                break;
            case DragMode.TextCreate:
                EndTextCreate();
                break;
            case DragMode.TextSelect:
            case DragMode.TextResize:
            case DragMode.TextMoveBox:
                _textDragEffect = null;
                UpdateCursor(ScreenToPixel(location));
                break;
            case DragMode.Marquee:
                // 끌지 않고 떼면: 보통은 선택 해제, 합치기(Shift·Alt)면 선택을 그대로 둔다.
                if (!_dragMoved && _selCombine == SelectionCombine.Replace)
                {
                    _ctx.Selection.Deselect(_ctx.EditImageOrEmpty);
                    Message?.Invoke(this, UiStrings.S_PixelCanvas_EndDrag_DB199DD98F);
                }
                break;
            case DragMode.Lasso:
                if (_dragMoved && _lassoPath.Count > 1) _ctx.Selection.Select(_ctx.EditImageOrEmpty, _selBase.Combine(PixelMask.Polygon(_lassoPath), _selCombine));
                else if (_selCombine == SelectionCombine.Replace)
                {
                    _ctx.Selection.Deselect(_ctx.EditImageOrEmpty);
                    Message?.Invoke(this, UiStrings.S_PixelCanvas_EndDrag_DB199DD98F);
                }
                _lassoPath.Clear();
                _lassoPreview = null;
                InvalidateVisual();
                break;
            case DragMode.LassoFill:
                EndLassoFill();
                break;
            case DragMode.Pivot:
                _ctx.CommitPivot(_pivotBefore);
                break;
            case DragMode.Region:
                EndRegionDrag();
                UpdateCursor(ScreenToPixel(location));
                break;
            case DragMode.Slice:
                var draft = _sliceDraft;
                var slicePart = _slicePart;
                _sliceDraft = null;
                _slicePart = null;
                _sliceEdge = SliceEdge.None;
                if (draft is { } d)
                {
                    if (slicePart is not null) _ctx.SetPartBorder(slicePart, d);
                    else _ctx.SetSliceBorder(d);
                }
                UpdateCursor(ScreenToPixel(location));
                break;
            case DragMode.Arrange:
                EndArrange();
                break;
            case DragMode.TransformImageMove when !_dragMoved:
                // 안쪽을 끌지 않고 우클릭: 회전·뒤집기 메뉴(떼고 난 뒤 연다 — 포인터 캡처가 풀린 다음).
                Dispatcher.UIThread.Post(ShowTransformMenu);
                break;
            case DragMode.TransformMove:
            case DragMode.TransformScale:
            case DragMode.TransformMargin:
            case DragMode.TransformImageMove:
            case DragMode.TransformRotate:
            case DragMode.TransformPivot:
            case DragMode.TransformGizmo:
            case DragMode.CanvasResizeEdge:
            case DragMode.CanvasResizeMove:
                UpdateCursor(ScreenToPixel(location));
                break;
        }
        InvalidateVisual();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_hoverPart is not null && _drag == DragMode.None)
        {
            _hoverPart = null;
            InvalidateVisual();
        }
        if (_hoverPx is null && _cursorPx is null) return;
        _cursorPx = null;
        if (_hoverPx is not null)
        {
            _hoverPx = null;
            HoverChanged?.Invoke(this, null);
        }
        InvalidateVisual();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        // 드래그 중 캡처를 잃으면 지금까지를 확정한다.
        if (_drag != DragMode.None) EndDrag(_lastScreen);
    }

    protected override void OnLostFocus(RoutedEventArgs e)
    {
        base.OnLostFocus(e);
        if (_drag == DragMode.None) return;
        // 드래그 중 포커스를 잃으면(대화상자 등) 지금까지를 확정한다.
        EndDrag(_lastScreen);
    }

    // ───────────── 그리기 도구 ─────────────

    private void BeginPixelStroke(ToolKind tool, MouseButton button, Point start)
    {
        _tipApplied.Clear();
        var img = _ctx.BeginCelEdit()!;
        _shapeVector = null;
        _strokeBase = img.Clone();
        _strokeTool = tool;
        _strokeShape = _ctx.ShapeStyle;
        bool right = button == MouseButton.Right;
        _strokeColor = tool switch
        {
            ToolKind.Eraser => Color32.Transparent,
            _ when right && _ctx.RightButtonErases && tool is ToolKind.Pencil or ToolKind.Brush or ToolKind.GradientPencil or ToolKind.CurvePen or ToolKind.Shape or ToolKind.Fill
                or ToolKind.LassoFill
                => Color32.Transparent,
            _ => right ? _ctx.Secondary : _ctx.Primary,
        };
        _strokeColor2 = right ? _ctx.Primary : _ctx.Secondary;
        _strokeLighten = !right;
        // 캔버스 밖까지: 일반 레이어(선택 영역 없음·타일 모드 아님)면 캔버스 밖 그림에도 칠한다 — 캔버스를 채우는 그라데이션은 캔버스 안만.
        _strokeOutside = tool != ToolKind.Gradient && EditsOutside && _ctx.Selection.Clip is null ? _ctx.Project!.OverflowBounds : Rectangle.Empty;
        _replaceTarget = PixelAt(img, start);
        // 지우개 강도·채널: 지우개(와 연필·그라데이션 연필의 오른쪽 버튼 지우개) 획이고 보통 지우기(100%·R·G·B)가 아니면 픽셀마다 한 번만 줄인다
        _partialErase = _strokeColor.A == 0 && tool is ToolKind.Eraser or ToolKind.Pencil or ToolKind.GradientPencil
                        && !PartialErase.IsFull(_ctx.EraserStrength, _ctx.EraserRed, _ctx.EraserGreen, _ctx.EraserBlue);
        _visited = tool == ToolKind.Dodge || _partialErase ? new HashSet<Point>() : null;
        // 픽셀 퍼펙트를 켜면 ㄱ자 잇기 대신 대각선으로 잇고(OrthogonalStroke) 그 계단의 ㄱ자 겹 픽셀을 지운다.
        _strokeOrthogonal = OrthogonalStroke(tool);
        _ppStroke = tool is ToolKind.Pencil or ToolKind.GradientPencil or ToolKind.Eraser && _ctx.PixelPerfect && _ctx.BrushSize == 1 ? new PixelPerfectStroke() : null;
        // 그라데이션 연필: 오른쪽 버튼 = 지우개 설정이면 연필처럼 지우고, 아니면 (어느 버튼이든) 그라데이션으로 칠한다.
        _gradientStroke = tool == ToolKind.GradientPencil && !(right && _ctx.RightButtonErases) ? new GradientStroke(start, _strokeOrthogonal) : null;
        _strokeGradient = _ctx.PencilGradient;
        _strokeGradientMode = _ctx.PencilGradientMode;
        _strokeGradientInterval = _ctx.PencilGradientInterval;
        BeginFrameRecord(img);
    }

    private void EndPixelStroke()
    {
        var label = _strokeTool switch
        {
            ToolKind.Pencil => UiStrings.S_PixelCanvas_EndPixelStroke_CF98AEC3ED,
            ToolKind.GradientPencil => UiStrings.GradientPencil_UndoLabel,
            ToolKind.ShapePen => UiStrings.ShapePen_UndoLabel,
            ToolKind.CurvePen => MainStrings.Tool_CurvePen_Name,
            ToolKind.Eraser => UiStrings.S_PixelCanvas_EndPixelStroke_8EFE7C05AE,
            ToolKind.Fill => UiStrings.S_PixelCanvas_EndPixelStroke_94045434EF,
            ToolKind.Gradient => UiStrings.S_PixelCanvas_EndPixelStroke_45906D38E1,
            ToolKind.Shape => ToolOptionsPanel.ShapeName(_strokeShape.Kind),
            ToolKind.Dodge when _ctx.DodgeMode == DodgeMode.Saturation => _strokeLighten ? UiStrings.DodgeMode_SaturateUndo : UiStrings.DodgeMode_DesaturateUndo,
            ToolKind.Dodge => _strokeLighten ? UiStrings.S_PixelCanvas_EndPixelStroke_57BA62C92E : UiStrings.S_PixelCanvas_EndPixelStroke_D019BA28D7,
            ToolKind.Dither => UiStrings.S_PixelCanvas_EndPixelStroke_1C14189718,
            ToolKind.Brush => MainStrings.Tool_Brush_Name,
            ToolKind.LassoFill => MainStrings.Tool_LassoFill_Name,
            ToolKind.Smudge => MainStrings.Tool_Smudge_Name,
            _ => UiStrings.S_PixelCanvas_EndPixelStroke_E40CB15E95,
        };
        CommitStrokeWithFrames(label);
        if (_strokeTool is not (ToolKind.Eraser or ToolKind.Dodge or ToolKind.Gradient or ToolKind.GradientPencil or ToolKind.ShapePen or ToolKind.Smudge) && _strokeColor.A != 0) _ctx.PushRecentColor(_strokeColor);
        _strokeBase = null;
        _ppStroke = null;
        _gradientStroke = null;
        EndShapeStamps();
        ResetStrokeTracking();
        _visited = null;
        _strokeOutside = Rectangle.Empty;
        EndFrameRecord();
    }

    /// <summary>도형(또는 브러시 획)을 그리는 중에 반대쪽 버튼을 누르면 그 획을 취소한다. 취소했으면 true.</summary>
    private bool TryCancelByOtherButton(PointerPoint pt, IPointer pointer)
    {
        if (_drag == DragMode.Model3D && pt.Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed)
        {
            // 3D 변형 중 오른쪽 버튼 = 취소
            CancelModelDrag();
            pointer.Capture(null);
            return true;
        }
        if (_drag == DragMode.Box && pt.Properties.PointerUpdateKind == PointerUpdateKind.RightButtonPressed)
        {
            // 사각형 고르기 중 오른쪽 버튼 = 취소
            _drag = DragMode.None;
            pointer.Capture(null);
            InvalidateVisual();
            return true;
        }
        if (_drag is not (DragMode.Shape or DragMode.Stroke or DragMode.Gradient or DragMode.Tile or DragMode.CurvePen or DragMode.CurvePenHandle or DragMode.LassoFill)) return false;
        var kind = pt.Properties.PointerUpdateKind;
        bool other = (_dragButton == MouseButton.Left && kind == PointerUpdateKind.RightButtonPressed)
                     || (_dragButton == MouseButton.Right && kind == PointerUpdateKind.LeftButtonPressed);
        if (!other) return false;
        if (_drag == DragMode.Tile) CancelTileDrag();
        else if (!CancelCurvePenDrag()) CancelPixelStroke();
        pointer.Capture(null);
        return true;
    }

    /// <summary>그리던 획을 버린다(셀은 시작 전으로, 실행취소 기록 없음). 누르고 있던 버튼을 떼도 아무 일도 없다.</summary>
    private void CancelPixelStroke()
    {
        _drag = DragMode.None;
        _ctx.CancelStroke();
        _strokeBase = null;
        _ppStroke = null;
        _gradientStroke = null;
        EndShapeStamps();
        ResetStrokeTracking();
        _lassoPath.Clear();
        _lassoPreview = null;
        _visited = null;
        _strokeOutside = Rectangle.Empty;
        EndFrameRecord();
        Message?.Invoke(this, UiStrings.S_PixelCanvas_CancelPixelStroke_53972D288A);
        InvalidateVisual();
    }

    /// <summary>점들을 타일 모드 감기 → 대칭(축: <see cref="EditorContext.MirrorAxes"/>) 순으로 바꾼다. 타일 모드면 피벗 축 대칭으로 캔버스 밖에 나간 점도 다시 감는다.</summary>
    private List<Point> Targets(IEnumerable<Point> pts)
    {
        var list = Raster.Mirror(pts.Select(Wrap), _ctx.MirrorAxes, _ctx.MirrorX, _ctx.MirrorY);
        return _tiledMode && (_ctx.MirrorX || _ctx.MirrorY) ? list.Select(Wrap).Distinct().ToList() : list;
    }

    /// <summary>칸의 지금 색: 셀, 또는 이번 획이 캔버스 밖에도 칠하면 그 셀의 캔버스 밖 그림(칠할 수 없는 칸은 투명).</summary>
    private Color32 PixelAt(PixelImage img, Point m)
        => img.Contains(m.X, m.Y) ? img.Get(m.X, m.Y) : _strokeOutside.Contains(m) ? _ctx.Project!.GetStrokeOutside(m.X, m.Y) : Color32.Transparent;

    /// <summary>칸의 획 시작 때 색(<see cref="PixelAt"/>과 같은 범위).</summary>
    private Color32 BaseAt(Point m)
        => _strokeBase!.Contains(m.X, m.Y) ? _strokeBase.Get(m.X, m.Y)
            : _strokeOutside.Contains(m) ? _ctx.Project!.GetStrokeOutside(m.X, m.Y, before: true) : Color32.Transparent;

    /// <summary>이번 획이 칠할 수 있는 칸인지(셀 안, 또는 캔버스 밖까지 칠하면 그 범위 안).</summary>
    private bool CanPaint(PixelImage img, Point m) => img.Contains(m.X, m.Y) || _strokeOutside.Contains(m);

    /// <summary>칸을 칠한다: 셀, 또는 캔버스 밖 그림(칠할 수 없는 칸은 무시).</summary>
    private void Put(PixelImage img, Point m, Color32 color)
    {
        if (img.Contains(m.X, m.Y)) img.Set(m.X, m.Y, color);
        else if (_strokeOutside.Contains(m)) _ctx.Project!.SetStrokeOutside(m.X, m.Y, color);
    }

    /// <summary>점들을 칠한다(<see cref="Raster.Plot"/> + 캔버스 밖 칸, 선택 영역 밖은 무시). 적용 프레임 기록에는 색 넣기로 남긴다.</summary>
    /// <summary>연필 쪽 도장(커스텀 모양이면 그 모양)이 <paramref name="p"/>에 덮는 칸.</summary>
    private List<Point> BrushCells(Point p)
    {
        var offsets = _ctx.Brush.Offsets;
        var cells = new List<Point>(offsets.Count);
        foreach (var o in offsets) cells.Add(new Point(p.X + o.X, p.Y + o.Y));
        return cells;
    }

    /// <summary>획 안에서 칸마다 칠한 가장 진한 덮음(투명도를 쓰는 커스텀 모양 연필 — 겹쳐도 더 진해지지 않게).</summary>
    private readonly Dictionary<Point, byte> _tipApplied = [];

    /// <summary>투명도를 쓰는 커스텀 모양 연필 도장: 칸마다 덮는 정도만큼 획 시작 때 색 위에 섞는다(브러시 도구와 같은 규칙).</summary>
    private void BlendTip(PixelImage img, Point p, IReadOnlyList<float> coverages, PixelMask? clip)
    {
        var offsets = _ctx.Brush.Offsets;
        for (int i = 0; i < offsets.Count; i++)
        {
            byte a = BrushComposite.ToByte(coverages[i]);
            if (a == 0) continue;
            foreach (var m in Targets([new Point(p.X + offsets[i].X, p.Y + offsets[i].Y)]))
            {
                if (clip is { } c && !c.Contains(m) || !CanPaint(img, m)) continue;
                if (_tipApplied.TryGetValue(m, out var previous) && previous >= a) continue;
                _tipApplied[m] = a;
                Put(img, m, BrushComposite.Apply(BaseAt(m), _strokeColor, a));
                RecordOp(img, m, a == 255 ? new PixelOp(PixelOpKind.Set, _strokeColor)
                    : new PixelOp(PixelOpKind.BrushOver, _strokeColor.WithAlpha((byte)((_strokeColor.A * a + 127) / 255))));
            }
        }
    }

    private void Plot(PixelImage img, IEnumerable<Point> points, Color32 color, PixelMask? clip)
    {
        if (_frameOps is not null)
            foreach (var m in points)
                if (clip is null || clip.Value.Contains(m)) RecordOp(img, m, new PixelOp(PixelOpKind.Set, color));
        if (_strokeOutside.IsEmpty)
        {
            Raster.Plot(img, points, color, clip);
            return;
        }
        foreach (var m in points)
            if (clip is null || clip.Value.Contains(m)) Put(img, m, color);
    }

    /// <summary>
    /// 그라데이션 연필 획의 첫 도장: <paramref name="from"/>(거리 0)에서 <paramref name="to"/>까지(Shift+클릭 직선, 같으면 점 하나).
    /// </summary>
    private void StartGradientStroke(Point from, Point to)
    {
        _gradientStroke = new GradientStroke(from, _strokeOrthogonal);
        StampGradient(from, 0);
        ContinueGradientStroke(to);
    }

    /// <summary>그라데이션 연필 획을 <paramref name="to"/>까지 늘이고 기록한 픽셀을 모두 다시 칠한다(획 전체 모드는 지금 길이로 다시 나눈다).</summary>
    private void ContinueGradientStroke(Point to)
    {
        var stroke = _gradientStroke!;
        foreach (var (center, distance) in stroke.LineTo(to)) StampGradient(center, distance);
        var project = _ctx.Project!;
        stroke.Render(_ctx.EditImage!, _strokeGradient, _strokeGradientMode, _strokeGradientInterval,
            _strokeOutside.IsEmpty ? null : (x, y, c) => project.SetStrokeOutside(x, y, c));
    }

    /// <summary>그라데이션 연필 도장 하나: 덮은 픽셀(대칭 포함, 선택 영역·칠할 수 있는 칸)에 획 위 거리를 기록한다. 칠하기는 <see cref="GradientStroke.Render"/>.</summary>
    private void StampGradient(Point p, double distance)
    {
        var img = _ctx.EditImage!;
        var clip = _ctx.Selection.Clip;
        var stroke = _gradientStroke!;
        bool Inside(Point m) => (clip is null || clip.Value.Contains(m)) && CanPaint(img, m);
        if (_ppStroke is not null)
        {
            var (draw, restore) = _ppStroke.Add(p);
            if (restore is { } r)
            {
                var back = Targets([r]).Where(Inside).ToList();
                foreach (var m in back) Put(img, m, BaseAt(m));
                stroke.Forget(back);
            }
            if (draw is { } d) stroke.Record(Targets([d]).Where(Inside), distance);
            return;
        }
        stroke.Record(Targets(BrushCells(p)).Where(Inside), distance);
    }

    private void StampAt(Point p)
    {
        var img = _ctx.EditImage!;
        var clip = _ctx.Selection.Clip;
        switch (_strokeTool)
        {
            case ToolKind.Dither:
                foreach (var m in Targets(BrushCells(p)))
                    if (clip is null || clip.Value.Contains(m))
                    {
                        var color = Raster.DitherUsesPrimary(m.X, m.Y, _ctx.DitherPattern) ? _strokeColor : _strokeColor2;
                        Put(img, m, color);
                        RecordOp(img, m, new PixelOp(PixelOpKind.Set, color));
                    }
                return;
            case ToolKind.Dodge:
            {
                float amount = _ctx.DodgeStrength / 100f;
                var mode = _ctx.DodgeMode;
                foreach (var m in Targets(BrushCells(p)))
                    if ((clip is null || clip.Value.Contains(m)) && CanPaint(img, m) && _visited!.Add(m))
                    {
                        Put(img, m, DodgeBurn.Apply(PixelAt(img, m), _strokeLighten, amount, mode));
                        RecordOp(img, m, new PixelOp(PixelOpKind.Dodge));
                    }
                return;
            }
            case ToolKind.ReplaceBrush:
                // 다른 프레임에서는 같은 자리의 그 프레임 색이 획을 시작한 색과 같을 때 바꾸므로, 덮은 칸은 모두 기록한다.
                foreach (var m in Targets(BrushCells(p)))
                    if ((clip is null || clip.Value.Contains(m)) && CanPaint(img, m))
                    {
                        RecordOp(img, m, new PixelOp(PixelOpKind.Replace, _strokeColor));
                        if (Color32.SameVisible(BaseAt(m), _replaceTarget)) Put(img, m, _strokeColor);
                    }
                return;
        }
        if (_partialErase)
        {
            if (_ppStroke is not null)
            {
                var (draw, restore) = _ppStroke.Add(p);
                if (restore is { } r)
                    foreach (var m in Targets([r]))
                        if ((clip is null || clip.Value.Contains(m)) && CanPaint(img, m))
                        {
                            Put(img, m, BaseAt(m));
                            _visited!.Remove(m);
                            ForgetOp(m);
                        }
                if (draw is { } d) EraseCells(Targets([d]));
                return;
            }
            EraseCells(Targets(BrushCells(p)));
            return;
        }
        if (_ppStroke is not null)
        {
            var (draw, restore) = _ppStroke.Add(p);
            if (restore is { } r)
                foreach (var m in Targets([r]))
                    if (clip is null || clip.Value.Contains(m))
                    {
                        Put(img, m, BaseAt(m));
                        ForgetOp(m);
                    }
            if (draw is { } d) Plot(img, Targets([d]), _strokeColor, clip);
            return;
        }
        if (_ctx.Brush.Coverages is { } coverages && _strokeTool == ToolKind.Pencil)
        {
            BlendTip(img, p, coverages, clip);
            return;
        }
        Plot(img, Targets(BrushCells(p)), _strokeColor, clip);

        // 강도·채널 지우기: 획 시작 때 색에서 한 번만 줄인다(한 획 안에서 겹쳐 문질러도 더 줄지 않음)
        void EraseCells(IEnumerable<Point> cells)
        {
            foreach (var m in cells)
                if ((clip is null || clip.Value.Contains(m)) && CanPaint(img, m) && _visited!.Add(m))
                {
                    Put(img, m, PartialErase.Apply(BaseAt(m), _ctx.EraserStrength, _ctx.EraserRed, _ctx.EraserGreen, _ctx.EraserBlue));
                    RecordOp(img, m, new PixelOp(PixelOpKind.PartialErase));
                }
        }
    }

    private void DrawShape(Point end)
    {
        var img = _ctx.EditImage!;
        img.CopyFrom(_strokeBase!);
        _ctx.Project?.ResetStrokeOutside();
        _frameOps?.Clear();
        bool shift = (_mods & KeyModifiers.Shift) != 0;
        var pts = _ctx.ShapeFilled && Shapes.CanFill(_strokeShape.Kind)
            ? Shapes.Fill(_strokeShape, _startPx, end, shift)
            : WithBrush(Shapes.Outline(_strokeShape, _startPx, end, shift));
        Plot(img, Targets(pts), _strokeColor, _ctx.Selection.Clip);
        _shapeVector = _strokeShape.Kind == ShapeKind.Line ? (_startPx, shift ? Shapes.SnapLineEnd(_startPx, end) : end, [.. pts]) : null;
        _ctx.NotifyPixels();
    }

    /// <summary>선·곡선의 끝점(놓은 곳, Shift면 15° 단위로 맞춘 곳).</summary>
    private Point ShapeEnd() => (_mods & KeyModifiers.Shift) != 0 ? Shapes.SnapLineEnd(_startPx, _lastPx) : _lastPx;

    /// <summary>곡선의 양 끝을 정한 획을 거두고(셀은 그대로) 휘기를 시작한다. 휘는 점은 처음에 두 끝의 가운데(직선).</summary>
    private void BeginCurveBend()
    {
        var a = _startPx;
        var b = ShapeEnd();
        _ctx.CancelStroke();
        _strokeBase = null;
        _strokeOutside = Rectangle.Empty;
        EndFrameRecord();
        _curve = (a, b, _dragButton);
        _curveThrough = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);
        Message?.Invoke(this, UiStrings.Shape_CurveBend);
        InvalidateVisual();
    }

    /// <summary>캔버스에서 확정을 기다리는 그림(도형의 휘던 곡선, 곡선 펜의 미리 보던 선)을 칠한다(Enter·도구 바꾸기). 없었으면 false.</summary>
    public bool CommitCurve() => CommitShapeCurve() | CommitCurvePen();

    /// <summary>캔버스에서 확정을 기다리는 그림을 버린다(Esc·Ctrl+Z). 없었으면 false.</summary>
    public bool CancelCurve() => CancelShapeCurve() | CancelCurvePen();

    /// <summary>휘던 곡선을 칠한다(실행취소 한 단계). 휘는 중이 아니었으면 false.</summary>
    private bool CommitShapeCurve()
    {
        if (_curve is not { } curve) return false;
        _curve = null;
        // 빈 셀은 EditImage가 null이지만 획을 시작하면(BeginPixelStroke) 셀이 생긴다.
        if (_ctx.CanEdit && !_ctx.IsArrangeParentSelected && !_ctx.IsTilemapSelected)
        {
            BeginPixelStroke(ToolKind.Shape, curve.Button, curve.A);
            _strokeShape = _strokeShape with { Kind = ShapeKind.Curve };
            Plot(_ctx.EditImage!, Targets(WithBrush(CurvePoints(curve))), _strokeColor, _ctx.Selection.Clip);
            _ctx.NotifyPixels();
            EndPixelStroke();
        }
        InvalidateVisual();
        return true;
    }

    /// <summary>휘던 곡선을 버린다(Esc·Ctrl+Z·반대 버튼). 휘는 중이 아니었으면 false.</summary>
    private bool CancelShapeCurve()
    {
        if (_curve is null) return false;
        _curve = null;
        Message?.Invoke(this, UiStrings.S_PixelCanvas_CancelPixelStroke_53972D288A);
        InvalidateVisual();
        return true;
    }

    /// <summary>선 점들에 브러시(크기·모양)를 입힌다.</summary>
    private List<Point> WithBrush(List<Point> pts)
    {
        if (_ctx.BrushSize <= 1) return pts;
        var set = new HashSet<Point>();
        var list = new List<Point>();
        foreach (var p in pts)
            foreach (var b in BrushCells(p))
                if (set.Add(b)) list.Add(b);
        return list;
    }

    /// <summary>그라데이션을 시작점 → <paramref name="end"/>(Shift: 45° 단위)로 다시 칠한다(획 시작 전 그림 위에).</summary>
    private void DrawGradient(Point end)
    {
        if ((_mods & KeyModifiers.Shift) != 0) end = Raster.SnapAngle(_startPx, end);
        _gradientEnd = end;
        var img = _ctx.EditImage!;
        img.CopyFrom(_strokeBase!);
        GradientFill.Apply(img, _startPx, end, _ctx.GradientStops, _ctx.GradientInterpolation, _ctx.GradientDither, _ctx.Selection.Clip, _ctx.GradientAlphaStops,
            _ctx.GradientColorSpace, _ctx.GradientFill);
        _ctx.NotifyPixels();
        InvalidateVisual();
    }

    /// <summary>사각형 고르기(<see cref="BoxPicked"/>)의 지금 사각형: 누른 칸과 끈 칸을 모두 담고, Shift면 긴 변에 맞춘 정사각형(누른 칸 쪽 모서리 고정).</summary>
    private Rectangle BoxPickRect()
    {
        int dx = _boxEnd.X - _startPx.X, dy = _boxEnd.Y - _startPx.Y;
        if ((_mods & KeyModifiers.Shift) != 0)
        {
            int side = Math.Max(Math.Abs(dx), Math.Abs(dy));
            dx = dx < 0 ? -side : side;
            dy = dy < 0 ? -side : side;
        }
        return new Rectangle(Math.Min(_startPx.X, _startPx.X + dx), Math.Min(_startPx.Y, _startPx.Y + dy), Math.Abs(dx) + 1, Math.Abs(dy) + 1);
    }

    private static readonly IBrush BoxPreviewFill = AppTheme.Brush(Color.FromArgb(90, 255, 255, 255));
    private static readonly IPen BoxPreviewPen = AppTheme.Pen(Color.FromArgb(160, 255, 255, 255), 1, Dash);

    /// <summary>
    /// 사각형 고르기·칸 끌기 중: 미리 볼 모양(<see cref="BoxPreview"/>·<see cref="CellDragPreview"/>)이 있으면 그 칸을 옅게 칠하고 테두리를,
    /// 사각형 고르기면 상자를 점선으로(모양이 없으면 상자만).
    /// </summary>
    private void DrawBoxPick(DrawingContext g)
    {
        var r = BoxPickRect();
        var rect = new Rect(ImageToScreen(r.X, r.Y), ImageToScreen(r.Right, r.Bottom));
        var preview = _cellDragged is not null ? CellDragPreview?.Invoke(_startPx, _boxEnd) : BoxPreview?.Invoke(r);
        if (preview is not { } mask)
        {
            if (_cellDragged is not null) return;
            g.DrawRectangle(null, CursorOutlineBackPen, rect);
            g.DrawRectangle(null, CursorOutlineFrontPen, rect);
            return;
        }
        if (_cellDragged is null) g.DrawRectangle(null, BoxPreviewPen, rect);
        var m = mask.Bounds;
        for (int y = m.Top; y < m.Bottom; y++)
            for (int x = m.Left; x < m.Right; x++)
                if (mask.Contains(x, y)) g.FillRectangle(BoxPreviewFill, new Rect(ImageToScreen(x, y), ImageToScreen(x + 1, y + 1)));
        var geo = new StreamGeometry();
        using (var c = geo.Open())
            foreach (var (a, b) in MaskOutline(mask))
            {
                c.BeginFigure(ImageToScreen(a.X, a.Y), false);
                c.LineTo(ImageToScreen(b.X, b.Y));
                c.EndFigure(false);
            }
        g.DrawGeometry(null, CursorOutlineBackPen, geo);
        g.DrawGeometry(null, CursorOutlineFrontPen, geo);
    }

    /// <summary>그라데이션을 끄는 동안 시작점·끝점을 잇는 안내선.</summary>
    private void DrawGradientGuide(DrawingContext g)
    {
        var a = ImageToScreen(_startPx.X + 0.5, _startPx.Y + 0.5);
        var b = ImageToScreen(_gradientEnd.X + 0.5, _gradientEnd.Y + 0.5);
        if (_ctx.GradientFill.Area == GradientArea.DragBox)
        {
            // 칠할 곳 = 끈 사각형: 그 테두리를 점선으로.
            var box = new Rect(ImageToScreen(Math.Min(_startPx.X, _gradientEnd.X), Math.Min(_startPx.Y, _gradientEnd.Y)),
                ImageToScreen(Math.Max(_startPx.X, _gradientEnd.X) + 1, Math.Max(_startPx.Y, _gradientEnd.Y) + 1));
            g.DrawRectangle(null, BoxPreviewPen, box);
        }
        g.DrawLine(CursorOutlineBackPen, a, b);
        g.DrawLine(CursorOutlineFrontPen, a, b);
        const double r = 3.5;
        g.DrawEllipse(Brushes.White, CursorBlackPen, a, r, r);
        g.DrawEllipse(Brushes.Black, CursorWhitePen, b, r, r);
    }

    private void FillAt(Point p)
    {
        var img = _ctx.EditImage!;
        if (!CanPaint(img, p)) return;
        // 보이는 레이어 기준: 칠하기 전 합성으로 영역을 정한다(대칭 점들도 같은 기준).
        var sample = _ctx.FillSampleVisible ? _ctx.VisibleImage() : null;
        if (sample is not null && (sample.Width != img.Width || sample.Height != img.Height)) sample = null;
        int changed = 0;
        foreach (var m in Targets([p]))
        {
            _frameFillSeeds?.Add(m);
            changed += img.Contains(m.X, m.Y)
                ? Raster.FloodFill(img, m.X, m.Y, _strokeColor, _ctx.FillContiguous, _ctx.Selection.Clip,
                    _ctx.FillToleranceChannels, _ctx.FillDiagonal, sample, _ctx.FillColorMode)
                : FillOutside(m);
        }
        if (changed > 0) _ctx.NotifyPixels();
    }

    /// <summary>
    /// 캔버스 밖을 눌러 채우기: 지금 셀의 캔버스 밖 그림을 감싼 사각형 안에서 그 그림의 색으로 영역을 정하고, 캔버스 칸은 벽이다
    /// (캔버스 안을 누르면 캔버스 안만 채우는 것과 같이 누른 쪽만). 그림이 없는 빈 곳은 채우지 않는다. 바뀐 픽셀 수.
    /// </summary>
    private int FillOutside(Point m)
    {
        if (!_strokeOutside.Contains(m) || _ctx.Project is not { } p || p.GetCelOverflowLive(_ctx.CurrentLayer, _ctx.CurrentFrame) is not { } o) return 0;
        int changed = 0;
        foreach (var at in OutsideFillRegion(o.Image, o.Origin, m))
            if (p.SetStrokeOutside(at.X, at.Y, _strokeColor)) changed++;
        return changed;
    }

    /// <summary>
    /// 캔버스 밖 그림 <paramref name="image"/>(왼쪽 위 = 캔버스 좌표 <paramref name="origin"/>)에서 <paramref name="m"/>을 눌러 채울 칸들(캔버스 좌표):
    /// 그림을 감싼 사각형 안에서 그 그림의 색으로 영역을 정하고 캔버스 칸은 벽이다. 그림이 없는 빈 곳이면 없음.
    /// </summary>
    private List<Point> OutsideFillRegion(PixelImage image, Point origin, Point m)
    {
        var cells = new List<Point>();
        var bounds = image.GetOpaqueBounds();
        int sx = m.X - origin.X, sy = m.Y - origin.Y;
        if (!bounds.Contains(sx, sy)) return cells;
        var canvas = new Rectangle(-origin.X, -origin.Y, W, H);
        var bits = new bool[bounds.Width * bounds.Height];
        for (int y = 0; y < bounds.Height; y++)
            for (int x = 0; x < bounds.Width; x++)
                bits[y * bounds.Width + x] = !canvas.Contains(bounds.X + x, bounds.Y + y);
        var region = Raster.FloodRegion(image, sx, sy, _ctx.FillContiguous, new PixelMask(bounds, bits), _ctx.FillToleranceChannels,
            _ctx.FillDiagonal, _ctx.FillColorMode);
        for (int y = bounds.Top; y < bounds.Bottom; y++)
            for (int x = bounds.Left; x < bounds.Right; x++)
                if (region.Contains(x, y)) cells.Add(new Point(origin.X + x, origin.Y + y));
        return cells;
    }

    /// <summary>캔버스 밖 칸의 색: 또렷이 보이는 지금 레이어의 캔버스 밖 그림에서(그림을 감싼 사각형 안만, 아니면 null).</summary>
    private Color32? OutsideColorAt(Point p)
        => EditsOutside && _ctx.Project!.GetCelOverflowLive(_ctx.CurrentLayer, _ctx.CurrentFrame) is { } o && new Rectangle(o.Origin, o.Image.Size).Contains(p)
            ? o.Image.Get(p.X - o.Origin.X, p.Y - o.Origin.Y) : null;

    /// <summary>
    /// 색을 집는다: 보이는 색(합성 결과) 또는 현재 레이어의 색(스포이드 기준 옵션). 떠 있는 선택 내용이 위에 있으면 그 색.
    /// 캔버스 밖은 보이는 지금 레이어의 캔버스 밖 그림에서(<see cref="OutsideColorAt"/>).
    /// </summary>
    private void PickAt(Point p, MouseButton button)
    {
        Color32 c;
        if (p.X < 0 || p.Y < 0 || p.X >= W || p.Y >= H)
        {
            if (OutsideColorAt(p) is not { } outside) return;
            c = outside;
        }
        else
        {
            c = _ctx.PickerSampleVisible ? _ctx.CompositeColorAt(p.X, p.Y)
                : _ctx.EditImage is { } cel ? cel.Get(p.X, p.Y) : Color32.Transparent;
            if (_ctx.Selection.Floating is { } f && _ctx.Selection.Bounds.Contains(p))
            {
                var fc = f.Get(p.X - _ctx.Selection.Bounds.X, p.Y - _ctx.Selection.Bounds.Y);
                if (fc.A != 0) c = fc;
            }
        }
        if (button == MouseButton.Right) _ctx.Secondary = c;
        else _ctx.Primary = c;
    }

    /// <summary>선택 도구에서 오른쪽 클릭: 떠 있는 내용을 내려놓고 선택을 푼다(Ctrl+D와 같음).</summary>
    private void DeselectByRightClick()
    {
        if (!_ctx.Selection.HasSelection) return;
        _ctx.CommitFloating();
        _ctx.Selection.Deselect(_ctx.EditImageOrEmpty);
        Message?.Invoke(this, UiStrings.S_PixelCanvas_DeselectByRightClick_1E4DB6CE1A);
    }

    /// <summary>
    /// 스마트 선택: 클릭한 곳과 맞는 색 영역을 선택한다(채우기의 허용 오차·이어진 영역·대각선·기준 설정, 선택 방식).
    /// <paramref name="combine"/>대로 지금 선택과 합치고, 맞는 곳이 없으면(바꾸기일 때) 선택 해제.
    /// </summary>
    private void WandAt(Point p, SelectionCombine combine)
    {
        if (p.X < 0 || p.Y < 0 || p.X >= W || p.Y >= H) return;
        _ctx.CommitFloating();
        if (combine is SelectionCombine.Subtract or SelectionCombine.Intersect) _altUsed = true;   // Alt를 떼도 메뉴가 열리지 않게
        var source = WandSource();
        if (!source.Contains(p.X, p.Y)) return;
        var current = _ctx.Selection.Region;
        var region = WandRegionAt(source, p) ?? default;
        _ctx.Selection.Select(_ctx.EditImageOrEmpty, current.Combine(region, combine));
        var sel = _ctx.Selection;
        Message?.Invoke(this, sel.HasSelection ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_WandAt_2BA26AADD0,sel.Region.Count,sel.Bounds.Width,sel.Bounds.Height) : UiStrings.S_PixelCanvas_WandAt_7AF3F5F46E);
    }

    /// <summary>스마트 선택이 색을 재는 그림: 보이는 레이어 기준이면 합성 사본, 아니면 현재 셀.</summary>
    private PixelImage WandSource() => _ctx.FillSampleVisible ? _ctx.VisibleImage() : _ctx.EditImageOrEmpty;

    /// <summary>
    /// 스마트 선택이 <paramref name="p"/>를 누르면 고를 영역(지금 선택과 합치기 전). 이미 선택된 칸을 눌러도 그 칸에서 새로 잰다
    /// (Shift로 더하면 그 판정이 지금 선택 밖으로 넓어질 수 있음). 새로 찾은 칸이 <paramref name="maxCount"/>를 넘으면 null.
    /// </summary>
    private PixelMask? WandRegionAt(PixelImage source, Point p, int maxCount = int.MaxValue)
        => Raster.WandRegion(source, p.X, p.Y, _ctx.WandMode, _ctx.FillContiguous, _ctx.FillToleranceChannels, _ctx.FillDiagonal,
            _ctx.FillColorMode, maxCount);

    private void ResetWandPreview()
    {
        _wandPreview = null;
        _wandSource = null;
    }

    /// <summary>
    /// 스마트 선택 미리보기: 마우스를 올린 곳을 지금 누르면(지금 Shift·Alt 그대로) 새로 선택될 칸을 파랗게, 선택에서 빠질 칸을 빨갛게 덮는다.
    /// 이미 선택된 채 남는 칸은 덮지 않아 개미 줄과 겹치지 않는다. 새로 찾은 칸이 한도(<see cref="EditorContext.WandPreviewLimit"/>)를 넘으면 보이지 않는다.
    /// </summary>
    private void DrawWandPreview(DrawingContext g)
    {
        if (_ctx.Tool != ToolKind.MagicWand || !_ctx.WandPreview || _drag != DragMode.None || _hoverPx is not { } p || !_ctx.HasProject
            || _ctx.IsTransforming || _ctx.IsCanvasResizing || _ctx.IsArrangeParentSelected || _ctx.IsTilemapSelected || _ctx.IsModelSelected || _ctx.Selection.IsFloating || _peekPrevious) return;
        var combine = CombineOf(_mods);
        if (_wandPreview is not { } pv || pv.At != p || pv.Combine != combine) _wandPreview = pv = BuildWandPreview(p, combine);
        foreach (var r in pv.Removed) g.FillRectangle(WandRemoveBrush, ToRect(ImageToScreen(r)));
        foreach (var r in pv.Added) g.FillRectangle(WandAddBrush, ToRect(ImageToScreen(r)));
    }

    private (Point At, SelectionCombine Combine, List<Rectangle> Added, List<Rectangle> Removed) BuildWandPreview(Point p, SelectionCombine combine)
    {
        _wandSource ??= WandSource();
        var current = _ctx.Selection.Region;
        if (!_wandSource.Contains(p.X, p.Y) || WandRegionAt(_wandSource, p, _ctx.WandPreviewLimit) is not { } region)
            return (p, combine, [], []);
        var result = current.Combine(region, combine);
        return (p, combine, Spans(result.Combine(current, SelectionCombine.Subtract)), Spans(current.Combine(result, SelectionCombine.Subtract)));

        // 줄마다 이어진 칸을 사각형 하나로(칸마다 그리지 않게).
        static List<Rectangle> Spans(PixelMask m)
        {
            var spans = new List<Rectangle>();
            var b = m.Bounds;
            for (int y = b.Top; y < b.Bottom; y++)
                for (int x = b.Left; x < b.Right; x++)
                {
                    if (!m.Contains(x, y)) continue;
                    int start = x;
                    while (x + 1 < b.Right && m.Contains(x + 1, y)) x++;
                    spans.Add(new Rectangle(start, y, x - start + 1, 1));
                }
            return spans;
        }
    }

    /// <summary>선택 도구를 누를 때의 수정 키로 정하는 합치기: Shift = 더하기, Alt = 빼기, Shift+Alt = 겹친 곳만.</summary>
    private static SelectionCombine CombineOf(KeyModifiers mods)
    {
        bool shift = (mods & KeyModifiers.Shift) != 0, alt = (mods & KeyModifiers.Alt) != 0;
        return shift && alt ? SelectionCombine.Intersect : alt ? SelectionCombine.Subtract : shift ? SelectionCombine.Add : SelectionCombine.Replace;
    }

    /// <summary>사각·원·자유 선택 끌기 시작: 떠 있는 픽셀을 내려놓고 지금 선택을 합칠 바탕으로 기억한다.</summary>
    private void BeginSelectionDrag(KeyModifiers mods)
    {
        _ctx.CommitFloating();
        _selCombine = CombineOf(mods);
        _selBase = _ctx.Selection.Region;
        _selShiftForMode = (mods & KeyModifiers.Shift) != 0;
        if ((mods & KeyModifiers.Alt) != 0) _altUsed = true;   // Alt를 떼도 메뉴가 열리지 않게
        Cursor = SelectCursor(_selCombine);   // 끄는 동안 합치기가 그대로라 커서도 그대로
    }

    // ───────────── 선택 영역·이동 ─────────────

    private void BeginMoveSelection()
    {
        if (!_ctx.CanEdit)
        {
            Message?.Invoke(this, UiStrings.S_PixelCanvas_BeginMoveSelection_EE35204CAB);
            return;
        }
        _ctx.BeginSelectionEdit();
        _drag = DragMode.MoveSelection;
    }

    /// <summary>선택이 없을 때 이동 도구: 현재 셀 전체를 민다(순환 옵션).</summary>
    private void BeginMoveLayer()
    {
        if (!_ctx.CanEdit)
        {
            Message?.Invoke(this, UiStrings.S_PixelCanvas_BeginMoveLayer_95920E31EA);
            return;
        }
        _strokeBase = _ctx.BeginCelEdit()!.Clone();
        // 일반 레이어(순환 끔): 캔버스 밖 그림까지 통째로 옮겨 보인다(놓으면 밖으로 나간 픽셀도 남음). 캔버스 밖 그림이 없으면 셀 사본 그대로.
        _moveFull = null;
        if (!_ctx.MoveWrap && _ctx.Project is { } p && p.Layers[_ctx.CurrentLayer].Kind == LayerKind.Normal)
        {
            var full = p.GetFullCel(_ctx.CurrentLayer, _ctx.CurrentFrame);
            _moveFull = ReferenceEquals(full.Image, _ctx.EditImage) ? (_strokeBase, full.Origin) : full;
        }
        _drag = DragMode.MoveLayer;
    }

    /// <summary>←→가 프레임 대신 내용을 옮기는 모드인지: 이동 도구·변형·캔버스 크기·그룹 부위 배치.</summary>
    public bool ArrowsMoveContent => _ctx.IsCanvasResizing || _ctx.IsArrangeParentSelected || _ctx.IsTransforming || _ctx.Tool == ToolKind.Move;

    /// <summary>방향키로 선택 내용(없으면 이동 도구에서 레이어 내용, 그룹 화면이면 부위 위치, 캔버스 크기 모드면 그림 자리)을 옮긴다.</summary>
    public bool Nudge(int dx, int dy)
    {
        if (_ctx.IsCanvasResizing)
        {
            _ctx.MoveCanvasResizeImage(dx, dy);
            return true;
        }
        if (RegionTool && _ctx.SelectedRegion >= 0) return NudgeRegion(dx, dy);
        if (_ctx.IsArrangeParentSelected) return NudgePart(dx, dy);
        if (_ctx.IsTransforming)
        {
            var p = _ctx.TransformParams;
            _ctx.SetTransformParams(p with { CenterX = p.CenterX + dx, CenterY = p.CenterY + dy });
            return true;
        }
        if (!_ctx.HasProject || !_ctx.CanEdit) return false;
        if (_ctx.Selection.HasSelection && (EditorContext.IsSelectionTool(_ctx.Tool) || _ctx.Tool == ToolKind.Move))
        {
            _ctx.BeginSelectionEdit();
            _ctx.Selection.MoveBy(_ctx.EditImage!, dx, dy);
            _ctx.NotifyPixels();
            return true;
        }
        if (_ctx.Tool != ToolKind.Move) return false;
        if (NudgeText(dx, dy)) return true;
        // 일반 레이어(순환 끔): 캔버스 밖 그림까지 바로 옮긴다(실행취소 한 단계).
        if (!_ctx.MoveWrap && _ctx.Project is { } project && project.Layers[_ctx.CurrentLayer].Kind == LayerKind.Normal)
        {
            _ctx.CommitFloating();
            ShowCelShift(_ctx.CommitCelShift(UiStrings.S_PixelCanvas_Nudge_A41E3BE80E, dx, dy, wrap: false));
            return true;
        }
        _ctx.BeginStroke();
        var img = _ctx.EditImage!;
        var copy = img.Clone();
        PixelOps.Shift(copy, img, new Rectangle(0, 0, W, H), dx, dy, _ctx.MoveWrap);
        _ctx.NotifyPixels();
        ShowCelShift(_ctx.CommitCelShift(UiStrings.S_PixelCanvas_Nudge_A41E3BE80E, dx, dy, _ctx.MoveWrap));
        return true;
    }

    /// <summary>이동 도구가 타임라인에서 함께 고른 다른 셀도 옮겼으면 상태 표시줄에 알린다.</summary>
    private void ShowCelShift(int others)
    {
        if (others > 0) Message?.Invoke(this, UiStrings.FormatMove_OtherCels(count: others));
    }

    /// <summary>캔버스(지금 편집 그림) 좌표를 프레임 좌표로: 부위 화면이면 부위의 지금 프레임 위치만큼 더한다.</summary>
    public Point ToFramePoint(Point p)
    {
        var o = ShownOrigin;
        return new Point(p.X + o.X, p.Y + o.Y);
    }

    /// <summary>
    /// 붙여넣을 위치: 선택이 있으면 그 자리, 없으면 <paramref name="copiedAt"/>(복사한 그림이 프레임에서 있던 자리 — 지금 캔버스 좌표로 바꿈,
    /// 캔버스·부위 크기가 달라 밖으로 나가도 그대로), 그것도 없으면 화면에 보이는 영역의 왼쪽 위.
    /// </summary>
    public Point PasteLocation(Point? copiedAt)
    {
        if (!_ctx.HasProject) return Point.Empty;
        if (_ctx.Selection.HasSelection) return _ctx.Selection.Bounds.Location;
        if (copiedAt is { } at)
        {
            var o = ShownOrigin;
            return new Point(at.X - o.X, at.Y - o.Y);
        }
        var src = VisibleSourceRect(0, 0);
        return src.IsEmpty ? Point.Empty : src.Location;
    }

    private void DragPivot(Point screen)
    {
        var f = ScreenToImageF(screen);
        // 반 픽셀 단위로 맞춘다(그림 좌표 — 부위 화면이면 부위 기준이라 캔버스 좌표로 옮겨 대상 공간으로 바꾼다).
        float fx = MathF.Round((float)f.X * 2) / 2, fy = MathF.Round((float)f.Y * 2) / 2;
        var o = ShownOrigin;
        _ctx.PreviewPivot(_ctx.PivotFromCanvasPixel(fx + o.X, fy + o.Y));
    }

    // ───────────── 그룹 화면: 부위 배치 ─────────────

    /// <summary>
    /// 프레임 좌표 <paramref name="px"/> 아래의 맨 위 보이는 부위(현재 그룹). 그 자리에 칠한 픽셀이 있는 부위를 먼저,
    /// 없으면 사각형만 겹치는 부위를 고른다.
    /// </summary>
    private Layer? PartAt(Point px) => PartsAt(px).FirstOrDefault();

    /// <summary>
    /// 프레임 좌표 <paramref name="px"/> 아래의 보이는 부위들(현재 그룹): 그 자리에 칠한 픽셀이 있는 부위를 위에서부터, 그다음 사각형만 겹치는 부위를 위에서부터.
    /// 같은 자리를 다시 눌러 아래 부위로 넘어가는 차례다.
    /// </summary>
    private List<Layer> PartsAt(Point px)
    {
        var painted = new List<Layer>();
        var byRect = new List<Layer>();
        if (_ctx.Project is not { } p || _ctx.CurrentArrangeParent is not { } group) return painted;
        var parts = p.ChildrenOf(group);
        for (int i = parts.Count - 1; i >= 0; i--)
        {
            var part = parts[i];
            int index = p.IndexOf(part);
            var rect = FrameRectOf(part);
            if (!p.IsLayerVisible(index) || !rect.Contains(px)) continue;
            if (p.GetCel(index, _ctx.CurrentFrame) is { } cel && cel.Get(px.X - rect.X, px.Y - rect.Y).A != 0) painted.Add(part);
            else byRect.Add(part);
        }
        painted.AddRange(byRect);
        return painted;
    }

    /// <summary>고른 부위가 아직 이 그룹의 부위이면 그것, 아니면 null.</summary>
    private Layer? SelectedPartIn(SpriteProject p, Layer group)
        => _selectedPart is { } part && ReferenceEquals(part.Parent, group) && p.Layers.Contains(part) ? part : null;

    /// <summary>그룹 화면에서 고른 부위를 푼다(Esc). 풀었으면 true.</summary>
    public bool ClearPartSelection()
    {
        if (_selectedPart is null || !_ctx.IsArrangeParentSelected) return false;
        _selectedPart = null;
        InvalidateVisual();
        return true;
    }

    /// <summary>마우스 아래 부위를 강조한다. 고른 부위가 그 자리에 겹쳐 있으면 그것(누르면 끌거나 아래로 넘어갈 부위)을 보인다. 이동 도구면 그룹 전체가 대상이라 강조하지 않는다.</summary>
    private void UpdateHoverPart(Point px)
    {
        var under = _ctx.Tool == ToolKind.Move ? [] : PartsAt(px);
        var part = _selectedPart is { } s && under.Contains(s) ? s : under.FirstOrDefault();
        if (ReferenceEquals(part, _hoverPart)) return;
        _hoverPart = part;
        InvalidateVisual();
    }

    /// <summary>같은 자리를 끌지 않고 다시 눌렀다 떼면 넘어갈 아래 부위(누를 때 정하고, 끌면 쓰지 않음).</summary>
    private Layer? _cycleTo;
    /// <summary>방금 아래 부위로 넘어가기 전에 골라 있던 부위(바로 이어지는 더블클릭은 이것을 연다).</summary>
    private Layer? _cycledFrom;

    /// <summary>
    /// 그룹 화면 누르기: 더블클릭이면 그 부위 레이어를 고르고, 아니면 부위 끌기를 시작한다. 이미 고른 부위를 다시 누르면 그 부위를 끌고,
    /// 끌지 않고 떼면 그 자리의 아래 부위로 넘어간다(겹친 부위를 차례로 고름 — <see cref="EndArrange"/>).
    /// </summary>
    private void BeginArrange(Point px, int clickCount)
    {
        if (_ctx.Project is not { } p) return;
        var candidates = PartsAt(px);
        if (candidates.Count == 0)
        {
            _cycleTo = _cycledFrom = null;
            if (_selectedPart is not null)
            {
                _selectedPart = null;
                InvalidateVisual();
                Message?.Invoke(this, UiStrings.S_PixelCanvas_BeginArrange_28B8E5E745);
            }
            return;
        }
        var selected = _selectedPart is { } s && candidates.Contains(s) ? s : null;
        var part = clickCount >= 2 && _cycledFrom is { } from && candidates.Contains(from) ? from : selected ?? candidates[0];
        _cycledFrom = null;
        _cycleTo = clickCount < 2 && selected is not null && candidates.Count > 1 ? candidates[(candidates.IndexOf(selected) + 1) % candidates.Count] : null;
        _selectedPart = part;
        InvalidateVisual();
        int index = p.IndexOf(part);
        if (clickCount >= 2)
        {
            _hoverPart = null;
            _ctx.SetCurrentLayer(index);
            Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_BeginArrange_914451A106,part.Name));
            return;
        }
        // 옮길 수 없는 부위(잠김·자동 배치)라도 다시 누른 것이면 떼어서 아래 부위로 넘어갈 수 있게 놓기만 받는다.
        bool fixedPart = p.IsLayerLocked(index) || part.IsAutoLaidOut;
        if (fixedPart && _cycleTo is not null)
        {
            _arrangePart = null;
            _arrangeStart = _arrangeOffset = FrameOffsetOf(part);
            _drag = DragMode.Arrange;
            return;
        }
        if (p.IsLayerLocked(index))
        {
            Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_BeginArrange_9D0F6205A8,part.Name));
            return;
        }
        if (part.IsAutoLaidOut)
        {
            AskManualMove(part);
            return;
        }
        _ctx.CommitFloating();
        _arrangePart = part;
        _arrangeStart = _arrangeOffset = FrameOffsetOf(part);
        _drag = DragMode.Arrange;
        Cursor = SizeAllCursor;
    }

    /// <summary>
    /// 자동 배치 중인 부모의 자식을 끌기 시작함: 한 번만 묻는다. 대화상자가 마우스 놓기를 가져가므로 끌기는 잇지 않고, 확인하면 자동 배치를 끈다(다시 끌면 옮겨짐).
    /// </summary>
    private void AskManualMove(Layer part)
    {
        var group = part.Parent!;
        Dispatcher.UIThread.Post(() =>
        {
            if (!GroupLayoutDialog.ConfirmManualMove(this, part))
            {
                Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_BeginArrange_B1F7BBC533,group.Name));
                return;
            }
            _ctx.SetChildLayout(group, null);
            Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_BeginArrange_32D63E2C46,group.Name));
        });
    }

    /// <summary>그룹 화면에서 이동 도구로 누름: 부위 하나가 아니라 그룹 전체를 자손째 끈다(놓으면 <see cref="EndArrange"/>가 한 단계로 옮김).</summary>
    private void BeginMoveGroup()
    {
        if (_ctx.Project is not { } p || _ctx.CurrentArrangeParent is not { } group) return;
        _cycleTo = _cycledFrom = null;
        if (p.IsLayerLocked(p.IndexOf(group)))
        {
            Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_BeginArrange_9D0F6205A8,group.Name));
            return;
        }
        if (group.IsAutoLaidOut)
        {
            AskManualMove(group);
            return;
        }
        _ctx.CommitFloating();
        _arrangePart = group;
        _arrangeStart = _arrangeOffset = FrameOffsetOf(group);
        _drag = DragMode.Arrange;
        Cursor = SizeAllCursor;
    }

    /// <summary>
    /// 부위 끌기를 마친다: 위치가 바뀌었으면 실행취소 한 단계로 기록한다. 이미 고른 부위를 끌지 않고 다시 눌렀다 뗐으면 그 자리의 아래 부위를 고른다.
    /// </summary>
    private void EndArrange()
    {
        var part = _arrangePart;
        _arrangePart = null;
        var cycleTo = _cycleTo;
        _cycleTo = null;
        if (_ctx.Project is not { } p) return;
        if (_arrangeOffset == _arrangeStart && cycleTo is not null && p.IndexOf(cycleTo) >= 0)
        {
            _cycledFrom = _selectedPart;
            _selectedPart = _hoverPart = cycleTo;
            InvalidateVisual();
            Message?.Invoke(this, UiStrings.FormatPartCycle_Selected(name: cycleTo.Name));
            return;
        }
        if (part is null || _arrangeOffset == _arrangeStart || p.IndexOf(part) < 0) return;
        var offset = _arrangeOffset;
        _ctx.MovePart(part, offset);
        Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_EndArrange_A643730044,part.Name,offset.X,offset.Y));
    }

    /// <summary>그룹 화면 방향키: 고른 부위(이동 도구면 그룹 전체)를 옮긴다.</summary>
    private bool NudgePart(int dx, int dy)
    {
        if (_ctx.Project is not { } p || _ctx.CurrentArrangeParent is not { } group || _drag != DragMode.None) return false;
        if ((_ctx.Tool == ToolKind.Move ? group : SelectedPartIn(p, group)) is not { } part)
        {
            Message?.Invoke(this, UiStrings.S_PixelCanvas_NudgePart_386C0383DB);
            return true;
        }
        int index = p.IndexOf(part);
        if (p.IsLayerLocked(index))
        {
            Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_NudgePart_20E5A45EA7,part.Name));
            return true;
        }
        var at = FrameOffsetOf(part);
        var offset = new Point(at.X + dx, at.Y + dy);
        if (!GroupLayoutDialog.ConfirmManualMove(this, part))
        {
            Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_NudgePart_61255F9462,part.Parent!.Name));
            return true;
        }
        _ctx.MovePart(part, offset);
        Message?.Invoke(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_NudgePart_4EE81EE408,part.Name,offset.X,offset.Y));
        return true;
    }

    // ───────────── 변형 모드(Ctrl+T 지금 셀 · Alt+Shift+C 레이어 전체) ─────────────

    /// <summary>손잡이를 잡는 거리(화면 px, 손잡이 가운데에서 가로·세로).</summary>
    private const double TransformHandleGrab = 6;
    /// <summary>변형한 사각형 바깥 이 거리(화면 px) 안이면 회전.</summary>
    private const double TransformRotateBand = 20;

    /// <summary>손잡이 8개(원본 기준 -1/0/1, 가운데 빼고).</summary>
    private static readonly (int Hx, int Hy)[] TransformHandles =
        [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];

    // 크기 끌기: 누른 자리 → 상자 손잡이 자리(이미지 좌표 차이)
    private (double X, double Y) _tfGrabOffset;
    // 여백 끌기(손잡이 우클릭 끌기): 시작할 때의 상자 원본 사각형과, Ctrl로 꼭짓점을 마음대로 옮길 때 시작 꼭짓점(원본 좌표)
    private Rectangle _tfStartBox;
    private (double X, double Y)[] _tfStartMarginQuad = [];

    /// <summary>원본 기준 손잡이(-1/0/1)의 화면 위치. 여백 꼭짓점을 마음대로 옮겨 두었으면(<see cref="EditorContext.TransformMarginQuad"/>) 그 사각형 위.</summary>
    private Avalonia.Point TransformHandleScreen(TransformBox box, TransformParams p, int hx, int hy)
    {
        var (cx, cy) = box.Center;
        var r = box.Bounds;
        var (sx, sy) = _ctx.TransformMarginQuad is { } quad ? QuadHandle(quad, hx, hy) : (cx + hx * r.Width / 2.0, cy + hy * r.Height / 2.0);
        var (x, y) = box.Map(p, sx, sy);
        return ImageToScreen(x, y);
    }

    /// <summary>변형 상자 테두리의 네 꼭짓점(이미지 좌표): 여백 꼭짓점을 마음대로 옮겨 두었으면 그 사각형, 아니면 상자.</summary>
    private (double X, double Y)[] TransformOutline(TransformBox box, TransformParams p)
        => _ctx.TransformMarginQuad is { } quad ? quad.Select(c => box.Map(p, c.X, c.Y)).ToArray() : box.Corners(p);

    /// <summary>네 꼭짓점(왼쪽 위부터 시계 방향) 사각형의 손잡이(-1/0/1) 자리: 모서리는 그 꼭짓점, 변은 두 꼭짓점의 가운데, (0, 0)은 네 꼭짓점의 가운데.</summary>
    private static (double X, double Y) QuadHandle((double X, double Y)[] q, int hx, int hy)
    {
        double wx0 = (1 - hx) * (1 - hy), wx1 = (1 + hx) * (1 - hy), wx2 = (1 + hx) * (1 + hy), wx3 = (1 - hx) * (1 + hy);
        double sum = wx0 + wx1 + wx2 + wx3;
        return ((q[0].X * wx0 + q[1].X * wx1 + q[2].X * wx2 + q[3].X * wx3) / sum, (q[0].Y * wx0 + q[1].Y * wx1 + q[2].Y * wx2 + q[3].Y * wx3) / sum);
    }

    /// <summary>
    /// 손잡이(-1/0/1)로 잡은 꼭짓점(모서리는 그 하나, 변은 두 끝)을 (<paramref name="dx"/>, <paramref name="dy"/>)만큼 옮긴 새 꼭짓점 목록(왼쪽 위부터 시계 방향).
    /// <paramref name="mirror"/>(Alt)면 맞은편 꼭짓점은 반대로 옮긴다.
    /// </summary>
    private static (double X, double Y)[] MovedCorners((double X, double Y)[] start, int hx, int hy, double dx, double dy, bool mirror)
    {
        var corners = ((double X, double Y)[])start.Clone();
        int[] grabbed = (hx, hy) switch
        {
            (-1, -1) => [0],
            (1, -1) => [1],
            (1, 1) => [2],
            (-1, 1) => [3],
            (0, -1) => [0, 1],
            (1, 0) => [1, 2],
            (0, 1) => [2, 3],
            _ => [3, 0],
        };
        foreach (int i in grabbed)
        {
            corners[i] = (corners[i].X + dx, corners[i].Y + dy);
            if (!mirror) continue;
            int o = (i + 2) % 4;
            corners[o] = (corners[o].X - dx, corners[o].Y - dy);
        }
        return corners;
    }

    /// <summary>꼭짓점들을 감싸는 정수 사각형(1px 이상).</summary>
    private static Rectangle QuadBounds((double X, double Y)[] q)
    {
        int left = (int)Math.Floor(q.Min(c => c.X)), top = (int)Math.Floor(q.Min(c => c.Y));
        int right = (int)Math.Ceiling(q.Max(c => c.X)), bottom = (int)Math.Ceiling(q.Max(c => c.Y));
        return Rectangle.FromLTRB(left, top, Math.Max(right, left + 1), Math.Max(bottom, top + 1));
    }

    /// <summary>사각형의 네 꼭짓점(왼쪽 위부터 시계 방향).</summary>
    private static (double X, double Y)[] RectCorners(Rectangle r) => [(r.Left, r.Top), (r.Right, r.Top), (r.Right, r.Bottom), (r.Left, r.Bottom)];

    /// <summary>
    /// 셀·레이어 변형의 캔버스: 미리보기 합성(대상 레이어는 효과 없이 변형한 모습)을 체커 위에, 캔버스 밖으로 나간 픽셀과 상자 밖으로 잘릴 픽셀은 흐리게,
    /// 그 위에 픽셀 격자·캔버스 테두리·변형 상자.
    /// </summary>
    private void DrawLayerTransform(DrawingContext g, WriteableBitmap preview)
    {
        var o = ShownOrigin;
        var canvas = new Rectangle(-o.X, -o.Y, preview.PixelSize.Width, preview.PixelSize.Height);
        using (ImageUtil.Pixelated(g))
        {
            DrawBitmapAt(g, preview, canvas.X, canvas.Y, canvas.Width, canvas.Height, checker: true);
            if (_outsideView != OutsideImageView.Hidden && _ctx.LayerTransformOutside is { } outside)
            {
                var at = new Rectangle(outside.Rect.X + canvas.X, outside.Rect.Y + canvas.Y, outside.Rect.Width, outside.Rect.Height);
                using (g.PushOpacity(OutsideOpacity))
                    g.DrawImage(outside.Bitmap, new Rect(0, 0, outside.Bitmap.PixelSize.Width, outside.Bitmap.PixelSize.Height), ToRect(ImageToScreen(at)));
            }
        }
        var visible = VisibleSourceRect(canvas.X, canvas.Y, canvas.Width, canvas.Height);
        if (_showPixelGrid && _zoom >= _pixelGridMinZoom && !visible.IsEmpty)
            DrawPixelGrid(g, new Rectangle(visible.X + canvas.X, visible.Y + canvas.Y, visible.Width, visible.Height));
        var c = ImageToScreen(canvas);
        g.DrawRectangle(null, BorderPen, new Rect(c.X - 0.5, c.Y - 0.5, c.Width + 1, c.Height + 1));
        if (!_peekPrevious) DrawTransform(g);
    }

    /// <summary>
    /// 변형 상자: 변형한 사각형(점선 — 지금 셀은 파랑, 레이어 전체는 주황 — 여백 꼭짓점을 마음대로 옮겨 두었으면 그 사각형), 손잡이 8개
    /// (여백을 끄는 동안은 같은 색의 바깥쪽 화살표), 회전 중심 표시.
    /// </summary>
    private void DrawTransform(DrawingContext g)
    {
        if (_ctx.TransformBox is not { } box) return;
        bool layer = _ctx.IsLayerTransform;
        var p = _ctx.TransformParams;
        var corners = TransformOutline(box, p).Select(c => ImageToScreen(c.X, c.Y)).ToArray();
        var geo = new StreamGeometry();
        using (var c = geo.Open())
        {
            c.BeginFigure(corners[0], false);
            for (int i = 1; i < corners.Length; i++) c.LineTo(corners[i]);
            c.EndFigure(true);
        }
        g.DrawGeometry(null, TransformBackPen, geo);
        g.DrawGeometry(null, layer ? TransformLayerPen : TransformCelPen, geo);
        var brush = layer ? TransformLayerBrush : TransformCelBrush;
        bool margin = TransformMarginLook;
        var center = TransformHandleScreen(box, p, 0, 0);
        foreach (var (hx, hy) in TransformHandles)
        {
            var h = TransformHandleScreen(box, p, hx, hy);
            var at = new Avalonia.Point(Math.Round(h.X), Math.Round(h.Y));
            if (margin) g.DrawGeometry(brush, TransformHandlePen, OutwardArrow(at, h.X - center.X, h.Y - center.Y));
            else g.DrawRectangle(brush, TransformHandlePen, new Rect(at.X - 3.5, at.Y - 3.5, 7, 7));
        }
        // 회전 중심: 크기 손잡이(애니메이션 무대와 같은 공용 손잡이 — 가운데 네모가 회전 중심 자리)
        DrawTransformGizmo(g, p);
    }

    /// <summary>화면 위치가 가리키는 변형 동작: 손잡이(크기·자유 변형·여백) → 회전 중심 → 안쪽(옮기기) → 바깥 띠(회전) 순.</summary>
    private (TransformHit Kind, int Hx, int Hy) TransformHitAt(Point screen)
    {
        if (_ctx.TransformBox is not { } box) return (TransformHit.None, 0, 0);
        var p = _ctx.TransformParams;
        double best = double.MaxValue;
        (TransformHit, int, int) hit = (TransformHit.None, 0, 0);
        foreach (var (hx, hy) in TransformHandles)
        {
            var h = TransformHandleScreen(box, p, hx, hy);
            double dx = Math.Abs(screen.X - h.X), dy = Math.Abs(screen.Y - h.Y);
            if (dx > TransformHandleGrab || dy > TransformHandleGrab || dx + dy >= best) continue;
            best = dx + dy;
            hit = (TransformHit.Scale, hx, hy);
        }
        if (hit.Item1 != TransformHit.None) return hit;
        var (px, py) = _ctx.TransformPivot;
        var pv = ImageToScreen(px, py);
        if (Math.Abs(screen.X - pv.X) <= TransformHandleGrab && Math.Abs(screen.Y - pv.Y) <= TransformHandleGrab) return (TransformHit.Pivot, 0, 0);
        var img = ScreenToImageF(screen);
        var (u, v) = box.Unmap(p, img.X, img.Y);
        var r = box.Bounds;
        if (u >= r.Left && u <= r.Right && v >= r.Top && v <= r.Bottom) return (TransformHit.Move, 0, 0);
        var corners = box.Corners(p).Select(c => ImageToScreen(c.X, c.Y)).ToArray();
        double distance = double.MaxValue;
        for (int i = 0; i < 4; i++) distance = Math.Min(distance, SegmentDistance(screen, corners[i], corners[(i + 1) % 4]));
        return distance <= TransformRotateBand ? (TransformHit.Rotate, 0, 0) : (TransformHit.None, 0, 0);
    }

    /// <summary>점에서 선분까지의 거리(화면 px).</summary>
    private static double SegmentDistance(Point p, Avalonia.Point a, Avalonia.Point b)
    {
        double vx = b.X - a.X, vy = b.Y - a.Y, len = vx * vx + vy * vy;
        double k = len <= 0 ? 0 : Math.Clamp(((p.X - a.X) * vx + (p.Y - a.Y) * vy) / len, 0, 1);
        double dx = p.X - (a.X + vx * k), dy = p.Y - (a.Y + vy * k);
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>변형 모드 커서: 손잡이는 화면에서의 방향에 맞는 크기 조절 화살표(Ctrl(⌘)을 누르는 동안은 자유 변형 = 화살표), 안쪽은 옮기기, 바깥 띠는 회전.</summary>
    private Cursor TransformCursor(Point screen)
    {
        if (TransformGizmoCursor(screen) is { } gizmo) return gizmo;
        var (kind, hx, hy) = TransformHitAt(screen);
        switch (kind)
        {
            case TransformHit.Move:
            case TransformHit.Pivot:
                return SizeAllCursor;
            case TransformHit.Rotate:
                return RotateCursor.Value;
            case TransformHit.Scale:
            {
                if (_commandHeld) return ArrowCursor;
                var box = _ctx.TransformBox!.Value;
                var p = _ctx.TransformParams;
                var h = TransformHandleScreen(box, p, hx, hy);
                var c = TransformHandleScreen(box, p, 0, 0);
                double dx = h.X - c.X, dy = h.Y - c.Y;
                if (dx * dx + dy * dy < 1e-6) return SizeAllCursor;
                // 화면 y가 아래: 0° = 오른쪽, 45° = 오른쪽 아래(＼)
                double a = Math.Atan2(dy, dx) * 180 / Math.PI;
                a = ((a % 180) + 180) % 180;
                return a < 22.5 || a >= 157.5 ? SizeWeCursor : a < 67.5 ? SizeNwseCursor : a < 112.5 ? SizeNsCursor : SizeNeswCursor;
            }
            default:
                return ArrowCursor;
        }
    }

    /// <summary>
    /// 변형 모드에서 버튼 누르기: 가리키는 동작의 끌기를 시작했으면 true.
    /// 왼쪽: 손잡이 = 크기(Ctrl(⌘)과 함께 = 자유 변형), 회전 중심, 안쪽 = 옮기기, 바깥 띠 = 회전 중심 기준 회전.
    /// 오른쪽: 손잡이 = 여백, 안쪽(회전 중심 포함) = 그림만 옮기기, 바깥 띠 = 상자 가운데 기준 회전.
    /// </summary>
    private bool BeginTransformDrag(Point screen, int clickCount, MouseButton button)
    {
        var (kind, hx, hy) = TransformHitAt(screen);
        var box = _ctx.TransformBox!.Value;
        _tfStart = _ctx.TransformParams;
        _tfStartImg = ScreenToImageF(screen);
        // 회전 중심의 크기 손잡이(X·Y 막대 끝 네모, 가운데 네모)가 상자 손잡이보다 먼저
        if (button == MouseButton.Left && BeginTransformGizmo(screen, clickCount)) return true;
        if (button == MouseButton.Right)
        {
            switch (kind)
            {
                case TransformHit.Scale:
                    (_tfHx, _tfHy) = (hx, hy);
                    // Ctrl(끄는 도중에 눌러도 됨) = 여백 꼭짓점을 마음대로(옮겨 둔 모양에서 이어서). 아니면 감싸는 사각형에서 시작한다.
                    _tfStartMarginQuad = _ctx.TransformMarginQuad ?? RectCorners(box.Bounds);
                    _tfStartBox = box.Bounds;
                    _drag = DragMode.TransformMargin;
                    InvalidateVisual();
                    return true;
                case TransformHit.Move:
                case TransformHit.Pivot:
                    _tfImageMoved = (0, 0);
                    _drag = DragMode.TransformImageMove;
                    return true;
                case TransformHit.Rotate:
                {
                    // 상자 가운데(네 꼭짓점의 평균 — 찌그러뜨린 상자도 보이는 모양의 가운데)를 기준으로 돈다. 회전 중심은 그림을 따라 돈다.
                    var corners = box.Corners(_tfStart);
                    double cx = 0, cy = 0;
                    foreach (var (x, y) in corners) { cx += x; cy += y; }
                    BeginTransformRotate((cx / corners.Length, cy / corners.Length));
                    return true;
                }
                default:
                    return false;
            }
        }
        if (button != MouseButton.Left) return false;
        switch (kind)
        {
            case TransformHit.Scale:
            {
                (_tfHx, _tfHy) = (hx, hy);
                // 크기·자유 변형은 사각형 상자의 손잡이로 계산한다: 누른 자리(여백 꼭짓점을 마음대로 옮겨 두었으면 그 사각형 위)와 상자 손잡이의 차이를 끄는 동안 더한다.
                var (bx, by) = box.Center;
                var (rx, ry) = box.Map(_tfStart, bx + hx * box.Bounds.Width / 2.0, by + hy * box.Bounds.Height / 2.0);
                _tfGrabOffset = (rx - _tfStartImg.X, ry - _tfStartImg.Y);
                // Ctrl(끄는 도중에 눌러도 됨) = 자유 변형
                _tfStartCorners = box.Corners(_tfStart);
                _drag = DragMode.TransformScale;
                return true;
            }
            case TransformHit.Pivot:
                if (clickCount >= 2)
                {
                    _ctx.ResetTransformPivot();
                    Message?.Invoke(this, UiStrings.S_PixelCanvas_BeginTransformDrag_CDA1CFC252);
                    return false;
                }
                _drag = DragMode.TransformPivot;
                return true;
            case TransformHit.Move:
                _drag = DragMode.TransformMove;
                return true;
            case TransformHit.Rotate:
                BeginTransformRotate(_ctx.TransformPivot);
                return true;
            default:
                return false;
        }
    }

    /// <summary>점 <paramref name="center"/>(이미지 좌표)를 기준으로 도는 회전 끌기를 시작한다.</summary>
    private void BeginTransformRotate((double X, double Y) center)
    {
        _tfRotateCenter = center;
        _tfStartAngle = Math.Atan2(_tfStartImg.Y - center.Y, _tfStartImg.X - center.X);
        _drag = DragMode.TransformRotate;
    }

    /// <summary>변형 모드 우클릭 메뉴: 회전 중심 기준 180°·90° 회전, 상자 뒤집기. 고르면 캔버스로 포커스를 돌린다(Enter = 적용).</summary>
    private void ShowTransformMenu()
    {
        if (!_ctx.IsTransforming) return;
        MenuItem Item(string text, Action action)
        {
            var item = new MenuItem { Header = text };
            item.Click += (_, _) =>
            {
                action();
                Focus();
            };
            return item;
        }
        PopupMenus.Show(this, [
            Item(UiStrings.Transform_Rotate180, () => _ctx.RotateTransformBy(180)),
            Item(UiStrings.Transform_RotateClockwise, () => _ctx.RotateTransformBy(90)),
            Item(UiStrings.Transform_RotateCounterclockwise, () => _ctx.RotateTransformBy(-90)),
            new Separator(),
            Item(UiStrings.Transform_FlipHorizontal, () => _ctx.FlipTransform(true)),
            Item(UiStrings.Transform_FlipVertical, () => _ctx.FlipTransform(false)),
        ]);
    }

    /// <summary>변형 끌기 중 마우스 이동.</summary>
    private void DragTransform(Point screen)
    {
        if (_ctx.TransformBox is not { } box) return;
        var m = ScreenToImageF(screen);
        bool shift = (_mods & KeyModifiers.Shift) != 0;
        bool alt = (_mods & KeyModifiers.Alt) != 0;
        switch (_drag)
        {
            case DragMode.TransformMove:
            {
                // 정수 픽셀 단위로 옮긴다(무손실).
                double dx = Math.Round(m.X - _tfStartImg.X), dy = Math.Round(m.Y - _tfStartImg.Y);
                _ctx.SetTransformParams(_tfStart with { CenterX = _tfStart.CenterX + dx, CenterY = _tfStart.CenterY + dy });
                break;
            }
            case DragMode.TransformRotate:
            {
                var (px, py) = _tfRotateCenter;
                double delta = (Math.Atan2(m.Y - py, m.X - px) - _tfStartAngle) * 180 / Math.PI;
                double angle = _tfStart.Angle + delta;
                if (shift) angle = Math.Round(angle / 15) * 15;
                _ctx.SetTransformParams(EditorContext.RotatedAbout(_tfStart, angle, px, py));
                break;
            }
            case DragMode.TransformPivot:
                // 반 픽셀 단위로 맞춘다(피벗 도구와 같음).
                _ctx.SetTransformPivot(Math.Round(m.X * 2) / 2, Math.Round(m.Y * 2) / 2);
                break;
            case DragMode.TransformScale:
                if (Ui.HasCommand(_mods)) DragTransformDistort(box, m, alt);
                else DragTransformScale(box, m, shift, alt);
                break;
            case DragMode.TransformMargin:
                if (Ui.HasCommand(_mods)) DragTransformMarginFree(m, alt);
                else DragTransformMargin(m, shift, alt);
                break;
            case DragMode.TransformImageMove:
            {
                // 정수 픽셀 단위로, 지난번까지 옮긴 양과의 차이만큼.
                double dx = Math.Round(m.X - _tfStartImg.X), dy = Math.Round(m.Y - _tfStartImg.Y);
                _ctx.MoveTransformImage(dx - _tfImageMoved.X, dy - _tfImageMoved.Y);
                _tfImageMoved = (dx, dy);
                break;
            }
        }
    }

    /// <summary>
    /// 손잡이로 크기 바꾸기: 반대쪽 변(Alt면 가운데)을 제자리에 두고 잡은 변을 마우스로. 모서리는 가로·세로 둘 다, 변은 한 축만.
    /// Shift = 시작 때의 가로세로 비율 유지. 반대쪽을 넘어가면 뒤집힌다. 크기는 정수 픽셀로 맞춘다.
    /// </summary>
    private void DragTransformScale(TransformBox box, Avalonia.Point m, bool shift, bool alt)
    {
        if (alt) _altUsed = true;   // Alt를 떼도 메뉴가 열리지 않게
        var p0 = _tfStart;
        var src = box.Bounds;
        double hw = src.Width / 2.0, hh = src.Height / 2.0;
        var (cx, cy) = box.Center;
        int ax = alt ? 0 : -_tfHx, ay = alt ? 0 : -_tfHy;
        var anchor = box.Map(p0, cx + ax * hw, cy + ay * hh);
        var (sin, cos) = p0.SinCos();
        double vx = m.X + _tfGrabOffset.X - anchor.X, vy = m.Y + _tfGrabOffset.Y - anchor.Y;
        double lx = vx * cos + vy * sin, ly = -vx * sin + vy * cos;
        double sx = p0.ScaleX, sy = p0.ScaleY;
        if (_tfHx != 0) sx = lx / ((_tfHx - ax) * hw);
        if (_tfHy != 0) sy = ly / ((_tfHy - ay) * hh);
        if (shift)
        {
            double kx = sx / p0.ScaleX, ky = sy / p0.ScaleY;
            if (_tfHx != 0 && _tfHy != 0)
            {
                double k = Math.Abs(kx) >= Math.Abs(ky) ? kx : ky;
                (sx, sy) = (p0.ScaleX * k, p0.ScaleY * k);
            }
            else if (_tfHx != 0) sy = p0.ScaleY * Math.Abs(kx);
            else sx = p0.ScaleX * Math.Abs(ky);
        }
        static double Snap(double s, int size)
        {
            double px = Math.Max(1, Math.Round(Math.Abs(s) * size));
            return (s < 0 ? -px : px) / size;
        }
        var next = p0 with { ScaleX = Snap(sx, src.Width), ScaleY = Snap(sy, src.Height) };
        var moved = box.Map(next, cx + ax * hw, cy + ay * hh);
        _ctx.SetTransformParams(next with { CenterX = next.CenterX + anchor.X - moved.X, CenterY = next.CenterY + anchor.Y - moved.Y });
    }

    /// <summary>
    /// Ctrl(⌘)+손잡이 = 자유 변형: 모서리는 그 꼭짓점만, 변은 그 변의 두 꼭짓점을 함께 마우스가 움직인 만큼(1px 단위) 옮긴다. Alt = 맞은편 꼭짓점(변)은 반대로.
    /// 꼬이거나 오목한 사각형이 되는 자리는 받지 않는다(바로 앞 모양 그대로).
    /// </summary>
    private void DragTransformDistort(TransformBox box, Avalonia.Point m, bool alt)
    {
        if (alt) _altUsed = true;
        double dx = Math.Round(m.X - _tfStartImg.X), dy = Math.Round(m.Y - _tfStartImg.Y);
        var corners = MovedCorners(_tfStartCorners, _tfHx, _tfHy, dx, dy, alt);
        if (box.WithCorners(_tfStart, corners) is { } next) _ctx.SetTransformParams(next);
    }

    /// <summary>
    /// Ctrl(⌘)+손잡이 우클릭 끌기 = 여백 꼭짓점을 마음대로: 모서리는 그 꼭짓점만, 변은 두 끝을 원본 픽셀 단위로 옮기고(Alt = 맞은편은 반대로) 그 모양을 상자 테두리로 보인다.
    /// 상자는 그 모양을 감싸는 사각형이고 원본은 그 모양 밖이 잘린다(적용해도 그대로). Ctrl 없이 여백을 끌면 사각형 여백으로 돌아간다.
    /// </summary>
    private void DragTransformMarginFree(Avalonia.Point m, bool alt)
    {
        if (alt) _altUsed = true;
        // 여백을 바꿔도 원본 좌표는 그대로라, 시작 때의 상자·값으로 되돌린 좌표의 차이가 곧 원본에서 옮긴 양이다.
        var start = new TransformBox(_tfStartBox);
        var (u0, v0) = start.Unmap(_tfStart, _tfStartImg.X, _tfStartImg.Y);
        var (u, v) = start.Unmap(_tfStart, m.X, m.Y);
        if (!double.IsFinite(u0 + v0 + u + v)) return;
        var quad = MovedCorners(_tfStartMarginQuad, _tfHx, _tfHy, Math.Round(u - u0), Math.Round(v - v0), alt);
        _ctx.SetTransformBox(QuadBounds(quad), quad);
    }

    /// <summary>
    /// 손잡이 우클릭 끌기 = 여백: 그림은 그대로 두고 상자 원본 사각형의 잡은 가장자리만 마우스가 가리키는 원본 픽셀 경계로 옮긴다(넓히면 빈 자리 — 선택 영역이면
    /// 가장자리 픽셀을 복사해 늘림, 좁히면 잘림). Alt = 맞은편도 같은 만큼(가운데 기준), Shift = 시작 때 상자 비율 유지(변 손잡이면 다른 쪽은 가운데 기준으로 함께). 크기는 1px 이상.
    /// </summary>
    private void DragTransformMargin(Avalonia.Point m, bool shift, bool alt)
    {
        if (alt) _altUsed = true;
        var start = _tfStartBox;
        // 여백을 바꿔도 원본 좌표는 그대로라, 시작 때의 상자로 되돌린 좌표가 곧 원본 픽셀 경계다.
        var (u, v) = new TransformBox(start).Unmap(_tfStart, m.X, m.Y);
        if (!double.IsFinite(u) || !double.IsFinite(v)) return;
        int gx = _tfHx == 0 ? 0 : _tfHx * ((int)Math.Round(u) - (_tfHx < 0 ? start.Left : start.Right));
        int gy = _tfHy == 0 ? 0 : _tfHy * ((int)Math.Round(v) - (_tfHy < 0 ? start.Top : start.Bottom));
        int k = alt ? 2 : 1;
        // 변 손잡이 + Shift: 잡지 않은 축도 같은 비율로, 가운데 기준(양쪽 절반씩)으로 늘린다(전체 늘린 양).
        int sideX = 0, sideY = 0;
        if (shift && _tfHx != 0 && _tfHy != 0)
        {
            double kx = (start.Width + gx * k) / (double)start.Width, ky = (start.Height + gy * k) / (double)start.Height;
            double s = Math.Abs(kx - 1) >= Math.Abs(ky - 1) ? kx : ky;
            gx = ((int)Math.Round(start.Width * s) - start.Width) / k;
            gy = ((int)Math.Round(start.Height * s) - start.Height) / k;
        }
        else if (shift && _tfHx != 0)
            sideY = Math.Max((int)Math.Round(start.Height * Math.Max(start.Width + gx * k, 1) / (double)start.Width), 1) - start.Height;
        else if (shift && _tfHy != 0)
            sideX = Math.Max((int)Math.Round(start.Width * Math.Max(start.Height + gy * k, 1) / (double)start.Height), 1) - start.Width;
        gx = Math.Max(gx, (1 - start.Width) / k);
        gy = Math.Max(gy, (1 - start.Height) / k);
        int left = start.Left, top = start.Top, right = start.Right, bottom = start.Bottom;
        if (_tfHx < 0 || alt && _tfHx != 0) left -= gx;
        if (_tfHx > 0 || alt && _tfHx != 0) right += gx;
        if (_tfHy < 0 || alt && _tfHy != 0) top -= gy;
        if (_tfHy > 0 || alt && _tfHy != 0) bottom += gy;
        left -= sideX / 2;
        right += sideX - sideX / 2;
        top -= sideY / 2;
        bottom += sideY - sideY / 2;
        _ctx.SetTransformBox(Rectangle.FromLTRB(left, top, Math.Max(right, left + 1), Math.Max(bottom, top + 1)));
    }

    // ───────────── 캔버스 크기 모드(Ctrl+Alt+C) ─────────────

    /// <summary>새 캔버스·그림 사각형(보이는 좌표 — 부위 화면이면 부위 위치만큼 옮긴 프레임 좌표).</summary>
    private (Rectangle Canvas, Rectangle Image) CanvasResizeViewRects()
    {
        // 부위 크기 모드는 이미 부위 좌표(보이는 좌표와 같음)
        var o = _ctx.CanvasResizeIsPart ? Point.Empty : ShownOrigin;
        var canvas = _ctx.CanvasResizeCanvas;
        canvas.Offset(-o.X, -o.Y);
        var image = _ctx.CanvasResizeImage;
        image.Offset(canvas.X, canvas.Y);
        return (canvas, image);
    }

    /// <summary>손잡이(-1/0/1)의 화면 위치: 캔버스 테두리 꼭짓점을 마음대로 옮겨 두었으면(<see cref="EditorContext.CanvasResizeQuad"/>) 그 사각형 위, 아니면 <paramref name="rect"/>(보이는 좌표) 위.</summary>
    private Avalonia.Point CanvasResizeHandleScreen(Rectangle rect, int hx, int hy)
    {
        if (CanvasResizeViewQuad() is not { } quad) return ImageToScreen(rect.X + (hx + 1) * rect.Width / 2.0, rect.Y + (hy + 1) * rect.Height / 2.0);
        var (x, y) = QuadHandle(quad, hx, hy);
        return ImageToScreen(x, y);
    }

    /// <summary>마음대로 옮긴 캔버스 테두리 꼭짓점(보이는 좌표 — 부위 화면이면 부위 위치만큼 옮김). 없으면 null.</summary>
    private (double X, double Y)[]? CanvasResizeViewQuad()
    {
        if (_ctx.CanvasResizeQuad is not { } quad) return null;
        var o = ShownOrigin;
        return quad.Select(c => (c.X - o.X, c.Y - o.Y)).ToArray();
    }

    /// <summary>
    /// 캔버스 크기 모드: 적용하면 될 그림 전체(새 캔버스 밖으로 나가는 부분과 캔버스 밖 그림 포함)는 선택한 보기 상태로,
    /// 새 캔버스 안은 체커 위에 적용될 모습 그대로. 그림 자리(흰 점선), 캔버스 테두리(하늘색 점선 — 꼭짓점을 마음대로 옮겨 두었으면 그 사각형)·손잡이 8개,
    /// 위에 크기 글. 손잡이를 우클릭으로 끄는 동안(여백)은 테두리·크기 글이 노랗고 손잡이가 바깥쪽 화살표(<see cref="CanvasResizeMarginLook"/>).
    /// </summary>
    private void DrawCanvasResize(DrawingContext g)
    {
        var (canvas, image) = CanvasResizeViewRects();
        var imageScreen = ImageToScreen(image);
        using (ImageUtil.Pixelated(g))
        {
            // 새 캔버스 밖만 선택한 불투명도로 표시(안은 미리보기가 덮음).
            if (_outsideView != OutsideImageView.Hidden && _ctx.CanvasResizeOutside is { } outside)
            {
                var at = new Rectangle(outside.Rect.X + canvas.X, outside.Rect.Y + canvas.Y, outside.Rect.Width, outside.Rect.Height);
                using (g.PushOpacity(OutsideOpacity))
                    g.DrawImage(outside.Bitmap, new Rect(0, 0, outside.Bitmap.PixelSize.Width, outside.Bitmap.PixelSize.Height), ToRect(ImageToScreen(at)));
            }
            // 부위 크기: 프레임의 다른 레이어를 부위 아래·위로(부위 화면과 같게)
            var resizedPart = _ctx.CanvasResizeIsPart ? _ctx.CurrentPart : null;
            if (resizedPart is not null)
            {
                DrawPartContext(g, resizedPart, _ctx.CurrentFrame, above: false);
                if (_focusLayer) DrawPartContext(g, resizedPart, _ctx.CurrentFrame, above: true);
            }
            DrawBitmapAt(g, _ctx.CanvasResizeBitmap, canvas.X, canvas.Y, canvas.Width, canvas.Height, checker: true);
            if (resizedPart is not null && !_focusLayer) DrawPartContext(g, resizedPart, _ctx.CurrentFrame, above: true);
        }
        var visible = VisibleSourceRect(canvas.X, canvas.Y, canvas.Width, canvas.Height);
        if (_showPixelGrid && _zoom >= _pixelGridMinZoom && !visible.IsEmpty)
            DrawPixelGrid(g, new Rectangle(visible.X + canvas.X, visible.Y + canvas.Y, visible.Width, visible.Height));
        // 타일맵에서 시작한 크기 조절은 칸 격자를 임시로 표시한다(평소 칸 격자 보기 설정은 바꾸지 않음).
        if (_ctx.CanvasResizeTileGrid is { } tileGrid)
            DrawTileCells(g, tileGrid.Data, tileGrid.Tileset);
        if (_ctx.CanvasResizeWarp is { } warp)
        {
            // 원근 변형 중: 그림 자리는 변형한 사각형(새 캔버스 좌표 → 보이는 좌표)
            var outline = new StreamGeometry();
            using (var oc = outline.Open())
            {
                oc.BeginFigure(ImageToScreen(canvas.X + warp[0].X, canvas.Y + warp[0].Y), false);
                for (int i = 1; i < 4; i++) oc.LineTo(ImageToScreen(canvas.X + warp[i].X, canvas.Y + warp[i].Y));
                oc.EndFigure(true);
            }
            g.DrawGeometry(null, FrameBoundsPen, outline);
        }
        else g.DrawRectangle(null, FrameBoundsPen, new Rect(imageScreen.X + 0.5, imageScreen.Y + 0.5, Math.Max(0, imageScreen.Width - 1), Math.Max(0, imageScreen.Height - 1)));
        // 9-slice로 늘이면 늘어나지 않는 테두리 자리(그림 가장자리에서 같은 픽셀 수)를 초록 점선으로(원근 변형은 9-slice를 쓰지 않음).
        if (_ctx.CanvasResizeWarp is null && _ctx.CanvasResizeUsesSlice && _ctx.CanvasResizeBorder is { IsNone: false } b)
        {
            if (b.Left > 0) DrawSliceGuide(g, image.X + b.Left, image.Y, image.X + b.Left, image.Bottom);
            if (b.Right > 0) DrawSliceGuide(g, image.Right - b.Right, image.Y, image.Right - b.Right, image.Bottom);
            if (b.Top > 0) DrawSliceGuide(g, image.X, image.Y + b.Top, image.Right, image.Y + b.Top);
            if (b.Bottom > 0) DrawSliceGuide(g, image.X, image.Bottom - b.Bottom, image.Right, image.Bottom - b.Bottom);
        }
        var c = ImageToScreen(canvas);
        bool marginLook = CanvasResizeMarginLook;
        var borderPen = marginLook ? CanvasResizeMarginPen : CanvasResizePen;
        if (CanvasResizeViewQuad() is { } quad)
        {
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(ImageToScreen(quad[0].X, quad[0].Y), false);
                for (int i = 1; i < 4; i++) ctx.LineTo(ImageToScreen(quad[i].X, quad[i].Y));
                ctx.EndFigure(true);
            }
            g.DrawGeometry(null, TransformBackPen, geo);
            g.DrawGeometry(null, borderPen, geo);
        }
        else
        {
            var border = new Rect(c.X - 0.5, c.Y - 0.5, c.Width + 1, c.Height + 1);
            g.DrawRectangle(null, TransformBackPen, border);
            g.DrawRectangle(null, borderPen, border);
        }
        foreach (var (hx, hy) in TransformHandles)
        {
            var h = CanvasResizeHandleScreen(canvas, hx, hy);
            var at = new Avalonia.Point(Math.Round(h.X), Math.Round(h.Y));
            if (marginLook) g.DrawGeometry(CanvasResizeMarginBrush, CanvasResizeArrowPen, OutwardArrow(at, hx, hy));
            else g.DrawRectangle(CanvasResizeHandleBrush, CanvasResizeHandlePen, new Rect(at.X - 4, at.Y - 4, 8, 8));
        }
        // 적용하면 피벗이 놓일 자리(그림을 따라감 — 새 캔버스 좌표라 캔버스 자리만큼 옮김)
        if (_ctx.CanvasResizePivot is { } pivot) DrawPivotMark(g, ImageToScreen(canvas.X + pivot.X, canvas.Y + pivot.Y), PivotPen);
        var label = CanvasResizeLabel(canvas.Size, image.Size, _ctx.CanvasResizeSource);
        var size = AppTheme.MeasureText(label, AppTheme.SmallFontSize);
        double ly = c.Y - size.Height - 10 >= 0 ? c.Y - size.Height - 10 : c.Bottom + 8;
        g.FillRectangle(LabelBrush, new Rect(c.X, ly, size.Width + 6, size.Height + 2));
        AppTheme.DrawText(g, label, new Avalonia.Point(c.X + 3, ly + 1), marginLook ? CanvasResizeMarginBrush : Brushes.White, AppTheme.SmallFontSize);
    }

    /// <summary>
    /// 손잡이 자리(<paramref name="at"/>)에서 (<paramref name="dx"/>, <paramref name="dy"/>) 방향(중심 바깥쪽)을 가리키는 화살표 — 손잡이 방향 -1/0/1이면 모서리는 대각선,
    /// 가장자리 가운데는 그 가장자리에 수직. 변형 상자는 화면에서 돌아간 방향을 그대로 준다.
    /// </summary>
    private static StreamGeometry OutwardArrow(Avalonia.Point at, double dx, double dy)
    {
        double len = Math.Sqrt(dx * dx + dy * dy);
        double ux = len > 1e-6 ? dx / len : 1, uy = len > 1e-6 ? dy / len : 0; // 화살표 방향
        Avalonia.Point P(double along, double across) => new(at.X + ux * along - uy * across, at.Y + uy * along + ux * across);
        var geo = new StreamGeometry();
        using (var c = geo.Open())
        {
            // 꼬리 -4 ~ 머리 밑동 2.5(굵기 4), 머리 끝 9.5(밑동 너비 11) — 네모 손잡이(8px)보다 조금 크게, 손잡이 자리에서 바깥으로 뻗는다.
            c.BeginFigure(P(-4, -2), true);
            c.LineTo(P(2.5, -2));
            c.LineTo(P(2.5, -5.5));
            c.LineTo(P(9.5, 0));
            c.LineTo(P(2.5, 5.5));
            c.LineTo(P(2.5, 2));
            c.LineTo(P(-4, 2));
            c.EndFigure(true);
        }
        return geo;
    }

    /// <summary>
    /// 캔버스 크기·레이어 크기·변형 모드에서만 캔버스 왼쪽 아래에 보이는 손잡이 안내 두 줄: 왼쪽 끌기 = 그림까지 늘리기, 우클릭 끌기 = 크기만(끄는 동안의 여백 표시와 같은 노랑).
    /// 손잡이를 끄는 동안은 지금 하는 쪽만 진하다. 타일맵 크기는 어느 단추로 끌어도 캔버스만 바뀌므로 보이지 않는다.
    /// </summary>
    private void DrawHandleHint(DrawingContext g)
    {
        if (_ctx.IsCanvasResizing && _ctx.CanvasResizeTileGrid is not null) return;
        bool margin = CanvasResizeMarginLook || TransformMarginLook;
        bool scale = !margin && _drag is DragMode.CanvasResizeEdge or DragMode.TransformScale;
        DrawHintLine(g, UiStrings.HandleHint_Right, CanvasResizeMarginBrush, row: 0, dim: scale);
        DrawHintLine(g, UiStrings.HandleHint_Left, AppTheme.TextBrush, row: 1, dim: margin);
    }

    /// <summary>캔버스 왼쪽 아래 안내 한 줄(<paramref name="row"/> 0 = 맨 아래).</summary>
    private void DrawHintLine(DrawingContext g, string text, IBrush brush, int row, bool dim = false)
    {
        const double pad = 6, line = 20;
        double top = Bounds.Height - 8 - line - row * (line + 3);
        var size = AppTheme.MeasureText(text, AppTheme.SmallFontSize);
        using var _ = g.PushOpacity(dim ? 0.4 : 1);
        g.FillRectangle(TileHudBrush, new Rect(8, top, size.Width + pad * 2, line), 3);
        AppTheme.DrawText(g, text, new Avalonia.Point(8 + pad, top + (line - size.Height) / 2), brush, AppTheme.SmallFontSize);
    }

    /// <summary>선택했을 때 안내할 변형(Ctrl+T)·레이어 전체 변형(Alt+Shift+C)의 지금 단축키 표기(빈 글이면 그 줄은 보이지 않음).</summary>
    public (string Cel, string Layer) TransformKeys { get; set; } = ("", "");

    /// <summary>선택 도구·이동 도구로 픽셀을 골라 둔 상태인지(선택을 끌어 만드는 중·고칠 수 없는 레이어는 뺌).</summary>
    private bool ShowsSelectionHint
        => !_peekPrevious && _ctx.Selection.HasSelection && _ctx.CanEdit && !_ctx.IsTilemapSelected && !_ctx.IsModelSelected && !_ctx.IsArrangeParentSelected
            && (EditorContext.IsSelectionTool(_ctx.Tool) || _ctx.Tool == ToolKind.Move) && _drag is not (DragMode.Marquee or DragMode.Lasso);

    /// <summary>선택한 부분의 크기·회전을 바꾸는 단축키 안내(캔버스 왼쪽 아래, 손잡이 안내와 같은 자리).</summary>
    private void DrawSelectionHint(DrawingContext g)
    {
        int row = 0;
        if (TransformKeys.Layer.Length > 0) DrawHintLine(g, UiStrings.FormatSelectionHint_Layer(key: TransformKeys.Layer), AppTheme.TextBrush, row++);
        if (TransformKeys.Cel.Length > 0) DrawHintLine(g, UiStrings.FormatSelectionHint_Cel(key: TransformKeys.Cel), AppTheme.TextBrush, row);
    }

    /// <summary>캔버스 크기 모드의 9-slice 선 하나(이미지 좌표 픽셀 경계).</summary>
    private void DrawSliceGuide(DrawingContext g, int x0, int y0, int x1, int y1)
    {
        var a = ImageToScreen(x0, y0);
        var b = ImageToScreen(x1, y1);
        g.DrawLine(SliceBorderPen, new Avalonia.Point(Math.Round(a.X) + 0.5, Math.Round(a.Y) + 0.5), new Avalonia.Point(Math.Round(b.X) + 0.5, Math.Round(b.Y) + 0.5));
    }

    /// <summary>크기 글: <c>24×24 · 그림 32×32 (133%)</c>(가로·세로 배율이 다르면 <c>(133%×50%)</c>, 그림 크기가 그대로면 캔버스 크기만).</summary>
    private static string CanvasResizeLabel(Size canvas, Size image, Size source)
    {
        var text = $"{canvas.Width}×{canvas.Height}";
        if (image == source) return text;
        double sx = Math.Round(image.Width * 100.0 / source.Width, 1), sy = Math.Round(image.Height * 100.0 / source.Height, 1);
        var percent = sx == sy ? $"{sx:0.#}%" : $"{sx:0.#}%×{sy:0.#}%";
        return string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelCanvas_CanvasResizeLabel_0D4B41243A,text,image.Width,image.Height,percent);
    }

    /// <summary>
    /// 화면 위치가 가리키는 캔버스 크기 동작: 손잡이(가장 가까운 것, 가장자리) → 그림 안쪽(옮기기) 순. 없으면 <see cref="DragMode.None"/>.
    /// </summary>
    private (DragMode Mode, int Hx, int Hy) CanvasResizeHitAt(Point screen)
    {
        var (canvas, image) = CanvasResizeViewRects();
        double best = double.MaxValue;
        (DragMode, int, int) hit = (DragMode.None, 0, 0);
        foreach (var (hx, hy) in TransformHandles)
        {
            var h = CanvasResizeHandleScreen(canvas, hx, hy);
            double dx = Math.Abs(screen.X - h.X), dy = Math.Abs(screen.Y - h.Y);
            if (dx > TransformHandleGrab || dy > TransformHandleGrab || dx + dy >= best) continue;
            best = dx + dy;
            hit = (DragMode.CanvasResizeEdge, hx, hy);
        }
        if (hit.Item1 != DragMode.None) return hit;
        return ImageToScreen(image).Contains(screen) ? (DragMode.CanvasResizeMove, 0, 0) : hit;
    }

    /// <summary>캔버스 크기 모드 커서: 손잡이는 그 방향의 크기 조절 화살표(Ctrl(⌘)을 누르는 동안은 꼭짓점을 마음대로 = 화살표), 그림 안쪽은 옮기기.</summary>
    private Cursor CanvasResizeCursor(Point screen)
    {
        var (mode, hx, hy) = CanvasResizeHitAt(screen);
        return mode switch
        {
            DragMode.CanvasResizeMove => SizeAllCursor,
            DragMode.CanvasResizeEdge when _commandHeld => ArrowCursor,
            DragMode.CanvasResizeEdge => hy == 0 ? SizeWeCursor : hx == 0 ? SizeNsCursor : hx == hy ? SizeNwseCursor : SizeNeswCursor,
            _ => ArrowCursor,
        };
    }

    /// <summary>
    /// 캔버스 크기 모드에서 버튼 누르기: 손잡이(왼쪽 = 늘리기, 오른쪽 = 여백)나 그림 안쪽(왼쪽만 — 옮기기)이면 끌기를 시작하고 true.
    /// Ctrl(⌘)과 함께 손잡이를 누르면 테두리 꼭짓점을 마음대로(이어서 끌면 그 모양에서 계속), 아니면 마음대로 옮긴 꼭짓점은 감싸는 사각형으로 돌린다.
    /// </summary>
    private bool BeginCanvasResizeDrag(Point screen, MouseButton button)
    {
        var (mode, hx, hy) = CanvasResizeHitAt(screen);
        if (mode == DragMode.None || (mode == DragMode.CanvasResizeMove && button != MouseButton.Left)) return false;
        (_crHx, _crHy) = (hx, hy);
        _crMargin = button == MouseButton.Right;
        if (mode == DragMode.CanvasResizeEdge)
        {
            // Ctrl(끄는 도중에 눌러도 됨)로 꼭짓점을 마음대로 옮길 때의 시작: 같은 종류(늘리기 = 원근 변형 / 여백)의 모양이면 그 모양에서, 아니면 감싸는 사각형에서.
            var quad = _ctx.CanvasResizeQuad;
            bool warping = _ctx.CanvasResizeWarp is not null;
            var rect = RectCorners(_ctx.CanvasResizeCanvas);
            _crStartMarginQuad = quad is not null && !warping ? quad : rect;
            _crStartWarpQuad = quad is not null && warping ? quad : rect;
            _crWarpBase = _ctx.CanvasResizeWarpBase ?? (_ctx.CanvasResizeCanvas, _ctx.CanvasResizeImage, System.Drawing.Point.Empty);
        }
        _crStartImg = ScreenToImageF(screen);
        _crImageMoved = default;
        _crStartCanvas = _ctx.CanvasResizeCanvas;
        _crStartImage = _ctx.CanvasResizeImage;
        _drag = mode;
        if (_crMargin) InvalidateVisual();
        return true;
    }

    /// <summary>
    /// 캔버스 크기 끌기(늘 끌기 시작 때의 상태에서 다시 셈 — 도중에 Ctrl·Alt·Shift를 바꿔도 처음부터 누른 것처럼): 그림 안쪽이면 그림을 옮긴다.
    /// 손잡이를 왼쪽으로 끌면 그림 크기도 바꾸고, 오른쪽(우클릭)으로 끌면 캔버스 가장자리만 옮긴다.
    /// 타일맵에서 시작했으면 왼쪽 끌기도 캔버스 가장자리만 옮겨 타일·다른 레이어 그림은 늘이지 않고, 보통 끌기는 타일 격자에 맞춘다.
    /// Alt = 가운데 기준, Shift = 시작 때 비율 유지(두 모드는 픽셀 단위), Ctrl(⌘) = <see cref="DragCanvasResizeFree"/>. 크기는 1px 이상.
    /// 9-slice로 늘리기가 켜져 있어도 조작은 같고(<see cref="EditorContext.CanvasResizeUsesSlice"/>는 그림을 늘이는 방법만 바꿈), 그때 그림은 테두리 두 쪽 + 1px보다 작아지지 않는다.
    /// </summary>
    private void DragCanvasResize(Point screen)
    {
        var m = ScreenToImageF(screen);
        int dx = (int)Math.Round(m.X - _crStartImg.X), dy = (int)Math.Round(m.Y - _crStartImg.Y);
        Rectangle c = _crStartCanvas, i = _crStartImage;
        if (_drag == DragMode.CanvasResizeMove)
        {
            _ctx.MoveCanvasResizeImage(dx - _crImageMoved.X, dy - _crImageMoved.Y);
            _crImageMoved = new System.Drawing.Point(dx, dy);
            return;
        }
        bool alt = (_mods & KeyModifiers.Alt) != 0, shift = (_mods & KeyModifiers.Shift) != 0;
        if (alt) _altUsed = true;   // Alt를 떼도 메뉴가 열리지 않게
        bool scale = !_crMargin && _ctx.CanvasResizeTileGrid is null;
        if (Ui.HasCommand(_mods))
        {
            DragCanvasResizeFree(dx, dy, alt, scale);
            return;
        }
        var min = scale ? _ctx.CanvasResizeMinImage : new System.Drawing.Size(1, 1);
        bool fromCenter = _ctx.CanvasResizeFromCenter || alt;
        int multiplier = fromCenter ? 2 : 1;
        int gx = _crHx * dx * multiplier, gy = _crHy * dy * multiplier; // 중심 기준이면 맞은편도 같은 만큼 움직임
        var basis = scale ? i : c;
        // 변 손잡이 + Shift: 잡지 않은 축도 같은 비율로 늘이고 그 축은 가운데 기준
        bool sideShift = shift && (_crHx == 0) != (_crHy == 0);
        if (shift && _crHx != 0 && _crHy != 0)
        {
            double kx = (basis.Width + gx) / (double)basis.Width, ky = (basis.Height + gy) / (double)basis.Height;
            double k = Math.Abs(kx - 1) >= Math.Abs(ky - 1) ? kx : ky;
            gx = (int)Math.Round(basis.Width * k) - basis.Width;
            gy = (int)Math.Round(basis.Height * k) - basis.Height;
        }
        else if (sideShift && _crHx != 0)
            gy = (int)Math.Round(basis.Height * Math.Max(basis.Width + gx, 1) / (double)basis.Width) - basis.Height;
        else if (sideShift)
            gx = (int)Math.Round(basis.Width * Math.Max(basis.Height + gy, 1) / (double)basis.Height) - basis.Width;
        // 캔버스는 1px ~ 최대 크기, 함께 늘이는 그림은 가장 작은 크기 ~ 최대 크기
        gx = Math.Clamp(gx, scale ? Math.Max(1 - c.Width, min.Width - i.Width) : 1 - c.Width, PixelImage.MaxSize - (scale ? Math.Max(c.Width, i.Width) : c.Width));
        gy = Math.Clamp(gy, scale ? Math.Max(1 - c.Height, min.Height - i.Height) : 1 - c.Height, PixelImage.MaxSize - (scale ? Math.Max(c.Height, i.Height) : c.Height));
        // 중심 기준을 켜 두었으면 그때의 중심, 아니면 끌기 시작 때의 중심(픽셀 두 배 좌표)
        var center = _ctx.CanvasResizeFromCenter ? _ctx.CanvasResizeCenter2 : new System.Drawing.Point(c.X * 2 + c.Width, c.Y * 2 + c.Height);
        var (cx, cw, ix, iw) = ResizeAxis(_crHx, gx, (fromCenter && _crHx != 0) || (sideShift && _crHx == 0), center.X, c.X, c.Width, i.X, i.Width, scale);
        var (cy, ch, iy, ih) = ResizeAxis(_crHy, gy, (fromCenter && _crHy != 0) || (sideShift && _crHy == 0), center.Y, c.Y, c.Height, i.Y, i.Height, scale);
        if (!fromCenter && !shift && _ctx.CanvasResizeTileGrid is { } grid)
        {
            // 움직인 가장자리만 칸 경계에 맞춘다. 원래 크기가 칸 배수가 아니어도 반대쪽 가장자리와 그림 자리는 그대로 둔다.
            int left = _crHx < 0 ? SnapTileEdge(cx, c.Left, grid.Data.Origin.X, grid.Tileset.CellWidth) : cx;
            int right = _crHx > 0 ? SnapTileEdge(cx + cw, c.Right, grid.Data.Origin.X, grid.Tileset.CellWidth) : cx + cw;
            int top = _crHy < 0 ? SnapTileEdge(cy, c.Top, grid.Data.Origin.Y, grid.Tileset.CellHeight) : cy;
            int bottom = _crHy > 0 ? SnapTileEdge(cy + ch, c.Bottom, grid.Data.Origin.Y, grid.Tileset.CellHeight) : cy + ch;
            if (right > left && right - left <= PixelImage.MaxSize) { ix += cx - left; cx = left; cw = right - left; }
            if (bottom > top && bottom - top <= PixelImage.MaxSize) { iy += cy - top; cy = top; ch = bottom - top; }
        }
        _ctx.SetCanvasResize(new Rectangle(cx, cy, cw, ch), new Rectangle(ix, iy, iw, ih));
    }

    /// <summary>움직인 가장자리를 원점 기준 격자에 맞춘다. 초기 가장자리가 칸 중간이면 끈 방향의 첫 경계부터 쓴다.</summary>
    internal static int SnapTileEdge(int target, int start, int origin, int cell)
    {
        long lower = origin + (long)Math.Floor(((long)target - origin) / (double)cell) * cell;
        long upper = lower + cell;
        long snapped = target - lower <= upper - target ? lower : upper;
        if (target > start && snapped < start) snapped = upper;
        if (target < start && snapped > start) snapped = lower;
        return (int)Math.Clamp(snapped, int.MinValue, int.MaxValue);
    }

    /// <summary>
    /// 한 축을 <paramref name="grow"/>만큼 늘인다: <paramref name="centered"/>면 가운데(<paramref name="center2"/>, 픽셀 두 배 좌표) 기준으로 양쪽을 함께,
    /// 아니면 잡은 쪽(<see cref="GrowAxis"/>)만. 그림 자리는 새 캔버스 기준.
    /// </summary>
    private static (int Pos, int Size, int ImagePos, int ImageSize) ResizeAxis(int hand, int grow, bool centered, int center2, int pos, int size, int imagePos, int imageSize, bool scale)
    {
        if (!centered) return GrowAxis(hand, grow, pos, size, imagePos, imageSize, scale);
        int next = (center2 - size - grow) / 2;
        return (next, size + grow, imagePos + pos - next - (scale ? grow / 2 : 0), scale ? imageSize + grow : imageSize);
    }

    /// <summary>
    /// Ctrl(⌘)+손잡이 끌기 = 캔버스 테두리 꼭짓점을 마음대로: 모서리는 그 꼭짓점만, 변은 두 끝을 1px 단위로 옮기고(Alt = 맞은편은 반대로) 그 모양을 테두리로 보인다.
    /// 새 캔버스는 그 모양을 감싸는 사각형이다. 늘리기(<paramref name="scale"/>)면 그림을 그 모양대로 원근 변형하고(남는 자리는 여백, 꼬이거나 오목해지는 자리는 받지 않음),
    /// 여백이면 그림은 제자리다. Ctrl 없이 손잡이를 끌면 감싸는 사각형에서 다시 시작한다.
    /// </summary>
    private void DragCanvasResizeFree(int dx, int dy, bool alt, bool scale)
    {
        if (scale)
        {
            var (canvas, image, shift) = _crWarpBase;
            _ctx.SetCanvasResizeWarp(MovedCorners(_crStartWarpQuad, _crHx, _crHy, dx, dy, alt), canvas, image, shift);
            return;
        }
        var quad = MovedCorners(_crStartMarginQuad, _crHx, _crHy, dx, dy, alt);
        var r = QuadBounds(quad);
        Rectangle c = _crStartCanvas, i = _crStartImage;
        // 그림 자리는 새 캔버스 기준: 그림이 프레임에서 제자리다.
        _ctx.SetCanvasResize(r, new Rectangle(i.X + c.Left - r.Left, i.Y + c.Top - r.Top, i.Width, i.Height), quad);
    }

    /// <summary>
    /// 한 축: 잡은 쪽(-1 = 왼쪽·위, 1 = 오른쪽·아래, 0 = 그대로)으로 캔버스를 <paramref name="grow"/>만큼 늘인다. 그림 자리는 새 캔버스 기준.
    /// 왼쪽(위)을 끌면 캔버스 원점이 움직이므로, 제자리인 그림은 그만큼 자리가 바뀌고 함께 늘이는 그림(<paramref name="scale"/>)은 여백이 그대로다.
    /// </summary>
    private static (int Pos, int Size, int ImagePos, int ImageSize) GrowAxis(int hand, int grow, int pos, int size, int imagePos, int imageSize, bool scale)
    {
        if (hand == 0) return (pos, size, imagePos, imageSize);
        return (hand < 0 ? pos - grow : pos, size + grow, hand < 0 && !scale ? imagePos + grow : imagePos, scale ? imageSize + grow : imageSize);
    }

    // ───────────── 커서 ─────────────

    private void UpdateCursor() => UpdateCursor(ScreenToPixel(_mouseScreen));

    private void UpdateCursor(Point px)
    {
        if (!_ctx.HasProject) { Cursor = ArrowCursor; return; }
        if (KeyState.IsDown(Key.Space)) { Cursor = HandCursor; return; }
        if (_ctx.IsCanvasResizing) { Cursor = CanvasResizeCursor(_mouseScreen); return; }
        if (_ctx.IsTransforming) { Cursor = TransformCursor(_mouseScreen); return; }
        if (DragTakenOver) { Cursor = _cellDragged is not null ? SizeAllCursor : CrossCursor; return; }
        if (_ctx.IsModelSelected)
        {
            Cursor = SizeAllCursor;
            return;
        }
        if (_ctx.IsTilemapSelected)
        {
            // 타일 스포이드(도구, 또는 Alt를 누르고 있는 동안)
            Cursor = _ctx.TileTool == TileTool.Picker || _drag == DragMode.None && (KeyState.IsDown(Key.LeftAlt) || KeyState.IsDown(Key.RightAlt)) ? PickerCursor.Value : CrossCursor;
            return;
        }
        if (RegionTool)
        {
            Cursor = RegionCursor();
            return;
        }
        if (_ctx.Tool == ToolKind.Slice && SliceHitAt(_mouseScreen) is { } hit)
        {
            Cursor = hit.Edge is SliceEdge.Left or SliceEdge.Right ? SizeWeCursor : SizeNsCursor;
            return;
        }
        if (_ctx.IsArrangeParentSelected)
        {
            Cursor = _ctx.Tool == ToolKind.Move || PartAt(px) is not null ? SizeAllCursor : ArrowCursor;
            return;
        }
        if (_ctx.Tool == ToolKind.Slice)
        {
            Cursor = ArrowCursor;
            return;
        }
        if (_ctx.Tool == ToolKind.CurvePen && CurvePenHitAt(_mouseScreen) is not null)
        {
            Cursor = SizeAllCursor;
            return;
        }
        if (_ctx.Tool == ToolKind.Picker
            || EditorContext.IsPaintTool(_ctx.Tool) && (KeyState.IsDown(Key.LeftAlt) || KeyState.IsDown(Key.RightAlt))
               && (new Rectangle(0, 0, _ctx.CanvasWidth, _ctx.CanvasHeight).Contains(px) || OutsideColorAt(px) is not null))
        {
            Cursor = PickerCursor.Value;
            return;
        }
        if (TextToolCursor(_mouseScreen) is { } textCursor)
        {
            Cursor = textCursor;
            return;
        }
        Cursor = _ctx.Tool switch
        {
            ToolKind.Move => SizeAllCursor,
            ToolKind.Text => IbeamCursor,
            ToolKind.Select or ToolKind.EllipseSelect or ToolKind.Lasso when CombineOf(_mods) == SelectionCombine.Replace && _ctx.Selection.IsInside(px) => SizeAllCursor,
            ToolKind.Select or ToolKind.EllipseSelect or ToolKind.Lasso or ToolKind.MagicWand => SelectCursor(CombineOf(_mods)),
            ToolKind.Pivot => HandCursor,
            _ => CrossCursor,
        };
    }
}
