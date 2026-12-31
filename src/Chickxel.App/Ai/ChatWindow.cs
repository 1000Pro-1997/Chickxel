using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia.Controls.Documents;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Chickxel.Core.AiDraw;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

/// <summary>
/// AI 채팅 창(메인 창에 딸린 도구 창). 사용자 컴퓨터의 AI CLI(Claude Code·Codex·Gemini CLI, API AI — <see cref="AiProvider"/>)와 그 로그인을 쓰고,
/// AI는 편집기 안 MCP 서버(<see cref="McpServer"/>)의 도구로 열린 그림을 고친다.
/// 대화는 AI와 상관없이 하나(<see cref="Conversation"/>)이고, 머리줄의 AI·모델 고르기(<see cref="AiModelPicker"/>)로 대화 중에 AI를 바꿔도 같은 대화가 이어진다
/// (새 AI는 보지 못한 대화를 정리해 받음 — <see cref="AiChatSession"/>). AI마다의 CLI 찾기 → 로그인은 연결(<see cref="ProviderLink"/>)이 맡고,
/// 로그인하지 않은 AI는 고르기 칸에서 로그인 단추로 그 화면을 연다. AI의 한 차례(turn)는 실행취소 한 단계로 묶이고,
/// 차례마다 캔버스 모습과 "이 단계 되돌리기/다시 적용" 단추가 붙는다.
/// 대화는 차례가 끝날 때마다 저장되고(<see cref="ChatHistoryStore"/> — 모든 AI의 대화가 한 목록), "새 대화"는 지난 대화 목록을 보여 주며(누르면 이어 감,
/// 입력란에 쓰면 새 대화), 마지막으로 보던 대화(또는 목록)를 다시 열 때 되살린다. "?" 단추는 대화 오른쪽에 도움말 칸
/// (AI가 할 수 있는 일·예시·요령)을 연다 — 창이 그만큼 오른쪽으로 부드럽게 넓어지고(최대화면 대화 칸이 좁아짐) 대화는 그대로 쓸 수 있다.
/// 그 옆 설정 단추는 같은 자리에 그리기 설정 칸(그리는 방식·생성 옵션 — <c>ChatWindow.DrawSettings.cs</c>)을 열며, 둘 중 하나만 열린다.
/// 그림 생성 도구(<see cref="PixelTools.CallAsync"/>)의 진행은 진행 줄에, 결과는 결과 칸(원본 · "변환하기"·"이미지 수정" 단추)으로 붙는다.
/// </summary>
public sealed partial class ChatWindow : Window
{
    private static readonly IBrush ErrorBrush = AppTheme.Brush(Color.FromRgb(240, 110, 110));
    private static readonly IBrush UserBubbleBrush = AppTheme.Brush(Color.FromRgb(50, 66, 88));
    private static readonly FontFamily MonoFont = new("Menlo, Consolas, DejaVu Sans Mono, monospace");
    private const int SnapshotMax = 240;
    /// <summary>저장하는 캔버스 모습의 긴 변 최대(이보다 큰 그림은 모습을 남기지 않음 — 큰 그림을 저장하지 않도록).</summary>
    private const int SavedSnapshotSide = 256;
    /// <summary>저장하는 AI 그리기 결과 그림(프레임을 나란히)의 긴 변 최대.</summary>
    private const int SavedAiDrawSide = 1024;
    /// <summary>머리줄 AI·모델 고르기 단추 너비: 자리가 넉넉하면 최대, 좁으면 최소까지 줄어든다(상태 글이 먼저 줄어듦).</summary>
    private const int PickerMinWidth = 120, PickerMaxWidth = 260;
    /// <summary>창 최소 너비: 머리줄(가장 좁은 고르기 단추·새 대화·설정·?)이 어느 화면 언어에서도 잘리지 않는 너비.</summary>
    private const int WindowMinWidth = 390;
    /// <summary>도움말 칸 너비(왼쪽 테두리 포함).</summary>
    private const double HelpPanelWidth = 340;
    /// <summary>도움말 칸을 끝까지 열고 닫는 시간(ms). 가던 중에 되돌리면 남은 거리만큼만 걸린다.</summary>
    private const double HelpAnimationMs = 220;

    private readonly EditorContext _ctx;
    private readonly McpServer _mcp;
    private readonly AppSettings _settings;

