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

    [GeneratedRegex(@"^atlas/S(\d+)_L(\d+)\.png$", RegexOptions.IgnoreCase)]
    private static partial Regex AtlasEntry();

    /// <param name="skinIndex">레이어의 스킨 번호(0 = 첫 스킨, 이름에 넣지 않음).</param>
    public static string CelEntryName(int layerIndex, int frameIndex, int skinIndex = 0)
        => skinIndex == 0 ? $"cels/L{layerIndex}_F{frameIndex}.png" : $"cels/L{layerIndex}_F{frameIndex}_S{skinIndex}.png";

    /// <summary>
    /// 저장할 때 스크립트 원문 해시가 온 상점 패키지 ID를 찾는다(앱의 에셋 라이브러리 — 아무 스레드에서나 불림, 없으면 파일에서 읽은 것만 남음).
    /// 받는 사람의 라이브러리에 없는 효과를 상점에서 받게 한다(<see cref="SpriteProject.ScriptStores"/>).
    /// </summary>
    public static Func<string, string?>? ScriptStoreOf { get; set; }

    // ───────────── 저장 ─────────────

    /// <summary>
    /// 프로젝트를 저장한다(임시 파일에 쓴 뒤 바꿔치기). 성공하면 <see cref="SpriteProject.Path"/>를 갱신하고
    /// 수정됨 표시를 끈다. 실패하면 예외를 던지고 상태는 그대로다.
    /// </summary>
    public static void Save(SpriteProject project, string path)
    {
        var full = Path.GetFullPath(path);
        WriteFile(project, full, null);
        project.Path = full;
        project.IsDirty = false;
        WriteTilesetFiles(project);
    }

    /// <summary>
    /// 프로젝트를 <paramref name="full"/>에 쓴다(임시 파일에 쓴 뒤 바꿔치기). 프로젝트는 읽기만 하고 경로·수정됨은 바꾸지 않는다 —
    /// 프로젝트를 아무도 고치지 않는 동안이면 작업 스레드에서 불러도 된다.
    /// </summary>
    /// <param name="stage">진행(단위: 셀 픽셀, 모두 <see cref="CelUnits"/>).</param>
    internal static void WriteFile(SpriteProject project, string full, WorkStage? stage)
    {
        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = full + ".chickxel-tmp";
        try
        {
            using (var fs = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                Save(project, fs, full, stage);
            FileReplace.Commit(temp, full);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    /// <summary>ZIP 내용을 스트림에 쓴다(경로·수정 여부는 바꾸지 않음). 경로를 모르므로 내보내기 기록(<see cref="SpriteProject.ExportedFiles"/>)은 쓰지 않는다.</summary>
    public static void Save(SpriteProject project, Stream stream) => Save(project, stream, null, null);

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
        Save(project, stream, null, stage, StripLocalPaths, cels);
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
    private static void ProtectLocalPaths(ProjectDto dto)
    {
        ProtectTilesetPaths(dto);
        if (dto.Export is not { } export) return;
        export.Folder = LocalPathCipher.ProtectCurrent(export.Folder);
        export.FileName = LocalPathCipher.ProtectCurrent(export.FileName);
        export.PartsFileName = LocalPathCipher.ProtectCurrent(export.PartsFileName);
        foreach (var entry in export.Entries ?? [])
        {
            if (entry.Sheet is { } sheet)
            {
                sheet.Folder = LocalPathCipher.ProtectCurrent(sheet.Folder);
                sheet.FileName = LocalPathCipher.ProtectCurrent(sheet.FileName);
                sheet.PartsFileName = LocalPathCipher.ProtectCurrent(sheet.PartsFileName);
            }
            if (entry.Animation is { } a) a.Path = LocalPathCipher.ProtectCurrent(a.Path);
        }
    }

    /// <param name="projectPath">저장할 프로젝트 전체 경로(내보내기 기록을 이 파일 기준 상대 경로로 씀). null이면 기록을 쓰지 않는다.</param>
    /// <param name="adjust">쓰기 전에 <c>project.json</c> 내용을 고친다(남에게 줄 파일). null이면 그대로.</param>
    /// <param name="celList">이미 모은 <see cref="CelsToWrite"/>. null이면 여기서 모은다.</param>
    private static void Save(SpriteProject project, Stream stream, string? projectPath, WorkStage? stage, Action<ProjectDto>? adjust = null,
        List<(string Name, PixelImage Cel)>? celList = null)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        var dto = ToDto(project, projectPath);
        // 이 컴퓨터의 경로는 이 설치의 열쇠로 암호화해 쓴다(남에게 줄 파일은 경로를 빼고 이름만 남기므로 그대로).
        if (adjust is null) ProtectLocalPaths(dto);
        else adjust(dto);
        WriteProjectJson(zip, dto);
        WriteTiles(zip, project);

        // 셀 PNG는 여러 코어에서 묶음씩 만들고 ZIP에는 정한 차례대로 쓴다(파일 내용은 차례대로 만든 것과 같다). 묶음만큼만 메모리에 둔다.
        // 링크된 셀(같은 그림)은 한 번만 만들고 같은 바이트를 셀마다 쓴다.
        var cels = celList ?? CelsToWrite(project);
        var firstOf = new int[cels.Count];
        var seen = new Dictionary<PixelImage, int>(ReferenceEqualityComparer.Instance);
        var reused = new HashSet<int>();
        for (int i = 0; i < cels.Count; i++)
        {
            firstOf[i] = seen.TryAdd(cels[i].Cel, i) ? i : seen[cels[i].Cel];
            if (firstOf[i] != i) reused.Add(firstOf[i]);
        }
        var shared = new Dictionary<int, ReadOnlyMemory<byte>?>();
        int batch = Math.Max(1, Environment.ProcessorCount * 2);
        var encoded = new ReadOnlyMemory<byte>?[Math.Min(batch, cels.Count)];
        for (int start = 0; start < cels.Count; start += batch)
        {
            int count = Math.Min(batch, cels.Count - start), first = start;
            Parallel.For(0, count, i =>
            {
                var cel = cels[first + i].Cel;
                if (firstOf[first + i] == first + i) encoded[i] = EncodeCel(cel, stage);
                else stage?.Step((long)cel.Width * cel.Height);
            });
            for (int i = 0; i < count; i++)
            {
                int index = first + i;
                var png = firstOf[index] == index ? encoded[i] : shared[firstOf[index]];
                if (reused.Contains(index)) shared[index] = png;
                if (png is { } bytes)
                {
                    // PNG는 이미 압축되어 있으므로 ZIP 압축은 하지 않는다.
                    var entry = zip.CreateEntry(cels[index].Name, CompressionLevel.NoCompression);
                    using var es = entry.Open();
                    es.Write(bytes.Span);
                }
                encoded[i] = null;
            }
        }
        // 탐색기 미리보기(Windows 썸네일 처리기)가 셀을 합성하지 않고 바로 읽는 첫 프레임 그림. 압축 없이 넣어 ZIP에서 그대로 꺼낼 수 있게 한다.
        var thumbnail = zip.CreateEntry(ThumbnailEntryName, CompressionLevel.NoCompression);
        using var ts = thumbnail.Open();
        PngIO.Save(Thumbnail(project), ts);
    }

    /// <summary><see cref="ThumbnailEntryName"/>에 넣을 그림: 첫 프레임 합성(긴 변이 <see cref="ThumbnailMaxSize"/>보다 크면 최근접으로 줄임).</summary>
    internal static PixelImage Thumbnail(SpriteProject project)
    {
        var image = project.Flatten(0);
        int longest = Math.Max(image.Width, image.Height);
        if (longest <= ThumbnailMaxSize) return image;
        return ImageTransform.ScaleNearest(image,
            Math.Max(1, image.Width * ThumbnailMaxSize / longest), Math.Max(1, image.Height * ThumbnailMaxSize / longest));
    }

    /// <summary>
    /// 저장할 셀(이름, 그림) — 레이어 → 프레임 → 스킨 차례, 일반 레이어 셀 뒤에 그 셀의 캔버스 밖 그림. 빈 셀도 들어 있다(<see cref="EncodeCel"/>이 거른다).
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

    /// <summary>셀 PNG 바이트(복사하지 않고 쓴 버퍼의 앞부분). 빈 셀은 null(저장하지 않음).</summary>
    private static ReadOnlyMemory<byte>? EncodeCel(PixelImage cel, WorkStage? stage)
    {
        if (cel.IsRegionEmpty(cel.Bounds))
        {
            stage?.Step((long)cel.Width * cel.Height);
            return null;
        }
        using var ms = new MemoryStream();
        PngIO.Save(cel, ms, stage);
        return ms.GetBuffer().AsMemory(0, (int)ms.Length);
    }

    /// <summary>
    /// 저장(Ctrl+S): 프로젝트를 저장하고, 내보내기가 켜져 있으면 프레임 시트·부위 아틀라스 이미지 + (필요하면) Unity 메타도 쓴다.
    /// 내보낼 결과 목록(기록)은 저장 전에 정해 <c>.chickxel</c>에 함께 저장한다. 지난 기록에 있고 이번에 만들지 않는 옛 결과는
    /// <see cref="ProjectExportResult.Stale"/>로 돌려준다(지우지 않음). 다른 경로로 저장하면 지난 기록은 원래 프로젝트 것이라 넘기지 않는다.
    /// 프로젝트 저장 뒤 내보내기가 실패하면 예외가 그대로 올라온다(프로젝트 파일은 이미 저장됨).
    /// 오래 걸리는 쓰기만 작업 스레드에서 하려면 <see cref="BeginSave"/> → <see cref="ProjectSaveJob.Run"/> → <see cref="ProjectSaveJob.Finish"/>로 나눠 부른다.
    /// </summary>
    /// <param name="path">저장 경로. null이면 <see cref="SpriteProject.Path"/>.</param>
    public static ProjectSaveResult SaveWithExport(SpriteProject project, string? path = null)
    {
        var job = BeginSave(project, path);
        job.Run();
        return job.Finish();
    }

    /// <summary>
    /// 저장 준비(UI 스레드): 내보낼 결과 목록을 정해 기록(<see cref="SpriteProject.ExportedFiles"/>)에 넣는다. 그다음 <see cref="ProjectSaveJob.Run"/>은
    /// 프로젝트를 읽기만 하므로 아무도 프로젝트를 고치지 않는 동안 작업 스레드에서 돌려도 되고, 상태 변경(경로·수정됨)과 실패 알림은
    /// <see cref="ProjectSaveJob.Finish"/>가 부르는 스레드에서 한다.
    /// </summary>
    /// <param name="path">저장 경로. null이면 <see cref="SpriteProject.Path"/>.</param>
    /// <param name="snapshot">
    /// true면 지금 상태의 사본(<see cref="SnapshotForSave"/>, 셀 픽셀 복사)을 만들어 그것을 쓴다 — <see cref="ProjectSaveJob.Run"/>이 도는 동안
    /// 원래 프로젝트를 계속 고쳐도 된다(자동 저장). 사본만큼 메모리를 잠시 더 쓴다(<see cref="CelBytes"/>).
    /// </param>
    public static ProjectSaveJob BeginSave(SpriteProject project, string? path = null, bool snapshot = false)
    {
        path ??= project.Path ?? throw new InvalidOperationException(Chickxel.Core.Localization.DomainStrings.Document_NoSavePath);
        var full = Path.GetFullPath(path);
        var previous = project.ExportedFiles;
        if (project.Path is { } current && !string.Equals(Path.GetFullPath(current), full, StringComparison.OrdinalIgnoreCase))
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
        var source = snapshot ? SnapshotForSave(project, full) : project;
        return new ProjectSaveJob(project, source, full, previous, plan, planError);
    }

    /// <summary>저장할 셀 픽셀의 바이트 수(<see cref="BeginSave"/>의 사본이 더 쓰는 메모리).</summary>
    public static long CelBytes(SpriteProject project) => CelUnits(project) * 4;

    /// <summary>
    /// 저장용 사본: 파일에 들어가는 것(구조·설정·효과·스크립트·내보내기 기록·셀 픽셀)을 옮긴 독립 프로젝트. 셀은 복사하므로 사본을 쓰는 동안
    /// 원래 프로젝트를 고쳐도 된다. 파일을 쓰고 다시 읽는 것과 같은 길(<see cref="ToDto"/> → <see cref="FromDto"/>)이라 사본을 저장한 결과가
    /// 원래 프로젝트를 저장한 결과와 같다.
    /// </summary>
    internal static SpriteProject SnapshotForSave(SpriteProject project, string fullPath)
    {
        var (copy, files) = FromDto(ToDto(project, fullPath), null);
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
        // 타일셋·맵은 바뀌지 않는 값이라 같이 쓴다.
        foreach (var tileset in project.AllTilesets) copy.PutTilesetRaw(tileset);
        for (int li = 0; li < project.Layers.Count; li++)
            if (project.Layers[li].Tiles is { } tiles) fileLayers[li].Tiles = tiles;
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
        copy.ExportedFiles = project.ExportedFiles;
        copy.Path = fullPath;
        copy.IsDirty = false;
        return copy;
    }

    /// <summary>
    /// 프로젝트에 등록된 내보내기 결과 경로(파일 존재 여부와 무관): 지금 설정으로 만들 결과(프레임 시트 파일들, 부위가 있으면 부위 아틀라스 파일들,
    /// 켜져 있으면 Sprite Library 파일들) + 마지막으로 내보낸 기록의 이미지·<c>.spriteLib</c>. project.json만 읽어 셀은 풀지 않는다
    /// (부위·스킨은 내용과 무관하게 셈). 읽을 수 없으면 빈 목록.
    /// </summary>
    public static IReadOnlyList<string> GetRegisteredExportPaths(string projectPath)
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
        return RegisteredPaths(dto, Path.GetFullPath(projectPath));
    }

    private static List<string> RegisteredPaths(ProjectDto dto, string fullProjectPath)
    {
        var paths = new List<string>();
        if (dto.Width >= 1 && dto.Height >= 1 && dto.Width <= PixelImage.MaxSize && dto.Height <= PixelImage.MaxSize)
        {
            var (project, _) = FromDto(dto, null);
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
            .Append(ProjectExport.GodotResourceExtension).Append(ProjectExport.GodotSceneExtension).Append(ProjectExport.JsonDataExtension).ToArray();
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
    public static string[] GetOwnedDefaultExportPaths(string projectPath)
    {
        var owned = new List<string>();
        foreach (var png in GetOwnedDefaultPngs(projectPath))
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
    private static List<string> GetOwnedDefaultPngs(string projectPath)
    {
        ProjectDto dto;
        using (var zip = ZipFile.OpenRead(projectPath))
            dto = ReadDto(zip);
        var export = dto.Export;
        if (export is not { OnSave: true } || !string.IsNullOrWhiteSpace(LocalPathCipher.UnprotectCurrent(export.Folder))
            || !string.IsNullOrWhiteSpace(LocalPathCipher.UnprotectCurrent(export.FileName))) return [];

        var full = Path.GetFullPath(projectPath);
        var dir = Path.GetDirectoryName(full) ?? "";
        var stem = Path.GetFileNameWithoutExtension(full);
        var customParts = LocalPathCipher.UnprotectCurrent(export.PartsFileName) is { } parts && !string.IsNullOrWhiteSpace(parts) ? parts.Trim() : null;
        return RegisteredPaths(dto, full)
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
    public static void RenameWithOwnedDefaultExport(string oldProjectPath, string newProjectPath)
    {
        var oldFull = Path.GetFullPath(oldProjectPath);
        var newFull = Path.GetFullPath(newProjectPath);
        var oldStem = Path.GetFileNameWithoutExtension(oldFull);
        var newDir = Path.GetDirectoryName(newFull) ?? "";
        var newStem = Path.GetFileNameWithoutExtension(newFull);
        var paths = new List<(string Source, string Destination)>();
        var newPngs = new List<string>();
        foreach (var oldPng in GetOwnedDefaultPngs(oldProjectPath))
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

    /// <summary>
    /// 엔진이 없고 Unity .meta가 "자동"이던 예전 파일: 그때처럼 Unity 파일(Sprite Library·프리팹·애니메이션)을 쓰거나 Unity 프로젝트 Assets 안이거나
    /// 시트 .meta가 이미 있으면 Unity, 아니면 없음.
    /// </summary>
    private static void LegacyAutoEngine(SpriteProject project, ProjectDto dto, string fullPath)
    {
        if (dto.Export is not { Engine: null, WriteMeta: null }) return;
        var x = project.Export;
        var image = ProjectExport.GetExportImagePath(x, fullPath);
        var parts = ProjectExport.GetPartsImagePath(x, fullPath);
        if (x.WriteSpriteLibrary || x.WritePrefab || x.WriteAnimations || UnityProjectLocator.IsInUnityAssets(image)
            || File.Exists(UnityMeta.GetMetaPath(image)) || File.Exists(UnityMeta.GetMetaPath(parts)))
            x.Engine = ExportEngine.Unity;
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
    /// <param name="progress">진행(셀 PNG 풀기). 셀이 없으면 단계를 잡지 않는다.</param>
    public static SpriteProject Load(string path, ICollection<string>? warnings = null, WorkProgress? progress = null)
    {
        var full = Path.GetFullPath(path);
        SpriteProject project;
        using (var fs = File.OpenRead(full))
            project = Load(fs, warnings, full, progress);
        project.Path = full;
        project.IsDirty = false;
        return project;
    }

    /// <inheritdoc cref="Load(string, ICollection{string}?, WorkProgress?)"/>
    public static SpriteProject Load(Stream stream, ICollection<string>? warnings = null) => Load(stream, warnings, null, null);

    /// <param name="fullPath">프로젝트 파일 경로. 버전 1 아틀라스의 예전 내보내기 이름(파일 이름, null이면 "sprite")과 내보내기 기록에 쓴다.</param>
    private static SpriteProject Load(Stream stream, ICollection<string>? warnings, string? fullPath, WorkProgress? progress)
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
            if (dto.Kind == V1Kind.Atlas) return ConvertV1Atlas(zip, dto, warnings, baseName ?? "sprite");

            var (project, files) = FromDto(dto, warnings);
            if (fullPath is not null) LegacyAutoEngine(project, dto, fullPath);
            project.ExportedFiles = ResolveRecord(dto.Exported, fullPath);
            ReadTiles(zip, dto, files.Layers, project, fullPath, warnings);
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
        if (dto.Version > FreeFloorVersion)
            throw new InvalidDataException(
                Chickxel.Core.Localization.DomainStrings.FormatProject_NewerVersion(version: dto.Version, current: FreeFloorVersion));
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
    public static PixelImage LoadThumbnail(string path) => Load(path).Flatten(0);

    // ───────────── 버전 1 아틀라스 변환 ─────────────

    /// <summary>
    /// 버전 1 아틀라스 → 빈 부모 레이어 "부위"(캔버스 크기, 자리 (0,0)) + 스프라이트마다 자식 레이어 하나(첫 스프라이트 = 맨 위), 프레임 1개.
    /// 자식 셀 = 그 스프라이트의 보이는 레이어 합성. 모든 스프라이트에 원래 칸이 있으면 캔버스 = 원래 시트 크기, 위치 = 원래 칸,
    /// 아니면 왼쪽부터 1px 간격으로 늘어놓는다. 내보내기: 레이어 아틀라스 = 예전 이름, 프레임 시트 = <c>{예전 이름}_frames</c>.
    /// </summary>
    private static SpriteProject ConvertV1Atlas(ZipArchive zip, ProjectDto dto, ICollection<string>? warnings, string baseName)
    {
        // 파일의 스프라이트 번호 → 유효한 스프라이트
        var sprites = new List<(SpriteDto Dto, int FileIndex)>();
        var spriteDtos = dto.Sprites ?? [];
        for (int i = 0; i < spriteDtos.Count; i++)
        {
            var sd = spriteDtos[i];
            if (sd.Width < 1 || sd.Height < 1 || sd.Width > PixelImage.MaxSize || sd.Height > PixelImage.MaxSize) continue;
            sprites.Add((sd, i));
        }
        if (sprites.Count == 0) sprites.Add((new SpriteDto { Name = "sprite", Width = dto.Width, Height = dto.Height }, 0));

        var layerDtos = dto.Layers ?? [];
        int layerCount = Math.Max(1, layerDtos.Count);
        var cels = new Dictionary<(int Sprite, int Layer), PixelImage>();
        foreach (var e in zip.Entries)
        {
            if (AtlasEntry().Match(e.FullName.Replace('\\', '/')) is not { Success: true } m) continue;
            int si = -1;
            if (TryIndex(m, 1, spriteDtos.Count == 0 ? 1 : spriteDtos.Count, out var fileSprite))
                si = sprites.FindIndex(s => s.FileIndex == fileSprite);
            if (si < 0 || !TryIndex(m, 2, layerCount, out var li))
            {
                warnings?.Add(Chickxel.Core.Localization.DomainStrings.FormatProject_UnusedCell(name: e.FullName));
                continue;
            }
            var size = new Size(sprites[si].Dto.Width, sprites[si].Dto.Height);
            if (ReadCel(e, size, warnings) is { } img && !img.IsRegionEmpty(img.Bounds)) cels[(si, li)] = img;
        }
        int layersWithContent = cels.Keys.Select(k => k.Layer).Distinct().Count();
        if (layersWithContent > 1)
            warnings?.Add(Chickxel.Core.Localization.DomainStrings.FormatProject_CombinedLayers(count: layersWithContent));

        // 캔버스·위치
        Rectangle? Source(SpriteDto s) => s.Source is { Length: >= 4 } r && r[2] > 0 && r[3] > 0 ? new Rectangle(r[0], r[1], r[2], r[3]) : null;
        var offsets = new List<Point>(sprites.Count);
        int canvasW, canvasH;
        if (sprites.All(s => Source(s.Dto) is not null))
        {
            offsets.AddRange(sprites.Select(s => Source(s.Dto)!.Value.Location));
            bool hasSheet = dto.AtlasSourceWidth is > 0 && dto.AtlasSourceHeight is > 0;
            canvasW = hasSheet ? dto.AtlasSourceWidth!.Value : sprites.Max(s => Source(s.Dto)!.Value.Right);
            canvasH = hasSheet ? dto.AtlasSourceHeight!.Value : sprites.Max(s => Source(s.Dto)!.Value.Bottom);
        }
        else
        {
            int x = 0;
            foreach (var (sd, _) in sprites)
            {
                offsets.Add(new Point(x, 0));
                x += sd.Width + 1;
            }
            canvasW = x - 1;
            canvasH = sprites.Max(s => s.Dto.Height);
        }
        canvasW = Math.Clamp(canvasW, 1, PixelImage.MaxSize);
        canvasH = Math.Clamp(canvasH, 1, PixelImage.MaxSize);

        var project = SpriteProject.CreateBlank(canvasW, canvasH);
        var frame = new Frame();
        project.AddFrameRaw(frame);
        ApplySettings(project, dto);
        var visible = Enumerable.Range(0, layerCount)
            .Select(i => i < layerDtos.Count ? (layerDtos[i].Visible, (byte)Math.Clamp(layerDtos[i].Opacity, 0, 255)) : (true, (byte)255))
            .ToList();

        var parts = new List<Layer>(sprites.Count);
        for (int si = 0; si < sprites.Count; si++)
        {
            var sd = sprites[si].Dto;
            var part = new Layer(project.UniqueLayerName(string.IsNullOrWhiteSpace(sd.Name) ? "sprite" : sd.Name.Trim()))
            {
                Kind = LayerKind.Part,
                PartSize = new Size(sd.Width, sd.Height),
                PartOffset = offsets[si],
                Pivot = sd.Pivot?.ToPivot() ?? project.Sprite.DefaultPivot,
                PartBorder = sd.Border is { Length: >= 4 } b ? new SpriteBorder(b[0], b[1], b[2], b[3]) : SpriteBorder.None,
                PartSourceRect = Source(sd),
            };
            parts.Add(part);
            project.AddLayerRaw(part); // 이름 중복 검사용(순서는 아래에서 다시)

            var flat = new PixelImage(sd.Width, sd.Height);
            for (int li = 0; li < layerCount; li++)
                if (visible[li].Item1 && cels.TryGetValue((si, li), out var cel)) flat.Composite(cel, 0, 0, visible[li].Item2);
            if (!flat.IsRegionEmpty(flat.Bounds)) project.SetCelRaw(part, frame, flat);
        }
        // 스프라이트들을 담는 빈 부모 레이어(캔버스 크기, 자리 (0,0) — 피벗은 캔버스 기준이던 예전 그룹 피벗과 같은 점)
        var parent = new Layer(project.UniqueLayerName(Localization.DomainStrings.Project_LegacyPartsLayerName))
        {
            Kind = LayerKind.Part,
            PartSize = new Size(canvasW, canvasH),
            Pivot = project.Sprite.DefaultPivot,
        };
        project.ConvertedFromVersion = dto.Version;
        foreach (var part in parts) part.Parent = parent;
        project.ReplaceLayersRaw([.. Enumerable.Reverse(parts), parent]);

        var oldName = project.Export.FileName ?? baseName;
        project.Export.ExportParts = true;
        project.Export.PartsFileName = oldName;
        project.Export.ExportFrames = true;
        project.Export.FileName = oldName + "_frames";
        ApplySheets(project, dto.Export ?? new ExportDto(), new FileIndex(legacy: true), warnings);
        return project;
    }

    // ───────────── 변환 ─────────────

    private static ProjectDto ToDto(SpriteProject p, string? projectPath) => new()
    {
        Version = p.Layers.Any(l => l.Tiles is { FreePlacement: true } or { FreeFloors.Length: > 0 }) ? FreeFloorVersion : CurrentVersion,
        Width = p.Width,
        Height = p.Height,
        Layers = p.Layers.Select(l => new LayerDto
        {
            Name = l.Name,
            Visible = l.Visible,
            Locked = l.Locked,
            Opacity = l.Opacity,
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
        }).ToList(),
        Tags = p.Tags.Select(t => new TagDto
        {
            Name = t.Name, From = t.From, To = t.To, Direction = t.Direction, Loop = t.Loop, Color = t.Color.ToHex(),
        }).ToList(),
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
    private static (SpriteProject Project, FileIndex Files) FromDto(ProjectDto dto, ICollection<string>? warnings)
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
        bool legacyPivots = dto.Version < 5;
        // 버전 6 이하: 그룹·부위 형식 — 레이어 나무로 바꿔 읽는다
        var files = new FileIndex(dto.Version < 7);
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
        bool repaired = false;
        for (int i = 0; i < layerDtos.Count; i++)
        {
            int pi = layerDtos[i].Parent ?? -1;
            var parent = files.LayerAt(pi);
            if (files.Legacy)
            {
                if (files.Kinds[i] == FileLayerKind.Part && parent is not null && files.KindAt(pi) == FileLayerKind.Group) files.Layers[i].Parent = parent;
                else if (files.Kinds[i] == FileLayerKind.Part || layerDtos[i].Parent is not null) repaired = true;
            }
            else if (parent is not null) files.Layers[i].Parent = parent;
            else if (layerDtos[i].Parent is not null) repaired = true;
        }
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
            });
        }

        ApplySettings(p, dto);
        if (fallback is not null) fallback.Pivot = p.Sprite.DefaultPivot;
        if (legacyPivots) MigrateCanvasPivots(p, files);
        else if (dto.PivotLayer is int pli && files.LayerAt(pli) is { } pivotLayer && p.IndexOf(pivotLayer) >= 0) p.SetPivotLayerRaw(pivotLayer);
        if (files.Legacy) p.ConvertedFromVersion = dto.Version;
        ReadSkinPresets(p, dto, files);
        if (dto.Export is { } export) ApplySheets(p, export, files, warnings);
        return (p, files);
    }

    /// <summary>파일 안 번호 → 읽은 객체(셀 파일·링크된 셀·스킨 프리셋·내보내기 참조를 풀 때).</summary>
    private sealed class FileIndex(bool legacy)
    {
        private readonly Dictionary<Layer, LegacyGroup> _groups = new();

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

        public void AddGroup(Layer layer, LegacyGroup group) => _groups[layer] = group;

        /// <summary>버전 6 이하 그룹 번호 → 그 그룹.</summary>
        public LegacyGroup? GroupAt(int index) => LayerAt(index) is { } l && _groups.TryGetValue(l, out var g) ? g : null;

        /// <summary>버전 6 이하 스킨 참조의 그룹: 그룹 번호면 그 그룹, 부위 번호면 그 부위의 그룹(예전에는 부위 참조도 그룹 스킨을 가리켰다).</summary>
        private LegacyGroup? GroupOfRef(int index)
            => GroupAt(index) ?? (KindAt(index) == FileLayerKind.Part && Layers[index].Parent is { } parent && _groups.TryGetValue(parent, out var g) ? g : null);

        /// <summary>버전 6 이하 그룹들(위 그룹부터).</summary>
        public IEnumerable<LegacyGroup> GroupsTopFirst(SpriteProject p)
        {
            for (int i = p.Layers.Count - 1; i >= 0; i--)
                if (_groups.TryGetValue(p.Layers[i], out var g)) yield return g;
        }

        /// <summary>
        /// 버전 6 이하 "고른 스킨" 바꾸기. <paramref name="refs"/> = 뺀 그룹 스킨(<paramref name="allWholeExcluded"/>면 무시하고 모든 그룹 전체 스킨을 뺀 것으로).
        /// <c>Excluded</c> = 뺀 그룹 스킨마다 부위들의 그 스킨(부위 전용 스킨은 그 부위의 스킨). <paramref name="selected"/>면 빼지 않은 그룹 전체 스킨마다(첫 스킨 포함,
        /// 위 그룹부터 그룹 스킨 차례) <c>Presets</c>에 그 스킨 프리셋, 첫 스킨이 아니면 <c>FrameOnly</c>에 부위들의 그 스킨(프레임 시트에서 레이어마다의 항목으로 또 나오지 않게 —
        /// 첫 스킨은 프레임 시트 항목이 아님).
        /// </summary>
        public (Skin[] Excluded, Skin[] FrameOnly, SkinPreset[] Presets) LegacySkinChoice(SpriteProject p, List<SkinRefDto>? refs, bool allWholeExcluded, bool selected)
        {
            var off = new HashSet<(LegacyGroup, int)>();
            foreach (var r in refs ?? [])
                if (GroupOfRef(r.Layer) is { } g && r.Skin >= 0 && r.Skin < g.Owners.Length) off.Add((g, r.Skin));
            var excluded = new List<Skin>();
            var frameOnly = new List<Skin>();
            var presets = new List<SkinPreset>();
            foreach (var g in GroupsTopFirst(p))
                for (int k = 0; k < g.Owners.Length; k++)
                {
                    bool whole = g.Owners[k] < 0;
                    var skins = g.Children.Select(c => Skins[c][k]).OfType<Skin>();
                    if (allWholeExcluded ? whole : off.Contains((g, k))) excluded.AddRange(skins);
                    else if (whole && selected && g.Presets[k] is { } preset)
                    {
                        presets.Add(preset);
                        if (k > 0) frameOnly.AddRange(skins);
                    }
                }
            return ([.. excluded.Distinct()], [.. frameOnly.Distinct()], [.. presets]);
        }
    }

    /// <summary>
    /// 버전 6 이하 그룹(바꿔 읽은 빈 부모 레이어): 부위들(파일 번호, 목록 차례), 그룹 스킨마다 부위 전용 스킨의 주인 부위 파일 번호(−1 = 전체 스킨),
    /// 전체 스킨마다 만든 스킨 프리셋(전체 스킨이 둘 이상일 때).
    /// </summary>
    private sealed class LegacyGroup(List<int> children, int[] owners)
    {
        public List<int> Children { get; } = children;
        public int[] Owners { get; } = owners;
        public SkinPreset?[] Presets { get; } = new SkinPreset?[owners.Length];
    }

    /// <summary>
    /// 버전 4 이하 파일 바꾸기: 일반 레이어·그룹의 효과는 캔버스 피벗을 썼으므로 캔버스 피벗(기본 = 레이어 피벗, 프레임마다 = 그 프레임만의 피벗)을
    /// 일반 레이어·바꿔 읽은 그룹(캔버스 크기, 자리 (0,0)이라 캔버스 기준과 같은 점)마다 옮겨 받아 그림이 같게 한다(캔버스 피벗은 그대로, 대표 레이어 없음).
    /// </summary>
    private static void MigrateCanvasPivots(SpriteProject p, FileIndex files)
    {
        foreach (var layer in p.Layers)
        {
            if (files.KindOf(layer) == FileLayerKind.Part) continue;
            layer.Pivot = p.Sprite.DefaultPivot;
            foreach (var frame in p.Frames)
                if (frame.Pivot is { } own) frame.LayerPivots[layer] = own;
        }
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
    /// 버전 6 이하 스킨 바꾸기: 그룹 스킨 목록(전체 스킨 + <c>skinOwners</c>의 부위 전용 스킨)을 부위마다의 스킨으로 나눈다 — 부위마다 그룹 전체 스킨을
    /// 같은 이름·차례로(첫 스킨 = 기본), 그다음 그 부위 전용 스킨. 부위의 지금 스킨 = 재정의(<c>skin</c>), 없으면 그룹의 지금 스킨.
    /// 셀 파일·링크·참조의 그룹 스킨 번호는 부위마다의 표(<see cref="FileIndex.Skins"/>)로 새 스킨에 잇는다. 그룹 자신(빈 부모 레이어)은 "기본" 하나.
    /// </summary>
    private static void ConvertLegacySkins(FileIndex files, List<LayerDto> dtos)
    {
        for (int gi = 0; gi < files.Layers.Count; gi++)
        {
            if (files.Kinds[gi] != FileLayerKind.Group) continue;
            var group = files.Layers[gi];
            var d = dtos[gi];
            List<string> names = d.Skins is { Count: > 0 } named ? UniqueSkinNames(named) : [Layer.DefaultSkinName];
            var children = Enumerable.Range(0, files.Layers.Count).Where(i => ReferenceEquals(files.Layers[i].Parent, group)).ToList();
            // 부위 전용 스킨의 주인(그 그룹의 부위가 아니면 전체 스킨, 첫 스킨은 늘 전체 스킨)
            var owners = new int[names.Count];
            Array.Fill(owners, -1);
            for (int k = 1; k < names.Count && k < (d.SkinOwners?.Count ?? 0); k++)
                if (children.Contains(d.SkinOwners![k])) owners[k] = d.SkinOwners[k];
            // 그룹의 지금 스킨은 전체 스킨만(아니면 첫 스킨)
            int active = d.ActiveSkin is int ai && ai >= 0 && ai < names.Count && owners[ai] < 0 ? ai : 0;
            foreach (var c in children)
            {
                var table = new Skin?[names.Count];
                var skins = new List<Skin>(names.Count);
                for (int k = 0; k < names.Count; k++)
                    if (owners[k] < 0) skins.Add(table[k] = new Skin(names[k]));
                for (int k = 0; k < names.Count; k++)
                    if (owners[k] == c) skins.Add(table[k] = new Skin(names[k]));
                var part = files.Layers[c];
                part.ReplaceSkinsRaw(skins);
                // 재정의는 그룹 전체 스킨이나 이 부위 전용 스킨만 유효
                int shown = dtos[c].Skin is int si && si >= 0 && si < names.Count && table[si] is not null ? si : active;
                part.SetActiveSkinRaw(table[shown]);
                files.Skins[c] = table;
            }
            files.AddGroup(group, new LegacyGroup(children, owners));
        }
    }

    /// <summary>
    /// 스킨 프리셋을 읽는다(잘못된 항목은 건너뜀, 레이어마다 한 항목). 버전 6 이하: 착장 → 같은 이름의 프리셋(그룹 항목은 그 부위마다 같은 이름의 스킨,
    /// 부위 항목은 그 부위의 스킨으로), 전체 스킨이 둘 이상인 그룹은 전체 스킨마다 같은 이름의 프리셋(부위 모두 → 그 스킨, 첫 스킨 포함)을 착장 앞에 만든다.
    /// 이름이 겹치면 착장 이름을 그대로 두고 그룹 스킨 프리셋 이름에 번호를 붙인다.
    /// </summary>
    private static void ReadSkinPresets(SpriteProject p, ProjectDto dto, FileIndex files)
    {
        if (!files.Legacy)
        {
            foreach (var d in dto.Presets ?? [])
            {
                var entries = new List<SkinPresetEntry>();
                foreach (var r in d.Entries ?? [])
                    if (files.TrySkin(r.Layer, r.Skin, out var skin)) PutEntry(entries, new SkinPresetEntry(files.Layers[r.Layer], skin));
                var preset = new SkinPreset(p.UniqueSkinPresetName(d.Name ?? ""), entries);
                p.AddSkinPresetRaw(preset);
                files.Presets.Add(preset);
            }
            return;
        }
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var outfits = (dto.Outfits ?? []).Select(o => new SkinPreset(UniquePresetName(o.Name, taken), OutfitEntries(o, files))).ToList();
        var groupPresets = new List<SkinPreset>();
        foreach (var g in files.GroupsTopFirst(p))
        {
            if (g.Children.Count == 0 || g.Owners.Count(o => o < 0) < 2) continue;
            for (int k = 0; k < g.Owners.Length; k++)
            {
                if (g.Owners[k] >= 0) continue;
                var entries = new List<SkinPresetEntry>(g.Children.Count);
                for (int c = g.Children.Count - 1; c >= 0; c--)
                    entries.Add(new SkinPresetEntry(files.Layers[g.Children[c]], files.Skins[g.Children[c]][k]!));
                var preset = new SkinPreset(UniquePresetName(entries[0].Skin.Name, taken), entries);
                g.Presets[k] = preset;
                groupPresets.Add(preset);
            }
        }
        foreach (var preset in groupPresets.Concat(outfits)) p.AddSkinPresetRaw(preset);
        files.Presets.AddRange(outfits);
    }

    /// <summary>버전 6 이하 착장의 항목: 그룹마다(처음 것만) 그 부위들(위 부위부터) → 같은 그룹 스킨, 그다음 부위 재정의가 그 부위 항목을 덮는다.</summary>
    private static List<SkinPresetEntry> OutfitEntries(OutfitDto o, FileIndex files)
    {
        var entries = new List<SkinPresetEntry>();
        var groups = new HashSet<LegacyGroup>();
        foreach (var s in o.Slots ?? [])
        {
            if (files.GroupAt(s.Layer) is not { } g || s.Skin < 0 || s.Skin >= g.Owners.Length || !groups.Add(g)) continue;
            // 부위 전용 스킨을 그룹에 입힌 착장은 예전에도 첫 스킨으로 보였다
            int k = g.Owners[s.Skin] < 0 ? s.Skin : 0;
            for (int c = g.Children.Count - 1; c >= 0; c--)
                if (files.Skins[g.Children[c]][k] is { } skin) PutEntry(entries, new SkinPresetEntry(files.Layers[g.Children[c]], skin));
        }
        foreach (var s in o.Parts ?? [])
            if (files.KindAt(s.Layer) == FileLayerKind.Part && files.Layers[s.Layer].Parent is not null && files.TrySkin(s.Layer, s.Skin, out var skin))
                PutEntry(entries, new SkinPresetEntry(files.Layers[s.Layer], skin));
        return entries;
    }

    /// <summary>프리셋 항목을 넣는다: 같은 레이어 항목이 있으면 그 자리에서 바꾼다(레이어마다 하나).</summary>
    private static void PutEntry(List<SkinPresetEntry> entries, SkinPresetEntry entry)
    {
        int at = entries.FindIndex(e => ReferenceEquals(e.Layer, entry.Layer));
        if (at >= 0) entries[at] = entry;
        else entries.Add(entry);
    }

    /// <summary>겹치지 않는 프리셋 이름(<see cref="SpriteProject.UniqueSkinPresetName"/>과 같은 규칙 — 겹치면 " 2", " 3" …, 비면 "프리셋")을 정해 <paramref name="taken"/>에 넣는다.</summary>
    private static string UniquePresetName(string? baseName, HashSet<string> taken)
    {
        var name = baseName?.Trim() is { Length: > 0 } trimmed ? trimmed : Chickxel.Core.Localization.DomainStrings.Project_DefaultPresetName;
        var unique = name;
        for (int i = 2; !taken.Add(unique); i++) unique = $"{name} {i}";
        return unique;
    }

    /// <summary>Unity·내보내기 설정(시트 설정 제외 — <see cref="ApplySheets"/>)을 적용한다.</summary>
    private static void ApplySettings(SpriteProject p, ProjectDto dto)
    {
        dto.Unity?.ApplyTo(p.Sprite);
        if (dto.Export is { } e) ApplyExport(p.Export, e);
    }

    internal static void ApplyExport(ExportSettings x, ExportDto e)
    {
        x.ExportOnSave = e.OnSave;
        // 이 설치의 열쇠로 암호화한 경로는 풀어 쓰고, 풀지 못하면(다른 컴퓨터에서 저장한 파일) 기본값(프로젝트 파일 옆·프로젝트 이름).
        x.Folder = LocalPathCipher.UnprotectCurrent(string.IsNullOrWhiteSpace(e.Folder) ? null : e.Folder);
        x.FileName = LocalPathCipher.UnprotectCurrent(string.IsNullOrWhiteSpace(e.FileName) ? null : e.FileName);
        x.ExportFrames = e.ExportFrames;
        x.ExportParts = e.ExportParts;
        x.PartsFileName = LocalPathCipher.UnprotectCurrent(string.IsNullOrWhiteSpace(e.PartsFileName) ? null : e.PartsFileName);
        x.ImageFormat = Enum.IsDefined(e.ImageFormat) ? e.ImageFormat : ExportImageFormat.Png;
        x.JpegQuality = e.JpegQuality;
        x.TintBase = e.TintBase == true;
        x.SingleFrameIndex = e.SingleFrame;
        // 엔진이 없던 파일: Unity .meta 켬 = Unity, 끔·자동 = 없음(자동은 경로를 아는 Load가 다시 정함 — LegacyAutoEngine)
        x.Engine = e.Engine is { } engine && Enum.IsDefined(engine) ? engine : e.WriteMeta == true ? ExportEngine.Unity : ExportEngine.None;
        x.GodotScene = e.GodotScene == true;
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
                ApplyExport(sheet, sheetDto);
                sheet.Entries.Clear();
                x.Entries.Add(ExportEntry.ForSheet(sheet));
                continue;
            }
            if (entry.Animation is not { } a) continue;
            var path = LocalPathCipher.UnprotectCurrent(a.Path);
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
        if (e.Sheet is { } sheet)
        {
            ApplySheetPair(p, x, sheet, e.PartsSheet, files);
            return;
        }

        // ── 예전 형식 → 공통 설정 ──
        var frames = new SheetOptions
        {
            Layout = SheetLayout.Grid,
            Spacing = e.Spacing ?? 0,
            Trim = e.Trim == true,
            MaxWidth = e.AtlasMaxWidth ?? 0,
            PackOrder = e.AtlasOrder ?? AtlasPackOrder.KeepOrder,
            SplitTags = e.SplitFrames == true,
            SplitParts = e.SplitParts == true,
            Naming = SpriteNaming.ByTag,
            ExcludedLayers = files.ExcludableLayers(e.FrameExcludedLayers),
        };
        // 예전 프레임 시트: 태그마다 한 줄(줄바꿈 없음, 태그가 없던 파일은 격자와 같았음) / 격자(프레임 순, 칸 수 설정 — 설정이 없던 파일은 열 수 > 0 = 가로 N칸, 0 = 한 줄)
        if (string.Equals(e.Layout, "RowPerTag", StringComparison.OrdinalIgnoreCase) && p.Tags.Count > 0)
        {
            frames.Order = GridOrder.ByPartTag;
            frames.Grid = SheetGrid.Columns;
            frames.GridCount = SheetOptions.MaxGridCount;
        }
        else if (e.FrameGrid is { } fg && Enum.IsDefined(fg))
        {
            frames.Grid = fg;
            frames.GridCount = e.FrameGridCount ?? 1;
        }
        else if (e.Columns is > 0 and var columns)
        {
            frames.Grid = SheetGrid.Columns;
            frames.GridCount = columns;
        }
        else
        {
            frames.Grid = SheetGrid.Rows;
            frames.GridCount = 1;
        }
        var outfits = files.PresetsAt(e.FrameOutfits);
        if (outfits.Length > 0)
        {
            // 예전 "착장마다 따로 파일" → 고른 스킨(착장이던 프리셋 + 부위 전용 스킨 — 그룹 전체 스킨이던 스킨은 모두 뺌) + 스킨마다 따로 파일
            frames.Skins = SkinSource.Selected;
            frames.Presets = outfits;
            frames.ExcludedSkins = files.LegacySkinChoice(p, null, allWholeExcluded: true, selected: true).Excluded;
            frames.SplitSkins = true;
            if (e.FrameCurrentOutfit != false)
                warnings?.Add(Chickxel.Core.Localization.DomainStrings.Project_MigratedLegacyOutfit);
        }

        var legacyParts = e.PartsLayout ?? "Packed";
        var parts = new SheetOptions
        {
            Layout = string.Equals(legacyParts, "Packed", StringComparison.OrdinalIgnoreCase) ? SheetLayout.Packed : SheetLayout.Grid,
            Order = legacyParts.ToLowerInvariant() switch
            {
                "rowperframe" => GridOrder.ByFrame,
                "rowperparttag" => GridOrder.ByPartTag,
                _ => GridOrder.ByPart,
            },
            Grid = e.PartsGrid is { } pg && Enum.IsDefined(pg) ? pg : SheetGrid.Auto,
            GridCount = e.PartsGrid is { } pg2 && Enum.IsDefined(pg2) ? e.PartsGridCount ?? 1 : 1,
            Spacing = frames.Spacing,
            PowerOfTwo = e.AtlasPowerOfTwo == true,
            MaxWidth = frames.MaxWidth,
            PackOrder = frames.PackOrder,
            SplitSkins = e.SplitSkins == true,
            SplitParts = e.SplitParts == true,
            // 이름 규칙이 없던 파일은 프레임 번호(이름이 바뀌면 Unity 참조가 끊김).
            Naming = e.PartsNaming is { } pn && Enum.IsDefined(pn) ? pn : SpriteNaming.FrameNumber,
            Skins = SkinSource.Selected,
            // 레이어 아틀라스에는 프레임 시트 항목이 없으므로 그룹 전체 스킨을 프리셋으로 옮기지 않는다(뺀 스킨만 부위마다 뺌)
            ExcludedSkins = files.LegacySkinChoice(p, e.ExcludedSkins, allWholeExcluded: false, selected: false).Excluded,
            Presets = frames.Presets,
        };

        bool partsMatter = x.ExportParts && p.Layers.Any(l => l.IsPart);
        if (!x.ExportFrames && partsMatter) x.Common.CopyFrom(parts);
        else
        {
            x.Common.CopyFrom(frames);
            if (partsMatter && !SameForParts(p, frames, parts)) x.PartsOverride = parts;
        }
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
        var (excluded, frameOnly, groupPresets) = files.LegacySkinChoice(p, d.ExcludedSkins, allWholeExcluded: false, selected: o.Skins == SkinSource.Selected);
        o.ExcludedSkins = excluded;
        o.Presets = [.. groupPresets.Concat(files.PresetsAt(d.Outfits)).Distinct()];
        return frameOnly;
    }

    /// <summary>레이어 아틀라스 결과가 두 설정에서 같은지(이 프로젝트에서 뜻이 있는 항목만 비교 — 예전 파일 이행용).</summary>
    internal static bool SameForParts(SpriteProject p, SheetOptions a, SheetOptions b)
    {
        bool tags = p.Tags.Count > 0;
        bool skins = p.Layers.Any(l => l.Skins.Count > 1);
        GridOrder Effective(GridOrder o)
        {
            if (tags || !o.Keys.Contains(GridKey.Tag)) return o;
            int at = o.Keys.ToList().IndexOf(GridKey.Tag);
            return new GridOrder(o.Keys.Where(k => k != GridKey.Tag).ToList(), o.RowBreak - (at < o.RowBreak ? 1 : 0)).Normalized();
        }
        if (a.Layout != b.Layout || a.Spacing != b.Spacing || a.Trim != b.Trim || a.PowerOfTwo != b.PowerOfTwo || a.Scale != b.Scale || a.SplitParts != b.SplitParts) return false;
        if (Effective(a.Order) != Effective(b.Order)) return false;
        if (a.Layout == SheetLayout.Grid && (a.Grid != b.Grid || (a.Grid != SheetGrid.Auto && a.GridCount != b.GridCount))) return false;
        if (a.Layout == SheetLayout.Packed && (a.MaxWidth != b.MaxWidth || a.PackOrder != b.PackOrder)) return false;
        if (tags && (a.SplitTags != b.SplitTags || a.Naming != b.Naming)) return false;
        if (!a.ExcludedLayers.SequenceEqual(b.ExcludedLayers)) return false;
        if (skins)
        {
            if (a.SplitSkins != b.SplitSkins || a.Skins != b.Skins) return false;
            if (a.Skins == SkinSource.Selected && !a.ExcludedSkins.ToHashSet().SetEquals(b.ExcludedSkins)) return false;
        }
        return true;
    }

    // ───────────── JSON 형식 ─────────────

    /// <summary>버전 1 프로젝트 종류(읽기 전용, 아틀라스면 부위 레이어로 변환).</summary>
    private enum V1Kind
    {
        Animation,
        Atlas,
    }

    /// <summary>파일의 레이어 종류. <see cref="Group"/>은 버전 6 이하 전용(읽을 때 빈 부모 레이어로 바꿈).</summary>
    private enum FileLayerKind
    {
        Normal,
        Group,
        Part,
        Tilemap,
    }

    private sealed class ProjectDto
    {
        public int Version { get; set; } = CurrentVersion;
        /// <summary>버전 1 전용(쓰지 않음).</summary>
        public V1Kind? Kind { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        /// <summary>버전 1 아틀라스 전용: 가져온 원래 시트 크기.</summary>
        public int? AtlasSourceWidth { get; set; }
        public int? AtlasSourceHeight { get; set; }
        /// <summary>버전 1 아틀라스 전용: 스프라이트.</summary>
        public List<SpriteDto>? Sprites { get; set; }
        public List<LayerDto>? Layers { get; set; }
        public List<FrameDto>? Frames { get; set; }
        public List<TagDto>? Tags { get; set; }
        public UnityDto? Unity { get; set; }
        public ExportDto? Export { get; set; }
        /// <summary>마지막으로 내보낸 결과 파일(없으면 기록 없음 — 예전 파일).</summary>
        public ExportRecordDto? Exported { get; set; }
        /// <summary>스킨 프리셋(없으면 없음, 버전 7부터).</summary>
        public List<SkinPresetDto>? Presets { get; set; }
        /// <summary>버전 6 이하 전용(쓰지 않음): 착장 프리셋.</summary>
        public List<OutfitDto>? Outfits { get; set; }
        /// <summary>스크립트 표: 원문 해시 → 원문(스크립트 효과가 쓰는 것만, 없으면 스크립트 효과 없음).</summary>
        public SortedDictionary<string, string>? Scripts { get; set; }
        /// <summary>스크립트 원문이 온 상점 패키지: 원문 해시 → 패키지 ID(상점에서 받은 효과만, 없으면 없음).</summary>
        public SortedDictionary<string, string>? ScriptStores { get; set; }
        /// <summary>
        /// 링크된 셀(같은 그림을 같이 쓰는 셀, 없으면 링크 없음 — 예전 파일): [레이어, 프레임, 같이 쓰는 앞 프레임(, 스킨 번호 — 첫 스킨이면 생략)].
        /// 링크된 셀도 PNG를 따로 써서 이 표를 모르는 예전 판은 저마다의 셀로 읽는다.
        /// </summary>
        public List<int[]>? CelLinks { get; set; }
        /// <summary>링크 묶음 색(없으면 행에서 쓰지 않은 색 차례로 보임): [레이어, 묶음의 첫 프레임, 색 번호(<see cref="SpriteProject.LinkColorNames"/>)(, 스킨 번호)].</summary>
        public List<int[]>? CelLinkColors { get; set; }
        /// <summary>캔버스 피벗의 대표 레이어 번호(없으면 캔버스 자신의 피벗, 버전 5부터).</summary>
        public int? PivotLayer { get; set; }
        /// <summary>
        /// 타일맵 레이어가 쓰는 타일셋(버전 6부터): 이름표와 타일셋 파일 경로(프로젝트 파일 기준 상대 경로, 안 되면 전체 경로 — 이 컴퓨터의 열쇠로 암호화).
        /// 내용은 <c>tilesets/&lt;이름표&gt;.chickxel-tileset</c>.
        /// </summary>
        public List<TilesetRefDto>? Tilesets { get; set; }
    }

    private sealed class TilesetRefDto
    {
        public string Key { get; set; } = "";
        public string? Path { get; set; }
    }

    /// <summary>스킨 프리셋: 이름, 레이어마다 입힐 스킨(레이어 번호, 그 레이어의 스킨 번호).</summary>
    private sealed class SkinPresetDto
    {
        public string? Name { get; set; }
        public List<SkinRefDto>? Entries { get; set; }
    }

    /// <summary>버전 6 이하 전용(읽기만) 착장 프리셋: 이름, 그룹마다 스킨(레이어 = 그룹 번호), 부위 재정의(레이어 = 부위 번호, 스킨 = 그 그룹의 스킨 번호).</summary>
    private sealed class OutfitDto
    {
        public string? Name { get; set; }
        public List<SkinRefDto>? Slots { get; set; }
        public List<SkinRefDto>? Parts { get; set; }
    }

    /// <summary>(레이어 번호, 그 레이어의 스킨 번호). 버전 6 이하: 스킨 번호는 그룹(부위면 그 그룹)의 스킨 번호.</summary>
    internal sealed class SkinRefDto
    {
        public int Layer { get; set; } = -1;
        public int Skin { get; set; } = -1;
    }

    /// <summary>내보내기 기록: 기록한 프로젝트 파일 이름과 그 파일 기준 상대 경로(<c>/</c> 구분).</summary>
    private sealed class ExportRecordDto
    {
        public string Owner { get; set; } = "";
        public List<string>? Files { get; set; }
    }

    private sealed class LayerDto
    {
        public string Name { get; set; } = "";
        public bool Visible { get; set; } = true;
        public bool Locked { get; set; }
        public int Opacity { get; set; } = 255;
        /// <summary>null = 일반.</summary>
        public FileLayerKind? Kind { get; set; }
        /// <summary>부모 레이어 번호(자리 있는 레이어, 없으면 최상위). 버전 6 이하: 부위의 그룹 번호.</summary>
        public int? Parent { get; set; }
        /// <summary>타임라인에서 자식 줄을 접음(버전 6 이하: 그룹만).</summary>
        public bool? Collapsed { get; set; }
        /// <summary>타임라인에서 효과 줄을 접음.</summary>
        public bool? EffectsCollapsed { get; set; }
        public int? PartWidth { get; set; }
        public int? PartHeight { get; set; }
        public int? PartX { get; set; }
        public int? PartY { get; set; }
        /// <summary>레이어 피벗(자리 있는 레이어는 자기 셀 기준, 그 밖에는 캔버스 기준 — 버전 5부터 모든 레이어).</summary>
        public PivotDto? Pivot { get; set; }
        /// <summary>버전 4 이하 전용(쓰지 않음): 부위 피벗.</summary>
        public PivotDto? PartPivot { get; set; }
        /// <summary>자리 있는 레이어 테두리 [왼쪽, 위, 오른쪽, 아래].</summary>
        public int[]? PartBorder { get; set; }
        /// <summary>자리 있는 레이어의 가져온 원래 칸 [x, y, w, h](왼쪽 위 원점).</summary>
        public int[]? PartSource { get; set; }
        /// <summary>
        /// 스킨 이름(순서대로, 첫 스킨 = 기본 — 버전 7부터 일반·자리 있는 레이어마다). 버전 6 이하: 그룹의 스킨(전체 스킨 + 부위 전용 스킨), 없으면 "기본" 하나.
        /// </summary>
        public List<string>? Skins { get; set; }
        /// <summary>버전 6 이하 전용(쓰지 않음): 그룹 스킨마다 부위 전용 스킨의 주인 부위 번호(−1 = 전체 스킨). 없으면 모두 전체 스킨.</summary>
        public List<int>? SkinOwners { get; set; }
        /// <summary>지금 스킨(<see cref="Skins"/> 번호, 없으면 0). 버전 6 이하: 그룹의 지금 스킨.</summary>
        public int? ActiveSkin { get; set; }
        /// <summary>버전 6 이하 전용(쓰지 않음): 부위가 그룹 스킨 대신 보일 스킨 번호(재정의, 없으면 그룹을 따름).</summary>
        public int? Skin { get; set; }
        /// <summary>레이어 효과(적용 순서대로, 대상은 효과의 <c>includeChildren</c>). 없으면 효과 없음.</summary>
        public List<JsonObject?>? Effects { get; set; }
        /// <summary>자리 있는 레이어: 자식 자동 배치 설정. 없으면 끔(버전 6 이하: 그룹만).</summary>
        public GroupLayoutDto? AutoLayout { get; set; }
        /// <summary>타일맵 레이어: 쓰는 타일셋 이름표들(자리 차례, 첫 것이 칸 크기·층을 정함 — 맵은 <c>tilemaps/L{레이어}.bin</c>, 버전 6부터).</summary>
        public List<string>? TilesetKeys { get; set; }
        /// <summary>타일맵 레이어: 격자 원점 [X, Y](없으면 0, 0).</summary>
        public int[]? TileOrigin { get; set; }
        /// <summary>타일맵 레이어: 숨긴 층·잠근 층 Id(없으면 없음).</summary>
        public int[]? TileHidden { get; set; }
        public int[]? TileLocked { get; set; }
        /// <summary>타일맵 레이어: 1px 칸을 자유 배치 앵커로 사용(없으면 일반 타일맵).</summary>
        public bool? TileFreePlacement { get; set; }
        /// <summary>타일맵 레이어: 픽셀 앵커 층 Id들(없으면 모든 층이 격자, FreePlacement가 켜져 있으면 모든 층이 픽셀).</summary>
        public int[]? TileFreeFloors { get; set; }
    }

    /// <summary>그룹 자동 배치(<see cref="GroupLayout"/>). 없는 값은 기본값.</summary>
    internal sealed class GroupLayoutDto
    {
        public GroupLayoutDirection Direction { get; set; } = GroupLayoutDirection.Row;
        public int? Columns { get; set; }
        public LayoutAlign Align { get; set; } = LayoutAlign.Center;
        public LayoutDistribution Distribution { get; set; } = LayoutDistribution.Center;
        public int Gap { get; set; } = 1;
        public int Margin { get; set; }
        public GroupLayoutOrder Order { get; set; } = GroupLayoutOrder.TopFirst;
        public bool IncludeHidden { get; set; } = true;
        /// <summary>배치 영역 [x, y, w, h]. 없으면 캔버스 전체.</summary>
        public int[]? Area { get; set; }

        public static GroupLayoutDto From(GroupLayout l) => new()
        {
            Direction = l.Direction,
            Columns = l.Direction == GroupLayoutDirection.Grid ? l.Columns : null,
            Align = l.Align,
            Distribution = l.Distribution,
            Gap = l.Gap,
            Margin = l.Margin,
            Order = l.Order,
            IncludeHidden = l.IncludeHidden,
            Area = l.Area is { } a ? [a.X, a.Y, a.Width, a.Height] : null,
        };

        public GroupLayout ToLayout() => new GroupLayout
        {
            Direction = Direction,
            Columns = Columns ?? 2,
            Align = Align,
            Distribution = Distribution,
            Gap = Gap,
            Margin = Margin,
            Order = Order,
            IncludeHidden = IncludeHidden,
            Area = Area is { Length: >= 4 } a ? new Rectangle(a[0], a[1], a[2], a[3]) : null,
        }.Normalized();
    }

    /// <summary>색 설정의 그라데이션 저장 형식(기존 단색 속성은 그대로 유지).</summary>
    internal sealed class ColorGradientDto
    {
        public int Angle { get; set; }
        public string? Shape { get; set; }
        public bool Animated { get; set; }
        public bool Reverse { get; set; }
        public int Cycles { get; set; } = 1;
        public string? Interpolation { get; set; }
        public string? Dither { get; set; }
        public string? ColorSpace { get; set; }
        public ColorStopDto[]? Stops { get; set; }
        public AlphaStopDto[]? AlphaStops { get; set; }
        public bool StraightRgba { get; set; }
        /// <summary>Animated speed curve; null = linear.</summary>
        public string? Easing { get; set; }
        /// <summary>Animated forward-and-back; null = restart each cycle.</summary>
        public bool? PingPong { get; set; }

        public static ColorGradientDto From(EffectColorGradient gradient) => new()
        {
            Angle = gradient.Angle,
            Shape = gradient.Shape.ToString(),
            Animated = gradient.Animated,
            Reverse = gradient.Reverse,
            Cycles = gradient.Cycles,
            Interpolation = gradient.Interpolation.ToString(),
            Dither = gradient.Dither.ToString(),
            ColorSpace = gradient.ColorSpace.ToString(),
            StraightRgba = gradient.StraightRgba,
            Easing = gradient.Easing == EffectEasing.Linear ? null : gradient.Easing.ToString(),
            PingPong = gradient.PingPong ? true : null,
            Stops = gradient.Stops.Select(s => new ColorStopDto { Position = s.Position, Color = s.Color.ToHex() }).ToArray(),
            AlphaStops = gradient.AlphaStops.Select(s => new AlphaStopDto { Position = s.Position, Alpha = s.Alpha }).ToArray(),
        };

        public EffectColorGradient ToGradient() => new()
        {
            Angle = Angle,
            Shape = Enum.TryParse<EffectGradientShape>(Shape, true, out var shape) && Enum.IsDefined(shape)
                ? shape : EffectGradientShape.Linear,
            Animated = Animated,
            Reverse = Reverse,
            Cycles = Math.Clamp(Cycles, 1, 16),
            Interpolation = Enum.TryParse<Chickxel.Core.Edit.GradientInterpolation>(Interpolation, true, out var mode) && Enum.IsDefined(mode)
                ? mode : Chickxel.Core.Edit.GradientInterpolation.Smooth,
            Dither = Enum.TryParse<Chickxel.Core.Edit.GradientDither>(Dither, true, out var dither) && Enum.IsDefined(dither)
                ? dither : Chickxel.Core.Edit.GradientDither.None,
            ColorSpace = Enum.TryParse<GradientColorSpace>(ColorSpace, true, out var colorSpace) && Enum.IsDefined(colorSpace)
                ? colorSpace : GradientColorSpace.Rgb,
            StraightRgba = StraightRgba,
            Easing = Enum.TryParse<EffectEasing>(Easing, true, out var easing) && Enum.IsDefined(easing)
                ? easing : EffectEasing.Linear,
            PingPong = PingPong ?? false,
            Stops = Stops?.Where(s => s is not null && Color32.TryParseHex(s.Color, out _))
                .Select(s => new Chickxel.Core.Edit.GradientStop(s.Position, Color32.TryParseHex(s.Color, out var c) ? c : Color32.White)).ToArray()
                ?? [],
            AlphaStops = AlphaStops?.Where(s => s is not null).Select(s => new Chickxel.Core.Edit.GradientAlphaStop(s.Position, s.Alpha)).ToArray() ?? [],
        };
    }

    internal sealed class ColorStopDto
    {
        public double Position { get; set; }
        public string? Color { get; set; }
    }

    internal sealed class AlphaStopDto
    {
        public double Position { get; set; }
        public byte Alpha { get; set; }
    }

    private sealed class FrameDto
    {
        public int DurationMs { get; set; } = Frame.DefaultDurationMs;
        public PivotDto? Pivot { get; set; }
        public string? Name { get; set; }
        /// <summary>레이어마다 이 프레임만의 피벗(레이어 번호, 없으면 null, 버전 5부터).</summary>
        public List<FrameLayerPivotDto>? LayerPivots { get; set; }
        /// <summary>버전 4 이하 전용(쓰지 않음): 부위마다 이 프레임만의 피벗.</summary>
        public List<FrameLayerPivotDto>? PartPivots { get; set; }
        /// <summary>부위마다 이 프레임에서 기준 위치에서 옮긴 거리(레이어 번호, 없으면 null).</summary>
        public List<FramePartShiftDto>? PartShifts { get; set; }
    }

    private sealed class FrameLayerPivotDto
    {
        public int Layer { get; set; }
        public PivotDto? Pivot { get; set; }
    }

    private sealed class FramePartShiftDto
    {
        public int Layer { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
    }

    private static List<T>? NullIfEmptyList<T>(List<T> list) => list.Count == 0 ? null : list;

    private sealed class TagDto
    {
        public string Name { get; set; } = "";
        public int From { get; set; }
        public int To { get; set; }
        public TagDirection Direction { get; set; } = TagDirection.Forward;
        public bool Loop { get; set; } = true;
        public string? Color { get; set; }
    }

    internal sealed class UnityDto
    {
        public SpriteMode SpriteMode { get; set; } = SpriteMode.Multiple;
        public float PixelsPerUnit { get; set; } = SpriteSettings.DefaultPixelsPerUnit;
        public PivotDto? DefaultPivot { get; set; }
        /// <summary>Single 모드 테두리 [왼쪽, 위, 오른쪽, 아래].</summary>
        public int[]? Border { get; set; }
        public bool FullRect { get; set; } = true;
        public bool Readable { get; set; }
        /// <summary>Unity 텍스처 가져오기 설정(없으면 기본값 — 예전 파일).</summary>
        public TextureDto? Texture { get; set; }

        public static UnityDto From(SpriteSettings s) => new()
        {
            SpriteMode = s.Mode,
            PixelsPerUnit = s.PixelsPerUnit,
            DefaultPivot = PivotDto.From(s.DefaultPivot),
            Border = s.Border.IsNone ? null : [s.Border.Left, s.Border.Top, s.Border.Right, s.Border.Bottom],
            FullRect = s.FullRectMesh,
            Readable = s.Readable,
            Texture = TextureDto.From(s),
        };

        public void ApplyTo(SpriteSettings s)
        {
            s.Mode = SpriteMode;
            s.PixelsPerUnit = PixelsPerUnit;
            s.DefaultPivot = DefaultPivot?.ToPivot() ?? Pivot.Center;
            s.Border = Border is { Length: >= 4 } b ? new SpriteBorder(b[0], b[1], b[2], b[3]) : SpriteBorder.None;
            s.FullRectMesh = FullRect;
            s.Readable = Readable;
            Texture?.ApplyTo(s);
        }
    }

    /// <summary>Unity 인스펙터 항목(Extrude·Physics·Advanced·Wrap/Filter·Default 플랫폼).</summary>
    internal sealed class TextureDto
    {
        public int ExtrudeEdges { get; set; } = 1;
        public bool GeneratePhysicsShape { get; set; } = true;
        public bool SRgb { get; set; } = true;
        public SpriteAlphaSource AlphaSource { get; set; } = SpriteAlphaSource.InputTextureAlpha;
        public bool AlphaIsTransparency { get; set; } = true;
        public bool GenerateMipMaps { get; set; }
        public TextureWrap WrapMode { get; set; } = TextureWrap.Clamp;
        public TextureFilter FilterMode { get; set; } = TextureFilter.Point;
        public int AnisoLevel { get; set; } = 1;
        public int MaxTextureSize { get; set; }
        public TextureResize ResizeAlgorithm { get; set; } = TextureResize.Mitchell;
        public TextureFormatChoice Format { get; set; } = TextureFormatChoice.Automatic;
        public TextureCompressionChoice Compression { get; set; } = TextureCompressionChoice.None;
        public bool CrunchCompression { get; set; }
        public int CompressionQuality { get; set; } = 50;

        public static TextureDto From(SpriteSettings s) => new()
        {
            ExtrudeEdges = s.ExtrudeEdges, GeneratePhysicsShape = s.GeneratePhysicsShape, SRgb = s.SRgb, AlphaSource = s.AlphaSource,
            AlphaIsTransparency = s.AlphaIsTransparency, GenerateMipMaps = s.GenerateMipMaps, WrapMode = s.WrapMode, FilterMode = s.FilterMode,
            AnisoLevel = s.AnisoLevel, MaxTextureSize = s.MaxTextureSize, ResizeAlgorithm = s.ResizeAlgorithm, Format = s.Format,
            Compression = s.Compression, CrunchCompression = s.CrunchCompression, CompressionQuality = s.CompressionQuality,
        };

        public void ApplyTo(SpriteSettings s)
        {
            s.ExtrudeEdges = ExtrudeEdges;
            s.GeneratePhysicsShape = GeneratePhysicsShape;
            s.SRgb = SRgb;
            s.AlphaSource = Enum.IsDefined(AlphaSource) ? AlphaSource : SpriteAlphaSource.InputTextureAlpha;
            s.AlphaIsTransparency = AlphaIsTransparency;
            s.GenerateMipMaps = GenerateMipMaps;
            s.WrapMode = Enum.IsDefined(WrapMode) ? WrapMode : TextureWrap.Clamp;
            s.FilterMode = Enum.IsDefined(FilterMode) ? FilterMode : TextureFilter.Point;
            s.AnisoLevel = AnisoLevel;
            s.MaxTextureSize = MaxTextureSize;
            s.ResizeAlgorithm = Enum.IsDefined(ResizeAlgorithm) ? ResizeAlgorithm : TextureResize.Mitchell;
            s.Format = Enum.IsDefined(Format) ? Format : TextureFormatChoice.Automatic;
            s.Compression = Enum.IsDefined(Compression) ? Compression : TextureCompressionChoice.None;
            s.CrunchCompression = CrunchCompression;
            s.CompressionQuality = CompressionQuality;
        }
    }

    /// <summary>내보내기 목록의 애니메이션 줄(<see cref="AnimationExport"/>). 경로는 이 설치의 열쇠로 암호화, 이름은 다른 컴퓨터에서 열 때 쓸 파일·폴더 이름.</summary>
    /// <summary>내보내기 목록 한 줄: 이미지 시트(그 시트 설정, 안의 목록은 비움) 또는 애니메이션.</summary>
    internal sealed class ExportEntryDto
    {
        public ExportDto? Sheet { get; set; }
        public AnimationExportDto? Animation { get; set; }
    }

    internal sealed class AnimationExportDto
    {
        public AnimationExportFormat Format { get; set; }
        public string? Path { get; set; }
        public string? Name { get; set; }
        public string? Tag { get; set; }
        public int Scale { get; set; } = 1;
        public int Plays { get; set; }
        public string? Background { get; set; }
        public GifTimingMode TimingMode { get; set; }
        public double Speed { get; set; } = 1;
        public int Fps { get; set; } = GifTiming.DefaultFps;
        public bool OnSave { get; set; }
    }

    internal sealed class ExportDto
    {
        public bool OnSave { get; set; } = true;
        public string? Folder { get; set; }
        public string? FileName { get; set; }
        public bool ExportFrames { get; set; } = true;
        public bool ExportParts { get; set; } = true;
        public ExportImageFormat ImageFormat { get; set; } = ExportImageFormat.Png;
        public int JpegQuality { get; set; } = 90;
        /// <summary>색 바꾸기용 흰색 명암으로 내보내기(없으면 꺼짐).</summary>
        public bool? TintBase { get; set; }
        public string? PartsFileName { get; set; }
        public int SingleFrame { get; set; }
        /// <summary>예전 Unity .meta 설정(null = 자동). 새 파일은 <see cref="Engine"/>을 쓰고 이 값은 예전 버전이 읽도록 Unity면 true, 아니면 false.</summary>
        public bool? WriteMeta { get; set; }
        /// <summary>게임 엔진(없으면 예전 파일 — <see cref="WriteMeta"/>로 정함).</summary>
        public ExportEngine? Engine { get; set; }
        /// <summary>Godot 씬(.tscn) 같이 쓰기(없으면 꺼짐).</summary>
        public bool? GodotScene { get; set; }
        /// <summary>Sprite Library(.spriteLib) 같이 쓰기(없으면 꺼짐).</summary>
        public bool? SpriteLibrary { get; set; }
        /// <summary>Unity 프리팹 같이 쓰기(없으면 꺼짐).</summary>
        public bool? Prefab { get; set; }
        /// <summary>Unity 애니메이션 클립·Animator Controller 같이 쓰기(없으면 꺼짐).</summary>
        public bool? Animations { get; set; }
        /// <summary>내보내기 목록의 나머지 줄(이미지 시트 또는 GIF·APNG·프레임마다 PNG). 없으면 없음.</summary>
        public List<ExportEntryDto>? Entries { get; set; }
        public bool KeepImportedRects { get; set; } = true;
        /// <summary>두 결과가 같이 쓰는 시트 설정(없으면 예전 형식 — 아래 읽기 전용 값들에서 옮김).</summary>
        public SheetDto? Sheet { get; set; }
        /// <summary>부위 아틀라스만 다른 시트 설정(없으면 공통).</summary>
        public SheetDto? PartsSheet { get; set; }

        // ── 예전 형식(읽기 전용, 쓰지 않음) ──
        /// <summary>예전 프레임 시트 배치("Columns" / "RowPerTag").</summary>
        public string? Layout { get; set; }
        /// <summary>예전 파일의 프레임 시트 열 수(0 = 한 줄).</summary>
        public int? Columns { get; set; }
        public SheetGrid? FrameGrid { get; set; }
        public int? FrameGridCount { get; set; }
        public bool? SplitFrames { get; set; }
        public int? Spacing { get; set; }
        public bool? Trim { get; set; }
        public int? AtlasMaxWidth { get; set; }
        public bool? AtlasPowerOfTwo { get; set; }
        public AtlasPackOrder? AtlasOrder { get; set; }
        /// <summary>예전 부위 아틀라스 배치("Packed" / "RowPerPart" / "RowPerFrame" / "RowPerPartTag").</summary>
        public string? PartsLayout { get; set; }
        public SheetGrid? PartsGrid { get; set; }
        public int? PartsGridCount { get; set; }
        public bool? SplitParts { get; set; }
        public bool? SplitSkins { get; set; }
        public bool? FrameCurrentOutfit { get; set; }
        /// <summary>예전 프레임 시트 착장(<c>outfits</c> 번호).</summary>
        public List<int>? FrameOutfits { get; set; }
        public List<int>? FrameExcludedLayers { get; set; }
        /// <summary>예전 부위 아틀라스에서 뺄 스킨(그룹 번호, 그룹 스킨 번호).</summary>
        public List<SkinRefDto>? ExcludedSkins { get; set; }
        public SpriteNaming? PartsNaming { get; set; }

        /// <param name="p">시트 설정의 스킨·레이어·스킨 프리셋을 파일 안 번호로 적을 프로젝트. null이면 적지 않는다(실행취소 기록은 따로 적음).</param>
        public static ExportDto From(ExportSettings x, SpriteProject? p) => new()
        {
            OnSave = x.ExportOnSave,
            Folder = x.Folder,
            FileName = x.FileName,
            ExportFrames = x.ExportFrames,
            ExportParts = x.ExportParts,
            PartsFileName = x.PartsFileName,
            ImageFormat = x.ImageFormat,
            JpegQuality = x.JpegQuality,
            TintBase = x.TintBase ? true : null,
            SingleFrame = x.SingleFrameIndex,
            WriteMeta = x.Engine == ExportEngine.Unity,
            Engine = x.Engine,
            GodotScene = x.GodotScene ? true : null,
            SpriteLibrary = x.WriteSpriteLibrary ? true : null,
            Prefab = x.WritePrefab ? true : null,
            Animations = x.WriteAnimations ? true : null,
            Entries = x.Entries.Count == 0 ? null : x.Entries.Select(entry => entry.Sheet is { } sheet
                ? new ExportEntryDto { Sheet = From(sheet, p) }
                : new ExportEntryDto { Animation = entry.Animation is not { } a ? null : new AnimationExportDto
            {
                Format = a.Format,
                Path = a.Path,
                Name = System.IO.Path.GetFileName(a.Path.TrimEnd('/', '\\')),
                Tag = a.TagName,
                Scale = a.Scale,
                Plays = a.PlayCount,
                Background = a.Background?.ToHex(),
                TimingMode = a.Timing.Mode,
                Speed = a.Timing.Speed,
                Fps = a.Timing.Fps,
                OnSave = a.OnSave,
            } }).ToList(),
            KeepImportedRects = x.KeepImportedRects,
            Sheet = SheetDto.From(p, x.Common),
            PartsSheet = x.PartsOverride is { } po ? SheetDto.From(p, po) : null,
        };
    }

    /// <summary>시트 설정 한 벌(<see cref="SheetOptions"/>). 스킨·레이어·스킨 프리셋은 파일 안 번호.</summary>
    internal sealed class SheetDto
    {
        public SheetLayout Layout { get; set; } = SheetLayout.Grid;
        public List<GridKey>? Order { get; set; }
        public int RowBreak { get; set; } = 2;
        public SheetGrid Grid { get; set; } = SheetGrid.Auto;
        public int GridCount { get; set; } = 4;
        public int Spacing { get; set; } = 1;
        public bool Trim { get; set; }
        public bool PowerOfTwo { get; set; }
        /// <summary>결과 파일 배율(1이면 생략).</summary>
        public int? Scale { get; set; }
        public int MaxWidth { get; set; }
        public AtlasPackOrder PackOrder { get; set; } = AtlasPackOrder.KeepOrder;
        public bool SplitTags { get; set; }
        public bool SplitSkins { get; set; }
        public bool SplitParts { get; set; }
        public SpriteNaming Naming { get; set; } = SpriteNaming.ByTag;
        public SkinSource Skins { get; set; } = SkinSource.Current;
        /// <summary>뺄 스킨: (레이어 번호, 그 레이어의 스킨 번호). 버전 6 이하: (그룹 번호, 그룹 스킨 번호).</summary>
        public List<SkinRefDto>? ExcludedSkins { get; set; }
        /// <summary>고른 스킨 프리셋(<c>presets</c> 번호, 버전 7부터).</summary>
        public List<int>? Presets { get; set; }
        /// <summary>버전 6 이하 전용(쓰지 않음): 고른 착장(<c>outfits</c> 번호).</summary>
        public List<int>? Outfits { get; set; }
        /// <summary>뺄 레이어(자손째). 버전 6 이하: 일반 레이어·그룹만.</summary>
        public List<int>? ExcludedLayers { get; set; }

        /// <param name="p">스킨·레이어·스킨 프리셋을 파일 안 번호로 적을 프로젝트. null이면 값만 적는다.</param>
        public static SheetDto From(SpriteProject? p, SheetOptions o) => new()
        {
            Layout = o.Layout,
            Order = o.Order.Keys.ToList(),
            RowBreak = o.Order.RowBreak,
            Grid = o.Grid,
            GridCount = o.GridCount,
            Spacing = o.Spacing,
            Trim = o.Trim,
            PowerOfTwo = o.PowerOfTwo,
            Scale = o.Scale == 1 ? null : o.Scale,
            MaxWidth = o.MaxWidth,
            PackOrder = o.PackOrder,
            SplitTags = o.SplitTags,
            SplitSkins = o.SplitSkins,
            SplitParts = o.SplitParts,
            Naming = o.Naming,
            Skins = o.Skins,
            ExcludedSkins = p is null ? null : NullIfEmpty(o.ExcludedSkins.Select(s => LayerSkinRef(p, s)).OfType<SkinRefDto>()),
            Presets = p is null ? null : NullIfEmpty(o.Presets.Select(x => IndexOf(p.SkinPresets, x)).Where(i => i >= 0)),
            ExcludedLayers = p is null ? null : NullIfEmpty(o.ExcludedLayers.Select(p.IndexOf).Where(i => i >= 0)),
        };

        /// <summary>스킨·레이어·착장 목록을 뺀 값만 적용한다.</summary>
        public void ApplyValues(SheetOptions o)
        {
            o.Layout = Enum.IsDefined(Layout) ? Layout : SheetLayout.Grid;
            o.Order = new GridOrder((Order ?? [GridKey.Part, GridKey.Skin, GridKey.Frame]).Where(Enum.IsDefined).ToList(), RowBreak);
            o.Grid = Enum.IsDefined(Grid) ? Grid : SheetGrid.Auto;
            o.GridCount = GridCount;
            o.Spacing = Spacing;
            o.Trim = Trim;
            o.PowerOfTwo = PowerOfTwo;
            o.Scale = Scale ?? 1;
            o.MaxWidth = MaxWidth;
            o.PackOrder = Enum.IsDefined(PackOrder) ? PackOrder : AtlasPackOrder.KeepOrder;
            o.SplitTags = SplitTags;
            o.SplitSkins = SplitSkins;
            o.SplitParts = SplitParts;
            o.Naming = Enum.IsDefined(Naming) ? Naming : SpriteNaming.ByTag;
            o.Skins = Enum.IsDefined(Skins) ? Skins : SkinSource.Current;
        }
    }

    /// <summary>버전 1 아틀라스 스프라이트(읽기 전용).</summary>
    private sealed class SpriteDto
    {
        public string Name { get; set; } = "sprite";
        public int Width { get; set; }
        public int Height { get; set; }
        public PivotDto? Pivot { get; set; }
        /// <summary>테두리 [왼쪽, 위, 오른쪽, 아래].</summary>
        public int[]? Border { get; set; }
        /// <summary>가져온 원래 칸 [x, y, w, h](왼쪽 위 원점).</summary>
        public int[]? Source { get; set; }
    }

    internal sealed class PivotDto
    {
        public float X { get; set; } = 0.5f;
        public float Y { get; set; } = 0.5f;
        public static PivotDto From(Pivot p) => new() { X = p.X, Y = p.Y };
        public Pivot ToPivot() => float.IsFinite(X) && float.IsFinite(Y) ? new Pivot(X, Y) : Pivot.Center;
    }
}
