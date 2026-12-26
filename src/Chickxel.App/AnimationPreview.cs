using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;
using PreviewLoop = Chickxel.App.PreviewPanel.PreviewLoop;

namespace Chickxel.App;

/// <summary>
/// 애니메이션 탭 미리보기(그리기의 미리보기 칸과 같은 단추 줄: 재생·재생 설정 | FPS | 배율 | 배경): 처음부터 재생 중이고, 재생 줄과 따로 고른 애니메이션을 자기 시계로 돈다.
/// 그림은 무대와 같은 방식(가까운 픽셀·효과, '부드럽게'를 켰으면 키 사이도 이어 그림)으로 그린다.
/// 휠 = 마우스 자리를 중심으로 확대·축소, 끌기(어느 단추로든) = 화면 옮기기 — 그러면 배율 단추가 '수동', 맞춤·배수를 다시 고르면 가운데로 돌아가 그 배율.
/// 제목 줄 나눔 단추(무대 탭 줄 오른쪽 끝 단추와 같음)로 무대 옆 반쪽과 인스펙터 위 칸을 오간다.
/// </summary>
internal sealed class AnimationPreview : DockPanel
{
    private static readonly int[] ScaleSteps = [0, 1, 2, 4];
    /// <summary>배율 값: 0 = 맞춤, 1·2·4 = 배수, <see cref="Manual"/> = 휠·끌기로 정한 보기.</summary>
    private const int Manual = -1;

    private readonly AnimationEditor _ed;
    private readonly View _view;
    private readonly ComboBox _action;
    private readonly Button _play;
    private readonly NumericUpDown _fps;
    private readonly Button _scaleButton;
    private readonly Button _background;
    private readonly Control _body;
    private readonly Border _foldButton;
    private readonly IconView _foldIcon;
    private readonly DispatcherTimer _timer = new();
    private readonly System.Diagnostics.Stopwatch _clock = new();
    private string _actionSignature = "";
    private bool _syncing;

    // 재생 설정(그리기 미리보기와 같은 풍선)
    private PreviewLoop _loopMode = PreviewLoop.Forever;
    private int _loopCount = 3, _loopPauseMs;

    // 보기: 배율과 수동 보기(장면 픽셀 하나의 화면 크기, 칸 가운데에서 장면 원점까지)
    private int _scale;
    private double _manualZoom = 1;
    private Vector _manualPan;
    // 배경(그리기 미리보기와 같은 목록 — 마지막 = 사용자 색)
    private int _backgroundIndex;
    private Color _customColor = Color.FromRgb(40, 60, 90);

    // 그릴 장면(맨 앞 칸 = 지금 장면, 다른 애니메이션 = 그것을 고른 사본 — 장면이 바뀌면 다시 만듦)과 그 길이·맞춤 범위
    private bool _stale = true;
    private AnimScene? _source;
    private int _length = 1;
    private System.Drawing.Rectangle? _fit;
    private double _at;
    private Dictionary<PixelImage, WriteableBitmap> _bitmaps = new(ReferenceEqualityComparer.Instance);

    /// <summary>나눔 단추를 눌렀다(무대 옆 ↔ 인스펙터 위).</summary>
    public event Action? DockRequested;
    /// <summary>접기·펴기가 바뀌었다.</summary>
    public event Action? FoldChanged;

