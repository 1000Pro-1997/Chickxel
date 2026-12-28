using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// 복구 저장(RecoveryStore)에 쓸 사본.
public static partial class ProjectIO
{
    /// <summary>
    /// 복구 저장용 사본(UI 스레드에서 부름): 지금 상태를 옮긴 독립 프로젝트(<see cref="SnapshotForSave"/> — 셀 픽셀 복사, <see cref="CelBytes"/>만큼 메모리를 더 씀).
    /// 저장(<see cref="BeginSave"/>)과 달리 원래 프로젝트의 경로·수정됨·내보내기 기록을 건드리지 않고 내보내기도 하지 않는다.
    /// 돌려준 사본은 원래 프로젝트를 계속 고치는 동안 작업 스레드에서 <see cref="Save(SpriteProject, Stream, LocalPathCipher?)"/>로 쓴다.
    /// </summary>
    /// <param name="cipher">이 컴퓨터의 경로를 암호화할 이 설치의 암호(<see cref="LocalPathCipher"/>). null이면 그대로.</param>
    public static SpriteProject SnapshotForRecovery(SpriteProject project, LocalPathCipher? cipher) => SnapshotForSave(project, null, cipher);
}
