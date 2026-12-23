using System.Collections.Immutable;

namespace Chickxel.Core.Edit;

/// <summary>브러시 도장을 칸에 합치는 방법(섞기 모드).</summary>
public enum BrushBlend
{
    /// <summary>위에 덮어 칠함.</summary>
    Normal = 0,
    /// <summary>곱하기(어둡게 — 그림자).</summary>
    Multiply = 1,
    /// <summary>스크린(밝게 — 빛).</summary>
    Screen = 2,
    /// <summary>오버레이(어두운 곳은 더 어둡게, 밝은 곳은 더 밝게).</summary>
    Overlay = 3,
    /// <summary>더하기(빛나게).</summary>
    Add = 4,
    /// <summary>어두운 색만(밑색과 견줘 어두운 쪽).</summary>
    Darken = 5,
    /// <summary>밝은 색만.</summary>
    Lighten = 6,
    /// <summary>뒤에 칠하기(이미 칠한 칸은 그대로, 투명한 곳만 채움).</summary>
    Behind = 7,
    /// <summary>색만 바꾸기(밑 칸의 불투명도는 그대로 — 투명한 곳에는 칠하지 않음).</summary>
    Recolor = 8,
}

/// <summary>브러시가 획을 그리는 방법(엔진).</summary>
public enum BrushEngine
{
    /// <summary>도장을 간격마다 찍는다(기본).</summary>
    Stamp = 0,
    /// <summary>털 붓: 도장 폭에 털 여러 가닥이 획 방향에 수직으로 늘어서 저마다 선을 긋는다(털마다 진하기·마르는 길이가 다름).</summary>
    Bristle = 1,
    /// <summary>리본: 도장 축(각도)에 촘촘히 놓인 점들이 이어져 납작한 띠가 된다(캘리그래피).</summary>
    Ribbon = 2,
    /// <summary>스케치: 지금 자리에서 가까운 앞 자리들로 가는 가는 선을 긋는다(연필 스케치 느낌).</summary>
    Sketch = 3,
    /// <summary>입자: 도장 자리에서 작은 입자들이 획 방향으로 날아가며 꼬리를 남긴다(불꽃·먼지).</summary>
    Particle = 4,
}

/// <summary>커스텀 모양이 여럿일 때 도장마다 고르는 차례.</summary>
public enum BrushTipOrder
{
    /// <summary>차례대로 돌아가며.</summary>
    Sequence = 0,
    /// <summary>도장마다 무작위.</summary>
    Random = 1,
}

/// <summary>이중 브러시: 두 번째 도장으로 첫 도장을 깎는 방법.</summary>
public enum BrushDualMode
{
    Off = 0,
    /// <summary>두 도장이 겹친 곳만 칠함.</summary>
    Intersect = 1,
    /// <summary>두 번째 도장 자리는 빼고 칠함.</summary>
    Subtract = 2,
}

/// <summary>값을 움직이는 입력(<see cref="BrushDynamic.Input"/>) — 모두 0~1로 바꿔 곡선에 넣는다.</summary>
public enum BrushInputKind
{
    /// <summary>필압(마우스 = 1).</summary>
    Pressure = 0,
    /// <summary>속도(<see cref="BrushStroke.FastSpeed"/>에서 1).</summary>
    Speed = 1,
    /// <summary>그은 거리 — <see cref="BrushDynamic.Length"/>px마다 0 → 1을 되풀이.</summary>
    Distance = 2,
    /// <summary>점점: 획 처음 0에서 <see cref="BrushDynamic.Length"/>px에 1이 되고 그 뒤 1.</summary>
    Fade = 3,
    /// <summary>획 방향(오른쪽 0 → 시계 방향 한 바퀴 1).</summary>
    Direction = 4,
    /// <summary>도장마다 무작위.</summary>
    Random = 5,
    /// <summary>펜 기울기(곧게 세움 0 → 많이 눕힘 1, 마우스 = 0).</summary>
    Tilt = 6,
    /// <summary>펜이 기운 쪽(오른쪽 0 → 한 바퀴 1).</summary>
    TiltDirection = 7,
    /// <summary>펜 돌림(0 → 한 바퀴 1, 돌림을 읽는 펜만).</summary>
    Twist = 8,
}

/// <summary>입력이 움직이는 값(<see cref="BrushDynamic.Target"/>). <see cref="BrushDynamic.Min"/>·<see cref="BrushDynamic.Max"/>의 뜻이 값마다 다르다.</summary>
public enum BrushTarget
{
    /// <summary>크기에 곱함(%, 100 = 그대로).</summary>
    Size = 0,
    /// <summary>불투명도에 곱함(%).</summary>
    Opacity = 1,
    /// <summary>흐름에 곱함(%, 겹쳐 진해지기에서).</summary>
    Flow = 2,
    /// <summary>각도에 더함(°).</summary>
    Angle = 3,
    /// <summary>둥글기에 곱함(%).</summary>
    Roundness = 4,
    /// <summary>무작위 쪽으로 흩뿌림(px).</summary>
    Scatter = 5,
    /// <summary>색조에 더함(°).</summary>
    Hue = 6,
    /// <summary>채도에 더함(%p).</summary>
    Saturation = 7,
    /// <summary>명도에 더함(%p).</summary>
    Brightness = 8,
    /// <summary>보조색 쪽으로(%, 0 = 그대로, 100 = 보조색).</summary>
    ColorMix = 9,
}

/// <summary>
/// 입력 → 값 곡선(0~100 정수 점들, x는 0과 100을 포함하고 커지는 차례): 점 사이는 곧게 잇는다. 같은 점이면 같은 곡선(값 비교).
/// </summary>
public sealed class BrushCurve : IEquatable<BrushCurve>
{
    public const int MaxPoints = 16;

