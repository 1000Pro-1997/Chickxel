using Avalonia.Headless;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Edit;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;
using Chickxel.Core.Tiles;

namespace GuideShots;

/// <summary>도구 장(tools-*) 그림에 쓰는 도움 함수(메인 창 비공개 필드·캔버스 좌표).</summary>
internal static class ToolFileHelp
{
    public static PixelCanvas Canvas(MainForm m) => ShotKit.Get<PixelCanvas>(m, "_canvas");
    public static EditorContext Ctx(MainForm m) => ShotKit.Get<EditorContext>(m, "_ctx");
    public static ToolOptionsPanel Options(MainForm m) => ShotKit.Get<ToolOptionsPanel>(m, "_toolOptions");

    /// <summary>
    /// 메인 창을 띄운다. <paramref name="timeline"/>을 주면 타임라인 칸 높이(px)를 그만큼으로 줄여 캔버스를 키운다
    /// (캔버스 위 상태를 크게 보여 줄 때 — 열 때 화면에 맞추기가 다시 맞춘다).
    /// </summary>
    public static MainForm Open(ShotKit k, string? path = null, int? timeline = null)
    {
        if (timeline is { } h) App.Settings.BottomHeight = h;
        return k.Main(path);
    }

    /// <summary>예시 그림을 작업 폴더에 영어 이름으로 복사한다(탭·제목에 보이는 파일 이름).</summary>
    public static string Sample(ShotKit k) => k.CopySample("wolf adventurer.png");

    /// <summary>프레임 픽셀 좌표(<paramref name="px"/>, <paramref name="py"/>, 소수 = 픽셀 안 위치)의 창 좌표.</summary>
    public static Point At(MainForm m, double px, double py)
    {
        var c = Canvas(m);
        var off = ShotKit.Get<System.Drawing.Point>(c, "_offset");
        var local = new Point(off.X + px * c.Zoom, off.Y + py * c.Zoom);
        return c.TranslatePoint(local, m) ?? throw new InvalidOperationException("canvas not attached");
    }

    /// <summary>파일 브라우저 칸을 접는다(도구 막대가 창 왼쪽 끝으로).</summary>
    public static void HideFiles(ShotKit k, MainForm m)
    {
        ShotKit.Call(m, "SetFilesVisible", false, false);
        k.Settle(300);
    }

    /// <summary>도구를 고른다(메뉴 명령 — 도구 막대·도구 설정이 함께 바뀜).</summary>
    public static void Tool(ShotKit k, string command)
    {
        k.Command("도구/" + command);
        k.Settle(250);
    }

    /// <summary>도구 설정 칸에서 보이는 묶음(Border)들.</summary>
    public static Rect OptionsContent(MainForm m)
    {
        var panel = Options(m);
        var shown = ShotKit.All<Control>(panel)
            .Where(c => c.IsEffectivelyVisible && c.Bounds.Width > 0 && c.Bounds.Height > 0 && c is TextBlock or Border or CheckBox or ComboBox or NumericUpDown or Button)
            .Select(c => ShotKit.Bounds(c, m))
            .ToList();
        return shown.Aggregate((a, b) => a.Union(b));
    }

    /// <summary>도구 설정 칸 영역(창 좌표, 내용이 있는 높이까지).</summary>
    public static Rect OptionsRect(MainForm m, double pad = 8)
    {
        var panel = ShotKit.Bounds(Options(m), m);
        var content = OptionsContent(m);
        return new Rect(panel.X - pad, panel.Y - pad, panel.Width + pad * 2, content.Bottom - panel.Y + pad * 2);
    }

    /// <summary>도구 막대(폴더 단추 ~ 되돌리기 단추).</summary>
    public static Rect ToolBarRect(MainForm m)
    {
        var top = ShotKit.Get<Control>(m, "_tbFiles");
        var bottom = ShotKit.Get<Control>(m, "_tbRevert");
        return ShotKit.Bounds(top, m).Union(ShotKit.Bounds(bottom, m));
    }

    public static Rect Clamp(Rect r, TopLevel top) => r.Intersect(new Rect(0, 0, top.Bounds.Width, top.Bounds.Height));

    /// <summary>캔버스에 보이는 그림(프레임 0,0 ~ w,h)의 창 좌표 사각형.</summary>
    public static Rect SpriteRect(MainForm m)
    {
        var ctx = Ctx(m);
        return new Rect(At(m, 0, 0), At(m, ctx.CanvasWidth, ctx.CanvasHeight));
    }

    /// <summary>캔버스 컨트롤의 창 좌표 사각형.</summary>
    public static Rect CanvasRect(MainForm m) => ShotKit.Bounds(Canvas(m), m);

    /// <summary>캔버스 왼쪽 아래에 손잡이·선택 안내가 보이는 상태인지.</summary>
    public static bool HasHint(MainForm m) => Ctx(m) is var c && (c.IsTransforming || c.IsCanvasResizing || c.Selection.HasSelection);

    /// <summary><paramref name="r"/>를 캔버스 왼쪽 아래 끝까지 넓힌다(그 자리의 안내 글이 잘리지 않게).</summary>
    public static Rect WithHint(MainForm m, Rect r) => r.Union(new Rect(CanvasRect(m).BottomLeft, new Size(1, 1)).Translate(new Vector(0, -1)));

    /// <summary>캔버스 그림 둘레 + 오른쪽 도구 설정까지 한 번에(변형·캔버스 크기·9-slice처럼 둘이 함께 움직이는 모드).</summary>
    public static Rect CanvasAndOptions(MainForm m, double margin = 70)
    {
        var sprite = SpriteRect(m).Inflate(margin);
        var canvas = CanvasRect(m);
        var options = OptionsRect(m, 4);
        // 손잡이·선택 안내(캔버스 왼쪽 아래)가 보이는 동안에는 글이 잘리지 않게 캔버스 왼쪽 끝부터
        double left = HasHint(m) ? canvas.X : Math.Max(canvas.X, sprite.X);
        double top = Math.Max(canvas.Y, Math.Min(sprite.Y, options.Y));
        double bottom = Math.Max(Math.Min(canvas.Bottom, sprite.Bottom), options.Bottom);
        return new Rect(left, top, options.Right - left, bottom - top);
    }

    /// <summary>작은 PNG를 만든다: <paramref name="rows"/>의 글자마다 한 픽셀(<paramref name="palette"/>에서 색 0xAARRGGBB, 없는 글자 = 투명).</summary>
    public static string MakePng(string path, string[] rows, IReadOnlyDictionary<char, uint> palette)
    {
        int h = rows.Length, w = rows.Max(r => r.Length);
        using var bmp = new Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(w, h), new Vector(96, 96),
            Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Unpremul);
        using (var fb = bmp.Lock())
        {
            var data = new int[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    data[y * w + x] = x < rows[y].Length && palette.TryGetValue(rows[y][x], out var c) ? unchecked((int)c) : 0;
            for (int y = 0; y < h; y++)
                System.Runtime.InteropServices.Marshal.Copy(data, y * w, fb.Address + y * fb.RowBytes, w);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        bmp.Save(path);
        return path;
    }

    /// <summary>9-slice 예시용 UI 단추 그림(32×20, 둥근 테두리·윗면 밝은 줄·아랫면 그림자).</summary>
    public static string ButtonPng(string path)
    {
        const int w = 32, h = 20;
        var rows = new string[h];
        for (int y = 0; y < h; y++)
        {
            var row = new char[w];
            for (int x = 0; x < w; x++)
            {
                int dx = Math.Min(x, w - 1 - x), dy = Math.Min(y, h - 1 - y);
                bool top = y < h / 2;
                row[x] = (dx, dy) switch
                {
                    _ when dx + dy < 2 => '.',
                    _ when dx == 0 || dy == 0 || dx + dy == 2 => 'o',
                    _ when top && (dy == 1 || dx + dy == 3) => 'h',
                    _ when !top && (dy == 1 || dy == 2 || dx + dy <= 4) => 's',
                    _ => 'f',
                };
            }
            rows[y] = new string(row);
        }
        return MakePng(path, rows, new Dictionary<char, uint>
        {
            ['o'] = 0xFF1D2B53,
            ['h'] = 0xFF83E5FF,
            ['f'] = 0xFF29ADFF,
            ['s'] = 0xFF065AB5,
        });
    }

    /// <summary>끌어 놓기 예시용 작은 그림(빨간 하트 11×10).</summary>
    public static string HeartPng(string path) => MakePng(path,
    [
        ".ooo...ooo.",
        "orrro.orrro",
        "orwrrorrrro",
        "orrrrrrrrro",
        "orrrrrrrrro",
        ".orrrrrrro.",
        "..orrrrro..",
        "...orrro...",
        "....oro....",
        ".....o.....",
    ], new Dictionary<char, uint>
    {
        ['o'] = 0xFF3B1726,
        ['r'] = 0xFFE43B44,
        ['w'] = 0xFFFFD6D6,
    });
}

internal static class ToolsShots
{
    // TimelinePanel.TimelineGrid 배치(이름 칸 폭, 태그 띠·머리글 높이, 셀 크기).
    private const int NameW = 270, TagH = 20, HeadH = 30, CellH = 36, CellW = 42;

    private static List<ToolSlotButton> Slots(MainForm m) => ShotKit.Get<List<ToolSlotButton>>(m, "_toolSlots");

    private static Rect R(MainForm m, Control c) => ShotKit.Bounds(c, m);

    private static Rect Union(params Rect[] rects) => rects.Aggregate((a, b) => a.Union(b));

    /// <summary>도구 설정 칸의 비공개 컨트롤(변형·캔버스 크기 칸 것은 그 모드 객체 안에서 찾음 — _tf…·_cr…).</summary>
    private static T Opt<T>(MainForm m, string field) where T : Control
    {
        object owner = ToolFileHelp.Options(m);
        if (field.StartsWith("_tf", StringComparison.Ordinal)) owner = ShotKit.Get<object>(owner, "_transform");
        else if (field.StartsWith("_cr", StringComparison.Ordinal)) owner = ShotKit.Get<object>(owner, "_canvasResize");
        return ShotKit.Get<T>(owner, field);
    }

    /// <summary>컨트롤이 든 한 줄(이름표 + 칸)의 사각형.</summary>
    private static Rect Row(MainForm m, Control c) => R(m, (Control)c.Parent!);

    /// <summary>줄 끝까지 늘어난 TextBlock을 글자 폭에 맞춘 사각형.</summary>
    private static Rect TextRect(MainForm m, TextBlock t)
    {
        var b = R(m, t);
        return new Rect(b.X, b.Y, Math.Min(b.Width, t.DesiredSize.Width), b.Height);
    }

    /// <summary>줄 끝까지 늘어난 컨트롤을 내용 폭(원하는 크기)에 맞춘 사각형.</summary>
    private static Rect Fit(MainForm m, Control c)
    {
        var b = R(m, c);
        return new Rect(b.X, b.Y, Math.Min(b.Width, c.DesiredSize.Width), b.Height);
    }

