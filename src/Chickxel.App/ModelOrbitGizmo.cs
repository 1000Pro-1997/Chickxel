using System.Numerics;
using Avalonia.Input;
using Chickxel.App.Localization;
using Chickxel.Core.Scene3D;
using Vector = Avalonia.Vector;

namespace Chickxel.App;

/// <summary>
/// 3D 돌리기·빛 손잡이 한 벌 — 3D 미리보기(3D 모델 가져오기·픽셀로 3D 만들기)와 캔버스의 3D 레이어 돌리기 도구가 모두 이것을 써서 모양·자리·동작이 같다.
/// 모두 가운데 점 기준으로 그린다:
/// <list type="bullet">
/// <item>돌리기 고리 — X·Y 고리는 모델 축 둘레(모델과 함께 돎, 카메라 쪽 반은 진하게), 바깥 Z 고리는 화면 둘레. 끄는 것은 <see cref="GizmoTurn"/>(고리 밖 = 자유 회전).</item>
/// <item>축 표시(왼쪽 아래) — 모델 축 X·Y·Z 양쪽 끝, 누르면 그 축 쪽에서 보는 방향(<see cref="Faced"/>).</item>
/// <item>해와 노란 원 — 빛 원기둥(화면을 뚫고 나가는, 늘 같은 크기)의 단면 안 빛 자리, 왼쪽 세로 막대 = 원기둥 위 앞뒤.</item>
/// </list>
/// 축(<see cref="SetAxes"/>)은 모델 공간에서 본 카메라 축(오른쪽·위·카메라 쪽)이고, 돌린 만큼(<see cref="Turned"/>)도 모델 공간 회전이다.
/// </summary>
internal sealed class ModelOrbitGizmo
{
    /// <summary>X·Y 고리, 바깥 Z 고리, 노란 원 반지름.</summary>
    public const double RingRadius = 112, OuterRingRadius = 137, LightRadius = 148;
    /// <summary>축 표시 가운데(가운데 점에서).</summary>
    private static readonly Vector AxisOffset = new(-122, 121);
    /// <summary>빛 앞뒤 세로 막대: x와 위(앞, 0°)·아래(뒤, 180°) 끝(가운데 점에서).</summary>
    private const double DepthX = -156, DepthTop = -119, DepthBottom = 71;
    /// <summary>Shift 끌기의 빛 앞뒤 칸(°)과 해 방향 칸(라디안 — 8방향).</summary>
    private const double SnapDepth = 45, SnapTurn = Math.PI / 4;

    private static readonly Pen ConstraintPen = new(new SolidColorBrush(Color.FromArgb(230, 255, 211, 91)), 2);
    private static readonly Pen ConstraintBackPen = new(new SolidColorBrush(Color.FromArgb(200, 255, 211, 91)), 2) { DashStyle = new DashStyle([5, 4], 0) };
    private static readonly Pen DepthTrackPen = new(new SolidColorBrush(Color.FromArgb(150, 220, 230, 240)), 3) { LineCap = PenLineCap.Round };
    private static readonly Pen HoverPen = new(new SolidColorBrush(Color.FromArgb(240, 112, 189, 255)), 3);
    private static readonly Pen AxisPen = new(new SolidColorBrush(Color.FromArgb(210, 220, 230, 240)), 1.5);
    private static readonly Pen SunPen = new(new SolidColorBrush(Color.FromRgb(255, 211, 91)), 2);
    private static readonly IBrush SunBrush = new SolidColorBrush(Color.FromRgb(255, 211, 91));
    private static readonly Cursor OrbitCursor = new(StandardCursorType.SizeAll), HandleCursor = new(StandardCursorType.Hand);
    private static readonly Vector3[] Axes = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
    private static readonly string[] AxisLabels = ["X", "Y", "Z"];
    private static readonly string[,] AxisHits =
    {
        { "axis:0:-1", "axis:1:-1", "axis:2:-1" },
        { "axis:0:1", "axis:1:1", "axis:2:1" },
    };
    private static readonly IBrush[] FrontAxisBrushes =
    [
        new SolidColorBrush(Color.FromRgb(251, 113, 110)),
        new SolidColorBrush(Color.FromRgb(117, 214, 139)),
        new SolidColorBrush(Color.FromRgb(104, 165, 255)),
    ];
    private static readonly IBrush[] BackAxisBrushes =
    [
        new SolidColorBrush(Color.FromArgb(140, 251, 113, 110)),
        new SolidColorBrush(Color.FromArgb(140, 117, 214, 139)),
        new SolidColorBrush(Color.FromArgb(140, 104, 165, 255)),
    ];

