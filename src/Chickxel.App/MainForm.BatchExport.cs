namespace Chickxel.App;

// 파일 > 폴더 일괄 내보내기…
public sealed partial class MainForm
{
    /// <summary>폴더 일괄 내보내기 창을 연다(처음 폴더 = 파일 브라우저의 폴더). 닫은 뒤 새로 쓴 파일을 파일 목록에 반영한다.</summary>
    private void ShowBatchExport()
    {
        FinishAutoSave(); // 자동 저장이 같은 프로젝트 파일을 쓰는 중이면 끝난 뒤에
        var dialog = new BatchExportDialog(_browser.CurrentFolder ?? _settings.LastFolder);
        dialog.ShowDialog(this);
        foreach (var path in dialog.Written) _browser.RefreshFile(path);
    }
}