    /// <summary>캔버스 픽셀 사각형의 창 좌표.</summary>
    private static Rect Px(MainForm m, double x, double y, double w, double h)
        => new(ToolFileHelp.At(m, x, y), ToolFileHelp.At(m, x + w, y + h));

    /// <summary>점 둘레 사각형(반 폭 <paramref name="r"/>): 왼쪽 위 번호 동그라미가 점을 가리지 않을 만큼 넉넉하게.</summary>
    private static Rect Around(Point p, double r = 16) => new(p.X - r, p.Y - r, r * 2, r * 2);

    /// <summary>
    /// 번호 동그라미가 첫 글자·확인란을 가리지 않게 왼쪽으로 <paramref name="left"/>만큼 늘리고,
    /// 붙어 있는 줄끼리 빨간 테두리가 겹치지 않게 위아래를 <paramref name="dy"/>씩 줄인다.
    /// </summary>
    private static Rect Lead(Rect r, double left = 12, double dy = 2) => new(r.X - left, r.Y + dy, r.Width + left, r.Height - dy * 2);

    private static Rect Lead(MainForm m, Control c, double left = 12, double dy = 2) => Lead(R(m, c), left, dy);

    /// <summary>오른쪽 독을 조금 넓혀(기본 300 → 330) 브러시 모양 단추(사각·원·마름모)가 잘리지 않게 메인 창을 연다.</summary>
    private static MainForm Open(ShotKit k, string? path = null, int? timeline = null)
    {
        App.Settings.RightWidth = 330;
        return ToolFileHelp.Open(k, path ?? ToolFileHelp.Sample(k), timeline);
    }

    /// <summary>도구 설정 칸 위(제목)부터 <paramref name="last"/> 아래까지.</summary>
    private static Rect OptionsUpTo(MainForm m, Control last, double pad = 8)
    {
        var o = ToolFileHelp.OptionsRect(m, pad);
        return new Rect(o.X, o.Y, o.Width, R(m, last).Bottom + pad + 2 - o.Y);
    }

    /// <summary>명령 id(단축키 표의 "분류/이름", 이름만도 됨)의 메뉴 항목.</summary>
    private static MenuItem CommandItem(MainForm m, string id)
        => ShotKit.Get<System.Collections.IEnumerable>(m, "_commands").Cast<object>()
            .Where(c => ShotKit.Get<ShortcutCommand>(c, "Info").Id is var cid && (cid == id || cid.EndsWith("/" + id, StringComparison.Ordinal)))
            .Select(c => ShotKit.Get<MenuItem?>(c, "Item")).First(i => i is not null)!;

    [Shot("tools-list")]
    public static void List(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "연필");
        var slots = Slots(m);
        var bar = Union([.. slots.Select(s => R(m, s))]);
        // 1: 창 전체 — 도구 막대와 도구 설정.
        k.Save(m, marks: [bar, ToolFileHelp.OptionsRect(m, 2)]);
        // 2: 도구 막대 칸마다 번호(표 순서 = 막대 순서).
        var crop = new Rect(bar.X - 46, bar.Y - 14, bar.Width + 66, bar.Height + 26);
        k.Save(m, "tools-list-2", crop: crop, marks: slots.Select(s => (Mark)Lead(m, s, 22, 5)), firstNumber: 3);
    }

    [Shot("tools-basics")]
    public static void Basics(ShotKit k)
    {
        // 창을 좁혀 기본/보조색·도구 설정과 맨 아래 상태 표시줄의 도구 안내가 한 그림에 들어오게.
        App.Settings.RightWidth = 330;
        var m = k.Main(ToolFileHelp.Sample(k), width: 1440, height: 720);
        ToolFileHelp.HideFiles(k, m);
        ToolFileHelp.Tool(k, "연필");
        var colors = ShotKit.Get<ColorPanel>(m, "_colors");
        var primary = ShotKit.Get<Control>(colors, "_primarySlot");
        var secondary = ShotKit.Get<Control>(colors, "_secondarySlot");
        var erase = Opt<CheckBox>(m, "_rightErase");
        var name = ShotKit.Get<TextBlock>(m, "_cbToolName");
        var hint = ShotKit.Get<TextBlock>(m, "_cbHint");
        k.Save(m, crop: new Rect(0, 0, m.ClientSize.Width, m.ClientSize.Height), marks: [primary, secondary, Lead(m, erase), Lead(TextRect(m, name).Union(TextRect(m, hint)), 14, 0)]);

        // 2: 편집 메뉴의 외곽선·색 바꾸기·선 정리와 뼈 심어 움직이기(한 번호)·뒤집기/회전·캔버스 크기.
        var edit = ShotKit.Find<Menu>(m).Items.OfType<MenuItem>().ElementAt(1);
        k.Click(edit, settleMs: 400);
        Rect Item(string id) => Lead(ToolFileShotsMenus.InWindow(m, CommandItem(m, id)), 12, 4);
        var menu = ToolFileShotsMenus.OpenMenuRect(m) ?? new Rect(0, 0, 400, 600);
        k.Save(m, "tools-basics-2", crop: new Rect(0, 0, menu.Right + 16, menu.Bottom + 12), marks:
        [
            Item("편집/외곽선 추가(기본색)").Union(Item("편집/외곽선 추가(대각 포함)")),
            Item("편집/색 바꾸기…"),
            Item("편집/선 정리…").Union(Item("편집/뼈 심어 움직이기…")),
            Union(Item("편집/좌우 뒤집기(선택/셀)"), Item("편집/상하 뒤집기(선택/셀)"), Item("편집/90° 회전(선택/캔버스)"), Item("편집/-90° 회전(선택/캔버스)")),
            Item("편집/캔버스 크기…"),
        ], firstNumber: 5);
    }

