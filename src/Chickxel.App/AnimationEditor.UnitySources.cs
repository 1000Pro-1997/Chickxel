using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App;

// Unity 내보내기의 원본 스프라이트: 원본 문서(.chickxel)가 Unity로 내보낸 스프라이트를 모으고, 모자라면 원본에 무엇을 할지 보여 주고(UnitySourceDialog) 그대로 한다.
internal sealed partial class AnimationEditor
{
    /// <summary>이번 작업 동안 '원본 파일에 내보내기'를 이미 물었는지(저장할 때마다 다시 묻지 않음 — 그 뒤 원본은 원본을 저장할 때 다시 내보내짐).</summary>
    private bool _sourceExportsAsked;

    /// <summary>원본 문서 하나에 할 일의 종류.</summary>
    internal enum SourceStep
    {
        /// <summary>이미 Unity로 내보내는 시트를 같은 파일로 다시 내보냄.</summary>
        Refresh,
        /// <summary>엔진이 없던 PNG 시트를 Unity로 바꿔 같은 파일 옆에 <c>.meta</c>를 씀(그림 파일은 그대로).</summary>
        Convert,
        /// <summary>레이어 아틀라스에 빠진 레이어·스킨을 모두 넣어 다시 내보냄.</summary>
        Widen,
        /// <summary>쓸 내보내기가 없어 Unity 레이어 아틀라스 줄을 새로 더함.</summary>
        Create,
    }

    /// <summary>원본 문서에 할 일 하나: 종류, 내보내기 목록 줄(프로젝트 시트 −1, 새 줄은 더한 뒤 정해짐), 그 시트, 결과 파일.</summary>
    internal sealed record SourceAction(SourceStep Step, int Entry, ExportSettings? Sheet, IReadOnlyList<string> Files);

    /// <summary>
    /// 원본 문서 하나의 계획: 경로·문서·열려 있는지, 이미 그대로 쓰는 파일, 할 일, 원본과 그림이 달라 원본에서 찾을 수 없는 오브젝트 이름(애니메이션 쪽 그림으로 감),
    /// 지금 원본에서 찾지 못한 오브젝트(할 일이 있으면 원본에 내보내고 찾음).
    /// </summary>
    internal sealed class SourceDoc(string path, SpriteProject project, bool open)
    {
        public string Path { get; } = path;
        public SpriteProject Project { get; } = project;
        public bool Open { get; } = open;
        public List<string> Reused { get; } = [];
        public List<SourceAction> Actions { get; } = [];
        public List<string> Changed { get; } = [];
        public List<AnimObject> Missing { get; } = [];
    }

