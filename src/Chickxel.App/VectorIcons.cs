namespace Chickxel.App;

/// <summary>작은 아이콘(24×24 격자 SVG 경로). 선 아이콘은 Lucide 모양(ISC 라이선스), <see cref="VectorIcon.Discord"/>는 Simple Icons의 채운 로고(CC0).</summary>
public enum VectorIcon
{
    Eye,
    EyeOff,
    Lock,
    LockOpen,
    Copy,
    Plus,
    Minus,
    Refresh,
    Layers,
    FilePlus,
    FolderPlus,
    Play,
    Pause,
    Dice,
    ExternalLink,
    /// <summary>두 화살표 맞바꾸기(⇄).</summary>
    Swap,
    /// <summary>양쪽 화살표 하나(↔).</summary>
    MoveHorizontal,
    /// <summary>위아래 화살표 하나(↕).</summary>
    MoveVertical,
    /// <summary>좌우 뒤집기: 세로 점선 양쪽의 마주 보는 삼각형(Lucide flip-vertical-2).</summary>
    FlipLeftRight,
    /// <summary>상하 뒤집기: 가로 점선 위아래의 마주 보는 삼각형(Lucide flip-horizontal-2).</summary>
    FlipUpDown,
    Check,
    X,
    /// <summary>작은 점(채워 그리면 ●).</summary>
    Dot,
    Circle,
    /// <summary>가운데 점이 있는 원(라디오 단추 켜짐).</summary>
    CircleDot,
    Square,
    Diamond,
    Triangle,
    /// <summary>끌기 손잡이(점 2×3).</summary>
    Grip,
    ChevronDown,
    ChevronRight,
    ChevronLeft,
    ChevronUp,
    Menu,
    /// <summary>돋보기(검색).</summary>
    Search,
    Star,
    Heart,
    Download,
    Trash,
    /// <summary>연필(고치기).</summary>
    Pencil,
    /// <summary>디스크(저장).</summary>
    Save,
    ArrowUpLeft,
    ArrowUp,
    ArrowUpRight,
    ArrowLeft,
    ArrowRight,
    ArrowDownLeft,
    ArrowDown,
    ArrowDownRight,
    /// <summary>아래로 꺾여 오른쪽으로(↳).</summary>
    CornerDownRight,
    /// <summary>아래로 꺾여 왼쪽으로(↵ 줄바꿈).</summary>
    CornerDownLeft,
    /// <summary>둥근 바탕 위에 올리는 굵은 느낌표(경고 표시 안쪽).</summary>
    ExclamationMark,
    /// <summary>둥근 바탕 위에 올리는 물음표.</summary>
    QuestionMark,
    /// <summary>둥근 바탕·네모 테 안에 올리는 "i".</summary>
    InfoMark,
    /// <summary>그림이 든 책(AI 참고 자료).</summary>
    BookImage,
    /// <summary>열린 폴더(폴더 열기).</summary>
    FolderOpen,
    /// <summary>그림(사진 틀 + 산).</summary>
    Image,
    /// <summary>그림 끔(사진 틀에 사선 — 타임라인 프레임 미리보기 끔, Lucide image-off).</summary>
    ImageOff,
    /// <summary>반짝임(AI로 하기).</summary>
    Sparkles,
    /// <summary>Discord 로고(채운 도형, Simple Icons — 제보·아이디어 단추).</summary>
    Discord,
    /// <summary>지구본(홈페이지 — Lucide globe).</summary>
    Globe,
    /// <summary>커피 잔(개발자에게 커피 사주기 — Lucide coffee).</summary>
    Coffee,
    /// <summary>집(병아리 마을 가기 — Lucide house).</summary>
    House,
    /// <summary>3×3 칸 격자(AI 그림 픽셀로 정리).</summary>
    Grid3x3,
    /// <summary>잔디가 덮인 흙 블록(타임라인 타일맵 레이어 — 직접 그린 경로).</summary>
    GrassBlock,
    /// <summary>지우개(픽셀로 정리의 배경 지우기).</summary>
    Eraser,
    /// <summary>필름(GIF로 저장).</summary>
    Film,
    /// <summary>아래 화살표가 붙은 그림(그림 파일로 저장).</summary>
    ImageDown,
    /// <summary>대각선 양쪽 화살표(크게).</summary>
    Maximize2,
    /// <summary>세로·가로 둥근 사각형 겹침(캔버스 특수 비율 — Lucide ratio).</summary>
    Ratio,
    /// <summary>왕관(캔버스 피벗 대표 레이어 표시 — Lucide crown).</summary>
    Crown,
    /// <summary>가로 슬라이더 세 줄(설정).</summary>
    SlidersHorizontal,
    /// <summary>톱니바퀴(설정 — Lucide settings).</summary>
    Settings,
    /// <summary>원과 네 방향 짧은 선(과녁 — 미리보기 자리·피벗, Lucide crosshair).</summary>
    Crosshair,
    /// <summary>왼쪽으로 돌아가는 화살표(되돌리기).</summary>
    Undo2,
    /// <summary>원 안의 느낌표(경고 — Lucide circle-alert).</summary>
    CircleAlert,
    /// <summary>사슬 고리(비율 묶기 — Lucide link).</summary>
    Link,
    /// <summary>끊긴 사슬(비율 고정 꺼짐 — Lucide unlink).</summary>
    Unlink,
    /// <summary>세로로 둘로 나뉜 사각형(좌우로 나눠 열기 — Lucide columns-2).</summary>
    Columns2,
    /// <summary>원 안의 "i"(설명 — Lucide info).</summary>
    Info,
    /// <summary>시계(애니메이션 길이·초당 프레임 — Lucide clock).</summary>
    Clock,
    /// <summary>가로로 긴 타원(도형 도구 — 직접 그린 경로).</summary>
    Oval,
    /// <summary>위가 뾰족한 이등변 삼각형(도형 도구 — 직접 그린 경로).</summary>
    TriangleTall,
    /// <summary>정오각형(도형 도구 정다각형 — 직접 그린 경로).</summary>
    Pentagon,
    /// <summary>안에서 밖으로 감기는 나선(도형 도구 달팽이 — 직접 그린 경로).</summary>
    Spiral,
    /// <summary>원기둥(도형 도구 — 직접 그린 경로).</summary>
    Cylinder,
    /// <summary>등각 정육면체(도형 도구 주사위 — 직접 그린 경로).</summary>
    Cube,
    /// <summary>적도선이 있는 구(픽셀로 3D 만들기 3D 도형 — 직접 그린 경로).</summary>
    Sphere,
    /// <summary>바닥이 평평한 반구(3D 도형 — 직접 그린 경로).</summary>
    Hemisphere,
    /// <summary>원뿔(3D 도형 — 직접 그린 경로).</summary>
    Cone,
    /// <summary>각뿔(3D 도형 — 직접 그린 경로).</summary>
    Pyramid,
    /// <summary>도넛(3D 도형 — 직접 그린 경로).</summary>
    Torus,
    /// <summary>육각기둥(3D 도형 각기둥 — 직접 그린 경로).</summary>
    Prism,
    /// <summary>정이십면체(3D 도형 정다면체 — 직접 그린 경로).</summary>
    Polyhedron,
    /// <summary>세운 캡슐(3D 도형 — 직접 그린 경로).</summary>
    Capsule,
    /// <summary>속이 빈 원기둥(3D 도형 파이프 — 직접 그린 경로).</summary>
    Pipe,
    /// <summary>대각선 직선(도형 도구 선 — 직접 그린 경로).</summary>
    LineDiagonal,
    /// <summary>위로 휜 곡선(도형 도구 곡선 — 직접 그린 경로).</summary>
    Curve,
    /// <summary>열린 원호(계산 중 — Lucide loader-circle, 돌려 그린다).</summary>
    LoaderCircle,
    /// <summary>상자(에셋 패키지 — Lucide package).</summary>
    Package,
    /// <summary>위 화살표와 받침(내보내기 — Lucide upload).</summary>
    Upload,
    /// <summary>꺾쇠 두 개(스크립트 효과 — Lucide code).</summary>
    Code,
    /// <summary>펼친 책(효과 만들기 규칙 — Lucide book-open).</summary>
    BookOpen,
    /// <summary>학사모(튜토리얼 — Lucide graduation-cap).</summary>
    GraduationCap,
    /// <summary>누르는 화살표 커서(직접 해 보기 — Lucide mouse-pointer-click).</summary>
    MousePointerClick,
    /// <summary>문으로 들어가는 화살표(로그인 — Lucide log-in).</summary>
    LogIn,
    /// <summary>문에서 나가는 화살표(로그아웃 — Lucide log-out).</summary>
    LogOut,
    /// <summary>원 안의 사람(계정 — Lucide circle-user).</summary>
    CircleUser,
    /// <summary>사람과 더하기(다른 계정 추가 — Lucide user-plus).</summary>
    UserPlus,
    /// <summary>글자 두 개와 화살표(효과 이름 번역 — Lucide languages).</summary>
    Languages,
    /// <summary>차양 달린 가게(에셋 상점 — Lucide store).</summary>
    Store,
    /// <summary>굵은 B(글씨 굵게 — Lucide bold).</summary>
    Bold,
    /// <summary>기운 I(글씨 기울임 — Lucide italic).</summary>
    Italic,
    /// <summary>왼쪽에 맞춘 세 줄(글씨 왼쪽 맞춤 — Lucide align-left).</summary>
    AlignLeft,
    /// <summary>가운데에 맞춘 세 줄(글씨 가운데 맞춤 — Lucide align-center).</summary>
    AlignCenter,
    /// <summary>오른쪽에 맞춘 세 줄(글씨 오른쪽 맞춤 — Lucide align-right).</summary>
    AlignRight,
    /// <summary>GitHub 로고(채운 도형, Simple Icons — 로그인 단추).</summary>
    GitHub,
    /// <summary>Google 로고(채운 도형, Simple Icons — 로그인 단추).</summary>
    Google,
    /// <summary>스포이드(색 고르기 팝업의 그림에서 집기 — Lucide pipette).</summary>
    Pipette,
    /// <summary>모니터(색 고르기 팝업의 화면에서 집기 — Lucide monitor).</summary>
    Monitor,
    /// <summary>플러그(외부 AI 연결 — Lucide plug).</summary>
    Plug,
    /// <summary>시계 방향 회전 화살표(Lucide rotate-cw).</summary>
    RotateCw,
    /// <summary>엇갈린 두 화살표(무작위 — Lucide shuffle).</summary>
    Shuffle,
    /// <summary>붓(원본 외곽선 칠하기 — Lucide brush).</summary>
    Brush,
    /// <summary>네모 말풍선(그림 표시 창의 댓글 — Lucide message-square).</summary>
    MessageSquare,
    /// <summary>셔츠(스킨 — 그림 갈아입히기, Lucide shirt).</summary>
    Shirt,
    /// <summary>글자 T(그림판 글자 도구 — Lucide type).</summary>
    Type,
    /// <summary>페인트 통(채우기 도구 — Lucide paint-bucket).</summary>
    PaintBucket,
    /// <summary>다시 실행(Lucide redo-2).</summary>
    Redo2,
    /// <summary>위에 제목 줄이 있는 창(본 창에 넣기 — Lucide app-window).</summary>
    AppWindow,
    /// <summary>막대 앞 왼쪽 삼각형(처음 프레임으로 — Lucide skip-back).</summary>
    SkipBack,
    /// <summary>오른쪽 삼각형 뒤 막대(끝 프레임으로 — Lucide skip-forward).</summary>
    SkipForward,
    /// <summary>돌아가는 두 화살표(반복 재생 — Lucide repeat).</summary>
    Repeat,
    /// <summary>축과 그 위 곡선(값 그래프 보기 — Lucide chart-spline).</summary>
    ChartSpline,
    /// <summary>왼쪽에 세로 칸이 있는 네모(옆 칸 접기·펴기 — Lucide panel-left).</summary>
    PanelLeft,
    /// <summary>물감 팔레트(팔레트 칸 접기·펴기 — Lucide palette).</summary>
    Palette,
    /// <summary>로봇 얼굴(AI 채팅 단추 — Lucide bot).</summary>
    Bot,
    /// <summary>네 방향 화살표(3D 오브젝트 옮기기 도구 — Lucide move).</summary>
    Move,
    /// <summary>두 축을 도는 화살표(3D 오브젝트 돌리기 도구 — Lucide rotate-3d).</summary>
    Rotate3d,
    /// <summary>모서리 두 점을 잇는 축(3D 오브젝트 크기 도구 — Lucide scale-3d).</summary>
    Scale3d,
    /// <summary>불꽃(VFX 작업 화면 탭 — Lucide flame).</summary>
    Flame,
    /// <summary>겹친 두 원(레이어 블렌드 모드 표시 — Lucide blend).</summary>
    Blend,
    /// <summary>아래로 꺾인 화살표(아래 레이어에 클리핑 표시 — Lucide corner-left-down).</summary>
    CornerLeftDown,
    /// <summary>네모 안의 원(마스크 레이어 표시 — 직접 그린 경로).</summary>
    Mask,
    /// <summary>깃발(애니메이션 이벤트 마커 — Lucide flag).</summary>
    Flag,
    /// <summary>스피커와 소리 물결(애니메이션 소리 마커·소리 들려주기 — Lucide volume-2).</summary>
    Volume2,
    /// <summary>발자국(기본 동작 — Lucide footprints).</summary>
    Footprints,
    /// <summary>뼈(그림에 뼈 심기 — Lucide bone).</summary>
    Bone,
}

