using Rectangle = System.Drawing.Rectangle;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Rig;

namespace GuideShots;

/// <summary>
/// 뼈 심어 움직이기(편집 메뉴 "뼈 심어 움직이기…")의 창·비교 그림·움짤. 예시 그림은 오른쪽을 보는 옆모습 병아리(<see cref="ChickPng"/> —
/// 마스코트 병아리와 같은 색, 가까운 다리는 주황·먼 다리는 어두운 주황)이고, 동작은 모두 실제
/// <see cref="RigAutoFit"/>·<see cref="SpriteWalk"/>가 기본 설정(<see cref="WalkOptions.For"/>)으로 만든 것이다.
/// </summary>
internal static class SpriteRigShots
{
    private static readonly RigMotion[] Motions = [RigMotion.Idle, RigMotion.Walk, RigMotion.Run];
    private static readonly Color32 Back = new(43, 43, 43);
    private static readonly Color32 CheckerLight = new(204, 204, 204);
    private static readonly Color32 CheckerDark = new(170, 170, 170);
    // 창의 미리보기(움직이는 모습)와 같은 땅 눈금 색.
    private static readonly Color32 GroundLight = new(150, 160, 175);
    private static readonly Color32 GroundDark = new(90, 98, 112);
    private const int Margin = 16, Gap = 24, Checker = 8;

    /// <summary>옆모습 병아리(15×21 — 두 발로 읽히게 폭보다 키가 크고, 걸음이 보이게 다리가 김).</summary>
    public static string ChickPng => Path.Combine(ShotKit.Root, "tools", "GuideShots", "Sample", "chick-side.png");

    /// <summary>
    /// 창: ① 부위와 뼈 ② 움직이는 모습 ③ 고치기(관절 옮기기·부위 칠하기 단추, 붓, 되돌리기) ④ 생김새 ⑤ 움직임 ⑥ 흔들기와 먼 다리 ⑦ 검사 결과
    /// ⑧ 기본값 ⑨ 애니메이션 만들기. 미리보기는 걷기 한 주기 가운데 발을 벌린 프레임에 멈춰 둔다.
    /// </summary>
    [Shot("tools-sprite-rig")]
    public static void Window(ShotKit k)
    {
        var path = Path.Combine(k.WorkDir, "Chick.png");
        File.Copy(ChickPng, path);
        k.Main(path);
        k.Dialog(() => k.Command("뼈 심어 움직이기…"), w =>
        {
            WaitMade(w);
            var walk = ShotKit.Get<Control>(w, "_walk");
            ShotKit.Get<DispatcherTimer>(walk, "_timer").Stop();
            ShotKit.Set(walk, "_frame", 2);
            walk.InvalidateVisual();
            Control Group(string field) => ShotKit.Get<Control>(w, field).GetVisualAncestors().OfType<GroupBox>().First();
            // 번호 동그라미가 묶음 제목("Parts and Bones" 등)을 가리지 않게 묶음 왼쪽과 사이를 띄운다(창은 내용에 맞춰 넓어짐).
            var views = (StackPanel)Group("_walk").Parent!;
            var left = (StackPanel)views.Parent!;
            left.Margin = new Thickness(24, 0, 0, 0);
            views.Spacing = 32;
            ((StackPanel)left.Parent!).Spacing = 32;
            ShotKit.Pump(400);
            Rect Lead(Control c)
            {
                var r = ShotKit.Bounds(c, w);
                return new Rect(r.X - 16, r.Y, r.Width + 16, r.Height);
            }
            var reset = (Control)ShotKit.FindText(w, UiStrings.Rig_Reset, ancestorControl: true);
            k.Save(w, marks:
            [
                Lead(Group("_view")),
                Lead(Group("_walk")),
                Lead(Group("_tools")),
                Lead(Group("_kind")),
                Lead(Group("_motion")),
                Lead(Group("_tail")),
                Lead(Group("_state")),
                reset,
                ShotKit.Get<Control>(w, "OkButton"),
            ]);
        });
    }

