using System.Numerics;

namespace Chickxel.Core.Rig;

/// <summary>만들 동작.</summary>
public enum RigMotion
{
    /// <summary>늘 적어도 한 발은 땅을 짚는 걸음.</summary>
    Walk,
    /// <summary>모든 발이 뜨는 순간이 있는 걸음(두 발 = 달리기, 네발 = 뒷발 둘 → 앞발 둘로 뛰는 걸음).</summary>
    Run,
    /// <summary>서서 숨쉬기: 발은 그린 그대로 두고 윗몸만 내려갔다 올라온다(몸의 한 줄을 접음 — 다리가 없어도 됨).</summary>
    Idle,
}

/// <summary>움직임 설정.</summary>
public sealed record WalkOptions
{
    public RigMotion Motion { get; init; } = RigMotion.Walk;
    public int Frames { get; init; } = 12;
    /// <summary>한 주기(같은 발이 다시 땅을 짚을 때까지, 서 있기는 숨 한 번)의 길이(ms).</summary>
    public int CycleMs { get; init; } = 1000;
    /// <summary>한 주기에 나아갈 거리(다리 길이에 대한 비). 다리가 닿지 않으면 닿는 만큼 줄인다.</summary>
    public float Stride { get; init; } = 1.05f;
    /// <summary>발을 드는 높이(다리 길이에 대한 비, 적어도 1px).</summary>
    public float Lift { get; init; } = 0.15f;
    /// <summary>몸이 들썩이는 높이(px, 가장 낮을 때와 높을 때의 차이). 다리 길이의 1/5(적어도 1px)까지만 쓴다.</summary>
    public int Bob { get; init; } = 1;
    /// <summary>꼬리 끝이 흔들리는 각(도).</summary>
    public float TailSwing { get; init; } = 12;
    /// <summary>팔을 흔드는 각(도).</summary>
    public float ArmSwing { get; init; } = 24;
    /// <summary>먼 다리를 어둡게 하는 정도(0~1, 그림에 먼 다리가 없어 베낄 때).</summary>
    public float FarShade { get; init; } = 0.3f;

    public const int MinFrames = 4, MaxFrames = 32;

    /// <summary>생김새와 동작에 맞는 처음 값(네발 걷기 12장 1초, 두 발 걷기 8장 0.8초).</summary>
    public static WalkOptions For(RigKind kind, int legLength, RigMotion motion = RigMotion.Walk) => (motion, kind) switch
    {
        (RigMotion.Idle, _) => new WalkOptions { Motion = motion, Frames = 8, CycleMs = 1600, Stride = 0, Lift = 0, Bob = 1, ArmSwing = 0 },
        (RigMotion.Run, RigKind.Quadruped) => legLength >= 10
            ? new WalkOptions { Motion = motion, Frames = 8, CycleMs = 480, Stride = 2.2f, Lift = 0.3f, Bob = 2, TailSwing = 16 }
            : new WalkOptions { Motion = motion, Frames = 6, CycleMs = 420, Stride = 1.6f, Lift = 0.25f, Bob = 1, TailSwing = 16 },
        (RigMotion.Run, _) => new WalkOptions { Motion = motion, Frames = 8, CycleMs = 560, Stride = 1.8f, Lift = 0.32f, Bob = 2, ArmSwing = 40 },
        (_, RigKind.Quadruped) => legLength >= 10 ? new WalkOptions() : new WalkOptions { Frames = 8, CycleMs = 800, Stride = 0.85f, Bob = 0 },
        _ => new WalkOptions { Frames = 8, CycleMs = 800, Stride = 1.2f, Lift = 0.14f, Bob = 1 },
    };
}

/// <summary>그림에서 발이 땅에 닿는 곳.</summary>
/// <param name="Drop">발바닥이 땅에서 떠 있는 px(걷는 중인 그림의 든 발 — 짚을 때 그만큼 내림).</param>
/// <param name="Toe">맨 아래 줄에서 가장 앞 픽셀의 앞 모서리 x(뒤꿈치를 들 때 이 점을 축으로 돌아 발이 땅에서 뜨지 않음).</param>
public readonly record struct FootContact(int Drop, float Toe);

