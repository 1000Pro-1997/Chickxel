using Avalonia.Input;
using Avalonia.VisualTree;
using Chickxel.App.Localization;

namespace Chickxel.App;

// 작업 화면 탭(블렌더 Layout·Modeling…, 다빈치 리졸브 페이지처럼): 메뉴 아래 막대 왼쪽의 탭으로 창 전체 내용을 바꾼다.
// 그리기 = 원래 편집기(파일·도구·캔버스·타임라인). 나머지는 큰 도구(픽셀로 3D · 3D 모델 · 픽셀로 정리 · 효과 만들기)를 본 창 안에 넣은 화면이다.
// 도구는 탭 우클릭 '창으로 떼기'로 따로 뜬 창에서 쓸 수도 있고(DialogBase.PopOut · EffectMakerWindow), 그러면 탭에 창 표시가 붙고 탭을 누르면 그 창을 앞으로 가져온다
// (다시 넣기는 탭 우클릭 '본 창에 넣기'). 끄기는 탭 우클릭 '도구 초기화'(도구 안에는 닫기·끝내기 단추를 두지 않음).
// 숨긴 탭의 도구도 살아 있어 돌던 일(정리·최적화 등)은 이어진다.
public sealed partial class MainForm
{
    internal enum Workspace { Draw, Animation, PixelModel, ModelImport, Pixelate, EffectMaker, Vfx }

    /// <summary>탭 하나: 탭 단추, 본 창 안에 넣은 내용(없으면 null), 열려 있는 도구 창(탭 안이든 따로 뜬 창이든)과 그 닫기.</summary>
    private sealed class WorkspaceSlot(WorkspaceTab tab)
    {
        public WorkspaceTab Tab { get; } = tab;
        public Control? Content { get; set; }
        public Window? Tool { get; set; }
        public Action? Close { get; set; }
        public Action? PopOut { get; set; }
        public Action? DockIn { get; set; }
    }

    private Workspace _workspace = Workspace.Draw;
    private readonly Dictionary<Workspace, WorkspaceSlot> _slots = new();
    /// <summary>그리기가 아닌 화면의 내용이 들어가는 자리(그리기 화면 위에 겹쳐 놓고 보이기만 바꿈 — 그리기 화면의 배치·상태는 그대로).</summary>
    private readonly Panel _workspaceHost = new() { Background = AppTheme.BackBrush, IsVisible = false };

    /// <summary>창 가운데 칸: 그리기 화면(<see cref="_splitFiles"/>)과 다른 작업 화면 자리를 겹쳐 둔다.</summary>
    private Control BuildWorkspaceArea() => new Panel { Children = { _splitFiles, _workspaceHost } };

