using System.Numerics;
using Vector = Avalonia.Vector;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>애니메이션 무대 도구(유니티 W·E·R처럼): 옮기기·돌리기·크기, 그리고 피벗 옮기기(그림은 제자리).</summary>
internal enum AnimTool { Move, Rotate, Scale, Pivot }

/// <summary>
/// 애니메이션 무대: 지금 프레임의 장면을 화면 크기로 그린다(<see cref="AnimRenderer"/> — 내보내기와 같은 그리기, 픽셀은 가까운 픽셀로 돌고 움직임).
/// 무대(출력 범위) 밖은 어둡게 덮고, 고른 오브젝트는 테두리·피벗과 지금 도구의 손잡이(옮기기 화살표·돌리기 원·크기 손잡이). 고르기는 계층 목록에서만 —
/// 무대에서 끌면 고른 오브젝트에 지금 도구를 쓰고 지금 프레임에 키가 생긴다(<see cref="AnimObject.Set"/>). 손잡이(X·Y 화살표·크기 손잡이)를 잡으면 그 축만,
/// Shift = 옮기기는 한 축·돌리기는 15°·크기는 가로세로 같이. 가운데 단추·Space+끌기 = 화면 옮기기, 휠 = 확대·축소.
/// </summary>
internal sealed class AnimationStage : Control
{
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.FromArgb(22, 255, 255, 255)), 1);
    private static readonly IPen GridMajorPen = new Pen(new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)), 1);
    private static readonly IPen AxisXPen = new Pen(new SolidColorBrush(Color.FromArgb(110, 232, 80, 80)), 1);
    private static readonly IPen AxisYPen = new Pen(new SolidColorBrush(Color.FromArgb(110, 110, 200, 90)), 1);
    private static readonly IPen ChildPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 86, 156, 214)), 1);
    private static readonly IPen SelectPen = new Pen(AppTheme.AccentBrush, 1.5);
    private static readonly IPen PivotPen = new Pen(Brushes.White, 1.5);
    private static readonly IBrush XBrush = new SolidColorBrush(Color.FromRgb(232, 80, 80));
    private static readonly IBrush YBrush = new SolidColorBrush(Color.FromRgb(110, 200, 90));
    private static readonly IPen XPen = new Pen(XBrush, 2.5), YPen = new Pen(YBrush, 2.5);
    private static readonly IPen RingPen = new Pen(new SolidColorBrush(Color.FromRgb(90, 150, 235)), 2);
    /// <summary>손잡이 길이(DIP)·돌리기 원 반지름·손잡이를 잡는 거리.</summary>
    private const double Arm = 56, Ring = 48, Grab = 7;

    private readonly AnimationEditor _ed;
    private PixelImage? _buffer;
    private WriteableBitmap? _bitmap;
    /// <summary>그림 픽셀 하나가 화면 몇 DIP인지(0 = 아직 맞추지 않음).</summary>
    private double _zoom;
    /// <summary>무대 가운데가 화면 가운데에서 떨어진 정도(DIP).</summary>
    private Vector _pan;
    private List<AnimQuad> _quads = [];
    /// <summary>끌어 놓기 미리보기를 그리는 버퍼(미리보기가 있는 동안만).</summary>
    private PixelImage? _dropBuffer;
    private WriteableBitmap? _dropBitmap;
    private IReadOnlyList<AnimObject>? _dropPreview;

    /// <summary>잡은 축(None = 둘 다·크기면 가로세로 같이).</summary>
    private enum Axis { None, X, Y }
    private bool _panning, _editing, _moved;
    private Axis _axis;
    private Avalonia.Point _press;
    private Vector _panStart;
    private float _startX, _startY, _startRot, _startScaleX, _startScaleY;
    private Vector3 _pivotApplied;
    private Matrix4x4 _toParent = Matrix4x4.Identity;
    private double _perspectiveScale = 1;

    public AnimationStage(AnimationEditor editor)
    {
        _ed = editor;
        Focusable = true;
        ClipToBounds = true;
    }

    /// <summary>
    /// 끌어 놓을 오브젝트(장면에는 아직 없음 — 놓으면 이 모습 그대로 들어감): 장면 위에 반투명으로 그리고 테두리를 두른다. null이면 지운다.
    /// </summary>
    public IReadOnlyList<AnimObject>? DropPreview
    {
        get => _dropPreview;
        set
        {
            _dropPreview = value;
            if (value is null)
            {
                _dropBuffer = null;
                _dropBitmap?.Dispose();
                _dropBitmap = null;
            }
            InvalidateVisual();
        }
    }

    /// <summary>지금 프레임에 보이는 그림이 화면에 꽉 차게(둘레 여백). 그림이 없으면 원점을 가운데에 4배로.</summary>
    public void Fit()
    {
        _zoom = 0;
        InvalidateVisual();
    }

    private void FitNow()
    {
        var quads = AnimRenderer.Layout(_ed.Scene, _ed.Frame, new AnimView(1, 0, 0));
        if (quads.Count == 0)
        {
            _zoom = 4;
            _pan = default;
            return;
        }
        double l = quads.Min(q => q.Corners.Min(c => c.X)), t = quads.Min(q => q.Corners.Min(c => c.Y));
        double r = quads.Max(q => q.Corners.Max(c => c.X)), b = quads.Max(q => q.Corners.Max(c => c.Y));
        _zoom = Math.Clamp(Math.Min((Bounds.Width - 80) / Math.Max(1, r - l), (Bounds.Height - 80) / Math.Max(1, b - t)), 0.05, 64);
        _pan = new Vector(-(l + r) / 2 * _zoom, -(t + b) / 2 * _zoom);
    }

    private AnimView View(double scaling) => new(_zoom * scaling, (Bounds.Width / 2 + _pan.X) * scaling, (Bounds.Height / 2 + _pan.Y) * scaling);

    public override void Render(DrawingContext g)
    {
        var scene = _ed.Scene;
        if (Bounds.Width < 2 || Bounds.Height < 2) return;
        if (_zoom <= 0) FitNow();
        // 캔버스 없음: 끝없는 바닥(배경색이 있으면 그 색) + 격자 + 원점 축
        g.FillRectangle(scene.Background.A > 0 ? new SolidColorBrush(scene.Background.ToColor()) : AppTheme.BackBrush, new Rect(Bounds.Size));
        DrawGrid(g);

        // 장면(배경은 위에서 칠했으므로 투명으로 그림) — 화면 실제 픽셀 크기로
        double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        int pw = Math.Max(1, (int)Math.Ceiling(Bounds.Width * scaling)), ph = Math.Max(1, (int)Math.Ceiling(Bounds.Height * scaling));
        if (_buffer is null || _buffer.Width != pw || _buffer.Height != ph)
        {
            _buffer = new PixelImage(pw, ph);
            _bitmap?.Dispose();
            _bitmap = ImageUtil.NewBitmap(pw, ph);
        }
        var background = scene.Background;
        scene.Background = Color32.Transparent;
        try { AnimRenderer.Render(scene, _ed.Frame, _buffer, View(scaling)); }
        finally { scene.Background = background; }
        ImageUtil.CopyToBitmap(_buffer, _bitmap!);
        g.DrawImage(_bitmap!, new Rect(0, 0, pw, ph), new Rect(0, 0, pw / scaling, ph / scaling));
        DrawDropPreview(g, scene, scaling, pw, ph);

        // 고른 오브젝트: 테두리(자손은 옅게 — 그룹을 고르면 묶인 그림이 보이게)와 지금 도구의 손잡이
        _quads = AnimRenderer.Layout(scene, _ed.Frame, View(1));
        if (_ed.Selected is { } sel)
        {
            foreach (var quad in _quads)
            {
                if (quad.Object == sel) DrawQuad(g, quad, SelectPen);
                else if (IsDescendant(scene, quad.Object, sel)) DrawQuad(g, quad, ChildPen);
            }
            if (PivotScreen(sel) is { } p) DrawGizmo(g, p);
        }
        if (scene.Objects.Count == 0)
            AppTheme.DrawText(g, UiStrings.Anim_StageEmpty, new Avalonia.Point(12, 10), AppTheme.DimTextBrush, 12);
        else AppTheme.DrawText(g, UiStrings.Anim_StageHint, new Avalonia.Point(8, Bounds.Height - 20), AppTheme.DimTextBrush, 11);
    }

    /// <summary>끌어 놓기 미리보기: 미리보기 오브젝트만 든 장면(지금 장면의 카메라 그대로)을 반투명으로 그리고 테두리를 두른다.</summary>
    private void DrawDropPreview(DrawingContext g, AnimScene scene, double scaling, int pw, int ph)
    {
        if (_dropPreview is not { Count: > 0 } preview) return;
        var ghost = new AnimScene { Fps = scene.Fps, Perspective = scene.Perspective, CameraDistance = scene.CameraDistance, Objects = [.. preview] };
        if (_dropBuffer is null || _dropBuffer.Width != pw || _dropBuffer.Height != ph)
        {
            _dropBuffer = new PixelImage(pw, ph);
            _dropBitmap?.Dispose();
            _dropBitmap = ImageUtil.NewBitmap(pw, ph);
        }
        AnimRenderer.Render(ghost, _ed.Frame, _dropBuffer, View(scaling));
        ImageUtil.CopyToBitmap(_dropBuffer, _dropBitmap!);
        using (g.PushOpacity(0.6))
            g.DrawImage(_dropBitmap!, new Rect(0, 0, pw, ph), new Rect(0, 0, pw / scaling, ph / scaling));
        foreach (var quad in AnimRenderer.Layout(ghost, _ed.Frame, View(1))) DrawQuad(g, quad, SelectPen);
    }

    private static bool IsDescendant(AnimScene scene, AnimObject o, AnimObject ancestor)
    {
        int guard = 0;
        for (var p = scene.Find(o.ParentId); p is not null && guard++ < 64; p = scene.Find(p.ParentId))
            if (p == ancestor) return true;
        return false;
    }

    private static void DrawQuad(DrawingContext g, AnimQuad quad, IPen pen)
    {
        var c = quad.Corners;
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Avalonia.Point(c[0].X, c[0].Y), false);
            for (int i = 1; i < 4; i++) ctx.LineTo(new Avalonia.Point(c[i].X, c[i].Y));
            ctx.EndFigure(true);
        }
        g.DrawGeometry(null, pen, geo);
    }

    /// <summary>격자(그림 픽셀 8·64칸 — 확대에 따라 촘촘한 줄은 감춤)와 원점을 지나는 X(빨강)·Y(초록) 축.</summary>
    private void DrawGrid(DrawingContext g)
    {
        double w = Bounds.Width, h = Bounds.Height, ox = w / 2 + _pan.X, oy = h / 2 + _pan.Y;
        foreach (var (step, pen) in new[] { (8.0, GridPen), (64.0, GridMajorPen) })
        {
            double s = step * _zoom;
            if (s < 6) continue;
            for (double x = ox - Math.Ceiling(ox / s) * s; x <= w; x += s) g.DrawLine(pen, new Avalonia.Point(x, 0), new Avalonia.Point(x, h));
            for (double y = oy - Math.Ceiling(oy / s) * s; y <= h; y += s) g.DrawLine(pen, new Avalonia.Point(0, y), new Avalonia.Point(w, y));
        }
        g.DrawLine(AxisXPen, new Avalonia.Point(0, oy), new Avalonia.Point(w, oy));
        g.DrawLine(AxisYPen, new Avalonia.Point(ox, 0), new Avalonia.Point(ox, h));
    }

    /// <summary>화면 점의 장면 좌표(z = 0 평면 — 원근이어도 z = 0이면 그대로).</summary>
    public Vector ScenePoint(Avalonia.Point p)
    {
        if (_zoom <= 0) return default;
        return new Vector((p.X - Bounds.Width / 2 - _pan.X) / _zoom, (p.Y - Bounds.Height / 2 - _pan.Y) / _zoom);
    }

    /// <summary>오브젝트 피벗의 화면 자리(카메라 뒤면 null).</summary>
    private Avalonia.Point? PivotScreen(AnimObject o)
    {
        var scene = _ed.Scene;
        var world = scene.WorldMatrix(o, _ed.Frame);
        var p = Vector3.Transform(new Vector3(o.PivotX, o.PivotY, 0), world);
        return AnimRenderer.Project(scene, View(1), p, out var s) ? new Avalonia.Point(s.X, s.Y) : null;
    }

    /// <summary>지금 도구의 손잡이를 피벗 자리에 그린다.</summary>
    private void DrawGizmo(DrawingContext g, Avalonia.Point p)
    {
        switch (_ed.Tool)
        {
            case AnimTool.Move:
                g.DrawLine(XPen, p, p + new Vector(Arm, 0));
                g.DrawGeometry(XBrush, null, Triangle(p + new Vector(Arm + 8, 0), new Vector(1, 0)));
                g.DrawLine(YPen, p, p + new Vector(0, -Arm));
                g.DrawGeometry(YBrush, null, Triangle(p + new Vector(0, -Arm - 8), new Vector(0, -1)));
                g.FillRectangle(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), new Rect(p.X, p.Y - 16, 16, 16));
                break;
            case AnimTool.Rotate:
                g.DrawEllipse(null, RingPen, p, Ring, Ring);
                break;
            case AnimTool.Scale:
                g.DrawLine(XPen, p, p + new Vector(Arm, 0));
                g.FillRectangle(XBrush, new Rect(p.X + Arm - 4, p.Y - 5, 10, 10));
                g.DrawLine(YPen, p, p + new Vector(0, -Arm));
                g.FillRectangle(YBrush, new Rect(p.X - 5, p.Y - Arm - 4, 10, 10));
                g.FillRectangle(Brushes.White, new Rect(p.X - 5, p.Y - 5, 10, 10));
                return;
        }
        g.DrawEllipse(null, PivotPen, p, 4, 4);
        g.DrawLine(PivotPen, p - new Vector(7, 0), p + new Vector(7, 0));
        g.DrawLine(PivotPen, p - new Vector(0, 7), p + new Vector(0, 7));
    }

    private static StreamGeometry Triangle(Avalonia.Point tip, Vector dir)
    {
        var side = new Vector(-dir.Y, dir.X) * 6;
        var back = tip - dir * 12;
        var geo = new StreamGeometry();
        using var ctx = geo.Open();
        ctx.BeginFigure(tip, true);
        ctx.LineTo(back + side);
        ctx.LineTo(back - side);
        ctx.EndFigure(true);
        return geo;
    }

    /// <summary>누른 점이 잡은 손잡이 축(옮기기·크기 도구의 X·Y 화살표, 아니면 None).</summary>
    private Axis AxisAt(Avalonia.Point pivot, Avalonia.Point at)
    {
        if (_ed.Tool is not (AnimTool.Move or AnimTool.Scale)) return Axis.None;
        var d = at - pivot;
        if (d.X > Grab && d.X < Arm + 16 && Math.Abs(d.Y) <= Grab) return Axis.X;
        if (-d.Y > Grab && -d.Y < Arm + 16 && Math.Abs(d.X) <= Grab) return Axis.Y;
        return Axis.None;
    }

    // ───────────── 마우스 ─────────────

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var point = e.GetCurrentPoint(this);
        _press = point.Position;
        _moved = false;
        if (point.Properties.IsMiddleButtonPressed || point.Properties.IsLeftButtonPressed && KeyState.IsDown(Key.Space))
        {
            _panning = true;
            _panStart = _pan;
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }
        // 고르기는 계층 목록에서만: 무대에서는 고른 오브젝트에 지금 도구를 쓴다
        if (!point.Properties.IsLeftButtonPressed || _ed.Selected is not { } o || PivotScreen(o) is not { } pivot) return;
        var scene = _ed.Scene;
        int frame = _ed.Frame;
        _axis = AxisAt(pivot, _press);
        _startX = o.Evaluate(AnimProperty.PositionX, frame);
        _startY = o.Evaluate(AnimProperty.PositionY, frame);
        _startRot = o.Evaluate(AnimProperty.RotationZ, frame);
        _startScaleX = o.Evaluate(AnimProperty.ScaleX, frame);
        _startScaleY = o.Evaluate(AnimProperty.ScaleY, frame);
        _pivotApplied = default;
        // 화면에서 옮긴 만큼 → 부모 공간(부모의 회전·크기를 되돌림), 원근이면 그 깊이의 축척으로 나눔
        _toParent = Matrix4x4.Identity;
        if (scene.Find(o.ParentId) is { } parent && Matrix4x4.Invert(Matrix4x4.CreateTranslation(parent.PivotX, parent.PivotY, 0) * scene.WorldMatrix(parent, frame), out var inv))
            _toParent = inv;
        double z = Vector3.Transform(new Vector3(o.PivotX, o.PivotY, 0), scene.WorldMatrix(o, frame)).Z;
        _perspectiveScale = scene.Perspective ? scene.CameraDistance / Math.Max(1, scene.CameraDistance - z) : 1;
        _editing = true;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var p = e.GetPosition(this);
        var d = p - _press;
        if (_panning)
        {
            _pan = _panStart + d;
            InvalidateVisual();
            return;
        }
        if (!_editing || _ed.Selected is not { } o) return;
        if (!_moved)
        {
            if (Math.Abs(d.X) < 2 && Math.Abs(d.Y) < 2) return;
            _moved = true;
            _ed.PushUndo();
        }
        int frame = _ed.Frame;
        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        // 손잡이 축 또는 Shift(많이 움직인 한 축)
        var axis = _axis != Axis.None ? _axis : shift ? Math.Abs(d.X) >= Math.Abs(d.Y) ? Axis.X : Axis.Y : Axis.None;
        switch (_ed.Tool)
        {
            case AnimTool.Move:
            {
                var delta = ParentDelta(axis == Axis.Y ? 0 : d.X, axis == Axis.X ? 0 : d.Y);
                o.Set(AnimProperty.PositionX, MathF.Round(_startX + delta.X, 2), frame);
                o.Set(AnimProperty.PositionY, MathF.Round(_startY + delta.Y, 2), frame);
                break;
            }
            case AnimTool.Rotate when PivotScreen(o) is { } pivot:
            {
                double a0 = Math.Atan2(_press.Y - pivot.Y, _press.X - pivot.X), a1 = Math.Atan2(p.Y - pivot.Y, p.X - pivot.X);
                double deg = (a1 - a0) * 180 / Math.PI;
                if (deg > 180) deg -= 360;
                else if (deg < -180) deg += 360;
                if (shift) deg = Math.Round(deg / 15) * 15;
                o.Set(AnimProperty.RotationZ, (float)Math.Round(_startRot + deg, 1), frame);
                break;
            }
            case AnimTool.Scale:
            {
                // 오른쪽·위로 끌면 커짐(100 DIP = 배율 1만큼). 손잡이 없이 끌거나 Shift면 가로세로 같이
                var scaleAxis = shift ? Axis.None : _axis;
                double fx = 1 + d.X / 100, fy = 1 - d.Y / 100, both = 1 + (d.X - d.Y) / 100;
                if (scaleAxis == Axis.None) fx = fy = both;
                if (scaleAxis != Axis.Y) o.Set(AnimProperty.ScaleX, MathF.Round(_startScaleX * (float)fx, 3), frame);
                if (scaleAxis != Axis.X) o.Set(AnimProperty.ScaleY, MathF.Round(_startScaleY * (float)fy, 3), frame);
                break;
            }
            case AnimTool.Pivot:
                MovePivot(o, ParentDelta(axis == Axis.Y ? 0 : d.X, axis == Axis.X ? 0 : d.Y), frame);
                break;
        }
        _ed.Edited();
    }

    /// <summary>화면에서 옮긴 만큼(DIP)을 고른 오브젝트 부모 공간의 옮김으로.</summary>
    private Vector3 ParentDelta(double dx, double dy)
        => Vector3.TransformNormal(new Vector3((float)(dx / (_zoom * _perspectiveScale)), (float)(dy / (_zoom * _perspectiveScale)), 0), _toParent);

    /// <summary>
    /// 피벗을 옮긴다(그림은 제자리): 피벗이 부모 공간에서 <paramref name="target"/>만큼(누른 때부터) 옮겨지게 그림 안 피벗을 바꾸고, 그만큼 위치를
    /// 모든 프레임에서 함께 옮긴다(키를 만들지 않음 — 피벗은 움직임 값이 아님).
    /// </summary>
    private void MovePivot(AnimObject o, Vector3 target, int frame)
    {
        var linear = o.LocalMatrix(frame);
        linear.Translation = Vector3.Zero;
        if (!Matrix4x4.Invert(linear, out var inverse)) return;
        var step = Vector3.TransformNormal(target - _pivotApplied, inverse);
        step = new Vector3(step.X, step.Y, 0);
        var applied = Vector3.TransformNormal(step, linear);
        o.PivotX += step.X;
        o.PivotY += step.Y;
        AnimScene.Offset(o, AnimProperty.PositionX, applied.X);
        AnimScene.Offset(o, AnimProperty.PositionY, applied.Y);
        AnimScene.Offset(o, AnimProperty.PositionZ, applied.Z);
        _pivotApplied += applied;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _panning = _editing = false;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_zoom <= 0) return;
        var p = e.GetPosition(this);
        double old = _zoom;
        _zoom = Math.Clamp(_zoom * (e.Delta.Y > 0 ? 1.15 : 1 / 1.15), 0.05, 200);
        // 마우스 아래 점이 그 자리에 남게
        var center = new Avalonia.Point(Bounds.Width / 2 + _pan.X, Bounds.Height / 2 + _pan.Y);
        var rel = (p - center) * (_zoom / old);
        _pan += (p - center) - rel;
        e.Handled = true;
        InvalidateVisual();
    }
}
