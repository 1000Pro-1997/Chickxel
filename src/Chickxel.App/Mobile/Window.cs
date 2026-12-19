using System.ComponentModel;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Input.Platform;
using Avalonia.Platform;
using Avalonia.Platform.Storage;

namespace Chickxel.App;

// 모바일(한 화면) 빌드에서 Avalonia 창(Avalonia.Controls.Window)을 대신하는 것들. Android·iOS에는 창을 띄울 수 없어서, 같은 이름의 형식을
// Chickxel.App 이름공간에 두면 앱 코드의 "Window"가 모두 이쪽을 가리킨다(데스크톱 코드는 그대로). 창은 MobileShell 안에 뜨는 틀이 된다.

/// <summary>창 닫기 직전 알림(취소 가능) — Avalonia의 같은 이름 형식은 만들 수 없어서 둔다.</summary>
public sealed class WindowClosingEventArgs(WindowCloseReason reason, bool isProgrammatic) : CancelEventArgs
{
    public WindowCloseReason CloseReason { get; } = reason;
    public bool IsProgrammatic { get; } = isProgrammatic;
}

/// <summary>창 크기가 바뀜.</summary>
public sealed class WindowResizedEventArgs(Avalonia.Size clientSize, WindowResizeReason reason) : EventArgs
{
    public Avalonia.Size ClientSize { get; } = clientSize;
    public WindowResizeReason Reason { get; } = reason;
}

/// <summary>한 화면 앱의 "화면" 목록: 앱 화면 하나뿐(작업 영역 = 화면 전체).</summary>
public sealed class Screens(MobileShell shell)
{
    public Screen? Primary => shell.Screen;
    public IReadOnlyList<Screen> All => shell.Screen is { } s ? [s] : [];
    public int ScreenCount => All.Count;
    public Screen? ScreenFromWindow(Window window) => Primary;
    public Screen? ScreenFromPoint(PixelPoint point) => Primary;
    public Screen? ScreenFromBounds(PixelRect bounds) => Primary;
    public Screen? ScreenFromVisual(Visual visual) => Primary;
    public Screen? ScreenFromTopLevel(TopLevel topLevel) => Primary;
}

