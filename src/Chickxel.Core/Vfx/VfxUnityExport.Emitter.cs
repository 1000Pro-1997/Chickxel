using System.Globalization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

// 방출기 하나 → Unity ParticleSystem(+Renderer) 값. 단위: px ÷ PixelsPerUnit = 유닛, y 위(둘 다 같음), 각도는 반시계 +(Unity z 회전과 같음).
// 배치 모드 Unity 6000.3에서 모듈마다 실제 동작을 재어 맞췄다(아래 주석의 "실측").
public static partial class VfxUnityExport
{
    /// <summary>
    /// 처음 속도를 만드는 방법. Unity 모양 모듈은 자리와 방향을 함께 정하지만 VFX는 방향(Direction ± Spread)이 자리와 따로다.
    /// <list type="bullet">
    /// <item><see cref="Point"/>: 반지름 0.0001 Circle의 호(arc = 2·Spread, z 회전 = Direction − Spread) — 방향이 호 안에서 고르게(정확, 실측).</item>
    /// <item><see cref="Radial"/>: 방향 속력이 없고 바깥 속력만 — 모양의 바깥 방향(Circle은 그대로, Box·Edge는 Spherical Direction 1)에 Start Speed(정확, 실측).</item>
    /// <item><see cref="Omni"/>: Spread 180(모든 방향) — Random Direction 1 + 모양 크기 z 0(평면 안 고른 방향, 실측). 바깥 속력은 Velocity over Lifetime 반지름 속도.</item>
    /// <item><see cref="Cone"/>: 넓은 모양 + 한쪽 방향 — 자리는 모양, 방향 속도는 Velocity over Lifetime의 x·y 두 값 사이 무작위(축마다 따로 고름, 실측)로 부채꼴을 감싼
    /// 사각형(근사: 부채꼴이 아니라 사각형 분포). 축을 방향에 맞추려고 오브젝트를 Direction만큼 돌리고 모양은 반대로 돌린다. 바깥 속력은 Start Speed(모양 바깥 방향).</item>
    /// </list>
    /// </summary>
    internal enum Motion { Point, Radial, Omni, Cone }

    /// <summary>Unity 파티클 회전(빌보드)의 방향 부호: Unity는 +가 화면에서 시계 방향이라 VFX(반시계 +)와 반대.</summary>
    private const double RotationSign = -1;

    /// <summary>Unity 모양 반지름·길이의 최솟값(0이면 Unity가 이 값으로 올림).</summary>
    private const double MinShapeSize = 0.0001;

    internal static Motion MotionOf(VfxEmitter e)
    {
        if (e.Shape.Kind == VfxShapeKind.Point) return Motion.Point;
        if (e.Speed.Min == 0 && e.Speed.Max == 0) return Motion.Radial;
        return e.Spread >= 180 ? Motion.Omni : Motion.Cone;
    }

    /// <summary>
    /// Unity에서 월드 공간으로 시뮬레이션되는지: 리본(TrailRenderer는 늘 월드에 자국), 월드 공간 방출기, 움직인 거리로 방출하는 방출기
    /// (Unity 거리 방출은 월드 시뮬레이션에서만 됨 — 하위 방출 대상은 거리 방출을 쓰지 않음). 내보내기와 Unity 미리보기(<see cref="VfxLook.Unity"/>)가 같이 쓴다.
    /// </summary>
    internal static bool SimulatesInWorld(VfxEmitter e, bool subTarget)
        => e.Kind == VfxEmitterKind.Ribbon || e.WorldSpace || !subTarget && e.RateOverDistance > 0;

    /// <summary>
    /// <see cref="Motion.Cone"/>의 방향 속도(px/s, x = Direction 쪽, y = 그 왼쪽): 부채꼴(각 ±Spread, 속력 Min~Max)을 감싸는 사각형. Unity Velocity over Lifetime은
    /// 축마다 따로 x0~x1, y0~y1 사이 무작위를 고른다(실측).
    /// </summary>
    internal static (double X0, double X1, double Y0, double Y1) ConeVelocityBox(VfxEmitter e)
    {
        double sp = Math.Clamp(e.Spread, 0, 180);
        Span<double> angles = [-sp, 0, sp, -90, 90];
        int count = sp >= 90 ? 5 : 3;
        double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue;
        for (int i = 0; i < count; i++)
            foreach (var s in (ReadOnlySpan<double>)[e.Speed.Min, e.Speed.Max])
            {
                var (vx, vy) = Rotate(s, 0, angles[i]);
                (x0, x1, y0, y1) = (Math.Min(x0, vx), Math.Max(x1, vx), Math.Min(y0, vy), Math.Max(y1, vy));
            }
        return (x0, x1, y0, y1);
    }

