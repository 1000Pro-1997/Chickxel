namespace Chickxel.Core.Vfx;

/// <summary>시드로 정해지는 무작위 수(SplitMix64). 방출기마다 따로 가져 같은 시드면 늘 같은 결과.</summary>
internal struct VfxRandom
{
    private ulong _state;

    public VfxRandom(ulong seed) => _state = seed;

    /// <summary>시드와 갈래 번호를 섞은 시작 값(방출기 차례 등).</summary>
    public static VfxRandom For(int seed, int stream) => new(Mix((ulong)(uint)seed * 0x9E3779B97F4A7C15UL ^ ((ulong)(uint)stream + 1) * 0xD1B54A32D192ED03UL));

    public ulong NextULong()
    {
        ulong z = _state += 0x9E3779B97F4A7C15UL;
        return Mix(z);
    }

    /// <summary>[0, 1).</summary>
    public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

    /// <summary>범위 안 무작위 값. 한 값 범위여도 수 하나를 써서 늘 같은 개수를 소비한다.</summary>
    public double Range(VfxRange r) => r.At(NextDouble());

    /// <summary>[0, n).</summary>
    public int Next(int n) => n <= 1 ? 0 : (int)(NextDouble() * n);

    private static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
