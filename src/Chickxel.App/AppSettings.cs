using System.Text.Json;
using System.Text.Json.Serialization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>창 배치·최근 목록·보기 옵션 등 사용자 설정(<c>&lt;설정 폴더&gt;/Chickxel/settings.json</c>, <see cref="Platform.AppDataDirectory"/>).</summary>
public sealed class AppSettings
{
    public const int MaxRecent = 10;

    public List<string> RecentFolders { get; set; } = new();
    public List<string> RecentFiles { get; set; } = new();
    /// <summary>시작 화면에서 별을 눌러 즐겨찾기한 폴더·파일(누른 차례 — 시작 화면 맨 위 '즐겨찾기' 목록, 폴더 먼저).</summary>
    public List<string> FavoriteFolders { get; set; } = new();
    public List<string> FavoriteFiles { get; set; } = new();
    /// <summary>AI 그림 픽셀로 정리를 적용한 횟수와 앱을 켜 둔 시간(초, 끌 때 더함) — GitHub 별 부탁 창(<see cref="StarPromptShown"/>)을 띄울지 정할 때 씀.</summary>
    public int PixelateApplyCount { get; set; }
    public long UsageSeconds { get; set; }
    /// <summary>GitHub 별 부탁 창을 이미 띄웠음(한 번만 뜸).</summary>
    public bool StarPromptShown { get; set; }
    /// <summary>Chickxel 정보 창에 마지막으로 받은 후원자 목록과 받은 때(30분이 지나야 정보 창을 열 때 다시 받음, 서버에 닿지 못하면 이 목록).</summary>
    public List<Chickxel.Core.Community.CommunitySupporter> Supporters { get; set; } = [];
    public DateTime SupportersFetchedUtc { get; set; }
    public string? LastFolder { get; set; }
    /// <summary>끌 때 열려 있던 문서 탭(좌우 묶음·순서·고른 탭·포커스) — 켤 때 다시 연다(없어진 파일은 건너뜀). null = 없음.</summary>
    public TabSession? OpenTabs { get; set; }
    public bool IncludeSubfolders { get; set; } = true;
    /// <summary>화면 언어 코드(예: "ko", "en", CSV로 더한 "ja"). 처음 켤 때 컴퓨터 언어로 정함(맞는 언어가 없으면 영어) — <see cref="Localization.UiLanguage"/>.</summary>
    public string? Language { get; set; }

    // 창 배치
    public int WindowX { get; set; } = -1;
    public int WindowY { get; set; } = -1;
    public int WindowWidth { get; set; } = 1440;
    public int WindowHeight { get; set; } = 900;
    public bool Maximized { get; set; }
    public bool FilesVisible { get; set; } = true;
    /// <summary>왼쪽 칸의 효과 목록(도구 막대 효과 단추)을 보이는지 — 파일 브라우저와 함께 켜면 위아래로 나눔.</summary>
    public bool EffectListVisible { get; set; }
    /// <summary>본 창의 작업 화면 탭 대신 따로 뜨는 창으로 쓰는 도구(<c>MainForm.Workspace</c> 이름 — 창으로 떼기·본 창에 넣기로 바꿈, 없으면 모두 탭).</summary>
    public List<string>? WorkspacesInWindow { get; set; }
    /// <summary>타임라인 스킨 칩 메뉴에서 스킨 목록을 이름 대신 그림 카드로 보이는지("미리보기로 보기").</summary>
    public bool SkinMenuPreview { get; set; }
    /// <summary>VFX 작업 화면에서 마지막으로 연 VFX 에셋 ID(다음에 탭을 열면 그것).</summary>
    public string? VfxLastAsset { get; set; }
    /// <summary>VFX 미리보기 배율(1~12)·바탕(0 = 어두움, 1 = 밝음, 2 = 체커)·격자.</summary>
    public int VfxPreviewZoom { get; set; } = 3;
    public int VfxPreviewBackground { get; set; } = 2;
    public bool VfxPreviewGrid { get; set; } = true;
    /// <summary>VFX를 어느 모습으로 미리 보는지(VFX 탭·애니메이션 탭이 함께 씀 — 내보내기·시트 굽기와는 상관없음).</summary>
    public VfxLook VfxLook { get; set; }
    /// <summary>VFX 미리보기에 그리기 문서의 지금 프레임을 참고 그림으로 둘지와 효과 자리에서 옮긴 거리(px, y 위 +).</summary>
    public bool VfxReference { get; set; }
    public int VfxReferenceX { get; set; }
    public int VfxReferenceY { get; set; }
    /// <summary>VFX 내보내기 설정(VFX 에셋 ID마다 — 저장 전 새 VFX는 빈 ID).</summary>
    public Dictionary<string, VfxExportSetting> VfxExports { get; set; } = new();
    /// <summary>애니메이션 작업 화면에서 재생할 때 프레임 사이도 이어 그리는지(끄면 초당 프레임대로 한 칸씩 — 그림으로 만든 결과와 같음).</summary>
    public bool AnimSmoothPlayback { get; set; } = true;
    /// <summary>애니메이션 작업 화면에서 재생할 때 소리 마커의 소리를 들려주는지(재생 줄의 스피커 단추).</summary>
    public bool AnimEventSounds { get; set; } = true;
    /// <summary>애니메이션 작업 화면의 재생 줄·타임라인을 창 폭 전체로 넓혀 양옆 칸 아래까지 펼쳤는지.</summary>
    public bool AnimWideTimeline { get; set; }
    /// <summary>애니메이션 작업 화면 왼쪽 가져오기 칸(파일·열린 문서)을 펴 두었는지(도구 막대 맨 위 폴더 단추로 접고 폄 — 그리기 화면의 파일 칸처럼).</summary>
    public bool AnimFilesVisible { get; set; } = true;
    /// <summary>애니메이션 작업 화면 왼쪽 끝 칸의 효과 목록을 펴 두었는지(도구 막대 효과 단추 — 가져오기 칸과 함께면 그 아래).</summary>
    public bool AnimEffectsVisible { get; set; }
    /// <summary>애니메이션 미리보기(늘 재생)를 무대 오른쪽 반쪽에 두었는지(끄면 인스펙터 위 칸).</summary>
    public bool AnimPreviewInStage { get; set; }
    /// <summary>인스펙터 위 애니메이션 미리보기를 접었는지.</summary>
    public bool AnimPreviewFolded { get; set; }
    /// <summary>인스펙터 위 애니메이션 미리보기 칸 높이.</summary>
    public int AnimPreviewHeight { get; set; } = 240;
    /// <summary>애니메이션 무대 손잡이를 고른 오브젝트의 로컬 축으로 그리고 쓰는지(끄면 글로벌 — 장면 가로·세로).</summary>
    public bool AnimLocalSpace { get; set; }
    /// <summary>애니메이션 작업 화면에서 고른 탭의 애니메이션 파일(다음에 켜면 그 탭을 고름 — 새 장면이면 null).</summary>
    public string? AnimLastFile { get; set; }
    /// <summary>애니메이션 작업 화면 탭에 열려 있던 애니메이션 파일들(탭 차례 — 다음에 켜면 다시 엶).</summary>
    public List<string>? AnimOpenFiles { get; set; }
    /// <summary>
    /// 애니메이션 작업 화면에서 최근에 쓴 파일(오브젝트로 넣은 그림·문서, 열거나 저장한 애니메이션 파일 — 최근 것부터 <see cref="MaxRecent"/>개).
    /// 가져오기 칸의 '최근 사용' 탭이 이 목록 다음에 <see cref="RecentFiles"/>를 이어 보인다.
    /// </summary>
    public List<string> AnimRecentFiles { get; set; } = new();
    /// <summary>애니메이션 인스펙터의 위치·회전·크기 값을 글로벌(장면 기준 — 부모 변형을 더함)로 보이고 고치는지(끄면 로컬 — 부모 기준 값).</summary>
    public bool AnimGlobalPosition { get; set; }
    public bool AnimGlobalRotation { get; set; }
    public bool AnimGlobalScale { get; set; }
    /// <summary>애니메이션 무대 옮기기 스냅(위치를 <see cref="AnimSnapMoveStep"/> 그림 픽셀 단위로 맞춤 — Ctrl(⌘)을 누르는 동안 반대로).</summary>
    public bool AnimSnapMove { get; set; }
    public float AnimSnapMoveStep { get; set; } = 1;
    /// <summary>애니메이션 무대 돌리기 스냅(회전을 <see cref="AnimSnapRotateStep"/>도 단위로).</summary>
    public bool AnimSnapRotate { get; set; }
    public float AnimSnapRotateStep { get; set; } = 15;
    /// <summary>애니메이션 무대 크기 스냅(배율을 <see cref="AnimSnapScaleStep"/> 단위로).</summary>
    public bool AnimSnapScale { get; set; }
    public float AnimSnapScaleStep { get; set; } = 0.25f;
    /// <summary>애니메이션 장면 뒤에 깔아 보는 참고 그림(경로·보이기·불투명도 %·배율·가운데 자리 — 장면 그림 픽셀). 그림으로 만들기·엔진 내보내기에는 들어가지 않는다.</summary>
    public string? AnimBackdropPath { get; set; }
    public bool AnimBackdropShown { get; set; }
    public int AnimBackdropOpacity { get; set; } = 60;
    public float AnimBackdropScale { get; set; } = 1;
    public float AnimBackdropX { get; set; }
    public float AnimBackdropY { get; set; }
    /// <summary>효과 목록 패널에서 즐겨찾기한 효과·프리셋(상자 열쇠 <see cref="EffectTile.Key"/> — 에셋 ID, 앱에 든 효과는 <c>effect:</c> + 종류 ID). 목록 맨 위에 보인다.</summary>
    public List<string> EffectFavorites { get; set; } = new();
    public int LeftWidth { get; set; } = 230;
    public int PaletteWidth { get; set; } = 214;
    /// <summary>그리기 화면 팔레트 칸을 접었는지(도구 막대 팔레트 단추).</summary>
    public bool PaletteHidden { get; set; }
    public int RightWidth { get; set; } = 300;
    public int BottomHeight { get; set; } = 280;
    public int BrowserTreeHeight { get; set; } = 180;
    public int PreviewHeight { get; set; } = 230;
    /// <summary>픽셀로 3D 만들기의 칸 크기(공용 편집 화면 배치 — 왼쪽·팔레트·오른쪽 폭, 아래 칸·3D 미리보기 높이). 없으면 기본 크기.</summary>
    public int[]? PixelModelLayout { get; set; }
    /// <summary>픽셀로 3D 만들기에서 왼쪽 칸(캔버스·크기·다듬기·외곽선)을 접었는지(도구 막대 맨 위 단추). 팔레트 칸은 창을 열 때마다 펼쳐진다.</summary>
    public bool PixelModelLeftHidden { get; set; }
    /// <summary>픽셀로 3D 만들기 '색만 칠하기'에서 같이 칠할 면(<see cref="Chickxel.Core.Scene3D.PixelModelPaintLink"/> — 0 = 보이는 면만).</summary>
    public int PixelModelPaintLink { get; set; }
    /// <summary>타임라인 프레임 미리보기(셀 썸네일). 끄면 프레임 칸이 좁아지고 그림이 있는 칸에 점만 보인다.</summary>
    public bool TimelineThumbnails { get; set; } = true;
    /// <summary>타임라인 레이어 이름 칸 폭(px). 이름 칸과 프레임 칸 사이 경계선을 끌어 바꾼다.</summary>
    public int TimelineNameWidth { get; set; } = 270;

