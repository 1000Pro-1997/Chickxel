namespace Chickxel.Core.Animation;

/// <summary>
/// 점 하나의 왼쪽(들어오는)·오른쪽(나가는) 핸들을 묶는 방식 — 유니티 곡선 편집기의 Free Smooth·Broken, Blender 그래프 편집기의 Aligned·Free·Auto와 같은 뜻.
/// </summary>
public enum AnimHandleMode
{
    /// <summary>따로: 왼쪽·오른쪽 핸들을 각각(꺾인 곳을 만들 수 있음).</summary>
    Free,
    /// <summary>맞춤: 같은 방향(곡선이 매끈하게 이어짐), 길이는 따로(한쪽만 길게).</summary>
    Aligned,
    /// <summary>대칭: 같은 방향·같은 길이(시간 길이).</summary>
    Mirrored,
    /// <summary>자동: 앞뒤 점을 부드럽게 지나는 기울기(꼭대기·바닥은 평평), 길이는 기본(옆 점까지의 1/3).</summary>
    Auto,
}

/// <summary>
/// 모양점 하나: <see cref="T"/> = 구간 안 시간 비율(0과 1 사이), <see cref="P"/> = 값 진행(0 = 앞 키 값, 1 = 뒤 키 값 — 밖으로 나갈 수 있음),
/// <see cref="In"/>·<see cref="Out"/> = 들어오는·나가는 기울기(진행 ÷ 시간 비율), <see cref="InWeight"/>·<see cref="OutWeight"/> = 핸들 길이
/// (옆 점까지 시간의 몇 배 — 1/3이면 보통 3차 곡선), <see cref="Mode"/> = 핸들 묶음(자동이면 기울기·길이는 무시하고 앞뒤 점으로 정함).
/// </summary>
public readonly record struct AnimShapePoint(double T, double P, double In = 0, double Out = 0,
    double InWeight = AnimShape.DefaultWeight, double OutWeight = AnimShape.DefaultWeight, AnimHandleMode Mode = AnimHandleMode.Auto);

/// <summary>끝(0·1)을 넣은 점 하나(자동은 풀어 둠): 시간 비율, 진행, 들어오는·나가는 기울기와 핸들 길이.</summary>
public readonly record struct AnimShapeKnot(double T, double P, double In, double Out, double InWeight, double OutWeight);

/// <summary>
/// 키에서 다음 키까지 직접 다듬은 모양: 진행 0→1을 모양점(키가 아닌 점)들을 지나는 곡선으로 잇는다. 점 사이는 3차 베지어
/// (양쪽 핸들 = 기울기와 길이 — 길이가 기본(1/3)이면 Hermite와 같음). 구간 비율로 두므로 키를 옮기거나 값을 바꿔도 모양이 따라간다.
/// 바꿀 수 없다(고치면 새 것).
/// </summary>
public sealed class AnimShape
{
    /// <summary>모양점끼리·끝과 떨어져 있어야 하는 시간 비율.</summary>
    public const double MinGap = 0.01;

    /// <summary>핸들 길이(옆 점까지 시간의 비): 기본(보통 3차 곡선)과 그 범위.</summary>
    public const double DefaultWeight = 1.0 / 3, MinWeight = 0.02, MaxWeight = 1;

    /// <summary>모양점(시간 차례, 0과 1 사이).</summary>
    public IReadOnlyList<AnimShapePoint> Points { get; }

    /// <summary>앞 키에서 나가는 기울기와 뒤 키로 들어오는 기울기(NaN = 자동 — 옆 점을 향함)와 그 핸들 길이.</summary>
    public double Start { get; }
    public double End { get; }
    public double StartWeight { get; }
    public double EndWeight { get; }

    private readonly AnimShapeKnot[] _knots;

