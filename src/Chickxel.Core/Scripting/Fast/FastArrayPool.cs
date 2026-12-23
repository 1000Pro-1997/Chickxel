using Chickxel.Core.Edit;

namespace Chickxel.Core.Scripting.Fast;

/// <summary>
/// 빠른 경로 render 한 번이 만든 큰 숫자 배열(<c>new Float64Array(n)</c>, <c>img.data.slice()</c>, <c>ctx.frameSource</c> 사본 등)을 호출이 끝나면 거둬
/// 다음 호출에 다시 준다(<see cref="RenderTuning.ReuseArrays"/>). 빠른 경로에서 배열은 render 안의 지역 변수에만 담기고(맨 위에는 숫자·함수만, 함수는
/// 배열을 돌려주지 못함 — <see cref="FastCompiler"/>) 호출 밖으로 나가지 않으므로, 끝난 호출의 배열은 어디서도 읽지 않는다.
/// 큰 그림에서 프레임마다 수십 MB씩 큰 객체 영역에 새로 잡던 것이 없어져 GC(2세대)가 덜 돈다.
/// 길이가 같은 것만 다시 주고(스크립트가 <c>length</c>를 읽음) 새 배열처럼 0으로 채운다(다 덮어쓰는 곳은 건너뜀). 모아 두는 양은
/// <see cref="RenderTuning.ArrayPoolBytes"/>까지이고, 다른 길이가 자리를 막으면 그것부터 버린다.
/// </summary>
internal static class FastArrayPool
{
    // 작은 배열은 GC가 싸게 거두므로 모으지 않는다(큰 객체 영역 = 85,000바이트 이상)
    internal const int MinLength = 85_000 / sizeof(double);

    private static readonly object s_lock = new();
    private static readonly Dictionary<int, Stack<double[]>> s_free = new();
    private static long s_bytes;

    /// <summary>지금 모아 둔 바이트.</summary>
    public static long Bytes
    {
        get { lock (s_lock) return s_bytes; }
    }

    /// <summary>길이 <paramref name="length"/>인 배열: 모아 둔 것이 있으면 그것(<paramref name="clear"/>면 0으로 채움), 없으면 새 배열.</summary>
    public static double[] Rent(int length, bool clear)
    {
        if (length >= MinLength && RenderTuning.ReuseArrays)
        {
            double[]? found = null;
            lock (s_lock)
                if (s_free.TryGetValue(length, out var stack) && stack.TryPop(out found))
                    s_bytes -= (long)length * sizeof(double);
            if (found is not null)
            {
                if (clear) Array.Clear(found);
                return found;
            }
        }
        return new double[length];
    }

    /// <summary>끝난 호출이 빌린 배열을 돌려받는다(상한을 넘는 것은 GC에 맡김).</summary>
    public static void Return(List<double[]> arrays)
    {
        if (!RenderTuning.ReuseArrays) return;
        long cap = RenderTuning.ArrayPoolBytes;
        lock (s_lock)
            foreach (var array in arrays)
            {
                if (array.Length < MinLength) continue;
                long bytes = (long)array.Length * sizeof(double);
                if (s_bytes + bytes > cap) DropOtherLengths(array.Length);
                if (s_bytes + bytes > cap) continue;
                if (!s_free.TryGetValue(array.Length, out var stack)) s_free[array.Length] = stack = new();
                stack.Push(array);
                s_bytes += bytes;
            }
    }

    /// <summary>모아 둔 배열을 모두 버린다(<see cref="RenderTuning.Release"/>, 설정을 끔).</summary>
    public static void Clear()
    {
        lock (s_lock)
        {
            s_free.Clear();
            s_bytes = 0;
        }
    }

    // 그림 크기가 바뀌면 예전 길이가 자리를 막지 않게(s_lock 안에서)
    private static void DropOtherLengths(int keep)
    {
        foreach (var (length, stack) in s_free)
        {
            if (length == keep) continue;
            s_bytes -= (long)length * sizeof(double) * stack.Count;
            stack.Clear();
        }
    }
}
