using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 곧은 선이 있는 표면(<see cref="PixelModel.HasGuides"/>): 정면·뒷면·옆면·윗면·아랫면 그림마다 칸 경계까지의 거리장(<see cref="ProfileField"/>)을 만들되
/// 선 도형으로 그은 선(<see cref="PixelModelGuide"/>)이 칠한 칸은 양 끝 칸을 잇는 육각형으로 바꾸고, 칸 덩어리와 같은 규칙(<see cref="CellRule"/>)으로 겹친
/// 3D 거리장에서 표면을 뽑는다(<see cref="DualContour"/> — 평면은 평면 그대로, 모서리는 각지게).
/// </summary>
public sealed partial class PixelModel
{
    /// <summary>3D 거리장 표본 수 상한 — 칸 하나를 몇 등분할지(2~4) 이 안에서 정한다.</summary>
    private const long MaxSmoothSamples = 3_000_000;

    internal PosedMesh SmoothMesh(PixelModelSolid solid)
    {
        int w = Width, h = Height, d = Depth;
        int f = 4;
        while (f > 2 && (long)w * f * h * f * d * f > MaxSmoothSamples) f--;
        var drawn = solid.Drawn;
        var sideRows = solid.SideRows;
        var vertCols = solid.VertCols;

        var rules = new CellRule[w * h];
        for (int p = 0; p < w * h; p++)
            if (_solid[p]) rules[p] = Rule(p, drawn, sideRows, vertCols);
        // 쓰는 면만 거리장을 만든다(그린 면, 정면, 뒷면) — 표본을 채우는 동안은 읽기만
        var front = ProfileField.From(Front, null, FrontGuides, f);
        var fields = new ProfileField?[_faces.Count];
        for (int i = 0; i < _faces.Count; i++)
            if (drawn[i].Any(x => x)) fields[i] = ProfileField.From(_faces[i].Canvas, _faces[i], _faces[i].Guides, f);
        int backFrom = BackFrom;

        float FaceField(int i, double line, double depth, bool exact)
        {
            var face = _faces[i];
            var field = fields[i]!;
            double cw = face.Canvas.Width, ch = face.Canvas.Height;
            return face.Side switch
            {
                PixelModelSide.Left or PixelModelSide.Back => field.Sample(cw - depth, line, exact),
                PixelModelSide.Right => field.Sample(depth, line, exact),
                PixelModelSide.Top => field.Sample(line, ch - depth, exact),
                _ => field.Sample(line, depth, exact),
            };
        }

        // 빈 칸에 걸친 표본(매끈한 경계가 칸 밖으로 반 칸쯤 나갈 수 있음)은 가장 가까운 덩어리 칸의 규칙을 쓴다
        int Owner(double x, double y)
        {
            int cx = Math.Clamp((int)Math.Floor(x), 0, w - 1), cy = Math.Clamp((int)Math.Floor(y), 0, h - 1);
            if (_solid[cy * w + cx]) return cy * w + cx;
            int best = -1;
            double bestDist = double.MaxValue;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = cx + dx, ny = cy + dy;
                    if ((uint)nx >= (uint)w || (uint)ny >= (uint)h || !_solid[ny * w + nx]) continue;
                    double ex = Math.Max(0, Math.Max(nx - x, x - nx - 1)), ey = Math.Max(0, Math.Max(ny - y, y - ny - 1));
                    double dist = ex * ex + ey * ey;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = ny * w + nx;
                    }
                }
            return best;
        }

        // exact: 표본 사이를 이어 붙이지 않고 그 자리에서 바로 잰 거리(모서리가 둥글어지지 않음 — 표면 뽑기의 점·법선에)
        float Field(double x, double y, double z, bool exact)
        {
            int p = Owner(x, y);
            if (p < 0) return 1;
            var r = rules[p];
            int px = p % w, py = p / w;
            float v = (float)Math.Max(-z, z - d);
            v = Math.Max(v, z < backFrom || !r.BackRow ? front.Sample(x, y, exact) : FaceField(_back, y, x, exact));
            if (!r.Side && !r.Vert) return Math.Max(v, AutoField(p, x, z));
            if (r.OwnSide)
            {
                if (r.UseL) v = Math.Max(v, FaceField(r.Lf, y, z, exact));
                if (r.UseR) v = Math.Max(v, FaceField(r.Rf, y, z, exact));
            }
            else if (r.Side)
            {
                float any = float.MaxValue;
                foreach (int i in sideRows[py]) any = Math.Min(any, FaceField(i, y, z, exact));
                v = Math.Max(v, any);
            }
            if (r.Vert)
            {
                if (r.OwnVert)
                {
                    if (r.UseT) v = Math.Max(v, FaceField(r.Tf, x, z, exact));
                    if (r.UseB) v = Math.Max(v, FaceField(r.Bf, x, z, exact));
                }
                else
                {
                    float any = float.MaxValue;
                    foreach (int i in vertCols[px]) any = Math.Min(any, FaceField(i, x, z, exact));
                    v = Math.Max(v, any);
                }
            }
            return v;
        }

        // 표본 (i, j, k)는 ((i − 0.5)/f, (j − 0.5)/f, (k − 0.5)/f) — 둘레 한 겹은 바깥(+)으로 표면을 닫는다
        int gx = w * f + 2, gy = h * f + 2, gz = d * f + 2;
        var grid = new float[gx * gy * gz];
        Parallel.For(0, gz, k =>
        {
            for (int j = 0; j < gy; j++)
                for (int i = 0; i < gx; i++)
                {
                    bool pad = i == 0 || j == 0 || k == 0 || i == gx - 1 || j == gy - 1 || k == gz - 1;
                    grid[(k * gy + j) * gx + i] = pad ? 1 : Field((i - 0.5) / f, (j - 0.5) / f, (k - 0.5) / f, false);
                }
        });
        return DualContour(grid, gx, gy, gz, f, (x, y, z) => Field(x, y, z, true), solid);
    }

    /// <summary>자동 모양(<see cref="Auto"/>)의 거리장 — 곧게는 깊이 가운데 두께만큼, 둥글게는 가로줄 폭을 지름으로 돌린 모양.</summary>
    private float AutoField(int p, double x, double z)
    {
        var shape = Shape == PixelModelShape.Auto ? (_round[_component[p]] ? PixelModelShape.Round : PixelModelShape.Straight) : Shape;
        int thick = AutoDepth > 0 ? Math.Min(AutoDepth, Depth) : Depth;
        if (shape == PixelModelShape.Straight)
        {
            int start = (Depth - thick) / 2;
            return (float)Math.Max(start - z, z - (start + thick));
        }
        int a = _runStart[p], b = _runEnd[p];
        double r = (b - a + 1) / 2.0, dx = x - (a + b + 1) / 2.0;
        double scale = thick / 2.0 / _maxRadius[_component[p]];
        double half = Math.Max(0.5, Math.Sqrt(Math.Max(0, r * r - dx * dx)) * scale);
        return (float)(Math.Abs(z - Depth / 2.0) - half);
    }

    /// <summary>표면 점의 색: 바깥 법선이 가장 크게 향하는 쪽의 면 색을, 그 점 바로 안쪽(없으면 가장 가까운) 채운 칸에서.</summary>
    private static Color32 VertexColor(PixelModelSolid solid, Vector3 at, Vector3 outward)
    {
        var a = Vector3.Abs(outward);
        int dir = a.X >= a.Y && a.X >= a.Z ? (outward.X < 0 ? PixelModelSolid.LeftDir : PixelModelSolid.RightDir)
            : a.Y >= a.Z ? (outward.Y < 0 ? PixelModelSolid.Up : PixelModelSolid.Down)
            : outward.Z < 0 ? PixelModelSolid.FrontDir : PixelModelSolid.Back;
        var inner = at - outward * 0.5f;
        int x = (int)MathF.Floor(inner.X), y = (int)MathF.Floor(inner.Y), z = (int)MathF.Floor(inner.Z);
        if (solid.Filled(x, y, z)) return solid.FaceColor(x, y, z, dir);
        for (int radius = 1; radius <= 2; radius++)
        {
            (int X, int Y, int Z)? best = null;
            float bestDist = float.MaxValue;
            for (int dz = -radius; dz <= radius; dz++)
                for (int dy = -radius; dy <= radius; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        int nx = x + dx, ny = y + dy, nz = z + dz;
                        if (!solid.Filled(nx, ny, nz)) continue;
                        float dist = Vector3.DistanceSquared(new Vector3(nx + 0.5f, ny + 0.5f, nz + 0.5f), inner);
                        if (dist < bestDist)
                        {
                            bestDist = dist;
                            best = (nx, ny, nz);
                        }
                    }
            if (best is { } b) return solid.FaceColor(b.X, b.Y, b.Z, dir);
        }
        int fx = Math.Clamp(x, 0, solid.Width - 1), fy = Math.Clamp(y, 0, solid.Height - 1);
        return solid.FaceColor(fx, fy, Math.Clamp(z, 0, solid.Depth - 1), PixelModelSolid.FrontDir);
    }
}

