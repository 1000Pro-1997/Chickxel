using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Cli;

/// <summary>명령줄 <c>--format</c>이 고르는 내보내기 형식(앱 내보내기 창이 만드는 것들).</summary>
public enum BatchExportFormat
{
    /// <summary>프레임 시트(프로젝트에 저장된 이미지 형식·시트 설정 그대로).</summary>
    Sheet,
    /// <summary>프레임 시트를 PNG·JPG·TGA·BMP로.</summary>
    Png, Jpg, Tga, Bmp,
    /// <summary>레이어 아틀라스.</summary>
    Atlas,
    /// <summary>프레임마다 PNG.</summary>
    Frames,
    Gif,
    Apng,
    /// <summary>MP4 영상(<c>.chickxel-anim</c>만, ffmpeg가 있어야 함).</summary>
    Mp4,
    /// <summary>프레임 시트 + JSON 데이터(Aseprite 형식).</summary>
    Json,
    /// <summary>Unity: 시트 + <c>.meta</c>(+ 프로젝트 설정에 켜 둔 레이어 아틀라스·Sprite Library·프리팹·애니메이션).</summary>
    Unity,
    /// <summary>Godot: 프레임 시트 + SpriteFrames(<c>.tres</c>, 프로젝트 설정에 씬이 켜져 있으면 <c>.tscn</c>도).</summary>
    Godot,
    /// <summary>Godot: 프레임 시트 + SpriteFrames + AnimatedSprite2D 씬.</summary>
    GodotScene,
}

/// <summary><see cref="BatchExportFormat"/>의 명령줄 이름.</summary>
public static class BatchExportFormats
{
    private static readonly (string Name, BatchExportFormat Format)[] Map =
    [
        ("sheet", BatchExportFormat.Sheet), ("png", BatchExportFormat.Png), ("jpg", BatchExportFormat.Jpg), ("tga", BatchExportFormat.Tga),
        ("bmp", BatchExportFormat.Bmp), ("atlas", BatchExportFormat.Atlas), ("frames", BatchExportFormat.Frames), ("gif", BatchExportFormat.Gif),
        ("apng", BatchExportFormat.Apng), ("mp4", BatchExportFormat.Mp4), ("json", BatchExportFormat.Json), ("unity", BatchExportFormat.Unity),
        ("godot", BatchExportFormat.Godot), ("godot-scene", BatchExportFormat.GodotScene),
    ];

    /// <summary>받는 이름들(도움말·오류 글 차례).</summary>
    public static IReadOnlyList<string> Names { get; } = [.. Map.Select(m => m.Name)];

