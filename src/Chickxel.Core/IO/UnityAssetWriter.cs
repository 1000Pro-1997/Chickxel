using System.Globalization;
using System.Numerics;
using System.Text;

namespace Chickxel.Core.IO;

/// <summary>
/// Unity 네이티브 에셋(YAML 직렬화) 쓰기: 프리팹(<c>.prefab</c>), 애니메이션 클립(<c>.anim</c>), Animator Controller(<c>.controller</c>)와 그 <c>.meta</c>.
/// <para>
/// 형식은 Unity 6(6000.6)이 직접 만든 파일과 같은 꼴이다(필드가 빠지면 Unity가 기본값으로 읽고, 옛 버전은 모르는 필드를 무시한다).
/// 클립의 런타임 바인딩(<c>m_ClipBindingConstant</c>)은 비워 둔다 — 편집기가 곡선에서 다시 만든다(배치 모드로 Animator 재생을 확인함).
/// 스프라이트는 시트 <c>.meta</c>의 guid와 internalID로 가리킨다(<see cref="SpriteLibraryAssetWriter.SpriteRef"/>).
/// 오브젝트 fileID는 경로·종류에서 계산해 다시 내보내도 같다(씬에서 자식 오브젝트를 가리킨 참조가 끊기지 않게).
/// </para>
/// </summary>
public static partial class UnityAssetWriter
{
    /// <summary>내장 렌더 파이프라인의 Sprites-Default 머티리얼.</summary>
    public const string BuiltInSpriteMaterial = "{fileID: 10754, guid: 0000000000000000f000000000000000, type: 0}";

    /// <summary>URP의 Sprite-Lit-Default 머티리얼(com.unity.render-pipelines.universal).</summary>
    public const string UrpSpriteMaterial = "{fileID: 2100000, guid: a97c105638bdf8b4a8650670310a4cd3, type: 2}";

    /// <summary>
    /// 프리팹 오브젝트 하나: 이름, 켜짐, 부모 기준 위치(유닛), SpriteRenderer(있으면 스프라이트·정렬 순서), 자식.
    /// 나머지는 고르지 않으면 기본값: 깊이 <paramref name="Z"/>(유닛), 회전(<paramref name="Rotation"/>, 없으면 회전 없음)과 인스펙터에 보일 오일러 각(도),
    /// 크기, SpriteRenderer 색의 알파, 더 다는 컴포넌트(<paramref name="Components"/> — Grid·Tilemap 등), 트리거 상자 콜라이더(<paramref name="Collider"/>).
    /// </summary>
    public sealed record Node(string Name, bool Active, float X, float Y, bool HasRenderer, SpriteLibraryAssetWriter.SpriteRef? Sprite, int SortingOrder, IReadOnlyList<Node> Children,
        float Z = 0, Quaternion? Rotation = null, Vector3? EulerHint = null, float ScaleX = 1, float ScaleY = 1, float Alpha = 1, IReadOnlyList<NestedPrefab>? Prefabs = null,
        IReadOnlyList<Component>? Components = null, BoxCollider? Collider = null);

    /// <summary>
    /// 오브젝트에 더 다는 컴포넌트(Grid·Tilemap 등): fileID를 정하는 종류 이름(오브젝트 안에서 하나뿐), Unity classID와 형식 이름,
    /// 머리 줄(<c>m_ObjectHideFlags</c> … <c>m_GameObject</c>) 다음에 올 YAML 줄들(두 칸 들여쓰기, 줄 끝 <c>\n</c>).
    /// </summary>
    public sealed record Component(string Kind, int ClassId, string TypeName, string Body);

    /// <summary>트리거 BoxCollider2D: 오브젝트 기준 가운데(<c>m_Offset</c>)와 크기(<c>m_Size</c>, 유닛), 켜짐.</summary>
    public sealed record BoxCollider(float OffsetX, float OffsetY, float Width, float Height, bool Enabled = true);

    /// <summary>프리팹 인스턴스가 바꾸는 값 하나: 원본 프리팹 안 오브젝트(fileID), 속성 경로, 값.</summary>
    public sealed record Modification(long Target, string Property, string Value);

    /// <summary>
    /// 자식으로 넣는 다른 프리팹(Nested Prefab — 원본 guid, 원본 맨 위 GameObject·Transform fileID): 이름, 부모 기준 위치(유닛)·z축 회전(도)·크기, 켜짐,
    /// 그 밖에 바꾸는 값과 뺄 컴포넌트(원본 fileID). 자식들 가운데 맨 앞에 둔다.
    /// </summary>
    public sealed record NestedPrefab(string Name, string Guid, long SourceGameObject, long SourceTransform, Vector3 Position, float RotationZ, float Scale, bool Active,
        IReadOnlyList<Modification> Modifications, IReadOnlyList<long> RemovedComponents);

    /// <summary>스프라이트 곡선: 오브젝트 경로(맨 위 기준, <c>부모/자식/…</c>, 맨 위면 빈 문자열)와 시각(초)마다 스프라이트(null = 비움).</summary>
    public sealed record SpriteCurve(string Path, IReadOnlyList<(float Time, SpriteLibraryAssetWriter.SpriteRef? Sprite)> Keys);

    /// <summary>위치 곡선(계단): 오브젝트 경로와 시각마다 부모 기준 위치(유닛).</summary>
    public sealed record PositionCurve(string Path, IReadOnlyList<(float Time, float X, float Y)> Keys);

