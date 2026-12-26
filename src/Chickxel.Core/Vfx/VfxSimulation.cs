using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>월드 좌표(px, y 위 +) 사각형. 빈 범위는 <see cref="Empty"/>(Min &gt; Max).</summary>
public readonly record struct VfxBounds(double MinX, double MinY, double MaxX, double MaxY)
{
    public static VfxBounds Empty => new(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity);

    public bool IsEmpty => !(MaxX >= MinX && MaxY >= MinY);
    public double Width => IsEmpty ? 0 : MaxX - MinX;
    public double Height => IsEmpty ? 0 : MaxY - MinY;

    public VfxBounds Union(VfxBounds o)
        => o.IsEmpty ? this : IsEmpty ? o : new(Math.Min(MinX, o.MinX), Math.Min(MinY, o.MinY), Math.Max(MaxX, o.MaxX), Math.Max(MaxY, o.MaxY));

    public VfxBounds Include(double minX, double minY, double maxX, double maxY)
        => Union(new VfxBounds(minX, minY, maxX, maxY));
}

/// <summary>
/// 잔상 파티클이 뜨는 대상의 지금 그림(<see cref="VfxBuiltinTextures.Actor"/>): 그림, 그림 안 중심점(px, 왼쪽 위 원점·아래 +y),
/// 월드 회전(°, 반시계 +), 크기(음수 = 뒤집기). 파티클은 태어날 때의 이 기록을 그대로 쥐므로, 넘긴 뒤 그림을 고치지 말고 새 기록을 넘긴다.
/// </summary>
public sealed record VfxActorFrame(PixelImage Image, double PivotX, double PivotY, double Rotation, double ScaleX, double ScaleY);

/// <summary>파티클 하나(방출기 풀의 칸). 자리는 월드 방출기면 월드 px, 아니면 효과 자리·회전에서 본 거리(효과를 따라 돎).</summary>
internal struct VfxParticle
{
    public double X, Y, Vx, Vy;
    public double Age, Life;
    /// <summary>회전(°)과 회전 속도(°/s).</summary>
    public double Rotation, AngularVelocity;
    public double Size;
    public double RadialAccel, TangentialAccel;
    /// <summary>엔진 모습의 늘 바깥으로 미는 속력(px/s — Godot radial_velocity·Unity Velocity over Lifetime 반지름 속도, 공기 저항으로 줄어듦). 만든 그대로는 0.</summary>
    public double RadialVel;
    /// <summary>방사·접선 가속의 중심. <see cref="CenterFollowsOrigin"/>면 효과 위치에서의 거리(월드 방출기에서 효과를 따라 움직임).</summary>
    public double CenterX, CenterY;
    public bool CenterFollowsOrigin;
    public Color32 Color;
    /// <summary>무작위 프레임 고르기용 0~1.</summary>
    public double FrameU;
    /// <summary>꼬리 기록 칸(없으면 −1)과 마지막으로 기록한 나이.</summary>
    public int Trail;
    public double TrailAge;
    /// <summary>태어난 작은 걸음 번호(그 걸음에서는 다시 움직이지 않음).</summary>
    public long Born;
    /// <summary>잔상 방출기: 태어날 때 뜬 대상 그림.</summary>
    public VfxActorFrame? Actor;
}

/// <summary>
/// VFX 미리보기·굽기용 CPU 시뮬레이션. 같은 시드면 늘 같은 결과(공유 무작위 없음). 걸음은 안에서 1/60초 이하로 나눈다.
/// 효과(<see cref="Effect"/>)를 고치면 다음 걸음부터 바로 반영된다(방출기를 더하고 빼도 남은 파티클은 이어짐).
/// 흔들림 노이즈 마당: 자리 (x, y)·시간 t에서 노이즈 좌표 (x·f/<see cref="NoiseCellPixels"/>, y·f/<see cref="NoiseCellPixels"/>, t·f) — f = 빈도.
/// </summary>
public sealed partial class VfxSimulation
{
    /// <summary>가장 긴 작은 걸음(초).</summary>
    public const double MaxSubstep = 1.0 / 60;
    /// <summary>흔들림 빈도 1일 때 노이즈 한 칸의 크기(px).</summary>
    public const double NoiseCellPixels = 64;
    private const int MaxTrailPoints = 48;
    /// <summary>작은 걸음 하나에서 효과가 돌 수 있는 가장 큰 각(°) — 휘두르기 리본이 곧은 토막으로 보이지 않게 걸음을 더 나눈다.</summary>
    private const double MaxSubstepDegrees = 6;
    /// <summary>리본 점: 초당 최대 기록 수(작은 걸음이 가장 잘게 나뉠 때), 한 리본의 최대 점 수, 새 점을 남기는 앞쪽 이동 거리(px).</summary>
    private const int RibbonPointsPerSecond = 480, MaxRibbonPoints = 2408;
    private const double RibbonPointSpacing = 2;

    private VfxEffect _effect;
    private readonly List<EmitterState> _states = [];
    private double _prevOriginX, _prevOriginY, _prevRotation;
    private long _stepId;

    public VfxSimulation(VfxEffect effect, int seed = 1)
    {
        ArgumentNullException.ThrowIfNull(effect);
        _effect = effect;
        Seed = seed;
        Sync();
    }

