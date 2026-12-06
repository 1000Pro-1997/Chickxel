using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace GuideShots;

/// <summary>
/// 3D 모델 장의 픽셀로 3D 만들기(model-pixel3d*): 창 전체(정면 캔버스), 아치의 '왼쪽 · 안쪽 1' 옆면·윗면·아랫면 캔버스, 맞은편 면의 몫 태그,
/// 곧은 선, 3D 미리보기, 그리고 실제 덩어리(<see cref="PixelModel.Build"/>)를 그린 비교 그림(생략한 면 모양·곧은 선). 예시 모델은 코드로 만든다.
/// </summary>
internal static class PixelModelShots
{
    private static readonly Color32 Stone = new(156, 156, 170), StoneDark = new(118, 118, 134), Side = new(132, 132, 148),
        Moss = new(110, 170, 80), MossDark = new(80, 135, 60), Wood = new(186, 128, 74), WoodDark = new(150, 98, 56), WoodSide = new(166, 112, 64),
        Apple = new(220, 70, 60);

    /// <summary>문자 그림 → 그림(<paramref name="colors"/>에 없는 글자는 투명).</summary>
    private static PixelImage Map(Dictionary<char, Color32> colors, params string[] rows)
    {
        var img = new PixelImage(rows[0].Length, rows.Length);
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (colors.TryGetValue(rows[y][x], out var c)) img.Set(x, y, c);
        return img;
    }

    /// <summary>면 캔버스의 줄 <paramref name="line"/>을 깊이 <paramref name="from"/>~<paramref name="to"/>만 칠한다.</summary>
    private static void Paint(PixelModelFace face, int line, int from, int to, Color32 color)
    {
        for (int z = from; z <= to; z++)
        {
            var (x, y) = face.CanvasPoint(line, z);
            face.Canvas.Set(x, y, color);
        }
    }

    /// <summary>
    /// 돌 문(n 모양 아치, 14×12, 깊이 6): 맨 위 이끼 줄, 위 네 줄은 들보, 아래 여덟 줄은 두 다리. 왼쪽·오른쪽 바깥 면을 그려 들보는 깊이 전체(이끼 줄은 맨 뒤 한 칸을 뺌),
    /// 다리는 깊이 1~4만(가운데) 남긴다 — 안쪽 면(아치 안의 다리 옆)은 그리지 않아 같은 줄의 바깥 면을 따른다. 윗면·아랫면·뒷면은 자동.
    /// </summary>
    private static PixelModel Gate()
    {
        var front = Map(new() { ['m'] = Moss, ['M'] = MossDark, ['s'] = Stone, ['d'] = StoneDark },
            "mMmmMmmMmmMmmM",
            "ssssssssssssss",
            "sdsssdsssdsssd",
            "ssssssssssssss",
            "ssds......sdss",
            "ssss......ssss",
            "sdss......ssds",
            "ssss......ssss",
            "ssds......sdss",
            "ssss......ssss",
            "sdss......ssds",
            "dddd......dddd");
        var model = new PixelModel(front, 6);
        foreach (var side in new[] { PixelModelSide.Left, PixelModelSide.Right })
        {
            var outer = model.FacesOf(side).First(f => f.Layer == 0);
            for (int y = 0; y < model.Height; y++)
                if (y < 4) Paint(outer, y, 0, y == 0 ? 4 : 5, y == 0 ? Moss : Side);
                else Paint(outer, y, 1, 4, y == model.Height - 1 ? StoneDark : Side);
        }
        return model;
    }

    /// <summary>
    /// 비탈(12×10 나무 상자, 깊이 14): 왼쪽 면에 앞 위 모서리에서 뒤 아래로 곧은 선을 긋고 그 아래를 칠해 쐐기 모양. <paramref name="line"/>이면 그 선을 곧은 선으로 둔다.
    /// </summary>
    private static PixelModel Ramp(bool line)
    {
        var front = Map(new() { ['w'] = Wood, ['W'] = WoodDark },
            "WWWWWWWWWWWW",
            "wwwwwwwwwwww",
            "wwwwwwwwwwww",
            "WWWWWWWWWWWW",
            "wwwwwwwwwwww",
            "wwwwwwwwwwww",
            "WWWWWWWWWWWW",
            "wwwwwwwwwwww",
            "wwwwwwwwwwww",
            "WWWWWWWWWWWW");
        var model = new PixelModel(front, 14);
        var left = model.FacesOf(PixelModelSide.Left).Single();
        var c = left.Canvas;
        // 선: 캔버스 (0, 9)(뒤 아래) ~ (13, 0)(앞 위) — 왼쪽 면은 오른쪽 끝이 정면
        var cells = Shapes.Connect(new System.Drawing.Point(0, c.Height - 1), new System.Drawing.Point(c.Width - 1, 0), orthogonal: false);
        var top = new int[c.Width];
        Array.Fill(top, c.Height);
        foreach (var p in cells) top[p.X] = Math.Min(top[p.X], p.Y);
        for (int x = 0; x < c.Width; x++)
            for (int y = top[x]; y < c.Height; y++)
                c.Set(x, y, cells.Any(p => p.X == x && p.Y == y) ? WoodDark : WoodSide);
        if (line)
            left.Guides.Add(new PixelModelGuide(new Vector2(0.5f, c.Height - 0.5f), new Vector2(c.Width - 0.5f, 0.5f), 1, [.. cells.Select(p => (p.X, p.Y))]));
        return model;
    }