public static class VectorIcons
{
    private static readonly Dictionary<VectorIcon, Geometry[]> Cache = new();
    private static readonly Dictionary<(IBrush, double), IPen> Pens = new();

    /// <summary>원 하나의 경로(반원 두 개).</summary>
    private static string Circle(double cx, double cy, double r)
        => FormattableString.Invariant($"M{cx - r} {cy}a{r} {r} 0 1 0 {2 * r} 0a{r} {r} 0 1 0 {-2 * r} 0z");

    private static string[] Paths(VectorIcon icon) => icon switch
    {
        VectorIcon.RotateCw =>
        [
            "M21 12a9 9 0 1 1-9-9c2.52 0 4.93 1 6.74 2.74L21 8",
            "M21 3v5h-5",
        ],
        VectorIcon.Shirt =>
        [
            "M20.38 3.46 16 2a4 4 0 0 1-8 0L3.62 3.46a2 2 0 0 0-1.34 2.23l.58 3.47a1 1 0 0 0 .99.84H6v10c0 1.1.9 2 2 2h8a2 2 0 0 0 2-2V10h2.15a1 1 0 0 0 .99-.84l.58-3.47a2 2 0 0 0-1.34-2.23z",
        ],
        VectorIcon.Brush =>
        [
            "m11 10 3 3",
            "M6.5 21A3.5 3.5 0 1 0 3 17.5a2.62 2.62 0 0 1-.708 1.792A1 1 0 0 0 3 21z",
            "M9.969 17.031 21.378 5.624a1 1 0 0 0-3.002-3.002L6.967 14.031",
        ],
        VectorIcon.Shuffle =>
        [
            "M2 18h1.4c1.3 0 2.5-.6 3.3-1.7l6.1-8.6c.7-1.1 2-1.7 3.3-1.7H22",
            "M18 2l4 4-4 4",
            "M2 6h1.9c1.5 0 2.9.9 3.6 2.2",
            "M22 18h-5.9c-1.3 0-2.6-.7-3.3-1.8l-.5-.8",
            "M18 14l4 4-4 4",
        ],
        VectorIcon.Eye =>
        [
            "M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0",
            "M9 12a3 3 0 1 0 6 0a3 3 0 1 0-6 0",
        ],
        VectorIcon.EyeOff =>
        [
            "M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49",
            "M14.084 14.158a3 3 0 0 1-4.242-4.242",
            "M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143",
            "M2 2L22 22",
        ],
        VectorIcon.Lock =>
        [
            "M5 11h14a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-7a2 2 0 0 1 2-2z",
            "M7 11V7a5 5 0 0 1 10 0v4",
        ],
        VectorIcon.LockOpen =>
        [
            "M5 11h14a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-7a2 2 0 0 1 2-2z",
            "M7 11V7a5 5 0 0 1 9.9-1",
        ],
        VectorIcon.Copy =>
        [
            "M10 8h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H10a2 2 0 0 1-2-2V10a2 2 0 0 1 2-2z",
            "M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2",
        ],
        VectorIcon.Plus => ["M5 12h14", "M12 5v14"],
        VectorIcon.Minus => ["M5 12h14"],
        VectorIcon.Refresh =>
        [
            "M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8",
            "M21 3v5h-5",
            "M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16",
            "M8 16H3v5",
        ],
        VectorIcon.Layers =>
        [
            "M12.83 2.18a2 2 0 0 0-1.66 0L2.6 6.08a1 1 0 0 0 0 1.83l8.58 3.91a2 2 0 0 0 1.66 0l8.58-3.9a1 1 0 0 0 0-1.83z",
            "M2 12a1 1 0 0 0 .58.91l8.6 3.91a2 2 0 0 0 1.65 0l8.58-3.9A1 1 0 0 0 22 12",
            "M2 17a1 1 0 0 0 .58.91l8.6 3.91a2 2 0 0 0 1.65 0l8.58-3.9A1 1 0 0 0 22 17",
        ],
        VectorIcon.FilePlus =>
        [
            "M15 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V7Z",
            "M14 2v4a2 2 0 0 0 2 2h4",
            "M9 15h6",
            "M12 18v-6",
        ],
        VectorIcon.FolderPlus =>
        [
            "M20 20a2 2 0 0 0 2-2V8a2 2 0 0 0-2-2h-7.9a2 2 0 0 1-1.69-.9L9.6 3.9A2 2 0 0 0 7.93 3H4a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2Z",
            "M12 10v6",
            "M9 13h6",
        ],
        VectorIcon.Play => ["M6 3l14 9-14 9z"],
        VectorIcon.Pause =>
        [
            "M7 4h2a1 1 0 0 1 1 1v14a1 1 0 0 1-1 1H7a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1z",
            "M15 4h2a1 1 0 0 1 1 1v14a1 1 0 0 1-1 1h-2a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1z",
        ],
        VectorIcon.Dice =>
        [
            "M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z",
            "M16 8h.01", "M8 8h.01", "M8 16h.01", "M16 16h.01", "M12 12h.01",
        ],
        VectorIcon.ExternalLink => ["M15 3h6v6", "M10 14 21 3", "M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"],
        VectorIcon.Swap => ["M8 3 4 7l4 4", "M4 7h16", "m16 21 4-4-4-4", "M20 17H4"],
        VectorIcon.MoveHorizontal => ["m18 8 4 4-4 4", "M2 12h20", "m6 8-4 4 4 4"],
        VectorIcon.MoveVertical => ["M12 2v20", "m8 18 4 4 4-4", "m8 6 4-4 4 4"],
        VectorIcon.FlipLeftRight =>
        [
            "M12 14v2", "M12 20v2", "M12 2v2", "M12 8v2",
            "M20.288 16.703A1 1 0 0 0 22 16V8a1 1 0 0 0-1.712-.703l-3.99 3.991a1 1 0 0 0-.001 1.424z",
            "M3.712 16.703A1 1 0 0 1 2 16V8a1 1 0 0 1 1.712-.703l3.99 3.991a1 1 0 0 1 .001 1.424z",
        ],
        VectorIcon.FlipUpDown =>
        [
            "M10 12H8", "M16 12h-2", "M22 12h-2", "M4 12H2",
            "M7.298 20.288A1 1 0 0 0 8 22h8a1 1 0 0 0 .703-1.712l-3.991-3.99a1 1 0 0 0-1.424-.001z",
            "M7.298 3.712A1 1 0 0 1 8 2h8a1 1 0 0 1 .703 1.712l-3.991 3.99a1 1 0 0 1-1.424.001z",
        ],
        VectorIcon.Check => ["M20 6 9 17l-5-5"],
        VectorIcon.X => ["M18 6 6 18", "m6 6 12 12"],
        VectorIcon.Dot => [Circle(12, 12, 4)],
        VectorIcon.Circle => [Circle(12, 12, 10)],
        VectorIcon.CircleDot => [Circle(12, 12, 10), Circle(12, 12, 3)],
        VectorIcon.Square => ["M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z"],
        VectorIcon.Diamond =>
        [
            "M2.7 10.3a2.41 2.41 0 0 0 0 3.41l7.59 7.59a2.41 2.41 0 0 0 3.41 0l7.59-7.59a2.41 2.41 0 0 0 0-3.41l-7.59-7.59a2.41 2.41 0 0 0-3.41 0Z",
        ],
        VectorIcon.Triangle => ["M13.73 4a2 2 0 0 0-3.46 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3Z"],
        VectorIcon.Grip => [Circle(9, 5, 1), Circle(9, 12, 1), Circle(9, 19, 1), Circle(15, 5, 1), Circle(15, 12, 1), Circle(15, 19, 1)],
        VectorIcon.ChevronDown => ["m6 9 6 6 6-6"],
        VectorIcon.ChevronRight => ["m9 18 6-6-6-6"],
        VectorIcon.ChevronLeft => ["m15 18-6-6 6-6"],
        VectorIcon.ChevronUp => ["m18 15-6-6-6 6"],
        VectorIcon.Menu => ["M4 6h16", "M4 12h16", "M4 18h16"],
        VectorIcon.Search => ["M3 11a8 8 0 1 0 16 0a8 8 0 1 0-16 0", "m21 21-4.3-4.3"],
        VectorIcon.Star => ["M12 2l3.09 6.26L22 9.27l-5 4.87 1.18 6.88L12 17.77l-6.18 3.25L7 14.14 2 9.27l6.91-1.01z"],
        VectorIcon.Heart =>
        [
            "M19 14c1.49-1.46 3-3.21 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.76 0-3 .5-4.5 2-1.5-1.5-2.74-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4.05 3 5.5l7 7Z",
        ],
        VectorIcon.Download => ["M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4", "m7 10 5 5 5-5", "M12 15V3"],
        VectorIcon.Trash =>
        [
            "M3 6h18",
            "M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6",
            "M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2",
            "M10 11v6",
            "M14 11v6",
        ],
        VectorIcon.Pencil =>
        [
            "M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497z",
            "m15 5 4 4",
        ],
        VectorIcon.Save =>
        [
            "M15.2 3a2 2 0 0 1 1.4.6l3.8 3.8a2 2 0 0 1 .6 1.4V19a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z",
            "M17 21v-7a1 1 0 0 0-1-1H8a1 1 0 0 0-1 1v7",
            "M7 3v4a1 1 0 0 0 1 1h7",
        ],
        VectorIcon.ArrowUpLeft => ["M7 17V7h10", "M17 17 7 7"],
        VectorIcon.ArrowUp => ["m5 12 7-7 7 7", "M12 19V5"],
        VectorIcon.ArrowUpRight => ["M7 7h10v10", "M7 17 17 7"],
        VectorIcon.ArrowLeft => ["m12 19-7-7 7-7", "M19 12H5"],
        VectorIcon.ArrowRight => ["M5 12h14", "m12 5 7 7-7 7"],
        VectorIcon.ArrowDownLeft => ["M17 7 7 17", "M17 17H7V7"],
        VectorIcon.ArrowDown => ["M12 5v14", "m19 12-7 7-7-7"],
        VectorIcon.ArrowDownRight => ["m7 7 10 10", "M17 7v10H7"],
        VectorIcon.CornerDownRight => ["m15 10 5 5-5 5", "M4 4v7a4 4 0 0 0 4 4h12"],
        VectorIcon.CornerDownLeft => ["m9 10-5 5 5 5", "M20 4v7a4 4 0 0 1-4 4H4"],
        VectorIcon.ExclamationMark => ["M12 4v10", "M12 19.5h.01"],
        VectorIcon.QuestionMark => ["M8 8.5a4 4 0 1 1 5.5 3.7c-.9.4-1.5 1.2-1.5 2.2v.6", "M12 19.5h.01"],
        VectorIcon.InfoMark => ["M12 10.5v9", "M12 4.5h.01"],
        VectorIcon.BookImage =>
        [
            "m20 13.7-2.1-2.1a2 2 0 0 0-2.8 0L9.7 17",
            "M4 19.5v-15A2.5 2.5 0 0 1 6.5 2H19a1 1 0 0 1 1 1v18a1 1 0 0 1-1 1H6.5a1 1 0 0 1 0-5H20",
            Circle(10, 8, 2),
        ],
        VectorIcon.FolderOpen =>
            ["m6 14 1.5-2.9A2 2 0 0 1 9.24 10H20a2 2 0 0 1 1.94 2.5l-1.54 6a2 2 0 0 1-1.95 1.5H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h3.9a2 2 0 0 1 1.69.9l.81 1.2a2 2 0 0 0 1.67.9H18a2 2 0 0 1 2 2v2"],
        VectorIcon.Image =>
        [
            "M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z",
            Circle(9, 9, 2),
            "m21 15-3.086-3.086a2 2 0 0 0-2.828 0L6 21",
        ],
        VectorIcon.ImageOff =>
        [
            "M2 2l20 20",
            "M10.41 10.41a2 2 0 1 1-2.83-2.83",
            "M13.5 13.5L6 21",
            "M18 12l3 3",
            "M3.59 3.59A1.99 1.99 0 0 0 3 5v14a2 2 0 0 0 2 2h14c.55 0 1.052-.22 1.41-.59",
            "M21 15V5a2 2 0 0 0-2-2H9",
        ],
        VectorIcon.Sparkles =>
        [
            "M9.937 15.5A2 2 0 0 0 8.5 14.063l-6.135-1.582a.5.5 0 0 1 0-.962L8.5 9.936A2 2 0 0 0 9.937 8.5l1.582-6.135a.5.5 0 0 1 .963 0L14.063 8.5A2 2 0 0 0 15.5 9.937l6.135 1.581a.5.5 0 0 1 0 .964L15.5 14.063a2 2 0 0 0-1.437 1.437l-1.582 6.135a.5.5 0 0 1-.963 0z",
            "M20 3v4", "M22 5h-4", "M4 17v2", "M5 18H3",
        ],
        VectorIcon.GraduationCap =>
        [
            "M21.42 10.922a1 1 0 0 0-.019-1.838L12.83 5.18a2 2 0 0 0-1.66 0L2.6 9.08a1 1 0 0 0 0 1.832l8.57 3.908a2 2 0 0 0 1.66 0z",
            "M22 10v6",
            "M6 12.5V16a6 3 0 0 0 12 0v-3.5",
        ],
        VectorIcon.MousePointerClick =>
        [
            "M14 4.1 12 6", "m5.1 8-2.9-.8", "m6 12-1.9 2", "M7.2 2.2 8 5.1",
            "M9.037 9.69a.498.498 0 0 1 .653-.653l11 4.5a.5.5 0 0 1-.074.949l-4.349 1.041a1 1 0 0 0-.74.739l-1.04 4.35a.5.5 0 0 1-.95.074z",
        ],
        VectorIcon.Discord =>
        [
            "M20.317 4.3698a19.7913 19.7913 0 00-4.8851-1.5152.0741.0741 0 00-.0785.0371c-.211.3753-.4447.8648-.6083 1.2495-1.8447-.2762-3.68-.2762-5.4868 0-.1636-.3933-.4058-.8742-.6177-1.2495a.077.077 0 00-.0785-.037 19.7363 19.7363 0 00-4.8852 1.515.0699.0699 0 00-.0321.0277C.5334 9.0458-.319 13.5799.0992 18.0578a.0824.0824 0 00.0312.0561c2.0528 1.5076 4.0413 2.4228 5.9929 3.0294a.0777.0777 0 00.0842-.0276c.4616-.6304.8731-1.2952 1.226-1.9942a.076.076 0 00-.0416-.1057c-.6528-.2476-1.2743-.5495-1.8722-.8923a.077.077 0 01-.0076-.1277c.1258-.0943.2517-.1923.3718-.2914a.0743.0743 0 01.0776-.0105c3.9278 1.7933 8.18 1.7933 12.0614 0a.0739.0739 0 01.0785.0095c.1202.099.246.1981.3728.2924a.077.077 0 01-.0066.1276 12.2986 12.2986 0 01-1.873.8914.0766.0766 0 00-.0407.1067c.3604.698.7719 1.3628 1.225 1.9932a.076.076 0 00.0842.0286c1.961-.6067 3.9495-1.5219 6.0023-3.0294a.077.077 0 00.0313-.0552c.5004-5.177-.8382-9.6739-3.5485-13.6604a.061.061 0 00-.0312-.0286zM8.02 15.3312c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9555-2.4189 2.157-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.9555 2.4189-2.1569 2.4189zm7.9748 0c-1.1825 0-2.1569-1.0857-2.1569-2.419 0-1.3332.9554-2.4189 2.1569-2.4189 1.2108 0 2.1757 1.0952 2.1568 2.419 0 1.3332-.946 2.4189-2.1568 2.4189Z",
        ],
        VectorIcon.Globe => [Circle(12, 12, 10), "M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20", "M2 12h20"],
        VectorIcon.Coffee =>
        [
            "M10 2v2",
            "M14 2v2",
            "M16 8a1 1 0 0 1 1 1v8a4 4 0 0 1-4 4H7a4 4 0 0 1-4-4V9a1 1 0 0 1 1-1h14a4 4 0 1 1 0 8h-1",
            "M6 2v2",
        ],
        VectorIcon.House =>
        [
            "M15 21v-8a1 1 0 0 0-1-1h-4a1 1 0 0 0-1 1v8",
            "M3 10a2 2 0 0 1 .709-1.528l7-5.999a2 2 0 0 1 2.582 0l7 5.999A2 2 0 0 1 21 10v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z",
        ],
        VectorIcon.Grid3x3 =>
        [
            "M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z",
            "M3 9h18", "M3 15h18", "M9 3v18", "M15 3v18",
        ],
        VectorIcon.GrassBlock =>
        [
            "M3 9h18v12H3z",
            "M3 9l2-4 2 4 3-5 2 5 3-4 2 4 2-3 2 3",
            "M7 13h2", "M15 14h2", "M11 18h2",
        ],
        VectorIcon.Eraser =>
        [
            "M21 21H8a2 2 0 0 1-1.42-.587l-3.994-3.999a2 2 0 0 1 0-2.828l10-10a2 2 0 0 1 2.828 0l5.999 6a2 2 0 0 1 0 2.828L12.834 21",
            "m5.082 11.09 8.828 8.828",
        ],
        VectorIcon.Film =>
        [
            "M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z",
            "M7 3v18", "M3 7.5h4", "M3 12h18", "M3 16.5h4", "M17 3v18", "M17 7.5h4", "M17 16.5h4",
        ],
        VectorIcon.ImageDown =>
        [
            "M10.3 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v10l-3.1-3.1a2 2 0 0 0-2.814.014L6 21",
            "m14 19 3 3v-5.5",
            "m17 22 3-3",
            Circle(9, 9, 2),
        ],
        VectorIcon.Maximize2 => ["M15 3h6v6", "m21 3-7 7", "m3 21 7-7", "M9 21H3v-6"],
        VectorIcon.Ratio =>
        [
            "M8 2h8a2 2 0 0 1 2 2v16a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2z",
            "M4 6h16a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2z",
        ],
        VectorIcon.Crown =>
        [
            "M11.562 3.266a.5.5 0 0 1 .876 0L15.39 8.87a1 1 0 0 0 1.516.294L21.183 5.5a.5.5 0 0 1 .798.519l-2.834 10.246a1 1 0 0 1-.956.734H5.81a1 1 0 0 1-.957-.734L2.02 6.02a.5.5 0 0 1 .798-.519l4.276 3.664a1 1 0 0 0 1.516-.294z",
            "M5 21h14",
        ],
        VectorIcon.Settings =>
        [
            "M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z",
            Circle(12, 12, 3),
        ],
        VectorIcon.Crosshair => [Circle(12, 12, 10), "M22 12h-4", "M6 12H2", "M12 6V2", "M12 22v-4"],
        VectorIcon.SlidersHorizontal =>
        [
            "M21 4h-7", "M10 4H3", "M21 12h-9", "M8 12H3", "M21 20h-5", "M12 20H3",
            "M14 2v4", "M8 10v4", "M16 18v4",
        ],
        VectorIcon.Undo2 => ["M9 14 4 9l5-5", "M4 9h10.5a5.5 5.5 0 0 1 5.5 5.5a5.5 5.5 0 0 1-5.5 5.5H11"],
        VectorIcon.CircleAlert => [Circle(12, 12, 10), "M12 8v4", "M12 16h.01"],
        VectorIcon.Link => ["M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71", "M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71"],
        VectorIcon.Unlink =>
        [
            "m18.84 12.25 1.72-1.71h-.02a5.004 5.004 0 0 0-.12-7.07 5.006 5.006 0 0 0-6.95 0l-1.72 1.71",
            "m5.17 11.75-1.71 1.71a5.004 5.004 0 0 0 .12 7.07 5.006 5.006 0 0 0 6.95 0l1.71-1.71",
            "M8 2v3", "M2 8h3", "M16 19v3", "M19 16h3",
        ],
        VectorIcon.Columns2 => ["M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z", "M12 3v18"],
        VectorIcon.Info => [Circle(12, 12, 10), "M12 16v-4", "M12 8h.01"],
        VectorIcon.Clock => [Circle(12, 12, 10), "M12 6v6l4 2"],
        VectorIcon.Oval => ["M2 12a10 7 0 1 0 20 0a10 7 0 1 0-20 0z"],
        VectorIcon.TriangleTall => ["M12 2 19 22H5Z"],
        VectorIcon.Pentagon => ["M12 2.5 21.51 9.41 17.88 20.59H6.12L2.49 9.41Z"],
        VectorIcon.Spiral => ["M10.5 12a1.5 1.5 0 0 1 3 0a3 3 0 0 1-6 0a4.5 4.5 0 0 1 9 0a6 6 0 0 1-12 0a7.5 7.5 0 0 1 15 0"],
        VectorIcon.Cylinder => ["M4 6a8 3 0 1 0 16 0a8 3 0 1 0-16 0z", "M4 6v12a8 3 0 0 0 16 0V6"],
        VectorIcon.Cube => ["M12 2 21 7v10l-9 5-9-5V7Z", "m3 7 9 5 9-5", "M12 12v10"],
        VectorIcon.Sphere => [Circle(12, 12, 9), "M3 12a9 3.5 0 0 0 18 0"],
        VectorIcon.Hemisphere => ["M3 16a9 9 0 0 1 18 0", "M3 16a9 3 0 1 0 18 0a9 3 0 1 0-18 0z"],
        VectorIcon.Cone => ["M3 18 12 3l9 15", "M3 18a9 3 0 0 0 18 0"],
        VectorIcon.Pyramid => ["M12 3 3 17l9 4 9-4Z", "M12 3v18"],
        VectorIcon.Torus => ["M2 12a10 6 0 1 0 20 0a10 6 0 1 0-20 0z", "M7.5 11.5a5 2 0 0 0 9 0", "M9 12.4a3.5 1.5 0 0 1 6 0"],
        VectorIcon.Prism => ["M5 6 8.5 3.8h7L19 6l-3.5 2.2h-7Z", "M5 6v12l3.5 2.2h7L19 18V6", "M8.5 8.2v12", "M15.5 8.2v12"],
        VectorIcon.Polyhedron => ["M12 2l8.66 5v10L12 22l-8.66-5V7Z", "M3.34 7 7 9l5-7 5 7 3.66-2", "M3.34 17 7 9h10l3.66 8", "M3.34 17 12 17.5l8.66-.5", "M7 9l5 8.5L17 9", "M12 17.5V22"],
        VectorIcon.Capsule => ["M7 7a5 5 0 0 1 10 0v10a5 5 0 0 1-10 0Z", "M7 12a5 1.8 0 0 0 10 0"],
        VectorIcon.Pipe => ["M4 6a8 3 0 1 0 16 0a8 3 0 1 0-16 0z", "M8 6a4 1.5 0 1 0 8 0a4 1.5 0 1 0-8 0z", "M4 6v12a8 3 0 0 0 16 0V6"],
        VectorIcon.LineDiagonal => ["M4 20 20 4"],
        VectorIcon.Curve => ["M3 19Q12 1 21 19"],
        VectorIcon.LoaderCircle => ["M21 12a9 9 0 1 1-6.219-8.56"],
        VectorIcon.Package =>
        [
            "M11 21.73a2 2 0 0 0 2 0l7-4A2 2 0 0 0 21 16V8a2 2 0 0 0-1-1.73l-7-4a2 2 0 0 0-2 0l-7 4A2 2 0 0 0 3 8v8a2 2 0 0 0 1 1.73z",
            "M12 22V12",
            "m3.3 7 7.703 4.734a2 2 0 0 0 1.994 0L20.7 7",
            "m7.5 4.27 9 5.15",
        ],
        VectorIcon.Upload => ["M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4", "m17 8-5-5-5 5", "M12 3v12"],
        VectorIcon.Code => ["m16 18 6-6-6-6", "m8 6-6 6 6 6"],
        VectorIcon.BookOpen =>
        [
            "M12 7v14",
            "M3 18a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h5a4 4 0 0 1 4 4 4 4 0 0 1 4-4h5a1 1 0 0 1 1 1v13a1 1 0 0 1-1 1h-6a3 3 0 0 0-3 3 3 3 0 0 0-3-3z",
        ],
        VectorIcon.LogIn => ["m10 17 5-5-5-5", "M15 12H3", "M15 3h4a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2h-4"],
        VectorIcon.LogOut => ["m16 17 5-5-5-5", "M21 12H9", "M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"],
        VectorIcon.CircleUser => [Circle(12, 12, 10), Circle(12, 10, 3), "M7 20.662V19a2 2 0 0 1 2-2h6a2 2 0 0 1 2 2v1.662"],
        VectorIcon.UserPlus => ["M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2", Circle(9, 7, 4), "M19 8v6", "M22 11h-6"],
        VectorIcon.Languages => ["m5 8 6 6", "m4 14 6-6 2-3", "M2 5h12", "M7 2h1", "m22 22-5-10-5 10", "M14 18h6"],
        VectorIcon.Store =>
        [
            "M15 21v-5a1 1 0 0 0-1-1h-4a1 1 0 0 0-1 1v5",
            "M17.774 10.31a1.12 1.12 0 0 0-1.549 0 2.5 2.5 0 0 1-3.451 0 1.12 1.12 0 0 0-1.548 0 2.5 2.5 0 0 1-3.452 0 1.12 1.12 0 0 0-1.549 0 2.5 2.5 0 0 1-3.77-3.248l2.889-4.184A2 2 0 0 1 7 2h10a2 2 0 0 1 1.653.873l2.895 4.192a2.5 2.5 0 0 1-3.774 3.244",
            "M4 10.95V19a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-8.05",
        ],
        VectorIcon.Bold => ["M6 12h9a4 4 0 0 1 0 8H7a1 1 0 0 1-1-1V5a1 1 0 0 1 1-1h7a4 4 0 0 1 0 8"],
        VectorIcon.Italic => ["M19 4h-9", "M14 20H5", "M15 4 9 20"],
        VectorIcon.AlignLeft => ["M21 6H3", "M15 12H3", "M17 18H3"],
        VectorIcon.AlignCenter => ["M21 6H3", "M17 12H7", "M19 18H5"],
        VectorIcon.AlignRight => ["M21 6H3", "M21 12H9", "M21 18H7"],
        VectorIcon.GitHub =>
        [
            "M12 .297c-6.63 0-12 5.373-12 12 0 5.303 3.438 9.8 8.205 11.385.6.113.82-.258.82-.577 0-.285-.01-1.04-.015-2.04-3.338.724-4.042-1.61-4.042-1.61C4.422 18.07 3.633 17.7 3.633 17.7c-1.087-.744.084-.729.084-.729 1.205.084 1.838 1.236 1.838 1.236 1.07 1.835 2.809 1.305 3.495.998.108-.776.417-1.305.76-1.605-2.665-.3-5.466-1.332-5.466-5.93 0-1.31.465-2.38 1.235-3.22-.135-.303-.54-1.523.105-3.176 0 0 1.005-.322 3.3 1.23.96-.267 1.98-.399 3-.405 1.02.006 2.04.138 3 .405 2.28-1.552 3.285-1.23 3.285-1.23.645 1.653.24 2.873.12 3.176.765.84 1.23 1.91 1.23 3.22 0 4.61-2.805 5.625-5.475 5.92.42.36.81 1.096.81 2.22 0 1.606-.015 2.896-.015 3.286 0 .315.21.69.825.57C20.565 22.092 24 17.592 24 12.297c0-6.627-5.373-12-12-12",
        ],
        VectorIcon.Google =>
        [
            "M12.48 10.92v3.28h7.84c-.24 1.84-.853 3.187-1.787 4.133-1.147 1.147-2.933 2.4-6.053 2.4-4.827 0-8.6-3.893-8.6-8.72s3.773-8.72 8.6-8.72c2.6 0 4.507 1.027 5.907 2.347l2.307-2.307C18.747 1.44 16.133 0 12.48 0 5.867 0 .307 5.387.307 12s5.56 12 12.173 12c3.573 0 6.267-1.173 8.373-3.36 2.16-2.16 2.84-5.213 2.84-7.667 0-.76-.053-1.467-.173-2.053H12.48z",
        ],
        VectorIcon.Pipette =>
        [
            "m12 9-8.414 8.414A2 2 0 0 0 3 18.828v1.344a2 2 0 0 1-.586 1.414A2 2 0 0 1 3.828 21h1.344a2 2 0 0 0 1.414-.586L15 12",
            "m18 9 .4.4a1 1 0 1 1-3 3l-3.8-3.8a1 1 0 1 1 3-3l.4.4 3.4-3.4a1 1 0 1 1 3 3z",
            "m2 22 .414-.414",
        ],
        VectorIcon.Monitor => ["M4 3h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z", "M8 21h8", "M12 17v4"],
        VectorIcon.Plug => ["M12 22v-5", "M9 8V2", "M15 8V2", "M18 8v5a4 4 0 0 1-4 4h-4a4 4 0 0 1-4-4V8z"],
        VectorIcon.MessageSquare => ["M21 15a2 2 0 0 1-2 2H7l-4 4V5a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2z"],
        VectorIcon.Type => ["M4 7V4h16v3", "M9 20h6", "M12 4v16"],
        VectorIcon.PaintBucket =>
        [
            "m19 11-8-8-8.6 8.6a2 2 0 0 0 0 2.8l5.2 5.2c.8.8 2 .8 2.8 0L19 11Z",
            "m5 2 5 5",
            "M2 13h15",
            "M22 20a2 2 0 1 1-4 0c0-1.6 1.7-2.4 2-4 .3 1.6 2 2.4 2 4Z",
        ],
        VectorIcon.Redo2 => ["m15 14 5-5-5-5", "M20 9H9.5A5.5 5.5 0 0 0 4 14.5A5.5 5.5 0 0 0 9.5 20H13"],
        VectorIcon.AppWindow => ["M4 4h16a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2z", "M10 4v4", "M2 8h20", "M6 4v4"],
        VectorIcon.SkipBack => ["M19 20 9 12l10-8z", "M5 19V5"],
        VectorIcon.SkipForward => ["M5 4l10 8-10 8z", "M19 5v14"],
        VectorIcon.Repeat => ["m17 2 4 4-4 4", "M3 11v-1a4 4 0 0 1 4-4h14", "m7 22-4-4 4-4", "M21 13v1a4 4 0 0 1-4 4H3"],
        VectorIcon.ChartSpline => ["M3 3v16a2 2 0 0 0 2 2h16", "M7 16c.5-2 1.5-7 4-7 2 0 2 3 4 3 2.5 0 4.5-5 5-7"],
        VectorIcon.PanelLeft => ["M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z", "M9 3v18"],
        VectorIcon.Palette =>
        [
            "M12 22a1 1 0 0 1 0-20 10 9 0 0 1 10 9 5 5 0 0 1-5 5h-2.25a1.75 1.75 0 0 0-1.4 2.8l.3.4a1.75 1.75 0 0 1-1.4 2.8z",
            Circle(13.5, 6.5, 0.5), Circle(17.5, 10.5, 0.5), Circle(6.5, 12.5, 0.5), Circle(8.5, 7.5, 0.5),
        ],
        VectorIcon.Bot =>
        [
            "M12 8V4H8",
            "M6 8h12a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2v-8a2 2 0 0 1 2-2z",
            "M2 14h2", "M20 14h2", "M15 13v2", "M9 13v2",
        ],
        VectorIcon.Move =>
        [
            "M12 2v20", "m15 19-3 3-3-3", "m19 9 3 3-3 3", "M2 12h20", "m5 9-3 3 3 3", "m9 5 3-3 3 3",
        ],
        VectorIcon.Rotate3d =>
        [
            "M16.466 7.5C15.643 4.237 13.952 2 12 2 9.239 2 7 6.477 7 12s2.239 10 5 10c.342 0 .677-.069 1-.2",
            "m15.194 13.707 3.814 1.86-1.86 3.814",
            "M19 15.57c-1.804.885-4.274 1.43-7 1.43-5.523 0-10-2.239-10-5s4.477-5 10-5c4.838 0 8.873 1.718 9.8 4",
        ],
        VectorIcon.Scale3d =>
        [
            "M5 7v11a1 1 0 0 0 1 1h11", "M5.293 18.707 11 13", Circle(19, 19, 2), Circle(5, 5, 2),
        ],
        VectorIcon.Flame =>
        [
            "M8.5 14.5A2.5 2.5 0 0 0 11 12c0-1.38-.5-2-1-3-1.072-2.143-.224-4.054 2-6 .5 2.5 2 4.9 4 6.5 2 1.6 3 3.5 3 5.5a7 7 0 1 1-14 0c0-1.153.433-2.294 1-3a2.5 2.5 0 0 0 2.5 2.5z",
        ],
        VectorIcon.Blend => [Circle(9, 9, 7), Circle(15, 15, 7)],
        VectorIcon.CornerLeftDown => ["m14 15-5 5-5-5", "M20 4h-7a4 4 0 0 0-4 4v12"],
        VectorIcon.Mask => ["M3 5h18v14H3z", Circle(12, 12, 4)],
        VectorIcon.Flag =>
        [
            "M4 15s1-1 4-1 5 2 8 2 4-1 4-1V3s-1 1-4 1-5-2-8-2-4 1-4 1z",
            "M4 22v-7",
        ],
        VectorIcon.Volume2 =>
        [
            "M11 4.702a.705.705 0 0 0-1.203-.498L6.413 7.587A1.4 1.4 0 0 1 5.416 8H3a1 1 0 0 0-1 1v6a1 1 0 0 0 1 1h2.416a1.4 1.4 0 0 1 .997.413l3.383 3.384A.705.705 0 0 0 11 19.298z",
            "M16 9a5 5 0 0 1 0 6",
            "M19.364 18.364a9 9 0 0 0 0-12.728",
        ],
        VectorIcon.Footprints =>
        [
            "M4 16v-2.38C4 11.5 2.97 10.5 3 8c.03-2.72 1.49-6 4.5-6C9.37 2 10 3.8 10 5.5c0 3.11-2 5.66-2 8.68V16a2 2 0 1 1-4 0Z",
            "M20 20v-2.38c0-2.12 1.03-3.12 1-5.62-.03-2.72-1.49-6-4.5-6C14.63 6 14 7.8 14 9.5c0 3.11 2 5.66 2 8.68V20a2 2 0 1 0 4 0Z",
            "M16 17h4",
            "M4 13h4",
        ],
        VectorIcon.Bone =>
        [
            "M17 10c.7-.7 1.69 0 2.5 0a2.5 2.5 0 1 0 0-5 .5.5 0 0 1-.5-.5 2.5 2.5 0 1 0-5 0c0 .81.7 1.8 0 2.5l-7 7c-.7.7-1.69 0-2.5 0a2.5 2.5 0 0 0 0 5c.28 0 .5.22.5.5a2.5 2.5 0 1 0 5 0c0-.81-.7-1.8 0-2.5Z",
        ],
        _ => [],
    };

