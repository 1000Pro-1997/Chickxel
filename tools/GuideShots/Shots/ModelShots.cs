using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace GuideShots;

/// <summary>
/// 3D 모델 장(model-*): 파일 브라우저의 모델 썸네일·상세 정보, 3D 모델 가져오기 창(전체·프리셋·보기·픽셀 다듬기·프레임·애니메이션 불러오기),
/// 가져온 새 탭, 그리고 실제 그리기(<see cref="ModelFrames.Render"/>)로 설정 하나만 바꾼 비교 그림. 예시 모델은 <see cref="ModelSample"/>.
/// </summary>
internal static class ModelShots
{
    /// <summary>
    /// 설정 한 줄(이름표, 내용)을 그 줄 안 컨트롤로 찾는다: 위로 올라가 묶음 상자 안 줄 칸(이름 칸이 SharedSizeGroup "label"인 두 칸 Grid)의
    /// 내용 칸을 만나면 그 바로 앞 자식이 이름표.
    /// </summary>
    private static (Control Label, Control Content) RowOf(Control c)
    {
        var cur = c;
        while (cur.Parent is Control parent && !(parent is Grid g && g.ColumnDefinitions.Count == 2 && g.ColumnDefinitions[0].SharedSizeGroup == "label"))
            cur = parent;
        var grid = (Grid)cur.Parent!;
        return ((Control)grid.Children[grid.Children.IndexOf(cur) - 1], cur);
    }

    private static Control Row(Window w, string field) => ShotKit.Get<Control>(w, field);

    /// <summary>원본 칸의 해 손잡이 둘레(창 좌표 — 손잡이 자리는 빛 방향에 따라 빛 구 위 어디든).</summary>
    private static Rect SunMark(Window w, Rect pane)
    {
        var preview = ShotKit.All<Control>(w).First(c => c.GetType().Name == "ModelPreview");
        var gizmo = ShotKit.Get<object>(preview, "_gizmo");
        var sun = (Avalonia.Point)ShotKit.Call(gizmo, "SunPoint", new Avalonia.Point(165, 165))!;
        return new Rect(pane.X + sun.X - 32, pane.Y + sun.Y - 32, 64, 64);
    }

    /// <summary>
    /// 설정 칸 한 줄(이름표 + 내용)의 창 좌표 — 번호 동그라미가 이름표 왼쪽 여백에 오게 왼쪽으로 넓히고, 이웃 줄 표시와 겹치지 않게 위아래는 조금 줄인다.
    /// </summary>
    private static Rect GridRow(Window w, Control inRow, double left = 14)
    {
        var (label, content) = RowOf(inRow);
        return ShotKit.Bounds(label, w).Union(ShotKit.Bounds(content, w)).Inflate(new Thickness(left, -3, 3, -3));
    }

    private static Rect GridRow(Window w, string field, double left = 14) => GridRow(w, Row(w, field), left);

    /// <summary>줄 안의 작은 컨트롤 표시: 번호 동그라미가 컨트롤 위 빈 띠(<see cref="SaveRows"/>)에 오게 위로 넓힌다.</summary>
    private static Rect Up(Window w, params Control[] controls) => Union(w, controls).Inflate(new Thickness(3, 13, 3, 1));

