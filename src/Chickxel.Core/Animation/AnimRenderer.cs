using System.Numerics;
using System.Runtime.CompilerServices;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.Core.Animation;

/// <summary>
/// 장면 좌표 → 출력 픽셀: 장면 원점이 출력의 (<see cref="OriginX"/>, <see cref="OriginY"/>)에 오고, 그림 픽셀 하나가 출력 <see cref="Scale"/>픽셀.
/// </summary>
public readonly record struct AnimView(double Scale, double OriginX, double OriginY)
{
    /// <summary>장면 사각형 <paramref name="area"/>(그림 픽셀)이 <paramref name="scale"/>배로 0,0부터 들어가는 보기(내보내기).</summary>
    public static AnimView Of(System.Drawing.Rectangle area, double scale) => new(scale, -area.X * scale, -area.Y * scale);
}

/// <summary>
/// 화면에 비친 그림 한 장: 그림 픽셀 (u, v)에서 출력 (x, y)로 가는 원근 사상(호모그래피)과 그 역, 네 모서리(왼쪽 위부터 시계 방향), 깊이, 불투명도.
/// </summary>
public sealed class AnimQuad
{
    public required AnimObject Object { get; init; }
    public required PixelImage Image { get; init; }
    public required Vector2[] Corners { get; init; }
    /// <summary>그림 가운데의 장면 z(클수록 앞 — 나중에 그림).</summary>
    public required double Depth { get; init; }
    public required float Opacity { get; init; }
    /// <summary>출력 → 그림 픽셀(3×3, 행 우선).</summary>
    public required double[] Inverse { get; init; }

    /// <summary>출력 점의 그림 픽셀 자리(그림 밖이거나 뒤집혀 보이지 않으면 false).</summary>
    public bool ToImage(double x, double y, out double u, out double v)
    {
        var m = Inverse;
        double w = m[6] * x + m[7] * y + m[8];
        u = v = 0;
        if (Math.Abs(w) < 1e-12) return false;
        u = (m[0] * x + m[1] * y + m[2]) / w;
        v = (m[3] * x + m[4] * y + m[5]) / w;
        return u >= 0 && v >= 0 && u < Image.Width && v < Image.Height;
    }

    /// <summary>출력 점에 보이는 그림 픽셀(그림 밖이면 투명).</summary>
    public Color32 Sample(double x, double y)
        => ToImage(x, y, out double u, out double v) ? Image.Pixels[(int)v * Image.Width + (int)u] : Color32.Transparent;

    /// <summary>네 모서리를 감싸는 상자(출력 픽셀).</summary>
    public (double Left, double Top, double Right, double Bottom) Bounds
        => _bounds ??= (Corners.Min(c => c.X), Corners.Min(c => c.Y), Corners.Max(c => c.X), Corners.Max(c => c.Y));

    private (double Left, double Top, double Right, double Bottom)? _bounds;
}

