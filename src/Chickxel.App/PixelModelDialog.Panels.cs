using Chickxel.App.Localization;

namespace Chickxel.App;

// 픽셀로 3D 만들기의 칸 다루기: 도구 막대 맨 위의 왼쪽 칸·팔레트 칸 접기 단추, 캔버스 상자를 따로 뜬 창으로 떼기.
public sealed partial class PixelModelDialog
{
    private ToggleButton _foldLeft = null!, _foldPalette = null!;
    /// <summary>캔버스 상자(제목 줄 오른쪽의 떼기 단추로 그 내용을 따로 뜬 창으로 옮김).</summary>
    private GroupBox _canvasesGroup = null!;
    private StackPanel _canvasesGroupStack = null!;
    private Control _canvasesBody = null!;
    /// <summary>캔버스 상자 내용을 담아 따로 뜬 창(없으면 왼쪽 칸에 있음).</summary>
    private Window? _canvasesWindow;
    /// <summary>캔버스 창을 다시 띄울 자리(숨겼다가 다시 띄우거나 주인 창이 바뀌어 새로 만들 때).</summary>
    private PixelPoint? _canvasesWindowPosition;
    private Avalonia.Size? _canvasesWindowSize;

    /// <summary>도구 막대 맨 위: 왼쪽 칸(캔버스·크기·다듬기·외곽선)과 팔레트 칸을 접었다 펴는 단추(켜짐 = 펴져 있음).</summary>
    private Control BuildFoldButtons()
    {
        ToggleButton Button(VectorIcon icon, string tip, Action onClick)
        {
            var b = new ToggleButton
            {
                Content = new IconView(icon) { Width = ToolIconSize, Height = ToolIconSize },
                Padding = new Thickness(2),
                Margin = new Thickness(1),
                MinWidth = 0,
                MinHeight = 0,
                HorizontalAlignment = HorizontalAlignment.Center,
                Focusable = false,
            }.Tip(tip);
            b.Click += (_, _) => onClick();
            return b;
        }
        _foldLeft = Button(VectorIcon.PanelLeft, UiStrings.PixelModel_FoldLeftTip, () =>
        {
            _layout.SetLeftShown(!_layout.LeftShown, animate: true);
            SyncFoldButtons();
        });
        _foldPalette = Button(VectorIcon.Palette, UiStrings.PixelModel_FoldPaletteTip, () =>
        {
            _layout.SetPaletteShown(!_layout.PaletteShown, animate: true);
            SyncFoldButtons();
        });
        // 도구 칸과 띄어 둔다(그리기 화면의 파일·효과 단추처럼)
        _foldPalette.Margin = new Thickness(1, 1, 1, 6);
        return new StackPanel { Orientation = Orientation.Vertical, Spacing = 1, Children = { _foldLeft, _foldPalette } };
    }

    private void SyncFoldButtons()
    {
        _foldLeft.IsChecked = _layout.LeftShown;
        _foldPalette.IsChecked = _layout.PaletteShown;
    }

    /// <summary>캔버스 상자: 제목 줄 오른쪽에 따로 뜬 창으로 떼는 단추.</summary>
    private GroupBox BuildCanvasesGroup(Control body)
    {
        _canvasesBody = body;
        _canvasesGroup = Ui.Group(UiStrings.PixelModel_Canvases, body);
        _canvasesGroupStack = (StackPanel)_canvasesGroup.Child!;
        var title = _canvasesGroupStack.Children[0];
        _canvasesGroupStack.Children.RemoveAt(0);
        var popOut = Ui.IconButton(VectorIcon.ExternalLink, UiStrings.PixelModel_CanvasesPopOutTip, (_, _) => PopOutCanvases(), size: 12);
        popOut.Padding = new Thickness(3, 1);
        popOut.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(popOut, Dock.Right);
        _canvasesGroupStack.Children.Insert(0, new DockPanel { Children = { popOut, title } });
        return _canvasesGroup;
    }

    /// <summary>
    /// 캔버스 상자 내용을 따로 뜬 작은 창으로 옮긴다(왼쪽 칸의 상자는 숨김). 창은 이 도구를 띄운 창(탭 안이면 본 창)에 딸려 늘 그 위에 뜨고,
    /// 다른 작업 화면 탭으로 가면 숨었다가 돌아오면 다시 뜬다. 창을 닫으면 내용이 왼쪽 칸 상자로 돌아온다.
    /// </summary>
    private void PopOutCanvases()
    {
        if (_canvasesWindow is { } open)
        {
            open.Activate();
            return;
        }
        _canvasesGroupStack.Children.Remove(_canvasesBody);
        _canvasesGroup.IsVisible = false;
        var frame = new Border { Padding = new Thickness(8), Child = _canvasesBody };
        var size = _canvasesWindowSize ?? new Avalonia.Size(300, 420);
        var window = new Window
        {
            Title = UiStrings.PixelModel_Canvases,
            Width = size.Width,
            Height = size.Height,
            MinWidth = 220,
            MinHeight = 160,
            ShowInTaskbar = false,
            Background = AppTheme.PanelBrush,
            WindowStartupLocation = _canvasesWindowPosition is null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.Manual,
            Content = new ScrollViewer { Content = frame, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
        };
        if (_canvasesWindowPosition is { } at) window.Position = at;
        window.Closing += (_, _) => RememberCanvasesWindow(window);
        window.Closed += (_, _) =>
        {
            if (!ReferenceEquals(_canvasesWindow, window)) return;
            _canvasesWindow = null;
            frame.Child = null;
            _canvasesGroupStack.Children.Add(_canvasesBody);
            _canvasesGroup.IsVisible = true;
        };
        _canvasesWindow = window;
        SyncCanvasesWindow();
    }

    private void RememberCanvasesWindow(Window window)
    {
        if (!window.IsVisible) return;
        _canvasesWindowPosition = window.Position;
        _canvasesWindowSize = window.ClientSize;
    }

    /// <summary>
    /// 캔버스 창을 이 도구가 보일 때만 띄운다. 이 도구가 탭에 들어가거나 창으로 떼어져 주인 창이 바뀌면(딸린 창의 주인은 바꿀 수 없음)
    /// 같은 자리에 새로 띄운다.
    /// </summary>
    private void SyncCanvasesWindow()
    {
        if (_canvasesWindow is not { } window) return;
        var owner = HostWindow;
        if (window.Owner is { } current && !ReferenceEquals(current, owner))
        {
            window.Close();
            PopOutCanvases();
            return;
        }
        if (IsOnScreen)
        {
            if (window.IsVisible) return;
            if (window.Owner is not null && _canvasesWindowPosition is { } at) window.Position = at;
            window.Show(owner);
        }
        else if (window.IsVisible)
        {
            RememberCanvasesWindow(window);
            window.Hide();
        }
    }
}
