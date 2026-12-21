using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace GuideShots;

/// <summary>
/// 움짤·기능 영상(<see cref="ClipRecorder"/>): 실제 앱에 마우스·키를 보내며 찍는다. 샷 id는 <c>clip-</c> + 결과 파일 이름
/// (예: <c>clip-tools-pencil</c> → <c>docs/assets/guide/tools-pencil.webp</c>).
/// </summary>
internal static class ClipShots
{
    // ───────────── 도구 장 캔버스 움짤(378×185, 12배) ─────────────

    private const int Zoom = 12;
    private static readonly Color32 Green = new(46, 160, 96);
    private static readonly Color32 Purple = new(112, 96, 222);

    /// <summary>
    /// <paramref name="art"/>를 PNG로 열어 12배로 키운 메인 창과, 그림 가운데 <paramref name="w"/>×<paramref name="h"/>를 찍는 녹화기(십자 커서 — 앱의 그리기 도구 커서).
    /// </summary>
    private static (MainForm M, ClipRecorder Rec) CanvasClip(ShotKit k, PixelImage art, int w = 378, int h = 185, int zoom = Zoom)
    {
        var path = Path.Combine(k.WorkDir, "clip.png");
        PngIO.Save(art, path);
        // 그림만 보이게 피벗 표시는 끈다(도구 설명 움짤).
        App.Settings.ShowPivot = false;
        var m = k.Main(path);
        ToolFileHelp.Canvas(m).SetZoom(zoom);
        k.Settle(300);
        var s = ToolFileHelp.SpriteRect(m);
        var crop = new Rect(Math.Round(s.Center.X - w / 2.0), Math.Round(s.Center.Y - h / 2.0), w, h);
        return (m, new ClipRecorder(k, m, crop, frameMs: 40) { Cursor = ClipCursor.Cross });
    }

    /// <summary>그림 픽셀 (<paramref name="x"/>, <paramref name="y"/>) 가운데의 창 좌표(소수 = 픽셀 안 자리).</summary>
    private static Point P(MainForm m, double x, double y) => ToolFileHelp.At(m, x + 0.5, y + 0.5);

    /// <summary><paramref name="x0"/>~<paramref name="x1"/>를 지나는 물결(가운데 <paramref name="y"/>, 높이 <paramref name="amp"/>, <paramref name="waves"/>번 출렁임).</summary>
    private static List<Point> Wave(MainForm m, double x0, double x1, double y, double amp, double waves, double phase = 0)
    {
        var list = new List<Point>();
        for (int i = 0; i <= 60; i++)
        {
            double t = i / 60.0;
            list.Add(P(m, x0 + (x1 - x0) * t, y - amp * Math.Sin(phase + t * waves * 2 * Math.PI)));
        }
        return list;
    }

