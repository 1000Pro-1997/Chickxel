using System.Numerics;
using Chickxel.Core.Model;

namespace Chickxel.Core.Rig;

/// <summary>
/// 그림을 부위마다 따로 떼어 낸 조각(가려져 안 보이던 곳까지 채움)으로 만든다. 그대로 겹쳐 그리면 원본과 픽셀까지 같다 — 지어낸 픽셀은 늘 앞 부위 아래에 깔린다.
/// <list type="bullet">
/// <item>몸통: 다리에 가려진 곳(<see cref="SpriteRig.BodyUnder"/>)을 둘레 몸 색으로 채우고(가로로 가까운 색이 먼저 — 등은 등 색, 배는 배 색), 새로 드러나는 배·가슴 아래 가장자리에는 그림의 외곽선 색을 잇는다.</item>
/// <item>보이는 먼 다리: 몸통·가까운 다리에 가린 윗부분을 그 다리 색으로 이어 채운다.</item>
/// <item>안 보이는 먼 다리: 가까운 다리를 베끼고 구별되게 명암을 준다.</item>
/// </list>
/// </summary>
internal static class RigLayers
{
    public static Dictionary<RigPart, PixelImage> Build(PixelImage image, SpriteRig rig, float farShade)
    {
        int n = image.Pixels.Length;
        var outline = OutlineColor(image);
        var result = new Dictionary<RigPart, PixelImage>();
        foreach (var part in SpriteRig.DrawOrder)
        {
            var layer = new PixelImage(image.Width, image.Height);
            for (int i = 0; i < n; i++)
                if (rig.Parts[i] == part) layer.Pixels[i] = image.Pixels[i];
            result[part] = layer;
        }
        CompleteBody(image, rig, result[RigPart.Body], outline);
        // 꼬리 밑동은 몸통 뒤로 조금 이어, 흔들려도 몸에서 떨어지지 않게
        if (rig.Chain(RigPart.Tail) is { } tail && rig.IsDrawn(RigPart.Tail)) CompleteLeg(image, rig, tail, result[RigPart.Tail], outline);
        foreach (var (far, near) in new[] { (RigPart.FarHind, RigPart.NearHind), (RigPart.FarFore, RigPart.NearFore) })
        {
            if (rig.Chain(far) is not { } chain) continue;
            if (rig.IsDrawn(far)) CompleteLeg(image, rig, chain, result[far], outline);
            else result[far] = Shade(result[near], image, farShade);
        }
        return result;
    }

    /// <summary>가까운 다리의 밑동: 몸통에 가려진 윗부분까지 채운 다리. 몸통 바로 뒤에 깔아, 다리가 흔들려 배에서 떨어져도 사이가 비지 않는다.</summary>
    public static PixelImage Stump(PixelImage image, SpriteRig rig, RigChain chain, PixelImage leg)
    {
        var result = leg.Clone();
        CompleteLeg(image, rig, chain, result, OutlineColor(image));
        // 반투명 픽셀은 두 번 겹치면 진해지므로 밑동에서 뺀다
        for (int i = 0; i < result.Pixels.Length; i++)
            if (result.Pixels[i].A < 255) result.Pixels[i] = default;
        return result;
    }

    /// <summary>
    /// 두 발 캐릭터의 온전한 다리: 옷과 손에 가려진 허벅지까지 채우고, 다리에 몇 점 섞인 옷 색은 다리 색으로 바꾼다. 허벅지를 높이 들어 옷 밖으로 나올 때 쓴다(쉬는 자세에는 쓰지 않으므로 원본과 달라도 됨).
    /// 그림에 없는 먼 다리는 가까운 다리로 만들어 명암을 준다.
    /// </summary>
    public static PixelImage Whole(PixelImage image, SpriteRig rig, RigPart part, float farShade)
    {
        bool copied = !rig.IsDrawn(part) && part == RigPart.FarHind;
        var chain = rig.Chain(copied ? RigPart.NearHind : part)!;
        var leg = new PixelImage(image.Width, image.Height);
        for (int i = 0; i < leg.Pixels.Length; i++)
            if (rig.Parts[i] == chain.Part) leg.Pixels[i] = image.Pixels[i];
        var outline = OutlineColor(image);
        CompleteLeg(image, rig, chain, leg, outline, whole: true);
        // 채운 허벅지에도 정강이처럼 외곽선을 둘러, 무릎에서 굵기와 선이 어긋나지 않게
        if (outline is { } line)
        {
            var filled = leg.Clone();
            for (int y = 0; y < leg.Height; y++)
                for (int x = 0; x < leg.Width; x++)
                    if (filled.Get(x, y).A > 0 && rig.Parts[y * leg.Width + x] != chain.Part && (filled.Get(x - 1, y).A == 0 || filled.Get(x + 1, y).A == 0 || filled.Get(x, y - 1).A == 0)) leg.Set(x, y, line);
        }
        return copied ? Shade(leg, image, farShade) : leg;
    }

