using Chickxel.Core.IO;
using System.Text;

namespace Chickxel.Core.Vfx;

// 리본 방출기 → 맨 위의 자식 오브젝트(자리 = 모양 옮김) + TrailRenderer. 틀은 Unity 6000.3이 저장한 TrailRenderer(serializedVersion 4) 그대로.
//  - time = TrailLifetime, 굵기 = TrailWidth/PPU × 곡선(앞 1 → 끝 0), 색 = 처음 색(t = 0) × 수명에 따른 색(Unity 그라데이션도 앞 0 → 끝 1).
//    Unity는 굵기·색을 시간이 아니라 자국 길이의 비율로 나눈다(자국이 다 자라기 전에는 짧은 자국에 곡선 전체가 들어감 — 근사).
//  - TrailRenderer는 늘 월드에 자국을 남긴다(월드 공간을 끈 리본도 — 내보내기 안내). 맨 위를 돌리면 자식 자리도 돌아 OriginRotation과 같다.
//  - 때(Delay, 한 번 효과의 끝): 맨 위의 레거시 Animation(자동 재생)이 클립 하나로 리본마다 Emitting을 켜고 끈다(계단 곡선, 끝 값 유지).
public static partial class VfxUnityExport
{
    /// <summary>Emitting을 애니메이션으로 켜고 꺼야 하는 리본인지(시작 지연이 있거나 한 번 효과라 끝이 있음).</summary>
    private static bool RibbonTimed(VfxEffect fx, VfxEmitter e) => e.Delay > 0 || !fx.Loop;

    /// <summary>리본의 Emitting 계단: (시각, 켬). 처음 값부터.</summary>
    private static List<(double Time, bool On)> RibbonSteps(VfxEffect fx, VfxEmitter e)
    {
        double delay = Math.Max(0, e.Delay);
        var steps = new List<(double, bool)>();
        if (delay > 0) steps.Add((0, false));
        steps.Add((delay, true));
        if (!fx.Loop) steps.Add((delay + Math.Max(0, fx.Duration), false));
        return steps;
    }

