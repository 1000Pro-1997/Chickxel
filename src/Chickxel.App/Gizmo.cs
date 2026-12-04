using System.Numerics;
using Avalonia.Input;
using Vector = Avalonia.Vector;

namespace Chickxel.App;

/// <summary>변형 손잡이 부분: 축 손잡이 X·Y·Z와 가운데 네모(옮기기·크기·중심), 돌리기 고리(3D X·Y 고리, 화면 고리 Z).</summary>
internal enum GizmoHandle { None, AxisX, AxisY, AxisZ, Center, RingX, RingY, RingZ }

/// <summary>축 손잡이 끝 모양: 옮기기·중심 = 화살표, 크기 = 네모.</summary>
internal enum GizmoTip { Arrow, Square }

/// <summary>
/// 변형 손잡이를 그리고 잡는 곳 — 캔버스(이미지 옮기기·3D 도구)와 애니메이션 무대가 모두 이것을 써서 모양·색·크기·잡는 거리가 같다.
/// 새 변형 도구도 손잡이는 여기 것을 쓴다(따로 그리지 않음).
/// 축 색은 X 빨강·Y 초록·Z 파랑, 마우스를 올리거나 잡은 손잡이는 노랑(유니티처럼). 크기는 화면 DIP로 확대와 상관없이 같다.
/// 축 방향은 화면 벡터(길이 1 = 화면과 나란함, 짧을수록 화면 안쪽으로 누움 — 화면 y는 아래)로 받는다.
/// </summary>
internal static class Gizmo
{
    /// <summary>축 손잡이 길이·돌리기 고리 반지름·바깥(화면) 고리 반지름·잡는 거리·가운데 네모 반 변.</summary>
    public const double Arm = 56, Ring = 60, OuterRing = 76, Grab = 7, CenterHalf = 8;
    /// <summary>이보다 짧게 보이는 축(화면 안쪽으로 누운 축)은 끝 모양을 그리지 않고 잡지 않는다.</summary>
    private const double MinAxis = 0.15;
    private const int RingSegments = 72;

