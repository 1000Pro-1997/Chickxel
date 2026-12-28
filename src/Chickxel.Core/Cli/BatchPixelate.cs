using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Cli;

/// <summary>픽셀로 정리 결과를 쓸 형식.</summary>
public enum PixelateOutputFormat
{
    /// <summary>PNG(한 프레임이면 <c>{이름}.png</c>, 여러 프레임이면 <c>{이름}_001.png</c> …).</summary>
    Png,
    /// <summary>프로젝트 파일(<c>{이름}.chickxel</c> — 레이어 하나, 프레임마다 한 장).</summary>
    Chickxel,
}

/// <summary>일괄 픽셀로 정리 설정.</summary>
public sealed record BatchPixelateOptions
{
    /// <summary>결과 폴더. null이면 원본 옆의 <see cref="BatchPixelate.DefaultFolderName"/> 폴더.</summary>
    public string? OutFolder { get; init; }
    public PixelateOutputFormat Format { get; init; } = PixelateOutputFormat.Png;
    /// <summary>쓰지 않고 만들 파일만 알린다(정리는 돌리지 않음 — 프레임 수를 몰라 PNG는 한 장일 때의 이름).</summary>
    public bool DryRun { get; init; }
}

/// <summary>돌릴 프리셋 하나(앱이 프리셋 목록·파일에서 풀어 넘김): 이름, 시작 단계 설정, 자동 최적화 설정(바꿔 볼 항목이 없으면 설정 그대로 한 번).</summary>
public sealed record PixelatePresetSpec(string Name, PixelateSettings Start, PixelateOptimizeOptions Options);

/// <summary>
/// 정리할 원본(앱이 그림 파일을 풀어 넘김). <paramref name="Frames"/>가 2 이상이면 같은 크기 프레임을 가로 <paramref name="Columns"/> × 세로 <paramref name="Rows"/> 칸에
/// 행 우선으로 이어 붙인 그림이고, 프레임 나누기를 그 격자로 한다(픽셀로 정리 창이 움직이는 그림을 넣을 때와 같음).
/// </summary>
/// <param name="TotalFrames">원본 파일의 프레임 수(이어 붙인 그림에 다 넣지 못했으면 <paramref name="Frames"/>보다 큼 — 알림용, 0이면 모름).</param>
public sealed record PixelateBatchSource(PixelImage Image, int Frames = 1, int Columns = 1, int Rows = 1, int TotalFrames = 0);

/// <summary>
/// 일괄 픽셀로 정리를 부르는 쪽이 넘기는 것: 그림 파일 풀기(풀 수 없으면 null, 파일을 열 수 없으면 IO 예외), 프로젝트 파일로 쓸 때의 프레임 길이(ms)와
/// 이 설치의 경로 암호.
/// </summary>
public sealed record BatchPixelateHost(Func<string, PixelateBatchSource?> Decode, int FrameDurationMs = Frame.DefaultDurationMs, LocalPathCipher? Cipher = null);

/// <summary>
/// 창 없이 그림 파일들을 픽셀로 정리 프리셋 하나로 바꾼다 — 픽셀로 정리 창의 '정리하기'와 같은 길: 프리셋의 시작 설정으로 원본을 준비해 프레임을 나누고,
/// 그 나눈 자리 그대로 프리셋의 자동 최적화(최적화하는 칸이 없으면 설정 그대로 한 번)를 돌려 1위 결과를 쓴다. 원본 파일은 바꾸지 않는다.
/// </summary>
public static class BatchPixelate
{
    /// <summary>결과 폴더를 주지 않았을 때 원본 옆에 만드는 폴더 이름.</summary>
    public const string DefaultFolderName = "pixelated";

    /// <summary>정리할 수 있는 그림인지(ffmpeg 없이 푸는 그림 파일).</summary>
    public static bool IsSource(string path) => MediaFormats.IsRaster(path);

    /// <summary>
    /// 파일·폴더 입력을 그림 목록으로 편다(폴더는 그림만 이름순, <paramref name="recursive"/>면 하위 폴더까지). 결과 폴더(<paramref name="outFolder"/> 또는
    /// 원본 옆 <see cref="DefaultFolderName"/>) 안의 그림은 뺀다 — 다시 돌려도 지난 결과를 원본으로 읽지 않게. 없는 경로는 <paramref name="missing"/>에.
    /// </summary>
    public static List<BatchInput> Find(IEnumerable<string> inputs, bool recursive, string? outFolder, List<string> missing)
    {
        var list = BatchPaths.Expand(inputs, recursive, IsSource, missing, outFolder);
        if (outFolder is null) list.RemoveAll(i => i.Root is not null && InDefaultFolder(i));
        return list;
    }

    private static bool InDefaultFolder(BatchInput input)
        => Path.GetRelativePath(input.Root!, input.Path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[..^1]
            .Contains(DefaultFolderName, StringComparer.OrdinalIgnoreCase);

    /// <summary>입력을 차례로 정리한다. 원본을 덮어쓰게 되거나 이번 실행의 다른 입력과 결과 파일이 겹치면 그 입력은 실패로 적는다.</summary>
    public static BatchResult Run(IReadOnlyList<BatchInput> inputs, PixelatePresetSpec preset, BatchPixelateOptions options, BatchPixelateHost host,
        IBatchObserver? observer = null, CancellationToken token = default)
    {
        var items = new List<BatchItemResult>(inputs.Count);
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < inputs.Count && !token.IsCancellationRequested; i++)
        {
            var work = new WorkProgress();
            observer?.Started(i, inputs.Count, inputs[i].Path, work);
            BatchItemResult result;
            try
            {
                result = One(inputs[i], preset, options, host, claimed, work, token);
            }
            catch (OperationCanceledException)
            {
                result = new BatchItemResult(inputs[i].Path, BatchItemStatus.Cancelled, [], [], []);
            }
            catch (Exception ex) when (BatchPaths.IsItemFailure(ex) || ex is IndexOutOfRangeException or AggregateException or OutOfMemoryException)
            {
                // 준비·최적화 오류(픽셀로 정리 창이 알리는 것과 같은 종류), 너무 큰 그림(메모리 부족 — 그 파일만 실패로 적고 다음 파일로)
                var message = ex is AggregateException agg ? agg.Flatten().InnerExceptions[0].Message : ex.Message;
                result = BatchItemResult.Fail(inputs[i].Path, message);
            }
            items.Add(result);
            observer?.Finished(i, inputs.Count, result);
        }
        return new BatchResult(items, token.IsCancellationRequested);
    }

