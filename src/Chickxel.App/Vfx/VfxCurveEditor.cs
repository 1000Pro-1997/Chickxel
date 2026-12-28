using Avalonia.Media.Immutable;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>
/// 수명에 따른 값 곡선 칸(<see cref="VfxCurve"/> — 크기 배율): 가로 = 수명(왼쪽 0 → 오른쪽 1), 세로 = 값(아래 0 → 위 <see cref="Top"/>).
/// 점을 끌어 옮기고(양 끝 점은 가로 자리 그대로, 가운데 점은 이웃 점 사이), 빈 곳을 두 번 눌러 점을 더하고(최대 <see cref="VfxCurve.MaxKeys"/>),
/// 가운데 점을 오른쪽 버튼으로 눌러 뺀다. 끄는 동안에도 바뀔 때마다 <see cref="Changed"/>(미리보기가 바로 따라옴).
/// </summary>
internal sealed class VfxCurveEditor : Control
{
    private const double Pad = 8;
    private static readonly IPen FramePen = new ImmutablePen(AppTheme.BorderBrush, 1);
    private static readonly IPen GridPen = new ImmutablePen(AppTheme.BorderBrush, 1, new ImmutableDashStyle([2, 2], 0));
    private static readonly IPen OnePen = new ImmutablePen(AppTheme.DimTextBrush, 1, new ImmutableDashStyle([3, 3], 0));
    private static readonly IPen LinePen = new ImmutablePen(AppTheme.AccentBrush, 1.5);

    private List<VfxKey> _keys = [new(0, 1), new(1, 1)];
    private double _top = 2;
    private int _drag = -1, _hover = -1;

