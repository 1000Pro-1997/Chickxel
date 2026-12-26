using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

// 프리셋이 효과 안에 넣는 그림(코드로 그린 픽셀 그림). 회색 명암 그림은 파티클 색이 입혀지고, 색 그림은 흰 색으로 쓰면 그대로 보인다.
public static partial class VfxPresets
{
    private const string PuffId = "puff", FlameId = "flame", AuraFlameId = "aura-flame", WaveId = "wave", ThinRingId = "thin-ring",
        GroundRingId = "ground-ring", SweepId = "sweep", TwinkleId = "twinkle", BoltId = "bolt", MuzzleId = "muzzle", IcicleId = "icicle",
        CrossId = "cross", BeamId = "beam", TumbleLeafId = "tumble-leaf", FireflyId = "firefly", SmallBubbleId = "small-bubble", BigBubbleId = "bubble",
        SnowflakeId = "snowflake", ShieldId = "shield", HaloId = "halo";

    private static readonly Dictionary<string, Lazy<VfxTexture>> TextureMakers = new()
    {
        [PuffId] = new(Puff),
        [FlameId] = new(() => Flame(FlameId, "Flame", colored: true)),
        [AuraFlameId] = new(() => Flame(AuraFlameId, "Aura flame", colored: false)),
        [WaveId] = new(Wave),
        [ThinRingId] = new(ThinRing),
        [GroundRingId] = new(GroundRing),
        [SweepId] = new(Sweep),
        [TwinkleId] = new(Twinkle),
        [BoltId] = new(Bolt),
        [MuzzleId] = new(Muzzle),
        [IcicleId] = new(Icicle),
        [CrossId] = new(Cross),
        [BeamId] = new(Beam),
        [TumbleLeafId] = new(TumbleLeaf),
        [FireflyId] = new(Firefly),
        [SmallBubbleId] = new(SmallBubble),
        [BigBubbleId] = new(BigBubble),
        [SnowflakeId] = new(Snowflake),
        [ShieldId] = new(Shield),
        [HaloId] = new(Halo),
    };

    /// <summary>효과에 넣을 그림(만들어 둔 것의 복사본).</summary>
    private static VfxTexture Tex(string id) => TextureMakers[id].Value.Clone();

    private static VfxTexture Frames(string id, string name, int w, int h, int count, Func<int, int, int, Color32> pixel)
    {
        var frames = new List<PixelImage>(count);
        for (int f = 0; f < count; f++)
        {
            var img = new PixelImage(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) img.Pixels[y * w + x] = pixel(f, x, y);
            frames.Add(img);
        }
        return VfxTexture.FromFrames(id, name, frames);
    }

    private static Color32 Gray(int v, int a = 255) => new((byte)v, (byte)v, (byte)v, (byte)a);