    private static string RibbonYaml(VfxEffect fx, RibbonOut r, string materialGuid, bool timed)
    {
        var e = r.Emitter;
        double u = 1.0 / Math.Max(1, fx.PixelsPerUnit);
        var sb = new StringBuilder(4096);
        void L(string s) => sb.Append(s).Append('\n');
        L($"--- !u!96 &{Id("trail", r.Name)}");
        L("TrailRenderer:");
        L("  serializedVersion: 4");
        L("  m_ObjectHideFlags: 0");
        L("  m_CorrespondingSourceObject: {fileID: 0}");
        L("  m_PrefabInstance: {fileID: 0}");
        L("  m_PrefabAsset: {fileID: 0}");
        L($"  m_GameObject: {{fileID: {Id("go", r.Name)}}}");
        L("  m_Enabled: 1");
        L("  m_CastShadows: 0");
        L("  m_ReceiveShadows: 0");
        L("  m_DynamicOccludee: 1");
        L("  m_StaticShadowCaster: 0");
        L("  m_MotionVectors: 0");
        L("  m_LightProbeUsage: 0");
        L("  m_ReflectionProbeUsage: 0");
        L("  m_RayTracingMode: 0");
        L("  m_RayTraceProcedural: 0");
        L("  m_RayTracingAccelStructBuildFlagsOverride: 0");
        L("  m_RayTracingAccelStructBuildFlags: 1");
        L("  m_SmallMeshCulling: 1");
        L("  m_ForceMeshLod: -1");
        L("  m_MeshLodSelectionBias: 0");
        L("  m_RenderingLayerMask: 1");
        L("  m_RendererPriority: 0");
        L("  m_Materials:");
        L($"  - {{fileID: 2100000, guid: {materialGuid}, type: 2}}");
        L("  m_StaticBatchInfo:");
        L("    firstSubMesh: 0");
        L("    subMeshCount: 0");
        L("  m_StaticBatchRoot: {fileID: 0}");
        L("  m_ProbeAnchor: {fileID: 0}");
        L("  m_LightProbeVolumeOverride: {fileID: 0}");
        L("  m_ScaleInLightmap: 1");
        L("  m_ReceiveGI: 1");
        L("  m_PreserveUVs: 0");
        L("  m_IgnoreNormalsForChartDetection: 0");
        L("  m_ImportantGI: 0");
        L("  m_StitchLightmapSeams: 1");
        L("  m_SelectedEditorRenderState: 3");
        L("  m_MinimumChartSize: 4");
        L("  m_AutoUVMaxDistance: 0.5");
        L("  m_AutoUVMaxAngle: 89");
        L("  m_LightmapParameters: {fileID: 0}");
        L("  m_GlobalIlluminationMeshLod: 0");
        L("  m_SortingLayerID: 0");
        L("  m_SortingLayer: 0");
        L($"  m_SortingOrder: {e.Order}");
        L("  m_MaskInteraction: 0");
        L($"  m_Time: {F(Math.Max(0.01, e.TrailLifetime))}");
        L("  m_PreviewTimeScale: 1");
        L("  m_Parameters:");
        L("    serializedVersion: 3");
        L($"    widthMultiplier: {F(Math.Max(0, e.TrailWidth) * u)}");
        var curve = new List<string>();
        AddCurve(curve, "widthCurve", LinearKeys([(0, 1), (1, 0)]));
        foreach (var c in curve) L("  " + c);
        L("    colorGradient:");
        var grad = new List<string>();
        AddGradient(grad, GradientKeys(VfxExportShared.RibbonColors(e)));
        foreach (var g in grad) L("  " + g);
        // 꺾이는 곳은 둥글게, 끝은 막지 않음(우리 리본처럼 — 둥근 끝은 거의 멈춘 앞쪽에 굵기만 한 동그라미를 남김)
        L("    numCornerVertices: 2");
        L("    numCapVertices: 0");
        L("    alignment: 0");
        L("    textureMode: 0");
        L("    textureScale: {x: 1, y: 1}");
        L("    shadowBias: 0.5");
        L("    generateLightingData: 0");
        // 꼭짓점 간격 ¼ px: 칼 휘두르기처럼 빨리 도는 길도 매끈하게
        L($"  m_MinVertexDistance: {F(0.25 * u)}");
        L("  m_Autodestruct: 0");
        L($"  m_Emitting: {(timed && !RibbonSteps(fx, e)[0].On ? 0 : 1)}");
        L("  m_ApplyActiveColorSpace: 1");
        return sb.ToString();
    }

    /// <summary>맨 위의 레거시 Animation(클립 자동 재생, 컬링 없이 늘 재생).</summary>
    private static string AnimationYaml(string path, string clipGuid)
    {
        var sb = new StringBuilder(512);
        void L(string s) => sb.Append(s).Append('\n');
        L($"--- !u!111 &{Id("animation", path)}");
        L("Animation:");
        L("  m_ObjectHideFlags: 0");
        L("  m_CorrespondingSourceObject: {fileID: 0}");
        L("  m_PrefabInstance: {fileID: 0}");
        L("  m_PrefabAsset: {fileID: 0}");
        L($"  m_GameObject: {{fileID: {Id("go", path)}}}");
        L("  m_Enabled: 1");
        L("  serializedVersion: 4");
        L($"  m_Animation: {{fileID: 7400000, guid: {clipGuid}, type: 2}}");
        L("  m_Animations:");
        L($"  - {{fileID: 7400000, guid: {clipGuid}, type: 2}}");
        L("  m_WrapMode: 0");
        L("  m_PlayAutomatically: 1");
        L("  m_AnimatePhysics: 0");
        L("  m_UpdateMode: 0");
        L("  m_CullingType: 0");
        return sb.ToString();
    }

