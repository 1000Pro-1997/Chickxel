using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>
/// VFX 색 그라데이션 편집기(<see cref="VfxGradient"/> — 정지점마다 RGBA): 위 = 체커 위 띠와 그 아래 정지점 표시(누르면 고름, 좌우로 끌면 자리 바꿈,
/// 띠나 표시 줄 빈 곳을 두 번 누르면 그 자리 색으로 정지점 더하기 — 최대 <see cref="VfxGradient.MaxKeys"/>개, 오른쪽 버튼 = 빼기, 2개는 남김),
/// 아래 = 고른 정지점의 색(알파 포함 — 색 칸을 누르면 색 편집기)·자리(%)·빼기 단추. 바뀔 때마다(끄는 동안에도) <see cref="Changed"/>.
/// </summary>
internal sealed class VfxGradientEditor : StackPanel
{
    private readonly Bar _bar;
    private readonly ColorField _color;
    private readonly NumericUpDown _position;
    private readonly Button _remove;
    private bool _loading;

    public VfxGradientEditor()
    {
        Spacing = 2;
        _bar = new Bar(this);
        _color = new ColorField(Color32.White, 84);
        _color.ColorChanged += (_, _) =>
        {
            if (_loading || _bar.Selected < 0) return;
            var keys = _bar.Keys;
            keys[_bar.Selected] = keys[_bar.Selected] with { Color = _color.Color };
            _bar.InvalidateVisual();
            Raise();
        };
        _position = VfxFields.Num(0, 100, 0, 0, 1, v =>
        {
            if (_loading || _bar.Selected < 0) return;
            _bar.MoveSelected(v / 100);
            Raise();
        }, 56, "%");
        _remove = Ui.IconButton(VectorIcon.Trash, UiStrings.Vfx_GradientRemoveTip, (_, _) => RemoveSelected());
        Children.Add(_bar);
        var row = Ui.Row(_color, VfxFields.WithUnit(_position), _remove, Ui.InfoBadge(UiStrings.Vfx_GradientInfo));
        Children.Add(row);
        SyncFields();
    }

    public event Action<VfxGradient>? Changed;

    public VfxGradient Gradient
    {
        get => new() { Keys = [.. _bar.Keys] };
        set
        {
            if (_bar.Dragging) return;
            _bar.Keys = [.. value.Keys];
            if (_bar.Selected >= _bar.Keys.Count) _bar.Selected = 0;
            _bar.InvalidateVisual();
            SyncFields();
        }
    }

    private void Raise() => Changed?.Invoke(Gradient);

    private void RemoveSelected()
    {
        if (_bar.Keys.Count <= 2 || _bar.Selected < 0) return;
        _bar.Keys.RemoveAt(_bar.Selected);
        _bar.Selected = Math.Min(_bar.Selected, _bar.Keys.Count - 1);
        _bar.InvalidateVisual();
        SyncFields();
        Raise();
    }

    private void SyncFields()
    {
        _loading = true;
        try
        {
            bool any = _bar.Selected >= 0 && _bar.Selected < _bar.Keys.Count;
            if (any)
            {
                var k = _bar.Keys[_bar.Selected];
                _color.Color = k.Color;
                VfxFields.SetQuiet(_position, k.T * 100);
            }
            _remove.IsEnabled = any && _bar.Keys.Count > 2;
        }
        finally { _loading = false; }
    }

    /// <summary>띠와 정지점 표시.</summary>
    private sealed class Bar : Control
    {
        private const double Side = 7, BandHeight = 16, MarkerTop = BandHeight + 2, MarkerHeight = 12;
        private static readonly IPen Outline = AppTheme.Pen(AppTheme.BorderColor);
        private static readonly IPen MarkerPen = AppTheme.Pen(Color.FromRgb(200, 200, 205));
        private static readonly IPen SelectedPen = AppTheme.Pen(AppTheme.AccentColor, 2);
        private readonly VfxGradientEditor _owner;

        public Bar(VfxGradientEditor owner)
        {
            _owner = owner;
            Height = MarkerTop + MarkerHeight + 2;
            MinWidth = 200;
            Cursor = new Cursor(StandardCursorType.Hand);
        }

