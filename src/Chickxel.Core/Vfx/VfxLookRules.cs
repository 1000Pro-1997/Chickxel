using System.Runtime.CompilerServices;

namespace Chickxel.Core.Vfx;

/// <summary>
/// 엔진 모습 규칙(<see cref="IVfxLookRules"/>)을 내보내기 코드(<see cref="VfxUnityExport"/>·<see cref="VfxGodotExport"/>)로 잇는다.
/// 어셈블리가 뜰 때 <see cref="VfxSimulation.LookRules"/>에 둔다 — 시뮬레이션 파일은 엔진 런타임(ChickxelVfxRuntime)과 함께 컴파일하므로 내보내기를 직접 부르지 않는다.
/// </summary>
internal sealed class VfxLookRules : IVfxLookRules
{
    // 라이브러리의 모듈 초기화(CA2255)는 일부러 씀: 시뮬레이션 파일이 내보내기 코드를 모르게 하면서 Core를 쓰는 모든 곳(앱·명령줄·테스트)에서 엔진 모습이 되게
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Register() => VfxSimulation.LookRules = new VfxLookRules();
#pragma warning restore CA2255

    public bool Exported(VfxEmitter e) => VfxExportShared.Exported(e);

    public bool UnitySimulatesInWorld(VfxEmitter e, bool subTarget) => VfxUnityExport.SimulatesInWorld(e, subTarget);

    public VfxUnityMotion UnityMotion(VfxEmitter e) => VfxUnityExport.MotionOf(e) switch
    {
        VfxUnityExport.Motion.Point => VfxUnityMotion.Point,
        VfxUnityExport.Motion.Radial => VfxUnityMotion.Radial,
        VfxUnityExport.Motion.Omni => VfxUnityMotion.Omni,
        _ => VfxUnityMotion.Cone,
    };

    public (double X0, double X1, double Y0, double Y1) UnityConeVelocityBox(VfxEmitter e) => VfxUnityExport.ConeVelocityBox(e);

    public (double HalfLength, double Jitter, double Turn) UnityOmniBoxLine(VfxShape s) => VfxUnityExport.OmniBoxLine(s);

    public VfxGodotDrag GodotDrag(VfxEmitter e, bool subTarget) => VfxGodotExport.DragCurves(e, VfxGodotExport.RadialVelocity(e, e.Shape, subTarget));

    public double GodotDistanceTimeRate(VfxEmitter e, double speed) => VfxGodotExport.DistanceTimeRate(e, speed);

    public double GodotSourceRate(VfxEmitter e, double rate) => VfxGodotExport.SourceRate(e, rate);

    public bool GodotRadialVelocityIsZero(VfxEmitter e, VfxShape shape, bool noRadial) => VfxGodotExport.RadialVelocity(e, shape, noRadial) is { Min: 0, Max: 0 };
}
