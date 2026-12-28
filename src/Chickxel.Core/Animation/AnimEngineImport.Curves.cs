namespace Chickxel.Core.Animation;

/// <summary>
/// 엔진 곡선의 키 하나: 시각(초), 값, 들어오는·나가는 기울기(초당 값 — 무한이면 그쪽 구간은 왼쪽 키 값 그대로), 핸들 길이(옆 키까지 시간의 비 —
/// 1/3이면 Hermite, Unity의 무게 있는 탄젠트·Godot 베지어 트랙은 다른 값).
/// </summary>
internal readonly record struct EngineKey(double Time, double Value, double InSlope, double OutSlope,
    double InWeight = AnimShape.DefaultWeight, double OutWeight = AnimShape.DefaultWeight)
{
    public bool Plain => Math.Abs(InWeight - AnimShape.DefaultWeight) < 1e-6 && Math.Abs(OutWeight - AnimShape.DefaultWeight) < 1e-6;
}

/// <summary>엔진 파일에서 읽은 값 하나의 곡선(시간(초)의 함수 — 첫 키 앞·마지막 키 뒤는 끝 값 그대로).</summary>
internal abstract class EngineCurve
{
    /// <summary>키 시각(초, 차례대로).</summary>
    public abstract IReadOnlyList<double> Times { get; }

    public abstract double Value(double time);

    /// <summary>그 시각의 기울기(초당 값). 키 위에서는 <paramref name="fromLeft"/>에 따라 들어오는·나가는 쪽.</summary>
    public abstract double Slope(double time, bool fromLeft);

    /// <summary>값을 <c>a·v</c>로 바꾼 곡선.</summary>
    public abstract EngineCurve Scale(double a);

    /// <summary>모든 시각에서 같은 값인지(키가 없으면 true).</summary>
    public abstract bool IsFlat { get; }
}

/// <summary>
/// 키마다 양쪽 기울기·핸들 길이를 가진 곡선(Unity AnimationCurve, Godot 베지어 트랙): 키 사이는 3차 베지어(핸들 길이가 기본이면 Hermite),
/// 한쪽 기울기가 무한이면 왼쪽 키 값 그대로.
/// </summary>
internal sealed class BezierCurve : EngineCurve
{
    private readonly List<EngineKey> _keys;
    private readonly double[] _times;

    /// <summary>키는 시각 차례로 두고, 같은 시각의 키는 뒤 것만 남긴다. 값·시각이 수가 아닌 키는 뺀다.</summary>
    public BezierCurve(IEnumerable<EngineKey> keys)
    {
        _keys = [];
        foreach (var k in keys.Where(k => double.IsFinite(k.Time) && double.IsFinite(k.Value)).OrderBy(k => k.Time))
        {
            var key = k with { InSlope = Clean(k.InSlope), OutSlope = Clean(k.OutSlope) };
            if (_keys.Count > 0 && key.Time - _keys[^1].Time < 1e-9) _keys[^1] = key;
            else _keys.Add(key);
        }
        _times = [.. _keys.Select(k => k.Time)];
    }

    /// <summary>수가 아닌 기울기(NaN)는 0, 무한은 +∞ 하나로.</summary>
    private static double Clean(double slope) => double.IsNaN(slope) ? 0 : double.IsInfinity(slope) ? double.PositiveInfinity : slope;

    public IReadOnlyList<EngineKey> Keys => _keys;
    public override IReadOnlyList<double> Times => _times;

    /// <summary>키 <paramref name="index"/>에서 다음 키까지가 왼쪽 값 그대로인지(상수 탄젠트).</summary>
    public bool Holds(int index) => double.IsInfinity(_keys[index].OutSlope) || double.IsInfinity(_keys[index + 1].InSlope);

    /// <summary>그 시각에 있는 키 번호(없으면 −1).</summary>
    public int IndexAt(double time)
    {
        int i = Array.BinarySearch(_times, time);
        if (i >= 0) return i;
        i = ~i;
        if (i < _times.Length && Math.Abs(_times[i] - time) < 1e-7) return i;
        return i > 0 && Math.Abs(_times[i - 1] - time) < 1e-7 ? i - 1 : -1;
    }