    /// <summary>
    /// 모든 방향(<see cref="Motion.Omni"/>) 상자의 근사(px): 긴 변 쪽 선(반 길이 = (긴 변 − 짧은 변)/2)과 짧은 변 절반 반지름의 원 안 흔들기, 세로가 길면 선을 90° 돌림.
    /// </summary>
    internal static (double HalfLength, double Jitter, double Turn) OmniBoxLine(VfxShape s)
    {
        double w = Math.Abs(s.Width), h = Math.Abs(s.Height), turn = 0;
        if (h > w)
        {
            (w, h) = (h, w);
            turn = 90;
        }
        return ((w - h) / 2, h / 2, turn);
    }

    /// <summary>방출기 오브젝트의 z 회전(도): <see cref="Motion.Cone"/>만 방향으로 돌린다(나머지는 0).</summary>
    private static double ChildRotation(VfxEmitter e) => MotionOf(e) == Motion.Cone ? e.Direction : 0;

    private static (double X, double Y) Rotate(double x, double y, double deg)
    {
        double r = deg * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
        return (x * c - y * s, x * s + y * c);
    }

    private static string EmitterSystemYaml(VfxEffect fx, Node n, TexOut tex, string materialGuid, string? trailGuid)
    {
        var e = n.Emitter;
        double u = 1.0 / Math.Max(1, fx.PixelsPerUnit);
        var t = NewSystem(n.Path);
        var motion = MotionOf(e);
        double frame = ChildRotation(e);
        var life = new VfxRange(Math.Max(0.01, Math.Min(e.Lifetime.Min, e.Lifetime.Max)), Math.Max(0.01, Math.Max(e.Lifetime.Min, e.Lifetime.Max)));
        double meanLife = (life.Min + life.Max) / 2;
        const string P = "ParticleSystem.";
        const string I = P + "InitialModule.";
        void Curve(string path, MinMax c) => t.SetBlock(path, MinMaxLines(c));

        // ── 때: 하위 방출 대상은 반복하지 않는다(Birth 하위 방출이 길이마다 다시 터지지 않게). Play On Awake는 Unity 인스펙터가 만드는 Sub Emitter처럼 켜 둔다
        // (Sub Emitter는 스스로 방출하지 않음, 실측).
        t.Set(P + "lengthInSec", Math.Max(0.05, fx.Duration));
        t.Set(P + "looping", fx.Loop && !n.IsSub);
        t.Set(P + "playOnAwake", true);
        Curve(P + "startDelay", MinMax.Constant(n.IsSub ? 0 : Math.Max(0, e.Delay)));
        // 움직인 거리로 방출은 Unity에서 월드 시뮬레이션에서만 되므로 그 방출기는 월드로(내보내기 안내). 모양·처음 속도는 어느 쪽이든 오브젝트 회전을 따른다.
        t.Set(P + "moveWithTransform", SimulatesInWorld(e, n.IsSub) ? 1 : 0);
        t.Set(P + "scalingMode", 0);

        // ── 처음 값
        Curve(I + "startLifetime", MinMax.Range(life, 1));
        Curve(I + "startSpeed", MinMax.Range(motion is Motion.Point or Motion.Omni ? e.Speed : e.RadialSpeed, u));
        bool solid = e.StartColor.Keys.Count == 0 || e.StartColor.Keys.All(k => k.Color == e.StartColor.Keys[0].Color);
        t.SetBlock(I + "startColor", GradientLines(solid ? 0 : 4, e.StartColor));
        // 크기: Unity 빌보드는 정사각형 — 높이를 시작 크기로, 가로세로 비는 Size over Lifetime의 x 축 곱으로(시작 크기 3D는 축마다 따로 무작위라 비가 깨짐, 실측).
        int fw = Math.Max(1, tex.Source.FrameWidth), fh = Math.Max(1, tex.Source.FrameHeight);
        Curve(I + "startSize", MinMax.Range(e.StartSize, fh * u));
        t.Set(I + "size3D", false);
        Curve(I + "startRotation", e.AlignToVelocity ? MinMax.Constant(0) : MinMax.Range(e.StartRotation, RotationSign * Math.PI / 180));
        t.Set(I + "maxNumParticles", Math.Clamp(e.MaxParticles, 1, VfxEmitter.MaxParticlesLimit));
        Curve(I + "gravityModifier", MinMax.Constant(0));

        WriteShape(t, e, motion, frame, u, n.IsSub);
        WriteEmission(t, fx, n);
        WriteVelocity(t, e, motion, frame, u, meanLife);

        // ── 공기 저항: Limit Velocity의 한계 0 + Dampen. Unity Dampen은 초당 30번 기준 (1 − d)배라 v·e^(−Drag·t)가 되려면 d = 1 − e^(−Drag/30)
        // (Drag 항은 속도와 상관없는 감속·제곱 감속이라 쓰지 않음, 실측). Velocity over Lifetime 몫까지 합친 속도에 걸려 그 곡선은 가속처럼 작용한다(실측).
        if (e.Drag > 0)
        {
            t.Set(P + "ClampVelocityModule.enabled", true);
            Curve(P + "ClampVelocityModule.magnitude", MinMax.Constant(0));
            Curve(P + "ClampVelocityModule.drag", MinMax.Constant(0));
            t.Set(P + "ClampVelocityModule.separateAxis", false);
            t.Set(P + "ClampVelocityModule.dampen", 1 - Math.Exp(-e.Drag / 30));
            t.Set(P + "ClampVelocityModule.multiplyDragByParticleSize", false);
            t.Set(P + "ClampVelocityModule.multiplyDragByParticleVelocity", false);
        }

        // ── 늘 주는 가속: Force over Lifetime(월드, 유닛/s² — 정확). 오브젝트를 돌려도 중력은 화면 아래.
        if (e.GravityX != 0 || e.GravityY != 0)
        {
            t.Set(P + "ForceModule.enabled", true);
            Curve(P + "ForceModule.x", MinMax.Constant(e.GravityX * u));
            Curve(P + "ForceModule.y", MinMax.Constant(e.GravityY * u));
            Curve(P + "ForceModule.z", MinMax.Constant(0));
            t.Set(P + "ForceModule.inWorldSpace", true);
        }

        // ── 흔들림: VFX는 자리에 세기·(x·f/64, y·f/64, t·f) Perlin을 더함. Unity Noise(속도처럼 자리에 더함, 실측)의 세기 = 세기/PPU(x·y만),
        // 공간 빈도 = f·PPU/64(유닛당), 흐르는 속도 = f. 잡음 함수가 달라 모양은 근사.
        if (e.NoiseStrength > 0)
        {
            t.Set(P + "NoiseModule.enabled", true);
            Curve(P + "NoiseModule.strength", MinMax.Constant(e.NoiseStrength * u));
            Curve(P + "NoiseModule.strengthY", MinMax.Constant(e.NoiseStrength * u));
            Curve(P + "NoiseModule.strengthZ", MinMax.Constant(0));
            t.Set(P + "NoiseModule.separateAxes", true);
            t.Set(P + "NoiseModule.frequency", Math.Max(1e-4, e.NoiseFrequency / (64 * u)));
            Curve(P + "NoiseModule.scrollSpeed", MinMax.Constant(Math.Max(0, e.NoiseFrequency)));
            t.Set(P + "NoiseModule.damping", false);
            t.Set(P + "NoiseModule.octaves", 1);
            t.Set(P + "NoiseModule.quality", 1);
        }

        // ── 회전 속도(°/s → rad/s, 부호는 시작 회전과 같게)
        if (!e.AlignToVelocity && (e.AngularVelocity.Min != 0 || e.AngularVelocity.Max != 0))
        {
            t.Set(P + "RotationModule.enabled", true);
            Curve(P + "RotationModule.curve", MinMax.Range(e.AngularVelocity, RotationSign * Math.PI / 180));
        }

        // ── 수명에 따른 크기(+ 가로세로 비)
        double aspect = (double)fw / fh;
        bool square = Math.Abs(aspect - 1) < 1e-9;
        if (!square || !e.SizeOverLife.IsConstantOne)
        {
            t.Set(P + "SizeModule.enabled", true);
            if (square) Curve(P + "SizeModule.curve", MinMax.Curve(CurveKeys(e.SizeOverLife, 1)));
            else
            {
                t.Set(P + "SizeModule.separateAxes", true);
                Curve(P + "SizeModule.curve", MinMax.Curve(CurveKeys(e.SizeOverLife, aspect)));
                Curve(P + "SizeModule.y", MinMax.Curve(CurveKeys(e.SizeOverLife, 1)));
                Curve(P + "SizeModule.z", MinMax.Curve(CurveKeys(VfxCurve.Constant(1), 1)));
            }
        }

        // ── 수명에 따른 색(처음 색에 곱함 — Unity도 곱)
        if (!e.ColorOverLife.IsSolidWhite)
        {
            t.Set(P + "ColorModule.enabled", true);
            t.SetBlock(P + "ColorModule.gradient", GradientLines(1, e.ColorOverLife));
        }

        WriteFrames(t, e, tex);
        WriteTrail(t, e, u, meanLife);

        // ── 하위 방출: 자식 시스템을 Sub Emitter로(물려받는 것 없음)
        if (n.Children.Count > 0)
        {
            t.Set(P + "SubModule.enabled", true);
            var lines = new List<string>();
            foreach (var c in n.Children)
            {
                lines.Add("- serializedVersion: 3");
                lines.Add($"  emitter: {{fileID: {Id("system", c.Path).ToString(CultureInfo.InvariantCulture)}}}");
                lines.Add($"  type: {(c.Trigger == VfxSubTrigger.Birth ? 0 : 2)}");
                lines.Add("  properties: 0");
                lines.Add("  emitProbability: 1");
            }
            t.SetBlock(P + "SubModule.subEmitters", lines);
        }

        WriteRenderer(t, e, n, materialGuid, trailGuid);
        return t.ToString();
    }

