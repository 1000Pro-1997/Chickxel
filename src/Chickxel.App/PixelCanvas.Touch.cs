namespace Chickxel.App;

/// <summary>
/// 캔버스 터치 제스처(태블릿·터치 화면): 두 손가락으로 화면 이동·확대(벌리기/오므리기), 두 손가락 톡 = 실행취소.
/// 한 손가락은 마우스 왼쪽 단추처럼 그린다. 펜을 한 번이라도 쓰면 그 뒤로 손가락은 그리지 않고 화면만 옮긴다(손바닥이 그리지 않게).
/// 그리는 중에 두 번째 손가락이 닿으면 그리던 획을 버리고 제스처로 넘어간다.
/// </summary>
public sealed partial class PixelCanvas
{
    /// <summary>두 손가락 톡(실행취소).</summary>
    public event EventHandler? UndoGesture;

    /// <summary>한 단계 확대·축소에 필요한 손가락 사이 거리 비율(로그).</summary>
    private static readonly double PinchStep = Math.Log(1.25);

    /// <summary>톡으로 칠 최대 시간(ms)과 움직임(DIP).</summary>
    private const long TapMilliseconds = 300;
    private const double TapSlop = 12;

    private readonly Dictionary<int, (Avalonia.Point Start, Avalonia.Point Now)> _touches = new();
    /// <summary>제스처 중(손가락을 모두 뗄 때까지 손가락 입력은 그리기로 가지 않음).</summary>
    private bool _touchGesture;
    private bool _touchMoved, _penSeen;
    private int _touchMax;
    private long _touchDownAt;
    private double _pinchAccum;
    private (Avalonia.Point Center, double Distance)? _pinch;

    /// <summary>누름: 제스처로 처리했으면 true(그리기로 넘기지 않음).</summary>
    private bool TouchPressed(PointerPressedEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Pen) _penSeen = true;
        if (e.Pointer.Type != PointerType.Touch) return false;
        var p = e.GetPosition(this);
        _touches[e.Pointer.Id] = (p, p);
        if (_touches.Count == 1)
        {
            _touchDownAt = Environment.TickCount64;
            _touchMoved = false;
            _touchMax = 1;
            _touchGesture = _penSeen;
        }
        else
        {
            _touchMax = Math.Max(_touchMax, _touches.Count);
            // 두 번째 손가락: 그리던 것을 버리고 제스처로(버릴 수 없는 끌기 — 옮기기·변형 등 — 중이면 그 끌기를 이어 간다)
            if (!_touchGesture && _drag != DragMode.None && !CancelDragForGesture()) return false;
            _touchGesture = true;
            _pinch = Pinch();
            _pinchAccum = 0;
        }
        if (!_touchGesture) return false;
        e.Pointer.Capture(this);
        e.Handled = true;
        return true;
    }

    private bool TouchMoved(PointerEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Touch || !_touches.TryGetValue(e.Pointer.Id, out var t)) return false;
        var now = e.GetPosition(this);
        var last = t.Now;
        _touches[e.Pointer.Id] = (t.Start, now);
        if (Distance(t.Start, now) > TapSlop) _touchMoved = true;
        if (!_touchGesture) return false;
        e.Handled = true;
        if (_touches.Count == 1)
        {
            // 펜을 쓰는 사람의 한 손가락 = 화면 옮기기
            _offset.Offset((int)Math.Round(now.X - last.X), (int)Math.Round(now.Y - last.Y));
            InvalidateVisual();
            return true;
        }
        if (_pinch is not { } before) return true;
        var after = Pinch();
        _offset.Offset((int)Math.Round(after.Center.X - before.Center.X), (int)Math.Round(after.Center.Y - before.Center.Y));
        if (before.Distance > 0 && after.Distance > 0) _pinchAccum += Math.Log(after.Distance / before.Distance);
        var anchor = ToInt(after.Center);
        while (_pinchAccum >= PinchStep)
        {
            _pinchAccum -= PinchStep;
            ZoomStep(1, anchor);
        }
        while (_pinchAccum <= -PinchStep)
        {
            _pinchAccum += PinchStep;
            ZoomStep(-1, anchor);
        }
        _pinch = after;
        InvalidateVisual();
        return true;
    }

    private bool TouchReleased(PointerEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Touch || !_touches.Remove(e.Pointer.Id)) return false;
        bool gesture = _touchGesture;
        if (_touches.Count == 0)
        {
            if (gesture && _touchMax == 2 && !_touchMoved && Environment.TickCount64 - _touchDownAt <= TapMilliseconds)
                UndoGesture?.Invoke(this, EventArgs.Empty);
            _touchGesture = false;
            _pinch = null;
            e.Pointer.Capture(null);
        }
        else _pinch = _touches.Count >= 2 ? Pinch() : null;
        if (gesture) e.Handled = true;
        return gesture;
    }

    /// <summary>두 손가락의 가운데와 거리(손가락이 둘보다 많으면 앞의 둘).</summary>
    private (Avalonia.Point Center, double Distance) Pinch()
    {
        var points = _touches.Values.Take(2).Select(t => t.Now).ToArray();
        if (points.Length < 2) return (points.Length == 1 ? points[0] : default, 0);
        return (new Avalonia.Point((points[0].X + points[1].X) / 2, (points[0].Y + points[1].Y) / 2), Distance(points[0], points[1]));
    }

    private static double Distance(Avalonia.Point a, Avalonia.Point b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>제스처로 넘어가며 지금 끌기를 버린다. 버릴 수 없는 끌기면 false(그대로 둠).</summary>
    private bool CancelDragForGesture()
    {
        switch (_drag)
        {
            case DragMode.Model3D:
                CancelModelDrag();
                break;
            case DragMode.Tile:
                CancelTileDrag();
                break;
            case DragMode.Shape or DragMode.Stroke or DragMode.Gradient or DragMode.CurvePen or DragMode.CurvePenHandle:
                if (!CancelCurvePenDrag()) CancelPixelStroke();
                break;
            case DragMode.Box or DragMode.Pan:
                _drag = DragMode.None;
                break;
            default:
                return false;
        }
        InvalidateVisual();
        return true;
    }
}