    /// <summary><paramref name="time"/>이 든 구간의 앞 키 번호(첫 키 앞이면 −1, 마지막 키부터는 마지막 번호).</summary>
    private int Piece(double time)
    {
        int i = Array.BinarySearch(_times, time);
        return i >= 0 ? i : ~i - 1;
    }

    public override double Value(double time)
    {
        if (_keys.Count == 0) return 0;
        int i = Piece(time);
        if (i < 0) return _keys[0].Value;
        if (i >= _keys.Count - 1) return _keys[^1].Value;
        var (k0, k1) = (_keys[i], _keys[i + 1]);
        if (Holds(i)) return k0.Value;
        double dt = k1.Time - k0.Time, s = (time - k0.Time) / dt;
        if (Math.Abs(k0.OutWeight - AnimShape.DefaultWeight) < 1e-6 && Math.Abs(k1.InWeight - AnimShape.DefaultWeight) < 1e-6)
        {
            double s2 = s * s, s3 = s2 * s;
            return (2 * s3 - 3 * s2 + 1) * k0.Value + (s3 - 2 * s2 + s) * k0.OutSlope * dt + (-2 * s3 + 3 * s2) * k1.Value + (s3 - s2) * k1.InSlope * dt;
        }
        // 무게 있는 핸들: 시간 축 베지어 x(u) = s를 풀어 그 자리의 값
        double x1 = Math.Clamp(k0.OutWeight, 0, 1), x2 = 1 - Math.Clamp(k1.InWeight, 0, 1);
        double y1 = k0.Value + k0.OutSlope * x1 * dt, y2 = k1.Value - k1.InSlope * (1 - x2) * dt;
        double lo = 0, hi = 1, u = s;
        for (int n = 0; n < 60; n++)
        {
            double x = Bezier(0, x1, x2, 1, u) - s;
            if (Math.Abs(x) < 1e-13) break;
            if (x > 0) hi = u;
            else lo = u;
            double d = 3 * ((1 - u) * (1 - u) * x1 + 2 * (1 - u) * u * (x2 - x1) + u * u * (1 - x2));
            double next = d > 1e-12 ? u - x / d : double.NaN;
            u = next > lo && next < hi ? next : (lo + hi) / 2;
        }
        return Bezier(k0.Value, y1, y2, k1.Value, u);
    }

    private static double Bezier(double a, double b, double c, double d, double u)
    {
        double v = 1 - u;
        return v * v * v * a + 3 * v * v * u * b + 3 * v * u * u * c + u * u * u * d;
    }

    public override double Slope(double time, bool fromLeft)
    {
        if (_keys.Count == 0) return 0;
        int at = IndexAt(time);
        if (at >= 0)
        {
            if (fromLeft) return at == 0 || Holds(at - 1) ? 0 : _keys[at].InSlope;
            return at == _keys.Count - 1 || Holds(at) ? 0 : _keys[at].OutSlope;
        }
        int i = Piece(time);
        if (i < 0 || i >= _keys.Count - 1 || Holds(i)) return 0;
        var (k0, k1) = (_keys[i], _keys[i + 1]);
        double dt = k1.Time - k0.Time;
        if (Math.Abs(k0.OutWeight - AnimShape.DefaultWeight) < 1e-6 && Math.Abs(k1.InWeight - AnimShape.DefaultWeight) < 1e-6)
        {
            double s = (time - k0.Time) / dt, s2 = s * s;
            return ((6 * s2 - 6 * s) * k0.Value + (3 * s2 - 4 * s + 1) * k0.OutSlope * dt + (-6 * s2 + 6 * s) * k1.Value + (3 * s2 - 2 * s) * k1.InSlope * dt) / dt;
        }
        double h = dt * 1e-6;
        return fromLeft ? (Value(time) - Value(time - h)) / h : (Value(time + h) - Value(time)) / h;
    }

    public override EngineCurve Scale(double a)
        => new BezierCurve(_keys.Select(k => k with { Value = k.Value * a, InSlope = ScaleSlope(k.InSlope, a), OutSlope = ScaleSlope(k.OutSlope, a) }));

    private static double ScaleSlope(double slope, double a) => double.IsInfinity(slope) ? slope : slope * a;

