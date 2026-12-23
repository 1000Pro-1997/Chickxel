using System.Runtime;

namespace Chickxel.Core.Edit;

/// <summary>
/// 화면 계산의 메모리·속도 조절(환경 설정 › 성능). 앱이 시작할 때와 설정을 바꿀 때 넣고, 계산하는 쪽이 읽는다(아무 스레드에서나).
/// 어느 값이든 결과 그림은 같다 — 메모리를 얼마나 오래 쥐는지, 몇 개를 동시에 계산하는지, 밀려난 결과를 디스크에 둘지만 바뀐다.
/// </summary>
public static class RenderTuning
{
    /// <summary>
    /// 스크립트 효과(빠른 경로)가 프레임마다 새로 잡던 큰 숫자 배열을 호출이 끝나면 거둬 다음 호출에 다시 준다(<c>FastArrayPool</c>).
    /// 끄면 예전처럼 매번 새로 잡고 GC에 맡긴다(모아 둔 것도 버림).
    /// </summary>
    public static bool ReuseArrays
    {
        get => s_reuseArrays;
        set
        {
            s_reuseArrays = value;
            if (!value) Scripting.Fast.FastArrayPool.Clear();
        }
    }

    private static volatile bool s_reuseArrays = true;

    /// <summary>계산이 멈춘 뒤 남은 메모리를 운영체제에 돌려줄지(<see cref="Release"/> — 큰 객체 영역까지 모아 정리).</summary>
    public static bool ReleaseMemory { get; set; } = true;

    /// <summary>동시에 계산할 작업 수(0 = 자동 — <see cref="AutoWorkers"/>).</summary>
    public static int WorkerSetting { get; set; }

    /// <summary>메모리 예산에서 밀려난 프레임 결과를 디스크(임시 폴더)에 두고 다시 쓸지(<see cref="RenderDiskCache"/>). 끄면 둔 것도 지운다.</summary>
    public static bool DiskCache
    {
        get => s_diskCache;
        set
        {
            s_diskCache = value;
            if (!value) RenderDiskCache.Shared.Clear();
        }
    }

    private static volatile bool s_diskCache = true;

    /// <summary>디스크 캐시 용량 상한(MB, 넘으면 오래된 것부터 지움).</summary>
    public static int DiskCacheMegabytes { get; set; } = DefaultDiskCacheMegabytes;

    public const int DefaultDiskCacheMegabytes = 2048, MinDiskCacheMegabytes = 64, MaxDiskCacheMegabytes = 100_000;

    /// <summary>값이 바뀜(설정 창을 닫음). 계산하는 쪽이 작업 수 등을 다시 읽는다.</summary>
    public static event Action? Changed;

    public static void NotifyChanged() => Changed?.Invoke();

    /// <summary>이 컴퓨터의 메모리(GC가 보는 물리 메모리 또는 컨테이너 한도, 모르면 8GB).</summary>
    public static long MachineMemory
    {
        get
        {
            long available = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            return available > 0 ? available : 8L << 30;
        }
    }

    /// <summary>작업 수 설정의 최댓값(논리 코어 수).</summary>
    public static int MaxWorkers => Math.Max(1, Environment.ProcessorCount);

    /// <summary>
    /// 자동 작업 수: 코어 절반(효과가 안에서 여러 코어를 같이 쓰므로)과 메모리 2GB마다 하나 중 작은 것(1 이상). 작업 하나가 큰 그림 계산에
    /// 수백 MB를 잡을 수 있어(442² 프레임에 스크립트 효과 둘 — 작업당 약 100MB, <c>측정/2026-12-24-화면-계산-메모리.md</c>) 메모리가 적은 컴퓨터에서
    /// 동시에 너무 많이 잡지 않게 한다. 16코어·64GB = 8, 8코어·8GB = 4, 4GB = 2.
    /// </summary>
    public static int AutoWorkers(int processors, long memory)
        => Math.Max(1, Math.Min(processors / 2, (int)Math.Min(int.MaxValue, memory / (2L << 30))));

    /// <summary>지금 쓸 작업 수(설정값, 0이면 <see cref="AutoWorkers"/>).</summary>
    public static int Workers => WorkerSetting > 0 ? Math.Min(WorkerSetting, MaxWorkers) : AutoWorkers(Environment.ProcessorCount, MachineMemory);

    /// <summary>다시 쓰려고 모아 두는 숫자 배열의 상한: 메모리의 1/32(64MB~512MB).</summary>
    public static long ArrayPoolBytes => Math.Clamp(MachineMemory / 32, 64L << 20, 512L << 20);

    /// <summary>
    /// 모아 둔 배열을 비우고 GC를 모두 돌려(큰 객체 영역도 모아 정리, 끝내기를 기다린 비트맵 등도 거둠) 남은 메모리를 운영체제에 돌려준다.
    /// 모든 스레드가 잠깐 멈추므로 계산이 멈추고 잠시 뒤 작업 스레드에서 부른다. <see cref="ReleaseMemory"/>를 보지 않는다(부르는 쪽이 정함).
    /// </summary>
    public static void Release()
    {
        Scripting.Fast.FastArrayPool.Clear();
        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
    }
}
