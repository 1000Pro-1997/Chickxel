using System.Numerics;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Scene3D;

/// <summary>픽셀로 3D 만들기의 3D 도형 모양(<see cref="PixelModelPrimitive"/>).</summary>
public enum PixelModelPrimitiveKind
{
    /// <summary>상자(도형 상자를 꽉 채움).</summary>
    Box,
    /// <summary>구(상자에 꼭 맞는 타원체).</summary>
    Sphere,
    /// <summary>반구: 바닥이 평평하고 <see cref="PixelModelPrimitive.Direction"/> 쪽이 둥근 돔(상자를 꽉 채움).</summary>
    Hemisphere,
    /// <summary>원기둥(축 = <see cref="PixelModelPrimitive.Direction"/>).</summary>
    Cylinder,
    /// <summary>원뿔(꼭짓점이 <see cref="PixelModelPrimitive.Direction"/> 쪽, <see cref="PixelModelPrimitive.Top"/>이 0보다 크면 잘린 원뿔).</summary>
    Cone,
    /// <summary>각뿔(바닥 변 수 = <see cref="PixelModelPrimitive.Sides"/>, 꼭짓점이 <see cref="PixelModelPrimitive.Direction"/> 쪽, <see cref="PixelModelPrimitive.Top"/>이 0보다 크면 잘린 각뿔).</summary>
    Pyramid,
    /// <summary>도넛(구멍이 <see cref="PixelModelPrimitive.Direction"/> 축을 따라 뚫림, 관 굵기 = <see cref="PixelModelPrimitive.Tube"/>).</summary>
    Torus,
    /// <summary>각기둥(바닥 변 수 = <see cref="PixelModelPrimitive.Sides"/>, 축 = <see cref="PixelModelPrimitive.Direction"/>, 옆 모서리 둥글기 = <see cref="PixelModelPrimitive.Round"/>).</summary>
    Prism,
    /// <summary>정다면체(면 수 = <see cref="PixelModelPrimitive.Faces"/>, 상자를 꽉 채움 — 정사면체는 꼭짓점이 <see cref="PixelModelPrimitive.Direction"/> 쪽).</summary>
    Polyhedron,
    /// <summary>캡슐(축 = <see cref="PixelModelPrimitive.Direction"/>, 양 끝이 반구).</summary>
    Capsule,
    /// <summary>파이프(속이 빈 원기둥, 축 = <see cref="PixelModelPrimitive.Direction"/>, 벽 굵기 = <see cref="PixelModelPrimitive.Tube"/>).</summary>
    Pipe,
}

/// <summary>3D 도형의 방향(원뿔 꼭짓점·반구 돔이 향하는 쪽, 원기둥·도넛의 축). 앞 = 보는 사람 쪽(정면).</summary>
public enum PixelModelDirection
{
    Up,
    Down,
    Left,
    Right,
    Front,
    Back,
}

/// <summary>
/// 픽셀로 3D 만들기에서 정면·면 캔버스와 따로 덩어리에 더하는 3D 도형(베타). 정면 좌표의 상자 (<see cref="X"/>, <see cref="Y"/>, <see cref="Width"/>, <see cref="Height"/>)와
/// 깊이 <see cref="Z"/>(0 = 정면)부터 <see cref="Thickness"/>칸 안에 꼭 맞는 도형을 한 가지 색(<see cref="Color"/>)으로 더한다. 3D로는 매끈한 곡면(<see cref="AppendMesh"/>),
/// 칸 수 세기·정면 위 테두리는 칸 판정(<see cref="Contains"/>)을 쓴다. 캔버스 덩어리와 겹치면 바깥쪽 면이 보인다.
/// </summary>
public sealed partial record PixelModelPrimitive
{
    public PixelModelPrimitiveKind Kind { get; init; }
    public int X { get; init; }
    public int Y { get; init; }
    public int Width { get; init; } = 1;
    public int Height { get; init; } = 1;
    /// <summary>도형 상자의 앞 깊이(0 = 정면, 뒤로 갈수록 큼).</summary>
    public int Z { get; init; }
    /// <summary>도형 상자의 앞뒤 두께(칸 수).</summary>
    public int Thickness { get; init; } = 1;
    public PixelModelDirection Direction { get; init; }
    /// <summary>원뿔·각뿔 끝면 크기(바닥 대비 %, 0 = 뾰족).</summary>
    public int Top { get; init; }
    /// <summary>도넛 관 굵기(바깥 반지름 대비 %, 10~100), 파이프 벽 굵기(반지름 대비 %, 100 = 구멍 없음).</summary>
    public int Tube { get; init; } = 40;
    /// <summary>각기둥·각뿔 바닥 변 수(<see cref="MinSides"/>~<see cref="MaxSides"/>).</summary>
    public int Sides { get; init; } = 4;
    /// <summary>상자·각기둥 모서리 둥글기(%, 0 = 각짐 — 상자는 모든 모서리, 각기둥은 옆 모서리).</summary>
    public int Round { get; init; }
    /// <summary>정다면체 면 수(<see cref="SolidFaceCounts"/> 가운데 하나).</summary>
    public int Faces { get; init; } = 20;
    public Color32 Color { get; init; }
    /// <summary>
    /// 정면에서 비춰 칠한 그림(도형 상자 크기 — 투명한 칸은 <see cref="Color"/>, 없으면 null). 정면 캔버스에서 도형 칸을 칠하면 여기 들어가고,
    /// 3D 겉면에는 정면 쪽에서 비춘 자리로 입힌다. 고칠 때는 새 그림으로 바꾼다(실행 취소 사본이 같은 그림을 나눠 씀).
    /// </summary>
    public PixelImage? Paint { get; init; }

