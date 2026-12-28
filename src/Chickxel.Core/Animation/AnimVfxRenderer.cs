using System.Numerics;
using System.Runtime.CompilerServices;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Animation;

/// <summary>VFX를 그린 한 장: 그림(장면 픽셀 칸 — 1칸 = 시뮬레이션 1px × 세계 크기), 출력의 네 모서리(왼쪽 위부터 시계 방향), 장면 깊이.</summary>
internal readonly record struct AnimVfxPicture(PixelImage Image, Vector2[] Corners, double Depth);

/// <summary>
/// 애니메이션 장면의 VFX 그리기(효과 <see cref="AnimEffectKind.Vfx"/>와 VFX 오브젝트 <see cref="AnimObject.Vfx"/>): 시작 프레임부터 프레임마다 1/fps를
/// 작은 걸음(1/60초 이하)으로 나눠 걸음마다 오브젝트의 세계 변형을 그 소수 프레임에서 재어 시뮬레이션을 돌린다 — 어느 프레임이든 같은 결과.
/// 장면마다 시뮬레이션을 맡아 두고 앞으로만 이어 가며(키마다 둘 — 무대와 미리보기가 다른 프레임을 번갈아 그려도), 뒤로 가거나 넣는 값을 정하는 것
/// (효과·시드·fps·키·기본값·부모·잔상 그림 — 장면 지문)이 달라졌으면 처음부터 다시 돌린다. 프레임마다 그리기는 앞 프레임에서 이어 한 프레임만 걷는다.
/// </summary>
public static class AnimVfxRenderer
{
    /// <summary>효과 자리에서 그리는 범위 한계(시뮬레이션 px — 멀리 날아간 파티클로 그림이 끝없이 커지지 않게).</summary>
    private const int MaxReach = 2048;

    /// <summary>키 하나에 맡아 두는 시뮬레이션 수.</summary>
    private const int PoolSize = 2;

    private static readonly ConditionalWeakTable<AnimScene, Dictionary<string, Runner?[]>> Caches = new();

    /// <summary>시뮬레이션에 넣는 잔상 그림의 자세(그림은 참조로 견줌).</summary>
    private readonly record struct ActorPose(PixelImage Image, double PivotX, double PivotY, double Rotation, double ScaleX, double ScaleY);

    /// <summary>걸음 하나에 넣는 값: 효과 자리(시뮬레이션 px, y 위), 회전(도, 반시계), 방출하는지, 잔상 그림.</summary>
    private readonly record struct Sample(double X, double Y, double Rotation, bool Emit, ActorPose? Actor);

    /// <summary>
    /// 무엇을 따라 도는지: 자리의 오브젝트와 피벗 기준 붙는 점, 회전을 따르는지, 방출이 끝나는 프레임(NaN이면 켜짐을 따름), 잔상 그림을 줄 오브젝트.
    /// </summary>
    private readonly record struct Source(AnimObject Origin, double OffsetX, double OffsetY, bool Follow, double EmitEnd, AnimObject? ActorOf);

    private sealed class Runner(VfxEffect fx, int seed, int fps, int start, int substeps, ulong print, VfxLook look)
    {
        public readonly VfxEffect Fx = fx;
        public readonly int Seed = seed, Fps = fps, Start = start, Substeps = substeps;
        /// <summary>시뮬레이션에 넣는 값을 정하는 장면 상태의 지문(<see cref="Fingerprint"/>) — 다르면 이 시뮬레이션은 버림.</summary>
        public readonly ulong Print = print;
        public readonly VfxLook Look = look;
        public VfxSimulation? Sim;
        /// <summary>마지막 걸음에 넣은 값과 그 걸음 번호(0 = 시작 프레임).</summary>
        public Sample Last;
        public int Step;
        public VfxActorFrame? Actor;
        public PixelImage? Image;
        public int ImageStep = -1, ImageLeft, ImageTop;
        public long Used;