    /// <summary>둥근 사과(16×16 원, 깊이 16) — 생략한 면 모양 비교.</summary>
    private static PixelModel Disc(PixelModelShape shape, int autoDepth)
    {
        var front = new PixelImage(16, 16);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                if ((x - 7.5) * (x - 7.5) + (y - 7.5) * (y - 7.5) <= 7.6 * 7.6) front.Set(x, y, Apple);
        return new PixelModel(front, 16) { Shape = shape, AutoDepth = autoDepth };
    }

    // ───────────── 창 ─────────────

    private static T F<T>(Window w, string name) => ShotKit.Get<T>(w, name);

    private static Rect Box(Control c, Window w, double pad = 3) => ShotKit.Bounds(c, w).Inflate(pad);

    /// <summary>미리보기 덩어리 만들기·그리기(다른 스레드)가 끝날 때까지 기다린다(모달 창 안).</summary>
    private static void Wait(int ms = 1500) => ShotKit.Pump(ms);

    /// <summary>픽셀로 3D 만들기 창을 연다(메인 창의 팔레트 — 문서 그림 단추도 보이게).</summary>
    private static void Open(ShotKit k, MainForm m, PixelModel model, Action<Window> withWindow, Color32? primary = null)
    {
        var palettes = ShotKit.Get<ColorPanel>(m, "_colors").Palettes;
        k.Dialog(() => new PixelModelDialog(model, primary ?? Stone, [Stone, StoneDark, Moss, Side], palettes, ColorPickerMode.Square, _ => "", () => [],
            exportPixels: _ => { }, addLayer: _ => { }).ShowDialog(m), w =>
        {
            Wait(2000);
            withWindow(w);
        }, settleMs: 1500);
    }

    /// <summary>대표 기능 카드 움짤: 정면에 원을 그리면 3D 미리보기에 깊이가 생기는 모습.</summary>
    [Shot("clip-tutorial-pixel-model-card")]
    public static void TutorialCard(ShotKit k)
    {
        var m = ScreenDemo.Open(k, width: 1600, height: 950);
        Open(k, m, new PixelModel(new PixelImage(24, 24), 12), w =>
        {
            ShotKit.Call(w, "TutorialUseFilledEllipse");
            ShotKit.Pump(250);
            var preview = F<Control>(w, "_preview");
            var offset = new Avalonia.Vector(Math.Round((m.ClientSize.Width - w.ClientSize.Width) / 2),
                Math.Round(Math.Max(0, (m.ClientSize.Height - w.ClientSize.Height - ShotKit.TitleHeight) / 2)) + ShotKit.TitleHeight);
            var previewCenter = ShotKit.Bounds(preview, w).Center + offset;
            var canvasCenter = Cells(w, 11, 11, 2, 2).Center + offset;
            Rect Crop(Point c) => new(Math.Round(c.X - 121), Math.Round(c.Y - 144), 242, 288);
            using var rec = new ClipRecorder(k, m, default, frameMs: 100)
            {
                Regions = [Crop(canvasCenter), Crop(previewCenter)],
                Cursor = ClipCursor.Cross,
                Modifiers = RawInputModifiers.Shift,
            };
            var from = Cells(w, 7, 7, 1, 1).Center + offset;
            var to = Cells(w, 16, 16, 1, 1).Center + offset;
            rec.Place(from);
            rec.Hold(550);
            rec.Drag(from, to, 1100);
            rec.Move(previewCenter + new Avalonia.Vector(0, 110), 450);
            rec.Hold(950);
            if (F<PixelModel>(w, "_model").Front.GetOpaqueBounds().Width != 10)
                throw new InvalidOperationException("tutorial card: no circle drawn");
            rec.Save("src/Chickxel.App/Assets/Tutorial/card-pixel-model", ClipFormat.WebP, webpLossless: false, webpQuality: 82, webpWidth: 528);
        }, primary: new Color32(255, 150, 64, 255));
    }

    /// <summary>도형 목록의 연필을 눌러 중심 표시를 켜고, 캔버스에서 구를 끌어 옮긴다.</summary>
    [Shot("clip-tutorial-pixelmodel-move")]
    public static void TutorialMove(ShotKit k)
    {
        ShotKit.UseLanguage(UiLanguage.Korean);
        var m = ScreenDemo.Open(k, width: 1600, height: 900);
        var orange = new Color32(255, 150, 64, 255);
        var model = new PixelModel(new PixelImage(24, 24), 12);
        var sphere = new PixelModelPrimitive
        {
            Kind = PixelModelPrimitiveKind.Sphere, X = 14, Y = 15, Z = 2,
            Width = 8, Height = 8, Thickness = 8, Color = orange,
        };
        model.Primitives.Add(sphere);
        Open(k, m, model, w =>
        {
            w.Height = 700;
            Wait(200);
            F<PixelCanvas>(w, "_canvas").FitToWindow();
            Wait(200);
            var row = (ListBoxItem)F<ListBox>(w, "_shapeFootList").Items[1]!;
            var pencil = ShotKit.All<ToggleButton>(row).Single();
            var offset = new Avalonia.Vector(Math.Round((m.ClientSize.Width - w.ClientSize.Width) / 2),
                Math.Round(Math.Max(0, (m.ClientSize.Height - w.ClientSize.Height - ShotKit.TitleHeight) / 2)) + ShotKit.TitleHeight);
            var area = Cells(w, 9, 15, 13, 10).Union(ShotKit.Bounds(row, w)).Inflate(10).Translate(offset);
            var edit = ShotKit.Bounds(pencil, w).Center + offset;
            var from = Cells(w, 18, 19, 1, 1).Center + offset;
            var to = Cells(w, 13, 19, 1, 1).Center + offset;
            using var rec = new ClipRecorder(k, m, area, frameMs: 80);
            rec.Place(edit + new Avalonia.Vector(-34, 0));
            rec.Hold(600);
            rec.Click(edit, moveMs: 350, afterMs: 600);
            rec.Cursor = ClipCursor.Cross;
            rec.Drag(from, to, 850);
            rec.Hold(120);
            rec.Hold(1200);

            if (model.Primitives.Single() is not { X: 9, Y: 15 })
                throw new InvalidOperationException("tutorial move: dragging the sphere did not move its center");
            rec.Save("src/Chickxel.App/Assets/Tutorial/clip-pixelmodel-move", ClipFormat.WebP, webpLossless: false, webpQuality: 82, webpWidth: 720);
        }, primary: orange);
    }