    private readonly TextBlock _status;
    /// <summary>AI·모델 고르기(모든 AI의 모델을 한 칸에서 — 로그인하지 않은 AI는 로그인 단추).</summary>
    private readonly AiModelPicker _picker;
    /// <summary>고르기 단추 옆 사용량 원(지금 AI의 문맥·사용 한도).</summary>
    private readonly UsageRing _usageRing = new();
    private readonly Button _newChat;
    /// <summary>"?" 단추: 눌려 있으면(켜짐) 도움말 칸이 열려 있다.</summary>
    private readonly ToggleButton _help;
    /// <summary>그리기 설정 단추: 눌려 있으면 설정 칸이 열려 있다(도움말 칸과 같은 자리 — 둘 중 하나만).</summary>
    private readonly ToggleButton _drawSettings;
    private readonly IconView _drawSettingsIcon;
    /// <summary>오른쪽 칸 안의 도움말·설정(보이는 하나만).</summary>
    private readonly Control _helpPanel, _drawPanel;
    /// <summary>한 단추를 켜며 다른 단추를 끄는 중(그 끔으로 칸을 닫지 않게).</summary>
    private bool _panelSyncing;
    /// <summary>저장한 대화(<c>&lt;설정 폴더&gt;/Chickxel/Chats</c> — 모든 AI가 한 목록)와 밀린 저장 줄.</summary>
    private readonly ChatSaveQueue _saves = new(new ChatHistoryStore(Path.Combine(Platform.AppFolder, ChatFolder)));
    /// <summary>대화 보관 폴더 이름(마지막으로 보던 대화 표의 칸 이름으로도 씀).</summary>
    private const string ChatFolder = "Chats";
    private readonly Border _body;

    // ── 도움말 칸(창 오른쪽)
    /// <summary>대화 칸 | 도움말 칸 두 열.</summary>
    private readonly Grid _root;
    /// <summary>도움말 칸 자리: 너비가 0~<see cref="HelpPanelWidth"/>로 늘고 줄며, 안의 칸은 늘 같은 너비라 잘려 드러난다.</summary>
    private readonly Border _helpHost;
    private readonly ScrollViewer _helpScroll = new();
    private readonly DispatcherTimer _helpTimer = new() { Interval = TimeSpan.FromMilliseconds(1000.0 / 60) };
    private readonly Stopwatch _helpClock = new();
    /// <summary>도움말 칸이 드러난 정도(0 = 닫힘, 1 = 다 열림)와, 움직이는 중이면 출발·도착 값과 걸리는 시간.</summary>
    private double _helpShown, _helpFrom, _helpTo, _helpMs;
    /// <summary>창 너비를 바꿔 열고 닫음(보통 창). false면 창은 그대로 두고 대화 칸이 좁아진다(최대화·전체 화면).</summary>
    private bool _helpResizes;
    /// <summary>도움말 칸 때문에 창이 넓어진 너비(DIP). 최대화 중에 열고 닫으면 보통 창으로 돌아올 때 맞춘다.</summary>
    private double _helpGrowth;
    /// <summary>창 너비를 바꾸는 동안 고정하는 대화 칸 너비(DIP).</summary>
    private double _chatWidth;
    /// <summary>
    /// 다 열렸을 때 화면 오른쪽 밖으로 나가지 않게 창을 왼쪽으로 옮기는 거리, 지금 옮겨 둔 거리(물리 픽셀),
    /// 닫힌 상태(옮기기 전)의 창 X.
    /// </summary>
    private int _helpShiftPx, _helpShiftNow, _helpClosedX;

    /// <summary>대화의 화면 없는 진행: AI마다의 세션·차례·저장.</summary>
    private readonly AiChatSession _ai;
    /// <summary>AI마다의 연결(CLI 찾기·로그인·세션 띄우기 — <see cref="AiProvider.All"/> 순서).</summary>
    private readonly Dictionary<AiProvider, ProviderLink> _links;
    /// <summary>하나뿐인 대화 화면.</summary>
    private readonly Conversation _conv;
    /// <summary>몸통에 설치·로그인 화면을 보이고 있는 연결(대화 화면이면 null).</summary>
    private ProviderLink? _setupShown;
    private bool _shutdown, _ready, _opened;

    public ChatWindow(EditorContext ctx, McpServer mcp, AppSettings settings)
    {
        _ctx = ctx;
        _mcp = mcp;
        _settings = settings;

        ShowInTaskbar = false;
        MinWidth = WindowMinWidth;
        MinHeight = 360;
        Width = Math.Clamp(settings.ChatWidth, WindowMinWidth, 3000);
        Height = Math.Clamp(settings.ChatHeight, 360, 3000);
        this.HelpAt("ai-chat");
        // 가운데 열기가 켜져 있거나 기억한 위치가 어느 화면에도 걸치지 않으면 메인 창 가운데로.
        var bounds = new PixelRect(settings.ChatX, settings.ChatY, (int)Width, (int)Height);
        if (!settings.ChatCenterOnOpen && settings.ChatX >= 0 && settings.ChatY >= 0 && Screens.All.Any(sc => sc.WorkingArea.Intersects(bounds)))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = new PixelPoint(settings.ChatX, settings.ChatY);
        }
        else WindowStartupLocation = WindowStartupLocation.CenterOwner;

