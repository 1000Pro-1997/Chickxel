namespace Chickxel.Core.Animation;

/// <summary>
/// Hermite 곡선 키 하나(게임 엔진 곡선과 같은 꼴): 시각(초), 값, 들어오는·나가는 기울기(초당 값).
/// 기울기가 무한이면 그 구간은 왼쪽 키 값 그대로(Unity 상수 탄젠트 — 앞 키의 나가는 쪽이나 뒤 키의 들어오는 쪽 중 하나만 무한이어도).
/// </summary>
internal readonly record struct HermiteKey(double Time, double Value, double InSlope, double OutSlope);

/// <summary>
/// 키 트랙(<see cref="AnimTrack"/>)을 Hermite 곡선으로 옮긴다. 3차 이하 다항식인 모양(<see cref="HermiteExact"/>)은
/// 키마다 기울기만 맞추면 정확히 같은 곡선이 된다: 구간 A→B(값 차 dv, dt초)에서
/// Linear 나감(A) = 들어옴(B) = dv/dt, EaseIn 0 · 2dv/dt, EaseOut 2dv/dt · 0, EaseInOut 0 · 0, CubicIn 0 · 3dv/dt, CubicOut 3dv/dt · 0, Step 무한,
/// BackIn 0 · (3c₃ − 2c₁)dv/dt, BackOut (3c₃ − 2c₁)dv/dt · 0. 그 밖의 모양(출렁임·통통·앞뒤 반씩 다른 모양)은 구간 안에 키를 더 넣는다(<see cref="InnerKeys"/> —
/// 그 시각의 참값과 참 기울기를 둔 키를, 키 사이 곡선이 모양과 <see cref="InnerTolerance"/> 안에서 같아질 때까지 촘촘히 — 통통의 꺾이는 곳에는 꼭 키).
/// 중간에 키를 넣어야 할 때(성분 곡선을 한 벡터 곡선으로 합칠 때·끝 자르기)는 그 시각의 값과 미분을 양쪽 기울기로 둬 3차 곡선을 나눈다 — 역시 정확하다.
/// </summary>
internal static class AnimCurves
{
    /// <summary>같은 시각으로 볼 거리(초).</summary>
    private const double TimeEpsilon = 1e-9;

    /// <summary>Hermite 곡선(3차 하나)으로 정확히 옮길 수 있는 모양.</summary>
    public static bool HermiteExact(AnimEase ease)
        => ease is AnimEase.Linear or AnimEase.EaseIn or AnimEase.EaseOut or AnimEase.EaseInOut or AnimEase.Step or AnimEase.BackIn or AnimEase.BackOut
            or AnimEase.CubicIn or AnimEase.CubicOut;

    /// <summary>구간 하나의 앞 키 나가는 기울기와 뒤 키 들어오는 기울기(초당). 값이 그대로면 0(계단도). <see cref="HermiteExact"/>인 모양만.</summary>
    public static (double Out, double In) SegmentSlopes(AnimEase ease, double dv, double dt)
    {
        if (dv == 0 || dt <= 0) return (0, 0);
        const double back = 3 * AnimTrack.BackC3 - 2 * AnimTrack.BackC1;
        return ease switch
        {
            AnimEase.EaseIn => (0, 2 * dv / dt),
            AnimEase.EaseOut => (2 * dv / dt, 0),
            AnimEase.CubicIn => (0, 3 * dv / dt),
            AnimEase.CubicOut => (3 * dv / dt, 0),
            AnimEase.EaseInOut => (0, 0),
            AnimEase.Step => (double.PositiveInfinity, double.PositiveInfinity),
            AnimEase.BackIn => (0, back * dv / dt),
            AnimEase.BackOut => (back * dv / dt, 0),
            _ => (dv / dt, dv / dt),
        };
    }

    /// <summary>키 값이 모두 같은지(움직이지 않는 트랙 — 고정 값으로 씀).</summary>
    public static bool IsConstant(AnimTrack track)
    {
        var keys = track.Keys;
        for (int i = 1; i < keys.Count; i++)
            if (keys[i].Value != keys[0].Value) return false;
        return true;
    }

