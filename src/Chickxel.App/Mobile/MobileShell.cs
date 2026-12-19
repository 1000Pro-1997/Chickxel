using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.VisualTree;

namespace Chickxel.App;

/// <summary>
/// 모바일 앱의 한 화면 틀(<c>ISingleViewApplicationLifetime.MainView</c>): 본 창(<see cref="MainForm"/>)이 화면을 채우고, 그 위 겹 층에
/// 다른 창(<see cref="Window"/>)이 제목 줄을 단 틀로 뜬다. 모달 창 뒤에는 어두운 막을 깔아 아래를 누르지 못하게 한다.
/// </summary>
public sealed class MobileShell : Panel
{
    /// <summary>떠 있는 틀(앱에 하나).</summary>
    public static MobileShell? Current { get; private set; }

    /// <summary>앱 화면의 TopLevel(클립보드·파일 고르기).</summary>
    public static TopLevel? TopLevel => Current is { } shell ? TopLevel.GetTopLevel(shell) : null;

    /// <summary>
    /// 모달 대기: 작업이 끝날 때까지 플랫폼 메시지를 돌린다(Android는 Looper를 중첩해 돌림 — 실행 프로젝트가 넣어 줌).
    /// 넣어 주지 않으면 모달을 기다릴 수 없어 예외.
    /// </summary>
    public static Action<Task>? RunNestedLoop { get; set; }

    private readonly Canvas _layer = new();
    private readonly Dictionary<Window, Frame> _frames = new();
    private readonly List<Window> _order = [];
    private Window? _main;

    public MobileShell()
    {
        Current = this;
        Background = AppTheme.BackBrush;
        // 창 틀(제목 줄)·겹 층 글씨도 앱 글꼴로(창 밖이라 창 스타일이 닿지 않음)
        Avalonia.Controls.Documents.TextElement.SetFontFamily(this, AppTheme.FontFamily);
        Avalonia.Controls.Documents.TextElement.SetForeground(this, AppTheme.TextBrush);
        Children.Add(_layer);
    }

    private static Thickness _safeAreaPixels;
    /// <summary>비울 가장자리(DIP).</summary>
    private Thickness _inset;

    /// <summary>
    /// 상태 표시줄·탐색 막대·화면 구멍이 가리는 가장자리(화면 픽셀 — 실행 프로젝트가 OS에서 읽어 넣음). 그 자리는 비우고 그린다
    /// (Android 15부터 앱이 화면 끝까지 그려짐).
    /// </summary>
    public static void SetSafeArea(Thickness pixels)
    {
        if (_safeAreaPixels == pixels) return;
        _safeAreaPixels = pixels;
        Current?.ApplySafeArea();
    }

    private void ApplySafeArea()
    {
        if (TopLevel.GetTopLevel(this) is not { } top) return;
        double s = top.RenderScaling;
        var p = _safeAreaPixels;
        _inset = new Thickness(p.Left / s, p.Top / s, p.Right / s, p.Bottom / s);
        InvalidateMeasure();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ApplySafeArea();
    }

    /// <summary>OS 뒤로 단추: 맨 위 창을 닫는다(창 닫기 단추와 같음). 떠 있는 창이 없으면 false(앱을 뒤로 보냄 — 실행 프로젝트가 처리).</summary>
    public static bool HandleBack()
    {
        if (Current is not { _order.Count: > 0 } shell) return false;
        shell._order[^1].CloseByUser();
        return true;
    }

    /// <summary>앱이 그리는 안쪽 크기(가장자리를 뺀 것).</summary>
    private Avalonia.Size Inner => new Rect(Bounds.Size).Deflate(_inset).Size;

    /// <summary>본 창.</summary>
    public Window? Main => _main;

    /// <summary>떠 있는 창(본 창 먼저, 그다음 뜬 순서).</summary>
    public IEnumerable<Window> Windows => _main is null ? _order : [_main, .. _order];