        // ── 머리줄: 로그인 상태 · AI·모델 고르기 · 새 대화
        _status = new TextBlock
        {
            Foreground = AppTheme.DimTextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(4, 0),
        };
        Title = MainStrings.Menu_Ai_ToggleChat_226;
        _ai = new AiChatSession(AiProvider.FromId(settings.ChatProvider), settings, _saves, ChatFolder, saveLastOpen: false,
            info => $"• {info.Name}" + (Summarize(info.Input) is { Length: > 0 } sum ? $" · {sum}" : ""));
        _links = AiProvider.All.ToDictionary(p => p, p => new ProviderLink(this, p));
        _conv = new Conversation(this);
        _picker = new AiModelPicker(settings, AiProvider.All, _ai.Provider, p => _links[p].Readiness, CheckProvider, ShowSetup)
        {
            // 글 길이만큼만(오른쪽 사용량 원·새 대화 단추 옆에 붙음), 칸보다 길면 모델 이름을 줄임
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _picker.Picked += OnPicked;
        _picker.EffortChanged += p => _conv.AddNotice(UiStrings.FormatChat_EffortChanged(level: AiModelPicker.EffortName(p.GetEffort(settings))), error: false);
        _ai.UsageChanged += p =>
        {
            if (ReferenceEquals(p, _ai.Provider)) _usageRing.Show(_ai.UsageOf(p));
        };
        _newChat = Ui.Button(UiStrings.S_ChatWindow_ChatWindow_ACBC4AE706, (_, _) => _conv.NewConversation());
        _newChat.Tip(UiStrings.Chat_NewChat_Tip);
        var helpIcon = Ui.Icon(VectorIcon.QuestionMark, 14);
        helpIcon.Margin = new Thickness(0, 1);
        _help = new ToggleButton
        {
            Content = helpIcon,
            Width = 28,
            Margin = new Thickness(0, 0, 2, 0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        }.Tip(UiStrings.Chat_Help_Tip);
        _help.IsCheckedChanged += (_, _) => OnSidePanelToggled(_help);
        _drawSettingsIcon = Ui.Icon(VectorIcon.SlidersHorizontal, 14);
        _drawSettingsIcon.Margin = new Thickness(0, 1);
        _drawSettings = new ToggleButton
        {
            Content = _drawSettingsIcon,
            Width = 28,
            Margin = new Thickness(0, 0, 2, 0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        }.Tip(UiStrings.AiDraw_Settings_Tip);
        _drawSettings.IsCheckedChanged += (_, _) => OnSidePanelToggled(_drawSettings);
        // 고르기 단추는 상태 글보다 훨씬 큰 몫의 별 너비라, 넉넉하면 최대 너비이고 좁아지면 최소 너비까지 줄어든다.
        var header = new Grid { Margin = new Thickness(4, 3) };
        header.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        header.ColumnDefinitions.Add(new ColumnDefinition(20, GridUnitType.Star) { MinWidth = PickerMinWidth + 6, MaxWidth = PickerMaxWidth + 6 });
        header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        header.Children.Add(_status);
        Grid.SetColumn(_picker, 1);
        header.Children.Add(_picker);
        Grid.SetColumn(_usageRing, 2);
        header.Children.Add(_usageRing);
        Grid.SetColumn(_newChat, 3);
        header.Children.Add(_newChat);
        Grid.SetColumn(_drawSettings, 4);
        header.Children.Add(_drawSettings);
        Grid.SetColumn(_help, 5);
        header.Children.Add(_help);
        var headerBorder = new Border
        {
            Background = AppTheme.BackBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = header,
        };
        DockPanel.SetDock(headerBorder, Dock.Top);

        _body = new Border { Background = AppTheme.PanelBrush };
        var chatColumn = new DockPanel { Children = { headerBorder, _body } };
        // 대상 도움말(F1): 머리줄의 상태 글(로그인 계정)·AI·모델 고르기·새 대화·그리기 설정·"?"는 그것을 설명하는 가이드 자리로.
        _status.HelpAt("ai-setup", anchor: "Signing in");
        _picker.HelpAt("ai-chat", anchor: "Choosing a model");
        _newChat.HelpAt("ai-history");
        _drawSettings.HelpAt("ai-generate-settings", anchor: "Drawing settings");
        _help.HelpAt("ai-help");

        _helpPanel = BuildHelpPanel();
        _drawPanel = BuildDrawSettingsPanel();
        _helpHost = new Border
        {
            Background = AppTheme.PanelBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1, 0, 0, 0),
            ClipToBounds = true,
            IsVisible = false,
            Child = new Panel { Children = { _helpPanel, _drawPanel } },
        };
        Grid.SetColumn(_helpHost, 1);
        _root = new Grid { Children = { chatColumn, _helpHost } };
        _root.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
        _root.ColumnDefinitions.Add(new ColumnDefinition(0, GridUnitType.Pixel));
        Content = _root;
        _helpTimer.Tick += (_, _) => StepHelp();

        _ctx.UndoChanged += OnUndoChanged;
        _mcp.Tools.AiDrawProgress += OnAiDrawProgress;
        _mcp.Tools.AiDrawPromptReady += OnAiDrawPromptReady;
        _mcp.Tools.AiDrawCompleted += OnAiDrawCompleted;
        _ctx.ProjectReplaced += OnProjectReplaced;
        PositionChanged += (_, _) => SaveBounds();
        Opened += (_, _) =>
        {
            _opened = true;
            ShowCurrent();
            // 도움말 내용은 처음 그릴 때(글자 배치) 오래 걸려, 미리 만들어 두어야 처음 "?"를 눌렀을 때도 칸이 끊김 없이 열린다.
            Dispatcher.UIThread.Post(PrepareHelp, DispatcherPriority.Background);
        };
        _body.Child = CurrentLink.Root;
        RefreshHeader();
        RefreshDrawSettings(checkCodex: true);
        _ready = true;
    }

    /// <summary>이미 열려 있는 대화창을 메인 창 가운데로 다시 가져온다.</summary>
    internal void CenterOn(Window owner)
    {
        double scale = owner.DesktopScaling;
        var screen = owner.Screens.ScreenFromWindow(owner) ?? owner.Screens.Primary;
        var area = screen?.WorkingArea;
        int width = (int)Math.Ceiling((FrameSize?.Width ?? Bounds.Width) * scale);
        int height = (int)Math.Ceiling((FrameSize?.Height ?? Bounds.Height) * scale);
        int x = owner.Position.X + (int)Math.Round((owner.Bounds.Width * scale - width) / 2);
        int y = owner.Position.Y + (int)Math.Round((owner.Bounds.Height * scale - height) / 2);
        if (area is { } work)
        {
            x = Math.Clamp(x, work.X, Math.Max(work.X, work.Right - width));
            y = Math.Clamp(y, work.Y, Math.Max(work.Y, work.Bottom - height));
        }
        Position = new PixelPoint(x, y);
    }

    /// <summary>
    /// 시험용(화면 점검 하네스): CLI 찾기·로그인 없이 AI마다 <paramref name="createSession"/>이 만든 세션으로 채팅 화면을 연다.
    /// 창을 띄우기 전에 불러야 한다(띄운 뒤에는 CLI 확인이 이미 시작됨).
    /// </summary>
    internal void ShowChatWithoutCli(Func<AiProvider, IChatSession> createSession)
    {
        foreach (var link in _links.Values) link.ReadyWithoutCli(createSession(link.Provider));
        ShowChat();
    }

    /// <summary>입력란에 글을 넣는다(보내지 않음 — 사용자가 보내기를 눌러야 함). "AI로 설명 붙이기"가 부른다.</summary>
    public void PrefillInput(string text) => _conv.Prefill(text);

    /// <summary>다음 메시지를 받을 AI를 그 AI(설정 이름 <c>claude</c>·<c>codex</c> 등)로 바꾼다(쓸 수 없으면 그 확인·로그인 화면).</summary>
    public void SelectProvider(string providerId)
    {
        var provider = AiProvider.FromId(providerId);
        if (ReferenceEquals(provider, _ai.Provider)) return;
        UseProvider(provider);
        if (_opened) ShowCurrent();
    }

    /// <summary>입력란에 그림을 첨부한다(보내지 않음). 픽셀 아트면 정수 배로 키워 보낸다.</summary>
    public void AttachImage(PixelImage image, bool pixelArt) => _conv.AttachImage(image, pixelArt);

    /// <summary>도는 AI 차례의 질문을 입력란 위에 띄우고 선택을 기다린다(몸통이 로그인 화면이면 대화로 돌아감).</summary>
    internal Task<string?> AskUserAsync(string question, IReadOnlyList<string> options, CancellationToken ct)
    {
        if (_shutdown || !_conv.IsRunning) return Task.FromResult<string?>(null);
        ShowChat();
        return _conv.AskQuestionAsync(question, options, ct);
    }

    /// <summary>도는 AI 차례에서 상점 에셋을 권하는 카드를 띄우고 답을 기다린다(몸통이 로그인 화면이면 대화로 돌아감).</summary>
    internal Task<bool?> OfferStoreAssetAsync(StoreAssetOffer offer, CancellationToken ct)
    {
        if (_shutdown || !_conv.IsRunning) return Task.FromResult<bool?>(null);
        ShowChat();
        return _conv.OfferStoreAssetAsync(offer, ct);
    }

    /// <summary>AI 프로세스를 모두 끝낸다(앱을 닫을 때 메인 창이 부름). 진행 중인 차례는 멈춘다.</summary>
    public void Shutdown()
    {
        if (_shutdown) return;
        SaveBounds();
        AppNotifications.Clear(this);
        _conv.StopTurn();
        _shutdown = true;
        _helpTimer.Stop();
        foreach (var link in _links.Values) link.Close();
        _conv.Close();
        _ai.Close();
        _ctx.UndoChanged -= OnUndoChanged;
        _mcp.Tools.AiDrawProgress -= OnAiDrawProgress;
        _mcp.Tools.AiDrawPromptReady -= OnAiDrawPromptReady;
        _mcp.Tools.AiDrawCompleted -= OnAiDrawCompleted;
        _ctx.ProjectReplaced -= OnProjectReplaced;
    }

    protected override void OnClosed(EventArgs e)
    {
        Shutdown();
        base.OnClosed(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ClientSizeProperty) SaveBounds();
        else if (change.Property == WindowStateProperty) OnWindowStateChanged();
    }

    // ───────────── 창 위치 ─────────────

    /// <summary>
    /// 창 위치·크기를 설정에 넣는다. 도움말 칸이 창을 넓혔으면 그 몫을 빼고, 화면 안에 두려고 왼쪽으로 옮겼으면 그만큼 되돌린
    /// 값(= 대화만 있는 창)을 넣는다 — 다시 열면 도움말 칸은 닫힌 채로 시작한다.
    /// </summary>
    private void SaveBounds()
    {
        if (!_ready || _shutdown || WindowState != WindowState.Normal || !IsVisible) return;
        _settings.ChatX = Math.Max(0, Position.X + _helpShiftNow);
        _settings.ChatY = Math.Max(0, Position.Y);
        double chatWidth = _helpResizes && _helpTimer.IsEnabled ? _chatWidth : ClientSize.Width - _helpGrowth;
        if (chatWidth > 0) _settings.ChatWidth = (int)Math.Round(chatWidth);
        if (ClientSize.Height > 0) _settings.ChatHeight = (int)Math.Round(ClientSize.Height);
    }

    // ───────────── AI 고르기·몸통 ─────────────

    /// <summary>지금 고른 AI의 연결.</summary>
    private ProviderLink CurrentLink => _links[_ai.Provider];

    /// <summary>로그인해 쓸 수 있는 AI가 하나라도 있는지.</summary>
    private bool AnyReady => _links.Values.Any(l => l.Readiness == AiReadiness.Ready);

    /// <summary>다음 메시지를 받을 AI를 바꾼다(고르기 단추·설정 — 도는 차례는 그대로 이어지고, 몸통은 부른 쪽이 맞춤).</summary>
    private void UseProvider(AiProvider provider)
    {
        _ai.Provider = provider;
        _settings.ChatProvider = provider.Id;
        _picker.SetProvider(provider);
        _usageRing.Show(_ai.UsageOf(provider));
        RefreshHeader();
        RefreshDrawSettings(checkCodex: true);
    }

    /// <summary>
    /// 고르기 칸에서 AI·모델을 고름(설정에는 이미 남음): AI를 바꿨으면 다음 메시지부터 그 AI가 같은 대화를 이어 받는다고, 모델만 바꿨으면 그 모델로 보낸다고 대화에 알린다.
    /// </summary>
    private void OnPicked(AiProvider provider, bool providerChanged)
    {
        var model = _picker.ModelLabel(provider, provider.GetModel(_settings));
        if (providerChanged)
        {
            UseProvider(provider);
            _settings.Save();
            if (_ai.Chat is not null) _conv.AddNotice(UiStrings.FormatChat_ProviderSwitched(name: provider.Name, model: model), error: false);
            ShowCurrent();
        }
        else _conv.AddNotice(string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_OnModelChanged_C640BCC05A, model), error: false);
    }

