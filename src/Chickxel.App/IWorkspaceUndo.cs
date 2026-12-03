namespace Chickxel.App;

/// <summary>
/// 작업 화면 탭 도구의 자기 실행 취소(설정·그림 고침). 메인 창 편집 메뉴의 실행취소·다시 실행은 그 탭이 보일 때만 여기로 온다 —
/// 보이지 않는 탭(그리기 문서 포함)은 되돌리지 않는다.
/// </summary>
internal interface IWorkspaceUndo
{
    /// <summary>한 단계 되돌린다(되돌릴 것이 없으면 false).</summary>
    bool UndoStep();

    /// <summary>한 단계 다시 한다(다시 할 것이 없으면 false).</summary>
    bool RedoStep();
}