/// <summary>
/// 면 그림 하나의 매끈한 경계까지 거리(음수 = 안, ±<see cref="Limit"/>칸에서 자름)를 칸 하나를 f등분한 표본으로 담는다. 그림 둘레 한 칸 밖까지.
/// </summary>
internal sealed class ProfileField
{
    private const float Limit = 2f;
    private readonly int _f, _nx, _ny;
    private readonly float[] _v;
    // 바로 재기(<see cref="Sample"/> exact)에 쓰는 원래 모양: 칸(선이 바꾼 칸은 뺌), 선 육각형, 남긴 칸 조각
    private bool[] _rest = [];
    private int _w, _h;
    private readonly List<(PixelModelGuide Guide, IReadOnlyList<Vector2> Poly, HashSet<(int, int)> Cells, Vector4 Box)> _lines = [];
    private readonly List<(List<Vector2> Poly, Vector4 Box)> _parts = [];

    private ProfileField(int width, int height, int f)
    {
        _f = f;
        _nx = (width + 2) * f;
        _ny = (height + 2) * f;
        _v = new float[_nx * _ny];
    }

    /// <summary>표본 (i, j)의 그림 좌표.</summary>
    private double X(int i) => (i + 0.5) / _f - 1;

    /// <summary>선의 어느 쪽이 칠해졌는지 볼 때 선에서 떨어진 거리(칸 — 반 두께 너머 한 칸).</summary>
    private const float GuideProbe = 1f;