    /// <summary>곡선 키 하나(Hermite): 시각(초), 값, 들어오는·나가는 기울기(초당 값 — +∞면 다음 키까지 그대로, Unity 상수 탄젠트).</summary>
    public readonly record struct CurveKey(float Time, float Value, float InSlope, float OutSlope);

    /// <summary>Transform 벡터 곡선의 종류: 위치(<c>m_PositionCurves</c>), 오일러 회전(<c>m_EulerCurves</c>, 도), 크기(<c>m_ScaleCurves</c>).</summary>
    public enum VectorKind { Position, Euler, Scale }

    /// <summary>
    /// Transform 벡터 곡선(매끄러움): 오브젝트 경로와 x·y·z 성분 키(세 목록의 키 수·시각이 같아야 함 — Unity 벡터 곡선은 키를 함께 씀).
    /// <paramref name="RotationOrder"/>는 오일러 곡선의 회전 차례(Unity 내부 RotationOrder: 0 XYZ … 4 ZXY(기본)).
    /// </summary>
    public sealed record VectorCurve(string Path, VectorKind Kind, IReadOnlyList<CurveKey> X, IReadOnlyList<CurveKey> Y, IReadOnlyList<CurveKey> Z, int RotationOrder = 4);

    /// <summary>
    /// 값 하나의 곡선(<c>m_FloatCurves</c>): 오브젝트 경로, 속성 이름(예: <c>m_Color.a</c>), 컴포넌트 classID(예: SpriteRenderer 212), 키.
    /// 스크립트(MonoBehaviour, classID 114)의 공개 필드면 그 스크립트의 guid(<paramref name="ScriptGuid"/>)도.
    /// </summary>
    public sealed record FloatCurve(string Path, string Attribute, int ClassId, IReadOnlyList<CurveKey> Keys, string? ScriptGuid = null);

    /// <summary>
    /// 클립 하나: 이름(파일 이름과 같게), 반복, 초당 샘플 수, 곡선. <paramref name="Duration"/>(초)이 있으면 클립 길이를 그 값으로(없으면 마지막 키 + 한 샘플),
    /// <paramref name="Vectors"/>·<paramref name="Floats"/>는 매끄러운 Transform·값 곡선(편집기 곡선도 같이 씀).
    /// </summary>
    public sealed record Clip(string Name, bool Loop, float SampleRate, IReadOnlyList<SpriteCurve> Sprites, IReadOnlyList<PositionCurve> Positions,
        float? Duration = null, IReadOnlyList<VectorCurve>? Vectors = null, IReadOnlyList<FloatCurve>? Floats = null, IReadOnlyList<ClipEvent>? Events = null);

    /// <summary>Controller 상태 하나: 이름과 클립 <c>.anim</c>의 guid.</summary>
    public sealed record State(string Name, string ClipGuid);

    // ───────────── 프리팹 ─────────────

    /// <summary>
    /// 프리팹 YAML. 맨 위 오브젝트에 <paramref name="controllerGuid"/>가 있으면 그 Controller를 쓰는 Animator를 단다.
    /// </summary>
    /// <param name="scriptGuid">맨 위 오브젝트에 달 스크립트(MonoBehaviour — 애니메이션 이벤트를 받는 쪽)의 guid. 없으면 달지 않는다.</param>
    public static string GeneratePrefab(Node root, string material, string? controllerGuid, string? scriptGuid = null)
    {
        var sb = new StringBuilder();
        sb.Append("%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n");
        WriteNode(sb, root, "", null, material, controllerGuid, scriptGuid);
        return sb.ToString();
    }