/// <summary>한 프레임의 자세: 부위마다 옮긴 관절 자리와, 몸통 열마다 위아래로 옮길 픽셀 수(몸은 돌리지 않고 정수로만 옮겨 얼굴·무늬가 깨지지 않음).</summary>
/// <param name="Fold">서 있기에서 몸을 접는 줄: 이 줄보다 위만 <paramref name="BodyShift"/>만큼 내려와 바로 위 줄을 덮는다(null = 몸 전체가 옮겨짐).</param>
/// <param name="Lean">달릴 때 윗몸을 앞으로 숙인 만큼: 그림의 줄마다 앞(+X)으로 옮길 픽셀 수(null = 숙이지 않음).</param>
public sealed record RigPose(IReadOnlyDictionary<RigPart, Vector2[]> Chains, IReadOnlyList<int> BodyShift, int? Fold = null, IReadOnlyList<int>? Lean = null)
{
    internal int LeanAt(int y) => Lean is { } lean ? lean[Math.Clamp(y, 0, lean.Count - 1)] : 0;
}

/// <summary>한 주기(오른쪽으로 가는 제자리걸음, 서 있기면 숨 한 번).</summary>
/// <param name="Stride">한 주기에 나아가는 정수 px.</param>
/// <param name="Travel">프레임마다 지금까지 나아간 px(<c>Travel[k]</c>만큼 그림을 앞으로 옮기면 짚은 발이 한 픽셀도 미끄러지지 않음).</param>
/// <param name="Crouch">다리가 닿게 몸을 낮춘 px.</param>
/// <param name="Unreached">다리가 닿지 않아 발이 떨어진 (부위, 프레임) 수 — 보폭을 1px까지 줄여도 안 될 때만 0이 아님.</param>
/// <param name="Planted">프레임마다 땅을 짚은 부위.</param>
/// <param name="Stubs">발만 그려진 둥근 캐릭터의 걸음(발 그림을 정수로 옮기기만 하고 굽히지 않음).</param>
public sealed record WalkCycle(IReadOnlyList<RigPose> Poses, int Stride, IReadOnlyList<int> Travel, int Crouch, int Unreached, IReadOnlyList<IReadOnlyList<RigPart>> Planted, bool Stubs);

/// <summary>
/// 걷기 자세 계산. 발이 먼저다: 모든 발이 한 이동표(<see cref="WalkCycle.Travel"/>)를 따라 정수 픽셀로만 움직여 땅을 짚은 동안 미끄러지지 않고,
/// 몸통·엉덩이를 놓은 뒤 무릎·팔꿈치를 거꾸로 푼다(IK). 다리가 닿지 않으면 발을 억지로 당기지 않고 몸을 낮추거나 보폭을 줄여 다시 푼다.
/// </summary>
public static class WalkGait
{
    /// <summary>다리 하나의 걸음: 땅을 짚는 때(0~1), 짚고 있는 비율, 무릎이 굽는 쪽(+1 = 앞), 마지막 마디·발바닥 각도 곡선.</summary>
    private sealed record Step(RigPart Part, float Phase, float Duty, int Bend, (float At, float Angle)[] Shank, (float At, float Angle)[] Sole);

    // 시각은 걸음 안의 자리: 0~1 = 땅을 짚는 동안, 1~2 = 드는 동안(짚는 비율이 달라도 같은 표를 씀). 각도는 수직 아래에서 발끝이 앞으로 향하면 +.
    private static readonly (float, float)[] HindShank = [(0, 12), (0.35f, 5), (0.75f, -6), (1, -18), (1.25f, -32), (1.55f, -8), (1.85f, 16)];
    private static readonly (float, float)[] ForeShank = [(0, 8), (0.35f, 3), (0.75f, -7), (1, -15), (1.25f, -24), (1.55f, -4), (1.85f, 12)];
    private static readonly (float, float)[] PawSole = [(0, 0), (0.8f, 0), (1, -12), (1.25f, -20), (1.6f, -3), (1.85f, 6)];
    private static readonly (float, float)[] FootSole = [(0, 0), (0.75f, 0), (1, -22), (1.25f, -28), (1.6f, 0), (1.85f, 8)];
    private static readonly (float, float)[] RunHindShank = [(0, 18), (0.5f, 0), (1, -34), (1.3f, -58), (1.65f, -10), (1.88f, 22)];
    private static readonly (float, float)[] RunForeShank = [(0, 14), (0.5f, 0), (1, -28), (1.35f, -72), (1.7f, -20), (1.9f, 16)];
    private static readonly (float, float)[] RunSole = [(0, 0), (0.6f, 0), (1, -30), (1.3f, -52), (1.65f, -10), (1.88f, 6)];

