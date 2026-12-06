using System.Globalization;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App;

// 애니메이션 파일 내보내기(GIF·APNG·프레임마다 PNG·MP4 — 애니메이션마다 하나), 갤러리에 올리기, 파일 목록에서 .chickxel-anim 열기.
internal sealed partial class AnimationEditor
{
    /// <summary>마지막으로 고른 내보내기 형식(이 창이 열려 있는 동안).</summary>
    private AnimFileFormat _fileFormat = AnimFileFormat.Gif;
    /// <summary>마지막으로 고른 게임 엔진(그림 파일을 골랐으면 null).</summary>
    private AnimEngine? _fileEngine;

    /// <summary>
    /// 내보낼 파일 이름 앞부분: 저장한 애니메이션 파일 이름(없으면 맨 위 오브젝트 이름). 파일 목록이 <c>{이름}@{애니메이션}.gif</c>를 그 파일 아래에 묶는다.
    /// </summary>
    private string ExportBaseName()
    {
        var raw = _path is null ? _scene.Tree()[0].Object.Name : Path.GetFileNameWithoutExtension(_path);
        var name = string.Concat(raw.Split(Path.GetInvalidFileNameChars())).Trim();
        return name.Length == 0 ? UiStrings.Anim_Title : name;
    }

    /// <summary>
    /// 내보내기(Ctrl+E): 창에서 애니메이션·형식(그림 파일·Unity·Godot)·폴더(기본은 애니메이션 파일 옆)·이름을 고르고, 있는 파일은 덮어쓸지 묻고,
    /// 그림 파일은 애니메이션마다 그려 쓴다(되풀이는 그 애니메이션의 '게임 엔진에서 되풀이' 설정). 게임 엔진은 <see cref="ExportEngine"/>.
    /// </summary>
    private void ExportFiles()
    {
        if (_scene.Objects.Count == 0)
        {
            Ui.Info(this, UiStrings.Anim_ExportEmpty, UiStrings.Anim_Title);
            return;
        }
        var folder = _path is { } p ? Path.GetDirectoryName(Path.GetFullPath(p))! : _folder() ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var ffmpeg = FfmpegTool.Locate(App.Settings);
        var dialog = new AnimationFileExportDialog(_scene, folder, ExportBaseName(), ffmpeg is not null, _fileFormat, _fileEngine);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        var choice = dialog.Choice;
        _fileFormat = choice.Format;
        _fileEngine = choice.Engine;
        if (choice.Engine is { } engine)
        {
            ExportEngine(engine, choice.Folder, choice.BaseName);
            return;
        }
        var scene = _scene.Clone();
        var targets = choice.Actions.Select(i => (Action: i, Path: AnimFileExport.OutputPath(scene, i, choice.Folder, choice.BaseName, choice.Format))).ToList();
        var existing = targets.Where(t => File.Exists(t.Path) || Directory.Exists(t.Path)).Select(t => Path.GetFileName(t.Path)).ToList();
        if (existing.Count > 0 && Ui.Ask(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_FileExportOverwrite, string.Join("\n", existing)),
                UiStrings.Anim_FileExportTitle, MessageButtons.OKCancel, MessageIcon.Warning) != DialogResult.OK)
            return;

        var lengths = targets.Select(t => scene.ActiveAction == t.Action ? scene.Length : scene.WithAction(t.Action).Length).ToList();
        var background = scene.Background.A > 0 ? new Color32(scene.Background.R, scene.Background.G, scene.Background.B) : new Color32(255, 255, 255);
        var skipped = new List<string>();
        List<string>? written;
        try
        {
            written = ProgressDialog<List<string>>.Run(this, UiStrings.Anim_FileExportTitle, UiStrings.Anim_ExportProgress, lengths.Sum(), (progress, token) =>
            {
                var done = new List<string>();
                int before = 0;
                for (int k = 0; k < targets.Count; k++)
                {
                    var (action, path) = targets[k];
                    int offset = before;
                    var frames = AnimFileExport.Render(scene, action, n => progress.Report(offset + n), token);
                    before += lengths[k];
                    if (frames is null)
                    {
                        skipped.Add(ActionName(scene.Actions[action]));
                        continue;
                    }
                    Directory.CreateDirectory(choice.Folder);
                    if (choice.Format == AnimFileFormat.Mp4) FfmpegTool.WriteMp4(ffmpeg!, frames.Images, frames.FrameMs, path, background, token);
                    else AnimFileExport.Write(frames, choice.Format, path, scene.Actions[action].Loop);
                    done.Add(path);
                }
                return done;
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Ui.Error(this, string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_FileExportFailed, ex.Message));
            return;
        }
        if (written is null) return;
        var message = string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_EngineDone, choice.Folder, string.Join("\n", written.Select(Path.GetFileName)));
        if (skipped.Count > 0) message += "\n\n" + string.Format(CultureInfo.CurrentCulture, UiStrings.Anim_FileExportSkipped, string.Join(", ", skipped));
        Ui.Info(this, message, UiStrings.Anim_FileExportTitle);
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
