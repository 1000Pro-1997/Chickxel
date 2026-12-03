using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Scene3D;

/// <summary>
/// 칸(복셀) 덩어리의 겉면을 적은 꼭짓점으로: 같은 쪽을 보는 같은 평면의 같은 색 칸 면을 큰 네모로 합치고(greedy), 네모 둘레에 다른 네모의 꼭짓점이
/// 걸리면(T자 이음) 그 점도 둘레에 넣어 틈이 나지 않게 한다. 꼭짓점은 같은 자리·법선·색이면 같이 쓴다. 모서리는 늘 각지다(면마다 법선 하나).
/// </summary>
internal static class PixelMeshBuilder
{
    /// <summary>
    /// 칸 면 네모들: 쪽(<see cref="PixelModelSolid.LeftDir"/> …)마다 그 쪽으로 드러난 칸 면을 합친다.
    /// <paramref name="face"/>(x, y, z, 쪽)이 null이면 그 면은 없음(가려짐), 아니면 그 면 색.
    /// </summary>
    public static PosedPrimitive Build(int width, int height, int depth, Func<int, int, int, int, Color32?> face, ModelMaterial material)
    {
        var rects = new List<Rect>();
        for (int dir = 0; dir < 6; dir++) Merge(width, height, depth, dir, face, rects);

        // 모든 네모 꼭짓점(칸 모서리 격자점) — 다른 네모의 둘레에 걸린 점을 찾는 데 씀
        var corners = new HashSet<(int, int, int)>();
        foreach (var r in rects)
            foreach (var c in r.Corners) corners.Add(c);

        float ox = width / 2f, oy = height / 2f, oz = depth / 2f;
        var pos = new List<Vector3>();
        var normals = new List<Vector3>();
        var colors = new List<Vector4>();
        var indices = new List<int>();
        var shared = new Dictionary<(Vector3, int, Color32), int>();
        int Vertex(Vector3 grid, int dir, Color32 color)
        {
            if (shared.TryGetValue((grid, dir, color), out int i)) return i;
            i = pos.Count;
            pos.Add(new Vector3(grid.X - ox, oy - grid.Y, oz - grid.Z));
            normals.Add(Normal(dir));
            colors.Add(new Vector4(OkLab.ToLinear(color.R), OkLab.ToLinear(color.G), OkLab.ToLinear(color.B), 1));
            shared[(grid, dir, color)] = i;
            return i;
        }

        var ring = new List<(int X, int Y, int Z)>();
        foreach (var r in rects)
        {
            // 둘레: 꼭짓점 차례대로, 변 위에 걸린 다른 꼭짓점을 끼워 넣는다
            ring.Clear();
            var c = r.Corners;
            for (int e = 0; e < 4; e++)
            {
                var a = c[e];
                var b = c[(e + 1) % 4];
                ring.Add(a);
                int steps = Math.Abs(b.X - a.X) + Math.Abs(b.Y - a.Y) + Math.Abs(b.Z - a.Z);
                int sx = Math.Sign(b.X - a.X), sy = Math.Sign(b.Y - a.Y), sz = Math.Sign(b.Z - a.Z);
                for (int s = 1; s < steps; s++)
                {
                    var p = (a.X + sx * s, a.Y + sy * s, a.Z + sz * s);
                    if (corners.Contains(p)) ring.Add(p);
                }
            }
            var ids = new int[ring.Count];
            for (int i = 0; i < ring.Count; i++) ids[i] = Vertex(new Vector3(ring[i].X, ring[i].Y, ring[i].Z), r.Dir, r.Color);
            // 차례: 법선 쪽에서 반시계가 되게(메시는 y·z를 뒤집으므로 격자에서의 감김을 보고 맞춤)
            bool flip = Flip(r, pos, ids);
            if (ring.Count == 4)
            {
                Tri(ids[0], ids[1], ids[2], flip);
                Tri(ids[0], ids[2], ids[3], flip);
                continue;
            }
            // 둘레에 점이 더 있으면 가운데 점에서 부채꼴로(모든 삼각형이 넓이를 가짐 — 둘레 점이 일직선이어도)
            var mid = new Vector3((c[0].X + c[2].X) / 2f, (c[0].Y + c[2].Y) / 2f, (c[0].Z + c[2].Z) / 2f);
            int center = Vertex(mid, r.Dir, r.Color);
            for (int i = 0; i < ids.Length; i++) Tri(center, ids[i], ids[(i + 1) % ids.Length], flip);
        }
        return new PosedPrimitive([.. pos], [.. normals], null, [.. colors], [.. indices], material) { Node = 0 };

        void Tri(int a, int b, int cc, bool flip)
        {
            if (flip) indices.AddRange([a, cc, b]);
            else indices.AddRange([a, b, cc]);
        }
    }