/// <summary>
/// 모바일의 창: <see cref="MobileShell"/> 안에 뜨는 틀(제목 줄 + 내용). 본 창(<see cref="MainForm"/>)은 화면 전체를 채우고, 다른 창은 그 위에 뜬다.
/// 데스크톱 창과 같은 이름의 속성·이벤트·메서드를 두어 앱 코드가 그대로 돈다. 위치·크기 단위도 같다(위치 = 화면 픽셀, 크기 = DIP).
/// </summary>
public class Window : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<Window, string?>(nameof(Title));
    public static readonly StyledProperty<WindowIcon?> IconProperty = AvaloniaProperty.Register<Window, WindowIcon?>(nameof(Icon));
    public static readonly StyledProperty<SizeToContent> SizeToContentProperty = AvaloniaProperty.Register<Window, SizeToContent>(nameof(SizeToContent));
    public static readonly StyledProperty<WindowState> WindowStateProperty = AvaloniaProperty.Register<Window, WindowState>(nameof(WindowState));
    public static readonly StyledProperty<bool> CanResizeProperty = AvaloniaProperty.Register<Window, bool>(nameof(CanResize), true);
    public static readonly DirectProperty<Window, Avalonia.Size> ClientSizeProperty =
        AvaloniaProperty.RegisterDirect<Window, Avalonia.Size>(nameof(ClientSize), w => w.ClientSize);
    /// <summary>창이 떴을 때(모든 창 — 처리기를 형식에 달아 쓰는 곳: 팝업 메뉴·글 입력 초점).</summary>
    public static readonly RoutedEvent<RoutedEventArgs> WindowOpenedEvent =
        RoutedEvent.Register<Window, RoutedEventArgs>("WindowOpened", RoutingStrategies.Direct);

    private Avalonia.Size _clientSize;
    private PixelPoint _position;
    private bool _positioned, _closing, _isMain;
    private TaskCompletionSource<object?>? _dialog;
    private object? _dialogResult;
    private readonly List<Window> _owned = [];

    public Window()
    {
        // 화면에 띄우기 전에는 숨어 있다(데스크톱 창의 IsVisible과 같게 — 앱 코드가 떠 있는지를 이걸로 본다).
        IsVisible = false;
        Background = AppTheme.BackBrush;
        Foreground = AppTheme.TextBrush;
        Focusable = true;
        Template = new FuncControlTemplate<Window>((w, ns) => new Border
        {
            [!Border.BackgroundProperty] = w[!BackgroundProperty],
            Child = new ContentPresenter
            {
                Name = "PART_ContentPresenter",
                [!ContentPresenter.ContentProperty] = w[!ContentProperty],
                [!ContentPresenter.ContentTemplateProperty] = w[!ContentTemplateProperty],
            }.RegisterInNameScope(ns),
        });
    }

    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public WindowIcon? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public SizeToContent SizeToContent { get => GetValue(SizeToContentProperty); set => SetValue(SizeToContentProperty, value); }
    public WindowState WindowState { get => GetValue(WindowStateProperty); set => SetValue(WindowStateProperty, value); }
    public bool CanResize { get => GetValue(CanResizeProperty); set => SetValue(CanResizeProperty, value); }
    public WindowStartupLocation WindowStartupLocation { get; set; }
    public bool ShowInTaskbar { get; set; } = true;
    public bool ShowActivated { get; set; } = true;
    public bool Topmost { get; set; }
    public SystemDecorations SystemDecorations { get; set; } = SystemDecorations.Full;
    public IReadOnlyList<WindowTransparencyLevel> TransparencyLevelHint { get; set; } = [];

    /// <summary>내용 크기(DIP).</summary>
    public Avalonia.Size ClientSize => _clientSize;

    /// <summary>틀(제목 줄 포함) 크기(DIP). 떠 있지 않으면 null.</summary>
    public Avalonia.Size? FrameSize => IsVisible ? Shell?.FrameSizeOf(this) : null;

    /// <summary>왼쪽 위 자리(화면 픽셀).</summary>
    public PixelPoint Position
    {
        get => _position;
        set
        {
            _positioned = true;
            if (_position == value) return;
            _position = value;
            Shell?.Place(this);
            PositionChanged?.Invoke(this, new PixelPointEventArgs(value));
        }
    }

    internal bool HasPosition => _positioned;

    /// <summary>위치를 정하되 "직접 정함"으로 치지 않는다(가운데 맞춤).</summary>
    internal void SetPositionFromShell(PixelPoint p)
    {
        _position = p;
        PositionChanged?.Invoke(this, new PixelPointEventArgs(p));
    }

    public double DesktopScaling => TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
    public double RenderScaling => DesktopScaling;
    public Screens Screens => new(Shell ?? MobileShell.Current!);
    public IClipboard? Clipboard => TopLevel.GetTopLevel(this)?.Clipboard;
    public IStorageProvider StorageProvider => (TopLevel.GetTopLevel(this) ?? MobileShell.TopLevel)!.StorageProvider;
    public IFocusManager? FocusManager => (TopLevel.GetTopLevel(this) ?? MobileShell.TopLevel)?.FocusManager;
    public Avalonia.Controls.Platform.IInputPane? InputPane => TopLevel.GetTopLevel(this)?.InputPane;
    /// <summary>창 손잡이(모바일은 없음).</summary>
    public IPlatformHandle? TryGetPlatformHandle() => null;
    /// <summary>떠 있는 동안만 null이 아니다(데스크톱: 닫힌 창은 플랫폼 구현이 없음).</summary>
    public object? PlatformImpl => IsVisible ? this : null;

    public Window? Owner { get; private set; }
    public IReadOnlyList<Window> OwnedWindows => _owned;
    public bool IsActive { get; private set; }
    internal bool IsModalDialog => _dialog is not null;

    private MobileShell? Shell => MobileShell.Current;

    public event EventHandler? Opened;
    public event EventHandler<WindowClosingEventArgs>? Closing;
    public event EventHandler? Closed;
    public event EventHandler? Activated;
    public event EventHandler? Deactivated;
    public event EventHandler<WindowResizedEventArgs>? Resized;
    public event EventHandler<PixelPointEventArgs>? PositionChanged;

    public void RequestAnimationFrame(Action<TimeSpan> action)
    {
        if (TopLevel.GetTopLevel(this) is { } top) top.RequestAnimationFrame(action);
        else Dispatcher.UIThread.Post(() => action(TimeSpan.FromMilliseconds(Environment.TickCount64)), DispatcherPriority.Render);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        var old = _clientSize;
        _clientSize = e.NewSize;
        RaisePropertyChanged(ClientSizeProperty, old, _clientSize);
        Resized?.Invoke(this, new WindowResizedEventArgs(_clientSize, WindowResizeReason.Layout));
    }

    public void Show() => ShowCore(null, modal: false);

    public void Show(Window owner) => ShowCore(owner, modal: false);

    public Task ShowDialog(Window owner) => ShowDialog<object?>(owner);

    public Task<TResult> ShowDialog<TResult>(Window owner)
    {
        _dialog = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _dialogResult = null;
        var task = _dialog.Task.ContinueWith(t => t.Result is TResult r ? r : default!, TaskScheduler.FromCurrentSynchronizationContext());
        ShowCore(owner, modal: true);
        return task;
    }

    private void ShowCore(Window? owner, bool modal)
    {
        var shell = Shell ?? throw new InvalidOperationException("MobileShell is not ready.");
        if (owner is not null && !ReferenceEquals(owner, this) && Owner is null)
        {
            Owner = owner;
            owner._owned.Add(this);
        }
        if (IsVisible)
        {
            Activate();
            return;
        }
        IsVisible = true;
        shell.Open(this, modal);
        Activate();
        // 배치가 끝난 뒤에 "떴음"을 알린다(데스크톱처럼 크기를 알 수 있게).
        Dispatcher.UIThread.Post(() =>
        {
            if (!IsVisible) return;
            shell.CenterIfNeeded(this);
            OnOpened(EventArgs.Empty);
            RaiseEvent(new RoutedEventArgs(WindowOpenedEvent, this));
        }, DispatcherPriority.Loaded);
    }

    /// <summary>본 창(화면 전체)으로 띄운다 — <see cref="MobileShell"/>만 부른다.</summary>
    internal void ShowAsMain()
    {
        _isMain = true;
        FillScreen();
        IsVisible = true;
        IsActive = true;
        Dispatcher.UIThread.Post(() =>
        {
            OnOpened(EventArgs.Empty);
            RaiseEvent(new RoutedEventArgs(WindowOpenedEvent, this));
        }, DispatcherPriority.Loaded);
    }

    /// <summary>본 창은 화면을 채운다: 데스크톱 창 크기·최소 크기(지난번 창 크기 되살리기 등)는 쓰지 않는다.</summary>
    private void FillScreen()
    {
        foreach (var p in new[] { WidthProperty, HeightProperty })
            if (!double.IsNaN((double)GetValue(p)!)) SetCurrentValue(p, double.NaN);
        foreach (var p in new[] { MinWidthProperty, MinHeightProperty })
            if ((double)GetValue(p)! != 0) SetCurrentValue(p, 0d);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_isMain && (change.Property == WidthProperty || change.Property == HeightProperty
                        || change.Property == MinWidthProperty || change.Property == MinHeightProperty))
            FillScreen();
    }

    public void Hide()
    {
        if (!IsVisible) return;
        IsVisible = false;
        Shell?.Remove(this);
        SetActive(false);
    }

    public void Activate()
    {
        if (!IsVisible) return;
        Shell?.Activate(this);
    }

    internal void SetActive(bool active)
    {
        if (IsActive == active) return;
        IsActive = active;
        if (active) Activated?.Invoke(this, EventArgs.Empty);
        else Deactivated?.Invoke(this, EventArgs.Empty);
    }

    public void Close() => CloseCore(null, programmatic: true);

    public void Close(object? dialogResult) => CloseCore(dialogResult, programmatic: true);

    /// <summary>틀의 닫기 단추(사용자가 닫음).</summary>
    internal void CloseByUser() => CloseCore(null, programmatic: false);

    private void CloseCore(object? result, bool programmatic)
    {
        if (_closing) return;
        _closing = true;
        try
        {
            // 딸린 창부터 닫는다(데스크톱과 같게). 하나라도 닫기를 물리면 이 창도 닫지 않는다.
            foreach (var child in _owned.ToArray())
            {
                child.CloseCore(null, programmatic: true);
                if (child.IsVisible) return;
            }
            var e = new WindowClosingEventArgs(programmatic ? WindowCloseReason.Undefined : WindowCloseReason.WindowClosing, programmatic);
            OnClosing(e);
            if (e.Cancel) return;
            if (result is not null) _dialogResult = result;
            IsVisible = false;
            Shell?.Remove(this);
            SetActive(false);
            Owner?._owned.Remove(this);
            OnClosed(EventArgs.Empty);
            var dialog = _dialog;
            _dialog = null;
            dialog?.TrySetResult(_dialogResult);
        }
        finally
        {
            _closing = false;
        }
    }

    protected virtual void OnOpened(EventArgs e) => Opened?.Invoke(this, e);

    protected virtual void OnClosing(WindowClosingEventArgs e) => Closing?.Invoke(this, e);

    protected virtual void OnClosed(EventArgs e) => Closed?.Invoke(this, e);
}