    /// <summary>
    /// 트랙 → Hermite 키(시각 = 프레임 ÷ <paramref name="fps"/>): 키마다 하나, 출렁임·통통 구간은 그 안에 키를 더(<see cref="InnerKeys"/>),
    /// 직접 다듬은 모양(<see cref="AnimKey.Shape"/>)은 모양점마다 키를 더(모양점 사이도 Hermite라 정확히 같음).
    /// 첫 키의 들어오는 기울기와 마지막 키의 나가는 기울기는 0(앞·뒤는 값 그대로 — 그 밖에 키를 넣어도 평평하게 이어짐).
    /// </summary>
    public static List<HermiteKey> FromTrack(AnimTrack track, double fps)
    {
        var keys = track.Keys;
        var result = new List<HermiteKey>(keys.Count);
        for (int i = 0; i < keys.Count; i++)
        {
            double inSlope = 0, outSlope = 0;
            if (i > 0) inSlope = EndSlopes(keys[i - 1], keys[i], fps).In;
            if (i < keys.Count - 1) outSlope = EndSlopes(keys[i], keys[i + 1], fps).Out;
            result.Add(new HermiteKey(keys[i].Frame / fps, keys[i].Value, inSlope, outSlope));
            if (i < keys.Count - 1 && keys[i].Shape is { } shape)
                result.AddRange(InnerKeys(keys[i], keys[i + 1], fps, shape.Evaluate, shape.Slope, [.. shape.Knots.Skip(1).SkipLast(1).Select(k => k.T)]));
            else if (i < keys.Count - 1 && !HermiteExact(keys[i].Ease))
            {
                var ease = keys[i].Ease;
                result.AddRange(InnerKeys(keys[i], keys[i + 1], fps, t => AnimTrack.Ease(ease, t), (t, left) => EaseSlope(ease, t, left), Kinks(ease)));
            }
        }
        return result;
    }

    /// <summary>구간 양 끝 기울기(초당): 다듬은 모양은 그 끝 기울기, 3차로 옮길 수 있는 모양은 <see cref="SegmentSlopes"/>, 출렁임·통통은 모양의 참 기울기.</summary>
    private static (double Out, double In) EndSlopes(AnimKey a, AnimKey b, double fps)
    {
        double dv = b.Value - (double)a.Value, dt = (b.Frame - a.Frame) / fps;
        if (a.Shape is { } shape)
            return dv == 0 || dt <= 0 ? (0, 0) : (dv * shape.Knots[0].Out / dt, dv * shape.Knots[^1].In / dt);
        if (HermiteExact(a.Ease)) return SegmentSlopes(a.Ease, dv, dt);
        if (dv == 0 || dt <= 0) return (0, 0);
        return (dv * EaseSlope(a.Ease, 0, fromLeft: false) / dt, dv * EaseSlope(a.Ease, 1, fromLeft: true) / dt);
    }

    /// <summary>구간 안에 넣는 키의 허용 오차(구간 값 차에 대한 비 — 100 픽셀을 움직이면 0.01 픽셀).</summary>
    internal const double InnerTolerance = 1e-4;

    /// <summary>구간을 이보다 잘게는 나누지 않는다(진행 0~1에 대한 비).</summary>
    private const double MinPiece = 1.0 / 1024;

