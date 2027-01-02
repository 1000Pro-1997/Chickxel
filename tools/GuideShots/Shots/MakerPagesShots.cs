using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Ai;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using static GuideShots.ScreenDemo;
using static GuideShots.ScreenTimelineShots;

namespace GuideShots;

/// <summary>
/// 기능 제작의 브러시·모양 펜 세트·그라데이션 쪽(따로 뜬 효과 만들기 창 안). 쪽마다 한 장, 번호는 쪽마다 ①부터.
/// 셋 다 새로 만든 것을 저장한 직후라 올리기 단추가 반짝이는(올리기 권함) 모습이다. 반짝임은 한가운데 모습으로 멈춰 찍는다.
/// 형식이 internal이라 쪽 칸(<c>BrushMakerView</c>·<c>ShapeSetMakerView</c>·<c>GradientMakerView</c>)은 리플렉션으로 다룬다.
/// </summary>
internal static class MakerPagesShots
{
    /// <summary>기능 제작을 따로 뜬 창으로 열고 <paramref name="page"/> 쪽을 보인다.</summary>
    private static (MainForm Main, EffectMakerWindow Maker, Control View) OpenPage(ShotKit k, MakerPage page, string field)
    {
        var main = OpenTall(k, 300);
        Build(k, main);
        EffectMakerWindow.Open(main, Ctx(main), docked: false);
        k.Settle(300);
        var maker = k.Windows.OfType<EffectMakerWindow>().Single();
        // 고른 효과 없이 열면 효과 쪽 AI 칸이 열린다 — 다른 쪽 그림에는 필요 없으므로 닫는다
        ShotKit.Get<ToggleButton>(maker, "_aiToggle").IsChecked = false;
        k.Settle(300);
        ShotKit.Call(maker, "ShowPage", (int)page);
        k.Settle(400);
        return (main, maker, ShotKit.Get<Control>(maker, field));
    }

    /// <summary>쪽의 올리기 반짝임을 한가운데 모습으로 멈춘다(그림마다 같은 모습).</summary>
    private static void FreezeNudge(ShotKit k, Control view)
    {
        var nudge = ShotKit.Get<object>(view, "_nudge");
        if (!(bool)nudge.GetType().GetProperty("IsSparkling")!.GetValue(nudge)!) throw new InvalidOperationException("publish nudge not started");
        var sparkle = ShotKit.Get<Control>(nudge, "_sparkle");
        ShotKit.Get<Avalonia.Threading.DispatcherTimer>(sparkle, "_timer").Stop();
        ShotKit.Call(sparkle, "SetPhase", 3.0);
        k.Settle(200);
    }

    /// <summary>컨트롤을 담은 묶음 상자(제목 포함).</summary>
    private static Control Group(Control c) => c.FindAncestorOfType<GroupBox>() ?? throw new InvalidOperationException("no group");

