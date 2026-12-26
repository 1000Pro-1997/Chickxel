namespace Chickxel.Core.Vfx;

/// <summary>
/// 미리보기를 어느 모습으로 보는지(<see cref="VfxSimulation.Look"/>). 엔진 모습은 그 엔진으로 내보낸 효과가 보이는 대로 흉내 낸다 —
/// 내보내기가 근사하는 것(<see cref="VfxUnityExport"/>·<see cref="VfxGodotExport"/>의 주석, <see cref="VfxExportNoteKind"/>)을 내보내기와 같은 변환으로.
/// 무작위 수는 엔진마다 달라 파티클 하나하나가 아니라 모양새·때·모양만 같다. 내보내기·시트 굽기에는 상관없다.
/// </summary>
public enum VfxLook
{
    /// <summary>만든 그대로.</summary>
    Chickxel,
    /// <summary>
    /// Unity(URP 기본 선형 색 공간): 리본·꼬리는 굵기·색을 나이 대신 자국 길이의 비율로, 잔상 방출기 없음, 0초 순간 방출이 첫 프레임에,
    /// 넓은 모양 + 한쪽 방향은 내보낸 사각형 속도 분포, 모든 방향 상자는 선 + 흔들기, 거리 방출·리본은 월드 공간, 섞기는 선형 색 공간.
    /// </summary>
    Unity,
    /// <summary>
    /// Godot 4.3: 잔상 방출기 없음, 거리 방출은 내보낸 대로(VFX 탭은 없음, 애니메이션은 붙는 점의 평균 빠르기로 초당 방출), 파티클 꼬리는 그림 대신 띠,
    /// 태어날 때 하위 방출은 부모의 방출을 따라 하는 근사, 바깥 속력은 늘 바깥으로 밂, 죽을 때 하위 방출은 부모 자리 한 점에서, 0초 순간 방출이 첫 프레임에.
    /// </summary>
    Godot,
}