    private static readonly IBrush[] AxisBrushes =
    [
        new SolidColorBrush(Color.FromRgb(232, 80, 80)),
        new SolidColorBrush(Color.FromRgb(110, 200, 90)),
        new SolidColorBrush(Color.FromRgb(90, 150, 235)),
    ];
    private static readonly IPen[] AxisPens = [.. AxisBrushes.Select(b => (IPen)new Pen(b, 2.5))];
    private static readonly IPen[] RearPens =
    [
        new Pen(new SolidColorBrush(Color.FromArgb(90, 232, 80, 80)), 1.5),
        new Pen(new SolidColorBrush(Color.FromArgb(90, 110, 200, 90)), 1.5),
        new Pen(new SolidColorBrush(Color.FromArgb(90, 90, 150, 235)), 1.5),
    ];
    private static readonly IPen TickPen = new Pen(AxisBrushes[2], 1.5);
    private static readonly IBrush HotBrush = new SolidColorBrush(Color.FromRgb(255, 214, 64));
    private static readonly IPen HotPen = new Pen(HotBrush, 3);
    private static readonly IPen HotRearPen = new Pen(new SolidColorBrush(Color.FromArgb(140, 255, 214, 64)), 2);
    private static readonly IPen HotOutlinePen = new Pen(HotBrush, 1.5);
    private static readonly IBrush CenterBrush = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255));
    private static readonly IBrush HotCenterBrush = new SolidColorBrush(Color.FromArgb(150, 255, 214, 64));
    /// <summary>돌리기 기준선(지금 방향)과 끄기 시작한 때의 기준선(옅게).</summary>
    private static readonly IPen AnglePen = new Pen(Brushes.White, 2), StartAnglePen = new Pen(new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)), 1.5);
    private static readonly string[] Labels = ["X", "Y", "Z"];

    private static readonly Cursor HandCursor = new(StandardCursorType.Hand), MoveCursor = new(StandardCursorType.SizeAll);

    /// <summary>축 손잡이(0 = X, 1 = Y, 2 = Z).</summary>
    public static GizmoHandle Axis(int i) => GizmoHandle.AxisX + i;

    /// <summary>축 손잡이면 그 축 번호(0 = X, 1 = Y, 2 = Z), 아니면 −1.</summary>
    public static int AxisIndex(GizmoHandle h) => h is >= GizmoHandle.AxisX and <= GizmoHandle.AxisZ ? h - GizmoHandle.AxisX : -1;

    /// <summary>손잡이 위 마우스 모양(가운데 네모 = 네 방향, 다른 손잡이 = 손, 없으면 null — 도구 커서 그대로).</summary>
    public static Cursor? CursorFor(GizmoHandle h) => h switch
    {
        GizmoHandle.None => null,
        GizmoHandle.Center => MoveCursor,
        _ => HandCursor,
    };

    /// <summary>
    /// 축 손잡이: 축마다 줄기와 끝 모양(<paramref name="tip"/>), 이름 X·Y·Z, 그리고 가운데 네모. <paramref name="depth"/>(축마다 카메라 쪽 정도)가 있으면
    /// 먼 축부터 그린다(가까운 축이 위에).
    /// </summary>
    public static void DrawAxes(DrawingContext g, Avalonia.Point c, IReadOnlyList<Vector> dirs, GizmoHandle hot, GizmoTip tip, IReadOnlyList<float>? depth = null)
    {
        var order = Enumerable.Range(0, dirs.Count);
        if (depth is not null) order = order.OrderBy(i => depth[i]);
        foreach (int i in order)
        {
            var dir = dirs[i];
            bool lit = hot == Axis(i);
            var end = c + dir * Arm;
            g.DrawLine(lit ? HotPen : AxisPens[i], c, end);
            if (dir.Length >= MinAxis)
            {
                var unit = dir / dir.Length;
                var side = new Vector(-unit.Y, unit.X);
                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    if (tip == GizmoTip.Square)
                    {
                        ctx.BeginFigure(end + (-unit - side) * 5, true);
                        ctx.LineTo(end + (unit - side) * 5);
                        ctx.LineTo(end + (unit + side) * 5);
                        ctx.LineTo(end + (side - unit) * 5);
                    }
                    else
                    {
                        ctx.BeginFigure(end + unit * 12, true);
                        ctx.LineTo(end + side * 6);
                        ctx.LineTo(end - side * 6);
                    }
                    ctx.EndFigure(true);
                }
                g.DrawGeometry(lit ? HotBrush : AxisBrushes[i], null, geo);
            }
            AppTheme.DrawText(g, Labels[i], c + dir * (Arm + 20) + new Vector(-4, -8), Brushes.White, 11, bold: true);
        }
        bool center = hot == GizmoHandle.Center;
        g.DrawRectangle(center ? HotCenterBrush : CenterBrush, center ? HotOutlinePen : null, new Rect(c.X - CenterHalf, c.Y - CenterHalf, CenterHalf * 2, CenterHalf * 2));
    }

    /// <summary>점 <paramref name="at"/>에 있는 축 손잡이(가운데 네모가 먼저, 그다음 가장 가까운 축 — <see cref="Grab"/> 안).</summary>
    public static GizmoHandle HitAxes(Avalonia.Point at, Avalonia.Point c, IReadOnlyList<Vector> dirs)
    {
        var d = at - c;
        if (Math.Abs(d.X) <= CenterHalf + 1 && Math.Abs(d.Y) <= CenterHalf + 1) return GizmoHandle.Center;
        var best = GizmoHandle.None;
        double bestDistance = Grab;
        for (int i = 0; i < dirs.Count; i++)
        {
            if (dirs[i].Length < MinAxis) continue;
            double distance = SegmentDistance(at, c, c + dirs[i] * (Arm + 8));
            if (distance <= bestDistance) (best, bestDistance) = (Axis(i), distance);
        }
        return best;
    }

    /// <summary>
    /// 화면에서 끈 만큼 <paramref name="d"/>를 축 손잡이 방향으로만 남긴다: 축 손잡이 = 그 축, 가운데 네모·손잡이 없이 + <paramref name="shift"/> = 끈 방향과 가장 나란한 축,
    /// 그 밖 = 그대로. 돌려주는 축 번호는 고른 축(없으면 −1).
    /// </summary>
    public static (Vector Delta, int Axis) Constrain(Vector d, GizmoHandle handle, bool shift, IReadOnlyList<Vector> dirs)
    {
        int axis = AxisIndex(handle);
        if (axis < 0 && handle is GizmoHandle.None or GizmoHandle.Center && shift)
        {
            double best = -1;
            for (int i = 0; i < dirs.Count; i++)
            {
                if (dirs[i].Length < MinAxis) continue;
                double along = Math.Abs(Dot(d, dirs[i])) / dirs[i].Length;
                if (along > best) (best, axis) = (along, i);
            }
        }
        if (axis < 0) return (d, -1);
        var u = dirs[axis];
        double len2 = Dot(u, u);
        return (len2 < 1e-6 ? default : u * (Dot(d, u) / len2), axis);
    }

    /// <summary>
    /// 3D 돌리기 고리: 월드 X·Y축 둘레 고리(반지름 <paramref name="ring"/> — 카메라 축 <paramref name="right"/>·<paramref name="up"/>·<paramref name="back"/>로 비춤,
    /// 카메라 쪽 반은 진하게, 뒤쪽 반은 흐리게)와 바깥 화면 고리 Z(반지름 <paramref name="outer"/>), 이름 X·Y·Z. 끄는 것은 <see cref="GizmoTurn"/>.
    /// </summary>
    public static void DrawRings(DrawingContext g, Avalonia.Point c, Vector3 right, Vector3 up, Vector3 back, GizmoHandle hot, double ring = Ring, double outer = OuterRing)
    {
        g.DrawEllipse(null, hot == GizmoHandle.RingZ ? HotPen : AxisPens[2], c, outer, outer);
        AppTheme.DrawText(g, Labels[2], new Avalonia.Point(c.X - 4, c.Y - outer - 18), Brushes.White, 11, bold: true);
        foreach (int axis in new[] { 1, 0 })
        {
            bool lit = hot == (axis == 0 ? GizmoHandle.RingX : GizmoHandle.RingY);
            var prev = RingPoint(axis, 0, c, ring, right, up, back);
            var labelAt = prev.Point;
            for (int i = 1; i <= RingSegments; i++)
            {
                var next = RingPoint(axis, i * 2 * Math.PI / RingSegments, c, ring, right, up, back);
                bool front = prev.Front || next.Front;
                g.DrawLine(front ? lit ? HotPen : AxisPens[axis] : lit ? HotRearPen : RearPens[axis], prev.Point, next.Point);
                if (axis == 1 ? next.Point.X > labelAt.X : next.Point.Y < labelAt.Y) labelAt = next.Point;
                prev = next;
            }
            var at = axis == 1 ? new Avalonia.Point(labelAt.X + 4, labelAt.Y - 8) : new Avalonia.Point(labelAt.X - 4, labelAt.Y - 18);
            AppTheme.DrawText(g, Labels[axis], at, Brushes.White, 11, bold: true);
        }
    }

    /// <summary>점 <paramref name="at"/>에 있는 3D 돌리기 고리(바깥 Z 고리가 먼저, 고리 밖이면 None = 자유 회전).</summary>
    public static GizmoHandle HitRings(Avalonia.Point at, Avalonia.Point c, Vector3 right, Vector3 up, Vector3 back, double ring = Ring, double outer = OuterRing)
    {
        if (Math.Abs(((Vector)(at - c)).Length - outer) <= Grab) return GizmoHandle.RingZ;
        foreach (int axis in new[] { 1, 0 })
        {
            var prev = RingPoint(axis, 0, c, ring, right, up, back).Point;
            for (int i = 1; i <= RingSegments; i++)
            {
                var next = RingPoint(axis, i * 2 * Math.PI / RingSegments, c, ring, right, up, back).Point;
                if (SegmentDistance(at, prev, next) <= Grab) return axis == 0 ? GizmoHandle.RingX : GizmoHandle.RingY;
                prev = next;
            }
        }
        return GizmoHandle.None;
    }

    /// <summary>
    /// 2D 돌리기 고리(화면 고리 Z — 3D 바깥 고리와 같은 색): 15°마다 눈금(45°마다 길게 — 화면 가로가 0°), 가운데에서 고리까지 지금 방향 <paramref name="axis"/>,
    /// 끄는 중이면 처음 방향 <paramref name="start"/>를 옅게.
    /// </summary>
    public static void DrawFlatRing(DrawingContext g, Avalonia.Point c, GizmoHandle hot, Vector axis, Vector? start = null)
    {
        g.DrawEllipse(null, hot == GizmoHandle.RingZ ? HotPen : AxisPens[2], c, Ring, Ring);
        for (int i = 0; i < 24; i++)
        {
            double a = i * Math.PI / 12;
            var dir = new Vector(Math.Cos(a), Math.Sin(a));
            g.DrawLine(TickPen, c + dir * (Ring - (i % 3 == 0 ? 10 : 5)), c + dir * Ring);
        }
        if (start is { } s) g.DrawLine(StartAnglePen, c, c + s * Ring);
        g.DrawLine(AnglePen, c, c + axis * Ring);
    }

    /// <summary>점 <paramref name="at"/>이 2D 돌리기 고리 위면 <see cref="GizmoHandle.RingZ"/>.</summary>
    public static GizmoHandle HitFlatRing(Avalonia.Point at, Avalonia.Point c) => Math.Abs(((Vector)(at - c)).Length - Ring) <= Grab ? GizmoHandle.RingZ : GizmoHandle.None;

    /// <summary>월드 축 <paramref name="axis"/>(0 = X, 1 = Y) 둘레 고리(반지름 <paramref name="ring"/>)의 <paramref name="t"/>(라디안) 자리와 그 점이 카메라 쪽 반인지.</summary>
    private static (Avalonia.Point Point, bool Front) RingPoint(int axis, double t, Avalonia.Point c, double ring, Vector3 right, Vector3 up, Vector3 back)
    {
        var (u, w) = axis == 0 ? (Vector3.UnitY, Vector3.UnitZ) : (Vector3.UnitZ, Vector3.UnitX);
        var v = u * (float)Math.Cos(t) + w * (float)Math.Sin(t);
        return (new Avalonia.Point(c.X + ring * Vector3.Dot(v, right), c.Y - ring * Vector3.Dot(v, up)), Vector3.Dot(v, back) >= 0);
    }

    private static double Dot(Vector a, Vector b) => a.X * b.X + a.Y * b.Y;

    private static double SegmentDistance(Avalonia.Point p, Avalonia.Point a, Avalonia.Point b)
    {
        var ab = b - a;
        double len2 = Dot(ab, ab);
        double t = len2 < 1e-9 ? 0 : Math.Clamp(Dot(p - a, ab) / len2, 0, 1);
        return ((Vector)(p - (a + ab * t))).Length;
    }
}