        public bool Same(VfxEffect fx, int seed, int fps, int start, int substeps, ulong print, VfxLook look)
            => ReferenceEquals(Fx, fx) && Seed == seed && Fps == fps && Start == start && Substeps == substeps && Print == print && Look == look;
    }

    private static long _clock;

    /// <summary>효과 <paramref name="e"/>(VFX 종류)를 프레임 <paramref name="frame"/>에 <paramref name="look"/> 모습으로 그린 것(그릴 것이 없으면 null).</summary>
    internal static AnimVfxPicture? Render(AnimScene scene, AnimEffect e, double frame, AnimView view, VfxLook look = VfxLook.Chickxel)
    {
        if (e.Kind != AnimEffectKind.Vfx || e.Vfx is not { } fx || !e.VisibleAt(frame, scene.Fps) || scene.Find(e.ObjectId) is not { } owner) return null;
        var source = new Source(owner, e.OffsetX, e.OffsetY, e.FollowRotation, e.To + 1, owner);
        return Render(scene, "e" + e.Id, fx, e.Seed, e.From, source, frame, view, look, e, null);
    }

    /// <summary>VFX 오브젝트 <paramref name="o"/>를 프레임 <paramref name="frame"/>에 <paramref name="look"/> 모습으로 그린 것(그릴 것이 없으면 null).</summary>
    internal static AnimVfxPicture? Render(AnimScene scene, AnimObject o, double frame, AnimView view, VfxLook look = VfxLook.Chickxel)
    {
        if (o.Vfx is not { } fx || scene.VfxSpan(o) is not { } span || frame < span.Start || frame > span.End) return null;
        int start = span.Start;
        var source = new Source(o, 0, 0, true, double.NaN, scene.Find(o.ParentId));
        return Render(scene, "o" + o.Id, fx, o.VfxSeed, start, source, frame, view, look, null, o);
    }

    /// <summary>장면에 더는 없는 효과·VFX 오브젝트의 맡아 둔 시뮬레이션을 버린다.</summary>
    internal static void Prune(AnimScene scene)
    {
        if (!Caches.TryGetValue(scene, out var cache)) return;
        lock (cache)
        {
            if (cache.Count == 0) return;
            List<string>? gone = null;
            foreach (var key in cache.Keys)
            {
                bool alive = key[0] == 'e'
                    ? scene.Actions.Any(a => a.Effects.Any(x => x.Kind == AnimEffectKind.Vfx && x.Vfx is not null && key.AsSpan(1).SequenceEqual(x.Id)))
                    : scene.Find(key[1..]) is { IsVfx: true };
                if (!alive) (gone ??= []).Add(key);
            }
            if (gone is not null)
                foreach (var key in gone) cache.Remove(key);
        }
    }

