using Avalonia.Media.Immutable;
using Chickxel.Core.Edit;

namespace Chickxel.App;

/// <summary>
/// 브러시 입력 연결의 곡선 칸(<see cref="BrushCurve"/>): 가로 = 입력(왼쪽 0 → 오른쪽 1), 세로 = 값(아래 최소 → 위 최대).
/// 고치는 칸(<see cref="Interactive"/>)은 점을 끌어 옮기고(양 끝 점은 가로 자리 그대로, 가운데 점은 이웃 점 사이에서만), 빈 곳을 두 번 눌러 점을 더하고,
/// 가운데 점을 오른쪽 버튼으로 눌러 뺀다. 끄는 동안은 칸 안에서만 바뀌고, 손을 떼면(또는 점을 빼면) 새 곡선을 <see cref="Changed"/>로 알린다.
/// 보기 칸(설정 줄의 작은 칸)은 누르면 <see cref="Opened"/>를 알린다(크게 열어 고치는 칸을 띄움 — 마우스를 올리면 오른쪽 아래에 확대 아이콘).
/// </summary>
internal sealed class BrushCurveEditor : Control
{
    /// <summary>둘레 여백(점이 잘리지 않게).</summary>
    private const double Pad = 6;

    private static readonly IPen FramePen = new ImmutablePen(AppTheme.BorderBrush, 1);
    private static readonly IPen GridPen = new ImmutablePen(AppTheme.BorderBrush, 1, new ImmutableDashStyle([2, 2], 0));
    private static readonly IPen LinePen = new ImmutablePen(AppTheme.AccentBrush, 1.5);

    private List<(int X, int Y)> _points = [(0, 0), (100, 100)];
    /// <summary>끄는 점(없으면 −1).</summary>
    private int _drag = -1;
    /// <summary>마우스가 올라간 점(없으면 −1 — 고치는 칸).</summary>
    private int _hover = -1;
    /// <summary>끄는 동안 곡선이 바뀌었는지(손을 뗄 때 알림).</summary>
    private bool _dirty;

    public BrushCurveEditor()
    {
        Width = 64;
        Height = 64;
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Hand);
    }

    /// <summary>점을 끌어 고치는 칸인지(끄면 누를 때 <see cref="Opened"/>만 알리는 보기 칸).</summary>
    public bool Interactive { get; init; } = true;

    /// <summary>점 반지름(px) — 점을 잡는 거리는 이것의 두 배쯤.</summary>
    public double PointRadius { get; init; } = 2.5;

    /// <summary>사용자가 곡선을 바꿨다(새 곡선).</summary>
    public event Action<BrushCurve>? Changed;

    /// <summary>보기 칸을 눌렀다(크게 열어 고칠 때).</summary>
    public event Action? Opened;

    /// <summary>보이는 곡선. 점을 끄는 동안 들어온 값은 무시한다(손을 떼면 그 결과가 다시 들어옴).</summary>
    public BrushCurve Curve
    {
        get => BrushCurve.From(_points);
        set
        {
            if (_drag >= 0) return;
            _points = [.. value.Points];
            InvalidateVisual();
        }
    }

    private Rect Area => new Rect(Bounds.Size).Deflate(Pad);

    private Avalonia.Point ToScreen((int X, int Y) p)
    {
        var a = Area;
        return new(a.X + a.Width * p.X / 100.0, a.Bottom - a.Height * p.Y / 100.0);
    }

    private (int X, int Y) ToCurve(Avalonia.Point s)
    {
        var a = Area;
        return ((int)Math.Round(Math.Clamp((s.X - a.X) / a.Width, 0, 1) * 100), (int)Math.Round(Math.Clamp((a.Bottom - s.Y) / a.Height, 0, 1) * 100));
    }

    /// <summary>화면 자리 가까이 있는 점(없으면 −1).</summary>
    private int HitPoint(Avalonia.Point s)
    {
        int best = -1;
        double hit = Math.Max(6, PointRadius * 2.2), bestDistance = hit * hit;
        for (int i = 0; i < _points.Count; i++)
        {
            var p = ToScreen(_points[i]);
            double d = (p.X - s.X) * (p.X - s.X) + (p.Y - s.Y) * (p.Y - s.Y);
            if (d > bestDistance) continue;
            bestDistance = d;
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
        g.DrawRectangle(null, FramePen, a);
        for (int i = 1; i < _points.Count; i++) g.DrawLine(LinePen, ToScreen(_points[i - 1]), ToScreen(_points[i]));
        for (int i = 0; i < _points.Count; i++)
        {
            double r = i == _hover || i == _drag ? PointRadius + 1.5 : PointRadius;
            g.DrawEllipse(i == _drag || i == _hover ? AppTheme.AccentBrush : AppTheme.TextBrush, null, ToScreen(_points[i]), r, r);
        }
        // 보기 칸: 마우스를 올리면 누르면 커진다는 표시
        if (!Interactive && IsPointerOver)
        {
            var box = new Rect(Bounds.Width - 15, Bounds.Height - 15, 13, 13);
            g.FillRectangle(AppTheme.PanelBrush, box, 2);
            VectorIcons.Draw(g, VectorIcon.Maximize2, box.Deflate(2), 9, AppTheme.TextBrush);
        }
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        if (!Interactive) InvalidateVisual();
    }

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
        if (!Interactive)
        {
            if (point.Properties.IsLeftButtonPressed) Opened?.Invoke();
            e.Handled = true;
            return;
        }
        int hit = HitPoint(point.Position);
        if (point.Properties.IsRightButtonPressed)
        {
            // 가운데 점만 뺀다(양 끝은 곡선의 처음과 끝)
            if (hit > 0 && hit < _points.Count - 1)
            {
                _points.RemoveAt(hit);
                InvalidateVisual();
                Changed?.Invoke(BrushCurve.From(_points));
            }
            e.Handled = true;
            return;
        }
        if (!point.Properties.IsLeftButtonPressed) return;
        if (hit < 0 && e.ClickCount >= 2 && _points.Count < BrushCurve.MaxPoints)
        {
            var c = ToCurve(point.Position);
            int at = _points.FindIndex(q => q.X >= c.X);
            if (at > 0 && _points[at].X != c.X)
            {
                _points.Insert(at, c);
                hit = at;
                _dirty = true;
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
        if (!Interactive) return;
        if (_drag < 0)
        {
            int hover = HitPoint(e.GetPosition(this));
            if (hover != _hover)
            {
                _hover = hover;
                Cursor = new Cursor(hover >= 0 ? StandardCursorType.SizeAll : StandardCursorType.Cross);
                InvalidateVisual();
            }
            return;
        }
        var c = ToCurve(e.GetPosition(this));
        // 양 끝 점은 가로 자리 그대로, 가운데 점은 이웃 점 사이(같은 가로 자리가 없게)
        int x = _drag == 0 ? 0
            : _drag == _points.Count - 1 ? 100
            : Math.Clamp(c.X, _points[_drag - 1].X + 1, _points[_drag + 1].X - 1);
        if (_points[_drag] == (x, c.Y)) return;
        _points[_drag] = (x, c.Y);
        _dirty = true;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_drag < 0) return;
        e.Pointer.Capture(null);
        EndDrag();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        EndDrag();
    }

    private void EndDrag()
    {
        if (_drag < 0) return;
        _drag = -1;
        InvalidateVisual();
        if (!_dirty) return;
        _dirty = false;
        Changed?.Invoke(BrushCurve.From(_points));
    }
}