    /// <param name="face">면이 지나지 않는 줄은 비운 것으로(null이면 그림 그대로 — 정면).</param>
    /// <param name="guides">그 캔버스의 곧은 선(그림 좌표).</param>
    public static ProfileField From(PixelImage image, PixelModelFace? face, IReadOnlyList<PixelModelGuide> guides, int f)
    {
        int w = image.Width, h = image.Height;
        var mask = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                mask[y * w + x] = image.Get(x, y).A > 0 && (face is null || face.Accepts(x, y));
        // 선이 칠한 칸은 칸 대신 그 선의 육각형으로(칸은 빼고 육각형을 더함) — 그림 안을 지나는 곳(선 양쪽이 다 칠해짐)의 칸은 그대로.
        // 뺀 칸 중 칠한 쪽(선의 안쪽)은 육각형 바깥 변까지 잘라 남긴다 — 완만한 선이면 칸 가운데가 선에서 떨어져 육각형이 칸을 다 덮지 못해, 칠한 칸 안쪽에 틈이 나지 않게.
        var lines = new List<(PixelModelGuide Guide, HashSet<(int, int)> Cells)>();
        var kept = new List<List<Vector2>>();
        var rest = (bool[])mask.Clone();
        foreach (var g in guides)
        {
            var ab = g.B - g.A;
            var n = ab.LengthSquared() < 1e-12f ? Vector2.UnitY : Vector2.Normalize(new Vector2(-ab.Y, ab.X));
            float probe = g.Width / 2 + GuideProbe;
            // 육각형(양 끝 네모의 껍질) 긴 변이 선에서 떨어진 거리
            float band = g.Width / 2 * (Math.Abs(n.X) + Math.Abs(n.Y));
            var cells = new HashSet<(int, int)>();
            foreach (var (x, y) in g.Cells.Count > 0 ? g.Cells : CellsNear(g, w, h))
            {
                if ((uint)x >= (uint)w || (uint)y >= (uint)h || !mask[y * w + x]) continue;
                var c = g.Nearest(new Vector2(x + 0.5f, y + 0.5f));
                bool plus = Filled(mask, w, h, c + n * probe), minus = Filled(mask, w, h, c - n * probe);
                if (plus && minus) continue;
                cells.Add((x, y));
                rest[y * w + x] = false;
                if (plus != minus && ClipCell(x, y, g.A, plus ? n : -n, band) is { Count: >= 3 } part) kept.Add(part);
            }
            if (cells.Count > 0) lines.Add((g, cells));
        }
        var field = new ProfileField(w, h, f) { _rest = rest, _w = w, _h = h };
        field.Fill(PixelOutline.Polygons(rest, w, h));
        foreach (var (g, cells) in lines) field.ApplyLine(g, cells);
        foreach (var part in kept) field.ApplyConvex(part);
        return field;
    }