    public AnimShape(IEnumerable<AnimShapePoint> points, double start = double.NaN, double end = double.NaN,
        double startWeight = DefaultWeight, double endWeight = DefaultWeight)
    {
        var list = new List<AnimShapePoint>();
        foreach (var point in points.Where(x => x.T > 0 && x.T < 1 && double.IsFinite(x.P)).OrderBy(x => x.T))
            if (list.Count == 0 || point.T - list[^1].T >= MinGap / 2)
                list.Add(point with { InWeight = Weight(point.InWeight), OutWeight = Weight(point.OutWeight) });
        Points = list;
        Start = start;
        End = end;
        StartWeight = Weight(startWeight);
        EndWeight = Weight(endWeight);
        _knots = Resolve(list, start, end, StartWeight, EndWeight);
    }

    private static double Weight(double w) => double.IsFinite(w) ? Math.Clamp(w, MinWeight, MaxWeight) : DefaultWeight;

    /// <summary>끝을 넣은 점들(자동도 풀어서). 첫 점은 (0, 0), 마지막 점은 (1, 1).</summary>
    public IReadOnlyList<AnimShapeKnot> Knots => _knots;

    private static AnimShapeKnot[] Resolve(List<AnimShapePoint> points, double start, double end, double startWeight, double endWeight)
    {
        int n = points.Count + 2;
        var t = new double[n];
        var p = new double[n];
        t[n - 1] = p[n - 1] = 1;
        for (int i = 0; i < points.Count; i++)
        {
            t[i + 1] = points[i].T;
            p[i + 1] = points[i].P;
        }
        double Secant(int a, int b) => (p[b] - p[a]) / (t[b] - t[a]);
        var knots = new AnimShapeKnot[n];
        knots[0] = new AnimShapeKnot(0, 0, 0, double.IsNaN(start) ? Secant(0, 1) : start, DefaultWeight, startWeight);
        knots[n - 1] = new AnimShapeKnot(1, 1, double.IsNaN(end) ? Secant(n - 2, n - 1) : end, 0, endWeight, DefaultWeight);
        for (int i = 1; i < n - 1; i++)
        {
            var x = points[i - 1];
            if (x.Mode != AnimHandleMode.Auto)
            {
                knots[i] = new AnimShapeKnot(t[i], p[i], x.In, x.Out, x.InWeight, x.OutWeight);
                continue;
            }
            // 꼭대기·바닥은 평평, 아니면 앞뒤 점을 잇는 기울기(넘치지 않게 양쪽 기울기 3배 안으로)
            double d0 = Secant(i - 1, i), d1 = Secant(i, i + 1);
            double auto = d0 * d1 <= 0 ? 0 : Math.Sign(d0) * Math.Min(Math.Abs(Secant(i - 1, i + 1)), 3 * Math.Min(Math.Abs(d0), Math.Abs(d1)));
            knots[i] = new AnimShapeKnot(t[i], p[i], auto, auto, DefaultWeight, DefaultWeight);
        }
        return knots;
    }

    // ───────────── 곡선 계산 ─────────────

    /// <summary>두 점 사이 베지어의 가운데 조절점 두 개(시간 비율, 진행).</summary>
    private static (double X1, double Y1, double X2, double Y2) Controls(AnimShapeKnot k0, AnimShapeKnot k1)
    {
        double h = k1.T - k0.T;
        return (k0.T + k0.OutWeight * h, k0.P + k0.Out * k0.OutWeight * h, k1.T - k1.InWeight * h, k1.P - k1.In * k1.InWeight * h);
    }

    private static double Bezier(double a, double b, double c, double d, double u)
    {
        double v = 1 - u;
        return v * v * v * a + 3 * v * v * u * b + 3 * v * u * u * c + u * u * u * d;
    }

    private static double BezierSlope(double a, double b, double c, double d, double u)
    {
        double v = 1 - u;
        return 3 * (v * v * (b - a) + 2 * v * u * (c - b) + u * u * (d - c));
    }

    /// <summary>핸들 길이가 둘 다 기본이면 시간이 고르게 흘러(베지어 x가 직선) Hermite로 바로 계산한다.</summary>
    private static bool Plain(AnimShapeKnot k0, AnimShapeKnot k1)
        => Math.Abs(k0.OutWeight - DefaultWeight) < 1e-12 && Math.Abs(k1.InWeight - DefaultWeight) < 1e-12;

