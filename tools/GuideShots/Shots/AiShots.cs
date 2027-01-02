using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Chickxel.App;
using Chickxel.App.Ai;
using Chickxel.App.Localization;
using Chickxel.Core.AiDraw;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using static GuideShots.AiChat;

namespace GuideShots;

/// <summary>
/// AI 채팅 장(ai-*) 그림. 쪽마다 번호는 그 쪽의 그림 전체에 이어 붙는다(가이드 글의 ①②…와 같은 순서).
/// </summary>
internal static class AiShots
{
    // ───────────── 예시 대화 ─────────────

    private static Script OutlineScript() => new Script()
        .Think(420)
        .Tool("get_document")
        .Tool("add_effect", new JsonObject { ["type"] = "outline", ["settings"] = new JsonObject { ["color"] = "#FFFFFF", ["thickness"] = 1 } })
        .Text("I added an **Outline** effect (1px, white) to the character layer. It's an effect, so the pixels stay untouched — you can tweak or turn it off any time in the Effects window or the timeline.")
        .Done(0.031, 12400);

    private const string OutlineAsk = "Add a 1px white outline to the character";

    private const string SampleName = "wolf-adventurer.png";

    private static string Sample(ShotKit k) => k.CopySample(SampleName);

    /// <summary>합친 그림의 메인 창 제목(실제 제목 끝의 폴더 경로는 넣지 않음).</summary>
    private const string MainTitle = SampleName + " — Chickxel";

    /// <summary>합친 그림에서 채팅 창을 놓는 자리(메인 창 1280 너비, 채팅 창 430 너비).</summary>
    private static readonly Point ChatAt = new(1280 - 430 - 18, 120);

    /// <summary>늑대귀 모험가를 열고 Claude 탭에서 "흰 외곽선" 차례 하나를 끝낸 채팅.</summary>
    private static AiChat OutlineChat(ShotKit k, int mainWidth = 1600, int mainHeight = 900, int chatWidth = 470, int chatHeight = 720)
    {
        var main = k.Main(Sample(k), width: mainWidth, height: mainHeight);
        var chat = AiChat.Open(k, main, Claude, chatWidth, chatHeight);
        chat.Send(Claude, OutlineAsk, OutlineScript());
        FinishTimeline(k, main);
        return chat;
    }

    /// <summary>지팡이 그리기(새 레이어 + 선·타원 — 여러 그리기 도구).</summary>
    private static Script StaffScript() => new Script()
        .Think(610)
        .Tool("get_image", seconds: 3)
        .Tool("add_layer", new JsonObject { ["name"] = "Staff" })
        .Tool("draw_shape", new JsonObject { ["shape"] = "line", ["x1"] = 45, ["y1"] = 30, ["x2"] = 45, ["y2"] = 95, ["color"] = "#7A4A24" })
        .Tool("draw_shape", new JsonObject { ["shape"] = "line", ["x1"] = 46, ["y1"] = 31, ["x2"] = 46, ["y2"] = 95, ["color"] = "#5A3418" })
        .Tool("draw_shape", new JsonObject { ["shape"] = "ellipse", ["x1"] = 43, ["y1"] = 25, ["x2"] = 48, ["y2"] = 30, ["color"] = "#4FC3F7", ["filled"] = true })
        .Tool("set_pixels", new JsonObject { ["pixels"] = new JsonArray(new JsonObject { ["x"] = 44, ["y"] = 26, ["color"] = "#E1F5FE" }) })
        .Text("I made a new **Staff** layer on the right and drew a wooden shaft (two browns) with a blue gem on top. The character layer itself is untouched.")
        .Done(0.058, 21800);

    // ───────────── 찾기 ─────────────

    private static TextBlock ToolLine(AiChat chat, string provider, string tool)
        => ToolLines(chat, provider, tool).First();

    private static IEnumerable<TextBlock> ToolLines(AiChat chat, string provider, string tool)
        => ShotKit.All<TextBlock>(chat.Messages(provider)).Where(t => t.Text?.StartsWith("• " + tool, StringComparison.Ordinal) == true);

    private static Button StepButton(AiChat chat, string provider, int index = -1)
    {
        var steps = chat.Field<IList>(provider, "_steps");
        return ShotKit.Get<Button>(steps[index < 0 ? steps.Count + index : index]!, "Button");
    }

    private static object LastTurn(AiChat chat, string provider)
    {
        var turns = chat.Field<IList>(provider, "_userTurns");
        return turns[turns.Count - 1]!;
    }

    /// <summary>마지막 사용자 메시지 아래 연필·휴지통 단추 줄.</summary>
    private static Panel LastActions(AiChat chat, string provider) => ShotKit.Get<Panel>(LastTurn(chat, provider), "Actions");

    /// <summary>마지막 사용자 메시지 줄(말풍선 + 단추 줄).</summary>
    private static Panel LastUserRow(AiChat chat, string provider) => ShotKit.Get<Panel>(LastTurn(chat, provider), "Row");

    /// <summary>마지막 사용자 메시지 말풍선.</summary>
    private static Control LastBubble(AiChat chat, string provider) => LastUserRow(chat, provider).Children[0];

    private static Control LastMessage(AiChat chat, string provider) => chat.Messages(provider).Children[^1];

    /// <summary>차례 끝 줄(비용 · 걸린 시간, 또는 시간만).</summary>
    private static TextBlock CostLine(AiChat chat, string provider)
        => ShotKit.All<TextBlock>(chat.Messages(provider)).Last(t => t.Text is { } s && Regex.IsMatch(s, @"^(\$[\d.]+ · )?[\d.]+s$"));

    /// <summary>보이는 단추 중 글이 <paramref name="text"/>인 것.</summary>
    private static Button VisibleButton(Visual root, string text)
        => ShotKit.All<Button>(root).First(b => b.IsEffectivelyVisible && ShotKit.All<TextBlock>(b).Any(t => t.Text == text));

    private static void Raise(Button b) => b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

    /// <summary>오른쪽 칸(도움말·그리기 설정)의 여닫는 움직임을 끝까지 진행한다(화면 없는 실행에서는 움직임 타이머가 늦게 돌 수 있음).</summary>
    private static void FinishPanel(ShotKit k, ChatWindow w)
    {
        k.Settle(300);
        for (int i = 0; i < 20 && ShotKit.Get<Avalonia.Threading.DispatcherTimer>(w, "_helpTimer").IsEnabled; i++)
        {
            ShotKit.Call(w, "StepHelp");
            k.Settle(50);
        }
        k.Settle(400);
    }

    /// <summary>컨트롤 여러 개를 담는 창 좌표 사각형(+<paramref name="pad"/>).</summary>
    private static Rect Union(Visual top, double pad, params Control[] controls)
        => controls.Select(c => ShotKit.Bounds(c, top)).Aggregate((a, b) => a.Union(b)).Inflate(pad);

