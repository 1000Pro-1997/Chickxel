using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

// ParticleProcessMaterial·CanvasItemMaterial·곡선·그라데이션·그림. 엔진에 없는 것은 가깝게(근사):
//  - 수명: lifetime = 최대, lifetime_randomness = 1 − 최소/최대(Godot도 그 사이 고르게).
//  - 수: 초당 방출 × 최대 수명(Godot는 lifetime 한 바퀴에 amount개를 고르게 냄), 소수 부분은 amount_ratio(그만큼 무작위로 빠짐 — 간격이 덜 고름).
//    최대 수(MaxParticles)로 자르면 Godot는 초당 방출이 MaxParticles/최대 수명으로 줄고, 우리는 살아 있는 수가 넘칠 때만 버린다.
//  - 모양: 원 = ring(안 반지름 0, 넓이 고르게 — 우리와 같음), 고리 = ring(안 반지름 = R × (1 − 두께)), 상자 = box(90° 단위 각도), 선 = 높이 0 box.
//    호(360° 미만)와 비스듬한 상자·선은 Godot 모양에 돌림이 없어 그 모양 안에 고르게 흩은 점 1024개(emission points 그림)에서 고른다.
//  - 바깥 속력(RadialSpeed): Godot radial_velocity(노드 = 모양 중심 기준). 우리는 처음 속도에만 더하고 Godot는 늘 바깥으로 밀어
//    중력·끌림과 섞이는 모양이 조금 다르다. 점 모양은 우리처럼 0(Godot는 중심에서 무작위 방향이라).
//  - 끌림(Drag, 속도 × e^(−값·t)): Godot damping은 속력에서 일정량을 빼서, damping = Drag × 가장 느린 처음 속력에 수명 따라 e^(−Drag·t)로 줄이는 곡선
//    (가장 느린 것은 꼭 맞음), 더 빠른 것은 velocity_limit_curve(가장 빠른 속력 × e^(−Drag·t) + 끝 속력 가속/Drag)로 눌러 가깝게.
//    수명 비율로 곡선을 그려 평균 수명 기준. 바깥 속력은 radial_velocity_curve로 같게 줄임.
//  - 흔들림(Noise): 우리는 자리에 노이즈를 더하고 Godot turbulence는 속도 방향을 노이즈 쪽으로 튼다(속력은 그대로). 튼 비율 = 노이즈 속력/(노이즈 속력 + 평균 속력),
//    노이즈 칸 크기(64/빈도 px)·빠르기(빈도)를 Godot noise scale·speed로 맞춘다. 거의 멈춘 파티클은 radial_velocity로 속력을 줘 노이즈를 따라 떠돌게 함.
//  - 하위 방출 파티클의 지름·돌림 가속 중심: 우리는 태어난 자리 + 대상 Offset, Godot는 부모 노드(부모 모양 중심) 하나.
//  - 그림 프레임: OverLifetime = anim_speed 1, Fps = 평균 수명 × FrameRate / 프레임 수(Godot 속도는 수명 비율 기준이라 수명이 다르면 조금 다름), Random = anim_offset.
//  - 꼬리: Godot 2D 꼬리는 파티클 그림 대신 띠(그림 가로 = 굵기, 세로 = 지나온 길)를 그려 머리 그림은 보이지 않는다. 띠 그림은 TrailWidth px에서 끝으로 0까지
//    가늘어지고 흐려지게 만들고, 띠가 접히지 않게 align_y를 켠다(Forward+·Mobile 렌더러에서만 보임).
public static partial class VfxGodotExport
{
    /// <summary>emission points 수(비스듬한 상자·선, 호).</summary>
    private const int EmissionPoints = 1024;
    /// <summary>Godot 2D 파티클 각도(angle·angular_velocity)의 + 방향: 화면 반시계(우리와 같음) = 1.</summary>
    private const double RotationSign = 1;
    /// <summary>흔들림의 평균 속력 ÷ NoiseStrength(우리 Perlin 값 (n1, n2)의 평균 크기 — Godot와 나란히 그려 맞춘 값).</summary>
    private const double NoiseSpeedRatio = 0.3;