    /// <summary>구간 안 시간 비율 <paramref name="t"/>에 해당하는 베지어 매개변수(x(u) = t — 뉴턴, 안 되면 반씩 나누기).</summary>
    private static double SolveU(AnimShapeKnot k0, AnimShapeKnot k1, double t)
    {
        var (x1, _, x2, _) = Controls(k0, k1);
        double lo = 0, hi = 1, u = (t - k0.T) / (k1.T - k0.T);
        for (int i = 0; i < 60; i++)
        {
            double x = Bezier(k0.T, x1, x2, k1.T, u) - t;
            if (Math.Abs(x) < 1e-13) return u;
            if (x > 0) hi = u;
            else lo = u;
            double d = BezierSlope(k0.T, x1, x2, k1.T, u);
            double next = d > 1e-12 ? u - x / d : double.NaN;
            u = next > lo && next < hi ? next : (lo + hi) / 2;
        }
        return u;
    }

    /// <summary><paramref name="t"/>가 든 구간의 끝 점 번호(앞 점은 그 − 1).</summary>
    private int SegmentOf(double t)
    {
        int b = 1;
        while (b < _knots.Length - 1 && _knots[b].T < t) b++;
        return b;
    }

    /// <summary>시간 비율 <paramref name="t"/>(0~1)의 진행.</summary>
    public double Evaluate(double t)
    {
        if (t <= 0) return 0;
        if (t >= 1) return 1;
        int b = SegmentOf(t);
        var k0 = _knots[b - 1];
        var k1 = _knots[b];
        double h = k1.T - k0.T;
        if (Plain(k0, k1))
        {
            double s = (t - k0.T) / h, s2 = s * s, s3 = s2 * s;
            return (2 * s3 - 3 * s2 + 1) * k0.P + (s3 - 2 * s2 + s) * k0.Out * h + (-2 * s3 + 3 * s2) * k1.P + (s3 - s2) * k1.In * h;
        }
        var (_, y1, _, y2) = Controls(k0, k1);
        return Bezier(k0.P, y1, y2, k1.P, SolveU(k0, k1, t));
    }

    /// <summary>시간 비율 <paramref name="t"/>의 기울기(진행 ÷ 시간 비율). 점 위면 <paramref name="fromLeft"/>에 따라 들어오는·나가는 기울기.</summary>
    public double Slope(double t, bool fromLeft = false)
    {
        foreach (var k in _knots)
            if (Math.Abs(k.T - t) < 1e-12) return fromLeft ? k.In : k.Out;
        int b = SegmentOf(Math.Clamp(t, 0, 1));
        var k0 = _knots[b - 1];
        var k1 = _knots[b];
        double h = k1.T - k0.T;
        if (Plain(k0, k1))
        {
            double s = Math.Clamp((t - k0.T) / h, 0, 1), s2 = s * s;
            return ((6 * s2 - 6 * s) * k0.P + (3 * s2 - 4 * s + 1) * k0.Out * h + (-6 * s2 + 6 * s) * k1.P + (3 * s2 - 2 * s) * k1.In * h) / h;
        }
        var (x1, y1, x2, y2) = Controls(k0, k1);
        double u = SolveU(k0, k1, t), dx = BezierSlope(k0.T, x1, x2, k1.T, u);
        return BezierSlope(k0.P, y1, y2, k1.P, u) / Math.Max(dx, 1e-9);
    }

    /// <summary>진행이 0~1 밖으로 나가는지(지나치거나 당김).</summary>
    public bool Overshoots()
    {
        for (int i = 1; i < 256; i++)
            if (Evaluate(i / 256.0) is < -1e-9 or > 1 + 1e-9) return true;
        return false;
    }

    // ───────────── 고치기(새 모양을 돌려줌) ─────────────

