using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 곧은 선이 있는 표면 뽑기(dual contouring): 부호가 갈리는 표본 칸마다 꼭짓점 하나를 두되, 그 칸에서 표면이 지나는 점과 그 점의 법선(거리장 기울기)이 이루는
/// 평면들에 가장 가까운 자리(QEF)에 둔다 — 평면이 만나는 모서리·꼭짓점이 둥글게 깎이지 않고 각지게 남는다.
/// 그다음 같은 평면·같은 색 안쪽 꼭짓점과 곧은 경계 위 꼭짓점을 이웃으로 합쳐(모양은 그대로) 꼭짓점을 줄이고,
/// 법선은 삼각형 면 법선을 쓰되 가까운 각도(<see cref="SmoothAngle"/> 안)끼리만 섞어 곡면은 매끈하게, 꺾인 곳은 각지게 둔다. 색은 삼각형마다 그 자리 칸 면 색.
/// </summary>
public sealed partial class PixelModel
{
    /// <summary>이 각도 안으로 꺾인 이웃 면끼리만 꼭짓점 법선을 섞는다(곡면) — 더 꺾이면 모서리로 각지게.</summary>
    private const float SmoothAngle = 35f;

    private PosedMesh DualContour(float[] g, int gx, int gy, int gz, int f, Func<double, double, double, float> field, PixelModelSolid solid)
    {
        int cx = gx - 1, cy = gy - 1, cz = gz - 1;
        float G(int i, int j, int k) => g[(k * gy + j) * gx + i];

        // 1) 부호가 갈리는 표본 칸
        var cells = new List<int>();
        for (int k = 0; k < cz; k++)
            for (int j = 0; j < cy; j++)
                for (int i = 0; i < cx; i++)
                {
                    int inside = 0;
                    for (int n = 0; n < 8; n++)
                        if (G(i + (n & 1), j + (n >> 1 & 1), k + (n >> 2 & 1)) < 0) inside |= 1 << n;
                    if (inside != 0 && inside != 255) cells.Add((k * cy + j) * cx + i);
                }

        // 2) 칸마다 꼭짓점 자리(칸 좌표 — x 오른쪽, y 아래, z 뒤): 표본 (i, j, k)는 ((i − 0.5)/f, …)
        var points = new Vector3[cells.Count];
        double step = 1.0 / f, h = 0.05 / f;
        Parallel.For(0, cells.Count, n =>
        {
            int id = cells[n], i = id % cx, j = id / cx % cy, k = id / (cx * cy);
            Span<float> c = stackalloc float[8];
            for (int q = 0; q < 8; q++) c[q] = G(i + (q & 1), j + (q >> 1 & 1), k + (q >> 2 & 1));
            var lo = new Vector3((float)((i - 0.5) * step), (float)((j - 0.5) * step), (float)((k - 0.5) * step));
            var qef = new Qef();
            for (int a = 0; a < 8; a++)
                for (int bit = 1; bit < 8; bit <<= 1)
                {
                    int b = a | bit;
                    if (b == a || (c[a] < 0) == (c[b] < 0)) continue;
                    // 표면이 지나는 점: 실제 거리장으로 좁힘(regula falsi, 한쪽만 움직이면 다른 쪽 값을 반으로 — Illinois).
                    // 양 끝 값도 실제 거리장으로(둘레 한 겹 표본은 거리가 아닌 1이라 그대로 쓰면 점이 안쪽으로 치우침)
                    var pa = lo + new Vector3(a & 1, a >> 1 & 1, a >> 2 & 1) * (float)step;
                    var pb = lo + new Vector3(b & 1, b >> 1 & 1, b >> 2 & 1) * (float)step;
                    float fa = field(pa.X, pa.Y, pa.Z), fb = field(pb.X, pb.Y, pb.Z);
                    if ((fa < 0) != (c[a] < 0)) fa = c[a];
                    if ((fb < 0) != (c[b] < 0)) fb = c[b];
                    var p = pa;
                    int side = 0;
                    for (int it = 0; it < 12; it++)
                    {
                        float t = Math.Clamp(fa / (fa - fb), 0, 1);
                        p = Vector3.Lerp(pa, pb, t);
                        float fp = field(p.X, p.Y, p.Z);
                        if (MathF.Abs(fp) < 1e-5f) break;
                        if ((fp < 0) == (fa < 0))
                        {
                            pa = p;
                            fa = fp;
                            if (side == -1) fb /= 2;
                            side = -1;
                        }
                        else
                        {
                            pb = p;
                            fb = fp;
                            if (side == 1) fa /= 2;
                            side = 1;
                        }
                    }
                    var grad = new Vector3(
                        field(p.X + h, p.Y, p.Z) - field(p.X - h, p.Y, p.Z),
                        field(p.X, p.Y + h, p.Z) - field(p.X, p.Y - h, p.Z),
                        field(p.X, p.Y, p.Z + h) - field(p.X, p.Y, p.Z - h));
                    qef.Add(p - lo, grad.LengthSquared() > 1e-12f ? Vector3.Normalize(grad) : Vector3.Zero);
                }
            // 칸 밖으로 나가면 칸 안으로 — 이웃 칸 꼭짓점과 엉키지 않게
            var at = qef.Solve();
            float size = (float)step;
            points[n] = lo + Vector3.Clamp(at, Vector3.Zero, new Vector3(size));
        });

        var vertexOf = new int[cx * cy * cz];
        Array.Fill(vertexOf, -1);
        for (int n = 0; n < cells.Count; n++) vertexOf[cells[n]] = n;

        // 3) 부호가 갈리는 표본 모서리마다 둘레 네 칸의 꼭짓점으로 네모 → 덜 꺾이는 대각선으로 삼각형 둘
        var mesh = new ContourMesh(points);
        int V(int i, int j, int k) => vertexOf[(k * cy + j) * cx + i];
        void Quad(int a, int b, int c, int d, Vector3 dir)
        {
            if (a < 0 || b < 0 || c < 0 || d < 0) return;
            if (Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]) + Vector3.Cross(points[c] - points[a], points[d] - points[a]), dir) < 0)
                (b, d) = (d, b);
            float Flat(int p, int q, int r, int s)
            {
                var n1 = Vector3.Cross(points[q] - points[p], points[r] - points[p]);
                var n2 = Vector3.Cross(points[r] - points[p], points[s] - points[p]);
                return n1.LengthSquared() < 1e-12f || n2.LengthSquared() < 1e-12f ? -2 : Vector3.Dot(Vector3.Normalize(n1), Vector3.Normalize(n2));
            }
            if (Flat(a, b, c, d) >= Flat(b, c, d, a))
            {
                mesh.Add(a, b, c);
                mesh.Add(a, c, d);
            }
            else
            {
                mesh.Add(b, c, d);
                mesh.Add(b, d, a);
            }
        }
        for (int k = 1; k < gz - 1; k++)
            for (int j = 1; j < gy - 1; j++)
                for (int i = 0; i < gx - 1; i++)
                {
                    bool s0 = G(i, j, k) < 0, s1 = G(i + 1, j, k) < 0;
                    if (s0 != s1) Quad(V(i, j - 1, k - 1), V(i, j, k - 1), V(i, j, k), V(i, j - 1, k), s0 ? Vector3.UnitX : -Vector3.UnitX);
                }
        for (int k = 1; k < gz - 1; k++)
            for (int j = 0; j < gy - 1; j++)
                for (int i = 1; i < gx - 1; i++)
                {
                    bool s0 = G(i, j, k) < 0, s1 = G(i, j + 1, k) < 0;
                    if (s0 != s1) Quad(V(i - 1, j, k - 1), V(i, j, k - 1), V(i, j, k), V(i - 1, j, k), s0 ? Vector3.UnitY : -Vector3.UnitY);
                }
        for (int k = 0; k < gz - 1; k++)
            for (int j = 1; j < gy - 1; j++)
                for (int i = 1; i < gx - 1; i++)
                {
                    bool s0 = G(i, j, k) < 0, s1 = G(i, j, k + 1) < 0;
                    if (s0 != s1) Quad(V(i - 1, j - 1, k), V(i, j - 1, k), V(i, j, k), V(i - 1, j, k), s0 ? Vector3.UnitZ : -Vector3.UnitZ);
                }

        // 4) 삼각형 색(그 자리 칸 면) → 같은 평면·같은 색끼리 꼭짓점 합치기 → 내보내기
        mesh.Paint(t => VertexColor(solid, mesh.Centroid(t), mesh.Normal(t)));
        mesh.Simplify();
        return new PosedMesh([mesh.Export(Width, Height, Depth, MathF.Cos(SmoothAngle * MathF.PI / 180), PixelModelSolid.Material)]);
    }

    /// <summary>점·법선 평면들에 가장 가까운 자리(최소 제곱) — 정해지지 않는 방향(평면 하나뿐이면 그 평면 안)은 점들의 가운데를 따른다.</summary>
    private struct Qef
    {
        private double _a00, _a01, _a02, _a11, _a12, _a22, _b0, _b1, _b2;
        private Vector3 _sum;
        private int _count;

        public void Add(Vector3 p, Vector3 n)
        {
            _sum += p;
            _count++;
            if (n == Vector3.Zero) return;
            double d = Vector3.Dot(n, p);
            _a00 += n.X * n.X; _a01 += n.X * n.Y; _a02 += n.X * n.Z;
            _a11 += n.Y * n.Y; _a12 += n.Y * n.Z; _a22 += n.Z * n.Z;
            _b0 += n.X * d; _b1 += n.Y * d; _b2 += n.Z * d;
        }

        public readonly Vector3 Solve()
        {
            var mass = _sum / Math.Max(1, _count);
            // 가운데에서 시작: x = m + A⁺(b − A m), A⁺는 고윳값 분해로 작은 고윳값(정해지지 않는 방향)을 버린 유사 역행렬
            double[,] a = { { _a00, _a01, _a02 }, { _a01, _a11, _a12 }, { _a02, _a12, _a22 } };
            double r0 = _b0 - (_a00 * mass.X + _a01 * mass.Y + _a02 * mass.Z);
            double r1 = _b1 - (_a01 * mass.X + _a11 * mass.Y + _a12 * mass.Z);
            double r2 = _b2 - (_a02 * mass.X + _a12 * mass.Y + _a22 * mass.Z);
            var (values, vectors) = Eigen(a);
            double max = Math.Max(values[0], Math.Max(values[1], values[2]));
            if (max <= 1e-12) return mass;
            double x = 0, y = 0, z = 0;
            for (int e = 0; e < 3; e++)
            {
                if (values[e] < max * 0.1) continue;
                double proj = (vectors[0, e] * r0 + vectors[1, e] * r1 + vectors[2, e] * r2) / values[e];
                x += vectors[0, e] * proj;
                y += vectors[1, e] * proj;
                z += vectors[2, e] * proj;
            }
            return mass + new Vector3((float)x, (float)y, (float)z);
        }

        /// <summary>3×3 대칭 행렬의 고윳값·고유벡터(열) — 야코비 회전.</summary>
        private static (double[] Values, double[,] Vectors) Eigen(double[,] a)
        {
            var v = new double[,] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (int sweep = 0; sweep < 12; sweep++)
            {
                double off = a[0, 1] * a[0, 1] + a[0, 2] * a[0, 2] + a[1, 2] * a[1, 2];
                if (off < 1e-20) break;
                for (int p = 0; p < 2; p++)
                    for (int q = p + 1; q < 3; q++)
                    {
                        if (Math.Abs(a[p, q]) < 1e-15) continue;
                        double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                        double t = Math.Sign(theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                        if (theta == 0) t = 1;
                        double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                        for (int k = 0; k < 3; k++)
                        {
                            double akp = a[k, p], akq = a[k, q];
                            a[k, p] = c * akp - s * akq;
                            a[k, q] = s * akp + c * akq;
                        }
                        for (int k = 0; k < 3; k++)
                        {
                            double apk = a[p, k], aqk = a[q, k];
                            a[p, k] = c * apk - s * aqk;
                            a[q, k] = s * apk + c * aqk;
                        }
                        for (int k = 0; k < 3; k++)
                        {
                            double vkp = v[k, p], vkq = v[k, q];
                            v[k, p] = c * vkp - s * vkq;
                            v[k, q] = s * vkp + c * vkq;
                        }
                    }
            }
            return ([a[0, 0], a[1, 1], a[2, 2]], v);
        }
    }
}