    public override bool IsFlat
    {
        get
        {
            for (int i = 1; i < _keys.Count; i++)
                if (_keys[i].Value != _keys[0].Value) return false;
            for (int i = 0; i < _keys.Count - 1; i++)
                if (!Holds(i) && (_keys[i].OutSlope != 0 || _keys[i + 1].InSlope != 0)) return false;
            return true;
        }
    }

    /// <summary>
    /// 곡선을 바꾸지 않는 키를 뺀 것(내보낼 때 엔진 형식 때문에 생긴 키를 되돌림): <paramref name="stop"/>초(클립 끝) 뒤에 평평하게 이어지는 마지막 키,
    /// 그리고 앞뒤 키만으로 같은 3차 곡선이 되는 가운데 키(벡터 곡선의 성분끼리 키 시각을 맞추느라 곡선 위에 넣은 키). 무게 있는 핸들의 키는 건드리지 않는다.
    /// </summary>
    public BezierCurve Simplified(double stop)
    {
        var keys = _keys.ToList();
        static bool Flat(EngineKey a, EngineKey b)
            => a.Value == b.Value && (double.IsInfinity(a.OutSlope) || double.IsInfinity(b.InSlope) || (a.OutSlope == 0 && b.InSlope == 0));
        while (keys.Count > 1 && keys[^1].Time >= stop - 1e-7 && Flat(keys[^2], keys[^1])) keys.RemoveAt(keys.Count - 1);
        for (int i = 1; i < keys.Count - 1;)
        {
            var (a, k, b) = (keys[i - 1], keys[i], keys[i + 1]);
            if (Removable(a, k, b)) keys.RemoveAt(i);
            else i++;
        }
        return keys.Count == _keys.Count ? this : new BezierCurve(keys);
    }

    /// <summary>키 <paramref name="k"/>가 없어도 <paramref name="a"/>→<paramref name="b"/>의 3차 곡선이 그 키의 값·기울기를 그대로 지나는지.</summary>
    private static bool Removable(EngineKey a, EngineKey k, EngineKey b)
    {
        if (!a.Plain || !k.Plain || !b.Plain) return false;
        bool holdLeft = double.IsInfinity(a.OutSlope) || double.IsInfinity(k.InSlope), holdRight = double.IsInfinity(k.OutSlope) || double.IsInfinity(b.InSlope);
        // 값이 그대로인 계단 사이의 키
        if (holdLeft && holdRight) return k.Value == a.Value;
        if (holdLeft || holdRight || k.InSlope != k.OutSlope) return false;
        double dt = b.Time - a.Time, s = (k.Time - a.Time) / dt, s2 = s * s, s3 = s2 * s;
        double value = (2 * s3 - 3 * s2 + 1) * a.Value + (s3 - 2 * s2 + s) * a.OutSlope * dt + (-2 * s3 + 3 * s2) * b.Value + (s3 - s2) * b.InSlope * dt;
        double slope = ((6 * s2 - 6 * s) * a.Value + (3 * s2 - 4 * s + 1) * a.OutSlope * dt + (-6 * s2 + 6 * s) * b.Value + (3 * s2 - 2 * s) * b.InSlope * dt) / dt;
        double size = Math.Max(1e-6, Math.Max(Math.Abs(a.Value), Math.Max(Math.Abs(k.Value), Math.Abs(b.Value))));
        double speed = Math.Max(Math.Abs(k.InSlope), Math.Abs(b.Value - a.Value) / dt);
        return Math.Abs(value - k.Value) <= 2e-6 * size && Math.Abs(slope - k.InSlope) <= 1e-4 * speed + 1e-6 * size / dt;
    }
}

/// <summary>값을 계산해 주는 곡선(Godot 값 트랙 — 키 사이를 transition·3차 보간으로 잇는 함수). 기울기는 값의 차로 잰다.</summary>
internal sealed class FunctionCurve(IReadOnlyList<double> times, Func<double, double> value, bool flat) : EngineCurve
{
    public override IReadOnlyList<double> Times => times;
    public override double Value(double time) => value(time);

