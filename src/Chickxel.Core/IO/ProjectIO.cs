using System.Drawing;
using System.Globalization;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Chickxel.Core.Effects;
using Chickxel.Core.Model;
using Chickxel.Core.Edit;
using Chickxel.Core.Scripting;

namespace Chickxel.Core.IO;

/// <summary>저장 결과: 프로젝트 파일 경로와 (켜져 있었으면) 내보내기 결과.</summary>
public sealed record ProjectSaveResult(string ProjectPath, ProjectExportResult? Export)
{
    /// <summary>타일셋 파일에 쓰지 못한 것(프로젝트 파일은 저장됨). 없으면 빈 목록.</summary>
    public IReadOnlyList<string> TilesetWarnings { get; init; } = [];
}

/// <summary>
/// <c>.chickxel</c> 프로젝트 파일 읽기/쓰기. 형식은 ZIP:
/// <c>project.json</c>(버전 7, 캔버스·레이어(종류·부모·스킨·자리 있는 레이어의 크기·자리·테두리·피벗·효과)·프레임·태그·스킨 프리셋·Unity·내보내기 설정,
/// 스크립트 효과가 있으면 스크립트 표 <c>scripts</c>: 원문 해시 → 원문, 링크된 셀이 있으면 <c>celLinks</c>: 같은 그림을 같이 쓰는 셀) +
/// <c>cels/L{레이어 번호}_F{프레임 번호}.png</c>(레이어의 첫 스킨 셀 — 자리 있는 레이어는 자기 크기, 일반 레이어는 캔버스 크기) +
/// <c>cels/L{레이어}_F{프레임}_S{스킨 번호}.png</c>(첫 스킨이 아닌 스킨 셀, 스킨 번호 = 그 레이어의 스킨 목록 번호 1~) +
/// <c>overflow/L{레이어}_F{프레임}[_S{스킨 번호}]_X{x}_Y{y}.png</c>(일반 레이어 셀의 캔버스 밖 그림, 스킨마다) +
/// <c>thumbnail.png</c>(첫 프레임 합성, 긴 변 <see cref="ThumbnailMaxSize"/>px 이하 — 읽을 때는 쓰지 않고 Windows 탐색기 미리보기가 읽음, 압축 없이 저장).
/// 빈 셀은 생략, 번호는 0부터, 레이어 0 = 맨 아래. 나무는 레이어마다 부모 번호(<c>parent</c>)로 적는다(자손은 그 레이어 바로 아래 번호들).
/// <para>
/// 버전 6 이하 파일(그룹·부위)은 레이어 나무로 바꿔 읽는다: 그룹 → 같은 이름의 셀 없는 캔버스 크기 레이어(자리 (0,0), 피벗·보이기·잠금·불투명도·접기·자동 배치 그대로,
/// 효과는 자손까지 합친 그림에 — <see cref="LayerEffect.IncludeChildren"/>), 그 부위들 → 자식(순서 그대로). 그룹 전체 스킨 → 부위마다 같은 이름의 스킨(그룹 스킨 순서,
/// 첫 스킨 = 기본) + 전체 스킨이 둘 이상이면 스킨마다 같은 이름의 스킨 프리셋, 부위 전용 스킨 → 그 부위의 스킨, 착장 → 같은 이름의 스킨 프리셋.
/// 버전 2 이하 파일은 그룹마다 스킨 "기본" 하나로 본다. 버전 1 아틀라스 파일(<c>kind: Atlas</c>, <c>atlas/S{스프라이트}_L{레이어}.png</c>)은
/// 빈 부모 레이어 "부위" + 스프라이트마다 자식 레이어 하나로 바꿔 읽는다(레이어 아틀라스 이름은 예전 내보내기 이름이라 Unity guid·spriteID가 유지됨).
/// </para>
/// </summary>
public static partial class ProjectIO
{
    /// <summary>
    /// 7 = 레이어 나무를 쓰는 판: 레이어 종류는 일반·자리 있는 레이어(<c>Part</c>)·타일맵, 부모(<c>parent</c>)는 아무 자리 있는 레이어, 스킨(<c>skins</c>·<c>activeSkin</c>)은
    /// 일반·자리 있는 레이어마다, 스킨 프리셋(<c>presets</c>), 효과 대상(<c>includeChildren</c>). 6 이하 파일은 바꿔 읽는다(<see cref="SpriteProject.ConvertedFromVersion"/>).
    /// 6 = 타일맵 레이어(레이어의 <c>tilesetKey</c>·<c>tileOrigin</c>, 맵 <c>tilemaps/L{레이어}.bin</c>, 타일셋 <c>tilesets</c> + <c>tilesets/&lt;이름표&gt;.chickxel-tileset</c>)를 쓰는 판.
    /// 5 = 레이어마다 피벗(일반 레이어·그룹 포함 — 레이어의 <c>pivot</c>, 프레임의 <c>layerPivots</c>)과 캔버스 피벗의 대표 레이어(<c>pivotLayer</c>)를 쓰는 판.
    /// 4 이하 파일은 일반 레이어·그룹이 캔버스 피벗(기본 + 프레임마다)을 자기 피벗으로 갖도록 바꿔 읽는다(그림은 그대로).
    /// 4 = 레이어 효과를 안정된 종류 ID와 설정 객체로 쓰는 판(<see cref="EffectCodec"/>). 3 이하의 짧은 효과 ID는 읽을 때 바꾼다.
    /// </summary>
    public const int CurrentVersion = 7;

    /// <summary>
    /// 8 = 7 + 타일맵 자유 배치(<c>tileFreePlacement</c>·<c>tileFreeFloors</c>, 그 층의 기준점은 픽셀). 자유 층이 있는 파일만 8로 써서
    /// 자유 층을 모르는 옛 판이 픽셀 기준점을 칸으로 잘못 읽고 저장하며 지우지 않게 한다(옛 판은 더 새 파일이라 열지 않음).
    /// </summary>
    public const int FreeFloorVersion = 8;

    /// <summary>
    /// 9 = 8 + 레이어 블렌드 모드·클리핑·마스크(레이어의 <c>blend</c>·<c>clip</c>·<c>mask</c>). 그것을 쓰는 레이어가 있는 파일만 9로 써서, 모르는 옛 판이
    /// 마스크 레이어를 그림으로 그리거나 저장하며 설정을 지우지 않게 한다(옛 판은 더 새 파일이라 열지 않음).
    /// </summary>
    public const int LayerBlendVersion = 9;
    public const string ProjectEntryName = "project.json";
    public const string ThumbnailEntryName = "thumbnail.png";

    /// <summary><see cref="ThumbnailEntryName"/>의 긴 변 최대 크기(px). 더 큰 캔버스는 최근접으로 줄여 넣는다.</summary>
    public const int ThumbnailMaxSize = 256;

    internal static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        // 줄바꿈은 OS와 관계없이 LF — Windows·macOS에서 같은 문서를 저장하면 같은 바이트(버전 관리에서 줄바꿈만 바뀌지 않게)
        NewLine = "\n",
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    [GeneratedRegex(@"^cels/L(\d+)_F(\d+)(?:_S(\d+))?\.png$", RegexOptions.IgnoreCase)]
    private static partial Regex CelEntry();

    [GeneratedRegex(@"^overflow/L(\d+)_F(\d+)(?:_S(\d+))?_X(-?\d+)_Y(-?\d+)\.png$", RegexOptions.IgnoreCase)]
    private static partial Regex OverflowEntry();

    /// <summary>일반 레이어 셀의 캔버스 밖 그림 PNG 이름(왼쪽 위 = 캔버스 좌표 (<paramref name="x"/>, <paramref name="y"/>)).</summary>
    /// <param name="skinIndex">레이어의 스킨 번호(0 = 첫 스킨, 이름에 넣지 않음).</param>
    public static string OverflowEntryName(int layerIndex, int frameIndex, int x, int y, int skinIndex = 0)
        => skinIndex == 0
            ? string.Create(CultureInfo.InvariantCulture, $"overflow/L{layerIndex}_F{frameIndex}_X{x}_Y{y}.png")
            : string.Create(CultureInfo.InvariantCulture, $"overflow/L{layerIndex}_F{frameIndex}_S{skinIndex}_X{x}_Y{y}.png");

    /// <param name="skinIndex">레이어의 스킨 번호(0 = 첫 스킨, 이름에 넣지 않음).</param>
    public static string CelEntryName(int layerIndex, int frameIndex, int skinIndex = 0)
        => skinIndex == 0 ? $"cels/L{layerIndex}_F{frameIndex}.png" : $"cels/L{layerIndex}_F{frameIndex}_S{skinIndex}.png";

    /// <summary>
    /// 저장할 때 스크립트 원문 해시가 온 상점 패키지 ID를 찾는다(앱의 에셋 라이브러리 — 아무 스레드에서나 불림, 없으면 파일에서 읽은 것만 남음).
    /// 받는 사람의 라이브러리에 없는 효과를 상점에서 받게 한다(<see cref="SpriteProject.ScriptStores"/>).
    /// </summary>
    public static Func<string, string?>? ScriptStoreOf { get; set; }