/// <summary>
/// 뽑은 표면 삼각형(칸 좌표, 바깥에서 반시계)과 줄이기: 꼭짓점 u를 이웃 v로 합쳐도 남는 삼각형이 제 평면·방향을 지키고, u가 한 평면·한 색 안쪽이거나
/// 두 무리(평면·색) 사이 곧은 경계 위일 때만 합친다 — 모양과 색 경계는 그대로, 꼭짓점·삼각형만 준다.
/// </summary>
internal sealed class ContourMesh(Vector3[] points)
{
    private const float SamePlane = 0.9995f;
    private readonly List<int> _a = [], _b = [], _c = [];
    private readonly List<bool> _alive = [];
    private readonly List<Vector3> _normal = [];
    private readonly List<Color32> _color = [];
    private readonly List<int>[] _around = new List<int>[points.Length];

    public void Add(int a, int b, int c)
    {
        if (a == b || b == c || a == c) return;
        var n = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
        if (n.LengthSquared() < 1e-14f) return;
        int t = _a.Count;
        _a.Add(a); _b.Add(b); _c.Add(c);
        _alive.Add(true);
        _normal.Add(Vector3.Normalize(n));
        _color.Add(default);
        foreach (int v in (ReadOnlySpan<int>)[a, b, c]) (_around[v] ??= []).Add(t);
    }