    // 보기
    public int Zoom { get; set; } = 8;
    public bool ShowPixelGrid { get; set; } = true;
    public bool ShowPivot { get; set; } = true;
    /// <summary>캔버스에 영역(히트박스·액션 포인트) 보이기.</summary>
    public bool ShowRegions { get; set; } = true;
    public bool ShowTileGrid { get; set; }
    public OutsideImageView OutsideView { get; set; } = OutsideImageView.Translucent;
    public bool TiledMode { get; set; }
    public int TileWidth { get; set; } = 16;
    public int TileHeight { get; set; } = 16;
    public string PixelGridColor { get; set; } = "#FFFFFF40";
    public string TileGridColor { get; set; } = "#5AC8FF96";
    public bool OnionSkin { get; set; }
    // 타일셋 패널 보기: 층별로 나누기, 자동 타일에 쓴 타일 감추기, 자동 타일 구성 보기, 칸 크기(0 = 자동)
    public bool TileListByFloor { get; set; } = true;
    public bool TileListHideAutoTiles { get; set; } = true;
    public bool TileShowAutoParts { get; set; } = true;
    public int TileSlotSize { get; set; }
    /// <summary>타일 지우기를 고른 타일의 층이 아니라 보이는 모든 층에서(기본 꺼짐).</summary>
    public bool TileEraseAllFloors { get; set; }
    /// <summary>픽셀 격자를 보이기 시작하는 배율.</summary>
    public int PixelGridMinZoom { get; set; } = 6;
    /// <summary>타일 모드 반복 겹 수(0 = 자동).</summary>
    public int TileRepeat { get; set; }
    public bool TileDim { get; set; } = true;
    public int OnionBefore { get; set; } = 1;
    public int OnionAfter { get; set; } = 1;
    /// <summary>양파 껍질 불투명도(%).</summary>
    public int OnionOpacity { get; set; } = 30;
    public bool OnionTint { get; set; } = true;
    /// <summary>다른 레이어 흐리게(지금 레이어만 또렷이 — 화면에만).</summary>
    public bool FocusLayer { get; set; }
    /// <summary>다른 레이어 흐리게의 다른 레이어 불투명도(%).</summary>
    public int FocusLayerOpacity { get; set; } = 30;