    public AnimationPreview(AnimationEditor ed)
    {
        _ed = ed;
        Background = AppTheme.PanelBrush;
        _view = new View(this);
        _action = new ComboBox { MinWidth = 0, Width = 150, Focusable = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2) }
            .Tip(UiStrings.Anim_PreviewActionTip);
        _action.SelectionChanged += (_, _) =>
        {
            if (_syncing) return;
            Invalidate();
            if (IsPlaying) _clock.Restart();
        };
        _play = Ui.IconButton(VectorIcon.Pause, UiStrings.S_PreviewPanel_PreviewPanel_0F8DBBD3C8, (_, _) => TogglePlay(), 34, 13);
        var playGroup = Ui.WithMenuArrow(_play, UiStrings.Preview_Loop_MenuTip, anchor => PopupMenus.Show(anchor, new Flyout
        {
            Placement = PlacementMode.BottomEdgeAlignedLeft,
            Content = PreviewPanel.LoopSettingsPanel(_loopMode, _loopCount, _loopPauseMs, m => _loopMode = m, c => _loopCount = c, p => _loopPauseMs = p),
        }));
        _fps = Ui.Num(0, 60, 0, 46)
            .Presets([0, 4, 6, 8, 10, 12, 15, 20, 24, 30, 60], [], v => v == 0 ? UiStrings.Anim_PreviewSceneFps : $"{v:0} FPS")
            .Tip(UiStrings.Anim_PreviewFpsTip);
        _fps.ValueChanged += (_, _) => { if (IsPlaying) RestartAt(_at); };
        _scaleButton = new Button
        {
            Width = 52,
            Margin = new Thickness(1, 2, 1, 2),
            Padding = new Thickness(0, 2),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Focusable = false,
        }.Tip(UiStrings.Anim_PreviewScaleTip);
        _scaleButton.Click += (_, _) => SetScale(ScaleSteps[(Array.IndexOf(ScaleSteps, _scale) + 1) % ScaleSteps.Length]);
        _scaleButton.ContextRequested += (_, e) => PopupMenus.Show(_scaleButton, ScaleMenuItems(), e);
        var scaleGroup = Ui.WithMenuArrow(_scaleButton, UiStrings.Preview_ScaleMenuTip, anchor => PopupMenus.Show(anchor, ScaleMenuItems(), PlacementMode.BottomEdgeAlignedRight));
        _background = new Button
        {
            Margin = new Thickness(1, 2, 1, 2),
            Padding = new Thickness(6, 2, 4, 2),
            MinWidth = 0,
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Focusable = false,
        }.Tip(UiStrings.Preview_BackgroundTip);
        _background.Click += (_, _) => SetBackground((_backgroundIndex + 1) % PreviewPanel.Backgrounds.Length, pickCustom: false);
        _background.ContextRequested += (_, e) => PopupMenus.Show(_background, BackgroundMenuItems(), e);
        var backgroundGroup = Ui.WithMenuArrow(_background, UiStrings.Preview_BackgroundMenuTip, anchor => PopupMenus.Show(anchor, BackgroundMenuItems(), PlacementMode.BottomEdgeAlignedRight));
        SetBackground(0, pickCustom: false);
        SetScale(0);