    private static Geometry[] Geometries(VectorIcon icon)
    {
        if (Cache.TryGetValue(icon, out var g)) return g;
        g = Paths(icon).Select(p => (Geometry)StreamGeometry.Parse(p)).ToArray();
        Cache[icon] = g;
        return g;
    }

    /// <summary>선 없이 채우기만 하는 로고 아이콘(선 굵기를 더하면 모양이 뭉개진다).</summary>
    private static bool Solid(VectorIcon icon) => icon is VectorIcon.Discord or VectorIcon.GitHub or VectorIcon.Google;

    /// <summary>
    /// <paramref name="area"/> 가운데에 <paramref name="size"/> 크기로 아이콘을 그린다.
    /// <paramref name="filled"/>면 닫힌 도형 안을 같은 색으로 채운다(●·◆·★처럼). 로고 아이콘은 늘 채우기만 한다.
    /// </summary>
    public static void Draw(DrawingContext g, VectorIcon icon, Rect area, double size, IBrush brush, double strokeWidth = 2, bool filled = false)
    {
        double scale = size / 24.0;
        double x = Math.Round(area.X + (area.Width - size) / 2), y = Math.Round(area.Y + (area.Height - size) / 2);
        using (g.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y)))
        {
            bool solid = Solid(icon);
            var pen = solid ? null : Pen(brush, strokeWidth);
            foreach (var geo in Geometries(icon))
                g.DrawGeometry(filled || solid ? brush : null, pen, geo);
        }
    }

    /// <summary>둥근 끝 펜. 바뀌지 않는 붓만 모아 둔다(테마·전환이 만드는 붓은 매번 새로).</summary>
    private static IPen Pen(IBrush brush, double strokeWidth)
    {
        if (brush is not IImmutableBrush) return new Pen(brush, strokeWidth) { LineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        if (!Pens.TryGetValue((brush, strokeWidth), out var pen))
            Pens[(brush, strokeWidth)] = pen = new Pen(brush, strokeWidth) { LineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }.ToImmutable();
        return pen;
    }
}