    // 도구
    /// <summary>연필 쪽 브러시(지우개가 아닌 브러시 도구가 같이 씀).</summary>
    public int BrushSize { get; set; } = 1;
    public BrushShape BrushShape { get; set; } = BrushShape.Square;
    /// <summary>지우개 브러시(연필 쪽과 따로 기억).</summary>
    public int EraserBrushSize { get; set; } = 1;
    public BrushShape EraserBrushShape { get; set; } = BrushShape.Square;
    /// <summary>연필 쪽 브러시의 커스텀 모양(base64 PNG, null = 사각·원·마름모).</summary>
    public string? PencilTip { get; set; }
    /// <summary>연필 쪽 커스텀 모양의 투명도 쓰기.</summary>
    public bool PencilTipAlpha { get; set; } = true;
    /// <summary>채우기 허용 오차(0~100%).</summary>
    public int FillTolerance { get; set; }
    /// <summary>채우기·스마트 선택 색 비교 방식(없던 설정은 기본 = 채널 차이 최댓값).</summary>
    public FillColorMode FillColorMode { get; set; }
    public bool FillDiagonal { get; set; }
    /// <summary>스마트 선택이 고르는 범위(없던 설정은 기본 = 허용 오차 안의 칸만).</summary>
    public WandMode WandMode { get; set; }
    /// <summary>스마트 선택: 마우스를 올린 곳의 고를 칸 미리보기와 그 계산 한도(칸 수).</summary>
    public bool WandPreview { get; set; } = true;
    public int WandPreviewLimit { get; set; } = EditorContext.DefaultWandPreviewLimit;
    /// <summary>채우기 기준: 보이는 레이어 전체(false = 현재 레이어).</summary>
    public bool FillSampleVisible { get; set; }
    /// <summary>스포이드 기준: 보이는 레이어 전체(false = 현재 레이어).</summary>
    public bool PickerSampleVisible { get; set; } = true;
    /// <summary>밝게/어둡게 세기(%)와 색을 바꾸는 방식.</summary>
    public int DodgeStrength { get; set; } = EditorContext.DefaultDodgeStrength;
    public DodgeMode DodgeMode { get; set; } = DodgeBurn.DefaultMode;
    public DitherPattern DitherPattern { get; set; } = DitherPattern.Checker;
    /// <summary>그리기 도구를 함께 적용할 앞·뒤 프레임 수(범위 자체는 저장하지 않음 — <see cref="EditorContext.StrokeFrames"/>).</summary>
    public int StrokeFramesBefore { get; set; } = 1;
    public int StrokeFramesAfter { get; set; } = 1;
    /// <summary>글씨 도구 설정(글꼴 이름·크기·굵게·기울임·간격·배율·줄 맞춤, 마지막으로 쓴 것). null = 기본.</summary>
    public Chickxel.Core.Text.TextStyle? TextStyle { get; set; }
    /// <summary>
    /// 예전 버전의 글씨 도구 글꼴(TextFont 열거형 번호 또는 이름 — 읽기만). <see cref="Load"/>가 <see cref="TextStyle"/>의 글꼴 이름으로 옮기고 다시 쓰지 않는다.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? TextFont { get; set; }
    /// <summary>지우개 강도(1~100%)와 채널(R·G·B 모두 = 투명하게, 일부 = 그 색만 빼기).</summary>
    public int EraserStrength { get; set; } = 100;
    public bool EraserRed { get; set; } = true;
    public bool EraserGreen { get; set; } = true;
    public bool EraserBlue { get; set; } = true;
    public bool PixelPerfect { get; set; }
    public bool FillContiguous { get; set; } = true;
    public bool ShapeFilled { get; set; }
    /// <summary>도형 도구 모양·정다각형 꼭짓점 수·별 뿔 수·나선 감은 수·선/곡선 ㄱ자(4방향) 잇기.</summary>
    public ShapeKind ShapeKind { get; set; } = ShapeKind.Rectangle;
    public int ShapeSides { get; set; } = 5;
    public int StarPoints { get; set; } = 5;
    public int SpiralTurns { get; set; } = 3;
    public bool ShapeOrthogonal { get; set; }
    /// <summary>연필·지우개 획의 픽셀 잇기 ㄱ자(4방향, 기본 켬). 끄면 대각선으로도 잇는다.</summary>
    public bool PencilOrthogonal { get; set; } = true;
    public bool RightButtonErases { get; set; }
    /// <summary>이동 도구 순환(밖으로 나간 픽셀을 반대편으로). 끄면(기본) 일반 레이어는 캔버스 밖으로 나간 픽셀을 남긴다.</summary>
    public bool MoveWrap { get; set; }
    /// <summary>예전 기본 "순환 켬"을 새 기본 "끔"(캔버스 밖 그림 남기기)으로 한 번 옮겼는지(이후 사용자가 다시 켜도 보존).</summary>
    public bool MoveKeepOutsideApplied { get; set; } = true;
    /// <summary>변형 모드(Ctrl+T) 리샘플링(기본 RotSprite).</summary>
    public ResampleMode TransformResample { get; set; } = ResampleMode.RotSprite;
    /// <summary>그라데이션 정지점("위치(0~1):#RRGGBBAA", 2개 이상). null = 기본(검정 → 흰색).</summary>
    public List<string>? GradientStops { get; set; }
    /// <summary>그라데이션 불투명도 정지점("위치(0~1):불투명도(0~255)", 2개 이상). null = 기본(100% → 100%).</summary>
    public List<string>? GradientAlphaStops { get; set; }
    public GradientInterpolation GradientInterpolation { get; set; } = GradientInterpolation.Smooth;
    public GradientDither GradientDither { get; set; } = GradientDither.None;
    public GradientColorSpace? GradientColorSpace { get; set; } = Chickxel.Core.Edit.GradientColorSpace.OkLch;
    /// <summary>그라데이션 연필 정지점(형식은 <see cref="GradientStops"/>와 같음). null = 기본(검정 → 흰색).</summary>
    public List<string>? PencilGradientStops { get; set; }
    /// <summary>그라데이션 연필 불투명도 정지점(형식은 <see cref="GradientAlphaStops"/>와 같음). null = 기본(100% → 100%).</summary>
    public List<string>? PencilGradientAlphaStops { get; set; }
    public GradientInterpolation PencilGradientInterpolation { get; set; } = GradientInterpolation.Smooth;
    public GradientDither PencilGradientDither { get; set; } = GradientDither.None;
    public GradientColorSpace PencilGradientColorSpace { get; set; } = Chickxel.Core.Edit.GradientColorSpace.OkLch;
    /// <summary>그라데이션 연필 방식(획 전체·반복)과 반복 간격(px).</summary>
    public GradientStrokeMode PencilGradientMode { get; set; } = GradientStrokeMode.WholeStroke;
    public int PencilGradientInterval { get; set; } = GradientStroke.DefaultInterval;
    /// <summary>모양 펜: 고른 세트 id(null = 첫 세트), 지금 색으로 물들이기, 끌기 간격(px, 1 이상), 최적화 간격. 세트 모음 자체는 ShapePen/shape-sets.json.</summary>
    public string? ShapePenSet { get; set; }
    public bool ShapePenTint { get; set; }
    public int ShapePenSpacing { get; set; } = 1;
    public bool ShapePenOptimizedSpacing { get; set; } = true;
    /// <summary>모양 펜: 고른 모양 가운데 다음 고르기(무작위·차례로 — 모양 펜 하나의 설정).</summary>
    public Chickxel.Core.Edit.StampOrder ShapePenOrder { get; set; } = Chickxel.Core.Edit.StampOrder.Random;
    /// <summary>곡선 펜: 그리기 방식, 맞춤 허용치(px)와 모서리 각도(도 — 손으로 그리기).</summary>
    public CurvePenMode CurvePenMode { get; set; }
    public double CurvePenTolerance { get; set; } = EditorContext.DefaultCurvePenTolerance;
    public double CurvePenCornerAngle { get; set; } = EditorContext.DefaultCurvePenCornerAngle;
    /// <summary>곡선 펜 픽셀 퍼펙트(L자 겹 칸 빼기, 기본 켬).</summary>
    public bool CurvePenPixelPerfect { get; set; } = true;
    /// <summary>브러시 도구: 고른 브러시 id(null = 첫 브러시). 내 브러시 모음 자체는 Brushes/brushes.json.</summary>
    public string? BrushPreset { get; set; }
    /// <summary>손떨림 보정 세기(0 = 끔, 끌어 그리는 도구 공통).</summary>
    public int Stabilizer { get; set; }
    /// <summary>문지르기 방식과 섞어 문지르기 세기(%).</summary>
    public SmudgeMode SmudgeMode { get; set; } = SmudgeMode.Blend;
    /// <summary>그라데이션 도구의 칠하기 효과(모양·반복·띠·칸·더티·칠할 곳). null = 기본.</summary>
    public Chickxel.Core.Edit.GradientFillOptions? GradientFill { get; set; }
    public int SmudgeStrength { get; set; } = Smudge.DefaultStrength;
    /// <summary>문지르기 붓 크기(px).</summary>
    public int SmudgeSize { get; set; } = Smudge.DefaultSize;
    /// <summary>대칭 그리기 축을 피벗에 둔다(좌우·상하 대칭 켜기 자체는 저장하지 않음).</summary>
    public bool MirrorAtPivot { get; set; }
    public string PrimaryColor { get; set; } = "#000000";
    /// <summary>이미지를 열 때마다 캔버스를 화면에 맞춘다(위 막대 "맞추기" 토글).</summary>
    public bool AutoFit { get; set; } = true;
    public string SecondaryColor { get; set; } = "#00000000";
    public List<string> RecentColors { get; set; } = new();
    /// <summary>색 고르기 방식(사각형·벌집·색상환·슬라이더).</summary>
    public ColorPickerMode ColorPickerMode { get; set; } = ColorPickerMode.Square;
    /// <summary>색 패널 맨 아래 "레이어 색"을 접어 두었는지.</summary>
    public bool LayerColorsCollapsed { get; set; }
    /// <summary>색 패널의 색 편집기("색": 고르기 칸·알파 막대·입력 칸)를 접어 두었는지.</summary>
    public bool ColorCollapsed { get; set; }
    /// <summary>색 패널의 "최근 색"을 접어 두었는지.</summary>
    public bool RecentColorsCollapsed { get; set; }
    /// <summary>팔레트 열의 팔레트들(위 → 아래). null = 처음 실행(기본 팔레트 하나).</summary>
    public List<PaletteSetting>? Palettes { get; set; }
    /// <summary>예전 버전의 팔레트 하나(읽기만 — <see cref="Load"/>가 <see cref="Palettes"/> 첫 항목으로 옮기고 다시 쓰지 않음).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Palette { get; set; }
    /// <summary>팔레트 웹(Lospec) 창에서 마지막으로 고른 정렬(default·downloads·newest·alphabetical·favorites, <see cref="LospecPaletteDialog.SortKey"/>).</summary>
    public string LospecSort { get; set; } = LospecPaletteDialog.DefaultSortKey;

