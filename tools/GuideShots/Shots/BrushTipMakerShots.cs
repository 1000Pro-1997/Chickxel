using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Localization;
using Chickxel.App.Ai;
using Chickxel.Core.Model;
using static GuideShots.ScreenDemo;
using static GuideShots.ScreenTimelineShots;

namespace GuideShots;

/// <summary>
/// 기능 제작의 붓 모양 쪽(따로 뜬 효과 만들기 창 안): 1 = 쪽 전체(①~⑧), 2 = 붓 모양 AI 칸(⑨ 대화·입력 ⑩ 첨부 단추 ⑪ AI가 그린 모양).
/// 형식이 internal이라 붓 모양 칸(<c>BrushTipMakerView</c>)과 AI 칸(<c>ToolAiPanel</c>)은 리플렉션으로 다룬다.
/// </summary>
internal static class BrushTipMakerShots
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>1의 모양: 단풍잎(가장자리와 잎자루는 옅게).</summary>
    private static readonly string[] Leaf =
    [
        ".......f........",
        "......fff.......",
        "...c..fff..c....",
        "...ff.fff.ff....",
        "...fffffffff....",
        ".c..fffffff..c..",
        ".ff.fffffff.ff..",
        "..fffffffffff...",
        "...fffffffff....",
        "....fffffff.....",
        ".....fffff......",
        "......f8f.......",
        ".......8........",
        ".......6........",
        ".......4........",
    ];

    /// <summary>2에서 AI가 그리는 모양: 눈송이(끝은 옅게).</summary>
    private static readonly string[] Snowflake =
    [
        "......8.8......",
        ".......f.......",
        "..8...cfc...8..",
        "...f...f...f...",
        "....f..f..f....",
        ".....f.f.f.....",
        "8c....fff....c8",
        ".fffffffffffff.",
        "8c....fff....c8",
        ".....f.f.f.....",
        "....f..f..f....",
        "...f...f...f...",
        "..8...cfc...8..",
        ".......f.......",
        "......8.8......",
    ];

    [Shot("screen-brush-tip-maker")]
    public static void BrushTipMaker(ShotKit k)
    {
        var main = OpenTall(k, 300);
        Build(k, main);
        EffectMakerWindow.Open(main, Ctx(main), docked: false);
        k.Settle(300);
        var maker = k.Windows.OfType<EffectMakerWindow>().Single();
        // 고른 효과 없이 열면 효과 쪽 AI 칸이 열린다 — 붓 모양 쪽 그림에는 필요 없으므로 닫는다
        ShotKit.Get<ToggleButton>(maker, "_aiToggle").IsChecked = false;
        k.Settle(300);
        var tip = (Control)ShotKit.Call(maker, "ShowTipMaker")!;
        var aiToggle = ShotKit.Get<ToggleButton>(tip, "AiToggle");
        // 지난번에 열어 둔 AI 칸이 다시 열리면(실제 로그인 계정이 보임) 닫는다 — AI 칸은 2에서 대본 세션으로 연다
        aiToggle.IsChecked = false;
        k.Settle(300);
        ShotKit.Call(tip, "SetFromAi", Rows(Leaf), "Maple leaf");
        k.Settle(400);

        var pages = ShotKit.Get<Control>(maker, "_pages");
        var list = ShotKit.Get<ListBox>(tip, "_list");
        var listButtons = ((DockPanel)list.Parent!).Children[0];
        var canvas = ShotKit.Get<Control>(tip, "_canvas");
        var tools = (Control)ShotKit.Get<Control>(tip, "_size").Parent!;
        // 쪽 탭 줄은 창 너비만큼 넓다 — 테두리는 마지막 탭(그라데이션)까지만
        var pagesRow = InWindow(maker, pages);
        double tabsEnd = InWindow(maker, ShotKit.FindText(pages, UiStrings.AiMaker_Gradients)).Right + 16;
        k.Save(maker, marks:
        [
            pagesRow.WithWidth(tabsEnd - pagesRow.X),
            Group(list),
            listButtons,
            canvas,
            // ⑤ = 불투명도 줄(게이지·숫자·자주 쓰는 값)과 크기·되돌리기·다 지우기 줄
            (Control)tools.Parent!,
            Group(ShotKit.Get<Control>(tip, "_stroke")),
            Group(ShotKit.Get<Control>(tip, "_name")),
            aiToggle,
        ]);

        AiPanel(k, main, maker, tip, aiToggle);
    }

    /// <summary>16단계 진하기 줄(<c>.</c> = 투명, 1~f)을 흰 그림으로.</summary>
    private static PixelImage Rows(string[] rows)
    {
        var image = new PixelImage(rows.Max(r => r.Length), rows.Length);
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (rows[y][x] != '.')
                    image.Set(x, y, new Color32(255, 255, 255, (byte)(Convert.ToInt32(rows[y][x].ToString(), 16) * 17)));
        return image;
    }

    /// <summary>컨트롤을 담은 묶음 상자(제목 포함).</summary>
    private static Control Group(Control c) => c.FindAncestorOfType<GroupBox>() ?? throw new InvalidOperationException("no group");

    /// <summary>2: 붓 모양 AI 칸을 대본 세션(CLI 없음)으로 열고, 눈송이를 부탁하면 AI가 모양을 그려 넣는 한 차례(도구는 진짜로 실행).</summary>
    private static void AiPanel(ShotKit k, MainForm main, EffectMakerWindow maker, Control tip, ToggleButton aiToggle)
    {
        Ui.Wait((Task<McpServer?>)ShotKit.Call(main, "EnsureAiServerAsync", maker)!);
        var mcp = ShotKit.Get<McpServer>(main, "_mcp");
        ShotKit.Set(main, "_closeConfirmed", true);
        Func<PixelImage?> Source(string method) => tip.GetType().GetMethod(method, Any)!.CreateDelegate<Func<PixelImage?>>(tip);
        PixelImage? TipImage() => ShotKit.Get<object?>(tip, "CurrentTip") is { } t ? ShotKit.Get<PixelImage>(t, "Image") : null;
        var panelType = typeof(EffectMakerWindow).Assembly.GetType("Chickxel.App.Ai.ToolAiPanel")!;
        var panel = (Control)panelType.GetMethod("ForTipMaker", Any)!.Invoke(null,
            [mcp, App.Settings, (Action<AiProvider>)(_ => { }), (Action)(() => aiToggle.IsChecked = false), Source("CanvasImage"), (Func<PixelImage?>)TipImage])!;
        App.Settings.LastOpenChats?.Remove("TipMakerChats");
        var session = new ScriptSession(mcp.Tools)
        {
            // 도구 줄 끝의 걸린 시간을 그럴듯하게(칸의 대화 진행이 도구 시작 시각을 적어 둠)
            ToolTiming = (id, elapsed) =>
            {
                var tools = ShotKit.Get<System.Collections.IDictionary>(ShotKit.Get<object>(panel, "_ai"), "_tools");
                if (!tools.Contains(id)) return;
                ShotKit.Set(tools[id]!, "Started", Stopwatch.GetTimestamp() - (long)(elapsed.TotalSeconds * Stopwatch.Frequency));
            },
        };
        ShotKit.Call(panel, "ShowChatWithoutCli", session);
        ShotKit.Set(tip, "_aiPanel", panel);
        ShotKit.Get<Decorator>(tip, "_aiHost").Child = panel;
        aiToggle.IsChecked = true;
        // AI 칸이 열려도 그리기 칸이 좁아지지 않게 창을 그만큼 넓힌다
        maker.Width += 380;
        k.Settle(600);

        session.Next.Enqueue(new Script()
            .Tool("get_brush_tip_maker", seconds: 0.3)
            .Tool("set_brush_tip_maker", new JsonObject { ["rows"] = new JsonArray([.. Snowflake.Select(r => (JsonNode?)r)]), ["name"] = "Snowflake" }, seconds: 0.5)
            .Text("Done. I drew a 15×15 snowflake with six arms and faint tips, so it looks soft when the Pencil uses transparency. Press **Undo** to get the leaf back.")
            .Done(0.018, 14200));
        var input = ShotKit.Get<Control>(panel, "_imageInput");
        var box = (TextBox)input.GetType().GetProperty("Input")!.GetValue(input)!;
        box.Text = "Make a small snowflake with soft tips";
        box.CaretIndex = box.Text.Length;
        ShotKit.Call(panel, "Send");
        var sw = Stopwatch.StartNew();
        while (session.Busy && sw.ElapsedMilliseconds < 10000) k.Settle(50);
        k.Settle(400);
        var messages = ShotKit.Get<StackPanel>(panel, "_messages");
        if (messages.Children.OfType<TextBlock>().LastOrDefault() is { } end) end.Text = "$0.018 · 14.2s";
        k.Settle(300);

        var inputArea = (StackPanel)input.Parent!;
        var attachRow = ((Panel)inputArea.Children[2]).Children[1];
        var scroll = ShotKit.Get<Control>(panel, "_scroll");
        var canvas = ShotKit.Get<Control>(tip, "_canvas");
        k.Save(maker, "screen-brush-tip-maker-2", marks:
        [
            Union(maker, scroll, input),
            attachRow,
            canvas,
        ], firstNumber: 9);
    }
}
