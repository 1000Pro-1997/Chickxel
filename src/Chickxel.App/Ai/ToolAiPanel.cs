using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App.Ai;

/// <summary>
/// 도구 화면 오른쪽에 여는 AI 칸(효과 만들기 · 3D 모델 · 붓 모양 · 브러시 · VFX): 사용자가 말로 부탁하면 AI가 그 도구의 MCP 도구로 도구 안의 것을 만든다.
/// 무엇이 다른지(제목·안내 글·도구 범위·시스템 프롬프트·첫 메시지 앞 안내·첨부 단추·대화 보관 폴더)는 <see cref="ToolAiPanelSpec"/>이 정한다
/// (<see cref="ForEffectMaker"/> · <see cref="ForModelMaker"/> 등).
/// AI 채팅 창과 같은 AI CLI·로그인·모델과 편집기 MCP 서버(<see cref="McpServer"/>)를 쓰되,
/// 세션은 따로이고 AI는 그 칸의 MCP 범위(<see cref="McpScope.EffectMaker"/> 등 — 서버가 나머지 도구를 막음)로만 일한다.
/// 머리줄의 AI·모델 고르기(<see cref="AiModelPicker"/>)로 대화 중에 AI를 바꿔도 같은 대화가 이어진다(새 AI는 규칙·API와 보지 못한 대화를 받음).
/// 입력란은 AI 채팅 창과 같은 그림 칩 입력란(<see cref="ChatImageInput"/>): 그림 파일·붙여넣기·끌어 놓기와 칸마다 정한 첨부(캔버스·미리보기 등)를 붙인다.
/// 대화는 차례가 끝날 때마다 저장되고(<see cref="ChatHistoryStore"/> — AI 채팅과 따로, 칸마다 다른 폴더, 모든 AI가 한 목록), 칸을 열면 마지막으로 보던 대화를 이어 가며,
/// "새 대화" 화면은 안내 아래에 지난 대화 목록(누르면 이어 감)을 보인다. CLI 설치·로그인은 AI 채팅 창에 맡긴다(고르기 칸의 로그인 단추·이 칸의 "AI 채팅 열기").
/// 세션·차례·대화 저장은 <see cref="AiChatSession"/>이 맡고, 칸은 그 이벤트를 받아 그린다.
/// </summary>
internal sealed class ToolAiPanel : Border
{
    private static readonly IBrush ErrorBrush = AppTheme.Brush(Color.FromRgb(240, 110, 110));
    private static readonly IBrush UserBubbleBrush = AppTheme.Brush(Color.FromRgb(50, 66, 88));
    private static readonly FontFamily MonoFont = new("Menlo, Consolas, DejaVu Sans Mono, monospace");