    // 프로젝트·미리보기
    public float LastPpu { get; set; } = 16f;
    public string PreviewBackground { get; set; } = "checker";
    public int PreviewZoom { get; set; } = 0;
    public int PreviewFps { get; set; } = 0;
    /// <summary>미리보기 재생 반복("forever" 계속 · "once" 한 번만 · "count" <see cref="PreviewLoopCount"/>번).</summary>
    public string PreviewLoop { get; set; } = "forever";
    public int PreviewLoopCount { get; set; } = 3;
    /// <summary>미리보기 재생에서 바퀴 사이에 끝 프레임을 더 보여 주는 시간(ms).</summary>
    public int PreviewLoopPauseMs { get; set; }
    /// <summary>오른쪽 미리보기를 제목 줄만 남기고 접음(펼쳤을 때 높이는 <see cref="PreviewHeight"/>).</summary>
    public bool PreviewCollapsed { get; set; }

    // AI 채팅(Claude Code·Codex·Antigravity CLI·Gemini CLI)
    /// <summary>채팅에 쓰는 CLI("claude" / "codex" / "antigravity" / "gemini", 모르는 값 = claude).</summary>
    public string ChatProvider { get; set; } = "claude";
    /// <summary>채팅의 "지금 그림만": 보낼 때 열린 문서 하나만 AI가 고침(다른 파일은 열거나 만들지 않음). 두 탭이 같이 씀. 잠긴 레이어는 이 설정과 관계없이 늘 건드리지 않는다.</summary>
    public bool AiCurrentFileOnly { get; set; }
    /// <summary>AI 참고 자료 폴더(null = 기본 <c>&lt;설정 폴더&gt;/Chickxel/References</c>, <see cref="AppReferences.FolderOf"/>).</summary>
    public string? ReferencesFolder { get; set; }
    /// <summary>
    /// AI 참고 자료에 기본 예시 그림을 보임(목록·AI 검색·그림 생성의 스타일 참고). 기본 예시의 그림 품질이 낮아 지금은 기본으로 끈다
    /// (환경 설정에서 다시 켤 수 있음).
    /// </summary>
    public bool ReferencesShowExamples { get; set; }
    /// <summary>기본 예시 끄기를 예전 설정에도 한 번 적용했는지.</summary>
    public bool ReferencesExamplesOffApplied { get; set; }
    /// <summary>
    /// 대화 보관소마다 마지막으로 보던 저장된 대화: 보관소 폴더 이름(AI 채팅 <c>Chats</c>, 도구 AI 칸 <c>EffectMakerChats</c>·<c>VfxChats</c> 등) → 대화 id.
    /// 없으면 대화 목록(새 대화)을 보던 것. 한 대화를 여러 AI가 이어 가므로 AI마다 따로 두지 않는다.
    /// </summary>
    public Dictionary<string, string>? LastOpenChats { get; set; }
    /// <summary>AI마다 고른 생각 정도: AI id → 값(<see cref="Ai.AiProvider.EffortLevels"/>, 없으면 CLI 기본값).</summary>
    public Dictionary<string, string>? AiEffort { get; set; }
    /// <summary>사용자가 닫아 둔 도구 AI 칸(<see cref="AiPanelMemory"/>의 이름 — 없으면 그 칸은 열린 채로 시작).</summary>
    public List<string>? AiPanelsClosed { get; set; }
    /// <summary>Claude 모델 별칭(null = Claude Code 기본값, "opus"/"sonnet"/"haiku").</summary>
    public string? AiModel { get; set; }
    /// <summary>claude 실행 파일 경로를 직접 정함(null = 자동으로 찾음).</summary>
    public string? ClaudePath { get; set; }
    /// <summary>Claude Code가 알려 준 실제 모델 ID: 보낸 별칭(기본값은 "default:" + Claude Code 설정의 모델) → ID. 목록에 버전을 보이는 데 쓴다.</summary>
    public Dictionary<string, string>? ClaudeResolvedModels { get; set; }
    /// <summary>ffmpeg 실행 파일 경로를 직접 정함(null = PATH·흔한 설치 위치에서 찾음). 영상·AVIF·HEIC 열기에 쓴다.</summary>
    public string? FfmpegPath { get; set; }
    /// <summary>Codex 모델(null = Codex 설정의 기본값). 목록은 Codex가 받아 둔 모델에서 불러온다.</summary>
    public string? CodexModel { get; set; }
    /// <summary>codex 실행 파일 경로를 직접 정함(null = 자동으로 찾음).</summary>
    public string? CodexPath { get; set; }
    /// <summary>Antigravity 모델(null = 계정의 기본 모델). 값은 생각 정도를 뗀 모델 이름("gemini-4-neon" 등).</summary>
    public string? AntigravityModel { get; set; }
    /// <summary>Antigravity가 알려 준 계정의 기본 모델(목록의 "기본" 이름에 붙임).</summary>
    public string? AntigravityDefaultModel { get; set; }
    /// <summary>agy 실행 파일 경로를 직접 정함(null = 자동으로 찾음).</summary>
    public string? AntigravityPath { get; set; }
    /// <summary>Gemini CLI 모델(null = Gemini CLI 기본값 "auto", "pro"/"flash"/"flash-lite" 또는 모델 이름).</summary>
    public string? GeminiModel { get; set; }
    /// <summary>gemini 실행 파일 경로를 직접 정함(null = 자동으로 찾음).</summary>
    public string? GeminiPath { get; set; }
    /// <summary>API로 직접 부르는 AI(<see cref="Ai.ApiProvider"/>)의 고른 모델: AI id → 모델 id(없으면 그 AI의 기본 모델).</summary>
    public Dictionary<string, string>? ApiModels { get; set; }
    /// <summary>Ollama 서버 주소(null = http://localhost:11434).</summary>
    public string? OllamaUrl { get; set; }
    public int ChatX { get; set; } = -1;
    public int ChatY { get; set; } = -1;
    public int ChatWidth { get; set; } = 420;
    public int ChatHeight { get; set; } = 640;
    public bool ChatOpen { get; set; }
    /// <summary>AI 채팅을 열거나 다시 앞으로 가져올 때 메인 창 가운데에 둔다.</summary>
    public bool ChatCenterOnOpen { get; set; } = true;
    /// <summary>AI 그리기 설정(채팅의 설정 칸 — 그리는 방식, 생성·변환 옵션).</summary>
    public Chickxel.Core.AiDraw.AiDrawSettings AiDraw { get; set; } = new();
    /// <summary>AI 채팅에서 끈 도구 묶음·그리기 프롬프트(채팅의 설정 칸).</summary>
    public Ai.AiAssistSettings AiChatAssist { get; set; } = new();
    /// <summary>외부 AI 연결에서 끈 도구 묶음·그리기 프롬프트(외부 AI 연결 창 — 처음엔 파일 열기·그림 생성이 꺼짐).</summary>
    public Ai.AiAssistSettings AiExternalAssist { get; set; } = Ai.AiAssistSettings.ExternalDefault();
    /// <summary>
    /// 그리기 요령 기본값(정지 그림용 요령 끔 — <see cref="Ai.AiAssistSettings.DefaultGuidesOff"/>)을 예전(모두 켬) 설정에 한 번 옮겼는지. 이 값이 없는 설정 파일은 옮긴다.
    /// </summary>
    public bool AiGuideDefaultsApplied { get; set; } = true;
    /// <summary>사용자가 고친 그리기 프롬프트 글(<see cref="Ai.AiGuide"/> 이름 → 글, 없으면 기본 글). 채팅과 외부 AI 연결이 같이 쓴다.</summary>
    public Dictionary<string, string> AiGuideTexts { get; set; } = new();
    /// <summary>예전 기본 "그림 생성"을 새 기본 "자동"으로 한 번 옮겼는지(이후 사용자가 다시 그림 생성을 골라도 보존).</summary>
    public bool AiDrawAutoDefaultApplied { get; set; } = true;
    /// <summary>
    /// AI 상태 창을 다시 보지 않기로 한 CLI 구성 지문. 찾은 AI CLI 경로나 직접 지정 경로가 바뀌면 지문이 달라져 다시 보인다(앱·CLI 업데이트로는 바뀌지 않음).
    /// </summary>
    public string? AiStatusDismissedFingerprint { get; set; }
    /// <summary>
    /// 외부 AI 연결: 이 컴퓨터의 다른 AI 앱(Claude Desktop·Cursor·Claude Code 등)이 <c>Chickxel --mcp</c>로 켜져 있는 Chickxel의 MCP 도구를 쓰게 한다
    /// (<see cref="Ai.McpScope.External"/>). 기본 끔.
    /// </summary>
    public bool AiExternalMcp { get; set; }
    /// <summary>예전 버전의 외부 AI 연결 파일 열기 허락(읽기만 — <see cref="Load"/>가 <see cref="AiExternalAssist"/>로 옮기고 다시 쓰지 않음).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AiExternalOpenFile { get; set; }
    /// <summary>예전 버전의 외부 AI 연결 그림 생성 허락(읽기만 — <see cref="Load"/>가 <see cref="AiExternalAssist"/>로 옮기고 다시 쓰지 않음).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AiExternalGenerate { get; set; }

