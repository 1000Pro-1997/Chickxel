namespace Chickxel.Core.Animation;

/// <summary>
/// Hermite 곡선 키 하나(게임 엔진 곡선과 같은 꼴): 시각(초), 값, 들어오는·나가는 기울기(초당 값).
/// 기울기가 무한이면 그 구간은 왼쪽 키 값 그대로(Unity 상수 탄젠트 — 앞 키의 나가는 쪽이나 뒤 키의 들어오는 쪽 중 하나만 무한이어도).
/// </summary>
internal readonly record struct HermiteKey(double Time, double Value, double InSlope, double OutSlope);

/// <summary>
/// 키 트랙(<see cref="AnimTrack"/>)을 키를 늘리지 않고 Hermite 곡선으로 옮긴다. 3차 이하 다항식인 모양(<see cref="HermiteExact"/>)은
/// 키마다 기울기만 맞추면 정확히 같은 곡선이 된다: 구간 A→B(값 차 dv, dt초)에서
/// Linear 나감(A) = 들어옴(B) = dv/dt, EaseIn 0 · 2dv/dt, EaseOut 2dv/dt · 0, EaseInOut 0 · 0, Step 무한,
/// BackIn 0 · (3c₃ − 2c₁)dv/dt, BackOut (3c₃ − 2c₁)dv/dt · 0. 그 밖의 모양(출렁임·통통)은 먼저 프레임마다 키로 푼다(<see cref="AnimTrack.Baked"/>).
/// 중간에 키를 넣어야 할 때(성분 곡선을 한 벡터 곡선으로 합칠 때·끝 자르기)는 그 시각의 값과 미분을 양쪽 기울기로 둬 3차 곡선을 나눈다 — 역시 정확하다.
/// </summary>
internal static class AnimCurves
{
    /// <summary>같은 시각으로 볼 거리(초).</summary>
    private const double TimeEpsilon = 1e-9;

    /// <summary>Hermite 곡선(3차)으로 정확히 옮길 수 있는 모양.</summary>
    public static bool HermiteExact(AnimEase ease) => ease is not (AnimEase.ElasticOut or AnimEase.BounceOut);

    /// <summary>구간 하나의 앞 키 나가는 기울기와 뒤 키 들어오는 기울기(초당). 값이 그대로면 0(계단도). <see cref="HermiteExact"/>인 모양만.</summary>
    public static (double Out, double In) SegmentSlopes(AnimEase ease, double dv, double dt)
    {
        if (dv == 0 || dt <= 0) return (0, 0);
        const double back = 3 * AnimTrack.BackC3 - 2 * AnimTrack.BackC1;
        return ease switch
        {
            AnimEase.EaseIn => (0, 2 * dv / dt),
            AnimEase.EaseOut => (2 * dv / dt, 0),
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
    /// 트랙 → 같은 수의 Hermite 키(시각 = 프레임 ÷ <paramref name="fps"/>). 첫 키의 들어오는 기울기와 마지막 키의 나가는 기울기는 0
    /// (앞·뒤는 값 그대로 — 그 밖에 키를 넣어도 평평하게 이어짐).
    /// </summary>
    public static List<HermiteKey> FromTrack(AnimTrack track, double fps)
    {
        var keys = track.Keys;
        var result = new List<HermiteKey>(keys.Count);
        for (int i = 0; i < keys.Count; i++)
        {
            double inSlope = 0, outSlope = 0;
            if (i > 0)
                inSlope = SegmentSlopes(keys[i - 1].Ease, keys[i].Value - (double)keys[i - 1].Value, (keys[i].Frame - keys[i - 1].Frame) / fps).In;
            if (i < keys.Count - 1)
                outSlope = SegmentSlopes(keys[i].Ease, keys[i + 1].Value - (double)keys[i].Value, (keys[i + 1].Frame - keys[i].Frame) / fps).Out;
            result.Add(new HermiteKey(keys[i].Frame / fps, keys[i].Value, inSlope, outSlope));
        }
        return result;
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