    public Vector3 Centroid(int t) => (points[_a[t]] + points[_b[t]] + points[_c[t]]) / 3;
    public Vector3 Normal(int t) => _normal[t];

    public void Paint(Func<int, Color32> color)
    {
        var colors = new Color32[_a.Count];
        Parallel.For(0, _a.Count, t => colors[t] = color(t));
        for (int t = 0; t < colors.Length; t++) _color[t] = colors[t];
    }

    private bool Same(int s, int t) => _color[s] == _color[t] && Vector3.Dot(_normal[s], _normal[t]) > SamePlane;

    /// <summary>삼각형 t를 u에서 시작하는 차례로(u, 다음, 그다음).</summary>
    private (int Next, int Last) From(int t, int u) => _a[t] == u ? (_b[t], _c[t]) : _b[t] == u ? (_c[t], _a[t]) : (_a[t], _b[t]);

    public void Simplify()
    {
        var queue = new Queue<int>();
        var queued = new bool[points.Length];
        for (int v = 0; v < points.Length; v++)
            if (_around[v] is not null)
            {
                queue.Enqueue(v);
                queued[v] = true;
            }
        var fan = new List<int>();
        while (queue.Count > 0)
        {
            int u = queue.Dequeue();
            queued[u] = false;
            if (!TryCollapse(u, fan, out int v)) continue;
            foreach (int t in _around[v])
                foreach (int x in (ReadOnlySpan<int>)[_a[t], _b[t], _c[t]])
                    if (!queued[x])
                    {
                        queue.Enqueue(x);
                        queued[x] = true;
                    }
        }
    }