    /// <summary>
    /// 모양 모듈(<see cref="Motion"/> 참고). <paramref name="frame"/>은 오브젝트 회전(도) — 모양 자리·각도는 그만큼 반대로 돌려 화면에서 같게.
    /// <para>
    /// 하위 방출(<paramref name="sub"/>): Unity는 터뜨릴 때 모양의 z축을 부모 파티클의 진행 방향에 맞추고 y축을 화면 밖(월드 z)으로 둔다(실측) — 그래서 모양을 x축으로 90° 눕혀
    /// 평면(모양 xy)이 화면 평면에 오게 한다. 이때 모양 안의 각도(호 시작·상자 각도)는 월드가 아니라 부모 진행 방향 기준이 된다(근사 — 모든 방향(Spread 180)이면 같음).
    /// </para>
    /// </summary>
    private static void WriteShape(YamlTemplate t, VfxEmitter e, Motion motion, double frame, double u, bool sub)
    {
        const string S = "ParticleSystem.ShapeModule.";
        var s = e.Shape;
        var (ox, oy) = Rotate(s.OffsetX * u, s.OffsetY * u, -frame);
        t.Set(S + "enabled", true);
        t.Set(S + "m_Position", V3(ox, oy, 0));
        double radius = MinShapeSize, thickness = 1, arc = 360, rotation = s.Angle - frame;
        double spherical = 0, randomDir = 0, randomPos = 0;
        int type = 10; // Circle
        // 크기 z 0: 평면 밖 성분을 없앤다(Unity는 무작위 방향에도 모양 크기를 곱하고 다시 늘인다, 실측). x·y는 같은 크기라야 방향이 찌그러지지 않는다.
        var scale = (X: 1.0, Y: 1.0, Z: 0.0);
        switch (s.Kind)
        {
            case VfxShapeKind.Point:
                arc = Math.Clamp(2 * e.Spread, 0, 360);
                rotation = e.Direction - Math.Clamp(e.Spread, 0, 180);
                break;
            case VfxShapeKind.Circle:
            case VfxShapeKind.Ring:
                // Unity Circle의 Radius Thickness = 바깥 둘레에서 안쪽으로의 비율(VFX 고리 두께와 같은 뜻, 넓이 고르게에 가까움 — 실측). 호는 회전한 x축부터 반시계.
                radius = Math.Max(MinShapeSize, s.Radius * u);
                thickness = s.Kind == VfxShapeKind.Circle ? 1 : Math.Clamp(s.Thickness, 0, 1);
                arc = Math.Clamp(s.Arc, 0, 360);
                break;
            case VfxShapeKind.Line:
                // Edge: 길이 2·Radius의 x축 선, 기본 방향은 선에 수직(평면 안).
                type = 12;
                radius = Math.Max(MinShapeSize, s.Width * u / 2);
                spherical = 1;
                break;
            case VfxShapeKind.Box when motion == Motion.Omni:
            {
                // 무작위 방향은 모양 크기(가로≠세로)에 찌그러지므로(실측) Box 대신 긴 변 쪽 Edge + Randomize Position(짧은 변 절반 반지름의 원 안 흔들기)로 근사:
                // 모서리가 둥근 사각형, 가운데가 조금 촘촘함.
                type = 12;
                var (half, jitter, turn) = OmniBoxLine(s);
                rotation += turn;
                radius = Math.Max(MinShapeSize, half * u);
                randomPos = jitter * u;
                break;
            }
            case VfxShapeKind.Box:
                // Box: 크기 = 모양 크기(가로·세로, 두께 0) — 자리는 정확. 방향은 Spherical Direction 1(중심에서 바깥, 크기와 관계없이 정확 — 실측).
                type = 5;
                scale = (Math.Abs(s.Width) * u, Math.Abs(s.Height) * u, 0);
                spherical = 1;
                break;
        }
        if (motion == Motion.Omni) (spherical, randomDir) = (0, 1);
        t.Set(S + "type", type);
        t.SetBlock(S + "radius", ShapeValue(radius));
        t.Set(S + "radiusThickness", thickness);
        t.SetBlock(S + "arc", ShapeValue(arc));
        // Unity 오일러 차례(z → x → y): 평면 안에서 돌린 뒤 하위 방출이면 x축으로 눕힌다.
        t.Set(S + "m_Rotation", V3(sub ? 90 : 0, 0, rotation));
        t.Set(S + "m_Scale", V3(scale.X, scale.Y, scale.Z));
        t.Set(S + "randomDirectionAmount", randomDir);
        t.Set(S + "sphericalDirectionAmount", spherical);
        t.Set(S + "randomPositionAmount", randomPos);
    }