    /// <summary>
    /// 3차 하나로 옮길 수 없는 구간 A→B 안의 키(A·B는 빼고, 시각 차례): 진행 0~1을 꼭 나눌 곳(<paramref name="breaks"/> — 통통 튀는 곳·다듬은 모양의 점)에서 나누고,
    /// 그 사이를 반씩 나누며 양 끝의 참값·참 기울기로 만든 3차 곡선이 여러 점에서 모양(<paramref name="f"/>)과 <see cref="InnerTolerance"/> 넘게 다르면 더 나눈다
    /// (핸들 길이가 기본인 다듬은 구간은 나누지 않아도 같음). 꼭 나눌 곳의 키는 양쪽 기울기를 따로.
    /// </summary>
    private static List<HermiteKey> InnerKeys(AnimKey a, AnimKey b, double fps, Func<double, double> f, Func<double, bool, double> slope, double[] breaks)
    {
        var points = new List<double>();
        double dv = b.Value - (double)a.Value;
        if (dv == 0 || b.Frame <= a.Frame) return [];
        double F(double t) => f(t);
        void Divide(double t0, double t1)
        {
            double h = t1 - t0, f0 = F(t0), f1 = F(t1);
            double m0 = slope(t0, false) * h, m1 = slope(t1, true) * h;
            bool close = true;
            for (int k = 1; k < 8 && close; k++)
            {
                double s = k / 8.0, s2 = s * s, s3 = s2 * s;
                double hermite = (2 * s3 - 3 * s2 + 1) * f0 + (s3 - 2 * s2 + s) * m0 + (-2 * s3 + 3 * s2) * f1 + (s3 - s2) * m1;
                close = Math.Abs(hermite - F(t0 + s * h)) <= InnerTolerance;
            }
            if (close || h <= MinPiece) return;
            double mid = (t0 + t1) / 2;
            Divide(t0, mid);
            points.Add(mid);
            Divide(mid, t1);
        }
        double[] kinks = breaks;
        double from = 0;
        foreach (double kink in kinks.Append(1))
        {
            Divide(from, kink);
            if (kink < 1) points.Add(kink);
            from = kink;
        }
        double dt = (b.Frame - a.Frame) / fps;
        return points.Select(t => new HermiteKey((a.Frame + t * (b.Frame - a.Frame)) / fps, a.Value + dv * F(t),
            dv * slope(t, true) / dt, dv * slope(t, false) / dt)).ToList();
    }

    private const double BounceN = 7.5625, BounceD = 2.75;

    /// <summary>기울기가 꺾이는 곳(통통 튀는 곳 — 진행 0~1, 차례대로). 없으면 빈 배열.</summary>
    internal static double[] Kinks(AnimEase ease) => ease switch
    {
        AnimEase.BounceOut => [1 / BounceD, 2 / BounceD, 2.5 / BounceD],
        AnimEase.BounceIn => [1 - 2.5 / BounceD, 1 - 2 / BounceD, 1 - 1 / BounceD],
        _ => [],
    };