    /// <summary>칸 (<paramref name="x"/>, <paramref name="y"/>) 네모에서 선(<paramref name="on"/>을 지남)의 안쪽 <paramref name="inward"/>으로 <paramref name="band"/> 바깥까지 남긴 볼록 다각형.</summary>
    private static List<Vector2> ClipCell(int x, int y, Vector2 on, Vector2 inward, float band)
    {
        Vector2[] square = [new(x, y), new(x + 1, y), new(x + 1, y + 1), new(x, y + 1)];
        float Keep(Vector2 p) => Vector2.Dot(p - on, inward) + band;
        var result = new List<Vector2>(5);
        for (int i = 0; i < square.Length; i++)
        {
            var p = square[i];
            var q = square[(i + 1) % square.Length];
            float kp = Keep(p), kq = Keep(q);
            if (kp >= 0) result.Add(p);
            if ((kp >= 0) != (kq >= 0)) result.Add(p + (q - p) * (kp / (kp - kq)));
        }
        return result;
    }

    /// <summary>볼록 다각형 하나를 더한다(합집합 — 둘레 <see cref="Limit"/>칸 안의 표본만).</summary>
    private void ApplyConvex(List<Vector2> poly)
    {
        float minX = poly.Min(p => p.X) - Limit, maxX = poly.Max(p => p.X) + Limit, minY = poly.Min(p => p.Y) - Limit, maxY = poly.Max(p => p.Y) + Limit;
        int i0 = Math.Max(0, (int)Math.Floor((minX + 1) * _f)), i1 = Math.Min(_nx - 1, (int)Math.Ceiling((maxX + 1) * _f));
        int j0 = Math.Max(0, (int)Math.Floor((minY + 1) * _f)), j1 = Math.Min(_ny - 1, (int)Math.Ceiling((maxY + 1) * _f));
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                ref float v = ref _v[j * _nx + i];
                v = Math.Clamp(Math.Min(v, ConvexDistance(poly, new Vector2((float)X(i), (float)X(j)))), -Limit, Limit);
            }
        _parts.Add((poly, new Vector4(minX, minY, maxX, maxY)));
    }

    /// <summary>칸 기록이 없는 선(테스트): 칸 가운데가 선에서 반 두께 + ¼칸 안인 칸.</summary>
    private static IEnumerable<(int X, int Y)> CellsNear(PixelModelGuide g, int w, int h)
    {
        float reach = g.Width / 2 + 0.25f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var s = new Vector2(x + 0.5f, y + 0.5f);
                if (Vector2.Distance(s, g.Nearest(s)) <= reach) yield return (x, y);
            }
    }

    private static bool Filled(bool[] mask, int w, int h, Vector2 p)
    {
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y);
        return (uint)x < (uint)w && (uint)y < (uint)h && mask[y * w + x];
    }

    /// <summary>
    /// 곧은 선: 양 끝 칸을 잇는 육각형(<see cref="PixelModelGuide.Outline"/>)까지의 거리를 더한다(합집합 — 덩어리 둘레를 따라 그은 선은 그 덩어리와 이어져 둘레가 곧은 비탈).
    /// 선 위에서 가장 가까운 자리 둘레에 그 선이 칠한 칸(<paramref name="cells"/>)이 남은 곳만 — 지운 곳은 끊긴다.
    /// </summary>
    private void ApplyLine(PixelModelGuide guide, HashSet<(int, int)> cells)
    {
        var poly = guide.Outline();
        if (poly.Count < 3) return;
        float minX = poly.Min(p => p.X) - Limit, maxX = poly.Max(p => p.X) + Limit, minY = poly.Min(p => p.Y) - Limit, maxY = poly.Max(p => p.Y) + Limit;
        _lines.Add((guide, poly, cells, new Vector4(minX, minY, maxX, maxY)));
        int i0 = Math.Max(0, (int)Math.Floor((minX + 1) * _f)), i1 = Math.Min(_nx - 1, (int)Math.Ceiling((maxX + 1) * _f));
        int j0 = Math.Max(0, (int)Math.Floor((minY + 1) * _f)), j1 = Math.Min(_ny - 1, (int)Math.Ceiling((maxY + 1) * _f));
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                var s = new Vector2((float)X(i), (float)X(j));
                if (!guide.Near(guide.Nearest(s), (x, y) => cells.Contains((x, y)))) continue;
                ref float v = ref _v[j * _nx + i];
                v = Math.Clamp(Math.Min(v, ConvexDistance(poly, s)), -Limit, Limit);
            }
    }

    /// <summary>볼록 다각형 <paramref name="poly"/>까지의 부호 거리(안 = 음수).</summary>
    private static float ConvexDistance(IReadOnlyList<Vector2> poly, Vector2 s)
    {
        float best = float.MaxValue;
        int sign = 0;
        bool inside = true;
        for (int a = 0; a < poly.Count; a++)
        {
            var p = poly[a];
            var q = poly[(a + 1) % poly.Count];
            var pq = q - p;
            float t = Math.Clamp(Vector2.Dot(s - p, pq) / Math.Max(pq.LengthSquared(), 1e-12f), 0, 1);
            best = Math.Min(best, Vector2.Distance(s, p + pq * t));
            float cross = pq.X * (s.Y - p.Y) - pq.Y * (s.X - p.X);
            int side = Math.Sign(cross);
            if (side == 0) continue;
            if (sign == 0) sign = side;
            else if (side != sign) inside = false;
        }
        return inside ? -best : best;
    }

    private void Fill(List<List<Vector2>> loops)
    {
        // 안팎: 가로줄마다 경계선과 만나는 x를 모아 짝홀로
        var xs = new List<double>();
        for (int j = 0; j < _ny; j++)
        {
            double y = X(j);
            xs.Clear();
            foreach (var loop in loops)
                for (int a = 0; a < loop.Count; a++)
                {
                    var p = loop[a];
                    var q = loop[(a + 1) % loop.Count];
                    if ((p.Y <= y) == (q.Y <= y)) continue;
                    xs.Add(p.X + (y - p.Y) * (q.X - p.X) / (q.Y - p.Y));
                }
            xs.Sort();
            int next = 0;
            bool inside = false;
            for (int i = 0; i < _nx; i++)
            {
                double x = X(i);
                while (next < xs.Count && xs[next] < x)
                {
                    inside = !inside;
                    next++;
                }
                _v[j * _nx + i] = inside ? -Limit : Limit;
            }
        }
        // 거리: 선분마다 둘레 Limit칸 안의 표본만
        foreach (var loop in loops)
            for (int a = 0; a < loop.Count; a++)
            {
                var p = loop[a];
                var q = loop[(a + 1) % loop.Count];
                int i0 = Math.Max(0, (int)Math.Floor((Math.Min(p.X, q.X) - Limit + 1) * _f)), i1 = Math.Min(_nx - 1, (int)Math.Ceiling((Math.Max(p.X, q.X) + Limit + 1) * _f));
                int j0 = Math.Max(0, (int)Math.Floor((Math.Min(p.Y, q.Y) - Limit + 1) * _f)), j1 = Math.Min(_ny - 1, (int)Math.Ceiling((Math.Max(p.Y, q.Y) + Limit + 1) * _f));
                var pq = q - p;
                float len2 = Math.Max(pq.LengthSquared(), 1e-12f);
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        var s = new Vector2((float)X(i), (float)X(j));
                        float t = Math.Clamp(Vector2.Dot(s - p, pq) / len2, 0, 1);
                        float dist = Vector2.Distance(s, p + pq * t);
                        ref float v = ref _v[j * _nx + i];
                        if (dist < Math.Abs(v)) v = v < 0 ? -dist : dist;
                    }
            }
    }

    /// <summary>
    /// 그림 좌표 (<paramref name="x"/>, <paramref name="y"/>)의 거리(둘레 밖은 바깥). 보통은 표본 사이를 이어 붙이고,
    /// <paramref name="exact"/>면 칸·선 모양에서 바로 잰다(이어 붙이면 표본 한 칸 안에서 모서리가 둥글어짐).
    /// </summary>
    public float Sample(double x, double y, bool exact = false)
    {
        if (exact) return Exact(x, y);
        double fx = (x + 1) * _f - 0.5, fy = (y + 1) * _f - 0.5;
        if (fx < 0 || fy < 0 || fx > _nx - 1 || fy > _ny - 1) return Limit;
        int i = Math.Min((int)fx, _nx - 2), j = Math.Min((int)fy, _ny - 2);
        float tx = (float)(fx - i), ty = (float)(fy - j);
        float a = _v[j * _nx + i], b = _v[j * _nx + i + 1], c = _v[(j + 1) * _nx + i], d = _v[(j + 1) * _nx + i + 1];
        return (a + (b - a) * tx) * (1 - ty) + (c + (d - c) * tx) * ty;
    }

    /// <summary>표본에 담은 것과 같은 모양(칸 합집합 ∪ 선 육각형 ∪ 남긴 조각)까지의 거리를 그 자리에서 잰다.</summary>
    private float Exact(double x, double y)
    {
        if (x < -1 || y < -1 || x > _w + 1 || y > _h + 1) return Limit;
        var s = new Vector2((float)x, (float)y);
        bool Rest(int cx, int cy) => (uint)cx < (uint)_w && (uint)cy < (uint)_h && _rest[cy * _w + cx];
        int px = (int)Math.Floor(x), py = (int)Math.Floor(y);
        bool inside = Rest(px, py);
        // 칸 합집합 경계까지: 안이면 가장 가까운 빈 칸, 밖이면 가장 가까운 칸까지(네모 거리)
        float best = Limit;
        int reach = (int)Math.Ceiling(Limit);
        for (int cy = py - reach; cy <= py + reach; cy++)
            for (int cx = px - reach; cx <= px + reach; cx++)
            {
                if (Rest(cx, cy) == inside) continue;
                float dx = Math.Max(0, Math.Max(cx - s.X, s.X - cx - 1)), dy = Math.Max(0, Math.Max(cy - s.Y, s.Y - cy - 1));
                best = Math.Min(best, MathF.Sqrt(dx * dx + dy * dy));
            }
        float v = inside ? -best : best;
        foreach (var (guide, poly, cells, box) in _lines)
        {
            if (s.X < box.X || s.Y < box.Y || s.X > box.Z || s.Y > box.W) continue;
            if (guide.Near(guide.Nearest(s), (cx, cy) => cells.Contains((cx, cy)))) v = Math.Min(v, ConvexDistance(poly, s));
        }
        foreach (var (poly, box) in _parts)
            if (s.X >= box.X && s.Y >= box.Y && s.X <= box.Z && s.Y <= box.W) v = Math.Min(v, ConvexDistance(poly, s));
        return Math.Clamp(v, -Limit, Limit);
    }
}