    /// <summary>도구 묶음: ① 채우기 묶음 칸 ② 선택 묶음 칸 ③ 펼친 묶음 목록 ④ 목록의 도구(자유 선택)에 마우스를 올렸을 때 뜨는 사용 안내 풍선.</summary>
    [Shot("tools-groups")]
    public static void Groups(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "사각 선택");
        var slots = Slots(m);
        var fill = slots.First(s => s.Contains(ToolKind.Fill));
        var select = slots.First(s => s.Contains(ToolKind.Select));
        ShotKit.Call(select, "ShowGroup");
        k.Settle(400);
        var list = ToolFileShotsMenus.OpenMenuRect(m) ?? throw new InvalidOperationException("group list did not open");
        // 화면 없는 실행엔 마우스 자리가 없어 풍선 자리를 항목 오른쪽으로 정해 띄운다.
        var lasso = ToolFileShotsMenus.InOpenPopups<Button>()
            .First(b => ShotKit.All<TextBlock>(b).Any(t => t.Text == MainStrings.Tool_Lasso_Name));
        ToolTip.SetPlacement(lasso, Avalonia.Controls.PlacementMode.Right);
        ToolTip.SetHorizontalOffset(lasso, 6);
        ToolTip.SetVerticalOffset(lasso, 0);
        ToolTip.SetIsOpen(lasso, true);
        k.Settle(500);
        var tip = ToolFileShotsMenus.InOpenPopups<ToolTip>().FirstOrDefault() ?? throw new InvalidOperationException("tool tip did not open");
        var tipRect = ToolFileShotsMenus.InWindow(m, tip);
        var f = R(m, fill);
        var s = R(m, select);
        double left = f.X - 44, top = f.Y - 22;
        double right = Math.Max(list.Right, tipRect.Right) + 14;
        double bottom = Math.Max(s.Bottom, Math.Max(list.Bottom, tipRect.Bottom)) + 14;
        var crop = new Rect(left, top, right - left, bottom - top);
        k.Save(m, crop: ToolFileHelp.Clamp(crop, m), marks: [Lead(m, fill, 16, 3), Lead(m, select, 16, 3), list, tipRect.Inflate(3)]);
        ToolTip.SetIsOpen(lasso, false);
    }

    /// <summary>
    /// 브러시 설정(연필 쪽 브러시 묶음): 1 = 원 크기 7(① 모양 칸 넷 ② 미리보기 ③ 크기), 4 = 커스텀 모양(공식 별 모양 — ④ 모양 목록 ⑤ 투명도 쓰기
    /// ⑥ 모양 만들기 ⑦ 붓 모양 제작 ⑧ 모양 관리), 2 = 도형 도구(⑨ 선 두께·펜 모양), 3 = 대칭 그리기(⑩ 좌우·상하 ⑪ 피벗 기준).
    /// </summary>
    [Shot("tools-brush")]
    public static void Brush(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "연필");
        var ctx = ToolFileHelp.Ctx(m);
        ctx.BrushShape = BrushShape.Circle;
        ctx.BrushSize = 7;
        k.Settle(200);
        var brushBox = Opt<Control>(m, "_brushBox");
        k.Save(m, crop: OptionsUpTo(m, brushBox),
            marks: [Lead(m, Opt<Control>(m, "_shapes"), 4, 0), Opt<Control>(m, "_brushPreview"), Lead(Row(m, Opt<Control>(m, "_sizeNum")), 4, 0)]);

        // 4: 커스텀 모양(받은 공식 모양 중 별) — 모양 줄.
        ctx.PencilTip = StarTip();
        ctx.BrushSize = 12;
        k.Settle(300);
        var tipRow = Opt<Control>(m, "_pencilTipRow");
        Control TipButton(string text) => ShotKit.All<Button>(tipRow).First(b => ShotKit.All<TextBlock>(b).Any(t => t.Text == text));
        k.Save(m, "tools-brush-4", crop: OptionsUpTo(m, brushBox), marks:
        [
            Lead(Row(m, ShotKit.Get<Control>(tipRow, "_list")), 4, 2),
            Lead(Fit(m, ShotKit.Get<Control>(tipRow, "_alpha")), 4, 2),
            Lead(m, TipButton(UiStrings.BrushTip_Make), 4, 2),
            Lead(m, TipButton(UiStrings.BrushTip_OpenMaker), 4, 2),
            Lead(m, TipButton(UiStrings.BrushTip_Manage), 4, 2),
        ], firstNumber: 4);
        ctx.PencilTip = null;
        ctx.BrushSize = 7;
        k.Settle(200);

        // 2: 도형 도구 — 선 두께·펜 모양(같은 브러시 칸).
        ToolFileHelp.Tool(k, "도형");
        k.Save(m, "tools-brush-2", crop: OptionsUpTo(m, brushBox), marks: [brushBox], firstNumber: 9);

        // 3: 연필 — 대칭 그리기(좌우·상하·피벗 기준).
        ToolFileHelp.Tool(k, "연필");
        ctx.MirrorX = true;
        k.Settle(200);
        var mirror = Opt<Control>(m, "_mirrorBox");
        var mx = Opt<Control>(m, "_mirrorX");
        var my = Opt<Control>(m, "_mirrorY");
        k.Save(m, "tools-brush-3", crop: R(m, mirror).Inflate(new Thickness(30, 8, 8, 8)), marks:
        [
            Lead(R(m, mx).Union(R(m, my)), 4, 0), Lead(m, Opt<Control>(m, "_mirrorAtPivot"), 4, 0),
        ], firstNumber: 10);
    }

    /// <summary>받은 공식 브러시 모양 중 별(없으면 첫 모양) — 앱이 처음 실행에 넣는 모양.</summary>
    private static BrushTip StarTip()
    {
        var tips = AppAssets.Catalog.BrushTips.Where(e => e.BrushTip is not null).ToList();
        var entry = tips.FirstOrDefault(e => e.Id.Contains("star", StringComparison.OrdinalIgnoreCase)) ?? tips.FirstOrDefault()
            ?? throw new InvalidOperationException("no brush tips installed");
        return entry.BrushTip!;
    }

    /// <summary>연필 쪽 브러시 묶음(번호 없음 — 연필 쪽): 원 크기 3.</summary>
    [Shot("tools-pencil-brush")]
    public static void PencilBrush(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "연필");
        var ctx = ToolFileHelp.Ctx(m);
        ctx.BrushShape = BrushShape.Circle;
        ctx.BrushSize = 3;
        k.Settle(200);
        k.Save(m, crop: R(m, Opt<Control>(m, "_brushBox")).Inflate(new Thickness(16, 8, 8, 8)));
    }

    /// <summary>손떨림 보정 묶음(연필): ③ 세기.</summary>
    [Shot("tools-pencil-stabilizer")]
    public static void PencilStabilizer(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "연필");
        ToolFileHelp.Ctx(m).Stabilizer = 4;
        k.Settle(200);
        var box = Opt<Control>(m, "_stabilizerBox");
        k.Save(m, crop: R(m, box).Inflate(new Thickness(30, 8, 8, 8)), marks: [Lead(Row(m, Opt<Control>(m, "_stabilizer")), 14, 0)], firstNumber: 3);
    }

    /// <summary>
    /// 브러시 도구 설정(받은 기본 브러시 "가늘어지는 펜" — 받은 브러시 안내와 시작·끝 가늘게 줄이 보임):
    /// 1 = 위쪽 ① 브러시 목록 ② 브러시 관리 ③ 브러시 제작 ④ 받은 브러시 안내 ⑤ 획 미리보기 ⑥ 엔진 ⑦ 도장 ⑧ 이중 브러시,
    /// 3 = 아래쪽 ⑨ 굵기 변화 ⑩ 흔들림 ⑪ 색·불투명도 ⑫ 겹쳐 칠하기 ⑬ 입력 연결(점점 → 크기 연결 하나),
    /// 2 = 도장 묶음에서 커스텀 모양을 고른 모습(⑭ 모양 칸 ⑮ 모양 줄 ⑯ 붓 모양 제작 ⑰ 추가 모양),
    /// demo = 각도 줄의 정보박스를 연 모습(설명 글 + 움직이는 예시).
    /// </summary>
    [Shot("tools-brush-tool")]
    public static void BrushTool(ShotKit k)
    {
        App.Settings.RightWidth = 330;
        var m = k.Main(ToolFileHelp.Sample(k), height: 2600);
        var ctx = ToolFileHelp.Ctx(m);
        ctx.Tool = ToolKind.Brush;
        ctx.BrushPresetId = ctx.AllBrushes.First(p => p.Id.EndsWith("tapered-pen", StringComparison.Ordinal) || p.Name == UiStrings.Brush_DefaultTaper).Id;
        // 받은 브러시가 도구 설정을 만든 뒤에 들어오면 목록이 비어 있으므로 다시 채운다(받은 브러시 목록이 바뀌어도 BrushesChanged가 오지 않음).
        ShotKit.Call(ToolFileHelp.Options(m), "RefreshBrushList");
        k.Settle(400);
        var list = Opt<Control>(m, "_brushList");
        var presetBox = Opt<Control>(m, "_brushPresetBox");
        var manage = ShotKit.All<Button>(presetBox).First(b => ShotKit.All<TextBlock>(b).Any(t => t.Text == UiStrings.Brush_Manage));
        var make = ShotKit.All<Button>(presetBox).First(b => ShotKit.All<TextBlock>(b).Any(t => t.Text == UiStrings.Brush_Make));
        var dualBox = Opt<Control>(m, "_brushDualBox");
        k.Save(m, crop: ToolFileHelp.Clamp(OptionsUpTo(m, dualBox), m), marks:
        [
            Lead(Row(m, list), 4, 2),
            Lead(Fit(m, manage), 4, 2),
            Lead(Fit(m, make), 4, 2),
            Lead(m, Opt<Control>(m, "_brushReadOnly"), 4, 0),
            Lead(m, Opt<Control>(m, "_brushPreviewView"), 4, 2),
            Opt<Control>(m, "_brushEngineBox"),
            Opt<Control>(m, "_brushTipBox"),
            dualBox,
        ]);

        // 3: 아래쪽 묶음 — 입력 연결에 점점 → 크기 연결 하나(받은 브러시라 "이름 사본"으로 복사됨).
        ctx.EditBrushPreset(p => p with
        {
            Dynamics = new BrushList<BrushDynamic>([new BrushDynamic { Input = BrushInputKind.Fade, Target = BrushTarget.Size, Min = 0, Max = 100, Length = 80 }]),
        });
        k.Settle(500);
        var dynamicsBox = Opt<Control>(m, "_brushDynamicsBox");
        var linkBox = Opt<Control>(m, "_brushLinkBox");
        var lower = R(m, dynamicsBox).Union(R(m, linkBox));
        var options = ToolFileHelp.OptionsRect(m);
        k.Save(m, "tools-brush-tool-3", crop: ToolFileHelp.Clamp(new Rect(options.X, lower.Y - 10, options.Width, lower.Height + 20), m), marks:
        [
            dynamicsBox,
            Opt<Control>(m, "_brushJitterBox"),
            Opt<Control>(m, "_brushColorBox"),
            Opt<Control>(m, "_brushBuildUpBox"),
            linkBox,
        ], firstNumber: 9);
        ctx.EditBrushPreset(p => p with { Dynamics = new BrushList<BrushDynamic>([]) });

        // 2: 도장 묶음 — 커스텀 모양(별)과 추가 모양 줄.
        ctx.EditBrushPreset(p => p with { Tip = StarTip(), Size = 10, Spacing = 6 });
        k.Settle(400);
        var tipBox = Opt<Control>(m, "_brushTipBox");
        k.Save(m, "tools-brush-tool-2", crop: R(m, tipBox).Inflate(new Thickness(30, 8, 8, 8)), marks:
        [
            Lead(m, Opt<Control>(m, "_brushShape"), 4, 2),
            Lead(m, Opt<Control>(m, "_brushTipRow"), 4, 2),
            Lead(m, ShotKit.All<Button>(Opt<Control>(m, "_brushTipRow")).First(b => ShotKit.All<TextBlock>(b).Any(t => t.Text == UiStrings.BrushTip_OpenMaker)), 4, 2),
            Lead(m, Opt<Control>(m, "_brushExtraTipsRow"), 4, 2),
        ], firstNumber: 14);

        // demo: 둥근 모양으로 돌려 각도 줄의 정보박스를 연다(설명 글 + 0.8초마다 값이 바뀌는 예시 획).
        ctx.EditBrushPreset(p => p with { Tip = null, Shape = BrushShape.Circle, Size = 6, Spacing = 1 });
        k.Settle(400);
        var angle = Opt<Control>(m, "_brushAngle");
        Control? row = angle;
        while (row is not null && (row is not Panel p || !p.Children.OfType<InfoBadge>().Any())) row = row.Parent as Control;
        var badge = ((Panel)row!).Children.OfType<InfoBadge>().First();
        ToolTip.SetPlacement(badge, PlacementMode.BottomEdgeAlignedRight);
        ToolTip.SetVerticalOffset(badge, 6);
        ToolTip.SetIsOpen(badge, true);
        k.Settle(600);
        var tip = (Control)ToolTip.GetTip(badge)!;
        var popup = PopupRect(tip.FindAncestorOfType<ToolTip>() ?? tip, m);
        var crop = popup.Union(Lead(Row(m, angle), 8, 0)).Inflate(10);
        k.Save(m, "tools-brush-tool-demo", crop: ToolFileHelp.Clamp(crop, m));
        ToolTip.SetIsOpen(badge, false);
    }

    /// <summary>팝업(풍선) 안 컨트롤의 메인 창 좌표 사각형.</summary>
    private static Rect PopupRect(Control c, Window top)
    {
        var host = TopLevel.GetTopLevel(c)!;
        if (ReferenceEquals(host, top)) return ShotKit.Bounds(c, top);
        var r = ShotKit.Bounds(c, host);
        var impl = host.PlatformImpl!;
        var pos = (PixelPoint)impl.GetType().GetProperty("Position", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic)!.GetValue(impl)!;
        var d = pos - top.Position;
        return r.Translate(new Vector(d.X, d.Y));
    }

    /// <summary>문지르기 설정: ① 방식 ② 크기 ③ 세기(섞어 문지르기에서만).</summary>
    [Shot("tools-smudge")]
    public static void Smudge(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        var ctx = ToolFileHelp.Ctx(m);
        ctx.Tool = ToolKind.Smudge;
        ctx.SmudgeMode = SmudgeMode.Blend;
        k.Settle(300);
        k.Save(m, crop: OptionsUpTo(m, Opt<Control>(m, "_smudgeBox")), marks:
        [
            Lead(Row(m, Opt<Control>(m, "_smudgeMode")), 4, 2),
            Lead(m, (Control)Opt<Control>(m, "_smudgeSize").Parent!.Parent!, 4, 2),
            Lead(m, Opt<Control>(m, "_smudgeStrengthRow"), 4, 2),
        ]);
    }

    /// <summary>그라데이션 칠하기 효과 묶음(반복 2·더티 30%라 거울 반복·얼룩 줄이 보임): ① 모양 ② 띠·칸 ③ 더티 ④ 칠할 곳.</summary>
    [Shot("tools-gradient-effects")]
    public static void GradientEffects(ShotKit k)
    {
        App.Settings.RightWidth = 330;
        var m = k.Main(ToolFileHelp.Sample(k), height: 1500);
        var ctx = ToolFileHelp.Ctx(m);
        ToolFileHelp.Tool(k, "그라데이션");
        ctx.GradientFill = GradientFillOptions.Default with { Shape = GradientShape.Radial, Repeat = 2, Bands = 5, DirtStrength = 30, DirtStyle = GradientDirtStyle.Cloud };
        k.Settle(400);
        Control[] boxes = [Opt<Control>(m, "_gradientShapeBox"), Opt<Control>(m, "_gradientBandsBox"), Opt<Control>(m, "_gradientDirtBox"), Opt<Control>(m, "_gradientAreaBox")];
        var area = Union([.. boxes.Select(b => R(m, b))]).Inflate(new Thickness(18, 12, 8, 8));
        k.Save(m, crop: ToolFileHelp.Clamp(area, m), marks: boxes.Select(b => (Mark)b));
    }

    /// <summary>연필 옵션: ① 픽셀 퍼펙트(끔 — 켜면 픽셀 잇기가 흐려짐) ② 픽셀 잇기(ㄱ자, 기본).</summary>
    [Shot("tools-pencil-options")]
    public static void PencilOptions(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "연필");
        var ctx = ToolFileHelp.Ctx(m);
        ctx.PixelPerfect = false;
        ctx.PencilOrthogonal = true;
        k.Settle(200);
        var options = Opt<Control>(m, "_optionsBox");
        k.Save(m, crop: R(m, options).Inflate(new Thickness(30, 8, 8, 8)), marks:
        [
            Lead(m, Opt<Control>(m, "_pixelPerfect"), 14, 0),
            Lead(m, Opt<Control>(m, "_pencilStepsRow"), 14, 0),
        ]);
    }

    /// <summary>그라데이션 연필 설정: ① 방식(반복을 골라 간격 줄이 보이게) ② 간격 ③ 프리셋·기본값 ④ 정지점 편집기.</summary>
    [Shot("tools-gradient-pencil-settings")]
    public static void GradientPencilSettings(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "그라데이션 연필");
        var ctx = ToolFileHelp.Ctx(m);
        ctx.PencilGradientMode = GradientStrokeMode.Repeat;
        k.Settle(300);
        var pencilGradient = Opt<Control>(m, "_pencilGradientBox");
        var presetButton = ShotKit.FindText(pencilGradient, UiStrings.GradientPencil_Presets, ancestorControl: true);
        k.Save(m, crop: OptionsUpTo(m, pencilGradient), marks:
        [
            Lead(Row(m, Opt<Control>(m, "_pencilGradientMode")), 4, 0),
            Lead(m, Opt<Control>(m, "_pencilIntervalRow"), 4, 0),
            Lead(Row(m, presetButton), 4, 0),
            Opt<Control>(m, "_pencilGradientEditor"),
        ]);
    }

    /// <summary>
    /// 모양 펜 설정(내 세트 "My leaves" — 기본 나뭇잎 세트의 모양을 담은 직접 만든 세트를 고름): ① 세트 ② 세트 단추(새·이름·지우기·되돌리기·세트 관리)
    /// ③ 모양 칸 ④ 모양 더하기·지우기 ⑤ 순서 ⑥ 간격 ⑦ 최적화 간격 ⑧ 물들이기.
    /// 2 = 세트 목록을 펼친 모습(⑨ 내 세트 ⑩ 지구 아이콘이 붙은 기본 세트 여덟 가지), 3 = 기본 세트(나뭇잎)를 고른 모습(⑪ 받은 세트 안내 — 고치는 단추가 꺼짐).
    /// </summary>
    [Shot("tools-shape-pen")]
    public static void ShapePenSettings(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "모양 펜");
        var ctx = ToolFileHelp.Ctx(m);
        var official = ctx.InstalledShapeSets;
        if (official.Count < 8) throw new InvalidOperationException($"expected the eight built-in shape sets, got {official.Count}");
        var leaves = official.First(s => s.Id == OfficialShapeSets.Packages.First(p => p.Id == "leaves").AssetId);
        var mine = new StampSet { Name = "My leaves", Order = StampOrder.Random };
        mine.Shapes.AddRange(leaves.Shapes);
        ctx.ShapeSets.Sets.Add(mine);
        ctx.NotifyShapeSetsEdited();
        ctx.ShapePenSetId = mine.Id;
        k.Settle(300);
        k.Save(m, crop: OptionsUpTo(m, Opt<Control>(m, "_shapePenBox")), marks:
        [
            Lead(Row(m, Opt<Control>(m, "_shapePenSets")), 4, 0),
            Lead(m, Opt<Control>(m, "_shapePenSetButtons"), 4, 0),
            Lead(m, Opt<Control>(m, "_shapePenShapes"), 4, 0),
            Lead(m, Opt<Control>(m, "_shapePenShapeButtons"), 4, 0),
            Lead(Row(m, Opt<Control>(m, "_shapePenOrder")), 4, 0),
            Lead(m, Opt<Control>(m, "_shapePenSpacingRow"), 4, 0),
            Lead(m, Opt<Control>(m, "_shapePenOptimized"), 4, 0),
            Lead(m, Opt<Control>(m, "_shapePenTint"), 4, 0),
        ]);

        // 2: 세트 목록 — 내 세트, 그다음 지구 아이콘이 붙은 기본 세트(받은 세트)
        var sets = Opt<ComboBox>(m, "_shapePenSets");
        sets.IsDropDownOpen = true;
        k.Settle(500);
        Rect Item(int i) => ShotKit.Bounds((Control)sets.ContainerFromIndex(i)!, m);
        int count = sets.ItemCount;
        var crop = OptionsUpTo(m, Opt<Control>(m, "_shapePenShapes"));
        if (ToolFileShotsMenus.OpenMenuRect(m) is { } list) crop = crop.Union(list.Inflate(8));
        k.Save(m, "tools-shape-pen-2", crop: ToolFileHelp.Clamp(crop, m), marks:
        [
            Lead(Item(0), 4, 1),
            Lead(Enumerable.Range(1, count - 1).Select(Item).Aggregate((a, b) => a.Union(b)), 4, 1),
        ], firstNumber: 9);
        sets.IsDropDownOpen = false;
        k.Settle(300);

        // 3: 기본 세트(받은 세트)를 고름 — 읽기 전용 안내, 이름 바꾸기·지우기·모양 더하기가 꺼짐
        ctx.ShapePenSetId = leaves.Id;
        k.Settle(400);
        k.Save(m, "tools-shape-pen-3", crop: OptionsUpTo(m, Opt<Control>(m, "_shapePenShapeButtons")), marks:
        [
            Lead(m, Opt<Control>(m, "_shapePenReadOnly"), 4, 0),
        ], firstNumber: 11);
    }

    /// <summary>
    /// 세트를 캔버스에서 편집하는 임시 탭(에셋 관리자의 "캔버스에서 편집"과 같은 길 — 내 세트 "My leaves"): ⑫ 탭 이름 "Shape set: …"
    /// ⑬ 탭 아래 막대의 안내 ⑭ 세트에 저장 ⑮ 닫기 ⑯ 모양마다 프레임 하나인 타임라인.
    /// </summary>
    [Shot("tools-shape-pen-canvas")]
    public static void ShapePenCanvas(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k), timeline: 150);
        ToolFileHelp.Tool(k, "모양 펜");
        var ctx = ToolFileHelp.Ctx(m);
        var leaves = ctx.InstalledShapeSets.First(s => s.Id == OfficialShapeSets.Packages.First(p => p.Id == "leaves").AssetId);
        var mine = new StampSet { Name = "My leaves" };
        mine.Shapes.AddRange(leaves.Shapes);
        ctx.ShapeSets.Sets.Add(mine);
        ctx.NotifyShapeSetsEdited();
        ShotKit.Call(m, "EditShapeSetOnCanvas", mine.Id);
        k.Settle(800);
        var tabTitle = UiStrings.ShapeCanvas_TabTitle.Replace("{name}", mine.DisplayName, StringComparison.Ordinal);
        var tab = ShotKit.All<TextBlock>(m).Last(t => t.Text == tabTitle && t.IsEffectivelyVisible);
        var save = ShotKit.FindText(m, UiStrings.ShapeCanvas_SaveToSet, ancestorControl: true);
        var bar = (Control)save.Parent!;
        var close = ((Panel)bar).Children.OfType<Button>().First(b => !ReferenceEquals(b, save));
        var barText = ((Panel)bar).Children.OfType<TextBlock>().First();
        var timeline = ShotKit.Get<Control>(m, "_timeline");
        var crop = R(m, (Control)bar.Parent!).Union(R(m, timeline)).Union(R(m, tab));
        crop = new Rect(crop.X, crop.Y - 6, crop.Width, crop.Height + 6);
        k.Save(m, "tools-shape-pen-canvas", crop: ToolFileHelp.Clamp(crop, m), marks:
        [
            Lead(R(m, tab), 16, 0),
            Lead(R(m, barText), 6, 0),
            R(m, save),
            R(m, close),
            R(m, timeline).Deflate(5),
        ], firstNumber: 12);

        // 2: 세트를 고치는 동안 맨 왼쪽 칸(파일 브라우저 자리)의 모양 펜 세트 목록: ⑰ 세트 목록 ⑱ 새 세트 ⑲ 기능 제작에서 보기.
        var side = ShotKit.Get<Control>(m, "_shapeSide");
        if (!side.IsEffectivelyVisible) throw new InvalidOperationException("shape set side panel is not shown");
        var sideList = ShotKit.All<ListBox>(side).First();
        var maker = ShotKit.All<Button>(side).First(b => ShotKit.All<TextBlock>(b).Any(x => x.Text == UiStrings.ShapeSide_OpenMaker));
        var newSet = ((Panel)maker.Parent!).Children.OfType<Button>().First(b => !ReferenceEquals(b, maker));
        var sideRect = R(m, side);
        var listRect = R(m, sideList);
        var used = ShotKit.All<ListBoxItem>(sideList).Where(i => i.IsEffectivelyVisible).Select(i => R(m, i)).DefaultIfEmpty(listRect).Aggregate((a, b) => a.Union(b));
        var sideCrop = new Rect(sideRect.X, sideRect.Y, sideRect.Width + 8, sideRect.Height);
        k.Save(m, "tools-shape-pen-canvas-2", crop: ToolFileHelp.Clamp(sideCrop, m), marks:
        [
            Lead(new Rect(listRect.X, listRect.Y, listRect.Width, Math.Min(listRect.Height, used.Bottom - listRect.Y + 4)), 0, 0),
            R(m, newSet),
            R(m, maker),
        ], firstNumber: 17);
    }

    /// <summary>
    /// 곡선 펜: 1 = 고정점 방식으로 만든 경로(모서리 점 → 손잡이를 뽑은 매끈한 점 → 모서리 점)를 칠하기 전 미리 보는 캔버스(빈 41×25 그림, 14배):
    /// ① 칠할 픽셀 ② 경로를 따라가는 가는 선 ③ 고정점(네모) ④ 손잡이(동그라미). 2 = 손으로 그리기를 고른 곡선 펜 설정:
    /// ⑤ 그리기 방식 ⑥ 맞춤 허용치 ⑦ 모서리 각도 ⑧ 픽셀 퍼펙트.
    /// </summary>
    [Shot("tools-curve-pen")]
    public static void CurvePen(ShotKit k)
    {
        var png = ToolFileHelp.MakePng(Path.Combine(k.WorkDir, "curve.png"), Enumerable.Repeat(new string('.', 41), 25).ToArray(),
            new Dictionary<char, uint>());
        var m = Open(k, png, timeline: 110);
        ShotKit.Call(m, "SetShowPivot", false);
        ToolFileHelp.Canvas(m).SetZoom(14);
        ToolFileHelp.Tool(k, "곡선 펜");
        var ctx = ToolFileHelp.Ctx(m);
        ctx.Primary = new Color32(29, 43, 83);
        ctx.CurvePenMode = CurvePenMode.Points;
        ctx.CurvePenPixelPerfect = true;
        k.Settle(400);

        // 1: 누르기(모서리 점) → 누른 채 끌기(매끈한 점, 끈 쪽으로 나가는 손잡이) → 누르기(모서리 점).
        (double X, double Y) p0 = (3.5, 20.5), p1 = (20.5, 4.5), out1 = (28.5, 4.5), in1 = (12.5, 4.5), p2 = (37.5, 20.5);
        k.Click(m, ToolFileHelp.At(m, p0.X, p0.Y), settleMs: 200);
        k.Drag(m, ToolFileHelp.At(m, p1.X, p1.Y), ToolFileHelp.At(m, out1.X, out1.Y));
        k.Settle(200);
        k.Click(m, ToolFileHelp.At(m, p2.X, p2.Y), settleMs: 200);
        // 마우스를 그림 밖으로 옮겨 마지막 점이 마우스를 올린 모습(채운 네모)으로 남지 않게.
        m.MouseMove(ToolFileHelp.At(m, 20, 40));
        k.Settle(400);
        static (double X, double Y) Cubic((double X, double Y) a, (double X, double Y) b, (double X, double Y) c, (double X, double Y) d, double t)
        {
            double u = 1 - t;
            return (u * u * u * a.X + 3 * u * u * t * b.X + 3 * u * t * t * c.X + t * t * t * d.X,
                u * u * u * a.Y + 3 * u * u * t * b.Y + 3 * u * t * t * c.Y + t * t * t * d.Y);
        }
        var pixels = Cubic(p0, p0, in1, p1, 0.35);
        var line = Cubic(p1, out1, p2, p2, 0.7);
        Point At((double X, double Y) p) => ToolFileHelp.At(m, p.X, p.Y);
        var sprite = ToolFileHelp.SpriteRect(m);
        k.Save(m, "tools-curve-pen", crop: ToolFileHelp.Clamp(sprite.Inflate(24), m), marks:
        [
            Around(At(pixels), 22),
            Around(At(line), 12),
            Around(At(p0), 12),
            Around(At(out1), 12),
        ]);
        ShotKit.Call(ToolFileHelp.Canvas(m), "CancelCurvePen");
        k.Settle(200);

        // 2: 손으로 그리기 — 맞춤 허용치·모서리 각도 줄이 보인다.
        ctx.CurvePenMode = CurvePenMode.Freehand;
        k.Settle(300);
        var box = Opt<Control>(m, "_curvePenBox");
        k.Save(m, "tools-curve-pen-2", crop: OptionsUpTo(m, box), marks:
        [
            Lead(Row(m, Opt<Control>(m, "_curvePenMode")), 4, 0),
            Lead(m, Opt<Control>(m, "_curvePenToleranceRow"), 4, 0),
            Lead(m, Opt<Control>(m, "_curvePenCornerAngleRow"), 4, 0),
            Lead(m, Opt<Control>(m, "_curvePenPixelPerfect"), 14, 0),
        ], firstNumber: 5);
    }

    /// <summary>
    /// 지우개 설정(레이어 셋 중 가운데를 고르고 적용 레이어 = 위·아래 1개씩): ① 강도 ② 채널 ③ 적용 레이어 범위 ④ 위·아래 레이어 수 ⑤ 범위에 든 레이어 수.
    /// 2 = 범위를 선택한 레이어로 고른 적용 레이어 묶음(⑥ 선택한 레이어 안내).
    /// </summary>
    [Shot("tools-eraser-settings")]
    public static void EraserSettings(ShotKit k)
    {
        App.Settings.RightWidth = 330;
        var m = k.Main(ToolFileHelp.Sample(k), height: 1200);
        var ctx = ToolFileHelp.Ctx(m);
        ctx.Structural(() => ctx.Project!.AddLayer(null, "Color"));
        ctx.Structural(() => ctx.Project!.AddLayer(null, "Shadow"));
        ctx.SetCurrentLayer(1);
        ToolFileHelp.Tool(k, "지우개");
        ctx.StrokeLayers = StrokeLayerRange.AboveAndBelow;
        ctx.StrokeLayersAbove = 1;
        ctx.StrokeLayersBelow = 1;
        k.Settle(400);
        var eraser = Opt<Control>(m, "_eraserBox");
        var layers = Opt<Control>(m, "_layerRangeBox");
        var span = Opt<TextBlock>(m, "_layerRangeSpan");
        var o = ToolFileHelp.OptionsRect(m);
        double top = R(m, eraser).Y - 8;
        k.Save(m, "tools-eraser-settings", crop: new Rect(o.X, top, o.Width, R(m, layers).Bottom + 10 - top), marks:
        [
            Lead(Row(m, Opt<Control>(m, "_eraserNum")), 4, 0),
            Lead(Row(m, Opt<Control>(m, "_eraseRed")), 4, 0),
            Lead(Row(m, Opt<Control>(m, "_layerRange")), 4, 0),
            Lead(R(m, Opt<Control>(m, "_layersAboveRow")).Union(R(m, Opt<Control>(m, "_layersBelowRow"))), 4, 0),
            Lead(TextRect(m, span), 14, 0),
        ]);

        // 2: 선택한 레이어 — 위·아래 숫자 대신 안내.
        ctx.StrokeLayers = StrokeLayerRange.Selected;
        k.Settle(300);
        k.Save(m, "tools-eraser-settings-2", crop: R(m, layers).Inflate(new Thickness(30, 8, 8, 8)),
            marks: [Lead(TextRect(m, span), 14, 0)], firstNumber: 6);
    }

    /// <summary>밝게/어둡게 설정: ① 방식 ② 세기.</summary>
    [Shot("tools-dodge")]
    public static void Dodge(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "밝게/어둡게");
        k.Save(m, crop: OptionsUpTo(m, Opt<Control>(m, "_dodgeBox")), marks:
        [
            Lead(Row(m, Opt<Control>(m, "_dodgeMode"))), Lead(Row(m, Opt<Control>(m, "_dodgeNum"))),
        ]);
    }

    /// <summary>디더링 설정: ① 무늬 목록을 펼친 모습.</summary>
    [Shot("tools-dither")]
    public static void Dither(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "디더링");
        var pattern = Opt<ComboBox>(m, "_ditherPattern");
        pattern.IsDropDownOpen = true;
        k.Settle(400);
        var crop = OptionsUpTo(m, Opt<Control>(m, "_ditherBox"));
        if (ToolFileShotsMenus.OpenMenuRect(m) is { } list) crop = crop.Union(list.Inflate(8));
        k.Save(m, crop: ToolFileHelp.Clamp(crop, m), marks: [Lead(Row(m, pattern))]);
        pattern.IsDropDownOpen = false;
    }

    // 글씨 도구: 1 = 캔버스에서 끌어 만든 글상자에 글을 치는 중(①) + 도구 설정 '글씨' 묶음(②~⑦), 2 = 글꼴 목록을 펼친 모습(⑧).
    [Shot("tools-text")]
    public static void Text(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k), timeline: 110);
        ShotKit.Call(m, "SetPixelGrid", false);
        var ctx = ToolFileHelp.Ctx(m);
        // 글이 잘 보이게 그림 레이어는 숨기고(편집 중엔 흐리게 보임) 밝은 색으로 친다.
        ctx.Structural(() => ctx.Project!.SetLayerProperties(0, visible: false));
        ctx.Primary = new Color32(0xFF, 0xEC, 0x27);
        k.Settle(200);
        ToolFileHelp.Tool(k, "글씨");
        var start = ToolFileHelp.At(m, 2.5, 62.5);
        var end = ToolFileHelp.At(m, 46.5, 76.5);
        m.MouseMove(start);
        m.MouseDown(start, MouseButton.Left);
        for (int i = 1; i <= 12; i++)
        {
            m.MouseMove(start + (end - start) * (i / 12.0));
            k.Settle(10);
        }
        m.MouseUp(end, MouseButton.Left);
        k.Settle(300);
        k.Type(m, "Wolf");
        k.Settle(400);
        var box = new Rect(start, end).Inflate(6);
        var options = ToolFileHelp.Options(m);
        var text = Opt<Control>(m, "_textBox");
        var combo = ShotKit.Get<ComboBox>(ShotKit.Get<object>(options, "_textFont"), "Combo");
        var addFont = ShotKit.FindText(text, UiStrings.TextTool_AddFont, ancestorControl: true);
        var o = R(m, options);
        double top = Math.Min(box.Y - 40, o.Y), bottom = Math.Max(box.Bottom + 40, OptionsUpTo(m, text).Bottom);
        k.Save(m, crop: ToolFileHelp.Clamp(new Rect(box.X - 40, top, o.Right - box.X + 48, bottom - top), m), marks:
        [
            box,
            Lead(Row(m, combo), 4, 0),
            Lead(Row(m, addFont), 4, 0),
            Lead(Row(m, Opt<Control>(m, "_textSize")), 4, 0),
            Lead(Row(m, Opt<Control>(m, "_textAlign")), 4, 0),
            Lead(Row(m, Opt<Control>(m, "_textLetter")).Union(Row(m, Opt<Control>(m, "_textLine"))), 4, 0),
            Lead(Row(m, Opt<Control>(m, "_textScaleX")).Union(Row(m, Opt<Control>(m, "_textScaleY"))).Union(R(m, Opt<Control>(m, "_textSmooth"))), 4, 0),
        ]);
        k.Key(m, Key.Escape);
        k.Settle(300);

        // 2: 글꼴 목록.
        combo.IsDropDownOpen = true;
        k.Settle(500);
        var listCrop = OptionsUpTo(m, text);
        if (ToolFileShotsMenus.OpenMenuRect(m) is { } list) listCrop = listCrop.Union(list.Inflate(8));
        k.Save(m, "tools-text-2", crop: ToolFileHelp.Clamp(listCrop, m), marks: [Lead(R(m, combo), 4, 0)], firstNumber: 8);
        combo.IsDropDownOpen = false;
    }

    [Shot("tools-shape")]
    public static void Shape(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "도형");
        var ctx = ToolFileHelp.Ctx(m);
        // 1: 별 + 채움 — ① 모양 단추(채움이면 아이콘도 채워짐) ② 그리는 법 안내 ③ 뿔 수 ④ 채움.
        ctx.ShapeKind = ShapeKind.Star;
        ctx.ShapeFilled = true;
        k.Settle(300);
        var buttons = ShotKit.Get<Button[]>(ToolFileHelp.Options(m), "_shapeButtons");
        var wrap = R(m, (Control)buttons[0].Parent!);
        var hint = Opt<TextBlock>(m, "_shapeHint");
        var filled = Opt<CheckBox>(m, "_shapeFilled");
        k.Save(m, crop: OptionsUpTo(m, Opt<Control>(m, "_optionsBox")), marks:
        [
            Lead(wrap, 4, 0),
            Lead(m, hint, 18, 0),
            Lead(m, Opt<Control>(m, "_starRow"), 4, 0),
            Lead(m, filled),
        ]);

        // 2: 선 — ⑤ 픽셀 잇기(대각선 / ㄱ자).
        ctx.ShapeKind = ShapeKind.Line;
        k.Settle(300);
        k.Save(m, "tools-shape-2", crop: OptionsUpTo(m, Opt<Control>(m, "_shapeBox")),
            marks: [Lead(m, Opt<Control>(m, "_lineStepsRow"), 4, 0)], firstNumber: 5);
    }

    [Shot("tools-fill")]
    public static void Fill(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "채우기");
        var source = Opt<ComboBox>(m, "_fillSource");
        source.IsDropDownOpen = true;
        k.Settle(400);
        var crop = OptionsUpTo(m, Opt<Control>(m, "_fillBox"));
        if (ToolFileShotsMenus.OpenMenuRect(m) is { } list) crop = crop.Union(list.Inflate(8));
        k.Save(m, crop: ToolFileHelp.Clamp(crop, m), marks:
        [
            Lead(Row(m, Opt<Control>(m, "_tolNum"))),
            Lead(Row(m, Opt<Control>(m, "_fillMatch"))),
            Lead(m, Opt<Control>(m, "_contiguous")),
            Lead(m, Opt<Control>(m, "_diagonal")),
            Lead(Row(m, source)),
        ]);
        source.IsDropDownOpen = false;
        k.Settle(200);

        // 2: 스포이드도 같은 기준 설정.
        ToolFileHelp.Tool(k, "스포이드");
        k.Save(m, "tools-fill-2", crop: OptionsUpTo(m, Opt<Control>(m, "_pickerBox")),
            marks: [Lead(Row(m, Opt<Control>(m, "_pickSource")))], firstNumber: 6);
    }

    /// <summary>캔버스 밖에 그리기: 일반 레이어에서 연필로 캔버스 안에서 오른쪽 밖까지 끈 획 — 캔버스 밖 부분도 또렷이 칠해져 보인다.</summary>
    [Shot("tools-move-paint")]
    public static void PaintOutside(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k));
        ShotKit.Call(m, "SetPixelGrid", false);
        var ctx = ToolFileHelp.Ctx(m);
        ToolFileHelp.Tool(k, "연필");
        ctx.BrushSize = 3;
        ctx.Primary = new Color32(228, 59, 68);
        k.Settle(200);
        int w = ctx.CanvasWidth, h = ctx.CanvasHeight;
        k.Drag(m, ToolFileHelp.At(m, w - 12, h * 0.3), ToolFileHelp.At(m, w + 14, h * 0.45));
        k.Drag(m, ToolFileHelp.At(m, w + 14, h * 0.45), ToolFileHelp.At(m, w - 8, h * 0.7));
        k.Settle(300);
        var area = ToolFileHelp.SpriteRect(m);
        k.Save(m, crop: new Rect(area.X - 20, area.Y - 20, area.Width + 40 + (ToolFileHelp.At(m, w + 20, 0).X - area.Right), area.Height + 40));
    }

    /// <summary>이동 도구 손잡이 자리(창 좌표): 선택이 없으면 지금 셀의 피벗.</summary>
    private static Point MoveGizmo(MainForm m)
    {
        var canvas = ToolFileHelp.Canvas(m);
        var c = (Point?)ShotKit.Call(canvas, "MoveGizmoCenter") ?? throw new InvalidOperationException("no move gizmo");
        return canvas.TranslatePoint(c, m)!.Value;
    }

    /// <summary>이동 도구: 피벗 자리의 손잡이. ① X 화살표(빨강) ② Y 화살표(초록) ③ 가운데 네모.</summary>
    [Shot("tools-move")]
    public static void MoveTool(ShotKit k)
    {
        App.Settings.ShowPivot = false;
        var m = Open(k, ToolFileHelp.Sample(k));
        ShotKit.Call(m, "SetPixelGrid", false);
        ToolFileHelp.Tool(k, "이동");
        k.Hover(m, new Point(5, 400), 300);
        var c = MoveGizmo(m);
        var crop = new Rect(c.X - 120, c.Y - 130, 240, 220).Intersect(ToolFileHelp.CanvasRect(m));
        k.Save(m, crop: crop, marks:
        [
            new Rect(c.X + 40, c.Y - 14, 52, 28),
            new Rect(c.X - 30, c.Y - 92, 44, 50),
            new Rect(c.X - 12, c.Y - 12, 24, 24),
        ]);
    }

    /// <summary>
    /// 이동 손잡이 움짤: X 화살표를 위아래로 흔들며 끌어도 가로로만, Y 화살표는 세로로만, 가운데 네모는 마음대로,
    /// 가운데 네모를 Shift를 누른 채 비스듬히 끌면 많이 움직인 축으로만 옮겨진다.
    /// </summary>
    [Shot("clip-tools-move")]
    public static void MoveClip(ShotKit k)
    {
        App.Settings.ShowPivot = false;
        // 예시 그림을 넓은 캔버스(110×120) 가운데쯤에 두어 옮겨도 캔버스 안에 머물게 한다.
        var wolf = PngIO.Load(ShotKit.SamplePng);
        var art = new PixelImage(110, 120);
        for (int py = 0; py < wolf.Height; py++)
            for (int px = 0; px < wolf.Width; px++)
                art.Pixels[(py + 11) * art.Width + px + 30] = wolf.Pixels[py * wolf.Width + px];
        var path = Path.Combine(k.WorkDir, "wolf adventurer.png");
        PngIO.Save(art, path);
        var m = Open(k, path);
        ShotKit.Call(m, "SetPixelGrid", false);
        ToolFileHelp.Canvas(m).SetZoom(3);
        ToolFileHelp.Tool(k, "이동");
        k.Hover(m, new Point(5, 400), 300);
        var s = ToolFileHelp.SpriteRect(m);
        var crop = new Rect(Math.Round(s.Center.X - 200), Math.Round(s.Center.Y - 200), 400, 400);
        using var rec = new ClipRecorder(k, m, crop, frameMs: 40) { Cursor = ClipCursor.Arrow };
        var c = MoveGizmo(m);
        rec.Place(c + new Vector(90, 60));
        rec.Hold(500);
        // X 화살표: 위아래로 흔들어도 가로로만
        var x = c + new Vector(40, 0);
        rec.Move(x, 500);
        rec.Hold(400);
        rec.Down();
        rec.Trace([x + new Vector(20, -30), x + new Vector(40, 25), x + new Vector(60, -10)], 1200);
        rec.Up();
        rec.Hold(500);
        // Y 화살표: 옆으로 흔들어도 세로로만
        c = MoveGizmo(m);
        var y = c + new Vector(0, -40);
        rec.Move(y, 500);
        rec.Hold(400);
        rec.Down();
        rec.Trace([y + new Vector(-25, -10), y + new Vector(20, -20), y + new Vector(0, -30)], 1000);
        rec.Up();
        rec.Hold(500);
        // 가운데 네모: 마음대로
        c = MoveGizmo(m);
        rec.Move(c, 500);
        rec.Hold(400);
        rec.Down();
        rec.Trace([c + new Vector(-30, 20), c + new Vector(-50, 45)], 900);
        rec.Up();
        rec.Hold(500);
        // 가운데 네모 + Shift: 많이 움직인 축(가로)으로만
        c = MoveGizmo(m);
        rec.Move(c, 500);
        rec.Hold(300);
        rec.KeyDown(Key.LeftShift);
        rec.Modifiers = RawInputModifiers.Shift;
        rec.Down();
        rec.Trace([c + new Vector(25, -8), c + new Vector(45, 6), c + new Vector(60, -12)], 1000);
        rec.Up();
        rec.Modifiers = RawInputModifiers.None;
        rec.KeyUp(Key.LeftShift);
        rec.Hold(300);
        rec.Move(MoveGizmo(m) + new Vector(70, 70), 400);
        rec.Hold(1500);
        rec.Save("docs/assets/guide/tools-move", ClipFormat.WebP);
    }

    [Shot("tools-select")]
    public static void Select(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k), timeline: 110);
        ShotKit.Call(m, "SetPixelGrid", false);
        var ctx = ToolFileHelp.Ctx(m);
        Rect Selected()
        {
            var b = ctx.Selection.Bounds;
            return Px(m, b.X, b.Y, b.Width, b.Height);
        }
        // 1: 사각 선택 — 머리를 끌어 선택(점선 테두리).
        ToolFileHelp.Tool(k, "사각 선택");
        k.Drag(m, ToolFileHelp.At(m, 7, 3), ToolFileHelp.At(m, 42, 36));
        k.Settle(300);
        var area = ToolFileHelp.WithHint(m, ToolFileHelp.SpriteRect(m).Inflate(40));
        k.Save(m, crop: area, marks: [Selected()]);

        // 2: 자유 선택 — 끄는 중(선택될 영역이 파란 점선). 마우스를 떼기 전에 찍는다.
        k.Command("편집/선택 해제");
        ToolFileHelp.Tool(k, "자유 선택");
        (double X, double Y)[] path = [(10, 40), (16, 37), (25, 36), (34, 38), (40, 44), (41, 54), (37, 63), (28, 66), (18, 64), (11, 58), (9, 49)];
        var first = ToolFileHelp.At(m, path[0].X, path[0].Y);
        m.MouseMove(first);
        m.MouseDown(first, MouseButton.Left);
        for (int i = 1; i < path.Length; i++)
        {
            var from = ToolFileHelp.At(m, path[i - 1].X, path[i - 1].Y);
            var to = ToolFileHelp.At(m, path[i].X, path[i].Y);
            for (int s = 1; s <= 4; s++)
            {
                m.MouseMove(from + (to - from) * (s / 4.0));
                k.Settle(10);
            }
        }
        k.Settle(300);
        double minX = path.Min(p => p.X), minY = path.Min(p => p.Y);
        var lasso = Px(m, minX, minY, path.Max(p => p.X) - minX, path.Max(p => p.Y) - minY).Inflate(6);
        k.Save(m, "tools-select-2", crop: area, marks: [lasso], firstNumber: 2);
        m.MouseUp(ToolFileHelp.At(m, path[^1].X, path[^1].Y), MouseButton.Left);
        k.Settle(200);

        // 3: 스마트 선택 — 머리카락을 누르면 비슷한 색 영역이 선택되고, 설정은 채우기와 같다.
        k.Command("편집/선택 해제");
        ToolFileHelp.Tool(k, "스마트 선택");
        ctx.FillTolerance = 25;
        k.Click(m, ToolFileHelp.At(m, 22.5, 18.5));
        k.Settle(300);
        k.Save(m, "tools-select-3", crop: ToolFileHelp.CanvasAndOptions(m, 40),
            marks: [Selected(), Opt<Control>(m, "_fillBox")], firstNumber: 3);
    }

    [Shot("tools-gradient")]
    public static void Gradient(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k), timeline: 110);
        ShotKit.Call(m, "SetPixelGrid", false);
        var ctx = ToolFileHelp.Ctx(m);
        // 그림 아래에 빈 레이어를 깔고 거기에 칠한다(셀 전체 = 캐릭터 뒤 배경).
        ctx.Structural(() => ctx.Project!.AddLayer(0, "Background"));
        ctx.SetCurrent(0, 0);
        k.Settle(200);
        ToolFileHelp.Tool(k, "그라데이션");
        ctx.GradientStops =
        [
            new GradientStop(0, new Color32(0x1D, 0x2B, 0x53)),
            new GradientStop(0.45, new Color32(0x29, 0xAD, 0xFF)),
            new GradientStop(1, new Color32(0xFF, 0xF1, 0xE8)),
        ];
        ctx.GradientAlphaStops = [new GradientAlphaStop(0, 255), new GradientAlphaStop(0.7, 255), new GradientAlphaStop(1, 96)];
        k.Settle(300);
        var options = ToolFileHelp.Options(m);
        var editor = ShotKit.Get<GradientEditor>(options, "_gradientEditor");
        var bar = ShotKit.Get<Control>(editor, "_bar");

        // 1: 캔버스에서 끄는 중(시작점 → 끝점 안내선) + 그라데이션 설정.
        var start = ToolFileHelp.At(m, 6.5, 6.5);
        var end = ToolFileHelp.At(m, 42.5, 90.5);
        m.MouseMove(start);
        m.MouseDown(start, MouseButton.Left);
        for (int i = 1; i <= 16; i++)
        {
            m.MouseMove(start + (end - start) * (i / 16.0));
            k.Settle(10);
        }
        k.Settle(300);
        k.Save(m, crop: ToolFileHelp.CanvasAndOptions(m, 40), marks:
        [
            Around(start),
            Around(end),
            Lead(m, bar, 14, 0),
            Lead(Row(m, ShotKit.Get<Control>(editor, "_position"))),
            Lead(m, ShotKit.Get<Control>(editor, "_colorRow")),
            Lead(Row(m, ShotKit.Get<Control>(editor, "_interpolation"))),
            Lead(Row(m, ShotKit.Get<Control>(editor, "_colorSpaceEditor"))),
            Lead(Row(m, ShotKit.Get<Control>(editor, "_dither"))),
            Lead(m, ShotKit.Get<Control>(options, "_hint")),
        ]);
        m.MouseUp(end, MouseButton.Left);
        k.Settle(300);

        // 2: 그라데이션 바 우클릭 = 프리셋 메뉴(이름 아래 색 띠).
        k.Click(m, R(m, bar).Center, MouseButton.Right, settleMs: 500);
        var items = ToolFileShotsMenus.InOpenPopups<MenuItem>().Where(i => i.IsVisible).ToList();
        var save = items.First(i => i.Header is string s && s == UiStrings.GradientPreset_SaveCurrent);
        var manage = items.First(i => i.Header is string s && s == UiStrings.GradientPreset_ManageMenu);
        var presets = items.Where(i => i.Header is StackPanel).Select(i => ToolFileShotsMenus.InWindow(m, i)).ToList();
        var menu = ToolFileShotsMenus.OpenMenuRect(m) ?? throw new InvalidOperationException("preset menu did not open");
        var crop = ToolFileHelp.OptionsRect(m).Union(menu.Inflate(10));
        Rect Pick(MenuItem i) => Lead(ToolFileShotsMenus.InWindow(m, i), 14, 1);
        List<Mark> menuMarks = [Pick(save)];
        if (presets.Count > 0) menuMarks.Add(Lead(Union([.. presets]), 14, 1));
        menuMarks.Add(Pick(manage));
        k.Save(m, "tools-gradient-2", crop: ToolFileHelp.Clamp(crop, m), marks: menuMarks, firstNumber: 10);

        // 3: 그라데이션 프리셋 관리 창.
        int next = 10 + menuMarks.Count;
        k.Dialog(() => manage.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent)), w =>
        {
            var list = ShotKit.Get<Control>(w, "_list");
            var buttons = Union(ShotKit.Bounds(ShotKit.Get<Control>(w, "_favorite"), w), ShotKit.Bounds(ShotKit.Get<Control>(w, "_rename"), w),
                ShotKit.Bounds(ShotKit.Get<Control>(w, "_delete"), w));
            var detail = Union(ShotKit.Bounds(ShotKit.Get<Control>(w, "_preview"), w), ShotKit.Bounds(ShotKit.Get<Control>(w, "_editor"), w));
            // ⑰ 목록 밑 에셋 관리자 단추(그라데이션만 거른 에셋 관리자를 연다)
            var manager = ShotKit.All<Button>(w).First(b => b.IsEffectivelyVisible && ShotKit.All<TextBlock>(b).Any(t => t.Text == UiStrings.Assets_ManagerButton));
            k.Save(w, "tools-gradient-3", marks: [list, buttons, detail, ShotKit.Get<Control>(w, "_save"), manager], firstNumber: next);
        }, settleMs: 700);
    }

    [Shot("tools-transform")]
    public static void Transform(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k), timeline: 110);
        ShotKit.Call(m, "SetPixelGrid", false);
        ToolFileHelp.Tool(k, "사각 선택");
        k.Drag(m, ToolFileHelp.At(m, 7, 3), ToolFileHelp.At(m, 42, 36));
        k.Command("편집/변형(회전·크기)…");
        k.Settle(300);
        var ctx = ToolFileHelp.Ctx(m);
        ctx.SetTransformParams(ctx.RotatedAboutPivot(ctx.TransformParams, 18));
        k.Settle(400);
        var box = ctx.TransformBox ?? throw new InvalidOperationException("not transforming");
        var p = ctx.TransformParams;
        var src = box.Bounds;
        Point Mapped(double x, double y)
        {
            var (cx, cy) = box.Map(p, x, y);
            return ToolFileHelp.At(m, cx, cy);
        }
        var center = Mapped(src.X + src.Width / 2.0, src.Y + src.Height / 2.0);
        var inside = Mapped(src.X + src.Width * 0.3, src.Y + src.Height * 0.3);
        var handle = Mapped(src.Right, src.Y + src.Height / 2.0);
        var corner = Mapped(src.Right, src.Top);
        var outward = corner - center;
        double len = Math.Sqrt(outward.X * outward.X + outward.Y * outward.Y);
        var rotate = corner + outward * (16 / len);
        // ④ 회전 중심의 크기 손잡이: 빨간 X·초록 Y 막대(상자를 따라 돎) 끝 네모와 가운데 네모를 함께 감싼다.
        var (pvx, pvy) = ctx.TransformPivot;
        var pivot = ToolFileHelp.At(m, pvx, pvy);
        double rad = p.Angle * Math.PI / 180;
        var tipX = pivot + new Vector(Math.Cos(rad), Math.Sin(rad)) * 56;
        var tipY = pivot + new Vector(Math.Sin(rad), -Math.Cos(rad)) * 56;
        var gizmo = Around(pivot, 10).Union(Around(tipX, 10)).Union(Around(tipY, 10));
        var group = ShotKit.Get<Control>(ShotKit.Get<object>(ToolFileHelp.Options(m), "_transform"), "Box");
        var apply = ShotKit.FindText(group, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_8D7A9F13B5, ancestorControl: true);
        var cancel = ShotKit.FindText(group, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_BDB140E2ED, ancestorControl: true);
        k.Save(m, crop: ToolFileHelp.CanvasAndOptions(m), marks:
        [
            Around(inside, 18),
            Around(handle, 14),
            Around(rotate, 12),
            gizmo,
            apply,
            cancel,
            Lead(Union(Row(m, Opt<Control>(m, "_tfAngle")), Row(m, Opt<Control>(m, "_tfScaleX")), Row(m, Opt<Control>(m, "_tfX")))),
            Lead(Row(m, Opt<Control>(m, "_tfBox"))),
            Lead(Row(m, ShotKit.FindText(group, UiStrings.CanvasResize_Flip, ancestorControl: true))),
            Lead(Row(m, Opt<Control>(m, "_tfResample"))),
        ]);
    }

    /// <summary>
    /// 자유 변형과 우클릭 메뉴: 머리를 Ctrl+T로 연 뒤 오른쪽 위 꼭짓점을 바깥으로, 왼쪽 아래 꼭짓점을 안으로 옮긴 모양(Ctrl+손잡이 끌기와 같은 값)에서
    /// 상자 안쪽을 우클릭해 메뉴를 연다. ⑪ 옮긴 꼭짓점 ⑫ 우클릭 메뉴(쪽 첫 그림에 이어서).
    /// </summary>
    [Shot("tools-transform-2")]
    public static void TransformDistortMenu(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k), timeline: 110);
        ShotKit.Call(m, "SetPixelGrid", false);
        ToolFileHelp.Tool(k, "사각 선택");
        k.Drag(m, ToolFileHelp.At(m, 7, 3), ToolFileHelp.At(m, 42, 36));
        k.Command("편집/변형(회전·크기)…");
        k.Settle(300);
        var ctx = ToolFileHelp.Ctx(m);
        var box = ctx.TransformBox ?? throw new InvalidOperationException("not transforming");
        var c = box.Corners(ctx.TransformParams);
        (double X, double Y)[] moved = [c[0], (c[1].X + 6, c[1].Y - 4), c[2], (c[3].X + 5, c[3].Y - 3)];
        var distorted = box.WithCorners(ctx.TransformParams, moved) ?? throw new InvalidOperationException("distortion rejected");
        ctx.SetTransformParams(distorted);
        k.Settle(400);
        var corner = ToolFileHelp.At(m, moved[1].X, moved[1].Y);
        k.Click(m, ToolFileHelp.At(m, 20, 22), MouseButton.Right, settleMs: 500);
        var menu = ToolFileShotsMenus.OpenMenuRect(m) ?? throw new InvalidOperationException("transform menu did not open");
        var crop = ToolFileHelp.WithHint(m, ToolFileHelp.SpriteRect(m).Inflate(30).Union(menu.Inflate(12)));
        k.Save(m, "tools-transform-2", crop: ToolFileHelp.Clamp(crop, m), marks: [Around(corner, 14), menu.Inflate(4)], firstNumber: 11);
    }

    [Shot("tools-canvas-size")]
    public static void CanvasSize(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k), timeline: 110);
        ShotKit.Call(m, "SetPixelGrid", false);
        k.Command("편집/캔버스 크기…");
        k.Settle(300);
        var ctx = ToolFileHelp.Ctx(m);
        // 양옆으로 넓히고 아래(발)를 잘라 낸 새 캔버스: 잘릴 부분이 흐리게 보인다.
        var canvas = new System.Drawing.Rectangle(-10, 0, 69, 88);
        ctx.SetCanvasResize(canvas, new System.Drawing.Rectangle(10, 0, 49, 98));
        k.Settle(400);
        // 보이는 좌표: 새 캔버스는 원래 프레임 좌표, 그림은 (0,0)~(49,98).
        var border = Px(m, canvas.X, canvas.Y, canvas.Width, canvas.Height);
        var box = ShotKit.Get<Control>(ShotKit.Get<object>(ToolFileHelp.Options(m), "_canvasResize"), "Box");
        var ok = ShotKit.FindText(box, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_666F59D00B, ancestorControl: true);
        var cancel = ShotKit.FindText(box, UiStrings.S_ToolOptionsPanel_ToolOptionsPanel_BDB140E2ED, ancestorControl: true);
        k.Save(m, crop: ToolFileHelp.CanvasAndOptions(m, 90), marks:
        [
            border.Inflate(10),
            Px(m, 0, canvas.Bottom, 49, 98 - canvas.Bottom),
            Around(ToolFileHelp.At(m, canvas.Right, canvas.Y + canvas.Height / 2.0), 14),
            Around(ToolFileHelp.At(m, 24, 56), 18),
            ok,
            cancel,
            Lead(Row(m, Opt<Control>(m, "_crCanvas"))),
            Lead(m, Opt<Control>(m, "_crFromCenter")),
            Lead(Row(m, Opt<Control>(m, "_crSlice"))),
            Lead(Union(Row(m, Opt<Control>(m, "_crImage")), Row(m, Opt<Control>(m, "_crWidthPercent")))),
            Lead(m, Opt<SizeField>(m, "_crImage").LinkButton, 4, -2),
            Lead(m, Opt<Control>(m, "_crRatio"), 4, -2),
            Lead(Row(m, Opt<Control>(m, "_crX"))),
            Lead(Row(m, Opt<Control>(m, "_crAnchor"))),
            Lead(Row(m, Opt<Control>(m, "_crFlipH"))),
        ]);

        // 2: 특수 비율 창(1:1, 가로 유지, 캔버스만 바꾸기) — ⑯ 비율 ⑰ 기준 ⑱ 방식 ⑲ 미리보기 ⑳ 새 크기.
        k.Dialog(() => ShotKit.Call(ShotKit.Get<object>(ToolFileHelp.Options(m), "_canvasResize"), "ApplyCanvasRatio"), d =>
        {
            ShotKit.Get<TabStrip>(d, "_presets").SelectedIndex = 0;
            // 번호 동그라미가 줄 머리 글자를 가리지 않게 본문 왼쪽을 띄운다(창은 내용에 맞춰 넓어짐).
            ShotKit.Get<StackPanel>(d, "Body").Margin = new Thickness(20, 0, 0, 0);
            ShotKit.Get<TabStrip>(d, "_basis").SelectedIndex = 0;
            ShotKit.Get<TabStrip>(d, "_fit").SelectedIndex = 0;
            ShotKit.Pump(300);
            Rect In(Control c) => ShotKit.Bounds(c, d);
            Rect RowIn(Control c) => In((Control)c.Parent!);
            var preview = ShotKit.Get<Control>(d, "_preview");
            k.Save(d, "tools-canvas-size-ratio", marks:
            [
                Lead(RowIn(ShotKit.Get<Control>(d, "_presets")).Union(RowIn(ShotKit.Get<Control>(d, "_ratioWidth"))), 12, 0),
                Lead(RowIn(ShotKit.Get<Control>(d, "_basis")), 12, 0),
                Lead(RowIn(ShotKit.Get<Control>(d, "_fit")), 12, 0),
                In((Control)preview.Parent!),
                Lead(In(ShotKit.Get<Control>(d, "_sizes")).Union(In(ShotKit.Get<Control>(d, "_imageSize"))), 12, 0),
            ], firstNumber: 16);
        });
    }

    /// <summary>타일맵 레이어를 고른 캔버스 크기 모드: 임시 칸 격자와 칸 경계에 맞춘 새 캔버스 테두리.</summary>
    [Shot("tools-canvas-size-tilemap")]
    public static void CanvasSizeTilemap(ShotKit k)
    {
        var m = Open(k, ToolFileHelp.Sample(k), timeline: 110);
        ShotKit.Call(m, "SetPixelGrid", false);
        var ctx = ToolFileHelp.Ctx(m);
        ctx.Structural(() => ctx.Project!.AddTilemapLayer(BuiltInTilesets.Sandbox(), name: "Tilemap"));
        ctx.SetCurrentLayer(ctx.Project!.IndexOf(ctx.Project.Layers.First(l => l.Kind == LayerKind.Tilemap)));
        k.Command("편집/캔버스 크기…");
        k.Settle(300);
        int w = ctx.CanvasWidth, h = ctx.CanvasHeight;
        ctx.SetCanvasResize(new System.Drawing.Rectangle(0, 0, ((w + 15) / 16 + 1) * 16, ((h + 15) / 16) * 16),
            new System.Drawing.Rectangle(0, 0, w, h));
        k.Settle(400);
        k.Save(m, crop: ToolFileHelp.CanvasAndOptions(m, 100));
    }

    [Shot("tools-nine-slice")]
    public static void NineSlice(ShotKit k)
    {
        var png = ToolFileHelp.ButtonPng(Path.Combine(k.WorkDir, "button.png"));
        var m = Open(k, png, timeline: 110);
        ShotKit.Call(m, "SetPixelGrid", false);
        ToolFileHelp.Canvas(m).SetZoom(14);
        ToolFileHelp.Tool(k, "9-slice");
        var ctx = ToolFileHelp.Ctx(m);
        ctx.SetSliceBorder(new SpriteBorder(5, 5, 5, 6));
        k.Settle(400);
        var sL = Opt<Control>(m, "_sL");
        var sB = Opt<Control>(m, "_sB");
        k.Save(m, crop: ToolFileHelp.CanvasAndOptions(m, 60), marks:
        [
            ToolFileHelp.SpriteRect(m).Inflate(8),
            Lead(Row(m, sL).Union(Row(m, sB))),
            Lead(m, Opt<Control>(m, "_sliceClear"), 14, 0),
            Lead(TextRect(m, Opt<TextBlock>(m, "_sliceTarget")), 14, 0),
        ]);
    }

    /// <summary>
    /// 피벗 도구: 6프레임 예시에서 프레임 3에 '현재 프레임부터'를 켜고 피벗을 발밑(가로 1/2, 아래 끝)으로 옮긴 상태.
    /// ① 캔버스의 피벗 표시 ② 5×5 단추 ③ X·Y ④ 현재 프레임부터 ⑤ 대상 ⑥ 타임라인 프레임 머리의 피벗 표시(프레임 3~6).
    /// </summary>
    [Shot("tools-pivot")]
    public static void Pivot(ShotKit k)
    {
        App.Settings.BottomHeight = 300;
        App.Settings.RightWidth = 330;
        var m = ScreenDemo.Open(k, height: 1000);
        ScreenDemo.Build(k, m, group: false);
        ShotKit.Call(m, "SetPixelGrid", false);
        var ctx = ToolFileHelp.Ctx(m);
        var p = ctx.Project ?? throw new InvalidOperationException("no project");
        // 피벗 도구는 지금 레이어의 피벗을 고친다: 프레임 3부터 끝까지 따로 둔 레이어 피벗(타임라인 셀의 ◆).
        int layer = ctx.CurrentLayer;
        ctx.Structural(() => p.SetLayerFramesFrom(layer, 2, true));
        ctx.Structural(() => p.SetLayerPivotFrom(layer, 2, new Chickxel.Core.Model.Pivot(0.5f, 0f)));
        ctx.SetCurrent(layer, 2);
        ToolFileHelp.Tool(k, "피벗");
        k.Settle(400);
        var at = ctx.PivotPixel;
        var presets = ShotKit.Get<Button[]>(ToolFileHelp.Options(m), "_presetButtons");
        var buttons = presets.Select(b => R(m, b)).Aggregate((a, b) => a.Union(b));
        var timeline = ShotKit.Get<Control>(m, "_timeline");
        var grid = ShotKit.Get<Control>(timeline, "_grid");
        int rowY = (int)ShotKit.Call(grid, "LayerY", layer)!;
        var heads = new Rect(grid.TranslatePoint(new Point(NameW + 2 * CellW, rowY), m)!.Value, new Size(4 * CellW, CellH));
        var crop = ToolFileHelp.CanvasRect(m).Union(ToolFileHelp.OptionsRect(m)).Union(R(m, timeline)).Intersect(new Rect(m.ClientSize));
        crop = crop.WithHeight(heads.Bottom + 2 * CellH + 8 - crop.Y);
        k.Save(m, crop: crop, marks:
        [
            Around(ToolFileHelp.At(m, at.X, at.Y), 16),
            buttons.Inflate(3),
            Lead(Union(Row(m, Opt<Control>(m, "_pivotX")), Row(m, Opt<Control>(m, "_pivotY")))),
            Lead(m, Opt<Control>(m, "_framePivot")),
            Lead(TextRect(m, Opt<TextBlock>(m, "_pivotTarget")), 14, 0),
            heads,
        ]);
    }
}