    /// <summary>시뮬레이션하는 효과. 바꾸면(되돌리기 등) 같은 차례의 방출기 파티클을 이어 간다.</summary>
    public VfxEffect Effect
    {
        get => _effect;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _effect = value;
            Sync();
        }
    }

    /// <summary>방출기 <paramref name="emitter"/>(목록 차례)의 살아 있는 파티클(저장 좌표).</summary>
    internal ReadOnlySpan<VfxParticle> ParticlesOf(int emitter)
    {
        Sync();
        var s = _states[emitter];
        return s.Particles.AsSpan(0, s.Count);
    }

    /// <summary>방출기 <paramref name="emitter"/>의 리본 점 수(오래된 점부터 시간이 지나면 빠짐).</summary>
    internal int RibbonPointCount(int emitter)
    {
        Sync();
        return _states[emitter].RibCount;
    }

    /// <summary>방출기 <paramref name="emitter"/>의 리본 점 <paramref name="k"/>(0 = 가장 오래된, 저장 좌표)와 기록 시각.</summary>
    internal (double X, double Y, double Time) RibbonPoint(int emitter, int k)
    {
        var s = _states[emitter];
        int at = RibAt(s, k);
        return (s.RibX[at], s.RibY[at], s.RibT[at]);
    }

    public int Seed { get; }

    /// <summary>시작(또는 <see cref="Restart"/>)부터 흐른 시간(초).</summary>
    public double Time { get; private set; }

    /// <summary>효과의 월드 위치(px, y 위 +). 걸음 사이에 옮기면 그 걸음 동안 고르게 옮겨 간 것으로 본다.</summary>
    public double OriginX { get; set; }
    public double OriginY { get; set; }

    /// <summary>
    /// 효과의 회전(°, 반시계 +). 모양(옮김 포함)·방향·따라 움직이는 파티클과 리본을 효과 자리를 축으로 돌린다(중력은 월드 그대로).
    /// 걸음 사이에 바꾸면 그 걸음 동안 짧은 쪽으로 고르게 돈 것으로 본다.
    /// </summary>
    public double OriginRotation { get; set; }

    /// <summary>잔상 방출기(<see cref="VfxBuiltinTextures.Actor"/>)가 뜰 대상 그림. 없으면 잔상 방출기는 방출하지 않는다.</summary>
    public VfxActorFrame? Actor { get; set; }

    /// <summary>끄면 새 방출(초당·거리·순간 방출, 리본 앞쪽 자람)이 모두 멈춘다. 살아 있는 파티클과 리본은 수명대로 사라진다.</summary>
    public bool Emitting { get; set; } = true;

    private VfxLook _look;
    /// <summary>엔진 모습에서 0초 순간 방출을 이미 냈는지(<see cref="Prime"/>).</summary>
    private bool _primed;
    /// <summary>처음(시간 0부터) 걸음이 끝나는 시각 — Unity 모습은 그 걸음 동안 거리 방출이 없다.</summary>
    private double _firstStepEnd;

    /// <summary>
    /// 어느 모습으로 시뮬레이션하고 그리는지(<see cref="VfxLook"/>). 바꾸면 <see cref="LinearBlending"/>을 Unity일 때만 켠다(그 뒤 따로 바꿀 수 있음).
    /// 살아 있는 파티클은 이어 가므로 처음부터 보려면 <see cref="Restart"/>.
    /// </summary>
    public VfxLook Look
    {
        get => _look;
        set
        {
            _look = value;
            LinearBlending = value == VfxLook.Unity;
            if (Time == 0) _primed = false;
        }
    }

    /// <summary>섞기를 선형 색 공간에서 한다(Unity URP 기본 — 반투명·더하기가 sRGB 섞기보다 밝게 보임).</summary>
    public bool LinearBlending { get; set; }

    /// <summary>
    /// Godot 모습에서 방출기마다 붙는 점이 움직인 평균 빠르기(px/초): 애니메이션 Godot 내보내기처럼 거리 방출을 초당 방출로 바꾼다
    /// (<see cref="VfxGodotExport.DistanceTimeRate"/>). 없으면 VFX 탭 Godot 내보내기처럼 거리 방출이 없다.
    /// </summary>
    public Func<VfxEmitter, double>? DistanceSpeed { get; set; }

    public int ParticleCount
    {
        get
        {
            Prime();
            int n = 0;
            foreach (var s in _states) n += s.Count;
            return n;
        }
    }

    /// <summary>
    /// 효과가 끝났는지: 모든 방출이 끝나고(한 번 효과의 길이가 지남, 또는 <see cref="Emitting"/> 꺼짐) 살아 있는 파티클·리본이 없음.
    /// 방출 중인 되풀이 효과는 늘 false.
    /// </summary>
    public bool Finished
    {
        get
        {
            var fx = _effect;
            if (Emitting)
            {
                if (fx.Loop) return false;
                double d = CycleLength(fx);
                foreach (var e in fx.Emitters)
                    if (e.Enabled && !IsTarget(fx, e) && Time - e.Delay < d) return false;
            }
            foreach (var s in _states)
                if (s.Count > 0 || s.RibCount > 0) return false;
            return true;
        }
    }

    /// <summary>처음 상태로(시간 0, 파티클 없음, 무작위도 처음부터). 위치·회전은 그대로.</summary>
    public void Restart()
    {
        Time = 0;
        _stepId = 0;
        _primed = false;
        _prevOriginX = OriginX;
        _prevOriginY = OriginY;
        _prevRotation = OriginRotation;
        _states.Clear();
        Sync();
    }

    /// <summary>효과를 곧바로 옮긴다(걸음 사이를 잇지 않음 — 거리 방출 없음, 리본은 끊기고 새로 시작).</summary>
    public void Teleport(double x, double y, double rotation)
    {
        OriginX = _prevOriginX = x;
        OriginY = _prevOriginY = y;
        OriginRotation = _prevRotation = rotation;
        foreach (var s in _states) s.RibOpen = false;
    }

    /// <summary><paramref name="dt"/>초 진행한다(1/60초 이하 작은 걸음으로 나눔, 빠르게 돌면 더 잘게).</summary>
    public void Step(double dt)
    {
        if (!(dt > 0) || !double.IsFinite(dt)) return;
        Sync();
        UpdateLinks();
        Prime();
        double ox0 = _prevOriginX, oy0 = _prevOriginY, ox1 = OriginX, oy1 = OriginY;
        double r0 = Fin(_prevRotation), r1 = r0 + DeltaAngle(r0, Fin(OriginRotation));
        int n = Math.Max(1, (int)Math.Ceiling(dt / MaxSubstep - 1e-9));
        n = Math.Max(n, Math.Min((int)Math.Ceiling(Math.Abs(r1 - r0) / MaxSubstepDegrees - 1e-9), n * 8));
        double start = Time;
        if (start == 0) _firstStepEnd = dt;
        for (int k = 0; k < n; k++)
        {
            double fa = (double)k / n, fb = (double)(k + 1) / n;
            double t1 = k == n - 1 ? start + dt : start + dt * fb;
            var seg = new Segment(Time, t1,
                ox0 + (ox1 - ox0) * fa, oy0 + (oy1 - oy0) * fa, r0 + (r1 - r0) * fa,
                ox0 + (ox1 - ox0) * fb, oy0 + (oy1 - oy0) * fb, r0 + (r1 - r0) * fb);
            Substep(seg);
            Time = t1;
        }
        _prevOriginX = ox1;
        _prevOriginY = oy1;
        _prevRotation = OriginRotation;
    }

    /// <summary>
    /// 방출이 끝난 뒤에도 파티클·리본이 남아 있을 수 있는 가장 긴 시간(초): 가장 긴 수명(하위 방출 사슬 포함)과 리본 길이 중 큰 값.
    /// 애니메이션에서 효과 구간이 끝난 뒤 꼬리 길이.
    /// </summary>
    public static double TailSeconds(VfxEffect fx)
    {
        ArgumentNullException.ThrowIfNull(fx);
        double tail = 0;
        foreach (var e in fx.Emitters)
        {
            if (!e.Enabled || fx.IsSubEmitterTarget(e)) continue;
            if (e.Kind == VfxEmitterKind.Ribbon)
            {
                tail = Math.Max(tail, TrailLife(e));
                continue;
            }
            double life = MaxLife(e);
            if (e.SubEmitter.Length > 0 && fx.FindEmitter(e.SubEmitter) is { Enabled: true, Kind: VfxEmitterKind.Particles } t && !ReferenceEquals(t, e))
                life = e.SubTrigger == VfxSubTrigger.Death ? life + MaxLife(t) : Math.Max(life, MaxLife(t));
            tail = Math.Max(tail, life);
        }
        return tail;
    }

    private static double MaxLife(VfxEmitter e)
    {
        double a = Fin(e.Lifetime.Min), b = Fin(e.Lifetime.Max);
        return Math.Max(1e-3, Math.Max(a, b));
    }

    /// <summary>
    /// 처음부터 <paramref name="seconds"/>초 동안 <paramref name="fps"/>로 돌리며 그려지는 파티클 사각형을 모두 합친 범위(월드 px, 효과 위치 (0,0)).
    /// <paramref name="seconds"/> ≤ 0이면 굽기의 자동 길이(<see cref="VfxSheetBake.AutoSeconds"/>).
    /// </summary>
    public static VfxBounds MeasureBounds(VfxEffect fx, double fps, double seconds)
    {
        ArgumentNullException.ThrowIfNull(fx);
        fps = double.IsFinite(fps) ? Math.Clamp(fps, 1, 240) : 30;
        if (!(seconds > 0)) seconds = VfxSheetBake.AutoSeconds(fx);
        var sim = new VfxSimulation(fx);
        var b = VfxBounds.Empty;
        int frames = (int)Math.Ceiling(Math.Min(seconds, 600) * fps - 1e-9);
        for (int i = 0; i < frames; i++)
        {
            sim.Step(1 / fps);
            b = b.Union(sim.Bounds());
        }
        return b;
    }

    // ── 방출기 상태

    private sealed class EmitterState(VfxEmitter emitter, VfxRandom rng)
    {
        public VfxEmitter Emitter = emitter;
        public VfxRandom Rng = rng;
        public VfxParticle[] Particles = [];
        public int Count;
        public double RateAcc, DistAcc;
        public bool WorldSpace = emitter.WorldSpace;
        /// <summary>잔상 방출기(대상 그림을 뜸).</summary>
        public bool IsActor;
        /// <summary>하위 방출 대상 상태 차례(−1 = 없음)와 스스로 방출하지 않는 대상인지.</summary>
        public int Target = -1;
        public bool IsTarget;
        public double NoiseOffsetX, NoiseOffsetY;
        /// <summary>Godot 모습의 끌림 근사(끌림이 있을 때만 — 내보내기와 같은 값).</summary>
        public VfxGodotExport.GodotDrag? GodotDrag;

        // 꼬리: 칸마다 TrailCap개 고리 버퍼(자리·나이)
        public int TrailCap;
        public double TrailInterval;
        public double[] TrailX = [], TrailY = [], TrailA = [];
        public int[] TrailHead = [], TrailLen = [], FreeSlots = [];
        public int FreeCount;

        // 리본: 고리 버퍼(저장 좌표·기록 시각·끊긴 뒤 첫 점), 오래된 점이 RibStart. RibOpen = 지금 앞쪽이 자라는 중.
        public int RibCap, RibStart, RibCount;
        public double RibInterval;
        public double[] RibX = [], RibY = [], RibT = [];
        public bool[] RibBreak = [];
        public bool RibOpen;

        // 그리기 캐시: 그림과 프레임마다 아주 작을 때 찍을 대표 색
        public VfxTexture? Tex;
        public Color32[] TexDots = [];
    }

    /// <summary>작은 걸음 하나: 시각과 처음·끝의 효과 자리·회전(°, 끝 회전은 처음에서 이어지게 풂).</summary>
    private readonly struct Segment(double t0, double t1, double oxS, double oyS, double rS, double oxE, double oyE, double rE)
    {
        public readonly double T0 = t0, T1 = t1, OxS = oxS, OyS = oyS, RS = rS, OxE = oxE, OyE = oyE, RE = rE;

        /// <summary>걸음 안 시각 <paramref name="te"/>의 비율(0~1).</summary>
        public double At(double te) => T1 > T0 ? Math.Clamp((te - T0) / (T1 - T0), 0, 1) : 1;
    }

    private static double CycleLength(VfxEffect fx) => double.IsFinite(fx.Duration) ? Math.Max(fx.Duration, 1e-3) : 1;

    private static bool IsTarget(VfxEffect fx, VfxEmitter e)
    {
        if (e.Name.Length == 0) return false;
        foreach (var o in fx.Emitters)
            if (!ReferenceEquals(o, e) && o.Enabled && o.SubEmitter == e.Name) return true;
        return false;
    }

    /// <summary>저장 좌표가 월드인지: Unity 모습은 Unity가 월드로 시뮬레이션하는 방출기(리본·거리 방출 — 내보내기와 같은 규칙)도 월드.</summary>
    private bool WorldOf(VfxEmitter e)
        => _look == VfxLook.Unity ? VfxUnityExport.SimulatesInWorld(e, IsTarget(_effect, e)) : e.WorldSpace;

    /// <summary>이 모습에서 보이는(방출하는) 방출기인지: 엔진 모습은 엔진으로 내보내는 방출기만(잔상 방출기는 빠짐).</summary>
    private bool Shown(EmitterState s) => _look == VfxLook.Chickxel || VfxExportShared.Exported(s.Emitter);

    /// <summary>
    /// 엔진 모습: 엔진은 0초 순간 방출을 첫 프레임에 그리므로, 아직 걷지 않았으면(시간 0) 0초 순간 방출을 효과의 처음 자리에서 미리 낸다
    /// (나머지 순간 방출은 걸음 끝에 닿는 때까지 — <see cref="Emit"/>). 다음 걸음부터 움직인다.
    /// </summary>
    private void Prime()
    {
        if (_primed || _look == VfxLook.Chickxel || Time != 0) return;
        _primed = true;
        if (!Emitting) return;
        Sync();
        UpdateLinks();
        double d = CycleLength(_effect), r = Fin(_prevRotation);
        var g = new Segment(0, 0, _prevOriginX, _prevOriginY, r, _prevOriginX, _prevOriginY, r);
        foreach (var s in _states)
        {
            var e = s.Emitter;
            if (!e.Enabled || s.IsTarget || e.Kind == VfxEmitterKind.Ribbon || (double.IsFinite(e.Delay) && e.Delay > 0)) continue;
            foreach (var burst in e.Bursts)
                if (burst.Time == 0 && burst.Time < d)
                    for (int c = 0; c < burst.Count; c++) SpawnAt(s, 0, g);
        }
    }

    /// <summary>방출기 목록·설정 변화를 상태에 맞춘다(바뀐 게 없으면 할당 없음).</summary>
    private void Sync()
    {
        var list = _effect.Emitters;
        bool same = list.Count == _states.Count;
        for (int i = 0; same && i < list.Count; i++) same = ReferenceEquals(_states[i].Emitter, list[i]);
        if (!same) Rebuild(list);
        foreach (var s in _states) Configure(s);
    }

    private void Rebuild(List<VfxEmitter> list)
    {
        var old = _states.ToArray();
        var used = new bool[old.Length];
        _states.Clear();
        for (int i = 0; i < list.Count; i++)
        {
            var e = list[i];
            int pick = Array.FindIndex(old, s => ReferenceEquals(s.Emitter, e));
            // 같은 방출기가 없으면(되돌리기로 새 객체가 된 효과) 같은 차례의 사라진 방출기 상태를 잇는다
            if (pick < 0 && i < old.Length && !used[i] && !list.Exists(x => ReferenceEquals(x, old[i].Emitter))) pick = i;
            if (pick >= 0 && !used[pick])
            {
                used[pick] = true;
                old[pick].Emitter = e;
                _states.Add(old[pick]);
            }
            else _states.Add(NewState(e, i));
        }
    }

    private EmitterState NewState(VfxEmitter e, int index)
    {
        var s = new EmitterState(e, VfxRandom.For(Seed, index)) { WorldSpace = WorldOf(e) };
        var r = VfxRandom.For(Seed, 1000 + index);
        s.NoiseOffsetX = r.NextDouble() * 256;
        s.NoiseOffsetY = r.NextDouble() * 256 + 512;
        return s;
    }

    private void Configure(EmitterState s)
    {
        var e = s.Emitter;
        s.IsActor = e.Texture == VfxBuiltinTextures.Actor;
        s.GodotDrag = _look == VfxLook.Godot && Fin(e.Drag) > 0
            ? VfxGodotExport.DragCurves(e, VfxGodotExport.RadialVelocity(e, e.Shape, s.IsTarget))
            : null;
        if (!e.Enabled)
        {
            if (s.Count > 0)
            {
                for (int i = 0; i < s.Count; i++)
                    if (s.Particles[i].Trail >= 0) s.FreeSlots[s.FreeCount++] = s.Particles[i].Trail;
                Array.Clear(s.Particles, 0, s.Count);
                s.Count = 0;
            }
            s.RateAcc = s.DistAcc = 0;
            s.RibCount = 0;
            s.RibOpen = false;
        }
        // 월드 ↔ 따라 움직임을 바꾸면 보이는 자리가 그대로이게 저장 좌표를 옮긴다
        bool world = WorldOf(e);
        if (s.WorldSpace != world)
        {
            ConvertSpace(s, world);
            s.WorldSpace = world;
        }
        int cap = Math.Clamp(e.MaxParticles, 1, VfxEmitter.MaxParticlesLimit);
        bool resized = s.Particles.Length != cap;
        if (resized)
        {
            if (s.Count > cap)
            {
                for (int i = cap; i < s.Count; i++)
                    if (s.Particles[i].Trail >= 0) s.FreeSlots[s.FreeCount++] = s.Particles[i].Trail;
                s.Count = cap;
            }
            Array.Resize(ref s.Particles, cap);
        }
        ConfigureRibbon(s);
        int trailCap = 0;
        double life = TrailLife(e);
        if (e.Trail) trailCap = Math.Clamp((int)Math.Ceiling(life / MaxSubstep) + 2, 4, MaxTrailPoints);
        if (trailCap == s.TrailCap && !resized)
        {
            s.TrailInterval = trailCap > 0 ? life / (trailCap - 2) : 0;
            return;
        }
        s.TrailCap = trailCap;
        if (trailCap == 0)
        {
            s.TrailX = s.TrailY = s.TrailA = [];
            s.TrailHead = s.TrailLen = s.FreeSlots = [];
            s.FreeCount = 0;
            for (int i = 0; i < s.Count; i++) s.Particles[i].Trail = -1;
            return;
        }
        s.TrailInterval = life / (trailCap - 2);
        s.TrailX = new double[cap * trailCap];
        s.TrailY = new double[cap * trailCap];
        s.TrailA = new double[cap * trailCap];
        s.TrailHead = new int[cap];
        s.TrailLen = new int[cap];
        s.FreeSlots = new int[cap];
        s.FreeCount = cap;
        for (int i = 0; i < cap; i++) s.FreeSlots[i] = cap - 1 - i;
        for (int i = 0; i < s.Count; i++)
        {
            ref var p = ref s.Particles[i];
            p.Trail = -1;
            StartTrail(s, ref p);
        }
    }

    /// <summary>저장 좌표를 월드(<paramref name="toWorld"/>) ↔ 효과 기준으로 바꾼다(지난 걸음 끝의 효과 자리·회전으로).</summary>
    private void ConvertSpace(EmitterState s, bool toWorld)
    {
        double ox = _prevOriginX, oy = _prevOriginY, deg = Fin(_prevRotation), rad = deg * (Math.PI / 180);
        double c = Math.Cos(rad), sn = toWorld ? Math.Sin(rad) : -Math.Sin(rad);
        for (int i = 0; i < s.Count; i++)
        {
            ref var p = ref s.Particles[i];
            if (toWorld)
            {
                (p.X, p.Y) = (ox + c * p.X - sn * p.Y, oy + sn * p.X + c * p.Y);
                (p.CenterX, p.CenterY) = (ox + c * p.CenterX - sn * p.CenterY, oy + sn * p.CenterX + c * p.CenterY);
                p.Rotation += deg;
            }
            else
            {
                double x = p.X - ox, y = p.Y - oy;
                (p.X, p.Y) = (c * x - sn * y, sn * x + c * y);
                double cx = p.CenterFollowsOrigin ? p.CenterX : p.CenterX - ox, cy = p.CenterFollowsOrigin ? p.CenterY : p.CenterY - oy;
                (p.CenterX, p.CenterY) = (c * cx - sn * cy, sn * cx + c * cy);
                p.CenterFollowsOrigin = false;
                p.Rotation -= deg;
            }
            (p.Vx, p.Vy) = (c * p.Vx - sn * p.Vy, sn * p.Vx + c * p.Vy);
        }
        ConvertPoints(s.TrailX, s.TrailY, s.TrailX.Length, toWorld, ox, oy, c, sn);
        ConvertPoints(s.RibX, s.RibY, s.RibX.Length, toWorld, ox, oy, c, sn);
    }

    private static void ConvertPoints(double[] xs, double[] ys, int n, bool toWorld, double ox, double oy, double c, double sn)
    {
        for (int i = 0; i < n; i++)
        {
            double x = xs[i], y = ys[i];
            if (toWorld)
            {
                xs[i] = ox + c * x - sn * y;
                ys[i] = oy + sn * x + c * y;
            }
            else
            {
                x -= ox;
                y -= oy;
                xs[i] = c * x - sn * y;
                ys[i] = sn * x + c * y;
            }
        }
    }

    /// <summary>리본 버퍼 크기(리본 방출기, 또는 남은 점이 있을 때만). 바뀌면 새 점들을 옮겨 담는다.</summary>
    private static void ConfigureRibbon(EmitterState s)
    {
        var e = s.Emitter;
        double life = TrailLife(e);
        int cap = e.Kind == VfxEmitterKind.Ribbon
            ? Math.Clamp((int)Math.Ceiling(life * RibbonPointsPerSecond) + 8, 16, MaxRibbonPoints)
            : s.RibCount > 0 ? s.RibCap : 0;
        if (cap != s.RibCap)
        {
            int keep = Math.Min(s.RibCount, cap);
            double[] x = new double[cap], y = new double[cap], t = new double[cap];
            var brk = new bool[cap];
            for (int k = 0; k < keep; k++)
            {
                int at = RibAt(s, s.RibCount - keep + k);
                (x[k], y[k], t[k], brk[k]) = (s.RibX[at], s.RibY[at], s.RibT[at], s.RibBreak[at]);
            }
            (s.RibX, s.RibY, s.RibT, s.RibBreak, s.RibCap, s.RibStart, s.RibCount) = (x, y, t, brk, cap, 0, keep);
            if (cap == 0) s.RibOpen = false;
        }
        s.RibInterval = cap > 8 ? life / (cap - 8) : 0;
    }

    /// <summary>하위 방출 대상·연결을 정한다(돌고 도는 연결은 끊음).</summary>
    private void UpdateLinks()
    {
        int n = _states.Count;
        for (int i = 0; i < n; i++)
        {
            _states[i].Target = -1;
            _states[i].IsTarget = false;
        }
        for (int i = 0; i < n; i++)
        {
            var e = _states[i].Emitter;
            if (!e.Enabled || e.SubEmitter.Length == 0) continue;
            for (int j = 0; j < n; j++)
            {
                if (j == i || _states[j].Emitter.Name != e.SubEmitter) continue;
                _states[j].IsTarget = true;
                if (_states[i].Target < 0 && _states[j].Emitter.Enabled) _states[i].Target = j;
            }
        }
        for (int i = 0; i < n; i++)
        {
            int j = _states[i].Target;
            for (int hop = 0; j >= 0 && hop <= n; hop++)
            {
                if (j == i)
                {
                    _states[i].Target = -1;
                    break;
                }
                j = _states[j].Target;
            }
        }
    }

    // ── 걸음

    private void Substep(in Segment g)
    {
        _stepId++;
        double h = g.T1 - g.T0;
        // 1) 살아 있는 파티클 움직이기(죽으면 하위 방출), 리본 끝 줄이기
        for (int si = 0; si < _states.Count; si++)
        {
            var s = _states[si];
            if (!s.Emitter.Enabled) continue;
            var (gx, gy) = Gravity(s, g.RE);
            var arr = s.Particles;
            int w = 0, count = s.Count;
            for (int r = 0; r < count; r++)
            {
                if (arr[r].Born != _stepId)
                {
                    Integrate(s, ref arr[r], h, g.T1, g.OxE, g.OyE, gx, gy);
                    if (arr[r].Age >= arr[r].Life)
                    {
                        Die(s, ref arr[r], g.OxE, g.OyE, g.RE);
                        continue;
                    }
                }
                if (w != r) arr[w] = arr[r];
                w++;
            }
            if (w < count) Array.Clear(arr, w, count - w);
            s.Count = w;
            if (s.RibCount > 0) AgeRibbon(s, g.T1);
        }
        // 2) 새로 방출
        var fx = _effect;
        double d = CycleLength(fx);
        for (int si = 0; si < _states.Count; si++)
        {
            var s = _states[si];
            if (s.Emitter.Enabled && !s.IsTarget) Emit(s, fx.Loop, d, g);
        }
    }

    /// <summary>저장 좌표에서의 중력(따라 움직이는 방출기는 효과 회전을 거슬러 돌림 — 중력은 늘 월드 방향).</summary>
    private static (double X, double Y) Gravity(EmitterState s, double rotDeg)
    {
        var e = s.Emitter;
        double gx = Fin(e.GravityX), gy = Fin(e.GravityY);
        if (s.WorldSpace || rotDeg == 0 || gx == 0 && gy == 0) return (gx, gy);
        return Rotate(gx, gy, -rotDeg * (Math.PI / 180));
    }

    private void Emit(EmitterState s, bool loop, double d, in Segment g)
    {
        var e = s.Emitter;
        double delay = double.IsFinite(e.Delay) ? Math.Max(0, e.Delay) : 0;
        double a = g.T0 - delay, b = g.T1 - delay;
        double end = loop ? double.PositiveInfinity : d;
        if (e.Kind == VfxEmitterKind.Ribbon)
        {
            GrowRibbon(s, Emitting && b > 0 && a < end, g);
            return;
        }
        if (b <= 0 || !Emitting) return;
        double from = Math.Max(a, 0), to = Math.Min(b, end);
        double rate = e.Rate, rod = e.RateOverDistance;
        if (_look == VfxLook.Godot)
        {
            // Godot 내보내기처럼: 거리 방출은 없고(애니메이션은 붙는 점의 평균 빠르기로 초당 방출로 바꿈), 초당 방출은 최대 수로 막음
            if (rod > 0 && double.IsFinite(rod) && DistanceSpeed is { } speedOf) rate = VfxGodotExport.DistanceTimeRate(e, speedOf(e));
            rate = VfxGodotExport.SourceRate(e, rate);
            rod = 0;
        }
        // Unity는 처음 프레임에 방출기가 움직인 빠르기를 아직 몰라 거리 방출이 없다(실측 — 그만큼 늦게 시작)
        else if (_look == VfxLook.Unity && g.T0 < _firstStepEnd) rod = 0;
        // 엔진은 초당 방출의 n번째를 그 때에 닿는 프레임에 낸다(시간 합의 반올림 오차로 한 걸음 늦지 않게)
        double due = _look == VfxLook.Chickxel ? 0 : 1e-9;
        if (rate > 0 && double.IsFinite(rate) && to > from)
        {
            double total = s.RateAcc + rate * (to - from);
            long n = (long)Math.Floor(total + due);
            for (long i = 1; i <= n; i++)
                SpawnAt(s, from + (i - s.RateAcc) / rate + delay, g);
            s.RateAcc = total - n;
        }
        if (rod > 0 && double.IsFinite(rod) && to > from)
        {
            // 걸음 안 방출 구간 [fa, fb] 동안 지나온 거리, 그 길 위에 고르게
            double h = g.T1 - g.T0, fa = h > 0 ? (from - a) / h : 0, fb = h > 0 ? (to - a) / h : 1;
            double dx = g.OxE - g.OxS, dy = g.OyE - g.OyS, dist = Math.Sqrt(dx * dx + dy * dy) * (fb - fa);
            if (dist > 0 && double.IsFinite(dist))
            {
                double per = rod * dist, total = s.DistAcc + per;
                long n = (long)Math.Floor(total);
                for (long i = 1; i <= n && s.Count < s.Particles.Length; i++)
                    SpawnAt(s, g.T0 + (fa + (fb - fa) * (i - s.DistAcc) / per) * h, g);
                s.DistAcc = total - n;
            }
        }
        // 엔진은 순간 방출을 그 때에 닿는 프레임에 그린다(걸음 끝에 닿으면 그 걸음에 — 만든 그대로는 다음 걸음). 0초는 Prime이 낸다.
        bool ahead = _look != VfxLook.Chickxel;
        foreach (var burst in e.Bursts)
        {
            double bt = burst.Time;
            if (!(bt >= 0) || bt >= d || burst.Count <= 0) continue;
            long k = loop ? Math.Max(0, (long)Math.Floor((a - bt) / d)) : 0;
            for (; ; k++)
            {
                double te = k * d + bt;
                if (ahead ? te > b : te >= b) break;
                if (ahead ? te > a : te >= a)
                    for (int c = 0; c < burst.Count; c++)
                        SpawnAt(s, te + delay, g);
                if (!loop) break;
            }
        }
    }

    /// <summary>걸음 안 <paramref name="te"/>초에 태어난 파티클: 그때의 효과 자리·회전에서 태어나 걸음 끝까지 미리 움직인다.</summary>
    private void SpawnAt(EmitterState s, double te, in Segment g)
    {
        double f = g.At(te), rot = g.RS + (g.RE - g.RS) * f;
        double bx = 0, by = 0, frameRot = 0;
        if (s.WorldSpace)
        {
            bx = g.OxS + (g.OxE - g.OxS) * f;
            by = g.OyS + (g.OyE - g.OyS) * f;
            frameRot = rot;
        }
        double pre = Math.Max(0, g.T1 - te);
        Spawn(s, bx, by, frameRot, rot, centerFollows: s.WorldSpace, pre, g.T1, g.OxE, g.OyE, g.RE);
        // Godot 4.3에는 "태어날 때" 하위 방출이 없어 내보내기는 대상이 부모의 방출(모양·때·수 × SubCount)을 따라 하는 노드로 근사한다 —
        // 부모 파티클 자리가 아니라 부모 모양 안 따로따로(내보내기 안내 BirthSubEmitterApprox)
        if (_look == VfxLook.Godot && s.Target >= 0 && s.Emitter.SubTrigger == VfxSubTrigger.Birth)
        {
            var t = _states[s.Target];
            double tx = 0, ty = 0, tr = 0;
            if (t.WorldSpace) (tx, ty, tr) = (g.OxS + (g.OxE - g.OxS) * f, g.OyS + (g.OyE - g.OyS) * f, rot);
            int n = Math.Clamp(s.Emitter.SubCount, 0, VfxEmitter.MaxParticlesLimit);
            for (int i = 0; i < n && t.Count < t.Particles.Length; i++)
                Spawn(t, tx, ty, tr, rot, centerFollows: t.WorldSpace, pre, g.T1, g.OxE, g.OyE, g.RE, s.Emitter.Shape);
        }
    }

    /// <summary>
    /// 파티클 하나를 낳는다. (<paramref name="bx"/>, <paramref name="by"/>)는 저장 좌표의 모양 기준점, <paramref name="frameRot"/>는 저장 좌표에서 모양·방향을 돌릴 각
    /// (월드 방출기 = 효과 회전, 따라 움직이면 0), <paramref name="originRot"/>는 그때의 효과 회전. <paramref name="shape"/>는 방출기 모양 대신 쓸 모양,
    /// <paramref name="noRadial"/>이면 바깥 속력 없음(Godot 하위 방출 대상).
    /// 무작위는 설정과 관계없이 늘 같은 개수를 써서, 값 하나를 고쳐도 다른 값의 무작위가 흔들리지 않는다(엔진 모습은 그 뒤에 몇 개 더).
    /// </summary>
    private void Spawn(EmitterState s, double bx, double by, double frameRot, double originRot, bool centerFollows, double preAdvance, double now,
        double ox, double oy, double nowRot, VfxShape? shape = null, bool noRadial = false)
    {
        if (s.Count >= s.Particles.Length) return;
        var e = s.Emitter;
        if (e.Kind == VfxEmitterKind.Ribbon || !Shown(s)) return;
        var actor = s.IsActor ? Actor : null;
        if (s.IsActor && actor is null) return;
        ref var rng = ref s.Rng;
        var sh = shape ?? e.Shape;
        var (lx, ly) = SampleShape(sh, rng.NextDouble(), rng.NextDouble());
        double cx = Fin(sh.OffsetX), cy = Fin(sh.OffsetY);
        if (frameRot != 0)
        {
            double fr = frameRot * (Math.PI / 180);
            (lx, ly) = Rotate(lx, ly, fr);
            (cx, cy) = Rotate(cx, cy, fr);
        }
        double dirU = rng.NextDouble();
        double dir = (Fin(e.Direction) + frameRot + (dirU * 2 - 1) * Math.Clamp(Fin(e.Spread), 0, 180)) * (Math.PI / 180);
        double speed = Fin(rng.Range(e.Speed));
        double radial = Fin(rng.Range(e.RadialSpeed));
        // 잔상은 대상 그림의 월드 회전을 그대로(저장 좌표 기준으로 바꿔) 쓴다
        double rotBase = actor is null ? frameRot : Fin(actor.Rotation) - Fin(originRot) + frameRot;
        var p = new VfxParticle
        {
            X = bx + cx + lx,
            Y = by + cy + ly,
            Vx = Math.Cos(dir) * speed,
            Vy = Math.Sin(dir) * speed,
            Life = Math.Max(1e-3, Fin(rng.Range(e.Lifetime))),
            Rotation = Fin(rng.Range(e.StartRotation)) + rotBase,
            AngularVelocity = Fin(rng.Range(e.AngularVelocity)),
            Size = Math.Max(0, Fin(rng.Range(e.StartSize))),
            RadialAccel = Fin(rng.Range(e.RadialAccel)),
            TangentialAccel = Fin(rng.Range(e.TangentialAccel)),
            Color = e.StartColor.Evaluate(rng.NextDouble()),
            FrameU = rng.NextDouble(),
            CenterFollowsOrigin = centerFollows,
            CenterX = centerFollows ? cx : bx + cx,
            CenterY = centerFollows ? cy : by + cy,
            Trail = -1,
            Born = _stepId,
            Actor = actor,
        };
        bool persistent = false;
        if (_look == VfxLook.Unity)
        {
            // 내보낸 Unity 시스템이 하는 대로(VfxUnityExport.Motion): 넓은 모양 + 한쪽 방향 = 사각형 분포의 방향 속도, 모든 방향 상자 = 긴 변 선 + 원 안 흔들기,
            // 모든 방향의 바깥 속력 = 늘 바깥으로 미는 Velocity over Lifetime
            double u1 = rng.NextDouble(), u2 = rng.NextDouble(), u3 = rng.NextDouble();
            var motion = VfxUnityExport.MotionOf(e);
            if (motion == VfxUnityExport.Motion.Cone)
            {
                var (x0, x1, y0, y1) = VfxUnityExport.ConeVelocityBox(e);
                (p.Vx, p.Vy) = Rotate(x0 + (x1 - x0) * dirU, y0 + (y1 - y0) * u1, (Fin(e.Direction) + frameRot) * (Math.PI / 180));
            }
            else if (motion == VfxUnityExport.Motion.Omni && sh.Kind == VfxShapeKind.Box)
            {
                var (half, jitter, turn) = VfxUnityExport.OmniBoxLine(sh);
                double ja = u2 * 2 * Math.PI, jr = jitter * Math.Sqrt(u3);
                (lx, ly) = Rotate((u1 * 2 - 1) * half + Math.Cos(ja) * jr, Math.Sin(ja) * jr, (Fin(sh.Angle) + turn + frameRot) * (Math.PI / 180));
                p.X = bx + cx + lx;
                p.Y = by + cy + ly;
            }
            persistent = motion == VfxUnityExport.Motion.Omni;
        }
        else if (_look == VfxLook.Godot)
        {
            // Godot radial_velocity: 늘 바깥으로 밂(점 모양·하위 방출 대상은 없음)
            persistent = true;
            if (VfxGodotExport.RadialVelocity(e, sh, noRadial) is { Min: 0, Max: 0 }) radial = 0;
        }
        if (noRadial) radial = 0;
        double len = Math.Sqrt(lx * lx + ly * ly);
        if (persistent) p.RadialVel = radial;
        else if (radial != 0 && len > 1e-9)
        {
            p.Vx += lx / len * radial;
            p.Vy += ly / len * radial;
        }
        StartTrail(s, ref p);
        if (preAdvance > 0)
        {
            var (gx, gy) = Gravity(s, nowRot);
            Integrate(s, ref p, preAdvance, now, ox, oy, gx, gy);
        }
        if (s.Target >= 0 && e.SubTrigger == VfxSubTrigger.Birth && _look != VfxLook.Godot) SpawnSubs(s, ref p, ox, oy, nowRot);
        if (p.Age >= p.Life)
        {
            Die(s, ref p, ox, oy, nowRot);
            return;
        }
        if (s.Count < s.Particles.Length) s.Particles[s.Count++] = p;
        else if (p.Trail >= 0) s.FreeSlots[s.FreeCount++] = p.Trail;
    }

    /// <summary>모양 안 무작위 자리(모양 중심에서, 모양 각도로 돌린 뒤). u·v는 0~1 무작위.</summary>
    internal static (double X, double Y) SampleShape(VfxShape sh, double u, double v)
    {
        double rot = Fin(sh.Angle) * (Math.PI / 180);
        double arc = Math.Clamp(double.IsFinite(sh.Arc) ? sh.Arc : 360, 0, 360) * (Math.PI / 180);
        double r = Math.Max(0, Fin(sh.Radius));
        switch (sh.Kind)
        {
            case VfxShapeKind.Circle:
            {
                double a = rot + u * arc, d = r * Math.Sqrt(v);
                return (Math.Cos(a) * d, Math.Sin(a) * d);
            }
            case VfxShapeKind.Ring:
            {
                double inner = r * (1 - Math.Clamp(Fin(sh.Thickness), 0, 1));
                double a = rot + u * arc, d = Math.Sqrt(inner * inner + (r * r - inner * inner) * v);
                return (Math.Cos(a) * d, Math.Sin(a) * d);
            }
            case VfxShapeKind.Box:
                return Rotate((u - 0.5) * Math.Max(0, Fin(sh.Width)), (v - 0.5) * Math.Max(0, Fin(sh.Height)), rot);
            case VfxShapeKind.Line:
                return Rotate((u - 0.5) * Math.Max(0, Fin(sh.Width)), 0, rot);
            default:
                return (0, 0);
        }
    }

    private static (double X, double Y) Rotate(double x, double y, double rad)
    {
        double c = Math.Cos(rad), s = Math.Sin(rad);
        return (x * c - y * s, x * s + y * c);
    }

    /// <summary>a에서 b로 가는 짧은 쪽 각(−180~180°).</summary>
    private static double DeltaAngle(double a, double b)
    {
        double d = (b - a) % 360;
        if (d > 180) d -= 360;
        else if (d < -180) d += 360;
        return d;
    }

    private static double Fin(double v) => double.IsFinite(v) ? v : 0;

    /// <summary><paramref name="h"/>초 움직임: 한 걸음 안에서 가속이 같다고 보고 저항까지 정확히 적분한다. (gx, gy)는 저장 좌표의 중력.</summary>
    private static void Integrate(EmitterState s, ref VfxParticle p, double h, double now, double ox, double oy, double gx, double gy)
    {
        var e = s.Emitter;
        double ax = gx, ay = gy;
        bool spin = p.RadialAccel != 0 || p.TangentialAccel != 0;
        double ccx = 0, ccy = 0;
        if (spin || p.RadialVel != 0)
        {
            (ccx, ccy) = (p.CenterX, p.CenterY);
            if (p.CenterFollowsOrigin && s.WorldSpace)
            {
                ccx += ox;
                ccy += oy;
            }
        }
        if (spin)
        {
            double dx = p.X - ccx, dy = p.Y - ccy, len = Math.Sqrt(dx * dx + dy * dy);
            if (len > 1e-9)
            {
                double rx = dx / len, ry = dy / len;
                ax += rx * p.RadialAccel - ry * p.TangentialAccel;
                ay += ry * p.RadialAccel + rx * p.TangentialAccel;
            }
        }
        double k = Math.Clamp(Fin(e.Drag), 0, 1000), decay = 1;
        if (s.GodotDrag is { } gd)
        {
            // Godot 내보내기의 끌림 근사: 가속을 더한 뒤 damping만큼 속력을 빼고 속력 한도로 누름(곡선은 수명 비율 따라 e^(−Rate·t)), 그 속도로 옮김
            decay = Math.Exp(-gd.Rate * Math.Clamp((p.Age + h * 0.5) / p.Life, 0, 1));
            p.Vx += ax * h;
            p.Vy += ay * h;
            double v = Math.Sqrt(p.Vx * p.Vx + p.Vy * p.Vy);
            double nv = Math.Max(0, v - gd.Damping * decay * h);
            if (gd.Fastest > 0 || gd.Floor > 0) nv = Math.Min(nv, gd.Fastest * decay + gd.Floor);
            if (v > 1e-12)
            {
                p.Vx *= nv / v;
                p.Vy *= nv / v;
            }
            p.X += p.Vx * h;
            p.Y += p.Vy * h;
        }
        else if (k > 1e-9)
        {
            double ek = Math.Exp(-k * h), f = (1 - ek) / k, g = (h - f) / k;
            p.X += p.Vx * f + ax * g;
            p.Y += p.Vy * f + ay * g;
            p.Vx = p.Vx * ek + ax * f;
            p.Vy = p.Vy * ek + ay * f;
        }
        else
        {
            p.X += (p.Vx + 0.5 * ax * h) * h;
            p.Y += (p.Vy + 0.5 * ay * h) * h;
            p.Vx += ax * h;
            p.Vy += ay * h;
        }
        if (p.RadialVel != 0)
        {
            // 엔진 모습: 중심에서 바깥으로 늘 미는 속력(공기 저항이면 줄어듦 — Godot는 radial_velocity_curve, Unity는 e^(−저항·나이)를 걸음 동안 정확히 적분)
            double dx = p.X - ccx, dy = p.Y - ccy, len = Math.Sqrt(dx * dx + dy * dy);
            if (len > 1e-9)
            {
                double move = s.GodotDrag is not null ? p.RadialVel * decay * h
                    : k > 1e-9 ? p.RadialVel * (Math.Exp(-k * p.Age) - Math.Exp(-k * (p.Age + h))) / k
                    : p.RadialVel * h;
                p.X += dx / len * move;
                p.Y += dy / len * move;
            }
        }
        double strength = Fin(e.NoiseStrength);
        if (strength != 0)
        {
            double freq = Math.Max(0.01, Fin(e.NoiseFrequency)), sc = freq / NoiseCellPixels, tz = now * freq;
            double nx = VfxNoise.Sample(p.X * sc + s.NoiseOffsetX, p.Y * sc, tz);
            double ny = VfxNoise.Sample(p.X * sc + s.NoiseOffsetY, p.Y * sc + 37.1, tz);
            p.X += nx * strength * h;
            p.Y += ny * strength * h;
        }
        p.Age += h;
        p.Rotation += p.AngularVelocity * h;
        if (p.Trail >= 0 && p.Age - p.TrailAge >= s.TrailInterval) PushTrail(s, ref p);
    }

    private void Die(EmitterState s, ref VfxParticle p, double ox, double oy, double rot)
    {
        // Godot 내보내기는 하위 방출 대상의 하위 방출을 내지 않는다(스스로 방출하는 방출기만 부모)
        if (s.Target >= 0 && s.Emitter.SubTrigger == VfxSubTrigger.Death && !(_look == VfxLook.Godot && s.IsTarget)) SpawnSubs(s, ref p, ox, oy, rot);
        if (p.Trail >= 0)
        {
            s.FreeSlots[s.FreeCount++] = p.Trail;
            p.Trail = -1;
        }
    }

    /// <summary>
    /// 부모 파티클 자리(월드)에서 대상 방출기 파티클을 SubCount개 낳는다(대상 모양은 그 자리 기준, 효과 회전으로 돎).
    /// Godot 모습은 내보낸 sub_emitter처럼 모양 없이 부모 자리 한 점에서, 바깥 속력 없이.
    /// </summary>
    private void SpawnSubs(EmitterState parent, ref VfxParticle p, double ox, double oy, double rot)
    {
        var t = _states[parent.Target];
        double rad = rot * (Math.PI / 180);
        var (wx, wy) = parent.WorldSpace ? (p.X, p.Y) : Rotate(p.X, p.Y, rad);
        if (!parent.WorldSpace)
        {
            wx += ox;
            wy += oy;
        }
        var (bx, by) = t.WorldSpace ? (wx, wy) : Rotate(wx - ox, wy - oy, -rad);
        double frameRot = t.WorldSpace ? rot : 0;
        bool godot = _look == VfxLook.Godot;
        int n = Math.Clamp(parent.Emitter.SubCount, 0, VfxEmitter.MaxParticlesLimit);
        for (int i = 0; i < n && t.Count < t.Particles.Length; i++)
            Spawn(t, bx, by, frameRot, rot, centerFollows: false, 0, 0, ox, oy, rot, godot ? PointShape : null, noRadial: godot);
    }

    /// <summary>모양 없음(한 점, 옮김 없음).</summary>
    private static readonly VfxShape PointShape = new();

    // ── 꼬리

    private static void StartTrail(EmitterState s, ref VfxParticle p)
    {
        if (s.TrailCap == 0 || s.FreeCount == 0) return;
        int slot = s.FreeSlots[--s.FreeCount];
        p.Trail = slot;
        s.TrailLen[slot] = 0;
        s.TrailHead[slot] = 0;
        PushTrail(s, ref p);
    }

    private static void PushTrail(EmitterState s, ref VfxParticle p)
    {
        int slot = p.Trail, cap = s.TrailCap, head = s.TrailHead[slot];
        int at = slot * cap + head;
        s.TrailX[at] = p.X;
        s.TrailY[at] = p.Y;
        s.TrailA[at] = p.Age;
        s.TrailHead[slot] = (head + 1) % cap;
        if (s.TrailLen[slot] < cap) s.TrailLen[slot]++;
        p.TrailAge = p.Age;
    }

    // ── 리본

    private static int RibAt(EmitterState s, int k) => (s.RibStart + k) % s.RibCap;

    /// <summary>리본 앞쪽(효과 자리 + 회전한 모양 옮김)을 저장 좌표로.</summary>
    private static (double X, double Y) RibbonHead(EmitterState s, double ox, double oy, double rotDeg)
    {
        var sh = s.Emitter.Shape;
        double x = Fin(sh.OffsetX), y = Fin(sh.OffsetY);
        if (!s.WorldSpace) return (x, y);
        var (rx, ry) = Rotate(x, y, rotDeg * (Math.PI / 180));
        return (ox + rx, oy + ry);
    }

    /// <summary>방출 중이면 리본 앞쪽을 걸음 끝 자리로 옮기고, 앞 점에서 기록 간격이 지났으면 새 점을 남긴다. 멈추면 지금 토막을 닫는다.</summary>
    private static void GrowRibbon(EmitterState s, bool active, in Segment g)
    {
        if (!active || s.RibCap == 0)
        {
            s.RibOpen = false;
            return;
        }
        var (x, y) = RibbonHead(s, g.OxE, g.OyE, g.RE);
        double t = g.T1;
        if (!s.RibOpen || s.RibCount < 2)
        {
            PushRib(s, x, y, t, true);
            PushRib(s, x, y, t, false);
            s.RibOpen = true;
            return;
        }
        int head = RibAt(s, s.RibCount - 1);
        (s.RibX[head], s.RibY[head], s.RibT[head]) = (x, y, t);
        int prev = RibAt(s, s.RibCount - 2);
        double dx = x - s.RibX[prev], dy = y - s.RibY[prev];
        if (t - s.RibT[prev] >= s.RibInterval || dx * dx + dy * dy >= RibbonPointSpacing * RibbonPointSpacing) PushRib(s, x, y, t, false);
    }

    private static void PushRib(EmitterState s, double x, double y, double t, bool brk)
    {
        if (s.RibCount == s.RibCap)
        {
            s.RibStart = (s.RibStart + 1) % s.RibCap;
            s.RibCount--;
        }
        int at = RibAt(s, s.RibCount++);
        (s.RibX[at], s.RibY[at], s.RibT[at], s.RibBreak[at]) = (x, y, t, brk);
    }

    /// <summary>수명이 다한 오래된 점을 뺀다(다음 점이 아직 살아 있으면 끝을 자를 수 있게 남김).</summary>
    private static void AgeRibbon(EmitterState s, double now)
    {
        double life = TrailLife(s.Emitter);
        while (s.RibCount > 0)
        {
            int o = RibAt(s, 0);
            if (now - s.RibT[o] < life) break;
            if (s.RibCount > 1)
            {
                int next = RibAt(s, 1);
                if (!s.RibBreak[next] && now - s.RibT[next] < life) break;
            }
            else if (s.RibOpen) break;
            s.RibStart = (s.RibStart + 1) % s.RibCap;
            s.RibCount--;
        }
    }
}