    private Vector3 _right = Vector3.UnitX, _up = Vector3.UnitY, _back = Vector3.UnitZ;
    private double _lightPlane = 45, _lightFraction = 1, _lightTurn = Math.PI / 2;
    private string _active = "", _hover = "";
    private Avalonia.Point _center;
    private GizmoTurn? _turn;

    /// <summary>돌리기 끌기 시작(고리·자유 회전).</summary>
    public event Action? TurnStarted;
    /// <summary>돌리기 끌기: 시작한 때부터 돈 만큼(모델 공간 — 시작 자세에 이어 붙임). Shift = 15° 칸.</summary>
    public event Action<Quaternion>? Turned;
    /// <summary>축 표시를 누름: 그 축 쪽에서 보는 카메라 가로·세로 각도(도, 화면 회전 0 — <see cref="FaceAngles"/>).</summary>
    public event Action<double, double>? Faced;
    /// <summary>해 손잡이를 끎: 노란 원 반지름으로 나눈 화면 자리(x 오른쪽 · y 위 +, 노란 원 안을 평면으로).</summary>
    public event Action<double, double>? LightMoved;
    /// <summary>빛 앞뒤 막대를 끎(정면에서 잰 각도 0~180°).</summary>
    public event Action<double>? LightDepthMoved;

    /// <summary>끄는 중인지.</summary>
    public bool Active => _active.Length != 0;

    /// <summary>해·빛 앞뒤 막대를 보이고 잡는지(빛 없음이면 끔).</summary>
    public bool ShowLight { get; set; } = true;

    /// <summary>마우스가 손잡이(또는 자유 회전 자리) 위에 있는지.</summary>
    public bool Hovering => _hover.Length != 0;

    /// <summary>지금 가리키는 것의 마우스 모양(손잡이 = 손, 자유 회전 = 네 방향, 없으면 null).</summary>
    public Cursor? HoverCursor => _hover.Length == 0 ? null : _hover == "orbit" ? OrbitCursor : HandleCursor;

    /// <summary>모델 공간에서 본 카메라 축(오른쪽·위·카메라 쪽 — 단위 벡터).</summary>
    public void SetAxes(Vector3 right, Vector3 up, Vector3 back) => (_right, _up, _back) = (right, up, back);

    /// <summary>빛 자리: 원기둥 위 앞뒤 막대 자리(0 = 앞 끝 ~ 180 = 뒤 끝)와 노란 원 안 비율(0~1)·방향(라디안, 오른쪽 = 0 · 위 = π/2).</summary>
    public void SetLight(double plane, double fraction, double turn) => (_lightPlane, _lightFraction, _lightTurn) = (plane, fraction, turn);

    /// <summary>
    /// 빛 자리(앞뒤 막대 <paramref name="plane"/> 0~180 — 원기둥 앞 끝 ~ 뒤 끝, 노란 원 안 비율 <paramref name="fraction"/>·방향 <paramref name="turn"/>)의
    /// 빛 가로·세로 각도(도)와 뒤쪽 여부. 빛은 원기둥(반지름 1, 앞뒤 −1~1) 위 자리 쪽이라, 테두리에 둔 해는 앞 끝에서 정면과 45°, 가운데 막대에서 옆(90°).
    /// 옆 높이(90)에서 원 가운데처럼 방향이 없으면 null.
    /// </summary>
    public static (double Yaw, double Pitch, bool Back)? LightAngles(double plane, double fraction, double turn)
    {
        var dir = new Vector3((float)(fraction * Math.Cos(turn)), (float)(fraction * Math.Sin(turn)), (float)CylinderDepth(plane));
        if (dir.Length() < 1e-3f) return null;
        dir = Vector3.Normalize(dir);
        return (Math.Atan2(dir.X, Math.Abs(dir.Z)) * 180 / Math.PI, Math.Asin(Math.Clamp(dir.Y, -1, 1)) * 180 / Math.PI, dir.Z < 0);
    }

    /// <summary>앞뒤 막대 자리(0~180) → 원기둥 위 앞뒤(1 = 앞 끝, 0 = 옆, −1 = 뒤 끝).</summary>
    private static double CylinderDepth(double plane) => 1 - Math.Clamp(plane, 0, 180) / 90;