    /// <summary>
    /// <paramref name="effect"/>·<paramref name="vfxObject"/>: 그리는 효과 또는 VFX 오브젝트(Godot 모습에서 거리 방출을 초당 방출로 바꿀 빠르기를 잴 때 — 새 시뮬레이션을 만들 때만).
    /// </summary>
    private static AnimVfxPicture? Render(AnimScene scene, string key, VfxEffect fx, int seed, int start, Source source, double frame, AnimView view,
        VfxLook look, AnimEffect? effect, AnimObject? vfxObject)
    {
        int fps = Math.Max(1, scene.Fps);
        int substeps = Math.Max(1, (int)Math.Ceiling(1.0 / (fps * VfxSimulation.MaxSubstep) - 1e-9));
        int q = (int)Math.Round((frame - start) * substeps);
        if (q < 0) return null;
        bool usesActor = source.ActorOf is not null && fx.Emitters.Any(x => x.Enabled && x.Texture == VfxBuiltinTextures.Actor);
        ulong print = Fingerprint(scene, source, usesActor);
        var cache = Caches.GetValue(scene, _ => new Dictionary<string, Runner?[]>());
        Runner?[] pool;
        lock (cache)
            if (!cache.TryGetValue(key, out pool!)) cache[key] = pool = new Runner?[PoolSize];
        lock (pool)
        {
            var r = Pick(scene, pool, fx, seed, fps, start, substeps, print, q, source, usesActor, look, effect, vfxObject);
            r.Used = Interlocked.Increment(ref _clock);
            double dt = 1.0 / (fps * substeps);
            while (r.Step < q)
            {
                var next = Measure(scene, source, start + (r.Step + 1) / (double)substeps, usesActor);
                var sim = r.Sim!;
                sim.Emitting = r.Last.Emit;
                sim.Actor = ActorFrame(r, next.Actor);
                sim.OriginX = next.X;
                sim.OriginY = next.Y;
                sim.OriginRotation = next.Rotation;
                sim.Step(dt);
                r.Last = next;
                r.Step++;
            }
            if (r.ImageStep != q) Draw(r, q);
            if (r.Image is not { } image) return null;
            // 그림을 놓는 평면: 그 시점 효과 자리의 깊이, 1칸 = 시뮬레이션 1px × 세계 크기
            double t = start + q / (double)substeps;
            var m = scene.WorldMatrix(source.Origin, t);
            var at = Vector3.Transform(new Vector3((float)(source.Origin.PivotX + source.OffsetX), (float)(source.Origin.PivotY + source.OffsetY), 0), m);
            double s = Scale(m);
            float x0 = (float)(r.ImageLeft * s), x1 = (float)((r.ImageLeft + image.Width) * s);
            float y0 = (float)(-r.ImageTop * s), y1 = (float)((image.Height - r.ImageTop) * s);
            Vector3[] local = [new(x0, y0, at.Z), new(x1, y0, at.Z), new(x1, y1, at.Z), new(x0, y1, at.Z)];
            var corners = new Vector2[4];
            for (int c = 0; c < 4; c++)
                if (!AnimRenderer.Project(scene, view, local[c], out corners[c])) return null;
            return new AnimVfxPicture(image, corners, at.Z);
        }
    }

    /// <summary>
    /// 이어 갈 시뮬레이션: 같은 효과·시드·fps·시작·장면 지문이고 <paramref name="q"/> 걸음을 넘지 않은 것 중 가장 멀리 간 것.
    /// 없으면 빈 칸 → 버릴 것(지문이 다름) → 가장 오래 안 쓴 칸을 처음부터.
    /// </summary>
    private static Runner Pick(AnimScene scene, Runner?[] pool, VfxEffect fx, int seed, int fps, int start, int substeps, ulong print, int q, Source source, bool usesActor,
        VfxLook look, AnimEffect? effect, AnimObject? vfxObject)
    {
        int best = -1;
        for (int i = 0; i < pool.Length; i++)
            if (pool[i] is { } r && r.Same(fx, seed, fps, start, substeps, print, look) && r.Step <= q && (best < 0 || r.Step > pool[best]!.Step)) best = i;
        if (best >= 0) return pool[best]!;
        best = 0;
        int Rank(Runner? r) => r is null ? 0 : !r.Same(fx, seed, fps, start, substeps, print, look) ? 1 : 2;
        for (int i = 1; i < pool.Length; i++)
        {
            int a = Rank(pool[i]), b = Rank(pool[best]);
            if (a < b || (a == b && a > 0 && pool[i]!.Used < pool[best]!.Used)) best = i;
        }
        // 처음부터: 시작 프레임 자리로 옮겨 놓고(이어 긋지 않음)
        var fresh = new Runner(fx, seed, fps, start, substeps, print, look);
        var first = Measure(scene, source, start, usesActor);
        var sim = new VfxSimulation(fx, seed) { Emitting = first.Emit, Look = look };
        if (look == VfxLook.Godot) sim.DistanceSpeed = AnimEngineExport.GodotDistanceSpeeds(scene, effect, vfxObject);
        sim.Actor = ActorFrame(fresh, first.Actor);
        sim.Teleport(first.X, first.Y, first.Rotation);
        fresh.Sim = sim;
        fresh.Last = first;
        return pool[best] = fresh;
    }

