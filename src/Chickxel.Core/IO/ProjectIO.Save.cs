using System.Drawing;
using System.IO.Compression;
using System.Text.Json;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// 프로젝트 파일 저장: project.json(경로 보호)·타일·셀 PNG(ProjectCelWriter)·썸네일을 ZIP에 쓰는 차례, 저장 작업 준비·저장용 사본.
public static partial class ProjectIO
{
    // ───────────── 저장 ─────────────

    /// <summary>
    /// 프로젝트를 저장한다(임시 파일에 쓴 뒤 바꿔치기). 성공하면 <see cref="SpriteProject.Path"/>를 갱신하고
    /// 수정됨 표시를 끈다. 실패하면 예외를 던지고 상태는 그대로다.
    /// </summary>
    /// <param name="cipher">이 컴퓨터의 경로를 암호화할 이 설치의 암호(<see cref="LocalPathCipher"/>). null이면 그대로 쓴다.</param>
    public static void Save(SpriteProject project, string path, LocalPathCipher? cipher)
    {
        var full = FileNames.Nfc(Path.GetFullPath(path));
        WriteFile(project, full, null, cipher);
        project.Path = full;
        project.IsDirty = false;
        WriteTilesetFiles(project);
    }

    /// <summary>
    /// 프로젝트를 <paramref name="full"/>에 쓴다(임시 파일에 쓴 뒤 바꿔치기). 프로젝트는 읽기만 하고 경로·수정됨은 바꾸지 않는다 —
    /// 프로젝트를 아무도 고치지 않는 동안이면 작업 스레드에서 불러도 된다.
    /// </summary>
    /// <param name="stage">진행(단위: 셀 픽셀, 모두 <see cref="CelUnits"/>).</param>
    /// <param name="cipher">이 컴퓨터의 경로를 암호화할 암호. null이면 그대로.</param>
    /// <param name="thumbnail">이미 만든 첫 프레임 합성(화면이 계산해 둔 것 — 효과가 무거우면 다시 계산하지 않게). null이면 여기서 합성한다.</param>
    /// <exception cref="OperationCanceledException"><paramref name="stage"/>의 일을 취소했다(파일은 그대로).</exception>
    internal static void WriteFile(SpriteProject project, string full, WorkStage? stage, LocalPathCipher? cipher, PixelImage? thumbnail = null)
    {
        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = full + ".chickxel-tmp";
        try
        {
            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                Save(project, fs, full, stage, cipher, thumbnail: thumbnail);
            FileReplace.Commit(temp, full);
            FileNames.FixStored([full]); // 옛 NFD 이름으로 남은 .meta 등
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    /// <summary>ZIP 내용을 스트림에 쓴다(경로·수정 여부는 바꾸지 않음). 경로를 모르므로 내보내기 기록(<see cref="SpriteProject.ExportedFiles"/>)은 쓰지 않는다.</summary>
    public static void Save(SpriteProject project, Stream stream, LocalPathCipher? cipher) => Save(project, stream, null, null, cipher);

    /// <summary>
    /// 남에게 줄(갤러리에 같이 올릴) <c>.chickxel</c> 내용을 스트림에 쓴다. 프로젝트는 바꾸지 않는다(경로·수정됨·내보내기 기록 그대로).
    /// 이 컴퓨터에서만 뜻이 있는 값은 빼고 쓴다: 내보내기 기록(<c>exported</c>), 내보내기 폴더(<see cref="ExportSettings.Folder"/> → 기본값 null =
    /// 프로젝트 파일 옆), 내보내기 이름(<see cref="ExportSettings.FileName"/>·<see cref="ExportSettings.PartsFileName"/>)에 든 폴더·드라이브 부분(이름만 남김).
    /// 스크립트 효과 원문은 그대로 넣는다.
    /// 구조·설정은 처음에 한 번 읽고 그다음 셀을 읽으므로 쓰는 동안 아무도 프로젝트를 고치지 않아야 한다(작업 덮개 안에서 부름).
    /// </summary>
    /// <param name="progress">진행(단위: 셀 픽셀).</param>
    public static void SaveForSharing(SpriteProject project, Stream stream, WorkProgress? progress = null)
    {
        // 셀 목록은 한 번만 모아 진행 몫과 쓰기에 같이 쓴다
        var cels = CelsToWrite(project);
        using var stage = progress?.Begin(CelUnits(cels));
        Save(project, stream, null, stage, null, StripLocalPaths, cels);
    }

    /// <summary>남에게 줄 파일에서 이 컴퓨터의 경로를 뺀다(<see cref="SaveForSharing"/>).</summary>
    private static void StripLocalPaths(ProjectDto dto)
    {
        dto.Exported = null;
        foreach (var t in dto.Tilesets ?? []) t.Path = null;
        if (dto.Export is not { } export) return;
        export.Folder = null;
        export.FileName = NameOnly(export.FileName);
        export.PartsFileName = NameOnly(export.PartsFileName);
        foreach (var entry in export.Entries ?? [])
        {
            if (entry.Sheet is { } sheet)
            {
                sheet.Folder = null;
                sheet.FileName = NameOnly(sheet.FileName);
                sheet.PartsFileName = NameOnly(sheet.PartsFileName);
            }
            if (entry.Animation is { } a) a.Path = a.Name;
        }
    }

    /// <summary>경로처럼 적은 이름의 마지막 조각(<c>/</c>·<c>\</c>·<c>:</c> 뒤). 남는 게 없으면 null(기본 이름).</summary>
    private static string? NameOnly(string? name)
    {
        if (name is null) return null;
        var last = name[(name.LastIndexOfAny(['/', '\\', ':']) + 1)..];
        return string.IsNullOrWhiteSpace(last) ? null : last;
    }

    /// <summary>
    /// 내보내기 폴더·이름(폴더가 붙었을 수 있는 값)을 이 설치의 열쇠로 암호화한다(<see cref="LocalPathCipher"/>). 다른 컴퓨터에서 열면 풀지 못해 기본값이 된다.
    /// </summary>
    private static void ProtectLocalPaths(ProjectDto dto, LocalPathCipher? cipher)
    {
        ProtectTilesetPaths(dto, cipher);
        if (dto.Export is not { } export) return;
        export.Folder = LocalPathCipher.ProtectWith(cipher, export.Folder);
        export.FileName = LocalPathCipher.ProtectWith(cipher, export.FileName);
        export.PartsFileName = LocalPathCipher.ProtectWith(cipher, export.PartsFileName);
        foreach (var entry in export.Entries ?? [])
        {
            if (entry.Sheet is { } sheet)
            {
                sheet.Folder = LocalPathCipher.ProtectWith(cipher, sheet.Folder);
                sheet.FileName = LocalPathCipher.ProtectWith(cipher, sheet.FileName);
                sheet.PartsFileName = LocalPathCipher.ProtectWith(cipher, sheet.PartsFileName);
            }
            if (entry.Animation is { } a) a.Path = LocalPathCipher.ProtectWith(cipher, a.Path);
        }
    }

    /// <summary>ZIP 차례: <c>project.json</c> → 타일셋·맵 → 3D 모델 → 셀 PNG(<see cref="ProjectCelWriter"/>) → 썸네일.</summary>
    /// <param name="projectPath">저장할 프로젝트 전체 경로(내보내기 기록을 이 파일 기준 상대 경로로 씀). null이면 기록을 쓰지 않는다.</param>
    /// <param name="cipher">이 컴퓨터의 경로를 암호화할 암호. null이면 그대로.</param>
    /// <param name="adjust">쓰기 전에 <c>project.json</c> 내용을 고친다(남에게 줄 파일). null이면 그대로.</param>
    /// <param name="celList">이미 모은 <see cref="CelsToWrite"/>. null이면 여기서 모은다.</param>
    /// <param name="thumbnail">이미 만든 첫 프레임 합성. null이면 여기서 합성한다.</param>
    private static void Save(SpriteProject project, Stream stream, string? projectPath, WorkStage? stage, LocalPathCipher? cipher,
        Action<ProjectDto>? adjust = null, List<(string Name, PixelImage Cel)>? celList = null, PixelImage? thumbnail = null)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        WriteProjectJson(zip, DtoToWrite(project, projectPath, cipher, adjust));
        WriteTiles(zip, project);
        WriteModels(zip, project);
        ProjectCelWriter.Write(zip, celList ?? CelsToWrite(project), stage);
        var cancel = stage?.Cancellation ?? CancellationToken.None;
        cancel.ThrowIfCancellationRequested();
        WriteThumbnail(zip, project, thumbnail, cancel);
        // 그리는 과정 기록(ProjectIO.Timelapse.cs)은 남에게 줄 파일에는 넣지 않는다
        if (adjust is null) WriteTimelapse(zip, project);
    }

    /// <summary>
    /// 쓸 <c>project.json</c> 내용. 이 컴퓨터의 경로는 이 설치의 열쇠로 암호화해 쓴다(남에게 줄 파일은 <paramref name="adjust"/>가 경로를 빼고 이름만 남기므로 그대로).
    /// </summary>
    private static ProjectDto DtoToWrite(SpriteProject project, string? projectPath, LocalPathCipher? cipher, Action<ProjectDto>? adjust)
    {
        var dto = ToDto(project, projectPath);
        if (adjust is null) ProtectLocalPaths(dto, cipher);
        else adjust(dto);
        return dto;
    }

    /// <summary>탐색기 미리보기(Windows 썸네일 처리기)가 셀을 합성하지 않고 바로 읽는 첫 프레임 그림. 압축 없이 넣어 ZIP에서 그대로 꺼낼 수 있게 한다.</summary>
    private static void WriteThumbnail(ZipArchive zip, SpriteProject project, PixelImage? ready, CancellationToken cancel)
    {
        var image = Thumbnail(project, ready, cancel);
        var thumbnail = zip.CreateEntry(ThumbnailEntryName, CompressionLevel.NoCompression);
        using var ts = thumbnail.Open();
        PngIO.Save(image, ts);
    }

    /// <summary>
    /// <see cref="ThumbnailEntryName"/>에 넣을 그림: 첫 프레임 합성(긴 변이 <see cref="ThumbnailMaxSize"/>보다 크면 최근접으로 줄임).
    /// <paramref name="ready"/>가 있으면 합성하지 않고 그것을 쓴다(캔버스 크기 첫 프레임 합성이어야 함).
    /// </summary>
    internal static PixelImage Thumbnail(SpriteProject project, PixelImage? ready = null, CancellationToken cancel = default)
    {
        var image = ready ?? project.PlanFrame(0).Render(new RenderPlanOptions { Cancellation = cancel });
        int longest = Math.Max(image.Width, image.Height);
        if (longest <= ThumbnailMaxSize) return image;
        return ImageTransform.ScaleNearest(image,
            Math.Max(1, image.Width * ThumbnailMaxSize / longest), Math.Max(1, image.Height * ThumbnailMaxSize / longest));
    }

    /// <summary>
    /// 저장할 셀(이름, 그림) — 레이어 → 프레임 → 스킨 차례, 일반 레이어 셀 뒤에 그 셀의 캔버스 밖 그림. 빈 셀도 들어 있다(<see cref="ProjectCelWriter"/>가 거른다).
    /// </summary>
    private static List<(string Name, PixelImage Cel)> CelsToWrite(SpriteProject project)
    {
        var list = new List<(string, PixelImage)>();
        foreach (var (li, fi, si, cel, overflowAt) in StoredCels(project))
            list.Add((overflowAt is { } at ? OverflowEntryName(li, fi, at.X, at.Y, si) : CelEntryName(li, fi, si), cel));
        return list;
    }

    /// <summary><see cref="CelsToWrite"/>의 차례대로 셀 번호와 그림(캔버스 밖 그림이면 그 자리). 이름은 만들지 않는다.</summary>
    private static IEnumerable<(int Layer, int Frame, int Skin, PixelImage Cel, Point? Overflow)> StoredCels(SpriteProject project)
    {
        for (int li = 0; li < project.Layers.Count; li++)
        {
            var layer = project.Layers[li];
            var skins = layer.Skins;
            for (int fi = 0; fi < project.Frames.Count; fi++)
            {
                var frame = project.Frames[fi];
                for (int si = 0; si < skins.Count; si++)
                {
                    if (project.GetCelRaw(layer, frame, skins[si]) is { } cel) yield return (li, fi, si, cel, null);
                    if (project.GetOverflowRaw(layer, frame, skins[si]) is { } overflow)
                        yield return (li, fi, si, overflow.Image, overflow.Origin);
                }
            }
        }
    }

    /// <summary>저장 진행의 전체 단위: 저장할 셀의 픽셀 수.</summary>
    internal static long CelUnits(SpriteProject project)
    {
        long units = 0;
        foreach (var c in StoredCels(project)) units += (long)c.Cel.Width * c.Cel.Height;
        return units;
    }

    private static long CelUnits(List<(string Name, PixelImage Cel)> cels) => cels.Sum(c => (long)c.Cel.Width * c.Cel.Height);

    private static void WriteProjectJson(ZipArchive zip, ProjectDto dto)
    {
        // 항목에 바로 쓴다(BOM 없는 UTF-8 — 문자열로 만들어 쓰던 것과 같은 바이트)
        var entry = zip.CreateEntry(ProjectEntryName, CompressionLevel.Optimal);
        using var s = entry.Open();
        JsonSerializer.Serialize(s, dto, Options);
    }

    /// <summary>
    /// 저장(Ctrl+S): 프로젝트를 저장하고, 내보내기가 켜져 있으면 프레임 시트·부위 아틀라스 이미지 + (필요하면) Unity 메타도 쓴다.
    /// 내보낼 결과 목록(기록)은 저장 전에 정해 <c>.chickxel</c>에 함께 저장한다. 지난 기록에 있고 이번에 만들지 않는 옛 결과는
    /// <see cref="ProjectExportResult.Stale"/>로 돌려준다(지우지 않음). 다른 경로로 저장하면 지난 기록은 원래 프로젝트 것이라 넘기지 않는다.
    /// 프로젝트 저장 뒤 내보내기가 실패하면 예외가 그대로 올라온다(프로젝트 파일은 이미 저장됨).
    /// 오래 걸리는 쓰기만 작업 스레드에서 하려면 <see cref="BeginSave"/> → <see cref="ProjectSaveJob.Run"/> → <see cref="ProjectSaveJob.Finish"/>로 나눠 부른다.
    /// </summary>
    /// <param name="cipher">이 컴퓨터의 경로를 암호화할 이 설치의 암호(<see cref="LocalPathCipher"/>). null이면 그대로 쓴다.</param>
    /// <param name="path">저장 경로. null이면 <see cref="SpriteProject.Path"/>.</param>
    public static ProjectSaveResult SaveWithExport(SpriteProject project, LocalPathCipher? cipher, string? path = null)
    {
        var job = BeginSave(project, cipher, path);
        job.Run();
        return job.Finish();
    }

    /// <summary>
    /// 저장 준비(UI 스레드): 내보낼 결과 목록을 정해 기록(<see cref="SpriteProject.ExportedFiles"/>)에 넣는다. 그다음 <see cref="ProjectSaveJob.Run"/>은
    /// 프로젝트를 읽기만 하므로 아무도 프로젝트를 고치지 않는 동안 작업 스레드에서 돌려도 되고, 상태 변경(경로·수정됨)과 실패 알림은
    /// <see cref="ProjectSaveJob.Finish"/>가 부르는 스레드에서 한다.
    /// </summary>
    /// <param name="cipher">이 컴퓨터의 경로를 암호화할 이 설치의 암호(<see cref="LocalPathCipher"/>). null이면 그대로 쓴다.</param>
    /// <param name="path">저장 경로. null이면 <see cref="SpriteProject.Path"/>.</param>
    /// <param name="snapshot">
    /// true면 지금 상태의 사본(<see cref="SnapshotForSave"/>, 셀 픽셀 복사)을 만들어 그것을 쓴다 — <see cref="ProjectSaveJob.Run"/>이 도는 동안
    /// 원래 프로젝트를 계속 고쳐도 된다(자동 저장). 사본만큼 메모리를 잠시 더 쓴다(<see cref="CelBytes"/>).
    /// </param>
    public static ProjectSaveJob BeginSave(SpriteProject project, LocalPathCipher? cipher, string? path = null, bool snapshot = false, PixelImage? thumbnail = null)
    {
        path ??= project.Path ?? throw new InvalidOperationException(Chickxel.Core.Localization.DomainStrings.Document_NoSavePath);
        var full = FileNames.Nfc(Path.GetFullPath(path));
        var previous = project.ExportedFiles;
        if (project.Path is { } current && !string.Equals(FileNames.Nfc(Path.GetFullPath(current)), full, StringComparison.OrdinalIgnoreCase))
            project.ExportedFiles = null;
        ExportPlan? plan = null;
        Exception? planError = null;
        if (project.Export.ExportOnSave || project.Export.Entries.Any(a => a.OnSave))
        {
            try
            {
                plan = ProjectExport.Plan(project, full, sheets: project.Export.ExportOnSave);
                project.ExportedFiles = plan.Record;
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or NotSupportedException)
            {
                planError = ex; // 프로젝트는 저장하고 내보내기 실패로 알린다
            }
        }
        var source = snapshot ? SnapshotForSave(project, full, cipher) : project;
        return new ProjectSaveJob(project, source, full, previous, plan, planError, cipher, thumbnail);
    }

    /// <summary>저장할 셀 픽셀의 바이트 수(<see cref="BeginSave"/>의 사본이 더 쓰는 메모리).</summary>
    public static long CelBytes(SpriteProject project) => CelUnits(project) * 4;

    /// <summary>
    /// 저장용 사본: 파일에 들어가는 것(구조·설정·효과·스크립트·내보내기 기록·셀 픽셀)을 옮긴 독립 프로젝트. 셀은 복사하므로 사본을 쓰는 동안
    /// 원래 프로젝트를 고쳐도 된다. 파일을 쓰고 다시 읽는 것과 같은 길(<see cref="ToDto"/> → <see cref="FromDto"/>)이라 사본을 저장한 결과가
    /// 원래 프로젝트를 저장한 결과와 같다.
    /// </summary>
    /// <param name="fullPath">사본의 경로(저장할 프로젝트 파일). null이면 경로 없는 사본(복구 저장 — <see cref="SnapshotForRecovery"/>).</param>
    internal static SpriteProject SnapshotForSave(SpriteProject project, string? fullPath, LocalPathCipher? cipher)
    {
        var (copy, files) = FromDto(ToDto(project, fullPath), null, cipher);
        var fileLayers = files.Layers;
        var cels = new List<(Layer Layer, Frame Frame, Skin Skin, PixelImage Source)>();
        for (int li = 0; li < project.Layers.Count; li++)
        {
            var layer = project.Layers[li];
            var skins = layer.Skins;
            var copySkins = fileLayers[li].Skins;
            for (int fi = 0; fi < project.Frames.Count; fi++)
            {
                var frame = project.Frames[fi];
                for (int si = 0; si < skins.Count && si < copySkins.Count; si++)
                {
                    if (project.GetCelRaw(layer, frame, skins[si]) is { } cel) cels.Add((fileLayers[li], copy.Frames[fi], copySkins[si], cel));
                    // 캔버스 밖 그림은 고치지 않으므로 복사하지 않고 같이 쓴다.
                    if (project.GetOverflowRaw(layer, frame, skins[si]) is { } overflow)
                        copy.SetOverflowRaw(fileLayers[li], copy.Frames[fi], overflow.Image, overflow.Origin, copySkins[si]);
                }
            }
        }
        // 타일셋·맵·3D 모델은 바뀌지 않는 값이라 같이 쓴다(프레임 변형은 ToDto → FromDto로 옮겨짐).
        foreach (var tileset in project.AllTilesets) copy.PutTilesetRaw(tileset);
        for (int li = 0; li < project.Layers.Count; li++)
        {
            if (project.Layers[li].Tiles is { } tiles) fileLayers[li].Tiles = tiles;
            if (project.Layers[li].Model is { } model) fileLayers[li].Model = model;
        }
        // 셀 복사는 새 메모리를 처음 건드리는 비용이 커서 여러 코어로 나눈다(부르는 쪽은 UI 스레드). 링크된 셀(같은 그림)은 사본도 하나를 같이 쓴다.
        var firstOf = new int[cels.Count];
        var seen = new Dictionary<PixelImage, int>(ReferenceEqualityComparer.Instance);
        for (int i = 0; i < cels.Count; i++) firstOf[i] = seen.TryAdd(cels[i].Source, i) ? i : seen[cels[i].Source];
        var copies = new PixelImage[cels.Count];
        Parallel.For(0, cels.Count, i =>
        {
            if (firstOf[i] == i) copies[i] = cels[i].Source.Clone();
        });
        for (int i = 0; i < cels.Count; i++)
        {
            if (firstOf[i] == i && project.LinkColorRaw(cels[i].Source) is var color and >= 0) copy.SetLinkColorRaw(copies[i], color);
            copy.SetCelRaw(cels[i].Layer, cels[i].Frame, copies[firstOf[i]], cels[i].Skin);
        }
        if (project.TimelapseIfAny is { } timelapse) copy.Timelapse.CopyFrom(timelapse);
        copy.ExportedFiles = project.ExportedFiles;
        copy.Path = fullPath;
        copy.IsDirty = false;
        return copy;
    }
}