    /// <summary>
    /// 띠는 그 줄 맨 위 한 줄 픽셀(줄 사이 빈 곳)을 늘려 칠한다. <paramref name="rows"/>마다 (그 줄 안 컨트롤, 표시들) — 번호는 적은 순서대로.
    /// 줄마다 이름표 왼쪽(번호 자리)부터 자르고, 폭은 가장 긴 줄에 맞춘 한 폭이다(줄이 다른 상자에 있어도 이름표가 한 줄로 서고, 상자 밖 화면이 끼지 않게).
    /// </summary>
    private static void SaveRows(ShotKit k, Window w, string name, IReadOnlyList<(Control Row, Rect[] Marks)> rows, int firstNumber = 1)
    {
        const int Band = 24, Side = 20, Right = 12;
        var frame = k.Capture(w);
        var bounds = rows.Select(r =>
        {
            var (label, content) = RowOf(r.Row);
            return ShotKit.Bounds(label, w).Union(ShotKit.Bounds(content, w));
        }).ToList();
        int width = (int)Math.Ceiling(bounds.Max(b => b.Right - Math.Max(0, b.X - Side))) + Right;
        var crops = bounds.Select(b => new Rect(Math.Max(0, b.X - Side), b.Y - 2, width, b.Height + 4)).ToList();
        int height = (int)Math.Ceiling(crops.Sum(c => c.Height + Band)) + 4;
        using var target = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(width, height), new Vector(96, 96));
        var rects = new List<Rect>();
        using (var ctx = target.CreateDrawingContext())
        {
            double y = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                var c = crops[i];
                ctx.DrawImage(frame, new Rect(c.X, c.Y, c.Width, 1), new Rect(0, y, width, Band));
                y += Band;
                ctx.DrawImage(frame, c, new Rect(0, y, c.Width, c.Height));
                rects.AddRange(rows[i].Marks.Select(m => m.Translate(new Vector(-c.X, y - c.Y))));
                y += c.Height;
            }
            var last = crops[^1];
            ctx.DrawImage(frame, new Rect(last.X, last.Bottom - 1, last.Width, 1), new Rect(0, y, width, height - y));
            ShotKit.DrawMarks(ctx, rects, firstNumber, new Rect(0, 0, width, height));
        }
        k.Write(target, name);
    }

    private static Rect Box(Control c, Window w, double pad = 3) => ShotKit.Bounds(c, w).Inflate(pad);

    private static Rect Union(Window w, params Control[] controls) => controls.Select(c => ShotKit.Bounds(c, w)).Aggregate((a, b) => a.Union(b));

    private static T F<T>(Window w, string name) => ShotKit.Get<T>(w, name);

    /// <summary>미리보기가 다른 스레드에서 다시 그려질 때까지 기다린다(모달 창 안).</summary>
    private static void WaitPreview() => ShotKit.Pump(1500);

    private static void OpenImport(ShotKit k, MainForm m, string path, Action<Window> withWindow, bool workspace = false)
    {
        var scene = ModelLoader.Load(path);
        k.Dialog(() =>
        {
            var dlg = new ModelImportDialog(path, scene);
            // '3D 모델' 작업 화면 탭처럼 아래 단추를 더한다(3D 파일로 저장… · 3D 레이어로 넣기 · 픽셀로 넣기 · 2D 픽셀로 변환 (베타)).
            if (workspace) dlg.ShowWorkspaceActions(_ => { }, _ => { });
            dlg.ShowDialog(m);
        }, w =>
        {
            WaitPreview();
            withWindow(w);
        }, settleMs: 1200);
    }

    private static void UsePreset(Window w, int index)
    {
        F<ComboBox>(w, "_preset").SelectedIndex = index;
        WaitPreview();
    }

    /// <summary>기본 제공 프리셋의 번호(목록 차례가 바뀌어도 같은 프리셋을 고르게 이름으로 찾음).</summary>
    private static int PresetIndex(string name) => ModelPresets.BuiltIns.ToList().FindIndex(p => p.Name == name) is >= 0 and var i ? i
        : throw new InvalidOperationException("no built-in preset " + name);

    /// <summary>
    /// 모델 없이 연 가져오기 창(3D > 3D 모델 열기…)에서 기본 동작 <paramref name="motion"/>을 고른 것처럼 마네킹으로 시작하고(메뉴 항목이 하는 일 그대로)
    /// 8방향 걷기 시트 프리셋을 고른다.
    /// </summary>
    private static void OpenMannequinWalk8(ShotKit k, MainForm m, Action<Window> withWindow, string motion = "Walk")
        => k.Dialog(() => new ModelImportDialog(null, null, k.WorkDir).ShowDialog(m), w =>
        {
            WaitPreview();
            ShotKit.Call(w, "UseMotion", motion);
            WaitPreview();
            UsePreset(w, PresetIndex(CoreStrings.ModelPreset_Walk8));
            WaitPreview();
            withWindow(w);
        }, settleMs: 1200);

    /// <summary>마네킹 걷기를 8방향 걷기 시트 프리셋으로 그린 결과(64장 — 방향마다 태그 하나).</summary>
    private static DecodedAnimation MannequinWalk8()
    {
        var walk8 = ModelPresets.BuiltIns[PresetIndex(CoreStrings.ModelPreset_Walk8)];
        return ModelFrames.Render(MotionLibrary.MannequinWith("Walk"), walk8.Render, walk8.Frames with { Animation = 0 });
    }

    /// <summary>
    /// 방향별 시트 움짤: <see cref="MannequinWalk8"/>의 여덟 방향을 4 × 2 칸에 함께 돌리고 칸 아래에 태그 이름을 적는다(3배, 두 바퀴).
    /// <paramref name="name"/> = 저장소 루트 기준 파일 이름(확장자 없이).
    /// </summary>
    internal static void RecordDirections(ShotKit k, string name, ClipFormat format)
    {
        const int Scale = 3;
        var anim = MannequinWalk8();
        var tags = anim.Tags;
        int count = tags[0].Count;
        var cells = new List<Avalonia.Controls.Image>();
        var grid = new Avalonia.Controls.Primitives.UniformGrid { Columns = 4, Rows = 2, Margin = new Thickness(12) };
        foreach (var tag in tags)
        {
            var image = new Avalonia.Controls.Image { Width = anim.Width * Scale, Height = anim.Height * Scale, Stretch = Avalonia.Media.Stretch.Fill };
            Avalonia.Media.RenderOptions.SetBitmapInterpolationMode(image, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
            cells.Add(image);
            grid.Children.Add(new StackPanel
            {
                Margin = new Thickness(8, 4),
                Children =
                {
                    image,
                    new TextBlock
                    {
                        Text = tag.Name, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center, FontSize = 14,
                        Foreground = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromRgb(220, 220, 220)),
                    },
                },
            });
        }
        var window = new Window
        {
            SizeToContent = SizeToContent.WidthAndHeight,
            Background = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.FromRgb(43, 43, 43)),
            Content = grid,
        };
        window.Show();
        ShotKit.Pump(300);
        var bitmaps = anim.Images.Select(ImageUtil.ToBitmap).ToArray();
        using var rec = new ClipRecorder(k, window, new Rect(window.ClientSize)) { Cursor = ClipCursor.None };
        for (int loop = 0; loop < 2; loop++)
            for (int f = 0; f < count; f++)
            {
                for (int d = 0; d < tags.Count; d++) cells[d].Source = bitmaps[tags[d].From + f];
                rec.Hold(anim.DurationsMs[f]);
            }
        rec.Save(name, format);
        window.Close();
    }

    // ───────────── 3D 모델 열기 ─────────────

    /// <summary>
    /// ① 모델 썸네일 ② 상자 배지 ③ OBJ 썸네일(파일 브라우저), ④ 종류 ⑤ 삼각형·재질·애니메이션 수(상세 정보 창),
    /// 모델 없이 연 가져오기 창(3D > 3D 모델 열기… — ⑥ 끌어 놓기 안내(끌어 오는 중의 파란 테두리) ⑦ 모델 열기… ⑧ 꺼진 가져오기).
    /// </summary>
    [Shot("model-open")]
    public static void Open(ShotKit k)
    {
        var dir = Path.Combine(k.WorkDir, ScreenDemo.FolderName);
        Directory.CreateDirectory(dir);
        var chick = ModelSample.Chick(dir);
        ModelSample.Crate(dir);
        var anims = Path.Combine(dir, "Animations");
        Directory.CreateDirectory(anims);
        ModelSample.Walk(anims);
        ModelSample.Jump(anims);
        var sample = k.CopySample(ScreenDemo.SampleName + ".png", ScreenDemo.FolderName);
        // 상세 정보 창의 날짜가 이 컴퓨터의 지역 형식이 아니라 영어 화면에 맞는 형식으로 보이게.
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.DefaultThreadCurrentCulture = new("en-US");
        var m = k.Main(sample, dir);
        ScreenDemo.PrettyRoot(m);
        k.Settle(3000);
        var browser = ShotKit.Get<Control>(m, "_browser");
        ListBoxItem Item(string name) => ShotKit.All<ListBoxItem>(browser).First(i => i.Tag is { } t && Path.GetFileName(ShotKit.Get<string>(t, "Path")) == name);
        var chickItem = Item("chick.glb");
        var crateItem = Item("crate.obj");
        var badge = ShotKit.All<Control>(chickItem).First(c => ToolTip.GetTip(c) as string == UiStrings.FileBrowser_ModelBadge);
        var b = ShotKit.Bounds(browser, m);
        var items = ShotKit.All<ListBoxItem>(browser).Where(i => i.IsEffectivelyVisible).Select(i => ShotKit.Bounds(i, m)).Aggregate((x, y) => x.Union(y));
        k.Save(m, "model-open", crop: new Rect(b.X, b.Y, b.Width, items.Bottom + 12 - b.Y),
            marks: [ShotKit.Bounds(chickItem, m).Deflate(2), ShotKit.Bounds(badge, m).Inflate(3), ShotKit.Bounds(crateItem, m).Deflate(2)]);

        k.Dialog(() => new FileInfoDialog(chick).ShowDialog(m), w =>
        {
            ShotKit.Pump(1500);
            ScreenDemo.ScrubPaths(k, w);
            ShotKit.Pump(100);
            // 값 칸만(이름표는 그대로 보이게 — 번호 동그라미가 이름표와 값 사이 빈 곳에 옴).
            Rect ValueOf(string label)
            {
                var l = ShotKit.FindText(w, label);
                var grid = (Grid)l.Parent!;
                int row = Grid.GetRow(l);
                var cells = grid.Children.Where(c => Grid.GetRow(c) == row && !ReferenceEquals(c, l)).Select(c => ShotKit.Bounds(c, w));
                return cells.Aggregate((x, y) => x.Union(y)).Inflate(new Thickness(8, 2, 8, 2));
            }
            k.Save(w, "model-open-2", marks:
            [
                ValueOf(UiStrings.FileInfo_Kind),
                ValueOf(UiStrings.FileInfo_Triangles).Union(ValueOf(UiStrings.FileInfo_Materials)).Union(ValueOf(UiStrings.FileInfo_Animations)),
            ], firstNumber: 4);
        });

        // 3D > 3D 모델 열기…가 여는 창(MainForm.OpenModelWindow와 같이 모델 없이) — 파일을 끌어 오는 중의 모습(파란 테두리)으로.
        k.Dialog(() => new ModelImportDialog(null, null, dir).ShowDialog(m), w =>
        {
            ShotKit.Pump(800);
            ShotKit.Call(w, "ShowDropTarget", true);
            ShotKit.Pump(200);
            var preview = ShotKit.Bounds(F<Control>(w, "_preview"), w);
            k.Save(w, "model-open-3", marks:
            [
                preview.Inflate(2),
                Box(ShotKit.FindText(w, UiStrings.Model_OpenModel, ancestorControl: true), w, 2),
                Box(F<Button>(w, "OkButton"), w, 2),
            ], firstNumber: 6);
        });
    }

    // ───────────── 가져오기 창 ─────────────

    /// <summary>
    /// 창 전체(① 원본 ② 픽셀 결과 ③ 재생 ④ 요약 ⑤ 프리셋 ⑥ 오른쪽 설정 상자 ⑦ 예상 ⑧ 가져오기 ⑨ 출력 상자 ⑩ 모델 열기…),
    /// 원본 손잡이(⑪ 축 표시 ⑫ 회전 고리 ⑬ 바깥 기울이기 고리 ⑭ 해와 노란 원 ⑮ 빛 앞뒤 막대 — 해를 가리켜 노란 원이 보이게),
    /// 프리셋 목록(⑯ 목록 ⑰ 저장 ⑱ 지우기), '3D 모델' 탭의 아래 단추(⑲ 3D 파일로 저장 ⑳ 3D 레이어로 넣기 ㉑ 픽셀로 넣기 ㉒ 2D 픽셀로 변환).
    /// </summary>
    [Shot("model-import")]
    public static void Import(ShotKit k)
    {
        var chick = ModelSample.Chick(k.WorkDir);
        ModelPresets.Save(ModelImportDialog.PresetPath,
        [
            new ModelPreset
            {
                Name = "My RPG 8-dir 40px",
                Render = ModelPresets.BuiltIns[0].Render with { Width = 40, Height = 40, Colors = 12 },
                Frames = ModelPresets.BuiltIns[0].Frames,
            },
        ]);
        var m = k.Main();
        OpenImport(k, m, chick, w =>
        {
            UsePreset(w, 0);
            F<Slider>(w, "_frame").Value = 1;
            WaitPreview();
            var preview = F<Control>(w, "_preview");
            var panes = ShotKit.Bounds(preview, w);
            var play = F<Control>(w, "_play");
            var bar = F<Control>(w, "_frame");
            var groups = ShotKit.All<GroupBox>(w).Where(g => g.IsVisible).ToList();
            k.Save(w, "model-import", marks:
            [
                new Rect(panes.X, panes.Y, 330, 330).Inflate(2),
                new Rect(panes.X + 334, panes.Y, 330, 330).Inflate(2),
                Union(w, play, bar).Inflate(new Thickness(3, -2, 3, 3)),
                ShotKit.Bounds(F<Control>(w, "_summary"), w).Inflate(new Thickness(14, 3, 3, 3)),
                GridRow(w, "_preset"),
                // 오른쪽 설정 묶음 상자들(카메라~외곽선)
                groups.Select(g => ShotKit.Bounds(g, w)).Where(b => b.X > panes.Right).Aggregate((a, b) => a.Union(b)).Inflate(new Thickness(14, 3, 3, 3)),
                ShotKit.Bounds(F<Control>(w, "_estimate"), w).Inflate(new Thickness(14, 3, 3, 3)),
                Box(F<Button>(w, "OkButton"), w, 2),
                // 미리보기 아래 출력 상자
                groups.Select(g => ShotKit.Bounds(g, w)).Where(b => b.X < panes.Right).Aggregate((a, b) => a.Union(b)).Inflate(new Thickness(3, 3, 3, 3)),
                Box(ShotKit.FindText(w, UiStrings.Model_OpenModel, ancestorControl: true), w, 2),
            ]);

            // 실제 ModelPreview 왼쪽 원본 칸에 그려진 축·회전 고리·기울이기 고리·해·앞뒤 막대를 자른다. 해를 가리키면 고리와 함께 빛 구 테두리·노란 원이 보인다.
            var o = new Rect(panes.X, panes.Y, 330, 330);
            var sun = SunMark(w, o);
            k.Hover(w, sun.Center, 300);
            k.Save(w, "model-import-controls", crop: o.Inflate(18), marks:
            [
                // 번호 동그라미가 '뒤' 글자를 가리지 않게 왼쪽 여백까지 넓힌다.
                new Rect(o.X - 12, o.Y + 262, 100, 62),
                // 회전 고리는 미리보기 가운데(165, 165) 둘레: 가로 고리 반지름 112, 바깥 기울이기 고리 137.
                new Rect(o.X + 165 - 116, o.Y + 165 - 43, 232, 86),
                new Rect(o.X + 165 + 137 - 12, o.Y + 165 - 55, 24, 110),
                sun,
                // 빛 앞뒤 막대: 원본 칸 왼쪽 x 9, '앞' 글자(위 26)부터 '뒤' 글자(아래 254)까지 — 번호는 왼쪽 여백에
                new Rect(o.X - 12, o.Y + 24, 36, 232),
            ], firstNumber: 11);

            var preset = F<ComboBox>(w, "_preset");
            var row = GridRow(w, "_preset");
            var save = ShotKit.FindText(w, UiStrings.Model_PresetSave, ancestorControl: true);
            var delete = F<Control>(w, "_deletePreset");
            preset.SelectedIndex = preset.ItemCount - 1;
            WaitPreview();
            preset.IsDropDownOpen = true;
            ShotKit.Pump(600);
            var list = PixelateKit.DropDownBounds(preset, w);
            k.Save(w, "model-import-2", crop: new Rect(row.X - 20, row.Y - 24, Math.Max(list.Right, row.Right) - row.X + 40, list.Bottom - row.Y + 40),
                marks: [list.Inflate(2), Box(save, w, 2), Box(delete, w, 2)], firstNumber: 16);
            preset.IsDropDownOpen = false;
            ShotKit.Pump(200);
        });

        // '3D 모델' 작업 화면 탭의 아래 단추: ⑲ 3D 파일로 저장… ⑳ 3D 레이어로 넣기 ㉑ 픽셀로 넣기 ㉒ 2D 픽셀로 변환 (베타)(가져오기 단추).
        OpenImport(k, m, chick, w =>
        {
            var buttons = ShotKit.Get<Button[]>(w, "_workspaceButtons");
            var ok = F<Button>(w, "OkButton");
            var footer = ShotKit.Bounds((Control)ok.Parent!, w);
            k.Save(w, "model-import-3", crop: footer.Inflate(new Thickness(12, 10, 12, 10)), marks:
            [
                .. buttons.Select(b => Box(b, w, 2)),
                Box(ok, w, 2),
            ], firstNumber: 19);
        }, workspace: true);
    }

    /// <summary>
    /// 원본 칸의 돌리기 고리 움짤: Y 고리를 좌우로(세로축) · X 고리를 위아래로(모델 X축) · 바깥 Z 고리를 둘레를 따라(화면 안) · 고리 밖을 끌어 자유 회전.
    /// 고리는 가리키거나 끄는 동안만 보이고, 가리킨 고리는 노랗게 된다. 오른쪽 픽셀 결과도 따라 돈다.
    /// </summary>
    [Shot("clip-model-import-rotate")]
    public static void RotateClip(ShotKit k)
    {
        var chick = ModelSample.Chick(k.WorkDir);
        var m = ScreenDemo.Open(k, width: 1500, height: 950);
        OpenImport(k, m, chick, w =>
        {
            F<NumericUpDown>(w, "_yaw").Value = 30;
            F<NumericUpDown>(w, "_pitch").Value = 25;
            WaitPreview();
            var preview = F<Control>(w, "_preview");
            var gizmo = ShotKit.Get<object>(preview, "_gizmo");
            var center = new Point(165, 165);
            // 원본 칸 안에서 그 고리가 잡히는 점(가운데에서 바깥쪽으로 훑음) — 고리 모양은 모델 각도를 따라 바뀐다.
            Point Find(string id, double fromAngle)
            {
                for (int r = 100; r <= 145; r += 3)
                    for (int a = 0; a < 360; a += 4)
                    {
                        double t = (fromAngle + a) * Math.PI / 180;
                        var p = new Point(center.X + r * Math.Cos(t), center.Y + r * Math.Sin(t));
                        if ((string)ShotKit.Call(gizmo, "Hit", p, center)! == id) return p;
                    }
                throw new InvalidOperationException("no ring " + id);
            }
            // 대화상자는 메인 창 가운데(제목 줄 아래)에 겹쳐 찍힌다 — 그 자리만큼 옮긴 미리보기 두 칸.
            var offset = new Vector(Math.Round((m.ClientSize.Width - w.ClientSize.Width) / 2),
                Math.Round(Math.Max(0, (m.ClientSize.Height - w.ClientSize.Height - ShotKit.TitleHeight) / 2)) + ShotKit.TitleHeight);
            var panes = ShotKit.Bounds(preview, w).Translate(offset);
            using var rec = new ClipRecorder(k, m, panes.Inflate(6), frameMs: 60);
            Point At(Point inPane) => panes.TopLeft + (Vector)inPane;

            var yaw = At(Find("yaw", 90));
            rec.Place(yaw + new Vector(60, 60));
            rec.Hold(500);
            rec.Move(yaw, 450);
            rec.Hold(400);
            rec.Drag(yaw, yaw + new Vector(120, 0), 1100);
            rec.Hold(500);
            WaitPreview();

            var pitch = At(Find("pitch", 270));
            rec.Move(pitch, 500);
            rec.Hold(400);
            rec.Drag(pitch, pitch + new Vector(0, 90), 1000);
            rec.Hold(500);
            WaitPreview();

            var roll = At(Find("roll", 0));
            rec.Move(roll, 500);
            rec.Hold(400);
            var c = At(center);
            double r = ((Vector)(roll - c)).Length, start = Math.Atan2(roll.Y - c.Y, roll.X - c.X);
            rec.Down();
            rec.Trace([.. Enumerable.Range(0, 13).Select(i => c + new Vector(r * Math.Cos(start + i * Math.PI / 24), r * Math.Sin(start + i * Math.PI / 24)))], 1000);
            rec.Up();
            rec.Hold(500);
            WaitPreview();

            var free = At(new Point(165 + 45, 165 - 20));
            rec.Move(free, 500);
            rec.Hold(300);
            rec.Drag(free, free + new Vector(-90, 40), 1000);
            rec.Move(free + new Vector(-90, 200), 500);
            rec.Hold(1400);
            rec.Save("docs/assets/guide/model-import-rotate", ClipFormat.WebP);
        });
    }

    // ───────────── 보는 각도·빛·명암 ─────────────

    /// <summary>
    /// ① 크기 ② 보는 각도 ③ 보기 방식·시야각 ④ 확대·맞춤 ⑤ 빛 방향 ⑥ 빛 앞뒤 ⑦ 밝기 ⑧ 명암 단계 ⑨ 가장자리 다듬기·텍스처,
    /// 미리보기 아래 색 줄(⑩ 원본 모델 색 — 부리·다리 색을 눌러 ⑪ 원본 칸에 쓰인 곳 표시, ⑫ 이 프레임에 쓴 색), 빛 상자의 새 줄(⑬ 빛 방식 ⑭ 디더링 ⑮ 흔들림 막기 ⑯ 색조 바꾸기)
    /// + 비교 그림(명암 단계·가장자리 다듬기·정사영/원근·색 바꾸기·명암 꾸미기).
    /// </summary>
    [Shot("model-view")]
    public static void View(ShotKit k)
    {
        var chick = ModelSample.Chick(k.WorkDir);
        var m = k.Main();
        OpenImport(k, m, chick, w =>
        {
            F<ComboBox>(w, "_projection").SelectedIndex = 1;
            F<NumericUpDown>(w, "_steps").Value = 3;
            WaitPreview();
            SaveRows(k, w, "model-view",
                [.. new[] { "_size", "_yaw", "_projection", "_zoom", "_lightYaw", "_lightDepth", "_ambient", "_steps", "_smooth" }.Select(f => (Row(w, f), new[] { GridRow(w, f) }))]);

            // 원본 모델 색 줄에서 부리·다리 색(주황)을 눌러 쓰인 곳을 보인다(색 칸 누르기가 하는 일 그대로).
            F<ComboBox>(w, "_projection").SelectedIndex = 0;
            UsePreset(w, ModelPresets.BuiltIns.Count - 1);
            var colors = ShotKit.Get<IReadOnlyList<Color32>>(w, "_sourceColors");
            int beak = Enumerable.Range(0, colors.Count).MinBy(i => Math.Abs(colors[i].R - 255) + Math.Abs(colors[i].G - 139) + Math.Abs(colors[i].B - 37));
            ShotKit.Call(w, "ToggleHighlight", beak);
            WaitPreview();
            var panes = ShotKit.Bounds(F<Control>(w, "_preview"), w);
            var source = ShotKit.Bounds(F<Control>(w, "_sourceRow"), w);
            var used = ShotKit.Bounds(F<Control>(w, "_usedRow"), w);
            k.Save(w, "model-view-2", crop: new Rect(panes.X - 14, panes.Y - 30, panes.Width + 28, Math.Max(source.Bottom, used.Bottom) - panes.Y + 36), marks:
            [
                source.Inflate(2),
                new Rect(panes.X, panes.Y, 330, 330).Inflate(2),
                used.Inflate(2),
            ], firstNumber: 10);

            // 빛 상자의 새 줄: ⑬ 빛 방식 ⑭ 디더링 ⑮ 흔들림 막기(애니메이션일 때만 켜짐) ⑯ 색조 바꾸기.
            ShotKit.Call(w, "ToggleHighlight", beak);
            F<ComboBox>(w, "_mode").SelectedIndex = (int)ModelFrameMode.Animation;
            F<NumericUpDown>(w, "_steps").Value = 3;
            F<CheckBox>(w, "_dither").IsChecked = true;
            F<CheckBox>(w, "_stableShade").IsChecked = true;
            F<NumericUpDown>(w, "_hueShift").Value = 40;
            WaitPreview();
            SaveRows(k, w, "model-view-3",
            [
                (Row(w, "_lightMode"), [GridRow(w, "_lightMode")]),
                (Row(w, "_steps"), [Up(w, F<Control>(w, "_dither")), Up(w, F<Control>(w, "_stableShade"))]),
                (Row(w, "_hueShift"), [GridRow(w, "_hueShift")]),
            ], firstNumber: 13);
        });

        var still = new ModelFrameOptions();
        var ball = ModelLoader.Load(ModelSample.Ball(k.WorkDir));
        var round = new ModelRenderSettings { Width = 64, Height = 64, Yaw = 15, Pitch = 25, Supersample = 4, HardAlpha = true };
        Compare.Save(k, "model-view-compare", 4,
            Compare.Render(ball, round, still), Compare.Render(ball, round with { ShadeSteps = 3 }, still));
        var scene = ModelLoader.Load(chick);
        var basic = new ModelRenderSettings { Width = 64, Height = 64, Yaw = 30, Pitch = 20, Supersample = 4 };
        Compare.Save(k, "model-view-compare-2", 4,
            Compare.Render(scene, basic with { Supersample = 1 }, still), Compare.Render(scene, basic, still));
        var crate = ModelLoader.Load(ModelSample.Crate(k.WorkDir));
        var box = basic with { Yaw = 35, Pitch = 30, ShadeSteps = 3, HardAlpha = true };
        Compare.Save(k, "model-view-compare-3", 4,
            Compare.Render(crate, box, still), Compare.Render(crate, box with { Projection = ModelProjection.Perspective, FieldOfView = 70 }, still));
        // 원본 모델 색 바꾸기: 몸 깃털 색을 밤색으로 — 창이 그리는 장면(ModelColors.Recolor) 그대로. 재질 색보다 밝게는 못 만들어 어두운 쪽으로 바꾼다.
        var standard = ModelPresets.Standard.Render with { Yaw = 30 };
        var feather = ModelColors.Used(scene).MinBy(c => Math.Abs(c.R - 255) + Math.Abs(c.G - 219) + Math.Abs(c.B - 80));
        Compare.Save(k, "model-view-compare-4", 4,
            Compare.Render(scene, standard, still),
            Compare.Render(ModelColors.Recolor(scene, new Dictionary<Color32, Color32> { [feather] = new(190, 80, 50) }), standard, still));
        // 명암 꾸미기: 노란 스포츠카 기준 · 디더링 · 색조 바꾸기(60%) · 볼록한 모서리 밝게(60%) — 하나씩만 켬.
        var car = ModelLoader.Load(ModelSample.Car(k.WorkDir));
        var carLook = new ModelRenderSettings
        {
            Width = 64, Height = 64, Yaw = 35, Pitch = 25, Supersample = 4, DominantSamples = true, HardAlpha = true, ShadeSteps = 3, Colors = 24,
            OutlineOuter = true, OutlineInner = true, OutlineColorMode = ModelOutlineColor.Darken, OutlineDarken = 0.55f,
        };
        Compare.Save(k, "model-view-compare-5", 3,
            Compare.Render(car, carLook, still),
            Compare.Render(car, carLook with { ShadeDither = true }, still),
            Compare.Render(car, carLook with { HueShift = 0.6f }, still),
            Compare.Render(car, carLook with { EdgeHighlight = 0.6f }, still));
    }

    // ───────────── 픽셀 다듬기·외곽선 ─────────────

    /// <summary>
    /// ① 색 수 ② 반투명 없애기 ③ 외톨이 픽셀 없애기 ④ 겉·바깥에 ⑤ 안쪽 겹침 ⑥ 오브젝트 경계 ⑦ 각진 곳·각도 ⑧ 색 바뀌는 곳·값 ⑨ 두께 ⑩ 선 색 방식
    /// ⑪ 선 색(한 가지 색) ⑫ 어둡게 할 정도 ⑬ L자 없애기, 새 칸(⑭ 볼록한 모서리 밝게 ⑮ 한 프레임 선 지우기)
    /// + 비교 그림(외곽선 종류·선 색·다듬기·색 바뀌는 곳·오브젝트 경계·유리·대표 색).
    /// </summary>
    [Shot("model-pixel")]
    public static void Pixel(ShotKit k)
    {
        var chick = ModelSample.Chick(k.WorkDir);
        var m = k.Main();
        OpenImport(k, m, chick, w =>
        {
            UsePreset(w, 0);
            F<CheckBox>(w, "_inner").IsChecked = true;
            F<CheckBox>(w, "_creaseOn").IsChecked = true;
            F<CheckBox>(w, "_colorEdgeOn").IsChecked = true;
            F<ComboBox>(w, "_outlineObjects").SelectedIndex = (int)ModelOutlineObjects.Nodes;
            F<ComboBox>(w, "_outlineColorMode").SelectedIndex = 0;
            F<CheckBox>(w, "_strays").IsChecked = true;
            F<CheckBox>(w, "_cleanCorners").IsChecked = true;
            WaitPreview();
            SaveRows(k, w, "model-pixel",
            [
                (Row(w, "_colors"), [Up(w, ShotKit.FindText(w, UiStrings.Model_Colors), F<Control>(w, "_colors")), Up(w, F<Control>(w, "_hardAlpha")), Up(w, F<Control>(w, "_strays"))]),
                (Row(w, "_outer"), [Up(w, F<Control>(w, "_outer"), F<Control>(w, "_outside")), Up(w, F<Control>(w, "_inner"))]),
                (Row(w, "_outlineObjects"), [Up(w, F<Control>(w, "_outlineObjects"))]),
                (Row(w, "_creaseOn"), [Up(w, F<Control>(w, "_creaseOn"), F<Control>(w, "_crease")), Up(w, F<Control>(w, "_colorEdgeOn"), F<Control>(w, "_colorEdge"))]),
                (Row(w, "_outlineWidth"),
                [
                    Up(w, ShotKit.FindText(w, UiStrings.Model_OutlineWidth), F<Control>(w, "_outlineWidth")), Up(w, F<Control>(w, "_outlineColorMode")),
                    Up(w, F<Control>(w, "_outlineColor")), Up(w, F<Control>(w, "_darken")),
                ]),
                (Row(w, "_cleanCorners"), [Up(w, F<Control>(w, "_cleanCorners"))]),
            ]);

            // 새 칸: ⑭ 볼록한 모서리 밝게(픽셀 다듬기 상자) ⑮ 한 프레임 선 지우기(외곽선 상자 — 애니메이션일 때만 켜짐).
            F<ComboBox>(w, "_mode").SelectedIndex = (int)ModelFrameMode.Animation;
            F<CheckBox>(w, "_edgeLightOn").IsChecked = true;
            F<CheckBox>(w, "_stableLines").IsChecked = true;
            WaitPreview();
            SaveRows(k, w, "model-pixel-2",
            [
                (Row(w, "_edgeLightOn"), [Up(w, F<Control>(w, "_edgeLightOn"), F<Control>(w, "_edgeLight"))]),
                (Row(w, "_stableLines"), [Up(w, F<Control>(w, "_stableLines"))]),
            ], firstNumber: 14);
        });

        var scene = ModelLoader.Load(chick);
        var still = new ModelFrameOptions();
        var look = ModelPresets.BuiltIns[0].Render with { Width = 64, Height = 64, Yaw = 35, Pitch = 20, Colors = 16, OutlineOuter = false };
        var fixedColor = look with { OutlineColorMode = ModelOutlineColor.Fixed };
        Compare.Save(k, "model-pixel-compare", 4,
            Compare.Render(scene, fixedColor, still),
            Compare.Render(scene, fixedColor with { OutlineOuter = true }, still),
            Compare.Render(scene, fixedColor with { OutlineOuter = true, OutlineInner = true, OutlineCrease = 60 }, still));
        var both = look with { OutlineOuter = true, OutlineInner = true };
        Compare.Save(k, "model-pixel-compare-2", 4,
            Compare.Render(scene, both with { OutlineColorMode = ModelOutlineColor.Fixed }, still),
            Compare.Render(scene, both with { OutlineColorMode = ModelOutlineColor.Darken, OutlineDarken = 0.55f }, still));
        var soft = new ModelRenderSettings { Width = 64, Height = 64, Yaw = 35, Pitch = 20, Supersample = 4 };
        Compare.Save(k, "model-pixel-compare-3", 4,
            Compare.Render(scene, soft, still), Compare.Render(scene, soft with { HardAlpha = true, Colors = 8 }, still));

        // 색 바뀌는 곳: 기본 프리셋(겉 + 안쪽 겹침)에 더한 것 — 같은 색 면의 명암에는 선이 없다.
        var standard = ModelPresets.Standard.Render with { Yaw = 35, Pitch = 20 };
        Compare.Save(k, "model-pixel-compare-4", 4,
            Compare.Render(scene, standard, still), Compare.Render(scene, standard with { OutlineColorEdge = 15 }, still));

        // 오브젝트 경계: 바닥 위 자판기와 휴지통(노드 셋, 자판기는 상자 넷을 쌓음) — 끔 · 파일의 오브젝트마다 · 이어진 덩어리마다.
        var kiosk = ModelLoader.Load(ModelSample.Kiosk(k.WorkDir));
        var stand = ModelPresets.Standard.Render with { Yaw = 30, Pitch = 25, OutlineInner = false };
        Compare.Save(k, "model-pixel-compare-5", 4,
            Compare.Render(kiosk, stand, still),
            Compare.Render(kiosk, stand with { OutlineObjects = ModelOutlineObjects.Nodes }, still),
            Compare.Render(kiosk, stand with { OutlineObjects = ModelOutlineObjects.Connected }, still));

        // 유리·반투명 재질: 유리 수조를 반투명 없애기 끔·켬으로.
        var aquarium = ModelLoader.Load(ModelSample.Aquarium(k.WorkDir));
        var glass = new ModelRenderSettings { Width = 64, Height = 64, Yaw = 25, Pitch = 20, Supersample = 4, LightYaw = -40, LightPitch = 50, Ambient = 0.45f };
        Compare.Save(k, "model-pixel-compare-6", 4,
            Compare.Render(aquarium, glass, still), Compare.Render(aquarium, glass with { HardAlpha = true }, still));

        // 대표 색: 노란 스포츠카(검은 줄무늬·어두운 창문)를 가장자리 다듬기 4×4로 — 평균(끔)과 대표 색(켬).
        var car = ModelLoader.Load(ModelSample.Car(k.WorkDir));
        var carLook = new ModelRenderSettings
        {
            Width = 64, Height = 64, Yaw = 35, Pitch = 25, Supersample = 4, HardAlpha = true, ShadeSteps = 3, Colors = 16,
            OutlineOuter = true, OutlineInner = true, OutlineCrease = 60, OutlineColorMode = ModelOutlineColor.Darken, OutlineDarken = 0.55f,
        };
        Compare.Save(k, "model-pixel-compare-7", 4,
            Compare.Render(car, carLook, still), Compare.Render(car, carLook with { DominantSamples = true }, still));
    }

    // ───────────── 프레임 ─────────────

    /// <summary>① 프레임 방식 목록 ② 돌려 보기 프레임 수 ③ 애니메이션 ④ 초당 프레임·최대, 돌려 보기 8방향 결과 그림, ⑤ 새 탭 ⑥ 프레임(가져온 뒤 메인 창).</summary>
    [Shot("model-frames")]
    public static void Frames(ShotKit k)
    {
        var chick = ModelSample.Chick(k.WorkDir);
        App.Settings.ShowPivot = false;
        var m = k.Main();
        // 출력 상자의 프레임 줄 다섯: 마네킹 걷기 + 8방향 걷기 시트(애니메이션 줄들이 켜진 모습)
        OpenMannequinWalk8(k, m, w =>
            SaveRows(k, w, "model-frames", [.. new[] { "_mode", "_turnFrames", "_clip", "_directions", "_fps" }.Select(f => (Row(w, f), new[] { GridRow(w, f) }))]));

        var scene = ModelLoader.Load(chick);
        var top = ModelPresets.BuiltIns[0];
        var turn = ModelFrames.Render(scene, top.Render, top.Frames);
        Compare.Save(k, "model-frames-2", 3, [.. turn.Images]);

        // 가져오기: 파일 열기 → 읽는 진행 창 → 가져오기 창에서 탑다운 8방향 → 가져오기 → 그리는 진행 창 → 새 탭.
        // 창마다 모달 루프라 타이머로 가져오기 창이 뜰 때까지 살피다가, 뜨면 프리셋을 고르고 가져오기를 누른다.
        void Poll()
        {
            if (k.Windows.OfType<ModelImportDialog>().FirstOrDefault() is not { } dlg)
            {
                ShotKit.Later(50, Poll);
                return;
            }
            ShotKit.Later(800, () =>
            {
                F<ComboBox>(dlg, "_preset").SelectedIndex = 0;
                ShotKit.Later(800, () => F<Button>(dlg, "OkButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
            });
        }
        ShotKit.Later(50, Poll);
        ShotKit.Call(m, "OpenFile", chick);
        k.Settle(1500);
        ToolFileHelp.Canvas(m).SetZoom(6);
        k.Settle(400);
        var timeline = ShotKit.Get<Control>(m, "_timeline");
        var tab = ShotKit.FindText(m, "chick.glb");
        var grid = ShotKit.Get<Control>(timeline, "_grid");
        int x0 = (int)ShotKit.Call(grid, "FrameX", 0)!, x7 = (int)ShotKit.Call(grid, "FrameX", 7)!, w7 = (int)ShotKit.Call(grid, "FrameW", 7)!;
        var head0 = grid.TranslatePoint(new Point(x0, 20), m)!.Value;
        var head7 = grid.TranslatePoint(new Point(x7 + w7, 50), m)!.Value;
        var tb = ShotKit.Bounds(timeline, m);
        var canvas = ShotKit.Bounds(ToolFileHelp.Canvas(m), m);
        var cropMain = new Rect(tb.X - 2, ShotKit.Bounds(tab, m).Y - 30, canvas.Right - tb.X + 2, 0);
        cropMain = cropMain.WithHeight(tb.Bottom - cropMain.Y);
        k.Save(m, "model-frames-3", crop: cropMain,
            marks: [ShotKit.Bounds(tab, m).Inflate(new Thickness(4, 16, 30, 4)), new Rect(head0, head7)], firstNumber: 6);
    }

    /// <summary>방향별 시트 움짤(가이드): 마네킹 걷기를 8방향 걷기 시트 프리셋으로 그린 픽셀 결과, 방향마다 태그 이름.</summary>
    [Shot("clip-model-directions")]
    public static void DirectionsClip(ShotKit k) => RecordDirections(k, "docs/assets/guide/model-directions", ClipFormat.WebP);

    // ───────────── 애니메이션 불러오기 ─────────────

    /// <summary>① 불러오기… ② 붙인 애니메이션 목록 ③ 요약(애니메이션 수) ④ 프레임 = 애니메이션 ⑤ 재생·프레임 막대, 걷기 결과 그림.</summary>
    [Shot("model-animation")]
    public static void Animation(ShotKit k)
    {
        var chick = ModelSample.Chick(k.WorkDir);
        var anims = Path.Combine(k.WorkDir, "Animations");
        Directory.CreateDirectory(anims);
        string[] files = [ModelSample.Walk(anims), ModelSample.Jump(anims)];
        var m = k.Main();
        ModelScene attached = null!;
        OpenImport(k, m, chick, w =>
        {
            UsePreset(w, PresetIndex(CoreStrings.ModelPreset_Side));
            // '불러오기…'가 고른 파일에 하는 일(ModelImportDialog.ImportAnimations) 그대로 — 파일 고르기 창만 건너뜀.
            var scene = ShotKit.Get<ModelScene>(w, "_scene");
            int first = scene.Animations.Count;
            foreach (var f in files)
                scene = ModelAnimationImport.Attach(scene, ModelLoader.LoadAnimations(f), Path.GetFileNameWithoutExtension(f)).Scene;
            attached = scene;
            ShotKit.Set(w, "_scene", scene);
            ShotKit.Set(w, "_posed", null);
            ShotKit.Call(w, "FillClips", first);
            F<ComboBox>(w, "_mode").SelectedIndex = (int)ModelFrameMode.Animation;
            ShotKit.Call(w, "UpdateSummary");
            ShotKit.Call(w, "Sync");
            WaitPreview();
            F<Slider>(w, "_frame").Value = 2;
            WaitPreview();
            var clip = F<ComboBox>(w, "_clip");
            // 애니메이션 줄이 창 아래쪽이라 목록이 위로 펼쳐져 프레임 줄(④)을 가린다 — 창을 늘려 아래로 펼치게.
            w.SizeToContent = SizeToContent.Manual;
            w.Height = w.Bounds.Height + 110;
            ShotKit.Pump(300);
            clip.IsDropDownOpen = true;
            ShotKit.Pump(600);
            var list = PixelateKit.DropDownBounds(clip, w);
            k.Save(w, "model-animation", marks:
            [
                Box(F<Control>(w, "_importAnim"), w, 2),
                list.Union(ShotKit.Bounds(clip, w)).Inflate(3),
                Box(F<Control>(w, "_summary"), w),
                Box(F<Control>(w, "_mode"), w),
                Union(w, F<Control>(w, "_play"), F<Control>(w, "_frame")).Inflate(3),
            ]);
            clip.IsDropDownOpen = false;
            ShotKit.Pump(200);
        });

        var side = ModelPresets.BuiltIns[PresetIndex(CoreStrings.ModelPreset_Side)];
        var walk = ModelFrames.Render(attached, side.Render, side.Frames with { Animation = 1, Fps = 10 });
        Compare.Save(k, "model-animation-2", 3, [.. walk.Images]);

        // 기본 동작: 마네킹 걷기(8방향 걷기 시트)에서 기본 동작 메뉴를 연 모습 — ⑥ 기본 동작 단추 ⑦ 동작 목록 ⑧ 마네킹으로 시작.
        OpenMannequinWalk8(k, m, w =>
        {
            var button = F<Control>(w, "_motions");
            // 메뉴가 단추 아래로 다 펼쳐지게 창을 화면보다 길게 늘린다(애니메이션 줄이 창 아래쪽이라 — 창 아래가 모자라면 메뉴가 단추를 덮고 올라감).
            w.SizeToContent = SizeToContent.Manual;
            w.MaxHeight = double.PositiveInfinity;
            w.Height = w.Bounds.Height + 640;
            ShotKit.Pump(300);
            ShotKit.Call(w, "MotionMenu");
            ShotKit.Pump(600);
            var menu = ShotKit.OpenPopups.LastOrDefault()?.Child as Control ?? throw new InvalidOperationException("motion menu did not open");
            var list = ShotKit.Bounds(menu, w);
            var mannequin = ShotKit.All<MenuItem>(menu).First(i => i.Header as string == UiStrings.Model_Mannequin);
            var output = ShotKit.Bounds(F<Control>(w, "_outputBox"), w);
            var crop = output.Union(list).Inflate(new Thickness(20, 20, 20, 16));
            k.Save(w, "model-animation-3", crop: crop, marks:
            [
                Box(button, w, 2),
                list.Inflate(2),
                Box(mannequin, w, 1),
            ], firstNumber: 6);
            PopupMenus.CloseAll();
        });
    }

    /// <summary>실제 그리기 결과를 나란히 놓은 그림(어두운 바탕 위 체커 칸, 최근접 정수 배 확대).</summary>
    private static class Compare
    {
        private static readonly Color32 Back = new(43, 43, 43);
        private static readonly Color32 Light = new(204, 204, 204), Dark = new(170, 170, 170);
        private const int Margin = 16, Gap = 24, Checker = 8;

        public static PixelImage Render(ModelScene scene, ModelRenderSettings settings, ModelFrameOptions frames)
            => ModelFrames.Render(scene, settings, frames).Images[0];

        public static void Save(ShotKit k, string name, int scale, params PixelImage[] panels)
        {
            int gap = panels.Length > 4 ? Gap / 2 : Gap;
            int height = panels.Max(p => p.Height) * scale;
            var img = new PixelImage(Margin * 2 + panels.Sum(p => p.Width * scale) + gap * (panels.Length - 1), Margin * 2 + height);
            for (int i = 0; i < img.Pixels.Length; i++) img.Pixels[i] = Back;
            int left = Margin;
            foreach (var p in panels)
            {
                for (int y = 0; y < p.Height * scale; y++)
                    for (int x = 0; x < p.Width * scale; x++)
                        img[left + x, Margin + y] = Over(p[x / scale, y / scale], (x / Checker + y / Checker) % 2 == 0 ? Light : Dark);
                left += p.Width * scale + gap;
            }
            var file = Path.Combine(ShotKit.OutDir, name + ".png");
            Directory.CreateDirectory(ShotKit.OutDir);
            PngIO.Save(img, file);
            k.Saved.Add(Path.GetRelativePath(ShotKit.Root, file));
        }

        private static Color32 Over(Color32 c, Color32 under)
        {
            if (c.A == 255) return c;
            double a = c.A / 255.0;
            byte Mix(byte top, byte bottom) => (byte)Math.Round(top * a + bottom * (1 - a));
            return new Color32(Mix(c.R, under.R), Mix(c.G, under.G), Mix(c.B, under.B));
        }
    }
}