    private static string ProcessMaterial(Resources res, Node n, TextureFile tex)
    {
        var e = n.Look;
        var sb = new StringBuilder();
        var life = e.Lifetime;
        double lifeAvg = (life.Min + life.Max) / 2;
        if (life.Min < life.Max) sb.Append("lifetime_randomness = ").Append(Num(1 - life.Min / life.Max)).Append('\n');
        bool align = e.AlignToVelocity || e.Trail;
        if (align) sb.Append("particle_flag_align_y = true\n");
        sb.Append("particle_flag_disable_z = true\n");
        if (!n.SubTarget) EmissionShape(res, sb, n.Shape);

        if (!align)
        {
            var (a0, a1) = Ordered(e.StartRotation.Min * RotationSign, e.StartRotation.Max * RotationSign);
            if (a0 != 0 || a1 != 0) sb.Append("angle_min = ").Append(Num(a0)).Append("\nangle_max = ").Append(Num(a1)).Append('\n');
        }
        double dir = e.Direction * Math.PI / 180;
        sb.Append("direction = ").Append(V3(Math.Cos(dir), -Math.Sin(dir), 0)).Append('\n');
        sb.Append("spread = ").Append(Num(e.Spread)).Append('\n');
        sb.Append("initial_velocity_min = ").Append(Num(e.Speed.Min)).Append("\ninitial_velocity_max = ").Append(Num(e.Speed.Max)).Append('\n');
        if (!align)
        {
            var (w0, w1) = Ordered(e.AngularVelocity.Min * RotationSign, e.AngularVelocity.Max * RotationSign);
            if (w0 != 0 || w1 != 0) sb.Append("angular_velocity_min = ").Append(Num(w0)).Append("\nangular_velocity_max = ").Append(Num(w1)).Append('\n');
        }

        // 바깥 속력(점 모양은 0) + 흔들림으로 떠도는 속력
        double speedAvg = MeanAbs(e.Speed);
        var radial = RadialVelocity(e, n.Shape, n.SubTarget);
        double noise = e.NoiseStrength * NoiseSpeedRatio, moving = speedAvg + MeanAbs(radial);
        if (noise > 0 && radial is { Min: 0, Max: 0 } && moving < noise) radial = new VfxRange(noise - moving);
        if (radial.Min != 0 || radial.Max != 0)
        {
            sb.Append("radial_velocity_min = ").Append(Num(radial.Min)).Append("\nradial_velocity_max = ").Append(Num(radial.Max)).Append('\n');
            if (e.Drag > 0) sb.Append("radial_velocity_curve = SubResource(\"").Append(DecayCurve(res, e.Drag * lifeAvg, 1, 0)).Append("\")\n");
        }
        sb.Append("gravity = ").Append(V3(e.GravityX, -e.GravityY, 0)).Append('\n');
        if (e.RadialAccel.Min != 0 || e.RadialAccel.Max != 0)
            sb.Append("radial_accel_min = ").Append(Num(e.RadialAccel.Min)).Append("\nradial_accel_max = ").Append(Num(e.RadialAccel.Max)).Append('\n');
        // Godot 2D 돌림 가속 +는 화면 시계 방향
        if (e.TangentialAccel.Min != 0 || e.TangentialAccel.Max != 0)
            sb.Append("tangential_accel_min = ").Append(Num(-e.TangentialAccel.Max)).Append("\ntangential_accel_max = ").Append(Num(-e.TangentialAccel.Min)).Append('\n');
        if (e.Drag > 0)
        {
            // 가장 느린 처음 속력은 damping(× e^(−Drag·t) 곡선)으로 꼭 맞고, 더 빠른 것은 속력 한도 = 가장 빠른 속력 × e^(−Drag·t) + 끝 속력(가속 ÷ Drag)으로 누름
            var drag = DragCurves(e, radial);
            if (drag.Damping > 0)
            {
                sb.Append("damping_min = ").Append(Num(drag.Damping)).Append("\ndamping_max = ").Append(Num(drag.Damping)).Append('\n');
                sb.Append("damping_curve = SubResource(\"").Append(DecayCurve(res, drag.Rate, 1, 0)).Append("\")\n");
            }
            if (drag.Fastest > 0 || drag.Floor > 0)
                sb.Append("velocity_limit_curve = SubResource(\"").Append(DecayCurve(res, drag.Rate, drag.Fastest, drag.Floor)).Append("\")\n");
        }
        sb.Append("attractor_interaction_enabled = false\n");

        // 크기(꼬리 띠는 그림 가로가 굵기라 1 그대로)
        if (!e.Trail)
        {
            if (e.StartSize.Min != 1 || e.StartSize.Max != 1)
                sb.Append("scale_min = ").Append(Num(e.StartSize.Min)).Append("\nscale_max = ").Append(Num(e.StartSize.Max)).Append('\n');
            if (!e.SizeOverLife.IsConstantOne)
                sb.Append("scale_curve = SubResource(\"").Append(CurveTexture(res, e.SizeOverLife.Keys.Select(k => (k.T, k.V)).ToList())).Append("\")\n");
        }

        // 색: 처음 색(무작위 자리 ramp) × 수명 따라 색. 한 색이어도 color 대신 ramp — Godot color는 source_color라 Forward+에서 선형으로 바뀌어
        // 2D에서 어둡고 진하게 보임(그라데이션 그림은 그대로)
        if (!e.StartColor.IsSolidWhite) sb.Append("color_initial_ramp = SubResource(\"").Append(GradientTexture(res, e.StartColor)).Append("\")\n");
        if (!e.ColorOverLife.IsSolidWhite) sb.Append("color_ramp = SubResource(\"").Append(GradientTexture(res, e.ColorOverLife)).Append("\")\n");

        // 그림 프레임(Godot 프레임 = floor(칸 수 × (offset + 수명 비율 × speed)))
        if (!e.Trail && tex.Frames > 1)
        {
            int cells = tex.Columns * tex.Rows;
            double speed = 0, offset = 0;
            switch (e.FrameMode)
            {
                case VfxFrameMode.OverLifetime: speed = (double)tex.Frames / cells; break;
                case VfxFrameMode.Fps: speed = lifeAvg * e.FrameRate / cells; break;
                case VfxFrameMode.Random: offset = (tex.Frames - 0.001) / cells; break;
            }
            if (speed > 0) sb.Append("anim_speed_min = ").Append(Num(speed)).Append("\nanim_speed_max = ").Append(Num(speed)).Append('\n');
            if (offset > 0) sb.Append("anim_offset_max = ").Append(Num(offset)).Append('\n');
        }

        if (e.NoiseStrength > 0)
        {
            double f = e.NoiseFrequency;
            double influence = noise / (noise + moving);
            sb.Append("turbulence_enabled = true\n");
            // Godot 노이즈 칸 = 1 / |셰이더 scale| px, 셰이더 scale = scale^0.25 × 4/10^0.25 − 4 → 칸 64/f px이 되는 scale
            sb.Append("turbulence_noise_scale = ").Append(Num(10 * Math.Pow(1 - f / (4 * VfxSimulation.NoiseCellPixels), 4))).Append('\n');
            sb.Append("turbulence_noise_speed_random = ").Append(Num(f)).Append('\n');
            sb.Append("turbulence_influence_min = ").Append(Num(influence)).Append("\nturbulence_influence_max = ").Append(Num(influence)).Append('\n');
        }

        if (n.Sub is not null)
        {
            sb.Append("sub_emitter_mode = 2\n");
            sb.Append(CultureInfo.InvariantCulture, $"sub_emitter_amount_at_end = {n.SubCount}\n");
        }
        return res.Add("ParticleProcessMaterial", sb.ToString());
    }