    /// <summary>고르기 칸이 아직 확인하지 않은 AI를 봄: 확인을 시작한다.</summary>
    private void CheckProvider(AiProvider provider)
    {
        var link = _links[provider];
        if (link.Readiness == AiReadiness.Unknown && !_shutdown) link.Recheck();
    }

    /// <summary>고르기 칸의 로그인(설치 안내·연결) 단추: 그 AI의 확인·로그인 화면을 몸통에 보인다(로그인하면 그 AI로 바꾸고 대화로 돌아감).</summary>
    private void ShowSetup(AiProvider provider)
    {
        var link = _links[provider];
        _setupShown = link;
        _body.Child = link.Root;
        if (link.Readiness is AiReadiness.Unknown) link.Recheck();
    }

    /// <summary>도구 AI 칸의 로그인 단추·"AI 채팅 열기": 그 AI로 바꾸고, 쓸 수 있으면 대화, 아니면 그 확인·로그인 화면을 보인다(다시 확인함).</summary>
    public void ShowLogin(AiProvider provider)
    {
        UseProvider(provider);
        if (!_opened) return; // 창이 뜨면 ShowCurrent가 맞춤
        var link = CurrentLink;
        ShowCurrent();
        if (link.Readiness is AiReadiness.NeedsLogin or AiReadiness.NoCli) link.Recheck();
    }