    public static bool TryParse(string text, out BatchExportFormat format)
    {
        var name = text.Equals("jpeg", StringComparison.OrdinalIgnoreCase) ? "jpg" : text;
        int i = Array.FindIndex(Map, m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        format = i < 0 ? default : Map[i].Format;
        return i >= 0;
    }

    public static string NameOf(BatchExportFormat format) => Map.First(m => m.Format == format).Name;

    /// <summary>프로젝트 문서에서 프레임을 차례로 쓰는 형식(GIF·APNG·프레임마다 PNG)인지 — 아니면 시트.</summary>
    public static bool IsAnimation(BatchExportFormat format) => format is BatchExportFormat.Frames or BatchExportFormat.Gif or BatchExportFormat.Apng;

    /// <summary><c>--scale</c>의 최대: 시트 16, GIF·APNG·프레임마다 PNG 10, MP4(애니메이션 문서의 그림 배율) 32.</summary>
    public static int MaxScale(BatchExportFormat format)
        => IsAnimation(format) ? AnimationExport.MaxScale : format == BatchExportFormat.Mp4 ? MaxAnimationScale : SheetOptions.MaxScale;

    /// <summary>애니메이션 문서의 그림 배율 최대(<see cref="AnimSceneFile"/>이 읽는 범위).</summary>
    private const int MaxAnimationScale = 32;
}

/// <summary>일괄 내보내기 설정(명령줄 옵션·일괄 내보내기 창이 채움).</summary>
public sealed record BatchExportOptions
{
    /// <summary>형식 하나만 쓴다. null이면 파일에 저장된 내보내기 목록을 그대로 실행한다.</summary>
    public BatchExportFormat? Format { get; init; }
    /// <summary>결과 폴더. null이면 입력 파일의 폴더. 저장된 목록의 상대 경로와 기본 이름도 이 폴더 기준으로 풀린다.</summary>
    public string? OutFolder { get; init; }
    /// <summary>배율(<see cref="Format"/>이 있을 때만).</summary>
    public int? Scale { get; init; }
    /// <summary>그 태그(애니메이션 문서는 그 이름의 애니메이션)만(<see cref="Format"/>이 있을 때만).</summary>
    public string? Tag { get; init; }
    /// <summary>그 프레임 범위만(1부터, 끝 포함 — <see cref="Format"/>이 있을 때만, 프로젝트 문서만).</summary>
    public (int From, int To)? Frames { get; init; }
    /// <summary>쓰지 않고 만들 파일만 알린다.</summary>
    public bool DryRun { get; init; }
    /// <summary>저장된 경로가 기준 폴더(입력 파일의 폴더 또는 <see cref="OutFolder"/>) 밖을 가리켜도 쓴다. 끄면 그 줄을 건너뛰고 알린다.</summary>
    public bool AllowOutside { get; init; }
    /// <summary>저장된 목록에서 '저장할 때' 표시가 있는 줄만(앱에서 저장할 때 만드는 것과 같음).</summary>
    public bool OnSaveOnly { get; init; }
}

/// <summary>MP4 쓰기(앱이 ffmpeg로 — 그린 프레임, 한 프레임 길이 ms, 경로, 투명한 곳의 바탕색).</summary>
public delegate void Mp4Writer(IReadOnlyList<PixelImage> frames, int frameMs, string path, Color32 background, CancellationToken token);

/// <summary>
/// 일괄 내보내기를 부르는 쪽이 넘기는 것: 프로젝트에 암호화해 적은 경로를 풀 이 설치의 암호(null이면 풀지 않아 그 경로는 기본값),
/// MP4 쓰기(null이면 MP4 줄은 실패로 적음).
/// </summary>
public sealed record BatchExportHost(LocalPathCipher? Cipher = null, Mp4Writer? Mp4 = null);

/// <summary>일괄 내보내기 목록에 보일 파일 하나: 내보내기 목록의 줄 수와 그중 '저장할 때' 줄 수. 읽지 못했으면 <paramref name="Error"/>.</summary>
public sealed record BatchExportInfo(string Path, int Rows, int OnSaveRows, string? Error = null);

/// <summary>
/// 창 없이 프로젝트(<c>.chickxel</c>)와 애니메이션 문서(<c>.chickxel-anim</c>)를 내보낸다 — 명령줄 <c>export</c>와 앱의 폴더 일괄 내보내기가 같이 쓴다.
/// 형식을 주지 않으면 파일에 저장된 내보내기 목록(프로젝트의 시트 + 목록의 줄 모두)을 그대로 실행하고, 형식을 주면 그 형식 하나를 결과 폴더에 쓴다.
/// 파일은 열기만 하고 저장하지 않으며(내보내기 기록을 고치지 않음), 예전 결과 파일을 정리하지도 않는다. 입력 하나가 실패해도 다음 입력으로 넘어간다.
/// </summary>
public static class BatchExport
{
    /// <summary>내보낼 수 있는 파일인지(프로젝트 또는 애니메이션 문서).</summary>
    public static bool IsExportable(string path) => SpriteProject.IsProjectFile(path) || IsAnimation(path);