    /// <summary>모양의 반지름·호 값(나눠 내기 모드 Random).</summary>
    private static List<string> ShapeValue(double v) =>
    [
        $"  value: {F(v)}",
        "  mode: 0",
        "  spread: 0",
        "  speed:",
        .. MinMaxLines(MinMax.Constant(1)).Select(l => "  " + l),
    ];

    /// <summary>초당 방출과 순간 방출. 하위 방출 대상은 초당 0 + 0초에 부모가 정한 수(Unity는 촉발마다 그 시스템의 0초 버스트를 터뜨림).</summary>
    private static void WriteEmission(YamlTemplate t, VfxEffect fx, Node n)
    {
        const string E = "ParticleSystem.EmissionModule.";
        var e = n.Emitter;
        t.Set(E + "enabled", true);
        t.SetBlock(E + "rateOverTime", MinMaxLines(MinMax.Constant(n.IsSub ? 0 : Math.Max(0, e.Rate))));
        // 1px마다 → 1유닛마다(× PPU)
        t.SetBlock(E + "rateOverDistance", MinMaxLines(MinMax.Constant(DistanceRate(n) * Math.Max(1, fx.PixelsPerUnit))));
        var bursts = n.IsSub
            ? [new VfxBurst(0, n.SubCount)]
            : e.Bursts.Where(b => b.Count > 0 && b.Time >= 0 && b.Time < fx.Duration).OrderBy(b => b.Time).ToList();
        t.Set(E + "m_BurstCount", bursts.Count);
        if (bursts.Count == 0)
        {
            t.Set(E + "m_Bursts", "[]");
            return;
        }
        var lines = new List<string>();
        foreach (var b in bursts)
        {
            lines.Add("- serializedVersion: 2");
            lines.Add($"  time: {F(b.Time)}");
            lines.Add("  countCurve:");
            lines.AddRange(MinMaxLines(MinMax.Constant(b.Count)).Select(l => "  " + l));
            lines.Add("  cycleCount: 1");
            lines.Add("  repeatInterval: 0.01");
            lines.Add("  probability: 1");
        }
        t.SetBlock(E + "m_Bursts", lines);
    }

