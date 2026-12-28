namespace Chickxel.Core.Vfx;

/// <summary>
/// 흔들림에 쓰는 매끈한 그라디언트 노이즈(Perlin 개선판, 3차원 — x·y는 자리, z는 시간). 값은 대략 −1~1.
/// </summary>
internal static class VfxNoise
{
    private static readonly byte[] Perm = BuildPerm();

    private static byte[] BuildPerm()
    {
        var p = new byte[512];
        for (int i = 0; i < 256; i++) p[i] = (byte)i;
        var rng = new VfxRandom(0x5EEDF00DUL);
        for (int i = 255; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (p[i], p[j]) = (p[j], p[i]);
        }
        for (int i = 0; i < 256; i++) p[256 + i] = p[i];
        return p;
    }

    public static double Sample(double x, double y, double z)
    {
        double fx = Math.Floor(x), fy = Math.Floor(y), fz = Math.Floor(z);
        int X = (int)(long)fx & 255, Y = (int)(long)fy & 255, Z = (int)(long)fz & 255;
        x -= fx; y -= fy; z -= fz;
        double u = Fade(x), v = Fade(y), w = Fade(z);
        var p = Perm;
        int a = p[X] + Y, aa = p[a] + Z, ab = p[a + 1] + Z;
        int b = p[X + 1] + Y, ba = p[b] + Z, bb = p[b + 1] + Z;
        return Lerp(w,
            Lerp(v, Lerp(u, Grad(p[aa], x, y, z), Grad(p[ba], x - 1, y, z)),
                    Lerp(u, Grad(p[ab], x, y - 1, z), Grad(p[bb], x - 1, y - 1, z))),
            Lerp(v, Lerp(u, Grad(p[aa + 1], x, y, z - 1), Grad(p[ba + 1], x - 1, y, z - 1)),
                    Lerp(u, Grad(p[ab + 1], x, y - 1, z - 1), Grad(p[bb + 1], x - 1, y - 1, z - 1))));
    }

    private static double Fade(double t) => t * t * t * (t * (t * 6 - 15) + 10);

    private static double Lerp(double t, double a, double b) => a + t * (b - a);

    private static double Grad(int hash, double x, double y, double z)
    {
        int h = hash & 15;
        double u = h < 8 ? x : y, v = h < 4 ? y : h is 12 or 14 ? x : z;
        return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
    }
}