    // AI 그림 픽셀로 정리
    /// <summary>마지막 단계 설정(JSON — <see cref="Chickxel.Core.Pixelate.PixelatePresets.SerializeSettings"/>). null = 기본.</summary>
    public string? PixelateSettings { get; set; }
    /// <summary>창 설정(후보 수·가중치·넣기·AI 다듬기 등).</summary>
    public PixelateOptions? Pixelate { get; set; }

    // 내보내기 창(Ctrl+E)
    public int ExportX { get; set; } = -1;
    public int ExportY { get; set; } = -1;
    public int ExportWidth { get; set; } = 1100;
    public int ExportHeight { get; set; } = 760;
    /// <summary>왼쪽 설정 칸 너비 비율(0~1, 나머지는 오른쪽 미리보기).</summary>
    public double ExportSplit { get; set; } = 0.46;
    /// <summary>처음 상태와 다르게 둔 설정 묶음 이름(공통·파일·프레임 시트·부위 아틀라스·고급은 접은 것, Unity Import Settings는 편 것).</summary>
    public List<string> ExportCollapsed { get; set; } = new();

    // GIF 애니메이션 내보내기(마지막으로 쓴 값, 앱 전체 — 속도는 갤러리에 올리기도 같이 씀)
    /// <summary>재생 횟수(0 = 무한 반복).</summary>
    public int GifPlayCount { get; set; }
    /// <summary>배경색 위에 합성(꺼짐 = 투명 배경).</summary>
    public bool GifUseBackground { get; set; }
    /// <summary>배경색(#RRGGBB, 투명으로 돌려도 기억).</summary>
    public string GifBackgroundColor { get; set; } = "#FFFFFF";
    /// <summary>재생 속도 방식(원래 속도 / 배속 / FPS).</summary>
    public Chickxel.Core.IO.GifTimingMode GifTimingMode { get; set; }
    /// <summary>배속(배속 방식일 때).</summary>
    public double GifSpeed { get; set; } = 1;
    /// <summary>초당 프레임 수(FPS 방식일 때).</summary>
    public int GifFps { get; set; } = Chickxel.Core.IO.GifTiming.DefaultFps;

    // 타임랩스(그리는 과정 기록)
    /// <summary>
    /// 새 문서(새로 만들거나 그림 파일에서 연 문서)에서 그리는 과정을 기록할지. 문서마다 타임랩스 내보내기 창에서 켜고 끈다.
    /// 기본 끔: 기록은 프로젝트 파일에 들어가 파일이 최대 16MB까지 커지고(깃 저장소·동기화 폴더의 .chickxel이 저장할 때마다 통째로 바뀜) 획마다 한 장을 찍는 일이 더해지므로, 쓰려는 사람이 켠다.
    /// </summary>
    public bool RecordTimelapse { get; set; }
    /// <summary>타임랩스 내보내기 창에서 마지막으로 쓴 설정.</summary>
    public TimelapseExportSettings TimelapseExport { get; set; } = new();

    // 팔레트 색으로 변환(마지막으로 쓴 값, 앱 전체)
    /// <summary>색 고르는 규칙.</summary>
    public Chickxel.Core.Edit.PaletteMatchRule PaletteConvertRule { get; set; }
    /// <summary>가장 가까운 색 규칙의 색 거리.</summary>
    public Chickxel.Core.Edit.PaletteMatchDistance PaletteConvertDistance { get; set; }

    // 편집·파일 브라우저(환경 설정 창)
    /// <summary>실행취소 단계 수(1~10000).</summary>
    public int UndoSteps { get; set; } = UndoStack.DefaultCapacity;
    /// <summary>앱 휴지통 보관 기간(일). 0 = 제한 없음(기본). 지나면 영구 삭제.</summary>
    public int TrashKeepDays { get; set; } = TrashPolicy.Default.Days;
    /// <summary>앱 휴지통 최대 용량(MB). 0 = 제한 없음. 넘치면 오래된 항목부터 영구 삭제(기본 1GB).</summary>
    public int TrashMaxMegabytes { get; set; } = TrashPolicy.Default.MaxMegabytes;

    [JsonIgnore]
    public TrashPolicy TrashPolicy
    {
        get => new(Math.Max(0, TrashKeepDays), Math.Max(0, TrashMaxMegabytes));
        set { TrashKeepDays = value.Days; TrashMaxMegabytes = value.MaxMegabytes; }
    }
    /// <summary>파일을 닫아도 실행취소 기록을 앱 설정 폴더에 남긴다(<see cref="UndoHistoryKeeper"/>). 끄면 새로 쓰지도 읽지도 않는다.</summary>
    public bool UndoHistoryEnabled { get; set; } = true;
    /// <summary>남긴 실행취소 기록 보관 기간(일, 마지막으로 쓰거나 연 뒤로). 0 = 제한 없음.</summary>
    public int UndoHistoryKeepDays { get; set; } = UndoHistoryPolicy.DefaultDays;
    /// <summary>남긴 실행취소 기록 전체 최대 용량(MB). 넘치면 오래 안 쓴 기록부터 지운다.</summary>
    public int UndoHistoryMaxMegabytes { get; set; } = UndoHistoryPolicy.DefaultMaxMegabytes;