    private static void WriteNode(StringBuilder sb, Node node, string path, long? father, string material, string? controllerGuid, string? scriptGuid = null)
    {
        void L(string s) => sb.Append(s).Append('\n');
        long go = Id("go", path), tr = Id("transform", path), sr = Id("renderer", path), an = Id("animator", path);
        string ChildPath(Node c) => Child(c.Name);
        string Child(string name) => path.Length == 0 ? name : path + "/" + name;
        bool animator = father is null && controllerGuid is not null;

        L($"--- !u!1 &{N(go)}");
        L("GameObject:");
        Header(L);
        L("  serializedVersion: 6");
        L("  m_Component:");
        L($"  - component: {{fileID: {N(tr)}}}");
        if (node.HasRenderer) L($"  - component: {{fileID: {N(sr)}}}");
        foreach (var c in node.Components ?? []) L($"  - component: {{fileID: {N(Id(c.Kind, path))}}}");
        if (node.Collider is not null) L($"  - component: {{fileID: {N(Id("collider", path))}}}");
        if (animator) L($"  - component: {{fileID: {N(an)}}}");
        if (scriptGuid is not null) L($"  - component: {{fileID: {N(Id("script", path))}}}");
        L("  m_Layer: 0");
        L($"  m_Name: {MiniYaml.QuoteIfNeeded(node.Name)}");
        L("  m_TagString: Untagged");
        L("  m_Icon: {fileID: 0}");
        L("  m_NavMeshLayer: 0");
        L("  m_StaticEditorFlags: 0");
        L($"  m_IsActive: {(node.Active ? 1 : 0)}");

        L($"--- !u!4 &{N(tr)}");
        L("Transform:");
        Header(L);
        L($"  m_GameObject: {{fileID: {N(go)}}}");
        L("  serializedVersion: 2");
        var q = node.Rotation ?? Quaternion.Identity;
        L($"  m_LocalRotation: {{x: {F(q.X)}, y: {F(q.Y)}, z: {F(q.Z)}, w: {F(q.W)}}}");
        L($"  m_LocalPosition: {{x: {F(node.X)}, y: {F(node.Y)}, z: {F(node.Z)}}}");
        L($"  m_LocalScale: {{x: {F(node.ScaleX)}, y: {F(node.ScaleY)}, z: 1}}");
        L("  m_ConstrainProportionsScale: 0");
        var prefabs = node.Prefabs ?? [];
        // 넣은 프리팹의 Transform(stripped) fileID: Unity처럼 인스턴스 fileID ^ 원본 fileID
        long PrefabTransform(NestedPrefab p) => Id("prefabinstance", Child(p.Name)) ^ p.SourceTransform;
        if (node.Children.Count == 0 && prefabs.Count == 0) L("  m_Children: []");
        else
        {
            L("  m_Children:");
            foreach (var p in prefabs) L($"  - {{fileID: {N(PrefabTransform(p))}}}");
            foreach (var c in node.Children) L($"  - {{fileID: {N(Id("transform", ChildPath(c)))}}}");
        }
        L($"  m_Father: {{fileID: {N(father ?? 0)}}}");
        var hint = node.EulerHint ?? Vector3.Zero;
        L($"  m_LocalEulerAnglesHint: {{x: {F(hint.X)}, y: {F(hint.Y)}, z: {F(hint.Z)}}}");

        if (node.HasRenderer)
        {
            L($"--- !u!212 &{N(sr)}");
            L("SpriteRenderer:");
            L("  serializedVersion: 3");
            Header(L);
            L($"  m_GameObject: {{fileID: {N(go)}}}");
            L("  m_Enabled: 1");
            L("  m_CastShadows: 0");
            L("  m_ReceiveShadows: 0");
            L("  m_DynamicOccludee: 1");
            L("  m_StaticShadowCaster: 0");
            L("  m_MotionVectors: 1");
            L("  m_LightProbeUsage: 1");
            L("  m_ReflectionProbeUsage: 1");
            L("  m_RenderingLayerMask: 1");
            L("  m_RendererPriority: 0");
            L("  m_Materials:");
            L($"  - {material}");
            L("  m_StaticBatchInfo:");
            L("    firstSubMesh: 0");
            L("    subMeshCount: 0");
            L("  m_StaticBatchRoot: {fileID: 0}");
            L("  m_ProbeAnchor: {fileID: 0}");
            L("  m_LightProbeVolumeOverride: {fileID: 0}");
            L("  m_SortingLayerID: 0");
            L("  m_SortingLayer: 0");
            L($"  m_SortingOrder: {node.SortingOrder.ToString(CultureInfo.InvariantCulture)}");
            L("  m_MaskInteraction: 0");
            L($"  m_Sprite: {Reference(node.Sprite)}");
            L($"  m_Color: {{r: 1, g: 1, b: 1, a: {F(node.Alpha)}}}");
            L("  m_FlipX: 0");
            L("  m_FlipY: 0");
            L("  m_DrawMode: 0");
            L("  m_AdaptiveModeThreshold: 0.5");
            L("  m_SpriteTileMode: 0");
            L($"  m_WasSpriteAssigned: {(node.Sprite is null ? 0 : 1)}");
            L("  m_SpriteSortPoint: 0");
        }

        if (animator)
        {
            L($"--- !u!95 &{N(an)}");
            L("Animator:");
            L("  serializedVersion: 7");
            Header(L);
            L($"  m_GameObject: {{fileID: {N(go)}}}");
            L("  m_Enabled: 1");
            L("  m_Avatar: {fileID: 0}");
            L($"  m_Controller: {{fileID: 9100000, guid: {controllerGuid}, type: 2}}");
            L("  m_CullingMode: 0");
            L("  m_UpdateMode: 0");
            L("  m_ApplyRootMotion: 0");
            L("  m_LinearVelocityBlending: 0");
            L("  m_StabilizeFeet: 0");
            L("  m_AnimatePhysics: 0");
            L("  m_WarningMessage: ");
            L("  m_HasTransformHierarchy: 1");
            L("  m_AllowConstantClipSamplingOptimization: 1");
            L("  m_KeepAnimatorStateOnDisable: 0");
            L("  m_WriteDefaultValuesOnDisable: 0");
        }
        foreach (var c in node.Components ?? [])
        {
            L($"--- !u!{N(c.ClassId)} &{N(Id(c.Kind, path))}");
            L(c.TypeName + ":");
            Header(L);
            L($"  m_GameObject: {{fileID: {N(go)}}}");
            sb.Append(c.Body);
        }
        if (node.Collider is { } box) WriteBoxCollider(L, box, go, Id("collider", path));
        if (scriptGuid is not null) WriteScript(L, Id("script", path), go, scriptGuid);

        foreach (var p in prefabs) WriteNestedPrefab(sb, p, Id("prefabinstance", Child(p.Name)), tr, PrefabTransform(p));
        foreach (var c in node.Children) WriteNode(sb, c, ChildPath(c), tr, material, null);
    }

