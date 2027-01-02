using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

// 도움말 칸("?"): AI가 할 수 있는 일·예시·요령. 창 오른쪽에서 부드럽게 열고 닫는다(보통 창은 창을 넓히고, 최대화면 대화 칸을 좁힘).
public sealed partial class ChatWindow
{
    // ───────────── 도움말 칸("?") ─────────────

    /// <summary>도움말 칸: 머리줄(제목 + 닫기) 아래 내용 스크롤. 내용은 처음 열 때 만든다(MCP 도구 목록을 읽음).</summary>
    private Control BuildHelpPanel()
    {
        var title = new TextBlock
        {
            Text = UiStrings.Chat_Help_Title,
            FontWeight = FontWeight.Bold,
            Foreground = AppTheme.TextBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(6, 0),
        };
        var close = Ui.IconButton(VectorIcon.X, UiStrings.Chat_Help_Close, (_, _) => _help.IsChecked = false, 28, 12);
        close.Margin = new Thickness(0, 0, 2, 0);
        Grid.SetColumn(close, 1);
        var header = new Border
        {
            Background = AppTheme.BackBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = new Grid { Margin = new Thickness(4, 3), ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { title, close } },
        };
        DockPanel.SetDock(header, Dock.Top);
        _helpScroll.Background = AppTheme.PanelBrush;
        _helpScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _helpScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        // 칸 자리(_helpHost)가 늘고 주는 동안에도 내용은 늘 같은 너비라 다시 배치되지 않고 잘려 드러난다.
        return new DockPanel
        {
            Width = HelpPanelWidth - 1,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children = { header, _helpScroll },
        }.HelpAt("ai-help");
    }

    /// <summary>
    /// 도움말 내용을 만들고 미리 배치해 둔다(한 번만). 칸 자리는 닫혀 있어도 내용은 늘 같은 너비라, 열 때 다시 배치하지 않는다.
    /// 예시를 누르면 보이는 탭의 입력란에 들어간다(칸은 열린 채).
    /// </summary>
    private void PrepareHelp()
    {
        if (_shutdown || _helpScroll.Content is not null) return;
        _helpScroll.Content = BuildHelp(text => _conv.Prefill(text));
        _helpHost.Child!.Measure(new Avalonia.Size(HelpPanelWidth - 1, Math.Max(1, ClientSize.Height)));
    }

    /// <summary>
    /// "?" 단추가 켜지고 꺼짐: 도움말 칸을 <see cref="HelpAnimationMs"/>에 걸쳐 열거나 닫는다(빠르게 시작해 천천히 멈춤).
    /// 보통 창이면 대화 칸 너비는 그대로 두고 창을 오른쪽으로 넓히며, 다 열린 창이 화면 오른쪽 밖으로 나가면 그만큼 함께 왼쪽으로
    /// 옮긴다(닫으면 되돌림). 최대화·전체 화면이면 창은 두고 대화 칸을 좁힌다. 움직이는 중에 다시 누르면 지금 자리에서 되돌아간다.
    /// </summary>
    private void AnimateHelp(bool open)
    {
        if (_shutdown) return;
        if (open && _helpShown == 0)
        {
            PrepareHelp();
            _helpScroll.Offset = default;
        }
        bool wasResizing = _helpResizes && _helpTimer.IsEnabled;
        _helpResizes = WindowState == WindowState.Normal && IsVisible;
        if (_helpResizes)
        {
            // 움직이던 중이면 대화 칸 너비는 그대로(창 크기가 아직 따라오지 않았을 수 있음).
            if (!wasResizing) _chatWidth = ClientSize.Width - _helpGrowth;
            _helpClosedX = Position.X + _helpShiftNow;
            if (open) _helpShiftPx = HelpShift();
            MinWidth = WindowMinWidth;
        }
        _helpFrom = _helpShown;
        _helpTo = open ? 1 : 0;
        _helpMs = HelpAnimationMs * Math.Abs(_helpTo - _helpFrom);
        _helpClock.Restart();
        _helpTimer.Start();
    }