    /// <summary>움직인 1px마다 방출 수(하위 방출 대상은 0 — 부모가 정한 수만).</summary>
    private static double DistanceRate(Node n) => n.IsSub ? 0 : Math.Max(0, n.Emitter.RateOverDistance);

    /// <summary>
    /// Velocity over Lifetime: 방향 속도(<see cref="Motion.Cone"/>), 바깥 속도(Radial)와 도는 속도(Orbital — 각속도 rad/s, + 반시계, 실측). 중심 = 모양 중심(Offset).
    /// <para>
    /// 바깥·도는 가속이 있으면: VFX 식대로 대표 파티클 하나(평균 처음 거리·바깥 속력, 공기 저항 포함)를 적분해 극좌표의 바깥 속력 ṙ과 각속도 θ̇를 곡선으로 넣는다
    /// (도는 가속이 쌓은 접선 속도가 바깥으로 날아가게 하는 몫까지 — 각속도만으로는 반지름이 그대로라 맞지 않음). 곡선은 수명 비율 기준이라 시간 = 비율 × 평균 수명(근사),
    /// 범위 값은 최솟값 곡선·최댓값 곡선 사이 무작위.
    /// Limit Velocity Dampen은 VoL 몫까지 합친 속도를 줄여 그만큼 파티클 속도에서 빼므로(실측) 바깥 곡선 = ṙ − 처음 모양 바깥 속력 + 저항 × (r − r₀).
    /// 하위 방출 대상이면 Unity VoL의 중심은 터진 자리가 아니라 방출기 오브젝트 자리다(근사 — 바깥·도는 가속, Omni의 바깥 속력만 해당).
    /// </para>
    /// </summary>
    private static void WriteVelocity(YamlTemplate t, VfxEmitter e, Motion motion, double frame, double u, double meanLife)
    {
        const string V = "ParticleSystem.VelocityModule.";
        bool linear = motion == Motion.Cone;
        bool polar = e.RadialAccel.Min != 0 || e.RadialAccel.Max != 0 || e.TangentialAccel.Min != 0 || e.TangentialAccel.Max != 0;
        // Omni는 처음 속도가 무작위 방향이라 바깥 속력은 VoL이 맡는다.
        bool omniRadial = motion == Motion.Omni && (e.RadialSpeed.Min != 0 || e.RadialSpeed.Max != 0);
        if (!linear && !polar && !omniRadial) return;
        t.Set(V + "enabled", true);
        t.Set(V + "inWorldSpace", false);
        if (linear)
        {
            // 오브젝트를 Direction만큼 돌렸으니 x = 방향, y = 옆. 부채꼴(각 ±Spread, 속력 Min~Max)을 감싸는 사각형.
            var (x0, x1, y0, y1) = ConeVelocityBox(e);
            t.SetBlock(V + "x", MinMaxLines(RangeMode(x0 * u, x1 * u)));
            t.SetBlock(V + "y", MinMaxLines(RangeMode(y0 * u, y1 * u)));
            t.SetBlock(V + "z", MinMaxLines(RangeMode(0, 0)));
        }

        if (polar)
        {
            var s = e.Shape;
            double r0 = s.Kind switch
            {
                VfxShapeKind.Circle => s.Radius * 2 / 3,
                VfxShapeKind.Ring => RingMeanRadius(s.Radius, s.Radius * (1 - Math.Clamp(s.Thickness, 0, 1))),
                VfxShapeKind.Box => Math.Sqrt(s.Width * s.Width + s.Height * s.Height) / Math.Sqrt(12) * 1.15,
                VfxShapeKind.Line => Math.Abs(s.Width) / 4,
                _ => 0,
            };
            static double Mean(VfxRange r) => (r.Min + r.Max) / 2;
            double start = motion == Motion.Point ? Mean(e.Speed) : Mean(e.RadialSpeed);
            double native = motion == Motion.Omni ? 0 : start;
            var lo = Polar(r0, start, native, e.RadialAccel.Min, e.TangentialAccel.Min, Math.Max(0, e.Drag), meanLife, u);
            var hi = Polar(r0, start, native, e.RadialAccel.Max, e.TangentialAccel.Max, Math.Max(0, e.Drag), meanLife, u);
            bool one = e.RadialAccel.IsConstant && e.TangentialAccel.IsConstant;
            t.SetBlock(V + "radial", MinMaxLines(one ? MinMax.Curve(lo.Radial) : MinMax.TwoCurves(lo.Radial, hi.Radial)));
            var orbit = one ? MinMax.Curve(lo.Orbital) : MinMax.TwoCurves(lo.Orbital, hi.Orbital);
            t.SetBlock(V + "orbitalX", MinMaxLines(ZeroLike(orbit)));
            t.SetBlock(V + "orbitalY", MinMaxLines(ZeroLike(orbit)));
            t.SetBlock(V + "orbitalZ", MinMaxLines(orbit));
        }
        else if (omniRadial)
        {
            // 처음 바깥 속력만: 상수 곡선(저항이 있으면 Dampen이 v·e^(−Drag·t)로 줄임 — 위 식에서 ṙ + 저항 × (r − r₀) = 처음 속력).
            t.SetBlock(V + "radial", MinMaxLines(MinMax.Range(e.RadialSpeed, u)));
        }

        if (polar || omniRadial)
        {
            var (ox, oy) = Rotate(e.Shape.OffsetX * u, e.Shape.OffsetY * u, -frame);
            t.SetBlock(V + "orbitalOffsetX", MinMaxLines(MinMax.Constant(ox)));
            t.SetBlock(V + "orbitalOffsetY", MinMaxLines(MinMax.Constant(oy)));
            t.SetBlock(V + "orbitalOffsetZ", MinMaxLines(MinMax.Constant(0)));
        }
    }