    /// <summary>메뉴 아래 막대 왼쪽의 작업 화면 탭 줄.</summary>
    private Control BuildWorkspaceTabs()
    {
        var tabs = new WorkspaceTabStrip { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Stretch };
        void Add(Workspace kind, VectorIcon icon, string text, string tip, Action open)
        {
            var tab = new WorkspaceTab(icon, text, tip);
            tab.Click += open;
            // 열린 도구 탭의 우클릭: 창으로 떼기·본 창에 넣기, 도구 초기화(끄기 — 다음에 열면 처음부터, 픽셀로 정리는 원본·후보까지 버림)
            if (kind != Workspace.Draw) PopupMenus.Attach(tab, () => ToolMenu(kind));
            _slots[kind] = new WorkspaceSlot(tab);
            tabs.Children.Add(tab);
        }
        Add(Workspace.Draw, VectorIcon.Brush, UiStrings.Workspace_Draw, UiStrings.Workspace_DrawTip, () =>
        {
            DrawTabClicks++;
            ShowWorkspace(Workspace.Draw);
        });
        Add(Workspace.PixelModel, VectorIcon.Cube, UiStrings.Workspace_PixelModel, UiStrings.Workspace_PixelModelTip, () => OpenWorkspace(Workspace.PixelModel));
        Add(Workspace.ModelImport, VectorIcon.Sphere, UiStrings.Workspace_ModelImport, UiStrings.Workspace_ModelImportTip, () => OpenWorkspace(Workspace.ModelImport));
        Add(Workspace.Pixelate, VectorIcon.Grid3x3, UiStrings.Workspace_Pixelate, UiStrings.Workspace_PixelateTip, () => OpenWorkspace(Workspace.Pixelate));
        Add(Workspace.EffectMaker, VectorIcon.Sparkles, UiStrings.Workspace_AiMaker, UiStrings.Workspace_EffectMakerTip, () => OpenWorkspace(Workspace.EffectMaker));
        // VFX는 따로 탭을 두지 않고 기능 제작의 'VFX' 쪽에 들어간다(DockWorkspace가 그 쪽으로 옮김) — 칸(도구 등록·닫기)만 둔다
        _slots[Workspace.Vfx] = new WorkspaceSlot(new WorkspaceTab(VectorIcon.Flame, UiStrings.Workspace_Vfx, UiStrings.Workspace_VfxTip));
        // 애니메이션은 그리기 바로 옆(그린 그림을 움직이는 곳). 아직 시험 중이라 탭 이름에 베타 꼬리표
        var animation = new WorkspaceTab(VectorIcon.Film, UiStrings.Anim_Tab, UiStrings.Anim_TabTip);
        animation.Click += () => OpenWorkspace(Workspace.Animation);
        PopupMenus.Attach(animation, () => ToolMenu(Workspace.Animation));
        _slots[Workspace.Animation] = new WorkspaceSlot(animation);
        tabs.Children.Insert(1, animation);
        animation.HelpAt("animation");
        _slots[Workspace.PixelModel].Tab.HelpAt("pixel-model");
        _slots[Workspace.ModelImport].Tab.HelpAt("model-import");
        _slots[Workspace.Pixelate].Tab.HelpAt("pixelate-open");
        _slots[Workspace.EffectMaker].Tab.HelpAt("screen-effect-maker");
        UpdateWorkspaceTabs();
        DockPanel.SetDock(tabs, Dock.Left);
        return tabs;
    }

    /// <summary>'그리기' 탭을 누른 횟수(튜토리얼의 "그리기 탭을 누르세요" 단계가 봄).</summary>
    internal int DrawTabClicks { get; private set; }

    /// <summary>
    /// 탭을 눌렀다: 그 도구가 따로 뜬 창으로 열려 있으면 그 창을 앞으로, 탭 안에 있으면 그 화면으로, 닫혀 있으면 새로 탭 안에 연다
    /// (여는 함수가 열린 것을 다시 쓰므로 늘 그 함수로 — 픽셀로 정리는 지금 문서에 넣을 수 있는지도 다시 맞춤).
    /// </summary>
    private void OpenWorkspace(Workspace kind)
    {
        bool? docked = InSeparateWindow(kind) ? null : true;
        var slot = _slots[kind];
        if (slot.Content is WorkspaceSkeleton) return; // 아직 만드는 중(여러 번 누름)
        if (docked == true && NeedsBuild(kind))
        {
            // 처음 여는 도구는 만드는 데 한동안 걸린다(화면 구성 — UI 스레드에서만 가능): 그 탭의 뼈대 화면을 먼저 한 프레임 그려 보이고 그 뒤에 만든다.
            // 만든 도구가 탭에 들어오면(DockWorkspace) 뼈대는 빠진다. 탭에 들어오지 못했으면(실패 등) 뼈대를 치운다.
            var skeleton = new WorkspaceSkeleton();
            DockWorkspace(kind, skeleton);
            RequestAnimationFrame(_ => Dispatcher.UIThread.Post(() =>
            {
                try { OpenWorkspaceNow(kind, docked); }
                finally { if (ReferenceEquals(slot.Content, skeleton)) UndockWorkspace(kind); }
            }, DispatcherPriority.Background));
            return;
        }
        OpenWorkspaceNow(kind, docked);
    }

