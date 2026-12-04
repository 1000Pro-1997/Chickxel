using Chickxel.Core.Edit;
using Vector = Avalonia.Vector;

namespace Chickxel.App;

// 변형 모드(셀·레이어 전체 변형)의 크기 손잡이: 애니메이션 무대의 크기 도구와 같은 공용 손잡이(Gizmo — X 빨강·Y 초록 막대 끝 네모, 가운데 네모)를
// 회전 중심에 그린다. 막대는 상자를 따라 돈다. X·Y 네모를 끌면 그 축만, 가운데 네모를 끌면(오른쪽·위 = 크게) 고르게 — 모두 회전 중심을 제자리에 둔다.
// 네모를 막대 길이만큼 밖으로 끌면 2배. Shift = 가로세로 함께(축 네모), Alt+가운데 네모 끌기 = 회전 중심 옮기기, 가운데 네모 두 번 누르기 = 회전 중심 되돌리기.
public sealed partial class PixelCanvas
{
    /// <summary>잡은 크기 손잡이(끄는 동안)와 마우스가 올라간 손잡이(노랗게).</summary>
    private GizmoHandle _tfGizmoHandle, _tfGizmoHover;
    private Point _tfGizmoStartScreen;
    private (double X, double Y) _tfGizmoPivot;

    /// <summary>크기 손잡이의 자리(화면 — 회전 중심)와 X·Y 막대 방향(상자를 따라 돎, Y = 위).</summary>
    private (Avalonia.Point Center, Vector[] Dirs) TransformGizmoFrame(TransformParams p)
    {
        var (px, py) = _ctx.TransformPivot;
        var (sin, cos) = p.SinCos();
        return (ImageToScreen(px, py), [new Vector(cos, sin), new Vector(sin, -cos)]);
    }

    /// <summary>화면 자리의 크기 손잡이(변형 중이 아니면 None).</summary>
    private GizmoHandle TransformGizmoAt(Point screen)
    {
        if (!_ctx.IsTransforming || _ctx.TransformBox is null) return GizmoHandle.None;
        var (c, dirs) = TransformGizmoFrame(_ctx.TransformParams);
        return Gizmo.HitAxes(new Avalonia.Point(screen.X, screen.Y), c, dirs);
    }

    /// <summary>마우스가 올라간 크기 손잡이를 바꾸고(노랗게) 손잡이 위면 그 커서(아니면 null).</summary>
    private Cursor? TransformGizmoCursor(Point screen)
    {
        var hover = _drag == DragMode.TransformGizmo ? _tfGizmoHandle : TransformGizmoAt(screen);
        if (hover != _tfGizmoHover)
        {
            _tfGizmoHover = hover;
            InvalidateVisual();
        }
        return Gizmo.CursorFor(hover);
    }

    /// <summary>크기 손잡이를 눌렀으면 끌기를 시작한다(Alt+가운데 = 회전 중심 옮기기, 가운데 두 번 = 회전 중심 되돌리기).</summary>
    private bool BeginTransformGizmo(Point screen, int clickCount)
    {
        var handle = TransformGizmoAt(screen);
        if (handle == GizmoHandle.None) return false;
        if (handle == GizmoHandle.Center && clickCount >= 2)
        {
            _ctx.ResetTransformPivot();
            Message?.Invoke(this, Localization.UiStrings.S_PixelCanvas_BeginTransformDrag_CDA1CFC252);
            return false;
        }
        if (handle == GizmoHandle.Center && (_mods & KeyModifiers.Alt) != 0)
        {
            _altUsed = true;
            _drag = DragMode.TransformPivot;
            return true;
        }
        _tfGizmoHandle = _tfGizmoHover = handle;
        _tfGizmoStartScreen = screen;
        _tfGizmoPivot = _ctx.TransformPivot;
        _drag = DragMode.TransformGizmo;
        return true;
    }

    /// <summary>
    /// 크기 손잡이 끌기: 축 네모는 그 막대 방향으로 끈 만큼(막대 길이 = 1배 더), 가운데 네모는 오른쪽·위로 끈 만큼 고르게. 회전 중심을 제자리에 두고 크기는 정수 픽셀로 맞춘다.
    /// </summary>
    private void DragTransformGizmo(Point screen)
    {
        if (_ctx.TransformBox is not { } box) return;
        var p0 = _tfStart;
        var (_, dirs) = TransformGizmoFrame(p0);
        var d = new Vector(screen.X - _tfGizmoStartScreen.X, screen.Y - _tfGizmoStartScreen.Y);
        double kx = 1, ky = 1;
        bool shift = (_mods & KeyModifiers.Shift) != 0;
        switch (_tfGizmoHandle)
        {
            case GizmoHandle.AxisX:
                kx = 1 + (d.X * dirs[0].X + d.Y * dirs[0].Y) / Gizmo.Arm;
                if (shift) ky = Math.Abs(kx);
                break;
            case GizmoHandle.AxisY:
                ky = 1 + (d.X * dirs[1].X + d.Y * dirs[1].Y) / Gizmo.Arm;
                if (shift) kx = Math.Abs(ky);
                break;
            default:
                kx = ky = Math.Max(0.01, 1 + (d.X - d.Y) / Gizmo.Arm);
                break;
        }
        var src = box.Bounds;
        static double Snap(double s, int size)
        {
            double px = Math.Max(1, Math.Round(Math.Abs(s) * size));
            return (s < 0 ? -px : px) / size;
        }
        double sx = Snap(p0.ScaleX * kx, src.Width), sy = Snap(p0.ScaleY * ky, src.Height);
        // 회전 중심에서 상자 가운데까지(상자 축 기준)를 같은 배율로 늘려 회전 중심을 제자리에 둔다
        var (px0, py0) = _tfGizmoPivot;
        var (sin, cos) = p0.SinCos();
        double vx = p0.CenterX - px0, vy = p0.CenterY - py0;
        double lx = (vx * cos + vy * sin) * sx / p0.ScaleX, ly = (-vx * sin + vy * cos) * sy / p0.ScaleY;
        _ctx.SetTransformParams(p0 with
        {
            ScaleX = sx,
            ScaleY = sy,
            CenterX = px0 + lx * cos - ly * sin,
            CenterY = py0 + lx * sin + ly * cos,
        });
    }

    private void DrawTransformGizmo(DrawingContext g, TransformParams p)
    {
        var (c, dirs) = TransformGizmoFrame(p);
        Gizmo.DrawAxes(g, c, dirs, _drag == DragMode.TransformGizmo ? _tfGizmoHandle : _tfGizmoHover, GizmoTip.Square);
    }
}