    private bool TryCollapse(int u, List<int> fan, out int target)
    {
        target = -1;
        var list = _around[u];
        if (list is null) return false;
        list.RemoveAll(t => !_alive[t]);
        fan.Clear();
        fan.AddRange(list);
        if (fan.Count < 3) return false;
        // 닫힌 부채꼴인지(이웃마다 한 번씩 다음·그다음) + 무리 경계 변
        var next = new Dictionary<int, int>(fan.Count);
        foreach (int t in fan)
        {
            var (n1, n2) = From(t, u);
            if (!next.TryAdd(n1, t)) return false;
        }
        int b1 = -1, b2 = -1, borders = 0;
        foreach (int t in fan)
        {
            var (_, n2) = From(t, u);
            // 변 (u, n2)의 다른 쪽 삼각형은 n2에서 시작하는 것
            if (!next.TryGetValue(n2, out int other)) return false;
            if (Same(t, other)) continue;
            if (++borders > 2) return false;
            if (b1 < 0) b1 = n2;
            else b2 = n2;
        }
        Span<int> candidates = stackalloc int[fan.Count];
        int count = 0;
        if (borders == 0)
        {
            foreach (int t in fan) candidates[count++] = From(t, u).Next;
        }
        else if (borders == 2)
        {
            // 경계가 u에서 곧게 지나가야(v — u — w 일직선) 그 선을 따라 합칠 수 있음
            var d1 = points[b1] - points[u];
            var d2 = points[b2] - points[u];
            if (Vector3.Cross(d1, d2).Length() > 1e-4f * d1.Length() * d2.Length() || Vector3.Dot(d1, d2) >= 0) return false;
            candidates[count++] = b1;
            candidates[count++] = b2;
        }
        else return false;

        for (int ci = 0; ci < count; ci++)
        {
            int v = candidates[ci];
            if (!Collapsible(u, v, fan)) continue;
            foreach (int t in fan)
            {
                if (_a[t] == v || _b[t] == v || _c[t] == v)
                {
                    _alive[t] = false;
                    continue;
                }
                if (_a[t] == u) _a[t] = v;
                else if (_b[t] == u) _b[t] = v;
                else _c[t] = v;
                _around[v].Add(t);
            }
            _around[v].RemoveAll(t => !_alive[t]);
            list.Clear();
            target = v;
            return true;
        }
        return false;
    }