    /// <summary>
    /// 프로젝트에 등록된 내보내기 결과 경로(파일 존재 여부와 무관): 지금 설정으로 만들 결과(프레임 시트 파일들, 부위가 있으면 부위 아틀라스 파일들,
    /// 켜져 있으면 Sprite Library 파일들) + 마지막으로 내보낸 기록의 이미지·<c>.spriteLib</c>. project.json만 읽어 셀은 풀지 않는다
    /// (부위·스킨은 내용과 무관하게 셈). 읽을 수 없으면 빈 목록.
    /// </summary>
    /// <param name="cipher">프로젝트 파일에 암호화해 적은 경로를 풀 이 설치의 암호(<see cref="LocalPathCipher"/>). null이면 풀지 않는다.</param>
    public static IReadOnlyList<string> GetRegisteredExportPaths(string projectPath, LocalPathCipher? cipher)
    {
        ProjectDto dto;
        try
        {
            using var zip = ZipFile.OpenRead(projectPath);
            dto = ReadDto(zip);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            return [];
        }
        return RegisteredPaths(dto, Path.GetFullPath(projectPath), cipher);
    }

    private static List<string> RegisteredPaths(ProjectDto dto, string fullProjectPath, LocalPathCipher? cipher)
    {
        var paths = new List<string>();
        if (dto.Width >= 1 && dto.Height >= 1 && dto.Width <= PixelImage.MaxSize && dto.Height <= PixelImage.MaxSize)
        {
            var (project, _) = FromDto(dto, null, cipher);
            var (frames, parts) = ProjectExport.GetOutputPaths(project, fullProjectPath, assumePartContent: true);
            paths.AddRange(frames);
            paths.AddRange(parts);
            paths.AddRange(ProjectExport.GetLibraryPaths(project, fullProjectPath, assumePartContent: true));
            paths.AddRange(ProjectExport.GetUnityAssetPaths(project, fullProjectPath, assumePartContent: true));
            paths.AddRange(ProjectExport.GetEngineDataPaths(project, fullProjectPath));
            paths.AddRange(project.Export.Animations.SelectMany(a => AnimationExportWriter.OutputPaths(project, a, fullProjectPath)));
            foreach (var sheet in project.Export.Entries.Where(e => e.Sheet is not null).Select(e => e.Sheet!))
            {
                using var _ = ProjectExport.UseSheet(sheet);
                var (sf, sp) = ProjectExport.GetOutputPaths(project, fullProjectPath, assumePartContent: true);
                paths.AddRange(sf);
                paths.AddRange(sp);
                paths.AddRange(ProjectExport.GetLibraryPaths(project, fullProjectPath, assumePartContent: true));
                paths.AddRange(ProjectExport.GetUnityAssetPaths(project, fullProjectPath, assumePartContent: true));
                paths.AddRange(ProjectExport.GetEngineDataPaths(project, fullProjectPath));
            }
        }
        var outputs = Enum.GetValues<ExportImageFormat>().Select(f => f.Extension())
            .Append(ProjectExport.SpriteLibraryExtension).Append(".gif").Append(ProjectExport.PrefabExtension).Append(ProjectExport.ClipExtension).Append(ProjectExport.ControllerExtension)
            .Append(ProjectExport.GodotResourceExtension).Append(ProjectExport.GodotSceneExtension).Append(ProjectExport.JsonDataExtension)
            .Append(TiledExport.MapExtension).Append(TiledExport.TilesetExtension).Append(ProjectExport.TileAssetExtension).ToArray();
        foreach (var file in ResolveRecord(dto.Exported, fullProjectPath) ?? [])
            if (outputs.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase) && !paths.Contains(file, StringComparer.OrdinalIgnoreCase))
                paths.Add(file);
        return paths;
    }

    /// <summary>
    /// 내보내기 기록 → 전체 경로. 기록한 프로젝트 파일 이름(<c>owner</c>)이 지금 이름과 다르면(밖에서 복사·이름 바꿈) 남의 기록이므로 null.
    /// </summary>
    private static List<string>? ResolveRecord(ExportRecordDto? record, string? fullProjectPath)
    {
        if (record?.Files is null || fullProjectPath is null
            || !string.Equals(record.Owner, Path.GetFileName(fullProjectPath), StringComparison.OrdinalIgnoreCase)) return null;
        var dir = Path.GetDirectoryName(fullProjectPath) ?? "";
        var files = new List<string>(record.Files.Count);
        foreach (var f in record.Files)
        {
            if (string.IsNullOrWhiteSpace(f)) continue;
            try
            {
                files.Add(Path.GetFullPath(Path.Combine(dir, f)));
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
            }
        }
        return files;
    }

    private static ExportRecordDto? ToRecordDto(IReadOnlyList<string>? files, string? fullProjectPath)
    {
        if (files is null || fullProjectPath is null) return null;
        var dir = Path.GetDirectoryName(fullProjectPath) ?? "";
        return new ExportRecordDto
        {
            Owner = Path.GetFileName(fullProjectPath),
            Files = files.Select(f => Path.GetRelativePath(dir, f).Replace('\\', '/')).ToList(),
        };
    }

    /// <summary>
    /// Returns the existing, default-named exports (frame sheet <c>{project}.png</c> and its per-tag files, parts atlas <c>{project}_parts.png</c>
    /// and its per-part files — from the current settings and the last export record) and their existing companions.
    /// A custom folder or filename is never treated as owned by the project browser.
    /// Read only project.json so browsing a large project does not decode its cels.
    /// </summary>
    /// <param name="cipher">Decrypts export paths stored with <see cref="LocalPathCipher"/>; null leaves them encrypted (treated as unreadable).</param>
    public static string[] GetOwnedDefaultExportPaths(string projectPath, LocalPathCipher? cipher)
    {
        var owned = new List<string>();
        foreach (var png in GetOwnedDefaultPngs(projectPath, cipher))
        {
            owned.Add(png);
            owned.AddRange(DocumentIO.GetCompanionPaths(png).Where(File.Exists));
        }
        return owned.ToArray();
    }

    /// <summary>
    /// Existing default-named export images owned by the project (frame sheets first, then parts atlases, then other recorded files):
    /// in the project folder, named <c>{project}.*</c> or <c>{project}_*</c>, never a custom parts atlas name.
    /// </summary>
    private static List<string> GetOwnedDefaultPngs(string projectPath, LocalPathCipher? cipher)
    {
        ProjectDto dto;
        using (var zip = ZipFile.OpenRead(projectPath))
            dto = ReadDto(zip);
        var export = dto.Export;
        if (export is not { OnSave: true } || !string.IsNullOrWhiteSpace(LocalPathCipher.UnprotectWith(cipher, export.Folder))
            || !string.IsNullOrWhiteSpace(LocalPathCipher.UnprotectWith(cipher, export.FileName))) return [];

        var full = Path.GetFullPath(projectPath);
        var dir = Path.GetDirectoryName(full) ?? "";
        var stem = Path.GetFileNameWithoutExtension(full);
        var customParts = LocalPathCipher.UnprotectWith(cipher, export.PartsFileName) is { } parts && !string.IsNullOrWhiteSpace(parts) ? parts.Trim() : null;
        return RegisteredPaths(dto, full, cipher)
            .Where(p => IsDefaultNamed(p, dir, stem) && !(customParts is not null && HasStem(Path.GetFileName(p), customParts)) && File.Exists(p))
            .ToList();
    }

    /// <summary>프로젝트 폴더에 있고 이름이 <c>{stem}.…</c> 또는 <c>{stem}_…</c>인지(기본 이름 내보내기·그 .meta).</summary>
    private static bool IsDefaultNamed(string path, string dir, string stem)
        => string.Equals(Path.GetDirectoryName(path), dir, StringComparison.OrdinalIgnoreCase) && HasStem(Path.GetFileName(path), stem);

    /// <summary>이름이 <c>{stem}.…</c>, <c>{stem}_…</c>, <c>{stem}@…</c>(스킨·스킨 프리셋 파일)인지.</summary>
    internal static bool HasStem(string fileName, string stem)
        => fileName.StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase) || fileName.StartsWith(stem + "_", StringComparison.OrdinalIgnoreCase)
           || fileName.StartsWith(stem + ProjectExport.SkinSeparator, StringComparison.OrdinalIgnoreCase);

    /// <summary>기본 이름 파일의 프로젝트 이름 바꾼 뒤 경로(<c>hero_walk.png</c> → <c>knight_walk.png</c>).</summary>
    private static string RenamedDefault(string path, string oldStem, string newDir, string newStem)
        => Path.Combine(newDir, newStem + Path.GetFileName(path)[oldStem.Length..]);

    /// <summary>
    /// 프로젝트 이름을 바꾼 뒤의 내보내기 기록: 프로젝트 폴더의 기본 이름 파일 중 함께 옮겨진 것(옛 자리에 없고 새 이름에 있음)을 새 경로로.
    /// 열린 프로젝트의 메모리 기록에도 쓴다.
    /// </summary>
    public static IReadOnlyList<string>? RemapExportRecord(IReadOnlyList<string>? files, string oldProjectPath, string newProjectPath)
    {
        if (files is null) return null;
        var oldFull = Path.GetFullPath(oldProjectPath);
        var newFull = Path.GetFullPath(newProjectPath);
        var oldDir = Path.GetDirectoryName(oldFull) ?? "";
        var oldStem = Path.GetFileNameWithoutExtension(oldFull);
        var newDir = Path.GetDirectoryName(newFull) ?? "";
        var newStem = Path.GetFileNameWithoutExtension(newFull);
        return files.Select(f =>
        {
            var full = Path.GetFullPath(f);
            if (!IsDefaultNamed(full, oldDir, oldStem)) return full;
            var moved = RenamedDefault(full, oldStem, newDir, newStem);
            return !File.Exists(full) && File.Exists(moved) ? moved : full;
        }).ToList();
    }

    /// <summary>
    /// Renames a project and its owned default exports together, without replacing any destination.
    /// The export record inside the renamed project is updated to the new names.
    /// </summary>
    /// <param name="cipher">Decrypts export paths stored with <see cref="LocalPathCipher"/>; null leaves them encrypted (treated as unreadable).</param>
    public static void RenameWithOwnedDefaultExport(string oldProjectPath, string newProjectPath, LocalPathCipher? cipher)
    {
        var oldFull = Path.GetFullPath(oldProjectPath);
        var newFull = Path.GetFullPath(newProjectPath);
        var oldStem = Path.GetFileNameWithoutExtension(oldFull);
        var newDir = Path.GetDirectoryName(newFull) ?? "";
        var newStem = Path.GetFileNameWithoutExtension(newFull);
        var paths = new List<(string Source, string Destination)>();
        var newPngs = new List<string>();
        foreach (var oldPng in GetOwnedDefaultPngs(oldProjectPath, cipher))
        {
            var newPng = RenamedDefault(oldPng, oldStem, newDir, newStem);
            newPngs.Add(newPng);
            paths.Add((oldPng, newPng));
            foreach (var source in DocumentIO.GetCompanionPaths(oldPng).Where(File.Exists))
                paths.Add((source, newPng + source[oldPng.Length..]));
        }
        paths.Add((oldProjectPath, newProjectPath));

        foreach (var (source, destination) in paths)
            if (!string.Equals(source, destination, StringComparison.OrdinalIgnoreCase) && File.Exists(destination))
                throw new IOException(Chickxel.Core.Localization.DomainStrings.FormatFile_NameExists(name: Path.GetFileName(destination)));

        // An orphan companion at the new name must not become associated with the moved PNG.
        foreach (var newPng in newPngs)
            foreach (var destination in DocumentIO.GetCompanionPaths(newPng))
                if (!paths.Any(p => string.Equals(p.Destination, destination, StringComparison.OrdinalIgnoreCase))
                    && File.Exists(destination))
                    throw new IOException(Chickxel.Core.Localization.DomainStrings.FormatFile_NameExists(name: Path.GetFileName(destination)));

        var moved = new List<(string Source, string Destination)>();
        try
        {
            foreach (var (source, destination) in paths)
            {
                MoveWithoutReplacing(source, destination);
                moved.Add((source, destination));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                for (int i = moved.Count - 1; i >= 0; i--)
                    MoveWithoutReplacing(moved[i].Destination, moved[i].Source);
            }
            catch (Exception rollback) when (rollback is IOException or UnauthorizedAccessException)
            {
                throw new IOException(Chickxel.Core.Localization.DomainStrings.Project_RenameRestoreFailed, new AggregateException(ex, rollback));
            }
            throw;
        }
        UpdateRecordAfterRename(oldFull, newFull);
    }

    /// <summary>
    /// 이름을 바꾼 프로젝트 파일 안의 내보내기 기록을 새 이름으로 고쳐 쓴다(project.json만 바꾸고 나머지 항목은 그대로 복사).
    /// 기록이 없거나 고칠 수 없으면 그대로 둔다(기록은 정리·숨김에만 쓰이고, 남의 기록으로 보이면 무시되므로 안전).
    /// </summary>
    private static void UpdateRecordAfterRename(string oldFull, string newFull)
    {
        var temp = newFull + ".chickxel-tmp";
        try
        {
            ProjectDto dto;
            using (var src = ZipFile.OpenRead(newFull))
            {
                dto = ReadDto(src);
                if (ResolveRecord(dto.Exported, oldFull) is not { } files) return;
                dto.Exported = ToRecordDto(RemapExportRecord(files, oldFull, newFull), newFull);
                using var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None);
                using var dst = new ZipArchive(fs, ZipArchiveMode.Create);
                WriteProjectJson(dst, dto);
                foreach (var e in src.Entries)
                {
                    if (string.Equals(e.FullName, ProjectEntryName, StringComparison.Ordinal)) continue;
                    var copy = dst.CreateEntry(e.FullName, CompressionLevel.NoCompression);
                    using var from = e.Open();
                    using var to = copy.Open();
                    from.CopyTo(to);
                }
            }
            FileReplace.Commit(temp, newFull);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    private static void MoveWithoutReplacing(string source, string destination)
    {
        if (string.Equals(source, destination, StringComparison.Ordinal)) return;
        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
        {
            // Windows requires a distinct intermediate name for case-only changes.
            var temp = source + "." + Guid.NewGuid().ToString("N") + ".rename-tmp";
            File.Move(source, temp);
            try { File.Move(temp, destination); }
            catch
            {
                File.Move(temp, source);
                throw;
            }
        }
        else File.Move(source, destination);
    }

    // ───────────── 읽기 ─────────────

    /// <summary>
    /// 프로젝트 파일을 연다(경로 설정, 수정됨 아님). 손상·지원하지 않는 버전이면 <see cref="InvalidDataException"/>.
    /// 읽지 못한 셀은 빈 셀이 되고 <paramref name="warnings"/>에 적힌다. 버전 1 아틀라스 파일은 부위 레이어로 바꿔 읽는다.
    /// </summary>
    /// <param name="cipher">프로젝트 파일에 암호화해 적은 경로를 풀 이 설치의 암호(<see cref="LocalPathCipher"/>). null이면 풀지 않는다.</param>
    /// <param name="progress">진행(셀 PNG 풀기). 셀이 없으면 단계를 잡지 않는다.</param>
    public static SpriteProject Load(string path, LocalPathCipher? cipher, ICollection<string>? warnings = null, WorkProgress? progress = null)
    {
        var full = Path.GetFullPath(path);
        SpriteProject project;
        using (var fs = File.OpenRead(full))
            project = Load(fs, warnings, full, progress, cipher);
        project.Path = full;
        project.IsDirty = false;
        return project;
    }

    /// <inheritdoc cref="Load(string, LocalPathCipher?, ICollection{string}?, WorkProgress?)"/>
    public static SpriteProject Load(Stream stream, LocalPathCipher? cipher, ICollection<string>? warnings = null) => Load(stream, warnings, null, null, cipher);

    /// <param name="fullPath">프로젝트 파일 경로. 버전 1 아틀라스의 예전 내보내기 이름(파일 이름, null이면 "sprite")과 내보내기 기록에 쓴다.</param>
    private static SpriteProject Load(Stream stream, ICollection<string>? warnings, string? fullPath, WorkProgress? progress, LocalPathCipher? cipher)
    {
        var baseName = fullPath is null ? null : Path.GetFileNameWithoutExtension(fullPath);
        ZipArchive zip;
        try
        {
            zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.FormatProject_InvalidFile(error: ex.Message), ex);
        }

        using (zip)
        {
            var dto = ReadDto(zip);
            if (dto.Width < 1 || dto.Height < 1 || dto.Width > PixelImage.MaxSize || dto.Height > PixelImage.MaxSize)
                throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.FormatProject_InvalidCanvas(width: dto.Width, height: dto.Height));
            if (dto.Kind == V1Kind.Atlas) return ConvertV1Atlas(zip, dto, warnings, baseName ?? "sprite", cipher);

            var (project, files) = FromDto(dto, warnings, cipher);
            if (fullPath is not null) LegacyAutoEngine(project, dto, fullPath);
            project.ExportedFiles = ResolveRecord(dto.Exported, fullPath);
            ReadTiles(zip, dto, files.Layers, project, fullPath, warnings, cipher);
            ReadModels(zip, files.Layers, project, warnings);
            // 예전 합치기로 첫 타일셋 층에 뭉친 다른 타일셋의 칸을 제 층으로(읽고 바로 — 실행취소 기록 없음)
            project.UpgradeCombinedTileFloors();
            // 링크된 셀은 같이 쓰는 앞 프레임 셀 그림을 쓰므로 그 셀의 PNG(예전 판이 읽도록 따로 든 것)는 풀지 않는다
            var links = ReadCelLinks(dto.CelLinks, files, project.Frames.Count, warnings);
            var linked = links.Select(l => (l.Layer, l.Frame, l.SkinIndex)).ToHashSet();
            // 셀 PNG는 ZIP에서 차례대로 읽어 여러 코어에서 풀고, 프로젝트·경고에는 파일 차례대로 넣는다(한 번에 차례대로 읽은 것과 같다).
            var slots = new List<(ZipArchiveEntry Entry, Layer? Layer, int Frame, Skin? Skin, Point? Overflow)>();
            foreach (var e in zip.Entries)
            {
                var name = e.FullName.Replace('\\', '/');
                if (OverflowEntry().Match(name) is { Success: true } om)
                {
                    // 캔버스 밖 그림: 일반 레이어 셀만(그 밖의 것은 쓰지 않는 항목으로 알림).
                    if (TryIndex(om, 1, files.Layers.Count, out var oli) && TryIndex(om, 2, project.Frames.Count, out var ofi)
                        && files.Layers[oli].Kind == LayerKind.Normal && TrySkin(om, files, oli, out var oskin)
                        && int.TryParse(om.Groups[4].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var ox)
                        && int.TryParse(om.Groups[5].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var oy))
                        slots.Add((e, files.Layers[oli], ofi, oskin, new Point(ox, oy)));
                    else slots.Add((e, null, 0, null, null));
                    continue;
                }
                if (CelEntry().Match(name) is not { Success: true } m) continue;
                if (!TryIndex(m, 1, files.Layers.Count, out var li) || !TryIndex(m, 2, project.Frames.Count, out var fi) || !TrySkin(m, files, li, out var skin))
                    slots.Add((e, null, 0, null, null));
                else if (!linked.Contains((li, fi, SkinIndexOf(m))))
                    slots.Add((e, files.Layers[li], fi, skin, null));
            }
            var cels = new (PixelImage? Image, string? Warning)[slots.Count];
            // 바이트는 묶음씩 읽어 풀고 버린다(파일 전체를 한꺼번에 메모리에 두지 않음). 진행 몫은 ZIP에 적힌 크기로 미리 잡는다.
            long units = 0;
            foreach (var slot in slots)
                if (slot.Layer is not null) units += slot.Entry.Length;
            using (var stage = slots.Count == 0 ? null : progress?.Begin(units))
            {
                int batch = Math.Max(1, Environment.ProcessorCount * 2);
                var bytes = new byte[]?[Math.Min(batch, slots.Count)];
                for (int start = 0; start < slots.Count; start += batch)
                {
                    int count = Math.Min(batch, slots.Count - start), first = start;
                    for (int i = 0; i < count; i++)
                        if (slots[first + i].Layer is not null)
                            (bytes[i], cels[first + i].Warning) = ReadBytes(slots[first + i].Entry);
                    Parallel.For(0, count, i =>
                    {
                        if (bytes[i] is not { } png) return;
                        var slot = slots[first + i];
                        cels[first + i] = slot.Overflow is null
                            ? DecodeCel(slot.Entry.FullName, png, project.CelSize(slot.Layer!))
                            : DecodeCel(slot.Entry.FullName, png, null);
                        stage?.Step(png.Length);
                    });
                    Array.Clear(bytes);
                }
            }
            for (int i = 0; i < slots.Count; i++)
            {
                var (e, layer, fi, skin, overflowAt) = slots[i];
                if (layer is null)
                {
                    warnings?.Add(Chickxel.Core.Localization.DomainStrings.FormatProject_UnusedCell(name: e.FullName));
                    continue;
                }
                if (cels[i].Warning is { } warning) warnings?.Add(warning);
                if (cels[i].Image is not { } img) continue;
                if (overflowAt is { } at) project.SetOverflowRaw(layer, project.Frames[fi], img, at, skin);
                else project.SetCelRaw(layer, project.Frames[fi], img, skin);
            }
            ApplyCelLinks(project, files, links);
            ApplyCelLinkColors(project, files, dto.CelLinkColors);
            project.ConformLoaded();
            ReadTimelapse(zip, project, warnings);
            return project;
        }
    }

    /// <summary>
    /// 셀·캔버스 밖 그림 파일의 스킨 번호(<c>_S{n}</c>, 없으면 첫 스킨 — <c>_S0</c>은 쓰지 않으므로 잘못된 이름)가 그 레이어의 스킨인지.
    /// 버전 6 이하 부위의 번호는 그룹 스킨 번호(<see cref="ConvertLegacySkins"/>의 표로 부위 스킨에 이음).
    /// </summary>
    private static bool TrySkin(Match m, FileIndex files, int layer, [NotNullWhen(true)] out Skin? skin)
    {
        skin = null;
        if (m.Groups[3].Success && (!TryIndex(m, 3, int.MaxValue, out var si) || si == 0)) return false;
        return files.TrySkin(layer, SkinIndexOf(m), out skin);
    }

    /// <summary>파일 이름의 스킨 번호(<see cref="TrySkin(Match, FileIndex, int, out Skin?)"/>를 통과한 것만).</summary>
    private static int SkinIndexOf(Match m) => m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0;

    /// <summary><c>project.json</c>을 읽고 버전을 확인한다.</summary>
    private static ProjectDto ReadDto(ZipArchive zip)
    {
        var entry = zip.GetEntry(ProjectEntryName)
                    ?? throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.Project_MissingInfo);
        ProjectDto dto;
        try
        {
            using var s = entry.Open();
            dto = JsonSerializer.Deserialize<ProjectDto>(s, Options)
                  ?? throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.Project_EmptyInfo);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(Chickxel.Core.Localization.DomainStrings.FormatProject_CorruptInfo(error: ex.Message), ex);
        }
        EnsureReadableVersion(dto.Version);
        return dto;
    }

    /// <summary>셀 PNG를 읽어 <paramref name="size"/>로 맞춘다(크기가 다르면 왼쪽 위에 맞추고 알림). 읽지 못하면 null.</summary>
    private static PixelImage? ReadCel(ZipArchiveEntry e, Size size, ICollection<string>? warnings)
    {
        var (bytes, readError) = ReadBytes(e);
        var (image, warning) = bytes is null ? (null, readError) : DecodeCel(e.FullName, bytes, size);
        if (warning is not null) warnings?.Add(warning);
        return image;
    }

    /// <summary>ZIP 항목의 바이트. 읽지 못하면 null과 알림.</summary>
    private static (byte[]? Bytes, string? Warning) ReadBytes(ZipArchiveEntry e)
    {
        try
        {
            using var es = e.Open();
            using var ms = new MemoryStream();
            es.CopyTo(ms);
            return (ms.ToArray(), null);
        }
        catch (InvalidDataException ex)
        {
            return (null, Chickxel.Core.Localization.DomainStrings.FormatProject_CellReadFailed(name: e.FullName, error: ex.Message));
        }
    }

    /// <summary>
    /// 셀 PNG를 풀어 <paramref name="size"/>로 맞춘다(크기가 다르면 왼쪽 위에 맞추고 알림, null이면 크기 그대로). 풀지 못하면 null과 알림. 아무 스레드에서나 불러도 된다.
    /// </summary>
    private static (PixelImage? Image, string? Warning) DecodeCel(string name, byte[] png, Size? size)
    {
        PixelImage img;
        try
        {
            using var ms = new MemoryStream(png, writable: false);
            img = PngIO.Load(ms);
        }
        catch (InvalidDataException ex)
        {
            return (null, Chickxel.Core.Localization.DomainStrings.FormatProject_CellReadFailed(name: name, error: ex.Message));
        }
        if (size is not { } s || img.Size == s) return (img, null);
        var fitted = new PixelImage(s.Width, s.Height);
        fitted.Blit(img, 0, 0);
        return (fitted, Chickxel.Core.Localization.DomainStrings.FormatProject_CellResized(name: name));
    }

    private static bool TryIndex(Match m, int group, int count, out int index)
        => int.TryParse(m.Groups[group].Value, NumberStyles.None, CultureInfo.InvariantCulture, out index) && index < count;

    /// <summary>파일 목록 썸네일: 첫 프레임 합성.</summary>
    /// <param name="cipher">암호화해 적은 타일셋 경로를 풀 이 설치의 암호. null이면 프로젝트 안 사본을 쓴다.</param>
    public static PixelImage LoadThumbnail(string path, LocalPathCipher? cipher) => Load(path, cipher).Flatten(0);

    // ───────────── 변환 ─────────────

    private static ProjectDto ToDto(SpriteProject p, string? projectPath) => new()
    {
        Version = p.UsesLayerBlending ? LayerBlendVersion
            : p.Layers.Any(l => l.Tiles is { FreePlacement: true } or { FreeFloors.Length: > 0 }) ? FreeFloorVersion : CurrentVersion,
        Width = p.Width,
        Height = p.Height,
        Layers = p.Layers.Select(l => new LayerDto
        {
            Name = l.Name,
            Visible = l.Visible,
            Locked = l.Locked,
            Opacity = l.Opacity,
            Blend = l.BlendMode == LayerBlendMode.Normal ? null : l.BlendMode,
            Clip = l.ClipToBelow ? true : null,
            Mask = l.IsMask ? true : null,
            Kind = l.Kind switch { LayerKind.Part => FileLayerKind.Part, LayerKind.Tilemap => FileLayerKind.Tilemap, _ => null },
            Parent = l.Parent is { } parent ? p.IndexOf(parent) : null,
            Collapsed = l.Collapsed ? true : null,
            EffectsCollapsed = l.EffectsCollapsed ? true : null,
            PartWidth = l.IsPart ? l.PartSize.Width : null,
            PartHeight = l.IsPart ? l.PartSize.Height : null,
            PartX = l.IsPart ? l.PartOffset.X : null,
            PartY = l.IsPart ? l.PartOffset.Y : null,
            Pivot = PivotDto.From(l.Pivot),
            PartBorder = l.IsPart && !l.PartBorder.IsNone ? [l.PartBorder.Left, l.PartBorder.Top, l.PartBorder.Right, l.PartBorder.Bottom] : null,
            PartSource = l.IsPart && l.PartSourceRect is { } r ? [r.X, r.Y, r.Width, r.Height] : null,
            Skins = l.IsTilemap ? null : l.Skins.Select(s => s.Name).ToList(),
            ActiveSkin = !l.IsTilemap && IndexOf(l.Skins, l.ActiveSkin!) is > 0 and var ai ? ai : null,
            Effects = l.Effects.Count > 0 ? l.Effects.Select(e => (JsonObject?)EffectCodec.Write(e)).ToList() : null,
            AutoLayout = l is { IsPart: true, AutoLayout: { } al } ? GroupLayoutDto.From(al) : null,
            TilesetKeys = l.Tiles is { } td ? [.. td.TilesetKeys] : null,
            TileOrigin = l.Tiles is { Origin: { IsEmpty: false } o } ? [o.X, o.Y] : null,
            TileHidden = l.Tiles is { HiddenFloors.Length: > 0 } th ? [.. th.HiddenFloors] : null,
            TileLocked = l.Tiles is { LockedFloors.Length: > 0 } tl ? [.. tl.LockedFloors] : null,
            TileFreePlacement = l.Tiles is { FreePlacement: true } ? true : null,
            TileFreeFloors = l.Tiles is { FreeFloors.Length: > 0 } tf ? [.. tf.FreeFloors] : null,
            UserData = l.UserData.Length > 0 ? l.UserData : null,
        }).ToList(),
        Frames = p.Frames.Select(f => new FrameDto
        {
            DurationMs = f.DurationMs,
            Pivot = f.Pivot is { } fp ? PivotDto.From(fp) : null,
            Name = f.Name,
            LayerPivots = NullIfEmptyList(f.LayerPivots.Where(kv => p.IndexOf(kv.Key) >= 0)
                .Select(kv => new FrameLayerPivotDto { Layer = p.IndexOf(kv.Key), Pivot = PivotDto.From(kv.Value) }).OrderBy(d => d.Layer).ToList()),
            PartShifts = NullIfEmptyList(f.PartShifts.Where(kv => kv.Key.IsPart && p.IndexOf(kv.Key) >= 0)
                .Select(kv => new FramePartShiftDto { Layer = p.IndexOf(kv.Key), X = kv.Value.X, Y = kv.Value.Y }).OrderBy(d => d.Layer).ToList()),
            ModelPoses = NullIfEmptyList(f.ModelPoses.Where(kv => kv.Key.IsModel && p.IndexOf(kv.Key) >= 0)
                .Select(kv => ModelPoseDto.From(p.IndexOf(kv.Key), kv.Value)).OrderBy(d => d.Layer).ToList()),
        }).ToList(),
        Tags = p.Tags.Select(t => new TagDto
        {
            Name = t.Name, From = t.From, To = t.To, Direction = t.Direction, Loop = t.Loop, Color = t.Color.ToHex(),
            UserData = t.UserData.Length > 0 ? t.UserData : null,
        }).ToList(),
        Regions = RegionDto.From(p.Regions),
        PivotLayer = p.PivotLayer is { } pivotLayer && p.IndexOf(pivotLayer) is >= 0 and var pli ? pli : null,
        Unity = UnityDto.From(p.Sprite),
        Export = ExportDto.From(p.Export, p),
        Presets = p.SkinPresets.Count == 0 ? null : p.SkinPresets.Select(s => new SkinPresetDto
        {
            Name = s.Name,
            Entries = s.Entries.Select(e => SkinRef(p, e.Layer, e.Skin)).OfType<SkinRefDto>().ToList(),
        }).ToList(),
        Exported = ToRecordDto(p.ExportedFiles, projectPath),
        Scripts = p.ScriptsInUse() is { Count: > 0 } scripts ? scripts : null,
        ScriptStores = p.ScriptStoresInUse(ScriptStoreOf) is { Count: > 0 } stores ? stores : null,
        CelLinks = CelLinksOf(p, out var colors),
        CelLinkColors = colors,
        Tilesets = p.AllTilesets.Count == 0 ? null : p.AllTilesets.Select(t => new TilesetRefDto { Key = t.Key, Path = TilesetPathFor(t.SourcePath, projectPath) }).ToList(),
        ColorMode = ColorModeDto(p.ColorMode),
        Palette = PaletteDto(p.Palette),
    };

    /// <summary>
    /// 링크된 셀 표(<see cref="ProjectDto.CelLinks"/>): 레이어 → 스킨 → 프레임 차례로 보며, 앞 프레임과 같은 그림을 쓰는 셀마다
    /// [레이어, 프레임, 그 그림을 처음 쓴 프레임(, 그 레이어의 스킨 번호 — 첫 스킨이면 생략)]. 링크가 없으면 null.
    /// <paramref name="colors"/> = 색이 붙은 링크 묶음마다 [레이어, 묶음의 첫 프레임, 색 번호(, 스킨 번호)](<see cref="ProjectDto.CelLinkColors"/>).
    /// </summary>
    private static List<int[]>? CelLinksOf(SpriteProject p, out List<int[]>? colors)
    {
        var links = new List<int[]>();
        var colorList = new List<int[]>();
        var first = new Dictionary<PixelImage, int>(ReferenceEqualityComparer.Instance);
        var colored = new HashSet<PixelImage>(ReferenceEqualityComparer.Instance);
        for (int li = 0; li < p.Layers.Count; li++)
        {
            var skins = p.Layers[li].Skins;
            for (int si = 0; si < skins.Count; si++)
            {
                first.Clear();
                for (int fi = 0; fi < p.Frames.Count; fi++)
                {
                    if (p.GetCelRaw(p.Layers[li], p.Frames[fi], skins[si]) is not { } cel) continue;
                    if (first.TryAdd(cel, fi)) continue;
                    int from = first[cel];
                    links.Add(si == 0 ? [li, fi, from] : [li, fi, from, si]);
                    // 묶음마다 한 번: 색
                    if (colored.Add(cel) && p.LinkColorRaw(cel) is var color and >= 0)
                        colorList.Add(si == 0 ? [li, from, color] : [li, from, color, si]);
                }
            }
        }
        colors = colorList.Count > 0 ? colorList : null;
        return links.Count > 0 ? links : null;
    }

    /// <summary>읽은 링크 묶음에 파일의 색을 붙인다(맞지 않는 줄은 건너뜀 — 그 묶음은 행에서 쓰지 않은 색으로 보임).</summary>
    private static void ApplyCelLinkColors(SpriteProject project, FileIndex files, List<int[]>? colors)
    {
        foreach (var c in colors ?? [])
        {
            if (c is not { Length: 3 or 4 } || c[1] < 0 || c[1] >= project.Frames.Count || !files.TrySkin(c[0], c.Length > 3 ? c[3] : 0, out var skin)) continue;
            if (project.GetCelRaw(files.Layers[c[0]], project.Frames[c[1]], skin) is { } image) project.SetLinkColorRaw(image, c[2]);
        }
    }

    /// <summary>
    /// 파일의 링크된 셀 표에서 맞는 줄(레이어 번호, 프레임, 같이 쓰는 앞 프레임, 스킨 번호, 스킨). 맞지 않는 줄은 알리고 뺀다
    /// (그 셀은 따로 들어 있는 PNG로 읽힌다).
    /// </summary>
    private static List<(int Layer, int Frame, int From, int SkinIndex, Skin Skin)> ReadCelLinks(List<int[]>? links, FileIndex files, int frameCount,
        ICollection<string>? warnings)
    {
        var list = new List<(int, int, int, int, Skin)>();
        foreach (var link in links ?? [])
        {
            if (link is { Length: 3 or 4 } && link[1] >= 0 && link[1] < frameCount && link[2] >= 0 && link[2] < link[1]
                && files.TrySkin(link[0], link.Length > 3 ? link[3] : 0, out var skin))
                list.Add((link[0], link[1], link[2], link.Length > 3 ? link[3] : 0, skin));
            else warnings?.Add(Chickxel.Core.Localization.DomainStrings.FormatProject_BadCelLink(link: string.Join(", ", link ?? [])));
        }
        return list;
    }

    /// <summary>
    /// 읽은 프로젝트에 링크를 넣는다: 셀마다 같은 레이어·스킨의 앞 프레임 셀 그림을 같이 쓰게 한다.
    /// 앞 프레임 셀이 비었으면(빈 셀은 저장하지 않음) 빈 그림 하나를 같이 쓴다.
    /// </summary>
    private static void ApplyCelLinks(SpriteProject project, FileIndex files, List<(int Layer, int Frame, int From, int SkinIndex, Skin Skin)> links)
    {
        foreach (var (li, fi, from, _, skin) in links.OrderBy(l => l.Frame))
        {
            var layer = files.Layers[li];
            var source = project.GetCelRaw(layer, project.Frames[from], skin);
            if (source is null)
            {
                var size = project.CelSize(layer);
                source = new PixelImage(size.Width, size.Height);
                project.SetCelRaw(layer, project.Frames[from], source, skin);
            }
            project.SetCelRaw(layer, project.Frames[fi], source, skin);
        }
    }

    /// <summary>알림에 보일 해시 앞부분(12자).</summary>
    private static string ShortHash(string? hash) => hash is null ? "" : hash.Length > 12 ? hash[..12] : hash;

    private static List<T>? NullIfEmpty<T>(IEnumerable<T> items) => items.ToList() is { Count: > 0 } list ? list : null;

    private static int IndexOf<T>(IReadOnlyList<T> list, T item) where T : class
    {
        for (int i = 0; i < list.Count; i++)
            if (ReferenceEquals(list[i], item)) return i;
        return -1;
    }

    /// <summary>(레이어 번호, 그 레이어의 스킨 번호). 레이어가 프로젝트에 없거나 스킨이 그 레이어에 없으면 null(지운 항목은 저장하지 않음).</summary>
    private static SkinRefDto? SkinRef(SpriteProject p, Layer layer, Skin skin)
        => p.IndexOf(layer) is >= 0 and var li && IndexOf(layer.Skins, skin) is >= 0 and var si ? new SkinRefDto { Layer = li, Skin = si } : null;

    /// <summary>스킨이 든 레이어 기준 참조(내보내기에서 뺄 스킨). 어느 레이어에도 없으면 null.</summary>
    private static SkinRefDto? LayerSkinRef(SpriteProject p, Skin skin)
        => p.Layers.FirstOrDefault(l => IndexOf(l.Skins, skin) >= 0) is { } layer ? SkinRef(p, layer, skin) : null;

    /// <summary>JSON → 프로젝트(셀 제외). 파일 안 번호 → 객체 표(<see cref="FileIndex"/>)도 돌려준다(셀 파일·링크용 — 나무를 고치면 목록 순서가 바뀔 수 있음).</summary>
    private static (SpriteProject Project, FileIndex Files) FromDto(ProjectDto dto, ICollection<string>? warnings, LocalPathCipher? cipher)
    {
        var p = SpriteProject.CreateBlank(dto.Width, dto.Height);
        // 스크립트 표는 효과보다 먼저 넣는다(효과 설정을 그 schema에 맞춰 읽음). 원문과 해시가 다르면 쓰지 않는다(효과는 남고 그리지 않음).
        foreach (var (hash, source) in dto.Scripts ?? [])
        {
            if (ScriptLibrary.IsHash(hash) && source is not null && ScriptEffectProgram.HashOf(source) == hash) p.AddScript(source);
            else warnings?.Add(Chickxel.Core.Localization.DomainStrings.FormatProject_BadScript(hash: ShortHash(hash)));
        }
        foreach (var (hash, packageId) in dto.ScriptStores ?? [])
            if (ScriptLibrary.IsHash(hash) && !string.IsNullOrWhiteSpace(packageId)) p.SetScriptStore(hash, packageId);
        // 버전 4 이하: 부위만 피벗이 있었다(일반 레이어·그룹은 아래에서 캔버스 피벗을 옮겨 받음)
        bool legacyPivots = HasLegacyPivots(dto.Version);
        // 버전 6 이하: 그룹·부위 형식 — 레이어 나무로 바꿔 읽는다
        var files = new FileIndex(IsLegacyTree(dto.Version));
        var layerDtos = dto.Layers ?? [];
        foreach (var l in layerDtos)
        {
            // 그룹은 버전 6 이하에만 있다(버전 7 파일의 그룹은 손상 — 일반 레이어로)
            var fileKind = l.Kind is { } k && Enum.IsDefined(k) && (files.Legacy || k != FileLayerKind.Group) ? k : FileLayerKind.Normal;
            bool group = fileKind == FileLayerKind.Group;
            var kind = fileKind switch
            {
                FileLayerKind.Part or FileLayerKind.Group => LayerKind.Part,
                FileLayerKind.Tilemap => LayerKind.Tilemap,
                _ => LayerKind.Normal,
            };
            var layer = new Layer(string.IsNullOrWhiteSpace(l.Name) ? p.NextLayerName() : l.Name)
            {
                Visible = l.Visible,
                Locked = l.Locked,
                Opacity = (byte)Math.Clamp(l.Opacity, 0, 255),
                BlendMode = l.Blend is { } blend && Enum.IsDefined(blend) ? blend : LayerBlendMode.Normal,
                ClipToBelow = l.Clip == true,
                IsMask = l.Mask == true,
                Kind = kind,
                Collapsed = l.Collapsed == true,
                EffectsCollapsed = l.EffectsCollapsed == true,
                Pivot = (legacyPivots ? fileKind == FileLayerKind.Part ? l.PartPivot : null : l.Pivot)?.ToPivot() ?? Pivot.Center,
            };
            if (group)
            {
                // 그룹 → 셀 없는 캔버스 크기 레이어(자리 (0,0)): 캔버스 기준이던 그룹 피벗 수가 그대로 같은 점을 가리킨다
                layer.PartSize = new Size(dto.Width, dto.Height);
                layer.PartOffset = Point.Empty;
            }
            else if (kind == LayerKind.Part)
            {
                layer.PartSize = new Size(Math.Clamp(l.PartWidth ?? 1, 1, PixelImage.MaxSize), Math.Clamp(l.PartHeight ?? 1, 1, PixelImage.MaxSize));
                layer.PartOffset = new Point(l.PartX ?? 0, l.PartY ?? 0);
                layer.PartBorder = l.PartBorder is { Length: >= 4 } b ? new SpriteBorder(b[0], b[1], b[2], b[3]) : SpriteBorder.None;
                layer.PartSourceRect = l.PartSource is { Length: >= 4 } r && r[2] > 0 && r[3] > 0 ? new Rectangle(r[0], r[1], r[2], r[3]) : null;
            }
            if (kind == LayerKind.Part && l.AutoLayout is { } layoutDto) layer.AutoLayout = layoutDto.ToLayout();
            if (kind == LayerKind.Tilemap) layer.Tiles = TilemapOf(l);
            else if (!files.Legacy && l.Skins is { Count: > 0 } names)
            {
                // 스킨 이름은 레이어 안에서 겹치지 않게(손상된 파일 대비). 스킨이 없으면 "기본" 하나.
                var skins = UniqueSkinNames(names).Select(n => new Skin(n)).ToList();
                layer.ReplaceSkinsRaw(skins);
                if (l.ActiveSkin is int ai && ai >= 0 && ai < skins.Count) layer.SetActiveSkinRaw(skins[ai]);
            }
            if (l.Effects is { Count: > 0 } effects)
            {
                var list = new List<LayerEffect>(effects.Count);
                foreach (var e in effects)
                {
                    var effect = e is null ? null : EffectCodec.Read(e);
                    // 그룹 효과는 부위들을 합친 그림에 입혔다 → 자손까지 합친 그림에
                    if (effect is not null) list.Add(group ? effect with { IncludeChildren = true } : effect);
                    // 예전 기본 효과는 공식 스크립트로 바뀌어 읽힌다(EffectCodec) — 그 원문을 표에 넣어 저장하면 스크립트로 쓴다
                    if (effect is ScriptEffect official && !p.Scripts.ContainsKey(official.ScriptHash) && OfficialEffects.IdOfHash(official.ScriptHash) is { } officialId)
                        p.AddScript(OfficialEffects.Source(officialId));
                    if (effect is ScriptEffect script && !p.Scripts.ContainsKey(script.ScriptHash))
                        warnings?.Add(Chickxel.Core.Localization.DomainStrings.FormatProject_MissingScript(layer: layer.Name, hash: ShortHash(script.ScriptHash)));
                    // 모르는 효과는 원본 JSON 그대로 남기고(다시 저장하면 그대로 씀) 그리지 않는다는 것만 알린다.
                    if (effect is null or MissingEffect)
                        warnings?.Add(Chickxel.Core.Localization.DomainStrings.FormatProject_UnknownEffect(layer: layer.Name, type: (effect as MissingEffect)?.TypeId));
                }
                layer.Effects = list;
            }
            // 셀 파일 스킨 번호 표: 레이어의 스킨(예전 그룹은 셀 없음, 예전 부위는 ConvertLegacySkins가 채움)
            files.Add(layer, fileKind, kind == LayerKind.Tilemap || group ? [] : [.. layer.SkinList]);
            p.AddLayerRaw(layer);
        }
        // 부모: 버전 7은 아무 레이어 번호(자리 있는 레이어끼리만·고리 없게 NormalizeHierarchy가 바로잡음), 예전 파일은 부위의 그룹만(그룹 없는 부위는 최상위)
        bool repaired = files.Legacy ? LinkLegacyParents(files, layerDtos) : LinkParents(files, layerDtos);
        if (p.NormalizeHierarchy() | repaired) warnings?.Add(Chickxel.Core.Localization.DomainStrings.Project_RepairedHierarchy);
        if (files.Legacy) ConvertLegacySkins(files, layerDtos);
        Layer? fallback = null;
        if (p.Layers.Count == 0) p.AddLayerRaw(fallback = new Layer(p.NextLayerName()));

        foreach (var f in dto.Frames ?? [])
        {
            var frame = new Frame
            {
                DurationMs = f.DurationMs,
                Pivot = f.Pivot?.ToPivot(),
                Name = string.IsNullOrWhiteSpace(f.Name) ? null : f.Name,
            };
            // 레이어마다 이 프레임만의 피벗(없는 번호는 버림 — 버전 4 이하는 부위만)
            foreach (var pp in (legacyPivots ? f.PartPivots : f.LayerPivots) ?? [])
                if (files.LayerAt(pp.Layer) is { } owner && (!legacyPivots || files.KindAt(pp.Layer) == FileLayerKind.Part) && pp.Pivot is { } pivot)
                    frame.LayerPivots[owner] = pivot.ToPivot();
            // 자리 있는 레이어마다 이 프레임에서 옮긴 거리(그 밖의 레이어·예전 그룹·없는 번호·0은 버림)
            foreach (var ps in f.PartShifts ?? [])
                if (files.LayerAt(ps.Layer) is { IsPart: true } part && files.KindAt(ps.Layer) != FileLayerKind.Group && (ps.X != 0 || ps.Y != 0))
                    frame.PartShifts[part] = new Point(ps.X, ps.Y);
            // 3D 오브젝트 레이어마다 이 프레임의 변형(모델을 읽지 못한 레이어 것은 ReadModels가 버림)
            foreach (var mp in f.ModelPoses ?? [])
                if (files.LayerAt(mp.Layer) is { IsPart: true } owner && mp.ToTransform() is { } pose)
                    frame.ModelPoses[owner] = pose;
            p.AddFrameRaw(frame);
        }
        if (p.Frames.Count == 0) p.AddFrameRaw(new Frame());
        // 효과 프레임 범위는 프레임 수에 맞춘다(손상된 파일 대비 — 밖은 안으로, 모든 프레임을 덮으면 모든 프레임).
        foreach (var layer in p.Layers)
            if (layer.Effects.Any(e => e.Frames is not null))
                layer.Effects = layer.Effects.Select(e => e.Frames is { } r ? e with { Frames = FrameRange.Of(r.From, r.To, p.Frames.Count) } : e).ToArray();

        foreach (var t in dto.Tags ?? [])
        {
            if (string.IsNullOrWhiteSpace(t.Name)) continue;
            int from = Math.Clamp(t.From, 0, p.Frames.Count - 1);
            int to = Math.Clamp(t.To, 0, p.Frames.Count - 1);
            if (from > to) continue;
            p.AddTagRaw(new AnimationTag(p.UniqueTagName(t.Name), from, to)
            {
                Direction = t.Direction,
                Loop = t.Loop,
                Color = Color32.TryParseHex(t.Color, out var c) ? c : AnimationTag.DefaultColors[p.Tags.Count % AnimationTag.DefaultColors.Count],
                UserData = Region.TrimUserData(t.UserData),
            });
        }
        ReadAnnotations(p, dto, files, warnings);

        ApplySettings(p, dto, cipher);
        if (fallback is not null) fallback.Pivot = p.Sprite.DefaultPivot;
        if (legacyPivots) MigrateCanvasPivots(p, files);
        else if (dto.PivotLayer is int pli && files.LayerAt(pli) is { } pivotLayer && p.IndexOf(pivotLayer) >= 0) p.SetPivotLayerRaw(pivotLayer);
        if (files.Legacy) p.ConvertedFromVersion = dto.Version;
        ReadSkinPresets(p, dto, files);
        if (dto.Export is { } export) ApplySheets(p, export, files, warnings);
        var indexed = ReadIndexed(dto.ColorMode, dto.Palette);
        p.SetIndexedRaw(indexed.Mode, indexed.Palette);
        return (p, files);
    }

    /// <summary>버전 7 부모: 파일의 부모 번호를 잇는다(없는 번호는 최상위). 바로잡은 것이 있으면 true.</summary>
    private static bool LinkParents(FileIndex files, List<LayerDto> layerDtos)
    {
        bool repaired = false;
        for (int i = 0; i < layerDtos.Count; i++)
        {
            if (files.LayerAt(layerDtos[i].Parent ?? -1) is { } parent) files.Layers[i].Parent = parent;
            else if (layerDtos[i].Parent is not null) repaired = true;
        }
        return repaired;
    }

    /// <summary>파일 안 번호 → 읽은 객체(셀 파일·링크된 셀·스킨 프리셋·내보내기 참조를 풀 때).</summary>
    private sealed partial class FileIndex(bool legacy)
    {
        /// <summary>버전 6 이하(그룹·부위 형식을 바꿔 읽음).</summary>
        public bool Legacy { get; } = legacy;
        /// <summary>파일 레이어 차례의 레이어.</summary>
        public List<Layer> Layers { get; } = [];
        /// <summary>파일에 적힌 레이어 종류(버전 6 이하는 그룹·부위를 가름).</summary>
        public List<FileLayerKind> Kinds { get; } = [];
        /// <summary>레이어마다 파일 스킨 번호 → 그 레이어의 스킨(쓸 수 없는 번호는 null). 타일맵·예전 그룹은 빈 배열.</summary>
        public List<Skin?[]> Skins { get; } = [];
        /// <summary>파일 프리셋 번호(버전 6 이하는 착장 번호) → 스킨 프리셋.</summary>
        public List<SkinPreset> Presets { get; } = [];

        public void Add(Layer layer, FileLayerKind kind, Skin?[] skins)
        {
            Layers.Add(layer);
            Kinds.Add(kind);
            Skins.Add(skins);
        }

        public Layer? LayerAt(int index) => index >= 0 && index < Layers.Count ? Layers[index] : null;

        public FileLayerKind KindAt(int index) => index >= 0 && index < Kinds.Count ? Kinds[index] : FileLayerKind.Normal;

        /// <summary>파일의 레이어 종류(파일에 없던 레이어는 일반).</summary>
        public FileLayerKind KindOf(Layer layer) => KindAt(Layers.IndexOf(layer));

        /// <summary>(레이어 번호, 파일 스킨 번호)가 그 레이어의 스킨인지.</summary>
        public bool TrySkin(int layer, int index, [NotNullWhen(true)] out Skin? skin)
        {
            skin = layer >= 0 && layer < Skins.Count && index >= 0 && index < Skins[layer].Length ? Skins[layer][index] : null;
            return skin is not null;
        }

        /// <summary>파일 프리셋 번호들 → 프리셋(잘못된 번호는 건너뜀, 겹치면 하나).</summary>
        public SkinPreset[] PresetsAt(List<int>? indices)
            => [.. (indices ?? []).Where(i => i >= 0 && i < Presets.Count).Select(i => Presets[i]).Distinct()];

        /// <summary>뺄 레이어 번호들 → 레이어(버전 6 이하는 부위를 뺄 수 없었으므로 건너뜀).</summary>
        public Layer[] ExcludableLayers(List<int>? indices)
            => [.. (indices ?? []).Where(i => !Legacy || KindAt(i) != FileLayerKind.Part).Select(LayerAt).OfType<Layer>().Distinct()];
    }

    /// <summary>스킨 이름 목록(파일 차례): 빈 이름은 "스킨", 겹치는 이름은 뒤에 번호를 붙인다(손상된 파일 대비).</summary>
    private static List<string> UniqueSkinNames(IEnumerable<string?> names)
    {
        var list = new List<string>();
        foreach (var n in names)
        {
            var name = string.IsNullOrWhiteSpace(n) ? Localization.DomainStrings.Project_DefaultSkinName : n.Trim();
            var unique = name;
            for (int i = 2; list.Contains(unique); i++) unique = $"{name} {i}";
            list.Add(unique);
        }
        return list;
    }

    /// <summary>
    /// 스킨 프리셋을 읽는다(잘못된 항목은 건너뜀, 레이어마다 한 항목). 버전 6 이하: 착장 → 같은 이름의 프리셋(그룹 항목은 그 부위마다 같은 이름의 스킨,
    /// 부위 항목은 그 부위의 스킨으로), 전체 스킨이 둘 이상인 그룹은 전체 스킨마다 같은 이름의 프리셋(부위 모두 → 그 스킨, 첫 스킨 포함)을 착장 앞에 만든다.
    /// 이름이 겹치면 착장 이름을 그대로 두고 그룹 스킨 프리셋 이름에 번호를 붙인다.
    /// </summary>
    private static void ReadSkinPresets(SpriteProject p, ProjectDto dto, FileIndex files)
    {
        if (files.Legacy)
        {
            ReadLegacySkinPresets(p, dto, files);
            return;
        }
        foreach (var d in dto.Presets ?? [])
        {
            var entries = new List<SkinPresetEntry>();
            foreach (var r in d.Entries ?? [])
                if (files.TrySkin(r.Layer, r.Skin, out var skin)) PutEntry(entries, new SkinPresetEntry(files.Layers[r.Layer], skin));
            var preset = new SkinPreset(p.UniqueSkinPresetName(d.Name ?? ""), entries);
            p.AddSkinPresetRaw(preset);
            files.Presets.Add(preset);
        }
    }

    /// <summary>프리셋 항목을 넣는다: 같은 레이어 항목이 있으면 그 자리에서 바꾼다(레이어마다 하나).</summary>
    private static void PutEntry(List<SkinPresetEntry> entries, SkinPresetEntry entry)
    {
        int at = entries.FindIndex(e => ReferenceEquals(e.Layer, entry.Layer));
        if (at >= 0) entries[at] = entry;
        else entries.Add(entry);
    }

    /// <summary>Unity·내보내기 설정(시트 설정 제외 — <see cref="ApplySheets"/>)을 적용한다.</summary>
    private static void ApplySettings(SpriteProject p, ProjectDto dto, LocalPathCipher? cipher)
    {
        dto.Unity?.ApplyTo(p.Sprite);
        if (dto.Export is { } e) ApplyExport(p.Export, e, cipher);
    }

    internal static void ApplyExport(ExportSettings x, ExportDto e, LocalPathCipher? cipher)
    {
        x.ExportOnSave = e.OnSave;
        // 이 설치의 열쇠로 암호화한 경로는 풀어 쓰고, 풀지 못하면(다른 컴퓨터에서 저장한 파일) 기본값(프로젝트 파일 옆·프로젝트 이름).
        x.Folder = LocalPathCipher.UnprotectWith(cipher, string.IsNullOrWhiteSpace(e.Folder) ? null : e.Folder);
        x.FileName = LocalPathCipher.UnprotectWith(cipher, string.IsNullOrWhiteSpace(e.FileName) ? null : e.FileName);
        x.ExportFrames = e.ExportFrames;
        x.ExportParts = e.ExportParts;
        x.PartsFileName = LocalPathCipher.UnprotectWith(cipher, string.IsNullOrWhiteSpace(e.PartsFileName) ? null : e.PartsFileName);
        x.ImageFormat = Enum.IsDefined(e.ImageFormat) ? e.ImageFormat : ExportImageFormat.Png;
        x.JpegQuality = e.JpegQuality;
        x.TintBase = e.TintBase == true;
        x.IndexedPng = e.IndexedPng != false;
        x.SingleFrameIndex = e.SingleFrame;
        // 엔진이 없던 파일: Unity .meta 켬 = Unity, 끔·자동 = 없음(자동은 경로를 아는 Load가 다시 정함 — LegacyAutoEngine)
        x.Engine = e.Engine is { } engine && Enum.IsDefined(engine) ? engine : e.WriteMeta == true ? ExportEngine.Unity : ExportEngine.None;
        x.GodotScene = e.GodotScene == true;
        TileExportDto.Apply(x, e.Tiles);
        x.WriteSpriteLibrary = e.SpriteLibrary == true;
        x.WritePrefab = e.Prefab == true;
        x.WriteAnimations = e.Animations == true;
        x.Entries.Clear();
        foreach (var entry in e.Entries ?? [])
        {
            // 시트 줄은 건너뛰지 않는다(시트 설정은 줄 차례대로 따로 적용 — ApplySheets·편집 기록)
            if (entry.Sheet is { } sheetDto)
            {
                var sheet = new ExportSettings();
                ApplyExport(sheet, sheetDto, cipher);
                sheet.Entries.Clear();
                x.Entries.Add(ExportEntry.ForSheet(sheet));
                continue;
            }
            if (entry.Animation is not { } a) continue;
            var path = LocalPathCipher.UnprotectWith(cipher, a.Path);
            // 다른 컴퓨터에서 저장해 풀지 못한 경로는 이름만(프로젝트 폴더에 둠)
            if (string.IsNullOrWhiteSpace(path) || LocalPathCipher.IsProtected(path)) path = a.Name;
            if (string.IsNullOrWhiteSpace(path) || !Enum.IsDefined(a.Format)) continue;
            x.Entries.Add(ExportEntry.ForAnimation(new AnimationExport
            {
                Format = a.Format,
                Path = path,
                TagName = a.Tag,
                Scale = a.Scale,
                PlayCount = Math.Max(0, a.Plays),
                Background = a.Background is { } bg && Color32.TryParseHex(bg, out var c) ? c : null,
                Timing = new GifTiming { Mode = Enum.IsDefined(a.TimingMode) ? a.TimingMode : GifTimingMode.Original, Speed = a.Speed > 0 ? a.Speed : 1, Fps = a.Fps > 0 ? a.Fps : GifTiming.DefaultFps },
                OnSave = a.OnSave,
                IndexedPng = a.IndexedPng != false,
            }));
        }
        x.KeepImportedRects = e.KeepImportedRects;
    }

    /// <summary>
    /// 시트 설정: 새 파일은 <c>sheet</c>(공통)·<c>partsSheet</c>(레이어 아틀라스 따로). 예전 파일(프레임 시트·부위 아틀라스 설정이 따로 있던 형식)은
    /// 두 설정을 각각 만들어, 레이어 아틀라스 결과가 공통(프레임 시트) 설정으로도 같으면(또는 한쪽 결과를 내보내지 않으면) 하나로 합치고,
    /// 다르면 레이어 아틀라스를 "따로"(<see cref="ExportSettings.PartsOverride"/>)로 남겨 결과가 조용히 바뀌지 않게 한다.
    /// </summary>
    private static void ApplySheets(SpriteProject p, ExportDto e, FileIndex files, ICollection<string>? warnings)
    {
        var x = p.Export;
        // 목록의 시트 줄: 줄 차례대로(새 형식만 있음)
        var sheetDtos = (e.Entries ?? []).Where(d => d.Sheet is not null).Select(d => d.Sheet!).ToList();
        var sheets = x.Entries.Where(d => d.Sheet is not null).Select(d => d.Sheet!).ToList();
        for (int i = 0; i < sheets.Count && i < sheetDtos.Count; i++)
            if (sheetDtos[i].Sheet is { } entrySheet) ApplySheetPair(p, sheets[i], entrySheet, sheetDtos[i].PartsSheet, files);
        if (e.Sheet is { } sheet) ApplySheetPair(p, x, sheet, e.PartsSheet, files);
        else ApplyLegacySheets(p, e, files, warnings);
    }

    /// <summary>
    /// 시트 한 벌(공통 <paramref name="common"/> + 레이어 아틀라스만 따로 <paramref name="parts"/>)을 읽는다. 프레임 시트에서만 뺄 스킨
    /// (<see cref="ApplySheetRefs"/>, 버전 6 이하)이 있으면 레이어 아틀라스는 그것 없이 내보내도록 따로 둔다(따로가 없었으면 공통을 복사).
    /// </summary>
    private static void ApplySheetPair(SpriteProject p, ExportSettings target, SheetDto common, SheetDto? parts, FileIndex files)
    {
        var frameOnly = ApplySheetRefs(common, target.Common, p, files);
        if (parts is not null)
        {
            var o = new SheetOptions();
            ApplySheetRefs(parts, o, p, files);
            target.PartsOverride = o;
        }
        if (frameOnly.Length == 0) return;
        target.PartsOverride ??= target.Common.Clone();
        target.Common.ExcludedSkins = [.. target.Common.ExcludedSkins.Concat(frameOnly).Distinct()];
    }

    /// <summary>
    /// 시트 설정 한 벌을 읽는다(값 + 뺄 스킨·스킨 프리셋·뺄 레이어). 버전 6 이하: 뺀 그룹 스킨 → 부위마다 그 스킨을 뺌, 고른 착장 → 그 프리셋,
    /// 고른 스킨이면 고른(빼지 않은) 그룹 전체 스킨(첫 스킨 포함) → 그 스킨 프리셋(착장 프리셋 앞). 돌려주는 것 = 프레임 시트에서만 더 뺄 스킨:
    /// 프리셋으로 옮긴 첫 스킨이 아닌 그룹 스킨의 부위 스킨(레이어마다의 항목으로 또 나오지 않게). 버전 7이면 빈 배열.
    /// </summary>
    private static Skin[] ApplySheetRefs(SheetDto d, SheetOptions o, SpriteProject p, FileIndex files)
    {
        d.ApplyValues(o);
        o.ExcludedLayers = files.ExcludableLayers(d.ExcludedLayers);
        if (!files.Legacy)
        {
            o.ExcludedSkins = (d.ExcludedSkins ?? []).Select(r => files.TrySkin(r.Layer, r.Skin, out var s) ? s : null).OfType<Skin>().Distinct().ToArray();
            o.Presets = files.PresetsAt(d.Presets);
            return [];
        }
        return ApplyLegacySheetRefs(d, o, p, files);
    }
}
