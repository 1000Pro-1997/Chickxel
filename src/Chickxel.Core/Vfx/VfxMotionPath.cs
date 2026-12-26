namespace Chickxel.Core.Vfx;

/// <summary>미리보기·굽기에서 효과를 움직여 보는 길(끌지 않아도 궤적·먼지·잔상이 보이게).</summary>
public enum VfxMotion
{
    /// <summary>제자리.</summary>
    None,
    /// <summary>칼 휘두르기: 손 자리에서 칼 방향(회전)이 위 뒤 → 아래 앞으로 빠르게 돈다. 리본은 모양 옮김(칼 길이)으로 칼끝을 따른다.</summary>
    Swing,
    /// <summary>대시: 왼쪽에서 오른쪽으로 빠르게 미끄러졌다 멈춘다.</summary>
    Dash,
    /// <summary>원: 반시계로 계속 돈다(회전 = 나아가는 방향).</summary>
    Circle,
    /// <summary>걷기: 왼쪽에서 오른쪽으로 고르게 걷는다(병아리는 걸은 거리대로 다리를 움직임).</summary>
    Walk,
}

/// <summary>
/// <see cref="VfxMotion"/>의 길: 시간(초)마다 효과 자리(px, y 위 +)와 회전(°). 길은 <see cref="Period"/>초마다 되풀이되고,
/// <see cref="Continuous"/>가 아니면 한 바퀴가 끝날 때 처음 자리로 곧바로 돌아간다(<see cref="Step"/>가 순간 이동으로 처리).
/// 빠르기(배 — <see cref="MinSpeed"/>~<see cref="MaxSpeed"/>)는 길 시간 = 시간 × 빠르기로 길 전체(걷는 빠르기·휘두르는 빠르기·대시·원)를 빠르거나 느리게 한다.
/// </summary>
public static class VfxMotionPath
{
    /// <summary>길 크기의 기본 = 미리보기 병아리(마을 병아리, 16px)의 크기 — 걷기는 초당 32px(마을의 걸음과 비슷).</summary>
    public const double DefaultSize = 16;
    /// <summary>미리보기 빠르기(배)의 범위.</summary>
    public const double MinSpeed = 0.25, MaxSpeed = 3;

    /// <summary>빠르기를 범위 안으로(유한하지 않으면 1).</summary>
    public static double ClampSpeed(double speed) => double.IsFinite(speed) ? Math.Clamp(speed, MinSpeed, MaxSpeed) : 1;

    /// <summary>정지 그림(썸네일)에 쓸 시각(초): 궤적·먼지·잔상이 잘 보이는 때. 제자리는 0.</summary>
    public static double ShowcaseTime(VfxMotion kind, double speed = 1) => kind switch
    {
        VfxMotion.Swing => 0.2,
        VfxMotion.Dash => 0.32,
        VfxMotion.Circle => 0.9,
        VfxMotion.Walk => 1.2,
        _ => 0,
    } / ClampSpeed(speed);

    /// <summary>되풀이 길이(초). 제자리는 0.</summary>
    public static double Period(VfxMotion kind, double speed = 1) => BasePeriod(kind) / ClampSpeed(speed);

    private static double BasePeriod(VfxMotion kind) => kind switch
    {
        VfxMotion.Swing => 0.8,
        VfxMotion.Dash => 1.0,
        VfxMotion.Circle => 1.2,
        VfxMotion.Walk => 2.0,
        _ => 0,
    };

    /// <summary>한 바퀴 끝과 처음이 이어지는 길(원)인지.</summary>
    public static bool Continuous(VfxMotion kind) => kind is VfxMotion.None or VfxMotion.Circle;

    private static double Size(double size) => double.IsFinite(size) && size > 0 ? size : DefaultSize;

    /// <summary>휘두를 때 손이 칼 쪽으로 따라 나가는 거리(px).</summary>
    public static double SwingReach(double size) => Size(size) * 0.15;

    /// <summary>대시의 0~1 진행(부드럽게 멈춤): 길 시간 <paramref name="p"/>초(바퀴 안).</summary>
    private static double DashEase(double p)
    {
        double u = Math.Clamp(p / 0.35, 0, 1);
        return 1 - (1 - u) * (1 - u) * (1 - u);
    }

    /// <summary>
    /// <paramref name="t"/>초의 자리와 회전. <paramref name="size"/> = 대상(캐릭터) 크기(px, 기본 16) — 길의 폭이 이에 맞춰진다.
    /// </summary>
    public static (double X, double Y, double Rot) At(VfxMotion kind, double t, double size, double speed = 1)
    {
        double period = BasePeriod(kind);
        if (period <= 0 || !double.IsFinite(t)) return (0, 0, 0);
        size = Size(size);
        t *= ClampSpeed(speed);
        double p = t - Math.Floor(t / period) * period;
        switch (kind)
        {
            case VfxMotion.Swing:
            {
                // 0.24초에 135° → −75°(부드럽게 빨라졌다 느려짐), 손은 칼 쪽으로 조금 따라 나감
                double u = Math.Clamp(p / 0.24, 0, 1), e = u * u * (3 - 2 * u);
                double a = 135 - 210 * e, rad = a * (Math.PI / 180), reach = SwingReach(size);
                return (Math.Cos(rad) * reach, Math.Sin(rad) * reach, a);
            }
            case VfxMotion.Dash:
                return (-1.5 * size + 3 * size * DashEase(p), 0, 0);
            case VfxMotion.Circle:
            {
                double a = p / period * 2 * Math.PI, r = size;
                return (Math.Cos(a) * r, Math.Sin(a) * r, a * (180 / Math.PI) + 90);
            }
            case VfxMotion.Walk:
                // 고르게 걷기(들썩임은 병아리의 걷기 그림이 함 — 발밑 = 땅)
                return (-2 * size + 4 * size * (p / period), 0, 0);
            default:
                return (0, 0, 0);
        }
    }

