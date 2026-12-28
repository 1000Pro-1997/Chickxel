using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 애니메이션 파일 내보내기(GIF·APNG·프레임마다 PNG·MP4 — 애니메이션마다 하나), 갤러리에 올리기, 파일 목록에서 .chickxel-anim 열기.
internal sealed partial class AnimationEditor
{
    /// <summary>
    /// 내보낼 파일 이름 앞부분: 저장한 애니메이션 파일 이름(저장 전이면 <see cref="DefaultName"/>). 파일 목록이 <c>{이름}@{애니메이션}.gif</c>를 그 파일 아래에 묶는다.
    /// </summary>
    internal string ExportBaseName() => ExportBaseName(_path);

    private string ExportBaseName(string? path)
    {
        var raw = path is null ? DefaultName() : Chickxel.Core.IO.FileNames.Stem(path);
        var name = string.Concat(raw.Split(Path.GetInvalidFileNameChars())).Trim();
        return name.Length == 0 ? UiStrings.Anim_Title : name;
    }

    /// <summary>
    /// 저장 전 애니메이션의 기본 이름(저장 창의 제안 이름, 내보내기 이름): 오브젝트를 넣어 온 원본 문서 이름(계층 차례로 처음 것 — 그 캐릭터·물건의 이름),
    /// 원본이 없으면 맨 위 오브젝트 이름. 맨 위 오브젝트는 넣어 온 레이어 묶음이라 "레이어 1" 같은 이름이 흔해 원본 문서 이름을 먼저 쓴다.
    /// </summary>
    private string DefaultName()
    {
        if (_tabs[_activeTab].ImportedName is { } imported) return imported;
        var tree = _scene.Tree();
        if (tree.Select(t => t.Object.Source).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) is { } source)
            return Chickxel.Core.IO.FileNames.Stem(source);
        return tree.Count > 0 ? tree[0].Object.Name.Normalize() : "animation";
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
            if (!PrepareSourceSprites(scene, unity.ResolveFolder(dir), unity.Name, owner, out sources)) return null;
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
                        done.AddRange(AnimEngineExport.Export(scene, folder, entry.Name, entry.Engine, entry.Engine == AnimEngine.Unity ? sources : null, entry.VfxMode));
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
                // GIF 등은 있던 파일을 열어 덮어써 옛 NFD 이름(macOS)이 남을 수 있어 NFC로 바꿈
                Chickxel.Core.IO.FileNames.FixStored(done);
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

    /// <summary>
    /// 갤러리에 올리기(메인 창 갤러리 단추 — 애니메이션 탭을 보고 있을 때): 고른 애니메이션을 부드럽게(키 사이를 이어 그려 초당 50장 —
    /// <see cref="AnimFileExport.SmoothSteps"/>, 갤러리 프레임 한도를 넘으면 초당 장 수를 낮춤) 그린 프레임으로 문서를 만들어 올리기 창을 연다
    /// (처음 줄은 모든 프레임 GIF, 편집용 파일 공유는 이 장면의 <c>.chickxel-anim</c>).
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
        int steps = AnimFileExport.SmoothSteps(scene, scene.ActiveAction, Chickxel.Core.Community.CommunityRules.MaxArtFrames);
        var frames = ProgressDialog<AnimFrames>.Run(this, UiStrings.Anim_Export, UiStrings.Anim_ExportProgress, scene.Length * steps,
            (progress, token) => AnimFileExport.Render(scene, scene.ActiveAction, progress.Report, token, steps)!);
        if (frames is null || TopLevel.GetTopLevel(this) is not Window owner) return;
        var name = ExportBaseName() + (scene.Actions.Count > 1 ? " — " + ActionName(scene.Action) : "");
        var project = SpriteProject.FromFrames(frames.Images, [.. Enumerable.Repeat(frames.FrameMs, frames.Images.Count)], name);
        GalleryUploadDialog.Run(project, Math.Clamp(Frame * steps, 0, frames.Images.Count - 1), owner, animation: scene);
    }

    /// <summary>
    /// 애니메이션 파일을 탭으로 연다(파일 목록·파일 > 열기·최근 사용 — 이미 열려 있으면 그 탭으로). 열었으면 true이고 최근 사용 목록에 올린다.
    /// </summary>
    internal bool OpenPath(string path)
    {
        if (TabOf(path) is { } open)
        {
            SwitchTab(open);
            MarkRecent(path);
            return true;
        }
        try
        {
            OpenScene(AnimSceneFile.Load(path), path);
            MarkRecent(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or FormatException)
        {
            Ui.Error(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_OpenFailed, ex.Message));
            return false;
        }
    }
}