    /// <summary>한 동작의 걸음새.</summary>
    /// <param name="Beats">한 주기에 몸이 오르내리는 번수.</param>
    /// <param name="Pelvis">골반이 가장 높은 때.</param>
    /// <param name="Chest">가슴이 가장 높은 때(두 발은 골반과 함께).</param>
    /// <param name="Back">짚는 자리의 가운데를 엉덩이보다 뒤로 미는 만큼(짚은 동안 나아가는 거리에 대한 비 — 달릴 때는 몸 아래를 짚고 뒤로 길게 찬다).</param>
    /// <param name="Early">발을 드는 높이가 일찍 가장 높아지는 정도(1 = 가운데, 작을수록 발을 뗀 직후 — 뒤꿈치가 엉덩이 쪽으로 접힘).</param>
    /// <param name="Elbow">늘 굽히고 있는 팔꿈치 각(도).</param>
    private sealed record Style(Step[] Steps, int Beats, float Pelvis, float Chest, float Back, float Early, float Elbow);

    private static readonly Style WalkFour = new(
        [
            new(RigPart.NearHind, 0, 0.65f, 1, HindShank, PawSole), new(RigPart.NearFore, 0.25f, 0.65f, -1, ForeShank, PawSole),
            new(RigPart.FarHind, 0.5f, 0.65f, 1, HindShank, PawSole), new(RigPart.FarFore, 0.75f, 0.65f, -1, ForeShank, PawSole),
        ], 2, 0.3f, 0.55f, 0, 1, 0);
    private static readonly Style WalkTwo = new([new(RigPart.NearHind, 0, 0.6f, 1, [], FootSole), new(RigPart.FarHind, 0.5f, 0.6f, 1, [], FootSole)], 2, 0.3f, 0.3f, 0, 1, 0);
    // 뒷발 둘이 잇달아, 반 주기 뒤 앞발 둘이 잇달아 짚고, 앞발을 떼면 네 발이 모두 몸 아래에 모여 뜬다
    private static readonly Style RunFour = new(
        [
            new(RigPart.NearHind, 0, 0.29f, 1, RunHindShank, RunSole), new(RigPart.NearFore, 0.4f, 0.29f, -1, RunForeShank, RunSole),
            new(RigPart.FarHind, 0.12f, 0.29f, 1, RunHindShank, RunSole), new(RigPart.FarFore, 0.52f, 0.29f, -1, RunForeShank, RunSole),
        ], 1, 0.7f, 0.1f, 0.06f, 0.85f, 0);
    private static readonly Style RunTwo = new([new(RigPart.NearHind, 0, 0.36f, 1, [], RunSole), new(RigPart.FarHind, 0.5f, 0.36f, 1, [], RunSole)], 2, 0.43f, 0.43f, 0.08f, 0.75f, 62);

    private static Style StyleOf(RigKind kind, RigMotion motion) => (kind, motion) switch
    {
        (RigKind.Quadruped, RigMotion.Run) => RunFour,
        (RigKind.Quadruped, _) => WalkFour,
        (_, RigMotion.Run) => RunTwo,
        _ => WalkTwo,
    };

    /// <summary>다리 길이(엉덩이 → 땅, px) — 보폭·드는 높이의 기준.</summary>
    public static float LegHeight(SpriteRig rig, float ground)
        => MathF.Max(2, ground - (rig.Chain(RigPart.NearHind) ?? rig.Chain(RigPart.FarHind))!.Joints[0].Y);