    private void OpenWorkspaceNow(Workspace kind, bool? docked)
    {
        switch (kind)
        {
            case Workspace.PixelModel: ShowPixelModel(docked); break;
            case Workspace.ModelImport: OpenModelWindow(docked); break;
            case Workspace.Pixelate: ShowPixelate(null, docked); break;
            case Workspace.EffectMaker: EffectMakerWindow.Open(this, _ctx, docked: docked); break;
            case Workspace.Animation: ShowAnimation(docked); break;
            case Workspace.Vfx: OpenVfxWorkspace(); break;
        }
    }

    /// <summary>그 탭을 누르면 도구를 새로 만들어야 하는지(닫혀 있음 — 픽셀로 정리는 숨겨 둔 것도 없음).</summary>
    private bool NeedsBuild(Workspace kind) => kind switch
    {
        Workspace.Draw => false,
        Workspace.Pixelate => _pixelate is null,
        Workspace.EffectMaker => EffectMakerWindow.Current is null,
        _ => WorkspaceTool(kind) is null,
    };

    /// <summary>
    /// 처음 여는 도구를 만드는 동안 탭에 잠깐 보이는 뼈대 화면: 도구 막대 · 왼쪽 칸 · 가운데 미리보기 · 오른쪽 칸 자리를 흐린 둥근 네모로 그리고 천천히 깜빡인다.
    /// </summary>
    private sealed class WorkspaceSkeleton : Grid
    {
        private CancellationTokenSource? _pulse;

        public WorkspaceSkeleton()
        {
            Background = AppTheme.BackBrush;
            ColumnDefinitions = new ColumnDefinitions("220,*,260");
            RowDefinitions = new RowDefinitions("40,*");
            var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(10, 8), VerticalAlignment = VerticalAlignment.Center };
            foreach (var w in new double[] { 26, 26, 26, 90, 70, 26 }) toolbar.Children.Add(Bar(w, 22));
            Grid.SetColumnSpan(toolbar, 3);
            Children.Add(toolbar);
            Add(Panel(new double[] { 120, 0, 180, 150, 170, 0, 100, 160, 140 }), 0);
            var center = new Border { Background = AppTheme.PanelBrush, CornerRadius = new CornerRadius(6), Margin = new Thickness(4, 4, 4, 8) };
            Add(center, 1);
            Add(Panel(new double[] { 140, 0, 220, 200, 0, 90, 210, 180, 0, 120, 200 }), 2);
        }

        private void Add(Control c, int column)
        {
            Grid.SetRow(c, 1);
            Grid.SetColumn(c, column);
            Children.Add(c);
        }

        private static Border Bar(double width, double height) => new()
        {
            Width = width, Height = height, CornerRadius = new CornerRadius(4), Background = AppTheme.InputBrush, HorizontalAlignment = HorizontalAlignment.Left,
        };