/// <summary>칸 그림의 경계를 칸 모서리 그대로 따라 도는 닫힌 꺾은선들(꺾이는 모서리점만, 안은 짝홀 규칙).</summary>
internal static class PixelOutline
{
    private static readonly (int X, int Y)[] Step = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    /// <summary>칸 그림(<paramref name="mask"/>, 행 우선)의 경계 고리들(그림 좌표 — 대각으로만 닿은 칸은 따로).</summary>
    public static List<List<Vector2>> Polygons(bool[] mask, int w, int h)
    {
        bool In(int x, int y) => (uint)x < (uint)w && (uint)y < (uint)h && mask[y * w + x];
        // 칸 변마다 방향(안이 진행 방향 오른쪽)
        var edges = new List<(int X, int Y, int Dir)>();
        var from = new Dictionary<(int, int), List<int>>();
        void Add(int x, int y, int dir)
        {
            if (!from.TryGetValue((x, y), out var list)) from[(x, y)] = list = [];
            list.Add(edges.Count);
            edges.Add((x, y, dir));
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!mask[y * w + x]) continue;
                if (!In(x, y - 1)) Add(x, y, 0);
                if (!In(x + 1, y)) Add(x + 1, y, 1);
                if (!In(x, y + 1)) Add(x + 1, y + 1, 2);
                if (!In(x - 1, y)) Add(x, y + 1, 3);
            }
        var used = new bool[edges.Count];
        var loops = new List<List<Vector2>>();
        for (int e = 0; e < edges.Count; e++)
        {
            if (used[e]) continue;
            var loop = new List<Vector2>();
            int cur = e, lastDir = -1;
            while (true)
            {
                used[cur] = true;
                var (x, y, dir) = edges[cur];
                if (dir != lastDir) loop.Add(new Vector2(x, y));
                lastDir = dir;
                var end = (x + Step[dir].X, y + Step[dir].Y);
                if (!from.TryGetValue(end, out var next)) break;
                // 오른쪽으로 꺾기 → 곧게 → 왼쪽(대각으로 닿은 칸을 따로 둠)
                int pick = -1;
                foreach (int turn in (ReadOnlySpan<int>)[1, 0, 3])
                {
                    foreach (int n in next)
                        if (!used[n] && edges[n].Dir == (dir + turn) % 4)
                        {
                            pick = n;
                            break;
                        }
                    if (pick >= 0) break;
                }
                if (pick < 0) break;
                cur = pick;
            }
            if (loop.Count >= 3) loops.Add(loop);
        }
        return loops;
    }
}