    /// <summary>고리(넓이 고르게) 안 점의 평균 거리.</summary>
    private static double RingMeanRadius(double outer, double inner)
        => outer - inner < 1e-9 ? outer : 2.0 / 3 * (outer * outer * outer - inner * inner * inner) / (outer * outer - inner * inner);

    /// <summary>
    /// 대표 파티클의 극좌표 움직임(VFX 적분: 바깥 가속 <paramref name="ra"/>, 반시계 접선 가속 <paramref name="ta"/>, 공기 저항 v·e^(−drag·dt)).
    /// 처음 거리 <paramref name="r0"/>(px), 처음 바깥 속력 <paramref name="vr0"/>. 돌려주는 곡선(수명 비율 8점): 바깥 = Unity Radial 값(유닛/s), 도는 = 각속도(rad/s).
    /// </summary>
    private static (List<UKey> Radial, List<UKey> Orbital) Polar(double r0, double vr0, double nativeVr, double ra, double ta, double drag, double meanLife, double u)
    {
        const int steps = 800, samples = 8;
        double dt = meanLife / steps;
        var r = new double[steps + 1];
        var th = new double[steps + 1];
        double x = Math.Max(r0, 1e-3), y = 0, vx = vr0, vy = 0, angle = 0;
        r[0] = x;
        double damp = Math.Exp(-drag * dt);
        for (int i = 1; i <= steps; i++)
        {
            double d = Math.Sqrt(x * x + y * y);
            double rx = d > 1e-9 ? x / d : 1, ry = d > 1e-9 ? y / d : 0;
            vx = (vx + (ra * rx - ta * ry) * dt) * damp;
            vy = (vy + (ra * ry + ta * rx) * dt) * damp;
            x += vx * dt;
            y += vy * dt;
            r[i] = Math.Sqrt(x * x + y * y);
            double a = Math.Atan2(y, x), delta = a - angle;
            while (delta > Math.PI) delta -= 2 * Math.PI;
            while (delta < -Math.PI) delta += 2 * Math.PI;
            th[i] = th[i - 1] + delta;
            angle = a;
        }
        var radial = new List<(double, double)>(samples);
        var orbital = new List<(double, double)>(samples);
        for (int k = 0; k < samples; k++)
        {
            double tau = k / (double)(samples - 1);
            int i = (int)Math.Round(tau * steps), a = Math.Max(0, i - 1), b = Math.Min(steps, i + 1);
            double rdot = (r[b] - r[a]) / ((b - a) * dt), thdot = (th[b] - th[a]) / ((b - a) * dt);
            radial.Add((tau, (rdot - nativeVr + drag * (r[i] - r[0])) * u));
            orbital.Add((tau, thdot));
        }
        return (LinearKeys(radial), LinearKeys(orbital));
    }