    /// <summary>
    /// 브러시 쪽: 받은 "Tapered Pen"을 복제해 고치고(올리기 권함), 시험 칸에 물결 둘(왼쪽 단추 = 기본색, 오른쪽 단추 = 색 맞바꿈)을 그은 모습.
    /// ① 브러시 목록 ② 새 브러시·복제·가져오기·브러시 관리 ③ 시험 칸 ④ 다 지우기·안내 ⑤ 브러시 설정 ⑥ 이름·파일·올리기 ⑦ AI.
    /// 2 = 브러시 AI 칸(⑧ 대화·입력 ⑨ 첨부 단추 ⑩ AI가 고친 브러시로 그은 시험 칸 — 받은 Flat Pen을 고쳐 "Flat Pen copy"가 생기고 AI가 이름을 바꿈).
    /// </summary>
    [Shot("screen-brush-maker")]
    public static void BrushMaker(ShotKit k)
    {
        var (main, maker, view) = OpenPage(k, MakerPage.Brushes, "_brushMaker");
        // 지난번에 열어 둔 AI 칸이 다시 열리면(실제 로그인 계정이 보임) 닫는다 — AI 칸은 2에서 대본 세션으로 연다
        ShotKit.Get<ToggleButton>(view, "AiToggle").IsChecked = false;
        var ctx = Ctx(main);
        ctx.Primary = new Color32(0x3b, 0x8e, 0xea, 255);
        ctx.Secondary = new Color32(0xf2, 0x6d, 0x9b, 255);
        var tapered = ctx.AllBrushes.First(p => p.Name == "Tapered Pen");
        ctx.BrushPresetId = tapered.Id;
        k.Settle(200);
        ShotKit.Call(view, "Duplicate");
        k.Settle(200);
        // 새로 만든 브러시를 처음 고침 = 저장(브러시는 고칠 때마다 저장됨) → 올리기 권함
        ctx.EditBrushPreset(p => p with { Size = 5 });
        k.Settle(300);

        var pad = ShotKit.Get<Control>(view, "_pad");
        // 시험 칸의 그림 자리(192×120 그림을 정수 배율로 가운데에 — 앱의 TestPad.Layout과 같은 셈)
        var bounds = ShotKit.Bounds(pad, maker);
        double cell = Math.Max(1, Math.Floor(Math.Min(bounds.Width / 192, bounds.Height / 120)));
        var area = new Rect(bounds.X + Math.Floor((bounds.Width - cell * 192) / 2), bounds.Y + Math.Floor((bounds.Height - cell * 120) / 2), cell * 192, cell * 120);
        Wave(k, maker, area, 0.33, MouseButton.Left);
        Wave(k, maker, area, 0.7, MouseButton.Right);
        FreezeNudge(k, view);

        var list = ShotKit.Get<ListBox>(view, "_list");
        var listButtons = ((DockPanel)list.Parent!).Children[0];
        var padTools = ((DockPanel)pad.Parent!).Children[0];
        var settings = ShotKit.All<ToolOptionsPanel>(view).Single();
        var share = Group(ShotKit.Get<Control>(view, "_publish"));
        var aiToggle = ShotKit.Get<ToggleButton>(view, "AiToggle");
        k.Save(maker, marks: [Group(list), listButtons, area, padTools, settings, share, aiToggle]);

        BrushAi(k, main, maker, view, aiToggle, ctx.AllBrushes.First(p => p.Name == "Flat Pen"), area);
    }

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>2: 브러시 AI 칸을 대본 세션(CLI 없음)으로 열고, 받은 Flat Pen을 고른 채 흩날리는 나뭇잎 브러시를 부탁하는 한 차례(도구는 진짜로 실행).</summary>
    private static void BrushAi(ShotKit k, MainForm main, EffectMakerWindow maker, Control view, ToggleButton aiToggle, BrushPreset received, Rect area)
    {
        var ctx = Ctx(main);
        ctx.BrushPresetId = received.Id;
        k.Settle(300);
        var pad = ShotKit.Get<Control>(view, "_pad");
        ShotKit.Call(pad, "Clear");
        Ui.Wait((Task<McpServer?>)ShotKit.Call(main, "EnsureAiServerAsync", maker)!);
        var mcp = ShotKit.Get<McpServer>(main, "_mcp");
        ShotKit.Set(main, "_closeConfirmed", true);
        Func<PixelImage?> Source(string method) => view.GetType().GetMethod(method, Any)!.CreateDelegate<Func<PixelImage?>>(view);
        var panelType = typeof(EffectMakerWindow).Assembly.GetType("Chickxel.App.Ai.ToolAiPanel")!;
        var panel = (Control)panelType.GetMethod("ForBrushMaker", Any)!.Invoke(null,
            [mcp, App.Settings, (Action<AiProvider>)(_ => { }), (Action)(() => aiToggle.IsChecked = false), Source("CanvasImage"),
                (Func<PixelImage?>)(() => BrushPreview.Render(ctx.BrushPreset, 160, 48))])!;
        App.Settings.LastOpenChats?.Remove("BrushMakerChats");
        var session = new ScriptSession(mcp.Tools)
        {
            ToolTiming = (id, elapsed) =>
            {
                var tools = ShotKit.Get<System.Collections.IDictionary>(ShotKit.Get<object>(panel, "_ai"), "_tools");
                if (!tools.Contains(id)) return;
                ShotKit.Set(tools[id]!, "Started", Stopwatch.GetTimestamp() - (long)(elapsed.TotalSeconds * Stopwatch.Frequency));
            },
        };
        ShotKit.Call(panel, "ShowChatWithoutCli", session);
        ShotKit.Set(view, "_aiPanel", panel);
        ShotKit.Get<Decorator>(view, "_aiHost").Child = panel;
        aiToggle.IsChecked = true;
        // AI 칸이 열려도 시험 칸이 좁아지지 않게 창을 그만큼 넓힌다
        maker.Width += 380;
        k.Settle(600);

        session.Next.Enqueue(new Script()
            .Tool("get_brush_maker", seconds: 0.3)
            .Tool("set_brush_maker", new JsonObject
            {
                ["brush"] = new JsonObject
                {
                    ["shape"] = "diamond", ["size"] = 6, ["roundness"] = 45, ["spacing"] = 9, ["count"] = 2, ["positionJitter"] = 7,
                    ["sizeJitter"] = 45, ["angleJitter"] = 180, ["colorSource"] = "random", ["startTaper"] = 0, ["endTaper"] = 0,
                },
                ["name"] = "Falling leaves",
            }, seconds: 0.6)
            .Text("Done. The received **Flat Pen** stays as it is; I turned a copy of it into **Falling leaves**: small flat diamonds, two per spot, scattered and turned at random, each in one of your two colors.")
            .Done(0.021, 16400));
        var input = ShotKit.Get<Control>(panel, "_imageInput");
        var box = (TextBox)input.GetType().GetProperty("Input")!.GetValue(input)!;
        box.Text = "Make a brush that scatters small leaves";
        box.CaretIndex = box.Text.Length;
        ShotKit.Call(panel, "Send");
        var sw = Stopwatch.StartNew();
        while (session.Busy && sw.ElapsedMilliseconds < 10000) k.Settle(50);
        k.Settle(400);
        var messages = ShotKit.Get<StackPanel>(panel, "_messages");
        if (messages.Children.OfType<TextBlock>().LastOrDefault() is { } end) end.Text = "$0.021 · 16.4s";
        k.Settle(300);

        // 창이 넓어져 시험 칸 자리가 바뀌었다 — 다시 셈
        var bounds = ShotKit.Bounds(pad, maker);
        double cell = Math.Max(1, Math.Floor(Math.Min(bounds.Width / 192, bounds.Height / 120)));
        area = new Rect(bounds.X + Math.Floor((bounds.Width - cell * 192) / 2), bounds.Y + Math.Floor((bounds.Height - cell * 120) / 2), cell * 192, cell * 120);
        Wave(k, maker, area, 0.5, MouseButton.Left);
        k.Hover(maker, new Point(4, 4), 200);

        var inputArea = (StackPanel)input.Parent!;
        var attachRow = ((Panel)inputArea.Children[2]).Children[1];
        var scroll = ShotKit.Get<Control>(panel, "_scroll");
        k.Save(maker, "screen-brush-maker-2", marks:
        [
            Union(maker, scroll, input),
            attachRow,
            area,
        ], firstNumber: 8);
    }