    /// <summary>그 부위보다 앞에 겹쳐 그려지는 부위인지(그 밑에는 지어낸 픽셀을 깔아도 쉬는 자세가 그대로임).</summary>
    private static bool Covers(RigPart front, RigPart part) => front == RigPart.Body || part is RigPart.FarHind or RigPart.FarFore && front is RigPart.NearHind or RigPart.NearFore;

    private static void CompleteBody(PixelImage image, SpriteRig rig, PixelImage body, Color32? outline)
    {
        int w = image.Width, h = image.Height, n = w * h;
        var source = new bool[n];
        var hidden = new bool[n];
        // 몸 일부에만 있고 다리에는 없는 색(흰 배·줄무늬)은 가려진 곳으로 번지지 않게 뺀다
        var counts = new Dictionary<Color32, int>();
        var legs = new HashSet<Color32>();
        int bodies = 0;
        for (int i = 0; i < n; i++)
        {
            if (rig.Parts[i] == RigPart.Body && image.Pixels[i].A > 0) { bodies++; counts[image.Pixels[i]] = counts.GetValueOrDefault(image.Pixels[i]) + 1; }
            else if (rig.Parts[i] is not (RigPart.None or RigPart.Tail)) legs.Add(image.Pixels[i]);
        }
        bool Pattern(Color32 c) => !legs.Contains(c) && counts[c] < 0.25f * bodies;
        for (int i = 0; i < n; i++)
        {
            source[i] = rig.Parts[i] == RigPart.Body && image.Pixels[i].A > 0 && image.Pixels[i] != outline && !Pattern(image.Pixels[i]);
            // 반투명한 곳은 밑이 비치므로 지어내지 않는다
            hidden[i] = rig.BodyUnder[i] && rig.Parts[i] is (RigPart.NearHind or RigPart.NearFore) && image.Pixels[i].A == 255;
        }
        if (!source.Contains(true))
            for (int i = 0; i < n; i++) source[i] = rig.Parts[i] == RigPart.Body && image.Pixels[i].A > 0;
        var nearest = Nearest(w, h, source, 2);
        bool Solid(int x, int y) => (uint)x < (uint)w && (uint)y < (uint)h && (hidden[y * w + x] || rig.Parts[y * w + x] == RigPart.Body);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (!hidden[i]) continue;
                bool edge = !Solid(x, y + 1) || !Solid(x - 1, y) || !Solid(x + 1, y) || !Solid(x, y - 1);
                // 원래도 그림의 가장자리였던 자리(엉덩이 뒤 등)는 원래 색
                bool silhouette = image.Get(x - 1, y).A == 0 || image.Get(x + 1, y).A == 0 || image.Get(x, y - 1).A == 0;
                body.Pixels[i] = edge && silhouette ? image.Pixels[i]
                    : edge && outline is { } line ? line
                    : nearest[i] >= 0 ? image.Pixels[nearest[i]] : image.Pixels[i];
            }
    }

    private static void CompleteLeg(PixelImage image, SpriteRig rig, RigChain chain, PixelImage leg, Color32? outline, bool whole = false)
    {
        int w = image.Width, h = image.Height;
        var source = new bool[w * h];
        // 몸에도 있고 다리에는 드문 색 = 옷 자락이 다리에 몇 점 섞인 것
        var strange = new HashSet<Color32>();
        if (whole)
        {
            var own = Enumerable.Range(0, source.Length).Where(i => rig.Parts[i] == chain.Part && image.Pixels[i].A > 0).Select(i => image.Pixels[i]).ToList();
            var body = Enumerable.Range(0, source.Length).Where(i => rig.Parts[i] is RigPart.Body or RigPart.NearFore).Select(i => image.Pixels[i]).ToHashSet();
            strange = [.. own.GroupBy(c => c).Where(g => g.Key != outline && g.Count() < 0.1f * own.Count && body.Contains(g.Key)).Select(g => g.Key)];
        }
        int count = 0;
        float reach = 0;
        for (int i = 0; i < source.Length; i++)
        {
            if (rig.Parts[i] != chain.Part || image.Pixels[i].A == 0) continue;
            count++;
            source[i] = image.Pixels[i] != outline && !strange.Contains(image.Pixels[i]);
            reach += Along(chain.Joints, new Vector2(i % w + 0.5f, i / w + 0.5f));
        }
        if (count == 0) return;
        if (!source.Contains(true))
            for (int i = 0; i < source.Length; i++) source[i] = rig.Parts[i] == chain.Part;
        // 사슬에서 픽셀까지 거리의 평균 × 2 = 다리 두께의 절반쯤
        float radius = MathF.Max(0.75f, 2 * reach / count);
        var nearest = Nearest(w, h, source, 1);
        if (strange.Count > 0)
            for (int i = 0; i < source.Length; i++)
                if (rig.Parts[i] == chain.Part && strange.Contains(image.Pixels[i]) && nearest[i] >= 0) leg.Pixels[i] = image.Pixels[nearest[i]];
        // 지어내는 것은 사슬 위쪽 60%까지(꼬리는 밑동 쪽) — 발 둘레에 없던 발가락이 생기지 않게. 좌우로 갈라져 보이는 줄의 사이는 어디든 채운다
        float hip = chain.Joints[0].Y, limit = chain.Part == RigPart.Tail ? float.MaxValue : hip + 0.6f * (chain.Joints[^1].Y - hip);
        RigPart? partner = chain.Part switch { RigPart.FarHind => RigPart.NearHind, RigPart.FarFore when rig.Kind == RigKind.Quadruped => RigPart.NearFore, _ => null };
        for (int y = 0; y < h; y++)
        {
            // 앞다리에 가려 좌우로 갈라져 보이는 줄은 그 사이도 이 다리
            int from = w, to = -1;
            for (int x = 0; x < w; x++)
                if (rig.Parts[y * w + x] == chain.Part) (from, to) = (Math.Min(from, x), x);
            // 가까운 다리에 반쯤 가린 줄: 같은 줄의 가까운 다리 굵기만큼 그 뒤로 이어져 있다고 본다
            if (to >= 0 && partner is { } front)
            {
                int first = w, last = -1;
                for (int x = 0; x < w; x++)
                    if (rig.Parts[y * w + x] == front) (first, last) = (Math.Min(first, x), x);
                int more = last - first - (to - from), side = from > 0 && rig.Parts[y * w + from - 1] == front ? -1 : to + 1 < w && rig.Parts[y * w + to + 1] == front ? 1 : 0;
                int edge = side < 0 ? from : to;
                for (int j = 1; side != 0 && j <= more; j++)
                {
                    int i = y * w + edge + side * j;
                    if (edge + side * j < 0 || edge + side * j >= w || rig.Parts[i] != front || image.Pixels[i].A < 255 || nearest[i] < 0) break;
                    leg.Pixels[i] = j == more && outline is { } line ? line : image.Pixels[nearest[i]];
                }
            }
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (!Covers(rig.Parts[i], chain.Part) && !(whole && rig.Parts[i] is RigPart.NearFore or RigPart.FarFore) || image.Pixels[i].A < 255 || nearest[i] < 0) continue;
                if (x > from && x < to || y + 0.5f <= limit && Along(chain.Joints, new Vector2(x + 0.5f, y + 0.5f)) <= radius) leg.Pixels[i] = image.Pixels[nearest[i]];
            }
        }
    }

    /// <summary>이어진 선까지의 거리.</summary>
    internal static float Along(IReadOnlyList<Vector2> line, Vector2 p)
    {
        float min = float.MaxValue;
        for (int i = 0; i + 1 < line.Count; i++)
        {
            var d = line[i + 1] - line[i];
            float t = d.LengthSquared() > 1e-9f ? Math.Clamp(Vector2.Dot(p - line[i], d) / d.LengthSquared(), 0, 1) : 0;
            min = MathF.Min(min, Vector2.Distance(p, line[i] + d * t));
        }
        return min;
    }

    /// <summary>픽셀마다 가장 가까운 <paramref name="source"/> 픽셀 번호(없으면 −1). 세로 거리는 <paramref name="vertical"/>배로 친다.</summary>
    internal static int[] Nearest(int w, int h, bool[] source, float vertical)
    {
        var nearest = new int[w * h];
        var cost = new float[w * h];
        for (int i = 0; i < nearest.Length; i++) (nearest[i], cost[i]) = source[i] ? (i, 0f) : (-1, float.MaxValue);
        void Try(int i, int x, int y, int nx, int ny)
        {
            if ((uint)nx >= (uint)w || (uint)ny >= (uint)h || nearest[ny * w + nx] is not (>= 0 and var s)) return;
            float dx = s % w - x, dy = (s / w - y) * vertical, c = dx * dx + dy * dy;
            if (c < cost[i]) (nearest[i], cost[i]) = (s, c);
        }
        // 거리 번짐(두 방향 훑기 두 번)
        for (int pass = 0; pass < 2; pass++)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++) { Try(y * w + x, x, y, x - 1, y); Try(y * w + x, x, y, x, y - 1); Try(y * w + x, x, y, x - 1, y - 1); Try(y * w + x, x, y, x + 1, y - 1); }
                for (int x = w - 1; x >= 0; x--) Try(y * w + x, x, y, x + 1, y);
            }
            for (int y = h - 1; y >= 0; y--)
            {
                for (int x = w - 1; x >= 0; x--) { Try(y * w + x, x, y, x + 1, y); Try(y * w + x, x, y, x, y + 1); Try(y * w + x, x, y, x + 1, y + 1); Try(y * w + x, x, y, x - 1, y + 1); }
                for (int x = 0; x < w; x++) Try(y * w + x, x, y, x - 1, y);
            }
        }
        return nearest;
    }

    private static float Light(Color32 c) => 0.299f * c.R + 0.587f * c.G + 0.114f * c.B;

    /// <summary>그림을 두른 외곽선 색: 가장자리 픽셀의 절반 넘게가 같은 색이고 그 색이 안쪽보다 뚜렷이 어두울 때(외곽선 없는 그림이면 null).</summary>
    internal static Color32? OutlineColor(PixelImage image)
    {
        var edge = new Dictionary<Color32, int>();
        int edges = 0, inside = 0;
        double light = 0;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
            {
                var c = image.Get(x, y);
                if (c.A == 0) continue;
                if (image.Get(x - 1, y).A == 0 || image.Get(x + 1, y).A == 0 || image.Get(x, y - 1).A == 0 || image.Get(x, y + 1).A == 0)
                {
                    edges++;
                    edge[c] = edge.GetValueOrDefault(c) + 1;
                }
                else
                {
                    inside++;
                    light += Light(c);
                }
            }
        if (edges == 0 || inside == 0) return null;
        var (color, count) = edge.MaxBy(p => p.Value);
        return count * 2 > edges && Light(color) < light / inside - 20 ? color : null;
    }

    /// <summary>먼 다리 명암: 어둡게(아주 어두운 색은 조금 밝게 — 검은 동물의 다리가 한 덩어리로 보이지 않게). 그림에 비슷한 색이 있으면 그 색을 쓴다.</summary>
    private static PixelImage Shade(PixelImage leg, PixelImage image, float amount)
    {
        var result = leg.Clone();
        if (amount <= 0) return result;
        var palette = image.Pixels.Where(c => c.A == 255).Distinct().Take(4096).ToArray();
        var map = new Dictionary<Color32, Color32>();
        for (int i = 0; i < result.Pixels.Length; i++)
        {
            var c = result.Pixels[i];
            if (c.A == 0) continue;
            if (!map.TryGetValue(c, out var shaded)) map[c] = shaded = Shaded(c);
            result.Pixels[i] = shaded;
        }
        return result;

        Color32 Shaded(Color32 c)
        {
            float light = Light(c), k = 1 - amount;
            var wanted = light < 40
                ? new Color32((byte)Math.Min(255, c.R + 70 * amount), (byte)Math.Min(255, c.G + 70 * amount), (byte)Math.Min(255, c.B + 85 * amount), c.A)
                : new Color32((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * (k + amount * 0.15f)), c.A);
            float change = Gap(c, wanted);
            var best = palette.Where(p => p != c && Light(p) < light == Light(wanted) < light).OrderBy(p => Gap(p, wanted)).FirstOrDefault();
            return best.A > 0 && Gap(best, wanted) < change * 0.6f ? best.WithAlpha(c.A) : wanted;
        }

        static float Gap(Color32 a, Color32 b) => new Vector3(a.R - b.R, a.G - b.G, a.B - b.B).Length();
    }
}
