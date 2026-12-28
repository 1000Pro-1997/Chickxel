using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Chickxel.App;
using Chickxel.App.Ai;

namespace GuideShots;

/// <summary>
/// 3D 모델 AI(model-import-ai): '3D 모델' 작업 화면 탭에 AI 칸을 열고 대본 세션(CLI 없음)으로 "빨간 지붕의 작은 집"을 부탁하면 AI가 진짜 도구
/// (set_model_maker_model · get_model_maker_state — 그림을 돌려주는 render_model_maker_preview는 비동기라 대본 세션이 부르지 못함)로 모델을 만들어 불러온 모습,
/// 그리고 창으로 뗀 3D 모델의 "AI" 단추.
/// </summary>
internal static class ModelAiShots
{
    /// <summary>① AI 칸 ② 위 막대 AI 단추(파랑) ③ AI가 만들어 불러온 모델(요약에 파일 이름), 창으로 뗀 모습: ④ 모델 열기… 줄 오른쪽 AI 단추.</summary>
    [Shot("model-import-ai")]
    public static void ModelAi(ShotKit k)
    {
        var main = k.Main();
        ShotKit.Call(main, "OpenModelWindow", (bool?)true);
        k.Settle(800);
        var workspaceType = typeof(MainForm).GetNestedType("Workspace", System.Reflection.BindingFlags.NonPublic)!;
        var dlg = (ModelImportDialog?)ShotKit.Call(main, "WorkspaceTool", Enum.Parse(workspaceType, "ModelImport"))
            ?? throw new InvalidOperationException("3D model tab not opened");

        Ui.Wait((Task<McpServer?>)ShotKit.Call(main, "EnsureAiServerAsync", (Window)main)!);
        var mcp = ShotKit.Get<McpServer>(main, "_mcp");
        ShotKit.Set(main, "_closeConfirmed", true);
        var toggle = ShotKit.Get<ToggleButton>(dlg, "_aiToggle");
        var panelType = typeof(ModelImportDialog).Assembly.GetType("Chickxel.App.Ai.ToolAiPanel")!;
        Func<Chickxel.Core.Model.PixelImage?> none = () => null;
        var panel = (Control)panelType.GetMethod("ForModelMaker")!.Invoke(null,
            [mcp, App.Settings, (Action<AiProvider>)(_ => { }), (Action)(() => toggle.IsChecked = false), none, none])!;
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
        ShotKit.Set(dlg, "_aiPanel", panel);
        ShotKit.Get<Decorator>(dlg, "_aiColumn").Child = panel;
        toggle.IsChecked = true;
        k.Settle(800);

        session.Next.Enqueue(new Script()
            .Tool("set_model_maker_model", new JsonObject
            {
                ["name"] = "Small house",
                ["obj"] = HouseObj(),
                ["materials"] = new JsonObject
                {
                    ["wall"] = "#F2E6CF", ["roof"] = "#C8382E", ["door"] = "#7A4A26", ["window"] = "#5BA8D8", ["chimney"] = "#8C8C8C",
                },
            }, seconds: 1.2)
            .Tool("get_model_maker_state", seconds: 0.3)
            .Text("Done. The house has cream walls, a red gabled roof, a brown door with a window on each side and a gray chimney on the back slope. Want a fence or a different roof color?")
            .Done(0.052, 31400));
        var input = ShotKit.Get<Control>(panel, "_imageInput");
        var box = (TextBox)input.GetType().GetProperty("Input")!.GetValue(input)!;
        box.Text = "A small house with a red roof and a chimney";
        box.CaretIndex = box.Text.Length;
        ShotKit.Call(panel, "Send");
        var sw = Stopwatch.StartNew();
        while (session.Busy && sw.ElapsedMilliseconds < 15000) k.Settle(50);
        ShotKit.Pump(1500);
        var messages = ShotKit.Get<StackPanel>(panel, "_messages");
        if (messages.Children.OfType<TextBlock>().LastOrDefault() is { } end) end.Text = "$0.052 · 31.4s";
        k.Settle(400);
        var column = ShotKit.Get<Control>(dlg, "_aiColumn");
        k.Save(main, "model-import-ai", marks:
        [
            ShotKit.Bounds(column, main).Inflate(-2),
            ShotKit.Bounds(ShotKit.Get<Control>(main, "AiButton"), main).Inflate(2),
            ShotKit.Bounds(ShotKit.Get<Control>(dlg, "_summary"), main).Inflate(new Thickness(14, 3, 3, 3)),
        ]);

        ShotKit.Call(dlg, "PopOut");
        k.Settle(1200);
        var row = (Control)toggle.Parent!;
        var area = ShotKit.Bounds(row, dlg).Inflate(new Thickness(16, 24, 16, 16));
        k.Save(dlg, "model-import-ai-2", crop: area, marks: [ShotKit.Bounds(toggle, dlg).Inflate(2)], firstNumber: 4);
    }

    /// <summary>집 OBJ: 벽 상자, 박공 지붕(각기둥), 앞 문·창문 둘, 굴뚝 — 모두 닫힌 덩어리, 바깥에서 반시계.</summary>
    private static string HouseObj()
    {
        var sb = new StringBuilder("# small house\n");
        int n = 0;
        string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        void V(float x, float y, float z) => sb.Append($"v {F(x)} {F(y)} {F(z)}\n");
        void Face(params int[] i) => sb.Append("f ").Append(string.Join(' ', i.Select(j => n + j))).Append('\n');
        void Box(string part, string mtl, float x0, float y0, float z0, float x1, float y1, float z1)
        {
            sb.Append($"o {part}\nusemtl {mtl}\n");
            V(x0, y0, z0); V(x1, y0, z0); V(x1, y1, z0); V(x0, y1, z0);
            V(x0, y0, z1); V(x1, y0, z1); V(x1, y1, z1); V(x0, y1, z1);
            Face(5, 6, 7, 8); Face(2, 1, 4, 3); Face(6, 2, 3, 7); Face(1, 5, 8, 4); Face(8, 7, 3, 4); Face(1, 2, 6, 5);
            n += 8;
        }
        Box("walls", "wall", -0.6f, 0, -0.45f, 0.6f, 0.7f, 0.45f);
        Box("door", "door", -0.12f, 0, 0.45f, 0.12f, 0.42f, 0.47f);
        Box("window_left", "window", -0.45f, 0.25f, 0.45f, -0.25f, 0.45f, 0.47f);
        Box("window_right", "window", 0.25f, 0.25f, 0.45f, 0.45f, 0.45f, 0.47f);
        Box("chimney", "chimney", 0.25f, 0.8f, -0.32f, 0.4f, 1.2f, -0.17f);
        sb.Append("o roof\nusemtl roof\n");
        V(-0.65f, 0.7f, 0.5f); V(0.65f, 0.7f, 0.5f); V(-0.65f, 1.1f, 0); V(0.65f, 1.1f, 0); V(-0.65f, 0.7f, -0.5f); V(0.65f, 0.7f, -0.5f);
        Face(1, 2, 4, 3); Face(6, 5, 3, 4); Face(1, 5, 6, 2); Face(2, 6, 4); Face(1, 3, 5);
        return sb.ToString();
    }
}
