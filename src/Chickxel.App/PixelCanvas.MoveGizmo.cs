using Vector = Avalonia.Vector;

namespace Chickxel.App;

// 이동 도구 손잡이: 3D 옮기기·애니메이션 무대와 같은 공용 손잡이(Gizmo — X 빨강 → 오른쪽, Y 초록 → 위, 가운데 네모)를 옮길 것의 자리
// (선택 영역이면 그 가운데, 아니면 피벗 — 끄는 동안 함께 움직임)에 그린다. X·Y 화살표를 잡고 끌면 그 축으로만, 가운데 네모·다른 곳은 마음대로,
// 손잡이 없이 Shift = 많이 움직인 축으로만. 그림·선택 영역·글자·그룹 옮기기 모두 같다.
public sealed partial class PixelCanvas
{
    /// <summary>캔버스 손잡이 X·Y축 화면 방향(Y = 위).</summary>
    private static readonly Vector[] MoveGizmoDirs = [new(1, 0), new(0, -1)];

    /// <summary>이번 끌기를 이동 도구로 시작했는지(그때만 축 손잡이·Shift로 한 축에 묶음)와 잡은 손잡이.</summary>
    private bool _moveGizmoDrag;
    private GizmoHandle _moveHandle;
    /// <summary>마우스가 올라간 이동 손잡이(노랗게).</summary>
    private GizmoHandle _moveHover;

    /// <summary>이동 손잡이를 보이는 화면인지(이동 도구, 변형·캔버스 크기·타일맵·3D 화면이 아님).</summary>
    private bool ShowsMoveGizmo
        => _ctx.HasProject && _ctx.Tool == ToolKind.Move && !_ctx.IsTransforming && !_ctx.IsCanvasResizing && !_ctx.IsTilemapSelected && !_ctx.IsModelSelected;

    /// <summary>이동 손잡이 자리(화면): 선택 영역이면 그 가운데, 아니면 지금 대상의 피벗(끄는 중이면 옮긴 만큼). 안 보이면 null.</summary>
    private Avalonia.Point? MoveGizmoCenter()
    {
        if (!ShowsMoveGizmo) return null;
        if (_ctx.Selection.HasSelection)
        {
            var b = _ctx.Selection.Bounds;
            return ImageToScreen(b.X + b.Width / 2.0, b.Y + b.Height / 2.0);
        }
        var at = _ctx.PivotPixel;
        var origin = ShownOrigin;
        double x = at.X - origin.X, y = at.Y - origin.Y;
        if (_moveGizmoDrag)
        {
            if (_drag is DragMode.MoveLayer or DragMode.MoveText)
            {
                x += _lastPx.X - _startPx.X;
                y += _lastPx.Y - _startPx.Y;
            }
            else if (_drag == DragMode.Arrange)
            {
                x += _arrangeOffset.X - _arrangeStart.X;
                y += _arrangeOffset.Y - _arrangeStart.Y;
            }
        }
        return ImageToScreen(x, y);
    }

    /// <summary>이동 도구로 누름: 누른 손잡이를 기억한다(끄는 동안 축에 묶음).</summary>
    private void BeginMoveGizmo(Point screen)
    {
        _moveGizmoDrag = true;
        _moveHandle = MoveGizmoCenter() is { } c ? Gizmo.HitAxes(new Avalonia.Point(screen.X, screen.Y), c, MoveGizmoDirs) : GizmoHandle.None;
        _moveHover = _moveHandle;
    }

    /// <summary>이동 도구로 끄는 중이면 마우스 픽셀 자리를 잡은 축(또는 Shift = 많이 움직인 축)으로 묶는다.</summary>
    private Point ConstrainMovePx(Point px)
    {
        if (!_moveGizmoDrag || _drag is not (DragMode.MoveLayer or DragMode.MoveSelection or DragMode.MoveText or DragMode.Arrange)) return px;
        // 픽셀 y는 아래, 손잡이 Y는 위 — 화면 방향으로 바꿔 묶는다(그림 픽셀 = 화면 방향)
        var d = new Vector(px.X - _startPx.X, px.Y - _startPx.Y);
        var (delta, _) = Gizmo.Constrain(d, _moveHandle, (_mods & KeyModifiers.Shift) != 0, MoveGizmoDirs);
        return new Point(_startPx.X + (int)Math.Round(delta.X), _startPx.Y + (int)Math.Round(delta.Y));
    }

    /// <summary>마우스가 올라간 이동 손잡이를 바꾸고(노랗게) 손잡이 위면 손잡이 커서.</summary>
    private void UpdateMoveHover(Point screen)
    {
        var hover = MoveGizmoCenter() is { } c ? Gizmo.HitAxes(new Avalonia.Point(screen.X, screen.Y), c, MoveGizmoDirs) : GizmoHandle.None;
        if (Gizmo.CursorFor(hover) is { } cursor) Cursor = cursor;
        if (hover == _moveHover) return;
        _moveHover = hover;
        InvalidateVisual();
    }

    private void DrawMoveGizmo(DrawingContext g)
    {
        if (MoveGizmoCenter() is not { } c) return;
        Gizmo.DrawAxes(g, c, MoveGizmoDirs, _moveGizmoDrag && _drag != DragMode.None ? _moveHandle : _moveHover, GizmoTip.Arrow);
    }
}
