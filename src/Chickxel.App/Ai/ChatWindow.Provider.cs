using System.ComponentModel;
using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

// AI마다 하나인 연결(ProviderLink): CLI 찾기 → 로그인 확인과 그 화면(설치 안내·로그인·API 키), 세션 띄우기, CLI 업데이트 알림.
// 대화는 AI와 상관없이 하나(Conversation)이고, 연결은 고르기 칸(AiModelPicker)에 그 AI를 쓸 수 있는지 알린다.
public sealed partial class ChatWindow
{
    /// <summary>
    /// AI 하나(Claude/Codex/Gemini/API)의 연결: CLI 경로·로그인 상태·로그인 화면·세션(<see cref="AiChatSession.Attach"/>)을 맡는다.
    /// 확인(<see cref="Recheck"/>)은 고르기 칸에서 그 AI를 처음 볼 때나 그 AI로 바꿀 때 시작하고, 끝나면 창이 고르기 칸·몸통·머리줄을 맞춘다(<see cref="OnLinkChanged"/>).
    /// 쓸 수 없으면 <see cref="Root"/>에 설치 안내·로그인 화면을 담아 두고, 사용자가 고르기 칸의 로그인 단추를 누르면 창이 그것을 몸통에 보인다.
    /// </summary>
    private sealed class ProviderLink
    {
        private readonly ChatWindow _w;
        private readonly DispatcherTimer _terminalPoll = new() { Interval = TimeSpan.FromSeconds(2) };
        private readonly DispatcherTimer _installPoll = new() { Interval = TimeSpan.FromSeconds(2) };
        private CliLogin? _login;
        private bool _checking, _polling, _installChecking;

        public ProviderLink(ChatWindow w, AiProvider provider)
        {
            _w = w;
            Provider = provider;
            _terminalPoll.Tick += async (_, _) => await PollLoginAsync();
            _installPoll.Tick += async (_, _) => await PollInstallAsync();
        }

        public AiProvider Provider { get; }
        /// <summary>지금 쓸 수 있는지.</summary>
        public AiReadiness Readiness { get; private set; } = AiReadiness.Unknown;
        /// <summary>머리줄 상태 글(로그인 계정·확인 중 등).</summary>
        public string StatusText { get; private set; } = "";
        /// <summary>쓸 수 없을 때의 화면(확인 중 / 설치 안내 / 로그인) — 창이 몸통에 보일 때 쓴다.</summary>
        public Border Root { get; } = new();

        /// <summary>창을 닫을 때: 로그인 프로세스·확인 타이머를 끝낸다.</summary>
        public void Close()
        {
            _installPoll.Stop();
            LeaveLogin();
        }

        private void Set(AiReadiness readiness, string status)
        {
            Readiness = readiness;
            StatusText = status;
            _w.OnLinkChanged(this);
        }

        private void SetBody(Control content) => Root.Child = content;

        /// <summary>쓸 수 없을 때의 화면 맨 위: "대화로 돌아가기"(다른 AI로 쓰던 대화로 — 몸통이 이 화면일 때만 보임).</summary>
        private Control WithBack(Control content)
        {
            var back = Ui.Button(VectorIcon.ChevronLeft, UiStrings.Chat_BackToChat, (_, _) => _w.ShowChat());
            back.HorizontalAlignment = HorizontalAlignment.Left;
            back.Margin = new Thickness(10, 8, 10, 0);
            back.IsVisible = _w.AnyReady;
            DockPanel.SetDock(back, Dock.Top);
            return new DockPanel { Children = { back, content } };
        }

        private async Task CheckAsync()
        {
            if (_checking || _w._shutdown) return;
            _checking = true;
            try
            {
                LeaveLogin();
                SetBody(new TextBlock
                {
                    Text = string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_CheckAsync_CA460A15B1, Provider.ProductName),
                    Foreground = AppTheme.DimTextBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                }.HelpAt("ai-setup"));
                Set(AiReadiness.Checking, UiStrings.S_ChatWindow_CheckAsync_F75B2590E0);
                var path = Provider.Locate(_w._settings);
                if (path is null)
                {
                    _w._ai.DropSession(Provider);
                    ShowNoCli();
                    return;
                }
                if (_w._ai.CliPathOf(Provider) != path) _w._ai.DropSession(Provider);
                var status = await Provider.GetAuthStatusAsync(path);
                if (_w._shutdown) return;
                if (status.LoggedIn) ShowReady(path, status);
                else ShowLogin(path, status);
            }
            finally
            {
                _checking = false;
            }
        }

        /// <summary>확인(설치 → 로그인)을 다시 한다.</summary>
        public async void Recheck() => await CheckAsync();

