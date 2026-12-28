using Chickxel.App.Localization;
using Chickxel.Core.IO;

namespace Chickxel.App.Ai;

/// <summary>AI 하나를 지금 쓸 수 있는지(고르기 칸이 모델 목록 대신 그 안내를 보임).</summary>
internal enum AiReadiness
{
    /// <summary>아직 확인하지 않음(칸에서 그 AI를 보면 확인을 시작).</summary>
    Unknown,
    /// <summary>CLI·로그인 확인 중.</summary>
    Checking,
    /// <summary>로그인됨 — 모델을 고를 수 있다.</summary>
    Ready,
    /// <summary>CLI는 있지만 로그인(API AI는 키·서버 연결)이 필요함.</summary>
    NeedsLogin,
    /// <summary>CLI가 설치되어 있지 않음.</summary>
    NoCli,
}

/// <summary>
/// AI·모델 고르기 단추(머리줄): 지금 AI와 모델 이름을 보이고, 누르면 한 칸에서 모든 AI의 모델을 고른다 — 위에 검색 칸(모든 AI의 모델을 이름·값으로 찾음),
/// 왼쪽에 AI 목록, 오른쪽에 고른 AI의 모델 목록(지금 것에 체크), 아래에 그 AI의 생각 정도 고르기(고를 수 있는 AI만).
/// 로그인하지 않은(또는 CLI가 없는) AI를 보면 모델 목록 대신 가운데에 안내와 로그인(설치 안내·연결) 단추를 보이고, 누르면 <c>login</c>이 그 화면을 연다.
/// 모델·생각 정도는 AI마다 설정에 바로 남기고(<see cref="AiProvider.SetModel"/>·<see cref="AiProvider.SetEffort"/>), 무엇을 골랐는지는 <see cref="Picked"/>로 알린다.
/// 대화는 AI와 상관없이 하나라, AI를 바꿔도 같은 대화가 이어진다(<see cref="AiChatSession"/>).
/// </summary>
internal sealed class AiModelPicker : Button
{
    /// <summary>칸 크기: 왼쪽 AI 목록 + 모델 목록 폭은 Flyout 틀의 최대 폭(테마 456px, 안쪽 여백 포함) 안에 들어가야 가로 스크롤이 생기지 않는다.</summary>
    private const double RailWidth = 136, ListWidth = 290, ListHeight = 300;

    private readonly AppSettings _settings;
    private readonly IReadOnlyList<AiProvider> _providers;
    private readonly Func<AiProvider, AiReadiness> _readiness;
    private readonly Action<AiProvider> _check;
    private readonly Action<AiProvider> _login;
    private readonly TextBlock _providerText = new() { Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _modelText = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = FontWeight.SemiBold };
    /// <summary>모델 이름 뒤의 생각 정도(고를 수 있는 AI에서 기본값이 아닐 때만, 흐림).</summary>
    private readonly TextBlock _effortText = new() { Foreground = AppTheme.DimTextBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };

    // 칸(열 때 만들고 닫으면 버림)
    private Flyout? _flyout;
    private TextBox? _search;
    private StackPanel? _rail, _list;
    private Border? _effortRow;
    /// <summary>칸 왼쪽에서 보고 있는 AI(열 때 지금 AI).</summary>
    private AiProvider _viewed;