    /// <summary>트리거 BoxCollider2D(Unity 6이 만든 프리팹과 같은 꼴).</summary>
    private static void WriteBoxCollider(Action<string> L, BoxCollider box, long gameObject, long id)
    {
        L($"--- !u!61 &{N(id)}");
        L("BoxCollider2D:");
        Header(L);
        L($"  m_GameObject: {{fileID: {N(gameObject)}}}");
        L($"  m_Enabled: {(box.Enabled ? 1 : 0)}");
        L("  serializedVersion: 3");
        L("  m_Density: 1");
        L("  m_Material: {fileID: 0}");
        L("  m_IncludeLayers:");
        L("    serializedVersion: 2");
        L("    m_Bits: 0");
        L("  m_ExcludeLayers:");
        L("    serializedVersion: 2");
        L("    m_Bits: 0");
        L("  m_LayerOverridePriority: 0");
        foreach (var field in (string[])["m_ForceSendLayers", "m_ForceReceiveLayers", "m_ContactCaptureLayers", "m_CallbackLayers"])
        {
            L($"  {field}:");
            L("    serializedVersion: 2");
            L("    m_Bits: 4294967295");
        }
        L("  m_IsTrigger: 1");
        L("  m_UsedByEffector: 0");
        L("  m_CompositeOperation: 0");
        L("  m_CompositeOrder: 0");
        L($"  m_Offset: {{x: {F(box.OffsetX)}, y: {F(box.OffsetY)}}}");
        L("  m_SpriteTilingProperty:");
        L("    border: {x: 0, y: 0, z: 0, w: 0}");
        L("    pivot: {x: 0, y: 0}");
        L("    oldSize: {x: 0, y: 0}");
        L("    newSize: {x: 0, y: 0}");
        L("    adaptiveTilingThreshold: 0");
        L("    drawMode: 0");
        L("    adaptiveTiling: 0");
        L("  m_AutoTiling: 0");
        L($"  m_Size: {{x: {F(box.Width)}, y: {F(box.Height)}}}");
        L("  m_EdgeRadius: 0");
    }

    /// <summary>넣은 프리팹: PrefabInstance(이름·자리·회전·크기·켜짐과 그 밖의 바꾼 값, 뺀 컴포넌트) + 부모가 가리키는 stripped Transform.</summary>
    private static void WriteNestedPrefab(StringBuilder sb, NestedPrefab p, long instance, long father, long transform)
    {
        void L(string s) => sb.Append(s).Append('\n');
        string Source(long id) => $"{{fileID: {N(id)}, guid: {p.Guid}, type: 3}}";
        var mods = new List<Modification>
        {
            new(p.SourceGameObject, "m_Name", MiniYaml.QuoteIfNeeded(p.Name)),
            new(p.SourceGameObject, "m_IsActive", p.Active ? "1" : "0"),
            new(p.SourceTransform, "m_LocalPosition.x", F(p.Position.X)),
            new(p.SourceTransform, "m_LocalPosition.y", F(p.Position.Y)),
            new(p.SourceTransform, "m_LocalPosition.z", F(p.Position.Z)),
        };
        float half = p.RotationZ * MathF.PI / 360f;
        mods.Add(new(p.SourceTransform, "m_LocalRotation.w", F(MathF.Cos(half))));
        mods.Add(new(p.SourceTransform, "m_LocalRotation.x", "0"));
        mods.Add(new(p.SourceTransform, "m_LocalRotation.y", "0"));
        mods.Add(new(p.SourceTransform, "m_LocalRotation.z", F(MathF.Sin(half))));
        mods.Add(new(p.SourceTransform, "m_LocalEulerAnglesHint.x", "0"));
        mods.Add(new(p.SourceTransform, "m_LocalEulerAnglesHint.y", "0"));
        mods.Add(new(p.SourceTransform, "m_LocalEulerAnglesHint.z", F(p.RotationZ)));
        if (p.Scale != 1)
            foreach (var axis in "xyz") mods.Add(new(p.SourceTransform, "m_LocalScale." + axis, F(p.Scale)));
        mods.AddRange(p.Modifications);

        L($"--- !u!1001 &{N(instance)}");
        L("PrefabInstance:");
        L("  m_ObjectHideFlags: 0");
        L("  serializedVersion: 2");
        L("  m_Modification:");
        L("    serializedVersion: 3");
        L($"    m_TransformParent: {{fileID: {N(father)}}}");
        L("    m_Modifications:");
        foreach (var m in mods)
        {
            L($"    - target: {Source(m.Target)}");
            L($"      propertyPath: {m.Property}");
            L($"      value: {m.Value}");
            L("      objectReference: {fileID: 0}");
        }
        if (p.RemovedComponents.Count == 0) L("    m_RemovedComponents: []");
        else
        {
            L("    m_RemovedComponents:");
            foreach (var c in p.RemovedComponents) L($"    - {Source(c)}");
        }
        L("    m_RemovedGameObjects: []");
        L("    m_AddedGameObjects: []");
        L("    m_AddedComponents: []");
        L($"  m_SourcePrefab: {{fileID: 100100000, guid: {p.Guid}, type: 3}}");
        L($"--- !u!4 &{N(transform)} stripped");
        L("Transform:");
        L($"  m_CorrespondingSourceObject: {Source(p.SourceTransform)}");
        L($"  m_PrefabInstance: {{fileID: {N(instance)}}}");
        L("  m_PrefabAsset: {fileID: 0}");
    }

