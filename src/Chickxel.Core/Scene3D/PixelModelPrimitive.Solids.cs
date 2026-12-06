using System.Numerics;

namespace Chickxel.Core.Scene3D;

// 각기둥·각뿔 바닥 다각형, 모서리 둥글기, 정다면체 모양 데이터.
public sealed partial record PixelModelPrimitive
{
    /// <summary>각기둥·각뿔 바닥 변 수의 범위.</summary>
    public const int MinSides = 3, MaxSides = 12;

    /// <summary>정다면체 면 수(<see cref="Faces"/>에 쓸 수 있는 값, 이 차례가 도형 설정 목록 차례).</summary>
    public static readonly int[] SolidFaceCounts = [4, 8, 12, 20];

    private static readonly Vector2[]?[] Polygons = new Vector2[]?[MaxSides + 1];
    private static readonly SolidShape?[] Solids = new SolidShape?[SolidFaceCounts.Length];

    /// <summary>정다면체 하나: 면마다 꼭짓점(바깥에서 보아 반시계), 바깥 법선, 원점에서 면까지(상자 정규 좌표, −1~1에 꼭 맞춤).</summary>
    private sealed record SolidShape(Vector3[][] Faces, Vector3[] Normals, float[] Offsets);

    /// <summary>
    /// 축 방향 도형 좌표(p, q, a — <see cref="Inside"/>와 같음)의 반 크기(칸): 둥글기처럼 실제 길이로 재야 하는 모양이 쓴다.
    /// </summary>
    private (float P, float Q, float A) LocalHalf() => Direction switch
    {
        PixelModelDirection.Up or PixelModelDirection.Down => (Width / 2f, Thickness / 2f, Height / 2f),
        PixelModelDirection.Left or PixelModelDirection.Right => (Height / 2f, Thickness / 2f, Width / 2f),
        _ => (Width / 2f, Height / 2f, Thickness / 2f),
    };

    /// <summary>
    /// 변 <paramref name="sides"/>개 바닥 다각형(반시계, 아래 변이 가로, −1~1 네모에 꼭 맞게 늘림 — 4 = 그 네모). 같은 배열을 나눠 쓰므로 고치지 않는다.
    /// </summary>
    internal static Vector2[] Polygon(int sides)
    {
        int n = Math.Clamp(sides, MinSides, MaxSides);
        if (Polygons[n] is { } cached) return cached;
        var pts = new Vector2[n];
        double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
        var raw = new (double X, double Y)[n];
        for (int i = 0; i < n; i++)
        {
            double f = -Math.PI / 2 + Math.PI / n + i * 2 * Math.PI / n;
            raw[i] = (Math.Cos(f), Math.Sin(f));
            minX = Math.Min(minX, raw[i].X);
            maxX = Math.Max(maxX, raw[i].X);
            minY = Math.Min(minY, raw[i].Y);
            maxY = Math.Max(maxY, raw[i].Y);
        }
        // 네모 끝에 닿는 값은 꼭 ±1로(삼각함수 오차로 칸 판정이 흔들리지 않게)
        static float Fit(double v, double min, double max)
        {
            double f = (v - min) / (max - min) * 2 - 1;
            return (float)(Math.Abs(f - Math.Round(f)) < 1e-9 ? Math.Round(f) : f);
        }
        for (int i = 0; i < n; i++) pts[i] = new Vector2(Fit(raw[i].X, minX, maxX), Fit(raw[i].Y, minY, maxY));
        return Polygons[n] = pts;
    }