        /// <summary>설치 터미널을 연 뒤: 2초마다 CLI가 생겼는지(생겼으면 로그인까지) 본다.</summary>
        private async Task PollInstallAsync()
        {
            if (_installChecking || _checking || _w._shutdown) return;
            _installChecking = true;
            try
            {
                var path = Provider.Locate(_w._settings);
                if (path is null) return;
                var status = await Provider.GetAuthStatusAsync(path);
                if (_w._shutdown) return;
                if (status.LoggedIn) ShowReady(path, status);
                else ShowLogin(path, status);
            }
            finally
            {
                _installChecking = false;
            }
        }

        private void StartInstall()
        {
            var steps = AiInstaller.Preview(Provider);
            if (Ui.Ask(_w, string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_StartInstall_8776DA7BEF, Provider.ProductName, steps),
                    UiStrings.S_ChatWindow_StartInstall_BD9FDFD3C7, MessageButtons.OKCancel, MessageIcon.Question) != DialogResult.OK) return;
            if (!AiInstaller.OpenTerminal(Provider, out var error))
            {
                Ui.Error(_w, string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_StartInstall_4B456B142A, error));
                return;
            }
            _installPoll.Start();
            ShowNoCli();
        }

        /// <summary>CLI가 없을 때: 설치 안내.</summary>
        private void ShowNoCli()
        {
            var p = Provider;
            const string failAnchor = "If installation fails";
            var stack = new StackPanel { Spacing = 8, Margin = new Thickness(14, 12) }.HelpAt("ai-setup", anchor: "Installing a CLI");
            stack.Children.Add(TitleText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowNoCli_EB50F0AD30, p.ProductName)));
            stack.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowNoCli_A6A8288124, p.ProductName, p.Command, p.AccountText) +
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
                if (Ui.OpenFile(_w, string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowNoCli_3F2EDB54CC, p.Command), null) is { } picked) pathBox.Text = picked;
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
            pathStack.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowNoCli_1CC476FE7A, p.Command, p.Command, p.Command), dim: true));
            pathStack.Children.Add(pathRow);
            if (!string.IsNullOrWhiteSpace(overridePath))
                pathStack.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowNoCli_F8C688F131, p.Command, overridePath), error: true));
            stack.Children.Add(Ui.Group(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowNoCli_09620464D8, p.Command), pathStack).HelpAt("ai-setup", anchor: failAnchor));
            SetBody(WithBack(Ui.ScrollHost(stack)));
            Set(AiReadiness.NoCli, string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowNoCli_C0F440A767, p.ProductName));
        }

        /// <summary>로그인 안 됨: 숨은 로그인(주소 표시)·터미널 로그인·다시 확인(API AI는 키 넣는 칸).</summary>
        private void ShowLogin(string path, AuthStatus status)
        {
            var p = Provider;
            if (p is ApiProvider api)
            {
                ShowApiLogin(api, status);
                return;
            }
            var stack = new StackPanel { Spacing = 8, Margin = new Thickness(14, 12) }.HelpAt("ai-setup", anchor: "Signing in");
            stack.Children.Add(TitleText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowLogin_9B4E400681, p.Name)));
            stack.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowLogin_4B41926EA7, p.AccountText, p.Name) +
                                        string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowLogin_7211786FF1, p.ProductName)));
            if (status.Error is { } err) stack.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowLogin_BDF84EA2D9, err), error: true));
            var info = new StackPanel { Spacing = 6 };
            var login = Ui.Button(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowLogin_86A2C2515E, p.Name), (_, _) => StartLogin(path, info));
            login.IsVisible = p.SupportsHiddenLogin;
            var terminal = Ui.Button(UiStrings.S_ChatWindow_ShowLogin_F93C9FEC46, (_, _) => StartTerminalLogin(path, info))
                .Tip(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ShowLogin_B35819C965, p.Command, string.Join(' ', p.LoginArgs)));
            var recheck = Ui.Button(UiStrings.S_ChatWindow_ShowLogin_E9BFEE873E, (_, _) => Recheck());
            stack.Children.Add(new WrapPanel { Children = { login, terminal, recheck } });
            stack.Children.Add(info);
            if (p.ApiKeyVariable is { } variable) stack.Children.Add(ApiKeyGroup(UiStrings.FormatAiKey_CliHint(product: p.ProductName, variable: variable)));
            SetBody(WithBack(Ui.ScrollHost(stack)));
            Set(AiReadiness.NeedsLogin, UiStrings.S_ChatWindow_ShowLogin_3B08918AF3);
        }

        /// <summary>API AI(베타)의 연결 화면: 키 넣는 칸(Ollama는 서버 주소와 모델 받기 안내)·다시 확인.</summary>
        private void ShowApiLogin(ApiProvider api, AuthStatus status)
        {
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
            SetBody(WithBack(Ui.ScrollHost(stack)));
            Set(AiReadiness.NeedsLogin, UiStrings.S_ChatWindow_ShowLogin_3B08918AF3);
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
                _w._ai.SessionOf(p)?.Restart();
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

        private void StartLogin(string path, StackPanel info)
        {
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
                ShowReady(path, st);
            };
            login.Failed += message =>
            {
                if (!ReferenceEquals(_login, login)) return;
                _login = null;
                login.Dispose();
                codePanel.IsVisible = false;
                info.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_StartLogin_6D8D76D688, message), error: true));
            };
            try
            {
                login.Start();
                _login = login;
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
            {
                login.Dispose();
                info.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_StartLogin_80640A2D7A, Provider.Command, ex.Message), error: true));
            }
        }

        private void StartTerminalLogin(string path, StackPanel info)
        {
            LeaveLogin();
            info.Children.Clear();
            var command = $"{Provider.Command} {string.Join(' ', Provider.LoginArgs)}";
            if (!AiCli.OpenLoginTerminal(path, Provider.LoginArgs, out var error))
            {
                info.Children.Add(WrapText(string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_StartTerminalLogin_B0C0F4D01D, error, command), error: true));
                return;
            }
            info.Children.Add(WrapText(UiStrings.S_ChatWindow_StartTerminalLogin_067B1B838D, dim: true));
            _loginPath = path;
            _terminalPoll.Start();
        }

        /// <summary>터미널 로그인 중인 CLI 실행 파일.</summary>
        private string? _loginPath;

        /// <summary>터미널 로그인 중: 2초마다 로그인 상태를 본다.</summary>
        private async Task PollLoginAsync()
        {
            if (_polling || _loginPath is not { } path) return;
            _polling = true;
            try
            {
                var status = await Provider.GetAuthStatusAsync(path);
                if (_terminalPoll.IsEnabled && status.LoggedIn && !_w._shutdown)
                {
                    _terminalPoll.Stop();
                    ShowReady(path, status);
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

        /// <summary>로그인됨: 세션이 없으면 띄우고(모델 목록은 고르기 칸이 새로 읽음), 쓸 수 있다고 알린 뒤 CLI 업데이트를 확인한다.</summary>
        private void ShowReady(string path, AuthStatus status)
        {
            _installPoll.Stop();
            LeaveLogin();
            var who = status.Describe();
            if (_w._ai.SessionOf(Provider) is null)
                _w._ai.Attach(Provider, Provider.CreateSession(path, _w._mcp, () => AiCli.ChatSystemPrompt(_w._settings), McpScope.Full), path);
            Set(AiReadiness.Ready, who.Length > 0 ? who : UiStrings.S_ChatWindow_ShowChat_B46AD2AE0A);
            _ = ShowUpdateAsync(path);
        }

        /// <summary>시험용(<see cref="ChatWindow.ShowChatWithoutCli"/>): CLI 확인·로그인 없이 주어진 세션으로 쓸 수 있게 한다.</summary>
        public void ReadyWithoutCli(IChatSession session)
        {
            _w._ai.Attach(Provider, session, Provider.Locate(_w._settings));
            Set(AiReadiness.Ready, Provider.Name);
        }

        /// <summary>
        /// 이 CLI에 새 버전이 있으면 입력란 위에 알림 칸(설치된·최신 버전, 업데이트 단추, 닫기)을 보인다. 실행 파일마다 앱을 켜 둔 동안 한 번 확인한다.
        /// </summary>
        private async Task ShowUpdateAsync(string path)
        {
            if (Provider.IsApi || await AiUpdateCheck.CheckAsync(Provider, path) is not { } update || _w._shutdown || _w._ai.CliPathOf(Provider) != path) return;
            _w._conv.ShowUpdate(UiStrings.FormatChat_Update_Available(product: Provider.ProductName, installed: update.Installed, latest: update.Latest), () => StartUpdate(path));
        }

        /// <summary>
        /// 업데이트 단추: 차례가 돌면 끝난 뒤 하라고 알린다. 아니면 확인을 받고 대화 프로세스를 끝낸 뒤(실행 중인 파일은 바꿀 수 없음) 업데이트만 하는 터미널을 연다(로그인은 건너뜀).
        /// 다음 메시지부터 새 버전으로 다시 띄운다. 알림 칸을 닫으면 true.
        /// </summary>
        private bool StartUpdate(string path)
        {
            if (_w._conv.IsRunning)
            {
                Ui.Info(_w, UiStrings.Chat_Update_Busy);
                return false;
            }
            if (Ui.Ask(_w, UiStrings.FormatChat_Update_Confirm(product: Provider.ProductName, steps: AiInstaller.Preview(Provider, login: false)), UiStrings.Chat_Update_Button,
                    MessageButtons.OKCancel, MessageIcon.Question) != DialogResult.OK) return false;
            _w._ai.SessionOf(Provider)?.Restart();
            if (!AiInstaller.OpenTerminal(Provider, out var error, login: false))
            {
                _w._conv.AddNotice(UiStrings.FormatAiStatus_ActionFailed(reason: error), error: true, record: false);
                return false;
            }
            AiUpdateCheck.Forget(Provider, path);
            _w._conv.AddNotice(UiStrings.FormatChat_Update_Opened(product: Provider.ProductName), error: false, record: false);
            return true;
        }
    }
}
