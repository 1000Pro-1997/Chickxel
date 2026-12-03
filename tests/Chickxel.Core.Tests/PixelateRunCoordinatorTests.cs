using System.Collections.Concurrent;
using System.Drawing;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;
using Xunit;

namespace Chickxel.Core.Tests;

public class PixelateRunCoordinatorTests
{
    /// <summary>32×32 불투명 바둑판(8px 칸, 두 색).</summary>
    private static PixelImage Blocks()
    {
        var img = new PixelImage(32, 32);
        for (int by = 0; by < 4; by++)
            for (int bx = 0; bx < 4; bx++)
                img.FillRect(new Rectangle(bx * 8, by * 8, 8, 8), (bx + by) % 2 == 0 ? new Color32(200, 40, 40) : new Color32(40, 60, 180));
        return img;
    }

    private static readonly PixelateSettings Start = new()
    {
        Background = new BackgroundSettings { Mode = BackgroundMode.None },
        Frames = new FrameSettings { Mode = FrameSplitMode.Single },
        Cleanup = new CleanupSettings { OutlineFit = OutlineFit.Off },
    };

    /// <summary>바꿔 볼 항목 없이 시작 설정 한 번(설정 그대로).</summary>
    private static readonly PixelateOptimizeOptions AsIs = new() { Params = OptimizeParam.None, MaxTrials = 1, MaxTime = TimeSpan.FromSeconds(60) };

    /// <summary>알림을 모아 두었다가 <see cref="Pump"/>로 한꺼번에 돌리는 화면 스레드 흉내와, 받은 알림 기록.</summary>
    private sealed class Harness
    {
        private readonly ConcurrentQueue<Action> _queue = new();
        public readonly List<string> Log = [];
        public readonly List<PixelateRunDone<string>> Done = [];
        public IReadOnlyList<PixelateRunDone<string>>? Finished;
        public int FinishedCount;
        public PixelateRunCoordinator<string> Runner { get; }

        public Harness()
        {
            Runner = new PixelateRunCoordinator<string>(_queue.Enqueue);
            Runner.JobStarted += (job, index, count) => Log.Add($"start {job.Spec} {index}/{count}");
            Runner.SourceReady += (job, _) => Log.Add($"source {job.Spec}");
            Runner.JobSkipped += job => Log.Add($"skip {job.Spec}");
            Runner.JobDone += run =>
            {
                Log.Add($"done {run.Spec}");
                Done.Add(run);
            };
            Runner.Finished += (runs, count, _) =>
            {
                Log.Add($"finished {runs.Count}/{count}");
                Finished = runs;
                FinishedCount = count;
            };
            Runner.NoSprite += () => Log.Add("nosprite");
            Runner.Failed += message => Log.Add($"failed {message}");
        }

        public void Pump()
        {
            while (_queue.TryDequeue(out var action)) action();
        }
    }

    /// <summary>
    /// 프리셋을 순서대로 돌려 하나씩 알리고 마지막에 모두 넘긴다(같은 결과 객체). 격자 단계만 돌린 것은 바꿔 본 항목이 격자만이고,
    /// 배경·나누기가 같은 프리셋은 준비한 원본을 함께 쓴다.
    /// </summary>
    [Fact]
    public async Task RunsJobsInOrderAndReportsEach()
    {
        var h = new Harness();
        var session = new PixelateSourceSession();
        var image = Blocks();
        var gridOptions = AsIs with { Params = OptimizeParam.Grid | OptimizeParam.Colors, MaxTrials = 2 };
        await h.Runner.Start([new("a", Start, AsIs), new("b", Start, gridOptions, GridOnly: true)], s => session.Get(image, s));
        Assert.True(h.Runner.IsRunning);
        h.Pump();

        Assert.Equal(["start a 0/2", "source a", "done a", "start b 1/2", "source b", "done b", "finished 2/2"], h.Log);
        Assert.Equal(2, h.Finished!.Count);
        Assert.Same(h.Done[0], h.Finished[0]);
        Assert.Same(h.Done[1], h.Finished[1]);
        Assert.Equal(OptimizeParam.None, h.Finished[0].Params);
        Assert.Equal(OptimizeParam.Grid, h.Finished[1].Params);
        Assert.Same(h.Finished[0].Source, h.Finished[1].Source);

        h.Runner.End();
        Assert.False(h.Runner.IsRunning);
    }