    /// <summary>몸통을 지금 AI에 맞춘다: 쓸 수 있으면 대화, 아니면 그 AI의 확인·로그인 화면(처음이면 확인을 시작).</summary>
    private void ShowCurrent()
    {
        var link = CurrentLink;
        if (link.Readiness == AiReadiness.Ready) ShowChat();
        else
        {
            _setupShown = link;
            _body.Child = link.Root;
            if (link.Readiness == AiReadiness.Unknown) link.Recheck();
        }
    }

    /// <summary>
    /// 몸통에 대화를 보인다(로그인 화면의 "대화로 돌아가기"·질문이 올 때). 지금 AI를 쓸 수 없으면 쓸 수 있는 AI로 바꾼다(없으면 그대로 로그인 화면).
    /// </summary>
    private void ShowChat()
    {
        if (CurrentLink.Readiness != AiReadiness.Ready)
        {
            if (_links.Values.FirstOrDefault(l => l.Readiness == AiReadiness.Ready) is not { } ready) return;
            UseProvider(ready.Provider);
        }
        _setupShown = null;
        _body.Child = _conv.Root;
        _conv.Enter();
    }

    /// <summary>
    /// 연결 상태가 바뀜(확인·로그인·로그아웃): 고르기 단추·머리줄을 고치고, 몸통을 맞춘다 — 보고 있던 로그인 화면의 AI가 로그인되면 그 AI로 바꿔 대화로,
    /// 지금 AI를 쓸 수 없게 되면 그 로그인 화면으로.
    /// </summary>
    private void OnLinkChanged(ProviderLink link)
    {
        if (_shutdown) return;
        _picker.Refresh();
        bool current = ReferenceEquals(link, CurrentLink);
        // 머리줄은 지금 AI의 연결을 늘 따른다 — 확인 화면을 보던 AI가 쓸 수 있게 되어 아래에서 대화로 넘어갈 때도("확인 중…"과 꺼진 "새 대화"가 남지 않게).
        if (current) RefreshHeader();
        if (link.Readiness == AiReadiness.Ready && ReferenceEquals(link, _setupShown))
        {
            if (!current)
            {
                UseProvider(link.Provider);
                _settings.Save();
                if (_ai.Chat is not null)
                    _conv.AddNotice(UiStrings.FormatChat_ProviderSwitched(name: link.Provider.Name, model: _picker.ModelLabel(link.Provider, link.Provider.GetModel(_settings))), error: false);
            }
            if (_opened) ShowChat();
        }
        else if (current && _opened && link.Readiness != AiReadiness.Ready && ReferenceEquals(_body.Child, _conv.Root) && link.Readiness != AiReadiness.Checking) ShowCurrent();
    }