    /// <summary>
    /// 지워 뚫은 칸(도형 상자 크기 — 칠해진(알파 &gt; 0) 칸, 없으면 null): 정면에서 그 칸을 앞뒤로 통째로 파낸다(사각 기둥 구멍). 고칠 때는 새 그림으로 바꾼다.
    /// </summary>
    public PixelImage? Holes { get; init; }

    /// <summary>정면 칸 (<paramref name="x"/>, <paramref name="y"/>)을 지워 뚫었는지(상자 크기가 그림과 다르면 비율로 찾음 — 지울 수 없는 가장자리 칸은 <see cref="ProjectionCut"/>).</summary>
    public bool HoleAt(int x, int y)
    {
        if (Holes is not { } h || h.Width <= 0 || h.Height <= 0 || x < X || y < Y || x >= X + Width || y >= Y + Height) return false;
        return ProjectionCut(h, PixelModelSide.Front, x - X, y - Y, covered: false);
    }

    /// <summary>정면 칸 (<paramref name="x"/>, <paramref name="y"/>)의 도형 색(칠한 색, 없으면 <see cref="Color"/> — 상자 크기가 칠한 그림과 다르면 비율로 찾음, 늘 불투명).</summary>
    public Color32 ColorAt(int x, int y)
    {
        if (Paint is { } p && p.Width > 0 && p.Height > 0)
        {
            int px = (int)((long)(x - X) * p.Width / Width), py = (int)((long)(y - Y) * p.Height / Height);
            if (p.Contains(px, py) && p.Get(px, py) is { A: > 0 } c) return c.WithAlpha(255);
        }
        return Color.WithAlpha(255);
    }

    /// <summary>칠한 그림이 있으면 겉면에 입힐 그림(상자 크기, 안 칠한 칸은 <see cref="Color"/>), 없으면 null.</summary>
    internal PixelImage? Texture()
    {
        if (Paint is null) return null;
        var tex = new PixelImage(Width, Height);
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                tex.Set(x, y, ColorAt(X + x, Y + y));
        return tex;
    }

    /// <summary>칸 (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>)의 가운데가 도형 안인지(어느 축에서든 지워 뚫은 칸은 빠짐).</summary>
    public bool Contains(int x, int y, int z) => Covers(x, y, z) && !IsCut(x, y, z);

    /// <summary>뚫은 칸을 보지 않은 도형 모양으로 칸 가운데가 안인지.</summary>
    public bool Covers(int x, int y, int z)
    {
        if (x < X || y < Y || z < Z || x >= X + Width || y >= Y + Height || z >= Z + Thickness) return false;
        // 상자 안 정규 좌표(−1~1): u 오른쪽, v 위, w 앞(보는 쪽)
        return Inside((x + 0.5 - X) / Width * 2 - 1, 1 - (y + 0.5 - Y) / Height * 2, 1 - (z + 0.5 - Z) / Thickness * 2);
    }

