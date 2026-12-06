using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 애니메이션 파일 내보내기(GIF·APNG·프레임마다 PNG·MP4 — 애니메이션마다 하나), 갤러리에 올리기, 파일 목록에서 .chickxel-anim 열기.
internal sealed partial class AnimationEditor
{
    /// <summary>
    /// 내보낼 파일 이름 앞부분: 저장한 애니메이션 파일 이름(없으면 맨 위 오브젝트 이름). 파일 목록이 <c>{이름}@{애니메이션}.gif</c>를 그 파일 아래에 묶는다.
    /// </summary>
    internal string ExportBaseName()
    {
        var raw = _path is null ? _scene.Tree()[0].Object.Name : Path.GetFileNameWithoutExtension(_path);
        var name = string.Concat(raw.Split(Path.GetInvalidFileNameChars())).Trim();
        return name.Length == 0 ? UiStrings.Anim_Title : name;
    }

    /// <summary>내보내기 목록의 위치 기준 폴더: 애니메이션 파일 폴더(저장 전이면 마지막 폴더나 그림 폴더).</summary>
    internal string ExportDir => _path is { } p ? Path.GetDirectoryName(Path.GetFullPath(p))! : _folder() ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

    /// <summary>내보내기(Ctrl+E): 그리기와 같은 모양의 내보내기 창(<see cref="AnimationExportDialog"/> — 목록은 애니메이션 파일에 담김).</summary>
    private void ExportFiles()
    {
        if (_scene.Objects.Count == 0)
        {
            Ui.Info(this, UiStrings.Anim_ExportEmpty, UiStrings.Anim_Title);
            return;
        }
        new AnimationExportDialog(this).ShowDialog(this);
    }

    /// <summary>내보낸 결과: 쓴 파일(프레임마다 PNG는 폴더, Unity는 .meta까지), 그릴 것이 없거나 너무 커서 건너뛴 애니메이션 이름.</summary>
    internal sealed record AnimExportResult(List<string> Written, List<string> Skipped);