    /// <summary>팝업(메뉴·목록·풍선) 안 컨트롤의 <paramref name="top"/> 창 좌표 사각형.</summary>
    private static Rect PopupRect(Control c, Window top)
    {
        var host = TopLevel.GetTopLevel(c)!;
        var r = ShotKit.Bounds(c, host);
        var impl = host.PlatformImpl!;
        var pos = (PixelPoint)impl.GetType().GetProperty("Position", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(impl)!;
        var d = pos - top.Position;
        return r.Translate(new Vector(d.X, d.Y));
    }

    /// <summary>지금 열린 팝업(풍선·플라이아웃 — 촬영 도구가 열린 순서로 적어 둔 것).</summary>
    private static List<Popup> OpenPopups()
        => ((List<Popup>)typeof(ShotKit).GetField("s_popups", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!).Where(p => p.IsOpen).ToList();

    /// <summary>
    /// 풍선 도움말을 연 채로 둔다(마우스를 올린 모습). 화면 없는 실행에는 마우스 자리가 없어 풍선이 엉뚱한 곳에 뜨므로
    /// 이 그림에서만 풍선 자리를 컨트롤 옆(<paramref name="placement"/>)으로 정한다.
    /// </summary>
    private static void OpenTip(ShotKit k, Control c, PlacementMode placement, double dx = 0)
    {
        ToolTip.SetPlacement(c, placement);
        ToolTip.SetHorizontalOffset(c, dx);
        // 기본 세로 간격(마우스 아래로 띄우는 값)을 없애 풍선이 컨트롤에 겹치지 않게 한다.
        ToolTip.SetVerticalOffset(c, placement is PlacementMode.Top ? -4 : 4);
        ToolTip.SetIsOpen(c, true);
        k.Settle(500);
    }

    /// <summary>열린 풍선 도움말의 <paramref name="top"/> 창 좌표 사각형.</summary>
    private static Rect TipRect(Control c, Window top)
    {
        if (ToolTip.GetTip(c) is Control tip && TopLevel.GetTopLevel(tip) is not null)
            return PopupRect(tip.FindAncestorOfType<ToolTip>() ?? tip, top);
        // 글 풍선: 마지막으로 열린 팝업(ToolTip이 글을 감쌈).
        var popup = OpenPopups().LastOrDefault() ?? throw new InvalidOperationException("tooltip did not open");
        return PopupRect((Control)popup.Child!, top);
    }

    /// <summary>
    /// 번호 동그라미(테두리 왼쪽 위 모서리)가 표시한 것을 가리지 않게 테두리를 왼쪽(<paramref name="left"/>)·위(<paramref name="up"/>)로 늘린 사각형.
    /// 글줄·작은 아이콘처럼 모서리 바로 안에 내용이 있는 것에 쓴다.
    /// </summary>
    private static Rect Room(Control c, Visual top, double left = 0, double up = 14) => Room(ShotKit.Bounds(c, top), left, up);

    private static Rect Room(Rect r, double left = 0, double up = 14) => new(r.X - left, r.Y - up, r.Width + left, r.Height + up);

    /// <summary>타임라인 행·열 움직임(레이어·효과 줄이 생기며 늘어남)을 끝까지 진행한다(화면 없는 실행에서는 움직임 타이머가 늦게 돌 수 있음).</summary>
    private static void FinishTimeline(ShotKit k, MainForm m)
    {
        var grid = TimelineGrid(m);
        var timer = ShotKit.Get<Avalonia.Threading.DispatcherTimer>(grid, "_animTimer");
        for (int i = 0; i < 40 && timer.IsEnabled; i++)
        {
            ShotKit.Call(grid, "OnAnimTick", null, EventArgs.Empty);
            k.Settle(20);
        }
        k.Settle(100);
    }

    /// <summary>
    /// 대화 칸 왼쪽을 <see cref="Gutter"/>만큼 더 띄운다(이 그림에서만): 위아래로 붙은 글줄 여러 개에 번호를 달 때 번호가 그 왼쪽 빈자리에 오게.
    /// </summary>
    private static void WidenGutter(ShotKit k, AiChat chat, string provider)
    {
        var messages = chat.Messages(provider);
        var m = messages.Margin;
        messages.Margin = new Thickness(m.Left + Gutter, m.Top, m.Right, m.Bottom);
        k.Settle(300);
    }

    private const double Gutter = 24;

    /// <summary>예시 그림(49×98 늑대귀 모험가)을 열린 문서에서 읽는다.</summary>
    private static PixelImage Wolf(AiChat chat) => chat.Project.Flatten(0);

    // ── 메인 창(캔버스·타임라인) 자리

    /// <summary>캔버스에 보이는 그림 전체의 메인 창 좌표 사각형.</summary>
    private static Rect ImageRect(MainForm m)
    {
        var c = ShotKit.Get<PixelCanvas>(m, "_canvas");
        var off = ShotKit.Get<System.Drawing.Point>(c, "_offset");
        var p = ShotKit.Get<EditorContext>(m, "_ctx").Project!;
        var local = new Rect(off.X, off.Y, p.Width * c.Zoom, p.Height * c.Zoom);
        var at = c.TranslatePoint(local.Position, m) ?? throw new InvalidOperationException("canvas not attached");
        return new Rect(at, local.Size);
    }

    private static Control TimelineGrid(MainForm m) => ShotKit.Get<Control>(ShotKit.Get<Control>(m, "_timeline"), "_grid");

    /// <summary>타임라인 격자 좌표 사각형을 메인 창 좌표로.</summary>
    private static Rect GridRect(MainForm m, Rect r)
    {
        var at = TimelineGrid(m).TranslatePoint(r.Position, m) ?? throw new InvalidOperationException("timeline not attached");
        return new Rect(at, r.Size);
    }

    private static int LayerY(MainForm m, int layer) => (int)ShotKit.Call(TimelineGrid(m), "LayerY", layer)!;

    /// <summary>타임라인 레이어 이름 칸의 자물쇠 아이콘 자리.</summary>
    private static Rect LockRect(MainForm m, int layer) => GridRect(m, new Rect(24, LayerY(m, layer), 22, 36));

    /// <summary>타임라인 레이어 이름 칸 전체(눈·자물쇠·이름).</summary>
    private static Rect LayerNameRect(MainForm m, int layer) => GridRect(m, new Rect(1, LayerY(m, layer), 268, 36));

    // ───────────── 무엇을 할 수 있나요 · 채팅 창 열기 ─────────────

    [Shot("ai-overview")]
    public static void Overview(ShotKit k)
    {
        var chat = OutlineChat(k, 1280, 780, 430, 640);
        chat.Main.Title = MainTitle;
        // ① 말로 한 부탁 ② 그 부탁으로 바뀐 캔버스 ③ AI·모델 고르기 단추.
        Composite(k, "ai-overview", chat.Main, [(chat.Window, ChatAt)],
            [LastBubble(chat, Claude), ImageRect(chat.Main), ShotKit.Get<Control>(chat.Window, "_picker")]);
    }

    [Shot("ai-open")]
    public static void OpenChat(ShotKit k)
    {
        var main = k.Main(Sample(k), width: 1600, height: 720);
        var button = ShotKit.All<Button>(main).First(b => ToolTip.GetTip(b)?.ToString()?.StartsWith(MainStrings.Menu_Ai_ToggleChat_226, StringComparison.Ordinal) == true);
        var aiMenu = ShotKit.All<MenuItem>(main).First(m => m.Header?.ToString()?.Replace("_", "").StartsWith("AI", StringComparison.Ordinal) == true);
        k.Click(aiMenu, settleMs: 500);
        var item = aiMenu.Items.OfType<MenuItem>().First(m => m.Header is Grid g
            && g.Children.OfType<TextBlock>().Any(t => t.Text?.StartsWith(MainStrings.Menu_Ai_ToggleChat_226, StringComparison.Ordinal) == true));
        var itemRect = PopupRect(item, main);
        k.Save(main, crop: new Rect(0, 0, 1600, Math.Max(itemRect.Bottom + 80, 140)), marks: [button, aiMenu, itemRect]);
    }

    // ───────────── 설치와 로그인 ─────────────

    [Shot("ai-setup")]
    public static void Setup(ShotKit k)
    {
        var main = k.Main(Sample(k));
        var chat = AiChat.Open(k, main, Claude, 760, 640);
        var w = chat.Window;

        // ⑫ 로그인한 계정(머리줄 — 넓은 창이라 다 보임).
        var status = ShotKit.Get<TextBlock>(w, "_status");
        // 글이 창 왼쪽 끝에 붙어 있어 번호가 글을 가리지 않게 이 그림에서만 왼쪽을 띄운다.
        var margin = status.Margin;
        status.Margin = new Thickness(30, 0, 4, 0);
        k.Settle(200);
        var account = new Rect(ShotKit.Bounds(status, w).Position, new Size(status.DesiredSize.Width, status.Bounds.Height));
        var header = Union(w, 6, status, ShotKit.Get<Control>(w, "_help"));
        k.Save(w, "ai-setup-5", crop: new Rect(0, header.Y, header.Right, header.Height), marks: [Room(account, left: 16, up: 0)], firstNumber: 12);
        status.Margin = margin;
        w.Width = 520;
        k.Settle(300);

        // ①~④ CLI를 못 찾은 화면(Claude 연결의 설치 안내를 몸통에).
        chat.ShowSetup(Claude, "ShowNoCli");
        var install = VisibleButton(w, UiStrings.S_ChatWindow_ShowNoCli_ED06427F94);
        var copy = VisibleButton(w, UiStrings.S_ChatWindow_CommandBox_05C2558491);
        var pathTitle = (Control)ShotKit.FindText(w, string.Format(CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowNoCli_09620464D8, AiProvider.Claude.Command));
        var apply = VisibleButton(w, UiStrings.S_ChatWindow_ShowNoCli_306897216F);
        var recheck = VisibleButton(w, UiStrings.S_ChatWindow_ShowNoCli_2736EF27CC);
        k.Save(w, marks: [install, copy, Union(w, 2, pathTitle, apply), recheck]);

        // ⑤⑥ 설치 단추를 누르면 실행할 명령을 묻는 창(가이드는 Windows 기준이라 Windows 명령으로 보인다).
        var macSteps = UiStrings.S_AiInstaller_Preview_91DCED206B;
        var windowsSteps = UiStrings.S_AiInstaller_Preview_A6B5B3079B;
        k.Dialog(() => ShotKit.Call(chat.Link(Claude), "StartInstall"), d =>
        {
            var message = ShotKit.All<TextBlock>(d).First(t => t.Text?.Contains(macSteps, StringComparison.Ordinal) == true
                || t.Text?.Contains(windowsSteps, StringComparison.Ordinal) == true);
            message.Text = message.Text!.Replace(macSteps, windowsSteps, StringComparison.Ordinal);
            ShotKit.Pump(300);
            var ok = ShotKit.All<Button>(d).FirstOrDefault(b => b.IsDefault && b.IsEffectivelyVisible) ?? VisibleButton(d, "OK");
            k.Save(d, "ai-setup-2", marks: [Room(message, d, left: 14, up: 0), ok], firstNumber: 5);
        });

        // ⑦~⑨ 첫 사용 때 먼저 뜨는 AI 상태 창(예시 결과: Claude Code 준비됨, Codex CLI 설치 안 됨).
        StatusDialog(k, main, chat.Mcp, "ai-setup-3", "ai-setup-8", firstNumber: 7);

        // ⑩⑪ 설치는 됐지만 로그인 전(Codex).
        chat.Show(Codex);
        chat.ShowSetup(Codex, "ShowLogin", AiProvider.Codex.Command, new AuthStatus(false, null, null, null, null));
        var login = VisibleButton(w, string.Format(CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowLogin_86A2C2515E, AiProvider.Codex.Name));
        var terminal = VisibleButton(w, UiStrings.S_ChatWindow_ShowLogin_F93C9FEC46);
        k.Save(w, "ai-setup-4", crop: new Rect(0, 0, 520, 200), marks: [login, terminal], firstNumber: 10);

        // ⑬~⑮ 같은 로그인 화면 아래 "API 키로 쓰기" 묶음: 키 칸 · 저장하고 연결 · 키 받는 곳 열기.
        var keyBox = ShotKit.All<TextBox>(w).First(t => t.IsEffectivelyVisible && t.Watermark == UiStrings.AiKey_Watermark);
        var keyGroup = keyBox.GetVisualAncestors().OfType<GroupBox>().First();
        k.Save(w, "ai-setup-6", crop: Union(w, 8, keyGroup).Intersect(new Rect(w.Bounds.Size)),
            marks: [keyBox, VisibleButton(keyGroup, UiStrings.AiKey_Connect), VisibleButton(keyGroup, UiStrings.AiKey_GetKey)], firstNumber: 13);

        // ⑯~⑱ API AI(베타) 연결 화면 — Ollama: 주소 칸과 저장하고 연결 · Ollama 받기 · 모델 받기 명령.
        chat.Show(ApiProvider.Ollama.Id);
        chat.ShowSetup(ApiProvider.Ollama.Id, "ShowLogin", "", new AuthStatus(false, null, null, null, null));
        var url = ShotKit.All<TextBox>(w).First(t => t.IsEffectivelyVisible && t.Watermark?.StartsWith("http", StringComparison.Ordinal) == true);
        var urlGroup = url.GetVisualAncestors().OfType<GroupBox>().First();
        var connect = VisibleButton(urlGroup, UiStrings.AiKey_Connect);
        var download = VisibleButton(urlGroup, UiStrings.AiKey_OllamaDownload);
        var pull = ShotKit.FindText(urlGroup, "ollama pull qwen3").GetVisualAncestors().OfType<GroupBox>().First();
        var recheckApi = VisibleButton(w, UiStrings.S_ChatWindow_ShowLogin_E9BFEE873E);
        k.Save(w, "ai-setup-7", crop: new Rect(0, 0, w.Bounds.Width, Math.Min(w.Bounds.Height, ShotKit.Bounds(recheckApi, w).Bottom + 12)),
            marks: [Union(w, 2, url, connect), download, pull], firstNumber: 16);

        // ⑲ Antigravity CLI(베타)를 못 찾은 화면: 공식 설치 명령 둘(Windows·macOS·Linux).
        const string antigravity = "antigravity";
        chat.Show(antigravity);
        chat.ShowSetup(antigravity, "ShowNoCli");
        var agyCommands = ShotKit.All<TextBlock>(w).Where(t => t.IsEffectivelyVisible && t.Text is { } s
            && (s.Contains("antigravity.google/cli/install.ps1", StringComparison.Ordinal) || s.Contains("antigravity.google/cli/install.sh", StringComparison.Ordinal)))
            .Select(t => t.GetVisualAncestors().OfType<GroupBox>().First()).ToArray();
        var agyRecheck = VisibleButton(w, UiStrings.S_ChatWindow_ShowNoCli_2736EF27CC);
        k.Save(w, "ai-setup-9", crop: new Rect(0, 0, w.Bounds.Width, Math.Min(w.Bounds.Height, ShotKit.Bounds(agyRecheck, w).Bottom + 12)),
            marks: [Union(w, 2, agyCommands)], firstNumber: 19);

        // ⑳ 설치는 됐지만 로그인 전(Antigravity): 터미널에서 로그인만 있고 API 키 묶음은 없다.
        chat.ShowSetup(antigravity, "ShowLogin", AiProvider.Antigravity.Command, new AuthStatus(false, null, null, null, null));
        var agyTerminal = VisibleButton(w, UiStrings.S_ChatWindow_ShowLogin_F93C9FEC46);
        k.Save(w, "ai-setup-10", crop: new Rect(0, 0, w.Bounds.Width, ShotKit.Bounds(agyTerminal, w).Bottom + 12), marks: [agyTerminal], firstNumber: 20);
    }

    /// <summary>AI 상태 창을 점검(CLI 실행) 없이 예시 결과로 채워 찍는다.</summary>
    private static void StatusDialog(ShotKit k, MainForm main, McpServer mcp, string name, string secondName, int firstNumber)
    {
        var asm = typeof(ChatWindow).Assembly;
        var dlgType = asm.GetType("Chickxel.App.Ai.AiStatusDialog")!;
        var levelType = asm.GetType("Chickxel.App.Ai.AiHealthLevel")!;
        var healthType = asm.GetType("Chickxel.App.Ai.AiProviderHealth")!;
        object Level(string n) => Enum.Parse(levelType, n);
        var dlg = (DialogBase)Activator.CreateInstance(dlgType, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, [mcp, App.Settings, true], null)!;
        ShotKit.Set(dlg, "_checking", true);
        k.Dialog(() => dlg.ShowDialog(main), w =>
        {
            ShotKit.Call(dlg, "SetStatus", ShotKit.Get<Control>(dlg, "_serverIcon"), ShotKit.Get<TextBlock>(dlg, "_serverText"), Level("Ok"),
                UiStrings.AiStatus_McpServerReady.Replace("{tools}", mcp.Tools.ListTools().Count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal));
            var cards = ShotKit.Get<IDictionary>(dlg, "_cards");
            var claude = Activator.CreateInstance(healthType, AiProvider.Claude, @"%USERPROFILE%\.local\bin\claude.exe", "2.1.4 (Claude Code)", null,
                new AuthStatus(true, "you@example.com", "max", null, null), Level("Ok"), null)!;
            var codex = Activator.CreateInstance(healthType, AiProvider.Codex, null, null, null, null, Level("Warning"), null)!;
            ShotKit.Call(cards["claude"]!, "Apply", claude);
            // CLI 줄은 이 컴퓨터의 PATH를 읽으므로(사용자 경로가 보임) 보통 모습(PATH와 같은 실행 파일)으로 맞춘다.
            ShotKit.Call(dlg, "SetStatus", ShotKit.Get<Control>(cards["claude"]!, "_cliIcon"), ShotKit.Get<TextBlock>(cards["claude"]!, "_cliText"), Level("Ok"),
                UiStrings.AiStatus_VersionPath.Replace("{version}", "2.1.4 (Claude Code)", StringComparison.Ordinal).Replace("{path}", @"%USERPROFILE%\.local\bin\claude.exe", StringComparison.Ordinal));
            ShotKit.Call(cards["codex"]!, "Apply", codex);
            // Gemini CLI(베타): 설치되어 Gemini API 키로 인증됨(로그아웃 단추 없음).
            var gemini = Activator.CreateInstance(healthType, AiProvider.Gemini, @"%APPDATA%\npm\gemini.cmd", "0.9.0", null,
                new AuthStatus(true, null, null, UiStrings.Gemini_Auth_ApiKey, null), Level("Ok"), null)!;
            ShotKit.Call(cards["gemini"]!, "Apply", gemini);
            ShotKit.Call(dlg, "SetStatus", ShotKit.Get<Control>(cards["gemini"]!, "_cliIcon"), ShotKit.Get<TextBlock>(cards["gemini"]!, "_cliText"), Level("Ok"),
                UiStrings.AiStatus_VersionPath.Replace("{version}", "0.9.0", StringComparison.Ordinal).Replace("{path}", @"%APPDATA%\npm\gemini.cmd", StringComparison.Ordinal));
            // Antigravity CLI(베타): 공식 설치 스크립트가 넣은 곳에 설치되어 Google 계정으로 로그인됨(예시 계정).
            const string agyPath = @"%LOCALAPPDATA%\agy\bin\agy.exe", agyVersion = "1.0.3";
            var antigravity = Activator.CreateInstance(healthType, AiProvider.Antigravity, agyPath, agyVersion, null,
                new AuthStatus(true, "you@example.com", null, UiStrings.Antigravity_Auth_Google, null), Level("Ok"), null)!;
            ShotKit.Call(cards["antigravity"]!, "Apply", antigravity);
            ShotKit.Call(dlg, "SetStatus", ShotKit.Get<Control>(cards["antigravity"]!, "_cliIcon"), ShotKit.Get<TextBlock>(cards["antigravity"]!, "_cliText"), Level("Ok"),
                UiStrings.AiStatus_VersionPath.Replace("{version}", agyVersion, StringComparison.Ordinal).Replace("{path}", agyPath, StringComparison.Ordinal));
            ShotKit.Get<ProgressBar>(dlg, "_progress").IsVisible = false;
            ShotKit.Get<TextBlock>(dlg, "_message").Text = UiStrings.AiStatus_CheckComplete;
            ShotKit.Get<Button>(dlg, "_recheck").IsEnabled = true;
            ShotKit.Get<Button>(dlg, "OkButton").IsEnabled = true;
            ShotKit.Pump(400);
            TextBlock Line(string part) => ShotKit.All<TextBlock>(w).First(t => t.IsEffectivelyVisible && t.Text?.Contains(part, StringComparison.Ordinal) == true);
            // 줄 앞의 상태 아이콘까지 담는다(번호가 글을 가리지 않게). Claude Code: 실행·버전 · 로그인 · 실제 CLI 연결.
            var claudeRows = Room(Union(w, 2, Line("2.1.4"), Line(UiStrings.AiStatus_McpConnected)), left: 22, up: 0);
            var codexRow = Room(Line(AiProvider.Codex.ProductName + " was not found"), w, left: 22, up: 0);
            k.Save(w, name, marks: [claudeRows, codexRow, ShotKit.Get<Button>(dlg, "OkButton")], firstNumber: firstNumber);

            // 카드 목록만 스크롤된다: 끝까지 내리면 Antigravity CLI 카드와 API 연결(베타) 묶음(키 상태와 키 지우기).
            var apiGroup = ShotKit.FindText(w, UiStrings.AiKey_StatusGroup).GetVisualAncestors().OfType<GroupBox>().First();
            var scroll = apiGroup.GetVisualAncestors().OfType<ScrollViewer>().First();
            // Antigravity CLI 카드의 제목이 맨 위에 오게 내린다(끝까지 내리면 제목이 가려짐).
            var agyCard = Line(agyVersion).GetVisualAncestors().OfType<GroupBox>().First();
            var agyTop = agyCard.TranslatePoint(new Point(0, 0), (Visual)scroll.Content!)!.Value.Y;
            scroll.Offset = new Vector(0, Math.Min(agyTop - 2, scroll.Extent.Height - scroll.Viewport.Height));
            ShotKit.Pump(400);
            var agyRows = Room(Union(w, 2, Line(agyVersion), Line("you@example.com · " + UiStrings.Antigravity_Auth_Google)), left: 22, up: 0);
            var apiVisible = ShotKit.Bounds(apiGroup, w).Intersect(ShotKit.Bounds(scroll, w));
            k.Save(w, secondName, marks: [agyRows, apiVisible], firstNumber: firstNumber + 3);
        });
    }

    // ───────────── AI 고르기 · 대화하기 · 지난 대화 · 도움말 ─────────────

    [Shot("ai-tabs")]
    public static void Tabs(ShotKit k)
    {
        var chat = OutlineChat(k, chatWidth: 520, chatHeight: 640);
        // 대화는 하나: Codex에 일을 맡겨 둔 채(도는 중) AI를 Claude로 바꿔 또 보내 본다 — 보낸 글은 입력란 위 대기 줄에 들어간다.
        chat.Send(Codex, "Draw 4 walking frames", new Script().Think(800).Writing("draw_pixels", 2600).Pause());
        chat.Show(Claude);
        var tab = chat.Tab(Claude);
        chat.Input(Claude).Text = "";
        ShotKit.Call(tab, "Prefill", "Make the hair a bit brighter");
        k.Settle(100);
        ShotKit.Call(tab, "Send");
        k.Settle(400);
        var picker = ShotKit.Get<Control>(chat.Window, "_picker");
        WidenGutter(k, chat, Claude);
        var pending = chat.Field<Control>(Claude, "_pending");
        // ④ AI·모델 고르기 칸을 펼쳐 둔다(왼쪽 AI 목록, 오른쪽 고른 AI의 모델).
        ShotKit.Call(picker, "Open");
        k.Settle(500);
        var flyout = ShotKit.Get<Flyout>(picker, "_flyout");
        var listRect = PopupRect((Control)flyout.Content!, chat.Window);
        k.Save(chat.Window, marks: [ShotKit.Bounds(picker, chat.Window).Union(listRect), Room(pending, chat.Window)], firstNumber: 4);
        flyout.Hide();
        k.Settle(200);
    }

    [Shot("ai-chat")]
    public static void Chat(ShotKit k)
    {
        var chat = OutlineChat(k, chatWidth: 520, chatHeight: 720);
        var w = chat.Window;
        var tab = chat.Tab(Claude);
        // 다음 메시지: 그림 칩 + 글을 입력란에 넣어 둔 상태.
        var head = Wolf(chat).Crop(new System.Drawing.Rectangle(0, 0, 49, 46));
        ShotKit.Call(tab, "AttachImage", head, true);
        ShotKit.Call(tab, "Prefill", "Make one more frame with this face smiling");
        k.Settle(400);

        // ①~⑦ 표의 차례: 보내기 · 이미지… · 캔버스 첨부 · AI·모델 고르기 · 새 대화 · 물음표 · 연필/휴지통.
        var model = ShotKit.Get<Control>(w, "_picker");
        k.Save(w, marks:
        [
            chat.Field<Button>(Claude, "_sendButton"),
            VisibleButton(w, UiStrings.S_ChatWindow_ChatTab_B428204BA3),
            VisibleButton(w, UiStrings.S_ChatWindow_ChatTab_F9D4399092),
            model,
            ShotKit.Get<Button>(w, "_newChat"),
            ShotKit.Get<Control>(w, "_help"),
            LastActions(chat, Claude),
        ]);

        // ⑨ 고르기 칸의 모델 목록(첫 줄 = 기본 · 실제 모델).
        ShotKit.Call(model, "Open");
        k.Settle(500);
        var pickerFly = ShotKit.Get<Flyout>(model, "_flyout");
        var first = ShotKit.Get<StackPanel>(model, "_list").Children[0];
        var listRect = PopupRect((Control)pickerFly.Content!, w);
        k.Save(w, "ai-chat-3", crop: new Rect(0, 0, w.Bounds.Width, Math.Max(listRect.Bottom + 12, 140)), marks: [PopupRect(first, w)], firstNumber: 9);
        pickerFly.Hide();
        k.Settle(300);

        // ⑩⑪ 입력란의 그림 칩과 마우스를 올린 미리보기.
        var chip = ShotKit.Get<Canvas>(ShotKit.Get<object>(tab, "_imageInput"), "_chipLayer").Children.OfType<Border>().First(c => c.IsVisible);
        // 풍선을 조금 오른쪽으로 띄워 칩 위 왼쪽에 번호 자리를 남긴다.
        OpenTip(k, chip, PlacementMode.Top, dx: 40);
        var tipRect = TipRect(chip, w);
        var inputArea = Union(w, 8, chat.Input(Claude), chat.Field<Button>(Claude, "_sendButton"));
        k.Save(w, "ai-chat-4", crop: inputArea.Union(tipRect.Inflate(10)).Intersect(new Rect(w.Bounds.Size)), marks: [Room(chip, w, up: 12), tipRect], firstNumber: 10);
        ToolTip.SetIsOpen(chip, false);
        k.Settle(200);

        // ⑫~⑭ 칩을 누르면: 큰 그림, "이미지 수정"·"이미지 복사"·"이미지 저장…", "첨부 빼기".
        k.Click(chip, settleMs: 500);
        var flyout = OpenPopups().Last();
        var content = (Control)flyout.Child!;
        var big = ShotKit.All<Image>(content).OrderByDescending(i => i.Bounds.Width * i.Bounds.Height).First();
        var editImage = VisibleButton(content, UiStrings.Chat_ImageMarkup_Open);
        var copyImage = VisibleButton(content, UiStrings.Preview_Menu_CopyImage);
        var saveImage = VisibleButton(content, UiStrings.Image_SaveMenu);
        var remove = VisibleButton(content, UiStrings.S_ChatWindow_AddAttachment_1F581E4392);
        var flyRect = PopupRect(content, w);
        k.Save(w, "ai-chat-5", crop: inputArea.Union(flyRect.Inflate(10)).Intersect(new Rect(w.Bounds.Size)),
            marks: [PopupRect(big, w), PopupRect(editImage, w).Union(PopupRect(copyImage, w)).Union(PopupRect(saveImage, w)), PopupRect(remove, w)], firstNumber: 12);
        flyout.IsOpen = false;
        k.Settle(200);

        // ⑮ 보낸 메시지의 칩 ⑯ 말풍선 아래 메시지 글 복사 단추.
        chat.Sessions[Claude].Next.Enqueue(new Script()
            .Think(300)
            .Text("Sure — I'll draw a smiling version of this face as a new frame.")
            .Pause());
        ShotKit.Call(tab, "Send");
        k.Settle(600);
        var bubble = LastBubble(chat, Claude);
        var sentChip = ShotKit.All<Border>(bubble).First(b => b.Cursor is not null && ShotKit.All<TextBlock>(b).Any(t => t.Text == "#1"));
        var copyText = ((Panel)LastUserRow(chat, Claude).Children[1]).Children[0];
        // ⑧ 답을 받는 동안의 정지 단추.
        chat.FakeElapsed(Claude, TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(2));
        var stop = chat.Field<Button>(Claude, "_stopButton");
        k.Save(w, "ai-chat-6", crop: Union(w, 30, bubble, copyText).Intersect(new Rect(w.Bounds.Size)), marks: [Room(sentChip, w, left: 16, up: 0), Room(copyText, w, left: 16, up: 0)], firstNumber: 15);
        k.Save(w, "ai-chat-2", crop: Union(w, 8, chat.Field<TextBlock>(Claude, "_thinking"), chat.Input(Claude), stop), marks: [stop], firstNumber: 8);

        // ⑰~⑳ 답을 받는 동안 보낸 메시지 둘이 들어간 대기 줄: 끌기 손잡이 · 고치기 · 지우기 · 지금 보내기(첫 줄에 번호).
        ShotKit.Call(tab, "Prefill", "Then add a small blush on her cheeks");
        k.Settle(100);
        ShotKit.Call(tab, "Send");
        ShotKit.Call(tab, "Prefill", "Make the eyes a little bigger");
        k.Settle(100);
        ShotKit.Call(tab, "Send");
        k.Settle(400);
        var pending = chat.Field<Panel>(Claude, "_pending");
        var line = (DockPanel)((Border)pending.Children[0]).Child!;
        var rowButtons = (Panel)line.Children[1];
        k.Save(w, "ai-chat-7", crop: Union(w, 8, chat.Field<TextBlock>(Claude, "_thinking"), pending, chat.Input(Claude), stop).Intersect(new Rect(w.Bounds.Size)),
            marks: [Room(line.Children[0], w, up: 12), Room(rowButtons.Children[0], w, up: 12), Room(rowButtons.Children[1], w, up: 12), Room(rowButtons.Children[2], w, up: 12)], firstNumber: 17);
    }

    // ───────────── 그림에 표시해 고치기 ─────────────

    /// <summary>①~⑦ 그림 표시 창: 대화 속 그림(차례 끝 캔버스 모습)을 눌러 연 창에 선 하나와 댓글 하나를 단 모습(댓글에 마우스를 올려 글 풍선이 보임).</summary>
    [Shot("ai-image-markup")]
    public static void ImageMarkup(ShotKit k)
    {
        var chat = OutlineChat(k, chatWidth: 470, chatHeight: 720);
        ShotKit.Call(chat.Window, "OpenImageMarkup", ImageUtil.ToBitmap(Wolf(chat)));
        k.Settle(500);
        var d = k.Windows.Last(x => x.GetType().Name == "ImageMarkupWindow");
        d.Width = 640;
        d.Height = 700;
        k.Settle(400);
        var board = ShotKit.Get<Control>(d, "_board");
        var tools = ShotKit.Get<ToggleButton[]>(d, "_tools");
        // 그림 기준 0~1 자리 → 창 좌표.
        Point At(double x, double y)
        {
            var area = (Rect)ShotKit.Call(board, "ImageArea", board.Bounds.Size)!;
            var p = new Point(area.X + x * area.Width, area.Y + y * area.Height);
            return board.TranslatePoint(p, d) ?? throw new InvalidOperationException("board not attached");
        }
        // 그리기: 귀 둘레를 한 번에 감싸는 타원 선(가운데 0.5, 0.1 · 반지름 0.38, 0.09).
        var start = At(0.12, 0.1);
        d.MouseMove(start);
        d.MouseDown(start, MouseButton.Left);
        for (int i = 1; i <= 40; i++)
        {
            double t = i / 40.0 * 2 * Math.PI;
            d.MouseMove(At(0.5 - 0.38 * Math.Cos(t), 0.1 - 0.09 * Math.Sin(t)));
            k.Settle(10);
        }
        d.MouseUp(start, MouseButton.Left);
        k.Settle(150);
        // 댓글: 재킷 자리에 번호 표시와 글.
        k.Click(tools[1]);
        var commentAt = At(0.62, 0.58);
        k.Click(d, commentAt);
        k.Type(d, "Make the jacket red");
        k.Key(d, Key.Enter);
        ShotKit.Get<TextBox>(d, "_input").Text = "Make the ears pointier and keep everything else the same";
        k.Settle(200);
        k.Hover(d, commentAt);
        var copy = ShotKit.All<Button>(d).First(b => ToolTip.GetTip(b) as string == UiStrings.Preview_Menu_CopyImage);
        var save = ShotKit.All<Button>(d).First(b => ToolTip.GetTip(b) as string == UiStrings.Image_SaveMenu);
        var send = VisibleButton(d, UiStrings.ImageMarkup_Send);
        var input = ShotKit.Get<TextBox>(d, "_input");
        // ① 그리기 ② 댓글 ③ 지우기 ④ 되돌리기 ⑤ 이미지 복사·저장 ⑥ 표시한 그림 ⑦ 입력 칸과 보내기.
        k.Save(d, marks:
        [
            tools[0], tools[1], tools[2], ShotKit.Get<Button>(d, "_undo"),
            Union(d, 1, copy, save),
            Room(board, d, left: 0, up: 0).Deflate(4),
            Union(d, 1, input, send),
        ]);
        d.Close();
        k.Settle(100);

        // ⑧⑨ 그림판: 입력 줄의 "그림판"으로 연 흰 빈 그림(4:3)에 선 하나와 댓글 하나.
        ShotKit.Call(chat.Window, "OpenSketchPad");
        k.Settle(500);
        var s = k.Windows.Last(x => x.GetType().Name == "ImageMarkupWindow");
        s.Width = 640;
        s.Height = 700;
        k.Settle(300);
        var ratios = ShotKit.All<Chickxel.App.TabStrip>(s).First();
        ratios.SelectedIndex = 1;
        k.Settle(300);
        board = ShotKit.Get<Control>(s, "_board");
        Point SAt(double x, double y)
        {
            var area = (Rect)ShotKit.Call(board, "ImageArea", board.Bounds.Size)!;
            return board.TranslatePoint(new Point(area.X + x * area.Width, area.Y + y * area.Height), s) ?? throw new InvalidOperationException("board not attached");
        }
        // 집 모양: 지붕 삼각형과 몸통 네모를 한 획으로.
        Point[] house = [new(0.3, 0.85), new(0.3, 0.45), new(0.5, 0.2), new(0.7, 0.45), new(0.7, 0.85), new(0.3, 0.85)];
        s.MouseMove(SAt(house[0].X, house[0].Y));
        s.MouseDown(SAt(house[0].X, house[0].Y), MouseButton.Left);
        for (int seg = 1; seg < house.Length; seg++)
            for (int i = 1; i <= 10; i++)
            {
                var a = house[seg - 1];
                var b = house[seg];
                s.MouseMove(SAt(a.X + (b.X - a.X) * i / 10, a.Y + (b.Y - a.Y) * i / 10));
                k.Settle(8);
            }
        s.MouseUp(SAt(house[^1].X, house[^1].Y), MouseButton.Left);
        k.Settle(150);
        k.Click(ShotKit.Get<ToggleButton[]>(s, "_tools")[1]);
        k.Click(s, SAt(0.5, 0.65));
        k.Type(s, "Wooden door here");
        k.Key(s, Key.Enter);
        ShotKit.Get<TextBox>(s, "_input").Text = "Draw a 32x32 pixel house like this sketch";
        k.Settle(300);
        k.Save(s, "ai-image-markup-2", marks: [(Control)ratios.Parent!, Room(board, s, left: 0, up: 0).Deflate(4)], firstNumber: 8);
        s.Close();
        k.Settle(100);
    }

    [Shot("ai-history")]
    public static void History(ShotKit k)
    {
        // 목록 날짜는 시스템 문화권으로 적힌다: 영어 날짜로(샷이 끝나면 되돌림).
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("en-US");
        try { HistoryShot(k); }
        finally { CultureInfo.CurrentCulture = culture; }
    }

    private static void HistoryShot(ShotKit k)
    {
        var main = k.Main(Sample(k));
        var chat = AiChat.Open(k, main, Claude, 470, 560, before: settings =>
        {
            var store = new ChatHistoryStore(Path.Combine(Platform.AppFolder, "Chats"));
            var models = AiProvider.Claude.Models(settings);
            string? other = models.Count > 1 ? models[1].Value : null;
            var now = DateTime.UtcNow;
            (string Title, double HoursAgo, string? Model, bool Fav)[] rows =
            [
                ("Wolf-eared adventurer walk cycle, 6 frames", 300, null, true),
                ("Add a 1px white outline to the character", 0.2, null, false),
                ("Draw a staff in the right hand", 3, null, false),
                ("16×16 slime bounce, 4 frames", 30, other, false),
                ("Reduce the palette to 16 colors", 80, other, false),
                ("Draw an axe like the sword in references", 200, null, false),
            ];
            foreach (var (title, ago, model, fav) in rows)
            {
                var c = new SavedChat
                {
                    Id = ChatHistoryStore.NewId(),
                    Provider = Claude,
                    Title = title,
                    Model = model,
                    CreatedUtc = now.AddHours(-ago - 1),
                    UpdatedUtc = now.AddHours(-ago),
                    Sessions = new() { [Claude] = new ChatProviderSession(Guid.NewGuid().ToString("N"), null, 1) },
                    Items = [new ChatItem { Kind = ChatItemKind.User, Text = title }],
                };
                store.Save(c);
                if (fav) store.SetFavorite(c.Id, true);
            }
        });
        var w = chat.Window;
        var list = chat.Field<StackPanel>(Claude, "_list");
        var firstRow = (Control)list.Children[2];
        var star = ShotKit.All<Button>(firstRow).First();
        var trash = ShotKit.All<Button>(firstRow).Last();
        // ① 새 대화 ② 지난 대화 목록 ③ 즐겨찾기 별 ④ 휴지통 ⑤ 새 대화를 시작하는 입력란.
        k.Save(w, marks: [ShotKit.Get<Button>(w, "_newChat"), list, star, trash, Room(chat.Input(Claude), w, up: 10)]);
        // ⑥ 휴지통을 누르면 묻는 창.
        k.Dialog(() => Raise(trash), d =>
        {
            var yes = ShotKit.All<Button>(d).First(b => b.IsEffectivelyVisible);
            k.Save(d, "ai-history-2", marks: [yes], firstNumber: 6);
        });
    }

    [Shot("ai-help")]
    public static void Help(ShotKit k)
    {
        var chat = OutlineChat(k, chatWidth: 470, chatHeight: 720);
        var w = chat.Window;
        var help = ShotKit.Get<ToggleButton>(w, "_help");
        help.IsChecked = true;
        FinishPanel(k, w);
        var panel = ShotKit.Get<Control>(w, "_helpPanel");
        var close = ShotKit.All<Button>(panel).First(b => ToolTip.GetTip(b) as string == UiStrings.Chat_Help_Close);
        var scroll = ShotKit.Get<ScrollViewer>(w, "_helpScroll");
        var tools = ShotKit.All<TextBlock>(scroll).First(t => t.Text == UiStrings.Chat_Help_ToolsTitle);
        // ① 물음표 단추 ② 닫기 X ③ AI가 할 수 있는 일.
        k.Save(w, marks: [help, close, Room(tools, w, left: 12, up: 0)]);

        // ④ 예시 부탁 ⑤ 잘 쓰는 요령 — 칸을 내린 모습.
        var example = ShotKit.All<TextBlock>(scroll).First(t => t.Text == UiStrings.Chat_Help_ExamplesTitle);
        var y = example.TranslatePoint(new Point(0, 0), (Visual)scroll.Content!)!.Value.Y;
        scroll.Offset = new Vector(0, Math.Max(0, y - 8));
        k.Settle(400);
        var exampleButton = ShotKit.All<Button>(scroll).First(b => b.IsEffectivelyVisible && ToolTip.GetTip(b) as string == UiStrings.Chat_Help_ExampleTip);
        var tips = ShotKit.All<TextBlock>(scroll).First(t => t.Text == UiStrings.Chat_Help_TipsTitle);
        var host = ShotKit.Get<Control>(w, "_helpHost");
        // 칸 왼쪽의 대화 칸을 조금 넣어 번호를 그 자리에 단다(칸 안 글을 가리지 않게).
        var hostRect = ShotKit.Bounds(host, w);
        k.Save(w, "ai-help-2", crop: new Rect(hostRect.X - 28, hostRect.Y, hostRect.Width + 28, hostRect.Height),
            marks: [Room(exampleButton, w, left: 14, up: 0), Room(tips, w, left: 22, up: 0)], firstNumber: 4);
    }

    // ───────────── 그림 생성 ─────────────

    [Shot("ai-generate")]
    public static void Generate(ShotKit k)
    {
        var main = k.Main(Sample(k));
        var chat = AiChat.Open(k, main, Codex, 470, 1200, before: s => s.AiDraw.Mode = AiDrawMode.Direct);
        var w = chat.Window;
        // Codex 상태 확인(CLI 실행)을 건너뛰고 "로그인됨"을 보인다.
        ShotKit.Set(w, "_codexChecking", true);
        var settingsButton = ShotKit.Get<ToggleButton>(w, "_drawSettings");
        settingsButton.IsChecked = true;
        FinishPanel(k, w);
        var codexStatus = ShotKit.Get<TextBlock>(w, "_codexStatus");
        codexStatus.Text = UiStrings.AiDraw_Codex_Ready;
        k.Settle(300);
        var modeAuto = ShotKit.Get<RadioButton>(w, "_modeAuto");
        var modeGenerate = ShotKit.Get<RadioButton>(w, "_modeGenerate");
        var modeDirect = ShotKit.Get<RadioButton>(w, "_modeDirect");
        var info = ((Panel)modeAuto.GetVisualParent()!).Children[1];
        var paletteRow = ShotKit.Get<Control>(w, "_paletteRow");
        var drawPanel = ShotKit.Get<Control>(w, "_drawPanel");
        // ① 그리기 설정 단추 ② Codex CLI 상태 ③ 정보 아이콘 ④ 자동 ⑤ 그림 생성 ⑥ 직접 찍기 ⑦ 팔레트 색만 사용.
        // 칸 안의 줄은 번호가 단추·글을 가리지 않게 왼쪽 여백 쪽으로 늘린다.
        k.Save(w, crop: new Rect(0, 0, w.Bounds.Width, ShotKit.Bounds(codexStatus, w).Bottom + 24), titleBar: true,
            marks: [settingsButton, Room(codexStatus, w, left: 12, up: 0), Room(info, w, up: 12), Room(modeAuto, w, left: 12, up: 0), Room(modeGenerate, w, left: 12, up: 0),
                Room(modeDirect, w, left: 12, up: 0), Room(paletteRow, w, left: 14, up: 0)]);

        // ⑧~⑪ 생성 옵션(표 순서).
        modeGenerate.IsChecked = true;
        k.Settle(400);
        // 선택지 줄(이름 + 컨트롤) — 번호가 체크 상자·이름을 가리지 않게 왼쪽 여백 쪽으로 늘린다.
        Rect Row(string field, int up = 1)
        {
            Visual c = ShotKit.Get<Control>(w, field);
            for (int i = 0; i < up; i++) c = c.GetVisualParent()!;
            return Room((Control)c, w, left: 12, up: 0);
        }
        var frameGrid = (Control)ShotKit.Get<IDictionary>(w, "_frameBoxes").Values.Cast<Control>().First().GetVisualParent()!;
        var options = ShotKit.Get<Control>(w, "_generateOptions");
        k.Save(w, "ai-generate-2", crop: new Rect(0, 0, w.Bounds.Width, Math.Min(w.Bounds.Height, ShotKit.Bounds(options, w).Bottom + 16)), titleBar: true, marks:
        [
            Row("_autoPrompt"),
            Row("_styleCombo"),
            Row("_animCombo", 2),
            Room(frameGrid, w, left: 12, up: 0),
        ], firstNumber: 8);
        settingsButton.IsChecked = false;
        FinishPanel(k, w);
        // 생성 옵션이 다 보이게 키운 창을 대화 그림(⑰~⑳) 높이로 되돌린다.
        w.Height = 900;
        k.Settle(300);

        // ⑲⑳ 생성 결과 카드: "늑대귀 모험가" 원본을 생성한 차례(변환은 하지 않고 원본과 변환하기 단추).
        var wolf = Wolf(chat);
        var tab = chat.Tab(Codex);
        chat.Send(Codex, "Draw a wolf-eared adventurer: silver hair, navy jacket", new Script()
            .Think(300)
            .ToolLine("generate_pixel_art", new JsonObject { ["prompt"] = "wolf-eared adventurer, silver hair, navy jacket", ["name"] = "Wolf adventurer" })
            .Do(() => ShotKit.Call(tab, "OnAiDrawProgress", UiStrings.AiDraw_Progress_Image))
            .Pause());
        chat.Sessions[Codex].Next.Clear();
        var rest = new Script()
            .Do(() =>
            {
                var job = new AiDrawJob { Id = "guide-sample", Name = "Wolf adventurer", Frames = 1 };
                ShotKit.Call(tab, "OnAiDrawCompleted", new AiDrawOutcome(job, wolf, UiStrings.AiDraw_Generated.Replace("{name}", "Wolf adventurer", StringComparison.Ordinal)));
            })
            .Text("I generated the original picture. Press **Convert** to turn it into pixel art in the Pixelate window.")
            .Done(null, 71300);
        chat.Resume(Codex, rest);
        var cardButton = ShotKit.All<Button>(chat.Messages(Codex)).First(b => ShotKit.All<TextBlock>(b).Any(t => t.Text == UiStrings.AiDraw_Convert));
        var editButton = ShotKit.All<Button>(chat.Messages(Codex)).First(b => ShotKit.All<TextBlock>(b).Any(t => t.Text == UiStrings.Chat_ImageMarkup_Open));
        // 결과 카드 전체(원본·결과 글·단추 줄): 단추 줄만 표시하면 ⑲가 ⑳ 단추 번호에 가려진다.
        var card = cardButton.GetVisualAncestors().OfType<StackPanel>().First(s => s.Children.OfType<SelectableTextBlock>().Any());
        var askRow = LastUserRow(chat, Codex);
        var cardCrop = Union(w, 10, askRow, card);
        // ⑲ 결과 카드 ⑳ 변환하기 · 이미지 수정.
        k.Save(w, "ai-generate-4", crop: cardCrop.WithHeight(ShotKit.Bounds(card, w).Bottom + 8 - cardCrop.Y), marks: [card, Union(w, 1, cardButton, editButton)], firstNumber: 19);

        // ⑰⑱ 애니메이션: 스프라이트 시트 한 장 생성 중인 진행 줄과 정지 단추(창을 줄여 새 차례가 입력란 바로 위에 오게 — 자른 그림에 빈 대화 칸이 크게 남지 않게).
        w.Height = 560;
        k.Settle(300);
        chat.Send(Codex, "Make a 4-frame walk animation of her", new Script()
            .Think(300)
            .ToolLine("generate_pixel_art", new JsonObject { ["prompt"] = "wolf-eared adventurer walk cycle", ["animation"] = "walk", ["frames"] = 4 })
            .Do(() => ShotKit.Call(tab, "OnAiDrawProgress", UiStrings.AiDraw_Progress_Sheet.Replace("{count}", "4", StringComparison.Ordinal)))
            .Pause());
        chat.FakeElapsed(Codex, TimeSpan.FromSeconds(52), TimeSpan.FromSeconds(44));
        var thinking = chat.Field<TextBlock>(Codex, "_thinking");
        var stop = chat.Field<Button>(Codex, "_stopButton");
        WidenGutter(k, chat, Codex);
        var progressArea = Union(w, 8, LastUserRow(chat, Codex), thinking, stop);
        k.Save(w, "ai-generate-3", crop: new Rect(0, progressArea.Y, w.Bounds.Width, progressArea.Height), marks: [Room(thinking, w, left: Gutter - 2, up: 0), stop], firstNumber: 17);

        // ㉑ Claude 탭: 그림 생성 옆 빨간 경고 아이콘과 그 풍선.
        chat.Show(Claude);
        settingsButton.IsChecked = true;
        FinishPanel(k, w);
        ShotKit.Call(w, "RefreshDrawSettings", false);
        k.Settle(200);
        var warning = ShotKit.Get<Control>(w, "_modeWarning");
        OpenTip(k, warning, PlacementMode.BottomEdgeAlignedRight);
        var tip = TipRect(warning, w);
        var panelRect = ShotKit.Bounds(drawPanel, w);
        var crop = new Rect(panelRect.X - 8, 0, panelRect.Width + 8, ShotKit.Bounds(codexStatus, w).Bottom + 16).Union(tip.Inflate(8)).Intersect(new Rect(w.Bounds.Size));
        k.Save(w, "ai-generate-5", crop: crop, marks: [warning], firstNumber: 21);
        ToolTip.SetIsOpen(warning, false);
    }

    /// <summary>㉒㉓ 생성 프롬프트 카드: 붙인 그림을 48px 픽셀 아트로 바꿔 달라는 차례에서 생성 지시 전문을 펼친 모습.</summary>
    [Shot("ai-generate-6")]
    public static void GeneratePrompt(ShotKit k)
    {
        var main = k.Main(Sample(k));
        var chat = AiChat.Open(k, main, Codex, 470, 720);
        var w = chat.Window;
        var tab = chat.Tab(Codex);
        ShotKit.Call(tab, "AttachImage", Wolf(chat), true);
        ShotKit.Call(tab, "Prefill", "Turn this character into 48px pixel art");
        k.Settle(300);
        var request = new AiDrawRequest { Subject = "the wolf-eared adventurer from Image 1", SizeTarget = 48 };
        var instruction = AiDrawPrompts.CodexInstruction(
            AiDrawPrompts.Frame(request, AiDrawPlanner.Plan(null, 1, null)[0], [AiDrawImageRole.Subject]), request.Transparent, 1);
        chat.Sessions[Codex].Next.Enqueue(new Script()
            .Think(300)
            .ToolLine("generate_pixel_art", new JsonObject { ["subject"] = "the wolf-eared adventurer from Image 1", ["subject_image"] = 1, ["size"] = 48 })
            .Do(() => ShotKit.Call(tab, "OnAiDrawPromptReady", instruction, 1, 1))
            .Do(() => ShotKit.Call(tab, "OnAiDrawProgress", UiStrings.AiDraw_Progress_Image))
            .Pause());
        ShotKit.Call(tab, "Send");
        k.Settle(600);
        chat.FakeElapsed(Codex, TimeSpan.FromSeconds(18), TimeSpan.FromSeconds(12));
        var expander = ShotKit.All<Expander>(chat.Messages(Codex)).Last();
        expander.IsExpanded = true;
        k.Settle(500);
        var card = (Control)expander.GetVisualParent()!;
        var header = (Control)expander.Header!;
        var full = ShotKit.All<SelectableTextBlock>(expander).First(t => t.Text == instruction);
        var crop = Union(w, 10, LastUserRow(chat, Codex), card);
        k.Save(w, crop: crop.Intersect(new Rect(w.Bounds.Size)), marks: [Room(header, w, left: 14, up: 4), ShotKit.Bounds(full, w).Intersect(ShotKit.Bounds(card, w))], firstNumber: 22);
    }

    /// <summary>
    /// ㉔~㉗ 그리기 설정 칸의 AI 그리기 요령·AI가 쓸 수 있는 도구(사람·캐릭터 요령은 글을 고친 채 — "수정됨" 표시),
    /// ㉘~㉚ 그 요령의 연필 단추로 연 요령 고치기 창.
    /// </summary>
    [Shot("ai-generate-7")]
    public static void GenerateTips(ShotKit k)
    {
        var main = k.Main(Sample(k));
        var chat = AiChat.Open(k, main, Codex, 470, 1300, before: s =>
        {
            s.AiDraw.Mode = AiDrawMode.Direct;
            s.AiGuideTexts[nameof(AiGuide.Character)] = AiGuides.DefaultText(AiGuide.Character) + "\n- Keep chibi proportions: 2-3 heads tall.";
        });
        var w = chat.Window;
        ShotKit.Set(w, "_codexChecking", true);
        ShotKit.Get<ToggleButton>(w, "_drawSettings").IsChecked = true;
        FinishPanel(k, w);
        ShotKit.Get<TextBlock>(w, "_codexStatus").Text = UiStrings.AiDraw_Codex_Ready;
        k.Settle(300);
        var assist = ShotKit.Get<object>(w, "_assistView");
        var guides = ShotKit.Get<Panel>(assist, "Guides");
        var tools = ShotKit.Get<Control>(assist, "Tools");
        // 요령 줄: 오른쪽부터 연필·"수정됨"·정보 아이콘, 나머지는 체크 상자(AiAssistView가 더한 차례).
        var character = (Panel)guides.Children[(int)AiGuide.Character];
        var edit = (Button)character.Children[0];
        var edited = character.Children[1];
        var tipsTitle = (Control)ShotKit.FindText(w, UiStrings.AiGuide_Title).GetVisualParent()!;
        var panel = ShotKit.Bounds(ShotKit.Get<Control>(w, "_drawPanel"), w);
        double top = ShotKit.Bounds(tipsTitle, w).Y - 8, bottom = ShotKit.Bounds(tools, w).Bottom + 12;
        k.Save(w, crop: new Rect(panel.X - 8, top, w.Bounds.Width - panel.X + 8, bottom - top), titleBar: false, marks:
        [
            Room(guides, w, left: 12, up: 0),
            edit,
            Room(edited, w, left: 0, up: 0).Inflate(2),
            Room(tools, w, left: 12, up: 0),
        ], firstNumber: 24);

        k.Dialog(() => Raise(edit), d =>
        {
            var text = ShotKit.Find<TextBox>(d);
            k.Save(d, "ai-generate-8", marks: [text, VisibleButton(d, UiStrings.AiGuide_Reset), VisibleButton(d, UiStrings.AiGuide_Save)], firstNumber: 28);
        });
    }

    // ───────────── AI의 질문 ─────────────

    [Shot("ai-questions")]
    public static void Questions(ShotKit k)
    {
        var main = k.Main(Sample(k));
        var chat = AiChat.Open(k, main, Codex, 470, 640);
        var w = chat.Window;
        var tab = chat.Tab(Codex);
        chat.Send(Codex, "Draw a wolf-eared adventurer walking", new Script()
            .Think(300)
            .ToolLine("ask_user", new JsonObject { ["question"] = "Which way should she walk?" })
            .Pause());
        // 그리기 전에 방향을 묻는 질문.
        const string question = "Which way should she walk? Facing right is the usual default for side-scrollers.";
        using var cts = new CancellationTokenSource();
        string[] options = ["Facing right", "Facing left"];
        _ = ShotKit.Call(tab, "AskQuestionAsync", question, options, cts.Token);
        chat.FakeElapsed(Codex, TimeSpan.FromSeconds(64), TimeSpan.FromSeconds(3));
        k.Settle(500);
        var panel = (Control)chat.Field<Panel>(Codex, "_questionHost").Children[0];
        var text = ShotKit.All<TextBlock>(panel).First(t => t.Text == question);
        // ① 질문 ② 선택지 ③ 직접 입력 ④ 취소.
        k.Save(w, marks:
        [
            Room(text, w, left: 14, up: 0),
            Union(w, 1, VisibleButton(panel, options[0]), VisibleButton(panel, options[1])),
            VisibleButton(panel, UiStrings.AiQuestion_Other),
            VisibleButton(panel, UiStrings.AiQuestion_Cancel),
        ]);

        // 질문할 때 화면 오른쪽 아래에 뜨는 알림 창(앱 아이콘 · 제목 · 내용 · 닫기). 설정·소리와 관계없이 창만 띄운다.
        var notifications = typeof(MainForm).Assembly.GetType("Chickxel.App.AppNotifications")!;
        notifications.GetMethod("Pop", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [w, UiStrings.AiNotify_Question, question]);
        k.Settle(600);
        var toast = (Window)notifications.GetField("_toast", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        k.Save(toast, "ai-questions-2", titleBar: false);
        toast.Close();
        cts.Cancel();
        k.Settle(300);
    }

    [Shot("ai-store")]
    public static void Store(ShotKit k)
    {
        var main = k.Main(Sample(k));
        var chat = AiChat.Open(k, main, Codex, 470, 640);
        var w = chat.Window;
        var tab = chat.Tab(Codex);
        chat.Send(Codex, "Add a soft chalky texture to her cloak", new Script()
            .Think(300)
            .ToolLine("search_store_assets", new JsonObject { ["query"] = "chalk brush" })
            .ToolLine("offer_store_asset", new JsonObject { ["id"] = "chalk-brush" })
            .Pause());
        // 홈페이지 브러시를 권하는 카드: 미리보기는 분필 획 세 줄.
        var art = new PixelImage(48, 16);
        var chalk = new Color32(0xFFE8E2D0);
        for (int x = 2; x < 46; x++)
            for (int row = 0; row < 3; row++)
            {
                int y = 2 + row * 5 + (x / 7 + row) % 2;
                if ((x * 7 + row * 3) % 5 != 0) art[x, y] = chalk;
                if ((x * 3 + row) % 4 == 0) art[x, y + 1] = chalk;
            }
        using var png = new MemoryStream();
        PngIO.Save(art, png);
        var entry = new Chickxel.Core.Assets.RemoteCatalogEntry
        {
            Id = "chalk-brush", Name = "Chalk Brush", Summary = "Dry chalk strokes with broken edges.",
            Kinds = new Dictionary<string, int> { [Chickxel.Core.Assets.AssetKinds.Brush] = 1 },
        };
        using var cts = new CancellationTokenSource();
        _ = ShotKit.Call(tab, "OfferStoreAssetAsync", new StoreAssetOffer(entry, png.ToArray(), "Its broken edges give the cloak a soft chalk texture."), cts.Token);
        chat.FakeElapsed(Codex, TimeSpan.FromSeconds(41), TimeSpan.FromSeconds(2));
        k.Settle(500);
        var offer = (Control)chat.Field<Panel>(Codex, "_questionHost").Children[0];
        var texts = ShotKit.All<TextBlock>(offer).ToList();
        var image = ShotKit.All<Image>(offer).First();
        // ① 묻는 글 · ② 까닭 · ③ 미리보기 · ④ 받기·안 받기 · ⑤ 홈페이지에서 보기.
        k.Save(w, marks:
        [
            Room(texts[0], w, left: 14, up: 0),
            Room(texts[1], w, left: 14, up: 0),
            Room(image, w, left: 14, up: 0),
            Union(w, 1, VisibleButton(offer, UiStrings.AiStore_Download), VisibleButton(offer, UiStrings.AiStore_NoThanks)),
            VisibleButton(offer, UiStrings.AiStore_WebPage),
        ]);
        cts.Cancel();
        k.Settle(300);

        // 차례가 끝난 뒤 받은 에셋을 묻는 카드(좋아요 · 닫기).
        var host = chat.Field<Panel>(Codex, "_feedbackHost");
        var type = typeof(StoreAssetOffer).Assembly.GetType("Chickxel.App.Ai.StoreFeedbackPanel")!;
        IReadOnlyList<(string, string)> downloads = [("chalk-brush", "Chalk Brush")];
        Action close = () => { };
        var feedback = (Control)Activator.CreateInstance(type, BindingFlags.NonPublic | BindingFlags.Instance, null, [w, downloads, close], null)!;
        host.Children.Add(feedback);
        k.Settle(400);
        // ① 묻는 글 · ② 받은 에셋 · ③ 좋아요·닫기. 아래쪽 카드·입력란만 자른다.
        var lines = ShotKit.All<TextBlock>(feedback).ToList();
        var card = ShotKit.Bounds(feedback, w);
        k.Save(w, "ai-store-2", crop: new Rect(0, card.Y - 24, w.Bounds.Width, w.Bounds.Height - card.Y + 24), marks:
        [
            Room(lines[0], w, left: 14, up: 0),
            Room(lines[1], w, left: 14, up: 0),
            Union(w, 1, VisibleButton(feedback, UiStrings.AiStore_Like), VisibleButton(feedback, UiStrings.AiStore_Close)),
        ]);
    }

    // ───────────── 지금 그림만 · 잠긴 레이어 · 진행 ─────────────

    [Shot("ai-file-only")]
    public static void FileOnly(ShotKit k)
    {
        var main = k.Main(Sample(k));
        var chat = AiChat.Open(k, main, Claude, 470, 560, before: s => s.AiCurrentFileOnly = true);
        chat.Send(Claude, "Make a new 32×32 picture and draw a sword icon", new Script()
            .Think(240)
            .Tool("new_project", new JsonObject { ["width"] = 32, ["height"] = 32 })
            .Text("**Current file only** is on, so I can't create a new picture. I can draw it on a new layer in this picture, or turn **Current file only** off and ask again.")
            .Done(0.012, 6100));
        var toggle = chat.Field<ToggleButton>(Claude, "_scopeToggle");
        var noticeText = UiStrings.Chat_FileOnly_Notice.Replace("{name}", chat.Project.DisplayName, StringComparison.Ordinal);
        var notice = ShotKit.All<SelectableTextBlock>(chat.Messages(Claude)).First(t => t.Text == noticeText);
        // ① 지금 그림만 ② 편집 범위 안내 ③ 거절된 새 그림 만들기(화면 위에서 아래 순서 — 두 줄이 붙어 있어 번호를 왼쪽 빈자리에 단다).
        WidenGutter(k, chat, Claude);
        var w = chat.Window;
        k.Save(w, marks: [toggle, Room(notice, w, left: Gutter - 2, up: 10), Room(ToolLine(chat, Claude, "new_project"), w, left: Gutter - 2, up: 0)]);
    }

    [Shot("ai-locked")]
    public static void Locked(ShotKit k)
    {
        var main = k.Main(Sample(k), width: 1280, height: 780);
        var chat = AiChat.Open(k, main, Claude, 430, 560);
        var ctx = ShotKit.Get<EditorContext>(main, "_ctx");
        ctx.Structural(() => chat.Project.SetLayerProperties(0, locked: true));
        k.Settle(200);
        chat.Send(Claude, "Make the jacket red", new Script()
            .Think(330)
            .Tool("get_document")
            .Tool("replace_color", new JsonObject { ["from"] = "#2B2D4F", ["to"] = "#B33A3A", ["layer"] = 0 })
            .Text("**Layer 1** is locked, so I left it alone. Unlock it with the lock icon in the timeline and ask again.")
            .Done(0.009, 5200));
        chat.Main.Title = MainTitle;
        var at = new Point(1280 - 430 - 18, 150);
        // ④ 잠겨 있어 거절된 줄 ⑤ 타임라인 자물쇠(지금 그림만과 한 쪽이라 ④부터).
        Composite(k, "ai-locked", chat.Main, [(chat.Window, at)], [ToolLine(chat, Claude, "replace_color"), LockRect(main, 0)], firstNumber: 4);
    }

    [Shot("ai-progress")]
    public static void Progress(ShotKit k)
    {
        var chat = OutlineChat(k, chatWidth: 470, chatHeight: 720);
        chat.Send(Claude, "Draw 4 walking frames", new Script()
            .Think(1200)
            .Tool("get_document")
            .Tool("add_frame", new JsonObject { ["duplicate"] = true })
            .Writing("draw_pixels", 3480)
            .Pause());
        chat.FakeElapsed(Claude, TimeSpan.FromSeconds(41), TimeSpan.FromSeconds(12));
        WidenGutter(k, chat, Claude);
        k.Save(chat.Window, marks: [Room(chat.Field<TextBlock>(Claude, "_thinking"), chat.Window, left: Gutter - 2, up: 0)], firstNumber: 5);
    }

    // ───────────── 편집 · 효과 · 참고 자료 ─────────────

    [Shot("ai-edits")]
    public static void Edits(ShotKit k)
    {
        var main = k.Main(Sample(k), width: 1280, height: 780);
        var chat = AiChat.Open(k, main, Claude, 430, 640);
        chat.Send(Claude, "Draw a staff with a blue gem on the right", StaffScript());
        FinishTimeline(k, main);
        chat.Main.Title = MainTitle;
        var w = chat.Window;
        var drawing = ToolLines(chat, Claude, "draw_shape").Concat(ToolLines(chat, Claude, "set_pixels")).Cast<Control>().ToArray();
        int staff = chat.Project.Layers.ToList().FindIndex(l => l.Name == "Staff");
        // ① 그림 보기 ② 그리기 도구 ③ 타임라인에 생긴 새 레이어(add_layer).
        Composite(k, "ai-edits", chat.Main, [(w, ChatAt)],
            [ToolLine(chat, Claude, "get_image"), InBack(Union(w, 1, drawing), ChatAt), LayerNameRect(main, staff)]);
    }

    [Shot("ai-effects")]
    public static void Effects(ShotKit k)
    {
        var chat = OutlineChat(k, 1280, 780, 430, 640);
        var main = chat.Main;
        main.Title = MainTitle;
        // 타임라인의 효과 줄을 펼쳐 AI가 넣은 외곽선 효과가 보이게 한다.
        var layer = chat.Project.Layers[0];
        if (layer.EffectsCollapsed) ShotKit.Call(ShotKit.Get<Control>(main, "_timeline"), "ToggleEffectRows", 0);
        k.Settle(100);
        FinishTimeline(k, main);
        var fxRows = GridRect(main, new Rect(1, LayerY(main, 0) + 36, 268, 16 * layer.Effects.Count));
        // ① 타임라인의 효과 줄 ② 부탁 ③ add_effect 도구 줄 ④ 이 단계 되돌리기(실행취소 한 단계).
        Composite(k, "ai-effects", main, [(chat.Window, ChatAt)],
            [fxRows, LastBubble(chat, Claude), ToolLine(chat, Claude, "add_effect"), StepButton(chat, Claude)]);
    }

    [Shot("ai-references")]
    public static void References(ShotKit k)
    {
        var main = k.Main(Sample(k));
        var chat = AiChat.Open(k, main, Claude);
        // 지금 캔버스를 설명과 함께 넣고(AI 도구 그대로), 앱 밖에서 넣은 것처럼 설명 없는 그림 하나를 폴더에 둔다.
        chat.Mcp.Tools.Call("add_reference", new JsonObject
        {
            ["title"] = "Wolf-eared adventurer",
            ["description"] = "49×98 chibi character. 1px dark outline, light from the top left, silver hair in 3 shades.",
            ["tags"] = new JsonArray("character", "wolf", "chibi"),
            ["kind"] = "character",
        });
        var lib = ((IAiHost)main).References;
        PngIO.Save(Wolf(chat).Crop(new System.Drawing.Rectangle(0, 0, 49, 46)), Path.Combine(lib.Root, "wolf-head.png"));
        chat.Window.Close();
        k.Settle(200);
        var wolfId = lib.AllItems.First(i => i.Title == "Wolf-eared adventurer").Id;
        // 도구 창(모달 아님): 명령으로 띄우고 바로 찍는다.
        k.Command("AI/참고 자료");
        k.Settle(800);
        var w = k.Windows.OfType<ReferenceManagerWindow>().Single();
        w.Height = 880;
        ShotKit.Call(w, "Select", wolfId);
        k.Settle(800);
        var detail = ShotKit.Get<Border>(w, "_detail");
        var preview = (Control)ShotKit.Get<Control>(w, "_preview").GetVisualParent()!;
        var fields = Union(w, 2, ShotKit.Get<Control>(w, "_title"), ShotKit.Get<Control>(w, "_kind"));
        var swatches = ShotKit.All<WrapPanel>(detail).First();
        var kindFilter = ShotKit.Get<ComboBox>(w, "_kindFilter");
        // ①~⑥ 창의 칸(본문 순서) ⑦~⑫ 단추(표 순서) ⑬ 설명 없음 알림.
        k.Save(w, marks:
        [
            ShotKit.Get<Control>(w, "_list"),
            ShotKit.Get<Control>(w, "_search"),
            kindFilter,
            preview,
            fields,
            swatches,
            VisibleButton(w, UiStrings.Refs_AddFiles),
            VisibleButton(w, UiStrings.Refs_AddCanvas),
            VisibleButton(detail, UiStrings.Refs_Delete),
            VisibleButton(w, UiStrings.Refs_OpenFolder),
            VisibleButton(w, UiStrings.Refs_EditRules),
            VisibleButton(w, UiStrings.Refs_CaptionWithAi),
            ShotKit.Get<Control>(w, "_notice"),
        ]);

        // ③ 종류 거르기 목록을 펼친 모습.
        kindFilter.IsDropDownOpen = true;
        k.Settle(500);
        var lastKind = (Control)kindFilter.ContainerFromIndex(kindFilter.ItemCount - 1)!;
        var side = ShotKit.Bounds(kindFilter, w);
        k.Save(w, "ai-references-2", crop: new Rect(0, side.Y - 70, side.Right + 160, PopupRect(lastKind, w).Bottom + 16 - (side.Y - 70)),
            marks: [kindFilter], firstNumber: 3);
        kindFilter.IsDropDownOpen = false;
        k.Settle(200);
        w.Close();
        k.Settle(200);

        // ⑭~⑱ 환경 설정 > AI 참고 자료(폴더 칸은 시험용 임시 폴더 대신 보통 위치를 보인다).
        k.Dialog(() => k.Command("편집/환경 설정"), d =>
        {
            ShotKit.Find<TabView>(d).SelectedIndex = 3;
            ShotKit.Pump(300);
            var box = ShotKit.Get<TextBox>(d, "_refsFolderBox");
            box.Text = @"%AppData%\Chickxel\References";
            ShotKit.Pump(300);
            var builtIn = ShotKit.Get<CheckBox>(d, "_refsExamples");
            k.Save(d, "ai-references-3", marks:
            [
                Room(box, d, left: 14, up: 0),
                VisibleButton(d, UiStrings.Refs_Prefs_ChangeFolder),
                VisibleButton(d, UiStrings.Refs_Prefs_DefaultFolder),
                VisibleButton(d, UiStrings.Refs_OpenFolder),
                Room(builtIn, d, left: 16, up: 0),
            ], firstNumber: 14);
        });
    }

    [Shot("ai-external")]
    public static void External(ShotKit k)
    {
        var main = k.Main(Sample(k));
        // ①~④ AI > 외부 AI 연결 창: 외부 AI 연결 허용(켬, 옆 정보박스까지)·쓸 수 있는 도구·그리기 프롬프트·연결 설정 칸과 복사 단추.
        k.Dialog(() => k.Command("외부 AI 연결"), d =>
        {
            var allow = ShotKit.Get<CheckBox>(d, "_external");
            allow.IsChecked = true;
            // 연결 설정 칸: 찍는 컴퓨터의 실행 파일 경로 대신 설치 스크립트의 기본 경로(가이드 본문의 예와 같음).
            ShotKit.Find<TextBox>(d).Text = """
                {
                  "mcpServers": {
                    "chickxel": {
                      "command": "C:\\Users\\me\\AppData\\Local\\Programs\\Chickxel\\Chickxel.exe",
                      "args": [
                        "--mcp"
                      ]
                    }
                  }
                }
                """;
            // 번호 동그라미가 체크 상자를 가리지 않게 본문을 오른쪽으로 조금 민다(창 왼쪽 끝에 여백이 없음).
            var body = (Control)((Control)allow.Parent!).Parent!;
            body.Margin = new Thickness(body.Margin.Left + 16, body.Margin.Top, body.Margin.Right, body.Margin.Bottom);
            ShotKit.Pump(300);
            k.Save(d, "ai-external", marks:
            [
                Room(ShotKit.Bounds(allow, d).Inflate(new Thickness(0, 0, 26, 0)), left: 14, up: 0),
                Room(ShotKit.Get<Grid>(d, "_options").Children[0], d, left: 14, up: 0),
                Room(ShotKit.Get<Grid>(d, "_options").Children[1], d, left: 14, up: 0),
                Room((Control)ShotKit.Find<TextBox>(d).Parent!, d, left: 14, up: 0),
            ]);
        });

        // ⑤ 켜져 있을 때 상태 표시줄 오른쪽 끝: 외부 AI가 draw_pixels를 막 부른 모습(4초 뒤 흐린 "External AI"로 돌아가는 타이머는 멈춰 둠).
        App.Settings.AiExternalMcp = true;
        Ui.Wait((Task)ShotKit.Call(main, "ApplyExternalMcpAsync")!);
        ShotKit.Call(main, "ShowExternalActivity", "draw_pixels");
        ShotKit.Get<Avalonia.Threading.DispatcherTimer>(main, "_externalIdle").Stop();
        k.Settle(300);
        var indicator = ShotKit.Bounds(ShotKit.Get<Control>(main, "_stExternal"), main);
        // 상태 표시줄 한 줄(안내 칸 뒷부분 ~ 오른쪽 끝), 번호는 칸 위 어두운 여백에.
        var crop = new Rect(indicator.Right - 520, indicator.Y, 520, indicator.Height);
        ScreenShot.Shot(k, main, "ai-external-2", crop, [indicator.Inflate(new Thickness(3, 18, 1, 1))], first: 5, only: [crop]);
    }

    // ───────────── 되돌리기 · 마지막 메시지 · 문제 ─────────────

    [Shot("ai-undo")]
    public static void Undo(ShotKit k)
    {
        var chat = OutlineChat(k, 1280, 780, 430, 640);
        var button = StepButton(chat, Claude);
        var w = chat.Window;
        var row = (Panel)button.GetVisualParent()!;
        var step = (Panel)row.GetVisualParent()!;
        var snapshot = step.Children[0];
        var insert = row.Children[1];
        var markup = row.Children[2];
        var bubble = (Control)LastActions(chat, Claude).GetVisualParent()!;
        // ① 결과 그림 ② 이 단계 되돌리기 ③ 새 레이어로 넣기 ④ 이미지 수정.
        k.Save(w, crop: Union(w, 10, bubble, step), titleBar: false, marks: [snapshot, button, insert, markup]);
        k.Click(button, settleMs: 400);
        chat.Main.Title = MainTitle;
        // ⑤ 다시 적용(누른 뒤 — 캔버스의 외곽선도 사라짐).
        Composite(k, "ai-undo-2", chat.Main, [(chat.Window, ChatAt)], [button], firstNumber: 5);
    }

    [Shot("ai-edit-last")]
    public static void EditLast(ShotKit k)
    {
        var chat = OutlineChat(k);
        var actions = LastActions(chat, Claude);
        var row = (Control)actions.GetVisualParent()!;
        var w = chat.Window;
        var answer = ShotKit.All<Control>(chat.Messages(Claude)).First(c => c.GetType().Name == "MarkdownView");
        var crop = Union(w, 10, row, answer);
        crop = crop.WithHeight(ShotKit.Bounds(answer, w).Bottom + 4 - crop.Y);
        var buttons = actions.Children.ToArray();
        // ① 연필(수정) ② 휴지통(삭제).
        k.Save(w, crop: crop, titleBar: false, marks: [Room(buttons[0], w, left: 16, up: 0), buttons[1]]);
        // ③~⑤ 그림을 바꾼 차례를 지울 때 묻는 창.
        k.Dialog(() => Raise((Button)buttons[1]), d =>
        {
            var choices = ShotKit.All<Button>(d).Where(b => b.IsEffectivelyVisible).Select(b => (Mark)b).ToList();
            k.Save(d, "ai-edit-last-2", marks: choices, firstNumber: 3);
        });
    }

    [Shot("ai-troubleshoot")]
    public static void Troubleshoot(ShotKit k)
    {
        var main = k.Main(Sample(k));
        var chat = AiChat.Open(k, main, Codex, 470, 520);
        var since = chat.Mcp.Counters;
        chat.Send(Codex, OutlineAsk, new Script()
            .Think(200)
            .Problem(chat.Mcp.DescribeProblem(since, null))
            .Text("I couldn't connect to the editor tools, so nothing was changed.")
            .Done(null, 9400));
        var error = ShotKit.All<SelectableTextBlock>(chat.Messages(Codex)).First(t => t.Text?.Contains("127.0.0.1", StringComparison.Ordinal) == true);
        // ① 연결 실패 빨간 줄 ② 시간만 보이는 끝 줄(Codex).
        WidenGutter(k, chat, Codex);
        var w = chat.Window;
        k.Save(w, marks: [Room(error, w, left: Gutter - 2, up: 0), Room(CostLine(chat, Codex), w, left: Gutter - 2, up: 0)]);
    }
}
