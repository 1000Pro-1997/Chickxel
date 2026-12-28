namespace Chickxel.Core.Model;

// 그리는 과정 기록(타임랩스): 문서마다 기록기 하나. 처음 쓸 때 만들어 실행취소 기록을 따라간다.
public sealed partial class SpriteProject
{
    private TimelapseRecorder? _timelapse;

    /// <summary>
    /// 그리는 과정 기록(<see cref="TimelapseRecorder"/> — 켜져 있으면 문서가 바뀔 때마다 편집 중인 프레임의 합성 그림을 한 장 남김).
    /// 프로젝트 파일에 함께 저장된다(남에게 줄 파일에는 넣지 않음). 실행취소 대상이 아니다.
    /// </summary>
    public TimelapseRecorder Timelapse => _timelapse ??= new TimelapseRecorder(this);

    /// <summary>이미 만든 기록기(없으면 null — 저장처럼 기록기를 새로 만들 까닭이 없는 곳에서 씀).</summary>
    internal TimelapseRecorder? TimelapseIfAny => _timelapse;
}