    /// <summary>점이 볼록 다각형(반시계) 안인지(변 위 포함).</summary>
    private static bool InPolygon(Vector2[] poly, double x, double y)
    {
        for (int i = 0; i < poly.Length; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Length];
            if ((b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X) < -1e-6) return false;
        }
        return true;
    }

    /// <summary>
    /// 바닥 다각형을 실제 크기(반 너비 <paramref name="sp"/>×<paramref name="sq"/>)로 늘린 뒤 모서리 둥글기 반지름만큼 안으로 줄인 꼭짓점
    /// <paramref name="corners"/>와 변(꼭짓점 i → i + 1) 바깥 법선 <paramref name="normals"/>을 채우고 반지름을 돌려준다.
    /// 둥글기 100%는 변이 사라지기 직전까지(정사각형이면 원). 둥근 모양 = 줄인 다각형에서 반지름 안의 점.
    /// </summary>
    private static float InsetPolygon(int sides, float sp, float sq, int round, Span<Vector2> corners, Span<Vector2> normals)
    {
        var unit = Polygon(sides);
        int n = unit.Length;
        Span<Vector2> v = stackalloc Vector2[n];
        Span<Vector2> move = stackalloc Vector2[n];
        for (int i = 0; i < n; i++) v[i] = new Vector2(unit[i].X * sp, unit[i].Y * sq);
        float limit = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var e = v[(i + 1) % n] - v[i];
            normals[i] = Vector2.Normalize(new Vector2(e.Y, -e.X));
            limit = MathF.Min(limit, Vector2.Dot(normals[i], v[i]));
        }
        // 한 칸 줄일 때 꼭짓점이 움직이는 양: 양옆 변에서 1씩 멀어지는 자리
        for (int i = 0; i < n; i++)
        {
            Vector2 a = normals[(i + n - 1) % n], b = normals[i];
            float det = a.X * b.Y - a.Y * b.X;
            move[i] = new Vector2((-b.Y + a.Y) / det, (-a.X + b.X) / det);
        }
        // 늘인 다각형은 짧은 변이 먼저 사라질 수 있다
        for (int i = 0; i < n; i++)
        {
            var e = v[(i + 1) % n] - v[i];
            float k = Vector2.Dot(e, move[(i + 1) % n] - move[i]);
            if (k < 0) limit = MathF.Min(limit, -e.LengthSquared() / k);
        }
        float r = Math.Clamp(round, 0, 100) / 100f * Math.Max(0, limit);
        for (int i = 0; i < n; i++) corners[i] = v[i] + r * move[i];
        return r;
    }

    /// <summary>실제 크기 점 (<paramref name="x"/>, <paramref name="y"/>)가 둥글린 바닥 다각형 안인지.</summary>
    private static bool InRoundedPolygon(int sides, float sp, float sq, int round, double x, double y)
    {
        int n = Polygon(sides).Length;
        Span<Vector2> corners = stackalloc Vector2[n];
        Span<Vector2> normals = stackalloc Vector2[n];
        float r = InsetPolygon(sides, sp, sq, round, corners, normals);
        var pt = new Vector2((float)x, (float)y);
        bool inside = true;
        for (int i = 0; i < n && inside; i++)
            inside = Vector2.Dot(normals[i], pt - corners[i]) <= 1e-4f;
        if (inside) return true;
        if (r <= 0) return false;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = corners[i], ab = corners[(i + 1) % n] - a;
            float len = ab.LengthSquared();
            float t = len > 0 ? Math.Clamp(Vector2.Dot(pt - a, ab) / len, 0, 1) : 0;
            if (Vector2.DistanceSquared(pt, a + ab * t) <= r * r) return true;
        }
        return false;
    }

    /// <summary>둥근 상자의 모서리 반지름(칸, 가장 짧은 반 변 대비 <see cref="Round"/>%).</summary>
    private float BoxRadius(float hp, float hq, float ha) => Math.Clamp(Round, 0, 100) / 100f * MathF.Min(hp, MathF.Min(hq, ha));

    /// <summary>캡슐 끝 반구의 축 방향 높이(정규 좌표, 0~1 — 단면 반지름과 같은 실제 길이, 축이 짧으면 1 = 타원체).</summary>
    private static double CapsuleCap(float hp, float hq, float ha) => Math.Min(1, Math.Min(hp, hq) / ha);

    /// <summary>파이프 안쪽 구멍 반지름(바깥 반지름 1 기준, <see cref="Tube"/> = 벽 굵기 %).</summary>
    private double PipeInner => 1 - Math.Clamp(Tube, 10, 100) / 100.0;

    /// <summary>면 수에 맞는 정다면체(축 a = 방향 쪽, 정사면체는 꼭짓점이 그쪽).</summary>
    private static SolidShape Solid(int faces)
    {
        int index = Array.IndexOf(SolidFaceCounts, faces);
        if (index < 0) index = SolidFaceCounts.Length - 1;
        return Solids[index] ??= BuildSolid(SolidVertices(SolidFaceCounts[index]));
    }

    private static Vector3[] SolidVertices(int faces)
    {
        float g = (1 + MathF.Sqrt(5)) / 2, h = 1 / g;
        switch (faces)
        {
            case 4:
            {
                float r = MathF.Sqrt(8) / 3;
                var v = new Vector3[4];
                v[0] = new Vector3(0, 0, 1);
                for (int i = 0; i < 3; i++)
                {
                    float f = MathF.PI / 2 + i * 2 * MathF.PI / 3;
                    v[i + 1] = new Vector3(r * MathF.Cos(f), r * MathF.Sin(f), -1 / 3f);
                }
                return v;
            }
            case 8:
                return [new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1)];
            case 12:
            {
                var v = new List<Vector3>();
                foreach (float x in new[] { -1f, 1f })
                    foreach (float y in new[] { -1f, 1f })
                    {
                        foreach (float z in new[] { -1f, 1f }) v.Add(new Vector3(x, y, z));
                        v.Add(new Vector3(0, x * h, y * g));
                        v.Add(new Vector3(x * h, y * g, 0));
                        v.Add(new Vector3(x * g, 0, y * h));
                    }
                return [.. v];
            }
            default:
            {
                var v = new List<Vector3>();
                foreach (float x in new[] { -1f, 1f })
                    foreach (float y in new[] { -1f, 1f })
                    {
                        v.Add(new Vector3(0, x, y * g));
                        v.Add(new Vector3(x, y * g, 0));
                        v.Add(new Vector3(x * g, 0, y));
                    }
                return [.. v];
            }
        }
    }

    /// <summary>꼭짓점들을 −1~1 상자에 꼭 맞게 늘리고 볼록 껍질의 면(세 점씩 보아 모든 점이 한쪽에 있는 평면)을 찾는다.</summary>
    private static SolidShape BuildSolid(Vector3[] verts)
    {
        var min = verts.Aggregate(Vector3.Min);
        var max = verts.Aggregate(Vector3.Max);
        var mid = (min + max) / 2;
        var half = (max - min) / 2;
        var fitted = verts.Select(p => (p - mid) / half).ToArray();
        const float eps = 1e-3f;
        var faces = new List<Vector3[]>();
        var normals = new List<Vector3>();
        var offsets = new List<float>();
        for (int i = 0; i < fitted.Length; i++)
            for (int j = i + 1; j < fitted.Length; j++)
                for (int k = j + 1; k < fitted.Length; k++)
                {
                    var c = Vector3.Cross(fitted[j] - fitted[i], fitted[k] - fitted[i]);
                    if (c.LengthSquared() < 1e-8f) continue;
                    var n = Vector3.Normalize(c);
                    float d = Vector3.Dot(n, fitted[i]);
                    bool below = true, above = true;
                    foreach (var p in fitted)
                    {
                        float s = Vector3.Dot(n, p) - d;
                        below &= s <= eps;
                        above &= s >= -eps;
                    }
                    if (!below && !above) continue;
                    if (!below) (n, d) = (-n, -d);
                    if (normals.Any(m => Vector3.Dot(m, n) > 1 - 1e-4f)) continue;
                    var on = fitted.Where(p => MathF.Abs(Vector3.Dot(n, p) - d) <= eps).ToArray();
                    var center = on.Aggregate(Vector3.Add) / on.Length;
                    var e1 = Vector3.Normalize(on[0] - center);
                    var e2 = Vector3.Cross(n, e1);
                    faces.Add([.. on.OrderBy(p => MathF.Atan2(Vector3.Dot(p - center, e2), Vector3.Dot(p - center, e1)))]);
                    normals.Add(n);
                    offsets.Add(d);
                }
        return new SolidShape([.. faces], [.. normals], [.. offsets]);
    }
}