/// <summary>
/// 3D 돌리기 끌기 하나 — 3D 레이어(캔버스)와 3D 미리보기(3D 모델 가져오기·픽셀로 3D 만들기)가 모두 이것으로 돌려 똑같이 움직인다.
/// 끄는 쪽으로 오브젝트가 돈다(1px = 0.5°): Y 고리 = 좌우로 끌어 월드 세로축, X 고리 = 위아래로 끌어 월드 가로(X)축, Z 고리 = 가운데 둘레를 따라 화면 안에서
/// (몇 바퀴든), 고리 밖 = 돌림판처럼(좌우 = 월드 세로축, 위아래 = 화면의 수평 가로축 — 기울어지지 않음). Shift = 끌기 시작한 때부터 돈 각도를 15° 칸에 붙임.
/// 카메라 축(<paramref name="right"/>·<paramref name="back"/>)은 끌기 시작한 때 것(끄는 동안 그대로).
/// </summary>
internal sealed class GizmoTurn(GizmoHandle handle, Avalonia.Point center, Avalonia.Point start, Vector3 right, Vector3 back)
{
    /// <summary>화면 1px마다 도는 각(도)과 Shift 각도 칸(도).</summary>
    public const double DegreesPerPixel = 0.5, SnapDegrees = 15;