    [JsonIgnore]
    public UndoHistoryPolicy UndoHistoryPolicy
    {
        get => new(Math.Max(0, UndoHistoryKeepDays), Math.Max(0, UndoHistoryMaxMegabytes));
        set { UndoHistoryKeepDays = value.Days; UndoHistoryMaxMegabytes = value.MaxMegabytes; }
    }

    // 성능(환경 설정 › 성능 — Chickxel.Core.Edit.RenderTuning에 넣는다)
    /// <summary>스크립트 효과의 큰 배열을 다시 쓰고, 계산이 멈추면 남은 메모리를 운영체제에 돌려준다.</summary>
    public bool RenderReleaseMemory { get; set; } = true;
    /// <summary>동시에 계산할 작업 수(0 = 자동: 코어 절반과 메모리 2GB마다 하나 중 작은 것).</summary>
    public int RenderWorkers { get; set; }
    /// <summary>메모리에서 밀려난 프레임 결과를 임시 폴더에 두고 다시 쓴다.</summary>
    public bool RenderDiskCache { get; set; } = true;
    /// <summary>디스크 캐시 용량 상한(MB).</summary>
    public int RenderDiskCacheMegabytes { get; set; } = Chickxel.Core.Edit.RenderTuning.DefaultDiskCacheMegabytes;

    /// <summary>성능 설정을 계산하는 쪽(<see cref="Chickxel.Core.Edit.RenderTuning"/>)에 넣는다(시작할 때·설정 창을 닫을 때).</summary>
    public void ApplyRenderTuning()
    {
        Chickxel.Core.Edit.RenderTuning.ReuseArrays = RenderReleaseMemory;
        Chickxel.Core.Edit.RenderTuning.ReleaseMemory = RenderReleaseMemory;
        Chickxel.Core.Edit.RenderTuning.WorkerSetting = Math.Clamp(RenderWorkers, 0, Chickxel.Core.Edit.RenderTuning.MaxWorkers);
        Chickxel.Core.Edit.RenderTuning.DiskCache = RenderDiskCache;
        Chickxel.Core.Edit.RenderTuning.DiskCacheMegabytes = Math.Clamp(RenderDiskCacheMegabytes,
            Chickxel.Core.Edit.RenderTuning.MinDiskCacheMegabytes, Chickxel.Core.Edit.RenderTuning.MaxDiskCacheMegabytes);
        Chickxel.Core.Edit.RenderTuning.NotifyChanged();
    }

    /// <summary>사용자 단축키: 명령 Id("분류/이름") → 키 표기 목록(빈 목록 = 단축키 없음). 기본값과 다른 명령만 담는다.</summary>
    public Dictionary<string, List<string>>? Shortcuts { get; set; }

    // 저장(환경 설정 창)
    /// <summary>자동 저장(기본 꺼짐): 편집이 <see cref="AutoSaveIdleSeconds"/>초 동안 없으면 지금 문서를 Ctrl+S처럼 저장(파일이 있는 문서만).</summary>
    public bool AutoSave { get; set; }
    /// <summary>
    /// 자동 저장까지 기다리는 시간(초, <see cref="MinAutoSaveDelay"/>~<see cref="MaxAutoSaveDelay"/>). 기본값을 10초에서 3초로 바꾸면서
    /// 설정 이름도 바꿨다(예전 "AutoSaveDelaySeconds"에 저장된 옛 기본값 10은 읽지 않음).
    /// </summary>
    public int AutoSaveIdleSeconds { get; set; } = DefaultAutoSaveDelay;
    public const int DefaultAutoSaveDelay = 3, MinAutoSaveDelay = 1, MaxAutoSaveDelay = 600;

    [JsonIgnore]
    public TimeSpan AutoSaveDelay => TimeSpan.FromSeconds(Math.Clamp(AutoSaveIdleSeconds, MinAutoSaveDelay, MaxAutoSaveDelay));

    /// <summary>
    /// 복구 저장(기본 켬): 디스크에 프로젝트 파일이 없는 문서(저장한 적 없는 새 문서·아직 .chickxel이 없는 가져온 그림)를 편집이 멈출 때마다
    /// 앱 설정 폴더에 따로 저장하고, 저장하지 않고 닫으면 <see cref="RecoveryKeepDays"/>일 동안 보관한다(<see cref="RecoveryKeeper"/>).
    /// </summary>
    public bool RecoverySave { get; set; } = true;
    /// <summary>되살리지 않은 복구 저장 문서를 두는 기간(일). 0 = 제한 없음.</summary>
    public int RecoveryKeepDays { get; set; } = Chickxel.Core.IO.RecoveryStore.DefaultKeepDays;
    public const int MaxRecoveryKeepDays = 3650;

    // 업데이트
    /// <summary>시작할 때마다 새 버전을 자동으로 확인(배포판만, 새 버전이면 업데이트 창). 도움말 > 업데이트 확인은 이 설정과 관계없이 확인한다.</summary>
    public bool UpdateCheck { get; set; } = true;
    /// <summary>"다음 업데이트까지 띄우지 않기"로 고른 버전(자동 확인에서 알리지 않음). null = 없음.</summary>
    public string? SkippedVersion { get; set; }
    /// <summary>
    /// Discord 활동 상태(Rich Presence, "Chickxel 하는 중"): 이 컴퓨터에서 실행 중인 Discord 앱에만 로컬로 알린다(<see cref="Chickxel.App.DiscordPresence"/>).
    /// </summary>
    public bool DiscordPresence { get; set; } = true;
    /// <summary>익명 사용 통계 보내기(<see cref="UsageStats"/> — 설치 ID·버전·OS·언어·쓴 시간).</summary>
    public bool UsageStats { get; set; } = true;
    /// <summary>익명 사용 통계의 무작위 설치 ID(32자리 16진수, 처음 보낼 때 만듦).</summary>
    public string? UsageInstallId { get; set; }

    // 알림
    /// <summary>AI가 작업을 끝내거나 질문하면 알림 창과 소리로 알린다(<see cref="AppNotifications"/>).</summary>
    public bool NotifyEnabled { get; set; } = true;
    /// <summary>알림 소리 id(<see cref="NotificationSounds.Ids"/>, <see cref="NotificationSounds.None"/> = 소리 없음).</summary>
    public string NotifySound { get; set; } = NotificationSounds.Default;
    /// <summary>알린 창(AI 채팅)을 보고 있을 때도 알린다(기본 끔 — 보고 있으면 알리지 않음).</summary>
    public bool NotifyWhenActive { get; set; }

    // 튜토리얼(이 컴퓨터의 settings.json에만 — 계정과 상관없음)
    /// <summary>켤 때 튜토리얼 창(<see cref="TutorialWindow"/>)을 띄운다. 그 창의 "다시 보지 않기"를 켜고 닫으면 false, 끄고 닫으면 true.</summary>
    public bool ShowTutorialOnStart { get; set; } = true;
    /// <summary>끝까지 마친 튜토리얼(<see cref="TutorialKind"/> 이름) — 튜토리얼 창 카드에 "완료" 표시.</summary>
    public List<string> TutorialsDone { get; set; } = [];

    // 에셋 게시
    /// <summary>에셋 게시 창이 기억하는 계정 표시 이름과 이 컴퓨터에서 올린 패키지(<see cref="AssetPublishDialog"/>).</summary>
    public AssetPublishSettings AssetPublish { get; set; } = new();