    /// <param name="providers">고를 수 있는 AI(목록 순서).</param>
    /// <param name="provider">처음 고른 AI.</param>
    /// <param name="readiness">AI마다 지금 쓸 수 있는지.</param>
    /// <param name="check">아직 확인하지 않은 AI를 칸에서 볼 때 확인을 시작한다(끝나면 부른 쪽이 <see cref="Refresh"/>).</param>
    /// <param name="login">로그인·설치 안내·연결 화면을 연다(칸은 닫힘).</param>
    public AiModelPicker(AppSettings settings, IReadOnlyList<AiProvider> providers, AiProvider provider, Func<AiProvider, AiReadiness> readiness,
        Action<AiProvider> check, Action<AiProvider> login)
    {
        _settings = settings;
        _providers = providers;
        _readiness = readiness;
        _check = check;
        _login = login;
        Provider = _viewed = provider;
        var chevron = Ui.Icon(VectorIcon.ChevronDown, 11);
        DockPanel.SetDock(chevron, Dock.Right);
        chevron.Margin = new Thickness(6, 0, 0, 0);
        DockPanel.SetDock(_effortText, Dock.Right);
        DockPanel.SetDock(_providerText, Dock.Left);
        _providerText.Margin = new Thickness(0, 0, 6, 0);
        Content = new DockPanel { Children = { chevron, _effortText, _providerText, _modelText } };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        MinWidth = 0;
        Padding = new Thickness(8, 3);
        Margin = new Thickness(3, 0);
        // 머리줄에 묻히는 납작한 단추(테·바탕 없음 — 올리면 테마의 올림 색)
        Background = Brushes.Transparent;
        BorderThickness = new Thickness(0);
        this.Tip(UiStrings.AiPicker_Tip);
        Click += (_, _) => Open();
        Relabel();
    }

    /// <summary>다음 메시지를 받을 AI.</summary>
    public AiProvider Provider { get; private set; }

    /// <summary>
    /// 사용자가 칸에서 골랐다: 고른 AI(설정의 모델은 이미 바뀜), AI가 바뀌었는지. 같은 AI의 같은 모델을 다시 고르면 부르지 않는다.
    /// </summary>
    public event Action<AiProvider, bool>? Picked;

    /// <summary>보고 있는 AI의 생각 정도를 바꿨다(설정에 남김).</summary>
    public event Action<AiProvider>? EffortChanged;

    /// <summary>지금 AI를 바꾼다(코드에서 — 칸은 닫고 알리지 않음).</summary>
    public void SetProvider(AiProvider provider)
    {
        Provider = _viewed = provider;
        _flyout?.Hide();
        Relabel();
    }

    /// <summary>AI 상태나 모델 목록이 바뀜: 단추 글과 열린 칸을 다시 그린다.</summary>
    public void Refresh()
    {
        Relabel();
        if (_flyout is { IsOpen: true }) Rebuild();
    }

    /// <summary>모델 값(null = 기본값)의 목록 이름.</summary>
    public string ModelLabel(AiProvider provider, string? model) => ModelLabel(_settings, provider, model);

    /// <summary>모델 값(null = 기본값)의 목록 이름.</summary>
    public static string ModelLabel(AppSettings settings, AiProvider provider, string? model)
    {
        var choices = provider.Models(settings);
        return choices.FirstOrDefault(m => m.Value == model)?.Label ?? model ?? choices.FirstOrDefault()?.Label ?? "";
    }

    /// <summary>지난 대화 목록 한 줄의 AI·모델 글: 마지막으로 답한 AI 이름 · 모델 이름(AI를 모르면 모델 값만).</summary>
    public static string ChatLabel(AppSettings settings, ChatSummary chat)
        => AiProvider.All.FirstOrDefault(p => p.Id == chat.Provider) is { } provider
            ? provider.Name + " · " + ModelLabel(settings, provider, chat.Model)
            : chat.Model ?? "";

    /// <summary>단추 글: AI 이름(흐림) + 모델 이름(쓸 수 없으면 그 안내) + 생각 정도(흐림).</summary>
    private void Relabel()
    {
        var state = _readiness(Provider);
        _providerText.Text = Provider.DisplayName;
        _modelText.Text = state switch
        {
            AiReadiness.Ready => ModelLabel(Provider, Provider.GetModel(_settings)),
            AiReadiness.NeedsLogin => Provider.IsApi ? UiStrings.AiPicker_Connect : UiStrings.AiPicker_Login,
            AiReadiness.NoCli => UiStrings.AiPicker_Install,
            _ => "…",
        };
        var effort = state == AiReadiness.Ready ? Provider.GetEffort(_settings) : null;
        _effortText.Text = effort is null ? "" : EffortName(effort);
        _effortText.IsVisible = effort is not null;
    }

