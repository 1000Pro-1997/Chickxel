using System.Drawing;
using System.Text;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.Core.Slicing;

namespace Chickxel.Core.IO;

/// <summary>시트의 칸 하나.</summary>
/// <param name="FrameIndex">프로젝트 프레임 번호.</param>
/// <param name="Name">칸(스프라이트) 이름 — Unity <c>.meta</c>에 그대로 쓰인다.</param>
/// <param name="Rect">시트 안 영역(왼쪽 위 원점).</param>
/// <param name="Pivot">칸 기준 피벗(아래 왼쪽 원점, 잘라낸 경우 0~1 밖일 수 있음).</param>
/// <param name="Tag">이 칸이 속한(이름을 정한) 태그 이름. 없으면 null.</param>
/// <param name="Border">9-slice 테두리(레이어 아틀라스).</param>
/// <param name="Part">레이어 아틀라스 칸이면 그 레이어, 프레임 시트면 null.</param>
/// <param name="Skin">레이어 아틀라스 칸이 그 레이어의 첫 스킨이 아닌 스킨이면 그 스킨(첫 스킨·프레임 시트면 null).</param>
/// <param name="Variant">프레임 시트 칸이면 합성한 스킨 항목.</param>
public sealed record SheetEntry(int FrameIndex, string Name, Rectangle Rect, Pivot Pivot, string? Tag, SpriteBorder Border = default, Layer? Part = null,
    Skin? Skin = null, FrameVariant? Variant = null);

/// <summary>만들어진 시트 이미지와 칸 목록. <paramref name="Scale"/>은 칸 그림을 키운 배율(<see cref="SheetOptions.Scale"/>, Unity PPU에도 곱함).</summary>
public sealed record SheetResult(PixelImage Image, IReadOnlyList<SheetEntry> Entries, Size CellSize, int Scale = 1);

/// <summary>결과 파일 하나의 시트: 파일 이름(확장자 없이)과 시트. 태그·레이어·스킨마다 나눴으면 그 태그·레이어·스킨(프레임 시트는 스킨 항목).</summary>
public sealed record SheetFile(string Name, SheetResult Sheet, AnimationTag? Tag = null, Layer? Part = null, string? SkinName = null, FrameVariant? Variant = null);

/// <summary>
/// 프레임 시트의 스킨 항목 하나: 지금 스킨 그대로(<see cref="IsCurrent"/>), 레이어 하나만 그 스킨으로 바꾼 것(나머지 레이어는 지금 스킨), 또는 스킨 프리셋을 입힌 것
/// (프리셋에 없는 레이어는 지금 스킨). <paramref name="Suffix"/>는 이름 뒤 <c>@…</c>(null = 원래 이름 — 지금 스킨 항목).
/// </summary>
public sealed record FrameVariant(string? Suffix, Layer? Layer, Skin? Skin, SkinPreset? Preset)
{
    public bool IsCurrent => Layer is null && Preset is null;

    /// <summary>화면 표시용 이름.</summary>
    public string Label => Preset is { } p ? p.Name : Layer is { } l && Skin is { } s ? $"{l.Name} · {s.Name}" : Chickxel.Core.Localization.DomainStrings.Export_CurrentSkins;
}

/// <summary>결과 파일 하나(이미지 또는 <c>.spriteLib</c>)를 내보낸 결과. 스프라이트 수는 Sprite Library면 항목(라벨) 수.</summary>
public sealed record ExportResult(string ImagePath, bool MetaWritten, int SpriteCount);

/// <summary>
/// 프로젝트 내보내기 결과: 프레임 시트 파일들, 레이어 아틀라스 파일들, Sprite Library(<c>.spriteLib</c>) 파일들(꺼져 있거나 쓸 것이 없으면 빈 목록),
/// 그리고 정리할 옛 결과(<see cref="SpriteProject.ExportedFiles"/>에 있었지만 이번에 만들지 않은, 아직 있는 파일과 딸린 <c>.meta</c>).
/// 옛 결과는 지우지 않고 돌려주기만 한다(앱이 앱 휴지통으로 옮김).
/// </summary>
public sealed record ProjectExportResult(IReadOnlyList<ExportResult> Frames, IReadOnlyList<ExportResult> Parts,
    IReadOnlyList<ExportResult> Libraries, IReadOnlyList<string> Stale, IReadOnlyList<ExportResult>? EngineFiles = null,
    IReadOnlyList<ExportResult>? AnimationOutputs = null)
{
    /// <summary>저장할 때 다시 만든 애니메이션 줄들(<see cref="AnimationExport.OnSave"/>) — 줄마다 첫 파일과 파일 수.</summary>
    public IReadOnlyList<ExportResult> Animations => AnimationOutputs ?? [];

    /// <summary>
    /// 게임 엔진 파일: Unity 프리팹·클립·Controller(<see cref="ExportSettings.WritePrefab"/>·<see cref="ExportSettings.WriteAnimations"/> — 프리팹이 있으면 맨 앞),
    /// Godot SpriteFrames·씬, JSON 데이터(<see cref="ExportSettings.Engine"/>).
    /// </summary>
    public IReadOnlyList<ExportResult> Engine => EngineFiles ?? [];

    /// <summary>프레임 시트 → 레이어 아틀라스 → Sprite Library → Unity 프리팹·애니메이션 순서의 모든 결과 파일.</summary>
    public IEnumerable<ExportResult> All => Frames.Concat(Parts).Concat(Libraries).Concat(Engine).Concat(Animations);

    public bool IsEmpty => Frames.Count == 0 && Parts.Count == 0 && Libraries.Count == 0 && Engine.Count == 0 && Animations.Count == 0;
}

/// <summary>
/// 내보내기 계획: 만들 파일 경로(프레임 시트·레이어 아틀라스 이미지, Sprite Library), 새 기록(결과 파일 + 쓰거나 이미 있는 <c>.meta</c>), 정리할 옛 결과.
/// <paramref name="FramesBaseName"/>·<paramref name="PartsBaseName"/>이 있으면 설정의 이름 대신 그 이름이 앞부분(칸 이름도 그 기준),
/// <paramref name="UnityFiles"/>가 false면 <c>.meta</c>를 쓰지 않는다(다른 이름으로 저장 — <see cref="ProjectExport.PlanCopy"/>).
/// <paramref name="UnityPaths"/> = Unity 프리팹·클립·Controller(<see cref="ProjectExport.GetUnityAssetPaths"/>),
/// <paramref name="Animations"/> = 저장할 때 다시 만들 애니메이션 줄(<see cref="AnimationExport.OnSave"/>),
/// <paramref name="EnginePaths"/> = Godot·JSON 파일(<see cref="ProjectExport.GetEngineDataPaths"/>).
/// </summary>
public sealed record ExportPlan(string ProjectPath, IReadOnlyList<string> FramePaths, IReadOnlyList<string> PartPaths,
    IReadOnlyList<string> LibraryPaths, IReadOnlyList<string> Record, IReadOnlyList<string> Stale,
    string? FramesBaseName = null, string? PartsBaseName = null, bool UnityFiles = true, IReadOnlyList<string>? UnityPaths = null,
    IReadOnlyList<AnimationExport>? Animations = null, IReadOnlyList<SheetPlan>? Sheets = null, IReadOnlyList<string>? EnginePaths = null)
{
    /// <summary>타일맵을 엔진·Tiled로 내보낸 파일(<see cref="ProjectExport.GetTilePaths"/> — 맵·타일셋 파일과 타일 시트, Unity는 <c>.meta</c>도).</summary>
    public IReadOnlyList<string>? TilePaths { get; init; }
}

/// <summary>내보내기 목록의 시트 줄(<see cref="ExportSettings.Entries"/>의 <paramref name="Entry"/>번) 하나의 쓰기 계획(기록·정리는 바깥 계획에).</summary>
public sealed record SheetPlan(int Entry, ExportPlan Plan);

/// <summary>
/// 프로젝트 → 스프라이트 시트 이미지 + Unity 메타 내보내기. 편집 정보(칸·태그 애니메이션)는 <c>.chickxel</c>에만 있고 이미지 옆에 따로 쓰지 않는다.
/// 프레임 시트와 레이어 아틀라스는 같은 시트 설정(<see cref="SheetOptions"/>, <see cref="ExportSettings.Frames"/>·<see cref="ExportSettings.Parts"/>)을 쓴다.
/// <list type="bullet">
/// <item>프레임 시트(<c>{시트}</c>): 프레임마다 합성한 칸. 스킨이 "고른 스킨"이면 스킨 항목(<see cref="FrameVariants"/>)마다 한 벌씩 —
/// 한 이미지에 모두(칸 이름 <c>{이름}@{항목}</c>) 또는 스킨마다 따로 파일(<c>{시트}@{항목}</c>, 칸 이름은 같음). Single 모드는 항목마다 따로 파일.</item>
/// <item>칸 이름: 프레임 시트 = 프레임 이름 재정의 → (태그 기준이면) <c>{태그}_{태그 안 번호}</c> → <c>{시트}_{프레임}</c>;
/// 레이어 아틀라스 = 프레임 번호(<c>{레이어}</c>, <c>{레이어}_{프레임}</c>) 또는 태그 기준(<c>{레이어}_{태그}_{태그 안 번호}</c>), 첫 스킨이 아닌 스킨은 <c>@{스킨}</c>.
/// 정리(<see cref="CleanSpriteName"/>) 후 파일 안에서 겹치면 <c>_1</c>, <c>_2</c> …. 배치·정렬·나누기를 바꿔도 이름은 그대로.</item>
/// <item>배치: 격자(정렬 기준·줄바꿈 단위 <see cref="SheetOptions.Order"/> + 칸 수) 또는 자동 배치(<see cref="AtlasPacker"/>, 넣는 순서 = 정렬 기준).</item>
/// <item>따로 파일: 태그마다 <c>_{태그}</c>(태그 없는 프레임 <c>_untagged</c>), 레이어마다 <c>_{레이어}</c>(레이어 아틀라스), 스킨마다 <c>@{스킨}</c> — 조합 가능.</item>
/// <item>레이어 아틀라스(<c>{시트}_parts</c> 또는 <see cref="ExportSettings.PartsFileName"/>): 나무에 든(자기 크기) 레이어 × 내용 있는 프레임 × 내보낼 스킨마다
/// 스프라이트 하나(항상 Multiple). 첫 스킨이 아닌 스킨은 그 스킨이 직접 그린 셀만(빈 셀은 다른 빈 셀처럼 스프라이트 없음).</item>
/// <item>Sprite Library(<see cref="ExportSettings.WriteSpriteLibrary"/>): 기본 <c>{레이어 아틀라스}.spriteLib</c> + 스킨 프리셋마다
/// <c>{레이어 아틀라스}@{프리셋}.spriteLib</c>(+ <c>.meta</c>) — <see cref="BuildLibrary"/>, <see cref="SpriteLibraryAssetWriter"/> 참고.</item>
/// </list>
/// </summary>
public static partial class ProjectExport
{
    /// <summary>나눈 파일 중 태그 없는 프레임 파일 이름 끝.</summary>
    public const string UntaggedSuffix = "untagged";

    /// <summary>스킨 이름 앞 구분자(<c>Head@knight</c>, <c>hero@knight.png</c>).</summary>
    public const string SkinSeparator = "@";

    /// <summary>Sprite Library Asset 확장자.</summary>
    public const string SpriteLibraryExtension = ".spriteLib";

    /// <summary>프레임 시트 이미지 경로: (지정 폴더 또는 프로젝트 폴더)/(지정 이름 또는 프로젝트 이름).(형식 확장자). 나누면 이 이름이 앞부분.</summary>
    public static string GetExportImagePath(SpriteProject project, string? projectPath = null)
        => GetExportImagePath(Sheet(project), RequirePath(project, projectPath));

    /// <inheritdoc cref="GetExportImagePath(SpriteProject, string?)"/>
    public static string GetExportImagePath(ExportSettings export, string projectPath)
    {
        var name = string.IsNullOrWhiteSpace(export.FileName)
            ? FileNames.Stem(projectPath)
            : export.FileName.Trim().Normalize();
        return Path.Combine(GetExportFolder(export, projectPath), name + export.ImageFormat.Extension());
    }