    /// <summary>시험 칸 가로로 물결 하나를 긋는다(<paramref name="row"/> = 칸 높이 비율).</summary>
    private static void Wave(ShotKit k, Window top, Rect area, double row, MouseButton button)
    {
        Point At(double t) => new(area.X + area.Width * (0.1 + 0.8 * t), area.Y + area.Height * row + Math.Sin(t * Math.PI * 2.5) * area.Height * 0.12);
        top.MouseMove(At(0));
        top.MouseDown(At(0), button);
        for (int i = 1; i <= 60; i++)
        {
            top.MouseMove(At(i / 60.0));
            k.Settle(5);
        }
        top.MouseUp(At(1), button);
        k.Settle(200);
    }

    /// <summary>
    /// 모양 펜 세트 쪽: 받은 "Random Chickxel"을 내 세트로 복사하고(올리기 권함) 넷째 모양을 고른 모습.
    /// ① 세트 목록 ② 새 세트·캔버스에서 새 세트·세트 파일 가져오기·세트 관리 ③ 세트의 모양 ④ 모양 더하기·지우기·앞으로·뒤로·캔버스에서 편집 ⑤ 미리보기 ⑥ 저장.
    /// </summary>
    [Shot("screen-shape-set-maker")]
    public static void ShapeSetMaker(ShotKit k)
    {
        var (main, maker, view) = OpenPage(k, MakerPage.ShapeSets, "_shapeMaker");
        var ctx = Ctx(main);
        var chicks = ctx.AllShapeSets.First(s => s.DisplayName == "Random Chickxel");
        ShotKit.Call(view, "Select", chicks.Id);
        k.Settle(200);
        var tiles = ShotKit.Get<WrapPanel>(view, "_tiles");
        k.Click((Control)tiles.Children[4], settleMs: 300);
        // 받은 세트를 고치면(여기서는 다섯째 모양을 한 칸 앞으로) "Random Chickxel copy" 내 세트가 생기고, 저장하면 올리기를 권한다
        ShotKit.Call(view, "MoveShape", -1);
        k.Settle(300);
        ShotKit.Call(view, "Save");
        k.Settle(300);
        tiles = ShotKit.Get<WrapPanel>(view, "_tiles");
        k.Hover(maker, new Point(4, 4), 200);
        FreezeNudge(k, view);

        var list = ShotKit.Get<ListBox>(view, "_list");
        var listButtons = ((DockPanel)list.Parent!).Children[0];
        var grid = (Control)tiles.Parent!.Parent!;
        var tools = (Control)ShotKit.Get<Control>(view, "_add").Parent!;
        var preview = Group(ShotKit.Get<Control>(view, "_stroke"));
        var save = Group(ShotKit.Get<Control>(view, "_name"));
        k.Save(maker, marks: [Group(list), listButtons, Group(grid), tools, preview, save]);
    }