    /// <summary>앱 화면을 한 "화면"으로(픽셀, 작업 영역 = 전체).</summary>
    internal Screen? Screen
    {
        get
        {
            if (TopLevel.GetTopLevel(this) is not { } top) return null;
            double scale = top.RenderScaling;
            var inner = Inner;
            var rect = new PixelRect(0, 0, (int)(inner.Width * scale), (int)(inner.Height * scale));
#pragma warning disable CS0618 // 화면 정보를 직접 만들 다른 길이 없음
            return new Screen(scale, rect, rect, true);
#pragma warning restore CS0618
        }
    }

    private double Scale => TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;

    public void SetMain(Window main)
    {
        _main = main;
        Children.Insert(0, main);
        main.ShowAsMain();
    }

    internal void Open(Window window, bool modal)
    {
        var frame = new Frame(this, window, modal);
        _frames[window] = frame;
        _order.Add(window);
        if (frame.Backdrop is { } backdrop)
        {
            backdrop.Width = Inner.Width;
            backdrop.Height = Inner.Height;
            _layer.Children.Add(backdrop);
        }
        _layer.Children.Add(frame);
        Fit(frame);
        Place(window);
    }

    internal void Remove(Window window)
    {
        if (!_frames.Remove(window, out var frame)) return;
        _order.Remove(window);
        _layer.Children.Remove(frame);
        if (frame.Backdrop is { } b) _layer.Children.Remove(b);
        frame.Detach();
        // 맨 위 창(없으면 본 창)이 활성
        Activate(_order.Count > 0 ? _order[^1] : _main);
    }

    internal void Activate(Window? window)
    {
        foreach (var w in Windows)
            if (!ReferenceEquals(w, window)) w.SetActive(false);
        if (window is null) return;
        // 모달 위에 뜬 창이 아니면 맨 위로 올리지 않는다(모달 막이 늘 위)
        if (_frames.TryGetValue(window, out var frame) && _layer.Children[^1] != frame
            && !_order.Skip(_order.IndexOf(window) + 1).Any(w => w.IsModalDialog))
        {
            if (frame.Backdrop is { } b)
            {
                _layer.Children.Remove(b);
                _layer.Children.Add(b);
            }
            _layer.Children.Remove(frame);
            _layer.Children.Add(frame);
            _order.Remove(window);
            _order.Add(window);
        }
        window.SetActive(true);
        if (window.FocusManager?.GetFocusedElement() is not Visual v || !window.IsVisualAncestorOf(v)) window.Focus();
    }

    internal Avalonia.Size? FrameSizeOf(Window window) => _frames.TryGetValue(window, out var f) ? f.Bounds.Size : ReferenceEquals(window, _main) ? Inner : null;

    /// <summary>창 자리(<see cref="Window.Position"/>, 화면 픽셀)대로 틀을 놓는다.</summary>
    internal void Place(Window window)
    {
        if (!_frames.TryGetValue(window, out var frame)) return;
        double s = Scale;
        Canvas.SetLeft(frame, window.Position.X / s);
        Canvas.SetTop(frame, window.Position.Y / s);
    }

    /// <summary>자리를 직접 정하지 않은 창은 가운데에 둔다(배치가 끝난 뒤).</summary>
    internal void CenterIfNeeded(Window window)
    {
        if (window.HasPosition || !_frames.TryGetValue(window, out var frame)) return;
        double s = Scale;
        var size = frame.Bounds.Size;
        double x = Math.Max(0, (Inner.Width - size.Width) / 2), y = Math.Max(0, (Inner.Height - size.Height) / 2);
        window.SetPositionFromShell(new PixelPoint((int)(x * s), (int)(y * s)));
        Place(window);
    }

    /// <summary>틀이 화면을 넘지 않게(최대화한 창은 화면을 채움).</summary>
    private void Fit(Frame frame)
    {
        bool full = frame.Window.WindowState is WindowState.Maximized or WindowState.FullScreen;
        var inner = Inner;
        frame.MaxWidth = inner.Width;
        frame.MaxHeight = inner.Height;
        frame.Width = full ? inner.Width : double.NaN;
        frame.Height = full ? inner.Height : double.NaN;
        if (full) frame.Window.SetPositionFromShell(default);
    }

