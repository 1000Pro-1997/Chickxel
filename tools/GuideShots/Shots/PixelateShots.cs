using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace GuideShots;

/// <summary>AI 그림 픽셀로 정리 창 샷의 준비: 짧은 최적화 예산, "AI가 만든 듯한" 원본(예시 그림을 고르지 않게 키우고 번지게 한 JPG), 후보·최적화 기다리기.</summary>
internal static class PixelateKit
{
    /// <summary>예시 문서 파일 이름(탭·파일 브라우저에 보임).</summary>
    public const string SampleFile = "Wolf-ear adventurer.png";

    public const string SourceName = "Wolf-ear adventurer AI";

    /// <summary>창 옵션을 새로: 불러오면 자동 최적화 끔, 설정 칸 펼침 여부, 창 크기, 최적화하는 프리셋은 앞의 두 개만 체크·짧은 예산으로.</summary>
    public static PixelateOptions Options(bool expanded = false, int width = 1400, int height = 860)
    {
        var o = new PixelateOptions();
        o.Migrate();
        o.AutoOptimizeOnLoad = false;
        o.SettingsExpanded = expanded;
        o.Width = width;
        o.Height = height;
        int optimizing = 0;
        foreach (var p in o.OptimizePresets)
        {
            p.Enabled = p.Sections != 0 && optimizing++ < 2;
            p.Trials = 120;
            p.Seconds = 20;
        }
        App.Settings.Pixelate = o;
        return o;
    }

    /// <summary>
    /// 예시 그림(49×98)을 칸마다 7~8px로 들쭉날쭉하게 키우고, 밝은 단색 배경 위에 살짝 번지게 한 뒤 JPG로 저장한다(AI가 만든 "픽셀 느낌" 그림 흉내).
    /// </summary>
    public static string MakeAiImage(ShotKit k) => MakeAiImage(k, PngIO.Load(ShotKit.SamplePng), 7.4, SourceName);