    /// <summary>머리줄 상태 글·새 대화 단추를 지금 AI에 맞춘다(도움말 칸은 AI와 상관없이 늘 열 수 있다).</summary>
    private void RefreshHeader()
    {
        _status.Text = CurrentLink.StatusText;
        _newChat.IsEnabled = CurrentLink.Readiness == AiReadiness.Ready;
    }

    /// <summary>AI 가운데 하나라도 로그인해 쓸 수 있는지(튜토리얼 'AI로 그리기'가 연결됨을 알림).</summary>
    internal bool AnyProviderReady => AnyReady;

    /// <summary>위쪽 AI·모델 고르기 단추(튜토리얼 'AI로 그리기'가 비춤).</summary>
    internal Control TutorialProviderToggle => _picker;

    /// <summary>위쪽 그리기 설정 단추(튜토리얼 'AI로 그리기'가 비춤).</summary>
    internal Control TutorialDrawSettings => _drawSettings;

    /// <summary>메시지 입력란(그림 칩 자리 포함, 튜토리얼 'AI로 그리기'가 비춤 — 로그인 화면이면 보이지 않음).</summary>
    internal Control TutorialInput => _conv.InputArea;

    /// <summary>"지금 그림만": 설정에 넣는다. 진행 중인 차례의 범위는 그대로(다음 메시지부터).</summary>
    private void SetCurrentFileOnly(bool on) => _settings.AiCurrentFileOnly = on;