    /// <summary>정면의 계단진 비탈 바깥선을 연필로 찍고 Shift+클릭으로 이으면 3D 미리보기의 계단이 매끈한 경사면이 되는 모습.</summary>
    [Shot("clip-tutorial-pixelmodel-slope")]
    public static void TutorialSlope(ShotKit k)
    {
        ShotKit.UseLanguage(UiLanguage.Korean);
        var m = ScreenDemo.Open(k, width: 1600, height: 950);
        var orange = new Color32(255, 150, 64, 255);
        var line = new Color32(190, 90, 30, 255);
        const int W = 16, H = 12;
        var front = new PixelImage(W, H);
        var edge = Shapes.Connect(new System.Drawing.Point(0, H - 1), new System.Drawing.Point(W - 1, 0), orthogonal: false);
        for (int x = 0; x < W; x++)
        {
            int top = edge.Where(p => p.X == x).Min(p => p.Y);
            for (int y = top; y < H; y++) front.Set(x, y, orange);
        }
        var model = new PixelModel(front, 12);
        Open(k, m, model, w =>
        {
            Wait(400);
            var preview = F<Control>(w, "_preview");
            var offset = new Avalonia.Vector(Math.Round((m.ClientSize.Width - w.ClientSize.Width) / 2),
                Math.Round(Math.Max(0, (m.ClientSize.Height - w.ClientSize.Height - ShotKit.TitleHeight) / 2)) + ShotKit.TitleHeight);
            var canvas = Cells(w, 0, 0, W, H).Translate(offset);
            var previewCenter = ShotKit.Bounds(preview, w).Center + offset;
            var canvasArea = new Rect(canvas.Center.X - 160, canvas.Center.Y - 150, 320, 300);
            var previewArea = new Rect(Math.Round(previewCenter.X - 150), Math.Round(previewCenter.Y - 150), 300, 300);
            using var rec = new ClipRecorder(k, m, default, frameMs: 80)
            {
                Regions = [canvasArea, previewArea],
                Cursor = ClipCursor.Cross,
            };
            var from = Cells(w, 0, H - 1, 1, 1).Center + offset;
            var to = Cells(w, W - 1, 0, 1, 1).Center + offset;
            rec.Place(from + new Avalonia.Vector(-40, 30));
            rec.Hold(700);
            rec.Click(from, moveMs: 400, afterMs: 500);
            rec.Note(to + new Avalonia.Vector(-90, -40), "Shift+클릭", ok: true);
            rec.Modifiers = RawInputModifiers.Shift;
            rec.Click(to, moveMs: 700, afterMs: 300);
            rec.Modifiers = RawInputModifiers.None;
            rec.ClearNotes();
            rec.Hold(400);
            rec.Move(to + new Avalonia.Vector(40, 30), 400);
            rec.Hold(1600);
            if (F<PixelModel>(w, "_model").FrontGuides.Count != 1)
                throw new InvalidOperationException("tutorial slope: pencil Shift-click did not create a straight line");
            rec.Save("src/Chickxel.App/Assets/Tutorial/clip-pixelmodel-slope", ClipFormat.WebP, webpLossless: false, webpQuality: 82, webpWidth: 720);
        }, primary: line);
    }

    /// <summary>캔버스 목록에서 <paramref name="face"/>를 고른다(null = 정면).</summary>
    private static void Select(Window w, Func<PixelModelFace, bool>? face)
    {
        var model = F<PixelModel>(w, "_model");
        int index = face is null ? 0 : model.Faces.ToList().FindIndex(f => face(f)) + 1;
        if (index < 0) throw new InvalidOperationException("no such face");
        F<ListBox>(w, "_list").SelectedItem = ListItem(w, index);
        Wait(1200);
    }

    /// <summary>
    /// 목록 줄: <paramref name="index"/> = 0이면 정면, 아니면 면 번호 + 1. 목록은 대표 면 여섯이 먼저라 면 차례와 다르므로 줄의 Tag(면 번호, 정면 −1)로 찾는다.
    /// </summary>
    private static ListBoxItem ListItem(Window w, int index)
        => F<ListBox>(w, "_list").Items.OfType<ListBoxItem>().First(item => item.Tag is int tag && tag == index - 1);

    /// <summary>캔버스 옆 도구 막대(맨 위 접기 단추부터 도구 칸까지 담은 가장 가까운 공통 조상).</summary>
    private static Control ToolBar(Window w)
    {
        var fold = F<Control>(w, "_foldLeft");
        return Avalonia.VisualTree.VisualExtensions.GetVisualAncestors(ShotKit.All<ToolSlotButton>(w).First()).OfType<Control>()
            .First(a => Avalonia.VisualTree.VisualExtensions.IsVisualAncestorOf(a, fold));
    }

