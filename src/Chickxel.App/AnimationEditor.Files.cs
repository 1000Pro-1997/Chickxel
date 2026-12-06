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
        // 할 일: (줄, 애니메이션 — 엔진은 −1), 진행은 그림 파일 = 프레임 수, 엔진 = 1
        var jobs = entries.SelectMany(e => e.IsEngine ? [(Entry: e, Action: -1)] : e.ActionIndices(scene).Select(i => (Entry: e, Action: i))).ToList();
        var lengths = jobs.Select(j => j.Action < 0 ? 1 : scene.ActiveAction == j.Action ? scene.Length : scene.WithAction(j.Action).Length).ToList();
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
                        done.AddRange(AnimEngineExport.Export(scene, folder, entry.Name, entry.Engine));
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
        var frames = ProgressDialog<AnimFrames>.Run(this, UiStrings.Anim_Export, UiStrings.Anim_ExportProgress, scene.Length,
            (progress, token) => AnimFileExport.Render(scene, scene.ActiveAction, progress.Report, token)!);
        if (frames is null || TopLevel.GetTopLevel(this) is not Window owner) return;
        var name = ExportBaseName() + (scene.Actions.Count > 1 ? " — " + ActionName(scene.Action) : "");
        var project = SpriteProject.FromFrames(frames.Images, [.. Enumerable.Repeat(frames.FrameMs, frames.Images.Count)], name);
        GalleryUploadDialog.Run(project, Math.Clamp(Frame, 0, frames.Images.Count - 1), owner);
    }

    /// <summary>애니메이션 파일을 연다(파일 목록·파일 > 열기 — 고친 것이 있으면 먼저 버릴지 묻는다). 열었으면 true.</summary>
    internal bool OpenPath(string path)
    {
        if (string.Equals(_path, path, StringComparison.OrdinalIgnoreCase) && !_dirty) return true;
        if (!ConfirmDiscard()) return false;
        try
        {
            ReplaceScene(AnimSceneFile.Load(path), path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or FormatException)
        {
            Ui.Error(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_OpenFailed, ex.Message));
            return false;
        }
    }
}