    private BrushCurve(ImmutableArray<(int X, int Y)> points) => Points = points;

    public ImmutableArray<(int X, int Y)> Points { get; }

    public static readonly BrushCurve Linear = new([(0, 0), (100, 100)]);

    /// <summary>점들로 곡선을 만든다(범위 안으로 맞추고 x 차례로 — 같은 x는 뒤엣것, 양 끝이 없으면 가장 가까운 점 값으로 더함). 점이 없으면 직선.</summary>
    public static BrushCurve From(IEnumerable<(int X, int Y)> points)
    {
        var list = points.Select(p => (X: Math.Clamp(p.X, 0, 100), Y: Math.Clamp(p.Y, 0, 100)))
            .GroupBy(p => p.X).Select(g => g.Last()).OrderBy(p => p.X).Take(MaxPoints).ToList();
        if (list.Count == 0) return Linear;
        if (list[0].X != 0) list.Insert(0, (0, list[0].Y));
        if (list[^1].X != 100) list.Add((100, list[^1].Y));
        while (list.Count > MaxPoints) list.RemoveAt(list.Count - 2);
        return new BrushCurve([.. list]);
    }

    /// <summary>0~1 입력의 곡선 값(0~1).</summary>
    public double Evaluate(double t)
    {
        double x = Math.Clamp(t, 0, 1) * 100;
        var pts = Points;
        for (int i = 1; i < pts.Length; i++)
        {
            if (x > pts[i].X) continue;
            var (x0, y0) = pts[i - 1];
            var (x1, y1) = pts[i];
            double f = x1 == x0 ? 1 : (x - x0) / (x1 - x0);
            return (y0 + (y1 - y0) * f) / 100;
        }
        return pts[^1].Y / 100.0;
    }

    /// <summary>"x,y x,y …" 글(파일에 넣는 값).</summary>
    public override string ToString() => string.Join(' ', Points.Select(p => $"{p.X},{p.Y}"));

    /// <summary><see cref="ToString"/> 글을 읽는다(틀리면 null).</summary>
    public static BrushCurve? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var points = new List<(int, int)>();
        foreach (var part in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var xy = part.Split(',');
            if (xy.Length != 2 || !int.TryParse(xy[0], out int x) || !int.TryParse(xy[1], out int y) || x is < 0 or > 100 || y is < 0 or > 100) return null;
            points.Add((x, y));
        }
        return points.Count is >= 2 and <= MaxPoints ? From(points) : null;
    }

    public bool Equals(BrushCurve? other) => other is not null && Points.SequenceEqual(other.Points);
    public override bool Equals(object? obj) => Equals(obj as BrushCurve);
    public override int GetHashCode() => Points.Aggregate(17, (h, p) => h * 31 + p.X * 101 + p.Y);
}

/// <summary>
/// 입력 하나가 값 하나를 움직이는 연결(Krita의 센서처럼): 입력(0~1)을 곡선에 넣은 값 v로 <see cref="Min"/> + (<see cref="Max"/> − <see cref="Min"/>) × v를 낸다.
/// 뜻은 <see cref="BrushTarget"/>마다(곱하는 % · 더하는 ° · px · %p). <see cref="Length"/>는 거리·점점 입력의 길이(px).
/// </summary>
public sealed record BrushDynamic
{
    public const int MinLength = 2, MaxLength = 2048;

    public BrushInputKind Input { get; init; }
    public BrushTarget Target { get; init; }
    public int Min { get; init; }
    public int Max { get; init; } = 100;
    public BrushCurve Curve { get; init; } = BrushCurve.Linear;
    public int Length { get; init; } = 64;

    /// <summary>값 범위(<see cref="Min"/>·<see cref="Max"/>)를 값마다.</summary>
    public static (int Min, int Max) Range(BrushTarget target) => target switch
    {
        BrushTarget.Size or BrushTarget.Opacity or BrushTarget.Flow or BrushTarget.Roundness => (0, 200),
        BrushTarget.Angle or BrushTarget.Hue => (-180, 180),
        BrushTarget.Scatter => (0, 32),
        BrushTarget.Saturation or BrushTarget.Brightness => (-100, 100),
        _ => (0, 100),
    };

    public BrushDynamic Normalized()
    {
        var input = Enum.IsDefined(Input) ? Input : BrushInputKind.Pressure;
        var target = Enum.IsDefined(Target) ? Target : BrushTarget.Size;
        var (lo, hi) = Range(target);
        return this with
        {
            Input = input,
            Target = target,
            Min = Math.Clamp(Min, lo, hi),
            Max = Math.Clamp(Max, lo, hi),
            Curve = Curve ?? BrushCurve.Linear,
            Length = Math.Clamp(Length, MinLength, MaxLength),
        };
    }

    /// <summary>곡선에 넣은 입력 <paramref name="input"/>(0~1)의 값.</summary>
    public double Value(double input) => Min + (Max - Min) * Curve.Evaluate(input);
}

/// <summary>값으로 견주는 읽기 전용 목록(브러시의 연결·추가 모양 — 레코드 비교가 목록 내용으로 되게).</summary>
public sealed class BrushList<T> : IEquatable<BrushList<T>>, IReadOnlyList<T>
{
    public static readonly BrushList<T> Empty = new([]);

    private readonly ImmutableArray<T> _items;

    public BrushList(IEnumerable<T> items) => _items = [.. items];

    public T this[int index] => _items[index];
    public int Count => _items.Length;
    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)_items).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    public bool Equals(BrushList<T>? other) => other is not null && _items.SequenceEqual(other._items);
    public override bool Equals(object? obj) => Equals(obj as BrushList<T>);
    public override int GetHashCode() => _items.Aggregate(17, (h, item) => h * 31 + (item?.GetHashCode() ?? 0));
}