    private static bool IsAnimation(string path) => path.EndsWith(AnimSceneFile.Extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 파일·폴더 입력을 내보낼 파일 목록으로 편다(폴더는 내보낼 수 있는 파일만 이름순, <paramref name="recursive"/>면 하위 폴더까지).
    /// 없는 경로는 <paramref name="missing"/>에 넣는다.
    /// </summary>
    public static List<BatchInput> Find(IEnumerable<string> inputs, bool recursive, List<string> missing)
        => BatchPaths.Expand(inputs, recursive, IsExportable, missing);

    /// <summary>목록에 보일 정보(셀은 풀지 않음): 저장된 내보내기 목록의 줄 수.</summary>
    public static BatchExportInfo Inspect(string path, BatchExportHost host)
    {
        try
        {
            if (IsAnimation(path))
            {
                var scene = AnimSceneFile.Load(path);
                return new BatchExportInfo(path, scene.Exports.Count, scene.Exports.Count(e => e.OnSave));
            }
            var (rows, onSave) = ReadProject(() => ProjectIO.ReadExportListSize(path, host.Cipher));
            return new BatchExportInfo(path, rows, onSave);
        }
        catch (Exception ex) when (BatchPaths.IsItemFailure(ex))
        {
            return new BatchExportInfo(path, 0, 0, ex.Message);
        }
    }

    /// <summary>
    /// 입력을 차례로 내보낸다. 한 번의 실행에서 두 입력이 같은 결과 파일을 만들면 뒤의 것은 쓰지 않고 실패로 적는다(서로 덮어쓰지 않게).
    /// <paramref name="token"/>을 취소하면 하던 입력을 멈추고 남은 입력은 하지 않는다.
    /// </summary>
    public static BatchResult Run(IReadOnlyList<BatchInput> inputs, BatchExportOptions options, BatchExportHost host, IBatchObserver? observer = null,
        CancellationToken token = default)
    {
        var items = new List<BatchItemResult>(inputs.Count);
        var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < inputs.Count && !token.IsCancellationRequested; i++)
        {
            var work = new WorkProgress();
            using var cancel = token.Register(work.Cancel);
            observer?.Started(i, inputs.Count, inputs[i].Path, work);
            var result = ExportOne(inputs[i], options, host, claimed, work);
            items.Add(result);
            observer?.Finished(i, inputs.Count, result);
        }
        return new BatchResult(items, token.IsCancellationRequested);
    }

    private static BatchItemResult ExportOne(BatchInput input, BatchExportOptions options, BatchExportHost host, HashSet<string> claimed, WorkProgress work)
    {
        var warnings = new List<string>();
        try
        {
            if (IsAnimation(input.Path)) return BatchAnimationExport.Export(input, options, host, claimed, work, warnings);
            if (!SpriteProject.IsProjectFile(input.Path)) return BatchItemResult.Fail(input.Path, DomainStrings.Cli_Error_NotExportable);
            return ExportProject(input, options, host, claimed, work, warnings);
        }
        catch (OperationCanceledException)
        {
            return new BatchItemResult(input.Path, BatchItemStatus.Cancelled, [], [], warnings);
        }
        catch (Exception ex) when (BatchPaths.IsItemFailure(ex))
        {
            return BatchItemResult.Fail(input.Path, ex.Message, warnings);
        }
    }

    /// <summary>
    /// 프로젝트 파일을 읽는다. 목록에 빈 항목(<c>null</c>)이 든 손상·조작된 <c>project.json</c>은 읽는 쪽에서 null 참조로 드러나므로,
    /// 그 파일의 실패(<see cref="InvalidDataException"/>)로 바꿔 다음 입력으로 넘어가게 한다.
    /// </summary>
    private static T ReadProject<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (NullReferenceException ex)
        {
            throw new InvalidDataException(DomainStrings.FormatProject_InvalidFile(error: ex.Message), ex);
        }
    }

    private static BatchItemResult ExportProject(BatchInput input, BatchExportOptions o, BatchExportHost host, HashSet<string> claimed, WorkProgress work,
        List<string> warnings)
    {
        var project = ReadProject(() => ProjectIO.Load(input.Path, host.Cipher, warnings));
        var folder = BatchPaths.OutFolderFor(input, o.OutFolder) ?? Path.GetDirectoryName(input.Path)!;
        // 계획의 기준 경로: 결과 폴더 안의 같은 파일 이름. 내보내기는 이 경로의 폴더와 이름만 쓰므로(상대 경로·기본 이름의 기준) 그 파일은 없어도 된다.
        var planPath = Path.Combine(folder, Path.GetFileName(input.Path));
        return o.Format is { } format
            ? BatchExportFormats.IsAnimation(format) ? ExportFrames(input, project, format, o, folder, planPath, claimed, work, warnings)
                : ExportSheet(input, project, format, o, planPath, claimed, work, warnings)
            : ExportSaved(input, project, o, folder, planPath, claimed, work, warnings);
    }