/// <summary>
/// 선 아이콘 하나를 크기에 맞춰 그리는 컨트롤. 붓을 주지 않으면 글자색(<see cref="Avalonia.Controls.Documents.TextElement.ForegroundProperty"/>)을
/// 물려받아, 단추 안에서는 단추 글자처럼 꺼짐·올림 색을 따른다.
/// </summary>
public class IconView : Control
{
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        Avalonia.Controls.Documents.TextElement.ForegroundProperty.AddOwner<IconView>();

    public static readonly StyledProperty<VectorIcon> IconProperty =
        AvaloniaProperty.Register<IconView, VectorIcon>(nameof(Icon));

    static IconView() => AffectsRender<IconView>(ForegroundProperty, IconProperty);

    private readonly double _strokeWidth;

    public IconView(VectorIcon icon, IBrush? brush = null, double strokeWidth = 2.2)
    {
        Icon = icon;
        if (brush is not null) Foreground = brush;
        _strokeWidth = strokeWidth;
    }

    public VectorIcon Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>닫힌 도형 안을 채운다(●·◆·★ 모양).</summary>
    public bool Filled { get; init; }

    public override void Render(DrawingContext g)
    {
        // 투명 바탕: 글자처럼 칸 전체가 마우스(풍선 도움말)를 받게
        g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        VectorIcons.Draw(g, Icon, new Rect(Bounds.Size), Math.Min(Bounds.Width, Bounds.Height), Foreground ?? AppTheme.TextBrush, _strokeWidth, Filled);
    }
}