    private void Open()
    {
        if (_flyout is { IsOpen: true }) return;
        _viewed = Provider;
        _search = new TextBox { Watermark = UiStrings.AiPicker_Search, InnerLeftContent = Ui.Icon(VectorIcon.Search, 13), Margin = new Thickness(6, 6, 6, 4) };
        _search.TextChanged += (_, _) => Rebuild();
        // 검색 칸의 Enter = 맨 위 결과 고르기(입력 칸 안의 확정 — 창 규칙과 상관없음)
        _search.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            _list?.Children.OfType<Button>().FirstOrDefault()?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        _rail = new StackPanel { Spacing = 1, Margin = new Thickness(4) };
        _list = new StackPanel { Spacing = 1, Margin = new Thickness(4) };
        _effortRow = new Border { BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(8, 4) };
        var railBox = new Border
        {
            Width = RailWidth,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = Ui.ScrollHost(_rail),
        };
        var lists = new DockPanel { Height = ListHeight };
        DockPanel.SetDock(railBox, Dock.Left);
        lists.Children.Add(railBox);
        lists.Children.Add(new Border { Width = ListWidth, Child = Ui.ScrollHost(_list) });
        var searchBox = new Border { BorderBrush = AppTheme.BorderBrush, BorderThickness = new Thickness(0, 0, 0, 1), Child = _search };
        DockPanel.SetDock(searchBox, Dock.Top);
        DockPanel.SetDock(_effortRow, Dock.Bottom);
        var root = new DockPanel { Children = { searchBox, _effortRow, lists } };
        // 단추는 머리줄 오른쪽에 있으므로 칸은 단추 오른쪽 끝에 맞춰 왼쪽으로 펼친다(좁은 창에서도 창 안쪽으로).
        _flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight, Content = root };
        _flyout.Closed += (_, _) => _flyout = null;
        Rebuild();
        PopupMenus.Show(this, _flyout);
        Dispatcher.UIThread.Post(() => _search?.Focus(), DispatcherPriority.Background);
    }

    /// <summary>열린 칸을 다시 그린다: AI 목록, 모델 목록(검색 중이면 모든 AI의 맞는 모델), 생각 정도.</summary>
    private void Rebuild()
    {
        if (_rail is null || _list is null || _effortRow is null) return;
        var query = (_search?.Text ?? "").Trim();
        bool searching = query.Length > 0;
        _rail.Children.Clear();
        foreach (var p in _providers) _rail.Children.Add(RailRow(p, selected: !searching && ReferenceEquals(p, _viewed)));
        _list.Children.Clear();
        if (searching) FillSearch(query);
        else FillProvider(_viewed);
        BuildEffort(searching ? null : _viewed);
    }

    /// <summary>왼쪽 AI 한 줄: 이름(쓸 수 없으면 흐림) + 지금 AI면 점. 누르면 그 AI의 모델을 본다(검색은 비움).</summary>
    private Button RailRow(AiProvider p, bool selected)
    {
        var ready = _readiness(p) == AiReadiness.Ready;
        var name = new TextBlock
        {
            Text = p.DisplayName,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = ready ? AppTheme.TextBrush : AppTheme.DimTextBrush,
        };
        var row = new DockPanel();
        if (ReferenceEquals(p, Provider))
        {
            var dot = new IconView(VectorIcon.Dot, AppTheme.AccentBrush) { Filled = true, Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
            DockPanel.SetDock(dot, Dock.Right);
            row.Children.Add(dot);
        }
        row.Children.Add(name);
        var b = ListButton(row, selected);
        b.Tip(p.ChooserTip);
        b.Click += (_, _) =>
        {
            _viewed = p;
            if (_search is { } s && s.Text?.Length > 0) s.Text = "";
            else Rebuild();
        };
        return b;
    }

    /// <summary>오른쪽: 그 AI의 모델 목록, 쓸 수 없으면 가운데에 안내와 로그인(설치 안내·연결) 단추.</summary>
    private void FillProvider(AiProvider p)
    {
        var state = _readiness(p);
        if (state == AiReadiness.Unknown) RequestCheck(p);
        if (state != AiReadiness.Ready)
        {
            _list!.Children.Add(StatePanel(p, state));
            return;
        }
        var current = p.GetModel(_settings);
        foreach (var m in p.Models(_settings)) _list!.Children.Add(ModelRow(p, m, ReferenceEquals(p, Provider) && m.Value == current, null));
    }

    /// <summary>검색: 쓸 수 있는 AI의 모델 가운데 이름·값에 검색 글이 든 것(AI 이름이 맞으면 그 AI의 모델 모두), 쓸 수 없는 AI는 이름이 맞으면 로그인 줄.</summary>
    private void FillSearch(string query)
    {
        bool Has(string? s) => s is not null && s.Contains(query, StringComparison.OrdinalIgnoreCase);
        foreach (var p in _providers)
        {
            bool nameMatch = Has(p.Name) || Has(p.ProductName);
            var state = _readiness(p);
            if (state != AiReadiness.Ready)
            {
                if (!nameMatch) continue;
                if (state == AiReadiness.Unknown) RequestCheck(p);
                _list!.Children.Add(StatePanel(p, state));
                continue;
            }
            var current = p.GetModel(_settings);
            foreach (var m in p.Models(_settings).Where(m => nameMatch || Has(m.Label) || Has(m.Value)))
                _list!.Children.Add(ModelRow(p, m, ReferenceEquals(p, Provider) && m.Value == current, p.Name));
        }
        if (_list!.Children.Count == 0)
            _list.Children.Add(new TextBlock { Text = UiStrings.AiPicker_NoMatch, Foreground = AppTheme.DimTextBrush, Margin = new Thickness(8, 10), TextWrapping = TextWrapping.Wrap });
    }

    /// <summary>모델 한 줄: (검색이면 AI 이름) 모델 이름 · 흐린 값, 지금 것이면 오른쪽 체크. 누르면 그 AI·모델로 바꾸고 닫는다.</summary>
    private Button ModelRow(AiProvider p, ModelChoice m, bool selected, string? providerName)
    {
        var row = new DockPanel();
        if (selected)
        {
            var check = Ui.Icon(VectorIcon.Check, 13);
            check.Foreground = AppTheme.AccentBrush;
            DockPanel.SetDock(check, Dock.Right);
            row.Children.Add(check);
        }
        var text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        if (providerName is not null) text.Inlines!.Add(new Avalonia.Controls.Documents.Run(providerName + "  ") { Foreground = AppTheme.DimTextBrush });
        text.Inlines!.Add(new Avalonia.Controls.Documents.Run(m.Label) { Foreground = AppTheme.TextBrush });
        if (m.Value is { Length: > 0 } value && !m.Label.Contains(value, StringComparison.OrdinalIgnoreCase))
            text.Inlines.Add(new Avalonia.Controls.Documents.Run("  " + value) { Foreground = AppTheme.DimTextBrush, FontSize = AppTheme.SmallFontSize });
        row.Children.Add(text);
        var b = ListButton(row, selected);
        if (m.Tip is { Length: > 0 } tip) b.Tip(tip);
        b.Click += (_, _) => Pick(p, m.Value);
        return b;
    }

    /// <summary>AI·모델을 고름: 모델을 설정에 남기고 칸을 닫은 뒤 알린다(바뀐 것이 없으면 닫기만).</summary>
    private void Pick(AiProvider p, string? model)
    {
        bool providerChanged = !ReferenceEquals(p, Provider);
        bool modelChanged = p.GetModel(_settings) != model;
        _flyout?.Hide();
        if (!providerChanged && !modelChanged) return;
        if (modelChanged) p.SetModel(_settings, model);
        Provider = _viewed = p;
        _settings.Save();
        Relabel();
        Picked?.Invoke(p, providerChanged);
    }

    /// <summary>쓸 수 없는 AI의 가운데 안내: 확인 중이면 그 글, 아니면 안내 + 로그인(설치 안내·연결) 단추.</summary>
    private Control StatePanel(AiProvider p, AiReadiness state)
    {
        var stack = new StackPanel { Spacing = 10, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 24) };
        string text = state switch
        {
            AiReadiness.NoCli => UiStrings.FormatAiPicker_NeedCli(product: p.ProductName),
            AiReadiness.NeedsLogin => p.IsApi ? UiStrings.FormatAiPicker_NeedKey(name: p.Name) : UiStrings.FormatAiPicker_NeedLogin(name: p.Name),
            _ => string.Format(System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_CheckAsync_CA460A15B1, p.ProductName),
        };
        stack.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = ListWidth - 40, TextAlignment = TextAlignment.Center, Foreground = AppTheme.DimTextBrush });
        if (state is AiReadiness.NoCli or AiReadiness.NeedsLogin)
        {
            var (icon, label) = state == AiReadiness.NoCli ? (VectorIcon.Download, UiStrings.AiPicker_Install)
                : p.IsApi ? (VectorIcon.Plug, UiStrings.AiPicker_Connect) : (VectorIcon.LogIn, UiStrings.AiPicker_Login);
            var button = Ui.Button(icon, label, (_, _) =>
            {
                _flyout?.Hide();
                _login(p);
            });
            button.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(button);
        }
        return stack;
    }

    /// <summary>아래 생각 정도 줄(보는 AI가 고를 수 있을 때만): 이름 · 단계 막대(맨 왼쪽 = CLI 기본값) · 지금 단계 이름.</summary>
    private void BuildEffort(AiProvider? p)
    {
        var levels = p?.EffortLevels ?? [];
        if (p is null || levels.Count == 0 || _readiness(p) != AiReadiness.Ready)
        {
            _effortRow!.IsVisible = false;
            return;
        }
        var current = p.GetEffort(_settings);
        var slider = new Slider
        {
            Minimum = 0,
            Maximum = levels.Count,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            TickPlacement = TickPlacement.Outside,
            Value = current is null ? 0 : levels.ToList().IndexOf(current) + 1,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0),
        };
        var name = new TextBlock { Text = EffortName(current), VerticalAlignment = VerticalAlignment.Center, MinWidth = 64 };
        slider.ValueChanged += (_, e) =>
        {
            int i = (int)Math.Round(e.NewValue);
            var effort = i <= 0 ? null : levels[Math.Min(i, levels.Count) - 1];
            name.Text = EffortName(effort);
            if (p.GetEffort(_settings) == effort) return;
            p.SetEffort(_settings, effort);
            _settings.Save();
            Relabel();
            EffortChanged?.Invoke(p);
        };
        var label = new TextBlock { Text = UiStrings.AiPicker_Effort, VerticalAlignment = VerticalAlignment.Center, Foreground = AppTheme.DimTextBrush };
        DockPanel.SetDock(label, Dock.Left);
        DockPanel.SetDock(name, Dock.Right);
        var row = new DockPanel { Children = { label, name, slider } };
        row.Tip(UiStrings.AiPicker_EffortTip);
        _effortRow!.Child = row;
        _effortRow.IsVisible = true;
    }

    /// <summary>확인을 시작하게 한다(그리는 도중에 칸을 다시 그리지 않도록 한 박자 뒤에).</summary>
    private void RequestCheck(AiProvider p) => Dispatcher.UIThread.Post(() => _check(p));

    /// <summary>생각 정도 값의 이름(null = 기본값).</summary>
    public static string EffortName(string? effort) => effort switch
    {
        "low" => UiStrings.AiEffort_Low,
        "medium" => UiStrings.AiEffort_Medium,
        "high" => UiStrings.AiEffort_High,
        "xhigh" => UiStrings.AiEffort_XHigh,
        "max" => UiStrings.AiEffort_Max,
        null => UiStrings.AiEffort_Default,
        _ => effort,
    };

    /// <summary>목록 한 줄 단추(테 없음, 고른 줄은 밝은 바탕).</summary>
    private static Button ListButton(Control content, bool selected) => new()
    {
        Content = content,
        HorizontalAlignment = HorizontalAlignment.Stretch,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Background = selected ? AppTheme.InputBrush : Brushes.Transparent,
        BorderThickness = new Thickness(0),
        Padding = new Thickness(8, 5),
        Margin = new Thickness(0),
        CornerRadius = new CornerRadius(4),
        Cursor = new Cursor(StandardCursorType.Hand),
        Focusable = false,
    };
}