    private static PixelImage Fill(int w, int h, Func<int, int, Color32> color)
    {
        var img = new PixelImage(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                img.Pixels[y * w + x] = color(x, y);
        return img;
    }

    /// <summary>연필: 왼쪽 버튼으로 기본색(초록), 오른쪽 버튼으로 보조색(보라) 물결 — 기본 픽셀 잇기(ㄱ자)라 계단이 변으로 붙는다.</summary>
    [Shot("clip-tools-pencil")]
    public static void Pencil(ShotKit k)
    {
        var (m, rec) = CanvasClip(k, new PixelImage(32, 16));
        using (rec)
        {
            var ctx = ToolFileHelp.Ctx(m);
            ctx.Primary = Green;
            ctx.Secondary = Purple;
            var top = Wave(m, 2, 28, 4.5, 2, 1.25, 0.6);
            rec.Place(top[0] + new Vector(-30, 24));
            rec.Hold(500);
            rec.Move(top[0], 450);
            rec.Down();
            rec.Trace(top, 1600);
            rec.Up();
            rec.Hold(350);
            var bottom = Wave(m, 4, 29, 11, 2, 1.25, 3.4);
            rec.Move(bottom[0], 500);
            rec.Down(MouseButton.Right);
            rec.Trace(bottom, 1600);
            rec.Up();
            rec.Hold(250);
            rec.Move(bottom[^1] + new Vector(14, 22), 400);
            rec.Hold(1500);
            rec.Save("docs/assets/guide/tools-pencil", ClipFormat.WebP);
        }
    }

    /// <summary>연필 직선: 짧게 그린 뒤 Shift를 누른 채(그어질 직선이 반투명하게 미리 보임) 클릭해 잇고, 마지막에는 클릭한 채 끌어 이어 그린다.</summary>
    [Shot("clip-tools-pencil-line")]
    public static void PencilLine(ShotKit k)
    {
        var (m, rec) = CanvasClip(k, new PixelImage(32, 16));
        using (rec)
        {
            var ctx = ToolFileHelp.Ctx(m);
            ctx.Primary = Green;
            rec.Place(P(m, 2, 5) + new Vector(-20, 30));
            rec.Hold(400);
            rec.Move(P(m, 2, 4), 400);
            rec.Down();
            rec.Trace([P(m, 3, 3), P(m, 5, 2), P(m, 7, 2.2), P(m, 9, 3)], 600);
            rec.Up();
            rec.Hold(400);
            rec.KeyDown(Key.LeftShift);
            rec.Modifiers = RawInputModifiers.Shift;
            foreach (var (x, y) in new[] { (28, 3), (28, 12), (8, 12) })
            {
                rec.Move(P(m, x, y), 650);
                rec.Hold(450);
                rec.Down();
                rec.Hold(150);
                rec.Up();
                rec.Hold(350);
            }
            // 마지막 Shift+클릭은 누른 채 끌어 직선 끝에서 자유롭게 이어 그린다.
            rec.Move(P(m, 12, 7), 600);
            rec.Hold(400);
            rec.Down();
            rec.Hold(120);
            rec.Modifiers = RawInputModifiers.None;
            rec.KeyUp(Key.LeftShift);
            rec.Trace([P(m, 14, 6), P(m, 16, 6.5), P(m, 18, 8), P(m, 20, 8.5), P(m, 22, 7.5)], 900);
            rec.Up();
            rec.Hold(250);
            rec.Move(P(m, 24, 10) + new Vector(10, 16), 400);
            rec.Hold(1500);
            rec.Save("docs/assets/guide/tools-pencil-line", ClipFormat.WebP);
        }
    }

    /// <summary>픽셀 퍼펙트: 같은 곡선을 끄고(위 — 기본 ㄱ자 잇기, 꺾이는 곳마다 겹 픽셀) 켜고(아래 — 대각선으로 한 픽셀 두께) 그린다.</summary>
    [Shot("clip-tools-pencil-perfect")]
    public static void PencilPerfect(ShotKit k)
    {
        var (m, rec) = CanvasClip(k, new PixelImage(32, 16));
        using (rec)
        {
            var ctx = ToolFileHelp.Ctx(m);
            ctx.Primary = Purple;
            ctx.PixelPerfect = false;
            var top = Wave(m, 2, 29, 4, 2.2, 1.5, 0.3);
            rec.Place(top[0] + new Vector(-20, 30));
            rec.Hold(500);
            rec.Move(top[0], 400);
            rec.Down();
            rec.Trace(top, 1700);
            rec.Up();
            rec.Hold(500);
            ctx.PixelPerfect = true;
            var bottom = Wave(m, 2, 29, 11.5, 2.2, 1.5, 0.3);
            rec.Move(bottom[0], 500);
            rec.Down();
            rec.Trace(bottom, 1700);
            rec.Up();
            rec.Hold(250);
            rec.Move(bottom[^1] + new Vector(10, 18), 400);
            rec.Hold(1600);
            rec.Save("docs/assets/guide/tools-pencil-perfect", ClipFormat.WebP);
        }
    }

    /// <summary>지우개: 회색 그라데이션을 원 브러시(3)로 문질러 지우고, Shift를 누른 채 클릭해 직선으로 지운다.</summary>
    [Shot("clip-tools-eraser")]
    public static void Eraser(ShotKit k)
    {
        App.Settings.EraserBrushSize = 3;
        App.Settings.EraserBrushShape = BrushShape.Circle;
        var gradient = Fill(32, 16, (x, _) => { byte v = (byte)Math.Round(x * 255 / 31.0); return new Color32(v, v, v); });
        var (m, rec) = CanvasClip(k, gradient);
        using (rec)
        {
            ToolFileHelp.Tool(k, "지우개");
            rec.Place(P(m, 2, 3) + new Vector(-20, 30));
            rec.Hold(500);
            rec.Move(P(m, 2, 3), 400);
            rec.Down();
            rec.Trace([P(m, 8, 3), P(m, 14, 2.6), P(m, 20, 3.4), P(m, 26, 3), P(m, 28, 5), P(m, 28.4, 8), P(m, 27, 11)], 1900);
            rec.Up();
            rec.Hold(400);
            rec.KeyDown(Key.LeftShift);
            rec.Modifiers = RawInputModifiers.Shift;
            foreach (var (x, y) in new[] { (18, 12), (6, 8) })
            {
                rec.Move(P(m, x, y), 650);
                rec.Hold(450);
                rec.Down();
                rec.Hold(150);
                rec.Up();
                rec.Hold(350);
            }
            rec.Modifiers = RawInputModifiers.None;
            rec.KeyUp(Key.LeftShift);
            rec.Move(P(m, 3, 12) + new Vector(0, 10), 400);
            rec.Hold(1500);
            rec.Save("docs/assets/guide/tools-eraser", ClipFormat.WebP);
        }
    }

    /// <summary>지우개 채널 R만: 빨강·초록·파랑 면을 문지르면 빨강은 검정이 되고 초록은 그대로, 파랑은 섞인 빨강만 빠진다(투명해지지 않음).</summary>
    [Shot("clip-tools-eraser-channels")]
    public static void EraserChannels(ShotKit k)
    {
        App.Settings.EraserBrushSize = 3;
        App.Settings.EraserBrushShape = BrushShape.Circle;
        App.Settings.EraserRed = true;
        App.Settings.EraserGreen = false;
        App.Settings.EraserBlue = false;
        var red = new Color32(230, 0, 0);
        var green = new Color32(0, 112, 0);
        var blue = new Color32(70, 40, 250);
        var art = Fill(32, 16, (x, y) => y < 5 ? green : x < 16 ? red : blue);
        var (m, rec) = CanvasClip(k, art, 376, 186);
        using (rec)
        {
            ToolFileHelp.Tool(k, "지우개");
            rec.Place(P(m, 4, 12) + new Vector(-20, 20));
            rec.Hold(500);
            rec.Move(P(m, 4, 12), 400);
            rec.Down();
            rec.Trace([P(m, 7, 9), P(m, 10, 6), P(m, 12, 2.5), P(m, 14, 6.5), P(m, 15, 10), P(m, 18, 12), P(m, 21, 9), P(m, 23, 3), P(m, 26, 7.5), P(m, 28, 11)], 2600);
            rec.Up();
            rec.Hold(300);
            rec.Move(P(m, 3, 7), 450);
            rec.Down();
            rec.Trace([P(m, 6, 13), P(m, 9, 9), P(m, 12, 13)], 1000);
            rec.Up();
            rec.Hold(250);
            rec.Move(P(m, 13, 14) + new Vector(12, 14), 400);
            rec.Hold(1600);
            rec.Save("docs/assets/guide/tools-eraser-channels", ClipFormat.WebP);
        }
    }

    /// <summary><paramref name="w"/>×<paramref name="h"/> 빈 그림 가운데에 빨간 하트(11×10, <see cref="ToolFileHelp.HeartPng"/>)를 놓는다.</summary>
    private static PixelImage HeartOn(ShotKit k, int w, int h)
    {
        var heart = PngIO.Load(ToolFileHelp.HeartPng(Path.Combine(k.WorkDir, "heart.png")));
        var img = new PixelImage(w, h);
        int ox = (w - heart.Width) / 2, oy = (h - heart.Height) / 2;
        for (int y = 0; y < heart.Height; y++)
            for (int x = 0; x < heart.Width; x++)
                img.Pixels[(oy + y) * w + ox + x] = heart.Pixels[y * heart.Width + x];
        return img;
    }

    /// <summary>
    /// 지금 셀 변형(Ctrl+T, 파란 상자): 하트를 열고 바깥 띠를 끌어 돌리기, 변 손잡이를 끌어 늘리기, Ctrl+모서리 끌기로 자유 변형,
    /// 안쪽 우클릭 끌기로 그림만 옮기기(회전 중심은 제자리), 안쪽 우클릭 메뉴에서 가로로 뒤집기, Enter로 적용.
    /// </summary>
    [Shot("clip-tools-transform")]
    public static void Transform(ShotKit k)
    {
        var (m, rec) = CanvasClip(k, HeartOn(k, 32, 20), 384, 240);
        using (rec)
        {
            var ctx = ToolFileHelp.Ctx(m);
            rec.Cursor = ClipCursor.Arrow;
            k.Command("편집/변형(회전·크기)…");
            ctx.ResetTransformPivot();
            k.Settle(200);
            (double X, double Y)[] Corners() => ctx.TransformBox!.Value.Corners(ctx.TransformParams);
            Point At((double X, double Y) c) => ToolFileHelp.At(m, c.X, c.Y);
            Point Mid((double X, double Y) a, (double X, double Y) b) => ToolFileHelp.At(m, (a.X + b.X) / 2, (a.Y + b.Y) / 2);
            var start = Corners();
            rec.Place(At(start[2]) + new Vector(40, 30));
            rec.Hold(700);
            // 1) 바깥 띠(오른쪽 위 꼭짓점 바로 바깥)를 끌어 돌린다.
            var c = Corners();
            var outside = At(c[1]) + new Vector(12, -12);
            rec.Drag(outside, outside + new Vector(26, 56), 1000);
            rec.Hold(500);
            // 2) 왼쪽 변 손잡이를 바깥으로 끌어 늘린다(오른쪽 변 손잡이는 회전 중심 크기 손잡이의 X 네모와 겹친다).
            c = Corners();
            var left = Mid(c[3], c[0]);
            var outward = left - Mid(c[1], c[2]);
            outward /= Math.Sqrt(outward.X * outward.X + outward.Y * outward.Y);
            rec.Drag(left, left + outward * 40, 900);
            rec.Hold(500);
            // 3) Ctrl+모서리 끌기 = 자유 변형(그 꼭짓점만).
            c = Corners();
            var corner = At(c[3]);
            rec.Move(corner, 500);
            rec.KeyDown(Key.LeftCtrl);
            rec.Modifiers = RawInputModifiers.Control;
            rec.Hold(300);
            rec.Down();
            rec.Move(corner + new Vector(-30, 26), 900);
            rec.Up();
            rec.Modifiers = RawInputModifiers.None;
            rec.KeyUp(Key.LeftCtrl);
            rec.Hold(500);
            // 4) 안쪽 우클릭 끌기 = 그림만 옮기기(회전 중심은 제자리). 회전 중심 손잡이 막대(오른쪽으로 뻗음)를 피해 가운데 왼쪽에서 끈다.
            c = Corners();
            var inside = ToolFileHelp.At(m, c.Average(p => p.X), c.Average(p => p.Y)) + new Vector(-24, 6);
            rec.Drag(inside, inside + new Vector(-36, -12), 900, MouseButton.Right);
            rec.Hold(500);
            // 5) 안쪽 우클릭 = 메뉴 → 가로로 뒤집기.
            c = Corners();
            // 메뉴가 녹화 영역 안에 다 보이게 상자 위쪽을 누른다.
            inside = ToolFileHelp.At(m, c.Average(p => p.X), c.Average(p => p.Y)) + new Vector(-6, -48);
            rec.Click(inside, 500, MouseButton.Right, afterMs: 700);
            var flip = rec.At(MenuItemNamed(Chickxel.App.Localization.UiStrings.Transform_FlipHorizontal));
            rec.Move(flip, 600);
            rec.Hold(300);
            rec.Click(flip, 0, afterMs: 800);
            // 6) Enter = 적용.
            rec.Key(Key.Enter, afterMs: 400);
            rec.Move(rec.Pointer + new Vector(30, 40), 400);
            rec.Hold(1500);
            rec.Save("docs/assets/guide/tools-transform", ClipFormat.WebP);
        }
    }

    /// <summary>
    /// 캔버스 크기 모드(Ctrl+Alt+C): 오른쪽 손잡이 끌기 = 늘리기(그림도), 왼쪽 손잡이 우클릭 끌기 = 여백(노란 테두리), 아래 손잡이 우클릭 끌기 = 잘라 내기(흐리게),
    /// 그림 안쪽 끌기 = 옮기기, Ctrl+오른쪽 위 손잡이 끌기 = 원근으로 기울이기. 적용하지 않고 끝(Enter는 화면을 다시 맞춤).
    /// </summary>
    [Shot("clip-tools-canvas-size")]
    public static void CanvasSize(ShotKit k)
    {
        var (m, rec) = CanvasClip(k, HeartOn(k, 20, 14), 480, 300);
        using (rec)
        {
            var ctx = ToolFileHelp.Ctx(m);
            rec.Cursor = ClipCursor.Arrow;
            k.Command("편집/캔버스 크기…");
            k.Settle(200);
            Point At(double x, double y) => ToolFileHelp.At(m, x, y);
            var cv = ctx.CanvasResizeCanvas;
            rec.Place(At(cv.Right, cv.Bottom) + new Vector(40, 30));
            rec.Hold(700);
            // 1) 오른쪽 손잡이 끌기 = 늘리기(그림도 함께).
            cv = ctx.CanvasResizeCanvas;
            var right = At(cv.Right, cv.Y + cv.Height / 2.0);
            rec.Drag(right, right + new Vector(4 * Zoom, 0), 900);
            rec.Hold(500);
            // 2) 왼쪽 손잡이 우클릭 끌기 = 여백(캔버스 가장자리만, 노란 테두리).
            cv = ctx.CanvasResizeCanvas;
            var left = At(cv.X, cv.Y + cv.Height / 2.0);
            rec.Move(left, 500);
            rec.Down(MouseButton.Right);
            rec.Move(left - new Vector(3 * Zoom, 0), 800);
            rec.Hold(400);
            rec.Up();
            rec.Hold(400);
            // 3) 아래 손잡이 우클릭 끌기로 위로 = 아래를 잘라 냄(잘릴 부분이 흐리게).
            cv = ctx.CanvasResizeCanvas;
            var bottom = At(cv.X + cv.Width / 2.0, cv.Bottom);
            rec.Drag(bottom, bottom - new Vector(0, 3 * Zoom), 800, MouseButton.Right);
            rec.Hold(500);
            // 4) 그림 안쪽 끌기 = 옮기기(그림 사각형은 새 캔버스 좌표).
            cv = ctx.CanvasResizeCanvas;
            var img = ctx.CanvasResizeImage;
            var inside = At(cv.X + img.X + img.Width / 2.0, cv.Y + img.Y + img.Height / 2.0);
            rec.Drag(inside, inside + new Vector(0, 2 * Zoom), 700);
            rec.Hold(500);
            // 5) Ctrl+오른쪽 위 손잡이 끌기 = 그 꼭짓점만(그림이 원근으로 기욺).
            cv = ctx.CanvasResizeCanvas;
            var corner = At(cv.Right, cv.Y);
            rec.Move(corner, 500);
            rec.KeyDown(Key.LeftCtrl);
            rec.Modifiers = RawInputModifiers.Control;
            rec.Hold(300);
            rec.Down();
            rec.Move(corner + new Vector(-2 * Zoom, 3 * Zoom), 900);
            rec.Up();
            rec.Modifiers = RawInputModifiers.None;
            rec.KeyUp(Key.LeftCtrl);
            rec.Hold(400);
            rec.Move(rec.Pointer + new Vector(40, 30), 400);
            rec.Hold(1500);
            rec.Save("docs/assets/guide/tools-canvas-size", ClipFormat.WebP);
        }
    }

    // ───────────── 숫자 칸 ─────────────

    /// <summary>숫자 칸 우클릭 목록에서 지금 값이 아닌 예시 값 하나(<paramref name="label"/>로 시작하는 항목, 없으면 지금 값 다음 항목).</summary>
    private static MenuItem PresetItem(string? label)
    {
        var items = ShotKit.OpenPopups.Where(p => p.Child is not null)
            .SelectMany(p => ShotKit.All<MenuItem>(p.Child!))
            .Where(i => i.IsEffectivelyVisible && i.ToggleType == MenuItemToggleType.Radio).ToList();
        if (items.Count == 0) throw new InvalidOperationException("no preset list");
        static string Text(MenuItem i) => (i.Header as TextBlock)?.Text ?? i.Header?.ToString() ?? "";
        if (label is not null && items.FirstOrDefault(i => Text(i) == label || Text(i).StartsWith(label + " ", StringComparison.Ordinal)) is { } exact) return exact;
        int current = items.FindIndex(i => i.IsChecked);
        return items[(current + 1) % items.Count];
    }

    /// <summary>
    /// 숫자 칸 다루기: <paramref name="a"/>의 오른쪽 끝 위 단추 두 번·아래 단추 한 번(한 칸씩), 단추 위에서 위로 끌었다 내리기,
    /// 우클릭 목록에서 <paramref name="preset"/> 고르기, 그다음 <paramref name="b"/>의 숫자를 눌러 <paramref name="typed"/> 입력 + Enter.
    /// </summary>
    private static void NumberScene(ClipRecorder rec, NumericUpDown a, NumericUpDown b, string? preset, string typed)
    {
        var spin = rec.BoundsOf((Control)a.InnerRightContent!);
        var up = new Point(spin.Center.X, spin.Y + spin.Height * 0.27);
        var down = new Point(spin.Center.X, spin.Y + spin.Height * 0.75);
        rec.Cursor = ClipCursor.Arrow;
        rec.Hold(700);
        // 위 단추 두 번, 아래 단추 한 번.
        rec.Move(up, 650);
        rec.Cursor = ClipCursor.SizeNS;
        rec.Hold(400);
        rec.Click(up, 0, pressMs: 200, afterMs: 500);
        rec.Click(up, 0, pressMs: 200, afterMs: 500);
        rec.Move(down, 250);
        rec.Hold(300);
        rec.Click(down, 0, pressMs: 200, afterMs: 700);
        // 단추 위에서 위로 끌면 커지고 다시 내리면 작아진다(3px마다 한 칸).
        rec.Move(spin.Center, 200);
        rec.Down();
        rec.Hold(250);
        rec.Move(spin.Center - new Vector(0, 36), 1300, ease: false);
        rec.Hold(350);
        rec.Move(spin.Center - new Vector(0, 15), 800, ease: false);
        rec.Hold(300);
        rec.Up();
        rec.Hold(700);
        // 우클릭 목록에서 고르기.
        var field = rec.BoundsOf(a);
        var text = new Point(field.X + Math.Min(22, field.Width / 3), field.Center.Y);
        rec.Cursor = ClipCursor.Arrow;
        rec.Move(text, 550);
        rec.Cursor = ClipCursor.IBeam;
        rec.Hold(300);
        rec.Click(text, 0, MouseButton.Right, pressMs: 150, afterMs: 700);
        var item = rec.At(PresetItem(preset));
        rec.Cursor = ClipCursor.Arrow;
        rec.Move(item, 600);
        rec.Hold(400);
        rec.Click(item, 0, pressMs: 150, afterMs: 900);
        // 숫자를 눌러 입력(전체 선택된 채로 치면 바뀜) + Enter.
        var other = rec.BoundsOf(b);
        var typeAt = new Point(other.X + Math.Min(22, other.Width / 3), other.Center.Y);
        rec.Move(typeAt, 600);
        rec.Cursor = ClipCursor.IBeam;
        rec.Hold(300);
        rec.Click(typeAt, 0, pressMs: 150, afterMs: 700);
        rec.Type(typed, 220);
        rec.Hold(400);
        rec.Key(Key.Enter, afterMs: 900);
        rec.Cursor = ClipCursor.Arrow;
        rec.Move(typeAt + new Vector(70, 60), 500);
        rec.Hold(1500);
    }

    /// <summary>앱 도움말 '숫자 칸과 메뉴 다루기' 움짤(한국어 화면, 432×442): 도구 설정 · 연필의 크기 칸.</summary>
    [Shot("clip-screen-common-controls")]
    public static void CommonControls(ShotKit k)
    {
        ShotKit.UseLanguage(Chickxel.App.Localization.UiLanguage.Korean);
        App.Settings.RightWidth = 330;
        App.Settings.BrushSize = 4;
        var m = k.Main(ToolFileHelp.Sample(k));
        ToolFileHelp.Tool(k, "연필");
        var options = ToolFileHelp.Options(m);
        var size = ShotKit.Get<NumericUpDown>(options, "_sizeNum");
        var title = ShotKit.Bounds(ShotKit.Get<Control>(options, "_title"), m);
        var dock = ShotKit.Bounds(options, m);
        var crop = new Rect(dock.Right + 2 - 432, title.Y - 46, 432, 442);
        using var rec = new ClipRecorder(k, m, crop, frameMs: 50);
        rec.Place(new Point(crop.X + 300, crop.Y + 300));
        NumberScene(rec, size, size, "8", "3");
        rec.Save("docs/assets/guide/screen-common-controls", ClipFormat.WebP);
    }

    /// <summary>홈페이지 '숫자 칸' 움짤(영어 화면, 512×1031 — 창 오른쪽 세로 띠, 제목 줄 포함): 피벗 도구의 X·Y 칸.</summary>
    [Shot("clip-feature-number-field")]
    public static void NumberField(ShotKit k)
    {
        var m = ScreenDemo.Open(k, width: 1400, height: 1031 - ShotKit.TitleHeight);
        ScreenDemo.Build(k, m, group: false);
        ToolFileHelp.Tool(k, "피벗");
        var options = ToolFileHelp.Options(m);
        var x = ShotKit.Get<NumericUpDown>(options, "_pivotX");
        var y = ShotKit.Get<NumericUpDown>(options, "_pivotY");
        var crop = new Rect(m.ClientSize.Width - 512, 0, 512, m.ClientSize.Height);
        using var rec = new ClipRecorder(k, m, crop, titleBar: true, frameMs: 60) { TitleFilter = PrettyTitle(k) };
        rec.Place(new Point(crop.X + 380, ShotKit.Bounds(x, m).Y + 160));
        NumberScene(rec, x, y, null, "90");
        rec.Save("docs/assets/feature-number-field", ClipFormat.Gif);
    }

    /// <summary>창 제목의 샷 작업 폴더 경로를 그림에 쓰는 예시 경로(<see cref="ScreenDemo.ScrubPaths"/>와 같음)로.</summary>
    private static Func<string, string> PrettyTitle(ShotKit k)
    {
        var real = Path.Combine(k.WorkDir, ScreenDemo.FolderName);
        return t => t.Replace(real, @"D:\MyGame\Assets\" + ScreenDemo.FolderName, StringComparison.OrdinalIgnoreCase);
    }

    // ───────────── 홈페이지 기능 영상(1280×688 = 1280×656 창 + 제목 줄, 영어 화면) ─────────────

    private static Control TimelineGrid(MainForm m) => ShotKit.Get<Control>(ShotKit.Get<Control>(m, "_timeline"), "_grid");

    /// <summary>타임라인 레이어 이름 칸(이름 글자 쪽)의 창 좌표.</summary>
    private static Point LayerName(MainForm m, string name)
    {
        var p = ScreenDemo.Project(m);
        int y = (int)ShotKit.Call(TimelineGrid(m), "LayerY", p.IndexOf(p.Layers.First(l => l.Name == name)))!;
        return TimelineGrid(m).TranslatePoint(new Point(110, y + 18), m)!.Value;
    }

    /// <summary>열린 메뉴에서 글자가 <paramref name="text"/>인 항목.</summary>
    private static MenuItem MenuItemNamed(string text)
        => ShotKit.OpenPopups.Where(p => p.Child is not null).SelectMany(p => ShotKit.All<MenuItem>(p.Child!))
               .FirstOrDefault(i => i.IsEffectivelyVisible && ((i.Header as TextBlock)?.Text ?? i.Header as string) == text)
           ?? throw new InvalidOperationException("no menu item " + text);

    /// <summary>
    /// 피벗 연동: 피벗 도구로 몸 레이어 피벗을 발밑으로 끌고, 다른 레이어(그림자)·그룹(부위마다 파란 점)을 골라 레이어마다 따로인 피벗을 보이고,
    /// 타임라인 캔버스 칩 글자로 캔버스 피벗(내보내기)을 고친 뒤, 몸 레이어를 캔버스 피벗 대표 레이어(이름 앞 왕관)로 정한다.
    /// </summary>
    [Shot("clip-feature-pivot")]
    public static void Pivot(ShotKit k)
    {
        // 낮은 창(1280×656)에서 그림이 크게 보이게: 그룹을 접어 타임라인을 줄이고 3배로.
        App.Settings.BottomHeight = 218;
        var m = ScreenDemo.OpenFolder(k, width: 1280, height: 656);
        ScreenDemo.Build(k, m);
        var ctx = ScreenDemo.Ctx(m);
        var p = ScreenDemo.Project(m);
        p.SetLayerCollapsed(p.IndexOf(p.Layers.First(l => l.Name == "Props")), true);
        k.Settle(200);
        ToolFileHelp.Canvas(m).SetZoom(3);
        var options = ToolFileHelp.Options(m);
        // 낮은 창이라 도구 막대가 스크롤된다: 피벗 칸(아래쪽 묶음)이 보이게 미리 내려 둔다.
        var slot = ShotKit.Get<List<ToolSlotButton>>(m, "_toolSlots").First(s => s.Contains(ToolKind.Pivot));
        slot.SetCurrent(ToolKind.Pivot);
        slot.BringIntoView();
        k.Settle(300);
        using var rec = new ClipRecorder(k, m, new Rect(0, 0, 1280, 656), titleBar: true, frameMs: 42) { TitleFilter = PrettyTitle(k) };
        rec.Place(new Point(700, 300));
        rec.Hold(600);

        // 피벗 도구(도구 막대 칸).
        rec.Click(rec.At(slot), 700, pressMs: 0, afterMs: 600);
        if (ctx.Tool != ToolKind.Pivot) throw new InvalidOperationException("pivot tool not selected: " + ctx.Tool);

        // 몸 레이어(지금 레이어)의 피벗을 발밑으로 끈다.
        var (bx, by) = ctx.Pivot.ToLocalPixel(p.Width, p.Height);
        rec.Move(ToolFileHelp.At(m, bx, by), 700);
        rec.Hold(300);
        rec.Down();
        rec.Hold(200);
        rec.Move(ToolFileHelp.At(m, p.Width / 2.0, p.Height - 3), 1000);
        rec.Hold(250);
        rec.Up();
        rec.Hold(1000);

        // 다른 레이어는 피벗이 따로: 그림자 → 5×5 단추로 아래 가운데, 그룹 → 부위마다 파란 점.
        rec.Click(LayerName(m, "Shadow"), 800, afterMs: 900);
        var presets = ShotKit.Get<Button[]>(options, "_presetButtons");
        rec.Click(rec.At(presets[4 * 5 + 2]), 800, afterMs: 1100);
        rec.Click(LayerName(m, "Props"), 800, afterMs: 1500);
        rec.Click(LayerName(m, "Body"), 700, afterMs: 900);

        // 캔버스 칩 글자 = 캔버스 피벗(시트·Unity 내보내기).
        var chip = TimelineGrid(m).TranslatePoint(new Point(60, 35), m)!.Value;
        rec.Cursor = ClipCursor.Arrow;
        rec.Move(chip, 800);
        rec.Cursor = ClipCursor.Hand;
        rec.Hold(300);
        rec.Click(chip, 0, afterMs: 1000);
        if (!ctx.IsPivotCanvasTarget) throw new InvalidOperationException("canvas pivot not targeted");
        rec.Cursor = ClipCursor.Arrow;
        var (cx, cy) = ctx.Pivot.ToLocalPixel(p.Width, p.Height);
        rec.Move(ToolFileHelp.At(m, cx, cy), 700);
        rec.Down();
        rec.Hold(150);
        rec.Move(ToolFileHelp.At(m, p.Width / 2.0, p.Height), 900);
        rec.Hold(200);
        rec.Up();
        rec.Hold(900);

        // 몸 레이어를 캔버스 피벗 대표 레이어로(이름 앞 왕관, 캔버스 피벗이 그 레이어 피벗을 따름).
        var body = LayerName(m, "Body");
        rec.Move(body, 800);
        rec.Hold(250);
        rec.Click(body, 0, MouseButton.Right, afterMs: 700);
        var item = rec.At(MenuItemNamed(Chickxel.App.Localization.UiStrings.Timeline_PivotLayerSet));
        rec.Move(item, 800);
        rec.Hold(500);
        rec.Click(item, 0, afterMs: 400);
        if (p.PivotLayer?.Name != "Body") throw new InvalidOperationException("representative layer not set");
        rec.Move(body + new Vector(160, -150), 700);
        rec.MarkPoster();
        rec.Hold(2600);
        rec.Save("docs/assets/feature-pivot", ClipFormat.Mp4);
    }

    /// <summary>
    /// 팔레트로 색 바꾸기: 차가운 색 팔레트의 메뉴 단추 → 팔레트 색으로 변환… → 창에서 대상, 색 고르는 규칙(가장 가까운 색 + 색 거리 OKLab,
    /// 밝기 순서, 색상 먼저), 디더링을 바꿔 가며 전·후 미리보기를 보고 변환한다.
    /// </summary>
    [Shot("clip-feature-convert")]
    public static void Convert(ShotKit k)
    {
        App.Settings.BottomHeight = 218;
        var m = ScreenDemo.OpenFolder(k, width: 1280, height: 656);
        ScreenDemo.Build(k, m, group: false);
        ToolFileHelp.Canvas(m).SetZoom(3);
        var colors = ShotKit.Get<ColorPanel>(m, "_colors");
        Color32 Hex(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        var frost = new[] { 0x0B132Bu, 0x1C2541u, 0x3A506Bu, 0x0F4C75u, 0x3282B8u, 0x5BC0BEu, 0x6FFFE9u, 0xBBE1FAu, 0xF0F8FFu, 0x4A4E69u, 0x9A8C98u, 0xC9ADA7u }.Select(Hex).ToList();
        // 쌓인 팔레트는 접어 두고 맨 아래에 바꿀 팔레트를 둔다(낮은 창에서도 머리글이 보이게).
        colors.SetPalettes([.. colors.Palettes.Select(pp => pp with { Collapsed = true }), new NamedPalette("Frost", frost)]);
        k.Settle(300);
        var sections = ShotKit.Get<System.Collections.IList>(colors, "_sections").Cast<object>().ToList();
        ShotKit.Call(colors, "SetActive", sections[^1]);
        k.Settle(300);
        var menuButton = ShotKit.Get<Control>(sections[^1], "MenuButton");

        using var rec = new ClipRecorder(k, m, new Rect(0, 0, 1280, 656), titleBar: true, frameMs: 42) { TitleFilter = PrettyTitle(k) };
        rec.Place(new Point(760, 300));
        rec.Hold(700);
        rec.Click(rec.At(menuButton), 800, pressMs: 0, afterMs: 600);
        var item = rec.At(MenuItemNamed(Chickxel.App.Localization.UiStrings.S_ColorPanel_SectionMenu_65C4F22AE2));
        rec.Move(item, 700);
        rec.Hold(450);
        k.Dialog(() => rec.PressAndRelease(item, 0, pressMs: 0), w =>
        {
            // 화면 높이에 맞춰 줄어드는 창처럼(낮은 창 안에 들어오게) 높이를 막고 본문은 스크롤.
            w.MaxHeight = 656 - ShotKit.TitleHeight - 8;
            ShotKit.Pump(300);
            rec.Hold(900);
            RadioButton[] rules = ShotKit.Get<RadioButton[]>(w, "_rules");
            void Pick(Control c, int after = 1300) => rec.Click(rec.At(c), 650, pressMs: 120, afterMs: after);
            Pick(ShotKit.Get<Control>(w, "_layer"), 700);
            // 본문을 내려 전·후 미리보기와 색 수가 다 보이게(휠로 내리듯 몇 프레임에 걸쳐).
            var scroll = ShotKit.Get<ScrollViewer>(w, "_bodyScroll");
            double max = Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height);
            for (int i = 1; i <= 8; i++)
            {
                scroll.Offset = new Vector(0, max * i / 8);
                rec.Hold(42);
            }
            rec.Hold(500);
            // 색 고르는 규칙: 가장 가까운 색의 색 거리 → OKLab, 밝기 순서, 색상 먼저.
            var distance = ShotKit.Get<ComboBox>(w, "_distance");
            Pick(distance, 600);
            var oklab = ShotKit.OpenPopups.Where(p => p.Child is not null).SelectMany(p => ShotKit.All<ComboBoxItem>(p.Child!)).ElementAt(1);
            Pick(oklab, 1200);
            Pick(rules[1]);
            Pick(rules[3]);
            Pick(ShotKit.Get<Control>(w, "_bayer"));
            Pick(ShotKit.Get<Control>(w, "_noDither"), 700);
            Pick(rules[1], 1200);
            rec.PressAndRelease(rec.At(ShotKit.Get<Button>(w, "OkButton")), 700, pressMs: 150);
        }, settleMs: 600);
        rec.Hold(500);
        rec.Move(new Point(880, 250), 700);
        rec.MarkPoster();
        rec.Hold(2600);
        rec.Save("docs/assets/feature-convert", ClipFormat.Mp4);
    }

    /// <summary>타임라인 칸(레이어 <paramref name="name"/> × 프레임 <paramref name="frame"/>) 가운데의 창 좌표.</summary>
    private static Point CellCenter(MainForm m, string name, int frame)
    {
        var p = ScreenDemo.Project(m);
        var grid = TimelineGrid(m);
        int y = (int)ShotKit.Call(grid, "LayerY", p.IndexOf(p.Layers.First(l => l.Name == name)))!;
        int x = (int)ShotKit.Call(grid, "FrameX", frame)!;
        return grid.TranslatePoint(new Point(x + 21, y + 18), m)!.Value;
    }

    /// <summary>
    /// 효과 목록에서 끌어 넣기: 도구 막대의 효과 단추로 효과 목록을 열고, 몸 레이어의 칸들을 끌어 골라 둔 뒤 외곽선 상자를 그 칸으로 끌어 놓는다
    /// (효과 창 없이 고른 프레임 범위에 들어감 — 타임라인에 효과 줄이 펼쳐짐). 끝으로 재생해 모든 프레임에 들어간 것을 보인다.
    /// </summary>
    [Shot("clip-feature-effect-drop")]
    public static void EffectDrop(ShotKit k)
    {
        App.Settings.BottomHeight = 240;
        var m = ScreenDemo.OpenFolder(k, width: 1280, height: 656);
        ScreenDemo.Build(k, m, group: false);
        // 파일 칸은 닫아 두어 효과 목록이 맨 왼쪽 칸을 채우게.
        ShotKit.Call(m, "SetLeftPanes", false, false, false);
        k.Settle(300);
        ToolFileHelp.Canvas(m).SetZoom(3);
        k.Settle(300);
        var p = ScreenDemo.Project(m);
        var body = p.Layers.First(l => l.Name == "Body");
        using var rec = new ClipRecorder(k, m, new Rect(0, 0, 1280, 656), titleBar: true, frameMs: 42) { TitleFilter = PrettyTitle(k) };
        rec.Place(new Point(700, 300));
        rec.Hold(700);

        // ① 도구 막대의 효과 단추 → 맨 왼쪽 칸에 효과 목록.
        var button = ShotKit.Get<Control>(m, "_tbEffects");
        rec.Click(rec.At(button), 800, pressMs: 120, afterMs: 1200);
        var panel = ShotKit.Get<Control>(m, "_effectList");
        if (!panel.IsEffectivelyVisible) throw new InvalidOperationException("effect list not shown");

        // ② 몸 레이어의 1~4프레임 칸을 끌어 고른다(넣을 프레임 범위 — 5·6프레임은 그대로라 재생하면 차이가 보임).
        rec.Drag(CellCenter(m, "Body", 0), CellCenter(m, "Body", 3), 900);
        // 지금 프레임을 2프레임(터지기가 퍼지기 시작한 프레임)으로 — 끄는 동안 넣은 모습 미리보기가 캔버스에 잘 보이도록(고른 칸은 그대로).
        ScreenDemo.Ctx(m).SetCurrent(p.IndexOf(body), 1);
        rec.Hold(700);

        // ③ 터지기 상자를 고른 칸으로 끌어 놓는다(움직이는 효과라 재생하면 넣은 범위가 잘 보임).
        var tile = ShotKit.All<Control>(panel).First(c => c.GetType().Name == "EffectTile" && c.IsEffectivelyVisible
            && ((string)c.GetType().GetProperty("Title")!.GetValue(c)!).Contains("Explode", StringComparison.OrdinalIgnoreCase));
        rec.Move(rec.At(tile), 800);
        rec.Hold(400);
        // 끄는 동안 칸 위에 머물러 넣은 모습 미리보기(캔버스·미리보기 창)가 보이게 한 뒤 놓는다.
        rec.Move(rec.At(tile));
        rec.Down();
        rec.Hold(120);
        rec.Move(CellCenter(m, "Body", 2), 1100, ease: false);
        rec.Hold(1500);
        rec.Up();
        rec.Hold(1200);
        if (body.Effects.Count == 0) throw new InvalidOperationException("effect not dropped");

        // ④ 프레임을 차례로 넘겨 보인다(두 바퀴): 1~4프레임에만 터지기가 들어가고 5·6프레임은 그대로.
        rec.Move(new Point(1130, 230), 700);
        var ctx = ScreenDemo.Ctx(m);
        int bi = p.IndexOf(body);
        for (int loop = 0; loop < 2; loop++)
            for (int f = 0; f < p.Frames.Count; f++)
            {
                ctx.SetCurrent(bi, f);
                if (loop == 0 && f == 2) rec.MarkPoster();
                rec.Hold(f < 4 ? 260 : 360);
            }
        ctx.SetCurrent(bi, 0);
        rec.Hold(800);
        rec.Save("docs/assets/feature-effect-drop", ClipFormat.Mp4);
    }

    // ───────────── 스킨(부모 레이어 아래 자식 레이어마다 스킨) ─────────────

    /// <summary>만든 파일을 예시 폴더(<see cref="ScreenDemo.FolderName"/>)로 옮긴다 — 제목 줄 경로가 <see cref="PrettyTitle"/>로 예시 경로가 되게.</summary>
    private static string InDemoFolder(ShotKit k, string built)
    {
        var dir = Path.Combine(k.WorkDir, ScreenDemo.FolderName);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, Path.GetFileName(built));
        File.Move(built, path, overwrite: true);
        return path;
    }

    /// <summary>타임라인 레이어 이름 줄의 스킨 칩(창 좌표).</summary>
    private static Rect SkinChipRect(MainForm m, Layer layer)
    {
        var g = TimelineGrid(m);
        var row = (Rect)ShotKit.Call(g, "LayerNameRect", ScreenDemo.Project(m).IndexOf(layer))!;
        var (x, w) = ((int, int))ShotKit.Call(g, "SkinChip", layer)!;
        return new Rect(g.TranslatePoint(new Point(row.X + x, row.Y), m)!.Value, new Size(w, row.Height));
    }

    /// <summary>스킨 칩을 눌러 펼친 목록에서 <paramref name="skin"/>을 고른다(첫 스킨은 "이름 (기본)").</summary>
    private static void PickSkin(ClipRecorder rec, MainForm m, Layer layer, string skin, Point rest, int holdMs = 1100)
    {
        var chip = SkinChipRect(m, layer);
        rec.Click(chip.Center, 700, pressMs: 100, afterMs: 500);
        string header = layer.Skins[0].Name == skin
            ? string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_TimelinePanel_SkinMenuItems_38CB630C12, skin) : skin;
        var at = rec.At(MenuItemNamed(header));
        rec.Move(at, 450);
        rec.Hold(200);
        rec.Click(at, 0, pressMs: 100, afterMs: 200);
        rec.Move(rest, 450);
        rec.Hold(holdMs);
        if (layer.ActiveSkin?.Name != skin) throw new InvalidOperationException($"skin {skin} not picked on {layer.Name}");
    }

