using System.Numerics;
using Chickxel.Core.Model;

namespace Chickxel.Core.Rig;

/// <summary>
/// 옆모습 그림에서 뼈대의 처음 값을 찾는다: 실루엣의 배 아래 빈틈으로 배 높이를, 땅에 닿는 자락으로 다리를, 몸에서 가늘게 뻗은 것으로 꼬리를 찾고 관절을 다리 가운데 선에 놓는다.
/// 어디까지나 처음 값 — 사용자가 관절과 부위를 고칠 수 있다.
/// </summary>
public static class RigAutoFit
{
    /// <summary>다리를 가진 그림인지 모르겠으면(너무 작거나 다리 자락을 못 찾음) null.</summary>
    public static SpriteRig? Fit(PixelImage image, RigKind kind, bool facesLeft)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (facesLeft) return Fit(SpriteRig.Mirror(image), kind, false)?.Mirror();
        var s = Silhouette.Of(image);
        if (s is null || s.Box.Width < 5 || s.Box.Height < 6) return null;
        return kind == RigKind.Quadruped ? Quadruped(image, s) : Biped(image, s);
    }

    /// <summary>네발 동물로 볼지 두 발로 볼지: 가로로 긴 그림에서 다리들 한가운데에 배까지 올라가는 빈틈이 있으면 네발(몸에 바짝 붙은 짧은 두 발은 아님).</summary>
    public static RigKind GuessKind(PixelImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (Silhouette.Of(image) is not { } s) return RigKind.Biped;
        return Belly(s) is { } b && b.Right - b.Left + 1 >= 0.05f * s.Box.Width && s.Box.Bottom - 1 - b.Y >= 0.2f * s.Box.Height && s.Box.Width >= 0.85f * s.Box.Height
            ? RigKind.Quadruped : RigKind.Biped;
    }

    /// <summary>왼쪽을 보는지: 네발은 머리(몸 위·앞으로 솟은 덩어리)가 있는 쪽, 두 발은 발끝이 나온 쪽. 알 수 없으면 오른쪽.</summary>
    public static bool GuessFacesLeft(PixelImage image, RigKind kind)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (Silhouette.Of(image) is not { } s) return false;
        if (kind == RigKind.Quadruped && Belly(s) is { } belly)
        {
            // 배 위 몸을 깎아 가는 것(꼬리)을 지운 뒤, 다리 바깥으로 남은 덩어리가 큰 쪽이 머리
            int radius = ThinRadius(Thickness(s, (belly.Left + belly.Right) / 2, belly.Y));
            var thick = s.Opened(radius, belly.Y);
            long left = 0, right = 0;
            for (int y = s.Box.Top; y <= belly.Y; y++)
                for (int x = s.Box.Left; x < s.Box.Right; x++)
                {
                    if (!thick[y * s.W + x]) continue;
                    if (x < belly.Left) left += belly.Left - x;
                    else if (x > belly.Right) right += x - belly.Right;
                }
            return left > right;
        }
        // 발끝: 발마다 그 위 정강이(가장 가는 줄)보다 어느 쪽으로 나왔는지 — 옆에 든 물건은 발에 이어지지 않아 끼어들지 않는다
        int sole = s.Box.Bottom - Math.Max(1, s.Box.Height / 12), shin = Math.Max(s.Box.Top, sole - Math.Max(1, s.Box.Height / 5));
        double lean = 0;
        int feet = 0;
        foreach (var (from, to) in Runs(s, x => Enumerable.Range(sole, s.Box.Bottom - sole).Any(y => s.On(x, y))))
        {
            (int Length, double Middle) thin = (int.MaxValue, 0);
            for (int y = sole - 1; y >= shin; y--)
            {
                // 두 신발이 맞닿아 한 덩어리면 정강이도 둘 — 함께, 발과 똑같이 양 끝의 가운데로 잰다
                var above = Runs(s, x => s.On(x, y)).Where(r => r.To >= from && r.From <= to).ToList();
                int length = above.Sum(r => r.To - r.From + 1);
                if (length > 0 && length < thin.Length) thin = (length, (above[0].From + above[^1].To) / 2.0);
            }
            if (thin.Length == int.MaxValue) continue;
            lean += (from + to) / 2.0 - thin.Middle;
            feet++;
        }
        if (feet > 0 && Math.Abs(lean / feet) >= 0.5) return lean < 0;
        // 발이 정강이 바로 밑이면 발들의 가운데와 몸(줄마다 가장 긴 구간들) 가운데를 견준다
        var ground = Runs(s, x => s.On(x, s.Box.Bottom - 1));
        double body = 0;
        int count = 0;
        for (int y = s.Box.Top; y < sole; y++)
        {
            var runs = Runs(s, x => s.On(x, y));
            int most = runs.Select(r => r.To - r.From + 1).DefaultIfEmpty(0).Max();
            foreach (var (a, b) in runs.Where(r => r.To - r.From + 1 == most))
            {
                body += most * (a + b) / 2.0;
                count += most;
            }
        }
        return count > 0 && ground.Count > 0 && ground.Sum(r => (r.To - r.From + 1) * (r.From + r.To) / 2.0) / ground.Sum(r => r.To - r.From + 1) < body / count - 0.5;
    }

    /// <summary>조건에 맞는 열이 이어진 구간들.</summary>
    private static List<(int From, int To)> Runs(Silhouette s, Func<int, bool> on)
    {
        var runs = new List<(int, int)>();
        int from = -1;
        for (int x = s.Box.Left; x <= s.Box.Right; x++)
        {
            bool now = x < s.Box.Right && on(x);
            if (now && from < 0) from = x;
            if (now || from < 0) continue;
            runs.Add((from, x - 1));
            from = -1;
        }
        return runs;
    }

    // ───────────── 실루엣 ─────────────

    private sealed class Silhouette
    {
        public required int W, H;
        public required bool[] Mask;
        /// <summary>불투명한 곳의 테두리(오른쪽·아래는 바로 다음 칸).</summary>
        public required System.Drawing.Rectangle Box;

        public bool On(int x, int y) => (uint)x < (uint)W && (uint)y < (uint)H && Mask[y * W + x];

        public static Silhouette? Of(PixelImage image)
        {
            var box = image.GetOpaqueBounds();
            return box.Width <= 0 || box.Height <= 0 ? null
                : new Silhouette { W = image.Width, H = image.Height, Mask = [.. image.Pixels.Select(c => c.A > 0)], Box = box };
        }

        /// <summary>열에서 가장 아래 불투명 픽셀의 y(없으면 −1).</summary>
        public int Bottom(int x)
        {
            for (int y = Box.Bottom - 1; y >= Box.Top; y--)
                if (On(x, y)) return y;
            return -1;
        }

        /// <summary><paramref name="bottom"/> 줄까지의 그림을 반지름만큼 깎았다 불린 것(가는 꼬리·귀가 사라지고 몸통·머리만 남음).</summary>
        public bool[] Opened(int radius, int bottom)
        {
            var eroded = new bool[Mask.Length];
            var result = new bool[Mask.Length];
            var disk = new List<(int X, int Y)>();
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                    if (dx * dx + dy * dy <= radius * radius + radius) disk.Add((dx, dy));
            for (int y = Box.Top; y <= bottom; y++)
                for (int x = Box.Left; x < Box.Right; x++)
                    eroded[y * W + x] = disk.All(d => On(x + d.X, Math.Min(y + d.Y, bottom)));
            for (int y = Box.Top; y <= bottom; y++)
                for (int x = Box.Left; x < Box.Right; x++)
                {
                    if (!eroded[y * W + x]) continue;
                    foreach (var d in disk)
                        if (On(x + d.X, y + d.Y) && y + d.Y <= bottom) result[(y + d.Y) * W + x + d.X] = true;
                }
            return result;
        }
    }

    /// <summary>배: 앞뒤 다리 사이 빈틈의 왼쪽·오른쪽 끝 열과 배의 맨 아래 줄.</summary>
    private readonly record struct BellyGap(int Left, int Right, int Y);

    private static BellyGap? Belly(Silhouette s)
    {
        int ground = s.Box.Bottom - 1, near = Math.Max(1, (int)MathF.Round(0.1f * s.Box.Height));
        var bottom = Enumerable.Range(0, s.W).Select(s.Bottom).ToArray();
        int first = Array.FindIndex(bottom, b => b >= ground - near), last = Array.FindLastIndex(bottom, b => b >= ground - near);
        if (first < 0 || last <= first) return null;
        // 땅에서 뜬 열들이 이어진 구간 가운데 빈 넓이가 크고 다리들의 한가운데에 가까운 것(벌린 걸음에서 같은 쪽 두 다리 사이를 고르지 않게)
        (double Area, int From, int To) best = default;
        for (int x = first; x <= last; x++)
        {
            if (bottom[x] >= ground - near) continue;
            int from = x;
            double area = 0;
            for (; x <= last && bottom[x] < ground - near; x++) area += ground - bottom[x];
            area *= 1 - 0.8 * Math.Abs((from + x - 1) - (first + last)) / (last - first);
            if (area > best.Area) best = (area, from, x - 1);
        }
        if (best.Area == 0) return null;
        int width = best.To - best.From + 1, margin = width / 4, belly = -1;
        // 빈 열이 하나라도 있으면 사이가 뚝 끊긴 두 덩어리라 배가 없다
        for (int x = best.From; x <= best.To; x++)
            if (bottom[x] < s.Box.Top) return null;
        for (int x = best.From + margin; x <= best.To - margin; x++) belly = Math.Max(belly, bottom[x]);
        // 배가 땅에 바짝 붙었으면 다리가 아니라 다른 모양
        return belly >= s.Box.Top && ground - belly >= Math.Max(2, 0.12f * s.Box.Height) ? new BellyGap(best.From, best.To, belly) : null;
    }

    /// <summary>몸 두께의 절반보다 가는 것(꼬리·귀·다리)이 사라지게 깎을 반지름.</summary>
    private static int ThinRadius(int thickness) => Math.Max(1, (int)MathF.Ceiling(0.25f * thickness - 0.25f));

    private static int Thickness(Silhouette s, int x, int belly)
    {
        int top = belly;
        while (top > s.Box.Top && s.On(x, top - 1)) top--;
        return belly - top + 1;
    }

    // ───────────── 네발 ─────────────

    private static SpriteRig? Quadruped(PixelImage image, Silhouette s)
    {
        if (Belly(s) is not { } belly) return null;
        int w = s.W, n = w * s.H, ground = s.Box.Bottom;
        int thickness = Math.Max(2, Thickness(s, (belly.Left + belly.Right) / 2, belly.Y));
        var parts = new RigPart[n];
        for (int i = 0; i < n; i++) parts[i] = s.Mask[i] ? RigPart.Body : RigPart.None;

        // 꼬리를 먼저 떼어 낸다(배 아래로 늘어진 끝을 다리로 보지 않게)
        var tail = Tail(s, parts, belly.Left, thickness, belly.Y);
        // 배 아래로 내려온 다리 자락: 뒤(빈틈 왼쪽)와 앞(오른쪽)에서 땅에 닿는 것만
        var hind = Legs(image, s, i => parts[i] == RigPart.Body && i % w <= (belly.Left + belly.Right) / 2, belly.Y);
        var fore = Legs(image, s, i => parts[i] == RigPart.Body && i % w > (belly.Left + belly.Right) / 2, belly.Y);
        if (hind.Count == 0 || fore.Count == 0) return null;

        var chains = new List<RigChain>();
        var under = new bool[n];
        var hip = Group(hind, true);
        var shoulder = Group(fore, false);

        // 몸통 아래 윤곽: 배에서 엉덩이(가슴) 바깥쪽으로 둥글게 올라가는 선 위쪽은 다리 뒤에도 몸이 있다
        int rump = s.Box.Left, chestEdge = s.Box.Right - 1;
        while (rump < hip.X && !s.On(rump, (int)hip.Y)) rump++;
        // 꼬리가 아니라 몸의 왼쪽 끝: 엉덩이에서 왼쪽으로 이어진 폭을 몸 두께의 0.6배까지만
        rump = Math.Max(rump, (int)(hip.X - 0.6f * thickness));
        for (int x = (int)shoulder.X; x < s.Box.Right && s.On(x, (int)shoulder.Y); x++) chestEdge = x;
        chestEdge = Math.Min(chestEdge, (int)(shoulder.X + 0.6f * thickness));
        float Under(int x)
        {
            if (x < belly.Left) return Arc(hip.Y, (belly.Left - x) / MathF.Max(1, belly.Left - rump));
            return x > belly.Right ? Arc(shoulder.Y, (x - belly.Right) / MathF.Max(1, chestEdge - belly.Right)) : belly.Y;

            // 모서리가 꽉 찬 둥근 선(4차): 다리가 비켜도 엉덩이·가슴이 홀쭉해지지 않는다
            float Arc(float side, float k) => side + (belly.Y - side) * MathF.Sqrt(MathF.Sqrt(MathF.Max(0, 1 - k * k * k * k)));
        }

        // 다리에 속한 픽셀: 배 아래 자락 + 허벅지(어깨) 둘레의 둥근 윗부분 + 윤곽 아래 나머지
        var reach = new Dictionary<RigPart, float>
        {
            [RigPart.NearHind] = MathF.Max(hind[0].Width / 2f, 0.3f * thickness), [RigPart.NearFore] = MathF.Max(fore[0].Width / 2f, 0.22f * thickness),
        };
        foreach (var leg in hind.Concat(fore))
        {
            foreach (int i in leg.Pixels) parts[i] = leg.Part;
            // 다리 맨 위에만 있는 색(배의 흰 털 등)은 몸
            float top = belly.Y + 1 + 0.3f * (ground - belly.Y - 1);
            var usual = leg.Pixels.Where(i => i / w >= top).Select(i => image.Pixels[i]).ToHashSet();
            foreach (int i in leg.Pixels)
                if (i / w < top && !usual.Contains(image.Pixels[i])) parts[i] = RigPart.Body;
        }
        // 몸 안의 다리 윗부분은 다리에 있는 색만(흰 배·줄무늬는 몸에 남아 다리와 함께 움직이지 않음), 그림 가장자리의 선은 다리와 함께
        var outline = RigLayers.OutlineColor(image);
        var thighs = new[] { RigPart.NearHind, RigPart.NearFore }.ToDictionary(p => p, p => chains.First(c => c.Part == p).Joints.Take(2).ToArray());
        var drawn = hind.Concat(fore).Select(l => (l.Part, Line: chains.First(c => c.Part == l.Part).Joints)).ToList();
        var colors = new Dictionary<RigPart, HashSet<Color32>> { [RigPart.NearHind] = LegColors(hind[0]), [RigPart.NearFore] = LegColors(fore[0]) };
        for (int y = s.Box.Top; y <= belly.Y; y++)
            for (int x = s.Box.Left; x < s.Box.Right; x++)
            {
                int i = y * w + x;
                if (parts[i] != RigPart.Body) continue;
                bool inside = y <= MathF.Round(Under(x));
                under[i] = inside;
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float dh = RigLayers.Along(thighs[RigPart.NearHind], p) / reach[RigPart.NearHind], df = RigLayers.Along(thighs[RigPart.NearFore], p) / reach[RigPart.NearFore];
                var closer = dh <= df ? RigPart.NearHind : RigPart.NearFore;
                bool edge = Around(i, s).Count() < 4 || Around(i, s).Any(k => !s.Mask[k]);
                if (Math.Min(dh, df) <= 1 && (edge || colors[closer].Contains(image.Pixels[i]))) parts[i] = closer;
                // 둥근 아래 윤곽 바깥에 남은 조각은 가장 가까운(그림에 있는) 다리에
                else if (!inside && x >= rump && x <= chestEdge && Math.Min(dh, df) <= 1.7f) parts[i] = drawn.MinBy(l => RigLayers.Along(l.Line, p)).Part;
            }

        // 다리와 이어지지 않은 조각은 몸에 돌려준다
        foreach (var part in new[] { RigPart.NearHind, RigPart.NearFore, RigPart.FarHind, RigPart.FarFore }) KeepConnected(part);
        var pelvis = new Vector2(hip.X, hip.Y - 0.1f * thickness);
        var chest = new Vector2(shoulder.X, shoulder.Y - 0.1f * thickness);
        chains.Insert(0, new RigChain(RigPart.Body, [pelvis, chest, Head(s, parts, chest, thickness)]));
        if (tail is not null) chains.Insert(1, tail);
        return new SpriteRig { Kind = RigKind.Quadruped, Width = w, Height = s.H, Chains = chains, Parts = parts, BodyUnder = under };

        void KeepConnected(RigPart part)
        {
            var legs = Enumerable.Range(0, n).Where(i => parts[i] == part && i / w > belly.Y).ToList();
            var joined = Flood(legs, i => parts[i] == part, s, (_, _) => { }).ToHashSet();
            for (int i = 0; i < n; i++)
                if (parts[i] == part && !joined.Contains(i)) parts[i] = RigPart.Body;
        }

        HashSet<Color32> LegColors(LegShape leg)
        {
            var own = leg.Pixels.Select(i => image.Pixels[i]).Where(c => c != outline).ToHashSet();
            return own.Count > 0 ? own : [.. leg.Pixels.Select(i => image.Pixels[i])];
        }

        // 다리 묶음의 사슬을 만들고 엉덩이(어깨) 자리를 돌려준다. 먼 다리가 없으면 가까운 다리와 같은 사슬을 둔다
        Vector2 Group(List<LegShape> legs, bool rear)
        {
            var near = legs[0];
            near.Part = rear ? RigPart.NearHind : RigPart.NearFore;
            var top = new Vector2(near.Center(belly.Y + 1), belly.Y + 1 - 0.38f * thickness);
            chains.Add(new RigChain(near.Part, LegJoints(near, top, ground, rear)));
            var farPart = rear ? RigPart.FarHind : RigPart.FarFore;
            if (legs.Count > 1)
            {
                legs[1].Part = farPart;
                // 먼 다리의 엉덩이는 가까운 쪽과 거의 같은 자리(벌린 걸음으로 그려 두 다리가 떨어져 있어도)
                float x = Math.Clamp(legs[1].Center(belly.Y + 1), top.X - 0.2f * thickness, top.X + 0.2f * thickness);
                chains.Add(new RigChain(farPart, LegJoints(legs[1], top with { X = x }, ground, rear)));
            }
            else chains.Add(new RigChain(farPart, chains[^1].Joints));
            return top;
        }
    }

    /// <summary>다리 자락 하나(배 아래 픽셀).</summary>
    private sealed class LegShape
    {
        public RigPart Part;
        public required List<int> Pixels;
        public required int W;
        public required float Light;
        public float Width => (float)Pixels.Count / Math.Max(1, Pixels.Select(i => i / W).Distinct().Count());

        /// <summary>발 높이: 바닥에서 위로 다리 굵기보다 뚜렷이 넓은 줄들(발등·신발), 적어도 <paramref name="least"/>.</summary>
        public float Foot(float least, float most)
        {
            var rows = Pixels.GroupBy(i => i / W).OrderByDescending(g => g.Key).Select(g => g.Max() - g.Min() + 1).ToList();
            float usual = rows.Order().ElementAt(rows.Count / 2);
            int tall = rows.TakeWhile((width, k) => k < least || width > 1.2f * usual).Count();
            return tall <= most ? MathF.Max(least, tall) : least;
        }

        /// <summary>그 줄의 다리 폭.</summary>
        public float WidthAt(float y)
        {
            int row = Pixels.Select(i => i / W).MinBy(r => Math.Abs(r + 0.5f - y));
            return Pixels.Count(i => i / W == row);
        }

        /// <summary>그 줄에서 다리의 가운데 x(그 줄에 픽셀이 없으면 가장 가까운 줄).</summary>
        public float Center(float y)
        {
            int row = Pixels.Select(i => i / W).MinBy(r => Math.Abs(r + 0.5f - y));
            return (float)Pixels.Where(i => i / W == row).Average(i => i % W) + 0.5f;
        }
    }

    /// <summary>배 아래에서 땅까지 이어진 다리들(가까운 다리 먼저 — 밝은 쪽, 밝기가 같으면 픽셀이 많은 쪽). 두 다리가 위에서 붙어 있으면 갈라진 발끝에서 번져 나눈다.</summary>
    private static List<LegShape> Legs(PixelImage image, Silhouette s, Func<int, bool> allowed, int belly)
    {
        int w = s.W, ground = s.Box.Bottom - 1, near = Math.Max(1, (int)MathF.Round(0.1f * s.Box.Height));
        bool In(int x, int y) => y > belly && s.On(x, y) && allowed(y * w + x);
        // 발이 가장 많이 갈라져 보이는 줄(땅에서 배까지의 아래 60%, 아래쪽 먼저)
        List<(int From, int To)> feet = [];
        int row = ground;
        for (int y = ground; y > belly + 0.4f * (ground - belly); y--)
        {
            var runs = new List<(int, int)>();
            for (int x = 0; x < w; x++)
            {
                if (!In(x, y)) continue;
                int from = x;
                while (In(x + 1, y)) x++;
                runs.Add((from, x));
            }
            if (runs.Count > feet.Count && runs.Count <= 2) (feet, row) = (runs, y);
        }
        if (feet.Count == 0) return [];
        if (feet.Count == 1 && SplitByShade(image, s, In, belly) is { } shades) return shades;
        // 발마다 씨를 놓고 안에서 번진다. 색이 바뀌는 곳은 멀게 쳐, 맞닿은 두 다리가 저마다의 색을 따라 나뉜다
        var owner = new int[s.Mask.Length];
        var cost = new int[s.Mask.Length];
        Array.Fill(owner, -1);
        Array.Fill(cost, int.MaxValue);
        var queue = new PriorityQueue<int, int>();
        for (int f = 0; f < feet.Count; f++)
            for (int x = feet[f].From; x <= feet[f].To; x++)
            {
                (owner[row * w + x], cost[row * w + x]) = (f, 0);
                queue.Enqueue(row * w + x, 0);
            }
        while (queue.TryDequeue(out int i, out int at))
        {
            if (at > cost[i]) continue;
            foreach (int k in Around(i, s))
            {
                int next = at + (image.Pixels[k] == image.Pixels[i] ? 1 : 8);
                if (!In(k % w, k / w) || next >= cost[k]) continue;
                (owner[k], cost[k]) = (owner[i], next);
                queue.Enqueue(k, next);
            }
        }
        var legs = new List<LegShape>();
        for (int f = 0; f < feet.Count; f++)
        {
            var pixels = Enumerable.Range(0, owner.Length).Where(i => owner[i] == f).ToList();
            // 땅 가까이 닿지 않는 것(늘어진 꼬리·털)은 다리가 아님
            if (pixels.Count == 0 || pixels[^1] / w < ground - 2 * near) continue;
            legs.Add(new LegShape { Pixels = pixels, W = w, Light = (float)pixels.Average(i => 0.299 * image.Pixels[i].R + 0.587 * image.Pixels[i].G + 0.114 * image.Pixels[i].B) });
        }
        legs.Sort((a, b) => MathF.Abs(a.Light - b.Light) > 4 ? b.Light.CompareTo(a.Light) : b.Pixels.Count.CompareTo(a.Pixels.Count));
        return legs;
    }

    /// <summary>
    /// 선으로 붙어 한 덩어리로 보이는 두 다리를 명암으로 나눈다(먼 다리를 어둡게 칠한 그림): 밝기가 뚜렷이 다른 두 색이 저마다 다리 위에서 땅 가까이까지 이어질 때만. 나머지 픽셀(외곽선)은 가까운 쪽에.
    /// </summary>
    private static List<LegShape>? SplitByShade(PixelImage image, Silhouette s, Func<int, int, bool> inside, int belly)
    {
        int w = s.W, ground = s.Box.Bottom - 1;
        float height = ground - belly;
        var outline = RigLayers.OutlineColor(image);
        var all = Enumerable.Range(0, s.Mask.Length).Where(i => inside(i % w, i / w)).ToList();
        float Light(int i) => 0.299f * image.Pixels[i].R + 0.587f * image.Pixels[i].G + 0.114f * image.Pixels[i].B;
        // 같은 색끼리 이어진 덩어리 가운데 다리 높이의 절반을 넘고 땅 가까이 닿는 것
        var seen = new HashSet<int>();
        var columns = new List<List<int>>();
        foreach (int i in all)
        {
            if (image.Pixels[i] == outline || !seen.Add(i)) continue;
            var blob = Flood([i], k => image.Pixels[k] == image.Pixels[i] && inside(k % w, k / w), s, (k, _) => seen.Add(k));
            if (blob.Max() / w - blob.Min() / w + 1 >= 0.5f * height && blob.Max() / w >= ground - 0.25f * height) columns.Add(blob);
        }
        if (columns.Count != 2 || MathF.Abs(Light(columns[0][0]) - Light(columns[1][0])) < 10) return null;
        columns.Sort((a, b) => Light(b[0]).CompareTo(Light(a[0])));
        if (columns[1].Count < 0.25f * columns[0].Count) return null;
        var owner = new Dictionary<int, int>();
        for (int k = 0; k < 2; k++)
            foreach (int i in columns[k]) owner[i] = k;
        // 나머지는 이어진 쪽으로 번져 나눈다(두 다리 사이의 선은 앞의 밝은 다리가 가짐)
        var queue = new Queue<int>(columns[0].Concat(columns[1]));
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            foreach (int k in Around(i, s))
                if (inside(k % w, k / w) && owner.TryAdd(k, owner[i])) queue.Enqueue(k);
        }
        return [.. Enumerable.Range(0, 2).Select(k => new LegShape { Pixels = [.. owner.Where(p => p.Value == k).Select(p => p.Key).Order()], W = w, Light = Light(columns[k][0]) })];
    }

    /// <summary>다리 관절: 엉덩이 → 무릎(팔꿈치) → 비절(손목) → 발볼 → 발끝. 다리 가운데 선에 놓되, 굽는 쪽이 정해지게 살짝 꺾는다.</summary>
    private static Vector2[] LegJoints(LegShape leg, Vector2 top, int ground, bool rear)
    {
        float height = ground - top.Y, paw = leg.Foot(MathF.Max(1, MathF.Round(0.1f * height)), 0.24f * height);
        int low = leg.Pixels[^1] / leg.W + 1;
        float ballY = low - paw / 2;
        // 발: 맨 아래 줄들의 오른쪽 끝이 발끝, 그 위 발목 줄 가운데 아래가 발볼
        var sole = leg.Pixels.Where(i => i / leg.W >= low - paw).Select(i => i % leg.W).ToList();
        float toe = sole.Max() + 1, ankle = Math.Min(leg.Center(low - paw - 1), toe - 0.5f);
        Vector2 At(float k, float bend)
        {
            float y = top.Y + height * k, line = top.X + (ankle - top.X) * k;
            // 배 아래에서는 그림의 다리 가운데를, 몸 안에서는 엉덩이와 잇는 선을 따른다. 꺾임은 다리 굵기 안에서만(관절이 그림 밖으로 나가면 굽힐 때 갈라짐)
            if (y <= leg.Pixels[0] / leg.W) return new Vector2(line + bend * height, y);
            float limit = 0.3f * leg.WidthAt(y);
            return new Vector2(leg.Center(y) + Math.Clamp(bend * height, -limit, limit), y);
        }
        return rear
            ? [top, At(0.42f, 0.07f), At(0.72f, -0.05f), new(ankle, ballY), new(toe, ballY)]
            : [top, At(0.4f, -0.05f), At(0.74f, 0.02f), new(ankle, ballY), new(toe, ballY)];
    }

    /// <summary>꼬리: 배 위 그림을 깎았을 때 사라지는 뒤쪽 가는 덩어리와, 거기서 배 아래로 늘어진 가는 줄기.</summary>
    private static RigChain? Tail(Silhouette s, RigPart[] parts, int bellyLeft, int thickness, int belly)
    {
        var thick = s.Opened(ThinRadius(thickness), belly);
        // 뒤쪽에서 몸 밖으로 나온 가는 부분 가운데 가장 큰 덩어리
        int back = s.Box.Left;
        while (back < bellyLeft && !Enumerable.Range(s.Box.Top, belly - s.Box.Top + 1).Any(y => thick[y * s.W + back])) back++;
        bool Thin(int i) => parts[i] == RigPart.Body && !thick[i] && i / s.W <= belly && i % s.W < Math.Max(back + 1, bellyLeft - 0.6f * thickness);
        var seen = new bool[parts.Length];
        List<int> best = [];
        for (int i = 0; i < parts.Length; i++)
        {
            if (seen[i] || !Thin(i)) continue;
            var blob = Flood([i], k => !seen[k] && Thin(k), s, (k, _) => seen[k] = true);
            if (blob.Count > best.Count) best = blob;
        }
        if (best.Count < Math.Max(3, thickness / 2)) return null;
        Hang(best);
        // 몸과 닿은 곳에서 가장 먼 픽셀까지 걸음 수를 재, 걸음마다 가운데를 이은 선이 꼬리 사슬
        var inside = best.ToHashSet();
        var root = best.Where(i => Around(i, s).Any(k => parts[k] != RigPart.None && !inside.Contains(k))).ToList();
        if (root.Count == 0) return null;
        var steps = new Dictionary<int, int>();
        Flood(root, inside.Contains, s, (k, d) => steps[k] = d);
        int length = steps.Values.Max();
        if (length < Math.Max(3, 0.25f * thickness)) return null;
        foreach (int i in best) parts[i] = RigPart.Tail;
        int joints = Math.Clamp(length / 3, 2, 5);
        var line = new List<Vector2>();
        for (int j = 0; j <= joints; j++)
        {
            float at = (float)length * j / joints;
            var ring = steps.Where(p => MathF.Abs(p.Value - at) <= MathF.Max(0.5f, length / (2f * joints) * 0.5f)).Select(p => p.Key).ToList();
            line.Add(new Vector2((float)ring.Average(i => i % s.W) + 0.5f, (float)ring.Average(i => i / s.W) + 0.5f));
        }
        return new RigChain(RigPart.Tail, line);

        // 배 줄에 닿은 꼬리에서 아래로 이어진 가는 줄기(땅에 닿거나 갑자기 굵어지면 다리이므로 그만)
        void Hang(List<int> tail)
        {
            int widest = tail.GroupBy(i => i / s.W).Max(r => r.Max() - r.Min() + 1);
            var run = tail.Where(i => i / s.W == belly).Select(i => i % s.W).ToList();
            var added = new List<int>();
            for (int y = belly + 1; run.Count > 0; y++)
            {
                int from = run.Min(), to = run.Max();
                int start = Enumerable.Range(from - 1, to - from + 3).FirstOrDefault(x => s.On(x, y), -1);
                if (start < 0) break;
                int end = start;
                while (s.On(start - 1, y)) start--;
                while (s.On(end + 1, y)) end++;
                if (y >= s.Box.Bottom - 1 || end - start + 1 > Math.Max(widest, 3) + 1) return;
                run = [.. Enumerable.Range(start, end - start + 1)];
                added.AddRange(run.Select(x => y * s.W + x));
            }
            tail.AddRange(added);
        }
    }

    private static IEnumerable<int> Around(int i, Silhouette s)
    {
        int x = i % s.W, y = i / s.W;
        if (x > 0) yield return i - 1;
        if (x + 1 < s.W) yield return i + 1;
        if (y > 0) yield return i - s.W;
        if (y + 1 < s.H) yield return i + s.W;
    }

    private static List<int> Flood(IReadOnlyList<int> seeds, Func<int, bool> allowed, Silhouette s, Action<int, int> visit)
    {
        var found = new List<int>();
        var depth = new Dictionary<int, int>();
        var queue = new Queue<int>();
        foreach (int i in seeds)
        {
            depth[i] = 0;
            visit(i, 0);
            queue.Enqueue(i);
        }
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            found.Add(i);
            foreach (int k in Around(i, s))
            {
                if (depth.ContainsKey(k) || !allowed(k)) continue;
                depth[k] = depth[i] + 1;
                visit(k, depth[k]);
                queue.Enqueue(k);
            }
        }
        return found;
    }

    /// <summary>머리: 가슴보다 앞쪽 몸 픽셀의 가운데에서 조금 더 앞.</summary>
    private static Vector2 Head(Silhouette s, RigPart[] parts, Vector2 chest, int thickness)
    {
        float from = chest.X + 0.35f * thickness;
        var front = Enumerable.Range(0, parts.Length).Where(i => parts[i] == RigPart.Body && i % s.W > from).ToList();
        if (front.Count == 0) return chest + new Vector2(MathF.Max(1, 0.5f * thickness), 0);
        float x = (float)front.Average(i => i % s.W) + 0.5f, y = (float)front.Average(i => i / s.W) + 0.5f;
        return new Vector2(MathF.Max(chest.X + 1, x + 0.35f * (s.Box.Right - x)), y);
    }

    // ───────────── 두 발 ─────────────

    private static SpriteRig? Biped(PixelImage image, Silhouette s)
    {
        int w = s.W, n = w * s.H, ground = s.Box.Bottom, height = s.Box.Height;
        // 사타구니: 아래에서 두 다리가 갈라져 보이는 가장 위 줄(붙어 있으면 몸 높이의 0.42배 — 머리가 큰 그림은 더 짧게)
        int crotch = -1;
        for (int y = ground - 1; y > ground - 0.6f * height; y--)
        {
            int runs = 0;
            for (int x = s.Box.Left; x < s.Box.Right; x++)
                if (s.On(x, y) && !s.On(x - 1, y)) runs++;
            if (runs == 2) crotch = y;
            else if (crotch >= 0) break;
        }
        int neck = Neck(s);
        float head = (float)(neck - s.Box.Top) / height;
        bool joined = crotch < 0;
        if (joined) crotch = Waist(image, s) ?? ground - Math.Max(2, (int)MathF.Round(height * (head > 0.4f ? 0.22f : 0.38f)));
        // 사타구니 위로 걸친 옷자락만큼은 몸
        int belly = crotch - 1;
        var legs = Legs(image, s, i => s.Mask[i], belly);
        if (legs.Count == 0) return null;
        float legHeight = ground - crotch;
        // 갈라진 곳 없이 높이의 두 배보다 넓은 것은 다리가 아니라 몸의 밑동이다(슬라임·유령)
        if (joined && legs.Count == 1 && legs[0].Pixels.Count > 2 * legHeight * legHeight) return null;

        var parts = new RigPart[n];
        for (int i = 0; i < n; i++) parts[i] = s.Mask[i] ? RigPart.Body : RigPart.None;
        var under = new bool[n];
        var near = legs[0];
        near.Part = RigPart.NearHind;
        float middle = RowCenter(s, belly);
        // 몸에 붙은 짧은 발(다리가 안 그려진 둥근 캐릭터)은 엉덩이를 몸 안쪽으로 올려 걸을 만한 다리 길이를 준다
        // 옷자락이 허벅지를 덮은 옆모습은 엉덩이가 옷 속에 있다(몸 높이의 0.47배, 머리가 크면 0.3배)
        float hipY = crotch - MathF.Max(MathF.Max(1, 0.12f * legHeight), legHeight < 0.16f * height ? 0.2f * height : 0);
        if (joined) hipY = MathF.Min(hipY, ground - (head > 0.4f ? 0.3f : 0.47f) * height);
        var chains = new List<RigChain>();
        void AddLeg(LegShape leg, RigPart part)
        {
            leg.Part = part;
            foreach (int i in leg.Pixels) parts[i] = part;
            // 엉덩이는 몸 가운데 쪽으로 모은다(벌린 걸음으로 그린 다리도 한곳에서 갈라짐)
            float x = legs.Count > 1 ? middle + 0.35f * (leg.Center(crotch) - middle) : leg.Center(crotch);
            chains.Add(new RigChain(part, BipedLeg(leg, new Vector2(x, hipY), ground)));
        }
        AddLeg(near, RigPart.NearHind);
        if (legs.Count > 1) AddLeg(legs[1], RigPart.FarHind);
        else chains.Add(new RigChain(RigPart.FarHind, chains[0].Joints));

        // 팔: 몸통이 넉넉히 클 때만 몸통 가운데에 세로로(작은 그림은 팔 없이 — 사용자가 더할 수 있음)
        float torso = crotch - neck;
        var chest = new Vector2(RowCenter(s, neck + (int)(0.2f * torso)), neck + 0.2f * torso);
        float width = Enumerable.Range(0, Math.Max(1, (int)(0.6f * torso))).Average(k => RowWidth(s, neck + (int)(0.2f * torso) + k));
        if (torso >= 8 && width >= 4 && torso >= 1.1f * width && legHeight >= 0.16f * height)
        {
            float reach = MathF.Max(1, 0.24f * width), length = MathF.Min(0.95f * torso, 0.5f * height);
            var elbow = chest + new Vector2(-0.06f * length, 0.48f * length);
            var hand = chest + new Vector2(0.05f * length, 0.95f * length);
            Vector2[] arm = [chest, elbow, hand];
            chains.Add(new RigChain(RigPart.NearFore, arm));
            chains.Add(new RigChain(RigPart.FarFore, arm));
            bool Near(int i, float limit) => parts[i] == RigPart.Body && i / w >= neck && RigLayers.Along(arm, new Vector2(i % w + 0.5f, i / w + 0.5f)) <= limit;
            var capsule = Enumerable.Range(0, n).Where(i => Near(i, reach)).ToList();
            // 팔이 몸통과 다른 색으로 그려져 있으면 그 색 덩어리(와 끝의 손)를, 아니면 팔 둘레를 그대로
            foreach (int i in DrawnArm(capsule, length) ?? capsule)
            {
                parts[i] = RigPart.NearFore;
                under[i] = true;
            }

            List<int>? DrawnArm(List<int> around, float reachDown)
            {
                if (around.Count == 0) return null;
                var outline = RigLayers.OutlineColor(image);
                var color = around.Where(i => RigLayers.Along(arm, new Vector2(i % w + 0.5f, i / w + 0.5f)) <= 0.8f && image.Pixels[i] != outline)
                    .GroupBy(i => image.Pixels[i]).MaxBy(g => g.Count())?.Key;
                if (color is not { } c) return null;
                var seed = around.Where(i => image.Pixels[i] == c).ToList();
                var blob = Flood(seed, i => image.Pixels[i] == c && Near(i, 2.2f * reach), s, (_, _) => { });
                int top = blob.Min() / w, bottom = blob.Max() / w;
                // 몸통 전체로 번졌거나(같은 색) 팔보다 짧은 덩어리면 그림에 팔이 따로 없는 것
                if (blob.Count > 1.6f * around.Count || bottom - top < 0.5f * reachDown || blob.Any(i => !Near(i, 2.1f * reach))) return null;
                // 소매 끝 아래의 손(다리로 잡힌 것도 되찾음 — 얼굴이나 몸통·다리에 널리 쓰인 색은 빼고)
                var trousers = Common(legs[0].Pixels);
                var hand = Enumerable.Range(0, n).Where(i => i / w >= bottom && i / w <= bottom + MathF.Max(2, 0.3f * reachDown) && parts[i] is RigPart.Body or RigPart.NearHind
                    && RigLayers.Along(arm, new Vector2(i % w + 0.5f, i / w + 0.5f)) <= MathF.Max(1.5f, 1.5f * reach)
                    && image.Pixels[i] != outline && image.Pixels[i] != c && image.Pixels[i] != TorsoColor() && image.Pixels[i] != trousers).ToList();
                return [.. blob.Concat(hand)];
            }

            Color32 Common(List<int> pixels) => pixels.GroupBy(i => image.Pixels[i]).MaxBy(g => g.Count())?.Key ?? default;

            Color32 TorsoColor() => Enumerable.Range(0, n).Where(i => parts[i] == RigPart.Body && i / w > neck && !capsule.Contains(i)).GroupBy(i => image.Pixels[i]).MaxBy(g => g.Count())?.Key ?? default;
        }
        var top = new Vector2(RowCenter(s, (s.Box.Top + neck) / 2), (s.Box.Top + neck) / 2f);
        chains.Insert(0, new RigChain(RigPart.Body, [new(middle, hipY), new(chest.X, neck + 0.5f), top]));
        return new SpriteRig { Kind = RigKind.Biped, Width = w, Height = s.H, Chains = chains, Parts = parts, BodyUnder = under };
    }

    /// <summary>바지가 시작하는 줄(다리가 하나로 보이는 옆모습): 정강이 높이에서 가장 많은 색이 위로 이어지다 줄의 절반 아래로 줄어드는 곳. 몸 높이의 0.25~0.5배 안에 없으면 null.</summary>
    private static int? Waist(PixelImage image, Silhouette s)
    {
        int w = s.W, ground = s.Box.Bottom, height = s.Box.Height;
        var outline = RigLayers.OutlineColor(image);
        IEnumerable<int> Row(int y) => Enumerable.Range(s.Box.Left, s.Box.Width).Select(x => y * w + x).Where(i => s.Mask[i] && image.Pixels[i] != outline);
        var shin = Enumerable.Range((int)(ground - 0.3f * height), Math.Max(1, (int)(0.12f * height))).SelectMany(Row).Select(i => image.Pixels[i]).ToList();
        if (shin.Count == 0) return null;
        var (color, count) = shin.GroupBy(c => c).Select(g => (g.Key, g.Count())).MaxBy(p => p.Item2);
        if (count * 2 < shin.Count) return null;
        for (int y = (int)(ground - 0.25f * height); y >= ground - 0.5f * height; y--)
        {
            var row = Row(y).ToList();
            if (row.Count(i => image.Pixels[i] == color) * 2 < row.Count) return y + 1;
        }
        return null;
    }

    /// <summary>두 발 다리: 엉덩이 → 무릎(살짝 앞) → 발목 → 발끝.</summary>
    private static Vector2[] BipedLeg(LegShape leg, Vector2 hip, int ground)
    {
        int low = leg.Pixels[^1] / leg.W + 1;
        float height = ground - hip.Y, foot = leg.Foot(MathF.Max(1, MathF.Round(0.12f * height)), 0.3f * height);
        var sole = leg.Pixels.Where(i => i / leg.W >= low - foot).Select(i => i % leg.W).ToList();
        float toe = sole.Max() + 1, heel = sole.Min(), ankle = Math.Clamp(leg.Center(low - foot - 1), heel + 0.5f, toe - 0.5f);
        var end = new Vector2(ankle, low - foot / 2);
        var knee = (hip + end) / 2;
        if (knee.Y > leg.Pixels[0] / leg.W) knee.X = 0.5f * (knee.X + leg.Center(knee.Y));
        return [hip, knee + new Vector2(0.06f * height, 0), end, new(toe, end.Y)];
    }

    /// <summary>목: 위에서 15~60% 사이에서 가장 좁은 줄(뚜렷이 좁지 않으면 35%).</summary>
    private static int Neck(Silhouette s)
    {
        int from = s.Box.Top + (int)(0.15f * s.Box.Height), to = s.Box.Top + (int)(0.6f * s.Box.Height);
        float widest = 0;
        int best = -1;
        float narrow = float.MaxValue;
        for (int y = s.Box.Top; y < to; y++)
        {
            float width = RowWidth(s, y);
            if (y < from) { widest = MathF.Max(widest, width); continue; }
            widest = MathF.Max(widest, width);
            if (width < narrow) (narrow, best) = (width, y);
        }
        return best >= 0 && narrow < 0.72f * widest ? best : s.Box.Top + (int)(0.35f * s.Box.Height);
    }

    private static float RowWidth(Silhouette s, int y) => Enumerable.Range(s.Box.Left, s.Box.Width).Count(x => s.On(x, y));

    private static float RowCenter(Silhouette s, int y)
    {
        var on = Enumerable.Range(s.Box.Left, s.Box.Width).Where(x => s.On(x, y)).ToList();
        return on.Count > 0 ? (float)on.Average() + 0.5f : s.Box.Left + s.Box.Width / 2f;
    }

    /// <summary>칠해 놓은 다리의 가운데 선에 놓은 관절(엉덩이는 가까운 쪽 다리와 같은 자리). 픽셀이 너무 적으면 null.</summary>
    internal static Vector2[]? LegLine(SpriteRig rig, RigPart part)
    {
        int w = rig.Width;
        var pixels = Enumerable.Range(0, rig.Parts.Count).Where(i => rig.Parts[i] == part).ToList();
        if (pixels.Count < 3) return null;
        var leg = new LegShape { Pixels = pixels, W = w, Light = 0 };
        int top = pixels[0] / w, low = pixels[^1] / w + 1, ground = Enumerable.Range(0, rig.Parts.Count).Last(i => rig.Parts[i] != RigPart.None) / w + 1;
        if (low - top < 2) return null;
        var near = rig.Chain(part switch { RigPart.FarHind => RigPart.NearHind, RigPart.FarFore => RigPart.NearFore, _ => part });
        var hip = near is { } n && n.Joints[0].Y < low - 2 ? n.Joints[0] : new Vector2(leg.Center(top), top + 0.5f);
        return rig.Kind == RigKind.Quadruped ? LegJoints(leg, hip, ground, part is RigPart.NearHind or RigPart.FarHind) : BipedLeg(leg, hip, ground);
    }
}