    /// <summary>
    /// Unity 내보내기 전에 원본 문서(오브젝트를 넣어 온 <c>.chickxel</c> 파일)가 Unity로 내보낸 스프라이트를 모은다 — 애니메이션은 그림을 따로 모으지 않고 그것을 가리킴.
    /// 원본에서 찾지 못하는 그림이 있으면 원본마다 할 일(<see cref="PlanSource"/>)과 애니메이션 쪽 그림(<paramref name="name"/>.png)에 들어갈 오브젝트를 창에 보여 주고 고르게 한다:
    /// 원본에 내보내기 = 계획대로 내보내고 원본 파일에 저장(열려 있는 문서는 고친 것으로 두고 저장은 사용자가), 여기에 모으기 = 찾은 것만 쓰고 나머지는 애니메이션 쪽 아틀라스,
    /// 취소 = 내보내지 않음(false). 다른 Unity 프로젝트에 있는 스프라이트는 가리키지 않는다(그 프로젝트에서는 guid를 찾을 수 없음).
    /// </summary>
    private bool PrepareSourceSprites(AnimScene scene, string unityFolder, string name, Window owner, out AnimSourceSprites? sources)
    {
        sources = null;
        var linked = scene.Objects.Where(o => o.Frames.Count > 0 && !o.IsModel && o.SourceLayer is not null && o.Source is { } s
            && SpriteProject.IsProjectFile(s) && File.Exists(s)).ToList();
        if (linked.Count == 0) return true;
        var docs = new List<SourceDoc>();
        foreach (var path in linked.Select(o => o.Source!).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var open = _sourceProject(path, false);
            if ((open ?? _loadFile(this, path, false)?.Project) is { } project) docs.Add(new SourceDoc(path, project, open is not null));
        }
        double ppu = scene.PixelsPerUnit > 0 ? scene.PixelsPerUnit : SpriteSettings.DefaultPixelsPerUnit;
        var unityRoot = UnityProjectLocator.FindProjectRoot(unityFolder);
        AnimSourceSprites Collect() => AnimSourceSprites.Load(docs.SelectMany(d => UnityImages(d.Project, d.Path, unityRoot)), ppu);
        var found = Collect();
        sources = found;
        foreach (var d in docs)
            d.Missing.AddRange(linked.Where(o => string.Equals(o.Source, d.Path, StringComparison.OrdinalIgnoreCase) && !found.Covers([o])));
        if (docs.All(d => d.Missing.Count == 0) || _sourceExportsAsked) return true;

        foreach (var d in docs) PlanSource(d, unityFolder, unityRoot);
        // 원본에서 오지 않은 그림(직접 그린·3D·다른 파일에서 넣은 것)은 어느 쪽이든 애니메이션 쪽 그림으로
        var linkedSet = linked.ToHashSet();
        var own = scene.Objects.Where(o => o.Frames.Count > 0 && !linkedSet.Contains(o)).Select(o => o.Name).ToList();
        var atlasIfExport = own.Concat(docs.SelectMany(d => d.Changed)).ToList();
        var atlasIfGather = own.Concat(docs.SelectMany(d => d.Missing.Select(o => o.Name))).ToList();
        var dialog = new UnitySourceDialog(docs, name, atlasIfExport, atlasIfGather);
        switch (dialog.ShowDialog(owner))
        {
            case DialogResult.Cancel:
                return false;
            case DialogResult.No:
                _sourceExportsAsked = true;
                return true;
        }
        _sourceExportsAsked = true;
        try
        {
            foreach (var d in docs.Where(d => d.Actions.Count > 0))
            {
                RunSourceActions(d, unityFolder);
                if (d.Open) d.Project.IsDirty = true;
                else ProjectIO.Save(d.Project, d.Path, App.PathCipher);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Ui.Error(owner, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_FileExportFailed, ex.Message));
            return false;
        }
        sources = Collect();
        return true;
    }

    /// <summary>
    /// 문서가 Unity(<c>.meta</c>)로 내보내는 PNG 이미지 경로들(프로젝트 시트와 목록의 시트 줄 — 레이어 아틀라스와 프레임 시트, 아직 없는 파일도).
    /// <paramref name="unityRoot"/>(애니메이션을 내보낼 Unity 프로젝트)와 다른 프로젝트에 있는 이미지는 뺀다.
    /// </summary>
    private static IEnumerable<string> UnityImages(SpriteProject project, string path, string? unityRoot)
    {
        var paths = new List<string>();
        foreach (var sheet in project.Export.AllSheets)
        {
            if (sheet.Engine != ExportEngine.Unity || sheet.ImageFormat != ExportImageFormat.Png) continue;
            using var _ = ProjectExport.UseSheet(sheet);
            var (frames, parts) = ProjectExport.GetOutputPaths(project, path);
            paths.AddRange(parts.Concat(frames).Where(p => SameUnityProject(p, unityRoot)));
        }
        return paths;
    }