    /// <summary>상자 안 정규 좌표(−1~1, u 오른쪽·v 위·w 앞)의 점이 도형 안인지(뚫은 칸은 보지 않음 — 도형 설정의 모양 미리보기도 씀).</summary>
    public bool Inside(double u, double v, double w)
    {
        // a = 방향 축(그 쪽이 +), p·q = 축에 수직인 두 좌표
        var (a, p, q) = Direction switch
        {
            PixelModelDirection.Up => (v, u, w),
            PixelModelDirection.Down => (-v, u, w),
            PixelModelDirection.Right => (u, v, w),
            PixelModelDirection.Left => (-u, v, w),
            PixelModelDirection.Front => (w, u, v),
            _ => (-w, u, v),
        };
        // 축 위 자리 0(바닥)~1(끝)
        double t = (a + 1) / 2;
        double taper = 1 - t * (1 - Math.Clamp(Top, 0, 100) / 100.0);
        var (hp, hq, ha) = LocalHalf();
        switch (Kind)
        {
            case PixelModelPrimitiveKind.Sphere:
                return u * u + v * v + w * w <= 1;
            case PixelModelPrimitiveKind.Hemisphere:
                return p * p + q * q + t * t <= 1;
            case PixelModelPrimitiveKind.Cylinder:
                return p * p + q * q <= 1;
            case PixelModelPrimitiveKind.Cone:
                return p * p + q * q <= taper * taper;
            case PixelModelPrimitiveKind.Pyramid:
                return taper > 0 ? InPolygon(Polygon(Sides), p / taper, q / taper) : p == 0 && q == 0;
            case PixelModelPrimitiveKind.Torus:
            {
                // 관 반지름 r(바깥 반지름 1 기준), 고리 반지름 1 − r. 축 방향은 상자 두께가 관 지름에 꼭 맞게 늘림.
                double r = Math.Clamp(Tube, 10, 100) / 200.0, ring = Math.Sqrt(p * p + q * q) - (1 - r);
                return ring * ring + a * a * r * r <= r * r;
            }
            case PixelModelPrimitiveKind.Prism:
                return InRoundedPolygon(Sides, hp, hq, Round, p * hp, q * hq);
            case PixelModelPrimitiveKind.Polyhedron:
            {
                var solid = Solid(Faces);
                for (int i = 0; i < solid.Normals.Length; i++)
                {
                    var n = solid.Normals[i];
                    if (n.X * p + n.Y * q + n.Z * a > solid.Offsets[i] + 1e-5) return false;
                }
                return true;
            }
            case PixelModelPrimitiveKind.Capsule:
            {
                double c = CapsuleCap(hp, hq, ha), e = Math.Max(Math.Abs(a) - (1 - c), 0) / c;
                return p * p + q * q + e * e <= 1;
            }
            case PixelModelPrimitiveKind.Pipe:
            {
                double rr = p * p + q * q, inner = PipeInner;
                return rr <= 1 && rr >= inner * inner;
            }
            default:
            {
                if (Round <= 0) return true;
                // 둥근 상자: 반지름만큼 줄인 상자에서 반지름 안의 점(실제 길이로)
                float r = BoxRadius(hp, hq, ha);
                double dp = Math.Max(Math.Abs(p) * hp - (hp - r), 0), dq = Math.Max(Math.Abs(q) * hq - (hq - r), 0), da = Math.Max(Math.Abs(a) * ha - (ha - r), 0);
                return dp * dp + dq * dq + da * da <= (double)r * r;
            }
        }
    }

    // ───────────── 매끈한 표면 ─────────────

    /// <summary>
    /// 도형의 매끈한 겉면(칸 계단이 아닌 곡면 삼각형)을 더한다 — <see cref="PixelModelSolid.Mesh"/>와 같은 좌표(한 칸 = 1, 모델 가운데 원점, +Y 위, 정면 +Z),
    /// 모델 크기 <paramref name="modelWidth"/>×<paramref name="modelHeight"/>×<paramref name="modelDepth"/>. 꼭짓점 색은 도형 색(선형광), 법선은 곡면 그대로,
    /// UV는 정면에서 비춘 상자 안 자리(<see cref="Texture"/>를 입힐 때 — (0, 0) = 상자 왼쪽 위).
    /// </summary>
    internal void AppendMesh(int modelWidth, int modelHeight, int modelDepth, List<Vector3> pos, List<Vector3> normals, List<Vector4> colors, List<Vector2> uvs, List<int> indices)
    {
        AppendBaseMesh(modelWidth, modelHeight, modelDepth, pos, normals, colors, uvs, indices);
        if (Holes is { } holes && !holes.IsRegionEmpty(holes.Bounds)) CutHoles(modelWidth, modelHeight, modelDepth, pos, normals, colors, uvs, indices);
    }

