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

// AI마다 하나인 탭(ChatTab)과 그 형식: 확인(설치 → 로그인 → 채팅) 화면, 대화 그리기, 보낼 메시지 규칙, 실행취소 단계.
// 세션·차례·대화 저장은 AiChatSession이 맡고 탭은 그 이벤트를 받아 그린다.
public sealed partial class ChatWindow
{
    // ───────────── 내부 형식 ─────────────

    /// <summary>끝난 차례 하나의 실행취소 묶음과 그 단추.</summary>
    private sealed record UndoStep(SpriteProject Project, IUndoCommand Command, Button Button);

    /// <summary>
    /// 대화에 보이는 사용자 메시지 하나(= 차례 하나): 말풍선 줄(지울 때 여기부터 끝까지 뺌), 저장할 줄, 고치기·지우기 단추 줄,
    /// 다시 보낼 수 있는 첨부(이번 실행 중 보낸 것만, 저장한 대화는 없음), 그 차례의 실행취소 묶음(있으면).
    /// </summary>
    private sealed class UserTurn(Control row, ChatItem item, Control actions, IReadOnlyList<ChatAttachment> attachments)
    {
        public Control Row { get; } = row;
        public ChatItem Item { get; } = item;
        public Control Actions { get; } = actions;
        public IReadOnlyList<ChatAttachment> Attachments { get; } = attachments;
        public UndoStep? Step { get; set; }
    }

    /// <summary>진행 중인 차례의 화면 쪽 상태(보내기·스트리밍·도구 기록·저장은 <see cref="AiChatSession"/>).</summary>
    private sealed class Turn(string label)
    {
        public string Label { get; } = label;
        /// <summary>실행취소 묶음을 연 프로젝트.</summary>
        public SpriteProject? Project { get; set; }
        /// <summary>직접 찍기 차례(끝나면 합친 그림을 붙여 다시 검토시킴).</summary>
        public bool DirectDrawing { get; set; }
        /// <summary>자동 모드의 그림 생성 차례: 생성이 안 되어 직접 찍었으면(<see cref="Generated"/> 없이 그림이 바뀜) 직접 찍기처럼 다시 검토시킨다.</summary>
        public bool DirectFallback { get; set; }
        /// <summary>이 차례에 generate_pixel_art가 성공했는지(생성한 그림은 다시 검토하지 않음).</summary>
        public bool Generated { get; set; }
        /// <summary>합친 그림을 다시 검토시킬 차례인지.</summary>
        public bool ReviewsDrawing => DirectDrawing || (DirectFallback && !Generated);
        public bool DrawingChanged { get; set; }
        public bool ReviewRequested { get; set; }
        /// <summary>도는 도구 호출 → 도구 줄(결과가 오면 걸린 시간을 붙임).</summary>
        public Dictionary<AiChatSession.ToolCall, TextBlock> ToolLines { get; } = new();
    }

    /// <summary>탭 가운데에 보이는 것: 지금 대화 / 지난 대화 목록.</summary>
    private enum TabView { Chat, List }

    /// <summary>
    /// AI 하나(Claude/Codex)의 탭: CLI 경로·로그인·세션·대화 글·입력란·첨부·모델 칸·실행취소 단계를 따로 가진다.
    /// 가려져 있어도 세션은 살아 있어, 도는 차례의 글은 계속 이 탭에 붙는다. 머리줄 상태는 보일 때만 창에 반영된다.
    /// 채팅 화면 가운데는 지금 대화 또는 지난 대화 목록이고 입력란은 늘 아래에 있다. 대화는 차례가 끝날 때마다 저장한다.
    /// 세션·CLI 경로·차례·대화 저장은 <see cref="AiChatSession"/>이 맡고, 탭은 그 이벤트를 받아 그리며 편집 범위·MCP 차례 상태·실행취소 묶음·보낼 메시지 규칙을 정한다.
    /// </summary>
    private sealed partial class ChatTab
    {
        private readonly ChatWindow _w;

        private readonly DockPanel _chatPanel;
        /// <summary>채팅 화면 가운데(대화 또는 목록).</summary>
        private readonly Border _center = new();
        private readonly ScrollViewer _scroll;
        private readonly StackPanel _messages;
        private readonly ScrollViewer _listScroll;
        private readonly StackPanel _list;
        private readonly TextBlock _thinking;
        /// <summary>그림 칩이 들어가는 입력란(<see cref="ChatImageInput"/>)과 그 글 상자.</summary>
        private readonly ChatImageInput _imageInput;
        private readonly TextBox _input;
        /// <summary>메시지 입력란(튜토리얼이 비춤).</summary>
        public Control InputArea => _imageInput;
        private readonly Button _sendButton, _stopButton;
        /// <summary>차례가 도는 동안(이 탭이든 다른 탭이든) 보낸 메시지의 대기 줄 — 어느 탭의 차례도 돌지 않게 되면 차례로 보낸다.</summary>
        private readonly PendingMessages _pending;
        private readonly ToggleButton _scopeToggle;
        private readonly StackPanel _questionHost;
        /// <summary>차례 끝의 상점 에셋 좋아요 카드(닫을 때까지 남음 — 질문 칸과 따로).</summary>
        private readonly StackPanel _feedbackHost = new();
        private TaskCompletionSource<string?>? _questionCompletion;

        /// <summary>"지금 그림만" 단추를 설정 값에 맞춘다(다른 탭에서 바꿨을 때).</summary>
        public void SyncScopeToggle(bool on)
        {
            if (_scopeToggle.IsChecked != on) _scopeToggle.IsChecked = on;
        }

        private readonly List<UndoStep> _steps = new();
        /// <summary>지금 대화의 사용자 메시지(차례) 순서대로. 마지막 것에만 고치기·지우기 단추가 보인다.</summary>
        private readonly List<UserTurn> _userTurns = new();
        private readonly DispatcherTimer _terminalPoll = new() { Interval = TimeSpan.FromSeconds(2) };
        private readonly DispatcherTimer _installPoll = new() { Interval = TimeSpan.FromSeconds(2) };
        /// <summary>차례 중 "생각 중…" 줄을 진행 상황(단계·받은 양·걸린 시간)으로 고쳐 쓴다.</summary>
        private readonly DispatcherTimer _progressTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
        private DateTime _turnStart, _phaseStart;
        /// <summary>지금 단계: wait(응답 기다림) / thinking / tool_use(도구 호출 작성) / run(도구 실행) / text(답 쓰기).</summary>
        private string _phase = "wait";
        private string? _phaseTool;
        private int _phaseChars;
        /// <summary>그림 생성 도구가 알린 진행("프레임 2/6 생성 중") — 도구 실행 단계의 진행 줄에 보인다.</summary>
        private string? _aiDrawStatus;

        /// <summary>세션·CLI 경로·차례·지금 대화와 저장(창이 함께 쓰는 보관소).</summary>
        private readonly AiChatSession _ai;
        private CliLogin? _login;
        /// <summary>모델 칸(<see cref="Model"/>)의 목록·고르기·설정 저장.</summary>
        private readonly ChatModelSelector _models;
        private Turn? _turn;
        /// <summary>스트리밍 중인 답 글 보기(글은 <see cref="AiChatSession.StreamText"/>)와, 곧 다시 그리도록 걸어 둠(100ms에 한 번).</summary>
        private MarkdownView? _streamHost;
        private bool _renderPending;
        /// <summary>가운데에 보이는 것.</summary>
        private TabView _view = TabView.List;
        /// <summary><see cref="_started"/>: 처음 보일 때 확인을 시작했음(다시 볼 때는 확인하지 않음). <see cref="_restored"/>: 마지막으로 보던 대화를 되살렸음.</summary>
        private bool _follow = true, _checking, _polling, _installChecking, _started, _restored;
        /// <summary>지난번에 보낼 때의 시스템 프롬프트(그리기 프롬프트·끈 도구 포함) — 바뀌었으면 다음에 보낼 때 세션을 다시 띄운다.</summary>
        private string? _sentPrompt;

        public ChatTab(ChatWindow w, AiProvider provider, int index)
        {
            _w = w;
            Provider = provider;
            Index = index;

            Model = new ComboBox
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(3),
                VerticalAlignment = VerticalAlignment.Center,
                // 좁아지면 고른 모델 이름은 말줄임(머리줄 단추가 밀려 잘리지 않게).
                SelectionBoxItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<string>(
                    (label, _) => new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis }, supportsRecycling: false),
            };
            _models = new ChatModelSelector(Model, w._settings, () => Provider, OnModelChanged);
            _ai = new AiChatSession(() => Provider, w._settings, w._saves, () => w._settings.ChatLastOpen ??= new Dictionary<string, string>(), saveLastOpen: false,
                info => $"• {info.Name}" + (Summarize(info.Input) is { Length: > 0 } sum ? $" · {sum}" : ""));

            // ── 채팅 화면
            _messages = new StackPanel { Spacing = 6, Margin = new Thickness(10, 8) };
            _scroll = Ui.ScrollHost(_messages);
            _scroll.ScrollChanged += OnScrollChanged;
            _thinking = new TextBlock
            {
                Text = UiStrings.S_ChatWindow_ChatTab_8F1426E012,
                Foreground = AppTheme.DimTextBrush,
                FontStyle = FontStyle.Italic,
                Margin = new Thickness(2, 2),
                TextWrapping = TextWrapping.Wrap,
            };

