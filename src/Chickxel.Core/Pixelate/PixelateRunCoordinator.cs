using System.Diagnostics;

namespace Chickxel.Core.Pixelate;

/// <summary>돌릴 프리셋 하나: 부른 쪽의 표시(<typeparamref name="T"/>), 시작 설정, 최적화 설정, 격자 단계만인지(<see cref="PixelateOptimizer.RunGrid"/>).</summary>
public sealed record PixelateRunJob<T>(T Spec, PixelateSettings Settings, PixelateOptimizeOptions Options, bool GridOnly = false);

/// <summary>끝난(취소면 그때까지 돈) 프리셋 하나의 최적화: 돌린 것, 바꿔 본 항목, 준비한 원본, 결과.</summary>
public sealed record PixelateRunDone<T>(T Spec, OptimizeParam Params, PixelateSource Source, PixelateOptimizeResult Result);

/// <summary>
/// 프리셋 최적화 여러 개를 배경에서 하나씩 차례로 돌린다(<see cref="PixelateRunJob{T}"/>마다 자기 시작 설정·최적화 설정). 알림은 모두 <c>post</c>로 화면 스레드에 넘기고,
/// 그동안 새로 시작하거나 멈췄으면(<see cref="Generation"/>이 바뀜) 버린다. 프리셋마다 따로 멈출 수 있고(<see cref="CancelCurrent"/>), 모두 멈출 수도 있다(<see cref="CancelAll"/>).
/// 알림을 받은 쪽이 끝을 정리하면 <see cref="End"/>를 부른다.
/// </summary>
public sealed class PixelateRunCoordinator<T>
{
    private readonly Action<Action> _post;
    private CancellationTokenSource? _all;
    /// <summary>돌림마다 따로 멈추는 토큰(프리셋 순서, 모두 <see cref="_all"/>에 이어짐). 돌지 않으면 null.</summary>
    private List<CancellationTokenSource>? _jobs;
    /// <summary>지금 도는 돌림 번호(0부터 — 시작 알림이 화면 스레드에 닿을 때 바뀜).</summary>
    private int _current;

    /// <param name="post">알림을 화면 스레드로 넘기는 방법.</param>
    public PixelateRunCoordinator(Action<Action> post) => _post = post;

    /// <summary>프리셋 하나를 돌리기 시작함(돌림, 번호 0부터, 돌리는 수).</summary>
    public event Action<PixelateRunJob<T>, int, int>? JobStarted;
    /// <summary>프리셋 하나의 원본을 준비함(돌림, 모든 프레임 준비 결과).</summary>
    public event Action<PixelateRunJob<T>, PixelateSource>? SourceReady;
    /// <summary>최적화 진행.</summary>
    public event Action<PixelateOptimizeProgress>? Progress;
    /// <summary>첫 시도 전(또는 뽑아서 찾은 1위를 모든 프레임에 적용하는 중)에 그 프리셋만 멈춤: 결과 없이 건너뛰고 다음 프리셋으로.</summary>
    public event Action<PixelateRunJob<T>>? JobSkipped;
    /// <summary>프리셋 하나가 끝남(멈췄으면 그때까지 찾은 1위).</summary>
    public event Action<PixelateRunDone<T>>? JobDone;
    /// <summary>모두 끝나거나 모두 멈춤: 끝난 프리셋들(순서대로, 없을 수 있음), 돌리려던 수, 걸린 시간.</summary>
    public event Action<IReadOnlyList<PixelateRunDone<T>>, int, TimeSpan>? Finished;
    /// <summary>준비한 원본에 프레임이 없음(남은 프리셋은 돌리지 않음).</summary>
    public event Action? NoSprite;
    /// <summary>준비·최적화 오류(남은 프리셋은 돌리지 않음) — 오류 글.</summary>
    public event Action<string>? Failed;

    /// <summary>돌고 있는지(<see cref="Start"/> 뒤 <see cref="End"/> 전).</summary>
    public bool IsRunning => _all is not null;

    /// <summary>시작·멈춤 차례(이 값이 바뀌면 그 전 돌림의 늦은 알림·결과는 버림).</summary>
    public int Generation { get; private set; }