    public override double Slope(double time, bool fromLeft)
    {
        const double h = 1e-6;
        return fromLeft ? (value(time) - value(time - h)) / h : (value(time + h) - value(time)) / h;
    }

    public override EngineCurve Scale(double a) => new FunctionCurve(times, t => value(t) * a, flat);
    public override bool IsFlat => flat;
}

/// <summary>
/// 엔진 곡선 → 키 트랙(<see cref="AnimEngineExport"/>의 <see cref="AnimCurves"/>를 거꾸로): 프레임(시각 × 초당 프레임)에 놓인 키는 키로,
/// 키 사이는 아는 모양(<see cref="AnimEase"/>)이면 그 모양, 아니면 직접 다듬은 모양(<see cref="AnimShape"/> — 프레임 사이에 있던 키는 모양점)으로 옮긴다.
/// 값 차의 비율로 나타낼 수 없는 구간(처음·끝 값이 같은데 사이에 움직임)은 그 안의 프레임에 키를 더 넣는다.
/// </summary>
internal static class AnimEngineCurves
{
    /// <summary>프레임에 놓인 키로 볼 거리(프레임).</summary>
    private const double FrameSnap = 1e-3;

    /// <summary>모양을 알아볼 때·다듬은 모양을 확인할 때의 허용 오차(구간 값 차에 대한 비).</summary>
    private const double EaseTolerance = 1.5e-3, ShapeTolerance = 4e-3;

    /// <summary>알아보는 모양(차례대로 견줌 — 계단은 따로).</summary>
    private static readonly AnimEase[] Eases =
    [
        AnimEase.Linear, AnimEase.EaseIn, AnimEase.EaseOut, AnimEase.EaseInOut, AnimEase.CubicIn, AnimEase.CubicOut, AnimEase.CubicInOut,
        AnimEase.BackIn, AnimEase.BackOut, AnimEase.BackInOut, AnimEase.ElasticOut, AnimEase.ElasticIn, AnimEase.BounceOut, AnimEase.BounceIn,
    ];

    private const int Samples = 24;

    /// <summary>키 값을 다듬는 자리 수(엔진 파일의 7자리 수에서 생긴 끝자리 오차를 지움).</summary>
    public static float Clean(double value) => (float)Math.Round(value, 4);

    /// <summary>
    /// 곡선을 트랙으로. <paramref name="lastFrame"/>(클립 끝 프레임)보다 뒤의 키는 그 프레임에서 자른다. 키가 없으면 빈 트랙.
    /// </summary>
    public static AnimTrack ToTrack(EngineCurve curve, double fps, int lastFrame)
    {
        var track = new AnimTrack();
        var times = curve.Times;
        if (times.Count == 0) return track;
        lastFrame = Math.Max(0, lastFrame);
        var anchors = new SortedSet<int>();
        void Anchor(double frame) => anchors.Add((int)Math.Clamp(Math.Round(frame), 0, lastFrame));
        foreach (double t in times)
            if (t * fps is var f && Math.Abs(f - Math.Round(f)) <= FrameSnap) Anchor(f);
        // 프레임 사이에서 시작·끝나는 곡선: 그 바깥 프레임에도 키
        Anchor(Math.Floor(times[0] * fps + FrameSnap));
        Anchor(Math.Ceiling(times[^1] * fps - FrameSnap));
        var frames = anchors.ToList();
        var values = new double[frames.Count];
        for (int i = 0; i < frames.Count; i++) values[i] = curve.Value(frames[i] / fps);
        int budget = MergeBudget;
        for (int i = 0; i < frames.Count - 1;)
        {
            if (Merged(curve, fps, frames, values, i, ref budget) is var (end, ease))
            {
                track.Set(new AnimKey(frames[i], Clean(values[i]), ease));
                i = end;
                continue;
            }
            Span(track, curve, fps, frames[i], frames[i + 1]);
            i++;
        }
        track.Set(new AnimKey(frames[^1], Clean(curve.Value(frames[^1] / fps))));
        return track;
    }

    /// <summary>키 여럿을 구간 하나로 합쳐 볼 때의 가장 긴 구간(프레임)과, 트랙 하나에서 모양을 견줘 보는 횟수의 한도(키가 아주 많은 트랙이 느려지지 않게).</summary>
    private const int MergeFrames = 600, MergeBudget = 400_000;