    /// <summary>
    /// 비교 그림: 왼쪽 = 원본 병아리(8배), 오른쪽 = 서 있기·걷기·달리기 한 주기의 모든 프레임(위 줄부터, 4배). 칸마다 땅 눈금이 그 프레임까지 나아간 만큼 흘러 있어
    /// 짚은 발이 눈금에 붙어 있는 것이 보인다.
    /// </summary>
    [Shot("tools-sprite-rig-compare")]
    public static void Compare(ShotKit k)
    {
        var made = Make();
        const int big = 8, small = 4, cellGap = 6, rowGap = 10;
        var source = Cell(made, made.Source, default, 0, big);
        var rows = Motions.Select(m => made.Walks[m]).Select(w => w.Images.Select((f, i) => Cell(made, f, w.Origin, w.Cycle.Travel[i], small)).ToList()).ToList();
        int cw = made.Box.Width * small, ch = made.Box.Height * small;
        int gridW = rows.Max(r => r.Count) * (cw + cellGap) - cellGap, gridH = rows.Count * (ch + rowGap) - rowGap;
        int height = Math.Max(source.Height, gridH);
        var img = Fill(new PixelImage(Margin * 2 + source.Width + Gap + gridW, Margin * 2 + height), Back);
        Paste(img, source, Margin, Margin + (height - source.Height) / 2);
        int top = Margin + (height - gridH) / 2;
        for (int r = 0; r < rows.Count; r++)
            for (int c = 0; c < rows[r].Count; c++)
                Paste(img, rows[r][c], Margin + source.Width + Gap + c * (cw + cellGap), top + r * (ch + rowGap));
        Save(k, img, "tools-sprite-rig-compare");
    }

    /// <summary>
    /// 가이드 움짤(<c>tools-sprite-rig.webp</c>): 서 있기·걷기·달리기를 나란히(왼쪽부터, 6배) 제 빠르기로 되풀이한다. 길이는 세 주기의 최소공배수라 끊김 없이 돈다.
    /// 앱 도움말(F1)용 사본을 <c>src/Chickxel.App/Assets/Help/media/</c>에도 둔다.
    /// </summary>
    [Shot("clip-tools-sprite-rig")]
    public static void Clip(ShotKit k)
    {
        var made = Make();
        const int zoom = 6, gap = 16, margin = 12;
        var walks = Motions.Select(m => made.Walks[m]).ToArray();
        int cw = made.Box.Width * zoom, ch = made.Box.Height * zoom;
        int total = walks.Select(w => w.DurationsMs.Sum()).Aggregate(Lcm);
        var cuts = new SortedSet<int> { 0, total };
        foreach (var w in walks)
            for (int t = 0; t < total;)
                foreach (int d in w.DurationsMs) cuts.Add(t += d);
        using var host = new Host(k, margin * 2 + walks.Length * (cw + gap) - gap, margin * 2 + ch);
        var times = cuts.Where(t => t <= total).ToList();
        for (int i = 0; i + 1 < times.Count; i++)
        {
            var frame = Fill(new PixelImage(host.Width, host.Height), Back);
            for (int m = 0; m < walks.Length; m++)
            {
                var (f, gone) = At(walks[m], times[i]);
                Paste(frame, Cell(made, walks[m].Images[f], walks[m].Origin, gone, zoom), margin + m * (cw + gap), margin);
            }
            host.Show(frame, times[i + 1] - times[i]);
        }
        host.Recorder.Save("docs/assets/guide/tools-sprite-rig", ClipFormat.WebP);
        var help = Path.Combine(ShotKit.Root, "src", "Chickxel.App", "Assets", "Help", "media", "tools-sprite-rig.webp");
        File.Copy(Path.Combine(ShotKit.OutDir, "tools-sprite-rig.webp"), help, overwrite: true);
        k.Saved.Add(Path.GetRelativePath(ShotKit.Root, help));
    }