    /// <summary><paramref name="index"/>번 모양점을 (<paramref name="t"/>, <paramref name="p"/>)로 옮긴 것: 앞뒤 점을 넘지 않고, 핸들(기울기·길이)은 그대로.</summary>
    public AnimShape Move(int index, double t, double p)
    {
        double lo = (index > 0 ? Points[index - 1].T : 0) + MinGap, hi = (index < Points.Count - 1 ? Points[index + 1].T : 1) - MinGap;
        var list = Points.ToList();
        list[index] = list[index] with { T = lo <= hi ? Math.Clamp(t, lo, hi) : list[index].T, P = p };
        return new AnimShape(list, Start, End, StartWeight, EndWeight);
    }

    /// <summary>자동 점을 지금 풀린 기울기·길이로 굳힌 것(맞춤) — 옆에 점이 생기거나 빠져도 그 점 모양이 그대로 남게.</summary>
    private AnimShapePoint Frozen(int pointIndex)
    {
        var x = Points[pointIndex];
        if (x.Mode != AnimHandleMode.Auto) return x;
        var k = _knots[pointIndex + 1];
        return x with { In = k.In, Out = k.Out, InWeight = k.InWeight, OutWeight = k.OutWeight, Mode = AnimHandleMode.Aligned };
    }

    /// <summary>
    /// 시간 비율 <paramref name="t"/>에 곡선을 바꾸지 않고 점을 넣은 것(베지어를 그 자리에서 둘로 나눔 — 옆 점의 핸들 길이를 맞추고, 옆 자동 점은 굳힘)과 그 점 번호.
    /// 그 자리에 이미 점이 있으면 그 점.
    /// </summary>
    private (AnimShape Shape, int Index) Cut(double t)
    {
        for (int i = 0; i < Points.Count; i++)
            if (Math.Abs(Points[i].T - t) < 1e-9) return (this, i);
        int b = SegmentOf(t);
        var k0 = _knots[b - 1];
        var k1 = _knots[b];
        var (x1, y1, x2, y2) = Controls(k0, k1);
        double u = SolveU(k0, k1, t);
        static double Lerp(double a, double c, double s) => a + (c - a) * s;
        double ax = Lerp(k0.T, x1, u), ay = Lerp(k0.P, y1, u), bx = Lerp(x1, x2, u), by = Lerp(y1, y2, u), cx = Lerp(x2, k1.T, u), cy = Lerp(y2, k1.P, u);
        double dx = Lerp(ax, bx, u), dy = Lerp(ay, by, u), ex = Lerp(bx, cx, u), ey = Lerp(by, cy, u);
        double mx = Lerp(dx, ex, u), my = Lerp(dy, ey, u);
        double slope = ex - dx > 1e-12 ? (ey - dy) / (ex - dx) : Slope(mx);
        var point = new AnimShapePoint(mx, my, slope, slope, (mx - dx) / (mx - k0.T), (ex - mx) / (k1.T - mx), AnimHandleMode.Aligned);
        var list = Points.Select((_, i) => i == b - 2 || i == b - 1 ? Frozen(i) : Points[i]).ToList();
        double start = Start, end = End, startWeight = StartWeight, endWeight = EndWeight;
        double leftWeight = (ax - k0.T) / (mx - k0.T), rightWeight = (k1.T - cx) / (k1.T - mx);
        if (b - 1 == 0)
        {
            start = k0.Out;
            startWeight = leftWeight;
        }
        else list[b - 2] = list[b - 2] with { OutWeight = leftWeight };
        if (b == _knots.Length - 1)
        {
            end = k1.In;
            endWeight = rightWeight;
        }
        else list[b - 1] = list[b - 1] with { InWeight = rightWeight };
        list.Insert(b - 1, point);
        return (new AnimShape(list, start, end, startWeight, endWeight), b - 1);
    }