    /// <summary>
    /// 모양(<see cref="AnimTrack.Ease"/>)의 기울기(진행 0~1당). <paramref name="fromLeft"/> = 꺾이는 곳에서 왼쪽에서 다가갈 때의 기울기.
    /// 거꾸로 된 모양(…In)은 원래 모양을 뒤집어(1 − f(1 − t)) 그 기울기를 쓴다. 계단은 0.
    /// </summary>
    internal static double EaseSlope(AnimEase ease, double t, bool fromLeft)
    {
        double s = 1 - t;
        switch (ease)
        {
            case AnimEase.Linear: return 1;
            case AnimEase.EaseIn: return 2 * t;
            case AnimEase.EaseOut: return 2 * s;
            case AnimEase.EaseInOut: return 6 * t * s;
            case AnimEase.BackIn: return 3 * AnimTrack.BackC3 * t * t - 2 * AnimTrack.BackC1 * t;
            case AnimEase.BackOut: return 3 * AnimTrack.BackC3 * s * s - 2 * AnimTrack.BackC1 * s;
            case AnimEase.CubicIn: return 3 * t * t;
            case AnimEase.CubicOut: return 3 * s * s;
            case AnimEase.CubicInOut: return t < 0.5 ? 12 * t * t : 12 * s * s;
            case AnimEase.BackInOut:
            {
                // 반쪽 u²((c₂ + 1)u − c₂)/2(u = 2t, 뒤쪽은 거꾸로) — 미분 (3(c₂ + 1)u² − 2c₂u)
                double u = t < 0.5 ? 2 * t : 2 - 2 * t;
                return 3 * (AnimTrack.BackC2 + 1) * u * u - 2 * AnimTrack.BackC2 * u;
            }
            case AnimEase.ElasticIn: return EaseSlope(AnimEase.ElasticOut, s, !fromLeft);
            case AnimEase.BounceIn: return EaseSlope(AnimEase.BounceOut, s, !fromLeft);
            case AnimEase.BounceOut:
            {
                // 조각: n·t², n(t − 1.5/d)² + .75, n(t − 2.25/d)² + .9375, n(t − 2.625/d)² + .984375 (꺾이는 곳 1/d, 2/d, 2.5/d)
                bool Before(double edge) => fromLeft ? t <= edge : t < edge;
                double center = Before(1 / BounceD) ? 0 : Before(2 / BounceD) ? 1.5 / BounceD : Before(2.5 / BounceD) ? 2.25 / BounceD : 2.625 / BounceD;
                return 2 * BounceN * (t - center);
            }
            case AnimEase.ElasticOut:
            {
                // 출렁임: 2^(−10t)·sin((10t − 0.75)·2π/3) + 1
                const double c = 2 * Math.PI / 3;
                double x = (10 * t - 0.75) * c;
                return Math.Pow(2, -10 * t) * (-10 * Math.Log(2) * Math.Sin(x) + 10 * c * Math.Cos(x));
            }
            default: return 0;
        }
    }

    /// <summary>값 하나뿐인 곡선(시각 0, 기울기 0).</summary>
    public static List<HermiteKey> Constant(double value) => [new HermiteKey(0, value, 0, 0)];

    /// <summary>곡선의 값(엔진처럼: 첫 키 앞은 첫 값, 마지막 키 뒤는 마지막 값, 무한 기울기 구간은 왼쪽 값).</summary>
    public static double Evaluate(IReadOnlyList<HermiteKey> keys, double time) => Split(keys, time).Value;

    /// <summary>
    /// <paramref name="time"/>에 넣을 키: 이미 그 시각에 키가 있으면 그 키, 아니면 곡선의 그 시각 값과 미분(양쪽 같음).
    /// 무한 기울기 구간 안이면 왼쪽 값에 양쪽 무한, 키 범위 밖이면 끝 값에 기울기 0.
    /// </summary>
    public static HermiteKey Split(IReadOnlyList<HermiteKey> keys, double time)
    {
        if (keys.Count == 0) return new HermiteKey(time, 0, 0, 0);
        for (int i = 0; i < keys.Count; i++)
            if (Math.Abs(keys[i].Time - time) <= TimeEpsilon) return keys[i] with { Time = time };
        if (time < keys[0].Time) return new HermiteKey(time, keys[0].Value, 0, 0);
        if (time > keys[^1].Time) return new HermiteKey(time, keys[^1].Value, 0, 0);
        int b = 1;
        while (keys[b].Time < time) b++;
        var k0 = keys[b - 1];
        var k1 = keys[b];
        if (double.IsInfinity(k0.OutSlope) || double.IsInfinity(k1.InSlope))
            return new HermiteKey(time, k0.Value, double.PositiveInfinity, double.PositiveInfinity);
        double dt = k1.Time - k0.Time;
        double s = (time - k0.Time) / dt, s2 = s * s, s3 = s2 * s;
        double m0 = k0.OutSlope * dt, m1 = k1.InSlope * dt;
        double value = (2 * s3 - 3 * s2 + 1) * k0.Value + (s3 - 2 * s2 + s) * m0 + (-2 * s3 + 3 * s2) * k1.Value + (s3 - s2) * m1;
        double slope = ((6 * s2 - 6 * s) * k0.Value + (3 * s2 - 4 * s + 1) * m0 + (-6 * s2 + 6 * s) * k1.Value + (3 * s2 - 2 * s) * m1) / dt;
        return new HermiteKey(time, value, slope, slope);
    }