    /// <param name="rig">오른쪽을 보는 뼈대.</param>
    /// <param name="ground">땅 높이(가장 아래 픽셀 줄의 아래 모서리).</param>
    /// <param name="feet">부위마다 그림에서 땅에 닿는 곳.</param>
    /// <param name="maxCrouch">몸을 낮출 수 있는 한도(px) — 짧은 발이 몸 뒤로 숨지 않게.</param>
    /// <param name="stubs">발만 그려진 둥근 캐릭터: 다리 길이를 따지지 않고 발을 제자리 둘레에서 딛으며, 발을 들 때 몸도 그만큼 올라가 발이 몸에 파묻히지 않는다.</param>
    public static WalkCycle Solve(SpriteRig rig, WalkOptions o, float ground, IReadOnlyDictionary<RigPart, FootContact> feet, int maxCrouch = int.MaxValue, bool stubs = false, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rig);
        ArgumentNullException.ThrowIfNull(o);
        if (rig.FacesLeft) throw new ArgumentException("mirror the rig first", nameof(rig));
        int frames = Math.Clamp(o.Frames, WalkOptions.MinFrames, WalkOptions.MaxFrames);
        float height = LegHeight(rig, ground);
        int wanted = Math.Max(1, (int)MathF.Round(o.Stride * height));
        o = o with { Bob = Math.Clamp(o.Bob, 0, Math.Max(1, (int)(0.2f * height))) };
        int lowest = Math.Max(1, (int)MathF.Round(0.16f * height)) + o.Bob;
        lowest = Math.Min(lowest, Math.Max(0, maxCrouch));
        if (stubs) (lowest, wanted) = (0, Math.Min(wanted, Math.Max(1, (int)((o.Motion == RigMotion.Run ? 2.2f : 1.5f) * height))));
        // 닿지 않는 다리가 적은 쪽이 먼저, 그다음 보폭을 줄이는 것과 몸을 낮추는 것을 함께 저울질한다
        // (몸을 다리 길이의 1/10 낮추는 것 = 보폭을 35% 줄이는 것만큼 나쁨 — 몸이 주저앉으면 다리가 짧아 보임)
        var style = StyleOf(rig.Kind, o.Motion);
        var steps = (o.Motion == RigMotion.Run ? Leap(style.Steps, frames) : style.Steps).Where(s => rig.Chain(s.Part) is not null && rig.IsUsed(s.Part)).ToArray();
        (int Missed, float Cost, int Stride, int Crouch) best = (int.MaxValue, float.MaxValue, wanted, 0);
        for (int stride = wanted; stride >= 1; stride--)
        {
            ct.ThrowIfCancellationRequested();
            // 보폭을 이만큼 줄인 것만으로 이미 찾은 것보다 나쁘면 더 볼 것이 없다
            if (best.Missed == 0 && (float)(wanted - stride) / wanted >= best.Cost) break;
            for (int crouch = 0; crouch <= lowest; crouch++)
            {
                float cost = (float)(wanted - stride) / wanted + 3.5f * crouch / height;
                if (best.Missed == 0 && cost >= best.Cost) break;
                // 그림 자세를 다 만들지 않고 닿지 않는 수만 센다
                int missed = Build(rig, o, style, steps, frames, height, feet, ground, stride, crouch, stubs, best.Missed).Missed;
                if ((missed, cost).CompareTo((best.Missed, best.Cost)) < 0) best = (missed, cost, stride, crouch);
            }
        }
        return Build(rig, o, style, steps, frames, height, feet, ground, best.Stride, best.Crouch, stubs, null).Cycle!;
    }

    /// <summary>
    /// 프레임이 적어도 달리기에 모든 발이 뜬 프레임이 있게(마지막 발이 짚고 나서 주기가 끝나기 전 적어도 한 프레임) 짚는 비율을 줄인다.
    /// 그러다 한 번도 짚지 못하는 발이 생기면 짚기 시작하는 때를 프레임에 맞춘다(4장이면 뒷발 둘이 함께, 앞발 둘이 함께).
    /// </summary>
    private static Step[] Leap(Step[] steps, int frames)
    {
        var cut = Cut(steps);
        return cut.All(Lands) ? cut : Cut([.. steps.Select(s => s with { Phase = MathF.Round(s.Phase * frames) / frames })]);

        Step[] Cut(Step[] all) => [.. all.Select(s => s with { Duty = MathF.Min(s.Duty, 1 - 1f / frames - all.Max(a => a.Phase)) })];
        bool Lands(Step s) => MathF.Ceiling(s.Phase * frames - 1e-4f) - s.Phase * frames < s.Duty * frames - 1e-3f;
    }

    /// <summary>
    /// 서서 숨쉬기: 발과 다리는 그린 그대로(땅에 닿아 있던 발만 짚은 것으로 침), 윗몸만 <paramref name="fold"/> 줄에서 접혀 내려갔다 올라온다. 네발은 가슴이 먼저, 머리가 조금 늦게 움직이고 골반은 가만히 있다.
    /// </summary>
    /// <param name="fold">접는 줄(이보다 위만 내려옴).</param>
    /// <param name="most">내려올 수 있는 한도(px).</param>
    public static WalkCycle Breathe(SpriteRig rig, WalkOptions o, IReadOnlyDictionary<RigPart, FootContact> feet, int fold, int most, bool stubs = false)
    {
        ArgumentNullException.ThrowIfNull(rig);
        ArgumentNullException.ThrowIfNull(o);
        ArgumentNullException.ThrowIfNull(feet);
        if (rig.FacesLeft) throw new ArgumentException("mirror the rig first", nameof(rig));
        int frames = Math.Clamp(o.Frames, WalkOptions.MinFrames, WalkOptions.MaxFrames), depth = Math.Clamp(o.Bob, 0, Math.Max(0, most));
        var spine = rig.Kind == RigKind.Quadruped && rig.Chain(RigPart.Body) is { Joints.Count: >= 3 } b ? b.Joints : null;
        var poses = new RigPose[frames];
        for (int k = 0; k < frames; k++)
        {
            float t = (float)k / frames;
            int Down(float late) => (int)MathF.Floor(depth * (1 - MathF.Cos(2 * MathF.PI * (t - late))) / 2 + 0.5f);
            var shift = new int[rig.Width];
            for (int x = 0; x < shift.Length; x++)
                shift[x] = spine is null || x + 0.5f > (spine[1].X + spine[^1].X) / 2 ? Down(spine is null ? 0 : 0.12f) : x + 0.5f > (spine[0].X + spine[1].X) / 2 ? Down(0) : 0;
            Vector2 Shifted(Vector2 p) => p.Y < fold ? p + new Vector2(0, shift[Math.Clamp((int)MathF.Floor(p.X), 0, rig.Width - 1)]) : p;
            var chains = new Dictionary<RigPart, Vector2[]>();
            foreach (var chain in rig.Chains)
            {
                bool arm = rig.Kind == RigKind.Biped && chain.Part is (RigPart.NearFore or RigPart.FarFore);
                var root = Shifted(chain.Joints[0]);
                chains[chain.Part] = chain.Part == RigPart.Body ? [.. chain.Joints.Select(Shifted)]
                    : chain.Part == RigPart.Tail ? Tail(chain.Joints, root, o, t)
                    : arm ? [.. chain.Joints.Select(j => j + root - chain.Joints[0])]
                    : [.. chain.Joints];
            }
            poses[k] = new RigPose(chains, shift, fold);
        }
        RigPart[] standing = [.. feet.Where(f => f.Value.Drop == 0).Select(f => f.Key)];
        return new WalkCycle(poses, 0, new int[frames], 0, 0, [.. Enumerable.Repeat(standing, frames)], stubs);
    }

    /// <param name="limit">있으면 자세를 만들지 않고 닿지 않는 (다리, 프레임) 수만 센다(이보다 많아지면 그만둠).</param>
    private static (WalkCycle? Cycle, int Missed) Build(SpriteRig rig, WalkOptions o, Style style, Step[] steps, int frames, float height, IReadOnlyDictionary<RigPart, FootContact> feet, float ground, int stride, int crouch, bool stubs, int? limit)
    {
        int lift = Math.Max(1, (int)MathF.Round(o.Lift * height)), unreached = 0;
        if (limit is { } most)
        {
            for (int k = 0; k < frames && unreached <= most; k++)
                foreach (var step in steps)
                {
                    var rest = rig.Chain(step.Part)!.Joints;
                    if (!Leg(rest, step, k, rest[0] + new Vector2(0, stubs ? 0 : ShiftAt(rig, o, style, (float)k / frames, crouch, (int)MathF.Floor(rest[0].X))), out _, out _)) unreached++;
                }
            return (null, unreached);
        }
        var poses = new RigPose[frames];
        var planted = new List<RigPart>[frames];
        var travel = new int[frames];
        var lean = o.Motion == RigMotion.Run && rig.Kind == RigKind.Biped && !stubs ? Leaning(rig) : null;
        for (int k = 0; k < frames; k++)
        {
            travel[k] = Travel(k);
            planted[k] = [];
            float t = (float)k / frames;
            var shift = stubs ? StubShift(k) : [.. Enumerable.Range(0, rig.Width).Select(x => ShiftAt(rig, o, style, t, crouch, x))];
            var chains = new Dictionary<RigPart, Vector2[]>();
            if (rig.Chain(RigPart.Body) is { } body) chains[RigPart.Body] = [.. body.Joints.Select(Shifted)];
            foreach (var step in steps)
            {
                var rest = rig.Chain(step.Part)!.Joints;
                if (!Leg(rest, step, k, Shifted(rest[0]), out var leg, out bool down)) unreached++;
                chains[step.Part] = leg;
                if (down) planted[k].Add(step.Part);
            }
            if (rig.Chain(RigPart.Tail) is { } tail) chains[RigPart.Tail] = Tail(tail.Joints, Shifted(tail.Joints[0]), o, t);
            if (rig.Kind == RigKind.Biped)
            {
                // 팔은 반대쪽 다리와 함께 앞으로(가까운 다리가 짚는 0에서 가까운 팔은 맨 뒤)
                if (rig.Chain(RigPart.NearFore) is { } near) chains[RigPart.NearFore] = Arm(near.Joints, Shifted(near.Joints[0]), o, t + 0.5f, style.Elbow);
                if (rig.Chain(RigPart.FarFore) is { } far) chains[RigPart.FarFore] = Arm(far.Joints, Shifted(far.Joints[0]), o, t, style.Elbow);
            }
            poses[k] = new RigPose(chains, shift, Lean: lean);

            Vector2 Shifted(Vector2 p) => p + new Vector2(lean?[Math.Clamp((int)MathF.Floor(p.Y), 0, rig.Height - 1)] ?? 0, shift[Math.Clamp((int)MathF.Floor(p.X), 0, rig.Width - 1)]);
        }
        return (new WalkCycle(poses, stride, travel, crouch, unreached, planted, stubs), unreached);

        // 누적 이동(정수): 한 주기에 정확히 stride
        int Travel(int k) => (int)Math.Floor((double)k * stride / frames + 0.5);

        // 발이 뜬 만큼 몸도 올린다
        int[] StubShift(int k)
        {
            int up = steps.Length == 0 ? 0 : steps.Max(s => Since(s, k) is var (u, _) && u >= s.Duty - 1e-4f ? Raise((u - s.Duty) / (1 - s.Duty)) : 0) + Hop(k);
            var shift = new int[rig.Width];
            Array.Fill(shift, -up);
            return shift;
        }

        // 발만 있는 캐릭터가 달릴 때 두 발이 다 뜬 동안 몸과 발이 함께 튀어 오르는 만큼
        int Hop(int k) => stubs && o.Motion == RigMotion.Run && steps.All(s => Since(s, k).U >= s.Duty - 1e-4f) ? o.Bob : 0;

        int Raise(float s)
        {
            float sin = MathF.Sin(MathF.PI * MathF.Pow(s, style.Early));
            // 발만 있는 캐릭터의 걷기는 들썩임이 0이면 발을 끌며 걷고, 달리기는 그래도 발을 든다
            return stubs && o.Bob == 0 && o.Motion != RigMotion.Run ? 0 : Math.Max(1, (int)MathF.Round((stubs ? 1 : lift) * sin * sin));
        }

        // 이 발이 마지막으로 땅을 짚은 뒤 지난 비율(0 ≤ u < 1)과, 그때가 앞 주기였는지
        (float U, int Turn) Since(Step step, int k)
        {
            float since = k - step.Phase * frames;
            int turn = since < -1e-4f ? 1 : 0;
            return ((since + turn * frames) / frames, turn);
        }

        bool Leg(IReadOnlyList<Vector2> rest, Step step, int k, Vector2 hip, out Vector2[] posed, out bool down)
        {
            int last = rest.Count - 1;
            var foot = rest[last - 1];
            var (u, turn) = Since(step, k);
            down = u < step.Duty - 1e-4f;
            // 짚는 자리의 가운데는 앞다리 둘·뒷다리 둘이 저마다 함께 쓴다(벌린 걸음으로 그린 그림도 좌우 걸음이 같게).
            // 한 번만 반올림하고 앞 주기는 정수로 빼야 주기가 넘어갈 때도 미끄러지지 않는다
            float middle = stubs ? 0 : Middle(step.Part) - foot.X;
            int landed = (int)MathF.Floor(middle + stride * step.Duty / 2 + stride * step.Phase + 0.5f) - turn * stride;
            var contact = feet.TryGetValue(step.Part, out var known) ? known : new FootContact(0, rest[last].X);
            int drop = contact.Drop;
            float v = down ? u / step.Duty : 1 + (u - step.Duty) / (1 - step.Duty);
            int dx, dy = drop;
            if (down) dx = landed - Travel(k);
            else
            {
                float s = v - 1;
                dx = (int)MathF.Round(landed + stride * s * s * (3 - 2 * s) - Travel(k));
                dy -= Raise(s) + Hop(k);
            }
            if (stubs)
            {
                posed = [.. rest.Select(j => j + new Vector2(dx, dy))];
                return true;
            }
            posed = new Vector2[rest.Count];
            posed[0] = hip;
            var at = foot + new Vector2(dx, dy);
            // 발바닥: 긴 발만 돌리고(5px 이상) 짧은 발은 그대로 옮긴다
            var sole = rest[last] - foot;
            float angle = sole.Length() >= 5 ? Curve(step.Sole, v) * MathF.PI / 180 : 0;
            if (down && angle != 0)
            {
                // 뒤꿈치가 들릴 때는 땅에 닿은 가장 앞 픽셀이 그 자리에 남는다
                var pivot = new Vector2(contact.Toe, ground - drop) - foot;
                at += pivot - Turn(pivot, -angle);
            }
            posed[last - 1] = at;
            posed[last] = at + Turn(sole, -angle);
            var target = at;
            if (rest.Count == 5)
            {
                // 비절·손목 아래 마디는 각도를 먼저 정한다(쉬는 자세의 각도를 가볍게 반영)
                var shank = rest[3] - rest[2];
                float own = Math.Clamp(MathF.Atan2(shank.X, shank.Y) * 180 / MathF.PI, -15, 15) * 0.5f;
                float a = (Curve(step.Shank, v) + own) * MathF.PI / 180;
                target = at - shank.Length() * new Vector2(MathF.Sin(a), MathF.Cos(a));
                posed[2] = target;
            }
            float l1 = Vector2.Distance(rest[0], rest[1]), l2 = Vector2.Distance(rest[1], rest[2]);
            var (knee, reached) = Bend(hip, target, l1, l2, step.Bend);
            posed[1] = knee;
            return reached;
        }

        float Middle(RigPart part)
        {
            bool hind = part is RigPart.NearHind or RigPart.FarHind;
            var pair = steps.Where(s => (s.Part is RigPart.NearHind or RigPart.FarHind) == hind).Select(s => rig.Chain(s.Part)!.Joints).ToList();
            float hip = pair.Average(j => j[0].X), lean = pair.Average(j => j[^2].X - j[0].X);
            return hip + Math.Clamp(lean, -0.03f * height, 0.03f * height) - style.Back * stride * steps[0].Duty;
        }
    }

    /// <summary>두 마디 IK: 가운데 관절 자리. 닿지 않으면 곧게 편 채 false.</summary>
    internal static (Vector2 Knee, bool Reached) Bend(Vector2 hip, Vector2 ankle, float l1, float l2, int bend)
    {
        var d = ankle - hip;
        float length = d.Length();
        if (length < 1e-4f) return (hip + new Vector2(0, l1), false);
        float slack = 1e-3f * (l1 + l2);
        bool reached = length <= l1 + l2 + slack && length >= MathF.Abs(l1 - l2) - slack;
        float a = Math.Clamp((l1 * l1 - l2 * l2 + length * length) / (2 * length), -l1, l1);
        float h = MathF.Sqrt(MathF.Max(0, l1 * l1 - a * a));
        var dir = d / length;
        // 아래로 뻗은 다리에서 (dir.Y, −dir.X)는 앞(+X)
        return (hip + dir * a + new Vector2(dir.Y, -dir.X) * h * bend, reached);
    }

    /// <summary>몸통의 <paramref name="x"/>열을 위아래로 옮길 px: 골반·가슴·머리가 저마다의 때에 오르내리고 그 사이를 부드럽게 잇는다.</summary>
    private static int ShiftAt(SpriteRig rig, WalkOptions o, Style style, float t, int crouch, int x)
    {
        float Up(float peak) => o.Bob * (1 + MathF.Cos(2 * style.Beats * MathF.PI * (t - peak))) / 2;
        if (rig.Kind == RigKind.Biped || rig.Chain(RigPart.Body) is not { Joints.Count: >= 3 } body) return crouch - Round(Up(style.Pelvis));
        float pelvis = Up(style.Pelvis), chest = Up(style.Chest), head = 0.3f * chest + 0.35f * o.Bob;
        var (px, cx, hx) = (body.Joints[0].X, body.Joints[1].X, body.Joints[^1].X);
        float at = Math.Clamp(x, 0, rig.Width - 1) + 0.5f;
        return crouch - Round(at <= cx ? Mix(pelvis, chest, (at - px) / MathF.Max(1, cx - px)) : Mix(chest, head, (at - cx) / MathF.Max(1, hx - cx)));

        static float Mix(float a, float b, float k)
        {
            k = Math.Clamp(k, 0, 1);
            return a + (b - a) * k * k * (3 - 2 * k);
        }
        static int Round(float v) => (int)MathF.Floor(v + 0.5f);
    }

    /// <summary>윗몸 숙이기: 엉덩이 줄까지는 그대로, 어깨(가슴 관절)까지 고르게 앞으로, 그 위(머리)는 함께 — 얼굴이 비뚤어지지 않게.</summary>
    private static int[]? Leaning(SpriteRig rig)
    {
        if (rig.Chain(RigPart.Body) is not { Joints.Count: >= 3 } body) return null;
        float hip = body.Joints[0].Y, neck = MathF.Min(body.Joints[1].Y, hip - 1);
        int top = Enumerable.Range(0, rig.Parts.Count).FirstOrDefault(i => rig.Parts[i] == RigPart.Body) / rig.Width, most = (int)MathF.Round(0.09f * (hip - top));
        return most < 1 ? null : [.. Enumerable.Range(0, rig.Height).Select(y => (int)MathF.Round(most * Math.Clamp((hip - y - 0.5f) / (hip - neck), 0, 1)))];
    }

    private static Vector2[] Tail(IReadOnlyList<Vector2> rest, Vector2 root, WalkOptions o, float t)
    {
        var posed = new Vector2[rest.Count];
        posed[0] = root;
        for (int i = 1; i < rest.Count; i++)
        {
            // 뿌리는 조금, 끝으로 갈수록 크게 그리고 늦게
            float k = rest.Count > 2 ? (i - 1f) / (rest.Count - 2) : 1;
            float angle = o.TailSwing * (0.33f + 0.67f * k) * MathF.Sin(2 * MathF.PI * (t - 0.18f * k)) * MathF.PI / 180;
            posed[i] = posed[i - 1] + Turn(rest[i] - rest[i - 1], angle);
        }
        return posed;
    }

    private static Vector2[] Arm(IReadOnlyList<Vector2> rest, Vector2 shoulder, WalkOptions o, float t, float bent)
    {
        // cos = 1에서 맨 앞. 팔꿈치는 앞으로 나올 때 더 굽는다
        float swing = o.ArmSwing * MathF.Cos(2 * MathF.PI * t), elbow = bent + o.ArmSwing * 0.35f * (1 + MathF.Cos(2 * MathF.PI * (t - 0.06f)));
        var posed = new Vector2[rest.Count];
        posed[0] = shoulder;
        for (int i = 1; i < rest.Count; i++)
            posed[i] = posed[i - 1] + Turn(rest[i] - rest[i - 1], -(swing + (i > 1 ? elbow : 0)) * MathF.PI / 180);
        return posed;
    }

    /// <summary>화면에서 시계 방향으로 돌린다(아래가 +Y).</summary>
    private static Vector2 Turn(Vector2 v, float angle)
    {
        var (s, c) = MathF.SinCos(angle);
        return new Vector2(c * v.X - s * v.Y, s * v.X + c * v.Y);
    }

    /// <summary>되풀이 표(주기 2)를 넘치지 않는 3차 곡선으로 잇는다(Fritsch–Carlson 단조 기울기).</summary>
    internal static float Curve((float At, float Angle)[] keys, float at)
    {
        if (keys.Length == 0) return 0;
        int n = keys.Length;
        int i = n - 1;
        for (int k = 0; k < n; k++)
            if (keys[k].At <= at) i = k;
            else break;
        (float X, float Y) Key(int k)
        {
            int wrap = (int)MathF.Floor((float)k / n);
            var key = keys[k - wrap * n];
            return (key.At + 2 * wrap, key.Angle);
        }
        float Slope(int k)
        {
            var (a, b, c) = (Key(k - 1), Key(k), Key(k + 1));
            float before = (b.Y - a.Y) / (b.X - a.X), after = (c.Y - b.Y) / (c.X - b.X);
            if (before * after <= 0) return 0;
            float w1 = 2 * (c.X - b.X) + (b.X - a.X), w2 = (c.X - b.X) + 2 * (b.X - a.X);
            return (w1 + w2) / (w1 / before + w2 / after);
        }
        var (p, q) = (Key(i), Key(i + 1));
        float h = q.X - p.X, u = (at - p.X) / h, u2 = u * u, u3 = u2 * u;
        return (2 * u3 - 3 * u2 + 1) * p.Y + (u3 - 2 * u2 + u) * h * Slope(i) + (-2 * u3 + 3 * u2) * q.Y + (u3 - u2) * h * Slope(i + 1);
    }
}