    /// <summary>
    /// <paramref name="t"/>초까지 길을 따라 걸은 거리(px): 이어지지 않는 길은 이번 바퀴 처음부터, 원은 처음부터 모두. 걷기 그림 칸을 고르는 데 쓴다(빠르기를 바꿔도 발이 맞음).
    /// </summary>
    public static double Distance(VfxMotion kind, double t, double size, double speed = 1)
    {
        double period = BasePeriod(kind);
        if (period <= 0 || !double.IsFinite(t)) return 0;
        size = Size(size);
        t = Math.Max(0, t * ClampSpeed(speed));
        double p = t - Math.Floor(t / period) * period;
        return kind switch
        {
            VfxMotion.Dash => 3 * size * DashEase(p),
            VfxMotion.Circle => t / period * 2 * Math.PI * size,
            VfxMotion.Walk => 4 * size * (p / period),
            _ => 0,
        };
    }

    /// <summary><paramref name="t"/>초에 나아가는 빠르기(px/s, y 위 +) — 바퀴 안에서 잰다(처음으로 돌아가는 순간 이동은 빼고).</summary>
    public static (double Vx, double Vy) Velocity(VfxMotion kind, double t, double size, double speed = 1)
    {
        double period = Period(kind, speed);
        if (period <= 0 || !double.IsFinite(t)) return (0, 0);
        const double h = 1e-3;
        double p = t - Math.Floor(t / period) * period;
        double t0 = p >= h ? t - h : t, t1 = t0 + h;
        var a = At(kind, t0, size, speed);
        var b = At(kind, t1, size, speed);
        return ((b.X - a.X) / h, (b.Y - a.Y) / h);
    }

    /// <summary>
    /// <paramref name="sim"/>을 <paramref name="dt"/>초 진행하며 효과를 길 위로 옮긴다(길 시간 = <see cref="VfxSimulation.Time"/> × <paramref name="speed"/> — 다시 시작하면 길도 처음부터).
    /// 1/60초 이하로 나눠 길을 따라가고, 이어지지 않는 길은 바퀴가 넘어갈 때 순간 이동한다. 제자리면 그냥 진행한다.
    /// (<paramref name="baseX"/>, <paramref name="baseY"/>)는 길의 기준 자리. <paramref name="character"/>를 주면 나눈 걸음마다 미리보기 병아리
    /// (<see cref="VfxPreviewCharacter.Frame"/> — 휘두르기면 그 소품을 듦)를 시뮬레이션의 대상 그림으로 넣는다(잔상이 걷는 병아리).
    /// </summary>
    public static void Step(VfxSimulation sim, VfxMotion kind, double size, double dt, double baseX = 0, double baseY = 0, double speed = 1,
        VfxPreviewProp? character = null)
    {
        ArgumentNullException.ThrowIfNull(sim);
        if (!(dt > 0) || !double.IsFinite(dt)) return;
        speed = ClampSpeed(speed);
        double period = Period(kind, speed);
        if (period <= 0)
        {
            if (character is { } still) sim.Actor = VfxPreviewCharacter.Frame(kind, sim.Time + dt, speed, size, still);
            sim.OriginX = baseX;
            sim.OriginY = baseY;
            sim.Step(dt);
            return;
        }
        int n = Math.Max(1, (int)Math.Ceiling(dt / VfxSimulation.MaxSubstep - 1e-9));
        double start = sim.Time;
        if (start <= 0)
        {
            // 처음(또는 다시 시작한 뒤)에는 길의 시작 자리로 곧바로 — 그 전 자리에서 끌려오지 않게
            var (sx, sy, sr) = At(kind, 0, size, speed);
            sim.Teleport(baseX + sx, baseY + sy, sr);
        }
        for (int k = 1; k <= n; k++)
        {
            double t0 = sim.Time, t1 = k == n ? start + dt : start + dt * k / n;
            if (!Continuous(kind) && Math.Floor(t1 / period) > Math.Floor(t0 / period))
            {
                var (jx, jy, jr) = At(kind, Math.Floor(t1 / period) * period, size, speed);
                sim.Teleport(baseX + jx, baseY + jy, jr);
            }
            var (x, y, r) = At(kind, t1, size, speed);
            sim.OriginX = baseX + x;
            sim.OriginY = baseY + y;
            sim.OriginRotation = r;
            if (character is { } prop) sim.Actor = VfxPreviewCharacter.Frame(kind, t1, speed, size, prop);
            sim.Step(t1 - t0);
        }
    }
}