    /// <summary>모든 곡선의 키 시각을 합친 목록(차례대로, 같은 시각은 하나).</summary>
    public static List<double> UnionTimes(params IReadOnlyList<HermiteKey>[] curves)
    {
        var all = curves.SelectMany(c => c.Select(k => k.Time)).Order().ToList();
        var result = new List<double>(all.Count);
        foreach (var t in all)
            if (result.Count == 0 || t - result[^1] > TimeEpsilon) result.Add(t);
        return result;
    }

    /// <summary>곡선을 <paramref name="times"/>의 키로 다시 짠다(모양은 그대로 — 없는 시각은 <see cref="Split"/>로 넣음).</summary>
    public static List<HermiteKey> Resample(IReadOnlyList<HermiteKey> keys, IReadOnlyList<double> times)
        => times.Select(t => Split(keys, t)).ToList();

    /// <summary>
    /// 0 ~ <paramref name="end"/>초만 남긴다: 범위 밖으로 나간 키가 있으면 경계에 키를 넣고 밖 키는 버리며, 끝에는 늘 키를 둔다
    /// (클립 길이가 마지막 키 시각으로 정해지는 엔진에서 길이를 맞춤).
    /// </summary>
    public static List<HermiteKey> Clip(IReadOnlyList<HermiteKey> keys, double end)
    {
        var times = new List<double>(keys.Count + 1);
        if (keys.Count > 0 && keys[0].Time < TimeEpsilon) times.Add(0);
        times.AddRange(keys.Select(k => k.Time).Where(t => t > TimeEpsilon && t < end - TimeEpsilon));
        times.Add(end);
        return Resample(keys, times);
    }

    /// <summary>값을 <c>a·v + b</c>로 바꾼다(기울기는 a배, 무한은 그대로).</summary>
    public static List<HermiteKey> Map(IReadOnlyList<HermiteKey> keys, double a, double b = 0)
        => keys.Select(k => new HermiteKey(k.Time, a * k.Value + b, Scale(k.InSlope, a), Scale(k.OutSlope, a))).ToList();

    private static double Scale(double slope, double a) => double.IsInfinity(slope) ? double.PositiveInfinity : slope * a;

    /// <summary>
    /// 프레임마다 값을 직선으로 잇는 곡선(프레임 0 ~ <paramref name="frames"/>): 앞뒤 키와 한 직선 위에 있는 키는 뺀다.
    /// 엔진에서 정확히 따라 할 수 없는 값(부모 불투명도를 곱한 값, 0~1로 자른 값)에 쓴다.
    /// </summary>
    public static List<HermiteKey> Sampled(Func<int, double> valueAt, int frames, double fps)
    {
        var values = Enumerable.Range(0, frames + 1).Select(valueAt).ToArray();
        var kept = new List<int> { 0 };
        for (int i = 1; i < frames; i++)
        {
            int a = kept[^1];
            double expected = values[a] + (values[i + 1] - values[a]) * (i - a) / (i + 1 - a);
            if (Math.Abs(values[i] - expected) > 1e-6) kept.Add(i);
        }
        if (frames > 0) kept.Add(frames);
        var result = new List<HermiteKey>(kept.Count);
        for (int j = 0; j < kept.Count; j++)
        {
            double Slope(int a, int b) => (values[b] - values[a]) / ((b - a) / fps);
            double inSlope = j > 0 ? Slope(kept[j - 1], kept[j]) : 0;
            double outSlope = j < kept.Count - 1 ? Slope(kept[j], kept[j + 1]) : 0;
            result.Add(new HermiteKey(kept[j] / fps, values[kept[j]], inSlope, outSlope));
        }
        return result;
    }

    /// <summary>모든 키 값이 같은지.</summary>
    public static bool IsFlat(IReadOnlyList<HermiteKey> keys) => keys.All(k => Math.Abs(k.Value - keys[0].Value) < 1e-9);
}