    /// <summary>
    /// <see cref="LightAngles"/>의 거꾸로: 빛 방향(가로·세로 각도, 뒤쪽 여부)을 원기둥 위 자리로 — 해를 테두리에 두거나(옆에 가까우면) 막대를 끝에 둔다(앞·뒤에 가까우면).
    /// </summary>
    public static (double Plane, double Fraction, double? Turn) LightPlace(double yaw, double pitch, bool back)
    {
        double ly = yaw * Math.PI / 180, lp = pitch * Math.PI / 180;
        double x = Math.Sin(ly) * Math.Cos(lp), y = Math.Sin(lp), z = (back ? -1 : 1) * Math.Cos(ly) * Math.Cos(lp);
        double r = Math.Sqrt(x * x + y * y), scale = 1 / Math.Max(1e-9, Math.Max(r, Math.Abs(z)));
        return ((1 - z * scale) * 90, Math.Min(1, r * scale), r > 1e-6 ? Math.Atan2(y, x) : null);
    }

    /// <summary>해 손잡이를 (<paramref name="x"/>, <paramref name="y"/>)(노란 원 반지름으로 나눈 화면 자리)로 끌 때 노란 원 안 비율·방향 — 원 밖이면 테두리에 붙는다.</summary>
    public static void MoveSun(double x, double y, ref double fraction, ref double turn)
    {
        double r = Math.Sqrt(x * x + y * y);
        fraction = Math.Min(1, r);
        if (r > 1e-6) turn = Math.Atan2(y, x);
    }

    /// <summary>축 표시의 축 <paramref name="axis"/>(0 = X, 1 = Y, 2 = Z) 한쪽 끝(<paramref name="side"/> ±1) 쪽에서 보는 카메라 가로·세로 각도(도).</summary>
    public static (double Yaw, double Pitch) FaceAngles(int axis, int side)
        => (axis == 0 ? 90 * side : axis == 2 && side < 0 ? 180 : 0, axis == 1 ? 90 * side : 0);

    /// <summary>
    /// 그린다: 돌리기 고리(<paramref name="rings"/>일 때 — 미리보기는 가리키거나 끄는 동안만), 축 표시, 해(가리키거나 끄는 동안은 노란 원도), 빛 앞뒤 막대.
    /// </summary>
    public void Draw(DrawingContext g, Avalonia.Point center, bool rings)
    {
        if (rings)
            Gizmo.DrawRings(g, center, _right, _up, _back, RingHandle(_active.Length != 0 ? _active : _hover), RingRadius, OuterRingRadius);
        DrawAxes(g, center);
        if (!ShowLight) return;
        DrawSun(g, center);
        DrawDepth(g, center);
    }

    private Avalonia.Point AxisPoint(Avalonia.Point center, Vector3 axis, double length)
    {
        var c = center + AxisOffset;
        return new Avalonia.Point(c.X + length * Vector3.Dot(axis, _right), c.Y - length * Vector3.Dot(axis, _up));
    }

