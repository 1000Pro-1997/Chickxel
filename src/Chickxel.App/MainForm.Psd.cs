using Chickxel.App.Localization;
using Chickxel.Core.IO;

namespace Chickxel.App;

// Photoshop 문서(.psd·.psb) 열기: 레이어를 보존한 새 문서 탭으로(그룹 → 자식이 있는 레이어, 이름·보임·불투명도·문서 밖 그림 그대로,
// 블렌드 모드·클리핑은 레이어 설정으로, 레이어 마스크는 마스크 레이어로, 프레임 한 장).
// 그림을 푸는 동안 덮개에 진행률과 취소가 나온다. 옮기지 못한 것(레이어 스타일·조정 레이어·없는 블렌드 모드 등)은 연 뒤에 한 번 알린다.
// 원본 파일은 그대로 두고, 저장하면 .chickxel 위치를 묻는다(같은 이름을 제안).
public sealed partial class MainForm
{
    /// <summary>Photoshop 문서를 새 탭으로 연다(이미 열려 있는지·파일이 있는지는 부른 쪽 <see cref="OpenMediaFile"/>이 봄). 취소·실패하면 false.</summary>
    private bool OpenPsdFile(string full, bool interactive, out string message)
    {
        message = "";
        var name = Path.GetFileName(full);
        PsdImportResult result;
        try
        {
            result = WorkOverlay.Run(this, UiStrings.Busy_Opening, progress => PsdImport.Import(full, progress), cancellable: true);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            message = MainStrings.FormatMessage_358(full: full, message: ex.Message);
            if (interactive) Ui.Error(this, message);
            return false;
        }
        var project = result.Project;
        project.TempTitle = Path.GetFileNameWithoutExtension(full);
        OpenInNewTab(new OpenDocument(project, full));
        project.IsDirty = true;
        AppSettings.PushRecent(_settings.RecentFiles, full);
        _browser.SelectFile(full);
        message = UiStrings.FormatPsd_Opened(name: name, layers: project.Layers.Count, width: project.Width, height: project.Height);
        ShowMessage(message);
        if (result.Warnings.Count > 0)
        {
            var warning = UiStrings.FormatPsd_WarningsIntro(name: name) + "\n\n" + string.Join("\n", result.Warnings.Select(w => "- " + w));
            if (interactive) Ui.Warn(this, warning);
            else message += "\n" + warning;
        }
        return true;
    }
}
