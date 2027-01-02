using Chickxel.Core.Model;

namespace Chickxel.App.Ai;

/// <summary>AI 도구가 편집기(메인 창)에 부탁하는 일. 모두 UI 스레드에서 불린다.</summary>
public interface IAiHost
{
    EditorContext Context { get; }

    /// <summary>새 파일을 만들 폴더(파일 브라우저의 현재 폴더, 없으면 null).</summary>
    string? CurrentFolder { get; }

    /// <summary>사용자가 애니메이션 탭(키프레임 무대)을 보고 있는지 — 채팅이 "애니메이션 만들어 줘"를 무대 키프레임으로 알아듣게 메시지 앞에 알린다.</summary>
    bool AnimationTabShown { get; }

    /// <summary>사용자가 VFX 탭을 보고 있는지 — 채팅이 "효과 만들어 줘"를 VFX 도구로 알아듣게 메시지 앞에 알린다.</summary>
    bool VfxTabShown { get; }

    /// <summary>파일 브라우저에 연 맨 위 폴더(없으면 null) — 폴더 그림 도구(<c>list_folder_images</c>)가 이 아래만 읽는다.</summary>
    string? RootFolder { get; }

    /// <summary>팔레트 열의 활성 팔레트(마지막으로 누르거나 고친 팔레트) 색. <see cref="SetPalette"/>도 활성 팔레트를 바꾼다.</summary>
    IReadOnlyList<Color32> Palette { get; }

    void SetPalette(IReadOnlyList<Color32> colors);

    /// <summary>
    /// 새 프로젝트를 새 탭으로 만든다(열린 문서는 다른 탭에 그대로 남는다).
    /// <paramref name="fileName"/>이 있으면 <see cref="CurrentFolder"/>에 저장한다(같은 이름 파일이 있으면 실패).
    /// 없으면 저장하지 않은 새 프로젝트로 두고 <paramref name="title"/>을 임시 제목(<see cref="SpriteProject.TempTitle"/>)으로 정한다.
    /// </summary>
    bool CreateProject(int width, int height, string? fileName, string? title, Color32? background, out string message);

    /// <summary>다 만든 문서를 저장하지 않은 새 탭으로 연다(그리기 탭으로 바꿈, 열린 문서는 그대로). <paramref name="title"/> = 임시 제목(없으면 null).</summary>
    void OpenDocument(SpriteProject project, string? title);

    /// <summary>
    /// 지금 문서의 임시 제목을 바꾼다(빈 값이면 지운다). 저장한 적 없는 새 프로젝트만 — 파일이 있는(저장했거나 파일에서 연) 문서와
    /// 저장하지 않는 문서(효과 만들기 미리보기 장면)는 실패.
    /// </summary>
    bool SetDocumentTitle(string? title, out string message);

    /// <summary>열린 프로젝트를 지금 경로에 저장(+설정대로 시트 내보내기). 경로가 없으면 실패.</summary>
    bool SaveProject(out string message);

    /// <summary>.chickxel/PNG·그림·움직이는 그림·영상을 새 탭으로 연다(이미 열려 있으면 그 탭을 고른다 — 다른 문서는 다른 탭에 그대로 남음).</summary>
    bool OpenFile(string path, out string message);

    /// <summary>AI 참고 자료 보관소(처음 부를 때 연다). 폴더를 열 수 없으면 IO 예외.</summary>
    Chickxel.Core.References.ReferenceLibrary References { get; }

    /// <summary>앱 설정(AI 그리기 설정·Codex 경로·모델).</summary>
    AppSettings Settings { get; }

    /// <summary>모호한 선택을 채팅 입력란 위에서 사용자에게 묻는다. 취소·창 닫기는 null.</summary>
    Task<string?> AskUserAsync(string question, IReadOnlyList<string> options, CancellationToken ct);

    /// <summary>
    /// AI가 권하는 상점 에셋을 채팅 입력란 위 카드로 보이고 답을 기다린다: 받기 = true, 안 받기 = false, 취소·창 닫기 = null.
    /// </summary>
    Task<bool?> OfferStoreAssetAsync(StoreAssetOffer offer, CancellationToken ct);

    /// <summary>AI 그림 픽셀로 정리 창을 이 원본으로 연다(메뉴로 여는 것과 같이 기억한 설정·프리셋으로 — 사용자가 변환해 넣음).</summary>
    void ShowPixelate(PixelateInput input);

    /// <summary>
    /// 대화 속 그림 하나를 지금 문서의 현재 프레임에 새 레이어로 넣는다(캔버스 가운데, 넣은 뒤 변형 모드 — 떠 있는 선택·캔버스 크기 모드는 먼저 적용).
    /// 열린 문서가 없으면 새 탭의 새 문서로 연다. 상태 표시줄에도 보인 알림 글을 돌려준다.
    /// </summary>
    string InsertImage(string name, PixelImage image);
}
