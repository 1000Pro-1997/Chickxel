using Avalonia.Platform;

namespace Chickxel.App;

/// <summary>
/// 도구 막대용 16×16 단색 점 그림 아이콘(<c>Assets/Tools/*.png</c>, Chickxel로 직접 고칠 수 있음).
/// 도구 막대에는 2배(<see cref="Size"/>), 메뉴에는 1배로 최근접 보간해 그린다.
/// </summary>
public static class Icons
{
    /// <summary>도구 막대에 그리는 크기(16px 그림의 2배).</summary>
    public const int Size = 32;

    private static readonly Dictionary<ToolKind, string> Files = new()
    {
        [ToolKind.Pencil] = "pencil",
        [ToolKind.GradientPencil] = "gradient_pencil",
        [ToolKind.ShapePen] = "shape_pen",
        [ToolKind.CurvePen] = "curve_pen",
        [ToolKind.Eraser] = "eraser",
        [ToolKind.Fill] = "fill",
        [ToolKind.Gradient] = "gradient",
        [ToolKind.Picker] = "picker",
        [ToolKind.Shape] = "shape",
        [ToolKind.Select] = "select",
        [ToolKind.EllipseSelect] = "select_ellipse",
        [ToolKind.Lasso] = "lasso",
        [ToolKind.MagicWand] = "wand",
        [ToolKind.Move] = "move",
        [ToolKind.Dodge] = "dodge",
        [ToolKind.Dither] = "dither",
        [ToolKind.ReplaceBrush] = "replace",
        [ToolKind.Pivot] = "pivot",
        [ToolKind.Slice] = "slice",
        [ToolKind.Text] = "text",
        [ToolKind.Brush] = "brush",
        [ToolKind.LassoFill] = "lasso_fill",
        [ToolKind.Smudge] = "smudge",
        [ToolKind.Region] = "region",
    };

    private static readonly Dictionary<string, Bitmap> Cache = new();

    public static Bitmap For(ToolKind tool) => Load(Files[tool]);

    /// <summary>타일 도구 막대 아이콘(<c>Assets/Tools/&lt;이름&gt;.png</c>).</summary>
    public static Bitmap ForTile(string name) => Load(name);

    /// <summary>파일 브라우저 열고 닫기 아이콘.</summary>
    public static Bitmap Folder => Load("folder");

    /// <summary>효과 목록 패널 열고 닫기 아이콘(큰 반짝임과 작은 반짝임 둘).</summary>
    public static Bitmap Effects => Load("effects");

    /// <summary>도구 막대 캔버스 크기 단추 아이콘(네모와 네 모서리로 뻗는 화살표).</summary>
    public static Bitmap CanvasSize => Load("canvas_size");

    /// <summary>도구 막대 레이어 전체 변형 단추 아이콘(겹친 레이어와 바깥으로 뻗는 화살표).</summary>
    public static Bitmap LayerSize => Load("layer_size");

    /// <summary>도구 막대 아래 저장 단추 아이콘(플로피 디스크).</summary>
    public static Bitmap Save => Load("save");

    /// <summary>도구 막대 아래 "저장한 내용으로 되돌리기" 단추 아이콘(시계 반대 방향 화살표).</summary>
    public static Bitmap Revert => Load("revert");

    /// <summary>애니메이션 돌리기 도구 아이콘(시계 방향 화살표).</summary>
    public static Bitmap AnimRotate => Load("anim_rotate");

    /// <summary>애니메이션 크기 도구 아이콘(작은 네모와 바깥으로 뻗는 화살표).</summary>
    public static Bitmap AnimScale => Load("anim_scale");

    /// <summary>애니메이션 손잡이 좌표계 글로벌 아이콘(지구본).</summary>
    public static Bitmap AnimGlobal => Load("anim_global");

    /// <summary>애니메이션 손잡이 좌표계 로컬 아이콘(상자).</summary>
    public static Bitmap AnimLocal => Load("anim_local");

    private static Bitmap Load(string name)
    {
        if (Cache.TryGetValue(name, out var bmp)) return bmp;
        using var stream = AssetLoader.Open(new Uri($"avares://Chickxel.App/Assets/Tools/{name}.png"));
        bmp = new Bitmap(stream);
        Cache[name] = bmp;
        return bmp;
    }

    private static readonly Uri AppIconUri = new("avares://Chickxel.App/Assets/AppIcon/chickxel-256.png");

    /// <summary>창 아이콘(기본 병아리를 놓은 16×16 점 그림을 16배 키운 256×256).</summary>
    public static WindowIcon AppIcon()
    {
        using var stream = AssetLoader.Open(AppIconUri);
        return new WindowIcon(stream);
    }

    private static Bitmap? _appIconBitmap;

    /// <summary>앱 아이콘 그림(알림 창 등 화면 안에 그릴 때 — 한 번 읽어 둠).</summary>
    public static Bitmap AppIconBitmap()
    {
        if (_appIconBitmap is not null) return _appIconBitmap;
        using var stream = AssetLoader.Open(AppIconUri);
        return _appIconBitmap = new Bitmap(stream);
    }

    /// <summary>앱 아이콘 PNG 바이트(macOS Dock 아이콘용).</summary>
    public static byte[] AppIconPng()
    {
        using var stream = AssetLoader.Open(AppIconUri);
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }
}