    /// <summary>
    /// 내보내기 목록 줄들을 쓴다(진행 창, 있는 파일은 덮어씀 — 그리기의 내보내기 목록과 같음). 그림 파일은 애니메이션마다 그려 쓰고(되풀이는 그 애니메이션의
    /// '게임 엔진에서 되풀이' 설정), 엔진은 모든 애니메이션을 한 번에. 취소했거나 쓰지 못했으면(알림을 <paramref name="owner"/>에 띄움) null.
    /// </summary>
    internal AnimExportResult? RunExport(IReadOnlyList<AnimExportEntry> entries, Window owner)
    {
        var scene = _scene.Clone();
        var dir = ExportDir;
        string? ffmpeg = null;
        if (entries.Any(e => e.Kind == AnimExportKind.Mp4) && (ffmpeg = FfmpegTool.Locate(App.Settings)) is null)
        {
            Ui.Error(owner, UiStrings.Anim_FormatMp4Info);
            return null;
        }
        // Unity: 그림은 원본 문서가 내보낸 스프라이트를 가져다 씀(없거나 오래됐으면 원본에 내보내기를 더할지 묻고 내보냄)
        AnimSourceSprites? sources = null;
        if (entries.FirstOrDefault(e => e.Kind == AnimExportKind.Unity) is { } unity)
        {
            if (!PrepareSourceSprites(scene, unity.ResolveFolder(dir), owner, out sources)) return null;
        }
        // 할 일: (줄, 애니메이션 — 엔진은 −1), 진행은 그림 파일 = 프레임 수, 엔진 = 1
        var jobs = entries.SelectMany(e => e.IsEngine ? [(Entry: e, Action: -1)] : e.ActionIndices(scene).Select(i => (Entry: e, Action: i))).ToList();
        var lengths = jobs.Select(j => j.Action < 0 ? 1 : AnimFileExport.FrameCount(scene, j.Action)).ToList();
        var background = scene.Background.A > 0 ? new Color32(scene.Background.R, scene.Background.G, scene.Background.B) : new Color32(255, 255, 255);
        var skipped = new List<string>();
        List<string>? written;
        try
        {
            written = ProgressDialog<List<string>>.Run(owner, UiStrings.Anim_FileExportTitle, UiStrings.Anim_ExportProgress, Math.Max(1, lengths.Sum()), (progress, token) =>
            {
                var done = new List<string>();
                int before = 0;
                for (int k = 0; k < jobs.Count; k++)
                {
                    var (entry, action) = jobs[k];
                    var folder = entry.ResolveFolder(dir);
                    int offset = before;
                    before += lengths[k];
                    if (action < 0)
                    {
                        done.AddRange(AnimEngineExport.Export(scene, folder, entry.Name, entry.Engine, entry.Engine == AnimEngine.Unity ? sources : null));
                        progress.Report(before);
                        continue;
                    }
                    var frames = AnimFileExport.Render(scene, action, n => progress.Report(offset + n), token);
                    if (frames is null)
                    {
                        skipped.Add(ActionName(scene.Actions[action]));
                        continue;
                    }
                    var path = AnimFileExport.OutputPath(scene, action, folder, entry.Name, entry.FileFormat);
                    Directory.CreateDirectory(folder);
                    if (entry.Kind == AnimExportKind.Mp4) FfmpegTool.WriteMp4(ffmpeg!, frames.Images, frames.FrameMs, path, background, token);
                    else AnimFileExport.Write(frames, entry.FileFormat, path, scene.Actions[action].Loop);
                    done.Add(path);
                }
                return done;
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(owner, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_FileExportFailed, ex.Message));
            return null;
        }
        return written is null ? null : new AnimExportResult(written, skipped);
    }

    /// <summary>이번 작업 동안 '원본 파일에 내보내기 추가'를 이미 물었는지(저장할 때마다 다시 묻지 않음 — 그 뒤 원본은 원본을 저장할 때 다시 내보내짐).</summary>
    private bool _sourceExportsAsked;

    /// <summary>
    /// Unity 내보내기 전에 원본 문서(오브젝트를 넣어 온 <c>.chickxel</c> 파일)가 Unity로 내보낸 레이어 스프라이트를 모은다 — 애니메이션은 그림을 따로 모으지 않고 그것을 가리킴.
    /// 원본이 내보낸 스프라이트로 모든 프레임을 찾지 못하면(내보내기가 없거나 원본을 고친 뒤 다시 내보내지 않음) 원본 파일들에 Unity 레이어 내보내기를 더할지(있으면 다시 내보낼지) 묻는다:
    /// 예 = 원본마다 Unity 레이어 아틀라스 줄(모든 스킨, 스킨이 있으면 Sprite Library도 — 위치는 이 Unity 내보내기 폴더, 저장할 때도 다시 만듦)을 더하거나 있는 줄로 내보내고
    /// 원본 파일에 저장(열려 있는 문서는 고친 것으로 두고 저장은 사용자가), 아니요 = 찾은 것만 쓰고 나머지는 애니메이션 쪽 아틀라스, 취소 = 내보내지 않음(false).
    /// </summary>
    private bool PrepareSourceSprites(AnimScene scene, string unityFolder, Window owner, out AnimSourceSprites? sources)
    {
        sources = null;
        var linked = scene.Objects.Where(o => o.Frames.Count > 0 && !o.IsModel && o.SourceLayer is not null && o.Source is { } s
            && SpriteProject.IsProjectFile(s) && File.Exists(s)).ToList();
        if (linked.Count == 0) return true;
        var docs = new List<(string Path, SpriteProject Project, bool Open)>();
        foreach (var path in linked.Select(o => o.Source!).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var open = _sourceProject(path, false);
            if ((open ?? _loadFile(this, path, false)?.Project) is { } project) docs.Add((path, project, open is not null));
        }
        double ppu = scene.PixelsPerUnit > 0 ? scene.PixelsPerUnit : SpriteSettings.DefaultPixelsPerUnit;
        AnimSourceSprites Collect() => AnimSourceSprites.Load(docs.SelectMany(d => UnityPartImages(d.Project, d.Path)), ppu);
        var found = Collect();
        sources = found;
        var missing = docs.Where(d => !found.Covers(linked.Where(o => string.Equals(o.Source, d.Path, StringComparison.OrdinalIgnoreCase)))).ToList();
        if (missing.Count == 0 || _sourceExportsAsked) return true;
        var names = string.Join(", ", missing.Select(d => Path.GetFileName(d.Path)));
        switch (Ui.Ask(owner, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_UnitySourceAsk, names), UiStrings.Anim_FormatUnity, MessageButtons.YesNoCancel, MessageIcon.Question))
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
            foreach (var (path, project, open) in missing)
            {
                int entry = EnsureUnityPartsEntry(project, path, unityFolder);
                var plan = Chickxel.Core.IO.ProjectExport.BeginExport(project, entry < 0 ? null : entry);
                Chickxel.Core.IO.ProjectExport.Write(project, plan);
                if (open) project.IsDirty = true;
                else Chickxel.Core.IO.ProjectIO.Save(project, path, App.PathCipher);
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

    /// <summary>문서가 Unity(<c>.meta</c>)로 내보내는 레이어 아틀라스 이미지 경로들(프로젝트 시트와 목록의 시트 줄 — 아직 없는 파일도).</summary>
    private static IEnumerable<string> UnityPartImages(SpriteProject project, string path)
    {
        var paths = new List<string>();
        foreach (var sheet in project.Export.AllSheets)
        {
            if (sheet.Engine != ExportEngine.Unity || !sheet.ExportParts) continue;
            using var _ = Chickxel.Core.IO.ProjectExport.UseSheet(sheet);
            paths.AddRange(Chickxel.Core.IO.ProjectExport.GetOutputPaths(project, path).Parts);
        }
        return paths;
    }

    /// <summary>
    /// 문서의 Unity 레이어 아틀라스 줄: 이미 있으면 그 줄(프로젝트 시트면 −1, 목록 줄이면 번호), 없으면 새 줄을 목록 끝에 더한다 — 레이어 아틀라스만, Unity <c>.meta</c>,
    /// 모든 스킨·레이어(스킨이 둘 이상인 레이어가 있으면 Sprite Library도), 위치 = <paramref name="folder"/>(문서 폴더 기준 상대 경로), 이름 = 문서 이름, 저장할 때도 다시 만듦.
    /// </summary>
    private static int EnsureUnityPartsEntry(SpriteProject project, string path, string folder)
    {
        var export = project.Export;
        if (export.Engine == ExportEngine.Unity && export.ExportParts) return -1;
        for (int i = 0; i < export.Entries.Count; i++)
            if (export.Entries[i].Sheet is { Engine: ExportEngine.Unity, ExportParts: true }) return i;
        var sheet = export.CloneSheet();
        var docDir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var name = Path.GetFileNameWithoutExtension(path);
        sheet.ExportOnSave = true;
        sheet.Folder = Path.GetRelativePath(docDir, folder);
        sheet.FileName = name;
        sheet.PartsFileName = name;
        sheet.ExportFrames = false;
        sheet.ExportParts = true;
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

    /// <summary>
    /// 갤러리에 올리기(메인 창 갤러리 단추 — 애니메이션 탭을 보고 있을 때): 고른 애니메이션을 그린 프레임으로 문서를 만들어 올리기 창을 연다
    /// (GIF·PNG 고르기, 프레임 범위는 문서와 같음).
    /// </summary>
    internal void UploadToGallery()
    {
        if (_scene.Objects.Count == 0)
        {
            Ui.Info(this, UiStrings.Anim_ExportEmpty, UiStrings.Anim_Title);
            return;
        }
        var scene = _scene.Clone();
        if (AnimFileExport.Area(scene, scene.ActiveAction, out bool tooLarge) is null || tooLarge)
        {
            Ui.Info(this, tooLarge ? string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_ExportTooLarge, PixelImage.MaxSize) : UiStrings.Anim_ExportEmpty, UiStrings.Anim_Title);
            return;
        }
        var frames = ProgressDialog<AnimFrames>.Run(this, UiStrings.Anim_Export, UiStrings.Anim_ExportProgress, AnimFileExport.FrameCount(scene, scene.ActiveAction),
            (progress, token) => AnimFileExport.Render(scene, scene.ActiveAction, progress.Report, token)!);
        if (frames is null || TopLevel.GetTopLevel(this) is not Window owner) return;
        var name = ExportBaseName() + (scene.Actions.Count > 1 ? " — " + ActionName(scene.Action) : "");
        var project = SpriteProject.FromFrames(frames.Images, [.. Enumerable.Repeat(frames.FrameMs, frames.Images.Count)], name);
        GalleryUploadDialog.Run(project, Math.Clamp(Frame, 0, frames.Images.Count - 1), owner);
    }

    /// <summary>애니메이션 파일을 탭으로 연다(파일 목록·파일 > 열기 — 이미 열려 있으면 그 탭으로). 열었으면 true.</summary>
    internal bool OpenPath(string path)
    {
        if (TabOf(path) is { } open)
        {
            SwitchTab(open);
            return true;
        }
        try
        {
            OpenScene(AnimSceneFile.Load(path), path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or FormatException)
        {
            Ui.Error(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_OpenFailed, ex.Message));
            return false;
        }
    }
}