    // 상점 업데이트
    /// <summary>
    /// 상점 업데이트를 마지막으로 확인한(온라인 목록을 받은) 때. 저절로 하는 확인은 이때부터 하루가 지나야 다시 받는다(<see cref="StoreUpdates"/> —
    /// <see cref="Chickxel.Core.Assets.AssetUpdateSchedule"/>). default = 아직 확인하지 않음.
    /// </summary>
    public DateTime AssetUpdateCheckUtc { get; set; }
    /// <summary>자동 업데이트(기본 꺼짐, 에셋 관리자의 업데이트 줄): 하루 한 번 확인한 뒤 고치지 않은 에셋의 새 버전을 묻지 않고 설치하고 알린다.</summary>
    public bool AssetAutoUpdate { get; set; }

    /// <summary>계정마다(계정 ID) 레벨 보상을 어느 레벨까지 봤는지 — 그보다 높으면 계정 단추·메뉴가 반짝여 새 보상을 알린다(<see cref="RewardNotice"/>). 없으면 1(아직 하나도 안 봄).</summary>
    public Dictionary<string, int> RewardsSeenLevel { get; set; } = new();

    /// <summary>처음 실행할 때 쓰는 기본 팔레트(DawnBringer 32).</summary>
    public const string DefaultPaletteName = "DawnBringer 32";

    /// <inheritdoc cref="DefaultPaletteName"/>
    public static readonly string[] DefaultPalette =
    [
        "000000", "222034", "45283C", "663931", "8F563B", "DF7126", "D9A066", "EEC39A",
        "FBF236", "99E550", "6ABE30", "37946E", "4B692F", "524B24", "323C39", "3F3F74",
        "306082", "5B6EE1", "639BFF", "5FCDE4", "CBDBFC", "FFFFFF", "9BADB7", "847E87",
        "696A6A", "595652", "76428A", "AC3232", "D95763", "D77BBA", "8F974A", "8A6F30",
    ];

    [JsonIgnore]
    public static string FilePath => Path.Combine(Platform.AppFolder, "settings.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>설정 파일을 읽는다. 없거나 깨졌으면 기본값.</summary>
    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                string json = File.ReadAllText(FilePath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind == JsonValueKind.Object &&
                    !document.RootElement.TryGetProperty(nameof(GradientColorSpace), out _))
                    settings.GradientColorSpace = null;
                if (document.RootElement.ValueKind == JsonValueKind.Object &&
                    !document.RootElement.TryGetProperty(nameof(AiDrawAutoDefaultApplied), out _))
                    settings.AiDrawAutoDefaultApplied = false;
                if (document.RootElement.ValueKind == JsonValueKind.Object &&
                    !document.RootElement.TryGetProperty(nameof(MoveKeepOutsideApplied), out _))
                    settings.MoveKeepOutsideApplied = false;
                if (document.RootElement.ValueKind == JsonValueKind.Object &&
                    !document.RootElement.TryGetProperty(nameof(AiGuideDefaultsApplied), out _))
                    settings.AiGuideDefaultsApplied = false;
                return Migrate(settings);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
        }
        return new AppSettings();
    }

    /// <summary>
    /// 예전 형식을 옮긴다: 팔레트 하나(<see cref="Palette"/>) → <see cref="Palettes"/> 첫 항목 "팔레트 1"(화면 언어),
    /// 단축키 명령 "AI/Claude 채팅" → "AI/AI 채팅"(Codex가 더해져 이름이 바뀜), 글씨 도구 글꼴(<see cref="TextFont"/>) → <see cref="TextStyle"/>의 글꼴 이름.
    /// </summary>
    private static AppSettings Migrate(AppSettings s)
    {
        if (s.Palette is { } old)
        {
            s.Palettes ??= [new PaletteSetting { Name = string.Format(System.Globalization.CultureInfo.CurrentCulture, Localization.UiStrings.S_ColorPanel_NextPaletteName_497ECFC04A, 1), Colors = old }];
            s.Palette = null;
        }
        if (s.Shortcuts is { } keys && keys.Remove("AI/Claude 채팅", out var chat)) keys.TryAdd("AI/AI 채팅", chat);
        if (!s.ReferencesExamplesOffApplied)
        {
            s.ReferencesShowExamples = false;
            s.ReferencesExamplesOffApplied = true;
        }
        s.AiDraw ??= new();
        s.AiChatAssist ??= new();
        s.AiExternalAssist ??= Ai.AiAssistSettings.ExternalDefault();
        s.AiGuideTexts ??= new();
        s.VfxExports ??= new();
        if (s.AiExternalOpenFile is { } openFile) s.AiExternalAssist.SetTool(Ai.AiToolGroup.OpenFile, openFile);
        if (s.AiExternalGenerate is { } generate) s.AiExternalAssist.SetTool(Ai.AiToolGroup.Generate, generate);
        s.AiExternalOpenFile = s.AiExternalGenerate = null;
        if (!s.AiGuideDefaultsApplied)
        {
            s.AiChatAssist.ApplyGuideDefaults();
            s.AiExternalAssist.ApplyGuideDefaults();
            s.AiGuideDefaultsApplied = true;
        }
        if (!s.AiDrawAutoDefaultApplied)
        {
            if (s.AiDraw.Mode == Chickxel.Core.AiDraw.AiDrawMode.Generate) s.AiDraw.Mode = Chickxel.Core.AiDraw.AiDrawMode.Auto;
            s.AiDrawAutoDefaultApplied = true;
        }
        if (!s.MoveKeepOutsideApplied)
        {
            s.MoveWrap = false;
            s.MoveKeepOutsideApplied = true;
        }
        s.AiDraw.FrameCounts ??= Chickxel.Core.AiDraw.AiDrawActions.DefaultFrameCounts();
        if (s.TextFont is { } font)
        {
            if (s.TextStyle is null && LegacyFontName(font) is { } name) s.TextStyle = new() { FontName = name };
            s.TextFont = null;
        }
        return s;
    }

    /// <summary>예전 TextFont 값(열거형 번호 0~4 또는 이름)의 글꼴 이름. 모르는 값이면 null(기본 글꼴).</summary>
    private static string? LegacyFontName(JsonElement value)
    {
        string[] names = ["Galmuri7", "Galmuri9", "Galmuri11", "Galmuri11Bold", "Galmuri14"];
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int i) && i >= 0 && i < names.Length) return names[i];
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } s)
            return names.FirstOrDefault(n => string.Equals(n, s, StringComparison.OrdinalIgnoreCase));
        return null;
    }

    /// <summary>
    /// 설정을 저장한다: 지금 값을 이 스레드에서 JSON으로 떠 두고, 파일 쓰기는 백그라운드에서 한다(임시 파일에 쓴 뒤 바꿔치기).
    /// 잇달아 부르면 아직 쓰지 못한 것은 마지막 것으로 바뀌고, 쓰기는 한 번에 하나씩만 한다. 실패해도 넘어간다(설정 저장 실패는 작업을 막지 않는다).
    /// 파일에 다 쓰였기를 기다리려면 <see cref="Flush"/>.
    /// </summary>
    public void Save()
    {
        var snapshot = (FilePath, JsonSerializer.Serialize(this, Options));
        lock (WriteGate)
        {
            _pending = snapshot;
            if (_writing) return;
            _writing = true;
        }
        Task.Run(WritePending);
    }

    /// <summary>지금까지 <see cref="Save"/>한 마지막 설정이 파일에 쓰일 때까지 기다린다(앱을 끝낼 때, 파일을 다시 읽기 전에).</summary>
    public static void Flush() => Flush(Timeout.InfiniteTimeSpan);

    /// <summary>
    /// <see cref="Flush()"/>와 같되 <paramref name="timeout"/>까지만 기다린다(오류로 끝날 때·OS가 끌 때 — 쓰기 작업이 멈췄어도 묶이지 않게).
    /// 다 쓰였으면 true.
    /// </summary>
    public static bool Flush(TimeSpan timeout)
    {
        long deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        lock (WriteGate)
            while (_writing)
            {
                if (timeout == Timeout.InfiniteTimeSpan)
                {
                    Monitor.Wait(WriteGate);
                    continue;
                }
                long left = deadline - Environment.TickCount64;
                if (left <= 0) return false;
                Monitor.Wait(WriteGate, TimeSpan.FromMilliseconds(left));
            }
        return true;
    }

    private static readonly object WriteGate = new();
    /// <summary>아직 쓰지 못한 마지막 설정(경로, JSON). null = 없음.</summary>
    private static (string Path, string Json)? _pending;
    /// <summary>쓰기 작업이 돌고 있는지(<see cref="_pending"/>을 비울 때까지 하나만 돈다).</summary>
    private static bool _writing;

    /// <summary>쓰기 작업: 남은 설정이 없을 때까지 마지막 것을 꺼내 쓴다. 끝나면(예상하지 못한 예외로 멈춰도) <see cref="Flush"/>를 깨운다.</summary>
    private static void WritePending()
    {
        bool drained = false;
        try
        {
            while (true)
            {
                (string Path, string Json) next;
                lock (WriteGate)
                {
                    if (_pending is not { } pending)
                    {
                        _writing = false;
                        drained = true;
                        Monitor.PulseAll(WriteGate);
                        return;
                    }
                    next = pending;
                    _pending = null;
                }
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(next.Path)!);
                    AtomicFile.WriteText(next.Path, next.Json);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
        finally
        {
            if (!drained)
                lock (WriteGate)
                {
                    _writing = false;
                    Monitor.PulseAll(WriteGate);
                }
        }
    }

    /// <summary>
    /// "설정 초기화"(환경 설정)가 그대로 두는 값: 최근 목록·다시 열 탭, 창·패널 배치와 캔버스 확대율(끌 때 지금 창 상태로 다시 저장되는 것),
    /// 사용자가 만든 것(팔레트·최근 색·픽셀로 정리 프리셋과 옵션·에셋 게시 기록), 저장된 AI 대화 위치·모델 ID 캐시.
    /// </summary>
    private static readonly HashSet<string> KeptOnReset =
    [
        nameof(RecentFolders), nameof(RecentFiles), nameof(AnimRecentFiles), nameof(FavoriteFolders), nameof(FavoriteFiles), nameof(PixelateApplyCount), nameof(UsageSeconds), nameof(StarPromptShown),
        nameof(LastFolder), nameof(OpenTabs),
        nameof(WindowX), nameof(WindowY), nameof(WindowWidth), nameof(WindowHeight), nameof(Maximized), nameof(FilesVisible), nameof(EffectListVisible), nameof(WorkspacesInWindow), nameof(EffectFavorites),
        nameof(LeftWidth), nameof(PaletteWidth), nameof(RightWidth), nameof(BottomHeight), nameof(BrowserTreeHeight), nameof(PreviewHeight), nameof(PixelModelLayout),
        nameof(PixelModelLeftHidden), nameof(PaletteHidden),
        nameof(TimelineNameWidth), nameof(Zoom),
        nameof(ChatX), nameof(ChatY), nameof(ChatWidth), nameof(ChatHeight), nameof(ChatOpen),
        nameof(ExportX), nameof(ExportY), nameof(ExportWidth), nameof(ExportHeight), nameof(ExportSplit), nameof(ExportCollapsed),
        nameof(Palettes), nameof(RecentColors), nameof(Pixelate), nameof(PixelateSettings), nameof(AssetPublish),
        nameof(LastOpenChats), nameof(ClaudeResolvedModels), nameof(RewardsSeenLevel),
        nameof(VfxLastAsset), nameof(VfxExports),
    ];

    /// <summary>
    /// 설정을 처음 값(<c>new AppSettings()</c>)으로 되돌린다 — 단축키·화면 언어(null = 다음 시작 때 컴퓨터 언어) 포함, <see cref="KeptOnReset"/>는 그대로.
    /// 같은 객체를 고치므로 이 설정을 들고 있는 창들이 바로 새 값을 본다. 저장은 부른 쪽이 한다.
    /// </summary>
    public void ResetToDefaults()
    {
        var defaults = new AppSettings();
        foreach (var p in typeof(AppSettings).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (!p.CanRead || !p.CanWrite || p.GetIndexParameters().Length > 0 || KeptOnReset.Contains(p.Name)) continue;
            p.SetValue(this, p.GetValue(defaults));
        }
        Migrate(this);
    }

    public static void PushRecent(List<string> list, string path)
    {
        list.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        list.Insert(0, path);
        if (list.Count > MaxRecent) list.RemoveRange(MaxRecent, list.Count - MaxRecent);
    }
}