    /// <summary>레이어 아틀라스 이미지 경로: 프레임 시트와 같은 폴더의 (지정 이름 또는 <c>{프레임 시트 이름}_parts</c>).(형식 확장자). 나누면 이 이름이 앞부분.</summary>
    public static string GetPartsImagePath(SpriteProject project, string? projectPath = null)
        => GetPartsImagePath(Sheet(project), RequirePath(project, projectPath));

    /// <inheritdoc cref="GetPartsImagePath(SpriteProject, string?)"/>
    public static string GetPartsImagePath(ExportSettings export, string projectPath)
    {
        var name = string.IsNullOrWhiteSpace(export.PartsFileName)
            ? Path.GetFileNameWithoutExtension(GetExportImagePath(export, projectPath)) + "_parts"
            : export.PartsFileName.Trim().Normalize();
        return Path.Combine(GetExportFolder(export, projectPath), name + export.ImageFormat.Extension());
    }

    private static string RequirePath(SpriteProject project, string? projectPath)
        => projectPath ?? project.Path ?? throw new InvalidOperationException(Chickxel.Core.Localization.DomainStrings.Export_SaveProjectFirst);

    private static string GetExportFolder(ExportSettings export, string projectPath)
    {
        var projectDir = Path.GetDirectoryName(Path.GetFullPath(projectPath)) ?? "";
        return string.IsNullOrWhiteSpace(export.Folder)
            ? projectDir
            : Path.GetFullPath(Path.Combine(projectDir, export.Folder));
    }

    /// <summary>
    /// 켜진 결과 이미지 경로(존재 여부와 무관): 프레임 시트 파일들, 레이어 아틀라스 파일들(내용 있는 레이어가 있을 때). 나누면 여러 개.
    /// Sprite Library 경로는 <see cref="GetLibraryPaths(SpriteProject, string, bool)"/>.
    /// </summary>
    public static (IReadOnlyList<string> Frames, IReadOnlyList<string> Parts) GetOutputPaths(SpriteProject project, string? projectPath = null)
        => GetOutputPaths(project, RequirePath(project, projectPath), assumePartContent: false);

    /// <param name="assumePartContent">
    /// true면 셀 내용을 보지 않는다(셀을 풀지 않은 프로젝트 정보·자주 부르는 화면 표시용): 자식이 없는 레이어와 저장된 셀이 있는 레이어(<see cref="AssumedContentLayers"/>)의
    /// 모든 내보낼 스킨에 내용이 있다고 본다.
    /// </param>
    public static (IReadOnlyList<string> Frames, IReadOnlyList<string> Parts) GetOutputPaths(SpriteProject project, string projectPath, bool assumePartContent)
    {
        var export = Sheet(project);
        return OutputPaths(project, GetExportFolder(export, projectPath),
            Path.GetFileNameWithoutExtension(GetExportImagePath(export, projectPath)),
            Path.GetFileNameWithoutExtension(GetPartsImagePath(export, projectPath)), assumePartContent);
    }

    /// <summary>켜진 결과 이미지 경로: <paramref name="folder"/> 안의 프레임 시트(<paramref name="framesBase"/>로 시작)·레이어 아틀라스(<paramref name="partsBase"/>로 시작) 파일들.</summary>
    private static (IReadOnlyList<string> Frames, IReadOnlyList<string> Parts) OutputPaths(SpriteProject project, string folder, string framesBase, string partsBase, bool assumePartContent)
    {
        var export = Sheet(project);
        var ext = export.ImageFormat.Extension();
        var frames = new List<string>();
        var parts = new List<string>();
        if (export.ExportFrames)
            frames.AddRange(FrameOutputs(project, framesBase).Select(o => Path.Combine(folder, o.Name + ext)));
        if (export.ExportParts)
        {
            var keys = assumePartContent ? AllPartFileKeys(project) : PartCels(project).Select(c => FileKey(project, c)).ToList();
            if (keys.Count > 0)
                parts.AddRange(PartsOutputs(project, partsBase, keys).Select(o => Path.Combine(folder, o.Name + ext)));
        }
        return (frames, parts);
    }