    private void AppendBaseMesh(int modelWidth, int modelHeight, int modelDepth, List<Vector3> pos, List<Vector3> normals, List<Vector4>? colors, List<Vector2>? uvs, List<int> indices)
    {
        var color = colors is null ? default : new Vector4(OkLab.ToLinear(Color.R), OkLab.ToLinear(Color.G), OkLab.ToLinear(Color.B), 1);
        float sx = Width / 2f, sy = Height / 2f, sz = Thickness / 2f;
        // 상자 가운데(모델 좌표)
        var center = new Vector3(X + sx - modelWidth / 2f, modelHeight / 2f - (Y + sy), modelDepth / 2f - (Z + sz));
        // 둘레 나눔 수: 클수록 곱게
        int seg = Math.Clamp((int)Math.Round(Math.Max(Width, Math.Max(Height, Thickness)) * 1.5), 16, 72);

        // 도형 좌표(p, q, a — a = 방향 축) → 상자 정규 좌표(u 오른쪽, v 위, w 앞)
        Vector3 ToBox(Vector3 l) => Direction switch
        {
            PixelModelDirection.Up => new(l.X, l.Z, l.Y),
            PixelModelDirection.Down => new(l.X, -l.Z, l.Y),
            PixelModelDirection.Right => new(l.Z, l.X, l.Y),
            PixelModelDirection.Left => new(-l.Z, l.X, l.Y),
            PixelModelDirection.Front => new(l.X, l.Y, l.Z),
            _ => new(l.X, l.Y, -l.Z),
        };
        int Vertex(Vector3 p, Vector3 n)
        {
            var b = ToBox(p);
            var bn = ToBox(n);
            pos.Add(center + new Vector3(b.X * sx, b.Y * sy, b.Z * sz));
            // 늘인 상자에서 법선은 늘인 만큼 거꾸로
            var mn = new Vector3(bn.X / sx, bn.Y / sy, bn.Z / sz);
            normals.Add(mn.LengthSquared() > 0 ? Vector3.Normalize(mn) : Vector3.UnitY);
            colors?.Add(color);
            uvs?.Add(new Vector2((b.X + 1) / 2, (1 - b.Y) / 2));
            return pos.Count - 1;
        }
        // 삼각형: 감는 방향을 법선 쪽 반시계로 맞춘다(축을 뒤집는 방향이 있어도)
        void Tri(int i0, int i1, int i2)
        {
            var face = Vector3.Cross(pos[i1] - pos[i0], pos[i2] - pos[i0]);
            if (Vector3.Dot(face, normals[i0] + normals[i1] + normals[i2]) < 0) (i1, i2) = (i2, i1);
            indices.AddRange([i0, i1, i2]);
        }
        // 매개 곡면: s(0~1, 둘레를 감음) × t(0~1)
        void Surface(int ns, int nt, Func<double, double, (Vector3 P, Vector3 N)> at)
        {
            int start = pos.Count;
            for (int j = 0; j <= nt; j++)
                for (int i = 0; i <= ns; i++)
                {
                    var (p, n) = at((double)i / ns, (double)j / nt);
                    Vertex(p, n);
                }
            for (int j = 0; j < nt; j++)
                for (int i = 0; i < ns; i++)
                {
                    int a = start + j * (ns + 1) + i, b = a + 1, c = a + ns + 1, d = c + 1;
                    Tri(a, b, d);
                    Tri(a, d, c);
                }
        }
        // 축에 수직인 원판(a 자리, 반지름 r, 법선 축 방향 sign)
        void Disk(float a, float r, float sign)
        {
            if (r <= 0) return;
            var n = new Vector3(0, 0, sign);
            int mid = Vertex(new Vector3(0, 0, a), n);
            int first = pos.Count;
            for (int i = 0; i <= seg; i++)
            {
                double f = i * 2 * Math.PI / seg;
                Vertex(new Vector3(r * (float)Math.Cos(f), r * (float)Math.Sin(f), a), n);
            }
            for (int i = 0; i < seg; i++) Tri(mid, first + i, first + i + 1);
        }
        // 평평한 네모(네 꼭짓점 차례대로, 한 법선)
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            int i0 = Vertex(a, n), i1 = Vertex(b, n), i2 = Vertex(c, n), i3 = Vertex(d, n);
            Tri(i0, i1, i2);
            Tri(i0, i2, i3);
        }
        static Vector3 V(double p, double q, double a) => new((float)p, (float)q, (float)a);
        // 실제 길이(칸)로 만든 도형 좌표 점·법선을 정규 좌표로(둥글기처럼 늘이면 안 되는 모양)
        var (hp, hq, ha) = LocalHalf();
        int VertexReal(Vector3 p, Vector3 n) => Vertex(new Vector3(p.X / hp, p.Y / hq, p.Z / ha), new Vector3(n.X * hp, n.Y * hq, n.Z * ha));
        // 볼록 다각형 판(꼭짓점 차례대로, 한 법선 — 가운데에서 부채꼴)
        void Fan(Vector3[] pts, Vector3 n)
        {
            var mid = Vector3.Zero;
            foreach (var p in pts) mid += p;
            int m = Vertex(mid / pts.Length, n), first = pos.Count;
            foreach (var p in pts) Vertex(p, n);
            for (int i = 0; i < pts.Length; i++) Tri(m, first + i, first + (i + 1) % pts.Length);
        }
        // 원뿔·각뿔 끝면 크기(바닥 대비, 0 = 뾰족)
        double tip = Math.Clamp(Top, 0, 100) / 100.0;