/// <summary>설정 파일에 저장하는 팔레트 하나(이름, "#RRGGBB" 색 목록, 접힘).</summary>
public sealed class PaletteSetting
{
    public string Name { get; set; } = "";
    public List<string> Colors { get; set; } = new();
    public bool Collapsed { get; set; }

    public static PaletteSetting From(NamedPalette p)
        => new() { Name = p.Name, Colors = [.. p.Colors.Select(c => c.ToHex())], Collapsed = p.Collapsed };

    /// <summary>읽을 수 없는 색 문자열은 건너뛴다.</summary>
    public NamedPalette ToPalette()
        => new(Name, [.. Colors.Select(h => Color32.TryParseHex(h, out var c) ? c : (Color32?)null).OfType<Color32>()], Collapsed);
}

/// <summary>
/// 에셋 게시: 마지막으로 게시 창을 연 계정의 표시 이름(개인 내보내기의 작성자 이름 — 로그인하지 않았을 때 씀), 마지막으로 알던 계정 핸들
/// (로그아웃해도 내가 올린 에셋을 내 것으로 봄 — <see cref="AppAssets.MyHandle"/>)과 이 컴퓨터에서 올린 패키지(최근 것부터, 다음 버전 제안·같은 에셋 다시 올리기).
/// </summary>
public sealed class AssetPublishSettings
{
    public const int MaxSaved = 50;

    public string AuthorName { get; set; } = "";
    public string LastHandle { get; set; } = "";
    public List<AssetPublishRecord> Saved { get; set; } = new();
}

/// <summary>VFX 하나의 내보내기 설정: 고른 대상, 대상마다 마지막 폴더, 이름, 시트 초당 프레임, 내보낸 뒤 폴더 열기.</summary>
public sealed class VfxExportSetting
{
    /// <summary>"Unity" · "Godot" · "Sheet".</summary>
    public string Target { get; set; } = "Unity";
    public string? UnityFolder { get; set; }
    public string? GodotFolder { get; set; }
    public string? SheetFolder { get; set; }
    public string? BaseName { get; set; }
    public double SheetFps { get; set; } = 12;
    /// <summary>Unity·Godot으로 낼 때 픽셀 버전(프레임마다 그린 스프라이트 — <see cref="Chickxel.Core.Vfx.VfxPixelExport"/>)도 함께 쓸지.</summary>
    public bool PixelVersion { get; set; } = true;
    public bool OpenFolder { get; set; } = true;
}

/// <summary>올린 패키지 하나: 패키지 정보(언어별 이름·짧은 설명 포함)와 올린 개인 에셋 ID, 패키지 SHA-256.</summary>
public sealed class AssetPublishRecord
{
    public string Id { get; set; } = "";
    public string Version { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string Name { get; set; } = "";
    public string Summary { get; set; } = "";
    public List<string> Tags { get; set; } = new();
    public Dictionary<string, AssetTranslation> Translations { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Assets { get; set; } = new();
    public DateTime SavedUtc { get; set; }
}
