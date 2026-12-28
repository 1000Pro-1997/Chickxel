using System.Globalization;
using Chickxel.Core.IO;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Animation;

// VFX → 치킥셀 VFX 런타임(AnimVfxMode.Runtime, Unity): 치킥셀의 파티클 시뮬레이션(ChickxelVfxRuntime.dll — Chickxel.Core의 VFX 파일을 그대로 컴파일한 .NET Standard 2.1 DLL)과
// 그것을 돌리는 컴포넌트 스크립트(ChickxelVfx.cs)를 Unity 프로젝트의 Assets/Chickxel/VfxRuntime에 한 벌 넣고(프로젝트 밖이면 내보내는 폴더 아래 Chickxel/VfxRuntime),
// VFX마다 효과를 이진 꼴({name}_VFX/{VFX 파일 이름}.bytes — VfxBinary)로 쓴다. 프리팹에서는 주인 오브젝트의 자식 노드에 ChickxelVfx 컴포넌트를 달고(붙는 점 = 효과 옮김),
// 애니메이션 클립이 두 필드를 움직인다: phase(효과 시작부터 흐른 초, 시작 전·끝난 뒤 −1 — 줄어들면 처음부터)·emit(방출 1/0).
// 컴포넌트는 플레이할 때 오브젝트의 실제 움직임(Animator가 옮긴 Transform)으로 장면 fps의 작은 걸음마다 시뮬레이션을 걷고(AnimVfxRenderer와 같은 걸음·같은 시드),
// 그 프레임의 픽셀을 스프라이트 한 장으로 그린다 — 치킥셀에서 움직일 때와 같은 픽셀(파티클 크기도 주인의 세계 크기를 따름). 잔상 방출기는 주인 스프라이트의 픽셀을 읽어 쓴다.
public static partial class AnimEngineExport
{
    /// <summary>Unity 프로젝트 안에서 런타임 한 벌을 두는 폴더(Assets 기준 <c>Chickxel/VfxRuntime</c> — 같은 클래스·DLL이 둘이면 Unity가 컴파일하지 못하므로 모든 내보내기가 함께 씀).</summary>
    private static readonly string[] UnityRuntimeFolderName = ["Chickxel", "VfxRuntime"];
    internal const string UnityRuntimeDll = "ChickxelVfxRuntime.dll";
    internal const string UnityRuntimeScript = "ChickxelVfx.cs";
    /// <summary>VFX마다 효과 이진 파일 확장자(Unity TextAsset).</summary>
    private const string RuntimeEffectExtension = ".bytes";
    private const string RuntimeDllResource = "Chickxel.Vfx.Runtime.ChickxelVfxRuntime.dll";
    private const string RuntimeScriptResource = "Chickxel.Vfx.Runtime.ChickxelVfx.cs";

    /// <summary>런타임으로 쓴 VFX 하나: 효과 이진 파일의 guid와 컴포넌트 스크립트의 guid.</summary>
    private sealed record VfxRuntimeAsset(string EffectGuid, string ScriptGuid);

    /// <summary>
    /// 런타임 파일(DLL·스크립트)을 두는 폴더: <paramref name="folder"/>가 Unity 프로젝트(<c>Assets</c>와 나란히 <c>ProjectSettings</c>) 안이면
    /// <c>Assets/Chickxel/VfxRuntime</c>, 아니면 <c>{folder}/Chickxel/VfxRuntime</c>.
    /// </summary>
    internal static string UnityRuntimeFolder(string folder)
    {
        for (var d = new DirectoryInfo(Path.GetFullPath(folder)); d is not null; d = d.Parent)
            if (d.Name.Equals("Assets", StringComparison.OrdinalIgnoreCase) && d.Parent is { } project && Directory.Exists(Path.Combine(project.FullName, "ProjectSettings")))
                return Path.Combine(d.FullName, UnityRuntimeFolderName[0], UnityRuntimeFolderName[1]);
        return Path.Combine(folder, UnityRuntimeFolderName[0], UnityRuntimeFolderName[1]);
    }

    /// <summary>런타임 방식이 쓰는 파일(런타임 한 벌 + VFX마다 효과 이진 파일, .meta까지).</summary>
    private static IEnumerable<string> RuntimeOutputPaths(AnimScene scene, string folder, string name)
    {
        var parts = VfxParts(scene);
        if (parts.Count == 0) yield break;
        var runtime = UnityRuntimeFolder(folder);
        foreach (var file in new[] { UnityRuntimeDll, UnityRuntimeScript })
        {
            var path = Path.Combine(runtime, file);
            yield return path;
            yield return UnityMeta.GetMetaPath(path);
        }
        var sub = VfxFolder(folder, name);
        foreach (var p in parts)
        {
            var path = Path.Combine(sub, p.File + RuntimeEffectExtension);
            yield return path;
            yield return UnityMeta.GetMetaPath(path);
        }
    }