        // 칸: 폭 0은 묶음 사이 틈, 첫 줄과 틈 다음 줄은 제목처럼 낮은 줄
        private static Border Panel(double[] rows)
        {
            var stack = new StackPanel { Spacing = 8, Margin = new Thickness(12) };
            bool title = true;
            foreach (var w in rows)
            {
                if (w == 0) { stack.Children.Add(new Control { Height = 8 }); title = true; continue; }
                stack.Children.Add(Bar(w, title ? 12 : 22));
                title = false;
            }
            return new Border { Background = AppTheme.PanelBrush, CornerRadius = new CornerRadius(6), Margin = new Thickness(8, 4, 4, 8), Child = stack };
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _pulse = new CancellationTokenSource();
            var animation = new Avalonia.Animation.Animation
            {
                Duration = TimeSpan.FromSeconds(0.9),
                IterationCount = Avalonia.Animation.IterationCount.Infinite,
                PlaybackDirection = Avalonia.Animation.PlaybackDirection.Alternate,
                Children =
                {
                    new Avalonia.Animation.KeyFrame { Cue = new Avalonia.Animation.Cue(0), Setters = { new Avalonia.Styling.Setter(OpacityProperty, 1.0) } },
                    new Avalonia.Animation.KeyFrame { Cue = new Avalonia.Animation.Cue(1), Setters = { new Avalonia.Styling.Setter(OpacityProperty, 0.55) } },
                },
            };
            _ = animation.RunAsync(this, _pulse.Token);
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            _pulse?.Cancel();
            _pulse = null;
        }
    }

    /// <summary>그 도구가 열려 있고 따로 뜬 창으로 쓰이는지(본 창 탭에 넣지 않음).</summary>
    private bool InSeparateWindow(Workspace kind) => _slots[kind] is { Tool: not null, Content: null };

    /// <summary>작업 화면 탭(튜토리얼이 "이 탭을 누르세요"로 비춤).</summary>
    internal Control WorkspaceTabOf(Workspace kind) => _slots[kind].Tab;

    /// <summary>작업 화면을 바꾼다. 내용을 넣지 않은 화면이면 그리기로(그 도구가 따로 뜬 창이면 그 창을 앞으로).</summary>
    internal void ShowWorkspace(Workspace workspace)
    {
        // VFX는 기능 제작의 'VFX' 쪽
        if (workspace == Workspace.Vfx)
        {
            EffectMakerWindow.Current?.ShowVfxPage();
            workspace = Workspace.EffectMaker;
        }
        if (workspace != Workspace.Draw && _slots[workspace].Content is null)
        {
            _slots[workspace].Tool?.Activate();
            workspace = Workspace.Draw;
        }
        _workspace = workspace;
        UpdateGalleryButton();
        bool draw = workspace == Workspace.Draw;
        foreach (var (kind, slot) in _slots)
            if (kind != Workspace.Vfx && slot.Content is { } content) content.IsVisible = kind == workspace; // VFX는 기능 제작 쪽 안(그 쪽이 보이기를 정함)
        _workspaceHost.IsVisible = !draw;
        _splitFiles.IsVisible = draw;
        // 보기 단추·확대율과 상태 표시줄의 도구 사용법은 캔버스에만 쓰인다. 위 막대는 보기 단추가 숨어도 높이를 그대로 둔다(탭이 위아래로 움직이지 않게).
        if (!draw && _cbRight.Parent is Control bar && _cbRight.Bounds.Height > bar.MinHeight) bar.MinHeight = _cbRight.Bounds.Height;
        _cbRight.IsVisible = _cbAiSeparator.IsVisible = _cbToolName.IsVisible = _cbHint.IsVisible = draw;
        UpdateWorkspaceTabs();
        UpdateAiButton();
        UpdateWorkspaceBar();
        if (draw) _canvas.Focus();
        else if (!IsInWorkspace(FocusManager?.GetFocusedElement())) _slots[workspace].Content?.Focus();
    }

    /// <summary>
    /// 위 막대 AI 단추: AI 칸을 둔 도구(<see cref="IWorkspaceAi"/> — 효과 만들기·3D 모델)를 탭 안에 넣어 보고 있으면 그 AI 칸을 열고 닫고, 그 밖에는 AI 채팅 창을 연다.
    /// </summary>
    private void AiButtonClick()
    {
        if (DockedAi is { AiAvailable: true } ai) ai.ToggleAi();
        else ToggleChat();
    }

    /// <summary>지금 보는 탭에 넣은 도구가 AI 칸을 두었으면 그 도구(따로 뜬 창이면 null — 창 안의 AI 단추가 연다).</summary>
    private IWorkspaceAi? DockedAi => _workspace != Workspace.Draw && _slots[_workspace] is { Content: not null, Tool: IWorkspaceAi ai } ? ai : null;

    /// <summary>위 막대 AI 단추(튜토리얼이 가리킴 — 탭 안의 효과 만들기·3D 모델 AI 칸도 이 단추로 엶).</summary>
    internal Control AiButton => _tbChat;

    /// <summary>
    /// AI 단추 모양을 지금 화면에 맞춘다: AI 칸을 둔 도구의 탭이면 풍선이 그 AI 칸 설명, 그 칸이 열려 있으면 켜진 단추처럼 파랑(도구가 알림).
    /// </summary>
    internal void UpdateAiButton()
    {
        var ai = DockedAi;
        _tbChat.Tip(ai?.AiButtonTip ?? MainStrings.Ui_055);
        if (ai is { AiOpen: true })
        {
            _tbChat.Background = AppTheme.AccentBrush;
            _tbChat.Foreground = Brushes.White;
        }
        else
        {
            _tbChat.ClearValue(BackgroundProperty);
            _tbChat.ClearValue(ForegroundProperty);
        }
    }

    /// <summary>포커스가 지금 작업 화면 내용 안에 있는지.</summary>
    private bool IsInWorkspace(IInputElement? focus)
        => focus is Visual v && _slots[_workspace].Content is { } content && (ReferenceEquals(v, content) || content.IsVisualAncestorOf(v));

    /// <summary>
    /// 입력란 밖을 눌렀을 때 포커스를 줄 곳(<see cref="TextFocusRelease"/>): 그리기면 캔버스, 다른 화면이면 그 내용
    /// (캔버스로 가면 숨은 캔버스가 키를 받음).
    /// </summary>
    private IInputElement? WorkspaceFocusTarget() => _workspace == Workspace.Draw ? _canvas : _slots[_workspace].Content;

    private void UpdateWorkspaceTabs()
    {
        foreach (var (kind, slot) in _slots)
            slot.Tab.SetState(kind == _workspace, open: kind != Workspace.Draw && slot.Tool is not null, inWindow: InSeparateWindow(kind));
        WorkspaceChanged?.Invoke();
    }

    /// <summary>지금 보이는 작업 화면.</summary>
    internal Workspace CurrentWorkspace => _workspace;

    /// <summary>작업 화면 탭이 바뀌거나 도구가 탭에 들어가고 빠짐(탭 안 도구가 딸린 작은 창을 숨기고 보일 때).</summary>
    internal event Action? WorkspaceChanged;

    /// <summary>도구 내용을 본 창의 그 탭에 넣고 그 화면으로 바꾼다. VFX는 기능 제작의 'VFX' 쪽에 넣는다(기능 제작이 닫혀 있으면 연다).</summary>
    internal void DockWorkspace(Workspace kind, Control content)
    {
        var slot = _slots[kind];
        if (kind == Workspace.Vfx)
        {
            slot.Content = content;
            if (EffectMakerWindow.Current is null) EffectMakerWindow.Open(this, _ctx);
            EffectMakerWindow.Current?.EmbedVfx(content);
            ShowWorkspace(Workspace.EffectMaker);
            return;
        }
        if (slot.Content is { } old) _workspaceHost.Children.Remove(old);
        slot.Content = content;
        content.IsVisible = false;
        _workspaceHost.Children.Add(content);
        ShowWorkspace(kind);
    }

    /// <summary>넣어 둔 도구 내용을 뺀다(창으로 떼거나 닫음). 그 화면을 보고 있었으면 그리기로 돌아간다.</summary>
    internal void UndockWorkspace(Workspace kind)
    {
        var slot = _slots[kind];
        if (slot.Content is not { } content) return;
        slot.Content = null;
        if (kind == Workspace.Vfx)
        {
            EffectMakerWindow.Current?.RemoveVfx(content);
            UpdateWorkspaceTabs();
            return;
        }
        _workspaceHost.Children.Remove(content);
        content.IsVisible = true;
        if (_workspace == kind) ShowWorkspace(Workspace.Draw);
        else UpdateWorkspaceTabs();
        UpdateWorkspaceBar();
    }

    /// <summary>탭 안 도구의 보이는 쪽이 바뀜(기능 제작의 쪽 탭 — 그 안 VFX가 화면에 보이는지 다시 보게 <see cref="WorkspaceChanged"/>를 알림).</summary>
    internal void ToolPageChanged() => WorkspaceChanged?.Invoke();

    /// <summary>VFX를 닫는다(기능 제작을 닫기 전 — 저장하지 않은 것을 물을 수 있음). 닫았거나 열려 있지 않으면 true, 사용자가 물리면 false.</summary>
    internal bool CloseVfxTool()
    {
        if (_slots[Workspace.Vfx].Tool is not DialogBase vfx) return true;
        vfx.CloseHosted();
        return vfx.CloseAccepted;
    }

    /// <summary>위 막대 AI 단추 옆 자리: 탭 안에서 보고 있는 도구의 옵션 막대(<see cref="IWorkspaceBar"/>).</summary>
    private readonly ContentControl _workspaceBarHost = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
    private IWorkspaceBar? _workspaceBarOwner;

    /// <summary>보고 있는 탭에 맞춰 옵션 막대를 가져오거나 돌려준다.</summary>
    internal void UpdateWorkspaceBar()
    {
        var want = _workspace != Workspace.Draw && _slots[_workspace] is { Content: not null, Tool: IWorkspaceBar bar } ? bar : null;
        if (ReferenceEquals(want, _workspaceBarOwner)) return;
        if (_workspaceBarOwner is { } old)
        {
            _workspaceBarHost.Content = null;
            old.ReturnBar();
        }
        _workspaceBarOwner = want;
        if (want is not null) _workspaceBarHost.Content = want.TakeBar();
    }

    /// <summary>탭의 도구가 열림(탭 안이든 창이든): 탭에 열림 표시, 우클릭 메뉴의 끄기·창으로 떼기·본 창에 넣기가 할 일.</summary>
    internal void RegisterTool(Workspace kind, Window tool, Action close, Action popOut, Action dockIn)
    {
        var slot = _slots[kind];
        slot.Tool = tool;
        slot.Close = close;
        slot.PopOut = popOut;
        slot.DockIn = dockIn;
        UpdateWorkspaceTabs();
        UpdateWorkspaceBar();
    }

    /// <summary>탭의 도구가 닫힘.</summary>
    internal void ToolClosed(Workspace kind, Window tool)
    {
        var slot = _slots[kind];
        if (!ReferenceEquals(slot.Tool, tool)) return;
        slot.Tool = null;
        slot.Close = null;
        UndockWorkspace(kind);
        UpdateWorkspaceTabs();
        UpdateWorkspaceBar();
    }

    /// <summary>그 탭에 열려 있는 도구(없으면 null).</summary>
    internal Window? WorkspaceTool(Workspace kind) => _slots[kind].Tool;

    /// <summary>그 도구를 따로 뜨는 창으로 쓰는지(마지막으로 쓴 방식 — 탭이 기본).</summary>
    internal bool InWindow(Workspace kind) => _settings.WorkspacesInWindow?.Contains(kind.ToString()) == true;

    internal void SetWorkspaceInWindow(Workspace kind, bool inWindow)
    {
        var list = _settings.WorkspacesInWindow ??= [];
        list.Remove(kind.ToString());
        if (inWindow) list.Add(kind.ToString());
    }

    /// <summary>앱을 닫기 전: 애니메이션에 저장하지 않은 것이 있으면 묻고, 본 창 안에 넣은 효과 만들기를 닫는다(고친 것을 버릴지 물음). 사용자가 물리면 false.</summary>
    private bool CloseDockedWorkspaces()
        => (WorkspaceTool(Workspace.Animation) is not AnimationEditor animation || animation.ConfirmCloseForApp())
           && (EffectMakerWindow.Current is not { IsDocked: true } maker || maker.CloseDocked());

    /// <summary>앱이 닫힘: 탭 안에 넣은 도구(숨은 창이라 본 창과 함께 닫히지 않음)를 닫아 정리(설정 저장 등)하게 한다.</summary>
    private void CloseWorkspaceTools()
    {
        foreach (var slot in _slots.Values.ToList())
            if (slot.Content is not null) slot.Close?.Invoke();
    }

    /// <summary>열린 도구 탭의 우클릭 메뉴: 따로 뜬 창이면 본 창에 넣기, 탭 안이면 창으로 떼기, 그리고 도구 초기화(끄기). 닫혀 있으면 메뉴 없음.</summary>
    private List<object>? ToolMenu(Workspace kind)
    {
        var slot = _slots[kind];
        if (slot.Tool is null || slot.Close is not { } close) return null;
        MenuItem Item(string header, VectorIcon icon, Action action)
        {
            var item = new MenuItem { Header = header, Icon = Ui.Icon(icon, 14) };
            item.Click += (_, _) => Dispatcher.UIThread.Post(action);
            return item;
        }
        var place = InSeparateWindow(kind)
            ? Item(UiStrings.Workspace_DockIn, VectorIcon.AppWindow, () => slot.DockIn?.Invoke())
            : Item(UiStrings.Workspace_PopOut, VectorIcon.ExternalLink, () => slot.PopOut?.Invoke());
        return [place, new Separator(), Item(UiStrings.Workspace_CloseTool, VectorIcon.Refresh, close)];
    }

    /// <summary>
    /// 작업 화면 탭 줄: 창이 좁아 이름까지 다 들어가지 않으면 모든 탭을 아이콘만으로 줄인다(오른쪽 보기 단추와 겹치지 않게 — 이름은 풍선에).
    /// 넓어져 이름까지 들어가면 다시 이름을 보인다. 이름을 보일 때의 폭을 기억해 두고 그보다 넓어질 때만 되돌려 줄였다 폈다를 되풀이하지 않는다.
    /// </summary>
    private sealed class WorkspaceTabStrip : StackPanel
    {
        private bool _compact;
        private double _fullWidth;

        protected override Avalonia.Size MeasureOverride(Avalonia.Size availableSize)
        {
            var size = base.MeasureOverride(availableSize);
            if (!_compact)
            {
                _fullWidth = size.Width;
                if (size.Width <= availableSize.Width) return size;
                SetCompact(true);
            }
            else if (availableSize.Width >= _fullWidth) SetCompact(false);
            else return size;
            return base.MeasureOverride(availableSize);
        }

        private void SetCompact(bool compact)
        {
            _compact = compact;
            foreach (var tab in Children.OfType<WorkspaceTab>()) tab.Compact = compact;
        }
    }

    /// <summary>
    /// 작업 화면 탭 단추: 아이콘과 이름, 지금 화면이면 밝은 바탕과 아래 강조선, 도구가 열려 있으면 글씨가 밝다.
    /// 도구를 따로 뜬 창으로 쓰는 동안은 이름 뒤에 작은 창 아이콘(누르면 그 창을 앞으로 — 풍선에 그 안내).
    /// 끄기·창으로 떼기는 탭 우클릭 메뉴로(탭에는 X를 두지 않음). 줄이 좁으면 아이콘만(<see cref="Compact"/> — 이름은 풍선 맨 앞에).
    /// </summary>
    private sealed class WorkspaceTab : Border
    {
        private readonly IconView _icon;
        private readonly TextBlock _text;
        private readonly IconView _window = new(VectorIcon.AppWindow) { Width = 11, Height = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), IsVisible = false };
        private readonly Border _underline = new() { Height = 2, VerticalAlignment = VerticalAlignment.Bottom, Background = Brushes.Transparent };
        private readonly string _tip;
        private bool _active, _open, _inWindow, _hover, _compact;

        /// <summary>이름을 숨기고 아이콘만 보인다(탭 줄이 좁을 때 — <see cref="WorkspaceTabStrip"/>).</summary>
        public bool Compact
        {
            get => _compact;
            set
            {
                if (_compact == value) return;
                _compact = value;
                _text.IsVisible = !value;
                UpdateTip();
            }
        }

        public event Action? Click;

        public WorkspaceTab(VectorIcon icon, string text, string tip)
        {
            _tip = tip;
            _icon = new IconView(icon) { Width = 13, Height = 13, VerticalAlignment = VerticalAlignment.Center };
            _text = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { _icon, _text, _window } };
            Child = new Panel { Children = { new Border { Padding = new Thickness(10, 3, 12, 3), Child = row }, _underline } };
            CornerRadius = new CornerRadius(4, 4, 0, 0);
            Cursor = new Cursor(StandardCursorType.Hand);
            UpdateTip();
            PointerEntered += (_, _) => { _hover = true; Refresh(); };
            PointerExited += (_, _) => { _hover = false; Refresh(); };
            PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
                e.Handled = true;
                Click?.Invoke();
            };
            Refresh();
        }

        public void SetState(bool active, bool open, bool inWindow = false)
        {
            _active = active;
            _open = open;
            if (_inWindow != inWindow)
            {
                _inWindow = inWindow;
                _window.IsVisible = inWindow;
                UpdateTip();
            }
            Refresh();
        }

        // 풍선: (아이콘만일 때 이름) + 설명 + (창으로 쓰는 중이면 그 안내)
        private void UpdateTip()
            => this.Tip((_compact ? _text.Text + "\n" : "") + _tip + (_inWindow ? "\n" + UiStrings.Workspace_InWindowTip : ""));

        private void Refresh()
        {
            Background = _active ? AppTheme.InputBrush : _hover ? AppTheme.HoverBrush : Brushes.Transparent;
            _underline.Background = _active ? AppTheme.AccentBrush : Brushes.Transparent;
            var fore = _active || _hover || _open ? AppTheme.TextBrush : AppTheme.DimTextBrush;
            _text.Foreground = fore;
            _icon.Foreground = _active ? AppTheme.AccentBrush : fore;
            _text.FontWeight = _active ? FontWeight.SemiBold : FontWeight.Normal;
        }
    }
}