    protected override Avalonia.Size MeasureOverride(Avalonia.Size availableSize)
    {
        var inner = availableSize.Deflate(_inset);
        foreach (var child in Children) child.Measure(inner);
        return availableSize;
    }

    /// <summary>본 창·겹 층은 가장자리를 뺀 안쪽에 놓는다(바탕색은 화면 끝까지).</summary>
    protected override Avalonia.Size ArrangeOverride(Avalonia.Size finalSize)
    {
        var inner = new Rect(finalSize).Deflate(_inset);
        foreach (var child in Children) child.Arrange(inner);
        foreach (var frame in _frames.Values)
        {
            Fit(frame);
            if (frame.Backdrop is { } b)
            {
                b.Width = inner.Width;
                b.Height = inner.Height;
            }
        }
        return finalSize;
    }

    /// <summary>
    /// 창 하나의 틀: 제목 줄(끌어 옮김, 닫기 단추) + 창. 모달이면 뒤에 깔 어두운 막도 가진다.
    /// </summary>
    private sealed class Frame : Border
    {
        public readonly Window Window;
        public readonly Border? Backdrop;
        private readonly MobileShell _shell;
        private readonly TextBlock _title;
        private readonly IDisposable _titleSub;
        private Avalonia.Point? _drag;

        public Frame(MobileShell shell, Window window, bool modal)
        {
            _shell = shell;
            Window = window;
            BorderBrush = AppTheme.BorderBrush;
            BorderThickness = new Thickness(1);
            Background = AppTheme.PanelBrush;
            BoxShadow = BoxShadows.Parse("0 4 24 0 #80000000");
            // 화면보다 큰 창(데스크톱 크기를 정해 둔 창)은 틀 밖으로 넘치지 않게 자른다.
            ClipToBounds = true;
            _title = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                FontWeight = FontWeight.SemiBold,
            };
            _titleSub = window.GetObservable(Window.TitleProperty).Subscribe(new Observer(t => _title.Text = t));
            var close = Ui.IconButton(VectorIcon.X, null, (_, _) => window.CloseByUser(), width: 44, size: 18);
            close.Height = 40;
            DockPanel.SetDock(close, Dock.Right);
            var bar = new DockPanel { Height = 40, Background = AppTheme.BackBrush, Children = { close, _title } };
            bar.PointerPressed += (_, e) =>
            {
                if (e.Source is Visual v && close.IsVisualAncestorOf(v) || ReferenceEquals(e.Source, close)) return;
                _drag = e.GetPosition(_shell);
                e.Pointer.Capture(bar);
            };
            bar.PointerMoved += (_, e) =>
            {
                if (_drag is not { } start) return;
                var now = e.GetPosition(_shell);
                double s = _shell.Scale;
                var p = Window.Position;
                Window.Position = new PixelPoint(p.X + (int)((now.X - start.X) * s), p.Y + (int)((now.Y - start.Y) * s));
                _drag = now;
            };
            bar.PointerReleased += (_, e) =>
            {
                _drag = null;
                e.Pointer.Capture(null);
            };
            DockPanel.SetDock(bar, Dock.Top);
            Child = new DockPanel { Children = { bar, window } };
            // 틀 어디를 눌러도 그 창이 앞으로
            AddHandler(PointerPressedEvent, (_, _) => _shell.Activate(Window), RoutingStrategies.Tunnel, handledEventsToo: true);
            if (modal)
                Backdrop = new Border { Background = new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)) };
        }

        /// <summary>창을 틀에서 떼어 낸다(다시 띄울 수 있게).</summary>
        public void Detach()
        {
            _titleSub.Dispose();
            if (Child is DockPanel dock) dock.Children.Remove(Window);
        }

        private sealed class Observer(Action<string?> onNext) : IObserver<string?>
        {
            public void OnCompleted() { }
            public void OnError(Exception error) { }
            public void OnNext(string? value) => onNext(value);
        }
    }
}