    /// <summary>키를 합칠 때의 허용 오차(구간 값 차에 대한 비 — 진짜 키를 잃지 않게 모양을 알아볼 때보다 빡빡하게. 내보내기가 풀어 넣은 키는 1e-4 안).</summary>
    private const double MergeTolerance = 3e-4;

    /// <summary>
    /// 키 <paramref name="i"/>에서 시작해 사이의 키들을 지나 뒤의 키까지가 아는 모양 하나(<see cref="Eases"/>)와 같으면 그 끝 키 번호와 모양(가장 먼 것). 없으면 null.
    /// 내보낼 때 엔진이 따라 할 수 없는 모양을 풀어 넣은 키(Unity: 출렁이는 모양의 사이 키가 프레임에 놓인 것, Godot: 프레임마다 직선으로 이은 키)를 원래 모양으로 되돌리고,
    /// 한 직선 위의 키·값이 그대로인 키도 하나로 줄인다. 프레임마다 직선으로 이어진 키들은 프레임에서만 견주고(그 사이는 원래 모양이 아님), 그 밖에는 사이도 고르게 견준다.
    /// </summary>
    private static (int End, AnimEase Ease)? Merged(EngineCurve curve, double fps, List<int> frames, double[] values, int i, ref int budget)
    {
        if (budget <= 0 || i + 2 >= frames.Count) return null;
        int far = i + 1;
        while (far + 1 < frames.Count && frames[far + 1] - frames[i] <= MergeFrames) far++;
        double va = values[i];
        // 프레임마다 키가 있고 그 사이가 직선인 데까지(풀어 넣은 키)
        int baked = i;
        while (baked < far && frames[baked + 1] == frames[baked] + 1
               && Math.Abs(curve.Value((frames[baked] + 0.5) / fps) - (values[baked] + values[baked + 1]) / 2) <= 1e-6 * Math.Max(1, Math.Abs(values[baked]))) baked++;
        for (int j = far; j >= i + 2 && budget > 0; j--)
        {
            int a = frames[i], b = frames[j], middle = (i + j) / 2;
            double dv = values[j] - va, size = Math.Max(Math.Abs(va), Math.Abs(values[j])), tiny = 1e-6 * Math.Max(1, size);
            bool dense = j <= baked;
            if (Math.Abs(dv) <= tiny)
            {
                // 값이 그대로인 키들
                budget--;
                bool flat = true;
                for (int k = i + 1; k < j && flat; k++) flat = Math.Abs(values[k] - va) <= tiny;
                for (int k = 1; k < Samples && flat && !dense; k++) flat = Math.Abs(curve.Value((a + (b - a) * (double)k / Samples) / fps) - va) <= tiny;
                if (flat) return (j, AnimEase.Linear);
                continue;
            }
            double U(int k) => (frames[k] - a) / (double)(b - a);
            double atMiddle = (values[middle] - va) / dv, uMiddle = U(middle);
            foreach (var ease in Eases)
            {
                budget--;
                if (Math.Abs(atMiddle - AnimTrack.Ease(ease, uMiddle)) > MergeTolerance) continue;
                // 프레임에서만 견줄 때 점이 몇 없으면 굽은 모양은 우연히도 맞는다
                if (dense && ease != AnimEase.Linear && j - i < 4) continue;
                bool same = true;
                for (int k = i + 1; k < j && same; k++) same = Math.Abs((values[k] - va) / dv - AnimTrack.Ease(ease, U(k))) <= MergeTolerance;
                for (int k = 1; k < Samples && same && !dense; k++)
                    same = Math.Abs((curve.Value((a + (b - a) * (double)k / Samples) / fps) - va) / dv - AnimTrack.Ease(ease, (double)k / Samples)) <= MergeTolerance;
                if (same) return (j, ease);
            }
        }
        return null;
    }