        var fpsLabel = Ui.Label("FPS");
        fpsLabel.VerticalAlignment = VerticalAlignment.Center;
        var bar = new WrapPanel { Orientation = Orientation.Horizontal, Background = AppTheme.PanelBrush, Children = { playGroup, fpsLabel, _fps, scaleGroup, backgroundGroup } };
        // 볼 애니메이션: 그리기 미리보기의 스킨 줄 자리(단추 줄 위)
        var actionRow = new Border
        {
            Background = AppTheme.PanelBrush,
            BorderBrush = AppTheme.BorderBrush,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 1), Children = { _action } },
        };
        DockPanel.SetDock(bar, Dock.Bottom);
        DockPanel.SetDock(actionRow, Dock.Bottom);
        _body = new DockPanel { Children = { bar, actionRow, _view } };

        var header = Ui.Header(UiStrings.S_PreviewPanel_PreviewPanel_015AD8431D);
        var title = (Control)header.Child!;
        header.Child = null;
        var dock = PreviewPanel.HeaderIconButton(VectorIcon.Columns2, UiStrings.Anim_PreviewDockTip, () => DockRequested?.Invoke());
        _foldButton = PreviewPanel.HeaderIconButton(VectorIcon.ChevronUp, UiStrings.Preview_CollapseTip, () => Folded = !Folded);
        _foldIcon = (IconView)_foldButton.Child!;
        DockPanel.SetDock(_foldButton, Dock.Right);
        DockPanel.SetDock(dock, Dock.Right);
        header.Child = new DockPanel { Children = { _foldButton, dock, title } };
        DockPanel.SetDock(header, Dock.Top);
        Children.Add(header);
        Children.Add(_body);

        _timer.Tick += (_, _) => Tick();
        _clock.Start();
        AttachedToVisualTree += (_, _) => _timer.Start();
        DetachedFromVisualTree += (_, _) => _timer.Stop();
    }

    /// <summary>접었는지(제목 줄만 보임).</summary>
    public bool Folded
    {
        get => !_body.IsVisible;
        set
        {
            if (value == Folded) return;
            _body.IsVisible = !value;
            _foldIcon.Icon = value ? VectorIcon.ChevronDown : VectorIcon.ChevronUp;
            ToolTip.SetTip(_foldButton, value ? UiStrings.Preview_ExpandTip : UiStrings.Preview_CollapseTip);
            FoldChanged?.Invoke();
        }
    }

    /// <summary>무대 옆에 있을 때는 접기 단추를 숨긴다(접으면 반쪽이 비므로).</summary>
    public bool FoldButtonVisible { set => _foldButton.IsVisible = value; }

    /// <summary>장면이 바뀌었다(고친 것·실행 취소·탭 바꾸기·애니메이션 목록): 다음 틱에 다시 만든다(멈춰 있으면 바로 다시 그림).</summary>
    public void Invalidate()
    {
        _stale = true;
        SyncActions();
        if (!IsPlaying) Dispatcher.UIThread.Post(Tick, DispatcherPriority.Background);
    }

    /// <summary>애니메이션 목록을 장면에 맞춘다(맨 앞 = 재생 줄에서 고른 것을 따라감, 고른 것은 이름으로 지킴).</summary>
    private void SyncActions()
    {
        var names = _ed.Scene.Actions.Select(AnimationEditor.ActionName).ToList();
        var signature = string.Join("\n", names);
        if (signature == _actionSignature && _action.SelectedIndex >= 0) return;
        var chosen = _action.SelectedIndex > 0 ? _action.SelectedItem as string : null;
        _actionSignature = signature;
        _syncing = true;
        try
        {
            _action.ItemsSource = new[] { UiStrings.Anim_PreviewCurrent }.Concat(names).ToList();
            int at = chosen is null ? -1 : names.IndexOf(chosen);
            _action.SelectedIndex = at < 0 ? 0 : at + 1;
        }
        finally
        {
            _syncing = false;
        }
    }

    // ───────────── 재생 ─────────────

    private int Fps => _fps.NumValue() is var v and > 0 ? (int)v : Math.Max(1, _ed.Scene.Fps);

    private bool IsPlaying => _clock.IsRunning;

    private void TogglePlay()
    {
        if (IsPlaying)
        {
            _clock.Stop();
            ((IconView)_play.Content!).Icon = VectorIcon.Play;
            return;
        }
        // 멈춘 자리에서 이어서(한 번만·횟수를 다 돌아 멈췄으면 처음부터)
        RestartAt(_at >= _length - 1 ? 0 : _at);
        ((IconView)_play.Content!).Icon = VectorIcon.Pause;
    }

    /// <summary>시계를 <paramref name="frame"/>에서 시작하게 맞춘다.</summary>
    private void RestartAt(double frame)
    {
        _clock.Restart();
        _startFrame = frame;
    }

    private double _startFrame;

    /// <summary>
    /// 재생 한 걸음: 한 바퀴 = 길이 ÷ FPS초 + 끝에서 쉬기. 한 번만·정한 횟수를 다 돌면 마지막 프레임에서 멈춘다.
    /// '부드럽게'면 소수 시점(화면 새로 고침 빠르기), 아니면 프레임마다.
    /// </summary>
    private void Tick()
    {
        bool smooth = App.Settings.AnimSmoothPlayback;
        _timer.Interval = TimeSpan.FromSeconds(smooth ? 1.0 / 60 : 1.0 / Fps);
        // 보이지 않을 때(다른 작업 화면·접음)는 그리지 않는다
        if (!IsEffectivelyVisible || Folded || _view.Bounds.Width <= 0) return;
        if (_stale) Rebuild();
        if (_source is null) return;
        if (IsPlaying)
        {
            double cycle = _length + _loopPauseMs / 1000.0 * Fps;
            double played = _startFrame + _clock.Elapsed.TotalSeconds * Fps;
            int loops = (int)(played / cycle);
            int limit = _loopMode switch { PreviewLoop.Once => 1, PreviewLoop.Count => _loopCount, _ => int.MaxValue };
            if (loops >= limit)
            {
                _at = _length - 1;
                TogglePlay();
            }
            else
            {
                double at = played - loops * cycle;
                _at = at >= _length - 1 && _loopMode != PreviewLoop.Forever || at >= _length ? Math.Min(at, _length - 1) : at;
                if (!smooth) _at = Math.Floor(_at);
            }
        }
        _at = Math.Clamp(_at, 0, _length - 1);
        _view.InvalidateVisual();
    }

    /// <summary>그릴 장면(맨 앞 칸이나 재생 줄에서 고른 애니메이션이면 지금 장면, 아니면 그 애니메이션을 고른 사본)과 길이·맞춤 범위를 새로 정한다.</summary>
    private void Rebuild()
    {
        _stale = false;
        var scene = _ed.Scene;
        int index = _action.SelectedIndex - 1;
        _source = index < 0 || index >= scene.Actions.Count || index == scene.ActiveAction ? scene : scene.WithAction(index);
        _length = Math.Max(1, _source.Length);
        _fit = _source.Objects.Count == 0 ? null : AnimRenderer.ContentBounds(_source, snap: true);
        _view.InvalidateVisual();
    }

    // ───────────── 보기(배율·수동) ─────────────

    private List<Control> ScaleMenuItems()
    {
        var items = new List<Control>(ScaleSteps.Length);
        foreach (int scale in ScaleSteps)
        {
            var item = new MenuItem
            {
                Header = new TextBlock { Text = PreviewPanel.ScaleLabel(scale), HorizontalAlignment = HorizontalAlignment.Left },
                ToggleType = MenuItemToggleType.Radio,
                IsChecked = scale == _scale,
            };
            item.Click += (_, _) => SetScale(scale);
            items.Add(item);
        }
        return items;
    }

    /// <summary>배율을 정한다(맞춤·배수면 그림 가운데로 돌아감, 수동이면 지금 보기 그대로).</summary>
    private void SetScale(int scale)
    {
        _scale = scale;
        _scaleButton.Content = scale == Manual ? UiStrings.Preview_ScaleManual : PreviewPanel.ScaleLabel(scale);
        _view.InvalidateVisual();
    }

    /// <summary>칸에 쓸 카메라(장면 픽셀 하나의 화면 크기, 장면 원점의 화면 자리): 수동이면 휠·끌기로 정한 대로, 아니면 그림 범위 가운데에 맞춤·배수.</summary>
    private (double Zoom, Avalonia.Point Origin) Camera(Avalonia.Size size)
    {
        if (_scale == Manual) return (_manualZoom, new Avalonia.Point(size.Width / 2 + _manualPan.X, size.Height / 2 + _manualPan.Y));
        var r = _fit ?? new System.Drawing.Rectangle(0, 0, 1, 1);
        double zoom = _scale > 0 ? _scale
            : Math.Clamp(Math.Min((size.Width - 16) / Math.Max(1, r.Width), (size.Height - 16) / Math.Max(1, r.Height)), 0.05, 64);
        // 맞춤이 2배 이상이면 정수배로(픽셀이 고르게), 아니면 칸에 꼭 맞게
        if (_scale == 0 && zoom >= 2) zoom = Math.Floor(zoom);
        return (zoom, new Avalonia.Point(size.Width / 2 - (r.X + r.Width / 2.0) * zoom, size.Height / 2 - (r.Y + r.Height / 2.0) * zoom));
    }

    /// <summary>지금 보기를 수동으로 바꾼다(휠·끌기 시작) — 보이던 그대로에서.</summary>
    private void ToManual(Avalonia.Size size)
    {
        if (_scale == Manual) return;
        var (zoom, origin) = Camera(size);
        _manualZoom = zoom;
        _manualPan = new Vector(origin.X - size.Width / 2, origin.Y - size.Height / 2);
        SetScale(Manual);
    }

    /// <summary>휠: 마우스 자리가 그대로 있게 확대·축소.</summary>
    private void ZoomAt(Avalonia.Point p, double delta, Avalonia.Size size)
    {
        ToManual(size);
        double next = ImageUtil.ZoomWheelStep(_manualZoom, delta > 0, 64);
        var center = new Avalonia.Point(size.Width / 2, size.Height / 2);
        // 화면 점 p가 가리키는 장면 점을 그대로 두기
        double sx = (p.X - center.X - _manualPan.X) / _manualZoom, sy = (p.Y - center.Y - _manualPan.Y) / _manualZoom;
        _manualZoom = next;
        _manualPan = new Vector(p.X - center.X - sx * next, p.Y - center.Y - sy * next);
        _view.InvalidateVisual();
    }

    private void PanBy(Vector delta, Avalonia.Size size)
    {
        ToManual(size);
        _manualPan += delta;
        _view.InvalidateVisual();
    }

    // ───────────── 배경 ─────────────

    private void SetBackground(int i, bool pickCustom)
    {
        int last = PreviewPanel.Backgrounds.Length - 1;
        if (i == last && pickCustom && Ui.PickColor(this, _customColor.ToColor32()) is { } picked) _customColor = picked.ToColor();
        _backgroundIndex = i;
        _background.Content = PreviewPanel.Swatch(PreviewPanel.BackgroundAt(i, _customColor));
        _view.InvalidateVisual();
    }

    private List<Control> BackgroundMenuItems()
    {
        var items = new List<Control>(PreviewPanel.Backgrounds.Length);
        for (int i = 0; i < PreviewPanel.Backgrounds.Length; i++)
        {
            int index = i;
            var item = new MenuItem { Header = PreviewPanel.SwatchRow(PreviewPanel.BackgroundAt(i, _customColor)), ToggleType = MenuItemToggleType.Radio, IsChecked = i == _backgroundIndex };
            item.Click += (_, _) => SetBackground(index, pickCustom: true);
            items.Add(item);
        }
        return items;
    }

    /// <summary>그림 칸: 배경(체커·색), 무대와 같은 그림, 왼쪽 아래 프레임 번호. 휠 = 확대·축소, 끌기 = 옮기기.</summary>
    private sealed class View : Control
    {
        private readonly AnimationPreview _owner;
        private Avalonia.Point? _drag;

        public View(AnimationPreview owner)
        {
            _owner = owner;
            ClipToBounds = true;
            Cursor = new Cursor(StandardCursorType.SizeAll);
        }

        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            base.OnPointerWheelChanged(e);
            if (e.Delta.Y == 0) return;
            _owner.ZoomAt(e.GetPosition(this), e.Delta.Y, Bounds.Size);
            e.Handled = true;
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            // 왼쪽·오른쪽·가운데 어느 단추로 끌어도 옮긴다
            var props = e.GetCurrentPoint(this).Properties;
            if (!props.IsLeftButtonPressed && !props.IsRightButtonPressed && !props.IsMiddleButtonPressed) return;
            _drag = e.GetPosition(this);
            e.Pointer.Capture(this);
            e.Handled = true;
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (_drag is not { } from) return;
            var p = e.GetPosition(this);
            if (p == from) return;
            _owner.PanBy(p - from, Bounds.Size);
            _drag = p;
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            if (_drag is null) return;
            _drag = null;
            e.Pointer.Capture(null);
        }

        public override void Render(DrawingContext g)
        {
            var size = Bounds.Size;
            if (size.Width <= 0 || size.Height <= 0) return;
            var area = new Rect(size);
            if (PreviewPanel.BackgroundAt(_owner._backgroundIndex, _owner._customColor).Color is { } color) g.FillRectangle(new SolidColorBrush(color), area);
            else AppTheme.DrawChecker(g, area, 8);
            if (_owner._source is not { } source)
            {
                var empty = AppTheme.Text(UiStrings.Anim_PreviewEmpty, AppTheme.DimTextBrush);
                g.DrawText(empty, new Avalonia.Point((size.Width - empty.Width) / 2, (size.Height - empty.Height) / 2));
                return;
            }
            var (zoom, origin) = _owner.Camera(size);
            // 이번에 그린 그림의 비트맵만 남긴다(효과 그림은 그릴 때마다 새로 생김)
            var used = new Dictionary<PixelImage, WriteableBitmap>(ReferenceEqualityComparer.Instance);
            WriteableBitmap BitmapOf(PixelImage image)
            {
                if (!used.TryGetValue(image, out var bmp) && !_owner._bitmaps.Remove(image, out bmp)) bmp = ImageUtil.ToBitmap(image);
                return used[image] = bmp;
            }
            // 배경 그림(무대 옵션 막대 '배경 그림'을 켰으면): 무대와 같은 자리·크기·불투명도로 — 남은 자리는 고른 배경색
            var s = App.Settings;
            if (s.AnimBackdropShown && _owner._ed.Backdrop is { } backdrop)
            {
                double w = backdrop.Width * s.AnimBackdropScale * zoom, h = backdrop.Height * s.AnimBackdropScale * zoom;
                double cx = origin.X + s.AnimBackdropX * zoom, cy = origin.Y + s.AnimBackdropY * zoom;
                using (g.PushOpacity(Math.Clamp(s.AnimBackdropOpacity, 0, 100) / 100.0))
                using (ImageUtil.Pixelated(g))
                    g.DrawImage(BitmapOf(backdrop), new Rect(0, 0, backdrop.Width, backdrop.Height), new Rect(cx - w / 2, cy - h / 2, w, h));
            }
            var quads = AnimRenderer.Layout(source, _owner._at, new AnimView(zoom, origin.X, origin.Y), look: VfxLookPicker.Current);
            AnimationStage.DrawQuads(g, quads, BitmapOf);
            foreach (var bmp in _owner._bitmaps.Values) bmp.Dispose();
            _owner._bitmaps = used;
            var info = AppTheme.Text($"{(int)_owner._at + 1}/{_owner._length} · {_owner.Fps} FPS", AppTheme.TextBrush, 11);
            g.FillRectangle(new SolidColorBrush(Color.FromArgb(150, 20, 20, 22)), new Rect(4, size.Height - info.Height - 6, info.Width + 8, info.Height + 2));
            g.DrawText(info, new Avalonia.Point(8, size.Height - info.Height - 5));
        }
    }
}