/// <summary>
/// 애니메이션 장면 그리기(미리보기·내보내기가 같이 씀): 오브젝트마다 그림을 3D 평면으로 놓고(위치·회전·크기·부모) 원근(또는 정사영)으로 비춘 뒤,
/// 출력 픽셀마다 그림 픽셀을 거꾸로 찾아(가까운 픽셀 — 픽셀이 네모 그대로 돌고 움직임) 깊이 차례로 겹친다. 여러 번 나눠 찍으면(<c>supersample</c>) 가장자리가 부드럽다.
/// </summary>
public static class AnimRenderer
{
    /// <summary>
    /// 그릴 차례(뒤 → 앞)로 놓은 보이는 그림들. 카메라 뒤로 넘어가거나 옆으로 선(두께 없는) 그림은 뺀다.
    /// <paramref name="snap"/>이면 돌지 않은(축에 나란한) 그림의 왼쪽 위를 가장 가까운 그림 픽셀 칸에 맞춰 옮긴다(그림으로 만들 때 — 반 픽셀 자리에서 번지지 않게).
    /// </summary>
    public static List<AnimQuad> Layout(AnimScene scene, double frame, AnimView view, bool snap = false)
    {
        var list = new List<(AnimQuad Quad, int Order)>();
        var tree = scene.Tree();
        for (int i = 0; i < tree.Count; i++)
        {
            var o = tree[i].Object;
            if (o.Frames.Count == 0 || !scene.IsShown(o, frame)) continue;
            float opacity = scene.OpacityOf(o, frame);
            if (opacity <= 0) continue;
            // 돌린 3D 오브젝트는 모델을 돌려 다시 그린 그림을 돌리지 않은 평면에 (x, y)부터 놓는다
            var (image, x, y, turned) = o.DrawnAt(frame, scene.Fps);
            var world = scene.DrawMatrix(o, frame, turned);
            float x0 = x, y0 = y, x1 = x + image.Width, y1 = y + image.Height;
            Vector3[] local = [new(x0, y0, 0), new(x1, y0, 0), new(x1, y1, 0), new(x0, y1, 0)];
            var corners = new Vector2[4];
            bool ok = true;
            for (int c = 0; c < 4 && ok; c++)
                ok = Project(scene, view, Vector3.Transform(local[c], world), out corners[c]);
            if (ok && snap) SnapToPixels(corners, view);
            if (!ok || Homography(corners, image.Width, image.Height) is not { } forward || Invert(forward) is not { } inverse) continue;
            double depth = Vector3.Transform(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, 0), world).Z;
            list.Add((new AnimQuad { Object = o, Image = image, Corners = corners, Depth = depth, Opacity = opacity, Inverse = inverse }, i));
        }
        // 깊이가 같으면 계층 차례(위 → 아래 = 뒤 → 앞, 부모가 자식보다 뒤 — 유니티 계층 창과 같음)
        list = [.. list.OrderBy(q => q.Quad.Depth).ThenBy(q => q.Order)];
        // 묶음 효과: 안쪽 묶음부터(계층 뒤 → 앞) 자기와 자손 그림을 한 장으로 합쳐 효과를 입힌다
        for (int i = tree.Count - 1; i >= 0; i--)
        {
            var g = tree[i].Object;
            if (!LayerEffects.AnyEnabled(g.GroupEffects) || !scene.IsShown(g, frame)) continue;
            var subtree = scene.SubtreeIds(g);
            var members = list.Where(q => subtree.Contains(q.Quad.Object.Id)).ToList();
            if (members.Count == 0) continue;
            var (behind, front) = Grouped(scene, g, frame, view, members.Select(m => m.Quad).ToList(), snap);
            // 효과가 그림 밖에 더한 것(외곽선·그림자·빛)은 묶음 맨 뒤, 그림 위를 바꾼 것(색 입히기 등)은 맨 앞 — 그림 자체는 제 자리·회전 그대로(돌린 픽셀도 그대로 보임)
            if (front is not null) list.Insert(list.IndexOf(members[^1]) + 1, (front, i));
            if (behind is not null) list.Insert(list.IndexOf(members[0]), (behind, i));
        }
        return [.. list.Select(q => q.Quad)];
    }

    /// <summary>묶음 효과 결과를 다시 쓰려고 오브젝트마다 마지막으로 만든 것(같은 그림·자리·프레임이면 효과를 다시 돌리지 않음).</summary>
    private static readonly ConditionalWeakTable<AnimObject, Tuple<int, AnimQuad?, AnimQuad?>> GroupCache = new();

    /// <summary>
    /// 묶음 <paramref name="g"/>의 그림들(<paramref name="members"/> — 그릴 차례)을 그 오브젝트의 그림 픽셀 칸(돌리고 키운 묶음 평면 — 문서에서처럼 효과가 그림 픽셀
    /// 단위로 입혀지고 묶음과 함께 돎)에 합쳐 그린 한 장에 묶음 효과를 입히고, 효과가 바꾼 칸만 남긴 두 장: 빈 칸에 더한 것(뒤 — 외곽선·그림자 등)과 그림 칸을 바꾼 것(앞 — 색 입히기 등).
    /// 바뀌지 않은 그림은 각 오브젝트 그림이 제 자리에서 그대로 보인다. 효과 피벗은 그 오브젝트 피벗이 비친 자리, 효과 프레임은 그 오브젝트(그림이 없으면 첫 자손)의 지금 그림 프레임.
    /// </summary>
    private static (AnimQuad? Behind, AnimQuad? Front) Grouped(AnimScene scene, AnimObject g, double frame, AnimView view, List<AnimQuad> members, bool snap)
    {
        // 묶음 오브젝트의 그림 픽셀 평면(돌리고 키운 그대로) ↔ 출력: 그 평면의 그림 픽셀 칸에서 효과를 계산해 묶음과 함께 돈다(문서의 픽셀 원본에 입히듯)
        const float S = 1024;
        var world = scene.WorldMatrix(g, frame);
        var plane = new Vector2[4];
        Vector3[] square = [new(0, 0, 0), new(S, 0, 0), new(S, S, 0), new(0, S, 0)];
        for (int c = 0; c < 4; c++)
            if (!Project(scene, view, Vector3.Transform(square[c], world), out plane[c])) return (null, null);
        // 그림으로 만들 때는 그림들처럼 돌지 않은 평면을 그림 픽셀 칸에 맞춤(그림과 효과 칸이 어긋나지 않게)
        if (snap) SnapToPixels(plane, view);
        if (Homography(plane, (int)S, (int)S) is not { } toScreen || Invert(toScreen) is not { } toLocal) return (null, null);
        static Vector2 Map(double[] m, double x, double y)
        {
            double w = m[6] * x + m[7] * y + m[8];
            return new Vector2((float)((m[0] * x + m[1] * y + m[2]) / w), (float)((m[3] * x + m[4] * y + m[5]) / w));
        }
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        foreach (var q in members)
            foreach (var corner in q.Corners)
            {
                var l = Map(toLocal, corner.X, corner.Y);
                left = Math.Min(left, l.X);
                top = Math.Min(top, l.Y);
                right = Math.Max(right, l.X);
                bottom = Math.Max(bottom, l.Y);
            }
        if (!double.IsFinite(left) || !double.IsFinite(bottom)) return (null, null);
        int x0 = (int)Math.Floor(left + 1e-3), y0 = (int)Math.Floor(top + 1e-3);
        int x1 = (int)Math.Ceiling(right - 1e-3), y1 = (int)Math.Ceiling(bottom - 1e-3);
        int w = Math.Max(1, x1 - x0), h = Math.Max(1, y1 - y0);
        if ((long)w * h > (long)PixelImage.MaxSize * PixelImage.MaxSize) return (null, null);
        var timed = g.Frames.Count > 0 ? g : scene.Tree().Select(n => n.Object).FirstOrDefault(o => o.Frames.Count > 0 && scene.SubtreeIds(g).Contains(o.Id));
        int fi = timed?.FrameIndex(frame, scene.Fps) ?? 0, fc = Math.Max(1, timed?.Frames.Count ?? 1);
        System.Drawing.PointF? pivot = new System.Drawing.PointF(g.PivotX - x0, g.PivotY - y0);
        var key = new HashCode();
        key.Add(x0); key.Add(y0); key.Add(w); key.Add(h); key.Add(fi); key.Add(pivot);
        foreach (var e in g.GroupEffects) key.Add(e);
        foreach (var v in toScreen) key.Add(v);
        foreach (var q in members)
        {
            key.Add(RuntimeHelpers.GetHashCode(q.Image));
            foreach (var c in q.Corners) key.Add(c);
            key.Add(q.Opacity);
        }
        int hash = key.ToHashCode();
        lock (GroupCache)
            if (GroupCache.TryGetValue(g, out var hit) && hit.Item1 == hash) return (hit.Item2, hit.Item3);

        var image = new PixelImage(w, h);
        foreach (var q in members) _ = q.Bounds;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var o = Map(toScreen, x0 + x + 0.5, y0 + y + 0.5);
                var c = Color32.Transparent;
                foreach (var q in members) c = Blend(c, q, o.X, o.Y);
                image.Pixels[y * w + x] = c;
            }
        var (result, ex, ey) = LayerEffects.Render(image, LayerEffects.At(g.GroupEffects, fi, fc, pivot));
        // 효과가 바꾼 칸만: 원래 빈 칸이면 뒤, 그림 칸이면 앞
        var behind = new PixelImage(result.Width, result.Height);
        var front = new PixelImage(result.Width, result.Height);
        bool anyBehind = false, anyFront = false;
        for (int y = 0; y < result.Height; y++)
            for (int x = 0; x < result.Width; x++)
            {
                int sx = x + ex, sy = y + ey;
                var src = sx >= 0 && sy >= 0 && sx < w && sy < h ? image.Pixels[sy * w + sx] : Color32.Transparent;
                var c = result.Pixels[y * result.Width + x];
                if (c == src) continue;
                if (src.A == 0)
                {
                    behind.Pixels[y * result.Width + x] = c;
                    anyBehind = true;
                }
                else
                {
                    front.Pixels[y * result.Width + x] = c.A == 0 ? Color32.Transparent : c;
                    anyFront = true;
                }
            }
        AnimQuad? Quad(PixelImage layer)
        {
            double lx = x0 + ex, ly = y0 + ey;
            Vector2[] corners = [Map(toScreen, lx, ly), Map(toScreen, lx + layer.Width, ly), Map(toScreen, lx + layer.Width, ly + layer.Height), Map(toScreen, lx, ly + layer.Height)];
            if (Homography(corners, layer.Width, layer.Height) is not { } forward || Invert(forward) is not { } inverse) return null;
            return new AnimQuad { Object = g, Image = layer, Corners = corners, Depth = members.Min(q => q.Depth), Opacity = 1, Inverse = inverse };
        }
        var made = (anyBehind ? Quad(behind) : null, anyFront ? Quad(front) : null);
        lock (GroupCache) GroupCache.AddOrUpdate(g, Tuple.Create(hash, made.Item1, made.Item2));
        return made;
    }

    /// <summary>
    /// 모서리 넷이 축에 나란한 네모면(돌지 않음 — 뒤집힘·90° 돌림은 괜찮음) 왼쪽 위가 그림 픽셀 칸(출력 <see cref="AnimView.Scale"/>픽셀 간격)에 오게 함께 옮긴다.
    /// </summary>
    private static void SnapToPixels(Vector2[] corners, AnimView view)
    {
        const float Eps = 1e-3f;
        float left = corners.Min(c => c.X), top = corners.Min(c => c.Y), right = corners.Max(c => c.X), bottom = corners.Max(c => c.Y);
        foreach (var c in corners)
            if ((MathF.Abs(c.X - left) > Eps && MathF.Abs(c.X - right) > Eps) || (MathF.Abs(c.Y - top) > Eps && MathF.Abs(c.Y - bottom) > Eps)) return;
        double Snapped(double v, double origin) => origin + Math.Round((v - origin) / view.Scale) * view.Scale;
        var delta = new Vector2((float)(Snapped(left, view.OriginX) - left), (float)(Snapped(top, view.OriginY) - top));
        for (int i = 0; i < corners.Length; i++) corners[i] += delta;
    }

    /// <summary>
    /// 모든 프레임에서 보이는 그림이 닿는 장면 사각형(그림 픽셀, 정수로 넓힘 — 캔버스가 없으니 그림으로 만들 때 이 크기로). 보이는 그림이 없으면 null.
    /// <paramref name="snap"/>은 <see cref="Layout"/>과 같음(그림으로 만들 때와 같은 자리로 잼).
    /// </summary>
    public static System.Drawing.Rectangle? ContentBounds(AnimScene scene, bool snap = false)
    {
        double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
        var view = new AnimView(1, 0, 0);
        for (int f = 0; f < Math.Max(1, scene.Length); f++)
            foreach (var quad in Layout(scene, f, view, snap))
                foreach (var c in quad.Corners)
                {
                    left = Math.Min(left, c.X);
                    top = Math.Min(top, c.Y);
                    right = Math.Max(right, c.X);
                    bottom = Math.Max(bottom, c.Y);
                }
        if (left > right) return null;
        int x = (int)Math.Floor(left + 1e-4), y = (int)Math.Floor(top + 1e-4);
        return new System.Drawing.Rectangle(x, y, Math.Max(1, (int)Math.Ceiling(right - 1e-4) - x), Math.Max(1, (int)Math.Ceiling(bottom - 1e-4) - y));
    }

    /// <summary>장면 점을 출력 점으로(원근이면 카메라 뒤로 넘어간 점은 false).</summary>
    public static bool Project(AnimScene scene, AnimView view, Vector3 p, out Vector2 screen)
    {
        double s = 1;
        if (scene.Perspective)
        {
            double d = scene.CameraDistance - p.Z;
            if (d < 1)
            {
                screen = default;
                return false;
            }
            s = scene.CameraDistance / d;
        }
        screen = new Vector2((float)(view.OriginX + p.X * s * view.Scale), (float)(view.OriginY + p.Y * s * view.Scale));
        return true;
    }

    /// <summary>
    /// 장면을 <paramref name="target"/>에 그린다(배경색을 먼저 채움). <paramref name="supersample"/>이 2 이상이면 한 픽셀을 그만큼 나눠 찍어 평균(가장자리가 부드러움).
    /// <paramref name="snap"/>은 <see cref="Layout"/>과 같음.
    /// </summary>
    public static void Render(AnimScene scene, double frame, PixelImage target, AnimView view, int supersample = 1, bool snap = false)
    {
        supersample = Math.Clamp(supersample, 1, 4);
        target.Clear(scene.Background);
        var quads = Layout(scene, frame, view, snap);
        if (quads.Count == 0) return;
        // 감싸는 상자는 여러 스레드가 읽기 전에 한 번 계산해 둔다
        foreach (var q in quads) _ = q.Bounds;
        int w = target.Width, h = target.Height;
        Parallel.For(0, h, y =>
        {
            Span<float> acc = stackalloc float[4];
            for (int x = 0; x < w; x++)
            {
                if (supersample == 1)
                {
                    var c = target.Pixels[y * w + x];
                    foreach (var q in quads) c = Blend(c, q, x + 0.5, y + 0.5);
                    target.Pixels[y * w + x] = c;
                    continue;
                }
                // 나눠 찍은 색을 미리 곱한 알파로 평균
                acc.Clear();
                var bg = target.Pixels[y * w + x];
                for (int sy = 0; sy < supersample; sy++)
                    for (int sx = 0; sx < supersample; sx++)
                    {
                        var c = bg;
                        double px = x + (sx + 0.5) / supersample, py = y + (sy + 0.5) / supersample;
                        foreach (var q in quads) c = Blend(c, q, px, py);
                        float a = c.A / 255f;
                        acc[0] += c.R * a;
                        acc[1] += c.G * a;
                        acc[2] += c.B * a;
                        acc[3] += a;
                    }
                float n = supersample * supersample, alpha = acc[3] / n;
                target.Pixels[y * w + x] = alpha <= 0 ? Color32.Transparent : new Color32(
                    (byte)Math.Clamp(MathF.Round(acc[0] / acc[3]), 0, 255), (byte)Math.Clamp(MathF.Round(acc[1] / acc[3]), 0, 255),
                    (byte)Math.Clamp(MathF.Round(acc[2] / acc[3]), 0, 255), (byte)Math.Clamp(MathF.Round(alpha * 255), 0, 255));
            }
        });
    }

    private static Color32 Blend(Color32 under, AnimQuad q, double x, double y)
    {
        var (left, top, right, bottom) = q.Bounds;
        if (x < left || x > right || y < top || y > bottom) return under;
        var c = q.Sample(x, y);
        if (c.A == 0) return under;
        if (q.Opacity < 1) c = c.WithAlpha((byte)Math.Round(c.A * q.Opacity));
        return Color32.BlendOver(under, c);
    }

    /// <summary>출력 점에서 맨 앞에 보이는(투명하지 않은 픽셀이 있는) 오브젝트(없으면 null).</summary>
    public static AnimObject? HitTest(IReadOnlyList<AnimQuad> quads, double x, double y)
    {
        for (int i = quads.Count - 1; i >= 0; i--)
            if (quads[i].Sample(x, y).A > 0) return quads[i].Object;
        return null;
    }

    /// <summary>
    /// 그림 픽셀 (u, v) ∈ [0, w] × [0, h]를 네 모서리(왼쪽 위·오른쪽 위·오른쪽 아래·왼쪽 아래)로 보내는 원근 사상(3×3, 행 우선). 모서리가 한 줄에 서면 null.
    /// </summary>
    public static double[]? Homography(Vector2[] q, int w, int h)
    {
        double x0 = q[0].X, y0 = q[0].Y, x1 = q[1].X, y1 = q[1].Y, x2 = q[2].X, y2 = q[2].Y, x3 = q[3].X, y3 = q[3].Y;
        double sx = x0 - x1 + x2 - x3, sy = y0 - y1 + y2 - y3;
        double a, b, c = x0, d, e, f = y0, g, hh;
        if (Math.Abs(sx) < 1e-9 && Math.Abs(sy) < 1e-9)
        {
            a = x1 - x0;
            b = x3 - x0;
            d = y1 - y0;
            e = y3 - y0;
            g = hh = 0;
        }
        else
        {
            double dx1 = x1 - x2, dx2 = x3 - x2, dy1 = y1 - y2, dy2 = y3 - y2;
            double det = dx1 * dy2 - dx2 * dy1;
            if (Math.Abs(det) < 1e-12) return null;
            g = (sx * dy2 - dx2 * sy) / det;
            hh = (dx1 * sy - sx * dy1) / det;
            a = x1 - x0 + g * x1;
            b = x3 - x0 + hh * x3;
            d = y1 - y0 + g * y1;
            e = y3 - y0 + hh * y3;
        }
        // 단위 네모 → 모서리, 그 앞에 그림 픽셀 → 단위 네모(1/w, 1/h)
        return [a / w, b / h, c, d / w, e / h, f, g / w, hh / h, 1];
    }

    /// <summary>3×3 역행렬(행 우선, 거의 특이하면 null).</summary>
    public static double[]? Invert(double[] m)
    {
        double a = m[0], b = m[1], c = m[2], d = m[3], e = m[4], f = m[5], g = m[6], h = m[7], i = m[8];
        double A = e * i - f * h, B = -(d * i - f * g), C = d * h - e * g;
        double det = a * A + b * B + c * C;
        if (Math.Abs(det) < 1e-12) return null;
        double k = 1 / det;
        return
        [
            A * k, -(b * i - c * h) * k, (b * f - c * e) * k,
            B * k, (a * i - c * g) * k, -(a * f - c * d) * k,
            C * k, -(a * h - b * g) * k, (a * e - b * d) * k,
        ];
    }
}