/// <summary>
/// 자기 옵션 막대를 둔 작업 화면 도구(애니메이션 — 배경 그림·스냅). 본 창 탭에 넣어 보고 있으면 그 막대를 본 창 위 막대의 AI 단추 옆(그리기의 보기 단추 자리)으로 옮겨 오고,
/// 다른 탭으로 가거나 창으로 떼면 돌려준다(<see cref="MainForm.UpdateWorkspaceBar"/>).
/// </summary>
internal interface IWorkspaceBar
{
    /// <summary>막대를 자기 자리에서 빼서 준다.</summary>
    Control TakeBar();
    /// <summary>준 막대를 자기 자리로 되돌린다(본 창이 먼저 떼어 둠).</summary>
    void ReturnBar();
}

/// <summary>
/// 오른쪽에 AI 칸을 둔 작업 화면 도구(효과 만들기 · 3D 모델). 도구를 본 창 탭 안에 넣으면 도구 안의 AI 단추는 숨고 위 막대 AI 단추가 이 칸을 열고 닫는다
/// (<see cref="MainForm.UpdateAiButton"/> — 도구는 칸을 열고 닫거나 쓸 수 있게 되면 그것을 불러 단추 모양을 맞춘다).
/// </summary>
internal interface IWorkspaceAi
{
    /// <summary>지금 AI 칸을 열 수 있는지(아니면 위 막대 AI 단추는 AI 채팅 창을 연다).</summary>
    bool AiAvailable { get; }
    /// <summary>AI 칸이 열려 있는지(위 막대 AI 단추가 파랑).</summary>
    bool AiOpen { get; }
    /// <summary>AI 칸을 열고 닫는다.</summary>
    void ToggleAi();
    /// <summary>그 탭을 보는 동안 위 막대 AI 단추의 풍선 글.</summary>
    string AiButtonTip { get; }
}

/// <summary>
/// 만든 것을 상점에 올릴 수 있는 작업 화면 도구(VFX · 기능 제작). 본 창 탭에 넣어 보고 있으면 메뉴 줄 갤러리 단추(가게 아이콘)가 그 도구의 올리기 단추를 대신 누른다
/// — 그 단추가 꺼져 있으면(올릴 것이 없음·받은 것) 갤러리 단추도 꺼진다. 올릴 수 없는 다른 도구 탭에서는 갤러리 단추가 꺼진다(<see cref="MainForm.UpdateGalleryButton"/>).
/// 도구는 쪽을 바꾸는 등 올리기 단추가 바뀌면 <see cref="MainForm.UpdateGalleryButton"/>를 부른다(켜짐·꺼짐 바뀜은 본 창이 지켜봄).
/// </summary>
internal interface IWorkspacePublish
{
    /// <summary>지금 보이는 쪽의 올리기 단추(없으면 null — 갤러리 단추 꺼짐).</summary>
    Button? PublishButton { get; }
    /// <summary>그 단추를 대신 누를 때 갤러리 단추의 풍선 글.</summary>
    string PublishTip { get; }
}