    /// <summary>두 상수 사이 모드(같은 값이어도 — Unity는 x·y·z가 같은 모드여야 모듈을 쓴다, 실측).</summary>
    private static MinMax RangeMode(double a, double b) => new(3, b, a, [new(0, 1, 0, 0), new(1, 1, 0, 0)], [new(0, 0, 0, 0), new(1, 0, 0, 0)]);

    /// <summary>같은 모드의 0(같은 묶음의 다른 축용).</summary>
    private static MinMax ZeroLike(MinMax c) => c.State switch
    {
        1 => MinMax.Curve(LinearKeys([(0, 0), (1, 0)])),
        2 => new MinMax(2, 0, 0, LinearKeys([(0, 0), (1, 0)]), LinearKeys([(0, 0), (1, 0)])),
        3 => RangeMode(0, 0),
        _ => MinMax.Constant(0),
    };

    /// <summary>
    /// Texture Sheet Animation(그림 프레임이 여럿일 때): 칸 = 다시 늘어놓은 시트(빈 칸 없음). 수명 동안 = Frame over Time 0→1 직선(Unity는 값 × 칸 수의 내림),
    /// 초당 = FPS 모드(되풀이), 무작위 = Start Frame 0~1 무작위(값은 칸 수에 대한 비율 — Unity 저장 값, 실측).
    /// </summary>
    private static void WriteFrames(YamlTemplate t, VfxEmitter e, TexOut tex)
    {
        const string T = "ParticleSystem.UVModule.";
        if (tex.Columns * tex.Rows <= 1) return;
        t.Set(T + "enabled", true);
        t.Set(T + "mode", 0);
        t.Set(T + "tilesX", tex.Columns);
        t.Set(T + "tilesY", tex.Rows);
        t.Set(T + "animationType", 0);
        t.Set(T + "cycles", 1);
        const double almostOne = 0.9999;
        switch (e.FrameMode)
        {
            case VfxFrameMode.Fps:
                t.Set(T + "timeMode", 2);
                t.Set(T + "fps", Math.Max(0.01, e.FrameRate));
                t.SetBlock(T + "frameOverTime", MinMaxLines(MinMax.Constant(0)));
                t.SetBlock(T + "startFrame", MinMaxLines(MinMax.Constant(0)));
                break;
            case VfxFrameMode.Random:
                t.Set(T + "timeMode", 0);
                t.SetBlock(T + "frameOverTime", MinMaxLines(MinMax.Constant(0)));
                t.SetBlock(T + "startFrame", MinMaxLines(MinMax.Range(0, almostOne)));
                break;
            default:
                t.Set(T + "timeMode", 0);
                t.SetBlock(T + "frameOverTime", MinMaxLines(MinMax.Curve(LinearKeys([(0, 0), (1, almostOne)]))));
                t.SetBlock(T + "startFrame", MinMaxLines(MinMax.Constant(0)));
                break;
        }
    }