/// <summary>열린 팝업(우클릭 메뉴·펼친 목록)의 창 좌표.</summary>
internal static class ToolFileShotsMenus
{
    private const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
        | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

    private static List<Avalonia.Controls.Primitives.Popup> Popups()
        => (List<Avalonia.Controls.Primitives.Popup>)typeof(ShotKit).GetField("s_popups", Any)!.GetValue(null)!;

    private static PixelPoint PositionOf(TopLevel top)
        => top is Window w ? w.Position
            : top.PlatformImpl?.GetType().GetProperty("Position", Any)?.GetValue(top.PlatformImpl) is PixelPoint pp ? pp : default;

    /// <summary>열린 팝업들을 모두 감싸는 사각형(없으면 null). 창 안 겹침 층(OverlayPopupHost)이든 따로 뜬 팝업 창이든.</summary>
    public static Rect? OpenMenuRect(Window w)
    {
        Rect? all = null;
        foreach (var p in Popups().Where(p => p.IsOpen && p.Host is not null))
        {
            Rect r;
            if (p.Host is TopLevel host)
            {
                var pos = PositionOf(host);
                r = new Rect(pos.X - w.Position.X, pos.Y - w.Position.Y, host.ClientSize.Width, host.ClientSize.Height);
            }
            else if (p.Host is Control overlay && overlay.TranslatePoint(default, w) is { } at)
                r = new Rect(at, overlay.Bounds.Size);
            else continue;
            all = all is { } a ? a.Union(r) : r;
        }
        return all;
    }

    /// <summary>열린 팝업 안의 <typeparamref name="T"/> 컨트롤들.</summary>
    public static IEnumerable<T> InOpenPopups<T>() where T : Visual
    {
        foreach (var p in Popups().Where(p => p.IsOpen).ToList())
            if (p.Child is Visual v)
                foreach (var c in v.GetVisualDescendants().OfType<T>().Concat(v is T self ? [self] : []))
                    yield return c;
    }

    /// <summary>컨트롤의 창 <paramref name="w"/> 좌표 사각형(따로 뜬 팝업 창 안의 컨트롤이면 창 위치 차이만큼 옮김).</summary>
    public static Rect InWindow(Window w, Control c)
    {
        if (c.TranslatePoint(default, w) is { } p) return new Rect(p, c.Bounds.Size);
        var top = TopLevel.GetTopLevel(c) ?? throw new InvalidOperationException("control is not shown");
        var at = c.TranslatePoint(default, top) ?? default;
        var pos = PositionOf(top);
        return new Rect(at.X + pos.X - w.Position.X, at.Y + pos.Y - w.Position.Y, c.Bounds.Width, c.Bounds.Height);
    }
}
