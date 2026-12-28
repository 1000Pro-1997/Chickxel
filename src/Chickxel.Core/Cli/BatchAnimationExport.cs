using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Cli;

/// <summary>
/// 애니메이션 문서(<c>.chickxel-anim</c>) 한 개의 일괄 내보내기: 파일에 담긴 내보내기 목록(또는 형식 하나)을 애니메이션 탭의 내보내기와 같은 쓰기로 만든다
/// (그림 파일은 애니메이션마다 하나, 엔진은 모든 애니메이션을 한 번에). Unity는 원본 문서가 이미 내보낸 스프라이트를 찾으면 가리키고 나머지는 애니메이션 쪽 그림에 모은다 —
/// 앱의 '원본에 내보내기'(원본 문서를 고쳐 저장)는 하지 않는다.
/// </summary>
internal static class BatchAnimationExport
{
    public static BatchItemResult Export(BatchInput input, BatchExportOptions o, BatchExportHost host, HashSet<string> claimed, WorkProgress work, List<string> warnings)
    {
        var scene = AnimSceneFile.Load(input.Path);
        var baseDir = BatchPaths.OutFolderFor(input, o.OutFolder) ?? Path.GetDirectoryName(input.Path)!;
        List<AnimExportEntry> entries;
        if (o.Format is { } format)
        {
            if (o.Frames is not null) return BatchItemResult.Fail(input.Path, DomainStrings.Cli_Error_FramesNotForAnimation);
            AnimExportKind? kind = format switch
            {
                BatchExportFormat.Gif => AnimExportKind.Gif,
                BatchExportFormat.Apng => AnimExportKind.Apng,
                BatchExportFormat.Frames => AnimExportKind.FramePngs,
                BatchExportFormat.Mp4 => AnimExportKind.Mp4,
                BatchExportFormat.Unity => AnimExportKind.Unity,
                BatchExportFormat.Godot or BatchExportFormat.GodotScene => AnimExportKind.Godot,
                _ => null,
            };
            if (kind is null) return BatchItemResult.Fail(input.Path, DomainStrings.FormatCli_Error_FormatNotForAnimation(format: BatchExportFormats.NameOf(format)));
            var entry = new AnimExportEntry { Kind = kind.Value, Name = BaseName(input.Path) };
            if (o.Tag is { } name)
            {
                if (entry.IsEngine) return BatchItemResult.Fail(input.Path, DomainStrings.Cli_Error_TagNotForEngine);
                if (!scene.Actions.Any(a => a.Name == name))
                    return BatchItemResult.Fail(input.Path, DomainStrings.FormatCli_Error_NoTag(name: name, names: string.Join(", ", scene.Actions.Select(a => a.Name))));
                entry.Actions = [name];
            }
            if (o.Scale is { } scale) scene.ExportScale = scale;
            entries = [entry];
        }
        else entries = [.. scene.Exports.Where(e => !o.OnSaveOnly || e.OnSave)];
        if (entries.Count == 0) return new BatchItemResult(input.Path, BatchItemStatus.Nothing, [], [], warnings);
        if (scene.Objects.Count == 0) return BatchItemResult.Fail(input.Path, DomainStrings.Cli_Error_NothingToExport);

        var outputs = new List<string>();
        var skipped = new List<BatchSkip>();
        var errors = new List<string>();
        // 진행: 그림 파일 = 그릴 장 수, 엔진 = 1
        var jobs = new List<(AnimExportEntry Entry, IReadOnlyList<string> Files)>();
        long units = 0;
        foreach (var entry in entries)
        {
            var files = entry.OutputPaths(scene, baseDir);
            if (files.Count == 0) continue;
            if (!o.AllowOutside && files.Any(f => !BatchPaths.IsInside(baseDir, f)))
            {
                skipped.AddRange(files.Select(f => new BatchSkip(f, DomainStrings.Cli_Skip_Outside, Outside: true)));
                continue;
            }
            if (BatchExport.Claim(claimed, files) is { } taken)
            {
                errors.Add(DomainStrings.FormatCli_Error_Collision(name: taken));
                continue;
            }
            jobs.Add((entry, files));
            units += entry.IsEngine ? 1 : entry.ActionIndices(scene).Sum(i => (long)AnimFileExport.FrameCount(scene, i));
        }
        if (o.DryRun)
        {
            outputs.AddRange(jobs.SelectMany(j => j.Files));
            return Result(BatchItemStatus.Planned);
        }
        using var stage = work.Begin(Math.Max(1, units));
        foreach (var (entry, _) in jobs)
        {
            try
            {
                outputs.AddRange(Write(scene, entry, baseDir, host, stage, warnings));
            }
            catch (Exception ex) when (BatchPaths.IsItemFailure(ex))
            {
                errors.Add(ex.Message);
            }
        }
        return Result(BatchItemStatus.Done);

        BatchItemResult Result(BatchItemStatus ok)
        {
            if (errors.Count == 0) return new BatchItemResult(input.Path, outputs.Count == 0 && skipped.Count == 0 ? BatchItemStatus.Nothing : ok, outputs, skipped, warnings);
            return new BatchItemResult(input.Path, outputs.Count > 0 ? BatchItemStatus.Partial : BatchItemStatus.Failed, outputs, skipped, warnings, string.Join(Environment.NewLine, errors));
        }
    }