    public VfxCurveEditor()
    {
        Height = 96;
        MinWidth = 180;
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Cross);
    }

    /// <summary>사용자가 곡선을 바꿨다(끄는 동안에도).</summary>
    public event Action<VfxCurve>? Changed;

    /// <summary>세로 칸 맨 위 값(맨 아래는 0).</summary>
    public double Top
    {
        get => _top;
        set
        {
            _top = Math.Max(0.1, value);
            for (int i = 0; i < _keys.Count; i++) _keys[i] = _keys[i] with { V = Math.Min(_keys[i].V, _top) };
            InvalidateVisual();
        }
    }

    /// <summary>보이는 곡선(끄는 중에 들어온 값은 무시).</summary>
    public VfxCurve Curve
    {
        get => new() { Keys = [.. _keys] };
        set
        {
            if (_drag >= 0) return;
            _keys = [.. value.Keys];
            InvalidateVisual();
        }
    }

    /// <summary>곡선에 맞는 위 값: 가장 큰 값을 덮는 1·2·4·8·16 중 가장 작은 것.</summary>
    public static double TopFor(VfxCurve curve)
    {
        double max = curve.Keys.Count == 0 ? 1 : curve.Keys.Max(k => k.V);
        foreach (var t in new double[] { 1, 2, 4, 8 })
            if (max <= t) return t;
        return 16;
    }

    private Rect Area => new Rect(Bounds.Size).Deflate(Pad);

    private Avalonia.Point ToScreen(VfxKey k)
    {
        var a = Area;
        return new(a.X + a.Width * k.T, a.Bottom - a.Height * k.V / _top);
    }

    private VfxKey ToKey(Avalonia.Point s)
    {
        var a = Area;
        double t = Math.Clamp((s.X - a.X) / a.Width, 0, 1), v = Math.Clamp((a.Bottom - s.Y) / a.Height, 0, 1) * _top;
        return new(Math.Round(t, 3), Math.Round(v, 2));
    }

    private int Hit(Avalonia.Point s)
    {
        int best = -1;
        double bestD = 49;
        for (int i = 0; i < _keys.Count; i++)
        {
            var p = ToScreen(_keys[i]);
            double d = (p.X - s.X) * (p.X - s.X) + (p.Y - s.Y) * (p.Y - s.Y);
            if (d > bestD) continue;
            bestD = d;
            best = i;
        }
        return best;
    }

    public override void Render(DrawingContext g)
    {
        var a = Area;
        g.FillRectangle(AppTheme.InputBrush, new Rect(Bounds.Size), 3);
        for (int i = 1; i < 4; i++)
        {
            double x = a.X + a.Width * i / 4, y = a.Y + a.Height * i / 4;
            g.DrawLine(GridPen, new Avalonia.Point(x, a.Y), new Avalonia.Point(x, a.Bottom));
            g.DrawLine(GridPen, new Avalonia.Point(a.X, y), new Avalonia.Point(a.Right, y));
        }
        // 값 1(처음 크기 그대로) 줄
        if (_top > 1)
        {
            double y1 = a.Bottom - a.Height / _top;
            g.DrawLine(OnePen, new Avalonia.Point(a.X, y1), new Avalonia.Point(a.Right, y1));
        }
        g.DrawRectangle(null, FramePen, a);
        AppTheme.DrawText(g, Num(_top), new Avalonia.Point(a.X + 2, a.Y + 1), AppTheme.DimTextBrush, AppTheme.SmallFontSize);
        AppTheme.DrawText(g, "0", new Avalonia.Point(a.X + 2, a.Bottom - 14), AppTheme.DimTextBrush, AppTheme.SmallFontSize);
        for (int i = 1; i < _keys.Count; i++) g.DrawLine(LinePen, ToScreen(_keys[i - 1]), ToScreen(_keys[i]));
        for (int i = 0; i < _keys.Count; i++)
        {
            bool hot = i == _hover || i == _drag;
            double r = hot ? 4.5 : 3;
            g.DrawEllipse(hot ? AppTheme.AccentBrush : AppTheme.TextBrush, null, ToScreen(_keys[i]), r, r);
        }
        if (_drag >= 0 || _hover >= 0)
        {
            var k = _keys[_drag >= 0 ? _drag : _hover];
            AppTheme.DrawText(g, $"{k.T * 100:0}% → {Num(k.V)}", new Avalonia.Point(a.Right - 74, a.Y + 1), AppTheme.TextBrush, AppTheme.SmallFontSize);
        }
    }

    private static string Num(double v) => v.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture);

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hover = -1;
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        int hit = Hit(point.Position);
        if (point.Properties.IsRightButtonPressed)
        {
            if (hit > 0 && hit < _keys.Count - 1)
            {
                _keys.RemoveAt(hit);
                _hover = -1;
                InvalidateVisual();
                Changed?.Invoke(Curve);
            }
            e.Handled = true;
            return;
        }
        if (!point.Properties.IsLeftButtonPressed) return;
        if (hit < 0 && e.ClickCount >= 2 && _keys.Count < VfxCurve.MaxKeys)
        {
            var k = ToKey(point.Position);
            int at = _keys.FindIndex(q => q.T >= k.T);
            if (at > 0 && _keys[at].T != k.T)
            {
                _keys.Insert(at, k);
                hit = at;
                Changed?.Invoke(Curve);
            }
        }
        if (hit >= 0)
        {
            _drag = hit;
            e.Pointer.Capture(this);
            InvalidateVisual();
        }
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_drag < 0)
        {
            int hover = Hit(e.GetPosition(this));
            if (hover == _hover) return;
            _hover = hover;
            Cursor = new Cursor(hover >= 0 ? StandardCursorType.SizeAll : StandardCursorType.Cross);
            InvalidateVisual();
            return;
        }
        var k = ToKey(e.GetPosition(this));
        double t = _drag == 0 ? 0
            : _drag == _keys.Count - 1 ? 1
            : Math.Clamp(k.T, _keys[_drag - 1].T + 0.001, _keys[_drag + 1].T - 0.001);
        var next = new VfxKey(t, k.V);
        if (_keys[_drag] == next) return;
        _keys[_drag] = next;
        InvalidateVisual();
        Changed?.Invoke(Curve);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_drag < 0) return;
        e.Pointer.Capture(null);
        _drag = -1;
        InvalidateVisual();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _drag = -1;
        InvalidateVisual();
    }
}