    // ───────────── 저장된 내보내기 목록 그대로 ─────────────

    private static BatchItemResult ExportSaved(BatchInput input, SpriteProject project, BatchExportOptions o, string folder, string planPath,
        HashSet<string> claimed, WorkProgress work, List<string> warnings)
    {
        var x = project.Export;
        bool sheet = x.SheetListed && (!o.OnSaveOnly || x.ExportOnSave);
        bool Wanted(int i) => !o.OnSaveOnly || x.Entries[i].OnSave;
        if (!sheet && !Enumerable.Range(0, x.Entries.Count).Any(Wanted))
            return new BatchItemResult(input.Path, BatchItemStatus.Nothing, [], [], warnings);

        var plan = ProjectExport.Plan(project, planPath, sheet, Wanted);
        var skipped = new List<BatchSkip>();
        var blocked = new HashSet<int>();
        // 범위 태그가 없어진 애니메이션 줄은 앱에서도 만들지 않는다 — 알리기만.
        for (int i = 0; i < x.Entries.Count; i++)
            if (Wanted(i) && x.Entries[i].Animation is { } a && !AnimationExportWriter.TryRange(project, a, out _))
                skipped.Add(new BatchSkip(AnimationExportWriter.ResolvePath(a, planPath), DomainStrings.FormatCli_Skip_NoTag(name: a.TagName ?? "")));
        if (!o.AllowOutside)
        {
            bool Outside(IEnumerable<string> files)
            {
                var list = files.ToList();
                if (list.All(f => BatchPaths.IsInside(folder, f))) return false;
                skipped.AddRange(list.Select(f => new BatchSkip(f, DomainStrings.Cli_Skip_Outside, Outside: true)));
                return true;
            }
            if (Outside(SheetFiles(x, plan))) sheet = false;
            foreach (var sp in plan.Sheets ?? [])
                if (Outside(SheetFiles(x.Entries[sp.Entry].Sheet!, sp.Plan))) blocked.Add(sp.Entry);
            for (int i = 0; i < x.Entries.Count; i++)
                if (Wanted(i) && x.Entries[i].Animation is { } a && Outside(AnimationExportWriter.OutputPaths(project, a, planPath))) blocked.Add(i);
            if (!sheet || blocked.Count > 0) plan = ProjectExport.Plan(project, planPath, sheet, i => Wanted(i) && !blocked.Contains(i));
        }
        return WritePlan(input, project, plan, o, claimed, work, warnings, skipped);
    }

    /// <summary>
    /// 시트 한 벌의 계획이 쓰는 파일: 이미지(+ Unity면 <c>.meta</c>), Sprite Library·Unity 파일(+ <c>.meta</c>), Godot·JSON 파일,
    /// 타일맵 내보내기가 켜져 있으면 타일맵 파일(<see cref="ExportPlan.TilePaths"/> — 맵·타일셋·타일 시트, Unity는 <c>.meta</c>까지 들어 있음).
    /// </summary>
    private static IEnumerable<string> SheetFiles(ExportSettings sheet, ExportPlan plan)
    {
        bool meta = plan.UnityFiles && sheet.Engine == ExportEngine.Unity;
        foreach (var image in plan.FramePaths.Concat(plan.PartPaths))
        {
            yield return image;
            if (meta) yield return UnityMeta.GetMetaPath(image);
        }
        foreach (var asset in plan.LibraryPaths.Concat(plan.UnityPaths ?? []))
        {
            yield return asset;
            yield return UnityMeta.GetMetaPath(asset);
        }
        foreach (var data in plan.EnginePaths ?? []) yield return data;
        foreach (var tile in plan.TilePaths ?? []) yield return tile;
    }

    /// <summary>계획이 쓰는 모든 파일(프로젝트의 시트 → 목록의 시트 줄 → 애니메이션 줄).</summary>
    private static List<string> PlanFiles(SpriteProject project, ExportPlan plan)
    {
        var files = SheetFiles(project.Export, plan).ToList();
        foreach (var sp in plan.Sheets ?? []) files.AddRange(SheetFiles(project.Export.Entries[sp.Entry].Sheet!, sp.Plan));
        foreach (var a in plan.Animations ?? []) files.AddRange(AnimationExportWriter.OutputPaths(project, a, plan.ProjectPath));
        return files;
    }