    private static Color32 Rgb(uint rgb, int a = 255) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, (byte)a);

    /// <summary>자리마다 정해진 0~1 값(그림이 늘 같게).</summary>
    private static double Hash(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535.0;
        }
    }

    /// <summary>
    /// 뭉게구름 덩이 5프레임(16×16): 작게 → 부풀어 → 가장자리가 너덜해지며 → 작은 덩이들로 갈라져 흩어짐.
    /// 왼쪽 위가 밝고 오른쪽 아래가 어둡다.
    /// </summary>
    private static VfxTexture Puff()
    {
        (double X, double Y, double R)[] blobs = [(8, 9, 3.9), (8.2, 4.6, 2.9), (4, 8.4, 2.9), (12, 7.6, 2.8), (5.4, 12.2, 2.4), (11, 12.4, 2.6)];
        double[] spread = [0.55, 0.82, 1, 1.18, 1.36];
        double[] size = [0.55, 0.82, 1, 0.9, 0.62];
        double[] ragged = [0, 0, 0.12, 0.3, 0.42];
        return Frames(PuffId, "Puff", 16, 16, 5, (f, x, y) =>
        {
            bool In(double px, double py)
            {
                foreach (var (bx, by, br) in blobs)
                {
                    double cx = 8 + (bx - 8) * spread[f], cy = 8 + (by - 8) * spread[f], r = br * size[f];
                    if ((px - cx) * (px - cx) + (py - cy) * (py - cy) <= r * r) return true;
                }
                return false;
            }
            double px = x + 0.5, py = y + 0.5;
            if (!In(px, py)) return default;
            // 너덜한 가장자리: 둘레 가까운 픽셀만 무작위로 뗀다(안쪽에 구멍을 내지 않음)
            if (ragged[f] > 0 && !(In(px + 1, py) && In(px - 1, py) && In(px, py + 1) && In(px, py - 1)) && Hash(x, y, f) < ragged[f] * 2) return default;
            if (!In(px + 1.5, py + 1.5)) return Gray(150);
            if (!In(px - 1.3, py - 1.3)) return Gray(255);
            return Gray(212);
        });
    }

    /// <summary>일렁이는 불꽃 혀 4프레임(8×12). 색 그림은 빨강 테두리 → 주황 → 노랑 → 흰 심, 회색 그림은 명암만.</summary>
    private static VfxTexture Flame(string id, string name, bool colored)
    {
        double[] height = [11.6, 10.6, 12, 10.9];
        double[] sway = [0, 1.2, 0.3, -1.2];
        Color32[] ramp = colored
            ? [Rgb(0xFFFBD6), Rgb(0xFFDD4A), Rgb(0xFF942B), Rgb(0xE0402A)]
            : [Gray(255), Gray(232), Gray(196), Gray(150)];
        return Frames(id, name, 8, 12, 4, (f, x, y) =>
        {
            double u = (12 - (y + 0.5)) / height[f]; // 0 = 밑, 1 = 끝
            if (u <= 0 || u >= 1) return default;
            // 밑은 둥글고(반지름 3.3) 위로 뾰족해지는 물방울
            double half = u < 0.32 ? 3.3 * Math.Sqrt(Math.Max(0, 1 - Math.Pow((0.32 - u) / 0.32, 2))) : 3.3 * Math.Pow((1 - u) / 0.68, 1.15);
            double cx = 4 + sway[f] * Math.Pow(u, 1.6), dx = Math.Abs(x + 0.5 - cx);
            if (half < 0.45 || dx > half) return default;
            double edge = half - dx;
            if (edge < 0.9 || u > 0.86) return ramp[3];
            if (edge < 1.8 || u > 0.66) return ramp[2];
            if (edge < 2.6 || u > 0.44) return ramp[1];
            return ramp[0];
        });
    }

    /// <summary>퍼져 나가며 가늘어지는 충격파 고리 7프레임(33×33, 반지름 3 → 15).</summary>
    private static VfxTexture Wave() => Frames(WaveId, "Shockwave", 33, 33, 7, (f, x, y) =>
    {
        double r = 3 + f * 2, thick = 3.2 - f * 0.37, d = Math.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16));
        if (d > r + 0.5 || d < r + 0.5 - thick) return default;
        return d > r - 0.6 ? Gray(255) : Gray(255, 170);
    });

    /// <summary>가는 고리 한 장(33×33, 반지름 15).</summary>
    private static VfxTexture ThinRing() => Frames(ThinRingId, "Thin ring", 33, 33, 1, (_, x, y) =>
    {
        double d = Math.Sqrt((x - 16) * (x - 16) + (y - 16) * (y - 16));
        return d is >= 14.4 and <= 15.6 ? Gray(255) : default;
    });

    /// <summary>바닥에 퍼지는 납작한 고리 5프레임(41×15, 원근으로 뒤쪽이 흐림).</summary>
    private static VfxTexture GroundRing() => Frames(GroundRingId, "Ground ring", 41, 15, 5, (f, x, y) =>
    {
        double a = 5 + f * 3.6, b = a * 0.34, dx = x - 20, dy = y - 7;
        static double E(double dx, double dy, double a, double b) => dx * dx / (a * a) + dy * dy / (b * b);
        if (E(dx, dy, a + 0.5, b + 0.5) > 1 || E(dx, dy, a - 1.2, b - 1.2) <= 1) return default;
        return dy < 0 ? Gray(255, 140) : Gray(255);
    });

    /// <summary>위에서 오른쪽을 돌아 아래로 긋는 베기 호 6프레임(32×32): 휘둘러 나간 뒤 가늘어지며 사라짐.</summary>
    private static VfxTexture Sweep()
    {
        double[] head = [0.4, 0.75, 1, 1, 1, 1];
        double[] tail = [0, 0, 0.08, 0.32, 0.56, 0.76];
        double[] thick = [4, 5.5, 5.5, 4.2, 2.8, 1.6];
        return Frames(SweepId, "Slash", 32, 32, 6, (f, x, y) =>
        {
            double dx = x + 0.5 - 16, dy = 16 - (y + 0.5), d = Math.Sqrt(dx * dx + dy * dy);
            double a = Math.Atan2(dy, dx) * (180 / Math.PI);
            if (a is > 118 or < -118) return default;
            double s = (118 - a) / 236; // 0 = 위(시작), 1 = 아래(끝)
            if (s < tail[f] || s > head[f]) return default;
            double k = (s - tail[f]) / (head[f] - tail[f]); // 0 = 꼬리, 1 = 머리
            double t = thick[f] * Math.Pow(k, 0.75) * (k > 0.88 ? 1 - (k - 0.88) * 4 : 1); // 꼬리 가늘고 머리 쪽이 두툼
            const double outer = 15.5;
            if (d > outer || d < outer - Math.Max(1, t)) return default;
            return d > outer - 1.3 ? Gray(255) : Gray(230, 190);
        });
    }

    /// <summary>반짝 별 5프레임(9×9): 점 → 작은 십자 → 네 갈래 별 → 십자 → 점.</summary>
    private static VfxTexture Twinkle()
    {
        int[] arm = [0, 1, 4, 2, 1];
        return Frames(TwinkleId, "Twinkle", 9, 9, 5, (f, x, y) =>
        {
            int dx = Math.Abs(x - 4), dy = Math.Abs(y - 4);
            if (dx == 0 && dy == 0) return Gray(255);
            if (dx == 0 || dy == 0)
            {
                int r = dx + dy;
                if (r > arm[f]) return default;
                return f == 4 ? Gray(255, 140) : r <= 2 ? Gray(255) : Gray(255, 150);
            }
            return f == 2 && dx == 1 && dy == 1 ? Gray(255, 170) : default;
        });
    }

    /// <summary>가로로 뻗은 지그재그 번개 3가지(28×11, 무작위 한 장): 끊김 없는 흰 줄기 + 짧은 갈래 + 옅은 빛.</summary>
    private static VfxTexture Bolt()
    {
        var core = new bool[3, 28, 11];
        for (int f = 0; f < 3; f++)
        {
            // 비스듬한 마디(2~5칸)가 방향을 바꾸며 이어진다. 한 칸에 두 칸 넘게 뛰면 세로로 잇는다.
            int y = 5, dir = Hash(f, 1, 9) < 0.5 ? -1 : 1, seg = 0, n = 0;
            for (int x = 0; x < 28; x++)
            {
                if (seg == 0)
                {
                    dir = Hash(n, f, 3) < 0.75 ? -dir : dir;
                    seg = 2 + (int)(Hash(f, n, 7) * 4);
                    n++;
                }
                seg--;
                int prev = y, step = Hash(x, f, 4) < 0.25 ? 2 : 1;
                y += dir * step;
                if (y < 1 || y > 9)
                {
                    dir = -dir;
                    y = Math.Clamp(y, 1, 9);
                }
                core[f, x, y] = true;
                if (Math.Abs(y - prev) > 1) core[f, x, (y + prev) / 2] = true;
                // 갈래: 가운데쯤에서 반대쪽으로 비스듬히 몇 칸
                if (x == 10 + f * 3)
                {
                    int fd = y < 5 ? 1 : -1;
                    for (int k = 1; k <= 5; k++) core[f, Math.Min(27, x + k), Math.Clamp(y + fd * k, 0, 10)] = true;
                }
            }
        }
        return Frames(BoltId, "Bolt", 28, 11, 3, (f, x, y) =>
        {
            if (core[f, x, y]) return Gray(255);
            bool near = (x > 0 && core[f, x - 1, y]) || (x < 27 && core[f, x + 1, y]) || (y > 0 && core[f, x, y - 1]) || (y < 10 && core[f, x, y + 1]);
            return near ? Gray(255, 95) : default;
        });
    }

    /// <summary>오른쪽으로 뿜는 총구 불꽃 3프레임(16×9, 색 그림).</summary>
    private static VfxTexture Muzzle()
    {
        double[] len = [16, 12.5, 7];
        double[] half = [4.4, 3.4, 2];
        return Frames(MuzzleId, "Muzzle flash", 16, 9, 3, (f, x, y) =>
        {
            double px = x + 0.5, dy = Math.Abs(y - 4);
            if (px > len[f]) return default;
            double t = px / len[f], h = half[f] * Math.Pow(1 - t, 0.75);
            bool spike = f < 2 && x is >= 2 and <= 7 && Math.Abs(dy - (x - 1) * 0.75) < 0.5 && dy >= 2;
            if (dy > h + 0.4 && !spike) return default;
            if (spike) return Rgb(0xFFB02E);
            double e = h > 0 ? dy / (h + 0.4) : 1;
            if (e < 0.45 && t < 0.6) return Rgb(0xFFFFF0);
            if (e < 0.8 && t < 0.85) return Rgb(0xFFE14D);
            return Rgb(0xFF9A2E);
        });
    }

    /// <summary>오른쪽을 향한 얼음 조각(9×5): 위가 밝고 아래가 어둡다.</summary>
    private static VfxTexture Icicle() => Frames(IcicleId, "Ice shard", 9, 5, 1, (_, x, y) =>
    {
        double px = x + 0.5, h = px < 3 ? 2.4 * px / 3 : 2.4 * (9 - px) / 6;
        double dy = y + 0.5 - 2.5;
        if (Math.Abs(dy) > h) return default;
        return dy < 0 ? Gray(255) : Gray(185);
    });

    /// <summary>두툼한 십자(7×7): 가운데 줄이 밝고 둘레가 어둡다.</summary>
    private static VfxTexture Cross() => Frames(CrossId, "Cross", 7, 7, 1, (_, x, y) =>
    {
        bool arm = (x is >= 2 and <= 4) || (y is >= 2 and <= 4);
        if (!arm) return default;
        return (x == 3 && y is >= 1 and <= 5) || (y == 3 && x is >= 1 and <= 5) ? Gray(255) : Gray(140);
    });

    /// <summary>위로 뻗은 빛기둥 4프레임(16×64): 가늘게 → 활짝 → 좁아짐. 위쪽은 계단식으로 흐려진다.</summary>
    private static VfxTexture Beam()
    {
        double[] width = [4, 16, 12, 6];
        return Frames(BeamId, "Light beam", 16, 64, 4, (f, x, y) =>
        {
            double d = Math.Abs(x + 0.5 - 8) / (width[f] / 2);
            if (d > 1) return default;
            int a = d < 0.34 ? 255 : d < 0.68 ? 185 : 105;
            double v = y / 63.0;
            if (v < 0.3) a = a * ((int)(v / 0.3 * 4) + 1) / 5;
            return Gray(255, a);
        });
    }

    /// <summary>뒤집히며 떨어지는 잎 4프레임(7×5): 넓게 → 반 → 옆선 → 반.</summary>
    private static VfxTexture TumbleLeaf()
    {
        double[] open = [1, 0.55, 0.12, 0.55];
        return Frames(TumbleLeafId, "Leaf", 7, 5, 4, (f, x, y) =>
        {
            double hh = 2.3 * Math.Sin(Math.PI * (x + 0.5) / 7) * open[f];
            double dy = y - 2;
            if (y != 2 && Math.Abs(dy) > hh + 0.25) return default;
            if (y == 2) return f == 2 ? Gray(200) : Gray(165);
            return dy < 0 ? Gray(255) : Gray(215);
        });
    }

    /// <summary>반딧불(7×7, 색 그림): 흰 노랑 심과 연두 빛무리.</summary>
    private static VfxTexture Firefly() => Frames(FireflyId, "Firefly", 7, 7, 1, (_, x, y) =>
    {
        double d = Math.Sqrt((x - 3) * (x - 3) + (y - 3) * (y - 3));
        if (d < 0.5) return Rgb(0xFFFFE6);
        if (d < 1.1) return Rgb(0xEFFF8A);
        if (d < 2.3) return Rgb(0xC8FF6A, 110);
        if (d < 3.4) return Rgb(0xA6E83A, 45);
        return default;
    });

    /// <summary>글자 그림(줄마다 한 행, '.' = 빈칸)을 한 장짜리 그림으로.</summary>
    private static VfxTexture Pattern(string id, string name, string[] rows, Func<char, Color32> color)
        => Frames(id, name, rows[0].Length, rows.Length, 1, (_, x, y) => rows[y][x] == '.' ? default : color(rows[y][x]));

    /// <summary>작은 거품(5×5): 테두리와 왼쪽 위 반짝임.</summary>
    private static VfxTexture SmallBubble() => Pattern(SmallBubbleId, "Small bubble",
    [
        ".###.",
        "#o--#",
        "#---#",
        "#---#",
        ".###.",
    ], c => c switch { '#' => Gray(255, 220), 'o' => Gray(255), _ => Gray(255, 40) });

    /// <summary>거품(8×8): 둥근 테두리, 옅은 안쪽, 왼쪽 위 반사광.</summary>
    private static VfxTexture BigBubble() => Pattern(BigBubbleId, "Bubble",
    [
        "..####..",
        ".#----#.",
        "#-oo---#",
        "#-o----#",
        "#------#",
        "#-----=#",
        ".#--==#.",
        "..####..",
    ], c => c switch { '#' => Gray(255, 230), 'o' => Gray(255), '=' => Gray(255, 110), _ => Gray(255, 36) });

    /// <summary>눈송이(5×5).</summary>
    private static VfxTexture Snowflake() => Pattern(SnowflakeId, "Snowflake",
    [
        "..#..",
        "#.#.#",
        ".###.",
        "#.#.#",
        "..#..",
    ], _ => Gray(255));

    /// <summary>둥근 보호막(33×33): 테두리, 옅은 안쪽, 왼쪽 위 반사광.</summary>
    private static VfxTexture Shield() => Frames(ShieldId, "Shield", 33, 33, 1, (_, x, y) =>
    {
        double dx = x - 16, dy = 16 - y, d = Math.Sqrt(dx * dx + dy * dy), a = Math.Atan2(dy, dx) * (180 / Math.PI);
        if (d > 15.6) return default;
        if (d >= 14.2) return Gray(255, 235);
        if (d >= 13) return Gray(255, 120);
        if (d is >= 10.6 and <= 11.6 && a is >= 105 and <= 165) return Gray(255, 210);
        if (Math.Abs(dx + 5) <= 0.5 && Math.Abs(dy - 9) <= 0.5) return Gray(255, 210);
        return Gray(255, 38);
    });

    /// <summary>빛나는 테 고리(25×25): 밝은 테, 안쪽 반투명, 바깥 옅은 빛.</summary>
    private static VfxTexture Halo() => Frames(HaloId, "Halo", 25, 25, 1, (_, x, y) =>
    {
        double d = Math.Sqrt((x - 12) * (x - 12) + (y - 12) * (y - 12));
        if (d is >= 9.5 and < 11) return Gray(255);
        if (d is >= 8.5 and < 9.5) return Gray(255, 150);
        if (d is >= 11 and < 12.3) return Gray(255, 80);
        return default;
    });
}