    /// <summary>움직임 한 걸음(초당 60번): 걸린 시간으로 드러난 정도를 정하고(ease-out), 끝나면 멈춘다.</summary>
    private void StepHelp()
    {
        double t = _helpMs <= 0 ? 1 : Math.Min(1, _helpClock.Elapsed.TotalMilliseconds / _helpMs);
        _helpShown = t >= 1 ? _helpTo : _helpFrom + (_helpTo - _helpFrom) * (1 - Math.Pow(1 - t, 3));
        if (t >= 1) _helpTimer.Stop();
        ApplyHelp();
        if (t < 1) return;
        if (_helpResizes) MinWidth = WindowMinWidth + _helpGrowth;
        if (_helpShown == 0) _helpShiftPx = 0;
        SaveBounds();
    }

    /// <summary>
    /// 드러난 정도(<see cref="_helpShown"/>)를 화면에 옮긴다. 창 너비를 바꾸는 동안은 대화 칸을 고정 너비로 두고 도움말 칸이 남는 자리를
    /// 차지하며(대화가 눌리지 않음), 멈춰 있으면 대화 칸이 남는 자리를 차지한다(사용자가 창 크기를 바꾸면 대화 칸이 늘고 줆).
    /// </summary>
    private void ApplyHelp()
    {
        double panel = HelpPanelWidth * _helpShown;
        _helpHost.IsVisible = _helpShown > 0;
        var columns = _root.ColumnDefinitions;
        bool moving = _helpResizes && _helpTimer.IsEnabled;
        columns[0].Width = moving ? new GridLength(_chatWidth) : new GridLength(1, GridUnitType.Star);
        columns[1].Width = moving ? new GridLength(1, GridUnitType.Star) : new GridLength(panel);
        if (!_helpResizes) return;
        _helpShiftNow = (int)Math.Round(_helpShiftPx * _helpShown);
        var position = new PixelPoint(_helpClosedX - _helpShiftNow, Position.Y);
        // 넓힐 때는 먼저 왼쪽으로 옮기고, 좁힐 때는 줄인 뒤 옮긴다(오른쪽 끝이 화면 밖으로 튀지 않게).
        bool growing = panel > _helpGrowth;
        if (growing && position != Position) Position = position;
        _helpGrowth = panel;
        Width = _chatWidth + panel;
        if (position != Position) Position = position;
    }