    private static void Header(Action<string> L)
    {
        L("  m_ObjectHideFlags: 0");
        L("  m_CorrespondingSourceObject: {fileID: 0}");
        L("  m_PrefabInstance: {fileID: 0}");
        L("  m_PrefabAsset: {fileID: 0}");
    }

    // ───────────── 클립 ─────────────

    /// <summary>
    /// 애니메이션 클립 YAML: 스프라이트 곡선(<c>m_PPtrCurves</c>)과 위치 곡선(<c>m_PositionCurves</c> + 같은 값의 편집기 곡선, 계단),
    /// 매끄러운 Transform 곡선(<c>m_EulerCurves</c>·<c>m_PositionCurves</c>·<c>m_ScaleCurves</c>)과 값 곡선(<c>m_FloatCurves</c>) — 둘 다 성분마다 편집기 곡선도.
    /// 클립 길이는 <see cref="Clip.Duration"/>이 있으면 그 값, 없으면 마지막 키 + 한 샘플(Unity 규칙)이라 끝 시각을 맞추려면 부르는 쪽이 마지막 키를 끝 − 한 샘플에 둔다.
    /// </summary>
    public static string GenerateClip(Clip clip)
    {
        var sb = new StringBuilder();
        void L(string s) => sb.Append(s).Append('\n');
        float end = 0;
        foreach (var c in clip.Sprites) if (c.Keys.Count > 0) end = Math.Max(end, c.Keys[^1].Time);
        foreach (var c in clip.Positions) if (c.Keys.Count > 0) end = Math.Max(end, c.Keys[^1].Time);
        float stop = clip.Duration ?? end + 1f / clip.SampleRate;
        var vectors = clip.Vectors ?? [];
        var floats = clip.Floats ?? [];
        IEnumerable<VectorCurve> Of(VectorKind kind) => vectors.Where(v => v.Kind == kind);

        L("%YAML 1.1");
        L("%TAG !u! tag:unity3d.com,2011:");
        L("--- !u!74 &7400000");
        L("AnimationClip:");
        Header(L);
        L($"  m_Name: {MiniYaml.QuoteIfNeeded(clip.Name)}");
        L("  serializedVersion: 8");
        L("  m_Legacy: 0");
        L("  m_Compressed: 0");
        L("  m_UseHighQualityCurve: 1");
        L("  m_RotationCurves: []");
        L("  m_CompressedRotationCurves: []");
        WriteVectorCurves(L, "m_EulerCurves", Of(VectorKind.Euler).ToList(), opened: false);
        var smoothPositions = Of(VectorKind.Position).ToList();
        if (clip.Positions.Count == 0 && smoothPositions.Count == 0) L("  m_PositionCurves: []");
        else
        {
            L("  m_PositionCurves:");
            foreach (var c in clip.Positions)
            {
                L("  - curve:");
                L("      serializedVersion: 2");
                L("      m_Curve:");
                foreach (var (t, x, y) in c.Keys)
                {
                    L("      - serializedVersion: 3");
                    L($"        time: {T(t)}");
                    L($"        value: {{x: {F(x)}, y: {F(y)}, z: 0}}");
                    L("        inSlope: {x: Infinity, y: Infinity, z: Infinity}");
                    L("        outSlope: {x: Infinity, y: Infinity, z: Infinity}");
                    L("        tangentMode: 0");
                    L("        weightedMode: 0");
                    L("        inWeight: {x: 0, y: 0, z: 0}");
                    L("        outWeight: {x: 0, y: 0, z: 0}");
                }
                L("      m_PreInfinity: 2");
                L("      m_PostInfinity: 2");
                L("      m_RotationOrder: 4");
                L($"    path: {MiniYaml.QuoteIfNeeded(c.Path)}");
            }
            WriteVectorCurves(L, "m_PositionCurves", smoothPositions, opened: true);
        }
        WriteVectorCurves(L, "m_ScaleCurves", Of(VectorKind.Scale).ToList(), opened: false);
        if (floats.Count == 0) L("  m_FloatCurves: []");
        else
        {
            L("  m_FloatCurves:");
            foreach (var c in floats) WriteFloatCurve(L, c.Path, c.Attribute, c.ClassId, c.Keys, 4, c.ScriptGuid);
        }
        if (clip.Sprites.Count == 0) L("  m_PPtrCurves: []");
        else
        {
            L("  m_PPtrCurves:");
            foreach (var c in clip.Sprites)
            {
                L("  - serializedVersion: 2");
                L("    curve:");
                foreach (var (t, s) in c.Keys)
                {
                    L($"    - time: {T(t)}");
                    L($"      value: {Reference(s)}");
                }
                L("    attribute: m_Sprite");
                L($"    path: {MiniYaml.QuoteIfNeeded(c.Path)}");
                L("    classID: 212");
                L("    script: {fileID: 0}");
                L("    flags: 2");
            }
        }
        L($"  m_SampleRate: {F(clip.SampleRate)}");
        L("  m_WrapMode: 0");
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
        L($"    m_LoopTime: {(clip.Loop ? 1 : 0)}");
        L("    m_LoopBlend: 0");
        L("    m_LoopBlendOrientation: 0");
        L("    m_LoopBlendPositionY: 0");
        L("    m_LoopBlendPositionXZ: 0");
        L("    m_KeepOriginalOrientation: 0");
        L("    m_KeepOriginalPositionY: 1");
        L("    m_KeepOriginalPositionXZ: 0");
        L("    m_HeightFromFeet: 0");
        L("    m_Mirror: 0");
        if (clip.Positions.Count == 0 && vectors.Count == 0 && floats.Count == 0) L("  m_EditorCurves: []");
        else
        {
            L("  m_EditorCurves:");
            foreach (var c in clip.Positions)
                foreach (var (axis, pick) in new (string, Func<(float, float, float), float>)[] { ("x", k => k.Item2), ("y", k => k.Item3), ("z", _ => 0f) })
                {
                    L("  - serializedVersion: 2");
                    L("    curve:");
                    L("      serializedVersion: 2");
                    L("      m_Curve:");
                    foreach (var k in c.Keys)
                    {
                        L("      - serializedVersion: 3");
                        L($"        time: {T(k.Time)}");
                        L($"        value: {F(pick(k))}");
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
                    L($"    attribute: m_LocalPosition.{axis}");
                    L($"    path: {MiniYaml.QuoteIfNeeded(c.Path)}");
                    L("    classID: 4");
                    L("    script: {fileID: 0}");
                    L("    flags: 16");
                }
            foreach (var v in vectors)
            {
                string attribute = v.Kind switch
                {
                    VectorKind.Euler => "localEulerAnglesRaw",
                    VectorKind.Scale => "m_LocalScale",
                    _ => "m_LocalPosition",
                };
                WriteFloatCurve(L, v.Path, attribute + ".x", 4, v.X, v.RotationOrder);
                WriteFloatCurve(L, v.Path, attribute + ".y", 4, v.Y, v.RotationOrder);
                WriteFloatCurve(L, v.Path, attribute + ".z", 4, v.Z, v.RotationOrder);
            }
            foreach (var c in floats) WriteFloatCurve(L, c.Path, c.Attribute, c.ClassId, c.Keys, 4, c.ScriptGuid);
        }
        L("  m_EulerEditorCurves: []");
        L("  m_HasGenericRootTransform: 0");
        L("  m_HasMotionFloatCurves: 0");
        WriteEvents(L, clip.Events);
        return sb.ToString();
    }

    /// <summary>
    /// 벡터 곡선 목록(<paramref name="field"/>). <paramref name="opened"/>면 머리(<c>m_…Curves:</c>)는 이미 썼고 항목만 잇는다.
    /// </summary>
    private static void WriteVectorCurves(Action<string> L, string field, IReadOnlyList<VectorCurve> curves, bool opened)
    {
        if (!opened)
        {
            if (curves.Count == 0)
            {
                L($"  {field}: []");
                return;
            }
            L($"  {field}:");
        }
        foreach (var c in curves)
        {
            System.Diagnostics.Debug.Assert(c.X.Count == c.Y.Count && c.X.Count == c.Z.Count, "벡터 곡선의 x·y·z 키 수가 같아야 함");
            L("  - curve:");
            L("      serializedVersion: 2");
            L("      m_Curve:");
            for (int i = 0; i < c.X.Count; i++)
            {
                CurveKey x = c.X[i], y = c.Y[i], z = c.Z[i];
                L("      - serializedVersion: 3");
                L($"        time: {T(x.Time)}");
                L($"        value: {{x: {F(x.Value)}, y: {F(y.Value)}, z: {F(z.Value)}}}");
                L($"        inSlope: {{x: {F(x.InSlope)}, y: {F(y.InSlope)}, z: {F(z.InSlope)}}}");
                L($"        outSlope: {{x: {F(x.OutSlope)}, y: {F(y.OutSlope)}, z: {F(z.OutSlope)}}}");
                L("        tangentMode: 0");
                L("        weightedMode: 0");
                L("        inWeight: {x: 0, y: 0, z: 0}");
                L("        outWeight: {x: 0, y: 0, z: 0}");
            }
            L("      m_PreInfinity: 2");
            L("      m_PostInfinity: 2");
            L($"      m_RotationOrder: {c.RotationOrder.ToString(CultureInfo.InvariantCulture)}");
            L($"    path: {MiniYaml.QuoteIfNeeded(c.Path)}");
        }
    }

    /// <summary>
    /// 값 곡선 항목 하나(<c>m_FloatCurves</c>·<c>m_EditorCurves</c> 공통 꼴). 탄젠트 모드는 끊긴(broken) 자유 탄젠트, 기울기가 +∞인 쪽은 상수
    /// (Unity 인코딩: 1 | 왼쪽 모드 &lt;&lt; 1 | 오른쪽 모드 &lt;&lt; 5, 상수 = 3 — 양쪽 상수면 103).
    /// </summary>
    private static void WriteFloatCurve(Action<string> L, string path, string attribute, int classId, IReadOnlyList<CurveKey> keys, int rotationOrder, string? scriptGuid = null)
    {
        L("  - serializedVersion: 2");
        L("    curve:");
        L("      serializedVersion: 2");
        L("      m_Curve:");
        foreach (var k in keys)
        {
            int mode = 1 | (float.IsInfinity(k.InSlope) ? 3 << 1 : 0) | (float.IsInfinity(k.OutSlope) ? 3 << 5 : 0);
            L("      - serializedVersion: 3");
            L($"        time: {T(k.Time)}");
            L($"        value: {F(k.Value)}");
            L($"        inSlope: {F(k.InSlope)}");
            L($"        outSlope: {F(k.OutSlope)}");
            L($"        tangentMode: {mode.ToString(CultureInfo.InvariantCulture)}");
            L("        weightedMode: 0");
            L("        inWeight: 0");
            L("        outWeight: 0");
        }
        L("      m_PreInfinity: 2");
        L("      m_PostInfinity: 2");
        L($"      m_RotationOrder: {rotationOrder.ToString(CultureInfo.InvariantCulture)}");
        L($"    attribute: {MiniYaml.QuoteIfNeeded(attribute)}");
        L($"    path: {MiniYaml.QuoteIfNeeded(path)}");
        L($"    classID: {classId.ToString(CultureInfo.InvariantCulture)}");
        L(scriptGuid is null ? "    script: {fileID: 0}" : $"    script: {{fileID: {N(MonoScriptFileId)}, guid: {scriptGuid}, type: 3}}");
        L("    flags: 0");
    }

    // ───────────── Animator Controller ─────────────

    /// <summary>Animator Controller YAML: 레이어 하나(Base Layer)에 상태마다 클립, 첫 상태가 기본. 상태 사이 전환은 없다(코드·Unity에서 정함).</summary>
    public static string GenerateController(string name, IReadOnlyList<State> states)
    {
        var sb = new StringBuilder();
        void L(string s) => sb.Append(s).Append('\n');
        long machine = Id("statemachine", name);
        long[] ids = states.Select((s, i) => Id("state", i.ToString(CultureInfo.InvariantCulture) + "/" + s.Name)).ToArray();
        L("%YAML 1.1");
        L("%TAG !u! tag:unity3d.com,2011:");
        for (int i = 0; i < states.Count; i++)
        {
            L($"--- !u!1102 &{N(ids[i])}");
            L("AnimatorState:");
            L("  serializedVersion: 6");
            L("  m_ObjectHideFlags: 1");
            L("  m_CorrespondingSourceObject: {fileID: 0}");
            L("  m_PrefabInstance: {fileID: 0}");
            L("  m_PrefabAsset: {fileID: 0}");
            L($"  m_Name: {MiniYaml.QuoteIfNeeded(states[i].Name)}");
            L("  m_Speed: 1");
            L("  m_CycleOffset: 0");
            L("  m_Transitions: []");
            L("  m_StateMachineBehaviours: []");
            L("  m_Position: {x: 50, y: 50, z: 0}");
            L("  m_IKOnFeet: 0");
            L("  m_WriteDefaultValues: 1");
            L("  m_Mirror: 0");
            L("  m_SpeedParameterActive: 0");
            L("  m_MirrorParameterActive: 0");
            L("  m_CycleOffsetParameterActive: 0");
            L("  m_TimeParameterActive: 0");
            L($"  m_Motion: {{fileID: 7400000, guid: {states[i].ClipGuid}, type: 2}}");
            L("  m_Tag: ");
            L("  m_SpeedParameter: ");
            L("  m_MirrorParameter: ");
            L("  m_CycleOffsetParameter: ");
            L("  m_TimeParameter: ");
        }
        L($"--- !u!1107 &{N(machine)}");
        L("AnimatorStateMachine:");
        L("  serializedVersion: 7");
        L("  m_ObjectHideFlags: 1");
        L("  m_CorrespondingSourceObject: {fileID: 0}");
        L("  m_PrefabInstance: {fileID: 0}");
        L("  m_PrefabAsset: {fileID: 0}");
        L("  m_Name: Base Layer");
        if (states.Count == 0) L("  m_ChildStates: []");
        else
        {
            L("  m_ChildStates:");
            for (int i = 0; i < states.Count; i++)
            {
                L("  - serializedVersion: 1");
                L($"    m_State: {{fileID: {N(ids[i])}}}");
                L($"    m_Position: {{x: {200 + 40 * (i % 2)}, y: {60 * i}, z: 0}}");
            }
        }
        L("  m_ChildStateMachines: []");
        L("  m_AnyStateTransitions: []");
        L("  m_EntryTransitions: []");
        L("  m_StateMachineTransitions: {}");
        L("  m_StateMachineBehaviours: []");
        L("  m_AnyStatePosition: {x: 50, y: 20, z: 0}");
        L("  m_EntryPosition: {x: 50, y: 120, z: 0}");
        L("  m_ExitPosition: {x: 800, y: 120, z: 0}");
        L("  m_ParentStateMachinePosition: {x: 800, y: 20, z: 0}");
        L($"  m_DefaultState: {{fileID: {(states.Count == 0 ? "0" : N(ids[0]))}}}");
        L("--- !u!91 &9100000");
        L("AnimatorController:");
        Header(L);
        L($"  m_Name: {MiniYaml.QuoteIfNeeded(name)}");
        L("  serializedVersion: 6");
        L("  m_AnimatorParameters: []");
        L("  m_AnimatorLayers:");
        L("  - serializedVersion: 5");
        L("    m_Name: Base Layer");
        L($"    m_StateMachine: {{fileID: {N(machine)}}}");
        L("    m_Mask: {fileID: 0}");
        L("    m_Motions: []");
        L("    m_Behaviours: []");
        L("    m_BlendingMode: 0");
        L("    m_SyncedLayerIndex: -1");
        L("    m_DefaultWeight: 0");
        L("    m_IKPass: 0");
        L("    m_SyncedLayerAffectsTiming: 0");
        L("    m_Controller: {fileID: 9100000}");
        L("  m_EvaluateTransitionsOnStart: 1");
        return sb.ToString();
    }

    // ───────────── 메타·쓰기 ─────────────

    /// <summary>네이티브 에셋 메타(클립 7400000, Controller 9100000).</summary>
    public static string NativeMeta(string guid, long mainObjectFileId) =>
        "fileFormatVersion: 2\n" +
        $"guid: {guid}\n" +
        "NativeFormatImporter:\n" +
        "  externalObjects: {}\n" +
        $"  mainObjectFileID: {mainObjectFileId.ToString(CultureInfo.InvariantCulture)}\n" +
        "  userData: \n" +
        "  assetBundleName: \n" +
        "  assetBundleVariant: \n";

    /// <summary>프리팹 메타.</summary>
    public static string PrefabMeta(string guid) =>
        "fileFormatVersion: 2\n" +
        $"guid: {guid}\n" +
        "PrefabImporter:\n" +
        "  externalObjects: {}\n" +
        "  userData: \n" +
        "  assetBundleName: \n" +
        "  assetBundleVariant: \n";

    /// <summary>글 에셋(<c>.bytes</c> — TextAsset, 메인 오브젝트 4900000) 메타.</summary>
    public static string TextMeta(string guid) =>
        "fileFormatVersion: 2\n" +
        $"guid: {guid}\n" +
        "TextScriptImporter:\n" +
        "  externalObjects: {}\n" +
        "  userData: \n" +
        "  assetBundleName: \n" +
        "  assetBundleVariant: \n";

    /// <summary>관리 플러그인(DLL) 메타: 모든 플랫폼에서 씀(편집기 포함).</summary>
    public static string PluginMeta(string guid) =>
        "fileFormatVersion: 2\n" +
        $"guid: {guid}\n" +
        "PluginImporter:\n" +
        "  externalObjects: {}\n" +
        "  serializedVersion: 2\n" +
        "  iconMap: {}\n" +
        "  executionOrder: {}\n" +
        "  defineConstraints: []\n" +
        "  isPreloaded: 0\n" +
        "  isOverridable: 0\n" +
        "  isExplicitlyReferenced: 0\n" +
        "  validateReferences: 1\n" +
        "  platformData:\n" +
        "  - first:\n" +
        "      Any: \n" +
        "    second:\n" +
        "      enabled: 1\n" +
        "      settings: {}\n" +
        "  - first:\n" +
        "      Editor: Editor\n" +
        "    second:\n" +
        "      enabled: 0\n" +
        "      settings:\n" +
        "        DefaultValueInitialized: true\n" +
        "  userData: \n" +
        "  assetBundleName: \n" +
        "  assetBundleVariant: \n";

    /// <summary>
    /// <paramref name="path"/>의 guid: <c>.meta</c>가 있으면 그 guid(Unity에서 가리킨 참조 유지), 없으면 새 guid로 <paramref name="meta"/>를 쓴다.
    /// 에셋을 쓰기 전에 불러 서로 가리킬 guid를 먼저 정한다.
    /// </summary>
    public static string EnsureMeta(string path, Func<string, string> meta)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var metaPath = UnityMeta.GetMetaPath(path);
        if (File.Exists(metaPath) && UnityMeta.TryRead(metaPath)?.Guid is { Length: > 0 } guid) return guid;
        guid = UnityMeta.NewGuid();
        AtomicFile.WriteText(metaPath, meta(guid));
        return guid;
    }

