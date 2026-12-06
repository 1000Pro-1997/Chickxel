using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 애니메이션 탭 미리보기(그리기의 미리보기 칸처럼 접을 수 있음): 늘 재생 — 재생 줄과 따로 고른 애니메이션을 자기 FPS로 되풀이한다.
/// 그림은 '그림으로 만들기'와 같게(그림이 닿는 범위, 내보내기 배율·가장자리 부드럽게) 그리고, 장면이 바뀌면 다시 그린다(프레임마다 보일 때 한 번).
/// 제목 줄 나눔 단추(무대 탭 줄 오른쪽 끝 단추와 같음)로 무대 옆 반쪽과 인스펙터 위 칸을 오간다.
/// </summary>
internal sealed class AnimationPreview : DockPanel
{
    /// <summary>미리보기 한 프레임의 긴 변 상한(내보내기 배율이 커도 미리보기는 이만큼까지만 키워 그림).</summary>
    private const int MaxSide = 1024;

    private readonly AnimationEditor _ed;
    private readonly View _view;
    private readonly ComboBox _action;
    private readonly NumericUpDown _fps;
    private readonly ComboBox _zoom;
    private readonly CheckBox _sceneBack;
    private readonly Control _body;
    private readonly Border _foldButton;
    private readonly IconView _foldIcon;
    private readonly DispatcherTimer _timer = new();
    private string _actionSignature = "";
    private bool _syncing;

    // 그린 프레임: 장면이 바뀌면(Invalidate) 다음 틱에 비우고 다시 그린다.
    private bool _stale = true;
    private AnimScene? _source;
    private System.Drawing.Rectangle _bounds;
    private int _scale = 1, _length = 1, _frame;
    private WriteableBitmap?[] _frames = [];

    /// <summary>나눔 단추를 눌렀다(무대 옆 ↔ 인스펙터 위).</summary>
    public event Action? DockRequested;
    /// <summary>접기·펴기가 바뀌었다.</summary>
    public event Action? FoldChanged;

    public AnimationPreview(AnimationEditor ed)
    {
        _ed = ed;
        Background = AppTheme.PanelBrush;
        _view = new View(this);
        _action = new ComboBox { MinWidth = 0, Width = 130, Focusable = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2) }
            .Tip(UiStrings.Anim_PreviewActionTip);
        _action.SelectionChanged += (_, _) =>
        {
            if (_syncing) return;
            _frame = 0;
            Invalidate();
        };
        _fps = Ui.Num(0, 60, 0, 46)
            .Presets([0, 4, 6, 8, 10, 12, 15, 20, 24, 30, 60], [], v => v == 0 ? UiStrings.Anim_PreviewSceneFps : $"{v:0} FPS")
            .Tip(UiStrings.Anim_PreviewFpsTip);
        _fps.ValueChanged += (_, _) => UpdateTimer();
        _zoom = Ui.Combo(64, UiStrings.Model_Fit, "1×", "2×", "4×", "8×").Tip(UiStrings.S_PreviewPanel_PreviewPanel_6984708585);
        _zoom.SelectedIndex = 0;
        _zoom.SelectionChanged += (_, _) => _view.InvalidateVisual();
        _sceneBack = Ui.Check(UiStrings.Anim_PreviewSceneBack, false).Tip(UiStrings.Anim_PreviewSceneBackTip);
        _sceneBack.IsCheckedChanged += (_, _) => _view.InvalidateVisual();
        var fpsLabel = Ui.Label("FPS");
        fpsLabel.VerticalAlignment = VerticalAlignment.Center;
        var bar = new WrapPanel { Orientation = Orientation.Horizontal, Background = AppTheme.PanelBrush, Children = { _action, fpsLabel, _fps, _zoom, _sceneBack } };
        _body = new DockPanel { Children = { bar, _view } };
        DockPanel.SetDock(bar, Dock.Bottom);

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
        UpdateTimer();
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