    /// <summary>
    /// 도움말 칸을 다 열었을 때 창 오른쪽 끝이 지금 화면 작업 영역 오른쪽을 넘는 만큼(물리 픽셀) — 그만큼 창을 왼쪽으로 옮긴다.
    /// 창 왼쪽 끝은 작업 영역 밖으로 밀지 않는다.
    /// </summary>
    private int HelpShift()
    {
        if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is not { } screen) return 0;
        double frame = Math.Max(0, (FrameSize?.Width ?? ClientSize.Width) - ClientSize.Width);
        int right = _helpClosedX + (int)Math.Ceiling((_chatWidth + HelpPanelWidth + frame) * DesktopScaling);
        var area = screen.WorkingArea;
        return Math.Clamp(right - area.Right, 0, Math.Max(0, _helpClosedX - area.X));
    }

    /// <summary>
    /// 최대화·전체 화면이 되거나 풀림: 움직이던 도움말 칸은 끝 상태로 바로 맞추고, 최대화 중에는 창 대신 대화 칸을 좁힌다.
    /// 보통 창으로 돌아오면 창 너비(와 화면 안에 두려고 옮긴 위치)를 지금 도움말 칸에 맞춘다(대화 칸 너비는 그대로).
    /// </summary>
    private void OnWindowStateChanged()
    {
        if (!_ready || _shutdown) return;
        if (_helpTimer.IsEnabled)
        {
            _helpTimer.Stop();
            _helpShown = _helpTo;
        }
        _helpResizes = false;
        ApplyHelp();
        if (WindowState == WindowState.Normal)
            Dispatcher.UIThread.Post(() =>
            {
                if (_shutdown || WindowState != WindowState.Normal || _helpTimer.IsEnabled) return;
                _helpResizes = true;
                _chatWidth = ClientSize.Width - _helpGrowth;
                _helpClosedX = Position.X + _helpShiftNow;
                _helpShiftPx = _helpShown > 0 ? HelpShift() : 0;
                ApplyHelp();
                MinWidth = WindowMinWidth + _helpGrowth;
            }, DispatcherPriority.Background);
    }

    /// <summary>도움말의 도구 묶음: 이름·쉬운 설명(지금 언어)과 그 묶음의 MCP 도구 이름.</summary>
    private static (string Name, string Text, string[] Tools)[] HelpGroups() =>
    [
        (UiStrings.Chat_Help_GroupGenerate, UiStrings.Chat_Help_GroupGenerate_Text, ["generate_pixel_art"]),
        (UiStrings.Chat_Help_GroupView, UiStrings.Chat_Help_GroupView_Text, ["get_document", "get_image", "get_pixels"]),
        (UiStrings.Chat_Help_GroupDraw, UiStrings.Chat_Help_GroupDraw_Text, ["draw_pixels", "set_pixels", "draw_shape", "fill", "clear", "replace_color"]),
        (UiStrings.Chat_Help_GroupFrames, UiStrings.Chat_Help_GroupFrames_Text, ["add_frame", "delete_frame", "set_frame_duration", "add_tag", "link_cels", "unlink_cels", "set_link_color"]),
        (UiStrings.Rig_Title, UiStrings.Chat_Help_GroupRig_Text, ["preview_rig_animation", "create_rig_animation"]),
        (UiStrings.Chat_Help_GroupLayers, UiStrings.Chat_Help_GroupLayers_Text, ["add_layer", "set_layer", "set_current"]),
        (UiStrings.Chat_Help_GroupParts, UiStrings.Chat_Help_GroupParts_Text, ["add_empty_layer", "add_part", "set_part", "move_layer", "delete_layer"]),
        (UiStrings.Chat_Help_GroupTilemap, UiStrings.Chat_Help_GroupTilemap_Text,
            ["get_tilemap", "set_tiles", "paint_auto_tile", "clear_tiles", "set_tile_floor", "add_tilemap_layer", "add_tile", "set_tile", "delete_tile",
             "get_tile_image", "get_tile_pixels", "draw_tile_pixels"]),
        (UiStrings.Chat_Help_GroupSkins, UiStrings.Chat_Help_GroupSkins_Text, ["list_skins", "add_skin", "set_skin", "edit_skin", "list_skin_presets", "save_skin_preset", "apply_skin_preset"]),
        (UiStrings.Chat_Help_GroupEffects, UiStrings.Chat_Help_GroupEffects_Text,
            ["list_effect_types", "get_effects", "add_effect", "set_effect", "remove_effect", "apply_effects", "expand_canvas_for_effects"]),
        (UiStrings.Chat_Help_GroupEffectMaker, UiStrings.Chat_Help_GroupEffectMaker_Text,
            ["get_script_api", "write_script_effect", "preview_effects", "save_script_effect", "list_script_effects", "get_script_effect_source",
             "get_effect_maker_source", "set_effect_maker_source", "set_effect_maker_preview", "check_effect_maker"]),
        (UiStrings.Chat_Help_GroupCanvas, UiStrings.Chat_Help_GroupCanvas_Text, ["resize_canvas", "set_canvas_pivot", "set_palette", "set_colors"]),
        (UiStrings.Chat_Help_GroupFiles, UiStrings.Chat_Help_GroupFiles_Text, ["new_project", "set_document_title", "save_project", "open_file"]),
        (UiStrings.Chat_Help_GroupReferences, UiStrings.Chat_Help_GroupReferences_Text,
            ["search_references", "get_reference", "get_style_rules", "add_reference", "set_reference_info"]),
    ];

    /// <summary>
    /// 도움말 내용: AI가 할 수 있는 일(MCP 서버가 실제로 내놓는 도구를 묶음별로 — 묶음에 없는 도구는 "그 밖의 도구"),
    /// 예시 부탁(누르면 <paramref name="useExample"/>), 잘 쓰는 요령, Discord 제보 단추.
    /// </summary>
    private Control BuildHelp(Action<string> useExample)
    {
        const string page = "ai-help", toolsAnchor = "What the AI can do", examplesAnchor = "Example requests", tipsAnchor = "Tips";
        var stack = new StackPanel { Spacing = 8, Margin = new Thickness(12, 10) };

        stack.Children.Add(TitleText(UiStrings.Chat_Help_ToolsTitle).HelpAt(page, anchor: toolsAnchor));
        stack.Children.Add(WrapText(UiStrings.Chat_Help_ToolsIntro, dim: true).HelpAt(page, anchor: toolsAnchor));
        var names = _mcp.Tools.ListTools().Select(t => t?["name"]?.GetValue<string>()).OfType<string>().ToList();
        var shown = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (name, text, tools) in HelpGroups())
        {
            var present = tools.Where(names.Contains).ToList();
            if (present.Count == 0) continue;
            shown.UnionWith(present);
            stack.Children.Add(HelpGroup(name, text, present).HelpAt(page, anchor: toolsAnchor));
        }
        if (names.Where(n => !shown.Contains(n)).ToList() is { Count: > 0 } other)
            stack.Children.Add(HelpGroup(UiStrings.Chat_Help_GroupOther, null, other).HelpAt(page, anchor: toolsAnchor));

        stack.Children.Add(TitleText(UiStrings.Chat_Help_ExamplesTitle).HelpAt(page, anchor: examplesAnchor));
        stack.Children.Add(WrapText(UiStrings.Chat_Help_ExamplesIntro, dim: true).HelpAt(page, anchor: examplesAnchor));
        string[] examples =
        [
            UiStrings.Chat_Help_Example1, UiStrings.Chat_Help_Example2, UiStrings.Chat_Help_Example3, UiStrings.Chat_Help_Example4,
            UiStrings.Chat_Help_Example5, UiStrings.Chat_Help_Example6, UiStrings.Chat_Help_ExampleSkinSet, UiStrings.Chat_Help_Example7, UiStrings.Chat_Help_Example8,
            UiStrings.Chat_Help_Example9, UiStrings.Chat_Help_Example10, UiStrings.Chat_Help_ExampleRig, UiStrings.Chat_Help_ExampleEffectMaker,
        ];
        foreach (var example in examples)
        {
            var button = new Button
            {
                Content = new TextBlock { Text = example, TextWrapping = TextWrapping.Wrap },
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 5),
            }.Tip(UiStrings.Chat_Help_ExampleTip).HelpAt(page, anchor: examplesAnchor);
            button.Click += (_, _) => useExample(example);
            stack.Children.Add(button);
        }

        stack.Children.Add(TitleText(UiStrings.Chat_Help_TipsTitle).HelpAt(page, anchor: tipsAnchor));
        string[] tips =
        [
            UiStrings.Chat_Help_Tip1, UiStrings.Chat_Help_Tip2, UiStrings.Chat_Help_Tip3,
            UiStrings.Chat_Help_Tip4, UiStrings.Chat_Help_Tip5, UiStrings.Chat_Help_Tip6,
            UiStrings.Chat_Help_Tip7, UiStrings.Chat_Help_Tip8,
        ];
        foreach (var tip in tips)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") }.HelpAt(page, anchor: tipsAnchor);
            row.Children.Add(new IconView(VectorIcon.Dot, AppTheme.AccentBrush) { Filled = true, Width = 8, Height = 8, Margin = new Thickness(2, 6, 8, 0), VerticalAlignment = VerticalAlignment.Top });
            var text = WrapText(tip);
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            stack.Children.Add(row);
        }
        var feedback = Ui.DiscordButton(UiStrings.Chat_Help_Feedback, (_, _) => OpenLink(AppInfo.DiscordUrl));
        feedback.HorizontalAlignment = HorizontalAlignment.Left;
        feedback.Margin = new Thickness(0, 6, 0, 0);
        stack.Children.Add(feedback);
        return stack;
    }

    /// <summary>도구 묶음 칸: 이름, 쉬운 설명, 도구 이름(고정폭).</summary>
    private static Control HelpGroup(string name, string? text, IReadOnlyList<string> tools)
    {
        var stack = new StackPanel { Spacing = 2 };
        stack.Children.Add(new TextBlock { Text = name, FontWeight = FontWeight.Bold, Foreground = AppTheme.TextBrush, TextWrapping = TextWrapping.Wrap });
        if (text is not null) stack.Children.Add(WrapText(text));
        stack.Children.Add(new SelectableTextBlock
        {
            Text = string.Join(", ", tools),
            FontFamily = MonoFont,
            FontSize = AppTheme.SmallFontSize,
            Foreground = AppTheme.DimTextBrush,
            TextWrapping = TextWrapping.Wrap,
        });
        return new Border
        {
            Background = AppTheme.BackBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(8, 6),
            Child = stack,
        };
    }
}
