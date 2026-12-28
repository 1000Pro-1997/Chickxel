namespace Chickxel.Core.Vfx;

/// <summary>
/// 미리보기를 어느 모습으로 보는지(<see cref="VfxSimulation.Look"/>). 엔진 모습은 그 엔진으로 내보낸 효과가 보이는 대로 흉내 낸다 —
/// 내보내기가 근사하는 것(<c>VfxUnityExport</c>·<c>VfxGodotExport</c>의 주석, <c>VfxExportNoteKind</c>)을 내보내기와 같은 변환으로(<see cref="IVfxLookRules"/>).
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

/// <summary>Unity 파티클 시스템으로 옮길 때 방출기의 움직임 꼴(<c>VfxUnityExport.Motion</c>과 같은 뜻).</summary>
public enum VfxUnityMotion
{
    /// <summary>한 점에서 한쪽 방향.</summary>
    Point,
    /// <summary>모양 중심에서 바깥으로.</summary>
    Radial,
    /// <summary>모든 방향(퍼짐 180°).</summary>
    Omni,
    /// <summary>넓은 모양에서 한쪽 방향(사각형 속도 분포).</summary>
    Cone,
}

/// <summary>Godot 모습의 끌림 근사(<c>VfxGodotExport.DragCurves</c>): 속력에서 빼는 값(damping), 속력 한도와 바닥, 수명에 따른 감쇠 비율.</summary>
public readonly record struct VfxGodotDrag(double Damping, double Fastest, double Floor, double Rate);

/// <summary>
/// 엔진 모습(<see cref="VfxLook.Unity"/>·<see cref="VfxLook.Godot"/>)이 시뮬레이션에 끼어드는 규칙 — 내보내기 코드의 변환을 그대로 쓴다.
/// 앱이 <see cref="VfxSimulation.LookRules"/>에 둔다(Chickxel.Core의 <c>VfxLookRules</c>); 엔진 안 런타임에는 없다.
/// </summary>
public interface IVfxLookRules
{
    /// <summary>엔진으로 내보내는 방출기인지(꺼졌거나 잔상 방출기면 빠짐).</summary>
    bool Exported(VfxEmitter e);

    /// <summary>Unity가 월드 공간으로 시뮬레이션하는 방출기인지(리본·거리 방출 — <paramref name="subTarget"/>은 하위 방출 대상).</summary>
    bool UnitySimulatesInWorld(VfxEmitter e, bool subTarget);

    VfxUnityMotion UnityMotion(VfxEmitter e);

    /// <summary><see cref="VfxUnityMotion.Cone"/>: 내보낸 사각형 속도 분포(방향 쪽 x, 옆 y — 회전 전).</summary>
    (double X0, double X1, double Y0, double Y1) UnityConeVelocityBox(VfxEmitter e);

    /// <summary><see cref="VfxUnityMotion.Omni"/> 상자 모양: 긴 변 선의 반 길이, 원 안 흔들기 반지름, 선을 돌린 각(°).</summary>
    (double HalfLength, double Jitter, double Turn) UnityOmniBoxLine(VfxShape s);

    /// <summary>Godot 끌림 근사(끌림이 0보다 클 때만 부름).</summary>
    VfxGodotDrag GodotDrag(VfxEmitter e, bool subTarget);

    /// <summary>Godot: 거리 방출을 붙는 점의 평균 빠르기 <paramref name="speed"/>(px/초)로 초당 방출로 바꾼 값.</summary>
    double GodotDistanceTimeRate(VfxEmitter e, double speed);

    /// <summary>Godot: 초당 방출을 최대 수로 막은 값.</summary>
    double GodotSourceRate(VfxEmitter e, double rate);

    /// <summary>Godot radial_velocity가 0인지(점 모양·하위 방출 대상 <paramref name="noRadial"/>).</summary>
    bool GodotRadialVelocityIsZero(VfxEmitter e, VfxShape shape, bool noRadial);
}