    /// <summary>내용이 다를 때만 쓴다(같으면 Unity가 다시 가져오지 않게).</summary>
    public static void WriteIfChanged(string path, string text)
    {
        if (!File.Exists(path) || File.ReadAllText(path) != text) AtomicFile.WriteText(path, text);
    }

    // ───────────── 값 ─────────────

    private static string Reference(SpriteLibraryAssetWriter.SpriteRef? sprite)
        => sprite is null || sprite.Guid.Length == 0
            ? "{fileID: 0}"
            : $"{{fileID: {sprite.FileId.ToString(CultureInfo.InvariantCulture)}, guid: {sprite.Guid}, type: 3}}";

    private static string N(long v) => v.ToString(CultureInfo.InvariantCulture);

    private static string F(float v)
    {
        if (float.IsPositiveInfinity(v)) return "Infinity";
        if (MathF.Abs(v) < 1e-7f) return "0";
        return v.ToString("0.#######", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// 키 시각(초): 읽으면 같은 float이 되는 가장 짧은 글자(프레임 시각 f / fps를 반올림해 늘리면 그 시각에 샘플한 Animation 창·SampleAnimation이
    /// 계단 키(스프라이트·켜짐)를 앞 프레임 값으로 읽음).
    /// </summary>
    private static string T(float v) => MathF.Abs(v) < 1e-5f ? F(v) : v.ToString(CultureInfo.InvariantCulture);

    /// <summary>경로·종류에서 계산한 오브젝트 fileID(FNV-1a 64비트, 양수, 작은 예약 값 피함).</summary>
    internal static long Id(string kind, string path)
    {
        ulong h = 14695981039346656037UL;
        foreach (var b in Encoding.UTF8.GetBytes(kind + "\n" + path))
        {
            h ^= b;
            h *= 1099511628211UL;
        }
        return (long)(h & 0x3FFFFFFFFFFFFFFFUL) | 0x1000000000L;
    }
}