    /// <summary>
    /// 다른 이름으로 저장 계획: 지금 설정이 만드는 시트 이미지(프레임 시트·레이어 아틀라스, 나눈 파일 포함)를 <paramref name="path"/>의 폴더에
    /// 그 파일 이름(확장자 뺀)을 앞부분으로 — 레이어 아틀라스는 프레임 시트도 만들면 <c>{이름}_parts</c> — 설정의 이미지 형식으로 쓴다.
    /// 독립 파일이라 <c>.meta</c>·Sprite Library를 쓰지 않고 기록(<see cref="SpriteProject.ExportedFiles"/>)·정리할 옛 결과도 없다.
    /// <see cref="Write(SpriteProject, ExportPlan, WorkProgress?)"/>로 쓰며 프로젝트는 바꾸지 않는다. 결과 파일 이름이 겹치면 <see cref="InvalidOperationException"/>.
    /// </summary>
    public static ExportPlan PlanCopy(SpriteProject project, string path)
    {
        path = Path.GetFullPath(path);
        var name = Path.GetFileNameWithoutExtension(path);
        var partsBase = Sheet(project).ExportFrames ? name + "_parts" : name;
        var (frames, parts) = OutputPaths(project, Path.GetDirectoryName(path)!, name, partsBase, assumePartContent: false);
        var images = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var image in frames.Concat(parts))
            if (!images.Add(image))
                throw new InvalidOperationException(Chickxel.Core.Localization.DomainStrings.FormatExport_DuplicateFile(name: Path.GetFileName(image)));
        return new ExportPlan(path, frames, parts, [], [], [], name, partsBase, UnityFiles: false);
    }

    /// <summary>
    /// Sprite Library(<c>.spriteLib</c>) 경로: 레이어 아틀라스와 Sprite Library가 켜져 있고 아틀라스에 스프라이트가 있을 때 기본 <c>{레이어 아틀라스}.spriteLib</c>
    /// + 내보내는 스킨을 하나라도 가리키는 스킨 프리셋마다 <c>{레이어 아틀라스}@{프리셋}.spriteLib</c>(레이어 아틀라스와 같은 폴더, <see cref="LibraryOutputs"/>).
    /// </summary>
    /// <param name="assumePartContent">true면 셀 내용을 보지 않는다(화면 표시용, <see cref="GetOutputPaths(SpriteProject, string, bool)"/>와 같음).</param>
    public static IReadOnlyList<string> GetLibraryPaths(SpriteProject project, string projectPath, bool assumePartContent)
    {
        var export = Sheet(project);
        if (!export.ExportParts || !export.WriteSpriteLibrary || export.Engine != ExportEngine.Unity) return [];
        var exported = AtlasSkins(project, assumePartContent);
        if (exported.Count == 0) return [];
        var folder = GetExportFolder(export, projectPath);
        var baseName = Path.GetFileNameWithoutExtension(GetPartsImagePath(export, projectPath));
        return LibraryOutputs(project, baseName, exported).Select(o => Path.Combine(folder, o.Name + SpriteLibraryExtension)).ToList();
    }

    /// <summary>시트 이미지 <paramref name="pngPath"/>에 Unity 메타를 쓸지: 엔진이 Unity일 때.</summary>
    public static bool ShouldWriteMeta(SpriteProject project, string pngPath)
        => Sheet(project).Engine == ExportEngine.Unity;

    [ThreadStatic] private static ExportSettings? _sheet;

    /// <summary>
    /// 이 스레드에서 시트 결과를 계산·쓸 때 쓸 시트 설정(목록의 다른 시트 줄). 돌려준 것을 Dispose하면 앞의 것으로 돌아간다.
    /// 그동안 이 클래스의 시트 함수(경로·미리보기·쓰기)는 <see cref="SpriteProject.Export"/> 대신 이것을 쓴다.
    /// </summary>
    public static IDisposable UseSheet(ExportSettings sheet)
    {
        var previous = _sheet;
        _sheet = sheet;
        return new SheetScope(previous);
    }

    private sealed class SheetScope(ExportSettings? previous) : IDisposable
    {
        public void Dispose() => _sheet = previous;
    }

    /// <summary>지금 계산할 시트 설정(<see cref="UseSheet"/> 안이면 그것, 아니면 프로젝트의 시트).</summary>
    private static ExportSettings Sheet(SpriteProject project) => _sheet ?? project.Export;

    // ───────────── 이름 ─────────────

    /// <summary>Unity 스프라이트 이름으로 정리: 제어 문자를 빼고 경로 구분자(<c>/</c>, <c>\</c>)는 <c>_</c>로, 앞뒤 공백을 없앤다. 비면 "sprite".</summary>
    public static string CleanSpriteName(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name)
            if (!char.IsControl(ch)) sb.Append(ch is '/' or '\\' ? '_' : ch);
        var s = sb.ToString().Trim();
        return s.Length == 0 ? "sprite" : s;
    }

    private static readonly char[] BadFileChars = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    /// <summary>파일 이름 조각으로 정리: 어느 OS에서도 못 쓰는 문자(<c>&lt;&gt;:"/\|?*</c>, 제어 문자)는 <c>_</c>, 앞뒤 공백·끝 점은 없앤다. 비면 "_".</summary>
    public static string CleanFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name)
            sb.Append(char.IsControl(ch) || Array.IndexOf(BadFileChars, ch) >= 0 || Array.IndexOf(invalid, ch) >= 0 ? '_' : ch);
        var s = sb.ToString().Trim().TrimEnd('.', ' ');
        return s.Length == 0 ? "_" : s;
    }

    /// <summary>겹치지 않게 <c>_1</c>, <c>_2</c> …를 붙여 <paramref name="used"/>에 넣는다.</summary>
    internal static string Unique(HashSet<string> used, string name)
    {
        var unique = name;
        for (int n = 1; !used.Add(unique); n++) unique = $"{name}_{n}";
        return unique;
    }

    private static int IndexOfTag(SpriteProject project, AnimationTag? tag)
    {
        if (tag is null) return project.Tags.Count;
        for (int i = 0; i < project.Tags.Count; i++)
            if (ReferenceEquals(project.Tags[i], tag)) return i;
        return project.Tags.Count;
    }

    /// <summary>프레임 칸 열쇠: 태그 기준이고 태그가 있으면 <c>{태그}_{태그 안 번호}</c>, 아니면 프레임 번호(Sprite Library 라벨에도 씀).</summary>
    internal static string FrameKey(SpriteProject project, int frameIndex, bool byTag)
        => byTag && project.TagOfFrame(frameIndex) is { } tag ? $"{tag.Name}_{frameIndex - tag.From}" : frameIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);

    // ───────────── 배치 엔진(프레임 시트·레이어 아틀라스 공통) ─────────────

    /// <summary>값 배열의 사전순 비교.</summary>
    private sealed class KeyComparer : IComparer<int[]>, IEqualityComparer<int[]>
    {
        public static readonly KeyComparer Instance = new();

        public int Compare(int[]? a, int[]? b)
        {
            for (int i = 0; i < a!.Length; i++)
            {
                int c = a[i].CompareTo(b![i]);
                if (c != 0) return c;
            }
            return 0;
        }

        public bool Equals(int[]? a, int[]? b) => Compare(a, b) == 0;

        public int GetHashCode(int[] obj)
        {
            var h = new HashCode();
            foreach (var v in obj) h.Add(v);
            return h.ToHashCode();
        }
    }

    /// <summary>칸들을 정렬 기준 값의 사전순(같으면 원래 순서)으로 늘어놓은 번호.</summary>
    private static int[] SortedOrder(IReadOnlyList<int[]> values)
        => Enumerable.Range(0, values.Count).OrderBy(i => values[i], KeyComparer.Instance).ToArray();

    /// <summary>
    /// 칸 배치: 격자면 앞쪽 <paramref name="rowBreak"/>개 기준 값이 같은 칸끼리 묶음(새 줄에서 시작), 묶음 안 자리는 나머지 기준으로
    /// (프레임 기준 = 값 그대로라 같은 프레임은 같은 열, 그 밖의 연속한 기준 = 전체에서 같은 값 묶음의 순번), 칸 수 설정대로 줄바꿈.
    /// 자동 배치면 정렬 순서대로 <see cref="AtlasPacker"/>. 2의 거듭제곱 설정을 맞춘다.
    /// </summary>
    /// <param name="slotSizes">격자 자리 크기(프레임 시트는 모든 칸이 가장 큰 칸 크기).</param>
    /// <param name="sizes">실제 칸 크기(자동 배치·결과 사각형).</param>
    /// <param name="fixedRects">자동 배치에서 원래 위치를 지킬 칸(없으면 null).</param>
    private static (Rectangle[] Rects, Size Size) Arrange(SheetOptions o, IReadOnlyList<GridKey> keys, int rowBreak, IReadOnlyList<int[]> values,
        IReadOnlyList<Size> slotSizes, IReadOnlyList<Size> sizes, IReadOnlyList<Rectangle?>? fixedRects = null, Size minSize = default)
    {
        int n = values.Count;
        var rects = new Rectangle[n];
        if (o.Layout == SheetLayout.Packed)
        {
            var order = SortedOrder(values);
            var pack = AtlasPacker.Pack(order.Select(i => sizes[i]).ToList(),
                new AtlasPackOptions(o.MaxWidth, o.Spacing, o.PowerOfTwo, o.PackOrder, minSize),
                fixedRects is null ? null : order.Select(i => fixedRects[i]).ToList());
            for (int k = 0; k < n; k++) rects[order[k]] = pack.Rects[k];
            return (rects, pack.Size);
        }

        // 묶음(줄) 번호
        rowBreak = Math.Clamp(rowBreak, 0, keys.Count);
        var groupKeys = values.Select(v => v[..rowBreak]).ToList();
        var distinctGroups = groupKeys.Distinct(KeyComparer.Instance).Order(KeyComparer.Instance).ToList();
        var groupIndex = new Dictionary<int[], int>(KeyComparer.Instance);
        for (int g = 0; g < distinctGroups.Count; g++) groupIndex[distinctGroups[g]] = g;

        // 자리 번호: 줄바꿈 뒤 기준들을 바깥 → 안쪽으로 섞은 진법
        var slots = new long[n];
        int d = rowBreak;
        while (d < keys.Count)
        {
            if (keys[d] == GridKey.Frame)
            {
                int radix = values.Max(v => v[d]) + 1;
                for (int i = 0; i < n; i++) slots[i] = slots[i] * radix + values[i][d];
                d++;
                continue;
            }
            int end = d;
            while (end < keys.Count && keys[end] != GridKey.Frame) end++;
            int from = d, to = end;
            var subs = values.Select(v => v[from..to]).ToList();
            var distinct = subs.Distinct(KeyComparer.Instance).Order(KeyComparer.Instance).ToList();
            var rank = new Dictionary<int[], int>(KeyComparer.Instance);
            for (int r = 0; r < distinct.Count; r++) rank[distinct[r]] = r;
            for (int i = 0; i < n; i++) slots[i] = slots[i] * distinct.Count + rank[subs[i]];
            d = end;
        }
        var items = new List<GridItem>(n);
        for (int i = 0; i < n; i++) items.Add(new GridItem(groupIndex[groupKeys[i]], (int)Math.Min(slots[i], int.MaxValue / 2)));
        bool uniform = keys.Count > 0 && keys[^1] == GridKey.Frame;
        int maxSlots = items.Max(i => i.Slot) + 1;
        int groupCount = distinctGroups.Count;
        int cols = ChooseColumns(o.Grid, o.GridCount, maxSlots,
            c => { var r = PlaceGrid(items, slotSizes, groupCount, c, o.Spacing, uniform); return (r.Size, r.Rows); });
        var (placed, size, _) = PlaceGrid(items, slotSizes, groupCount, cols, o.Spacing, uniform);
        for (int i = 0; i < n; i++) rects[i] = new Rectangle(placed[i].Location, sizes[i]);
        int w = size.Width, h = size.Height;
        if (o.PowerOfTwo)
        {
            w = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(1, w));
            h = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(1, h));
        }
        return (rects, new Size(w, h));
    }

    /// <summary>격자에 놓을 칸: 그룹(새 줄에서 시작)과 그룹 안 자리 번호.</summary>
    private readonly record struct GridItem(int Group, int Slot);

    /// <summary>
    /// 격자 가로 칸 수. 자동: 시트의 긴 변이 가장 작게 → 넓이가 가장 작게 → 가로로 넓게.
    /// 가로 N칸: N(자리 수보다 크면 자리 수). 세로 N칸: 줄 수가 N 이하인 가장 적은 칸 수(없으면 줄바꿈 없음 = 자리 수).
    /// </summary>
    private static int ChooseColumns(SheetGrid mode, int count, int maxSlots, Func<int, (Size Size, int Rows)> measure)
    {
        maxSlots = Math.Max(1, maxSlots);
        switch (mode)
        {
            case SheetGrid.Columns:
                return Math.Clamp(count, 1, maxSlots);
            case SheetGrid.Rows:
                for (int c = 1; c < maxSlots; c++)
                    if (measure(c).Rows <= count) return c;
                return maxSlots;
            default:
                int best = maxSlots;
                long bestSide = long.MaxValue, bestArea = long.MaxValue;
                for (int c = maxSlots; c >= 1; c--) // 넓은 것부터 보고 같으면 먼저 본 것(넓은 것)을 남긴다
                {
                    var s = measure(c).Size;
                    long side = Math.Max(s.Width, s.Height), area = (long)s.Width * s.Height;
                    if (side < bestSide || (side == bestSide && area < bestArea))
                    {
                        best = c;
                        bestSide = side;
                        bestArea = area;
                    }
                }
                return best;
        }
    }

    /// <summary>
    /// 격자 배치: 그룹마다 새 줄에서 시작하고 자리 번호를 <paramref name="cols"/>칸마다 줄바꿈(빈 자리는 비움 — 열이 맞음).
    /// <paramref name="uniformColumns"/>면 열 폭 = 가장 넓은 칸, 줄 높이 = 그 그룹에서 가장 높은 칸,
    /// 아니면 열 폭 = 그 열에서 가장 넓은 칸, 줄 높이 = 가장 높은 칸. 칸은 자리의 왼쪽 위에 붙인다.
    /// </summary>
    private static (Rectangle[] Rects, Size Size, int Rows) PlaceGrid(IReadOnlyList<GridItem> items, IReadOnlyList<Size> sizes,
        int groupCount, int cols, int spacing, bool uniformColumns)
    {
        var maxSlot = new int[groupCount];
        Array.Fill(maxSlot, -1);
        foreach (var it in items) maxSlot[it.Group] = Math.Max(maxSlot[it.Group], it.Slot);
        var rowStart = new int[groupCount];
        int rows = 0;
        for (int g = 0; g < groupCount; g++)
        {
            rowStart[g] = rows;
            if (maxSlot[g] >= 0) rows += maxSlot[g] / cols + 1;
        }
        int usedCols = Math.Min(cols, maxSlot.Max() + 1);
        var colW = new int[usedCols];
        var rowH = new int[rows];
        if (uniformColumns)
        {
            Array.Fill(colW, sizes.Max(s => s.Width));
            var groupH = new int[groupCount];
            for (int i = 0; i < items.Count; i++) groupH[items[i].Group] = Math.Max(groupH[items[i].Group], sizes[i].Height);
            for (int g = 0; g < groupCount; g++)
                if (maxSlot[g] >= 0)
                    for (int r = 0; r <= maxSlot[g] / cols; r++) rowH[rowStart[g] + r] = groupH[g];
        }
        else
        {
            Array.Fill(rowH, sizes.Max(s => s.Height));
            for (int i = 0; i < items.Count; i++) colW[items[i].Slot % cols] = Math.Max(colW[items[i].Slot % cols], sizes[i].Width);
        }
        var colX = new int[usedCols];
        for (int c = 1; c < usedCols; c++) colX[c] = colX[c - 1] + colW[c - 1] + spacing;
        var rowY = new int[rows];
        for (int r = 1; r < rows; r++) rowY[r] = rowY[r - 1] + rowH[r - 1] + spacing;
        var rects = new Rectangle[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            rects[i] = new Rectangle(colX[it.Slot % cols], rowY[rowStart[it.Group] + it.Slot / cols], sizes[i].Width, sizes[i].Height);
        }
        return (rects, new Size(colX[^1] + colW[^1], rowY[^1] + rowH[^1]), rows);
    }

    /// <summary>
    /// 칸 하나를 (잘라내기면) 투명 테두리를 잘라 낸다: 잘린 이미지, 그 이미지 기준 피벗(같은 지점), 테두리(같은 선, 0 이상). 다 투명하거나 그대로면 원래 것.
    /// </summary>
    private static (PixelImage Image, Pivot Pivot, SpriteBorder Border) TrimCel(PixelImage image, Pivot pivot, SpriteBorder border, bool trim)
    {
        if (!trim) return (image, pivot, border);
        var r = image.GetOpaqueBounds();
        if (r.IsEmpty || r == image.Bounds) return (image, pivot, border);
        var (px, py) = pivot.ToLocalPixel(image.Width, image.Height);
        var b = border.IsNone ? border : new SpriteBorder(
            Math.Max(0, border.Left - r.X), Math.Max(0, border.Top - r.Y),
            Math.Max(0, border.Right - (image.Width - r.Right)), Math.Max(0, border.Bottom - (image.Height - r.Bottom)));
        return (image.Crop(r), new Pivot((px - r.X) / r.Width, 1f - (py - r.Y) / r.Height), b);
    }

    /// <summary>결과 파일 배율만큼 최근접으로 키운다(1이면 그대로).</summary>
    private static PixelImage Enlarge(PixelImage image, int scale)
        => scale == 1 ? image : ImageTransform.ScaleNearest(image, image.Width * scale, image.Height * scale);

    private static SpriteBorder Enlarge(SpriteBorder border, int scale)
        => scale == 1 || border.IsNone ? border : new SpriteBorder(border.Left * scale, border.Top * scale, border.Right * scale, border.Bottom * scale);

    private static Rectangle Enlarge(Rectangle rect, int scale)
        => new(rect.X * scale, rect.Y * scale, rect.Width * scale, rect.Height * scale);

    /// <summary>키운 시트의 스프라이트 설정: PPU와 Single 테두리에 배율을 곱한다(Unity에서 보이는 크기는 그대로).</summary>
    private static void ApplyScale(SpriteSettings sprite, int scale)
    {
        if (scale == 1) return;
        sprite.PixelsPerUnit *= scale;
        sprite.Border = Enlarge(sprite.Border, scale);
    }

    /// <summary>
    /// 레이어 아틀라스 스프라이트 하나: 레이어 셀에 그 레이어 자신의 셀 효과(<see cref="SpriteProject.OwnEffectsOf"/> 중 프레임 <paramref name="frameIndex"/>가 범위 안인 것)를 입힌 그림.
    /// 바깥 외곽선·그림자처럼 밖으로 번지는 효과가 있으면 스프라이트를 효과 여백만큼 넓히고 — 여백은 프레임 범위와 관계없이 켜진 모든 효과 기준이라
    /// 효과가 없는 프레임도 같은 크기(모든 프레임·스킨 같은 크기) — 피벗은 같은 픽셀을, 9-slice 테두리는 같은 선을 가리키도록 옮긴다
    /// (Unity에서 같은 피벗에 놓으면 그림이 캔버스와 같은 자리에 보인다). "자식까지" 효과(<see cref="LayerEffect.IncludeChildren"/>)는 자손까지 합친 모양에 대한 것이라
    /// 레이어 스프라이트에는 넣지 않는다(프레임 시트에만). 효과가 없으면 셀·피벗·테두리 그대로.
    /// </summary>
    private static (PixelImage Image, Pivot Pivot, SpriteBorder Border) PartSprite(SpriteProject project, Layer part, Skin? skin, PixelImage cel, int frameIndex)
    {
        var pad = LayerEffects.Padding(project.OwnEffectsOf(part), cel.Width, cel.Height);
        // 다른 프레임을 보는 효과(잔상)도 이 칸과 같은 스킨(없으면 첫 스킨)의 셀을 본다
        var effects = project.EffectsAt(part, frameIndex, skin ?? part.Skins[0]);
        var (image, dx, dy) = LayerEffects.Render(cel, effects, pad);
        // 그 프레임만의 피벗이 있으면 그것(Unity 스프라이트마다 피벗)
        var partPivot = project.GetLayerPivot(part, frameIndex);
        if (ReferenceEquals(image, cel)) return (cel, partPivot, part.PartBorder);
        int left = -dx, top = -dy, right = image.Width - cel.Width - left, bottom = image.Height - cel.Height - top;
        var (px, py) = partPivot.ToLocalPixel(cel.Width, cel.Height);
        var pivot = new Pivot((px + left) / image.Width, 1f - (py + top) / image.Height);
        var border = part.PartBorder.IsNone ? part.PartBorder
            : new SpriteBorder(part.PartBorder.Left + left, part.PartBorder.Top + top, part.PartBorder.Right + right, part.PartBorder.Bottom + bottom);
        return (image, pivot, border);
    }

    // ───────────── 프레임 시트 ─────────────

    /// <summary>
    /// 프레임 시트 스킨 항목: 스킨이 "지금 스킨만"이면 지금 스킨 하나. "고른 스킨"이면 스킨이 둘 이상인 레이어(뺀 레이어와 그 자손 제외, 위 레이어부터)마다
    /// 첫 스킨이 아닌 고른 스킨(그 레이어만 그 스킨, 나머지는 지금 스킨) → 고른 스킨 프리셋(프로젝트 프리셋 순서, 프리셋에 없는 레이어는 지금 스킨).
    /// 원래 이름(<c>@</c> 없음) 항목은 맨 앞: 고른 프리셋 중 쓸 수 있는 항목이 모두 그 레이어의 첫 스킨인 첫 프리셋(예전 그룹 첫 스킨을 옮긴 프리셋 — 예전과 같은 원래 이름 시트),
    /// 그런 프리셋이 없으면 지금 스킨 항목을 더한다. 나머지는 <c>@{스킨}</c>·<c>@{프리셋}</c> — 스킨 이름이 겹치면 <c>@{레이어}.{스킨}</c>, 그래도 겹치면 <c>_1</c> ….
    /// </summary>
    public static IReadOnlyList<FrameVariant> FrameVariants(SpriteProject project)
    {
        var o = Sheet(project).Frames;
        FrameVariant current = new(null, null, null, null);
        if (o.Skins == SkinSource.Current) return [current];
        var items = new List<(Layer? Layer, Skin? Skin, SkinPreset? Preset)>();
        for (int i = project.Layers.Count - 1; i >= 0; i--)
        {
            var layer = project.Layers[i];
            if (layer.Skins.Count < 2 || IsExcluded(project, o.ExcludedLayers, layer)) continue;
            foreach (var s in layer.Skins.Skip(1))
                if (!o.ExcludedSkins.Contains(s)) items.Add((layer, s, null));
        }
        SkinPreset? plain = null;
        foreach (var preset in project.SkinPresets)
        {
            if (!o.Presets.Contains(preset)) continue;
            if (plain is null && project.DressOf(preset) is { Count: > 0 } dress && dress.All(kv => ReferenceEquals(kv.Value, kv.Key.Skins[0])))
                plain = preset;
            else items.Add((null, null, preset));
        }

        var names = items.Select(t => t.Preset?.Name ?? t.Skin!.Name).ToList();
        var counts = names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<FrameVariant>(items.Count + 1) { plain is null ? current : new FrameVariant(null, null, null, plain) };
        for (int i = 0; i < items.Count; i++)
        {
            var (layer, s, preset) = items[i];
            var name = names[i];
            if (preset is null && counts[name] > 1) name = $"{layer!.Name}.{s!.Name}";
            list.Add(new FrameVariant(Unique(used, name), layer, s, preset));
        }
        return list;
    }

    /// <summary>항목을 입힐 스킨 표(지금 스킨 항목이면 null, 레이어 스킨 항목이면 그 레이어만 그 스킨, 프리셋이면 그 프리셋의 쓸 수 있는 항목).</summary>
    private static IReadOnlyDictionary<Layer, Skin>? Dress(SpriteProject project, FrameVariant v)
        => v.Preset is { } preset ? project.DressOf(preset)
            : v.Layer is { } layer && v.Skin is { } skin ? new Dictionary<Layer, Skin> { [layer] = skin }
            : null;

    /// <summary>레이어가 뺀 레이어 목록에 들었는지(자신 또는 조상 — 뺀 레이어는 자손째 빠진다).</summary>
    private static bool IsExcluded(SpriteProject project, IReadOnlyList<Layer> excluded, Layer layer)
        => excluded.Count > 0 && (excluded.Contains(layer) || project.AncestorsOf(layer).Any(a => excluded.Contains(a)));

    /// <summary>프레임 시트 결과 파일: 이름, 이름을 정하는 태그, 프레임들(null = 모든 프레임), 담을 스킨 항목들.</summary>
    private sealed record FrameOutput(string Name, AnimationTag? Tag, IReadOnlyList<int>? Frames, IReadOnlyList<FrameVariant> Variants);

    /// <summary>
    /// 프레임 시트 결과 파일들: 스킨마다 따로 파일이면(또는 Single 모드) 항목마다 <c>{시트}@{항목}</c>(원래 이름 항목은 그대로), 아니면 모든 항목을 한 장에.
    /// 태그마다 따로 파일이면 그 안에서 태그마다 <c>{시트}_{태그}…</c>, 태그 없는 프레임은 <c>{시트}_untagged…</c>.
    /// </summary>
    private static List<FrameOutput> FrameOutputs(SpriteProject project, string baseName)
    {
        var o = Sheet(project).Frames;
        bool single = project.Sprite.Mode == SpriteMode.Single;
        bool splitTags = o.SplitTags && !single && project.Tags.Count > 0;
        var variants = FrameVariants(project);
        var sets = (o.SplitSkins || single) && variants.Count > 1 ? variants.Select(v => (IReadOnlyList<FrameVariant>)[v]).ToList() : [variants];
        var untagged = splitTags ? Enumerable.Range(0, project.Frames.Count).Where(i => project.TagOfFrame(i) is null).ToList() : [];
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<FrameOutput>();
        foreach (var set in sets)
        {
            var suffix = set.Count == 1 && set[0].Suffix is { } s ? SkinSeparator + CleanFileName(s) : "";
            if (!splitTags)
            {
                list.Add(new FrameOutput(Unique(used, baseName + suffix), null, null, set));
                continue;
            }
            foreach (var tag in project.Tags)
                list.Add(new FrameOutput(Unique(used, $"{baseName}_{CleanFileName(tag.Name)}{suffix}"), tag, Enumerable.Range(tag.From, tag.To - tag.From + 1).ToList(), set));
            if (untagged.Count > 0) list.Add(new FrameOutput(Unique(used, $"{baseName}_{UntaggedSuffix}{suffix}"), null, untagged, set));
        }
        return list;
    }

    /// <summary>
    /// 한 장짜리 프레임 시트(지금 스킨, 나누기·스킨 항목·배율 설정과 무관): 모든 프레임을 배치·정렬 설정대로. Single 모드이고 <paramref name="allFrames"/>가 false면 프레임 하나짜리 시트.
    /// 움직임 테스트·미리보기용. 뺀 레이어(<see cref="SheetOptions.ExcludedLayers"/>)는 합성하지 않는다.
    /// </summary>
    /// <param name="baseName">이름 규칙의 <c>{시트 이름}</c>(보통 내보낼 이미지 이름).</param>
    public static SheetResult BuildSheet(SpriteProject project, string baseName, bool allFrames = false)
    {
        FrameVariant current = new(null, null, null, null);
        var cache = NewCache();
        if (!allFrames && project.Sprite.Mode == SpriteMode.Single) return SingleSheet(project, baseName, current, null, cache, 1);
        return FrameSheet(project, baseName, null, null, [current], null, cache, 1);
    }

    /// <summary>Single 모드 시트: <see cref="ExportSettings.SingleFrameIndex"/> 프레임 하나를 캔버스 크기 그대로(항목의 스킨으로) × <paramref name="scale"/>.</summary>
    private static SheetResult SingleSheet(SpriteProject project, string baseName, FrameVariant variant, WorkStage? stage, EffectRenderCache cache, int scale)
    {
        int fi = Math.Clamp(Sheet(project).SingleFrameIndex, 0, project.Frames.Count - 1);
        var image = Enlarge(Composite(project, fi, Dress(project, variant), cache, stage?.Cancellation ?? default), scale);
        stage?.Step(CompositeUnits(project));
        var entry = new SheetEntry(fi, CleanSpriteName(baseName), image.Bounds, project.GetFramePivot(fi), null, Variant: variant);
        return new SheetResult(image, [entry], image.Size, scale);
    }

    /// <summary>결과 파일마다의 프레임 시트(스킨 항목·태그마다 나누기 설정대로, 배율 적용). 칸 이름은 파일마다 같은 규칙이다.</summary>
    /// <param name="baseName">시트 이름(나누면 파일 이름 앞부분, 칸 이름 <c>{시트 이름}_{프레임}</c>에도 씀).</param>
    public static IReadOnlyList<SheetFile> BuildFrameSheets(SpriteProject project, string baseName) => BuildFrameSheets(project, baseName, null, NewCache());

    private static IReadOnlyList<SheetFile> BuildFrameSheets(SpriteProject project, string baseName, WorkStage? stage, EffectRenderCache cache)
    {
        int scale = Sheet(project).Frames.Scale;
        var files = FrameOutputs(project, baseName)
            .Select(o => new SheetFile(o.Name,
                project.Sprite.Mode == SpriteMode.Single
                    ? SingleSheet(project, baseName, o.Variants[0], stage, cache, scale)
                    : FrameSheet(project, baseName, o.Frames, o.Tag, o.Variants, stage, cache, scale),
                o.Tag, Variant: o.Variants.Count == 1 ? o.Variants[0] : null))
            .ToList();
        // 색 바꾸기용: 모든 파일의 모든 칸을 한 묶음으로(가장 밝은 곳 = 흰색 — 프레임마다 밝기가 흔들리지 않게)
        if (Sheet(project).TintBase)
            Edit.TintBase.Apply(files.SelectMany(f => f.Sheet.Entries.Count == 0
                ? [(f.Sheet.Image, f.Sheet.Image.Bounds)]
                : f.Sheet.Entries.Select(e => (f.Sheet.Image, e.Rect))));
        return files;
    }

    /// <summary>프레임 하나를 스킨 표대로 입혀 합성(표에 없는 레이어는 지금 스킨, 내보내기에서 뺀 레이어는 자손째 제외).</summary>
    /// <param name="cancel">취소(<see cref="WorkStage.Cancellation"/> — 무거운 효과는 계산 도중에도 멈춘다).</param>
    private static PixelImage Composite(SpriteProject project, int frameIndex, IReadOnlyDictionary<Layer, Skin>? dress, EffectRenderCache? cache,
        CancellationToken cancel = default)
        => project.FlattenDressed(frameIndex, dress, Sheet(project).Frames.ExcludedLayers, cache, cancel);

    /// <summary>
    /// 프레임 하나를 프레임 시트 칸과 똑같이(지금 스킨, 레이어 효과, 숨긴·내보내기에서 뺀 레이어 제외) 캔버스 크기 그대로 합성 — GIF 등 애니메이션 내보내기용.
    /// 여러 프레임을 이어 합성하면 같은 <paramref name="cache"/>(<see cref="NewCache"/>)를 넘겨 잔상 원본을 나눠 쓴다.
    /// </summary>
    public static PixelImage CompositeFrame(SpriteProject project, int frameIndex, EffectRenderCache? cache = null) => Composite(project, frameIndex, null, cache);

    /// <summary>
    /// 내보내기 한 번 동안 프레임 합성이 나눠 쓰는 효과 캐시(잔상 원본 등). 예산을 넘으면 오래 안 쓴 것부터 버리므로 크기만 정한다.
    /// </summary>
    public static EffectRenderCache NewCache() => new(ExportCacheBytes);

    private const long ExportCacheBytes = 256L << 20;

    /// <summary>
    /// 진행 단위: 픽셀 하나 압축 = 1. 프레임 합성(효과 포함)은 픽셀당 이만큼으로 친다
    /// (1024², 60프레임, 효과 4개 + 잔상 8개에서 잰 합성 시간 ÷ 시트 압축 시간).
    /// </summary>
    private const int CompositeWeight = 2;

    private static long CompositeUnits(SpriteProject project) => (long)project.Width * project.Height * CompositeWeight;

    /// <summary>
    /// 프레임 시트 한 장: 스킨 항목 × 프레임(태그 기준이 정렬에 있으면 여러 태그에 든 프레임은 태그마다). <paramref name="frames"/>가 null이면 모든 프레임,
    /// 아니면 그 프레임들(이름 태그 = <paramref name="fileTag"/>). 항목이 여럿이면(한 이미지에 모두) 칸 이름 뒤에 <c>@{항목}</c>. 칸 그림은 잘라낸 뒤 <paramref name="scale"/>배.
    /// </summary>
    private static SheetResult FrameSheet(SpriteProject project, string baseName, IReadOnlyList<int>? frames, AnimationTag? fileTag, IReadOnlyList<FrameVariant> variants,
        WorkStage? stage, EffectRenderCache cache, int scale)
    {
        var o = Sheet(project).Frames;
        var (keys, rowBreak) = o.Order.For(hasParts: false);
        bool tagRows = keys.Contains(GridKey.Tag) && frames is null && project.Tags.Count > 0;
        bool byTag = o.Naming == SpriteNaming.ByTag;
        bool combined = variants.Count > 1;

        // 1) 칸 목록: (항목, 프레임, 이름 태그, 태그 번호, 프레임 자리 값)
        var cells = new List<(int Variant, int Frame, AnimationTag? Tag, int TagIndex, int FrameValue)>();
        var list = frames ?? Enumerable.Range(0, project.Frames.Count).ToList();
        for (int vi = 0; vi < variants.Count; vi++)
        {
            if (tagRows)
            {
                for (int ti = 0; ti < project.Tags.Count; ti++)
                {
                    var tag = project.Tags[ti];
                    for (int fi = tag.From; fi <= tag.To; fi++) cells.Add((vi, fi, tag, ti, fi - tag.From));
                }
                int u = 0;
                for (int fi = 0; fi < project.Frames.Count; fi++)
                    if (project.TagOfFrame(fi) is null) cells.Add((vi, fi, null, project.Tags.Count, u++));
                continue;
            }
            for (int k = 0; k < list.Count; k++)
            {
                int fi = list[k];
                var tag = fileTag ?? project.TagOfFrame(fi);
                cells.Add((vi, fi, tag, IndexOfTag(project, tag), k));
            }
        }

        // 2) 합성·잘라내기·키우기(항목 × 프레임마다 한 번)
        var content = new Dictionary<(int, int), (PixelImage Image, Pivot Pivot)>();
        var dresses = variants.Select(v => Dress(project, v)).ToList();
        foreach (var (vi, fi, _, _, _) in cells)
            if (!content.ContainsKey((vi, fi)))
            {
                var (img, pivot, _) = TrimCel(Composite(project, fi, dresses[vi], cache, stage?.Cancellation ?? default), project.GetFramePivot(fi), default, o.Trim);
                stage?.Step(CompositeUnits(project));
                content[(vi, fi)] = (Enlarge(img, scale), pivot);
            }
        var cell = new Size(content.Values.Max(c => c.Image.Width), content.Values.Max(c => c.Image.Height));

        // 3) 배치
        var values = cells.Select(c => keys.Select(k => k switch
        {
            GridKey.Skin => c.Variant,
            GridKey.Tag => c.TagIndex,
            _ => c.FrameValue,
        }).ToArray()).ToList();
        var sizes = cells.Select(c => content[(c.Variant, c.Frame)].Image.Size).ToList();
        var (rects, size) = Arrange(o, keys, rowBreak, values, Enumerable.Repeat(cell, cells.Count).ToList(), sizes);
        var sheet = new PixelImage(size.Width, size.Height);

        // 4) 이름(만든 순서로 겹침 처리) · 칸
        var used = new HashSet<string>(StringComparer.Ordinal);
        var names = new string[cells.Count];
        for (int i = 0; i < cells.Count; i++)
        {
            var (vi, fi, tag, _, _) = cells[i];
            var name = project.Frames[fi].Name ?? (byTag && tag is not null ? $"{tag.Name}_{fi - tag.From}" : $"{baseName}_{fi}");
            if (combined && variants[vi].Suffix is { } s) name += SkinSeparator + s;
            names[i] = Unique(used, CleanSpriteName(name));
        }
        var entries = new List<SheetEntry>(cells.Count);
        foreach (var i in SortedOrder(values))
        {
            var (vi, fi, tag, _, _) = cells[i];
            var (img, pivot) = content[(vi, fi)];
            sheet.Blit(img, rects[i].X, rects[i].Y);
            entries.Add(new SheetEntry(fi, names[i], rects[i], pivot, tag?.Name, Variant: variants[vi]));
        }
        return new SheetResult(sheet, entries, cell, scale);
    }

    // ───────────── 레이어 아틀라스 ─────────────

    /// <summary>
    /// 레이어 아틀라스에 들 수 있는 레이어: 자리 있는 레이어(<see cref="LayerKind.Part"/> — 나무에 든 레이어와 맨 위 자리 있는 레이어, 맨 위 일반 레이어는 아님)
    /// 중 뺀 레이어(자신 또는 조상)도 마스크 레이어(자신 또는 조상 — 그려지지 않는 레이어)도 아닌 것, 타임라인 순서(위 → 아래, 부모 다음에 그 자식들). 셀 내용은 보지 않는다.
    /// </summary>
    private static List<Layer> AtlasLayers(SpriteProject project)
    {
        var excluded = Sheet(project).Parts.ExcludedLayers;
        var layers = new List<Layer>();
        for (int i = project.Layers.Count - 1; i >= 0; i--)
        {
            var layer = project.Layers[i];
            if (layer.IsPart && !IsExcluded(project, excluded, layer) && !project.IsMaskShape(layer)) layers.Add(layer);
        }
        return layers;
    }

    /// <summary>
    /// 셀 내용을 보지 않고 내용이 있다고 볼 아틀라스 레이어: 자식이 없는 레이어(자기 그림 레이어)와 저장된 셀이 있는 레이어.
    /// 셀이 없는 부모(예전 그룹 같은 빈 레이어)는 빠진다(셀을 풀지 않은 프로젝트에서는 부모를 모두 뺀다).
    /// </summary>
    private static List<Layer> AssumedContentLayers(SpriteProject project)
    {
        var stored = project.StoredCels.Select(c => c.Layer).ToHashSet();
        return AtlasLayers(project).Where(l => !project.HasChildren(l) || stored.Contains(l)).ToList();
    }

    /// <summary>레이어 아틀라스 스프라이트 하나: 레이어 × 스킨(null = 그 레이어의 첫 스킨) × 프레임.</summary>
    private readonly record struct PartCel(Layer Part, Skin? Skin, int Frame);

    /// <summary>레이어 아틀라스에 이 스킨을 내보낼지: 지금 스킨만이면 레이어의 지금 스킨, 고른 스킨이면 체크한 스킨.</summary>
    private static bool Exported(SheetOptions o, Layer layer, Skin skin)
        => o.Skins == SkinSource.Current ? ReferenceEquals(layer.ActiveSkin, skin) : !o.ExcludedSkins.Contains(skin);

    private static bool HasContent(PixelImage? image) => image is not null && !image.IsRegionEmpty(image.Bounds);

    /// <summary>
    /// 레이어 아틀라스에 들어갈 스프라이트 목록(이름을 정하는 기본 순서): <see cref="AtlasLayers"/> 순서로 레이어마다 첫 스킨의 내용 있는 프레임(첫 스킨을 내보낼 때),
    /// 그다음 내보낼 스킨 순서대로 그 스킨이 직접 그린 프레임.
    /// </summary>
    private static List<PartCel> PartCels(SpriteProject project)
    {
        var o = Sheet(project).Parts;
        var cels = new List<PartCel>();
        foreach (var layer in AtlasLayers(project))
        {
            var skins = layer.Skins;
            if (Exported(o, layer, skins[0]))
                for (int fi = 0; fi < project.Frames.Count; fi++)
                    if (HasContent(project.GetCelRaw(layer, project.Frames[fi], null)))
                        cels.Add(new PartCel(layer, null, fi));
            foreach (var skin in skins.Skip(1).Where(s => Exported(o, layer, s)))
                for (int fi = 0; fi < project.Frames.Count; fi++)
                    if (HasContent(project.GetCelRaw(layer, project.Frames[fi], skin)))
                        cels.Add(new PartCel(layer, skin, fi));
        }
        return cels;
    }

    /// <summary>
    /// 레이어 아틀라스에 스프라이트가 있는 (레이어, 스킨) — 첫 스킨도 스킨 객체로. <paramref name="assumeContent"/>면 셀 내용을 보지 않고
    /// <see cref="AssumedContentLayers"/>의 내보낼 스킨 모두.
    /// </summary>
    private static HashSet<(Layer Layer, Skin Skin)> AtlasSkins(SpriteProject project, bool assumeContent)
    {
        if (!assumeContent) return PartCels(project).Select(c => (c.Part, c.Skin ?? c.Part.Skins[0])).ToHashSet();
        var o = Sheet(project).Parts;
        return AssumedContentLayers(project).SelectMany(l => l.Skins.Where(s => Exported(o, l, s)).Select(s => (l, s))).ToHashSet();
    }

    /// <summary>
    /// 레이어 아틀라스 칸 이름(<see cref="SheetOptions.Naming"/>): 프레임 번호 = 프레임 0이 <c>{레이어}</c>, 그다음 <c>{레이어}_{프레임}</c>;
    /// 태그 기준 = <c>{레이어}_{첫 태그}_{태그 안 번호}</c>(태그 없는 프레임은 프레임 번호 규칙). 첫 스킨이 아닌 스킨은 뒤에 <c>@{스킨}</c>.
    /// 정리 후 아틀라스 전체에서 겹치면 <c>_1</c> …(첫 스킨 이름을 먼저 정해 스킨이 없던 때와 같은 이름을 쓴다). 배치·나누기와 관계없이 같다.
    /// </summary>
    private static List<string> PartNames(SpriteProject project, List<PartCel> cels)
    {
        var byTag = Sheet(project).Parts.Naming == SpriteNaming.ByTag;
        var used = new HashSet<string>(StringComparer.Ordinal);
        var names = new string[cels.Count];
        foreach (bool baseSkin in (bool[])[true, false])
            for (int i = 0; i < cels.Count; i++)
            {
                var (part, skin, fi) = cels[i];
                if ((skin is null) != baseSkin) continue;
                var tag = byTag ? project.TagOfFrame(fi) : null;
                var name = tag is not null ? $"{part.Name}_{tag.Name}_{fi - tag.From}" : fi == 0 ? part.Name : $"{part.Name}_{fi}";
                if (skin is not null) name += SkinSeparator + skin.Name;
                names[i] = Unique(used, CleanSpriteName(name));
            }
        return [.. names];
    }

    /// <summary>레이어 아틀라스 스프라이트가 들어갈 파일의 열쇠(나누지 않은 축은 기본값: 레이어 null, 태그 −1, 스킨 이름 null).</summary>
    private readonly record struct PartsFileKey(Layer? Part, int Tag, string? SkinName);

    private static bool SplitPartTags(SpriteProject project) => Sheet(project).Parts.SplitTags && project.Tags.Count > 0;

    private static PartsFileKey FileKey(SpriteProject project, PartCel c)
    {
        var o = Sheet(project).Parts;
        return new PartsFileKey(o.SplitParts ? c.Part : null, SplitPartTags(project) ? IndexOfTag(project, project.TagOfFrame(c.Frame)) : -1,
            o.SplitSkins ? c.Skin?.Name : null);
    }

    /// <summary>셀 내용을 보지 않은 모든 파일 열쇠(<see cref="AssumedContentLayers"/> × 태그 묶음 × 첫 스킨·내보낼 스킨).</summary>
    private static List<PartsFileKey> AllPartFileKeys(SpriteProject project)
    {
        var o = Sheet(project).Parts;
        var tags = SplitPartTags(project)
            ? Enumerable.Range(0, project.Frames.Count).Select(fi => IndexOfTag(project, project.TagOfFrame(fi))).Distinct().Order().ToList()
            : [-1];
        var keys = new List<PartsFileKey>();
        foreach (var layer in AssumedContentLayers(project))
            foreach (var skin in layer.Skins.Skip(1).Where(s => Exported(o, layer, s)).Prepend<Skin?>(null))
                foreach (var t in tags)
                    keys.Add(new PartsFileKey(o.SplitParts ? layer : null, t, o.SplitSkins ? skin?.Name : null));
        return keys;
    }

    /// <summary>레이어 아틀라스 결과 파일: 이름과 열쇠.</summary>
    private sealed record PartsFile(string Name, PartsFileKey Key);

    /// <summary>
    /// 레이어 아틀라스 결과 파일들: 나누지 않으면 한 장. <c>{baseName}</c> + 레이어마다 <c>_{레이어}</c> + 태그마다 <c>_{태그}</c>(태그 없는 프레임 <c>_untagged</c>)
    /// + 스킨마다 <c>@{스킨}</c>(첫 스킨은 없음, 여러 레이어에 같은 이름의 스킨이 있으면 같은 파일). 첫 스킨 파일들이 먼저.
    /// </summary>
    private static List<PartsFile> PartsOutputs(SpriteProject project, string baseName, IReadOnlyList<PartsFileKey> keys)
    {
        var distinct = keys.Where(k => k.SkinName is null).Concat(keys.Where(k => k.SkinName is not null)).Distinct().ToList();
        if (distinct.Count == 0) distinct.Add(new PartsFileKey(null, -1, null));
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return distinct.Select(k =>
        {
            var name = baseName
                       + (k.Part is null ? "" : "_" + CleanFileName(k.Part.Name))
                       + (k.Tag < 0 ? "" : "_" + (k.Tag < project.Tags.Count ? CleanFileName(project.Tags[k.Tag].Name) : UntaggedSuffix))
                       + (k.SkinName is null ? "" : SkinSeparator + CleanFileName(k.SkinName));
            return new PartsFile(Unique(used, name), k);
        }).ToList();
    }

    /// <summary>
    /// Sprite Library 결과 파일(확장자 없이): 기본 <c>{baseName}</c>(프리셋 null) + 스킨 프리셋마다(프로젝트 순서) <c>{baseName}@{프리셋}</c>.
    /// 프리셋은 쓸 수 있는 항목 중 하나라도 아틀라스에 스프라이트가 있는 스킨(<paramref name="exported"/>)을 가리킬 때만. 이름이 겹치면 <c>_1</c> ….
    /// </summary>
    private static List<(string Name, SkinPreset? Preset)> LibraryOutputs(SpriteProject project, string baseName, IReadOnlySet<(Layer Layer, Skin Skin)> exported)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<(string, SkinPreset?)> { (Unique(used, baseName), null) };
        foreach (var preset in project.SkinPresets)
            if (preset.Entries.Any(e => exported.Contains((e.Layer, e.Skin))))
                list.Add((Unique(used, baseName + SkinSeparator + CleanFileName(preset.Name)), preset));
        return list;
    }

    /// <summary>
    /// 한 장짜리 레이어 아틀라스(나누기·배율 설정과 무관): 레이어 × 내용 있는 프레임 × 내보낼 스킨마다 스프라이트 하나. 배치·정렬은 시트 설정대로.
    /// 내용 있는 레이어가 없으면 칸 없는 1×1 시트.
    /// </summary>
    /// <param name="baseName">내보낼 레이어 아틀라스 이름(칸 이름에는 쓰지 않음, <see cref="BuildSheet"/>와 같은 꼴).</param>
    public static SheetResult BuildPartsSheet(SpriteProject project, string baseName)
    {
        var cels = PartCels(project);
        return cels.Count == 0 ? EmptySheet() : PartsSheet(project, cels, PartNames(project, cels), whole: true, tagFile: false, stage: null, scale: 1);
    }

    /// <summary>결과 파일마다의 레이어 아틀라스(레이어·태그·스킨마다 나누기 설정대로, 배율 적용). 내용 있는 레이어가 없으면 빈 시트 한 장.</summary>
    public static IReadOnlyList<SheetFile> BuildPartsSheets(SpriteProject project, string baseName) => BuildPartsSheets(project, baseName, null);

    private static IReadOnlyList<SheetFile> BuildPartsSheets(SpriteProject project, string baseName, WorkStage? stage)
    {
        var cels = PartCels(project);
        if (cels.Count == 0) return [new SheetFile(baseName, EmptySheet())];
        var names = PartNames(project, cels);
        var keys = cels.Select(c => FileKey(project, c)).ToList();
        var files = new List<SheetFile>();
        foreach (var file in PartsOutputs(project, baseName, keys))
        {
            var idx = Enumerable.Range(0, cels.Count).Where(i => keys[i] == file.Key).ToList();
            var tag = file.Key.Tag >= 0 && file.Key.Tag < project.Tags.Count ? project.Tags[file.Key.Tag] : null;
            var sheet = PartsSheet(project, idx.Select(i => cels[i]).ToList(), idx.Select(i => names[i]).ToList(), whole: file.Key.Part is null, tagFile: file.Key.Tag >= 0, stage,
                Sheet(project).Parts.Scale);
            files.Add(new SheetFile(file.Name, sheet, tag, file.Key.Part, file.Key.SkinName));
        }
        // 색 바꾸기용: 레이어·스킨마다 한 묶음(모든 프레임·나눈 파일) — 스킨마다 가장 밝은 곳이 흰색이라, 엔진에서 어느 스킨으로 바꿔 끼워도 고른 색 그대로 칠해진다
        // (레이어의 스킨을 한 묶음으로 하면 밝은 스킨 하나 때문에 다른 스킨이 회색으로 어두워짐).
        if (Sheet(project).TintBase)
            foreach (var group in files.SelectMany(f => f.Sheet.Entries.Select(e => (f.Sheet.Image, e))).GroupBy(t => (t.e.Part, t.e.Skin)))
                Edit.TintBase.Apply(group.Select(t => (t.Image, t.e.Rect)));
        return files;
    }

    private static SheetResult EmptySheet() => new(new PixelImage(1, 1), [], new Size(1, 1));

    /// <param name="whole">레이어마다 나누지 않은 파일이면 "원래 위치 유지"를 쓴다(레이어마다 나눈 파일에서는 원래 칸 위치가 뜻이 없음).</param>
    /// <param name="tagFile">태그마다 나눈 파일이면 프레임 자리 값은 파일 안 프레임 순번.</param>
    /// <param name="scale">잘라낸 스프라이트를 키울 배율(9-slice 테두리·원래 위치도 같이 키움).</param>
    private static SheetResult PartsSheet(SpriteProject project, List<PartCel> cels, IReadOnlyList<string> names, bool whole, bool tagFile, WorkStage? stage, int scale)
    {
        var o = Sheet(project).Parts;
        var (keys, rowBreak) = o.Order.For(hasParts: true);
        bool tagKey = keys.Contains(GridKey.Tag);
        var partIndex = AtlasLayers(project).Select((p, i) => (p, i)).ToDictionary(t => t.p, t => t.i);
        var untagged = Enumerable.Range(0, project.Frames.Count).Where(i => project.TagOfFrame(i) is null).ToList();
        var fileFrames = cels.Select(c => c.Frame).Distinct().Order().ToList();

        // 그림 + 레이어 자신의 효과·잘라내기·키우기
        var images = new (PixelImage Image, Pivot Pivot, SpriteBorder Border)[cels.Count];
        for (int i = 0; i < cels.Count; i++)
        {
            var (part, skin, fi) = cels[i];
            var cel = project.GetCelRaw(part, project.Frames[fi], skin);
            var (image, pivot, border) = PartSprite(project, part, skin, cel!, fi);
            var (trimmed, trimmedPivot, trimmedBorder) = TrimCel(image, pivot, border, o.Trim);
            images[i] = (Enlarge(trimmed, scale), trimmedPivot, Enlarge(trimmedBorder, scale));
            stage?.Step(PartUnits(cel!));
        }

        var values = cels.Select(c =>
        {
            var tag = project.TagOfFrame(c.Frame);
            int frameValue = tagKey ? (tag is null ? untagged.IndexOf(c.Frame) : c.Frame - tag.From)
                : tagFile ? fileFrames.IndexOf(c.Frame) : c.Frame;
            return keys.Select(k => k switch
            {
                GridKey.Part => partIndex[c.Part],
                GridKey.Skin => c.Skin is null ? 0 : IndexOf(c.Part.Skins, c.Skin),
                GridKey.Tag => IndexOfTag(project, tag),
                _ => frameValue,
            }).ToArray();
        }).ToList();
        var sizes = images.Select(t => t.Image.Size).ToList();
        IReadOnlyList<Rectangle?>? fixedRects = whole && Sheet(project).KeepImportedRects
            ? cels.Select((c, i) => c.Frame == 0 && c.Skin is null && c.Part.PartSourceRect is { } r && Enlarge(r, scale).Size == sizes[i] ? Enlarge(r, scale) : (Rectangle?)null).ToList()
            : null;
        var minSize = fixedRects is not null && fixedRects.Any(r => r is not null) ? new Size(project.Width * scale, project.Height * scale) : Size.Empty;
        var (rects, size) = Arrange(o, keys, rowBreak, values, sizes, sizes, fixedRects, minSize);

        var sheet = new PixelImage(size.Width, size.Height);
        var entries = new List<SheetEntry>(cels.Count);
        foreach (var i in SortedOrder(values))
        {
            var (part, skin, fi) = cels[i];
            sheet.Blit(images[i].Image, rects[i].X, rects[i].Y);
            entries.Add(new SheetEntry(fi, names[i], rects[i], images[i].Pivot, null, images[i].Border, part, skin));
        }
        var cell = new Size(sizes.Max(s => s.Width), sizes.Max(s => s.Height));
        return new SheetResult(sheet, entries, cell, scale);
    }

    private static int IndexOf(IReadOnlyList<Skin> skins, Skin skin)
    {
        for (int i = 0; i < skins.Count; i++)
            if (ReferenceEquals(skins[i], skin)) return i;
        return 0;
    }

    // ───────────── 문서 ─────────────

    /// <summary>레이어 아틀라스 문서(항상 Multiple, 칸마다 피벗·테두리, 애니메이션 없음).</summary>
    private static Document PartsDocument(SpriteProject project, SheetResult sheet)
    {
        var doc = new Document(sheet.Image);
        doc.Sprite.CopyFrom(project.Sprite);
        ApplyScale(doc.Sprite, sheet.Scale);
        doc.Sprite.Mode = SpriteMode.Multiple;
        int spacing = Sheet(project).Parts.Spacing;
        doc.Grid = new GridSettings { CellW = sheet.CellSize.Width, CellH = sheet.CellSize.Height, PadX = spacing, PadY = spacing };
        foreach (var e in sheet.Entries)
            doc.Slices.Add(new Slice(e.Name, e.Rect, e.Pivot, e.Border));
        doc.IsDirty = false;
        return doc;
    }

    /// <summary>
    /// 내보낼 내용을 메모리 <see cref="Document"/>로 만든다(한 장짜리 프레임 시트, 지금 스킨): 시트 이미지, 칸(이름·피벗), 태그를 방향대로 펼친
    /// 애니메이션(프레임별 ms), 스프라이트 설정. 미리보기·움직임 테스트에도 쓴다.
    /// </summary>
    /// <param name="allFrames">true면 Single 모드여도 모든 프레임 시트(움직임 테스트용).</param>
    public static Document BuildDocument(SpriteProject project, string baseName, bool allFrames = false)
        => FrameDocument(project, BuildSheet(project, baseName, allFrames), allFrames || project.Sprite.Mode == SpriteMode.Multiple);

    /// <summary>프레임 시트 문서. 애니메이션은 모든 프레임이 이 시트에 있는 태그만(한 이미지에 모두면 첫 항목 칸으로).</summary>
    private static Document FrameDocument(SpriteProject project, SheetResult sheet, bool multiple)
    {
        var doc = new Document(sheet.Image);
        doc.Sprite.CopyFrom(project.Sprite);
        ApplyScale(doc.Sprite, sheet.Scale);
        int spacing = Sheet(project).Frames.Spacing;
        doc.Grid = new GridSettings { CellW = sheet.CellSize.Width, CellH = sheet.CellSize.Height, PadX = spacing, PadY = spacing };
        if (!multiple)
        {
            doc.Sprite.Mode = SpriteMode.Single;
            doc.Sprite.DefaultPivot = sheet.Entries[0].Pivot;
            doc.IsDirty = false;
            return doc;
        }

        doc.Sprite.Mode = SpriteMode.Multiple;
        foreach (var e in sheet.Entries)
            doc.Slices.Add(new Slice(e.Name, e.Rect, e.Pivot, e.Border));
        var inSheet = sheet.Entries.Select(e => e.FrameIndex).ToHashSet();
        var first = sheet.Entries.Count > 0 ? sheet.Entries.MinBy(e => e.Variant?.Suffix is null ? 0 : 1)!.Variant : null;
        foreach (var tag in project.Tags)
        {
            var order = tag.GetPlaybackOrder().ToList();
            if (!order.All(inSheet.Contains)) continue;
            var clip = new AnimationClip(tag.Name) { Loop = tag.Loop };
            foreach (var fi in order)
            {
                var entry = sheet.Entries.FirstOrDefault(e => e.FrameIndex == fi && e.Tag == tag.Name && e.Variant == first)
                            ?? sheet.Entries.FirstOrDefault(e => e.FrameIndex == fi && e.Variant == first)
                            ?? sheet.Entries.First(e => e.FrameIndex == fi);
                clip.Frames.Add(new AnimationFrame(entry.Name, project.Frames[fi].DurationMs));
            }
            if (clip.Frames.Count > 0)
                clip.Fps = Math.Clamp((int)Math.Round(1000.0 / clip.Frames.Average(f => f.Ms)), 1, 120);
            doc.Animations.Add(clip);
        }
        doc.IsDirty = false;
        return doc;
    }

    // ───────────── 내보내기 ─────────────

    /// <summary>
    /// 내보내기 계획: 켜진 결과 파일 경로, 새 기록(결과 파일 + 쓰거나 이미 있는 <c>.meta</c> — Sprite Library는 항상 <c>.meta</c>와 함께), 정리할 옛 결과
    /// (<see cref="SpriteProject.ExportedFiles"/>에 있고 새 기록에 없으며 실제로 있는 파일 + 그 파일에 딸린 <c>.meta</c>·사이드카).
    /// 내보내기 목록의 다른 줄(<see cref="ExportSettings.Entries"/>)은 <paramref name="writeEntry"/>가 고른 줄만 쓰고, 쓰지 않는 줄의 결과도 디스크에 있으면
    /// 기록에 남긴다(목록에서 뺀 줄의 결과만 정리 대상). 기록이 없으면(예전 파일) 아무것도 정리하지 않는다. 결과 파일 이름이 겹치면 <see cref="InvalidOperationException"/>.
    /// </summary>
    /// <param name="sheets">프로젝트의 시트(목록 첫 줄 — 프레임 시트·레이어 아틀라스·Sprite Library·Unity 파일)를 쓰는지.</param>
    /// <param name="writeEntry">목록의 몇 번째 줄을 쓰는지. null이면 저장할 때 만드는 줄(<see cref="ExportEntry.OnSave"/>).</param>
    public static ExportPlan Plan(SpriteProject project, string projectPath, bool sheets = true, Func<int, bool>? writeEntry = null)
    {
        projectPath = Path.GetFullPath(projectPath);
        writeEntry ??= i => project.Export.Entries[i].OnSave;
        var main = sheets ? SheetOutputs(project, projectPath) : SheetPaths.Empty;
        var sheetPlans = new List<SheetPlan>();
        var written = new List<AnimationExport>();
        var writtenPaths = new List<string>();
        var record = new List<string>();
        AddSheetRecord(project, main, record);
        var listed = new List<string>();
        // 쓰지 않는 프로젝트 시트(목록 첫 줄)의 결과도 남긴다
        if (!sheets && project.Export.SheetListed)
            foreach (var path in SheetOutputs(project, projectPath).All)
            {
                listed.Add(path);
                listed.Add(UnityMeta.GetMetaPath(path));
            }
        var entries = project.Export.Entries;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Sheet is { } sheet)
            {
                using var _ = UseSheet(sheet);
                var paths = SheetOutputs(project, projectPath);
                if (writeEntry(i))
                {
                    sheetPlans.Add(new SheetPlan(i, new ExportPlan(projectPath, paths.Frames, paths.Parts, paths.Libraries, [], [], UnityPaths: paths.Unity, EnginePaths: paths.Engine) { TilePaths = paths.Tiles }));
                    AddSheetRecord(project, paths, record);
                }
                else
                    foreach (var path in paths.All)
                    {
                        listed.Add(path);
                        listed.Add(UnityMeta.GetMetaPath(path));
                    }
            }
            else if (entries[i].Animation is { } a)
            {
                var outputs = AnimationExportWriter.OutputPaths(project, a, projectPath);
                if (writeEntry(i) && AnimationExportWriter.TryRange(project, a, out _))
                {
                    written.Add(a);
                    writtenPaths.AddRange(outputs);
                    record.AddRange(outputs);
                }
                else listed.AddRange(outputs);
            }
        }
        var images = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in main.All.Concat(sheetPlans.SelectMany(p => p.Plan.FramePaths.Concat(p.Plan.PartPaths).Concat(p.Plan.LibraryPaths).Concat(p.Plan.UnityPaths ?? []).Concat(p.Plan.EnginePaths ?? []).Concat(p.Plan.TilePaths ?? []))).Concat(writtenPaths))
            if (!images.Add(path))
                throw new InvalidOperationException(Chickxel.Core.Localization.DomainStrings.FormatExport_DuplicateFile(name: Path.GetFileName(path)));

        // 쓰지 않는 목록 줄의 결과(내보내기 창에서 만든 파일 등)는 있을 때만, 겹치지 않게
        var inRecord = new HashSet<string>(record, StringComparer.OrdinalIgnoreCase);
        foreach (var path in listed)
            if (File.Exists(path) && inRecord.Add(path)) record.Add(path);
        var keep = new HashSet<string>(record, StringComparer.OrdinalIgnoreCase) { projectPath };
        var stale = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string path)
        {
            if (!keep.Contains(path) && File.Exists(path) && seen.Add(path)) stale.Add(path);
        }
        foreach (var old in project.ExportedFiles ?? [])
        {
            // 예전 기록은 NFD 이름일 수 있음(macOS) — 결과 이름은 이제 NFC라 같은 파일을 옛 결과로 지우지 않게 맞춤
            var full = FileNames.Nfc(Path.GetFullPath(old));
            Add(full);
            if (!keep.Contains(full))
                foreach (var companion in DocumentIO.GetCompanionPaths(full)) Add(companion);
        }
        return new ExportPlan(projectPath, main.Frames, main.Parts, main.Libraries, record, stale, UnityPaths: main.Unity, Animations: written, Sheets: sheetPlans, EnginePaths: main.Engine) { TilePaths = main.Tiles };
    }

    /// <summary>시트 한 벌(지금 <see cref="Sheet"/>)이 만드는 결과 경로.</summary>
    private sealed record SheetPaths(IReadOnlyList<string> Frames, IReadOnlyList<string> Parts, IReadOnlyList<string> Libraries, IReadOnlyList<string> Unity,
        IReadOnlyList<string> Engine)
    {
        public static readonly SheetPaths Empty = new([], [], [], [], []);
        /// <summary>타일맵 내보내기 파일(<see cref="GetTilePaths"/>).</summary>
        public IReadOnlyList<string> Tiles { get; init; } = [];
        public IEnumerable<string> All => Frames.Concat(Parts).Concat(Libraries).Concat(Unity).Concat(Engine).Concat(Tiles);
    }

    private static SheetPaths SheetOutputs(SpriteProject project, string projectPath)
    {
        var (frames, parts) = GetOutputPaths(project, projectPath, assumePartContent: false);
        return new SheetPaths(frames, parts, GetLibraryPaths(project, projectPath, assumePartContent: false), GetUnityAssetPaths(project, projectPath, assumePartContent: false),
            frames.Count > 0 ? GetEngineDataPaths(project, projectPath) : []) { Tiles = GetTilePaths(project, projectPath) };
    }

    /// <summary>시트 결과의 기록: 이미지(+ 쓰거나 이미 있는 .meta), Sprite Library·Unity 파일(+ .meta).</summary>
    private static void AddSheetRecord(SpriteProject project, SheetPaths paths, List<string> record)
    {
        foreach (var image in paths.Frames)
        {
            record.Add(image);
            var meta = UnityMeta.GetMetaPath(image);
            if (ShouldWriteMeta(project, image) || File.Exists(meta)) record.Add(meta);
        }
        foreach (var image in paths.Parts)
        {
            record.Add(image);
            var meta = UnityMeta.GetMetaPath(image);
            if (ShouldWriteMeta(project, image) || File.Exists(meta)) record.Add(meta);
        }
        foreach (var asset in paths.Libraries.Concat(paths.Unity))
        {
            record.Add(asset);
            record.Add(UnityMeta.GetMetaPath(asset));
        }
        record.AddRange(paths.Engine);
        record.AddRange(paths.Tiles);
    }

    /// <summary>
    /// 계획대로 이미지(+ 메타)와 Sprite Library(+ 메타)를 쓴다(프로젝트의 시트, 목록의 시트 줄, 애니메이션 줄 차례). 기존 메타의 guid·spriteID·internalID는
    /// 파일마다 칸 이름 기준으로 유지되고, Sprite Library는 방금 쓴 레이어 아틀라스 메타의 guid·internalID로 스프라이트를 가리킨다. 기록은 바꾸지 않는다.
    /// </summary>
    /// <param name="progress">진행(합성 → 이미지 쓰기). 시작할 때 <see cref="EstimateWork"/>만큼 단계를 잡는다.</param>
    public static ProjectExportResult Write(SpriteProject project, ExportPlan plan, WorkProgress? progress = null)
    {
        using var stage = progress?.Begin(EstimateWork(project, plan));
        return Write(project, plan, stage);
    }

    internal static ProjectExportResult Write(SpriteProject project, ExportPlan plan, WorkStage? stage)
    {
        var result = WriteSheet(project, plan, stage);
        foreach (var sp in plan.Sheets ?? [])
        {
            if (sp.Entry >= project.Export.Entries.Count || project.Export.Entries[sp.Entry].Sheet is not { } sheet) continue;
            using var _ = UseSheet(sheet);
            var more = WriteSheet(project, sp.Plan, stage);
            result = result with
            {
                Frames = [.. result.Frames, .. more.Frames],
                Parts = [.. result.Parts, .. more.Parts],
                Libraries = [.. result.Libraries, .. more.Libraries],
                EngineFiles = [.. result.Engine, .. more.Engine],
            };
        }
        var animations = new List<ExportResult>();
        foreach (var a in plan.Animations ?? [])
        {
            var written = AnimationExportWriter.Export(project, a, plan.ProjectPath);
            if (written.Count > 0) animations.Add(new ExportResult(written[0], false, written.Count));
        }
        FileNames.FixStored(plan.Record); // 내용이 같아 다시 쓰지 않은 결과·.meta가 옛 NFD 이름이면 NFC로
        return result with { AnimationOutputs = animations };
    }

    /// <summary>시트 한 벌(지금 <see cref="Sheet"/>)의 결과를 쓴다.</summary>
    private static ProjectExportResult WriteSheet(SpriteProject project, ExportPlan plan, WorkStage? stage)
    {
        var export = Sheet(project);
        bool unityAssets = (plan.UnityPaths?.Count ?? 0) > 0;
        var frames = new List<ExportResult>();
        var frameSprites = new Dictionary<int, SpriteLibraryAssetWriter.SpriteRef>();
        var writtenSheets = new List<WrittenSheet>();
        if (plan.FramePaths.Count > 0)
        {
            bool multiple = project.Sprite.Mode == SpriteMode.Multiple;
            var sheets = BuildFrameSheets(project, plan.FramesBaseName ?? Path.GetFileNameWithoutExtension(GetExportImagePath(export, plan.ProjectPath)), stage, NewCache());
            for (int i = 0; i < sheets.Count; i++)
            {
                var result = WriteDocument(plan.FramePaths[i], FrameDocument(project, sheets[i].Sheet, multiple), project, plan.UnityFiles && ShouldWriteMeta(project, plan.FramePaths[i]), stage);
                frames.Add(result);
                writtenSheets.Add(new WrittenSheet(plan.FramePaths[i], sheets[i]));
                if (unityAssets && result.MetaWritten) AddFrameSprites(frameSprites, plan.FramePaths[i], sheets[i].Sheet, !multiple);
            }
        }
        var parts = new List<ExportResult>();
        var sprites = new Dictionary<(Layer Part, int Frame, Skin? Skin), SpriteLibraryAssetWriter.SpriteRef>();
        if (plan.PartPaths.Count > 0)
        {
            var sheets = BuildPartsSheets(project, plan.PartsBaseName ?? Path.GetFileNameWithoutExtension(GetPartsImagePath(export, plan.ProjectPath)), stage);
            for (int i = 0; i < sheets.Count; i++)
            {
                var path = plan.PartPaths[i];
                var result = WriteDocument(path, PartsDocument(project, sheets[i].Sheet), project, plan.UnityFiles && ShouldWriteMeta(project, path), stage);
                parts.Add(result);
                if (plan.LibraryPaths.Count == 0 && !unityAssets || !result.MetaWritten || UnityMeta.TryRead(UnityMeta.GetMetaPath(path)) is not { Guid: { } guid } meta) continue;
                var ids = meta.Sprites.GroupBy(s => s.Name).ToDictionary(g => g.Key, g => g.First().InternalId);
                foreach (var e in sheets[i].Sheet.Entries)
                    if (e.Part is not null && ids.TryGetValue(e.Name, out var id))
                        sprites[(e.Part, e.FrameIndex, e.Skin)] = new SpriteLibraryAssetWriter.SpriteRef(id, guid);
            }
        }
        var libraries = new List<ExportResult>();
        if (plan.LibraryPaths.Count > 0)
        {
            var baseName = plan.PartsBaseName ?? Path.GetFileNameWithoutExtension(GetPartsImagePath(export, plan.ProjectPath));
            var outputs = LibraryOutputs(project, baseName, AtlasSkins(project, assumeContent: false));
            var categories = LibraryCategories(project, sprites);
            for (int i = 0; i < outputs.Count && i < plan.LibraryPaths.Count; i++)
            {
                var library = BuildLibrary(project, categories, outputs[i].Preset, sprites);
                SpriteLibraryAssetWriter.Write(plan.LibraryPaths[i], library);
                libraries.Add(new ExportResult(plan.LibraryPaths[i], true, library.Sum(c => c.Labels.Count)));
            }
        }
        var engine = unityAssets ? WriteUnityAssets(project, plan, sprites, frameSprites) : [];
        engine.AddRange(WriteEngineData(project, plan, writtenSheets));
        engine.AddRange(WriteTiles(project, plan));
        return new ProjectExportResult(frames, parts, libraries, plan.Stale, engine);
    }

    /// <summary>
    /// Sprite Library 범주들(모든 라이브러리가 같이 씀): 레이어 아틀라스 레이어(<see cref="AtlasLayers"/> 순서 — 위 레이어부터) 중 어느 스킨에든 스프라이트가 있는 레이어마다,
    /// 그 레이어에 어느 스킨이든 스프라이트가 있는 프레임들. 범주 이름 = 정리한 레이어 이름, 겹치면 나무 순서로 두 번째부터 <c>{이름} 2</c>, <c>{이름} 3</c> …
    /// (아틀라스 스프라이트 이름은 그대로).
    /// </summary>
    private static List<(Layer Layer, string Name, List<int> Frames)> LibraryCategories(SpriteProject project,
        IReadOnlyDictionary<(Layer Part, int Frame, Skin? Skin), SpriteLibraryAssetWriter.SpriteRef> sprites)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);
        var list = new List<(Layer, string, List<int>)>();
        foreach (var layer in AtlasLayers(project))
        {
            var skins = layer.Skins.Skip(1).Prepend<Skin?>(null).ToList();
            var frames = Enumerable.Range(0, project.Frames.Count).Where(fi => skins.Any(s => sprites.ContainsKey((layer, fi, s)))).ToList();
            if (frames.Count == 0) continue;
            var name = CleanSpriteName(layer.Name);
            var unique = name;
            for (int n = 2; !used.Add(unique); n++) unique = $"{name} {n}";
            list.Add((layer, unique, frames));
        }
        return list;
    }

    /// <summary>
    /// Sprite Library 하나의 내용: 범주(<see cref="LibraryCategories"/>)마다 라벨 = 프레임의 칸 열쇠(<see cref="FrameKey"/>), 스프라이트 = <paramref name="preset"/>에 든 레이어는
    /// 그 프리셋 스킨의 스프라이트, 나머지 레이어(또는 기본 라이브러리 — <paramref name="preset"/> null)는 첫 스킨 스프라이트. 그 스킨이 그 프레임에 그린 것이 없으면 빈 항목
    /// (그 프레임에 아무것도 안 보임). 모든 라이브러리의 범주·라벨이 같아서 Sprite Library 에셋만 바꿔 끼우면 Sprite Resolver 키프레임을 그대로 쓴 채 스킨이 바뀐다.
    /// </summary>
    private static List<SpriteLibraryAssetWriter.Category> BuildLibrary(SpriteProject project, IReadOnlyList<(Layer Layer, string Name, List<int> Frames)> categories,
        SkinPreset? preset, IReadOnlyDictionary<(Layer Part, int Frame, Skin? Skin), SpriteLibraryAssetWriter.SpriteRef> sprites)
    {
        bool byTag = Sheet(project).Parts.Naming == SpriteNaming.ByTag;
        var dress = project.DressOf(preset);
        var result = new List<SpriteLibraryAssetWriter.Category>(categories.Count);
        foreach (var (layer, name, frames) in categories)
        {
            Skin? key = dress.TryGetValue(layer, out var skin) && !ReferenceEquals(skin, layer.Skins[0]) ? skin : null;
            var usedLabels = new HashSet<string>(StringComparer.Ordinal);
            var labels = frames.Select(fi => new SpriteLibraryAssetWriter.Label(
                Unique(usedLabels, FrameKey(project, fi, byTag)), sprites.GetValueOrDefault((layer, fi, key)))).ToList();
            result.Add(new SpriteLibraryAssetWriter.Category(name, labels));
        }
        return result;
    }

    /// <summary>
    /// 내보내기 진행의 전체 단위(<see cref="Write"/>가 잡는 단계): 합성할 프레임·레이어 셀마다 합성 몫 + 결과 이미지에 들어갈 만큼의 압축 몫.
    /// 잘라내기·여백으로 실제 시트 크기와는 다르다 — 남는 몫은 단계 끝에 채운다.
    /// </summary>
    public static long EstimateWork(SpriteProject project, ExportPlan plan)
    {
        long units = SheetWork(project, plan);
        foreach (var sp in plan.Sheets ?? [])
            if (sp.Entry < project.Export.Entries.Count && project.Export.Entries[sp.Entry].Sheet is { } sheet)
            {
                using var _ = UseSheet(sheet);
                units += SheetWork(project, sp.Plan);
            }
        return Math.Max(1, units);
    }

    private static long SheetWork(SpriteProject project, ExportPlan plan)
    {
        long px = (long)project.Width * project.Height, units = 0;
        if (plan.FramePaths.Count > 0)
        {
            bool single = project.Sprite.Mode == SpriteMode.Single;
            long scale = Sheet(project).Frames.Scale;
            foreach (var o in FrameOutputs(project, "sprite"))
                units += (single ? 1 : (long)(o.Frames?.Count ?? project.Frames.Count) * o.Variants.Count) * (CompositeUnits(project) + px * scale * scale);
        }
        if (plan.PartPaths.Count > 0)
        {
            long scale = Sheet(project).Parts.Scale;
            foreach (var (part, _, _) in PartCels(project))
            {
                var size = project.CelSize(part);
                long cel = (long)size.Width * size.Height;
                units += cel * CompositeWeight + cel * scale * scale;
            }
        }
        return units;
    }

    /// <summary>레이어 아틀라스 셀 하나(효과 포함)를 그리는 몫.</summary>
    private static long PartUnits(PixelImage cel) => (long)cel.Width * cel.Height * CompositeWeight;

    /// <summary>
    /// 켜진 것을 지금 경로 기준으로 내보낸다(<see cref="BeginExport"/> → <see cref="Write"/>). 기록이 바뀌면 프로젝트를 수정됨으로 둔다
    /// (다음 저장 때 <c>.chickxel</c>에 들어감). 옛 결과는 <see cref="ProjectExportResult.Stale"/>로 돌려준다(지우지 않음).
    /// </summary>
    public static ProjectExportResult Export(SpriteProject project) => Write(project, BeginExport(project));

    /// <summary>
    /// 내보내기 준비(UI 스레드): 지금 경로 기준 계획을 세우고 기록을 갱신한다(바뀌면 수정됨). 그다음 <see cref="Write"/>는 프로젝트를 읽기만 하므로
    /// 아무도 프로젝트를 고치지 않는 동안 작업 스레드에서 돌려도 된다.
    /// </summary>
    /// <param name="entry">목록의 그 시트 줄만 쓴다(null이면 프로젝트의 시트 — 목록 첫 줄).</param>
    public static ExportPlan BeginExport(SpriteProject project, int? entry = null)
    {
        var plan = Plan(project, RequirePath(project, null), sheets: entry is null, writeEntry: i => i == entry);
        if (!SameRecord(project.ExportedFiles, plan.Record)) project.IsDirty = true;
        project.ExportedFiles = plan.Record;
        return plan;
    }

    private static bool SameRecord(IReadOnlyList<string>? a, IReadOnlyList<string> b)
        => a is not null && a.Count == b.Count && a.Zip(b).All(p => string.Equals(p.First, p.Second, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 내보내기 목록을 고치는 <paramref name="change"/>(줄 빼기 등)를 하고, 그 때문에 다음 저장의 옛 결과 정리 대상이 된 파일을 돌려준다
    /// (기록에 있고 지금 있으며, 남은 줄 어디서도 만들지 않는 파일 + 딸린 <c>.meta</c>·사이드카). 앞뒤의 정리 대상을 견주므로 이미 뺀 다른 줄의 결과는 들지 않는다.
    /// 저장 전·기록 없음(예전 파일)·경로를 셀 수 없으면 빈 목록. 파일은 건드리지 않는다 — 지울지 남길지는 부르는 쪽이 정하고
    /// 어느 쪽이든 <see cref="ForgetOutputs"/>로 기록에서 지운다.
    /// </summary>
    public static IReadOnlyList<string> OutputsDroppedBy(SpriteProject project, Action change)
    {
        var before = PendingStale(project);
        change();
        var after = before is null ? null : PendingStale(project);
        if (after is null) return [];
        var old = new HashSet<string>(before!, StringComparer.OrdinalIgnoreCase);
        return after.Where(p => !old.Contains(p)).ToList();
    }

    /// <summary>지금 저장하면 옛 결과로 정리될 파일. 아무 줄도 쓰지 않는다고 보고 세므로 이름이 겹쳐도 예외가 없다(정리 대상은 있는 파일뿐이라 같다). 셀 수 없으면 null.</summary>
    private static IReadOnlyList<string>? PendingStale(SpriteProject project)
    {
        if (project.Path is not { } path || project.ExportedFiles is null) return null;
        try
        {
            return Plan(project, path, sheets: false, writeEntry: _ => false).Stale;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>
    /// 파일들을 기록(<see cref="SpriteProject.ExportedFiles"/>)에서 지운다: 다음 저장의 옛 결과 정리가 건드리지 않는다(남기기로 했거나 이미 휴지통으로 옮긴 파일).
    /// 기록이 바뀌면 수정됨(다음 저장 때 <c>.chickxel</c>에 들어감).
    /// </summary>
    public static void ForgetOutputs(SpriteProject project, IEnumerable<string> files)
    {
        if (project.ExportedFiles is not { } record) return;
        var drop = new HashSet<string>(files.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
        var kept = record.Where(f => !drop.Contains(Path.GetFullPath(f))).ToList();
        if (kept.Count == record.Count) return;
        project.ExportedFiles = kept;
        project.IsDirty = true;
    }

    private static ExportResult WriteDocument(string path, Document doc, SpriteProject project, bool writeMeta, WorkStage? stage)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using (var write = stage?.Sub((long)doc.Image.Width * doc.Image.Height))
            DocumentIO.Save(doc, path, writeMeta, Sheet(project).ImageFormat, Sheet(project).JpegQuality, write, IndexedPngPalette(project));
        return new ExportResult(path, writeMeta, Math.Max(1, doc.Slices.Count));
    }
}