    /// <summary>멈추면(Stop) 그 돌림의 늦은 알림은 모두 버린다.</summary>
    [Fact]
    public async Task StopDropsLateNotifications()
    {
        var h = new Harness();
        var image = Blocks();
        var task = h.Runner.Start([new("a", Start, AsIs), new("b", Start, AsIs)], s => PixelateSource.Prepare(image, s));
        int gen = h.Runner.Generation;
        Assert.True(h.Runner.Stop());
        Assert.Equal(gen + 1, h.Runner.Generation);
        await task;
        h.Pump();

        Assert.Empty(h.Log);
        h.Runner.End();
        Assert.False(h.Runner.Stop());
    }

    /// <summary>지금 도는 프리셋만 첫 시도 전에 멈추면 결과 없이 건너뛰고 다음 프리셋을 돌린다.</summary>
    [Fact]
    public async Task CancelCurrentSkipsJobBeforeFirstTrial()
    {
        var h = new Harness();
        var image = Blocks();
        int calls = 0;
        await h.Runner.Start([new("a", Start, AsIs), new("b", Start, AsIs)], s =>
        {
            if (++calls == 1) h.Runner.CancelCurrent();
            return PixelateSource.Prepare(image, s);
        });
        h.Pump();

        Assert.Equal(["start a 0/2", "skip a", "start b 1/2", "source b", "done b", "finished 1/2"], h.Log);
        Assert.Equal("b", Assert.Single(h.Finished!).Spec);
        Assert.Equal(2, h.FinishedCount);
    }

    /// <summary>모두 멈추면 남은 프리셋은 돌리지 않고 그때까지 끝난 프리셋만 넘긴다.</summary>
    [Fact]
    public async Task CancelAllFinishesWithCompletedJobs()
    {
        var h = new Harness();
        var image = Blocks();
        int calls = 0;
        await h.Runner.Start([new("a", Start, AsIs), new("b", Start, AsIs), new("c", Start, AsIs)], s =>
        {
            if (++calls == 2) h.Runner.CancelAll();
            return PixelateSource.Prepare(image, s);
        });
        h.Pump();

        Assert.Equal(["start a 0/3", "source a", "done a", "start b 1/3", "finished 1/3"], h.Log);
        Assert.Equal("a", Assert.Single(h.Finished!).Spec);
    }

    /// <summary>준비한 원본에 프레임이 없으면 알리고 남은 프리셋은 돌리지 않는다(끝 알림 없음).</summary>
    [Fact]
    public async Task NoSpriteStopsRemainingJobs()
    {
        var h = new Harness();
        var empty = new PixelImage(16, 16);
        Assert.Empty(PixelateSource.Prepare(empty, Start).Split.Frames);
        await h.Runner.Start([new("a", Start, AsIs), new("b", Start, AsIs)], s => PixelateSource.Prepare(empty, s));
        h.Pump();

        Assert.Equal(["start a 0/2", "source a", "nosprite"], h.Log);
    }

    /// <summary>준비 오류는 그 글로 알리고 남은 프리셋은 돌리지 않는다.</summary>
    [Fact]
    public async Task SourceFailureReportsMessage()
    {
        var h = new Harness();
        await h.Runner.Start([new("a", Start, AsIs), new("b", Start, AsIs)], _ => throw new InvalidOperationException("boom"));
        h.Pump();

        Assert.Equal(["start a 0/2", "failed boom"], h.Log);
    }
}