            _imageInput = new ChatImageInput(Ui.Shortcut(UiStrings.S_ChatWindow_ChatTab_95FEEA4ADC), w.OpenImageMarkup);
            _input = _imageInput.Input;
            _input.AddHandler(InputElement.KeyDownEvent, OnInputKeyDown, RoutingStrategies.Tunnel);
            _pending = new PendingMessages(_imageInput);
            // 지금 보내기: 도는 차례(어느 탭이든)를 멈추면 차례 끝에서 이 탭(보이는 탭)의 맨 앞 메시지가 나간다. 도는 차례가 없으면 바로.
            _pending.SendNowRequested += () =>
            {
                if (_w.RunningTab is { } running) running.StopTurn();
                else SendQueued();
            };
            // 아이콘 + 줄임표로 잘리는 이름(칸이 좁으면 왼쪽 단추들이 줄어듦 — 마우스를 올리면 풍선에 이름과 설명)
            static Control Label(VectorIcon icon, string text)
            {
                var glyph = Ui.Icon(icon, 13);
                DockPanel.SetDock(glyph, Dock.Left);
                return new DockPanel
                {
                    Children = { glyph, new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(5, 0, 0, 0) } },
                };
            }
            static T Shrinkable<T>(T b, VectorIcon icon, string text, string tip) where T : Button
            {
                b.Content = Label(icon, text);
                b.MinWidth = 0;
                b.Margin = new Thickness(0);
                b.HorizontalAlignment = HorizontalAlignment.Stretch;
                b.HorizontalContentAlignment = HorizontalAlignment.Left;
                b.VerticalAlignment = VerticalAlignment.Center;
                return b.Tip(text + " — " + tip);
            }
            var imageButton = Shrinkable(Ui.Button("", (_, _) => _imageInput.AttachFile()), VectorIcon.Image, UiStrings.S_ChatWindow_ChatTab_B428204BA3, UiStrings.S_ChatWindow_ChatTab_046C36A571);
            var canvasButton = Shrinkable(Ui.Button("", (_, _) => AttachCanvas()), VectorIcon.Layers, UiStrings.S_ChatWindow_ChatTab_F9D4399092, UiStrings.S_ChatWindow_ChatTab_B9C7852D0E);
            var sketchButton = Shrinkable(Ui.Button("", (_, _) => _w.OpenSketchPad()), VectorIcon.Pencil, UiStrings.Chat_SketchPad, UiStrings.Chat_SketchPadTip);
            _scopeToggle = Shrinkable(new ToggleButton
            {
                IsChecked = _w._settings.AiCurrentFileOnly,
                Padding = new Thickness(8, 3),
                Focusable = false,
            }, VectorIcon.Lock, UiStrings.Chat_FileOnly, UiStrings.Chat_FileOnly_Tip);
            _scopeToggle.IsCheckedChanged += (_, _) => _w.SetCurrentFileOnly(_scopeToggle.IsChecked == true);
            // 보내기·멈추기는 줄지 않고 늘 오른쪽 끝에 다 보임(창이 좁아도 누를 수 있게)
            _sendButton = Ui.Button(VectorIcon.ArrowUp, UiStrings.S_ChatWindow_ChatTab_CF5843D1B0, (_, _) => Send()).Tip("Enter");
            _stopButton = Ui.Button(VectorIcon.Square, UiStrings.S_ChatWindow_ChatTab_1CB431966C, (_, _) => StopTurn());
            _stopButton.IsVisible = false;
            var left = new ShrinkRow { Spacing = 3, Margin = new Thickness(2, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
            foreach (var c in new Control[] { imageButton, canvasButton, sketchButton, _scopeToggle }) left.Children.Add(c);
            var buttons = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Margin = new Thickness(0, 4, 0, 0) };
            buttons.Children.Add(left);
            Grid.SetColumn(_sendButton, 1);
            buttons.Children.Add(_sendButton);
            Grid.SetColumn(_stopButton, 2);
            buttons.Children.Add(_stopButton);
            _questionHost = new StackPanel();
            _updateHost = new StackPanel();
            var inputArea = new Border
            {
                Background = AppTheme.BackBrush,
                BorderBrush = AppTheme.BorderBrush,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(8, 6),
                Child = new StackPanel { Children = { _updateHost, _feedbackHost, _questionHost, _pending, _imageInput, buttons } },
            };
            DockPanel.SetDock(inputArea, Dock.Bottom);
            _list = new StackPanel { Spacing = 4, Margin = new Thickness(10, 8) };
            _listScroll = Ui.ScrollHost(_list);
            _center.Child = _listScroll;
            _chatPanel = new DockPanel { Children = { inputArea, _center } };
            // 대상 도움말(F1): 입력 줄의 단추·입력란·대기 줄·질문 칸·진행 줄, 지난 대화 목록은 그것을 설명하는 가이드 자리로.
            imageButton.HelpAt("ai-chat", anchor: "Attach a reference image");
            canvasButton.HelpAt("ai-chat", anchor: "Show the current frame");
            _scopeToggle.HelpAt("ai-file-only");
            _sendButton.HelpAt("ai-chat", anchor: "Send / new line");
            _stopButton.HelpAt("ai-chat", anchor: "Stop the reply");
            _imageInput.HelpAt("ai-chat", anchor: "Attaching images: image chips");
            _pending.HelpAt("ai-chat", anchor: "Sending while a reply is coming in");
            _questionHost.HelpAt("ai-questions");
            _thinking.HelpAt("ai-questions", anchor: "Progress display");
            _listScroll.HelpAt("ai-history");

            _terminalPoll.Tick += async (_, _) => await PollLoginAsync();
            _installPoll.Tick += async (_, _) => await PollInstallAsync();
            _progressTimer.Tick += (_, _) => UpdateProgress();
            SetHeader("", inChat: false);
            HookChat();
        }

        public AiProvider Provider { get; }
        /// <summary>전환 단추에서의 번호(<see cref="AiProvider.All"/> 순서).</summary>
        public int Index { get; }
        /// <summary>탭 몸통: 확인 중 / 설치 안내 / 로그인 / 채팅 화면 중 하나를 담는다.</summary>
        public Border Root { get; } = new();
        /// <summary>이 AI의 모델 칸(보이는 동안 머리줄에 놓인다).</summary>
        public ComboBox Model { get; }
        /// <summary>머리줄 상태 글(로그인 계정·확인 중 등).</summary>
        public string StatusText { get; private set; } = "";
        /// <summary>채팅 화면인지(모델·새 대화를 쓸 수 있음).</summary>
        public bool InChat { get; private set; }
        public bool IsRunning => _ai.IsRunning;

        private bool IsShown => ReferenceEquals(_w._visible, this);

        /// <summary>탭이 보이게 됨: 처음이면 확인(설치 → 로그인 → 채팅)을 시작하고, 채팅 중이면 입력란에 포커스.</summary>
        public void Activate()
        {
            if (!_started)
            {
                _started = true;
                Recheck();
            }
            else if (!IsRunning && _ai.CliPathChanged) Recheck();
            else if (ReferenceEquals(Root.Child, _chatPanel)) FocusInput();
        }

        /// <summary>창을 닫을 때: 로그인·세션을 끝낸다(차례는 먼저 <see cref="StopTurn"/>).</summary>
        public void Close()
        {
            _installPoll.Stop();
            LeaveLogin();
            _ai.Close();
            _questionCompletion?.TrySetResult(null);
        }
        public async Task<string?> AskQuestionAsync(string question, IReadOnlyList<string> options, CancellationToken ct)
        {
            if (_questionCompletion is not null) throw new InvalidOperationException("A question is already open.");
            var pending = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            _questionCompletion = pending;
            _questionHost.Children.Add(new AiQuestionPanel(question, options, choice => pending.TrySetResult(choice)));
            AppNotifications.Show(_w, UiStrings.AiNotify_Question, question);
            using var cancellation = ct.Register(() => Dispatcher.UIThread.Post(() => pending.TrySetResult(null)));
            try
            {
                var choice = await pending.Task;
                ct.ThrowIfCancellationRequested();
                if (choice is not null)
                    AddSystemLine(options.Contains(choice) ? UiStrings.FormatAiQuestion_Selected(choice: choice)
                        : UiStrings.FormatAiQuestion_Custom(answer: choice), error: false);
                return choice;
            }
            finally
            {
                _questionHost.Children.Clear();
                _questionCompletion = null;
            }
        }

        /// <summary>AI가 권하는 상점 에셋 카드를 입력란 위에 띄우고 답을 기다린다(받기 true · 안 받기 false · 취소 null).</summary>
        public async Task<bool?> OfferStoreAssetAsync(StoreAssetOffer offer, CancellationToken ct)
        {
            if (_questionCompletion is not null) throw new InvalidOperationException("A question is already open.");
            var pending = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            _questionCompletion = pending;
            _questionHost.Children.Add(new StoreOfferPanel(offer, accepted => pending.TrySetResult(accepted is { } a ? (a ? "yes" : "no") : null)));
            AppNotifications.Show(_w, UiStrings.AiNotify_Question, offer.Entry.DisplayName);
            using var cancellation = ct.Register(() => Dispatcher.UIThread.Post(() => pending.TrySetResult(null)));
            try
            {
                var answer = await pending.Task;
                ct.ThrowIfCancellationRequested();
                if (answer is null) return null;
                bool yes = answer == "yes";
                AddSystemLine(yes ? UiStrings.FormatAiStore_Downloading(name: offer.Entry.DisplayName) : UiStrings.FormatAiStore_DeclinedLine(name: offer.Entry.DisplayName), error: false);
                return yes;
            }
            finally
            {
                _questionHost.Children.Clear();
                _questionCompletion = null;
            }
        }

        /// <summary>이번 차례에 받은 상점 에셋이 있으면 입력란 위에 "마음에 드셨나요?"(좋아요·닫기) 카드를 띄운다(닫을 때까지 남음).</summary>
        private void ShowStoreFeedback()
        {
            var downloads = _w._mcp.Tools.TurnDownloads;
            if (downloads.Count == 0) return;
            var list = downloads.ToList();
            downloads.Clear();
            StoreFeedbackPanel? panel = null;
            panel = new StoreFeedbackPanel(_w, list, () => _feedbackHost.Children.Remove(panel!));
            _feedbackHost.Children.Add(panel);
        }

        private void FocusInput() => Dispatcher.UIThread.Post(() => _input.Focus(), DispatcherPriority.Background);

        // ───────────── 상태 확인(설치 → 로그인 → 채팅) ─────────────

        private void SetHeader(string text, bool inChat)
        {
            StatusText = text;
            InChat = inChat;
            Model.IsEnabled = inChat;
            if (IsShown) _w.RefreshHeader();
        }

        private void SetBody(Control content) => Root.Child = content;

        private async Task CheckAsync()
        {
            if (_checking || _w._shutdown) return;
            _checking = true;
            try
            {
                LeaveLogin();
                SetHeader(UiStrings.S_ChatWindow_CheckAsync_F75B2590E0, inChat: false);
                SetBody(new TextBlock
                {
                    Text = string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_CheckAsync_CA460A15B1,Provider.ProductName),
                    Foreground = AppTheme.DimTextBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                }.HelpAt("ai-setup"));
                var path = Provider.Locate(_w._settings);
                if (path is null)
                {
                    StopTurn();
                    _ai.DropSession();
                    ShowNoCli();
                    return;
                }
                if (_ai.CliPath != path)
                {
                    StopTurn();
                    _ai.DropSession();
                }
                _ai.CliPath = path;
                var status = await Provider.GetAuthStatusAsync(path);
                if (_w._shutdown) return;
                if (status.LoggedIn) ShowChat(status);
                else ShowLogin(status);
            }
            finally
            {
                _checking = false;
            }
        }

        private async void Recheck() => await CheckAsync();
        private async Task PollInstallAsync()
        {
            if (_installChecking || _checking || _w._shutdown) return;
            _installChecking = true;
            try
            {
                var path = Provider.Locate(_w._settings);
                if (path is null) return;
                if (_ai.CliPath != path)
                {
                    await CheckAsync();
                    return;
                }
                var status = await Provider.GetAuthStatusAsync(path);
                if (!_w._shutdown && status.LoggedIn) ShowChat(status);
            }
            finally
            {
                _installChecking = false;
            }
        }

        private void StartInstall()
        {
            var steps = AiInstaller.Preview(Provider);
            if (Ui.Ask(_w, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_StartInstall_8776DA7BEF,Provider.ProductName,steps),
                    UiStrings.S_ChatWindow_StartInstall_BD9FDFD3C7, MessageButtons.OKCancel, MessageIcon.Question) != DialogResult.OK) return;
            if (!AiInstaller.OpenTerminal(Provider, out var error))
            {
                Ui.Error(_w, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_StartInstall_4B456B142A,error));
                return;
            }
            _installPoll.Start();
            ShowNoCli();
        }


        /// <summary>CLI가 없을 때: 설치 안내.</summary>
        private void ShowNoCli()
        {
            var p = Provider;
            SetHeader(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowNoCli_C0F440A767,p.ProductName), inChat: false);
            const string failAnchor = "If installation fails";
            var stack = new StackPanel { Spacing = 8, Margin = new Thickness(14, 12) }.HelpAt("ai-setup", anchor: "Installing a CLI");
            stack.Children.Add(TitleText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowNoCli_EB50F0AD30,p.ProductName)));
            stack.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowNoCli_A6A8288124,p.ProductName,p.Command,p.AccountText) +
                                        UiStrings.S_ChatWindow_ShowNoCli_4D48263369));
            var install = Ui.Button(UiStrings.S_ChatWindow_ShowNoCli_ED06427F94, (_, _) => StartInstall()).HelpAt("ai-setup", anchor: "If the CLI is missing");
            install.HorizontalAlignment = HorizontalAlignment.Left;
            stack.Children.Add(install);
            if (_installPoll.IsEnabled) stack.Children.Add(WrapText(UiStrings.S_ChatWindow_ShowNoCli_37191A6276, dim: true));
            else stack.Children.Add(WrapText(UiStrings.S_ChatWindow_ShowNoCli_3EA0647605, dim: true));
            foreach (var (title, command) in p.InstallCommands) stack.Children.Add(_w.CommandBox(title, command).HelpAt("ai-setup", anchor: failAnchor));
            var recheck = Ui.Button(UiStrings.S_ChatWindow_ShowNoCli_2736EF27CC, (_, _) => Recheck()).HelpAt("ai-setup", anchor: failAnchor);
            recheck.HorizontalAlignment = HorizontalAlignment.Left;
            stack.Children.Add(recheck);

            var overridePath = p.GetPathOverride(_w._settings);
            var pathBox = new TextBox { Text = overridePath ?? "", Watermark = p.PathExample, Margin = new Thickness(0, 2) };
            var browse = Ui.Button(UiStrings.S_ChatWindow_ShowNoCli_F47FA9147B, (_, _) =>
            {
                if (Ui.OpenFile(_w, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowNoCli_3F2EDB54CC,p.Command), null) is { } picked) pathBox.Text = picked;
            });
            var apply = Ui.Button(UiStrings.S_ChatWindow_ShowNoCli_306897216F, (_, _) =>
            {
                var text = (pathBox.Text ?? "").Trim();
                p.SetPathOverride(_w._settings, text.Length == 0 ? null : text);
                Recheck();
            });
            var pathRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
            pathRow.Children.Add(pathBox);
            Grid.SetColumn(browse, 1);
            pathRow.Children.Add(browse);
            Grid.SetColumn(apply, 2);
            pathRow.Children.Add(apply);
            var pathStack = new StackPanel { Spacing = 4 };
            pathStack.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowNoCli_1CC476FE7A,p.Command,p.Command,p.Command), dim: true));
            pathStack.Children.Add(pathRow);
            if (!string.IsNullOrWhiteSpace(overridePath))
                pathStack.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowNoCli_F8C688F131,p.Command,overridePath), error: true));
            stack.Children.Add(Ui.Group(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowNoCli_09620464D8,p.Command), pathStack).HelpAt("ai-setup", anchor: failAnchor));
            SetBody(Ui.ScrollHost(stack));
        }

        /// <summary>로그인 안 됨: 숨은 로그인(주소 표시)·터미널 로그인·다시 확인.</summary>
        private void ShowLogin(AuthStatus status)
        {
            var p = Provider;
            if (p is ApiProvider api)
            {
                ShowApiLogin(api, status);
                return;
            }
            SetHeader(UiStrings.S_ChatWindow_ShowLogin_3B08918AF3, inChat: false);
            var stack = new StackPanel { Spacing = 8, Margin = new Thickness(14, 12) }.HelpAt("ai-setup", anchor: "Signing in");
            stack.Children.Add(TitleText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowLogin_9B4E400681,p.Name)));
            stack.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowLogin_4B41926EA7,p.AccountText,p.Name) +
                                        string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowLogin_7211786FF1,p.ProductName)));
            if (status.Error is { } err) stack.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowLogin_BDF84EA2D9,err), error: true));
            var info = new StackPanel { Spacing = 6 };
            var login = Ui.Button(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowLogin_86A2C2515E,p.Name), (_, _) => StartLogin(info));
            login.IsVisible = p.SupportsHiddenLogin;
            var terminal = Ui.Button(UiStrings.S_ChatWindow_ShowLogin_F93C9FEC46, (_, _) => StartTerminalLogin(info)).Tip(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ShowLogin_B35819C965,p.Command,string.Join(' ', p.LoginArgs)));
            var recheck = Ui.Button(UiStrings.S_ChatWindow_ShowLogin_E9BFEE873E, (_, _) => Recheck());
            stack.Children.Add(new WrapPanel { Children = { login, terminal, recheck } });
            stack.Children.Add(info);
            if (p.ApiKeyVariable is { } variable) stack.Children.Add(ApiKeyGroup(UiStrings.FormatAiKey_CliHint(product: p.ProductName, variable: variable)));
            SetBody(Ui.ScrollHost(stack));
        }

        /// <summary>API AI(베타)의 연결 화면: 키 넣는 칸(Ollama는 서버 주소와 모델 받기 안내)·다시 확인.</summary>
        private void ShowApiLogin(ApiProvider api, AuthStatus status)
        {
            SetHeader(UiStrings.S_ChatWindow_ShowLogin_3B08918AF3, inChat: false);
            var stack = new StackPanel { Spacing = 8, Margin = new Thickness(14, 12) };
            stack.Children.Add(TitleText(UiStrings.FormatAiKey_ApiTitle(name: api.Name)));
            stack.Children.Add(WrapText(api.NeedsKey ? UiStrings.FormatAiKey_ApiHint(name: api.Name) : UiStrings.AiKey_OllamaHint));
            if (status.Error is { } err) stack.Children.Add(WrapText(err, error: true));
            if (api.NeedsKey) stack.Children.Add(ApiKeyGroup(null));
            else
            {
                var url = new TextBox { Text = _w._settings.OllamaUrl ?? OllamaProvider.DefaultUrl, Watermark = OllamaProvider.DefaultUrl, Margin = new Thickness(0, 2) };
                var save = Ui.Button(UiStrings.AiKey_Connect, (_, _) =>
                {
                    var text = (url.Text ?? "").Trim().TrimEnd('/');
                    _w._settings.OllamaUrl = text.Length == 0 || text == OllamaProvider.DefaultUrl ? null : text;
                    Recheck();
                });
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
                row.Children.Add(url);
                Grid.SetColumn(save, 1);
                row.Children.Add(save);
                var group = new StackPanel { Spacing = 6 };
                group.Children.Add(row);
                var download = Ui.Button(UiStrings.AiKey_OllamaDownload, (_, _) => AiCli.OpenUrl("https://ollama.com/download"));
                download.HorizontalAlignment = HorizontalAlignment.Left;
                group.Children.Add(download);
                group.Children.Add(_w.CommandBox(UiStrings.AiKey_OllamaPull, "ollama pull qwen3"));
                stack.Children.Add(Ui.Group(UiStrings.AiKey_OllamaUrl, group));
            }
            var recheck = Ui.Button(UiStrings.S_ChatWindow_ShowLogin_E9BFEE873E, (_, _) => Recheck());
            recheck.HorizontalAlignment = HorizontalAlignment.Left;
            stack.Children.Add(recheck);
            SetBody(Ui.ScrollHost(stack));
        }

        /// <summary>API 키 넣는 묶음 상자: 안내(<paramref name="hint"/>, null이면 없음)·키 칸·저장하고 연결·키 받는 곳 열기.</summary>
        private Control ApiKeyGroup(string? hint)
        {
            var p = Provider;
            var group = new StackPanel { Spacing = 6 };
            if (hint is not null) group.Children.Add(WrapText(hint, dim: true));
            var key = new TextBox { PasswordChar = '*', Watermark = UiStrings.AiKey_Watermark, Margin = new Thickness(0, 2) };
            var error = WrapText("", error: true);
            error.IsVisible = false;
            var save = Ui.Button(UiStrings.AiKey_Connect, (_, _) =>
            {
                var text = (key.Text ?? "").Trim();
                if (text.Length == 0) return;
                try
                {
                    AiKeys.Set(p.Id, text);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    error.Text = ex.Message;
                    error.IsVisible = true;
                    return;
                }
                _ai.Session?.Restart();
                Recheck();
            });
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Children.Add(key);
            Grid.SetColumn(save, 1);
            row.Children.Add(save);
            group.Children.Add(row);
            if (p.ApiKeyUrl is { } url)
            {
                var open = Ui.Button(UiStrings.AiKey_GetKey, (_, _) => AiCli.OpenUrl(url)).Tip(url);
                open.HorizontalAlignment = HorizontalAlignment.Left;
                group.Children.Add(open);
            }
            group.Children.Add(error);
            return Ui.Group(UiStrings.AiKey_Title, group);
        }

        private void StartLogin(StackPanel info)
        {
            if (_ai.CliPath is not { } path) return;
            LeaveLogin();
            info.Children.Clear();
            info.Children.Add(WrapText(UiStrings.S_ChatWindow_StartLogin_BDD2BF6309, dim: true));
            var urls = new StackPanel { Spacing = 4 };
            var output = WrapText("", dim: true);
            var codeBox = new TextBox { Watermark = UiStrings.S_ChatWindow_StartLogin_B79F003D82, Margin = new Thickness(0, 2) };
            var codeRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            codeRow.Children.Add(codeBox);
            var takesCode = Provider.LoginTakesCode;
            var login = new CliLogin(Provider, path);
            var sendCode = Ui.Button(UiStrings.S_ChatWindow_StartLogin_B3F1AA5FE7, (_, _) =>
            {
                if (string.IsNullOrWhiteSpace(codeBox.Text)) return;
                login.SendCode(codeBox.Text);
                codeBox.Text = "";
            });
            Grid.SetColumn(sendCode, 1);
            codeRow.Children.Add(sendCode);
            var codePanel = new StackPanel { Spacing = 2, IsVisible = false };
            codePanel.Children.Add(WrapText(UiStrings.S_ChatWindow_StartLogin_1F1673FEF2, dim: true));
            codePanel.Children.Add(codeRow);
            info.Children.AddRange([urls, codePanel, output]);

            login.UrlFound += url =>
            {
                urls.Children.Add(_w.LinkRow(url));
                codePanel.IsVisible = takesCode;
            };
            login.OutputLine += line => output.Text = line;
            login.Succeeded += st =>
            {
                if (!ReferenceEquals(_login, login)) return;
                _login = null;
                login.Dispose();
                ShowChat(st);
            };
            login.Failed += message =>
            {
                if (!ReferenceEquals(_login, login)) return;
                _login = null;
                login.Dispose();
                codePanel.IsVisible = false;
                info.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_StartLogin_6D8D76D688,message), error: true));
            };
            try
            {
                login.Start();
                _login = login;
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
            {
                login.Dispose();
                info.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_StartLogin_80640A2D7A,Provider.Command,ex.Message), error: true));
            }
        }

        private void StartTerminalLogin(StackPanel info)
        {
            if (_ai.CliPath is not { } path) return;
            LeaveLogin();
            info.Children.Clear();
            var command = $"{Provider.Command} {string.Join(' ', Provider.LoginArgs)}";
            if (!AiCli.OpenLoginTerminal(path, Provider.LoginArgs, out var error))
            {
                info.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_StartTerminalLogin_B0C0F4D01D,error,command), error: true));
                return;
            }
            info.Children.Add(WrapText(UiStrings.S_ChatWindow_StartTerminalLogin_067B1B838D, dim: true));
            _terminalPoll.Start();
        }

        /// <summary>터미널 로그인 중: 2초마다 로그인 상태를 본다.</summary>
        private async Task PollLoginAsync()
        {
            if (_polling || _ai.CliPath is not { } path) return;
            _polling = true;
            try
            {
                var status = await Provider.GetAuthStatusAsync(path);
                if (_terminalPoll.IsEnabled && status.LoggedIn && !_w._shutdown)
                {
                    _terminalPoll.Stop();
                    ShowChat(status);
                }
            }
            finally
            {
                _polling = false;
            }
        }

        /// <summary>로그인 화면을 떠남: 숨은 로그인 프로세스·상태 확인 타이머를 끝낸다.</summary>
        private void LeaveLogin()
        {
            _terminalPoll.Stop();
            _login?.Dispose();
            _login = null;
        }

        private void ShowChat(AuthStatus status)
        {
            _installPoll.Stop();
            LeaveLogin();
            if (_ai.CliPath is not { } path) return;
            var who = status.Describe();
            // 모델 목록을 새로 읽는다(CLI가 받아 둔 목록이 바뀌었거나, API AI는 로그인 확인 때 새로 받음)
            _models.Fill();
            SetHeader(who.Length > 0 ? who : UiStrings.S_ChatWindow_ShowChat_B46AD2AE0A, inChat: true);
            if (_ai.Session is null) AttachSession(Provider.CreateSession(path, _w._mcp, () => AiCli.ChatSystemPrompt(_w._settings), McpScope.Full));
            EnterChat();
            _ = ShowUpdateAsync(path);
        }

        /// <summary>CLI 업데이트 알림 칸(입력란 위 — 대화를 바꿔도 남음).</summary>
        private readonly StackPanel _updateHost;

        /// <summary>
        /// 이 CLI에 새 버전이 있으면 입력란 위에 알림 칸(설치된·최신 버전, 업데이트 단추, 닫기)을 보인다. 실행 파일마다 앱을 켜 둔 동안 한 번 확인한다.
        /// </summary>
        private async Task ShowUpdateAsync(string path)
        {
            if (Provider.IsApi || await AiUpdateCheck.CheckAsync(Provider, path) is not { } update || _w._shutdown || _ai.CliPath != path || _updateHost.Children.Count > 0) return;
            var text = new TextBlock
            {
                Text = UiStrings.FormatChat_Update_Available(product: Provider.ProductName, installed: update.Installed, latest: update.Latest),
                TextWrapping = TextWrapping.Wrap,
                Foreground = AppTheme.TextBrush,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var updateButton = Ui.Button(VectorIcon.Download, UiStrings.Chat_Update_Button, (_, _) => StartUpdate(path)).Tip(UiStrings.Chat_Update_ButtonTip);
            var close = Ui.IconButton(VectorIcon.X, UiStrings.Chat_Update_Close, (_, _) => _updateHost.Children.Clear(), 24, 12);
            updateButton.VerticalAlignment = close.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(close, Dock.Right);
            DockPanel.SetDock(updateButton, Dock.Right);
            _updateHost.Children.Add(new Border
            {
                BorderBrush = AppTheme.AccentBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 4, 4, 4),
                Margin = new Thickness(0, 0, 0, 6),
                Child = new DockPanel { Children = { close, updateButton, text } },
            });
        }

        /// <summary>
        /// 업데이트 단추: 차례가 돌면 끝난 뒤 하라고 알린다. 아니면 확인을 받고 대화 프로세스를 끝낸 뒤(실행 중인 파일은 바꿀 수 없음) 업데이트만 하는 터미널을 연다(로그인은 건너뜀).
        /// 다음 메시지부터 새 버전으로 다시 띄운다.
        /// </summary>
        private void StartUpdate(string path)
        {
            if (IsRunning || _w.RunningTab is not null)
            {
                Ui.Info(_w, UiStrings.Chat_Update_Busy);
                return;
            }
            if (Ui.Ask(_w, UiStrings.FormatChat_Update_Confirm(product: Provider.ProductName, steps: AiInstaller.Preview(Provider, login: false)), UiStrings.Chat_Update_Button,
                    MessageButtons.OKCancel, MessageIcon.Question) != DialogResult.OK) return;
            _ai.Session?.Restart();
            if (!AiInstaller.OpenTerminal(Provider, out var error, login: false))
            {
                AddSystemLine(UiStrings.FormatAiStatus_ActionFailed(reason: error), error: true, record: false);
                return;
            }
            AiUpdateCheck.Forget(Provider, path);
            _updateHost.Children.Clear();
            AddSystemLine(UiStrings.FormatChat_Update_Opened(product: Provider.ProductName), error: false, record: false);
        }

        /// <summary>시험용(<see cref="ChatWindow.ShowChatWithoutCli"/>): CLI 확인·로그인 없이 주어진 세션으로 채팅 화면을 연다.</summary>
        public void ShowChatWithoutCli(IChatSession session)
        {
            _started = true;
            AttachSession(session);
            SetHeader(Provider.Name, inChat: true);
            EnterChat();
        }

        /// <summary>새 세션을 붙인다(앞 세션은 끝냄). 열어 둔 저장 대화가 있으면 그 세션을 이어 가게 한다(CLI 경로가 바뀌어 세션을 새로 만들 때 등).</summary>
        private void AttachSession(IChatSession session)
        {
            _ai.Attach(session, _models.Current);
            if (_ai.Chat?.SessionId is { } id) session.Resume(id, _ai.Chat.SessionDirectory);
        }

        /// <summary>채팅 화면을 보인다. 처음이면 마지막으로 보던 대화(없거나 지워졌으면 목록)를 되살린다.</summary>
        private void EnterChat()
        {
            SetBody(_chatPanel);
            if (!_restored)
            {
                _restored = true;
                RestoreLastView();
            }
            UpdateInputState();
            if (IsShown) FocusInput();
        }

        // ───────────── 대화 진행 이벤트(가려져 있어도 이 탭에 쓴다) ─────────────

        private static bool AffectsDrawing(string name) => name is
            "draw_pixels" or "set_pixels" or "draw_shape" or "fill" or "clear" or "replace_color" or
            "add_part" or "set_part" or "move_layer" or "delete_layer" or "set_skin" or "edit_skin" or "apply_skin_preset" or
            "add_effect" or "set_effect" or "remove_effect" or "apply_effects" or "resize_canvas" or
            "set_tiles" or "paint_auto_tile" or "clear_tiles" or "set_tile_floor" or "add_tilemap_layer" or "add_tile" or "set_tile" or "delete_tile" or "draw_tile_pixels";

        /// <summary>세션·차례 이벤트를 받아 이 탭의 대화에 그린다(이벤트는 지금 세션 것만 옴).</summary>
        private void HookChat()
        {
            _ai.FollowUp = ReviewFollowUp;
            _ai.StreamOpened += () =>
            {
                var host = _w.AnswerView();
                _streamHost = host;
                AddItem(host);
            };
            _ai.StreamChanged += ScheduleStreamRender;
            _ai.StreamClosed += text =>
            {
                if (_streamHost is { } host && text.Length > 0) host.SetText(text);
                _streamHost = null;
            };
            _ai.Answer += text =>
            {
                if (_streamHost is { } host)
                {
                    host.SetText(text);
                    _streamHost = null;
                }
                else AddItem(_w.AnswerView(text));
            };
            _ai.ToolStarted += (info, call) =>
            {
                SetPhase("run", info.Name);
                var line = ToolLine(call.Item.Text, error: false);
                if (_turn is { } t) t.ToolLines[call] = line;
                AddItem(line);
            };
            _ai.BlockStarted += SetPhase;
            _ai.BlockProgress += chars => _phaseChars += chars;
            _ai.ToolFinished += (info, call) =>
            {
                if (info.ToolUseId.Length > 0) SetPhase("wait", null);
                if (call is null || _turn is not { } t || !t.ToolLines.Remove(call, out var line)) return;
                if (info.IsError)
                {
                    line.Foreground = ErrorBrush;
                    if (info.Text.Length > 0) line.Text += $" — {info.Text}";
                    call.Item.Error = true;
                }
                else if (AffectsDrawing(call.Name)) t.DrawingChanged = true;
                else if (call.Name == "generate_pixel_art") t.Generated = true;
                line.Text += $" ({ToolDuration(call.Elapsed)})";
                call.Item.Text = line.Text;
            };
            _ai.TurnContinued += () => SetPhase("wait", null);
            _ai.TurnEnding += OnTurnEnding;
            _ai.TurnEnded += OnTurnEnded;
            _ai.Problem += text => AddSystemLine(text, error: true);
            // 로그인이 풀렸으면 로그인 화면으로(대화 내용은 남아 있다가 다시 로그인하면 보인다).
            _ai.LoginLost += Recheck;
            _ai.Notice += text => AddSystemLine(text, error: false);
            _ai.McpProblem += text => AddSystemLine(text, error: true).HelpAt("ai-troubleshoot", anchor: "When the AI can't reach the editor");
            _ai.ModelRemembered += () => _models.Fill();
            _ai.SaveFailed += message =>
            {
                if (!_w._shutdown) AddSystemLine(message, error: true, record: false);
            };
        }

        /// <summary>
        /// 직접 찍기 차례가 그림을 바꾸고 끝나면(한 번만) 같은 차례로 다시 검토시킨다: 도구를 다시 부르지 않아도 모델이 합쳐진 전체 그림을 보도록 현재 프레임을 붙인다.
        /// </summary>
        private (string Message, IReadOnlyList<byte[]> Images)? ReviewFollowUp()
        {
            if (_turn is not { ReviewsDrawing: true } turn || !turn.DrawingChanged || turn.ReviewRequested) return null;
            turn.ReviewRequested = true;
            var image = _w._mcp.Tools.Call("get_image", null);
            var png = image["isError"]?.GetValue<bool>() == false && image["content"]?[0]?["data"] is { } data
                ? Convert.FromBase64String(data.GetValue<string>()) : null;
            IReadOnlyList<byte[]> images = png is null ? [] : [png];
            return (AiCli.VisualReviewPrompt, images);
        }

        // ───────────── 보내기·차례 ─────────────

        /// <summary>모델을 바꿈(설정에는 이미 남음): 세션이 있으면 도는 차례를 멈추고 같은 대화를 이어 다음 메시지부터 새 모델로 띄운다.</summary>
        private void OnModelChanged(string? model, string notice)
        {
            if (_ai.Session is null) return;
            StopTurn();
            _ai.ChangeModel(model);
            AddSystemLine(notice, error: false);
        }

        /// <summary>"새 대화" 단추: 도는 차례를 멈추고 세션을 잊은 뒤 지난 대화 목록을 보인다(입력란에 쓰면 새 대화가 시작됨).</summary>
        public void NewConversation()
        {
            _pending.ClearAll();
            StopTurn();
            _ai.NewChat();
            ClearTranscript();
            ShowView(TabView.List);
            FocusInput();
        }

        /// <summary>
        /// 입력란의 메시지를 보낸다. 어느 탭의 차례가 돌고 있으면 대기 줄에 넣고, 차례가 모두 끝나면 보낸다
        /// (실행취소 묶음은 하나만 열 수 있어 차례는 모든 탭을 통틀어 하나만 돈다).
        /// </summary>
        private void Send()
        {
            if (_ai.Session is null || _w._shutdown) return;
            if (IsRunning || _w.RunningTab is not null)
            {
                _pending.AddFromInput();
                return;
            }
            var text = _imageInput.StoredText();
            var attachments = _imageInput.Attachments.ToList();
            if (text.Length == 0 && attachments.Count == 0) return;
            if (SendMessage(text, attachments)) _imageInput.Clear();
        }

        /// <summary>
        /// 그림 표시 창에서 보낸 메시지(글 + 첨부): 어느 탭의 차례가 돌면 대기 줄에, 아니면 바로 보낸다(입력란은 그대로).
        /// AI가 아직 준비되지 않았으면(설치·로그인 전) 알리고 false.
        /// </summary>
        public bool SendComposed(string text, IReadOnlyList<ChatAttachment> attachments)
        {
            if (_ai.Session is null || _w._shutdown)
            {
                Ui.Warn(_w, UiStrings.Chat_ImageMarkup_NotReady);
                return false;
            }
            if (IsRunning || _w.RunningTab is not null)
            {
                _pending.Add(text, attachments);
                return true;
            }
            return SendMessage(text, attachments);
        }

        /// <summary>대기 줄에 메시지가 있는지(차례가 끝나면 창이 <see cref="SendQueued"/>를 부름).</summary>
        public bool HasPending => _pending.Count > 0;

        /// <summary>어느 탭의 차례도 돌지 않으면 대기 줄의 다음 메시지를 보낸다(보내지 못하면 입력란이 비어 있을 때 그리로 되돌림).</summary>
        public void SendQueued()
        {
            if (_ai.Session is null || _w._shutdown || IsRunning || _w.RunningTab is not null || _pending.TakeNext() is not { } next) return;
            if (!SendMessage(next.Text, next.Attachments) && _imageInput.StoredText().Length == 0 && _imageInput.Attachments.Count == 0)
                _imageInput.Restore(next.Text, next.Attachments);
        }

        /// <summary>메시지 하나로 새 차례를 연다. 보냈으면 true.</summary>
        private bool SendMessage(string text, IReadOnlyList<ChatAttachment> attachments)
        {
            if (_ai.Session is not { } session) return false;
            if (_ai.CliPathChanged)
            {
                AddSystemLine(UiStrings.Chat_CliPathChanged, error: false, record: false).HelpAt("ai-troubleshoot", anchor: "When the CLI path changes");
                Recheck();
                return false;
            }
            // 제목·차례 이름에 쓸 보이는 글.
            var plain = ChatImageTokens.Plain(text, UiStrings.Chat_Image_Label).Trim();
            // 목록에서 보내면 새 대화로.
            if (_view == TabView.List)
            {
                _ai.NewChat();
                ClearTranscript();
                ShowView(TabView.Chat);
            }
            session.WorkingDirectory = _w.ProjectFolder();
            session.Model = _models.Current;
            // "지금 그림만": 보내는 순간 열린 문서로 편집 범위를 정하고(도구가 막음), AI에게도 알린다.
            var ctx = _w._ctx;
            var scope = _w._settings.AiCurrentFileOnly && ctx.Project is { } sp ? new EditScope(sp) : null;
            _w._mcp.Tools.Scope = scope;
            _w._mcp.Tools.ImageProvider = Provider.Id;
            // 마지막 차례를 지운 대화: CLI 세션에서는 차례를 뺄 수 없으므로 새 세션으로 보내고, 남은 대화 정리를 앞에 붙인다.
            var modelText = ChatImageTokens.ToModel(text);
            var message = scope is null ? modelText : UiStrings.FormatChat_FileOnly_Prefix(name: scope.Project.DisplayName, text: modelText);
            // 그리는 방식: Claude는 직접 찍기. Codex 자동 모드는 "지금 그림만"이 켜졌으면 직접 찍고, 아니면 그림 생성을 먼저(안 되면 직접 찍기).
            var drawingMode = _w._settings.AiDraw.EffectiveMode(Provider.Id, scope is not null);
            bool fallback = drawingMode == AiDrawMode.Generate && _w._settings.AiDraw.Mode == AiDrawMode.Auto;
            message = AiCli.DrawingModeLine(drawingMode, AiDrawSettings.CanGenerate(Provider.Id), fallback) + "\n" + message;
            // 애니메이션 탭을 보고 있으면 "애니메이션 만들어 줘"는 무대 키프레임(그림 생성이 아님)
            if (_w._mcp.Tools.Host.AnimationTabShown) message = AiCli.AnimationTabLine + "\n" + message;
            // "팔레트 색만 사용": 처음부터 팔레트 색으로 그리게 활성 팔레트 색을 알린다(도구도 다른 색은 가장 가까운 팔레트 색으로 바꿈).
            if (_w._settings.AiDraw.PaletteOnly && new PaletteLock(_w._mcp.Tools.Host.Palette) is { IsEmpty: false } palette)
                message = AiCli.PaletteLine(palette) + "\n" + message;
            if (_ai.Chat is { NeedsRecap: true })
            {
                session.Reset();
                if (ChatRecap.Build(_ai.Items) is { } recap) message = ChatRecap.Compose(recap, message);
            }
            // 그리기 프롬프트·도구 설정을 바꿨으면 같은 대화를 이어 새 시스템 프롬프트·도구 목록으로 다시 띄운다(Claude는 프로세스를 띄울 때만 읽음).
            var systemPrompt = AiCli.ChatSystemPrompt(_w._settings);
            if (_sentPrompt is not null && _sentPrompt != systemPrompt) session.Restart();
            _sentPrompt = systemPrompt;
            _w._mcp.Tools.TurnImages = [.. attachments.Select(a => (a.Png, a.PixelArt))];
            _w._mcp.Tools.TurnMessage = modelText.Trim();
            if (_ai.StartTurn(message, attachments) is { } error)
            {
                ClearMcpTurn();
                AddSystemLine(error, error: true, record: false);
                return false;
            }
            _follow = true;
            var userItem = _ai.RecordUser(text, attachments);
            AddUserBubble(userItem, [.. attachments.Select(a => (Bitmap?)a.Thumb)], attachments);
            if (scope is not null) AddSystemLine(UiStrings.FormatChat_FileOnly_Notice(name: scope.Project.DisplayName), error: false).HelpAt("ai-file-only", anchor: "The chat shows the scope");

            var label = string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_Send_9DB69B8394,Provider.Name,Shorten(plain.Length > 0 ? plain : UiStrings.S_ChatWindow_Send_A2D9AB8F67, 24));
            var turn = new Turn(label) { DirectDrawing = drawingMode == AiDrawMode.Direct, DirectFallback = fallback };
            if (_w._ctx.Project is { } p)
            {
                // 사용자가 하던 떠 있는 선택 편집은 이 차례에 섞이지 않게 먼저 확정한다.
                _w._ctx.CommitFloating();
                p.History.BeginGroup(label);
                turn.Project = p;
            }
            _turn = turn;
            _messages.Children.Add(_thinking);
            _turnStart = DateTime.UtcNow;
            SetPhase("wait", null);
            _progressTimer.Start();
            _w.OnTurnsChanged();
            return true;
        }

        public void StopTurn()
        {
            if (!IsRunning) return;
            _w._mcp.Tools.CancelAiDraw();
            _questionCompletion?.TrySetResult(null);
            _ai.StopTurn();
        }

        /// <summary>차례의 MCP 상태(편집 범위·이번 첨부·메시지)를 비운다.</summary>
        private void ClearMcpTurn()
        {
            _w._mcp.Tools.Scope = null;
            _w._mcp.Tools.TurnImages = [];
            _w._mcp.Tools.TurnMessage = "";
        }

        /// <summary>차례가 끝나는 중(끝 줄 앞): 실행취소 묶음을 닫고, 오류가 있으면 보이고, 바뀐 것이 있으면 캔버스 모습과 되돌리기 단추.</summary>
        private void OnTurnEnding(string? error)
        {
            var project = _turn?.Project;
            _turn = null;
            ClearMcpTurn();
            _aiDrawStatus = null;
            _messages.Children.Remove(_thinking);
            _progressTimer.Stop();

            IUndoCommand? group = null;
            if (project is not null && ReferenceEquals(project, _w._ctx.Project)) group = project.History.EndGroup();

            if (error is not null) AddSystemLine(error, error: true);
            if (group is not null && project is not null) AddSnapshot(project, group);
            ShowStoreFeedback();
        }

        /// <summary>차례가 끝나 저장함: 끝 줄(비용·시간)을 붙이고 알린다.</summary>
        private void OnTurnEnded(string? error, bool cancelled, string footer)
        {
            AddItem(FooterLine(footer));
            // 대기 줄에 보낼 메시지가 남아 곧 다음 차례가 이어지면 알리지 않는다(마지막 차례에 한 번만). 오류는 늘 알린다.
            if (!cancelled && (error is not null || !_w._tabs.Any(t => t.HasPending)))
                AppNotifications.Show(_w, error is null ? UiStrings.AiNotify_Done : UiStrings.AiNotify_Error,
                    UiStrings.AiNotify_DoneBody);
            _w.OnTurnsChanged();
        }

        // ───────────── 저장한 대화 ─────────────

        /// <summary>창을 열 때: 마지막으로 보던 대화가 남아 있으면 열고, 아니면(목록이었거나 지워짐) 목록.</summary>
        private void RestoreLastView()
        {
            if (_ai.LoadLastOpen() is { } chat) OpenChat(chat);
            else ShowView(TabView.List);
        }

        /// <summary>가운데를 바꾼다(목록이면 다시 읽어 그림).</summary>
        private void ShowView(TabView view)
        {
            _view = view;
            if (view == TabView.List)
            {
                _ai.RememberOpen(null);
                RefreshList();
                _center.Child = _listScroll;
            }
            else _center.Child = _scroll;
        }

        /// <summary>지금 대화 화면을 비운다(세션은 그대로).</summary>
        private void ClearTranscript()
        {
            _messages.Children.Clear();
            _steps.Clear();
            _userTurns.Clear();
            _follow = true;
        }

        /// <summary>목록에서 고른 대화를 연다(그 사이 지워졌으면 목록을 다시 그림).</summary>
        private void OpenSaved(string id)
        {
            if (_ai.Load(id) is { } chat) OpenChat(chat);
            else RefreshList();
        }

        /// <summary>
        /// 저장한 대화를 연다: 줄을 다시 그리고(그때의 되돌리기 단추는 없음), 모델을 그 대화 것으로 고르고,
        /// 세션이 그 CLI 세션을 같은 작업 폴더에서 이어 가게 한다(세션 ID가 없으면 다음 메시지는 새 대화).
        /// </summary>
        private void OpenChat(SavedChat chat)
        {
            StopTurn();
            ClearTranscript();
            _ai.OpenChat(chat);
            foreach (var item in chat.Items) RenderSaved(item);
            _models.Select(chat.Model);
            _ai.ResumeChat(_models.Current);
            AddSystemLine(chat.NeedsRecap ? UiStrings.Chat_History_Recap
                : chat.SessionId is null ? UiStrings.Chat_History_NoSession : UiStrings.Chat_History_Opened, error: false, record: false);
            _ai.RememberOpen(chat.Id);
            ShowView(TabView.Chat);
            Dispatcher.UIThread.Post(() => _scroll.ScrollToEnd(), DispatcherPriority.Background);
            FocusInput();
        }

        /// <summary>저장한 줄 하나를 그린다.</summary>
        private void RenderSaved(ChatItem item)
        {
            switch (item.Kind)
            {
                case ChatItemKind.User:
                    var images = new List<Bitmap?>();
                    foreach (var data in item.Images ?? []) images.Add(data.Length > 0 ? ChatHistoryViews.DecodeImage(data) : null);
                    AddUserBubble(item, images, []);
                    break;
                case ChatItemKind.Assistant:
                    AddItem(_w.AnswerView(item.Text));
                    break;
                case ChatItemKind.AiDrawPrompt:
                    AddItem(_w.AiDrawPromptCard(item.PromptSummary ?? UiStrings.AiDraw_Prompt_Label, item.Text));
                    break;
                case ChatItemKind.Tool:
                    AddItem(ToolLine(item.Text, item.Error));
                    break;
                case ChatItemKind.Notice:
                case ChatItemKind.Error:
                    AddItem(SystemLine(item.Text, item.Kind == ChatItemKind.Error));
                    break;
                case ChatItemKind.Snapshot:
                    if (item.Images is [var png, ..] && ChatHistoryViews.DecodeImage(png) is { } shot)
                        AddItem(new StackPanel { Spacing = 4, Margin = new Thickness(2, 2, 0, 0), Children = { _w.SnapshotView(shot), _w.InsertImageButton(shot) } }.HelpAt("ai-undo"));
                    break;
                case ChatItemKind.AiDraw:
                    AddItem(_w.AiDrawCard(item.Images is [var drawn, ..] ? ChatHistoryViews.DecodeImage(drawn) : null, item.Text,
                        item.Job is { } job && _w._mcp.Tools.Jobs.Exists(job) ? job : null));
                    break;
                case ChatItemKind.Footer:
                    AddItem(FooterLine(item.Text));
                    break;
            }
        }

        /// <summary>지난 대화 목록을 다시 그린다: 안내, 즐겨찾기(위에 고정) → 최근에 고친 순.</summary>
        private void RefreshList()
        {
            _list.Children.Clear();
            var chats = _ai.ListChats();
            var intro = WrapText(chats.Count == 0 ? UiStrings.Chat_History_Empty : UiStrings.Chat_History_StartHint, dim: true).HelpAt("ai-history", anchor: "Type a message in the ⑤ box");
            intro.Margin = new Thickness(2, 2, 2, 6);
            _list.Children.Add(intro);
            if (chats.Count == 0) return;
            _list.Children.Add(new TextBlock
            {
                Text = UiStrings.Chat_History_Title,
                FontWeight = FontWeight.Bold,
                Foreground = AppTheme.TextBrush,
                Margin = new Thickness(2, 0, 0, 2),
            });
            foreach (var c in chats) _list.Children.Add(ListRow(c));
        }

        /// <summary>목록 한 줄(<see cref="ChatHistoryViews.Row"/>): 즐겨찾기 별 · 제목(누르면 열기)과 날짜·모델 · 지우기.</summary>
        private Control ListRow(ChatSummary c) => ChatHistoryViews.Row(c, ModelLabel(c.Model), () => OpenSaved(c.Id), () =>
        {
            if (_ai.ToggleFavorite(c) is { } error) Ui.Error(_w, error);
            RefreshList();
        }, () => DeleteSaved(c), "ai-history");

        private void DeleteSaved(ChatSummary c)
        {
            var title = c.Title.Length > 0 ? c.Title : UiStrings.Chat_History_ImageTitle;
            if (Ui.Ask(_w, UiStrings.FormatChat_History_DeleteAsk(title: title), UiStrings.Chat_History_DeleteTitle, MessageButtons.YesNo, MessageIcon.Question)
                != DialogResult.Yes) return;
            _ai.Delete(c.Id);
            RefreshList();
        }

        /// <summary>모델 값(null = 기본값)의 목록 이름.</summary>
        private string ModelLabel(string? model)
            => _models.Choices.FirstOrDefault(m => m.Value == model)?.Label ?? model ?? _models.Choices.FirstOrDefault()?.Label ?? "";

        /// <summary>
        /// 입력란에 글을 넣고(보내지 않음) 입력란에 포커스. 이미 넣은 그림 칩은 앞에 그대로 둔다(정리 창이 그림을 붙인 뒤 부탁 글을 채움).
        /// 도움말의 예시 부탁과 "AI로 설명 붙이기"가 부른다.
        /// </summary>
        public void Prefill(string text) => _imageInput.Prefill(text);

        /// <summary>그림을 첨부한다(보내지 않음, 크기 규칙은 <see cref="ChatImages.Attachment"/>).</summary>
        public void AttachImage(PixelImage img, bool pixelArt) => _imageInput.AttachImage(img, pixelArt);

        /// <summary>차례 중에 다른 프로젝트가 열리면(new_project 등) 묶음을 새 프로젝트로 옮긴다.</summary>
        public void OnProjectReplaced()
        {
            if (_turn is { } turn)
            {
                turn.Project?.History.EndGroup();
                turn.Project = null;
                if (_w._ctx.Project is { } p)
                {
                    p.History.BeginGroup(turn.Label);
                    turn.Project = p;
                }
            }
            RefreshSteps();
        }

        /// <summary>보내기/정지 단추. 차례가 돌면 보내기 도움말로 대기 줄에 들어간다고 알린다.</summary>
        public void UpdateInputState()
        {
            // 차례가 도는 동안에도 보내기를 둔다(대기 줄에 넣음).
            _stopButton.IsVisible = IsRunning;
            _sendButton.Tip(_w.RunningTab is null ? "Enter" : UiStrings.Chat_SendQueuesTip);
            RefreshTurnActions();
        }

        /// <summary>Enter = 보내기(칩 자판·그림 붙여넣기는 <see cref="ChatImageInput"/>이 먼저 처리).</summary>
        private void OnInputKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || (e.KeyModifiers & KeyModifiers.Shift) != 0) return; // Shift+Enter = 줄바꿈(TextBox가 처리)
            e.Handled = true;
            // 한글 조합 중이던 글자가 먼저 들어가도록 한 박자 늦게 보낸다.
            Dispatcher.UIThread.Post(Send, DispatcherPriority.Background);
        }

        // ───────────── 메시지 목록 ─────────────

        /// <summary>그림 생성 진행: 진행 줄을 그 글로(도구 실행 단계).</summary>
        public void OnAiDrawProgress(string text)
        {
            if (_turn is null) return;
            _aiDrawStatus = text;
            if (_phase != "run")
            {
                _phase = "run";
                _phaseTool = "generate_pixel_art";
                _phaseStart = DateTime.UtcNow;
            }
            UpdateProgress();
        }
        /// <summary>실제 Codex 이미지 생성 지시를 사용자 질문 한 줄로 접어 보이고, 펼쳐 확인할 수 있게 대화에 남긴다.</summary>
        public void OnAiDrawPromptReady(string instruction, int index, int count)
        {
            if (_turn is null || _userTurns.Count == 0) return;
            var question = ChatImageTokens.Plain(_userTurns[^1].Item.Text, UiStrings.Chat_Image_Label).Trim();
            var summary = ChatHistoryStore.MakeTitle(question.Length > 0 ? question : UiStrings.Chat_History_ImageTitle, 100);
            if (count > 1) summary += $" ({index}/{count})";
            AddItem(_w.AiDrawPromptCard(summary, instruction));
            _ai.Record(new ChatItem { Kind = ChatItemKind.AiDrawPrompt, Text = instruction, PromptSummary = summary });
        }

        /// <summary>그림 생성 결과 칸(생성한 원본·결과 글·"변환하기")을 붙이고 저장할 내용에 넣는다(원본이 크면 저장할 그림은 줄여서).</summary>
        public void OnAiDrawCompleted(AiDrawOutcome o)
        {
            var saved = Math.Max(o.Original.Width, o.Original.Height) <= SavedAiDrawSide ? o.Original : AiDrawConversion.Downscale(o.Original, SavedAiDrawSide);
            using var ms = new MemoryStream();
            PngIO.Save(saved, ms);
            AddItem(_w.AiDrawCard(ImageUtil.ToBitmap(o.Original), o.Message, o.Job.Id));
            _ai.Record(new ChatItem { Kind = ChatItemKind.AiDraw, Text = o.Message, Images = [Convert.ToBase64String(ms.ToArray())], Job = o.Job.Id });
        }

        /// <summary>진행 단계를 바꾼다(받은 양·단계 시간은 0부터).</summary>
        private void SetPhase(string phase, string? tool)
        {
            _phase = phase;
            _phaseTool = tool;
            _phaseChars = 0;
            _phaseStart = DateTime.UtcNow;
            if (phase != "run") _aiDrawStatus = null;
            UpdateProgress();
        }

        /// <summary>
        /// "생각 중…" 줄: 지금 하는 일(응답 기다림·생각·도구 호출 작성(받은 양)·도구 실행·답 쓰기) + 그 단계 시간 + 전체 시간.
        /// 큰 그림을 그리는 도구 호출은 작성에 오래 걸리므로 받은 양이 늘어나는 것으로 살아 있음을 보인다.
        /// </summary>
        private void UpdateProgress()
        {
            if (_turn is null) return;
            var now = DateTime.UtcNow;
            static string Time(TimeSpan t) => t.TotalMinutes >= 1 ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_UpdateProgress_A70F7D76B8,(int)t.TotalMinutes,t.Seconds) : string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_UpdateProgress_ACBE1DF02D,t.Seconds);
            string Size(int chars) => chars >= 1024 ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_UpdateProgress_60CB2685BB,chars / 1024.0) : string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_UpdateProgress_97F1F78A01,chars);
            string what = _phase switch
            {
                "thinking" => string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_UpdateProgress_B750FB67DF,Size(_phaseChars)),
                "tool_use" => string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_UpdateProgress_4C23FA2A5B,_phaseTool ?? "?",Size(_phaseChars)),
                "run" when _aiDrawStatus is { } drawing => drawing,
                "run" => string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_UpdateProgress_07B7C8BA45,_phaseTool ?? "?"),
                "text" => UiStrings.S_ChatWindow_UpdateProgress_5CDDDE0C69,
                _ => UiStrings.S_ChatWindow_UpdateProgress_46A1800CB1,
            };
            _thinking.Text = string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_UpdateProgress_A4C73F4DE5,what,Time(now - _phaseStart),Time(now - _turnStart));
        }

        /// <summary>메시지 목록 끝("생각 중…" 앞)에 붙인다.</summary>
        private void AddItem(Control c)
        {
            int idx = _messages.Children.IndexOf(_thinking);
            if (idx >= 0) _messages.Children.Insert(idx, c);
            else _messages.Children.Add(c);
        }

        private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
        {
            if (e.ExtentDelta.Y != 0 || e.ViewportDelta.Y != 0)
            {
                if (_follow) Dispatcher.UIThread.Post(() => _scroll.ScrollToEnd(), DispatcherPriority.Background);
            }
            else if (e.OffsetDelta.Y != 0)
            {
                _follow = _scroll.Offset.Y + _scroll.Viewport.Height >= _scroll.Extent.Height - 24;
            }
        }

        /// <summary>
        /// 사용자 메시지 말풍선. 글에 그림 칩이 있으면 글 사이 그 자리에 칩(작은 미리보기 + 번호)을 넣고, 칩이 없는 예전 대화는 미리보기 줄,
        /// (미리보기를 남기지 못한 그림이 있으면) 그림 표시, 글 순서. 아래에 복사 단추는 항상 보이고 수정·삭제는 마지막 메시지에만 보인다.
        /// <paramref name="images"/> = 첨부 순서(칩 번호 − 1)의 미리보기(없으면 null), <paramref name="attachments"/> = 수정할 때 입력란에 되돌릴 첨부.
        /// 글은 AI 답처럼 끌어서 골라 Ctrl+C로 복사한다. 말풍선 안쪽 여백은 글 칸의 여백이라, 글자 바로 옆 여백에서 끌기 시작해도 골라진다.
        /// </summary>
        private void AddUserBubble(ChatItem item, IReadOnlyList<Bitmap?> images, IReadOnlyList<ChatAttachment> attachments)
        {
            var stack = new StackPanel();
            if (ChatImageTokens.Split(item.Text).Any(s => s.IsImage)) stack.Children.Add(ChatImages.BubbleText(item.Text, images, _w.OpenImageMarkup));
            else
            {
                var thumbs = images.OfType<Bitmap>().Select(b => _w.Thumb(b, pixelArt: true, 72)).ToList();
                if (thumbs.Count > 0)
                {
                    var wrap = new WrapPanel { Margin = new Thickness(8, 6, 8, 0) };
                    foreach (var t in thumbs) wrap.Children.Add(t);
                    stack.Children.Add(wrap);
                }
                int missing = item.ImageCount - thumbs.Count;
                if (missing > 0)
                {
                    stack.Children.Add(new TextBlock
                    {
                        Text = UiStrings.FormatChat_History_ImagesMarker(count: missing),
                        Foreground = AppTheme.DimTextBrush,
                        FontSize = AppTheme.SmallFontSize,
                        Margin = new Thickness(8, stack.Children.Count > 0 ? 4 : 6, 8, 0),
                    });
                }
                if (item.Text.Length > 0)
                {
                    stack.Children.Add(new SelectableTextBlock
                    {
                        Text = item.Text,
                        TextWrapping = TextWrapping.Wrap,
                        Foreground = AppTheme.TextBrush,
                        Padding = new Thickness(8, stack.Children.Count > 0 ? 4 : 6, 8, 6),
                        // 투명 바탕이 있어야 글자 사이·여백에서도 눌린다(바탕이 없으면 글자 위에서만 끌기가 시작됨).
                        Background = Brushes.Transparent,
                    });
                }
                else if (stack.Children.Count > 0)
                {
                    var last = stack.Children[^1];
                    last.Margin = new Thickness(last.Margin.Left, last.Margin.Top, last.Margin.Right, 6);
                }
            }
            var bubble = new Border
            {
                Background = UserBubbleBrush,
                CornerRadius = new CornerRadius(6),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = stack,
            }.HelpAt("ai-chat", anchor: "The sent message shows chips");
            var turnActions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                IsVisible = false,
                Children =
                {
                    TurnButton(VectorIcon.Pencil, UiStrings.Chat_Turn_Edit_Tip, () => RemoveLastTurn(edit: true)).HelpAt("ai-edit-last", anchor: "Edit"),
                    TurnButton(VectorIcon.Trash, UiStrings.Chat_Turn_Delete_Tip, () => RemoveLastTurn(edit: false)).HelpAt("ai-edit-last", anchor: "Delete"),
                },
            };
            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Children =
                {
                    TurnButton(VectorIcon.Copy, UiStrings.Chat_Turn_Copy_Tip, () => _w.CopyText(ChatImageTokens.WithoutTokens(item.Text))).HelpAt("ai-chat", anchor: "Every message you sent"),
                    turnActions,
                },
            };
            var row = new StackPanel { Margin = new Thickness(40, 4, 0, 0), Children = { bubble, actions } };
            AddItem(row);
            _userTurns.Add(new UserTurn(row, item, turnActions, attachments));
            RefreshTurnActions();
        }

        /// <summary>말풍선 아래 작은 아이콘 단추(테 없음, 흐린 색).</summary>
        private static Button TurnButton(VectorIcon icon, string tip, Action click)
        {
            var b = Ui.IconButton(icon, tip, (_, _) => click(), size: 13);
            b.Background = Brushes.Transparent;
            b.BorderThickness = new Thickness(0);
            b.Foreground = AppTheme.DimTextBrush;
            b.Padding = new Thickness(5, 2);
            b.MinHeight = 0;
            b.Focusable = false;
            return b;
        }

        /// <summary>수정·삭제 단추: 마지막 메시지에만 보이고, 어느 탭이든 차례가 도는 동안은 꺼진다(실행취소 묶음이 열려 있음).</summary>
        private void RefreshTurnActions()
        {
            bool idle = _w.RunningTab is null;
            for (int i = 0; i < _userTurns.Count; i++)
            {
                var actions = _userTurns[i].Actions;
                actions.IsVisible = i == _userTurns.Count - 1;
                actions.IsEnabled = idle;
            }
        }

        /// <summary>
        /// 마지막 메시지 삭제(<paramref name="edit"/>면 수정): 그 메시지부터 끝까지(답·도구 줄·캔버스 모습·끝 줄)를 화면과 저장한 대화에서 뺀다.
        /// 그 차례가 바꾼 그림을 아직 되돌릴 수 있으면 함께 되돌릴지 묻는다(취소하면 아무것도 하지 않음).
        /// CLI 세션 기록에서는 차례를 뺄 수 없으므로 세션을 버리고, 다음 메시지는 새 세션 + 남은 대화 정리로 보낸다(<see cref="SavedChat.NeedsRecap"/>).
        /// 차례가 하나도 남지 않으면 저장한 대화 파일을 지운다(다음 메시지가 같은 대화로 다시 저장). 수정은 지운 글(과 이번 실행 중 보낸 첨부)을 입력란에 다시 넣는다.
        /// </summary>
        private void RemoveLastTurn(bool edit)
        {
            if (IsRunning || _w.RunningTab is not null || _userTurns.Count == 0) return;
            var last = _userTurns[^1];
            if (last.Step is { } step && ReferenceEquals(_w._ctx.Project, step.Project) && step.Project.History.UndoDepthOf(step.Command) > 0)
            {
                var answer = Ui.Ask(_w, UiStrings.Chat_Turn_UndoAsk, edit ? UiStrings.Chat_Turn_Edit_Title : UiStrings.Chat_Turn_Delete_Title,
                    MessageButtons.YesNoCancel, MessageIcon.Question, okText: UiStrings.Chat_Turn_UndoAsk_Undo, noText: UiStrings.Chat_Turn_UndoAsk_Keep);
                if (answer is not (DialogResult.Yes or DialogResult.No)) return;
                if (answer == DialogResult.Yes && !UndoTurn(step)) return;
            }

            int at = _messages.Children.IndexOf(last.Row);
            if (at >= 0) _messages.Children.RemoveRange(at, _messages.Children.Count - at);
            _userTurns.RemoveAt(_userTurns.Count - 1);
            if (last.Step is { } removed) _steps.Remove(removed);
            bool hasTurns = _ai.RemoveLastTurn();
            if (hasTurns) AddSystemLine(UiStrings.Chat_Turn_Removed, error: false, record: false);
            RefreshTurnActions();

            if (edit) _imageInput.Restore(last.Item.Text, last.Attachments);
            FocusInput();
        }

        /// <summary>안내·오류 한 줄을 붙이고(그 줄을 돌려줌), <paramref name="record"/>면 저장할 내용에도 넣는다.</summary>
        private SelectableTextBlock AddSystemLine(string text, bool error, bool record = true)
        {
            var line = SystemLine(text, error);
            AddItem(line);
            if (record) _ai.Record(new ChatItem { Kind = error ? ChatItemKind.Error : ChatItemKind.Notice, Text = text });
            return line;
        }

        private static SelectableTextBlock SystemLine(string text, bool error) => new()
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Foreground = error ? ErrorBrush : AppTheme.DimTextBrush,
            FontSize = AppTheme.SmallFontSize,
            Margin = new Thickness(2, 0),
        };

        /// <summary>AI가 부른 도구 한 줄(실패면 오류 색).</summary>
        private static TextBlock ToolLine(string text, bool error) => new()
        {
            Text = text,
            Foreground = error ? ErrorBrush : AppTheme.DimTextBrush,
            FontSize = AppTheme.SmallFontSize,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(2, 0),
        };

        private static string ToolDuration(TimeSpan elapsed) =>
            elapsed.TotalMinutes >= 1 ? $"{(int)elapsed.TotalMinutes}m {elapsed.Seconds}s" : $"{elapsed.Seconds}s";

        /// <summary>차례 끝 비용·시간 줄.</summary>
        private static TextBlock FooterLine(string text) => new()
        {
            Text = text,
            Foreground = AppTheme.DimTextBrush,
            FontSize = AppTheme.SmallFontSize - 1,
            Margin = new Thickness(2, 0, 0, 6),
        };

        /// <summary>
        /// 스트리밍 글을 바로 그리고, 그 뒤 100ms 안에 더 온 글은 한 번에 모아 그린다(조각마다 마크다운을 다시 읽지 않게).
        /// 바뀌지 않은 앞쪽 블록은 <see cref="MarkdownView.SetText"/>가 그대로 둔다.
        /// </summary>
        private void ScheduleStreamRender()
        {
            if (_renderPending) return;
            _streamHost?.SetText(_ai.StreamText);
            _renderPending = true;
            DispatcherTimer.RunOnce(() =>
            {
                _renderPending = false;
                _streamHost?.SetText(_ai.StreamText);
            }, TimeSpan.FromMilliseconds(100));
        }

        // ───────────── 실행취소 단계 ─────────────

        /// <summary>차례가 끝난 뒤 캔버스 모습과 "이 단계 되돌리기/다시 적용" 단추. 모습은 작은 그림이면 저장할 내용에도 넣는다(단추는 저장하지 않음).</summary>
        private void AddSnapshot(SpriteProject project, IUndoCommand group)
        {
            var panel = new StackPanel { Spacing = 4, Margin = new Thickness(2, 2, 0, 0) }.HelpAt("ai-undo");
            Bitmap? shot = null;
            if (_w.Composite(project) is { } img)
            {
                shot = ImageUtil.ToBitmap(img);
                panel.Children.Add(_w.SnapshotView(shot));
                if (Math.Max(img.Width, img.Height) <= SavedSnapshotSide)
                {
                    using var ms = new MemoryStream();
                    PngIO.Save(img, ms);
                    _ai.Record(new ChatItem { Kind = ChatItemKind.Snapshot, Images = [Convert.ToBase64String(ms.ToArray())] });
                }
            }
            var button = Ui.Button(UiStrings.S_ChatWindow_AddSnapshot_C5F0084B6D).HelpAt("ai-undo", anchor: "Undo this step");
            button.HorizontalAlignment = HorizontalAlignment.Left;
            var step = new UndoStep(project, group, button);
            button.Click += (_, _) => ToggleStep(step);
            _steps.Add(step);
            if (_userTurns.Count > 0) _userTurns[^1].Step = step;
            panel.Children.Add(shot is null ? button : ButtonRow(button, _w.InsertImageButton(shot)));
            AddItem(panel);
            RefreshStep(step);
        }

        private void ToggleStep(UndoStep step)
        {
            // 어느 탭이든 차례가 돌면 실행취소 묶음이 열려 있으므로 건드리지 않는다.
            if (_w.RunningTab is not null || !ReferenceEquals(_w._ctx.Project, step.Project)) return;
            var history = step.Project.History;
            if (history.UndoDepthOf(step.Command) > 0)
            {
                if (!UndoTurn(step)) return;
            }
            else if (history.RedoDepthOf(step.Command) == 1) _w._ctx.RedoStep();
            RefreshSteps();
        }

        /// <summary>차례의 실행취소 묶음을 되돌린다. 그 뒤에 다른 편집이 있으면 함께 되돌릴지 묻고, 거기서 취소하면 false.</summary>
        private bool UndoTurn(UndoStep step)
        {
            int depth = step.Project.History.UndoDepthOf(step.Command);
            if (depth > 1 && Ui.Ask(_w, string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_ToggleStep_3758F11139,depth - 1), UiStrings.S_ChatWindow_ToggleStep_579568A52F, MessageButtons.OKCancel, MessageIcon.Question)
                != DialogResult.OK) return false;
            for (int i = 0; i < depth; i++)
            {
                if (!_w._ctx.UndoStep()) break;
            }
            return true;
        }

        public void RefreshSteps()
        {
            foreach (var s in _steps) RefreshStep(s);
        }

        private void RefreshStep(UndoStep step)
        {
            bool same = ReferenceEquals(_w._ctx.Project, step.Project);
            bool idle = _w.RunningTab is null;
            var history = step.Project.History;
            int undo = same ? history.UndoDepthOf(step.Command) : -1;
            int redo = same ? history.RedoDepthOf(step.Command) : -1;
            var b = step.Button;
            if (undo > 0)
            {
                b.Content = UiStrings.S_ChatWindow_RefreshStep_B7986869B0;
                b.IsEnabled = idle;
                b.Tip(undo > 1 ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_ChatWindow_RefreshStep_8F1EF61EAD,undo - 1) : null);
            }
            else if (redo > 0)
            {
                b.Content = UiStrings.S_ChatWindow_RefreshStep_E659C76CB0;
                b.IsEnabled = idle && redo == 1;
                b.Tip(redo > 1 ? UiStrings.S_ChatWindow_RefreshStep_B9AA5F8B5A : null);
            }
            else
            {
                b.Content = UiStrings.S_ChatWindow_RefreshStep_B7986869B0;
                b.IsEnabled = false;
                b.Tip(same ? UiStrings.S_ChatWindow_RefreshStep_1CA90CA5FE : UiStrings.S_ChatWindow_RefreshStep_842B2F53BC);
            }
        }

        // ───────────── 첨부 ─────────────

        private void AttachCanvas()
        {
            if (_w._ctx.Project is not { } p || _w.Composite(p) is not { } img)
            {
                Ui.Warn(_w, UiStrings.S_ChatWindow_AttachCanvas_F7C294FC0C);
                return;
            }
            AttachImage(img, pixelArt: true);
        }
    }
}