    /// <summary>
    /// <paramref name="jobs"/>를 배경에서 차례로 돌린다. 원본은 <paramref name="source"/>로 준비한다(배경 지우기·프레임 나누기가 같으면 함께 쓰게 — 작업 스레드에서 부름).
    /// 이미 돌고 있으면 아무것도 하지 않는다. 돌리는 일(작업 스레드)을 돌려준다.
    /// </summary>
    public Task Start(IReadOnlyList<PixelateRunJob<T>> jobs, Func<PixelateSettings, PixelateSource> source)
    {
        if (_all is not null) return Task.CompletedTask;
        var all = _all = new CancellationTokenSource();
        // 프리셋마다 따로 멈출 수 있게(지금 도는 프리셋만 = CancelCurrent, 모두 = CancelAll).
        var jobCts = jobs.Select(_ => CancellationTokenSource.CreateLinkedTokenSource(all.Token)).ToList();
        _jobs = jobCts;
        _current = 0;
        int gen = ++Generation;
        var clock = Stopwatch.StartNew();
        return Task.Run(() =>
        {
            var done = new List<PixelateRunDone<T>>();
            try
            {
                for (int k = 0; k < jobs.Count && !all.IsCancellationRequested; k++)
                {
                    var job = jobs[k];
                    var token = jobCts[k].Token;
                    int index = k;
                    Post(gen, () =>
                    {
                        // 이 프리셋부터 CancelCurrent가 이 돌림을 멈춘다.
                        _current = index;
                        JobStarted?.Invoke(job, index, jobs.Count);
                    });
                    PixelateSource src;
                    PixelateOptimizeResult result;
                    try
                    {
                        src = source(job.Settings);
                        token.ThrowIfCancellationRequested();
                        Post(gen, () => SourceReady?.Invoke(job, src));
                        if (src.Split.Frames.Count == 0)
                        {
                            Post(gen, () => NoSprite?.Invoke());
                            return;
                        }
                        // 도중에 이 프리셋만 멈추면 그때까지 찾은 1위를 돌려준다(멈춤 까닭 = 취소).
                        result = job.GridOnly
                            ? PixelateOptimizer.RunGrid(src, job.Settings, job.Options, p => Post(gen, () => Progress?.Invoke(p)), token)
                            : PixelateOptimizer.Run(src, job.Settings, job.Options, p => Post(gen, () => Progress?.Invoke(p)), token);
                    }
                    catch (OperationCanceledException) when (!all.IsCancellationRequested)
                    {
                        Post(gen, () => JobSkipped?.Invoke(job));
                        continue;
                    }
                    var completed = new PixelateRunDone<T>(job.Spec, job.GridOnly ? job.Options.Params & OptimizeParam.Grid : job.Options.Params, src, result);
                    done.Add(completed);
                    Post(gen, () => JobDone?.Invoke(completed));
                }
                Post(gen, () => Finished?.Invoke(done, jobs.Count, clock.Elapsed));
            }
            catch (OperationCanceledException)
            {
                Post(gen, () => Finished?.Invoke(done, jobs.Count, clock.Elapsed));
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IndexOutOfRangeException or AggregateException)
            {
                var message = ex is AggregateException agg ? agg.Flatten().InnerExceptions[0].Message : ex.Message;
                Post(gen, () => Failed?.Invoke(message));
            }
        });
    }

    /// <summary>지금 도는 프리셋만 멈춘다(그때까지 찾은 1위는 남기고 다음 프리셋으로). 돌림 번호를 모르면 모두 멈춘다.</summary>
    public void CancelCurrent()
    {
        if (_all is null) return;
        if (_jobs is { } jobs && _current >= 0 && _current < jobs.Count) jobs[_current].Cancel();
        else _all.Cancel();
    }

    /// <summary>남은 프리셋까지 모두 멈춘다(그때까지 돈 프리셋의 결과는 <see cref="Finished"/>로 옴).</summary>
    public void CancelAll() => _all?.Cancel();

    /// <summary>돌던 최적화를 멈추고 그 뒤의 알림은 모두 버린다(돌고 있었으면 true — 부른 쪽이 끝을 정리하고 <see cref="End"/>를 부름).</summary>
    public bool Stop()
    {
        if (_all is null) return false;
        _all.Cancel();
        Generation++;
        return true;
    }

    /// <summary>끝 정리: 토큰을 버리고 돌지 않는 상태로.</summary>
    public void End()
    {
        _all?.Dispose();
        _all = null;
        if (_jobs is { } jobs)
            foreach (var c in jobs) c.Dispose();
        _jobs = null;
    }

    private void Post(int gen, Action action) => _post(() => { if (gen == Generation) action(); });
}