    /// <summary>
    /// 그라데이션 쪽: 즐겨찾기 하나(Sunset)가 맨 위에 있는 목록, 새 그라데이션(노을 하늘 — 위쪽 끝은 반투명, 4×4 Bayer 디더링, 네모 모양)을 처음 저장한 모습(올리기 권함).
    /// ① 그라데이션 목록 ② 새 그라데이션·복제·그라데이션 관리 ③ 편집 ④ 미리보기 ⑤ 저장.
    /// </summary>
    [Shot("screen-gradient-maker")]
    public static void GradientMaker(ShotKit k)
    {
        var (_, maker, view) = OpenPage(k, MakerPage.Gradients, "_gradientMaker");
        var sunset = AppAssets.Catalog.Gradients.First(e => e.DisplayName == "Sunset");
        AppAssets.Store.SetFavorite(sunset.Id, true);
        k.Settle(300);
        var editor = ShotKit.Get<Control>(view, "_editor");
        ShotKit.Call(editor, "LoadPreset", new GradientPreset
        {
            Stops =
            [
                new GradientStop(0, new Color32(0x2b, 0x1e, 0x5c, 255)),
                new GradientStop(0.45, new Color32(0xd9, 0x4f, 0x7a, 255)),
                new GradientStop(0.75, new Color32(0xff, 0xa8, 0x4c, 255)),
                new GradientStop(1, new Color32(0xff, 0xe9, 0x9a, 255)),
            ],
            AlphaStops = [new GradientAlphaStop(0, 255), new GradientAlphaStop(0.8, 255), new GradientAlphaStop(1, 120)],
            Interpolation = GradientInterpolation.Smooth,
            Dither = GradientDither.Bayer4,
            Shape = EffectGradientShape.Square,
        });
        var name = ShotKit.Get<TextBox>(view, "_name");
        name.Text = "Dusk sky";
        k.Settle(200);
        ShotKit.Call(view, "Updated");
        ShotKit.Call(view, "Save");
        k.Settle(400);
        FreezeNudge(k, view);

        var list = ShotKit.Get<ListBox>(view, "_list");
        var listButtons = ((DockPanel)list.Parent!).Children[0];
        var edit = Group(editor);
        var preview = Group(ShotKit.Get<Control>(view, "_strip"));
        var save = Group(name);
        k.Save(maker, marks: [Group(list), listButtons, edit, preview, save]);
    }
}