    private void DrawAxes(DrawingContext g, Avalonia.Point center)
    {
        var c = center + AxisOffset;
        // 뒤쪽 끝을 먼저 칠해 앞쪽 끝이 눌러 보기에도 앞에 오게 한다.
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < Axes.Length; i++)
            {
                var axis = Axes[i] * side;
                var tip = AxisPoint(center, axis, side > 0 ? 27 : 18);
                if (Vector3.Dot(axis, _back) > 0) g.DrawLine(AxisPen, c, tip);
                bool rear = Vector3.Dot(axis, _back) < 0;
                var brush = rear ? null : side > 0 ? FrontAxisBrushes[i] : BackAxisBrushes[i];
                g.DrawEllipse(brush, _hover == AxisHits[side > 0 ? 1 : 0, i] ? HoverPen : AxisPen, tip, side > 0 ? 9 : 6, side > 0 ? 9 : 6);
                if (side > 0) AppTheme.DrawText(g, AxisLabels[i], new Avalonia.Point(tip.X - 4, tip.Y - 8), Brushes.White, 11, bold: true);
            }
    }

    /// <summary>해 손잡이 자리: 노란 원 가운데에서 비율 × 방향.</summary>
    private Avalonia.Point SunPoint(Avalonia.Point center)
    {
        double ring = LightRadius * _lightFraction;
        return new Avalonia.Point(center.X + ring * Math.Cos(_lightTurn), center.Y - ring * Math.Sin(_lightTurn));
    }

    /// <summary>
    /// 해 손잡이와 노란 원: 가리키거나 끄는 동안 노란 원(빛 원기둥 둘레 — 앞뒤 막대와 상관없이 늘 같은 크기, 앞쪽 반이면 실선·뒤쪽 반이면 점선)이 보이고,
    /// 해는 그 원 안 아무 데나 놓인다(가운데 = 원기둥 축 = 정면·옆·정뒤 쪽, 테두리 = 원기둥 겉). 막대를 움직여도 원과 해 자리는 그대로이고 빛만 앞뒤로 간다.
    /// </summary>
    private void DrawSun(DrawingContext g, Avalonia.Point center)
    {
        var p = SunPoint(center);
        bool lit = _hover is "sun" or "depth" || _active is "sun" or "depth";
        if (lit) g.DrawEllipse(null, _lightPlane <= 90 ? ConstraintPen : ConstraintBackPen, center, LightRadius, LightRadius);
        for (int n = 0; n < 8; n++)
        {
            double a = n * Math.PI / 4;
            g.DrawLine(SunPen, new Avalonia.Point(p.X + 10 * Math.Cos(a), p.Y + 10 * Math.Sin(a)), new Avalonia.Point(p.X + 14 * Math.Cos(a), p.Y + 14 * Math.Sin(a)));
        }
        g.DrawEllipse(_lightPlane > 90 ? AppTheme.BackBrush : SunBrush, _hover == "sun" || _active == "sun" ? HoverPen : SunPen, p, 8, 8);
    }

    /// <summary>빛 앞뒤 세로 막대: 위 '앞'(0°) ~ 아래 '뒤'(180°), 손잡이는 지금 앞뒤(뒤쪽 반이면 속이 빔).</summary>
    private void DrawDepth(DrawingContext g, Avalonia.Point center)
    {
        bool lit = _hover == "depth" || _active == "depth";
        double x = center.X + DepthX, top = center.Y + DepthTop, bottom = center.Y + DepthBottom;
        g.DrawLine(DepthTrackPen, new Avalonia.Point(x, top), new Avalonia.Point(x, bottom));
        AppTheme.DrawText(g, UiStrings.Model_LightFront, new Avalonia.Point(x - 5, top - 20), Brushes.White, 10, bold: true);
        AppTheme.DrawText(g, UiStrings.Model_LightBehind, new Avalonia.Point(x - 5, bottom + 5), Brushes.White, 10, bold: true);
        var knob = new Avalonia.Point(x, top + (bottom - top) * _lightPlane / 180);
        g.DrawEllipse(_lightPlane > 90 ? AppTheme.BackBrush : SunBrush, lit ? HoverPen : SunPen, knob, 6, 6);
    }

    /// <summary>앞뒤 막대 자리(0~180). <paramref name="snap"/>(Shift)이면 45° 칸(앞 · 앞 옆 · 옆 · 뒤 옆 · 뒤)에 붙는다.</summary>
    private double DepthAt(double y, bool snap)
    {
        double depth = Math.Clamp((y - (_center.Y + DepthTop)) / (DepthBottom - DepthTop), 0, 1) * 180;
        return snap ? Math.Round(depth / SnapDepth) * SnapDepth : depth;
    }

    /// <summary>고리 이름 → 공용 손잡이(고리 밖 = None).</summary>
    private static GizmoHandle RingHandle(string id) => id switch
    {
        "roll" => GizmoHandle.RingZ,
        "yaw" => GizmoHandle.RingY,
        "pitch" => GizmoHandle.RingX,
        _ => GizmoHandle.None,
    };

    private static double Distance(Avalonia.Point a, Avalonia.Point b) => ((Vector)(a - b)).Length;

    /// <summary>점 <paramref name="p"/>에 있는 것: 해·앞뒤 막대·축 끝·고리, 그 밖은 자유 회전("orbit").</summary>
    private string Hit(Avalonia.Point p, Avalonia.Point center)
    {
        if (ShowLight && Distance(p, SunPoint(center)) <= 17) return "sun";
        if (ShowLight && p.X <= center.X + DepthX + 12 && p.X >= center.X + DepthX - 12 && p.Y >= center.Y + DepthTop - 10 && p.Y <= center.Y + DepthBottom + 10) return "depth";
        // 반대쪽 끝이 겹치면 카메라 쪽 끝이 이긴다
        for (int facing = 1; facing >= -1; facing -= 2)
            for (int side = 1; side >= -1; side -= 2)
                for (int i = 0; i < Axes.Length; i++)
                    if ((Vector3.Dot(Axes[i] * side, _back) >= 0 ? 1 : -1) == facing && Distance(p, AxisPoint(center, Axes[i] * side, side > 0 ? 27 : 18)) < 11)
                        return AxisHits[side > 0 ? 1 : 0, i];
        return Gizmo.HitRings(p, center, _right, _up, _back, RingRadius, OuterRingRadius) switch
        {
            GizmoHandle.RingZ => "roll",
            GizmoHandle.RingY => "yaw",
            GizmoHandle.RingX => "pitch",
            _ => "orbit",
        };
    }

    /// <summary>가리키는 것을 바꾼다(<paramref name="p"/>가 null이면 없음). 바뀌었으면 true(다시 그릴 때).</summary>
    public bool Hover(Avalonia.Point? p, Avalonia.Point center)
    {
        string hover = p is { } at ? Hit(at, center) : "";
        if (hover == _hover) return false;
        _hover = hover;
        return true;
    }

    /// <summary>
    /// 누름: 축 끝이면 <see cref="Faced"/>를 알리고 false(끌지 않음), 그 밖은 끌기를 시작하고 true(돌리기면 <see cref="TurnStarted"/>,
    /// 해·앞뒤 막대면 바로 그 자리로 옮김).
    /// </summary>
    public bool Press(Avalonia.Point p, Avalonia.Point center, bool shift)
    {
        var hit = Hit(p, center);
        if (hit.StartsWith("axis:", StringComparison.Ordinal))
        {
            var (yaw, pitch) = FaceAngles(hit[5] - '0', hit[7] == '-' ? -1 : 1);
            Faced?.Invoke(yaw, pitch);
            return false;
        }
        _active = _hover = hit;
        _center = center;
        _turn = null;
        if (hit == "sun") MoveSunTo(p, shift);
        else if (hit == "depth") LightDepthMoved?.Invoke(DepthAt(p.Y, shift));
        else
        {
            _turn = new GizmoTurn(RingHandle(hit), center, p, _right, _back);
            TurnStarted?.Invoke();
        }
        return true;
    }

    /// <summary>끄는 중 마우스가 <paramref name="p"/>로 옴(<paramref name="shift"/> = 칸에 붙임).</summary>
    public void Drag(Avalonia.Point p, bool shift)
    {
        if (_active == "sun") MoveSunTo(p, shift);
        else if (_active == "depth") LightDepthMoved?.Invoke(DepthAt(p.Y, shift));
        else if (_turn is { } turn) Turned?.Invoke(turn.Update(p, shift));
    }

    /// <summary>끌기 끝.</summary>
    public void Release()
    {
        _active = "";
        _turn = null;
    }

    /// <summary>
    /// 해 끌기: 커서 자리를 노란 원 반지름으로 나눠 알린다(받는 쪽이 원 안으로 맞춤 — 원 크기는 늘 같음).
    /// <paramref name="snap"/>(Shift)이면 방향은 8방향(45°), 가운데에서 떨어진 비율은 가운데 · 반 · 테두리 중 가까운 곳에 붙는다.
    /// </summary>
    private void MoveSunTo(Avalonia.Point p, bool snap)
    {
        double x = (p.X - _center.X) / LightRadius, y = (_center.Y - p.Y) / LightRadius;
        if (snap)
        {
            double fraction = Math.Round(Math.Min(1, Math.Sqrt(x * x + y * y)) * 2) / 2;
            double turn = Math.Round(Math.Atan2(y, x) / SnapTurn) * SnapTurn;
            (x, y) = (fraction * Math.Cos(turn), fraction * Math.Sin(turn));
        }
        LightMoved?.Invoke(x, y);
    }

    /// <summary>
    /// 해 손잡이: 지금 빛 자리(<paramref name="plane"/>·<paramref name="fraction"/>·<paramref name="turn"/>)를 <paramref name="x"/>·<paramref name="y"/>(<see cref="LightMoved"/>)로
    /// 옮긴 빛 설정 — 방향이 없는 자리면 null(빛은 그대로).
    /// </summary>
    public static ModelRenderSettings? WithLight(ModelRenderSettings r, double plane, double fraction, double turn)
        => LightAngles(plane, fraction, turn) is var (yaw, pitch, back)
            ? r with { LightYaw = (float)Math.Round(yaw, 1), LightPitch = (float)Math.Round(pitch, 1), LightBack = back }
            : null;
}