    /// <summary>프레임 <paramref name="a"/>~<paramref name="b"/> 구간의 키(끝 키는 빼고)를 넣는다.</summary>
    private static void Span(AnimTrack track, EngineCurve curve, double fps, int a, int b)
    {
        double ta = a / fps, tb = b / fps, dt = tb - ta;
        double va = curve.Value(ta), vb = curve.Value(tb), dv = vb - va;
        var values = new double[Samples + 1];
        double reach = 0, size = Math.Max(Math.Abs(va), Math.Abs(vb));
        for (int k = 1; k < Samples; k++)
        {
            values[k] = curve.Value(ta + dt * k / Samples);
            reach = Math.Max(reach, Math.Abs(values[k] - va));
            size = Math.Max(size, Math.Abs(values[k]));
        }
        double tiny = 1e-6 * Math.Max(1, size);
        void Split()
        {
            int mid = (a + b) / 2;
            Span(track, curve, fps, a, mid);
            Span(track, curve, fps, mid, b);
        }
        if (reach <= tiny)
        {
            // 끝까지 그대로: 값이 같으면 평평, 끝에서 바뀌면 계단(끝 바로 앞까지 그대로일 때만 — 아니면 그 안에서 바뀐 것)
            if (Math.Abs(dv) <= tiny) track.Set(new AnimKey(a, Clean(va)));
            else if (Math.Abs(curve.Value(tb - dt * 1e-6) - va) <= tiny) track.Set(new AnimKey(a, Clean(va), AnimEase.Step));
            else if (b - a > 1) Split();
            else track.Set(new AnimKey(a, Clean(va)));
            return;
        }
        // 값 차로 나눌 수 없는 구간(처음·끝이 같거나 그 차보다 훨씬 크게 움직임): 안쪽 프레임에 키를 더 넣는다
        if (Math.Abs(dv) <= tiny || reach > 16 * Math.Abs(dv))
        {
            if (b - a > 1) Split();
            else track.Set(new AnimKey(a, Clean(va)));
            return;
        }
        double G(double u) => (curve.Value(ta + dt * u) - va) / dv;
        foreach (var ease in Eases)
        {
            bool same = true;
            for (int k = 1; k < Samples && same; k++) same = Math.Abs((values[k] - va) / dv - AnimTrack.Ease(ease, (double)k / Samples)) <= EaseTolerance;
            if (!same) continue;
            track.Set(new AnimKey(a, Clean(va), ease));
            return;
        }
        var shape = DirectShape(curve, ta, tb, dv) ?? FittedShape(curve, ta, tb, va, dv);
        bool close = true;
        for (int k = 1; k < 2 * Samples && close; k++)
        {
            double u = k / (2.0 * Samples);
            close = Math.Abs(shape.Evaluate(u) - G(u)) <= ShapeTolerance;
        }
        if (close) track.Set(new AnimKey(a, Clean(va), AnimEase.Linear, Shape: shape, Handle: AnimHandleMode.Free));
        else if (b - a > 1) Split();
        else track.Set(new AnimKey(a, Clean(va)));
    }

    /// <summary>
    /// 구간 양 끝이 곡선의 키이고 사이가 모두 베지어 조각이면 키를 그대로 모양점으로(기울기·핸들 길이를 구간 비율로 — 정확히 같은 곡선). 아니면 null.
    /// </summary>
    private static AnimShape? DirectShape(EngineCurve curve, double ta, double tb, double dv)
    {
        if (curve is not BezierCurve bezier || bezier.IndexAt(ta) is not (>= 0 and var first) || bezier.IndexAt(tb) is not (>= 0 and var last) || last <= first) return null;
        for (int i = first; i < last; i++)
            if (bezier.Holds(i)) return null;
        double dt = tb - ta, k = dt / dv;
        var keys = bezier.Keys;
        var points = new List<AnimShapePoint>(last - first - 1);
        for (int i = first + 1; i < last; i++)
        {
            var key = keys[i];
            points.Add(new AnimShapePoint((key.Time - ta) / dt, (key.Value - keys[first].Value) / dv, key.InSlope * k, key.OutSlope * k, key.InWeight, key.OutWeight,
                Math.Abs(key.InSlope - key.OutSlope) <= 1e-9 * Math.Max(1, Math.Abs(key.InSlope)) ? AnimHandleMode.Aligned : AnimHandleMode.Free));
        }
        return new AnimShape(points, keys[first].OutSlope * k, keys[last].InSlope * k, keys[first].OutWeight, keys[last].InWeight);
    }