    private static BatchItemResult One(BatchInput input, PixelatePresetSpec preset, BatchPixelateOptions o, BatchPixelateHost host, HashSet<string> claimed,
        WorkProgress work, CancellationToken token)
    {
        var folder = BatchPaths.OutFolderFor(input, o.OutFolder) ?? Path.Combine(Path.GetDirectoryName(input.Path)!, DefaultFolderName);
        var name = FileNames.Stem(input.Path);
        string OutPath(string file) => Path.Combine(folder, file);
        string project = OutPath(name + SpriteProject.FileExtension), single = OutPath(name + ".png");
        if (o.DryRun)
        {
            var planned = o.Format == PixelateOutputFormat.Chickxel ? project : single;
            return Guard(input, claimed, [planned]) ?? new BatchItemResult(input.Path, BatchItemStatus.Planned, [planned], [], []);
        }

        if (host.Decode(input.Path) is not { } source) return BatchItemResult.Fail(input.Path, DomainStrings.Cli_Error_UnreadableImage);
        List<string> warnings = source.TotalFrames > source.Frames ? [DomainStrings.FormatCli_Warn_FramesTrimmed(used: source.Frames, total: source.TotalFrames)] : [];
        var start = preset.Start;
        if (source.Frames > 1)
            start = start with { Frames = start.Frames with { Mode = FrameSplitMode.Grid, Columns = source.Columns, Rows = source.Rows, ManualRegions = null, SourceFrames = source.Frames } };
        // 처음 준비가 나눈 자리를 적용한 나누기로 삼고 그 자리 그대로 돌린다(픽셀로 정리 창과 같은 차례).
        var session = new PixelateSourceSession();
        var prepared = session.Get(source.Image, start);
        token.ThrowIfCancellationRequested();
        if (prepared.Split.Frames.Count == 0) return BatchItemResult.Fail(input.Path, DomainStrings.Cli_Error_NoSprite);
        session.SetPrepared(prepared);
        var settings = session.WithAppliedFrames(start);

        PixelateResult best;
        using (var stage = work.Begin(Math.Max(1, preset.Options.MaxTrials)))
        {
            int done = 0;
            best = PixelateOptimizer.Run(session.Get(source.Image, settings), settings, preset.Options, p =>
            {
                // 진행 알림은 작업 스레드 여럿에서 온다
                int before = Interlocked.Exchange(ref done, p.Done);
                if (p.Done > before) stage.Step(p.Done - before);
            }, token).Best.Result;
        }
        token.ThrowIfCancellationRequested();
        if (best.Failed)
            return BatchItemResult.Fail(input.Path, best.Failure switch
            {
                PixelateFailure.Empty => DomainStrings.Cli_Pixelate_Empty,
                PixelateFailure.NearlyEmpty => DomainStrings.Cli_Pixelate_NearlyEmpty,
                PixelateFailure.OneColor => DomainStrings.Cli_Pixelate_OneColor,
                _ => DomainStrings.Cli_Pixelate_TooSmall,
            });
        var frames = best.CommonFrames();
        if (frames.Count == 0) return BatchItemResult.Fail(input.Path, DomainStrings.Cli_Error_NoSprite);

        IReadOnlyList<string> files = o.Format == PixelateOutputFormat.Chickxel ? [project]
            : frames.Count == 1 ? [single]
            : [.. Enumerable.Range(0, frames.Count).Select(i => OutPath(AnimationExportWriter.FrameFileName(name, i)))];
        if (Guard(input, claimed, files) is { } refused) return refused;
        Directory.CreateDirectory(folder);
        if (o.Format == PixelateOutputFormat.Chickxel)
        {
            var doc = SpriteProject.FromFrames([.. frames.Select(f => f.Clone())], [.. Enumerable.Repeat(Math.Max(1, host.FrameDurationMs), frames.Count)], name);
            ProjectIO.Save(doc, project, host.Cipher);
        }
        else
            for (int i = 0; i < frames.Count; i++) PngIO.Save(frames[i], files[i]);
        return new BatchItemResult(input.Path, BatchItemStatus.Done, files, [], warnings);
    }

    /// <summary>쓸 파일이 원본 자신이거나 이번 실행의 다른 입력이 만든 파일이면 실패 결과(쓰지 않음), 아니면 적어 두고 null.</summary>
    private static BatchItemResult? Guard(BatchInput input, HashSet<string> claimed, IReadOnlyList<string> files)
    {
        if (files.Any(f => string.Equals(f, input.Path, StringComparison.OrdinalIgnoreCase)))
            return BatchItemResult.Fail(input.Path, DomainStrings.Cli_Error_WouldOverwriteSource);
        return BatchExport.Claim(claimed, files) is { } taken ? BatchItemResult.Fail(input.Path, DomainStrings.FormatCli_Error_Collision(name: taken)) : null;
    }
}