    /// <summary>
    /// 꼬리(Trails, Particles 모드): 굵기 = 앞쪽 TrailWidth px → 끝 0(파티클 크기와 무관), 파티클 색을 따르고 꼬리 끝으로 알파 0.
    /// Unity 꼬리 수명은 파티클 수명에 대한 비율이라 TrailLifetime ÷ 평균 수명(근사, 최대 1).
    /// </summary>
    private static void WriteTrail(YamlTemplate t, VfxEmitter e, double u, double meanLife)
    {
        const string T = "ParticleSystem.TrailModule.";
        if (!e.Trail) return;
        t.Set(T + "enabled", true);
        t.Set(T + "mode", 0);
        t.Set(T + "ratio", 1);
        t.SetBlock(T + "lifetime", MinMaxLines(MinMax.Constant(Math.Clamp(e.TrailLifetime / meanLife, 0.001, 1))));
        t.Set(T + "minVertexDistance", u);
        t.Set(T + "textureMode", 0);
        t.Set(T + "worldSpace", e.WorldSpace);
        t.Set(T + "dieWithParticles", true);
        t.Set(T + "sizeAffectsWidth", false);
        t.Set(T + "sizeAffectsLifetime", false);
        t.Set(T + "inheritParticleColor", true);
        t.SetBlock(T + "widthOverTrail", MinMaxLines(MinMax.Curve(LinearKeys([(0, Math.Max(0, e.TrailWidth) * u), (1, 0)]))));
        t.SetBlock(T + "colorOverTrail", GradientLines(1, VfxGradient.Of(new(0, Color32.White), new(1, new Color32(255, 255, 255, 0)))));
    }

    /// <summary>
    /// 렌더러: 빌보드(2D 직교 카메라에서 평면), 정렬 순서 = Order, 같은 순서 안에서는 목록 뒤 방출기가 위(Sorting Fudge가 작을수록 앞), 파티클은 새것이 위(Youngest in Front).
    /// 큰 파티클이 화면 비율로 잘리지 않게 Max Particle Size를 넉넉히. 나아가는 방향으로 돌리기는 늘인 빌보드(길이 배율 1, 속도 배율 0 — 늘이지 않고 방향만, 자유 늘이기).
    /// </summary>
    private static void WriteRenderer(YamlTemplate t, VfxEmitter e, Node n, string materialGuid, string? trailGuid)
    {
        const string R = "ParticleSystemRenderer.";
        var mats = new List<string> { $"- {{fileID: 2100000, guid: {materialGuid}, type: 2}}" };
        if (trailGuid is not null) mats.Add($"- {{fileID: 2100000, guid: {trailGuid}, type: 2}}");
        t.SetBlock(R + "m_Materials", mats);
        t.Set(R + "m_SortingOrder", e.Order);
        t.Set(R + "m_SortingFudge", -n.Index);
        t.Set(R + "m_SortMode", 3);
        t.Set(R + "m_MaxParticleSize", 100);
        if (e.AlignToVelocity)
        {
            // 자유 늘이기 + 늘인 방향으로 돌리기: 그림 x(가로 크기)가 속도 쪽에 놓이지만 180° 뒤집혀 있어(실측) U·V를 뒤집는다.
            t.Set(R + "m_RenderMode", 1);
            t.Set(R + "m_LengthScale", 1);
            t.Set(R + "m_VelocityScale", 0);
            t.Set(R + "m_CameraVelocityScale", 0);
            t.Set(R + "m_FreeformStretching", true);
            t.Set(R + "m_RotateWithStretchDirection", true);
            t.Set(R + "m_Flip", V3(1, 1, 0));
        }
    }
}