    /// <summary>내보낼 파일 이름 앞부분: 애니메이션 파일 이름(파일 이름에 못 쓰는 글자는 뺌 — 애니메이션 탭과 같음).</summary>
    private static string BaseName(string path)
    {
        var name = string.Concat(FileNames.Stem(path).Split(Path.GetInvalidFileNameChars())).Trim();
        return name.Length == 0 ? "animation" : name;
    }

    /// <summary>목록 한 줄을 쓰고 쓴 파일(프레임마다 PNG는 폴더, Unity는 <c>.meta</c>까지)을 돌려준다. 그릴 것이 없거나 너무 큰 애니메이션은 건너뛰고 알린다.</summary>
    private static List<string> Write(AnimScene scene, AnimExportEntry entry, string baseDir, BatchExportHost host, WorkStage stage, List<string> warnings)
    {
        var folder = entry.ResolveFolder(baseDir);
        var done = new List<string>();
        if (entry.IsEngine)
        {
            var sources = entry.Engine == AnimEngine.Unity ? SourceSprites(scene, folder, host.Cipher) : null;
            done.AddRange(AnimEngineExport.Export(scene, folder, entry.Name, entry.Engine, sources, entry.VfxMode));
            stage.Step(1);
            return done;
        }
        if (entry.Kind == AnimExportKind.Mp4 && host.Mp4 is null) throw new IOException(DomainStrings.Cli_Error_NoFfmpeg);
        var background = scene.Background.A > 0 ? new Color32(scene.Background.R, scene.Background.G, scene.Background.B) : new Color32(255, 255, 255);
        foreach (int action in entry.ActionIndices(scene))
        {
            int drawn = 0;
            var frames = AnimFileExport.Render(scene, action, n =>
            {
                stage.Step(n - drawn);
                drawn = n;
            }, stage.Cancellation);
            if (frames is null)
            {
                warnings.Add(DomainStrings.FormatCli_Warn_ActionSkipped(name: scene.Actions[action].Name));
                continue;
            }
            var path = AnimFileExport.OutputPath(scene, action, folder, entry.Name, entry.FileFormat);
            Directory.CreateDirectory(folder);
            if (entry.Kind == AnimExportKind.Mp4) host.Mp4!(frames.Images, frames.FrameMs, path, background, stage.Cancellation);
            else AnimFileExport.Write(frames, entry.FileFormat, path, scene.Actions[action].Loop);
            done.Add(path);
        }
        // GIF 등은 있던 파일을 열어 덮어써 옛 NFD 이름(macOS)이 남을 수 있어 NFC로 바꿈
        FileNames.FixStored(done);
        return done;
    }

    /// <summary>
    /// Unity 내보내기가 가리킬 원본 스프라이트: 오브젝트를 넣어 온 원본 문서(<c>.chickxel</c>)가 같은 Unity 프로젝트에 이미 내보낸 것만 모은다. 원본에서 온 그림이 없으면 null.
    /// </summary>
    private static AnimSourceSprites? SourceSprites(AnimScene scene, string unityFolder, LocalPathCipher? cipher)
    {
        var paths = scene.Objects.Where(o => o.Frames.Count > 0 && !o.IsModel && o.SourceLayer is not null && o.Source is { } s
            && SpriteProject.IsProjectFile(s) && File.Exists(s)).Select(o => o.Source!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (paths.Count == 0) return null;
        var unityRoot = UnityProjectLocator.FindProjectRoot(unityFolder);
        var images = new List<string>();
        foreach (var path in paths)
        {
            SpriteProject project;
            try
            {
                project = ProjectIO.Load(path, cipher);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                continue;
            }
            images.AddRange(AnimSourceSprites.UnityImages(project, path, unityRoot));
        }
        double ppu = scene.PixelsPerUnit > 0 ? scene.PixelsPerUnit : SpriteSettings.DefaultPixelsPerUnit;
        return AnimSourceSprites.Load(images, ppu);
    }
}
