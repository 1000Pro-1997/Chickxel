using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>
/// 기본 파티클 그림(<c>builtin:…</c> id — VFX 파일에 넣지 않고 앱이 만든다, 내보낼 때만 PNG로 씀). 흰색 바탕이라 파티클 색이 그대로 입혀진다.
/// </summary>
public static class VfxBuiltinTextures
{
    public const string Prefix = "builtin:";
    public const string Dot = "builtin:dot";
    /// <summary>효과가 붙은 대상의 지금 그림(잔상 — <see cref="VfxEmitter.Texture"/>). 파일에 그림을 넣지 않는다.</summary>
    public const string Actor = "actor:sprite";

    private static readonly Lazy<IReadOnlyList<VfxTexture>> AllLazy = new(Build);

    /// <summary>기본 그림 모두(목록에 보이는 차례).</summary>
    public static IReadOnlyList<VfxTexture> All => AllLazy.Value;

    public static VfxTexture? Get(string? id) => All.FirstOrDefault(t => t.Id == id);

    private static IReadOnlyList<VfxTexture> Build() =>
    [
        Make("dot", 1, 1, (x, y) => 255),
        Make("pixel", 2, 2, (x, y) => 255),
        Make("circle", 5, 5, (x, y) => Disc(x, y, 5, 2.5) ? 255 : 0),
        Make("soft", 9, 9, (x, y) => Soft(x, y, 9)),
        Make("ring", 9, 9, (x, y) => Ring(x, y, 9, 3.4, 4.6) ? 255 : 0),
        Make("square", 4, 4, (x, y) => 255),
        Make("diamond", 5, 5, (x, y) => Math.Abs(x - 2) + Math.Abs(y - 2) <= 2 ? 255 : 0),
        Make("plus", 5, 5, (x, y) => x == 2 || y == 2 ? 255 : 0),
        Make("star", 7, 7, (x, y) => x == 3 || y == 3 || (Math.Abs(x - 3) == 1 && Math.Abs(y - 3) == 1) ? (x == 3 && y == 3 ? 255 : Math.Abs(x - 3) + Math.Abs(y - 3) <= 2 ? 255 : 150) : 0),
        Make("spark", 7, 3, (x, y) => y == 1 ? 255 : x is >= 2 and <= 4 ? 140 : 0),
        Make("streak", 8, 1, (x, y) => (byte)(80 + 175 * x / 7)),
        Make("shard", 3, 6, (x, y) => (x == 1 && y < 6) || (y is >= 2 and <= 3) ? 255 : 0),
        Make("smoke", 12, 12, Smoke),
        Make("flame", 7, 10, Flame),
        Make("bubble", 7, 7, (x, y) => Ring(x, y, 7, 2.3, 3.5) ? 255 : x == 2 && y == 2 ? 255 : 0),
        Make("leaf", 6, 4, (x, y) => (x + y) is >= 2 and <= 6 && Math.Abs(x - 2.5) + Math.Abs(y - 1.5) * 1.6 <= 3.2 ? 255 : 0),
        Make("drop", 1, 4, (x, y) => (byte)(110 + 145 * y / 3)),
        Make("flake", 5, 5, (x, y) => (x == 2 || y == 2 || x == y || x + y == 4) && !(x == 2 && y == 2 && false) ? ((x + y) % 2 == 0 ? 255 : 0) : 0),
        Make("slash", 24, 24, Slash),
        Make("bolt", 8, 16, Bolt),
    ];

    private static VfxTexture Make(string name, int w, int h, Func<int, int, int> alpha)
    {
        var img = new PixelImage(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int a = Math.Clamp(alpha(x, y), 0, 255);
                if (a > 0) img.Pixels[y * w + x] = new Color32(255, 255, 255, (byte)a);
            }
        return new VfxTexture { Id = Prefix + name, Name = name, FrameWidth = w, FrameHeight = h, Sheet = img };
    }

    private static bool Disc(int x, int y, int size, double r)
    {
        double c = (size - 1) / 2.0, dx = x - c, dy = y - c;
        return dx * dx + dy * dy <= r * r;
    }

    private static bool Ring(int x, int y, int size, double r0, double r1)
    {
        double c = (size - 1) / 2.0, d = Math.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
        return d >= r0 - 0.5 && d <= r1 - 0.5;
    }

    private static int Soft(int x, int y, int size)
    {
        double c = (size - 1) / 2.0, d = Math.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / (c + 0.5);
        if (d >= 1) return 0;
        // 4단계로 끊은 부드러운 원(픽셀아트 느낌)
        double a = 1 - d * d;
        return (int)(Math.Ceiling(a * 4) / 4 * 255);
    }

    private static int Smoke(int x, int y)
    {
        // 세 겹친 원 덩이
        bool In(double cx, double cy, double r) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;
        if (!(In(4.5, 6.5, 4) || In(7.5, 5.5, 3.6) || In(6, 3.5, 3))) return 0;
        bool shade = In(7.8, 8.2, 3.2) && !In(5.5, 4.5, 3);
        return shade ? 170 : 255;
    }

    private static int Flame(int x, int y)
    {
        // 아래가 둥글고 위가 뾰족한 불꽃 혀
        double t = y / 9.0, half = 3.2 * Math.Sin(Math.PI * Math.Pow(t, 0.75));
        double cx = 3 + 0.6 * (1 - t);
        if (Math.Abs(x - cx) > half) return 0;
        return Math.Abs(x - cx) < half * 0.45 && t > 0.35 ? 255 : 200;
    }

    private static int Slash(int x, int y)
    {
        // 초승달 모양 베기 호(오른쪽이 두껍고 끝이 가늘다)
        double c = 11.5, dx = x - c, dy = y - c, d = Math.Sqrt(dx * dx + dy * dy);
        double ang = Math.Atan2(dy, dx); // -π~π, 0 = 오른쪽
        if (ang < -Math.PI * 0.62 || ang > Math.PI * 0.62) return 0;
        double k = Math.Cos(ang / 0.62 * Math.PI / 2); // 가운데 1, 끝 0
        double outer = 11.5, inner = outer - 1 - 4.5 * k;
        if (d > outer || d < inner) return 0;
        return d > outer - 1.6 ? 255 : (int)(110 + 120 * k);
    }

    private static int Bolt(int x, int y)
    {
        int[] path = [4, 5, 5, 6, 5, 4, 3, 2, 3, 4, 4, 3, 2, 2, 1, 1];
        int px = path[y];
        return x == px ? 255 : Math.Abs(x - px) == 1 ? 110 : 0;
    }
}