    /// <summary><paramref name="src"/>를 칸마다 약 <paramref name="scale"/>px로 들쭉날쭉하게 키우고 번지게 해 <paramref name="name"/>.jpg로 저장한다.</summary>
    public static string MakeAiImage(ShotKit k, PixelImage src, double scale, string name)
    {
        const int margin = 44;
        int[] MapAxis(int cells, out int size)
        {
            size = (int)Math.Round(cells * scale) + margin * 2;
            var map = new int[size];
            int cell = 0;
            for (int p = 0; p < size; p++)
            {
                double q = (p - margin) / scale;
                double edge = Math.Sin(cell * 1.7) * 0.18;
                int c = (int)Math.Floor(q + edge);
                map[p] = q < 0 || c >= cells ? -1 : Math.Clamp(c, 0, cells - 1);
                if (map[p] >= 0) cell = map[p];
            }
            return map;
        }
        var mx = MapAxis(src.Width, out int w);
        var my = MapAxis(src.Height, out int h);
        var bg = new Color32(238, 235, 228);
        var sharp = new double[w * h * 3];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = mx[x] < 0 || my[y] < 0 ? Color32.Transparent : src[mx[x], my[y]];
                double a = c.A / 255.0;
                int i = (y * w + x) * 3;
                sharp[i] = c.R * a + bg.R * (1 - a);
                sharp[i + 1] = c.G * a + bg.G * (1 - a);
                sharp[i + 2] = c.B * a + bg.B * (1 - a);
            }
        var rnd = new Random(7);
        var img = new PixelImage(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double r = 0, g = 0, b = 0, sum = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = Math.Clamp(x + dx, 0, w - 1), yy = Math.Clamp(y + dy, 0, h - 1);
                        double wt = (dx == 0 ? 2 : 1) * (dy == 0 ? 2 : 1);
                        int i = (yy * w + xx) * 3;
                        r += sharp[i] * wt; g += sharp[i + 1] * wt; b += sharp[i + 2] * wt; sum += wt;
                    }
                double n = rnd.NextDouble() * 6 - 3;
                img[x, y] = new Color32(Byte(r / sum + n), Byte(g / sum + n), Byte(b / sum + n));
            }
        var path = Path.Combine(k.WorkDir, name + ".jpg");
        ImageWriter.Save(img, path, ExportImageFormat.Jpg, 80);
        return path;
    }

    private static byte Byte(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);

    /// <summary>메인 창(예시 문서 열림)을 띄우고 AI 그림을 원본으로 정리 창을 연 뒤 첫 후보가 끝날 때까지 기다린다.</summary>
    public static PixelateDialog Open(ShotKit k, bool expanded = false, int width = 1400, int height = 860)
    {
        Options(expanded, width, height);
        var main = k.Main(k.CopySample(SampleFile));
        var path = MakeAiImage(k);
        ShotKit.Call(main, "PixelateFile", path);
        k.Settle(400);
        var dlg = k.Windows.OfType<PixelateDialog>().Last();
        WaitCandidates(k, dlg);
        return dlg;
    }

    public static void WaitCandidates(ShotKit k, PixelateDialog dlg, int timeoutMs = 120000)
    {
        // '불러오면 자동 최적화'가 꺼져 있으면 원본을 넣어도 돌리지 않으므로, 준비가 끝나면 체크한 프리셋을 설정 그대로 한 번씩 돌린다
        // (프레임 나누기 적용 뒤와 같은 후보 줄). 그 줄이 끝나고 후보 하나가 골라질 때까지 기다린다.
        var sw = System.Diagnostics.Stopwatch.StartNew();
        bool started = false;
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            k.Settle(200);
            if (ShotKit.Get<object?>(dlg, "_selected") is not null && !Optimizing(dlg)) break;
            if (!started && ShotKit.Get<PixelateSourceSession>(dlg, "_session").Prepared is not null && !Optimizing(dlg))
            {
                started = true;
                ShotKit.Call(dlg, "StartLineup");
            }
        }
        k.Settle(600);
    }

    public static void WaitOptimize(ShotKit k, PixelateDialog dlg, int timeoutMs = 240000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        k.Settle(300);
        while (sw.ElapsedMilliseconds < timeoutMs && Optimizing(dlg)) k.Settle(250);
        k.Settle(800);
    }

    /// <summary>창의 자동 최적화가 도는 중인지(비공개 돌림 상태).</summary>
    public static bool Optimizing(PixelateDialog dlg) => ShotKit.Get<bool>(ShotKit.Get<object>(dlg, "_runner"), "IsRunning");

    /// <summary>설정 칸 단계 머리의 글자(최적화 켜기가 있는 머리는 그 옆 제목).</summary>
    public static string? HeaderText(Expander e) => e.Header switch
    {
        TextBlock t => t.Text,
        Panel p => p.Children.OfType<TextBlock>().FirstOrDefault()?.Text,
        _ => null,
    };

    /// <summary>설정 칸의 단계 접기 상자(머리글 글자로).</summary>
    public static Expander Section(PixelateDialog dlg, string title)
        => ShotKit.All<Expander>(dlg).First(e => HeaderText(e) == title);

    /// <summary>설정 칸에서 <paramref name="open"/> 단계만 펼치고 나머지는 접는다.</summary>
    public static void OnlyExpand(ShotKit k, PixelateDialog dlg, params string[] open)
    {
        foreach (var e in ShotKit.All<Expander>(dlg).Where(e => HeaderText(e) is not null && e.FindAncestorOfType<Window>() is PixelateDialog))
            e.IsExpanded = open.Contains(HeaderText(e));
        k.Settle(600);
    }

    /// <summary>설정 칸을 굴려 <paramref name="section"/>이 칸 맨 위에 오게 한다.</summary>
    public static void ScrollToTop(ShotKit k, Control section)
    {
        var scroll = section.FindAncestorOfType<ScrollViewer>() ?? throw new InvalidOperationException("no settings scroll");
        var content = (Visual)scroll.Content!;
        var y = section.TranslatePoint(new Point(0, 0), content)?.Y ?? 0;
        scroll.Offset = new Vector(0, Math.Max(0, y - 6));
        k.Settle(400);
    }

    /// <summary>팝업 안 컨트롤의 <paramref name="top"/> 창 좌표 사각형(팝업 위치는 플랫폼 구현의 Position — 공개 API가 아님).</summary>
    public static Rect PopupBounds(Control c, Window top)
    {
        var host = TopLevel.GetTopLevel(c) ?? throw new InvalidOperationException("detached");
        var local = ShotKit.Bounds(c, host);
        if (ReferenceEquals(host, top)) return local;
        var pos = host.PlatformImpl?.GetType().GetProperty("Position", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(host.PlatformImpl) is PixelPoint p ? p : default;
        var origin = top.Position;
        return local.Translate(new Vector(pos.X - origin.X, pos.Y - origin.Y));
    }

    /// <summary>열려 있는 팝업(메뉴·목록·툴팁) 중 마지막 것.</summary>
    public static Popup LastOpenPopup()
    {
        var popups = (List<Popup>)typeof(ShotKit).GetField("s_popups", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        return popups.LastOrDefault(p => p.IsOpen) ?? throw new InvalidOperationException("no open popup");
    }

    /// <summary>열린 콤보 상자 목록의 창 좌표 사각형.</summary>
    public static Rect DropDownBounds(ComboBox combo, Window top)
    {
        var popup = ShotKit.All<Popup>(combo).First();
        return PopupBounds((Control)popup.Child!, top);
    }

    /// <summary>컨트롤 둘레를 <paramref name="pad"/>만큼 넓힌 창 좌표 사각형(번호 동그라미가 글자를 덜 가리게).</summary>
    public static Rect Box(Control c, Visual top, double pad = 4) => ShotKit.Bounds(c, top).Inflate(pad);

    /// <summary>
    /// 글자 줄처럼 왼쪽 위 모서리에 번호가 얹히면 첫 글자를 가리는 컨트롤: 왼쪽으로 <paramref name="left"/>만큼 더 넓혀 번호가 글자 앞 빈 곳에 오게 한다.
    /// </summary>
    public static Rect LeftBox(Control c, Visual top, double left = 14, double pad = 2)
    {
        var r = ShotKit.Bounds(c, top).Inflate(pad);
        return new Rect(r.X - left, r.Y, r.Width + left, r.Height);
    }

    /// <summary>번호를 컨트롤 위 빈 곳에 얹도록 위로 <paramref name="up"/>만큼 더 넓힌 사각형(나란한 작은 단추들).</summary>
    public static Rect UpBox(Control c, Visual top, double up = 12, double pad = 2)
    {
        var r = ShotKit.Bounds(c, top).Inflate(pad);
        return new Rect(r.X, r.Y - up, r.Width, r.Height + up);
    }

    /// <summary>남는 너비까지 늘어난 글자 줄에서 실제 글자 부분만.</summary>
    public static Rect TextRect(TextBlock t, Visual top, double pad = 3)
    {
        var b = ShotKit.Bounds(t, top);
        return new Rect(b.X, b.Y, Math.Min(b.Width, t.TextLayout.WidthIncludingTrailingWhitespace + t.Padding.Left + t.Padding.Right), b.Height).Inflate(pad);
    }

    public static Rect Union(Visual top, params Control[] controls)
        => controls.Select(c => ShotKit.Bounds(c, top)).Aggregate((a, b) => a.Union(b));

    /// <summary>위 메뉴 <paramref name="index"/>(0 = 파일, 1 = 편집 …)를 열고 글자가 <paramref name="text"/>인 항목을 돌려준다.</summary>
    public static MenuItem OpenMenu(ShotKit k, MainForm main, int index, string text)
    {
        var top = ShotKit.Find<Menu>(main).Items.OfType<MenuItem>().ElementAt(index);
        k.Click(top, settleMs: 500);
        return ShotKit.All<MenuItem>(main).FirstOrDefault(m => m.Header is not null && m.IsVisible && ShotKit.All<TextBlock>(m).Any(t => t.Text == text))
               ?? throw new InvalidOperationException("no menu item " + text);
    }
}

internal static class PixelateShots
{
    // 여는 방법: AI 메뉴 명령(①), 원본 없이 연 빈 창(②~⑤), 편집 메뉴 명령(⑥).
    [Shot("pixelate-open")]
    public static void Open(ShotKit k)
    {
        PixelateKit.Options(width: 1000, height: 640);
        var main = k.Main(k.CopySample(PixelateKit.SampleFile));

        // ① AI > Pixelate AI image…
        var item = PixelateKit.OpenMenu(k, main, 5, MainStrings.Menu_Ai_Pixelate);
        var r = PixelateKit.PopupBounds(item, main);
        var ai = ShotKit.Find<Menu>(main).Items.OfType<MenuItem>().ElementAt(5);
        var aiBounds = ShotKit.Bounds(ai, main);
        k.Save(main, "pixelate-open", crop: new Rect(Math.Max(0, aiBounds.X - 120), 0, 560, Math.Min(900, r.Bottom + 140)), marks: [r]);
        k.Key(main, Avalonia.Input.Key.Escape);
        k.Settle(300);

        // ②~⑤ 빈 창: 가운데 안내, 파일 찾기, 꺼진 적용·자동 최적화.
        k.Command("AI/AI 그림 픽셀로 정리…");
        k.Settle(800);
        var dlg = k.Windows.OfType<PixelateDialog>().Last();
        k.Settle(500);
        var empty = ShotKit.Get<Control>(dlg, "_emptyState");
        var message = ShotKit.FindText(empty, Ui.Shortcut(UiStrings.Pixelate_Empty));
        var browse = ShotKit.FindText(empty, UiStrings.Pixelate_Browse, ancestorControl: true);
        var ok = ShotKit.Get<Button>(dlg, "OkButton");
        var run = ShotKit.Get<Button>(dlg, "_optRun");
        k.Save(dlg, "pixelate-open-2", marks: [PixelateKit.Box(message, dlg, 12), PixelateKit.Box(browse, dlg), PixelateKit.Box(ok, dlg), PixelateKit.Box(run, dlg)], firstNumber: 2);
        dlg.Close();
        k.Settle(400);

        // ⑥ AI > Pixelate current layer…
        var edit = PixelateKit.OpenMenu(k, main, 5, MainStrings.Menu_Ai_PixelateLayer);
        var er = PixelateKit.PopupBounds(edit, main);
        var editTop = ShotKit.Bounds(ShotKit.Find<Menu>(main).Items.OfType<MenuItem>().ElementAt(5), main);
        var menuRect = PixelateKit.PopupBounds((Control)PixelateKit.LastOpenPopup().Child!, main);
        k.Save(main, "pixelate-open-3", crop: new Rect(Math.Max(0, editTop.X - 40), 0, menuRect.Right + 60 - Math.Max(0, editTop.X - 40), Math.Min(900, Math.Max(er.Bottom + 40, menuRect.Bottom + 12))),
            marks: [er], firstNumber: 6);
        k.Key(main, Avalonia.Input.Key.Escape);
    }

    // 여는 방법: 파일 브라우저에서 그림 파일 우클릭 > Pixelate AI image…(⑦⑧), 원본이 들어온 창의 원본 바꾸기(⑨).
    [Shot("pixelate-open-browser")]
    public static void OpenFromBrowser(ShotKit k)
    {
        PixelateKit.Options();
        var sample = k.CopySample(PixelateKit.SampleFile);
        var jpg = PixelateKit.MakeAiImage(k);
        var main = k.Main(sample, folder: k.WorkDir);
        k.Settle(800);
        var browser = ShotKit.Get<FileBrowserPanel>(main, "_browser");
        var list = ShotKit.Get<ListBox>(browser, "_list");
        var container = ShotKit.All<ListBoxItem>(list).First(c => ShotKit.Get<string>(c.Tag!, "Path") == jpg);
        ShotKit.Call(browser, "SetSelection", (Func<object, bool>)(o => ReferenceEquals(o, container)));
        k.Settle(300);
        k.Click(container, Avalonia.Input.MouseButton.Right, settleMs: 600);
        var item = ShotKit.All<MenuItem>(main).FirstOrDefault(m => m.IsVisible && m.Header as string == UiStrings.Pixelate_MenuItem)
                   ?? throw new InvalidOperationException("no browser pixelate item");
        var r = PixelateKit.PopupBounds(item, main);
        var b = ShotKit.Bounds(container, main);
        var menuRect = PixelateKit.PopupBounds((Control)item.Parent!, main);
        var top = Math.Max(0, b.Y - 70);
        var area = new Rect(0, top, menuRect.Right + 16, menuRect.Bottom + 16 - top);
        k.Save(main, "pixelate-open-4", crop: area, marks: [container, r], firstNumber: 7);

        // 메뉴 항목을 눌러 그 파일을 원본으로 연 창의 원본 바꾸기 단추.
        k.Click(item, settleMs: 800);
        var dlg = k.Windows.OfType<PixelateDialog>().Last();
        PixelateKit.WaitCandidates(k, dlg);
        var replace = ShotKit.Get<Button>(dlg, "_replaceSource");
        var row = (Control)replace.Parent!;
        var rb = ShotKit.Bounds(row, dlg);
        k.Save(dlg, "pixelate-open-5", crop: new Rect(rb.X - 8, rb.Y - 90, 640, rb.Height + 104), marks: [PixelateKit.Box(replace, dlg)], firstNumber: 9);
    }

    // 설정 단계: 접힌 막대(①), 간편 설정의 결과 크기 줄·줄마다 칸 맞추기·모든 프레임이 한 팔레트(②③④), 펼친 단계를 두 개씩(⑤⑥ + 방식 줄 ⑦⑧ …), 7. 정리, 프레임 맞추기.
    [Shot("pixelate-settings")]
    public static void Settings(ShotKit k)
    {
        var dlg = PixelateKit.Open(k, expanded: false, height: 1000);
        ShotKit.Call(dlg, "StopPlayback");
        var toggle = ShotKit.Get<Button>(dlg, "_settingsToggle");
        k.Save(dlg, "pixelate-settings", crop: new Rect(0, 0, 640, 560), marks: [PixelateKit.Box(toggle, dlg, 2)]);

        ShotKit.Call(dlg, "SetSettingsExpanded", true, false);
        k.Settle(800);

        void Pair(string name, int first, string a, string? b, Func<Expander, Expander?, IEnumerable<Mark>> marks)
        {
            if (b is null) PixelateKit.OnlyExpand(k, dlg, a);
            else PixelateKit.OnlyExpand(k, dlg, a, b);
            var ea = PixelateKit.Section(dlg, a);
            var eb = b is null ? null : PixelateKit.Section(dlg, b);
            PixelateKit.ScrollToTop(k, ea);
            var area = ShotKit.Bounds(ea, dlg);
            if (eb is not null) area = area.Union(ShotKit.Bounds(eb, dlg));
            var scroll = ea.FindAncestorOfType<ScrollViewer>()!;
            var view = ShotKit.Bounds(scroll, dlg);
            var crop = new Rect(view.X - 8, area.Y - 14, view.Width + 16, Math.Min(area.Bottom, view.Bottom) - area.Y + 24);
            k.Save(dlg, name, crop: crop, marks: marks(ea, eb), firstNumber: first);
        }

        Pair("pixelate-settings-4", 2, UiStrings.Pixelate_Section_Quick, null, (_, _) =>
        [
            PixelateKit.LeftBox((Control)ShotKit.Get<CheckBox>(dlg, "_quickAuto").Parent!, dlg, 10),
            PixelateKit.LeftBox(ShotKit.Get<CheckBox>(dlg, "_grLock"), dlg, 10),
            PixelateKit.LeftBox(ShotKit.Get<CheckBox>(dlg, "_quickShared"), dlg, 10),
        ]);
        // 배경은 '자동'으로 두어 방식에 따라 보이는 칸(허용 오차·테두리와 이어진 배경만 …)을 보인다(배경 남기기 방식이면 숨음).
        ShotKit.Get<ComboBox>(dlg, "_bgMode").SelectedIndex = 1;
        k.Settle(300);
        Control ModeRow(string field) => (Control)ShotKit.Get<ComboBox>(dlg, field).Parent!;
        Pair("pixelate-settings-2", 5, UiStrings.Pixelate_Section_Background, UiStrings.Pixelate_Section_Frames, (a, b) =>
            [a, b!, PixelateKit.LeftBox(ModeRow("_bgMode"), dlg, 10), PixelateKit.LeftBox(ModeRow("_frMode"), dlg, 10)]);
        // 픽셀 격자 쪽: 두 단계(①②), 두 방식 줄(③④), 고정 크기에 맞추기의 가로×세로 줄·여백(⑤⑥). 칸 색과 팔레트 쪽(①~⑤), 다른 팔레트 방식(⑥).
        ShotKit.Get<ComboBox>(dlg, "_szMode").SelectedIndex = 1;
        k.Settle(300);
        Pair("pixelate-grid", 1, UiStrings.Pixelate_Section_Grid, UiStrings.Pixelate_Section_Size, (a, b) =>
        {
            var pad = ShotKit.Get<Control>(dlg, "_szPad");
            var padLabel = (Control)((Panel)pad.Parent!).Children[((Panel)pad.Parent!).Children.IndexOf(pad) - 1];
            return
            [
                a, b!,
                PixelateKit.LeftBox(ModeRow("_grMode"), dlg, 10, 0),
                PixelateKit.LeftBox(ModeRow("_szMode"), dlg, 10, 0),
                PixelateKit.LeftBox((Control)ShotKit.Get<Control>(dlg, "_szSize").Parent!, dlg, 10, 0),
                PixelateKit.Union(dlg, padLabel, pad).Inflate(new Thickness(12, 2, 2, 2)),
            ];
        });
        var palMethod = ShotKit.Get<ComboBox>(dlg, "_palMethod");
        palMethod.SelectedIndex = 0; // k-평균: 색 수·자동 줄이 보이고 묶음 범위·묶음 반경·팔레트 줄은 숨음
        k.Settle(300);
        Pair("pixelate-palette", 1, UiStrings.Pixelate_Section_Downsample, UiStrings.Pixelate_Section_Palette, (a, b) =>
        {
            var distance = (Control)ShotKit.Get<ComboBox>(dlg, "_palDistance").Parent!;
            var shade = ShotKit.Get<CheckBox>(dlg, "_palShade");
            return [a, b!, PixelateKit.LeftBox(ModeRow("_palMethod"), dlg, 10), PixelateKit.LeftBox(distance, dlg, 10), PixelateKit.LeftBox(shade, dlg, 10)];
        });
        palMethod.SelectedIndex = Array.IndexOf(Enum.GetValues<Chickxel.Core.Pixelate.PaletteMethod>(), Chickxel.Core.Pixelate.PaletteMethod.OkLch);
        k.Settle(300);
        Pair("pixelate-palette-2", 6, UiStrings.Pixelate_Section_Palette, null, (_, _) =>
            [PixelateKit.LeftBox((Control)ShotKit.Get<Control>(dlg, "_palOkL").Parent!, dlg, 10)]);

        // 정리: 7. 정리 단계·외곽선 1px 맞추기 줄·원본 외곽선 기준으로 정리(①②③), 벡터 다시 그리기의 직선·곡선과 모서리 각도(④⑤⑥), 프레임 맞추기(⑦).
        PixelateKit.OnlyExpand(k, dlg, UiStrings.Pixelate_Section_Cleanup);
        var cleanup = PixelateKit.Section(dlg, UiStrings.Pixelate_Section_Cleanup);
        PixelateKit.ScrollToTop(k, cleanup);
        var fit = ShotKit.Get<ComboBox>(dlg, "_clFit");
        var sourceOutline = ShotKit.Get<CheckBox>(dlg, "_clSourceOutline");
        var cb = ShotKit.Bounds(cleanup, dlg);
        var view = ShotKit.Bounds(cleanup.FindAncestorOfType<ScrollViewer>()!, dlg);
        k.Save(dlg, "pixelate-cleanup", crop: new Rect(view.X - 8, cb.Y - 14, view.Width + 16, cb.Height + 28),
            marks: [cleanup, PixelateKit.LeftBox((Control)fit.Parent!, dlg, 10), PixelateKit.LeftBox(sourceOutline, dlg, 10)]);

        fit.SelectedIndex = 3; // 벡터로 다시 그리기에서만 보이는 두 칸을 실제 UI에서 연다.
        k.Settle(300);
        var cleanLines = ShotKit.Get<CheckBox>(dlg, "_clVecClean");
        var cornerAngle = ShotKit.Get<NumericUpDown>(dlg, "_clVecCorner");
        var vectorRow = (Control)cleanLines.Parent!;
        var vectorArea = PixelateKit.Union(dlg, fit, vectorRow);
        k.Save(dlg, "pixelate-cleanup-vector", crop: vectorArea.Inflate(new Thickness(24, 20, 24, 20)),
            marks: [PixelateKit.LeftBox(fit, dlg), PixelateKit.LeftBox(cleanLines, dlg), PixelateKit.LeftBox(cornerAngle, dlg)],
            firstNumber: 4);

        Pair("pixelate-cleanup-2", 7, UiStrings.Pixelate_Section_Consistency, null, (a, _) => [a]);
    }

    // 후보와 점수: 후보 칸·방식 이름·프리셋 이름(고친 값으로 돌린 "이름_1" 칸)·점수 내역(①~④)과 체크했지만 돌리지 않은 프리셋 칸(⑤), 후보 풍선의 점수 내역(⑥).
    [Shot("pixelate-candidates")]
    public static void Candidates(ShotKit k)
    {
        var dlg = PixelateKit.Open(k, expanded: false);
        ShotKit.Call(dlg, "StopPlayback");
        // 저장하지 않고 값 하나를 고쳐 정리하기: 맨 앞에 "이름_1" 칸이 생긴다.
        var specks = ShotKit.Get<NumericUpDown>(dlg, "_bgSpecks");
        specks.Value = (specks.Value ?? 0) + 6;
        k.Settle(200);
        ShotKit.Call(dlg, "RunCurrent");
        PixelateKit.WaitOptimize(k, dlg);
        ShotKit.Call(dlg, "StopPlayback");
        // 설정 창에서 프리셋 하나를 더 체크한 모습: 후보 줄 끝에 "돌리지 않음" 칸이 생긴다.
        var idlePreset = App.Settings.Pixelate!.OptimizePresets.First(p => !p.Enabled && p.Sections != 0);
        idlePreset.Enabled = true;
        ShotKit.Call(dlg, "RebuildTiles");
        k.Settle(600);

        var info = ShotKit.Get<TextBlock>(dlg, "_selectedInfo");
        var breakdown = ShotKit.Get<TextBlock>(dlg, "_breakdown");
        var tiles = ShotKit.Get<WrapPanel>(dlg, "_tiles");
        var scroll = tiles.FindAncestorOfType<ScrollViewer>()!;
        var tileList = tiles.Children.OfType<Decorator>().ToList();
        List<TextBlock> Lines(Decorator tile) => [.. ((StackPanel)tile.Child!).Children.OfType<TextBlock>()];
        // 결과 칸: 이름 · 색 수와 크기 · 외곽선 맞추기 방식 (· 까닭과 점수). 아직 돌리지 않은 칸은 이름 · "돌리지 않음"뿐.
        var results = tileList.Where(t => Lines(t).Count >= 3).ToList();
        var idle = tileList.Last(t => Lines(t).Count < 3);
        var thin = results.FirstOrDefault(t => Lines(t)[2].Text == UiStrings.Pixelate_Fit_Thin) ?? results[0];
        var title = Lines(results[0])[0];
        var area = PixelateKit.Union(dlg, info, breakdown, scroll);
        k.Save(dlg, "pixelate-candidates-2", crop: new Rect(area.X - 40, area.Y - 4, area.Width + 48, area.Height + 12),
            marks: [scroll, PixelateKit.LeftBox(Lines(thin)[2], dlg), PixelateKit.LeftBox(title, dlg), PixelateKit.LeftBox(breakdown, dlg, 26, 1), PixelateKit.Box(idle, dlg, 2)]);

        // 후보 칸 풍선(점수 항목별 내역).
        var tip = results[Math.Min(1, results.Count - 1)];
        k.Hover(dlg, ShotKit.Center(tip, dlg), 200);
        ToolTip.SetIsOpen(tip, true);
        k.Settle(600);
        var popup = PixelateKit.LastOpenPopup();
        var pr = PixelateKit.PopupBounds((Control)popup.Child!, dlg);
        var tr = ShotKit.Bounds(tip, dlg);
        k.Save(dlg, "pixelate-candidates-3", crop: pr.Union(tr).Inflate(16), marks: [pr], firstNumber: 6);
        ToolTip.SetIsOpen(tip, false);
    }

    // 자동 최적화 쪽: 끝난 뒤 막대(①~⑦ — ④ 이어서 최적화), 도는 중의 취소·진행·프리셋 칸(⑧~⑪).
    // 자동 최적화 설정 창 쪽(①~⑤), 점수와 최적화 기준 쪽의 0. 최적화 기준과 칸별 최적화 체크(①②).
    [Shot("pixelate-optimize")]
    public static void Optimize(ShotKit k)
    {
        var dlg = PixelateKit.Open(k);
        ShotKit.Call(dlg, "StopPlayback");
        var run = ShotKit.Get<Button>(dlg, "_optRun");
        var bar = (Control)run.Parent!;
        var tiles = ShotKit.Get<WrapPanel>(dlg, "_tiles");
        var scroll = tiles.FindAncestorOfType<ScrollViewer>()!;
        var settingsButton = ShotKit.All<Button>(bar).First(b => !ReferenceEquals(b, run) && b.IsVisible);
        var graph = ShotKit.Get<Control>(dlg, "_optGraph");
        var text = ShotKit.Get<TextBlock>(dlg, "_optText");
        var revert = ShotKit.Get<Button>(dlg, "_optRevert");
        var breakdown = ShotKit.Get<TextBlock>(dlg, "_breakdown");
        breakdown.Opacity = 0; // 바로 위 점수 내역 줄 끝이 잘려 보이지 않게.

        // 도는 중: 취소 단추, 진행 한 줄, 도는 프리셋 칸(노란 테두리)과 기다리는 프리셋 칸.
        ShotKit.Call(dlg, "StartOptimize");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 20000 && ShotKit.Get<int>(dlg, "_optDone") < 40 && PixelateKit.Optimizing(dlg)) k.Settle(50);
        if (!PixelateKit.Optimizing(dlg)) throw new InvalidOperationException("optimize finished before the running shot");
        var pending = tiles.Children.OfType<Decorator>().ToList();
        if (pending.Count < 2) throw new InvalidOperationException("expected a running and a waiting preset tile");
        var runningArea = ShotKit.Bounds(bar, dlg).Union(ShotKit.Bounds(scroll, dlg));
        var progress = PixelateKit.TextRect(text, dlg);
        k.Save(dlg, "pixelate-optimize-2", crop: new Rect(runningArea.X - 24, runningArea.Y - 32, runningArea.Width + 30, runningArea.Height + 38),
            marks: [PixelateKit.UpBox(run, dlg), new Rect(progress.X, progress.Y - 12, progress.Width, progress.Height + 12), PixelateKit.Box(pending[0], dlg, 2), PixelateKit.Box(pending[1], dlg, 2)],
            firstNumber: 8);

        PixelateKit.WaitOptimize(k, dlg);
        // 시도 수·시간 예산으로 끝난 후보를 골라 '이어서 최적화' 단추가 보이게 한다.
        var continueButton = ShotKit.Get<Button>(dlg, "_optContinue");
        string[] budgetStops = [UiStrings.Pixelate_Opt_Marker_Trials.Split('(')[0], UiStrings.Pixelate_Opt_Marker_Time.Split('(')[0]];
        TextBlock Marker(Decorator t) => ((StackPanel)t.Child!).Children.OfType<TextBlock>().Last();
        if (!continueButton.IsVisible
            && tiles.Children.OfType<Decorator>().FirstOrDefault(t => budgetStops.Any(s => Marker(t).Text?.StartsWith(s, StringComparison.Ordinal) == true)) is { } stopped)
            k.Click(stopped, settleMs: 800);
        if (!continueButton.IsVisible) throw new InvalidOperationException("no candidate stopped by the trial or time budget");
        var optimized = tiles.Children.OfType<Decorator>().FirstOrDefault(t => ((StackPanel)t.Child!).Children.OfType<TextBlock>().Any(x => x.Foreground == AppTheme.AccentBrush))
                        ?? throw new InvalidOperationException("no optimized tile");
        var marker = Marker(optimized);
        var area = ShotKit.Bounds(bar, dlg).Union(ShotKit.Bounds(scroll, dlg));
        var line = PixelateKit.TextRect(text, dlg);
        k.Save(dlg, "pixelate-optimize", crop: new Rect(area.X - 24, area.Y - 32, area.Width + 30, area.Height + 38), marks:
        [
            PixelateKit.UpBox(run, dlg),
            PixelateKit.UpBox(settingsButton, dlg),
            PixelateKit.UpBox(graph, dlg),
            PixelateKit.UpBox(continueButton, dlg),
            PixelateKit.UpBox(revert, dlg),
            new Rect(line.X, line.Y - 12, line.Width, line.Height + 12),
            PixelateKit.LeftBox(marker, dlg),
        ]);

        // 자동 최적화 설정 창: 돌릴 프리셋 체크 목록·이름 바꾸기/복사/지우기·시도 기록(펼침)·불러오면 자동 최적화·초기화.
        ShotKit.Call(dlg, "OpenOptimizeSettings");
        k.Settle(800);
        var win = ShotKit.Get<Window>(dlg, "_optSettingsWindow");
        win.Height = 640;
        k.Settle(300);
        var history = ShotKit.All<Expander>(win).First(e => e.Header is TextBlock t && t.Text == UiStrings.Pixelate_Opt_History);
        history.IsExpanded = true;
        k.Settle(600);
        var presetList = ShotKit.Get<ListBox>(dlg, "_optPresetList");
        var auto = ShotKit.Get<CheckBox>(dlg, "_optAuto");
        var presetButtons = (Control)ShotKit.All<Button>(win).First(b => ToolTip.GetTip(b) as string == UiStrings.Pixelate_Preset_Rename).Parent!;
        var reset = ShotKit.Get<Button>(dlg, "_optResetButton");
        k.Save(win, "pixelate-optimize-settings", marks:
        [
            PixelateKit.Box(presetList, win, 2),
            PixelateKit.Box(presetButtons, win, 2),
            PixelateKit.Box(history, win, 2),
            PixelateKit.UpBox(auto, win, 10),
            PixelateKit.UpBox(reset, win, 10),
        ]);
        win.Close();
        k.Settle(400);

        // 설정 칸: 0. 최적화 기준(펼침)과 그 아래 단계 머리의 최적화 체크.
        ShotKit.Call(dlg, "SetSettingsExpanded", true, false);
        k.Settle(800);
        PixelateKit.OnlyExpand(k, dlg, UiStrings.Pixelate_Section_Criteria);
        var criteria = PixelateKit.Section(dlg, UiStrings.Pixelate_Section_Criteria);
        PixelateKit.ScrollToTop(k, criteria);
        var background = PixelateKit.Section(dlg, UiStrings.Pixelate_Section_Background);
        var toggle = ShotKit.Get<System.Collections.IDictionary>(dlg, "_sectionToggles").Values.OfType<CheckBox>()
            .First(c => ReferenceEquals(c.FindAncestorOfType<Expander>(), background));
        var sections = ShotKit.Bounds(criteria, dlg).Union(ShotKit.Bounds(background, dlg));
        var view = ShotKit.Bounds(criteria.FindAncestorOfType<ScrollViewer>()!, dlg);
        k.Save(dlg, "pixelate-score", crop: new Rect(view.X - 8, sections.Y - 14, view.Width + 16, Math.Min(sections.Bottom, view.Bottom) - sections.Y + 24),
            marks: [criteria, PixelateKit.Box(toggle, dlg, 2)]);

        // 점수 가중치 표에서 선 깔끔함 줄(기본 비중 1)을 실제 설정으로 보인다.
        var weights = ShotKit.Get<NumericUpDown[]>(dlg, "_crWeights")[0].FindAncestorOfType<Grid>()!;
        PixelateKit.ScrollToTop(k, weights);
        var lineLabel = weights.Children.OfType<Control>()
            .First(c => ShotKit.All<TextBlock>(c).Prepend(c as TextBlock).Any(t => t?.Text == UiStrings.Pixelate_Score_LineRegularity));
        var lineWeight = weights.Children.OfType<NumericUpDown>()
            .First(n => Grid.GetRow(n) == Grid.GetRow(lineLabel) && Grid.GetColumn(n) == Grid.GetColumn(lineLabel) + 1);
        var weightsArea = ShotKit.Bounds(weights, dlg).Union(ShotKit.Bounds(lineWeight, dlg)).Inflate(new Thickness(10, 12, 16, 14));
        k.Save(dlg, "pixelate-score-line", crop: weightsArea,
            marks: [PixelateKit.LeftBox(lineLabel, dlg), PixelateKit.Box(lineWeight, dlg)], firstNumber: 3);

        // 7. 정리의 최적화 체크가 벡터 모서리 각도에 적용되는 조건을 같은 그림에 표시한다.
        PixelateKit.OnlyExpand(k, dlg, UiStrings.Pixelate_Section_Cleanup);
        var cleanupSection = PixelateKit.Section(dlg, UiStrings.Pixelate_Section_Cleanup);
        var cleanupToggle = ShotKit.Get<System.Collections.IDictionary>(dlg, "_sectionToggles").Values.OfType<CheckBox>()
            .First(c => ReferenceEquals(c.FindAncestorOfType<Expander>(), cleanupSection));
        cleanupToggle.IsChecked = true;
        PixelateKit.ScrollToTop(k, cleanupSection);
        var vectorFit = ShotKit.Get<ComboBox>(dlg, "_clFit");
        vectorFit.SelectedIndex = 3;
        var vectorCorner = ShotKit.Get<NumericUpDown>(dlg, "_clVecCorner");
        k.Settle(300);
        var optimizeArea = PixelateKit.Union(dlg, cleanupSection, vectorFit, (Control)vectorCorner.Parent!)
            .Inflate(new Thickness(12, 10, 12, 12));
        k.Save(dlg, "pixelate-optimize-vector", crop: optimizeArea,
            marks: [PixelateKit.Box(cleanupToggle, dlg), PixelateKit.LeftBox(vectorFit, dlg), PixelateKit.LeftBox(vectorCorner, dlg)],
            firstNumber: 12);
    }

    // 원본과 미리보기 쪽: 전체 창(①~⑤), 원본 아래 막대(⑥). 색 빼기와 고정 색 쪽(①~③), 크게 보기와 색 판정 쪽(①~⑥),
    // 픽셀 격자 쪽의 칸 경계 지역 보정(⑦), 설정 단계 쪽의 스티커 테두리 지우기·배경 남기기(⑨⑩).
    [Shot("pixelate-view")]
    public static void View(ShotKit k)
    {
        var dlg = PixelateKit.Open(k);
        ShotKit.Call(dlg, "StopPlayback");
        k.Settle(300);
        var source = ShotKit.Get<Control>(dlg, "_sourceView");
        var preview = ShotKit.Get<Control>(dlg, "_preview");
        var colors = ShotKit.Get<Control>(dlg, "_colors");
        var play = (Control)ShotKit.Get<Button>(dlg, "_playButton").Parent!;
        var strip = ShotKit.Get<Control>(dlg, "_strip").FindAncestorOfType<ScrollViewer>()!;
        var tiles = ShotKit.Get<WrapPanel>(dlg, "_tiles").FindAncestorOfType<ScrollViewer>()!;
        // 번호가 머리글 글자를 가리지 않게 왼쪽 빈 곳(접힌 설정 막대·두 칸 사이)에 얹는다. 원본 칸 테두리는 오른쪽을 조금 줄여 옆 칸 번호와 겹치지 않게.
        var sb = ShotKit.Bounds(source, dlg);
        var pr = PixelateKit.Union(dlg, play, strip);
        k.Save(dlg, "pixelate-view", marks:
        [
            new Rect(sb.X - 12, sb.Y, sb.Width - 10, sb.Height),
            PixelateKit.LeftBox(preview, dlg, 12, 0),
            PixelateKit.LeftBox(colors, dlg, 12, 1),
            new Rect(pr.X - 13, pr.Y - 1, pr.Width + 14, pr.Height + 2),
            tiles,
        ]);

        // 원본 아래 막대(결과 크기는 설정 칸 '간편 설정'으로 옮김).
        var showGrid = ShotKit.Get<ToggleButton>(dlg, "_showGrid");
        var toolbar = (Control)showGrid.Parent!;
        var tb = ShotKit.Bounds(toolbar, dlg);
        k.Save(dlg, "pixelate-view-2", crop: new Rect(tb.X - 8, tb.Y - 36, tb.Width + 20, tb.Height + 46), marks:
        [
            PixelateKit.UpBox(showGrid, dlg),
        ], firstNumber: 6);

        // 색 하나를 빼 둔 모습(우클릭과 같음): 뺀 견본은 끝에 흐리게, "색 빼기 1개 적용 중 · 모두 되살리기", 끝의 + (원본에서 색 추가).
        var selected = ShotKit.Get<object>(dlg, "_selected");
        var palette = ShotKit.Get<IEnumerable<Color32>>(ShotKit.Get<object>(selected, "Result"), "Palette").ToList();
        ShotKit.Call(dlg, "ToggleColor", palette[Math.Min(6, palette.Count - 1)]);
        k.Settle(500);
        var swatches = ShotKit.Get<WrapPanel>(colors, "_swatches");
        var add = ShotKit.Get<Control>(colors, "_add");
        var excluded = swatches.Children.OfType<Control>().Where(c => !ReferenceEquals(c, add)).Last();
        var notice = ShotKit.Get<Control>(colors, "_notice");
        var area = ShotKit.Bounds(colors, dlg).Union(ShotKit.Bounds(strip, dlg));
        k.Save(dlg, "pixelate-color-edit", crop: new Rect(area.X - 34, area.Y - 40, Math.Min(area.Width, 420) + 46, area.Height + 48), marks:
        [
            PixelateKit.UpBox(excluded, dlg, 34),
            PixelateKit.Union(dlg, [.. ((Panel)notice).Children]).Inflate(new Thickness(16, 2, 3, 2)),
            PixelateKit.UpBox(add, dlg, 6),
        ]);
        ShotKit.Call(dlg, "RestoreAllColors");
        k.Settle(400);

        // 크게 보기: 결과 칸·원본 칸·격자 보기 단추·그림 맞춤 단추·색 견본, 결과 픽셀을 좌클릭해 연 색 판정 줄.
        ShotKit.Call(dlg, "OpenZoom");
        k.Settle(800);
        var zoom = ShotKit.Get<Control>(dlg, "_zoom");
        var pair = (Control)ShotKit.Get<object>(zoom, "View");
        var origin = ShotKit.Bounds(pair, dlg).TopLeft;
        var left = ShotKit.Get<Rect>(pair, "LeftPane").Translate(origin);
        var right = ShotKit.Get<Rect>(pair, "RightPane").Translate(origin);
        var gridButton = ShotKit.Get<ToggleButton>(zoom, "GridButton");
        var fitButton = ShotKit.All<Button>(zoom).First(b => ToolTip.GetTip(b) as string == UiStrings.Pixelate_Zoom_Fit);
        var zoomColors = ShotKit.Get<Control>(dlg, "_zoomColors");
        var frameIndex = ShotKit.Get<int>(preview, "Index");
        var frameImage = ShotKit.Get<PixelImage>(preview, "FrameImage");
        var (px, py) = (frameImage.Width / 2, frameImage.Height * 2 / 5);
        while (py < frameImage.Height - 1 && frameImage[px, py].A == 0) py++;
        ShotKit.Call(dlg, "OnResultPixel", frameIndex, px, py);
        k.Settle(3000);
        var trace = ShotKit.Get<Control>(dlg, "_trace");
        k.Save(dlg, "pixelate-zoom", marks:
        [
            new Rect(left.X - 14, left.Y, left.Width - 6, left.Height),
            new Rect(right.X - 14, right.Y, right.Width + 14, right.Height),
            PixelateKit.Box(gridButton, dlg, 2),
            PixelateKit.Box(fitButton, dlg, 2),
            PixelateKit.LeftBox(zoomColors, dlg, 12),
            PixelateKit.LeftBox(trace, dlg, 12),
        ]);
        ShotKit.Call(dlg, "CloseZoom");
        k.Settle(300);

        // 왼쪽 설정: 픽셀 격자의 칸 경계 지역 보정(⑦), 배경의 스티커 테두리 지우기·배경 남기기(⑨⑩ — 배경 방식 '자동'일 때 보임).
        ShotKit.Call(dlg, "SetSettingsExpanded", true, false);
        k.Settle(800);
        PixelateKit.OnlyExpand(k, dlg, UiStrings.Pixelate_Section_Grid);
        var grid = PixelateKit.Section(dlg, UiStrings.Pixelate_Section_Grid);
        PixelateKit.ScrollToTop(k, grid);
        var local = ShotKit.Get<CheckBox>(dlg, "_grLocal");
        var minCell = (Control)ShotKit.Get<Control>(dlg, "_grLocalMinCell").Parent!;
        k.SaveControl(grid, "pixelate-grid-2", pad: 14, marks: [PixelateKit.Union(dlg, local, minCell).Inflate(new Thickness(12, 4, 4, 4))], firstNumber: 7);

        ShotKit.Get<ComboBox>(dlg, "_bgMode").SelectedIndex = 1;
        k.Settle(300);
        PixelateKit.OnlyExpand(k, dlg, UiStrings.Pixelate_Section_Background);
        var bg = PixelateKit.Section(dlg, UiStrings.Pixelate_Section_Background);
        PixelateKit.ScrollToTop(k, bg);
        k.SaveControl(bg, "pixelate-settings-3", pad: 14, marks: [PixelateKit.LeftBox(ShotKit.Get<CheckBox>(dlg, "_bgSticker"), dlg, 10, 0), PixelateKit.LeftBox(ShotKit.Get<CheckBox>(dlg, "_bgKeep"), dlg, 10, 0)], firstNumber: 9);
    }

    // 넣기: 넣기 단계(①~④) + 창 아래 단추(⑤ 프리셋 정리 ⑥ 이미지 크기만큼 늘리기 ⑦ 새 탭에 추가 ⑧ 적용).
    [Shot("pixelate-output")]
    public static void Output(ShotKit k)
    {
        var dlg = PixelateKit.Open(k, expanded: true);
        PixelateKit.OnlyExpand(k, dlg, UiStrings.Pixelate_Section_Output);
        var section = PixelateKit.Section(dlg, UiStrings.Pixelate_Section_Output);
        PixelateKit.ScrollToTop(k, section);
        var layer = ShotKit.Get<RadioButton>(dlg, "_outLayer");
        var doc = ShotKit.Get<RadioButton>(dlg, "_outDoc");
        var duration = (Control)ShotKit.Get<Control>(dlg, "_outDuration").Parent!;
        var palette = ShotKit.Get<CheckBox>(dlg, "_outPalette");
        k.SaveControl(section, "pixelate-output", pad: 14, marks:
        [
            PixelateKit.LeftBox(layer, dlg, 10),
            PixelateKit.LeftBox(doc, dlg, 10),
            PixelateKit.LeftBox(duration, dlg, 10),
            PixelateKit.LeftBox(palette, dlg, 10),
        ]);
        var reset = ShotKit.Get<Button>(dlg, "_resetCandidates");
        var grow = ShotKit.Get<CheckBox>(dlg, "_growCanvas");
        var newTab = ShotKit.Get<Button>(dlg, "_newTab");
        var ok = ShotKit.Get<Button>(dlg, "OkButton");
        var row = (Control)newTab.Parent!;
        var rb = ShotKit.Bounds(row, dlg);
        var left = Math.Max(0, ShotKit.Bounds(reset, dlg).X - 40);
        k.Save(dlg, "pixelate-output-2", crop: new Rect(left, rb.Y - 40, dlg.Bounds.Width - left, rb.Height + 52),
            marks: [PixelateKit.Box(reset, dlg, 0), PixelateKit.LeftBox(grow, dlg, 4, 1), PixelateKit.Box(newTab, dlg, 2), PixelateKit.Box(ok, dlg, 2)], firstNumber: 5);
    }

    // AI로 다듬기: AI 단계(①~⑥) + 모델 목록(⑦).
    [Shot("pixelate-ai")]
    public static void Ai(ShotKit k)
    {
        var dlg = PixelateKit.Open(k, expanded: true);
        PixelateKit.OnlyExpand(k, dlg, UiStrings.Pixelate_Section_Ai);
        var section = PixelateKit.Section(dlg, UiStrings.Pixelate_Section_Ai);
        var touch = ShotKit.Get<CheckBox>(dlg, "_aiTouch");
        touch.IsChecked = true;
        k.Settle(300);
        PixelateKit.ScrollToTop(k, section);
        var prompt = ShotKit.Get<TextBox>(dlg, "_aiPrompt");
        var provider = ShotKit.Get<ComboBox>(dlg, "_aiProvider");
        var reference = ShotKit.Get<CheckBox>(dlg, "_aiReference");
        var rank = ShotKit.FindText(section, UiStrings.Pixelate_Ai_Rank, ancestorControl: true);
        var count = ShotKit.Get<Control>(dlg, "_aiRankCount");
        k.SaveControl(section, "pixelate-ai", pad: 14, marks:
        [
            PixelateKit.LeftBox(touch, dlg, 10),
            PixelateKit.LeftBox(prompt, dlg, 10, 1),
            PixelateKit.Box(provider, dlg, 2),
            PixelateKit.LeftBox(reference, dlg, 10),
            PixelateKit.LeftBox(rank, dlg, 10),
            PixelateKit.Box(count, dlg, 2),
        ]);

        provider.IsDropDownOpen = true;
        k.Settle(500);
        var list = PixelateKit.DropDownBounds(provider, dlg);
        var sb = ShotKit.Bounds(section, dlg);
        // 목록이 위로 펼쳐져도 담기게 위쪽을 목록 머리까지 넓힌다.
        var top = Math.Max(0, Math.Min(sb.Y - 14, list.Y - 20));
        k.Save(dlg, "pixelate-ai-2", crop: new Rect(sb.X - 14, top, sb.Width + 28, Math.Max(list.Bottom + 20, ShotKit.Bounds(provider, dlg).Bottom + 80) - top),
            marks: [list], firstNumber: 7);
        provider.IsDropDownOpen = false;
    }

    // 프리셋 줄: 목록(①)·저장(②)·프리셋 설정(③)·정리하기(④), 이름 바꾸기 창(⑥ — 자동 최적화 설정 쪽).
    [Shot("pixelate-presets")]
    public static void Presets(ShotKit k)
    {
        var dlg = PixelateKit.Open(k, expanded: true);
        PixelateKit.OnlyExpand(k, dlg);
        var combo = ShotKit.Get<ComboBox>(dlg, "_preset");
        combo.SelectedIndex = 0;
        k.Settle(800);
        combo.IsDropDownOpen = true;
        k.Settle(500);
        var row = (Control)combo.Parent!;
        var buttons = row.GetVisualChildren().OfType<Button>().ToList();
        var list = PixelateKit.DropDownBounds(combo, dlg);
        var b = ShotKit.Bounds(row, dlg);
        k.Save(dlg, "pixelate-presets", crop: new Rect(0, Math.Max(0, b.Y - 16), b.Right + 40, Math.Max(list.Bottom, b.Bottom) - b.Y + 40),
            marks: [list.Union(PixelateKit.Box(combo, dlg, 0)), .. buttons.Select(x => PixelateKit.Box(x, dlg, 2))]);
        combo.IsDropDownOpen = false;
        k.Settle(300);

        k.Dialog(() => ShotKit.Call(dlg, "RenamePreset", dlg, ShotKit.Get<object>(dlg, "_current")), w =>
        {
            var box = ShotKit.Find<TextBox>(w);
            box.Text = "Chibi 48px";
            box.CaretIndex = box.Text.Length;
            ShotKit.Pump(300);
            k.Save(w, "pixelate-presets-2", marks: [PixelateKit.Box(box, w, 2)], firstNumber: 6);
        });
    }

    /// <summary>원본 보기의 뽑아서 찾을 프레임: 같은 그림 12프레임을 이은 원본, 뽑을 수 5 → 1·4·7·9·12번이 노란 테두리(나머지 파랑).</summary>
    [Shot("pixelate-view-sampled")]
    public static void ViewSampled(ShotKit k)
    {
        PixelateKit.Options(false, 1400, 860);
        var main = k.Main(k.CopySample(PixelateKit.SampleFile));
        var img = ImageUtil.DecodeAnimation(PixelateKit.MakeAiImage(k), 1)!.Images[0];
        var frames = Enumerable.Range(0, 12).Select(_ => img.Clone()).ToList();
        ShotKit.Call(main, "ShowPixelate", PixelateInput.FromFrames(frames, "walk", null), null);
        k.Settle(400);
        var dlg = k.Windows.OfType<PixelateDialog>().Last();
        PixelateKit.WaitCandidates(k, dlg);
        ShotKit.Get<NumericUpDown>(dlg, "_crSampleFrames").Value = 5;
        k.Settle(300);
        k.SaveControl(ShotKit.Get<Control>(dlg, "_sourceView"), "pixelate-view-sampled");
    }
}