    private readonly ToolAiPanelSpec _spec;
    /// <summary>세션·차례·지금 대화와 저장(이 칸의 보관소 — AI 채팅의 <c>Chats</c>와 따로, <see cref="ToolAiPanelSpec.ChatFolder"/>).</summary>
    private readonly AiChatSession _ai;
    private readonly McpServer _mcp;
    private readonly AppSettings _settings;
    private readonly Action<AiProvider> _openChat;
    /// <summary>AI·모델 고르기(머리줄). AI 채팅 창과 같은 설정 값(<see cref="AiProvider.GetModel"/>)을 읽고 쓴다.</summary>
    private readonly AiModelPicker _picker;
    /// <summary>고르기 단추 옆 사용량 원(지금 AI의 문맥·사용 한도).</summary>
    private readonly UsageRing _usageRing = new();
    /// <summary>AI마다 지금 쓸 수 있는지와 머리줄 상태 글(확인할 때 채움).</summary>
    private readonly Dictionary<AiProvider, AiReadiness> _states = new();
    private readonly Dictionary<AiProvider, string> _statusTexts = new();
    private readonly HashSet<AiProvider> _checking = new();
    private readonly TextBlock _status;
    private readonly Button _newChat;
    private readonly Border _body = new();
    private readonly DockPanel _chatPanel;
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _messages = new() { Spacing = 6, Margin = new Thickness(8, 8) };
    /// <summary>새 대화 화면의 지난 대화 목록(안내 바로 아래, 대화를 시작하거나 열면 뺌).</summary>
    private readonly StackPanel _history = new() { Spacing = 4, Margin = new Thickness(0, 4, 0, 0) };
    private readonly TextBlock _thinking;
    private readonly ChatImageInput _imageInput;
    /// <summary>차례가 도는 동안 보낸 메시지(입력란 위 대기 줄) — 차례가 끝나면 차례로 보낸다.</summary>
    private readonly PendingMessages _pending;
    private readonly Button _send, _stop;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromMilliseconds(500) };

    /// <summary><see cref="_restored"/>: 마지막으로 보던 대화를 열었음(처음 쓸 수 있게 될 때 한 번).</summary>
    private bool _started, _restored, _shutdown, _renderPending;
    /// <summary>스트리밍 중인 답 글 보기(Claude만 조각으로 옴 — 글은 <see cref="AiChatSession.StreamText"/>).</summary>
    private MarkdownView? _stream;
    /// <summary>도는 도구 호출 → 도구 줄.</summary>
    private readonly Dictionary<AiChatSession.ToolCall, TextBlock> _toolLines = new();

    /// <param name="spec">이 칸이 다른 칸과 다른 것(제목·안내 글·MCP 범위·프롬프트·첨부 단추·대화 보관 폴더).</param>
    /// <param name="openChat">AI 채팅 창을 그 AI의 확인·로그인 화면으로 연다(CLI 설치·로그인 안내).</param>
    /// <param name="close">칸을 닫는다(머리줄의 닫기 단추).</param>
    public ToolAiPanel(ToolAiPanelSpec spec, McpServer mcp, AppSettings settings, Action<AiProvider> openChat, Action close)
    {
        _spec = spec;
        _ai = new AiChatSession(AiProvider.FromId(settings.ChatProvider), settings, new ChatSaveQueue(new ChatHistoryStore(Path.Combine(Platform.AppFolder, spec.ChatFolder))),
            spec.ChatFolder, saveLastOpen: true, info => info.Name);
        _mcp = mcp;
        _settings = settings;
        _openChat = openChat;

        Background = AppTheme.PanelBrush;
        BorderBrush = AppTheme.BorderBrush;
        BorderThickness = new Thickness(1);
        // 대상 도움말(F1): 효과 만들기는 칸 = "효과 만들기"의 AI 칸 절, 머리줄 = 그 항목, 대화·입력 = ㉖, 첨부 단추 = ㉗, 모델·보내기 = ㉘, 대기 줄 = 그 항목.
        // 자리 글이 없는 칸(3D 모델)은 모두 그 도구의 쪽으로
        Help(this, "AI panel");

        // ── 머리줄: 제목 · 새 대화 · 닫기, 그 아래 AI·모델 고르기 · 사용량, 맨 아래 상태 글.
        // 칸 폭(380px)에 제목과 모델 이름이 한 줄로 다 들어가지 않는 언어가 많아(영어 "Effect Maker AI" 등) 두 줄로 나눈다
        _picker = new AiModelPicker(settings, AiProvider.All, _ai.Provider, p => _states.GetValueOrDefault(p), p => _ = CheckAsync(p), openChat)
        {
            MaxWidth = 300,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _picker.Picked += OnPicked;
        _picker.EffortChanged += p => AddLine(UiStrings.FormatChat_EffortChanged(level: AiModelPicker.EffortName(p.GetEffort(settings))), error: false);
        _ai.UsageChanged += p =>
        {
            if (ReferenceEquals(p, _ai.Provider)) _usageRing.Show(_ai.UsageOf(p));
        };
        _newChat = Ui.Button(UiStrings.S_ChatWindow_ChatWindow_ACBC4AE706, (_, _) => NewConversation()).Tip(spec.NewChatTip);
        var closeButton = Ui.IconButton(VectorIcon.X, UiStrings.EffectMakerAi_CloseTip, (_, _) => close(), size: 12);
        var titleIcon = Ui.Icon(VectorIcon.Bot, 13);
        titleIcon.Margin = new Thickness(0, 0, 5, 0);
        DockPanel.SetDock(titleIcon, Dock.Left);
        var titleText = new TextBlock { Text = spec.Title, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var title = new DockPanel { LastChildFill = true, VerticalAlignment = VerticalAlignment.Center, Children = { titleIcon, titleText } };
        var headerRow = new DockPanel { LastChildFill = true };
        var headerButtons = Ui.Row(_newChat, closeButton);
        DockPanel.SetDock(headerButtons, Dock.Right);
        headerRow.Children.Add(headerButtons);
        headerRow.Children.Add(title);
        var pickerRow = Ui.Row(_picker, _usageRing);
        pickerRow.HorizontalAlignment = HorizontalAlignment.Left;
        pickerRow.Margin = new Thickness(0, 4, 0, 0);
        _status = new TextBlock { Foreground = AppTheme.DimTextBrush, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 2, 2, 0) };
        var header = new Border
        {
            Background = AppTheme.BackBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(6, 4),
            Child = new StackPanel { Children = { headerRow, pickerRow, _status } },
        };
        Help(header, "The header has the AI list");
        DockPanel.SetDock(header, Dock.Top);

        // ── 채팅 화면: 대화(안내 글로 시작) + 그림 칩 입력란·첨부 단추·보내기/멈춤
        _scroll = Help(Ui.ScrollHost(_messages), "Send the effect you want");
        _thinking = new TextBlock { Foreground = AppTheme.DimTextBrush, FontStyle = FontStyle.Italic, Margin = new Thickness(2), TextWrapping = TextWrapping.Wrap };
        _imageInput = Help(new ChatImageInput(spec.Watermark), "Send the effect you want");
        _imageInput.Input.AddHandler(InputElement.KeyDownEvent, OnInputKeyDown, RoutingStrategies.Tunnel);
        _pending = Help(new PendingMessages(_imageInput), "Pressing Enter or Send while the AI's turn is running");
        // 지금 보내기: 도는 차례를 멈추면 차례 끝에서 맨 앞 메시지가 나간다. 도는 차례가 없으면 바로.
        _pending.SendNowRequested += () =>
        {
            if (_ai.IsRunning) StopTurn();
            else SendQueued();
        };
        var attachFile = Ui.IconButton(VectorIcon.FolderOpen, UiStrings.S_ChatWindow_ChatTab_046C36A571, (_, _) => _imageInput.AttachFile());
        var attachButtons = Ui.Row(attachFile);
        for (int i = 0; i < spec.Attachments.Count; i++)
        {
            int index = i;
            attachButtons.Children.Add(Ui.IconButton(spec.Attachments[i].Icon, spec.Attachments[i].Tip, (_, _) => Attach(index)));
        }
        Help(attachButtons, "The three buttons under the input attach");
        _send = Ui.Button(VectorIcon.ArrowUp, UiStrings.S_ChatWindow_ChatTab_CF5843D1B0, (_, _) => Send()).Tip("Enter");
        _stop = Ui.Button(VectorIcon.Square, UiStrings.S_ChatWindow_ChatTab_1CB431966C, (_, _) => StopTurn());
        _stop.IsVisible = false;
        var sendButtons = Ui.Row(_send, _stop);
        Help(_picker, "The model list left of Send");
        var buttons = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        DockPanel.SetDock(sendButtons, Dock.Right);
        DockPanel.SetDock(attachButtons, Dock.Left);
        buttons.Children.Add(sendButtons);
        buttons.Children.Add(attachButtons);
        buttons.Children.Add(new Control());
        var inputArea = new Border
        {
            Background = AppTheme.BackBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(6),
            Child = new StackPanel { Children = { _pending, _imageInput, buttons } },
        };
        DockPanel.SetDock(inputArea, Dock.Bottom);
        _chatPanel = new DockPanel { Children = { inputArea, _scroll } };
        AddIntro();

        Child = new DockPanel { Children = { header, _body } };
        _clock.Tick += (_, _) => UpdateThinking();
        HookChat();
        UpdateInputState();
    }

    /// <summary>
    /// 효과 만들기 창의 AI 칸: AI가 효과 규칙(<see cref="Chickxel.Core.Scripting.ScriptEffectGuide"/>)에 맞는 원문을 효과 만들기 편집기에 쓴다
    /// (시스템 프롬프트 <see cref="AiCli.EffectMakerSystemPrompt"/>, 대화의 첫 메시지 앞에 규칙·API <see cref="AiCli.EffectMakerGuidePrefix"/>).
    /// 범위 <see cref="McpScope.EffectMaker"/>: 열린 문서를 보기만 하고 편집기 원문만 고친다 — 바뀐 원문은 편집기의 실행취소로 되돌린다.
    /// </summary>
    /// <param name="canvasImage">열린 문서의 지금 프레임 합성(없으면 null) — "캔버스 첨부".</param>
    /// <param name="previewFrame">효과 만들기 미리보기에 보이는 칸(없으면 null) — "미리보기 첨부".</param>
    public static ToolAiPanel ForEffectMaker(McpServer mcp, AppSettings settings, Action<AiProvider> openChat, Action close, Func<PixelImage?> canvasImage, Func<PixelImage?> previewFrame)
        => new(new ToolAiPanelSpec
        {
            ChatFolder = "EffectMakerChats",
            HelpPage = "screen-effect-maker-ai",
            HelpAnchors = true,
            Title = UiStrings.EffectMakerAi_Title,
            Intro = UiStrings.EffectMakerAi_Intro,
            Watermark = UiStrings.EffectMakerAi_Watermark,
            NewChatTip = UiStrings.EffectMakerAi_NewChatTip,
            Scope = McpScope.EffectMaker,
            SystemPrompt = () => AiCli.EffectMakerSystemPrompt,
            GuidePrefix = AiCli.EffectMakerGuidePrefix,
            Attachments =
            [
                new ToolAiAttachment(VectorIcon.Image, UiStrings.EffectMakerAi_AttachCanvasTip, canvasImage, UiStrings.S_ChatWindow_AttachCanvas_F7C294FC0C),
                new ToolAiAttachment(VectorIcon.Film, UiStrings.EffectMakerAi_AttachPreviewTip, previewFrame, UiStrings.EffectMakerAi_NoPreview),
            ],
        }, mcp, settings, openChat, close);

    /// <summary>
    /// 3D 모델 탭의 AI 칸: 사용자가 부탁한 3D 모델을 AI가 직접 만들어(OBJ + 재질 색) 탭에 불러오고, 픽셀 결과를 보며 고친다
    /// (시스템 프롬프트 <see cref="AiCli.ModelMakerSystemPrompt"/> — 좌표·크기·삼각형 예산·재질 규칙 포함). 범위 <see cref="McpScope.ModelMaker"/>:
    /// 열린 그림은 보기만 하고 3D 모델 탭의 모델과 보기(카메라·빛·크기)만 바꾼다.
    /// </summary>
    /// <param name="canvasImage">열린 문서의 지금 프레임 합성(없으면 null) — "캔버스 첨부"(이 그림을 3D로 만들어 달라고 할 때).</param>
    /// <param name="pixelResult">3D 모델 탭의 픽셀 결과 칸에 보이는 그림(없으면 null) — "결과 첨부".</param>
    public static ToolAiPanel ForModelMaker(McpServer mcp, AppSettings settings, Action<AiProvider> openChat, Action close, Func<PixelImage?> canvasImage, Func<PixelImage?> pixelResult)
        => new(new ToolAiPanelSpec
        {
            ChatFolder = "ModelMakerChats",
            HelpPage = "model-import",
            HelpAnchors = false,
            Title = UiStrings.ModelAi_Title,
            Intro = UiStrings.ModelAi_Intro,
            Watermark = UiStrings.ModelAi_Watermark,
            NewChatTip = UiStrings.ModelAi_NewChatTip,
            Scope = McpScope.ModelMaker,
            SystemPrompt = () => AiCli.ModelMakerSystemPrompt,
            GuidePrefix = null,
            Attachments =
            [
                new ToolAiAttachment(VectorIcon.Image, UiStrings.EffectMakerAi_AttachCanvasTip, canvasImage, UiStrings.S_ChatWindow_AttachCanvas_F7C294FC0C),
                new ToolAiAttachment(VectorIcon.Sphere, UiStrings.ModelAi_AttachResultTip, pixelResult, UiStrings.ModelAi_NoResult),
            ],
        }, mcp, settings, openChat, close);

    /// <summary>
    /// 기능 제작의 붓 모양 AI 칸: 사용자가 부탁한 브러시 모양을 AI가 칸마다 불투명도로 그려 넣고(<c>set_brush_tip_maker</c>) 견본 획을 보며 고친다
    /// (시스템 프롬프트 <see cref="AiCli.TipMakerSystemPrompt"/>). 범위 <see cref="McpScope.TipMaker"/>: 열린 그림은 보기만 하고 그리는 모양만 바꾼다.
    /// </summary>
    /// <param name="canvasImage">열린 문서의 지금 프레임 합성(없으면 null) — "캔버스 첨부".</param>
    /// <param name="tipImage">그리는 모양(다 투명하면 null) — "모양 첨부".</param>
    public static ToolAiPanel ForTipMaker(McpServer mcp, AppSettings settings, Action<AiProvider> openChat, Action close, Func<PixelImage?> canvasImage, Func<PixelImage?> tipImage)
        => new(new ToolAiPanelSpec
        {
            ChatFolder = "TipMakerChats",
            HelpPage = "screen-brush-tip-maker",
            HelpAnchors = false,
            Title = UiStrings.TipMakerAi_Title,
            Intro = UiStrings.TipMakerAi_Intro,
            Watermark = UiStrings.TipMakerAi_Watermark,
            NewChatTip = UiStrings.EffectMakerAi_NewChatTip,
            Scope = McpScope.TipMaker,
            SystemPrompt = () => AiCli.TipMakerSystemPrompt,
            GuidePrefix = null,
            Attachments =
            [
                new ToolAiAttachment(VectorIcon.Image, UiStrings.EffectMakerAi_AttachCanvasTip, canvasImage, UiStrings.S_ChatWindow_AttachCanvas_F7C294FC0C),
                new ToolAiAttachment(VectorIcon.Brush, UiStrings.TipMakerAi_AttachTipTip, tipImage, UiStrings.TipMakerAi_NoTip),
            ],
        }, mcp, settings, openChat, close);

    /// <summary>
    /// 기능 제작의 브러시 AI 칸: 사용자가 말한 브러시를 AI가 고른 브러시의 값으로 맞추고(<c>set_brush_maker</c>) 견본 획을 보며 고친다
    /// (시스템 프롬프트 <see cref="AiCli.BrushMakerSystemPrompt"/>). 범위 <see cref="McpScope.BrushMaker"/>: 열린 그림은 보기만 하고 브러시 값만 바꾼다.
    /// </summary>
    /// <param name="canvasImage">열린 문서의 지금 프레임 합성(없으면 null) — "캔버스 첨부".</param>
    /// <param name="brushImage">고른 브러시로 그은 견본 획 — "브러시 첨부".</param>
    public static ToolAiPanel ForBrushMaker(McpServer mcp, AppSettings settings, Action<AiProvider> openChat, Action close, Func<PixelImage?> canvasImage, Func<PixelImage?> brushImage)
        => new(new ToolAiPanelSpec
        {
            ChatFolder = "BrushMakerChats",
            HelpPage = "screen-brush-maker",
            HelpAnchors = false,
            Title = UiStrings.BrushMakerAi_Title,
            Intro = UiStrings.BrushMakerAi_Intro,
            Watermark = UiStrings.BrushMakerAi_Watermark,
            NewChatTip = UiStrings.EffectMakerAi_NewChatTip,
            Scope = McpScope.BrushMaker,
            SystemPrompt = () => AiCli.BrushMakerSystemPrompt,
            GuidePrefix = null,
            Attachments =
            [
                new ToolAiAttachment(VectorIcon.Image, UiStrings.EffectMakerAi_AttachCanvasTip, canvasImage, UiStrings.S_ChatWindow_AttachCanvas_F7C294FC0C),
                new ToolAiAttachment(VectorIcon.Brush, UiStrings.BrushMakerAi_AttachBrushTip, brushImage, UiStrings.BrushMakerAi_NoBrush),
            ],
        }, mcp, settings, openChat, close);

    /// <summary>
    /// VFX 탭의 AI 칸: 사용자가 말한 파티클 효과를 AI가 VFX 도구로 탭의 효과에 만들고(<c>set_vfx</c> 등) 미리보기 띠를 보며 고친다
    /// (시스템 프롬프트 <see cref="AiCli.VfxSystemPrompt"/>). 범위 <see cref="McpScope.Vfx"/>: 열린 그림은 보기만 하고 탭의 효과만 바꾼다.
    /// </summary>
    /// <param name="canvasImage">열린 문서의 지금 프레임 합성(없으면 null) — "캔버스 첨부".</param>
    /// <param name="previewImage">효과 미리보기 한 장(없으면 null) — "미리보기 첨부".</param>
    public static ToolAiPanel ForVfx(McpServer mcp, AppSettings settings, Action<AiProvider> openChat, Action close, Func<PixelImage?> canvasImage, Func<PixelImage?> previewImage)
        => new(new ToolAiPanelSpec
        {
            ChatFolder = "VfxChats",
            HelpPage = "vfx",
            HelpAnchors = false,
            Title = UiStrings.VfxAi_Title,
            Intro = UiStrings.VfxAi_Intro,
            Watermark = UiStrings.VfxAi_Watermark,
            NewChatTip = UiStrings.EffectMakerAi_NewChatTip,
            Scope = McpScope.Vfx,
            SystemPrompt = () => AiCli.VfxSystemPrompt,
            GuidePrefix = null,
            Attachments =
            [
                new ToolAiAttachment(VectorIcon.Image, UiStrings.EffectMakerAi_AttachCanvasTip, canvasImage, UiStrings.S_ChatWindow_AttachCanvas_F7C294FC0C),
                new ToolAiAttachment(VectorIcon.Film, UiStrings.VfxAi_AttachPreviewTip, previewImage, UiStrings.VfxAi_NoPreview),
            ],
        }, mcp, settings, openChat, close);

    /// <summary>대상 도움말(F1) 자리: 칸에 자리 글이 있으면(<see cref="ToolAiPanelSpec.HelpAnchors"/>) 그 글로, 없으면 칸의 쪽으로.</summary>
    private T Help<T>(T control, string anchor) where T : Control
        => control.HelpAt(_spec.HelpPage, anchor: _spec.HelpAnchors ? anchor : null);

    /// <summary>칸이 보이게 됨: 처음이면 지금 AI의 CLI·로그인 확인을 시작하고, 채팅 중이면 입력란에 포커스.</summary>
    public void Activate()
    {
        if (_shutdown) return;
        if (!_started)
        {
            _started = true;
            _ = CheckAsync(_ai.Provider);
        }
        else if (ReferenceEquals(_body.Child, _chatPanel)) FocusInput();
    }

    /// <summary>창을 닫을 때: 도는 차례를 멈추고 AI 프로세스를 끝낸다.</summary>
    public void Shutdown()
    {
        if (_shutdown) return;
        StopTurn();
        _shutdown = true;
        _clock.Stop();
        _ai.Close();
    }

    /// <summary>시험용(화면 점검 하네스): CLI 확인·로그인 없이 주어진 세션으로 지금 AI의 채팅 화면을 연다.</summary>
    internal void ShowChatWithoutCli(IChatSession session)
    {
        _started = _restored = true;
        var provider = _ai.Provider;
        _ai.Attach(provider, session, provider.Locate(_settings));
        _states[provider] = AiReadiness.Ready;
        _statusTexts[provider] = provider.Name;
        ShowCurrent();
    }

    // ───────────── 확인(설치 → 로그인 → 채팅) ─────────────

    /// <summary>그 AI의 CLI·로그인을 확인하고(쓸 수 있으면 세션을 띄움) 고르기 칸을 고친다. 지금 AI면 칸 몸통도 맞춘다.</summary>
    private async Task CheckAsync(AiProvider provider)
    {
        if (_shutdown || !_checking.Add(provider)) return;
        try
        {
            SetState(provider, AiReadiness.Checking, UiStrings.S_ChatWindow_CheckAsync_F75B2590E0);
            var path = provider.Locate(_settings);
            if (path is null)
            {
                _ai.DropSession(provider);
                SetState(provider, AiReadiness.NoCli, provider.ProductName);
                return;
            }
            var status = await provider.GetAuthStatusAsync(path);
            if (_shutdown) return;
            if (!status.LoggedIn)
            {
                SetState(provider, AiReadiness.NeedsLogin, provider.ProductName);
                return;
            }
            if (_ai.CliPathOf(provider) != path) _ai.DropSession(provider);
            if (_ai.SessionOf(provider) is null) _ai.Attach(provider, provider.CreateSession(path, _mcp, _spec.SystemPrompt, _spec.Scope), path);
            var who = status.Describe();
            SetState(provider, AiReadiness.Ready, who.Length > 0 ? $"{provider.Name} · {who}" : provider.Name);
        }
        finally
        {
            _checking.Remove(provider);
        }
    }

    private void SetState(AiProvider provider, AiReadiness state, string status)
    {
        _states[provider] = state;
        _statusTexts[provider] = status;
        _picker.Refresh();
        if (ReferenceEquals(provider, _ai.Provider)) ShowCurrent();
    }

    /// <summary>
    /// 칸 몸통을 지금 AI에 맞춘다: 쓸 수 있으면 대화(처음이면 마지막으로 보던 대화를 엶), 확인 중이면 그 글, 아니면 안내와 "AI 채팅 열기"·"다시 확인".
    /// </summary>
    private void ShowCurrent()
    {
        var provider = _ai.Provider;
        _status.Text = _statusTexts.GetValueOrDefault(provider) ?? "";
        switch (_states.GetValueOrDefault(provider))
        {
            case AiReadiness.Ready:
                if (!_restored)
                {
                    _restored = true;
                    if (_ai.Chat is null && _ai.LoadLastOpen() is { } saved) OpenChat(saved);
                }
                _body.Child = _chatPanel;
                UpdateInputState();
                FocusInput();
                break;
            case AiReadiness.NoCli:
                ShowSetup(UiStrings.FormatEffectMakerAi_NoCli(product: provider.ProductName));
                break;
            case AiReadiness.NeedsLogin:
                ShowSetup(UiStrings.FormatEffectMakerAi_NeedLogin(product: provider.ProductName));
                break;
            default:
                _body.Child = CenterText(string.Format(CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_CheckAsync_CA460A15B1, provider.ProductName));
                break;
        }
        UpdateInputState();
    }

    /// <summary>CLI가 없거나 로그인이 필요함: 안내와 "AI 채팅 열기"(설치·로그인은 채팅 창에서)·"다시 확인".</summary>
    private void ShowSetup(string message)
    {
        var provider = _ai.Provider;
        var open = Ui.Button(VectorIcon.Bot, UiStrings.EffectMakerAi_OpenChat, (_, _) => _openChat(provider));
        var recheck = Ui.Button(VectorIcon.Refresh, UiStrings.EffectMakerAi_Recheck, async (_, _) => await CheckAsync(provider));
        _body.Child = new StackPanel
        {
            Margin = new Thickness(12),
            Spacing = 8,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.TextBrush },
                Ui.Row(open, recheck),
            },
        };
    }

    private static TextBlock CenterText(string text) => new()
    {
        Text = text,
        Foreground = AppTheme.DimTextBrush,
        TextWrapping = TextWrapping.Wrap,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(12),
    };

    /// <summary>
    /// 고르기 칸에서 AI·모델을 고름(설정에는 이미 남음): AI를 바꿨으면 다음 메시지부터 그 AI가 같은 대화를 이어 받고(도는 차례는 그대로), 몸통을 그 AI에 맞춘다.
    /// </summary>
    private void OnPicked(AiProvider provider, bool providerChanged)
    {
        if (_shutdown) return;
        var model = AiModelPicker.ModelLabel(_settings, provider, provider.GetModel(_settings));
        if (!providerChanged)
        {
            AddLine(string.Format(CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_OnModelChanged_C640BCC05A, model), error: false);
            return;
        }
        _ai.Provider = provider;
        _usageRing.Show(_ai.UsageOf(provider));
        _settings.ChatProvider = provider.Id;
        _settings.Save();
        if (_ai.Chat is not null) AddLine(UiStrings.FormatChat_ProviderSwitched(name: provider.Name, model: model), error: false);
        if (_states.GetValueOrDefault(provider) == AiReadiness.Unknown) _ = CheckAsync(provider);
        else ShowCurrent();
    }

    /// <summary>세션·차례 이벤트를 받아 대화에 그린다(이벤트는 지금 세션 것만 옴).</summary>
    private void HookChat()
    {
        _ai.StreamOpened += BeginStream;
        _ai.StreamChanged += ScheduleStreamRender;
        _ai.StreamClosed += text =>
        {
            if (_stream is { } view && text.Length > 0) view.SetText(text);
            _stream = null;
        };
        _ai.Answer += text =>
        {
            if (_stream is { } view)
            {
                view.SetText(text);
                _stream = null;
            }
            else AddItem(Answer(text));
        };
        _ai.ToolStarted += (_, call) =>
        {
            var line = new TextBlock { Text = call.Item.Text, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, TextWrapping = TextWrapping.Wrap };
            _toolLines[call] = line;
            AddItem(ToolRow(line));
        };
        _ai.ToolFinished += (info, call) =>
        {
            if (call is null || !_toolLines.Remove(call, out var line)) return;
            if (info.IsError)
            {
                line.Foreground = ErrorBrush;
                if (info.Text.Length > 0) line.Text += $" - {info.Text}";
            }
            line.Text += $" ({ChatTurnFooter.Seconds(call.Elapsed.TotalSeconds)})";
            call.Item.Text = line.Text;
            call.Item.Error = info.IsError;
        };
        _ai.TurnEnding += error =>
        {
            _clock.Stop();
            _messages.Children.Remove(_thinking);
            if (error is not null) AddLine(error, error: true);
        };
        _ai.TurnEnded += (_, _, footer) =>
        {
            _toolLines.Clear();
            AddItem(FooterLine(footer));
            UpdateInputState();
            // 기다리던 메시지는 이 차례를 다 그린 뒤에 보낸다(멈춤으로 끝났어도 — 방향을 바꾸려고 멈춘 경우가 많음).
            if (_pending.Count > 0) Dispatcher.UIThread.Post(SendQueued);
        };
        _ai.Problem += text => AddLine(text, error: true);
        _ai.Notice += text => AddLine(text, error: false);
        _ai.McpProblem += text => AddLine(text, error: true);
        _ai.LoginLost += provider => _ = CheckAsync(provider);
        _ai.ModelRemembered += _ => _picker.Refresh();
        _ai.SaveFailed += message => AddLine(message, error: true, record: false);
    }

    // ───────────── 보내기·차례 ─────────────

    /// <summary>Enter = 보내기(칩 자판·그림 붙여넣기는 <see cref="ChatImageInput"/>이 먼저 처리, Shift+Enter = 줄바꿈).</summary>
    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers.HasFlag(KeyModifiers.Shift)) return;
        e.Handled = true;
        // 한글 조합 중이던 글자가 먼저 들어가도록 한 박자 늦게 보낸다.
        Dispatcher.UIThread.Post(Send, DispatcherPriority.Background);
    }

    /// <summary>칸이 정한 <paramref name="index"/>번째 첨부(캔버스·미리보기 등)를 칩으로 붙인다(픽셀 아트 — 정수 배로 키워 보냄). 그림이 없으면 그 안내.</summary>
    private void Attach(int index)
    {
        var attachment = _spec.Attachments[index];
        if (attachment.Image() is not { } image)
        {
            Ui.Warn(this, attachment.Missing);
            return;
        }
        _imageInput.AttachImage(image, pixelArt: true);
    }

    /// <summary>입력란의 메시지를 보낸다. 차례가 도는 중이면 대기 줄에 넣고 차례가 끝나면 보낸다.</summary>
    private void Send()
    {
        if (_ai.Session is null || _shutdown) return;
        if (_ai.IsRunning)
        {
            _pending.AddFromInput();
            return;
        }
        var text = _imageInput.StoredText();
        var attachments = _imageInput.Attachments.ToList();
        if (text.Length == 0 && attachments.Count == 0) return;
        if (SendMessage(text, attachments)) _imageInput.Clear();
    }

    /// <summary>차례가 끝났으면 대기 줄의 다음 메시지를 보낸다(보내지 못하면 입력란이 비어 있을 때 그리로 되돌림).</summary>
    private void SendQueued()
    {
        if (_ai.IsRunning || _ai.Session is null || _shutdown || _pending.TakeNext() is not { } next) return;
        if (!SendMessage(next.Text, next.Attachments) && _imageInput.StoredText().Length == 0 && _imageInput.Attachments.Count == 0)
            _imageInput.Restore(next.Text, next.Attachments);
    }

    /// <summary>메시지 하나로 새 차례를 연다. 보냈으면 true.</summary>
    private bool SendMessage(string text, IReadOnlyList<ChatAttachment> attachments)
    {
        if (_ai.Session is not { } session) return false;
        // 설정에서 CLI 경로를 바꿨으면 다시 확인한다(보내지 않음 — AI 채팅처럼 알리고, 확인 뒤 다시 보냄).
        var provider = _ai.Provider;
        if (_ai.CliPathOf(provider) is not null && _ai.CliPathChanged(provider))
        {
            AddLine(UiStrings.Chat_CliPathChanged, error: false);
            _ = CheckAsync(provider);
            return false;
        }
        // 이 대화를 새 CLI 세션으로 시작하면(새 대화·처음 쓰는 AI) 규칙·API를 앞에 붙인다(보지 못한 대화 정리는 AiChatSession이 붙임).
        var modelText = ChatImageTokens.ToModel(text);
        var message = _ai.NextTurnIsFresh && _spec.GuidePrefix is { } prefix ? prefix() + modelText : modelText;
        if (_ai.StartTurn(message, attachments) is { } error)
        {
            AddLine(error, error: true);
            return false;
        }
        _messages.Children.Remove(_history);
        _ai.RecordUser(text, attachments);
        AddItem(UserBubble(text, [.. attachments.Select(a => (Bitmap?)a.Thumb)]));
        _toolLines.Clear();
        _messages.Children.Add(_thinking);
        UpdateThinking();
        _clock.Start();
        UpdateInputState();
        return true;
    }

    private void StopTurn() => _ai.StopTurn();

    /// <summary>
    /// 새 대화: 도는 차례를 멈추고 세션의 대화를 잊는다(다음 메시지에 규칙·API를 다시 붙임). 지금 대화는 저장된 채로 두고 지난 대화 목록을 보인다. 편집기 원문은 그대로.
    /// </summary>
    private void NewConversation()
    {
        _pending.ClearAll();
        StopTurn();
        _ai.NewChat();
        _ai.RememberOpen(null);
        ClearTranscript();
        FocusInput();
    }

    // ───────────── 저장한 대화 ─────────────

    /// <summary>
    /// 저장한 대화를 연다: 줄을 다시 그린다. 지금 고른 AI가 이어 받는다 — 그 AI가 이 대화에서 쓰던 세션이 있으면 이어 가고,
    /// 없으면 다음 메시지에 규칙·API와 지금까지의 대화 정리를 붙여 새 세션으로 보낸다.
    /// </summary>
    private void OpenChat(SavedChat chat)
    {
        _pending.ClearAll();
        StopTurn();
        _ai.OpenChat(chat);
        _stream = null;
        _toolLines.Clear();
        _messages.Children.Clear();
        AddIntro(history: false);
        foreach (var item in chat.Items) RenderSaved(item);
        AddLine(_ai.NextTurnIsFresh && ChatRecap.HasTurns(chat.Items) ? UiStrings.FormatChat_History_Handoff(name: _ai.Provider.Name) : UiStrings.EffectMakerAi_HistoryOpened,
            error: false, record: false);
        _ai.RememberOpen(chat.Id);
        FocusInput();
    }

    /// <summary>저장한 줄 하나를 그린다(이 칸이 남기는 종류만).</summary>
    private void RenderSaved(ChatItem item)
    {
        switch (item.Kind)
        {
            case ChatItemKind.User:
                AddItem(UserBubble(item.Text, [.. (item.Images ?? []).Select(data => data.Length > 0 ? ChatHistoryViews.DecodeImage(data) : null)]));
                break;
            case ChatItemKind.Assistant:
                AddItem(Answer(item.Text));
                break;
            case ChatItemKind.Tool:
                AddItem(ToolRow(new TextBlock
                {
                    Text = item.Text, Foreground = item.Error ? ErrorBrush : AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, TextWrapping = TextWrapping.Wrap,
                }));
                break;
            case ChatItemKind.Notice:
            case ChatItemKind.Error:
                AddLine(item.Text, item.Kind == ChatItemKind.Error, record: false);
                break;
            case ChatItemKind.Footer:
                AddItem(FooterLine(item.Text));
                break;
        }
    }

    /// <summary>새 대화 화면의 지난 대화 목록을 다시 그린다(즐겨찾기 먼저, 그다음 최근에 고친 순 — 없으면 비움).</summary>
    private void RefreshHistory()
    {
        _history.Children.Clear();
        var chats = _ai.ListChats();
        if (chats.Count == 0) return;
        _history.Children.Add(new TextBlock { Text = UiStrings.Chat_History_Title, FontWeight = FontWeight.Bold, Foreground = AppTheme.TextBrush, Margin = new Thickness(2, 0, 0, 2) });
        foreach (var c in chats)
            _history.Children.Add(ChatHistoryViews.Row(c, AiModelPicker.ChatLabel(_settings, c), () => OpenSaved(c.Id), () => ToggleFavorite(c), () => DeleteSaved(c), helpPage: null));
    }

    private void OpenSaved(string id)
    {
        if (_ai.Load(id) is { } chat) OpenChat(chat);
        else RefreshHistory();
    }

    private void ToggleFavorite(ChatSummary c)
    {
        if (_ai.ToggleFavorite(c) is { } error) Ui.Error(this, error);
        RefreshHistory();
    }

    private void DeleteSaved(ChatSummary c)
    {
        var title = c.Title.Length > 0 ? c.Title : UiStrings.Chat_History_ImageTitle;
        if (Ui.Ask(this, UiStrings.FormatChat_History_DeleteAsk(title: title), UiStrings.Chat_History_DeleteTitle, MessageButtons.YesNo, MessageIcon.Question)
            != DialogResult.Yes) return;
        _ai.Delete(c.Id);
        RefreshHistory();
    }

    private void UpdateInputState()
    {
        bool ready = _ai.Session is not null && !_shutdown;
        // 도는 동안에도 보내기를 둔다(대기 줄에 넣음 — 좁은 칸이라 아이콘만).
        _stop.IsVisible = _ai.IsRunning;
        _send.Content = _ai.IsRunning ? Ui.Icon(VectorIcon.ArrowUp) : Ui.IconLabel(VectorIcon.ArrowUp, UiStrings.S_ChatWindow_ChatTab_CF5843D1B0);
        _send.Tip(_ai.IsRunning ? UiStrings.Chat_SendQueuesTip : "Enter");
        _send.IsEnabled = ready;
        _newChat.IsEnabled = ready;
    }

    private void UpdateThinking()
        => _thinking.Text = UiStrings.FormatEffectMakerAi_Working(seconds: ((int)_ai.TurnElapsed.TotalSeconds).ToString(CultureInfo.CurrentCulture));

    private void FocusInput() => _imageInput.FocusInput();

    // ───────────── 대화 그리기 ─────────────

    /// <summary>머리 안내 글. <paramref name="history"/>면 그 아래에 지난 대화 목록(새 대화 화면).</summary>
    private void AddIntro(bool history = true)
    {
        _messages.Children.Add(new TextBlock
        {
            Text = _spec.Intro,
            TextWrapping = TextWrapping.Wrap,
            Foreground = AppTheme.DimTextBrush,
            Margin = new Thickness(2, 0, 2, 4),
        });
        if (!history) return;
        RefreshHistory();
        _messages.Children.Add(_history);
    }

    /// <summary>대화 화면을 새 대화 화면(안내 + 지난 대화 목록)으로 비운다(지금 대화·세션은 부르는 쪽이 정함).</summary>
    private void ClearTranscript()
    {
        _stream = null;
        _toolLines.Clear();
        _messages.Children.Clear();
        AddIntro();
    }

    /// <summary>대화 끝("생각 중…" 앞)에 붙이고 끝까지 내린다.</summary>
    private void AddItem(Control c)
    {
        int at = _messages.Children.IndexOf(_thinking);
        if (at >= 0) _messages.Children.Insert(at, c);
        else _messages.Children.Add(c);
        Dispatcher.UIThread.Post(() => _scroll.ScrollToEnd(), DispatcherPriority.Background);
    }

    private void AddLine(string text, bool error, bool record = true)
    {
        AddItem(new SelectableTextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Foreground = error ? ErrorBrush : AppTheme.DimTextBrush,
            FontSize = AppTheme.SmallFontSize,
        });
        if (record) _ai.Record(new ChatItem { Kind = error ? ChatItemKind.Error : ChatItemKind.Notice, Text = text });
    }

    private static Control ToolRow(TextBlock line) => Ui.Row(Ui.Icon(VectorIcon.Code, 11), line);

    private static TextBlock FooterLine(string text)
        => new() { Text = text, Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize, HorizontalAlignment = HorizontalAlignment.Right };

    /// <summary>사용자 말풍선: 글 사이 그림 칩(작은 미리보기 + 번호, 누르면 크게 보기)은 AI 채팅 창과 같은 모양(저장한 대화는 미리보기를 못 읽은 그림이 null).</summary>
    private static Control UserBubble(string text, IReadOnlyList<Bitmap?> images) => new Border
    {
        Background = UserBubbleBrush,
        CornerRadius = new CornerRadius(6),
        Margin = new Thickness(24, 2, 0, 2),
        HorizontalAlignment = HorizontalAlignment.Right,
        Child = ChatImages.BubbleText(text, images),
    };

    private static MarkdownView Answer(string text)
    {
        var view = new MarkdownView(MonoFont, OpenLink);
        view.SetText(text);
        return view;
    }

    /// <summary>답 글 블록을 새로 연다(앞 블록은 <see cref="AiChatSession.StreamClosed"/>로 이미 닫힘).</summary>
    private void BeginStream()
    {
        _stream = new MarkdownView(MonoFont, OpenLink);
        AddItem(_stream);
    }

    /// <summary>스트리밍 글을 모아 한 번에 그린다(조각마다 그리면 긴 답에서 느려짐).</summary>
    private void ScheduleStreamRender()
    {
        if (_renderPending) return;
        _renderPending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _renderPending = false;
            _stream?.SetText(_ai.StreamText);
        }, DispatcherPriority.Background);
    }

    private static void OpenLink(string url) => AiCli.OpenUrl(url);
}