    /// <summary>
    /// 시뮬레이션에 넣는 값(<see cref="Measure"/>)을 정하는 장면 상태의 지문: fps, 붙는 점·회전 따름·방출 끝, 자리 오브젝트와 부모 사슬의 피벗·기본값·모든 키,
    /// 잔상을 쓰면 그 그림 오브젝트(와 부모 사슬)의 그림 프레임·길이·태그·기본 그림 애니메이션·모델·스킨까지. 프레임 수와 상관없이 키 수만큼만 든다.
    /// </summary>
    private static ulong Fingerprint(AnimScene scene, Source source, bool usesActor)
    {
        var h = new Hasher();
        h.Add(scene.Fps);
        h.Add(source.OffsetX);
        h.Add(source.OffsetY);
        h.Add(source.Follow ? 1 : 0);
        h.Add(source.EmitEnd);
        Chain(scene, source.Origin, ref h, false);
        if (usesActor && source.ActorOf is { } a) Chain(scene, a, ref h, true);
        return h.Value;
    }

    /// <summary>오브젝트와 그 부모 사슬(<see cref="AnimScene.WorldMatrix"/>·<see cref="AnimScene.IsShown"/>가 보는 것)을 지문에 더한다.</summary>
    private static void Chain(AnimScene scene, AnimObject o, ref Hasher h, bool picture)
    {
        int guard = 0;
        for (var p = o; p is not null && guard++ <= scene.Objects.Count; p = scene.Find(p.ParentId))
        {
            h.Add(p.Id.GetHashCode());
            h.Add(p.PivotX);
            h.Add(p.PivotY);
            // 사전 차례와 상관없게 항목 지문을 더함
            ulong values = 0;
            foreach (var (prop, v) in p.Values) values += Hasher.Mix(((ulong)(uint)prop << 32) | (uint)BitConverter.SingleToInt32Bits(v));
            h.Add(values);
            ulong tracks = 0;
            foreach (var (prop, track) in p.Tracks)
            {
                var t = new Hasher();
                t.Add((int)prop);
                foreach (var k in track.Keys)
                {
                    t.Add(k.Frame);
                    t.Add(BitConverter.SingleToInt32Bits(k.Value));
                    t.Add((int)k.Ease);
                    t.Add(k.Clip?.GetHashCode() ?? 0);
                    t.Add(k.Shape is null ? 0 : RuntimeHelpers.GetHashCode(k.Shape));
                    t.Add((int)k.Handle);
                }
                tracks += t.Value;
            }
            h.Add(tracks);
            if (!picture) continue;
            h.Add(p.Frames.Count);
            foreach (var f in p.Frames) h.Add(RuntimeHelpers.GetHashCode(f));
            foreach (int d in p.FrameDurations) h.Add(d);
            foreach (var tag in p.Tags) h.Add(tag.GetHashCode());
            h.Add(p.BaseClip.GetHashCode());
            h.Add(p.Model is null ? 0 : RuntimeHelpers.GetHashCode(p.Model));
            h.Add(p.SkinIndex);
        }
    }

    /// <summary>64비트 지문(FNV 섞기 + 끝 섞기).</summary>
    private struct Hasher()
    {
        private ulong _h = 14695981039346656037UL;

        public void Add(ulong v) => _h = (_h ^ Mix(v)) * 1099511628211UL;
        public void Add(long v) => Add((ulong)v);
        public void Add(int v) => Add((ulong)(uint)v);
        public void Add(double v) => Add((ulong)BitConverter.DoubleToInt64Bits(v));
        public readonly ulong Value => Mix(_h);