    /// <summary>계획을 쓰고(또는 <see cref="BatchExportOptions.DryRun"/>이면 알리기만) 결과를 만든다. 이번 실행의 다른 입력이 만든 파일과 겹치면 쓰지 않는다.</summary>
    private static BatchItemResult WritePlan(BatchInput input, SpriteProject project, ExportPlan plan, BatchExportOptions o, HashSet<string> claimed,
        WorkProgress work, List<string> warnings, List<BatchSkip> skipped)
    {
        var files = PlanFiles(project, plan);
        if (files.Count == 0)
            return new BatchItemResult(input.Path, skipped.Count > 0 ? BatchItemStatus.Done : BatchItemStatus.Nothing, [], skipped, warnings);
        if (Claim(claimed, files) is { } taken) return BatchItemResult.Fail(input.Path, DomainStrings.FormatCli_Error_Collision(name: taken), warnings);
        if (o.DryRun) return new BatchItemResult(input.Path, BatchItemStatus.Planned, files, skipped, warnings);
        ProjectExport.Write(project, plan, work);
        return new BatchItemResult(input.Path, BatchItemStatus.Done, files, skipped, warnings);
    }

    /// <summary>이번 실행이 쓰는 파일로 적는다. 앞의 입력이 이미 만든 파일이 있으면 그 경로를 돌려주고 아무것도 적지 않는다.</summary>
    internal static string? Claim(HashSet<string> claimed, IReadOnlyList<string> files)
    {
        if (files.FirstOrDefault(claimed.Contains) is { } taken) return taken;
        foreach (var f in files) claimed.Add(f);
        return null;
    }

    // ───────────── 형식 하나 ─────────────

    /// <summary><c>--tag</c>·<c>--frames</c>가 고른 프레임 범위(0부터, 끝 포함)와 태그. 없는 태그·범위 밖이면 오류 글.</summary>
    private static string? Range(SpriteProject project, BatchExportOptions o, out AnimationTag? tag, out (int From, int To)? range)
    {
        tag = null;
        range = null;
        if (o.Tag is { } name)
        {
            tag = project.Tags.FirstOrDefault(t => t.Name == name);
            if (tag is null)
                return DomainStrings.FormatCli_Error_NoTag(name: name, names: project.Tags.Count == 0 ? "-" : string.Join(", ", project.Tags.Select(t => t.Name)));
            range = (tag.From, tag.To);
        }
        if (o.Frames is { } f)
        {
            if (f.To > project.Frames.Count) return DomainStrings.FormatCli_Error_FrameRange(from: f.From, to: f.To, count: project.Frames.Count);
            range = (f.From - 1, f.To - 1);
        }
        return null;
    }

    /// <summary>GIF·APNG·프레임마다 PNG: 앱 내보내기 창의 애니메이션 내보내기와 같은 쓰기(<see cref="AnimationExportWriter"/>) — 반복 무한, 배경 투명, 원래 속도.</summary>
    private static BatchItemResult ExportFrames(BatchInput input, SpriteProject project, BatchExportFormat format, BatchExportOptions o, string folder, string planPath,
        HashSet<string> claimed, WorkProgress work, List<string> warnings)
    {
        if (Range(project, o, out var tag, out var range) is { } error) return BatchItemResult.Fail(input.Path, error, warnings);
        var baseName = AnimationExportWriter.FramesBaseName(project, tag, planPath);
        var export = new AnimationExport
        {
            Format = format switch
            {
                BatchExportFormat.Gif => AnimationExportFormat.Gif,
                BatchExportFormat.Apng => AnimationExportFormat.Apng,
                _ => AnimationExportFormat.FramePngs,
            },
            TagName = tag?.Name,
            Scale = o.Scale ?? 1,
        };
        // 태그면 재생 순서(역방향·왕복 포함), 프레임 범위면 그 차례, 아니면 모든 프레임.
        IReadOnlyList<int> order = o.Frames is not null && range is { } r ? [.. Enumerable.Range(r.From, r.To - r.From + 1)]
            : tag?.GetPlaybackOrder() ?? [.. Enumerable.Range(0, project.Frames.Count)];
        var target = export.Format switch
        {
            AnimationExportFormat.Gif => Path.Combine(folder, baseName + ".gif"),
            AnimationExportFormat.Apng => Path.Combine(folder, baseName + ".png"),
            _ => folder,
        };
        IReadOnlyList<string> files = export.Format == AnimationExportFormat.FramePngs
            ? [.. Enumerable.Range(0, order.Count).Select(i => Path.Combine(folder, AnimationExportWriter.FrameFileName(baseName, i)))]
            : [target];
        if (Claim(claimed, files) is { } taken) return BatchItemResult.Fail(input.Path, DomainStrings.FormatCli_Error_Collision(name: taken), warnings);
        if (o.DryRun) return new BatchItemResult(input.Path, BatchItemStatus.Planned, files, [], warnings);
        var frames = GifWriter.ProjectFramesAt(project, order, work);
        AnimationExportWriter.Write(frames, export, target, baseName, work);
        return new BatchItemResult(input.Path, BatchItemStatus.Done, files, [], warnings);
    }