    private static bool SameUnityProject(string path, string? unityRoot)
        => string.Equals(UnityProjectLocator.FindProjectRoot(path), unityRoot, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 원본 문서 하나의 계획(<see cref="SourceDoc"/>을 채움). 원본에서 다 찾으면 그대로 쓰는 파일만. 아니면 새 파일을 만들지 않고 이미 있는 내보내기
    /// (같은 Unity 프로젝트의 PNG 시트 — 레이어 아틀라스는 늘, 프레임 시트는 문서가 그림 한 장(레이어 하나·스킨 하나)일 때만)를 쓴다: Unity 시트는 다시 내보내고,
    /// 엔진이 없던 시트는 Unity로 바꾼다(같은 파일에 <c>.meta</c> — Unity가 만든 <c>.meta</c>의 guid는 지킴). 찾지 못한 오브젝트의 레이어·스킨을 어느 시트도 내보내지 않으면
    /// 레이어 아틀라스에 모든 레이어·스킨을 넣고, 레이어 아틀라스가 없을 때만 새 줄을 더한다. 원본과 그림이 다른 오브젝트(원본을 고쳤거나 애니메이션에서 고침)는
    /// 원본을 내보내도 찾을 수 없어 <see cref="SourceDoc.Changed"/>로.
    /// </summary>
    private static void PlanSource(SourceDoc d, string unityFolder, string? unityRoot)
    {
        var project = d.Project;
        if (d.Missing.Count == 0)
        {
            d.Reused.AddRange(UnityImages(project, d.Path, unityRoot).Where(File.Exists));
            return;
        }
        var needed = new List<(Layer Layer, Skin? Skin)>();
        foreach (var o in d.Missing)
        {
            if (DocumentPicture(project, o) is { } at) needed.Add(at);
            else d.Changed.Add(o.Name);
        }
        if (needed.Count == 0) return;

        var export = project.Export;
        bool singleImage = project.Layers.Count(l => !project.HasChildren(l)) == 1 && project.Layers.All(l => l.Skins.Count <= 1);
        var usable = new List<(int Entry, ExportSettings Sheet, IReadOnlyList<string> Files)>();
        for (int i = -1; i < export.Entries.Count; i++)
        {
            var sheet = i < 0 ? export : export.Entries[i].Sheet;
            if (sheet is not { ImageFormat: ExportImageFormat.Png, Engine: ExportEngine.None or ExportEngine.Unity }
                || !(sheet.ExportParts || (sheet.ExportFrames && singleImage))) continue;
            using var _ = ProjectExport.UseSheet(sheet);
            var (frames, parts) = ProjectExport.GetOutputPaths(project, d.Path, assumePartContent: true);
            var files = parts.Concat(frames).ToList();
            if (files.Count > 0 && files.All(p => SameUnityProject(p, unityRoot))) usable.Add((i, sheet, files));
        }
        foreach (var (entry, sheet, files) in usable)
            d.Actions.Add(new SourceAction(sheet.Engine == ExportEngine.Unity ? SourceStep.Refresh : SourceStep.Convert, entry, sheet, files));

        bool Exports(ExportSettings sheet, Layer layer, Skin? skin)
        {
            if (!sheet.ExportParts) return singleImage;
            var o = sheet.Parts;
            if (o.ExcludedLayers.Contains(layer)) return false;
            return skin is null || (o.Skins == SkinSource.Current ? ReferenceEquals(layer.ActiveSkin, skin) : !o.ExcludedSkins.Contains(skin));
        }
        if (needed.All(n => usable.Any(u => Exports(u.Sheet, n.Layer, n.Skin)))) return;
        if (usable.FirstOrDefault(u => u.Sheet.ExportParts) is { Sheet: not null } atlas)
            d.Actions.Add(new SourceAction(SourceStep.Widen, atlas.Entry, atlas.Sheet, atlas.Files));
        else
            d.Actions.Add(new SourceAction(SourceStep.Create, -1, null, [Path.Combine(unityFolder, PartsEntryName(project, d.Path, unityFolder) + ".png")]));
    }

    /// <summary>
    /// 오브젝트 그림이 원본 문서의 어느 레이어·스킨 그림과 같은지(레이어 이름으로 찾고, 지금 문서에서 다시 가져온 그림과 프레임마다 견줌 — 투명 가장자리 뺌).
    /// 레이어가 없거나 그림이 다르면 null. 스킨이 하나뿐인 레이어는 스킨 null.
    /// </summary>
    private static (Layer Layer, Skin? Skin)? DocumentPicture(SpriteProject project, AnimObject o)
    {
        if (project.Layers.FirstOrDefault(l => l.Name == o.SourceLayer) is not { } layer) return null;
        var fresh = AnimProjectImport.LayerImage(project, layer);
        var candidates = fresh.Skins.Count > 0
            ? fresh.Skins.Select(s => (Skin: layer.Skins.FirstOrDefault(k => k.Name == s.Name), Frames: s.Frames))
            : [(Skin: (Skin?)null, Frames: (IReadOnlyList<PixelImage>)fresh.Frames)];
        foreach (var (skin, frames) in candidates)
        {
            var trimmed = frames.Select(Trim).OfType<PixelImage>().ToList();
            if (o.Frames.Select(Trim).OfType<PixelImage>().All(f => trimmed.Any(t => t.ContentEquals(f)))) return (layer, skin);
        }
        return null;

        static PixelImage? Trim(PixelImage image)
        {
            var bounds = image.GetOpaqueBounds();
            return bounds.IsEmpty ? null : bounds == image.Bounds ? image : image.Crop(bounds);
        }
    }

    /// <summary>계획대로 원본 문서의 내보내기를 바꾸고(Unity로 바꾸기·레이어·스킨 넣기·새 줄) 바꾼 시트를 내보낸다.</summary>
    private static void RunSourceActions(SourceDoc d, string unityFolder)
    {
        var project = d.Project;
        var write = new List<int>();
        foreach (var a in d.Actions)
        {
            int entry = a.Entry;
            switch (a.Step)
            {
                case SourceStep.Convert:
                    a.Sheet!.Engine = ExportEngine.Unity;
                    a.Sheet.WritePrefab = false;
                    a.Sheet.WriteAnimations = false;
                    break;
                case SourceStep.Widen:
                    var parts = a.Sheet!.Parts;
                    parts.Skins = SkinSource.Selected;
                    parts.ExcludedSkins = [];
                    parts.ExcludedLayers = [];
                    break;
                case SourceStep.Create:
                    entry = AddUnityPartsEntry(project, d.Path, unityFolder);
                    break;
            }
            if (a.Step != SourceStep.Refresh) project.IsDirty = true;
            if (!write.Contains(entry)) write.Add(entry);
        }
        foreach (var entry in write)
            ProjectExport.Write(project, ProjectExport.BeginExport(project, entry < 0 ? null : entry));
    }

    /// <summary>새 Unity 레이어 아틀라스 줄의 이름: <c>{문서 이름}_parts</c>, 다른 줄이 쓰는 파일과 겹치면 뒤에 숫자.</summary>
    private static string PartsEntryName(SpriteProject project, string path, string folder)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in project.Export.AllSheets)
        {
            using var _ = ProjectExport.UseSheet(s);
            var (framePaths, partPaths) = ProjectExport.GetOutputPaths(project, path, assumePartContent: true);
            foreach (var p in framePaths.Concat(partPaths)) used.Add(Path.GetFullPath(p));
        }
        var stem = FileNames.Stem(path) + "_parts";
        var name = stem;
        for (int n = 2; used.Contains(Path.GetFullPath(Path.Combine(folder, name + ".png"))); n++) name = $"{stem}{n}";
        return name;
    }

    /// <summary>
    /// 문서에 Unity 레이어 아틀라스 줄을 목록 끝에 더하고 그 번호를 돌려준다 — 레이어 아틀라스만, Unity <c>.meta</c>, 모든 스킨·레이어(스킨이 둘 이상인 레이어가 있으면 Sprite Library도),
    /// 위치 = <paramref name="folder"/>(문서 폴더 기준 상대 경로), 이름 = <see cref="PartsEntryName"/>, 저장할 때도 다시 만듦.
    /// </summary>
    private static int AddUnityPartsEntry(SpriteProject project, string path, string folder)
    {
        var export = project.Export;
        var name = PartsEntryName(project, path, folder);
        var sheet = export.CloneSheet();
        sheet.ExportOnSave = true;
        sheet.Folder = Path.GetRelativePath(Path.GetDirectoryName(Path.GetFullPath(path))!, folder);
        sheet.FileName = name;
        sheet.PartsFileName = name;
        sheet.ExportFrames = false;
        sheet.ExportParts = true;
        sheet.ImageFormat = ExportImageFormat.Png;
        sheet.Engine = ExportEngine.Unity;
        sheet.WritePrefab = false;
        sheet.WriteAnimations = false;
        sheet.WriteSpriteLibrary = project.Layers.Any(l => l.Skins.Count > 1);
        sheet.TintBase = false;
        sheet.PartsOverride = null;
        var parts = sheet.Common;
        parts.Scale = 1;
        parts.Skins = SkinSource.Selected;
        parts.ExcludedSkins = [];
        parts.ExcludedLayers = [];
        parts.SplitSkins = false;
        parts.SplitParts = false;
        parts.SplitTags = false;
        export.Entries.Add(ExportEntry.ForSheet(sheet));
        project.IsDirty = true;
        return export.Entries.Count - 1;
    }
}
