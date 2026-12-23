using System.Diagnostics;
using Chickxel.Core.Edit;

namespace Chickxel.App;

/// <summary>
/// 계산이 멈추면 남은 메모리를 운영체제에 돌려준다(환경 설정 › 성능 › 메모리 돌려주기 — <see cref="RenderTuning.ReleaseMemory"/>).
/// 램이 넉넉하면 .NET은 다 쓴 큰 배열·비트맵을 서둘러 거두지 않아 앱 메모리가 계산한 만큼 부풀어 남는다. 마지막 계산이 끝나고
/// <see cref="Delay"/> 동안 새 계산이 없고 쥔 메모리가 <see cref="Threshold"/>를 넘으면 작업 스레드에서 <see cref="RenderTuning.Release"/>를 부른다.
/// 정리하는 동안 모든 스레드가 잠깐 멈추므로 <see cref="MinInterval"/>에 한 번까지만. UI 스레드에서만 부른다.
/// </summary>
internal static class RenderMemory
{
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan MinInterval = TimeSpan.FromSeconds(10);
    private const long Threshold = 512L << 20;

    private static DispatcherTimer? s_timer;
    private static long s_last;
    private static int s_running;

    /// <summary>계산 작업이 모두 끝났다(어느 편집 상태든): 잠시 뒤 정리를 맡긴다. 그 전에 또 부르면 기다림을 처음부터.</summary>
    public static void RequestRelease()
    {
        if (!RenderTuning.ReleaseMemory) return;
        var timer = s_timer ??= CreateTimer();
        timer.Stop();
        timer.Start();
    }

    private static DispatcherTimer CreateTimer()
    {
        var timer = new DispatcherTimer { Interval = Delay };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!RenderTuning.ReleaseMemory || s_last != 0 && Stopwatch.GetElapsedTime(s_last) < MinInterval) return;
            if (Held() < Threshold || Interlocked.Exchange(ref s_running, 1) != 0) return;
            s_last = Stopwatch.GetTimestamp();
            Task.Run(() =>
            {
                try
                {
                    RenderTuning.Release();
                }
                finally
                {
                    Volatile.Write(ref s_running, 0);
                }
            });
        };
        return timer;
    }

    // 앱이 쥔 메모리: GC가 잡은 것과 프로세스 전용 메모리(비트맵처럼 .NET 밖에 잡은 것 포함) 중 큰 것
    private static long Held()
    {
        using var process = Process.GetCurrentProcess();
        return Math.Max(GC.GetGCMemoryInfo().TotalCommittedBytes, process.PrivateMemorySize64 - (256L << 20));
    }
}