    /// <summary>
    /// 시간 비율 <paramref name="t"/>에 곡선 위 모양점을 넣은 것(곡선은 그대로 — 핸들은 맞춤)과 그 점 번호. 다른 점이나 끝과 너무 가까우면 null.
    /// </summary>
    public (AnimShape Shape, int Index)? Insert(double t)
    {
        if (t < MinGap || t > 1 - MinGap || Points.Any(x => Math.Abs(x.T - t) < MinGap)) return null;
        return Cut(t);
    }

    /// <summary><paramref name="index"/>번 모양점을 뺀 것.</summary>
    public AnimShape Remove(int index) => new(Points.Where((_, i) => i != index), Start, End, StartWeight, EndWeight);

    /// <summary>
    /// 점 <paramref name="knot"/>(<see cref="Knots"/> 번호 — 0 = 앞 키, 마지막 = 뒤 키)의 한쪽 핸들(<paramref name="outSide"/> = 나가는 쪽)을
    /// 기울기 <paramref name="slope"/>·길이 <paramref name="weight"/>로. 자동 점은 맞춤이 되고, <paramref name="breakPair"/>면 따로가 된다.
    /// 맞춤·대칭이면 반대쪽도 같은 방향(대칭은 같은 시간 길이도).
    /// </summary>
    public AnimShape WithHandle(int knot, bool outSide, double slope, double weight, bool breakPair = false)
    {
        double start = Start, end = End, startWeight = StartWeight, endWeight = EndWeight;
        var list = Points.ToList();
        if (knot == 0)
        {
            if (!outSide) return this;
            (start, startWeight) = (slope, weight);
        }
        else if (knot == _knots.Length - 1)
        {
            if (outSide) return this;
            (end, endWeight) = (slope, weight);
        }
        else
        {
            var x = Frozen(knot - 1);
            if (breakPair) x = x with { Mode = AnimHandleMode.Free };
            double hIn = _knots[knot].T - _knots[knot - 1].T, hOut = _knots[knot + 1].T - _knots[knot].T;
            x = outSide ? x with { Out = slope, OutWeight = weight } : x with { In = slope, InWeight = weight };
            if (x.Mode is AnimHandleMode.Aligned or AnimHandleMode.Mirrored)
                x = outSide ? x with { In = slope } : x with { Out = slope };
            if (x.Mode == AnimHandleMode.Mirrored)
                x = outSide ? x with { InWeight = weight * hOut / hIn } : x with { OutWeight = weight * hIn / hOut };
            list[knot - 1] = x;
        }
        return new AnimShape(list, start, end, startWeight, endWeight);
    }

    /// <summary>
    /// <paramref name="index"/>번 모양점의 핸들 묶음을 바꾼 것: 자동 = 다시 앞뒤 점으로, 따로 = 지금 모양 그대로 굳힘,
    /// 맞춤 = 두 기울기의 가운데로 같은 방향, 대칭 = 그에 더해 양쪽 시간 길이를 같게(두 길이의 평균).
    /// </summary>
    public AnimShape WithMode(int index, AnimHandleMode mode)
    {
        var list = Points.ToList();
        if (mode == AnimHandleMode.Auto) list[index] = list[index] with { Mode = AnimHandleMode.Auto, InWeight = DefaultWeight, OutWeight = DefaultWeight };
        else
        {
            var x = Frozen(index) with { Mode = mode };
            if (mode != AnimHandleMode.Free)
            {
                double slope = (x.In + x.Out) / 2;
                x = x with { In = slope, Out = slope };
            }
            if (mode == AnimHandleMode.Mirrored)
            {
                double hIn = _knots[index + 1].T - _knots[index].T, hOut = _knots[index + 2].T - _knots[index + 1].T;
                double length = (x.InWeight * hIn + x.OutWeight * hOut) / 2;
                x = x with { InWeight = length / hIn, OutWeight = length / hOut };
            }
            list[index] = x;
        }
        return new AnimShape(list, Start, End, StartWeight, EndWeight);
    }

