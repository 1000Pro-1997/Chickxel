using Chickxel.App.Localization;
using Chickxel.Core.IO;

namespace Chickxel.App;

// Aseprite 파일(.ase·.aseprite) 열기: 한 장으로 펴지 않고 레이어 나무·프레임·링크 셀·태그·블렌드 모드·팔레트·슬라이스(영역)를 보존한 새 문서로(Chickxel.Core.IO.AsepriteImport).
// 원본은 건드리지 않는다: 새 문서에는 아직 .chickxel이 없어 저장하면 위치를 묻는다(다른 그림·영상을 열었을 때와 같음 — 제안 이름은 원본 파일 이름).
public sealed partial class MainForm
{
    /// <summary>이보다 큰 파일은 진행 창을 띄우고 다른 스레드에서 읽는다(바이트).</summary>
    private const long AsepriteBackgroundBytes = 512 * 1024;

    /// <summary>
    /// Aseprite 파일을 읽어 새 탭의 새 문서로 연다. 그대로 옮기지 못한 것(셀 z-index·참조 레이어 등)은 한 번 알린다
    /// (<paramref name="interactive"/>가 false면 — AI 도구 — <paramref name="message"/>에 이어 붙임). 취소·실패하면 false.
    /// </summary>
    private bool OpenAsepriteFile(string full, bool interactive, out string message)
    {
        var name = Path.GetFileName(full);
        AsepriteImportResult? result;
        try
        {
            result = interactive && new FileInfo(full).Length > AsepriteBackgroundBytes
                ? ProgressDialog<AsepriteImportResult>.Run(this, MainStrings.Open_DecodingTitle, MainStrings.FormatOpen_Decoding(name: name), 0,
                    (_, _) => AsepriteImport.Load(full))
                : AsepriteImport.Load(full);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            message = MainStrings.FormatMessage_358(full: full, message: ex.Message);
            if (interactive) Ui.Error(this, message);
            return false;
        }
        if (result is null)
        {
            message = "";
            return false;
        }
        var project = result.Project;
        project.TempTitle = Path.GetFileNameWithoutExtension(full);
        OpenInNewTab(new OpenDocument(project, full));
        project.IsDirty = true;
        AppSettings.PushRecent(_settings.RecentFiles, full);
        _browser.SelectFile(full);
        message = UiStrings.FormatAseprite_Opened(name: name, layers: project.Layers.Count, frames: project.Frames.Count, tags: project.Tags.Count,
            width: project.Width, height: project.Height);
        ShowMessage(message);
        if (result.Warnings.Count > 0)
        {
            var notes = UiStrings.FormatAseprite_Warnings(name: name) + "\n" + string.Join("\n", result.Warnings.Select(w => "- " + w));
            if (interactive) Ui.Warn(this, notes, UiStrings.Aseprite_WarningsTitle);
            else message += "\n" + notes;
        }
        return true;
    }
}
