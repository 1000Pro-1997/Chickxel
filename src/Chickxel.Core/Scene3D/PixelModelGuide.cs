using System.Numerics;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 면 캔버스(정면·뒷면·옆면·윗면·아랫면) 위에 선 도형으로 그은 곧은 선 — 양 끝 칸 가운데 <see cref="A"/>·<see cref="B"/>, 선 두께 <see cref="Width"/>,
/// 그때 칠한 칸 <see cref="Cells"/>. 3D에서는 그 칸들의 계단 대신 양 끝 칸(두께 × 두께 정사각형)을 잇는 육각형(<see cref="Outline"/> — 끝 사각형이 선을 따라
/// 미끄러진 자리, 가운데는 평행사변형)이 면 모양이 되어 비스듬한 선이 곧은 비탈이 된다(<see cref="PixelModelSolid.Mesh"/>). 칠한 칸을 지운 곳은 거기서 끊기고,
/// 한 번 지운 칸은 다시 칠해도 이 선의 칸이 아니다(<see cref="Pruned"/>). 좌표는 그 캔버스의 픽셀 좌표(칸 (x, y)는 [x, x+1)×[y, y+1)).
/// </summary>
public sealed record PixelModelGuide
{
    /// <summary>캔버스에 보이는 선을 지운 칸에서 자를 때 나누는 수.</summary>
    private const int Samples = 48;

    public PixelModelGuide(Vector2 a, Vector2 b, float width = 1, IReadOnlyList<(int X, int Y)>? cells = null)
    {
        A = a;
        B = b;
        Width = Math.Max(1, width);
        Cells = cells ?? [];
    }

    /// <summary>시작 칸 가운데.</summary>
    public Vector2 A { get; private init; }
    /// <summary>끝 칸 가운데.</summary>
    public Vector2 B { get; private init; }
    /// <summary>선 두께(칸).</summary>
    public float Width { get; }
    /// <summary>그릴 때 칠한 칸 중 아직 남은 칸(고쳐 그리면 이 칸을 지우고 새로 칠함).</summary>
    public IReadOnlyList<(int X, int Y)> Cells { get; private init; }

    /// <summary>옮긴 선(캔버스가 늘거나 옮겨질 때 — 칸 단위).</summary>
    public PixelModelGuide Moved(int dx, int dy) => dx == 0 && dy == 0 ? this : this with
    {
        A = A + new Vector2(dx, dy),
        B = B + new Vector2(dx, dy),
        Cells = [.. Cells.Select(c => (c.X + dx, c.Y + dy))],
    };

    /// <summary>
    /// 3D 면 모양: 양 끝 칸의 두께 × 두께 정사각형을 잇는 볼록 다각형(두 정사각형 꼭짓점 여덟 개의 볼록 껍질 — 비스듬하면 육각형, 가로·세로면 사각형), 반시계 차례.
    /// </summary>
    public IReadOnlyList<Vector2> Outline()
    {
        float h = Width / 2;
        var corners = new List<Vector2>(8);
        foreach (var c in new[] { A, B })
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                corners.Add(c + new Vector2(sx * h, sy * h));
        return Hull(corners);
    }

    /// <summary>점들의 볼록 껍질(앤드루 단조 사슬).</summary>
    private static List<Vector2> Hull(List<Vector2> pts)
    {
        pts = [.. pts.Distinct().OrderBy(p => p.X).ThenBy(p => p.Y)];
        if (pts.Count < 3) return pts;
        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        var hull = new List<Vector2>();
        for (int pass = 0; pass < 2; pass++)
        {
            int start = hull.Count;
            foreach (var p in pass == 0 ? pts : Enumerable.Reverse(pts))
            {
                while (hull.Count >= start + 2 && Cross(hull[^2], hull[^1], p) <= 1e-6f) hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
            hull.RemoveAt(hull.Count - 1);
        }
        return hull;
    }

    /// <summary>선 위의 자리(0 = <see cref="A"/>, 1 = <see cref="B"/>).</summary>
    private Vector2 At(float t) => A + (B - A) * t;

    /// <summary>자리 <paramref name="p"/> 둘레에 남은 칸(<paramref name="live"/>)이 있는지 — 칸 가운데가 가로·세로 모두 반 두께 + 반 칸 안.</summary>
    internal bool Near(Vector2 p, Func<int, int, bool> live)
    {
        float reach = Width / 2 + 0.5f;
        int x0 = (int)MathF.Floor(p.X - reach), x1 = (int)MathF.Ceiling(p.X + reach), y0 = (int)MathF.Floor(p.Y - reach), y1 = (int)MathF.Ceiling(p.Y + reach);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (MathF.Abs(x + 0.5f - p.X) < reach && MathF.Abs(y + 0.5f - p.Y) < reach && live(x, y)) return true;
        return false;
    }

    /// <summary>선에서 <paramref name="p"/>에 가장 가까운 자리.</summary>
    internal Vector2 Nearest(Vector2 p)
    {
        var ab = B - A;
        float len2 = ab.LengthSquared();
        return len2 < 1e-12f ? A : At(Math.Clamp(Vector2.Dot(p - A, ab) / len2, 0, 1));
    }

    /// <summary>
    /// 그릴 때 칠한 칸 중 <paramref name="painted"/>(지금 그림에서 칠해진 칸)만 남긴 선 — 한 번 지운 칸은 다시 칠해도 이 선의 칸이 아니다.
    /// 다 남았거나 칸 기록이 없으면 그대로, 하나도 안 남았으면 null.
    /// </summary>
    public PixelModelGuide? Pruned(Func<int, int, bool> painted)
    {
        if (Cells.Count == 0 || Cells.All(c => painted(c.X, c.Y))) return this;
        var kept = Cells.Where(c => painted(c.X, c.Y)).ToArray();
        return kept.Length == 0 ? null : this with { Cells = kept };
    }

    /// <summary>
    /// 캔버스에 보일 남은 토막들: 선 위 자리 중 이 선의 칸이 <paramref name="painted"/>(지금 칠해진 칸)로 둘레에 남은 곳만(<see cref="Near"/>).
    /// 다 남았으면 양 끝 하나, 하나도 안 남았으면 빈 목록.
    /// </summary>
    public IReadOnlyList<(Vector2 From, Vector2 To)> Remaining(Func<int, int, bool> painted)
    {
        if (Cells.Count == 0) return [(A, B)];
        var own = Cells.ToHashSet();
        bool Live(int x, int y) => own.Contains((x, y)) && painted(x, y);
        var runs = new List<(Vector2, Vector2)>();
        int start = -1;
        for (int i = 0; i <= Samples + 1; i++)
        {
            bool keep = i <= Samples && Near(At((float)i / Samples), Live);
            if (keep && start < 0) start = i;
            else if (!keep && start >= 0)
            {
                if (i - 1 > start) runs.Add((At((float)start / Samples), At((float)(i - 1) / Samples)));
                start = -1;
            }
        }
        return runs;
    }
}