    /// <summary>
    /// 곡선을 따라가는 모양: 곡선의 키 시각(기울기가 꺾일 수 있는 곳)에서 나누고, 조각의 양 끝 값·기울기로 만든 3차 곡선이 곡선과 다르면 반씩 더 나눈다
    /// (<see cref="AnimCurves"/>가 출렁이는 모양에 키를 넣는 것과 같은 방식).
    /// </summary>
    private static AnimShape FittedShape(EngineCurve curve, double ta, double tb, double va, double dv)
    {
        double dt = tb - ta;
        double G(double u) => (curve.Value(ta + dt * u) - va) / dv;
        double S(double u, bool fromLeft) => curve.Slope(ta + dt * u, fromLeft) * dt / dv;
        var cuts = new List<double>();
        void Divide(double u0, double u1)
        {
            double h = u1 - u0;
            if (h < 2 * AnimShape.MinGap) return;
            double f0 = G(u0), f1 = G(u1), m0 = S(u0, false) * h, m1 = S(u1, true) * h;
            bool close = true;
            for (int k = 1; k < 8 && close; k++)
            {
                double s = k / 8.0, s2 = s * s, s3 = s2 * s;
                double hermite = (2 * s3 - 3 * s2 + 1) * f0 + (s3 - 2 * s2 + s) * m0 + (-2 * s3 + 3 * s2) * f1 + (s3 - s2) * m1;
                close = Math.Abs(hermite - G(u0 + s * h)) <= ShapeTolerance / 4;
            }
            if (close) return;
            double mid = (u0 + u1) / 2;
            Divide(u0, mid);
            cuts.Add(mid);
            Divide(mid, u1);
        }
        double from = 0;
        foreach (double t in curve.Times)
        {
            double u = (t - ta) / dt;
            if (u < AnimShape.MinGap || u > 1 - AnimShape.MinGap || u - from < AnimShape.MinGap) continue;
            Divide(from, u);
            cuts.Add(u);
            from = u;
        }
        Divide(from, 1);
        return new AnimShape(cuts.Select(u => new AnimShapePoint(u, G(u), S(u, true), S(u, false), Mode: AnimHandleMode.Free)), S(0, false), S(1, true));
    }

    /// <summary>
    /// 프레임마다 값을 직선으로 잇는 트랙(프레임 0 ~ <paramref name="lastFrame"/>): 앞뒤 키와 한 직선 위에 있는 키는 뺀다(프레임마다 계산해야 하는 값 —
    /// 부모 알파로 나눈 불투명도, 차례가 다른 오일러 회전).
    /// </summary>
    public static AnimTrack Sampled(Func<int, double> valueAt, int lastFrame)
    {
        var track = new AnimTrack();
        var values = new double[lastFrame + 1];
        for (int f = 0; f <= lastFrame; f++) values[f] = valueAt(f);
        int kept = 0;
        track.Set(new AnimKey(0, Clean(values[0])));
        for (int f = 1; f < lastFrame; f++)
        {
            double expected = values[kept] + (values[f + 1] - values[kept]) * (f - kept) / (f + 1 - kept);
            if (Math.Abs(values[f] - expected) <= 1e-5) continue;
            track.Set(new AnimKey(f, Clean(values[f])));
            kept = f;
        }
        if (lastFrame > 0) track.Set(new AnimKey(lastFrame, Clean(values[lastFrame])));
        return track;
    }

    /// <summary>모든 키 값이 같은 트랙을 키 하나로 줄인다(값이 <paramref name="baseValue"/>와 같으면 키 없음 — 기본값으로 충분).</summary>
    public static AnimTrack? Trim(AnimTrack track, float baseValue)
    {
        var keys = track.Keys;
        if (keys.Count == 0) return null;
        for (int i = 1; i < keys.Count; i++)
            if (keys[i].Value != keys[0].Value) return track;
        if (Math.Abs(keys[0].Value - baseValue) <= 1e-4f) return null;
        var one = new AnimTrack();
        one.Set(new AnimKey(0, keys[0].Value));
        return one;
    }
}