    /// <summary><paramref name="index"/>번 모양점의 두 핸들을 수평으로(기울기 0 — 자동·따로였으면 맞춤).</summary>
    public AnimShape Flat(int index)
    {
        var list = Points.ToList();
        var x = Frozen(index);
        list[index] = x with { In = 0, Out = 0, Mode = x.Mode is AnimHandleMode.Mirrored ? x.Mode : AnimHandleMode.Aligned };
        return new AnimShape(list, Start, End, StartWeight, EndWeight);
    }

    /// <summary>
    /// 시간 비율 <paramref name="t"/>(0~1 안)에서 둘로 나눈 모양(구간 안에 키를 넣을 때 — 나눈 두 곡선을 이으면 처음 곡선과 같음).
    /// 나눈 쪽의 값이 바뀌지 않아(그 자리 진행이 0이나 1) 비율로 나타낼 수 없으면 그쪽은 null.
    /// </summary>
    public (AnimShape? Left, AnimShape? Right) Split(double t)
    {
        var (cut, index) = Cut(t);
        var knots = cut._knots;
        int at = index + 1;
        AnimShape? Piece(int from, int to)
        {
            var k0 = knots[from];
            var k1 = knots[to];
            double dt = k1.T - k0.T, dp = k1.P - k0.P;
            if (Math.Abs(dp) < 1e-6) return null;
            double scale = dt / dp;
            var inner = Enumerable.Range(from + 1, Math.Max(0, to - from - 1)).Select(i => cut.Points[i - 1] is var x
                ? x with { T = (x.T - k0.T) / dt, P = (x.P - k0.P) / dp, In = x.In * scale, Out = x.Out * scale } : default);
            return new AnimShape(inner, k0.Out * scale, k1.In * scale, k0.OutWeight, k1.InWeight);
        }
        return (Piece(0, at), Piece(at, knots.Length - 1));
    }

    /// <summary>
    /// 정해진 모양(<see cref="AnimEase"/>)과 같은 곡선의 모양점들(계단은 null): 고르게·천천히는 가운데, 당김은 가장 당긴 곳,
    /// 출렁임은 꼭대기·바닥과 그 사이 끝 값을 지나는 곳마다, 통통은 튀는 곳과 바닥마다 — 그 자리의 참값·참 기울기로 두어 다듬기 전에는 모양이 그대로다
    /// (출렁임만 값 차의 1% 안에서 다름). 모양마다 한 번만 만든다.
    /// </summary>
    public static AnimShape? FromEase(AnimEase ease) => Presets[(int)ease].Value;

    private static readonly Lazy<AnimShape?>[] Presets = [.. Enum.GetValues<AnimEase>().Select(e => new Lazy<AnimShape?>(() => Build(e)))];