    private double _roll, _lastAngle = Math.Atan2(start.Y - center.Y, start.X - center.X);

    /// <summary>화면의 수평 가로축(카메라 화면 회전을 뺀 오른쪽 — 위나 아래에서 곧바로 보면 화면 오른쪽).</summary>
    private readonly Vector3 _level = Vector3.Cross(Vector3.UnitY, back) is var h && h.LengthSquared() > 1e-8f ? Vector3.Normalize(h) : right;

    public GizmoHandle Handle => handle;

    /// <summary>마우스가 <paramref name="at"/>에 왔을 때 끌기 시작한 때부터의 회전(월드 — 시작 자세에 이어 붙임). 끄는 동안 움직일 때마다 부른다(Z 고리는 돈 각을 쌓음).</summary>
    public Quaternion Update(Avalonia.Point at, bool snap)
    {
        double angle = Math.Atan2(at.Y - center.Y, at.X - center.X), step = angle - _lastAngle;
        if (step > Math.PI) step -= 2 * Math.PI;
        else if (step < -Math.PI) step += 2 * Math.PI;
        _roll += step;
        _lastAngle = angle;
        float Radians(double degrees) => (float)((snap ? Math.Round(degrees / SnapDegrees) * SnapDegrees : degrees) * Math.PI / 180);
        float ax = Radians((at.X - start.X) * DegreesPerPixel), ay = Radians((at.Y - start.Y) * DegreesPerPixel);
        return handle switch
        {
            GizmoHandle.RingY => Quaternion.CreateFromAxisAngle(Vector3.UnitY, ax),
            GizmoHandle.RingX => Quaternion.CreateFromAxisAngle(Vector3.UnitX, ay),
            // 화면 기준 시계 방향으로 돌리면 그림도 시계 방향(카메라 쪽 축 둘레로는 음수)
            GizmoHandle.RingZ => Quaternion.CreateFromAxisAngle(back, -Radians(_roll * 180 / Math.PI)),
            _ => Quaternion.Concatenate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, ax), Quaternion.CreateFromAxisAngle(_level, ay)),
        };
    }

    /// <summary>카메라 각도(도 — 가로·세로·화면 회전, ModelRenderSettings와 같은 뜻)의 화면 축(오른쪽·위·카메라 쪽, 월드).</summary>
    public static (Vector3 Right, Vector3 Up, Vector3 Back) CameraAxes(double yaw, double pitch, double roll)
    {
        float y = (float)(yaw * Math.PI / 180), p = (float)(pitch * Math.PI / 180), r = (float)(roll * Math.PI / 180);
        var back = new Vector3(MathF.Sin(y) * MathF.Cos(p), MathF.Sin(p), MathF.Cos(y) * MathF.Cos(p));
        var right0 = new Vector3(MathF.Cos(y), 0, -MathF.Sin(y));
        var up0 = Vector3.Normalize(Vector3.Cross(back, right0));
        return (right0 * MathF.Cos(r) + up0 * MathF.Sin(r), up0 * MathF.Cos(r) - right0 * MathF.Sin(r), back);
    }

    /// <summary>
    /// 모델을 <paramref name="rotation"/>만큼 돌린 모습이 되는 카메라 각도(도): 카메라 축을 거꾸로 돌려 가로·세로·화면 회전으로 되읽는다
    /// (세로가 ±90°에 닿으면 가로는 <paramref name="yaw"/> 그대로). 가로·회전은 감싸지 않은 값.
    /// </summary>
    public static (double Yaw, double Pitch, double Roll) CameraAngles(Quaternion rotation, double yaw, double pitch, double roll)
    {
        var (right, _, back) = CameraAxes(yaw, pitch, roll);
        var inverse = Quaternion.Inverse(rotation);
        right = Vector3.Normalize(Vector3.Transform(right, inverse));
        back = Vector3.Normalize(Vector3.Transform(back, inverse));
        double p = Math.Asin(Math.Clamp(back.Y, -1, 1));
        double y = Math.Abs(back.Y) > 0.99999f ? yaw * Math.PI / 180 : Math.Atan2(back.X, back.Z);
        var right0 = new Vector3((float)Math.Cos(y), 0, (float)-Math.Sin(y));
        var up0 = Vector3.Normalize(Vector3.Cross(back, right0));
        double r = Math.Atan2(Vector3.Dot(right, up0), Vector3.Dot(right, right0));
        const double deg = 180 / Math.PI;
        // 가로·회전은 시작 값 가까이로(한 바퀴씩 더하고 빼) — 끄는 동안 값이 갑자기 360° 뛰지 않게
        // float 계산 찌꺼기(0.0000001° 같은 값)는 지움
        return (Math.Round(Near(y * deg, yaw), 3), Math.Round(p * deg, 3), Math.Round(Near(r * deg, roll), 3));

        static double Near(double value, double to) => value + Math.Round((to - value) / 360) * 360;
    }
}
