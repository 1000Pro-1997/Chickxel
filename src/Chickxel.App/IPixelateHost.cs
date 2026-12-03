using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>픽셀로 정리 창(<see cref="PixelateDialog"/>)이 주 창에 부탁하는 일. 모두 UI 스레드에서 불린다.</summary>
public interface IPixelateHost
{
    /// <summary>고른 후보를 넣는다(열린 문서의 새 레이어 또는 새 문서).</summary>
    void ApplyPixelate(PixelateOutcome outcome);

    /// <summary>"AI에게 후보 평가 부탁": 채팅을 열어 <paramref name="images"/>(원본이 먼저)를 첨부하고 부탁 글을 채운다(보내지 않음).</summary>
    void AskAiAboutCandidates(string provider, string prompt, IReadOnlyList<PixelImage> images);

    /// <summary>파일 찾기의 처음 폴더(주 창 파일 브라우저의 폴더, 없으면 마지막 폴더).</summary>
    string? BrowseFolder { get; }

    /// <summary>그림 파일을 원본으로 풀기(주 창의 캔버스 끌어 놓기와 같은 길 — 움직이는 그림은 프레임마다 한 칸, 못 읽으면 알리고 null). 알림 창은 <paramref name="owner"/> 위에.</summary>
    PixelateInput? LoadPixelateSource(Visual owner, string path);

    /// <summary>클립보드 그림 읽기(주 창의 붙여넣기와 같은 길 — PNG·비트맵, 없으면 앱 안 클립보드).</summary>
    Task<PixelImage?> ReadClipboardImageAsync();

    /// <summary>그림 복사(주 창의 복사와 같은 길 — 앱 안 클립보드와 시스템 클립보드에 PNG로).</summary>
    void CopyImage(PixelImage image);
}
