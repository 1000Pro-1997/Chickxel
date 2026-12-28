namespace Chickxel.App;

// 타임랩스(그리는 과정 기록): 새 문서의 기록 켜기, 파일 > 타임랩스 내보내기 창.
public sealed partial class MainForm
{
    /// <summary>
    /// 문서를 열 때: 기록을 켤지 아직 정하지 않은 문서(새로 만든 문서·그림 파일에서 연 문서)에 환경 설정의 기본값을 넣는다. 프로젝트 파일에서 읽은 문서는
    /// 파일에 적힌 대로이고(기록이 없던 파일은 꺼짐), 저장하지 않는 문서(효과 만들기의 미리보기 장면 등)는 기록하지 않는다.
    /// </summary>
    private void StartTimelapse(OpenDocument doc)
    {
        if (doc.IsDetached || doc.Project.Timelapse.Initialized) return;
        doc.Project.Timelapse.Enabled = _settings.RecordTimelapse;
    }

    /// <summary>파일 &gt; 타임랩스 내보내기…: 지금 문서의 기록을 GIF·APNG·MP4로(<see cref="TimelapseExportDialog"/>).</summary>
    private void ExportTimelapse()
    {
        var p = _ctx.Project!;
        _ctx.CommitFloating();
        var folder = p.Path is { } path ? Path.GetDirectoryName(path) : _browser.CurrentFolder ?? _settings.LastFolder;
        new TimelapseExportDialog(p, _ctx.CurrentFrame, _settings, folder).ShowDialog(this);
    }
}