        /// <summary>splitmix64 끝 섞기.</summary>
        public static ulong Mix(ulong z)
        {
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>잔상 그림 자세를 시뮬레이션에 넣을 것으로(같은 자세면 같은 객체 — 태어난 파티클이 들고 있음).</summary>
    private static VfxActorFrame? ActorFrame(Runner r, ActorPose? pose)
    {
        if (pose is not { } p) return r.Actor = null;
        if (r.Actor is { } a && ReferenceEquals(a.Image, p.Image) && a.PivotX == p.PivotX && a.PivotY == p.PivotY && a.Rotation == p.Rotation
            && a.ScaleX == p.ScaleX && a.ScaleY == p.ScaleY) return a;
        return r.Actor = new VfxActorFrame(p.Image, p.PivotX, p.PivotY, p.Rotation, p.ScaleX, p.ScaleY);
    }

    /// <summary>장면 시점 <paramref name="t"/>(소수 프레임)에 시뮬레이션에 넣을 값.</summary>
    private static Sample Measure(AnimScene scene, Source source, double t, bool usesActor)
    {
        var o = source.Origin;
        var m = scene.WorldMatrix(o, t);
        var at = Vector3.Transform(new Vector3((float)(o.PivotX + source.OffsetX), (float)(o.PivotY + source.OffsetY), 0), m);
        double s = Scale(m);
        bool emit = double.IsNaN(source.EmitEnd) ? scene.IsShown(o, t) : t < source.EmitEnd;
        ActorPose? actor = null;
        if (usesActor && source.ActorOf is { Frames.Count: > 0 } a && scene.IsShown(a, t))
        {
            var (image, x, y, turned) = a.DrawnAt(t, scene.Fps);
            var dm = scene.DrawMatrix(a, t, turned);
            double det = dm.M11 * dm.M22 - dm.M12 * dm.M21;
            double sx = Math.Sqrt(dm.M11 * dm.M11 + dm.M12 * dm.M12) * (det < 0 ? -1 : 1), sy = Math.Sqrt(dm.M21 * dm.M21 + dm.M22 * dm.M22);
            actor = new ActorPose(image, a.PivotX - x, a.PivotY - y, Turn(dm), sx / s, sy / s);
        }
        // 장면(y 아래) → 시뮬레이션(y 위), 세계 크기로 나눈 px(그릴 때 다시 곱함)
        return new Sample(at.X / s, -at.Y / s, source.Follow ? Turn(m) : 0, emit, actor);
    }

    /// <summary>변형의 평면 크기(넓이 배율의 제곱근 — 0이면 아주 작게).</summary>
    private static double Scale(Matrix4x4 m) => Math.Max(1e-4, Math.Sqrt(Math.Abs((double)m.M11 * m.M22 - (double)m.M12 * m.M21)));

    /// <summary>
    /// 변형의 화면 회전을 시뮬레이션 각도로(도, 반시계 — 장면은 y 아래라 시계 방향이 +). 그림의 아래쪽 축으로 재서 좌우 뒤집기는 회전이 아님.
    /// </summary>
    private static double Turn(Matrix4x4 m) => -Math.Atan2(-m.M21, m.M22) * (180 / Math.PI);

    /// <summary>지금 파티클을 감싸는 정수 칸 범위(효과 자리에서 <see cref="MaxReach"/> 안)에 그린다.</summary>
    private static void Draw(Runner r, int q)
    {
        r.ImageStep = q;
        r.Image = null;
        var sim = r.Sim!;
        var b = sim.Bounds();
        if (b.IsEmpty) return;
        double ox = sim.OriginX, oy = sim.OriginY;
        int left = (int)Math.Floor(Math.Max(b.MinX, ox - MaxReach)), right = (int)Math.Ceiling(Math.Min(b.MaxX, ox + MaxReach));
        int bottom = (int)Math.Floor(Math.Max(b.MinY, oy - MaxReach)), top = (int)Math.Ceiling(Math.Min(b.MaxY, oy + MaxReach));
        int w = right - left, h = top - bottom;
        if (w <= 0 || h <= 0) return;
        var image = new PixelImage(w, h);
        sim.Render(image, left + w * 0.5, top - h * 0.5, clear: false);
        r.Image = image;
        r.ImageLeft = left;
        r.ImageTop = top;
    }
}