    /// <summary>합친 칸 면 네모 하나: 쪽, 색, 네 꼭짓점(칸 모서리 격자 — 둘레 차례).</summary>
    private sealed record Rect(int Dir, Color32 Color, (int X, int Y, int Z)[] Corners);

    /// <summary>메시 좌표의 바깥 법선(+Y 위, 정면 +Z).</summary>
    private static Vector3 Normal(int dir) => dir switch
    {
        PixelModelSolid.LeftDir => -Vector3.UnitX,
        PixelModelSolid.RightDir => Vector3.UnitX,
        PixelModelSolid.Up => Vector3.UnitY,
        PixelModelSolid.Down => -Vector3.UnitY,
        PixelModelSolid.FrontDir => Vector3.UnitZ,
        _ => -Vector3.UnitZ,
    };

    /// <summary>둘레 차례가 법선 쪽에서 시계 방향이면 true(그러면 삼각형을 뒤집음).</summary>
    private static bool Flip(Rect r, List<Vector3> pos, int[] ids)
    {
        var n = Vector3.Cross(pos[ids[1]] - pos[ids[0]], pos[ids[^1]] - pos[ids[0]]);
        return Vector3.Dot(n, Normal(r.Dir)) < 0;
    }

    /// <summary>
    /// 한 쪽(<paramref name="dir"/>)의 칸 면을 층(그 쪽 축)마다 2D로 보고, 같은 색끼리 가로로 늘인 다음 세로로 늘여 큰 네모로 합친다.
    /// </summary>
    private static void Merge(int width, int height, int depth, int dir, Func<int, int, int, int, Color32?> face, List<Rect> rects)
    {
        // 축: a = 쪽 축, (u, v) = 나머지 두 축
        int axis = dir / 2;
        int na = axis == 0 ? width : axis == 1 ? height : depth;
        int nu = axis == 0 ? height : width, nv = axis == 2 ? height : depth;
        bool positive = dir % 2 == 1;
        var mask = new Color32?[nu * nv];
        for (int a = 0; a < na; a++)
        {
            for (int v = 0; v < nv; v++)
                for (int u = 0; u < nu; u++)
                {
                    var (x, y, z) = Cell(axis, a, u, v);
                    mask[v * nu + u] = face(x, y, z, dir);
                }
            // 면 평면: 음의 쪽이면 칸의 앞 경계(a), 양의 쪽이면 뒤 경계(a + 1)
            int plane = positive ? a + 1 : a;
            for (int v = 0; v < nv; v++)
                for (int u = 0; u < nu; u++)
                {
                    if (mask[v * nu + u] is not { } color) continue;
                    int u1 = u + 1;
                    while (u1 < nu && mask[v * nu + u1] == color) u1++;
                    int v1 = v + 1;
                    while (v1 < nv)
                    {
                        bool row = true;
                        for (int k = u; k < u1 && row; k++) row = mask[v1 * nu + k] == color;
                        if (!row) break;
                        v1++;
                    }
                    for (int vv = v; vv < v1; vv++)
                        for (int k = u; k < u1; k++) mask[vv * nu + k] = null;
                    rects.Add(new Rect(dir, color, [Corner(axis, plane, u, v), Corner(axis, plane, u1, v), Corner(axis, plane, u1, v1), Corner(axis, plane, u, v1)]));
                }
        }
    }

    /// <summary>쪽 축 <paramref name="axis"/>의 층 a와 (u, v) → 칸 (x, y, z).</summary>
    private static (int X, int Y, int Z) Cell(int axis, int a, int u, int v) => axis switch
    {
        0 => (a, u, v),
        1 => (u, a, v),
        _ => (u, v, a),
    };

    private static (int X, int Y, int Z) Corner(int axis, int plane, int u, int v) => Cell(axis, plane, u, v);
}