    /// <summary>장면이 바뀌었다(고친 것·실행 취소·탭 바꾸기·애니메이션 목록): 다음 틱에 다시 그린다.</summary>
    public void Invalidate()
    {
        _stale = true;
        SyncActions();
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

    private int Fps => _fps.NumValue() is var v and > 0 ? (int)v : Math.Max(1, _ed.Scene.Fps);

    private void UpdateTimer() => _timer.Interval = TimeSpan.FromMilliseconds(1000.0 / Fps);

    private void Tick()
    {
        UpdateTimer();
        // 보이지 않을 때(다른 작업 화면·접음)는 그리지 않는다
        if (!IsEffectivelyVisible || Folded || _view.Bounds.Width <= 0) return;
        if (_stale) Rebuild();
        if (_source is null) return;
        _frame = (_frame + 1) % _length;
        _view.InvalidateVisual();
    }

    /// <summary>그릴 장면(맨 앞 칸이나 재생 줄에서 고른 애니메이션이면 지금 장면, 아니면 그 애니메이션을 고른 사본)과 범위·배율을 새로 정하고 그린 프레임을 비운다.</summary>
    private void Rebuild()
    {
        _stale = false;
        var scene = _ed.Scene;
        int index = _action.SelectedIndex - 1;
        _source = index < 0 || index >= scene.Actions.Count || index == scene.ActiveAction ? scene : scene.WithAction(index);
        if (_source.Objects.Count == 0 || AnimRenderer.ContentBounds(_source, snap: true) is not { } bounds)
        {
            _source = null;
            _frames = [];
            _view.InvalidateVisual();
            return;
        }
        _bounds = bounds;
        _scale = Math.Max(1, Math.Min(_source.ExportScale, MaxSide / Math.Max(1, Math.Max(bounds.Width, bounds.Height))));
        _length = Math.Max(1, _source.Length);
        _frame %= _length;
        _frames = new WriteableBitmap?[_length];
    }

    /// <summary>지금 프레임 그림(처음 보일 때 그림).</summary>
    private WriteableBitmap? Current()
    {
        if (_source is null || _frame >= _frames.Length) return null;
        if (_frames[_frame] is { } done) return done;
        var image = new PixelImage(_bounds.Width * _scale, _bounds.Height * _scale);
        AnimRenderer.Render(_source, _frame, image, AnimView.Of(_bounds, _scale), _source.ExportSmooth ? 3 : 1, snap: true);
        return _frames[_frame] = ImageUtil.ToBitmap(image);
    }

    /// <summary>그림 칸: 배경(체커 또는 장면 배경색), 가운데에 맞춤·정수배로 그림, 왼쪽 아래 프레임 번호.</summary>
    private sealed class View(AnimationPreview owner) : Control
    {
        public override void Render(DrawingContext g)
        {
            var area = new Rect(Bounds.Size);
            if (area.Width <= 0 || area.Height <= 0) return;
            var back = owner._ed.Scene.Background;
            if (owner._sceneBack.On() && back.A > 0) g.FillRectangle(new SolidColorBrush(Color.FromArgb(back.A, back.R, back.G, back.B)), area);
            else AppTheme.DrawChecker(g, area, 8);
            if (owner.Current() is not { } bmp)
            {
                var empty = AppTheme.Text(UiStrings.Anim_PreviewEmpty, AppTheme.DimTextBrush);
                g.DrawText(empty, new Avalonia.Point((area.Width - empty.Width) / 2, (area.Height - empty.Height) / 2));
                return;
            }
            double w = bmp.PixelSize.Width, h = bmp.PixelSize.Height;
            double zoom = owner._zoom.SelectedIndex switch
            {
                1 => 1, 2 => 2, 3 => 4, 4 => 8,
                // 맞춤: 2배 이상 들어가면 정수배(픽셀이 고르게), 아니면 칸에 꼭 맞게
                _ => Math.Min((area.Width - 8) / w, (area.Height - 8) / h) is var fit && fit >= 2 ? Math.Floor(fit) : Math.Max(0.05, fit),
            };
            var dest = new Rect((area.Width - w * zoom) / 2, (area.Height - h * zoom) / 2, w * zoom, h * zoom);
            using (g.PushClip(area))
            using (g.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = zoom >= 1 ? BitmapInterpolationMode.None : BitmapInterpolationMode.HighQuality }))
                g.DrawImage(bmp, new Rect(0, 0, w, h), dest);
            var info = AppTheme.Text($"{owner._frame + 1}/{owner._length} · {owner.Fps} FPS", AppTheme.TextBrush, 11);
            g.FillRectangle(new SolidColorBrush(Color.FromArgb(150, 20, 20, 22)), new Rect(4, area.Height - info.Height - 6, info.Width + 8, info.Height + 2));
            g.DrawText(info, new Avalonia.Point(8, area.Height - info.Height - 5));
        }
    }
}