    /// <summary>
    /// 시트 형식: 연 프로젝트의 시트 설정에서 이름·폴더·목록을 비우고(결과 폴더에 프로젝트 파일 이름으로) 형식에 맞게 켠 뒤 앱과 같은 계획·쓰기로 내보낸다.
    /// 배치·간격·스킨 등 나머지 시트 설정은 저장된 그대로. 프레임 범위를 주면 그 프레임만 남긴 문서를 내보낸 것과 같다(번호는 남은 프레임 기준).
    /// </summary>
    private static BatchItemResult ExportSheet(BatchInput input, SpriteProject project, BatchExportFormat format, BatchExportOptions o, string planPath,
        HashSet<string> claimed, WorkProgress work, List<string> warnings)
    {
        if (format == BatchExportFormat.Mp4) return BatchItemResult.Fail(input.Path, DomainStrings.Cli_Error_Mp4NeedsAnimation, warnings);
        if (Range(project, o, out _, out var range) is { } error) return BatchItemResult.Fail(input.Path, error, warnings);
        if (range is { } r)
        {
            int count = project.Frames.Count;
            if (r.To < count - 1) project.DeleteFrames(r.To + 1, count - 1 - r.To);
            if (r.From > 0) project.DeleteFrames(0, r.From);
        }
        var x = project.Export;
        x.Entries.Clear();
        x.Folder = x.FileName = x.PartsFileName = null;
        switch (format)
        {
            case BatchExportFormat.Atlas:
                x.ExportFrames = false;
                x.ExportParts = true;
                x.Engine = ExportEngine.None;
                break;
            case BatchExportFormat.Unity:
                // 레이어 아틀라스·Sprite Library·프리팹·애니메이션은 프로젝트에 켜 둔 대로
                if (!x.SheetListed) x.ExportFrames = true;
                x.Engine = ExportEngine.Unity;
                break;
            default:
                x.ExportFrames = true;
                x.ExportParts = false;
                x.Engine = format switch
                {
                    BatchExportFormat.Json => ExportEngine.Json,
                    BatchExportFormat.Godot or BatchExportFormat.GodotScene => ExportEngine.Godot,
                    _ => ExportEngine.None,
                };
                if (format == BatchExportFormat.GodotScene) x.GodotScene = true;
                x.ImageFormat = format switch
                {
                    BatchExportFormat.Png => ExportImageFormat.Png,
                    BatchExportFormat.Jpg => ExportImageFormat.Jpg,
                    BatchExportFormat.Tga => ExportImageFormat.Tga,
                    BatchExportFormat.Bmp => ExportImageFormat.Bmp,
                    _ => x.ImageFormat,
                };
                break;
        }
        if (o.Scale is { } scale)
        {
            x.Common.Scale = scale;
            if (x.PartsOverride is { } parts) parts.Scale = scale;
        }
        var plan = ProjectExport.Plan(project, planPath, sheets: true, writeEntry: _ => false);
        if (plan.FramePaths.Count == 0 && plan.PartPaths.Count == 0) return BatchItemResult.Fail(input.Path, DomainStrings.Cli_Error_NothingToExport, warnings);
        return WritePlan(input, project, plan, o, claimed, work, warnings, []);
    }
}