    private static AnimShape? Build(AnimEase ease)
    {
        double F(double t) => AnimTrack.Ease(ease, t);
        // 그 자리 참값·참 기울기(양쪽이 같으면 맞춤, 통통 튀는 곳처럼 다르면 따로)
        AnimShapePoint Exact(double t, double slopeIn, double slopeOut)
            => new(t, F(t), slopeIn, slopeOut, Mode: slopeIn == slopeOut ? AnimHandleMode.Aligned : AnimHandleMode.Free);
        const double back = 3 * AnimTrack.BackC3 - 2 * AnimTrack.BackC1, backT = 2 * AnimTrack.BackC1 / (3 * AnimTrack.BackC3);
        switch (ease)
        {
            case AnimEase.Linear: return new([Exact(0.5, 1, 1)], 1, 1);
            case AnimEase.EaseIn: return new([Exact(0.5, 1, 1)], 0, 2);
            case AnimEase.EaseOut: return new([Exact(0.5, 1, 1)], 2, 0);
            case AnimEase.EaseInOut: return new([Exact(0.5, 1.5, 1.5)], 0, 0);
            case AnimEase.BackIn: return new([Exact(backT, 0, 0)], 0, back);
            case AnimEase.BackOut: return new([Exact(1 - backT, 0, 0)], back, 0);
            case AnimEase.BounceOut:
            {
                // 튀는 곳(양쪽 기울기 다름)과 그 사이 바닥(기울기 0) — 조각마다 2차라 이 점들로 정확히 같다
                const double d = 2.75;
                double Slope(double t, bool fromLeft) => AnimCurves.EaseSlope(ease, t, fromLeft);
                var points = new List<AnimShapePoint>();
                foreach (var (kink, floor) in new[] { (1 / d, 1.5 / d), (2 / d, 2.25 / d), (2.5 / d, 2.625 / d) })
                {
                    points.Add(Exact(kink, Slope(kink, fromLeft: true), Slope(kink, fromLeft: false)));
                    points.Add(Exact(floor, 0, 0));
                }
                return new(points, Slope(0, fromLeft: false), Slope(1, fromLeft: true));
            }
            case AnimEase.ElasticOut:
            {
                // 꼭대기·바닥(기울기 0)과 그 사이 1을 지나는 곳(참 기울기)을 촘촘히 훑어 찾는다 — 끝의 거의 보이지 않는 흔들림은 빼고
                double Slope(double t) => AnimCurves.EaseSlope(ease, t, fromLeft: false);
                var peaks = Roots(Slope).Where(t => Math.Abs(F(t) - 1) >= 0.01).ToList();
                double last = peaks.Count > 0 ? peaks[^1] : 0;
                var crossings = Roots(t => F(t) - 1).Where(t => t < last + 0.1);
                var points = peaks.Select(t => Exact(t, 0, 0)).Concat(crossings.Select(t => Exact(t, Slope(t), Slope(t))));
                return new(points, Slope(0), Slope(1));
            }
            case AnimEase.CubicIn: return new([Exact(0.5, 0.75, 0.75)], 0, 3);
            case AnimEase.CubicOut: return new([Exact(0.5, 0.75, 0.75)], 3, 0);
            case AnimEase.CubicInOut: return new([Exact(0.5, 3, 3)], 0, 0);
            case AnimEase.BackInOut:
            {
                // 반쪽마다 3차: 가장 당긴 곳·가장 지나친 곳(기울기 0)과 가운데로 나누면 정확히 같다
                double pull = AnimTrack.BackC2 / (3 * (AnimTrack.BackC2 + 1)), mid = AnimCurves.EaseSlope(ease, 0.5, fromLeft: false);
                return new([Exact(pull, 0, 0), Exact(0.5, mid, mid), Exact(1 - pull, 0, 0)], 0, 0);
            }
            // 거꾸로 된 모양: 원래 모양의 점을 뒤집음(시간·진행 모두 1 − x, 들어오는·나가는 기울기 맞바꿈)
            case AnimEase.ElasticIn: return Mirror(FromEase(AnimEase.ElasticOut)!);
            case AnimEase.BounceIn: return Mirror(FromEase(AnimEase.BounceOut)!);
            default: return null;
        }
    }

    private static AnimShape Mirror(AnimShape s)
        => new(s.Points.Select(x => new AnimShapePoint(1 - x.T, 1 - x.P, x.Out, x.In, x.OutWeight, x.InWeight, x.Mode)), s.End, s.Start, s.EndWeight, s.StartWeight);

    /// <summary>0과 1 사이에서 <paramref name="g"/>가 0이 되는 곳(촘촘히 훑어 부호가 바뀌는 칸을 반씩 좁힘, 차례대로).</summary>
    private static List<double> Roots(Func<double, double> g)
    {
        const int steps = 1024;
        var roots = new List<double>();
        for (int i = 1; i < steps; i++)
        {
            double a = (double)(i - 1) / steps, b = (double)i / steps;
            if (g(a) * g(b) > 0) continue;
            for (int k = 0; k < 40; k++)
            {
                double m = (a + b) / 2;
                if (g(a) * g(m) <= 0) b = m;
                else a = m;
            }
            double at = (a + b) / 2;
            if (roots.Count == 0 || at - roots[^1] > 1e-6) roots.Add(at);
        }
        return roots;
    }
}