    /// <summary>u를 v로 옮겨도 남는 삼각형이 넓이를 갖고 제 평면을 지키며, u·v 둘 다의 이웃이 u–v 변 양쪽 두 점뿐인지(꼬이지 않음).</summary>
    private bool Collapsible(int u, int v, List<int> fan)
    {
        int shared = 0;
        foreach (int t in fan)
        {
            if (_a[t] == v || _b[t] == v || _c[t] == v)
            {
                shared++;
                continue;
            }
            var (n1, n2) = From(t, u);
            var n = Vector3.Cross(points[n1] - points[v], points[n2] - points[v]);
            if (n.LengthSquared() < 1e-12f || Vector3.Dot(Vector3.Normalize(n), _normal[t]) < SamePlane) return false;
        }
        if (shared != 2) return false;
        // 고리 조건: u·v 둘 다의 이웃은 u–v 변을 낀 두 삼각형의 맞은편 점뿐이어야(아니면 합친 뒤 면이 겹치거나 꼬임)
        var ring = new HashSet<int>();
        var opposite = new HashSet<int>();
        foreach (int t in fan)
        {
            var (n1, n2) = From(t, u);
            ring.Add(n1);
            ring.Add(n2);
            if (n1 == v) opposite.Add(n2);
            else if (n2 == v) opposite.Add(n1);
        }
        foreach (int t in _around[v])
        {
            if (!_alive[t]) continue;
            foreach (int x in (ReadOnlySpan<int>)[_a[t], _b[t], _c[t]])
                if (x != u && x != v && ring.Contains(x) && !opposite.Contains(x)) return false;
        }
        return true;
    }

    /// <summary>
    /// 메시 좌표(가운데 원점, +Y 위, 정면 +Z)로 내보내기: 꼭짓점은 (자리, 색, 법선 무리)마다 하나 — 법선 무리는 각도가 <paramref name="smoothCos"/> 안인 삼각형끼리.
    /// </summary>
    public PosedPrimitive Export(int width, int height, int depth, float smoothCos, ModelMaterial material)
    {
        float ox = width / 2f, oy = height / 2f, oz = depth / 2f;
        var pos = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Vector4>();
        var indices = new int[_a.Count * 3];
        var corner = new int[_a.Count * 3];
        Array.Fill(corner, -1);
        var groups = new List<(Vector3 First, Color32 Color, Vector3 Sum, List<int> Corners)>();
        for (int v = 0; v < points.Length; v++)
        {
            if (_around[v] is not { } list) continue;
            groups.Clear();
            foreach (int t in list)
            {
                if (!_alive[t]) continue;
                int slot = _a[t] == v ? 0 : _b[t] == v ? 1 : 2;
                if ((slot == 0 ? _a[t] : slot == 1 ? _b[t] : _c[t]) != v) continue;
                var n = _normal[t];
                var p0 = points[_a[t]];
                float area = Vector3.Cross(points[_b[t]] - p0, points[_c[t]] - p0).Length();
                int g = groups.FindIndex(x => x.Color == _color[t] && Vector3.Dot(x.First, n) > smoothCos);
                if (g < 0)
                {
                    groups.Add((n, _color[t], n * area, [t * 3 + slot]));
                    continue;
                }
                var x = groups[g];
                x.Corners.Add(t * 3 + slot);
                groups[g] = (x.First, x.Color, x.Sum + n * area, x.Corners);
            }
            var p = points[v];
            foreach (var (first, color, sum, list2) in groups)
            {
                int id = pos.Count;
                pos.Add(new Vector3(p.X - ox, oy - p.Y, oz - p.Z));
                var n = sum.LengthSquared() > 1e-12f ? Vector3.Normalize(sum) : first;
                normals.Add(new Vector3(n.X, -n.Y, -n.Z));
                colors.Add(new Vector4(OkLab.ToLinear(color.R), OkLab.ToLinear(color.G), OkLab.ToLinear(color.B), 1));
                foreach (int k in list2) corner[k] = id;
            }
        }
        var outIdx = new List<int>(indices.Length);
        for (int t = 0; t < _a.Count; t++)
        {
            if (!_alive[t] || corner[t * 3] < 0 || corner[t * 3 + 1] < 0 || corner[t * 3 + 2] < 0) continue;
            outIdx.AddRange([corner[t * 3], corner[t * 3 + 1], corner[t * 3 + 2]]);
        }
        return new PosedPrimitive([.. pos], [.. normals], null, [.. colors], [.. outIdx], material) { Node = 0 };
    }
}