    /// <summary>VFX마다 효과 이진 파일을 쓰고 런타임 한 벌(DLL·스크립트 — 내용이 같으면 다시 쓰지 않음, guid는 그대로)을 둔다.</summary>
    private static List<VfxPart> WriteRuntimeVfx(AnimScene scene, string folder, string name)
    {
        var parts = VfxParts(scene);
        if (parts.Count == 0) return parts;
        var runtime = UnityRuntimeFolder(folder);
        Directory.CreateDirectory(runtime);
        var dllPath = Path.Combine(runtime, UnityRuntimeDll);
        UnityAssetWriter.EnsureMeta(dllPath, UnityAssetWriter.PluginMeta);
        WriteBytesIfChanged(Resource(RuntimeDllResource), dllPath);
        var scriptPath = Path.Combine(runtime, UnityRuntimeScript);
        var scriptGuid = UnityAssetWriter.EnsureMeta(scriptPath, UnityAssetWriter.ScriptMeta);
        UnityAssetWriter.WriteIfChanged(scriptPath, System.Text.Encoding.UTF8.GetString(Resource(RuntimeScriptResource)));

        var sub = VfxFolder(folder, name);
        Directory.CreateDirectory(sub);
        foreach (var p in parts)
        {
            var path = Path.Combine(sub, p.File + RuntimeEffectExtension);
            var guid = UnityAssetWriter.EnsureMeta(path, UnityAssetWriter.TextMeta);
            WriteBytesIfChanged(VfxBinary.Write(p.Fx), path);
            p.Runtime = new VfxRuntimeAsset(guid, scriptGuid);
        }
        return parts;
    }