/// <summary>
/// AI 칸(<see cref="ToolAiPanel"/>) 하나가 다른 칸과 다른 것: 대화 보관 폴더, 대상 도움말 쪽, 보이는 글, MCP 범위, 시스템 프롬프트, 첫 메시지 앞 안내, 첨부 단추(대화 보관 폴더 이름은 마지막으로 보던 대화 기억의 칸 이름으로도 씀).
/// </summary>
internal sealed record ToolAiPanelSpec
{
    /// <summary>대화 보관 폴더 이름(앱 폴더 아래 — AI 채팅의 <c>Chats</c>와 따로).</summary>
    public required string ChatFolder { get; init; }
    /// <summary>대상 도움말(F1) 쪽.</summary>
    public required string HelpPage { get; init; }
    /// <summary>쪽 안의 자리 글(칸·머리줄·입력·첨부·보내기 항목)이 있는지 — 없으면 칸 전체가 쪽 하나를 가리킨다.</summary>
    public bool HelpAnchors { get; init; }
    public required string Title { get; init; }
    /// <summary>새 대화 화면 머리 안내 글.</summary>
    public required string Intro { get; init; }
    /// <summary>입력란 안내 글(예시 부탁).</summary>
    public required string Watermark { get; init; }
    public required string NewChatTip { get; init; }
    /// <summary>CLI에 넘길 MCP 토큰의 범위(서버가 이 범위의 도구만 허락).</summary>
    public required McpScope Scope { get; init; }
    /// <summary>CLI를 띄울 때마다 부르는 시스템 프롬프트.</summary>
    public required Func<string> SystemPrompt { get; init; }
    /// <summary>대화의 첫 메시지 앞에 붙이는 안내(화면에는 보이지 않음, null = 붙이지 않음).</summary>
    public Func<string>? GuidePrefix { get; init; }
    /// <summary>입력란 아래 파일 첨부 단추 뒤에 놓는 첨부 단추들(차례대로).</summary>
    public IReadOnlyList<ToolAiAttachment> Attachments { get; init; } = [];
}

/// <summary>AI 칸의 첨부 단추 하나: 아이콘·풍선 글, 붙일 그림(없으면 null — 그때 <c>Missing</c>을 알림).</summary>
internal sealed record ToolAiAttachment(VectorIcon Icon, string Tip, Func<PixelImage?> Image, string Missing);