    /// <summary>제목이 <paramref name="title"/>인 묶음 상자(제목 = 상자 안 첫 글자).</summary>
    private static GroupBox Titled(Window w, string title)
        => ShotKit.All<GroupBox>(w).First(g => g.IsVisible && ShotKit.All<TextBlock>(g).FirstOrDefault()?.Text == title);

    /// <summary>캔버스 칸 하나를 가리킨 것처럼(미리보기에 노란 상자).</summary>
    private static void HoverCell(Window w, int x, int y)
    {
        var field = typeof(PixelModelDialog).GetField("_hoverCell", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var type = Nullable.GetUnderlyingType(field.FieldType) ?? field.FieldType;
        field.SetValue(w, Activator.CreateInstance(type, x, y));
        ShotKit.Call(w, "UpdateHighlight");
        Wait(300);
    }

    // ───────────── 창 전체 ─────────────

    /// <summary>
    /// 창 전체(정면 캔버스): ① 캔버스 목록 ② 크기 ③ 생략한 면 ④ 색 패널 ⑤ 도구 막대 ⑥ 캔버스 위 줄 ⑦ 캔버스 ⑧ 곧은 선 ⑨ 3D 미리보기
    /// ⑩ 픽셀 다듬기·외곽선(왼쪽 칸) ⑪ 도구 설정 ⑫ 열기·저장·초기화·문서 그림을 정면으로 ⑬ 3D로 그리기 ⑭ 3D 파일로 저장 ⑮ 3D 도형 단추 ⑯ 3D 도형 목록.
    /// </summary>
    [Shot("model-pixel3d")]
    public static void Overview(ShotKit k)
    {
        var m = k.Main();
        Open(k, m, Gate(), w =>
        {
            Select(w, null);
            Away(w);
            GroupBox Group(string title) => Titled(w, title);
            var canvas = F<Control>(w, "_canvas");
            var head = ((Control)F<Control>(w, "_canvasTitle").Parent!).Parent as Control ?? throw new InvalidOperationException("head");
            var tidy = Group(UiStrings.Model_PixelTidy);
            var outline = Group(UiStrings.Model_Outline);
            var open = ShotKit.FindText(w, UiStrings.PixelModel_Open, ancestorControl: true);
            var footer = (Control)open.Parent!;
            var glb = ShotKit.FindText(w, UiStrings.PixelModel_ExportGlb, ancestorControl: true);
            k.Save(w, "model-pixel3d", marks:
            [
                Box(Group(UiStrings.PixelModel_Canvases), w),
                Box(Group(UiStrings.PixelModel_GroupSize), w),
                Box(Group(UiStrings.PixelModel_GroupAuto), w),
                Box(F<Control>(w, "_colors"), w, 2),
                Box(ToolBar(w), w, 2),
                Box(head, w, 2),
                Box(canvas, w, 2),
                Box(Group(UiStrings.PixelModel_Guides), w),
                Box(Group(UiStrings.PixelModel_Preview), w),
                ShotKit.Bounds(tidy, w).Union(ShotKit.Bounds(outline, w)).Inflate(3),
                Box(F<Control>(w, "_toolOptions"), w, 2),
                Box(footer, w, 2),
                Box(F<Button>(w, "OkButton"), w, 2),
                Box(glb, w, 2),
                Box(F<Control>(w, "_shapeTool"), w, 1),
                Box(F<Control>(w, "_shapeFoot"), w),
                ShotKit.Bounds(F<Control>(w, "_foldLeft"), w).Union(ShotKit.Bounds(F<Control>(w, "_foldPalette"), w)).Inflate(1),
                Box(ShotKit.FindText(w, UiStrings.PixelModel_ExportPixels, ancestorControl: true), w, 2),
                Box(ShotKit.All<Button>(w).First(b => b.IsVisible && ToolTip.GetTip(b) is string t && t.StartsWith(UiStrings.PixelModel_CanvasesPopOutTip[..8])), w, 2),
                Box(ShotKit.FindText(w, UiStrings.Model3D_AddLayerButton, ancestorControl: true), w, 2),
                Box(Group(UiStrings.Model_GroupLight), w),
            ]);
        });
    }

    /// <summary>전개도: ① 켜고 끄기 ② 펼친 그림(고른 위 = 파란 테두리) ③ 가리킨 오른쪽 면(다른 캔버스의 같은 칸이 노랑) ④ 미리보기의 그 면 테두리.</summary>
    [Shot("model-pixel3d-net")]
    public static void Net(ShotKit k)
    {
        var m = k.Main();
        Open(k, m, Gate(), w =>
        {
            var toggle = ShotKit.All<ToggleButton>(w).First(t => ShotKit.All<TextBlock>(t).Any(b => b.Text == UiStrings.PixelModel_Net));
            toggle.IsChecked = true;
            Wait(800);
            try
            {
                var model = F<PixelModel>(w, "_model");
                Select(w, f => f.Side == PixelModelSide.Top);
                Away(w);
                var net = F<Control>(w, "_net");
                int hover = model.Faces.ToList().FindIndex(f => f.Side == PixelModelSide.Right && f.Layer == 0);
                ShotKit.Call(net, "SetHover", hover);
                Wait(800);
                // 가리킨 면의 자리: Fit()의 배율·왼쪽 위 × 칸 사각형(_cells — _faces와 같은 순서)
                const System.Reflection.BindingFlags Private = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var fit = (System.Runtime.CompilerServices.ITuple)ShotKit.Call(net, "Fit")!;
                double scale = (double)fit[0]!;
                var origin = net.TranslatePoint((Point)fit[1]!, w)!.Value;
                var rects = (System.Drawing.Rectangle[])net.GetType().GetField("_cells", Private)!.GetValue(net)!;
                var faces = ((System.Collections.IEnumerable)net.GetType().GetField("_faces", Private)!.GetValue(net)!).Cast<System.Runtime.CompilerServices.ITuple>()
                    .Select(t => (int)t[0]!.GetType().GetProperty("Index")!.GetValue(t[0])!).ToList();
                var r = rects[faces.IndexOf(hover)];
                var face = new Rect(origin.X + r.X * scale, origin.Y + r.Y * scale, r.Width * scale, r.Height * scale);
                k.Save(w, "model-pixel3d-net", marks:
                [
                    Box(toggle, w, 2),
                    Box(net, w, 2),
                    face.Inflate(3),
                    Box(F<Control>(w, "_preview"), w, 2),
                ], firstNumber: 9);
            }
            finally
            {
                toggle.IsChecked = false;
                Wait(300);
            }
        });
    }

    // ───────────── 드러나는 면 ─────────────

    /// <summary>
    /// 아치의 '왼쪽 · 안쪽 1'(① 목록 ② 정면에서 이 면 ③ 지나지 않는 줄 ④ 칠해 둔 자동 모양), 윗면(⑤ 목록 ⑥ 옆면이 깎은 뒤쪽 줄),
    /// 아랫면(⑦ 높이가 다른 면 테두리 ⑧ 정면에서 이 면의 같은 색 칸).
    /// </summary>
    [Shot("model-pixel3d-faces")]
    public static void Faces(ShotKit k)
    {
        var m = k.Main();
        Open(k, m, Gate(), w =>
        {
            var model = F<PixelModel>(w, "_model");
            int Index(Func<PixelModelFace, bool> match) => model.Faces.ToList().FindIndex(f => match(f)) + 1;
            var guide = F<Control>(w, "_guideBox");

            Select(w, f => f.Side == PixelModelSide.Left && f.Layer == 1);
            Away(w);
            var inner = model.Faces[Index(f => f.Side == PixelModelSide.Left && f.Layer == 1) - 1];
            k.Save(w, "model-pixel3d-faces", crop: LeftHalf(w), marks:
            [
                Box(ListItem(w, Index(f => f == inner)), w, 1),
                Box(guide, w),
                Cells(w, 0, 0, inner.Canvas.Width, inner.First).Inflate(2),
                Cells(w, 0, inner.First, inner.Canvas.Width, inner.Last - inner.First + 1).Inflate(2),
            ]);

            Select(w, f => f.Side == PixelModelSide.Top);
            Away(w);
            var top = model.Faces[Index(f => f.Side == PixelModelSide.Top) - 1];
            k.Save(w, "model-pixel3d-faces-2", crop: LeftHalf(w), marks:
            [
                Box(ListItem(w, Index(f => f == top)), w, 1),
                Cells(w, 0, 0, top.Canvas.Width, 1).Inflate(2),
            ], firstNumber: 5);

            Select(w, f => f.Side == PixelModelSide.Bottom);
            Away(w);
            var bottom = model.Faces[Index(f => f.Side == PixelModelSide.Bottom) - 1];
            k.Save(w, "model-pixel3d-faces-3", crop: LeftHalf(w), marks:
            [
                Cells(w, 0, 0, bottom.Canvas.Width, bottom.Canvas.Height).Inflate(4),
                Box(guide, w),
            ], firstNumber: 7);

            // 색만 칠하기 옆 아래 화살표: ⑬ 화살표 ⑭ 같이 칠할 면 메뉴(왼쪽 바깥 면을 고른 채).
            Select(w, f => f.Side == PixelModelSide.Left && f.Layer == 0);
            Away(w);
            var arrow = ShotKit.All<Button>(w).First(b => b.IsVisible && ToolTip.GetTip(b) as string == UiStrings.PixelModel_PaintLinkTip);
            arrow.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Wait(800);
            var menu = (Control)ShotKit.OpenPopups.Last().Child!;
            var head = ((Control)F<Control>(w, "_canvasTitle").Parent!).Parent as Control ?? throw new InvalidOperationException("head");
            var menuBox = InWindow(menu, w);
            k.Save(w, "model-pixel3d-faces-4", crop: ShotKit.Bounds(head, w).Union(menuBox).Inflate(16), marks:
            [
                Box(arrow, w, 2),
                menuBox.Inflate(2),
            ], firstNumber: 13);
            ShotKit.OpenPopups.Last().IsOpen = false;
            Wait(200);
        });
    }

    // ───────────── 생략한 면 ─────────────

    /// <summary>생략한 면 모양 비교: 같은 원 정면(깊이 16)을 곧게 · 둥글게 · 곧게 + 최대 두께 4로 만든 덩어리를 비스듬히 그린 것.</summary>
    [Shot("model-pixel3d-rules")]
    public static void Rules(ShotKit k)
    {
        var look = new ModelRenderSettings { Yaw = 50, Pitch = 20, LightYaw = -40, LightPitch = 45, Ambient = 0.5f, LightStrength = 0.7f, Supersample = 1, OutlineOuter = true };
        Compare(k, "model-pixel3d-rules-compare", 4, look,
            Disc(PixelModelShape.Straight, 0), Disc(PixelModelShape.Round, 0), Disc(PixelModelShape.Straight, 4));
    }

    // ───────────── 맞은편 면 ─────────────

    /// <summary>
    /// 뒷면까지 그린 돌 문의 캔버스 목록과 몫 태그: ① 정한 몫(채운 태그) ② 자동 몫(테두리만) ③ 정면·뒤 몫(다른 색 묶음) ④ 맡는 칸 ⑤ 자동 — 왼쪽 태그를 눌러 연 작은 창.
    /// </summary>
    [Shot("model-pixel3d-share")]
    public static void Share(ShotKit k)
    {
        var gate = Gate();
        var back = gate.FacesOf(PixelModelSide.Back).Single();
        // 뒷면: 정면을 좌우로 뒤집어 칠하되 들보 뒤쪽 가운데를 비워 뒤만 깎는다
        for (int y = 0; y < gate.Height; y++)
            for (int x = 0; x < gate.Width; x++)
                if (gate.Front.Get(gate.Width - 1 - x, y) is { A: > 0 } c && !(y is >= 1 and <= 3 && x is >= 5 and <= 8)) back.Canvas.Set(x, y, c);
        gate.FacesOf(PixelModelSide.Left).First(f => f.Layer == 0).Reach = 9;
        var m = k.Main();
        Open(k, m, gate, w =>
        {
            var model = F<PixelModel>(w, "_model");
            int Index(Func<PixelModelFace, bool> match) => model.Faces.ToList().FindIndex(f => match(f)) + 1;
            Border Chip(int item) => ShotKit.All<Border>(ListItem(w, item)).First(b => b.Tag is int);
            var left = Chip(Index(f => f.Side == PixelModelSide.Left && f.Layer == 0));
            var right = Chip(Index(f => f.Side == PixelModelSide.Right && f.Layer == 0));
            var front = Chip(0);
            var backChip = Chip(Index(f => f.Side == PixelModelSide.Back));
            Away(w);
            ShotKit.Call(w, "EditShare", left, (int)left.Tag!);
            Wait(800);
            var popup = ShotKit.OpenPopups.Last();
            var body = (Control)popup.Child!;
            var cells = ShotKit.All<NumericUpDown>(body).First();
            var auto = ShotKit.FindText(body, UiStrings.PixelModel_ShareAuto, ancestorControl: true);
            var list = Titled(w, UiStrings.PixelModel_Canvases);
            var pop = InWindow(body, w);
            var mode = ShotKit.All<Chickxel.App.TabStrip>(body).First();
            var area = ShotKit.Bounds(list, w).Union(pop).Inflate(14);
            k.Save(w, "model-pixel3d-share", crop: area, marks:
            [
                Box(left, w, 2),
                Box(right, w, 2),
                Box(front, w, 2).Union(Box(backChip, w, 2)),
                InWindow(cells, w).Inflate(3),
                InWindow(auto, w).Inflate(3),
                InWindow(mode, w).Inflate(3),
            ]);
            // 몫 창을 연 동안 미리보기에 그리는 나누는 판(몫 태그와 같은 색)
            k.Save(w, "model-pixel3d-share-2", crop: Box(Titled(w, UiStrings.PixelModel_Preview), w, 6), marks:
            [
                Box(F<Control>(w, "_preview"), w, 2),
            ], firstNumber: 7);
        });
    }

    // ───────────── 곧은 선 ─────────────

    /// <summary>
    /// 비탈의 왼쪽 면에 그은 곧은 선: ① 캔버스 위 선 ② 곧은 선 목록(직선 1) ③ 미리보기의 곧은 비탈 + 비교 그림(선 없이 칠한 계단 · 곧은 선).
    /// </summary>
    [Shot("model-pixel3d-lines")]
    public static void Lines(ShotKit k)
    {
        var m = k.Main();
        Open(k, m, Ramp(line: true), w =>
        {
            Select(w, f => f.Side == PixelModelSide.Left);
            // 비탈 윗면이 보이게 조금 더 위·옆에서
            ShotKit.Call(w, "Face", 55.0, 35.0);
            Wait(800);
            Away(w);
            var canvas = F<Control>(w, "_canvas");
            var lines = Titled(w, UiStrings.PixelModel_Guides);
            var preview = Titled(w, UiStrings.PixelModel_Preview);
            var pane = F<Control>(w, "_preview");
            var left = F<PixelModel>(w, "_model").FacesOf(PixelModelSide.Left).Single();
            var area = ShotKit.Bounds(canvas, w).Union(ShotKit.Bounds(lines, w)).Union(ShotKit.Bounds(preview, w)).Inflate(8);
            k.Save(w, "model-pixel3d-lines", crop: area, marks:
            [
                Cells(w, 0, 0, left.Canvas.Width, left.Canvas.Height).Inflate(4),
                Box(lines, w),
                Box(pane, w, 2),
            ]);
        });
        var look = new ModelRenderSettings { Yaw = 55, Pitch = 35, LightYaw = -40, LightPitch = 45, Ambient = 0.5f, LightStrength = 0.7f, Supersample = 1, OutlineOuter = true };
        Compare(k, "model-pixel3d-lines-compare", 4, look, Ramp(line: false), Ramp(line: true));
    }

    // ───────────── 미리보기 ─────────────

    /// <summary>
    /// 캔버스에서 가리킨 칸(①)이 미리보기에 노란 상자로(② 미리보기) · ③ 보기 단추 · ④ 돌리기 · ⑤ 칸·면 수 · ⑥ 면 표시,
    /// 그리고 왼쪽 면을 고르고 가리키지 않을 때 ⑦ 그 면의 테두리(파랑).
    /// </summary>
    [Shot("model-pixel3d-preview")]
    public static void Preview(ShotKit k)
    {
        var m = k.Main();
        Open(k, m, Gate(), w =>
        {
            Select(w, null);
            Away(w);
            const int cx = 12, cy = 6;
            HoverCell(w, cx, cy);
            var canvas = F<Control>(w, "_canvas");
            var preview = Titled(w, UiStrings.PixelModel_Preview);
            var front = ShotKit.FindText(preview, UiStrings.PixelModel_ViewFront, ancestorControl: true);
            var topView = ShotKit.FindText(preview, UiStrings.PixelModel_ViewTop, ancestorControl: true);
            var area = ShotKit.Bounds(canvas, w).Union(ShotKit.Bounds(preview, w)).Inflate(8);
            k.Save(w, "model-pixel3d-preview", crop: area, marks:
            [
                Cells(w, cx, cy, 1, 1).Inflate(4),
                Box(F<Control>(w, "_preview"), w, 2),
                ShotKit.Bounds(front, w).Union(ShotKit.Bounds(topView, w)).Inflate(3),
                Box(F<Control>(w, "_spin"), w, 2),
                Box(F<Control>(w, "_summary"), w, 2),
                Box(F<Control>(w, "_faceOutline"), w, 2),
            ]);

            // 왼쪽 바깥 면을 고르고 캔버스를 가리키지 않음: 그 면이 3D에서 차지하는 곳의 테두리
            Select(w, f => f.Side == PixelModelSide.Left && f.Layer == 0);
            Away(w);
            var field = typeof(PixelModelDialog).GetField("_hoverCell", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            field.SetValue(w, null);
            ShotKit.Call(w, "UpdateHighlight");
            Wait(300);
            k.Save(w, "model-pixel3d-preview-2", crop: Box(preview, w, 6), marks:
            [
                Box(F<Control>(w, "_preview"), w, 2),
            ], firstNumber: 7);

            // 3D 원본: ⑧ 켜고 끄기 ⑨ 픽셀로 다듬기 전의 부드러운 3D 모습(같은 각도·빛)
            var smooth = F<ToggleButton>(w, "_smoothView");
            smooth.IsChecked = true;
            Wait(1200);
            k.Save(w, "model-pixel3d-preview-3", crop: Box(preview, w, 6), marks:
            [
                Box(smooth, w, 2),
                Box(F<Control>(w, "_preview"), w, 2),
            ], firstNumber: 8);
            smooth.IsChecked = false;
            Wait(300);
        });
    }

    // ───────────── 3D 도형 ─────────────

    /// <summary>정면 그림 없이 구 하나와 원기둥 하나를 둔 24×24, 깊이 16 모델.</summary>
    private static PixelModel ShapeDemo()
    {
        var model = new PixelModel(new PixelImage(24, 24), 16);
        model.Primitives.Add(new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Sphere, X = 2, Y = 3, Width = 11, Height = 11, Z = 3, Thickness = 11, Color = Apple });
        model.Primitives.Add(new PixelModelPrimitive { Kind = PixelModelPrimitiveKind.Cylinder, X = 14, Y = 10, Width = 8, Height = 12, Z = 4, Thickness = 8, Color = Wood, Direction = PixelModelDirection.Up });
        return model;
    }

    /// <summary>
    /// 3D 도형 도구를 켠 정면: ① 3D 도형 단추 ② 모양 단추 줄 ③ 방향·끝면 크기·관 굵기 ④ 캔버스의 도형 ⑤ 캔버스 아래 3D 도형 목록,
    /// 그리고 구를 편집: ⑥ 연필 단추 ⑦ 자리·크기 ⑧ 중심 표시.
    /// </summary>
    [Shot("model-pixel3d-shapes")]
    public static void Shapes3D(ShotKit k)
    {
        var m = k.Main();
        Open(k, m, ShapeDemo(), w =>
        {
            Select(w, null);
            F<ToggleButton>(w, "_shapeTool").IsChecked = true;
            Wait(800);
            // 방향 칸 옆 모양 미리보기에 화살표가 보이게 원뿔을 고른다(새로 그릴 모양 — 둔 도형은 그대로).
            ShotKit.Call(w, "SetShapeKind", PixelModelPrimitiveKind.Cone);
            Wait(300);
            Away(w);
            var look = F<Control>(w, "_shapeLook");
            var kinds = ShotKit.All<WrapPanel>(look).First();
            var direction = F<Control>(w, "_shapeDirection");
            var solid = F<Control>(w, "_shapeSolid");
            var canvas = F<Control>(w, "_canvas");
            var foot = F<Control>(w, "_shapeFoot");
            var panel = F<Control>(w, "_shapePanel");
            var area = ShotKit.Bounds(ToolBar(w), w).Union(ShotKit.Bounds(canvas, w)).Union(ShotKit.Bounds(foot, w)).Union(ShotKit.Bounds(panel, w))
                .Union(ShotKit.Bounds(Titled(w, UiStrings.PixelModel_Preview), w)).Inflate(8);
            k.Save(w, "model-pixel3d-shapes", crop: area, marks:
            [
                Box(F<Control>(w, "_shapeTool"), w, 1),
                Box(kinds, w, 2),
                ShotKit.Bounds(direction, w).Union(ShotKit.Bounds(solid, w)).Union(ShotKit.Bounds(F<Control>(w, "_shapePreview"), w)).Inflate(3),
                Cells(w, 2, 3, 20, 19).Inflate(3),
                Box(foot, w),
            ]);

            // 구 편집(연필 단추): 자리·크기와 캔버스의 중심 표시
            F<ToggleButton>(w, "_shapeTool").IsChecked = false;
            ShotKit.Call(w, "ToggleMoveShape", 0);
            Wait(800);
            Away(w);
            var row = (ListBoxItem)F<ListBox>(w, "_shapeFootList").Items[1]!;
            var pencil = ShotKit.All<ToggleButton>(row).Single();
            var sphere = F<PixelModel>(w, "_model").Primitives[0];
            var center = (Point)ShotKit.Call(w, "ProjectCenterMark", sphere)!;
            k.Save(w, "model-pixel3d-shapes-2", crop: area, marks:
            [
                Box(pencil, w, 2),
                Box(F<Control>(w, "_shapePlace"), w),
                Cells(w, (int)center.X - 1, (int)center.Y - 1, 2, 2).Inflate(4),
            ], firstNumber: 6);
            ShotKit.Call(w, "StopMoveShape");
        });
    }

    // ───────────── 도우미 ─────────────

    /// <summary>마우스를 창 구석으로(캔버스 위 안내 글·가리킨 칸 표시가 그림에 남지 않게).</summary>
    private static void Away(Window w)
    {
        w.MouseMove(new Point(1, 1));
        Wait(200);
    }

    /// <summary>창 왼쪽 반: 왼쪽 목록부터 캔버스 칸 오른쪽 끝까지(창 높이 전체).</summary>
    private static Rect LeftHalf(Window w)
    {
        var lines = ShotKit.Bounds(Titled(w, UiStrings.PixelModel_Guides), w);
        return new Rect(0, 0, lines.Right + 8, w.Bounds.Height);
    }

    /// <summary>캔버스 칸 (<paramref name="x"/>, <paramref name="y"/>)부터 <paramref name="width"/>×<paramref name="height"/>의 창 좌표.</summary>
    internal static Rect Cells(Window w, int x, int y, int width, int height)
    {
        var canvas = F<Control>(w, "_canvas");
        Point At(double px, double py) => canvas.TranslatePoint((Point)ShotKit.Call(canvas, "ImageToScreen", px, py)!, w)!.Value;
        return new Rect(At(x, y), At(x + width, y + height));
    }

    /// <summary>창이나 그 창의 팝업 안 컨트롤의 창 좌표(팝업은 화면 자리 차이만큼 옮김 — <see cref="ShotKit.Capture"/>가 팝업을 놓는 자리).</summary>
    private static Rect InWindow(Control c, Window w)
    {
        var top = TopLevel.GetTopLevel(c) ?? throw new InvalidOperationException("control is not shown");
        if (ReferenceEquals(top, w)) return ShotKit.Bounds(c, w);
        var offset = ShotKit.Position(top) - ShotKit.Position(w);
        return ShotKit.Bounds(c, top).Translate(new Avalonia.Vector(offset.X, offset.Y));
    }

    /// <summary>
    /// 덩어리(<see cref="PixelModel.Build"/>)를 미리보기와 같은 맞춤(칸 상자 전체)으로 그려 나란히 놓는다 — 어두운 바탕 위 체커 칸, <paramref name="scale"/>배.
    /// </summary>
    private static void Compare(ShotKit k, string name, int scale, ModelRenderSettings look, params PixelModel[] models)
    {
        const int Margin = 16, Gap = 24, Checker = 8;
        Color32 back = new(43, 43, 43), light = new(204, 204, 204), dark = new(170, 170, 170);
        var panels = models.Select(model =>
        {
            var fit = new ModelBounds(new Vector3(-model.Width / 2f, -model.Height / 2f, -model.Depth / 2f), new Vector3(model.Width / 2f, model.Height / 2f, model.Depth / 2f));
            int size = Math.Clamp((int)Math.Ceiling(fit.Radius * 2 * 2.4), 48, 320);
            return ModelRenderer.Render(model.Build().Mesh(), look with { Width = size, Height = size }, fit);
        }).ToList();
        int height = panels.Max(p => p.Height) * scale;
        var img = new PixelImage(Margin * 2 + panels.Sum(p => p.Width * scale) + Gap * (panels.Count - 1), Margin * 2 + height);
        for (int i = 0; i < img.Pixels.Length; i++) img.Pixels[i] = back;
        int left = Margin;
        foreach (var p in panels)
        {
            for (int y = 0; y < p.Height * scale; y++)
                for (int x = 0; x < p.Width * scale; x++)
                {
                    var c = p[x / scale, y / scale];
                    var under = (x / Checker + y / Checker) % 2 == 0 ? light : dark;
                    img[left + x, Margin + y] = c.A == 255 ? c : c.A == 0 ? under
                        : new Color32((byte)((c.R * c.A + under.R * (255 - c.A)) / 255), (byte)((c.G * c.A + under.G * (255 - c.A)) / 255), (byte)((c.B * c.A + under.B * (255 - c.A)) / 255));
                }
            left += p.Width * scale + Gap;
        }
        var file = Path.Combine(ShotKit.OutDir, name + ".png");
        Directory.CreateDirectory(ShotKit.OutDir);
        PngIO.Save(img, file);
        k.Saved.Add(Path.GetRelativePath(ShotKit.Root, file));
    }
}