    /// <summary>
    /// 업데이트 내역 움짤(<c>sprite-rig.gif</c>): 그린 병아리 그대로 잠시 → 걷기 세 주기 → 달리기 네 주기(8배). 땅 눈금은 이어서 흐른다.
    /// </summary>
    [Shot("clip-changelog-sprite-rig")]
    public static void Changelog(ShotKit k)
    {
        var made = Make();
        const int zoom = 8, margin = 12;
        int cw = made.Box.Width * zoom, ch = made.Box.Height * zoom;
        using var host = new Host(k, margin * 2 + cw, margin * 2 + ch);
        void Show(PixelImage cell, int ms) => host.Show(Paste(Fill(new PixelImage(host.Width, host.Height), Back), cell, margin, margin), ms);
        Show(Cell(made, made.Source, default, 0, zoom), 1400);
        int gone = 0;
        foreach (var (motion, laps) in new[] { (RigMotion.Walk, 3), (RigMotion.Run, 4) })
        {
            var w = made.Walks[motion];
            for (int lap = 0; lap < laps; lap++)
            {
                for (int f = 0; f < w.Images.Count; f++) Show(Cell(made, w.Images[f], w.Origin, gone + w.Cycle.Travel[f], zoom), w.DurationsMs[f]);
                gone += w.Cycle.Stride;
            }
        }
        host.Recorder.Save("docs/assets/changelog/sprite-rig", ClipFormat.Gif);
    }

    // ───────────── 뼈 심기 ─────────────

    /// <summary>원본, 찾은 뼈대, 동작마다 만든 한 주기, 모든 프레임을 담는 칸(원본 좌표, 땅 줄 포함)과 땅 줄(원본 그림 바로 아래).</summary>
    private sealed record Made(PixelImage Source, SpriteRig Rig, IReadOnlyDictionary<RigMotion, WalkResult> Walks, Rectangle Box, int Ground);

    private static Made Make()
    {
        var src = PngIO.Load(ChickPng);
        var kind = RigAutoFit.GuessKind(src);
        var rig = RigAutoFit.Fit(src, kind, RigAutoFit.GuessFacesLeft(src, kind)) ?? throw new InvalidOperationException("the rig found no legs on the side-view chick");
        if (kind != RigKind.Biped || rig.FacesLeft) throw new InvalidOperationException($"the side-view chick was read as {kind}, facing {(rig.FacesLeft ? "left" : "right")}");
        int ground = src.GetOpaqueBounds().Bottom;
        int leg = (int)WalkGait.LegHeight(rig, ground);
        var walks = Motions.ToDictionary(m => m, m => SpriteWalk.Render(src, rig, WalkOptions.For(kind, leg, m)));
        foreach (var (m, w) in walks)
            if (!w.Check.Passed) throw new InvalidOperationException($"{m} did not pass its check: {w.Check}");
        var box = src.GetOpaqueBounds();
        foreach (var w in walks.Values)
            foreach (var f in w.Images)
            {
                var b = f.GetOpaqueBounds();
                b.Offset(-w.Origin.X, -w.Origin.Y);
                box = Rectangle.Union(box, b);
            }
        box = Rectangle.FromLTRB(box.Left - 3, box.Top - 2, box.Right + 3, Math.Max(box.Bottom, ground + 1) + 2);
        return new Made(src, rig, walks, box, ground);
    }

    /// <summary>시각 <paramref name="ms"/>(되풀이 포함)의 프레임과 그때까지 나아간 px.</summary>
    private static (int Frame, int Gone) At(WalkResult w, int ms)
    {
        int cycle = w.DurationsMs.Sum(), lap = ms / cycle, within = ms % cycle, f = 0;
        while (within >= w.DurationsMs[f])
        {
            within -= w.DurationsMs[f];
            f++;
        }
        return (f, lap * w.Cycle.Stride + w.Cycle.Travel[f]);
    }

    private static int Lcm(int a, int b)
    {
        static int Gcd(int x, int y) => y == 0 ? x : Gcd(y, x % y);
        return a / Gcd(a, b) * b;
    }

    // ───────────── 그리기 ─────────────