    /// <summary>
    /// Godot 끌림 근사(Drag &gt; 0): <see cref="Damping"/> = 속력에서 초당 빼는 양(Drag × 가장 느린 처음 속력 — 그 파티클은 꼭 맞음),
    /// 속력 한도 = <see cref="Fastest"/> × 곡선 + <see cref="Floor"/>(가속 ÷ Drag), 곡선은 수명 비율 t에 e^(−<see cref="Rate"/>·t)(Rate = Drag × 평균 수명).
    /// 바깥 속력(radial_velocity_curve)도 같은 곡선으로 준다. 내보내기와 Godot 미리보기가 같이 쓴다.
    /// </summary>
    internal readonly record struct GodotDrag(double Damping, double Fastest, double Floor, double Rate);

    /// <summary><paramref name="radial"/> = Godot에 쓰는 바깥 속력(<see cref="RadialVelocity"/>).</summary>
    internal static GodotDrag DragCurves(VfxEmitter e, VfxRange radial)
    {
        double lifeAvg = (e.Lifetime.Min + e.Lifetime.Max) / 2;
        double slowest = e.Speed.Min * e.Speed.Max <= 0 ? 0 : Math.Min(Math.Abs(e.Speed.Min), Math.Abs(e.Speed.Max));
        double fastest = Math.Max(Math.Abs(e.Speed.Min), Math.Abs(e.Speed.Max)) + Math.Max(Math.Abs(radial.Min), Math.Abs(radial.Max));
        double accel = Math.Sqrt(e.GravityX * e.GravityX + e.GravityY * e.GravityY)
                       + Math.Max(Math.Abs(e.RadialAccel.Min), Math.Abs(e.RadialAccel.Max)) + Math.Max(Math.Abs(e.TangentialAccel.Min), Math.Abs(e.TangentialAccel.Max));
        return new(e.Drag * slowest, fastest, accel / e.Drag, e.Drag * lifeAvg);
    }