        public List<VfxColorKey> Keys { get; set; } = [new(0, Color32.White), new(1, Color32.White)];
        public int Selected { get; set; }
        public bool Dragging { get; private set; }

        private double Span => Math.Max(1, Bounds.Width - Side * 2);
        private double X(double t) => Side + t * Span;
        private double T(double x) => Math.Clamp((x - Side) / Span, 0, 1);

        /// <summary>고른 정지점을 자리 <paramref name="t"/>로 옮기고 차례를 다시 맞춘다(고른 것은 따라감).</summary>
        public void MoveSelected(double t)
        {
            if (Selected < 0) return;
            var k = Keys[Selected] with { T = Math.Round(Math.Clamp(t, 0, 1), 3) };
            Keys.RemoveAt(Selected);
            int at = Keys.FindIndex(q => q.T > k.T);
            if (at < 0) at = Keys.Count;
            Keys.Insert(at, k);
            Selected = at;
            InvalidateVisual();
        }

        public override void Render(DrawingContext g)
        {
            var band = new Rect(Side, 0, Span, BandHeight);
            AppTheme.DrawChecker(g, band, 4);
            // 띠: 정지점 사이를 곧게 섞는 선형 붓(VfxGradient.Evaluate와 같은 RGBA 직선 보간)
            var brush = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative) };
            foreach (var k in Keys) brush.GradientStops.Add(new Avalonia.Media.GradientStop(Color.FromArgb(k.Color.A, k.Color.R, k.Color.G, k.Color.B), k.T));
            g.FillRectangle(brush, band);
            g.DrawRectangle(null, Outline, band);
            for (int i = 0; i < Keys.Count; i++)
            {
                double x = X(Keys[i].T);
                var box = new Rect(x - 5, MarkerTop, 10, MarkerHeight);
                ImageUtil.DrawSwatch(g, box, Keys[i].Color);
                g.DrawRectangle(null, i == Selected ? SelectedPen : MarkerPen, box);
                g.DrawLine(i == Selected ? SelectedPen : MarkerPen, new Avalonia.Point(x, BandHeight - 3), new Avalonia.Point(x, MarkerTop));
            }
        }

        private int Hit(Avalonia.Point p)
        {
            int best = -1;
            double bestD = 7;
            for (int i = 0; i < Keys.Count; i++)
            {
                double d = Math.Abs(X(Keys[i].T) - p.X);
                if (p.Y < MarkerTop - 4 || d > bestD) continue;
                bestD = d;
                best = i;
            }
            return best;
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            var pt = e.GetCurrentPoint(this);
            int hit = Hit(pt.Position);
            if (pt.Properties.IsRightButtonPressed)
            {
                if (hit >= 0 && Keys.Count > 2)
                {
                    Selected = hit;
                    _owner.RemoveSelected();
                }
                e.Handled = true;
                return;
            }
            if (!pt.Properties.IsLeftButtonPressed) return;
            if (hit < 0 && e.ClickCount >= 2 && Keys.Count < VfxGradient.MaxKeys)
            {
                double t = Math.Round(T(pt.Position.X), 3);
                var c = new VfxGradient { Keys = Keys }.Evaluate(t);
                int at = Keys.FindIndex(q => q.T > t);
                if (at < 0) at = Keys.Count;
                Keys.Insert(at, new VfxColorKey(t, c));
                hit = at;
                _owner.Raise();
            }
            if (hit >= 0)
            {
                Selected = hit;
                Dragging = true;
                e.Pointer.Capture(this);
                _owner.SyncFields();
            }
            InvalidateVisual();
            e.Handled = true;
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (!Dragging) return;
            double t = Math.Round(T(e.GetPosition(this).X), 3);
            if (Keys[Selected].T == t) return;
            MoveSelected(t);
            _owner.SyncFields();
            _owner.Raise();
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            Dragging = false;
            e.Pointer.Capture(null);
        }

        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
        {
            base.OnPointerCaptureLost(e);
            Dragging = false;
        }
    }
}