    /// <summary>리본 Emitting 클립(레거시, ClampForever — 마지막 값 유지). 곡선은 리본 오브젝트 경로의 TrailRenderer(classID 96) m_Emitting, 계단(Constant 탄젠트).</summary>
    private static string ClipYaml(VfxEffect fx, string name, List<RibbonOut> ribbons)
    {
        var sb = new StringBuilder(2048);
        void L(string s) => sb.Append(s).Append('\n');
        double stop = 0;
        L("%YAML 1.1");
        L("%TAG !u! tag:unity3d.com,2011:");
        L("--- !u!74 &7400000");
        L("AnimationClip:");
        L("  m_ObjectHideFlags: 0");
        L("  m_CorrespondingSourceObject: {fileID: 0}");
        L("  m_PrefabInstance: {fileID: 0}");
        L("  m_PrefabAsset: {fileID: 0}");
        L($"  m_Name: {MiniYaml.QuoteIfNeeded(name)}");
        L("  serializedVersion: 7");
        L("  m_Legacy: 1");
        L("  m_Compressed: 0");
        L("  m_UseHighQualityCurve: 1");
        L("  m_RotationCurves: []");
        L("  m_CompressedRotationCurves: []");
        L("  m_EulerCurves: []");
        L("  m_PositionCurves: []");
        L("  m_ScaleCurves: []");
        L("  m_FloatCurves:");
        foreach (var r in ribbons.Where(r => RibbonTimed(fx, r.Emitter)))
        {
            L("  - serializedVersion: 2");
            L("    curve:");
            L("      serializedVersion: 2");
            L("      m_Curve:");
            foreach (var (time, on) in RibbonSteps(fx, r.Emitter))
            {
                stop = Math.Max(stop, time);
                L("      - serializedVersion: 3");
                L($"        time: {F(time)}");
                L($"        value: {(on ? 1 : 0)}");
                L("        inSlope: Infinity");
                L("        outSlope: Infinity");
                L("        tangentMode: 103");
                L("        weightedMode: 0");
                L("        inWeight: 0");
                L("        outWeight: 0");
            }
            L("      m_PreInfinity: 2");
            L("      m_PostInfinity: 2");
            L("      m_RotationOrder: 4");
            L("    attribute: m_Emitting");
            L($"    path: {MiniYaml.QuoteIfNeeded(r.Name)}");
            L("    classID: 96");
            L("    script: {fileID: 0}");
            L("    flags: 0");
        }
        L("  m_PPtrCurves: []");
        L("  m_SampleRate: 60");
        L("  m_WrapMode: 8");
        L("  m_Bounds:");
        L("    m_Center: {x: 0, y: 0, z: 0}");
        L("    m_Extent: {x: 0, y: 0, z: 0}");
        L("  m_ClipBindingConstant:");
        L("    genericBindings: []");
        L("    pptrCurveMapping: []");
        L("  m_AnimationClipSettings:");
        L("    serializedVersion: 2");
        L("    m_AdditiveReferencePoseClip: {fileID: 0}");
        L("    m_AdditiveReferencePoseTime: 0");
        L("    m_StartTime: 0");
        L($"    m_StopTime: {F(stop)}");
        L("    m_OrientationOffsetY: 0");
        L("    m_Level: 0");
        L("    m_CycleOffset: 0");
        L("    m_HasAdditiveReferencePose: 0");
        L("    m_LoopTime: 0");
        L("    m_LoopBlend: 0");
        L("    m_LoopBlendOrientation: 0");
        L("    m_LoopBlendPositionY: 0");
        L("    m_LoopBlendPositionXZ: 0");
        L("    m_KeepOriginalOrientation: 0");
        L("    m_KeepOriginalPositionY: 1");
        L("    m_KeepOriginalPositionXZ: 0");
        L("    m_HeightFromFeet: 0");
        L("    m_Mirror: 0");
        L("  m_EditorCurves: []");
        L("  m_EulerEditorCurves: []");
        L("  m_HasGenericRootTransform: 0");
        L("  m_HasMotionFloatCurves: 0");
        L("  m_Events: []");
        return sb.ToString();
    }
}