    private static byte[] Resource(string name)
    {
        using var stream = typeof(AnimEngineExport).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException("리소스가 없습니다: " + name);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    /// <summary>장면에 잔상 방출기(주인 그림을 뜨는 방출기)를 쓰는 VFX가 있는지 — 런타임이 주인 스프라이트 텍스처를 읽어야 한다.</summary>
    private static bool UsesActor(VfxPart p) => p.Fx.Emitters.Any(e => e.Enabled && e.Texture == VfxBuiltinTextures.Actor);

    /// <summary>
    /// 런타임 VFX의 때(애니메이션 하나, 초): 시작(phase 0), 보이는 끝(효과는 To + 1 + 꼬리, VFX 오브젝트는 VfxSpan 끝 — 끝까지면 무한대), 방출 계단.
    /// 이 애니메이션에 없으면 null.
    /// </summary>
    private static (double On, double Off, List<(double Time, bool On)> Emission)? RuntimeTiming(AnimScene scene, VfxPart p, int action)
    {
        if (VfxTiming(scene, p, action) is not { } t) return null;
        double fps = Fps(scene);
        return (t.On / fps, t.Off / fps, Seconds(t.Emission, fps));
    }

    /// <summary>
    /// 프리팹의 런타임 VFX 노드(주인의 자식): 붙는 점(효과 옮김, 유닛), ChickxelVfx 컴포넌트(효과 파일, 시드, 장면 fps·픽셀/유닛, 회전 따름, 보이는 길이, 정렬 순서,
    /// 불투명도·잔상을 가져올 주인 SpriteRenderer, 첫 애니메이션 0프레임의 phase·emit).
    /// </summary>
    private static UnityAssetWriter.Node UnityRuntimeNode(VfxPart p, AnimScene first, double ppu, int order, long? alphaFrom, long? actorFrom)
    {
        var r = p.Runtime!;
        var e = p.Effect;
        var position = e is null ? (0f, 0f) : ((float)(e.OffsetX / ppu), (float)(-e.OffsetY / ppu));
        bool follow = e is null || e.FollowRotation;
        var timing = RuntimeTiming(first, p, 0);
        double life = timing is { } t && double.IsFinite(t.Off) ? t.Off - t.On : -1;
        bool started = timing is { On: <= 0 };
        bool emitting = started && timing is { } tm && StepAt(tm.Emission, 0);
        string I(long v) => v.ToString(CultureInfo.InvariantCulture);
        string F(double v) => v.ToString("0.#######", CultureInfo.InvariantCulture);
        string Ref(long? id) => id is { } v ? $"{{fileID: {I(v)}}}" : "{fileID: 0}";
        var body = new System.Text.StringBuilder();
        body.Append("  m_Enabled: 1\n");
        body.Append("  m_EditorHideFlags: 0\n");
        body.Append($"  m_Script: {{fileID: {I(UnityAssetWriter.MonoScriptFileId)}, guid: {r.ScriptGuid}, type: 3}}\n");
        body.Append("  m_Name: \n");
        body.Append("  m_EditorClassIdentifier: \n");
        body.Append($"  effect: {{fileID: 4900000, guid: {r.EffectGuid}, type: 3}}\n");
        body.Append($"  seed: {I(e?.Seed ?? first.Find(p.OwnerId)?.VfxSeed ?? 1)}\n");
        body.Append($"  fps: {I((int)Fps(first))}\n");
        body.Append($"  pixelsPerUnit: {F(ppu)}\n");
        body.Append($"  followRotation: {(follow ? 1 : 0)}\n");
        body.Append($"  lifeSeconds: {F(life)}\n");
        body.Append("  sortingLayer: 0\n");
        body.Append($"  sortingOrder: {I(order)}\n");
        body.Append($"  alphaFrom: {Ref(alphaFrom)}\n");
        body.Append($"  actorFrom: {Ref(UsesActor(p) ? actorFrom : null)}\n");
        body.Append("  material: {fileID: 0}\n");
        body.Append($"  phase: {(started ? "0" : "-1")}\n");
        body.Append($"  emit: {(emitting ? "1" : "0")}\n");
        var component = new UnityAssetWriter.Component("vfx", 114, "MonoBehaviour", body.ToString());
        return new UnityAssetWriter.Node(p.NodeName, true, position.Item1, position.Item2, false, null, 0, [], Components: [component]);
    }

    /// <summary>
    /// 애니메이션 하나의 클립에 런타임 VFX 곡선을 더한다(VFX마다 늘 — 이 애니메이션에 없으면 phase −1·emit 0 고정):
    /// phase는 시작 전 −1, 시작부터 기울기 1로 올라가고(끝난 뒤는 컴포넌트가 lifeSeconds로 숨김), emit은 방출 계단.
    /// </summary>
    private static void UnityRuntimeCurves(Take take, int action, IReadOnlyList<VfxPart> parts, List<UnityAssetWriter.FloatCurve> floats)
    {
        var scene = take.Scene;
        double end = Length(scene) / Fps(scene);
        foreach (var p in parts)
        {
            if (p.Runtime is not { } r || take.Items.FirstOrDefault(i => i.Object.Id == p.OwnerId) is not { } owner) continue;
            var path = owner.Path + "/" + p.NodeName;
            var timing = RuntimeTiming(scene, p, action);
            var phase = new List<UnityAssetWriter.CurveKey>();
            var emit = new List<UnityAssetWriter.CurveKey>();
            if (timing is not { } t)
            {
                phase.Add(new(0, -1, float.PositiveInfinity, float.PositiveInfinity));
                emit.Add(new(0, 0, float.PositiveInfinity, float.PositiveInfinity));
            }
            else
            {
                // 시작 전은 −1 고정, 시작 키부터 1초에 1씩(마지막 키는 클립 끝) — 되풀이하면 클립이 처음으로 돌아가며 phase가 줄어 다시 시작
                if (t.On > 1e-9) phase.Add(new(0, -1, float.PositiveInfinity, float.PositiveInfinity));
                float on = (float)t.On;
                phase.Add(new(on, 0, float.PositiveInfinity, 1));
                if (end > t.On + 1e-9) phase.Add(new((float)end, (float)(end - t.On), 1, 1));
                foreach (var (time, isOn) in t.Emission)
                {
                    if (emit.Count > 0 && (emit[^1].Value >= 0.5f) == isOn) continue;
                    var key = new UnityAssetWriter.CurveKey((float)time, isOn ? 1 : 0, float.PositiveInfinity, float.PositiveInfinity);
                    if (emit.Count > 0 && Math.Abs(emit[^1].Time - key.Time) < 1e-6) emit[^1] = key;
                    else emit.Add(key);
                }
                if (emit.Count == 0) emit.Add(new(0, 0, float.PositiveInfinity, float.PositiveInfinity));
            }
            floats.Add(new UnityAssetWriter.FloatCurve(path, "phase", 114, phase, r.ScriptGuid));
            floats.Add(new UnityAssetWriter.FloatCurve(path, "emit", 114, emit, r.ScriptGuid));
        }
    }
}
