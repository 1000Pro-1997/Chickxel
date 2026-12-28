namespace Chickxel.Core.Animation;

/// <summary>애니메이션 내보내기 목록 한 줄의 형식: 그림 파일(애니메이션마다 하나) 또는 게임 엔진(모든 애니메이션을 한 번에).</summary>
public enum AnimExportKind { Gif, Apng, FramePngs, Mp4, Unity, Godot }

/// <summary>
/// 애니메이션 파일의 내보내기 목록 한 줄(그리기 문서의 내보내기 목록처럼 파일에 담김): 형식, 이름(파일 이름 앞부분), 위치(애니메이션 파일 폴더 기준 —
/// null이면 그 폴더, 상대 경로나 절대 경로), 내보낼 애니메이션(이름 — null이면 모두, 엔진은 늘 모두), 저장할 때 같이 만들지, 엔진이면 VFX를 옮기는 방식.
/// </summary>
public sealed class AnimExportEntry
{
    public AnimExportKind Kind { get; set; }
    public string Name { get; set; } = "";
    public string? Folder { get; set; }
    /// <summary>내보낼 애니메이션 이름들(null = 모두 — 나중에 더한 애니메이션도). 그림 파일 형식에서만 씀.</summary>
    public List<string>? Actions { get; set; }
    public bool OnSave { get; set; }
    /// <summary>엔진 내보내기에서 VFX를 옮기는 방식(기본 치킥셀 런타임 — 엔진 안에서 치킥셀과 같게 돌림, 값이 없는 예전 파일도). 그림 파일 형식에서는 쓰지 않음.</summary>
    public AnimVfxMode VfxMode { get; set; } = AnimVfxMode.Runtime;

    public bool IsEngine => Kind is AnimExportKind.Unity or AnimExportKind.Godot;

    public AnimEngine Engine => Kind == AnimExportKind.Godot ? AnimEngine.Godot : AnimEngine.Unity;

    /// <summary>그림 파일 형식(엔진이면 쓰지 않음).</summary>
    public AnimFileFormat FileFormat => Kind switch
    {
        AnimExportKind.Apng => AnimFileFormat.Apng,
        AnimExportKind.FramePngs => AnimFileFormat.FramePngs,
        AnimExportKind.Mp4 => AnimFileFormat.Mp4,
        _ => AnimFileFormat.Gif,
    };

    public AnimExportEntry Clone() => new() { Kind = Kind, Name = Name, Folder = Folder, Actions = Actions is null ? null : [.. Actions], OnSave = OnSave, VfxMode = VfxMode };

    /// <summary>쓸 폴더(<paramref name="baseDir"/> = 애니메이션 파일 폴더).</summary>
    public string ResolveFolder(string baseDir)
        => string.IsNullOrWhiteSpace(Folder) ? baseDir : Path.GetFullPath(Path.Combine(baseDir, Folder));

    /// <summary>폴더를 넣는다: <paramref name="baseDir"/>이면 null, 그 아래면 상대 경로, 다른 드라이브면 절대 경로.</summary>
    public void SetFolder(string folder, string baseDir)
    {
        var relative = Path.GetRelativePath(baseDir, folder);
        Folder = relative == "." ? null : Path.IsPathRooted(relative) ? folder : relative;
    }

    /// <summary>내보낼 애니메이션 번호(이름이 없어진 것은 빼고, 엔진이나 null이면 모두).</summary>
    public IReadOnlyList<int> ActionIndices(AnimScene scene)
    {
        if (IsEngine || Actions is null) return [.. Enumerable.Range(0, scene.Actions.Count)];
        return [.. Enumerable.Range(0, scene.Actions.Count).Where(i => Actions.Contains(scene.Actions[i].Name))];
    }

    /// <summary>이 줄이 만들 파일(프레임마다 PNG는 폴더) 경로 — 엔진은 <see cref="AnimEngineExport.OutputPaths"/>(Unity .meta까지).</summary>
    public IReadOnlyList<string> OutputPaths(AnimScene scene, string baseDir)
    {
        var folder = ResolveFolder(baseDir);
        if (IsEngine) return AnimEngineExport.OutputPaths(scene, folder, Name, Engine, VfxMode);
        return [.. ActionIndices(scene).Select(i => AnimFileExport.OutputPath(scene, i, folder, Name, FileFormat))];
    }

    /// <summary>형식의 확장자(프레임마다 PNG·엔진은 없음).</summary>
    public static string Extension(AnimExportKind kind) => kind switch
    {
        AnimExportKind.Gif => ".gif",
        AnimExportKind.Apng => ".png",
        AnimExportKind.Mp4 => ".mp4",
        _ => "",
    };
}