    /// <summary>섞기·프레임: 더하기면 blend_mode add, 프레임이 여럿이면 particles_animation(칸 수). 둘 다 아니면 없음.</summary>
    private static string? CanvasMaterial(Resources res, VfxEmitter e, TextureFile tex)
    {
        bool anim = !e.Trail && tex.Frames > 1, add = e.Blend == VfxBlend.Additive;
        if (!anim && !add) return null;
        var sb = new StringBuilder();
        if (add) sb.Append("blend_mode = 1\n");
        if (anim)
        {
            sb.Append("particles_animation = true\n");
            sb.Append(CultureInfo.InvariantCulture, $"particles_anim_h_frames = {tex.Columns}\n");
            sb.Append(CultureInfo.InvariantCulture, $"particles_anim_v_frames = {tex.Rows}\n");
            sb.Append("particles_anim_loop = ").Append(Bool(e.FrameMode == VfxFrameMode.Fps)).Append('\n');
        }
        return res.Add("CanvasItemMaterial", sb.ToString());
    }

    // ───────────── 모양 ─────────────

    private static void EmissionShape(Resources res, StringBuilder sb, VfxShape s)
    {
        switch (s.Kind)
        {
            case VfxShapeKind.Circle or VfxShapeKind.Ring when s.Radius > 0:
            {
                double inner = s.Kind == VfxShapeKind.Circle ? 0 : s.Radius * (1 - s.Thickness);
                if (s.Arc < 360)
                {
                    Points(res, sb, ArcPoints(s.Radius, inner, s.Angle, s.Arc));
                    return;
                }
                sb.Append("emission_shape = 6\n");
                sb.Append("emission_ring_axis = ").Append(V3(0, 0, 1)).Append('\n');
                sb.Append("emission_ring_height = 0.0\n");
                sb.Append("emission_ring_radius = ").Append(Num(s.Radius)).Append('\n');
                sb.Append("emission_ring_inner_radius = ").Append(Num(inner)).Append('\n');
                return;
            }
            case VfxShapeKind.Box or VfxShapeKind.Line:
            {
                double w = s.Width, h = s.Kind == VfxShapeKind.Line ? 0 : s.Height;
                if (w <= 0 && h <= 0) return;
                double a = ((s.Angle % 180) + 180) % 180;
                if (Math.Abs(a - 90) < 1e-6) (w, h) = (h, w);
                else if (a > 1e-6 && a < 180 - 1e-6)
                {
                    Points(res, sb, BoxPoints(w, h, s.Angle));
                    return;
                }
                sb.Append("emission_shape = 3\n");
                sb.Append("emission_box_extents = ").Append(V3(w / 2, h / 2, 0)).Append('\n');
                return;
            }
        }
    }