        switch (Kind)
        {
            case PixelModelPrimitiveKind.Sphere:
                Surface(seg, seg / 2, (s, t) =>
                {
                    double f = s * 2 * Math.PI, th = t * Math.PI;
                    var p = V(Math.Sin(th) * Math.Cos(f), Math.Sin(th) * Math.Sin(f), Math.Cos(th));
                    return (p, p);
                });
                break;
            case PixelModelPrimitiveKind.Hemisphere:
                // 돔: 축 자리 t = (a + 1) / 2 → a = 2t − 1(법선의 a 성분은 반으로)
                Surface(seg, seg / 4, (s, t) =>
                {
                    double f = s * 2 * Math.PI, th = t * Math.PI / 2, r = Math.Sin(th), h = Math.Cos(th);
                    return (V(r * Math.Cos(f), r * Math.Sin(f), 2 * h - 1), V(r * Math.Cos(f), r * Math.Sin(f), h / 2));
                });
                Disk(-1, 1, -1);
                break;
            case PixelModelPrimitiveKind.Cylinder:
                Surface(seg, 1, (s, t) =>
                {
                    double f = s * 2 * Math.PI;
                    return (V(Math.Cos(f), Math.Sin(f), 2 * t - 1), V(Math.Cos(f), Math.Sin(f), 0));
                });
                Disk(-1, 1, -1);
                Disk(1, 1, 1);
                break;
            case PixelModelPrimitiveKind.Cone:
                // 반지름 r(a) = 1 − t(1 − 끝면), t = (a + 1) / 2 — 옆면 법선 (cos, sin, (1 − 끝면) / 2)
                Surface(seg, 1, (s, t) =>
                {
                    double f = s * 2 * Math.PI, r = 1 - t * (1 - tip);
                    return (V(r * Math.Cos(f), r * Math.Sin(f), 2 * t - 1), V(Math.Cos(f), Math.Sin(f), (1 - tip) / 2));
                });
                Disk(-1, 1, -1);
                Disk(1, (float)tip, 1);
                break;
            case PixelModelPrimitiveKind.Pyramid:
            {
                var poly = Polygon(Sides);
                float k = (float)tip;
                Vector3 B(Vector2 c) => new(c.X, c.Y, -1);
                Vector3 T(Vector2 c) => new(c.X * k, c.Y * k, 1);
                for (int i = 0; i < poly.Length; i++)
                {
                    Vector2 c0 = poly[i], c1 = poly[(i + 1) % poly.Length];
                    var n = Vector3.Normalize(Vector3.Cross(B(c1) - B(c0), T(c0) - B(c0)));
                    if (n.X * (c0.X + c1.X) + n.Y * (c0.Y + c1.Y) < 0) n = -n;
                    Quad(B(c0), B(c1), T(c1), T(c0), n);
                }
                Fan([.. poly.Select(B)], new Vector3(0, 0, -1));
                if (k > 0) Fan([.. poly.Select(T)], new Vector3(0, 0, 1));
                break;
            }
            case PixelModelPrimitiveKind.Torus:
            {
                // 관 반지름 r, 고리 반지름 1 − r, 축 방향은 a = sin(ψ)(상자 두께 = 관 지름) — 법선의 a 성분은 r배
                double r = Math.Clamp(Tube, 10, 100) / 200.0, ring = 1 - r;
                Surface(seg, Math.Max(12, seg / 2), (s, t) =>
                {
                    double f = s * 2 * Math.PI, psi = t * 2 * Math.PI, d = ring + r * Math.Cos(psi);
                    return (V(d * Math.Cos(f), d * Math.Sin(f), Math.Sin(psi)), V(Math.Cos(psi) * Math.Cos(f), Math.Cos(psi) * Math.Sin(f), Math.Sin(psi) * r));
                });
                break;
            }
            case PixelModelPrimitiveKind.Prism:
            {
                int n = Polygon(Sides).Length;
                var corners = new Vector2[n];
                var edgeNormals = new Vector2[n];
                float rr = InsetPolygon(Sides, hp, hq, Round, corners, edgeNormals);
                // 둘레(실제 길이): 꼭짓점마다 앞 변 법선 → 뒤 변 법선으로 도는 호(둥글기 0이면 같은 자리 두 점)
                int arc = rr > 0 ? Math.Max(2, seg / n) : 1;
                var ring = new List<(Vector2 P, Vector2 N)>(n * (arc + 1));
                for (int i = 0; i < n; i++)
                {
                    Vector2 from = edgeNormals[(i + n - 1) % n], to = edgeNormals[i];
                    double a0 = Math.Atan2(from.Y, from.X), a1 = Math.Atan2(to.Y, to.X);
                    if (a1 < a0) a1 += 2 * Math.PI;
                    for (int k = 0; k <= arc; k++)
                    {
                        double f = a0 + (a1 - a0) * k / arc;
                        var dir = new Vector2((float)Math.Cos(f), (float)Math.Sin(f));
                        ring.Add((corners[i] + rr * dir, dir));
                    }
                }
                for (int i = 0; i < ring.Count; i++)
                {
                    var (p0, n0) = ring[i];
                    var (p1, n1) = ring[(i + 1) % ring.Count];
                    if (Vector2.DistanceSquared(p0, p1) < 1e-10f) continue;
                    int i0 = VertexReal(new(p0, -ha), new(n0, 0)), i1 = VertexReal(new(p1, -ha), new(n1, 0));
                    int i2 = VertexReal(new(p1, ha), new(n1, 0)), i3 = VertexReal(new(p0, ha), new(n0, 0));
                    Tri(i0, i1, i2);
                    Tri(i0, i2, i3);
                }
                foreach (float side in new[] { -1f, 1f })
                {
                    int mid = VertexReal(new(0, 0, side * ha), new(0, 0, side)), first = pos.Count;
                    foreach (var (p, _) in ring) VertexReal(new(p, side * ha), new(0, 0, side));
                    for (int i = 0; i < ring.Count; i++) Tri(mid, first + i, first + (i + 1) % ring.Count);
                }
                break;
            }
            case PixelModelPrimitiveKind.Polyhedron:
            {
                var solid = Solid(Faces);
                for (int i = 0; i < solid.Faces.Length; i++) Fan(solid.Faces[i], solid.Normals[i]);
                break;
            }
            case PixelModelPrimitiveKind.Capsule:
            {
                // 끝 반구는 축 방향 높이 c(정규 좌표)로 늘인 반구라 법선의 a 성분은 1/c배
                double c = CapsuleCap(hp, hq, ha), body = 1 - c;
                foreach (int side in new[] { 1, -1 })
                    Surface(seg, Math.Max(4, seg / 4), (s, t) =>
                    {
                        double f = s * 2 * Math.PI, th = t * Math.PI / 2, r = Math.Sin(th), h = Math.Cos(th) * side;
                        return (V(r * Math.Cos(f), r * Math.Sin(f), side * body + c * h), V(r * Math.Cos(f), r * Math.Sin(f), h / c));
                    });
                if (body > 0)
                    Surface(seg, 1, (s, t) =>
                    {
                        double f = s * 2 * Math.PI;
                        return (V(Math.Cos(f), Math.Sin(f), body * (2 * t - 1)), V(Math.Cos(f), Math.Sin(f), 0));
                    });
                break;
            }
            case PixelModelPrimitiveKind.Pipe:
            {
                double inner = PipeInner;
                Surface(seg, 1, (s, t) =>
                {
                    double f = s * 2 * Math.PI;
                    return (V(Math.Cos(f), Math.Sin(f), 2 * t - 1), V(Math.Cos(f), Math.Sin(f), 0));
                });
                if (inner <= 0)
                {
                    Disk(-1, 1, -1);
                    Disk(1, 1, 1);
                    break;
                }
                // 안쪽 벽(법선은 축 쪽)과 양 끝 고리
                Surface(seg, 1, (s, t) =>
                {
                    double f = s * 2 * Math.PI;
                    return (V(inner * Math.Cos(f), inner * Math.Sin(f), 2 * t - 1), V(-Math.Cos(f), -Math.Sin(f), 0));
                });
                foreach (int side in new[] { -1, 1 })
                    Surface(seg, 1, (s, t) =>
                    {
                        double f = s * 2 * Math.PI, r = inner + (1 - inner) * t;
                        return (V(r * Math.Cos(f), r * Math.Sin(f), side), V(0, 0, side));
                    });
                break;
            }
            default:
            {
                float r = BoxRadius(hp, hq, ha);
                if (r > 0)
                {
                    // 둥근 상자: 구를 여덟 조각으로 나눠 줄인 상자의 여덟 꼭짓점에 붙이고, 조각 사이 이음매 줄이 평평한 면·둥근 모서리가 된다
                    float ep = hp - r, eq = hq - r, ea = ha - r;
                    int k = Math.Max(2, seg / 8), cols = 4 * (k + 1), rows = 2 * (k + 1), start = pos.Count;
                    for (int row = 0; row < rows; row++)
                    {
                        int hemi = row / (k + 1);
                        double th = (hemi + (double)(row % (k + 1)) / k) * Math.PI / 2;
                        float sa = hemi == 0 ? 1 : -1;
                        for (int col = 0; col < cols; col++)
                        {
                            int part = col / (k + 1);
                            double f = (part + (double)(col % (k + 1)) / k) * Math.PI / 2;
                            float sp = part is 0 or 3 ? 1 : -1, sq = part < 2 ? 1 : -1;
                            var d = V(Math.Sin(th) * Math.Cos(f), Math.Sin(th) * Math.Sin(f), Math.Cos(th));
                            VertexReal(new Vector3(sp * ep, sq * eq, sa * ea) + r * d, d);
                        }
                    }
                    for (int row = 0; row + 1 < rows; row++)
                        for (int col = 0; col < cols; col++)
                        {
                            int a0 = start + row * cols + col, b0 = start + row * cols + (col + 1) % cols;
                            Tri(a0, b0, b0 + cols);
                            Tri(a0, b0 + cols, a0 + cols);
                        }
                    // 위·아래 평평한 면(극점 네 자리)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector3 P(float x, float y) => new(x * ep / hp, y * eq / hq, side);
                        Quad(P(1, 1), P(-1, 1), P(-1, -1), P(1, -1), new Vector3(0, 0, side));
                    }
                    break;
                }
                Quad(V(1, -1, -1), V(1, 1, -1), V(1, 1, 1), V(1, -1, 1), V(1, 0, 0));
                Quad(V(-1, 1, -1), V(-1, -1, -1), V(-1, -1, 1), V(-1, 1, 1), V(-1, 0, 0));
                Quad(V(1, 1, -1), V(-1, 1, -1), V(-1, 1, 1), V(1, 1, 1), V(0, 1, 0));
                Quad(V(-1, -1, -1), V(1, -1, -1), V(1, -1, 1), V(-1, -1, 1), V(0, -1, 0));
                Quad(V(-1, -1, -1), V(-1, 1, -1), V(1, 1, -1), V(1, -1, -1), V(0, 0, -1));
                Quad(V(-1, -1, 1), V(1, -1, 1), V(1, 1, 1), V(-1, 1, 1), V(0, 0, 1));
                break;
            }
        }
    }

    /// <summary>꼭짓점 하나(자리·법선·색·UV)를 직선으로 섞을 때 쓰는 묶음.</summary>
    private readonly record struct MeshVertex(Vector3 P, Vector3 N, Vector4 C, Vector2 Uv)
    {
        public static MeshVertex Lerp(MeshVertex a, MeshVertex b, float t)
            => new(Vector3.Lerp(a.P, b.P, t), Vector3.Lerp(a.N, b.N, t), Vector4.Lerp(a.C, b.C, t), Vector2.Lerp(a.Uv, b.Uv, t));
    }

    /// <summary>
    /// 지워 뚫은 칸(<see cref="Holes"/>)을 겉면에서 파낸다: 삼각형을 정면에서 본 칸 격자로 잘라 뚫은 칸에 드는 조각은 버리고,
    /// 뚫은 칸과 남은 칸 사이에는 남은 쪽 도형 두께만큼 곧은 벽을 세워 사각 기둥 구멍으로 만든다.
    /// </summary>
    private void CutHoles(int modelWidth, int modelHeight, int modelDepth, List<Vector3> pos, List<Vector3> normals, List<Vector4> colors, List<Vector2> uvs, List<int> indices)
    {
        float hw = modelWidth / 2f, hh = modelHeight / 2f, hd = modelDepth / 2f;
        // 메시 좌표 ↔ 정면 칸 좌표(x 오른쪽, y 아래)
        (float X, float Y) Cell(Vector3 p) => (p.X + hw, hh - p.Y);
        MeshVertex At(int i) => new(pos[i], normals[i], colors[i], uvs[i]);
        int Add(MeshVertex v)
        {
            pos.Add(v.P);
            normals.Add(v.N.LengthSquared() > 0 ? Vector3.Normalize(v.N) : Vector3.UnitY);
            colors.Add(v.C);
            uvs.Add(v.Uv);
            return pos.Count - 1;
        }
        // 한 축 경계(칸 좌표 axis 0 = x, 1 = y)로 다각형 자르기(keepAbove면 경계 이상만)
        static List<MeshVertex> Clip(List<MeshVertex> poly, int axis, float edge, bool keepAbove, float hw, float hh)
        {
            float Coord(MeshVertex v) => axis == 0 ? v.P.X + hw : hh - v.P.Y;
            bool In(MeshVertex v) => keepAbove ? Coord(v) >= edge - 1e-5f : Coord(v) <= edge + 1e-5f;
            var result = new List<MeshVertex>(poly.Count + 2);
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Count];
                bool ia = In(a), ib = In(b);
                if (ia) result.Add(a);
                if (ia != ib)
                {
                    float ca = Coord(a), cb = Coord(b);
                    result.Add(MeshVertex.Lerp(a, b, Math.Abs(cb - ca) < 1e-9f ? 0 : (edge - ca) / (cb - ca)));
                }
            }
            return result;
        }

        var tris = indices.ToArray();
        indices.Clear();
        for (int t = 0; t < tris.Length; t += 3)
        {
            var (a, b, c) = (At(tris[t]), At(tris[t + 1]), At(tris[t + 2]));
            var (ax, ay) = Cell(a.P);
            var (bx, by) = Cell(b.P);
            var (cx, cy) = Cell(c.P);
            int x0 = (int)MathF.Floor(MathF.Min(ax, MathF.Min(bx, cx))), y0 = (int)MathF.Floor(MathF.Min(ay, MathF.Min(by, cy)));
            int x1 = Math.Max(x0, (int)MathF.Ceiling(MathF.Max(ax, MathF.Max(bx, cx))) - 1), y1 = Math.Max(y0, (int)MathF.Ceiling(MathF.Max(ay, MathF.Max(by, cy))) - 1);
            bool anyHole = false;
            for (int y = y0; y <= y1 && !anyHole; y++)
                for (int x = x0; x <= x1 && !anyHole; x++)
                    anyHole = HoleAt(x, y);
            if (!anyHole)
            {
                indices.AddRange([tris[t], tris[t + 1], tris[t + 2]]);
                continue;
            }
            // 뚫리지 않은 칸마다 그 칸 안에 드는 조각만 남긴다
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (HoleAt(x, y)) continue;
                    var poly = new List<MeshVertex> { a, b, c };
                    poly = Clip(poly, 0, x, true, hw, hh);
                    if (poly.Count >= 3) poly = Clip(poly, 0, x + 1, false, hw, hh);
                    if (poly.Count >= 3) poly = Clip(poly, 1, y, true, hw, hh);
                    if (poly.Count >= 3) poly = Clip(poly, 1, y + 1, false, hw, hh);
                    if (poly.Count < 3) continue;
                    int first = Add(poly[0]);
                    int prev = Add(poly[1]);
                    for (int k = 2; k < poly.Count; k++)
                    {
                        int next = Add(poly[k]);
                        indices.AddRange([first, prev, next]);
                        prev = next;
                    }
                }
        }

        // 벽: 뚫은 칸과 맞닿은 남은 칸 쪽에 그 칸의 도형 두께(앞뒤로 여러 토막이면 토막마다)만큼
        var linear = new Vector4(OkLab.ToLinear(Color.R), OkLab.ToLinear(Color.G), OkLab.ToLinear(Color.B), 1);
        Vector3 Mesh(float x, float y, float z) => new(x - hw, hh - y, hd - z);
        for (int y = Y; y < Y + Height; y++)
            for (int x = X; x < X + Width; x++)
            {
                if (!HoleAt(x, y)) continue;
                foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < X || ny < Y || nx >= X + Width || ny >= Y + Height || HoleAt(nx, ny)) continue;
                    // 맞닿은 변(칸 좌표)과 그 변 가운데에서 남은 칸 쪽으로 조금 들어간 자리의 도형 두께
                    var (e1, e2) = (dx, dy) switch
                    {
                        (-1, 0) => ((x, y), (x, y + 1)),
                        (1, 0) => ((x + 1, y), (x + 1, y + 1)),
                        (0, -1) => ((x, y), (x + 1, y)),
                        _ => ((x, y + 1), (x + 1, y + 1)),
                    };
                    double sxp = (e1.Item1 + e2.Item1) / 2.0 + dx * 0.01, syp = (e1.Item2 + e2.Item2) / 2.0 + dy * 0.01;
                    double u = (sxp - X) / Width * 2 - 1, v = 1 - (syp - Y) / Height * 2;
                    // 남은 칸 → 뚫은 칸 쪽(메시 y는 위가 +)
                    var normal = new Vector3(-dx, dy, 0);
                    var uv = new Vector2((float)((sxp - X) / Width), (float)((syp - Y) / Height));
                    const int steps = 64;
                    int start = -1;
                    for (int k = 0; k <= steps; k++)
                    {
                        // 앞(w = 1)에서 뒤(w = −1)로
                        bool inside = k < steps && Inside(u, v, 1 - (k + 0.5) * 2.0 / steps);
                        if (inside && start < 0) start = k;
                        else if (!inside && start >= 0)
                        {
                            float zf = Z + (float)start / steps * Thickness, zb = Z + (float)k / steps * Thickness;
                            var q = new[]
                            {
                                Mesh(e1.Item1, e1.Item2, zf), Mesh(e2.Item1, e2.Item2, zf), Mesh(e2.Item1, e2.Item2, zb), Mesh(e1.Item1, e1.Item2, zb),
                            };
                            int i0 = Add(new(q[0], normal, linear, uv)), i1 = Add(new(q[1], normal, linear, uv)), i2 = Add(new(q[2], normal, linear, uv)), i3 = Add(new(q[3], normal, linear, uv));
                            // 감는 방향을 법선 쪽 반시계로
                            if (Vector3.Dot(Vector3.Cross(q[1] - q[0], q[2] - q[0]), normal) < 0) indices.AddRange([i0, i2, i1, i0, i3, i2]);
                            else indices.AddRange([i0, i1, i2, i0, i2, i3]);
                            start = -1;
                        }
                    }
                }
            }
    }
}