    /// <summary>차례가 시작·끝남: 보내기·되돌리기 단추를 고치고, 차례가 끝났으면 기다리던 메시지를 보낸다(이 차례를 다 그린 뒤에).</summary>
    private void OnTurnsChanged()
    {
        _conv.UpdateInputState();
        _conv.RefreshSteps();
        if (!_conv.IsRunning && _conv.HasPending) Dispatcher.UIThread.Post(_conv.SendQueued);
    }

    private void OnProjectReplaced(object? sender, EventArgs e) => _conv.OnProjectReplaced();

    private void OnUndoChanged(object? sender, EventArgs e) => _conv.RefreshSteps();

    private string? ProjectFolder()
        => _ctx.Project?.Path is { } file && Path.GetDirectoryName(file) is { Length: > 0 } dir ? dir : null;

    // ───────────── 메시지 그리기 도우미 ─────────────

    /// <summary>답 글(마크다운) 보기. <see cref="MarkdownView.SetText"/>로 글을 넣는다.</summary>
    private MarkdownView AnswerView() => new(MonoFont, OpenLink);

    /// <summary>답 글 하나를 그린 보기.</summary>
    private MarkdownView AnswerView(string text)
    {
        var view = AnswerView();
        view.SetText(text);
        return view;
    }

    /// <summary>도구 인자 짧은 요약(legend 같은 긴 것은 뺌).</summary>
    private static string Summarize(JsonObject? input)
    {
        if (input is null) return "";
        var parts = new List<string>();
        foreach (var (key, value) in input)
        {
            if (key == "legend" || value is null) continue;
            string text = value switch
            {
                JsonArray a when key == "rows" => string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_Summarize_473D2F6697,a.Count),
                JsonArray a => $"[{a.Count}]",
                JsonObject => "{…}",
                _ => Shorten(value.ToString(), 18),
            };
            parts.Add($"{key}={text}");
        }
        return Shorten(string.Join(" ", parts), 80);
    }

    private static string Shorten(string s, int max)
    {
        s = s.ReplaceLineEndings(" ").Trim();
        return s.Length <= max ? s : s[..max] + "…";
    }

    // ───────────── 이미지 도우미 ─────────────

    private Control Thumb(Bitmap bmp, bool pixelArt, int size)
    {
        var px = bmp.PixelSize;
        double k = Math.Min((double)size / Math.Max(1, px.Width), (double)size / Math.Max(1, px.Height));
        if (pixelArt && k > 1) k = Math.Floor(k);
        var image = new Image { Source = bmp, Width = Math.Max(1, px.Width * k), Height = Math.Max(1, px.Height * k), Stretch = Stretch.Fill };
        if (pixelArt) RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
        return ChatImages.WithImageActions(new ChatImages.CheckerBackground { Child = image, Margin = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Left }, bmp, () => OpenImageMarkup(bmp));
    }

    /// <summary>차례가 끝난 뒤의 캔버스 모습·생성한 원본(작으면 정수 배로 키우고, 크면 <see cref="SnapshotMax"/>에 맞춰 줄임). 누르면 그림 표시 창.</summary>
    private Control SnapshotView(Bitmap bmp)
    {
        var px = bmp.PixelSize;
        int longSide = Math.Max(1, Math.Max(px.Width, px.Height));
        double scale = longSide <= SnapshotMax ? Math.Max(1, SnapshotMax / longSide) : (double)SnapshotMax / longSide;
        var image = new Image { Source = bmp, Width = px.Width * scale, Height = px.Height * scale, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.None);
        return ChatImages.WithImageActions(new Border
        {
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new ChatImages.CheckerBackground { Child = image },
        }, bmp, () => OpenImageMarkup(bmp));
    }

    /// <summary>대화 속 그림을 누르면: 그림에 그리기·댓글로 표시해 AI에게 고쳐 달라고 하는 창(보내면 보이는 탭의 대화로 — 차례가 돌면 대기 줄).</summary>
    private void OpenImageMarkup(Bitmap bmp)
        => new ImageMarkupWindow(bmp, (text, attachments) => _conv.SendComposed(text, attachments)).Show(this);

    /// <summary>그림 아래 "이미지 수정" 단추: 그림을 누른 것과 같이 표시·댓글로 고쳐 달라고 하는 창을 연다.</summary>
    private Button MarkupButton(Bitmap bmp)
        => Ui.Button(VectorIcon.Pencil, UiStrings.Chat_ImageMarkup_Open, (_, _) => OpenImageMarkup(bmp)).Tip(UiStrings.Chat_ImageMarkup_OpenTip);

    /// <summary>입력 줄의 "그림판": 흰 빈 그림(비율 고르기)에 그리기·댓글로 그려 보내는 창(보내면 보이는 탭의 대화로 — 차례가 돌면 대기 줄).</summary>
    private void OpenSketchPad()
        => ImageMarkupWindow.Sketch((text, attachments) => _conv.SendComposed(text, attachments)).Show(this);

    /// <summary>
    /// 대화 속 그림 아래 "새 레이어로 넣기": 그 그림을 지금 문서의 현재 프레임에 새 레이어로(열린 문서가 없으면 새 탭의 새 문서로) 다시 넣는다.
    /// 차례가 도는 동안은 넣지 않는다(그 차례의 실행취소 묶음에 섞이지 않게). 결과 알림은 단추 위 풍선으로도 보인다.
    /// </summary>
    private Button InsertImageButton(Bitmap bmp)
    {
        var button = Ui.Button(VectorIcon.Layers, UiStrings.Chat_InsertImage, null).Tip(UiStrings.Chat_InsertImage_Tip)
            .HelpAt("ai-undo", anchor: "Adding a chat image as a new layer");
        button.HorizontalAlignment = HorizontalAlignment.Left;
        button.Click += (_, _) =>
        {
            string message = _conv.IsRunning ? UiStrings.Chat_InsertImage_Busy
                : ChatImages.ToPixelImage(bmp) is { } image ? _mcp.Tools.Host.InsertImage(UiStrings.Chat_InsertImage_LayerName, image)
                : UiStrings.Chat_InsertImage_Unreadable;
            if (message.Length == 0) return;
            var flyout = new Flyout
            {
                Placement = PlacementMode.Top,
                Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = 320, Foreground = AppTheme.TextBrush },
            };
            PopupMenus.Show(button, flyout);
        };
        return button;
    }

    /// <summary>그림 아래 단추 줄(왼쪽부터).</summary>
    private static StackPanel ButtonRow(params Control[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var b in buttons) row.Children.Add(b);
        return row;
    }

    /// <summary>지금 프레임의 보이는 레이어 합성(자식 레이어는 놓인 자리대로).</summary>
    private PixelImage? Composite(SpriteProject p)
    {
        return p.Frames.Count == 0 ? null : p.Flatten(Math.Clamp(_ctx.CurrentFrame, 0, p.Frames.Count - 1));
    }

    // ───────────── 작은 UI 도우미 ─────────────

    private static TextBlock TitleText(string text) => new()
    {
        Text = text,
        FontWeight = FontWeight.Bold,
        FontSize = AppTheme.FontSize + 2,
        Foreground = AppTheme.TextBrush,
        TextWrapping = TextWrapping.Wrap,
    };

    private static TextBlock WrapText(string text, bool dim = false, bool error = false) => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Foreground = error ? ErrorBrush : dim ? AppTheme.DimTextBrush : AppTheme.TextBrush,
    };

    /// <summary>복사 단추가 달린 명령 한 줄.</summary>
    private Control CommandBox(string title, string command)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(new Border
        {
            Background = AppTheme.InputBrush,
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(6, 4),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new SelectableTextBlock { Text = command, FontFamily = MonoFont, TextWrapping = TextWrapping.Wrap, Foreground = AppTheme.TextBrush },
        });
        var copy = Ui.Button(UiStrings.S_ChatWindow_CommandBox_05C2558491, (_, _) => CopyText(command));
        Grid.SetColumn(copy, 1);
        grid.Children.Add(copy);
        return Ui.Group(title, grid);
    }

    /// <summary>누르면 브라우저로 여는 주소 + 복사 단추.</summary>
    private Control LinkRow(string url)
    {
        var link = new Button
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Cursor = new Cursor(StandardCursorType.Hand),
            Content = new TextBlock
            {
                Text = url,
                Foreground = AppTheme.AccentBrush,
                TextDecorations = TextDecorations.Underline,
                TextWrapping = TextWrapping.Wrap,
            },
        };
        link.Click += (_, _) => OpenLink(url);
        var copy = Ui.Button(UiStrings.S_ChatWindow_LinkRow_E4434318F0, (_, _) => CopyText(url));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(link);
        Grid.SetColumn(copy, 1);
        grid.Children.Add(copy);
        return grid;
    }

    /// <summary>주소를 기본 브라우저로 연다(실패하면 알림).</summary>
    private void OpenLink(string url)
    {
        try
        {
            AiCli.OpenUrl(url);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or PlatformNotSupportedException)
        {
            Ui.Error(this, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_LinkRow_5865E61E9C,ex.Message));
        }
    }

    private void CopyText(string text)
    {
        if (Clipboard is { } clipboard) _ = clipboard.SetTextAsync(text);
    }
}