    /// <summary>
    /// 한 칸(<see cref="Made.Box"/>를 <paramref name="zoom"/>배): 체커 위에 땅 눈금(창의 미리보기처럼 4px마다 밝고 어두움, <paramref name="gone"/>만큼 뒤로 흐름)을 깔고
    /// 그 위에 프레임(<paramref name="origin"/> = 프레임 안 원본 (0,0) 자리)을 얹는다.
    /// </summary>
    private static PixelImage Cell(Made made, PixelImage frame, System.Drawing.Point origin, int gone, int zoom)
    {
        var box = made.Box;
        var o = new PixelImage(box.Width * zoom, box.Height * zoom);
        for (int y = 0; y < o.Height; y++)
            for (int x = 0; x < o.Width; x++)
            {
                int sx = box.Left + x / zoom, sy = box.Top + y / zoom;
                var under = (x / Checker + y / Checker) % 2 == 0 ? CheckerLight : CheckerDark;
                if (sy == made.Ground) under = ((sx + gone) % 8 + 8) % 8 < 4 ? GroundDark : GroundLight;
                int fx = sx + origin.X, fy = sy + origin.Y;
                o[x, y] = frame.Contains(fx, fy) ? Over(frame[fx, fy], under) : under;
            }
        return o;
    }

    private static PixelImage Fill(PixelImage img, Color32 c)
    {
        Array.Fill(img.Pixels, c);
        return img;
    }

    private static PixelImage Paste(PixelImage into, PixelImage part, int left, int top)
    {
        for (int y = 0; y < part.Height; y++)
            for (int x = 0; x < part.Width; x++)
                into[left + x, top + y] = part[x, y];
        return into;
    }

    private static Color32 Over(Color32 c, Color32 under)
    {
        if (c.A == 255) return c;
        double a = c.A / 255.0;
        byte Mix(byte top, byte bottom) => (byte)Math.Round(top * a + bottom * (1 - a));
        return new Color32(Mix(c.R, under.R), Mix(c.G, under.G), Mix(c.B, under.B));
    }

    private static void Save(ShotKit k, PixelImage image, string name)
    {
        var file = Path.Combine(ShotKit.OutDir, name + ".png");
        Directory.CreateDirectory(ShotKit.OutDir);
        PngIO.Save(image, file);
        k.Saved.Add(Path.GetRelativePath(ShotKit.Root, file));
    }

    /// <summary>다리를 찾아 첫 결과를 만들 때까지 기다린다.</summary>
    private static void WaitMade(Window w)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while ((ShotKit.Get<bool>(w, "_busy") || ShotKit.Get<object?>(w, "_result") is null) && sw.ElapsedMilliseconds < 20000) ShotKit.Pump(100);
        ShotKit.Pump(300);
    }

    /// <summary>그린 그림을 한 장씩 보여 주며 움짤로 찍는 빈 창(그림 크기 그대로, 커서 없음).</summary>
    private sealed class Host : IDisposable
    {
        private readonly Image _view = new() { Stretch = Stretch.None };
        private readonly Window _window;
        private Avalonia.Media.Imaging.WriteableBitmap? _bitmap;

        public Host(ShotKit k, int width, int height)
        {
            (Width, Height) = (width, height);
            RenderOptions.SetBitmapInterpolationMode(_view, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
            _window = new Window { Width = width, Height = height, Content = _view, Background = Brushes.Black, SystemDecorations = SystemDecorations.None };
            _window.Show();
            k.Settle(200);
            Recorder = new ClipRecorder(k, _window, new Rect(0, 0, width, height)) { Cursor = ClipCursor.None };
        }

        public int Width { get; }
        public int Height { get; }
        public ClipRecorder Recorder { get; }

        public void Show(PixelImage image, int ms)
        {
            var old = _bitmap;
            _bitmap = ImageUtil.ToBitmap(image);
            _view.Source = _bitmap;
            old?.Dispose();
            Recorder.Hold(ms);
        }

        public void Dispose()
        {
            Recorder.Dispose();
            _window.Close();
            _bitmap?.Dispose();
        }
    }
}