    /// <summary>스킨 설정 창에서 제목이 <paramref name="title"/>인 카드.</summary>
    private static Control SkinCard(Window w, string title)
        => ShotKit.All<TextBlock>(w).First(t => t.IsEffectivelyVisible && t.Text == title).GetVisualAncestors().OfType<Border>()
               .First(b => b.Child is not null && b.Width > 0);

    /// <summary>
    /// 스킨 바꿔 끼우기: 부위·스킨 예시(빈 부모 Character 아래 Head·Body·Legs, Gear 아래 Weapon)에서 Head 스킨 칩으로 모자 → 기사 머리,
    /// Body 칩으로 좀비 몸을 골라 보고, 칩 메뉴의 스킨 설정…에서 프리셋 카드(Zombie → Knight set)로 여러 레이어를 한꺼번에 바꾼다.
    /// </summary>
    [Shot("clip-feature-skins")]
    public static void Skins(ShotKit k)
    {
        var path = InDemoFolder(k, PartsSample.Build(k));
        App.Settings.BottomHeight = 300;
        App.Settings.FilesVisible = false;
        App.Settings.SkinMenuPreview = false;
        var m = k.Main(path, null, 1280, 656);
        ShotKit.Call(ShotKit.Get<Control>(m, "_canvas"), "FitToWindow");
        PartsSample.Select(k, m, "Head");
        k.Settle(400);
        var p = ScreenDemo.Project(m);
        var head = p.Layers.First(l => l.Name == "Head");
        var body = p.Layers.First(l => l.Name == "Body");
        using var rec = new ClipRecorder(k, m, new Rect(0, 0, 1280, 656), titleBar: true, frameMs: 42) { TitleFilter = PrettyTitle(k) };
        var rest = SkinChipRect(m, head).Center + new Vector(-150, 4);
        rec.Place(rest);
        rec.Hold(800);

        // 레이어마다 스킨 칩: 머리만 모자 → 다시 기사, 몸만 좀비.
        PickSkin(rec, m, head, PartsSample.HatSkin, rest);
        rec.MarkPoster();
        PickSkin(rec, m, head, "knight", rest, 700);
        PickSkin(rec, m, body, "zombie", rest);

        // 스킨 설정 창: 프리셋 카드 하나로 여러 레이어가 함께 바뀐다.
        rec.Click(SkinChipRect(m, head).Center, 700, pressMs: 100, afterMs: 500);
        var open = rec.At(MenuItemNamed(UiStrings.S_TimelinePanel_SkinMenuItems_B61606E9A0));
        rec.Move(open, 450);
        rec.Hold(250);
        rec.Click(open, 0, pressMs: 100, afterMs: 0);
        var w = typeof(SkinManagerWindow).GetField("_instance", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null) as Window
            ?? throw new InvalidOperationException("skin settings not opened");
        // 창을 줄여 왼쪽에 두어 캔버스·미리보기의 캐릭터가 바뀌는 모습이 함께 보이게(녹화기는 처음 본 자리에 창을 둔다).
        w.Width = 540;
        w.Height = 600 - ShotKit.TitleHeight;
        ShotKit.Pump(300);
        ((Dictionary<Window, Point>)typeof(ClipRecorder).GetField("_dialogs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(rec)!)[w] = new Point(8, 40);
        rec.Hold(900);
        foreach (var name in new[] { "Zombie", PartsSample.PresetName })
        {
            var card = rec.At(SkinCard(w, name));
            rec.Move(card, 800);
            rec.Hold(200);
            rec.Click(card, 0, pressMs: 100, afterMs: 1400);
        }
        if (head.ActiveSkin?.Name != "knight" || body.ActiveSkin?.Name != "knight") throw new InvalidOperationException("preset not applied");
        w.Close();
        rec.Hold(1200);
        rec.Save("docs/assets/feature-skins", ClipFormat.Mp4);
    }

    private const string TileGroup = "block";
    private static readonly string[] TileSkins = ["plank", "dirt", "ore"];

    /// <summary>재료(<paramref name="skin"/>)의 색: 바탕 · 어두운 결 · 밝은 점.</summary>
    private static (Color32 Base, Color32 Dark, Color32 Light) TileColors(string skin) => skin switch
    {
        "plank" => (new(176, 124, 70), new(118, 78, 40), new(214, 168, 106)),
        "dirt" => (new(122, 86, 56), new(84, 58, 38), new(150, 112, 78)),
        _ => (new(120, 124, 132), new(78, 80, 88), new(70, 130, 235)),
    };

    /// <summary>16×16 블록 타일: 나무판은 가로 결, 흙은 흩어진 점, 광석은 돌에 파란 덩이.</summary>
    private static PixelImage TileArt(string skin)
    {
        var (b, d, l) = TileColors(skin);
        return Fill(16, 16, (x, y) =>
        {
            if (x == 0 || y == 0 || x == 15 || y == 15) return d;
            int h = (x * 7 + y * 13 + x * y) % 11;
            return skin switch
            {
                "plank" => y % 5 == 0 ? d : (x + y * 3) % 9 == 0 ? l : b,
                "dirt" => h == 0 ? d : h == 5 ? l : b,
                _ => (x / 4 + y / 4) % 3 == 0 && (x % 4) != 0 && (y % 4) != 0 ? l : h == 3 ? d : b,
            };
        });
    }

    /// <summary>10×10 아이템: 1 = 네모 조각, 2 = 동그란 덩이, 3 = 마름모(재료 색, 어두운 테두리).</summary>
    private static PixelImage ItemArt(string skin, int item)
    {
        var (b, d, l) = TileColors(skin);
        var transparent = new Color32(0, 0, 0, 0);
        return Fill(10, 10, (x, y) =>
        {
            double cx = x - 4.5, cy = y - 4.5;
            double r = item switch { 1 => Math.Max(Math.Abs(cx), Math.Abs(cy)), 2 => Math.Sqrt(cx * cx + cy * cy), _ => Math.Abs(cx) + Math.Abs(cy) };
            double edge = item == 3 ? 5 : 4.5;
            if (r > edge) return transparent;
            if (r > edge - 1.1) return d;
            return cx < -1 && cy < -1 ? l : b;
        });
    }

    /// <summary>
    /// 타일·아이템 스킨 예시(64×16): 빈 부모 "block" 아래 tile(16×16)과 item_1~3(10×10)을 자식으로 두고,
    /// 부모에서 하위 트리 스킨 plank · dirt · ore(같은 이름 프리셋)로 재료마다 그린 파일.
    /// </summary>
    private static string BuildTiles(ShotKit k)
    {
        var p = new SpriteProject(64, 16);
        var group = p.AddPart(null, TileGroup, 64, 16, System.Drawing.Point.Empty);
        var items = new Layer[3];
        for (int i = 3; i >= 1; i--) items[i - 1] = p.AddPart(group, "item_" + i, 10, 10, new System.Drawing.Point(19 + (i - 1) * 15, 3));
        var tile = p.AddPart(group, "tile", 16, 16, System.Drawing.Point.Empty);
        p.DeleteLayer(p.IndexOf(p.Layers.First(l => l.Kind == LayerKind.Normal)));
        foreach (var l in PartsSample.Subtree(p, group)) p.RenameSkin(l, l.Skins[0], TileSkins[0]);
        for (int s = 1; s < TileSkins.Length; s++) p.AddSkinToSubtree(group, TileSkins[s]);
        foreach (var skin in TileSkins)
        {
            PartsSample.Wear(p, group, skin);
            p.SetCel(p.IndexOf(tile), 0, TileArt(skin));
            for (int i = 0; i < 3; i++) p.SetCel(p.IndexOf(items[i]), 0, ItemArt(skin, i + 1));
        }
        PartsSample.Wear(p, group, TileSkins[0]);
        // 스킨이 하나뿐인 레이어는 프리셋에 담기지 않으므로 스킨을 다 만든 뒤에 저장.
        p.SaveSkinPreset(TileSkins[0]);
        var path = Path.Combine(k.WorkDir, "block" + SpriteProject.FileExtension);
        ProjectIO.Save(p, path, null);
        return path;
    }

    /// <summary>
    /// 타일·아이템 스킨: 부모 block 아래 tile · item_1~3 자식 레이어(모두 plank 스킨)에서, 미리보기 아래 프리셋 상자로 dirt → ore를 고르면
    /// 모든 자식이 함께 바뀌고, tile 스킨 칩으로 그 레이어만 plank로 돌려 본 뒤 프리셋으로 다시 맞춘다.
    /// </summary>
    [Shot("clip-feature-skins-tiles")]
    public static void SkinsTiles(ShotKit k)
    {
        var path = InDemoFolder(k, BuildTiles(k));
        App.Settings.BottomHeight = 260;
        App.Settings.FilesVisible = false;
        App.Settings.ShowPivot = false;
        App.Settings.SkinMenuPreview = false;
        var m = k.Main(path, null, 1280, 656);
        ShotKit.Call(ShotKit.Get<Control>(m, "_canvas"), "FitToWindow");
        var p = ScreenDemo.Project(m);
        var group = p.Layers.First(l => l.Name == TileGroup);
        var tile = p.Layers.First(l => l.Name == "tile");
        PartsSample.Select(k, m, TileGroup);
        k.Settle(400);
        using var rec = new ClipRecorder(k, m, new Rect(0, 0, 1280, 656), titleBar: true, frameMs: 42) { TitleFilter = PrettyTitle(k) };
        var rest = SkinChipRect(m, tile).Center + new Vector(-150, 4);
        rec.Place(rest);
        rec.Hold(900);

        void Preset(string name)
        {
            // 프리셋을 입히면 스킨 줄이 다시 만들어지므로 상자를 매번 찾는다.
            var combo = ShotKit.All<ComboBox>(ShotKit.Get<Control>(m, "_preview")).First(c => c.IsEffectivelyVisible && c.PlaceholderText == UiStrings.Preview_PresetPlaceholder);
            var box = rec.At(combo);
            rec.Click(box, 800, pressMs: 100, afterMs: 500);
            var item = ShotKit.OpenPopups.Where(pop => pop.Child is not null).SelectMany(pop => ShotKit.All<ComboBoxItem>(pop.Child!))
                .First(i => i.IsEffectivelyVisible && (i.Content as string) == name);
            var at = rec.At(item);
            rec.Move(at, 400);
            rec.Hold(200);
            rec.Click(at, 0, pressMs: 100, afterMs: 300);
            rec.Move(box + new Vector(-60, 70), 400);
            rec.Hold(1300);
            if (PartsSample.Subtree(p, group).Any(l => l.ActiveSkin?.Name != name)) throw new InvalidOperationException($"preset {name} not applied");
        }
        Preset("dirt");
        Preset("ore");
        rec.MarkPoster();
        Preset("plank");
        // 한 레이어만: tile 스킨 칩으로 ore(아이템은 plank 그대로).
        PickSkin(rec, m, tile, "ore", rest, 1600);
        rec.Hold(600);
        rec.Save("docs/assets/feature-skins-tiles", ClipFormat.Mp4);
    }

    // ───────────── 내보내기(단계마다 영상 하나: 창 열기 · 설정 · 저장) ─────────────

    /// <summary>
    /// 부위·스킨 예시 프로젝트(늑대 모험가 — 스킨 기본·knight·zombie)를 예시 폴더(<see cref="ScreenDemo.FolderName"/>)에 두고 파일 브라우저와 함께 연 1280×656 창.
    /// 내보내기는 프레임 시트만(미리보기가 한 줄로 보이게).
    /// </summary>
    private static MainForm ExportMain(ShotKit k)
    {
        var built = PartsSample.Build(k, p => p.Export.ExportParts = false);
        var dir = Path.Combine(k.WorkDir, ScreenDemo.FolderName);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, Path.GetFileName(built));
        File.Move(built, path, overwrite: true);
        App.Settings.BottomHeight = 218;
        var m = k.Main(path, dir, 1280, 656);
        ScreenDemo.PrettyRoot(m);
        ShotKit.Call(ShotKit.Get<Control>(m, "_canvas"), "FitToWindow");
        k.Settle(400);
        return m;
    }

    /// <summary>내보내기 창을 낮은 창 안에 들어오게 줄이고(본문은 스크롤) 폴더 글자의 샷 작업 폴더 경로를 예시 경로로.</summary>
    private static void FitExportDialog(ShotKit k, Window w)
    {
        w.Height = 656 - ShotKit.TitleHeight - 24;
        ShotKit.Pump(400);
        ScrubExportFolder(k, w);
    }

    private static void ScrubExportFolder(ShotKit k, Window w)
    {
        var label = ShotKit.Get<Control>(w, "_folderLabel");
        var text = label.GetType().GetProperty("Text")!;
        var real = Path.Combine(k.WorkDir, ScreenDemo.FolderName);
        if (text.GetValue(label) is string s && s.Contains(real, StringComparison.OrdinalIgnoreCase))
            text.SetValue(label, s.Replace(real, @"D:\MyGame\Assets\" + ScreenDemo.FolderName, StringComparison.OrdinalIgnoreCase));
        ShotKit.Pump(100);
    }

    /// <summary>내보내기 창 설정 칸에서 글자가 <paramref name="text"/>인 나눔 단추 칸·라디오.</summary>
    private static Control ExportChoice(Window w, string text)
        => ShotKit.All<RadioButton>(w).FirstOrDefault(r => r.IsEffectivelyVisible && r.Content as string == text)
           ?? (Control?)ShotKit.All<TextBlock>(w).FirstOrDefault(t => t.IsEffectivelyVisible && t.Text == text)?.GetVisualAncestors().OfType<Control>().First(c => c is Button or Border)
           ?? throw new InvalidOperationException("no export choice " + text);

    /// <summary>① 파일 메뉴 > 내보내기…로 창을 열면 오른쪽에 만들어질 시트 미리보기와 파일 이름이 바로 보인다.</summary>
    [Shot("clip-feature-export-open")]
    public static void ExportOpen(ShotKit k)
    {
        var m = ExportMain(k);
        using var rec = new ClipRecorder(k, m, new Rect(0, 0, 1280, 656), titleBar: true, frameMs: 42) { TitleFilter = PrettyTitle(k) };
        rec.Place(new Point(640, 330));
        rec.Hold(700);
        var item = CommandItem(m, "내보내기…");
        var top = item.GetLogicalAncestors().OfType<MenuItem>().Last();
        rec.Click(rec.At(top), 800, pressMs: 0, afterMs: 700);
        rec.Move(rec.At(item), 700);
        rec.Hold(450);
        k.Dialog(() => rec.PressAndRelease(rec.At(item), 0, pressMs: 0), w =>
        {
            FitExportDialog(k, w);
            rec.Hold(900);
            // 미리보기 쪽: 만들어질 파일 이름 → 시트 칸.
            var head = ShotKit.All<TextBlock>(w).First(t => t.IsEffectivelyVisible && t.Text?.StartsWith("① ", StringComparison.Ordinal) == true);
            var at = rec.BoundsOf(head);
            rec.Move(new Point(at.X + 90, at.Center.Y + 2), 900);
            rec.Hold(900);
            rec.MarkPoster();
            rec.Move(new Point(at.X + 200, at.Y + 260), 800);
            rec.Hold(1800);
        }, settleMs: 600);
        rec.Save("docs/assets/feature-export-open", ClipFormat.Mp4);
    }

    /// <summary>
    /// ② 내보내기 창에서 게임 엔진(Unity — .meta), 스킨(고른 스킨 → 스킨마다 따로 파일), 칸 간격을 바꾸면 오른쪽 미리보기와 만들어질 파일 이름이 바로 바뀐다.
    /// </summary>
    [Shot("clip-feature-export-settings")]
    public static void ExportSettings(ShotKit k)
    {
        var m = ExportMain(k);
        k.Dialog(() => k.Command("파일/내보내기…"), w =>
        {
            FitExportDialog(k, w);
            using var rec = new ClipRecorder(k, m, new Rect(0, 0, 1280, 656), titleBar: true, frameMs: 42) { TitleFilter = PrettyTitle(k) };
            rec.Place(new Point(640, 330));
            rec.Hold(800);
            void Pick(string text, int after = 1300)
            {
                rec.Click(rec.At(ExportChoice(w, text)), 700, pressMs: 120, afterMs: 200);
                ScrubExportFolder(k, w);
                rec.Hold(after);
            }
            Pick(UiStrings.Export_EngineUnity);
            // 설정 칸을 스킨 줄이 보이게 내린다(휠로 내리듯 몇 프레임에 걸쳐).
            var skins = ExportChoice(w, UiStrings.S_UnityExportDialog_SheetRows_BB56BA3E03);
            var scroll = skins.GetVisualAncestors().OfType<ScrollViewer>().First();
            double from = scroll.Offset.Y, to = Math.Min(scroll.Extent.Height - scroll.Viewport.Height, from + rec.BoundsOf(skins).Y - rec.BoundsOf(scroll).Y - 120);
            for (int i = 1; i <= 8; i++)
            {
                scroll.Offset = new Vector(0, from + (to - from) * i / 8);
                rec.Hold(42);
            }
            rec.Hold(400);
            Pick(UiStrings.S_UnityExportDialog_SheetRows_BB56BA3E03);
            Pick(UiStrings.S_UnityExportDialog_SheetRows_2F498E0DBD, 1600);
            rec.MarkPoster();
            // 칸 간격: 숫자 칸 위 단추를 세 번(미리보기 칸 사이가 벌어짐).
            var spacingLabel = ShotKit.All<TextBlock>(w).First(t => t.IsEffectivelyVisible && t.Text == "Spacing between cells");
            var spacing = ShotKit.All<NumericUpDown>(w).Where(n => n.IsEffectivelyVisible)
                .MinBy(n => Math.Abs(rec.BoundsOf(n).Center.Y - rec.BoundsOf(spacingLabel).Center.Y))!;
            var sb = rec.BoundsOf(spacing);
            var up = new Point(sb.Right - 9, sb.Y + sb.Height * 0.28);
            rec.Move(up, 800);
            for (int i = 0; i < 3; i++) rec.Click(up, 0, pressMs: 120, afterMs: 600);
            rec.Hold(800);
            // 만들어질 파일 이름 줄.
            var files = ShotKit.All<TextBlock>(w).First(t => t.IsEffectivelyVisible && t.Text?.StartsWith("① ", StringComparison.Ordinal) == true);
            rec.Move(rec.BoundsOf(files).Center, 900);
            rec.Hold(1800);
            rec.Save("docs/assets/feature-export-settings", ClipFormat.Mp4);
        }, settleMs: 600);
    }

    /// <summary>
    /// ③ 저장하면 설정대로 시트가 함께 나간다: 파일 > 저장 → 파일 브라우저는 내보낸 PNG를 .chickxel 하나로 보이고, 마우스를 올리면 내보낸 파일 이름,
    /// 내보낸 파일 이름(스킨 이름)으로 검색해도 그 .chickxel이 나온다.
    /// </summary>
    [Shot("clip-feature-export-save")]
    public static void ExportSave(ShotKit k)
    {
        var m = ExportMain(k);
        // 스킨마다 따로 파일로 내보내게 바꿔 둔(저장 안 한) 상태에서 시작.
        var p = ScreenDemo.Project(m);
        p.Edit("export", Chickxel.Core.Model.ProjectChange.Settings, () =>
        {
            p.Export.Common.Skins = SkinSource.Selected;
            p.Export.Common.SplitSkins = true;
        });
        k.Settle(400);
        var browser = ShotKit.Get<FileBrowserPanel>(m, "_browser");
        using var rec = new ClipRecorder(k, m, new Rect(0, 0, 1280, 656), titleBar: true, frameMs: 42) { TitleFilter = PrettyTitle(k) };
        rec.Place(new Point(640, 330));
        rec.Hold(800);
        var item = CommandItem(m, "저장(+ 시트 내보내기)");
        var top = item.GetLogicalAncestors().OfType<MenuItem>().Last();
        rec.Click(rec.At(top), 800, pressMs: 0, afterMs: 700);
        rec.Move(rec.At(item), 600);
        rec.Hold(400);
        rec.Click(rec.At(item), 0, pressMs: 120, afterMs: 300);
        // 파일 브라우저가 새 파일을 읽어 목록을 다시 만들 때까지(그 뒤의 칸을 잡는다).
        for (int i = 0; i < 30; i++) rec.Hold(50);
        ListBoxItem ProjectTile() => ShotKit.All<ListBoxItem>(browser).First(i => i.IsEffectivelyVisible && TopLevel.GetTopLevel(i) is not null
            && ToolTip.GetTip(i) is string s && s.Contains(".png", StringComparison.OrdinalIgnoreCase));
        rec.Move(rec.At(ProjectTile()), 800);
        rec.Hold(300);
        // 마우스를 올린 모습: 화면 없는 실행에는 마우스 자리가 없어 풍선 자리를 칸 오른쪽으로 정해 연다.
        var tile = ProjectTile();
        ToolTip.SetPlacement(tile, Avalonia.Controls.PlacementMode.Right);
        ToolTip.SetIsOpen(tile, true);
        k.Settle(500);
        if (!ShotKit.OpenPopups.Any(pp => pp.Host is not null)) throw new InvalidOperationException("file tooltip did not open");
        rec.Hold(400);
        rec.MarkPoster();
        rec.Hold(2600);
        ToolTip.SetIsOpen(tile, false);
        // 내보낸 파일 이름(스킨 이름)으로 검색.
        var search = ShotKit.Get<TextBox>(browser, "_search");
        rec.Cursor = ClipCursor.IBeam;
        rec.Click(rec.At(search), 800, pressMs: 120, afterMs: 500);
        rec.Type("zombie", 180);
        rec.Cursor = ClipCursor.Arrow;
        rec.Move(rec.At(search) + new Vector(60, 160), 600);
        rec.Hold(2400);
        rec.Save("docs/assets/feature-export-save", ClipFormat.Mp4);
    }

    /// <summary>명령 id 끝이 <paramref name="tail"/>인 위 메뉴 항목.</summary>
    private static MenuItem CommandItem(MainForm main, string tail)
    {
        var entries = ShotKit.Get<System.Collections.IEnumerable>(main, "_commands").Cast<object>().ToList();
        var entry = entries.First(c => ShotKit.Get<ShortcutCommand>(c, "Info").Id.EndsWith("/" + tail, StringComparison.Ordinal));
        return ShotKit.Get<MenuItem?>(entry, "Item") ?? throw new InvalidOperationException("command has no menu item: " + tail);
    }

    /// <summary>
    /// 애니메이션 장 3D 오브젝트(<c>animation-3d</c>): 3D 레이어에서 넣어 온 상자 병아리가 회전 Y 키(0 → 360°)대로 무대에서 제자리 한 바퀴 도는 것을
    /// 장면 프레임마다 찍는다(병아리 둘레만, 두 바퀴, 초당 12 프레임).
    /// </summary>
    [Shot("clip-animation-3d")]
    public static void Animation3D(ShotKit k)
    {
        var (main, ed, _, chick) = AnimationShots.Open3D(k, frame: 0);
        var stage = ShotKit.Get<Control>(ed, "_stage");
        var pivot = (Point)ShotKit.Call(stage, "PivotScreen", chick)!;
        var at = stage.TranslatePoint(pivot, main)!.Value;
        var crop = new Rect(Math.Round(at.X - 140), Math.Round(at.Y - 130), 280, 260).Intersect(ShotKit.Bounds(stage, main));
        using var rec = new ClipRecorder(k, main, crop, frameMs: 83) { Cursor = ClipCursor.None };
        for (int loop = 0; loop < 2; loop++)
            for (int f = 0; f < 24; f++)
            {
                ShotKit.Call(ed, "SetFrame", f);
                rec.Hold(83);
            }
        rec.Save("docs/assets/guide/animation-3d", ClipFormat.WebP);
    }

    // ───────────── 브러시·문지르기·올가미 채우기(업데이트 내역 GIF + 가이드 WebP) ─────────────

    /// <summary>움짤을 업데이트 내역용 GIF(<c>docs/assets/changelog/</c>)와 가이드용 WebP(<c>docs/assets/guide/tools-…</c>)로 저장한다.</summary>
    private static void SaveToolClip(ClipRecorder rec, string name)
    {
        rec.Save("docs/assets/changelog/" + name, ClipFormat.Gif);
        rec.Save("docs/assets/guide/tools-" + name, ClipFormat.WebP);
    }

    /// <summary>문지르기: 네 색 세로 줄무늬를 가로지르며 물결로 문질러 색이 끌려 섞이는 모습(기본 섞기, 둥근 8px).</summary>
    [Shot("clip-tools-smudge")]
    public static void Smudge(ShotKit k)
    {
        Color32[] stripes = [new(230, 72, 72), new(250, 204, 64), new(46, 160, 96), new(64, 120, 230)];
        var (m, rec) = CanvasClip(k, Fill(32, 16, (x, _) => stripes[x / 8]));
        using (rec)
        {
            var ctx = ToolFileHelp.Ctx(m);
            ctx.Tool = ToolKind.Smudge;
            ctx.SmudgeMode = SmudgeMode.Blend;
            k.Settle(150);
            var top = Wave(m, 1, 30, 4.5, 1.5, 1, 0.3);
            rec.Place(top[0] + new Vector(-30, 24));
            rec.Hold(500);
            rec.Move(top[0], 450);
            rec.Down();
            rec.Trace(top, 2000);
            rec.Up();
            rec.Hold(350);
            var bottom = Wave(m, 30, 1, 11, 1.5, 1, 2.2);
            rec.Move(bottom[0], 500);
            rec.Down();
            rec.Trace(bottom, 2000);
            rec.Up();
            rec.Hold(250);
            rec.Move(bottom[^1] + new Vector(14, 22), 400);
            rec.Hold(1500);
            SaveToolClip(rec, "smudge");
        }
    }

    /// <summary>올가미 채우기: 왼쪽 버튼으로 둘레를 그리면 손을 뗄 때 안쪽이 기본색(초록)으로, 오른쪽 버튼으로는 보조색(보라)으로 칠해진다.</summary>
    [Shot("clip-tools-lasso-fill")]
    public static void LassoFill(ShotKit k)
    {
        var (m, rec) = CanvasClip(k, new PixelImage(32, 16));
        using (rec)
        {
            var ctx = ToolFileHelp.Ctx(m);
            ctx.Primary = Green;
            ctx.Secondary = Purple;
            ctx.Tool = ToolKind.LassoFill;
            k.Settle(150);
            List<Point> Blob(double cx, double cy, double rx, double ry, double wobble)
            {
                var list = new List<Point>();
                for (int i = 0; i <= 48; i++)
                {
                    double t = i / 48.0 * 2 * Math.PI, r = 1 + wobble * Math.Sin(3 * t);
                    list.Add(P(m, cx + rx * r * Math.Cos(t), cy + ry * r * Math.Sin(t)));
                }
                return list;
            }
            var first = Blob(10, 8, 7, 5.5, 0.18);
            rec.Place(first[0] + new Vector(30, 30));
            rec.Hold(500);
            rec.Move(first[0], 450);
            rec.Down();
            rec.Trace(first, 1800);
            rec.Up();
            rec.Hold(500);
            var second = Blob(21, 8, 8, 5, -0.15);
            rec.Move(second[0], 500);
            rec.Down(MouseButton.Right);
            rec.Trace(second, 1800);
            rec.Up();
            rec.Hold(250);
            rec.Move(second[0] + new Vector(14, 22), 400);
            rec.Hold(1500);
            SaveToolClip(rec, "lasso-fill");
        }
    }

    /// <summary>브러시: 기본 브러시 여섯 가지(둥근 브러시·가늘어지는 펜·스프레이·질감 붓·부드러운 붓·색 흩뿌리기)를 바꿔 가며 한 획씩 긋는다.</summary>
    [Shot("clip-tools-brushes")]
    public static void Brushes(ShotKit k)
    {
        var (m, rec) = CanvasClip(k, new PixelImage(64, 36), 512, 288, zoom: 8);
        using (rec)
        {
            var ctx = ToolFileHelp.Ctx(m);
            ctx.Primary = Green;
            ctx.Secondary = Purple;
            ctx.Stabilizer = 0;
            ctx.Tool = ToolKind.Brush;
            k.Settle(150);
            string[] names = [UiStrings.Brush_DefaultRound, UiStrings.Brush_DefaultTaper, UiStrings.Brush_DefaultSpray,
                UiStrings.Brush_DefaultTexture, UiStrings.Brush_DefaultSoft, UiStrings.Brush_DefaultScatter];
            rec.Place(P(m, 2, 6) + new Vector(-30, 24));
            rec.Hold(400);
            for (int i = 0; i < names.Length; i++)
            {
                ctx.BrushPresetId = ctx.AllBrushes.First(p => p.Name == names[i]).Id;
                ctx.Primary = i == 5 ? new Color32(240, 120, 60) : Green;
                double x0 = i % 2 == 0 ? 3 : 35, y = 6 + i / 2 * 12;
                var stroke = Wave(m, x0, x0 + 26, y, 2, 1, i * 0.7);
                rec.Move(stroke[0], 420);
                rec.Down();
                rec.Trace(stroke, 1100);
                rec.Up();
                rec.Hold(300);
            }
            rec.Move(P(m, 60, 34) + new Vector(14, 22), 400);
            rec.Hold(1500);
            SaveToolClip(rec, "brushes");
        }
    }
}