    /// <summary>emission points 그림(RGFloat, 1줄 — 점마다 Godot 좌표 x, y)으로 쓴다. 점은 우리 좌표(y 위).</summary>
    private static void Points(Resources res, StringBuilder sb, List<(double X, double Y)> points)
    {
        var bytes = new byte[points.Count * 8];
        for (int i = 0; i < points.Count; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 8), (float)points[i].X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 8 + 4), (float)-points[i].Y);
        }
        var image = new StringBuilder("data = {\n\"data\": PackedByteArray(")
            .AppendJoin(", ", bytes.Select(b => b.ToString(CultureInfo.InvariantCulture)))
            .Append(CultureInfo.InvariantCulture, $"),\n\"format\": \"RGFloat\",\n\"height\": 1,\n\"mipmaps\": false,\n\"width\": {points.Count}\n}}\n");
        string imageId = res.Add("Image", image.ToString());
        string textureId = res.Add("ImageTexture", $"image = SubResource(\"{imageId}\")\n");
        sb.Append("emission_shape = 4\n");
        sb.Append("emission_point_texture = SubResource(\"").Append(textureId).Append("\")\n");
        sb.Append(CultureInfo.InvariantCulture, $"emission_point_count = {points.Count}\n");
    }

    /// <summary>호(원·고리 일부) 안에 넓이로 고르게: 각도는 칸마다 하나씩, 반지름은 황금비로 섞어 줄무늬가 지지 않게.</summary>
    private static List<(double X, double Y)> ArcPoints(double radius, double inner, double angle, double arc)
    {
        var list = new List<(double, double)>(EmissionPoints);
        double golden = (Math.Sqrt(5) - 1) / 2;
        for (int i = 0; i < EmissionPoints; i++)
        {
            double a = (angle + arc * (i + Jitter(i, 1)) / EmissionPoints) * Math.PI / 180;
            double u = (i * golden + Jitter(i, 2) / EmissionPoints) % 1;
            double r = Math.Sqrt(inner * inner + (radius * radius - inner * inner) * u);
            list.Add((r * Math.Cos(a), r * Math.Sin(a)));
        }
        return list;
    }

    /// <summary>돌린 상자(높이 0이면 선) 안에 고르게: 가로세로 비율대로 나눈 칸마다 칸 안 무작위 한 점.</summary>
    private static List<(double X, double Y)> BoxPoints(double w, double h, double angle)
    {
        int cols = h <= 0 ? EmissionPoints : Math.Clamp((int)Math.Round(Math.Sqrt(EmissionPoints * w / Math.Max(h, 1e-9))), 1, EmissionPoints);
        int rows = Math.Max(1, EmissionPoints / cols);
        double c = Math.Cos(angle * Math.PI / 180), s = Math.Sin(angle * Math.PI / 180);
        var list = new List<(double, double)>(cols * rows);
        for (int j = 0; j < rows; j++)
            for (int i = 0; i < cols; i++)
            {
                int k = j * cols + i;
                double x = ((i + Jitter(k, 1)) / cols - 0.5) * w, y = ((j + Jitter(k, 2)) / rows - 0.5) * h;
                list.Add((x * c - y * s, x * s + y * c));
            }
        return list;
    }

    /// <summary>점마다 늘 같은 0~1 수(내보낼 때마다 같은 파일).</summary>
    private static double Jitter(int i, int salt)
    {
        uint x = (uint)i * 0x9E3779B1u ^ (uint)salt * 0x85EBCA77u;
        x ^= x >> 15;
        x *= 0x2C1B3C6Du;
        x ^= x >> 12;
        x *= 0x297A2D39u;
        x ^= x >> 15;
        return (x >> 8) / (double)(1 << 24);
    }

    // ───────────── 곡선·그라데이션 ─────────────

    /// <summary>수명 비율 t(0~1)에 <paramref name="scale"/> × e^(−k·t) + <paramref name="floor"/> — 16점 직선.</summary>
    private static string DecayCurve(Resources res, double k, double scale, double floor)
        => CurveTexture(res, Enumerable.Range(0, 16).Select(i => (i / 15.0, scale * Math.Exp(-k * i / 15.0) + floor)).ToList());

    /// <summary>CurveTexture(Curve 점 사이 직선 — 접선 = 기울기, 모드 linear).</summary>
    private static string CurveTexture(Resources res, List<(double T, double V)> keys)
        => res.Add("CurveTexture", $"curve = SubResource(\"{Curve(res, keys)}\")\n");

    /// <summary>Curve(점 사이 직선 — 접선 = 기울기, 모드 linear).</summary>
    private static string Curve(Resources res, List<(double T, double V)> keys)
    {
        var pts = new List<(double T, double V)>(keys.Count);
        foreach (var k in keys)
            pts.Add(pts.Count > 0 && k.T <= pts[^1].T ? (Math.Min(1, pts[^1].T + 1e-4), k.V) : k);
        double Slope(int a, int b) => pts[b].T > pts[a].T ? (pts[b].V - pts[a].V) / (pts[b].T - pts[a].T) : 0;
        double min = Math.Min(0, pts.Min(p => p.V)), max = Math.Max(1, pts.Max(p => p.V));
        var sb = new StringBuilder();
        if (min != 0) sb.Append("min_value = ").Append(Num(min)).Append('\n');
        if (max != 1) sb.Append("max_value = ").Append(Num(max)).Append('\n');
        sb.Append("_data = [");
        for (int i = 0; i < pts.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            double left = i > 0 ? Slope(i - 1, i) : 0, right = i < pts.Count - 1 ? Slope(i, i + 1) : 0;
            sb.Append(V2(pts[i].T, pts[i].V)).Append(", ").Append(Num(left)).Append(", ").Append(Num(right)).Append(", 1, 1");
        }
        sb.Append(CultureInfo.InvariantCulture, $"]\npoint_count = {pts.Count}\n");
        return res.Add("Curve", sb.ToString());
    }

    private static string GradientTexture(Resources res, VfxGradient g)
        => res.Add("GradientTexture1D", $"gradient = SubResource(\"{Gradient(res, g)}\")\n");

    private static string Gradient(Resources res, VfxGradient g)
    {
        var sb = new StringBuilder();
        sb.Append("offsets = PackedFloat32Array(").AppendJoin(", ", g.Keys.Select(k => Num(k.T))).Append(")\n");
        sb.Append("colors = PackedColorArray(").AppendJoin(", ", g.Keys.Select(k =>
            $"{Num(k.Color.R / 255.0)}, {Num(k.Color.G / 255.0)}, {Num(k.Color.B / 255.0)}, {Num(k.Color.A / 255.0)}")).Append(")\n");
        return res.Add("Gradient", sb.ToString());
    }

    // ───────────── 그림 ─────────────

    /// <summary>
    /// 파티클 그림 PNG: 칸 수 = 프레임 수가 되게 다시 늘어놓는다(Godot는 가로 × 세로 칸 모두를 프레임으로 셈 — 되풀이할 때 빈 칸이 끼지 않게).
    /// <paramref name="aligned"/>면 프레임마다 시계 방향 90°(Godot align_y는 그림 아래쪽을 나아가는 방향으로 — 우리는 오른쪽).
    /// </summary>
    private static TextureFile SpriteTexture(string path, VfxTexture t, bool aligned)
    {
        int count = Math.Max(1, t.FrameCount);
        int fw = aligned ? t.FrameHeight : t.FrameWidth, fh = aligned ? t.FrameWidth : t.FrameHeight;
        if (!aligned && t.Columns * t.Rows == count && t.Sheet.Width == t.Columns * fw && t.Sheet.Height == t.Rows * fh)
            return new TextureFile(path, t.Columns, t.Rows, count, () => t.Sheet);
        int rows = 1;
        for (int r = 1; r * r <= count; r++)
            if (count % r == 0) rows = r;
        int cols = count / rows;
        if (cols * fw > PixelImage.MaxSize)
        {
            cols = (int)Math.Ceiling(Math.Sqrt(count));
            rows = (count + cols - 1) / cols;
        }
        (int c, int r) layout = (cols, rows);
        return new TextureFile(path, cols, rows, count, () =>
        {
            var sheet = new PixelImage(layout.c * fw, layout.r * fh);
            for (int i = 0; i < count; i++)
            {
                var f = t.Frame(i);
                int ox = i % layout.c * fw, oy = i / layout.c * fh;
                for (int y = 0; y < f.Height; y++)
                    for (int x = 0; x < f.Width; x++)
                    {
                        // 시계 방향 90°: 오른쪽 → 아래, 아래 → 왼쪽
                        var (nx, ny) = aligned ? (f.Height - 1 - y, x) : (x, y);
                        sheet.Pixels[(oy + ny) * sheet.Width + ox + nx] = f.Pixels[y * f.Width + x];
                    }
            }
            return sheet;
        });
    }

    /// <summary>
    /// 꼬리 띠 그림(흰색): 가로 = 띠 굵기(Godot 띠 폭 = 그림 가로 px), 세로 = 머리(위) → 끝(아래). 머리에서 TrailWidth px, 끝으로 가며 0까지 가늘어지고
    /// 알파도 0까지(가장자리는 덮인 넓이만큼 — 반 폭 최소 0.6px, 우리 미리보기와 같게).
    /// </summary>
    private static TextureFile TrailTexture(string path, VfxEmitter e)
    {
        double width = e.TrailWidth;
        int w = Math.Max(16, (int)Math.Ceiling(width) + 2), h = 32;
        return new TextureFile(path, 1, 1, 1, () =>
        {
            var img = new PixelImage(w, h);
            for (int y = 0; y < h; y++)
            {
                double v = (y + 0.5) / h, half = Math.Max(0.6, width / 2 * (1 - v));
                for (int x = 0; x < w; x++)
                {
                    double cover = Math.Clamp(half - Math.Abs(x + 0.5 - w / 2.0) + 0.5, 0, 1) * (1 - v);
                    img.Pixels[y * w + x] = new Color32(255, 255, 255, (byte)Math.Round(cover * 255));
                }
            }
            return img;
        });
    }

    private static (double, double) Ordered(double a, double b) => a <= b ? (a, b) : (b, a);

    /// <summary>범위 안 고르게 고른 값의 크기 평균.</summary>
    private static double MeanAbs(VfxRange r)
    {
        double a = r.Min, b = r.Max;
        if (a * b >= 0) return (Math.Abs(a) + Math.Abs(b)) / 2;
        return (a * a + b * b) / (2 * (b - a));
    }
}
