using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Chickxel.Core.IO;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Animation;

/// <summary>애니메이션 엔진 내보내기의 VFX 안내 종류(화면 글은 UI가 언어별로 고른다).</summary>
public enum AnimVfxExportNoteKind
{
    /// <summary>VFX 엔진 내보내기의 안내(<see cref="AnimVfxExportNote.Vfx"/>).</summary>
    Vfx,
    /// <summary>오브젝트(또는 부모)가 꺼지면 엔진에서는 VFX가 남은 파티클까지 바로 사라진다(우리는 방출만 멈추고 남은 것이 사라짐).</summary>
    HiddenWithOwner,
    /// <summary>Unity: 파티클은 플레이 모드에서만 움직인다(Animation 창에서 시간을 옮겨 보면 멈춘 모습).</summary>
    UnityPlayMode,
    /// <summary>Unity 치킥셀 런타임: 플레이 모드에서 치킥셀과 같게 돌고, Animation 창에서는 시간을 앞으로 옮길 때만 대강 보인다(뒤로 옮기면 처음부터).</summary>
    UnityRuntime,
    /// <summary>Unity 치킥셀 런타임: 잔상 방출기(<see cref="AnimVfxExportNote.Vfx"/>의 방출기)는 주인 스프라이트 텍스처가 Read/Write여야 보인다.</summary>
    ActorReadable,
    /// <summary>Godot에는 아직 치킥셀 런타임이 없어 픽셀 프레임으로 내보낸다.</summary>
    GodotNoRuntime,
    /// <summary>Godot: VFX를 켜고 끄는 것은 AnimationPlayer 메서드 트랙이라 재생할 때만 된다(편집기에서 시간을 옮겨 보면 안 됨).</summary>
    GodotMethodTracks,
    /// <summary>Godot: 거리 방출(<see cref="AnimVfxExportNote.Vfx"/>의 방출기)을 이 애니메이션에서 붙는 점이 움직인 평균 빠르기로 초당 방출로 바꿨다.</summary>
    DistanceAsTime,
}

/// <summary>애니메이션 엔진 내보내기 안내 하나: VFX 이름(효과 이름 또는 VFX 오브젝트 이름, 장면 전체면 빈칸), 종류, VFX 내보내기 안내(종류가 Vfx일 때).</summary>
public sealed record AnimVfxExportNote(string Name, AnimVfxExportNoteKind Kind, VfxExportNote? Vfx = null);

// VFX(효과 AnimEffectKind.Vfx·VFX 오브젝트) → 엔진: VFX마다 VFX 내보내기로 {name}_VFX 폴더에 따로 쓰고(이름 = 효과·오브젝트 id라 다시 내보내도 같음),
// 장면에는 주인 오브젝트의 맨 앞 자식으로 넣는다(Unity Nested Prefab, Godot 씬 인스턴스). 때:
//  - 효과: From에 켜고(Unity m_IsActive — playOnAwake로 처음부터, Godot VFX AnimationPlayer play), To + 1에 방출을 멈추고(Unity
//    EmissionModule.enabled·TrailRenderer m_Emitting, Godot set_emitting(false)·리본 emitting), 남은 것이 사라지는 시간 뒤에 끈다.
//  - VFX 오브젝트: 처음 보이는 프레임부터 남은 것이 사라질 때까지 노드를 켜 두고(VfxSpan), 켜짐(부모 포함)이 바뀌는 프레임에 방출을 켜고 끈다.
public static partial class AnimEngineExport
{
    /// <summary>VFX를 넣는 폴더 이름 꼬리(<c>{name}_VFX</c>).</summary>
    private const string VfxFolderSuffix = "_VFX";

    /// <summary>장면에 넣는 VFX 하나: 효과(애니메이션 하나에만) 또는 VFX 오브젝트(모든 애니메이션).</summary>
    private sealed class VfxPart(VfxEffect fx, string file, string ownerId, AnimEffect? effect, int action, string label)
    {
        public VfxEffect Fx { get; } = fx;
        /// <summary>VFX 파일 이름(확장자 없이 — 효과·오브젝트 id).</summary>
        public string File { get; } = file;
        /// <summary>붙는 오브젝트(효과의 주인 또는 VFX 오브젝트 자신).</summary>
        public string OwnerId { get; } = ownerId;
        public AnimEffect? Effect { get; } = effect;
        /// <summary>효과가 든 애니메이션 번호(VFX 오브젝트는 −1).</summary>
        public int Action { get; } = action;
        public string Label { get; } = label;
        /// <summary>주인 아래 노드 이름(엔진마다 정함).</summary>
        public string NodeName { get; set; } = "";
        public UnityVfxPrefab? Unity { get; set; }
        public GodotVfxScene? Godot { get; set; }
        /// <summary>픽셀 프레임으로 구운 것(<see cref="AnimVfxMode.Pixels"/>일 때만).</summary>
        public VfxPixels? Pixels { get; set; }
        /// <summary>치킥셀 런타임으로 쓴 것(<see cref="AnimVfxMode.Runtime"/>, Unity일 때만).</summary>
        public VfxRuntimeAsset? Runtime { get; set; }
    }

    /// <summary>장면의 VFX들(VFX 오브젝트 → 애니메이션 차례대로 효과). 켜진 효과만, 주인이 있는 것만.</summary>
    private static List<VfxPart> VfxParts(AnimScene scene)
    {
        var parts = new List<VfxPart>();
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var o in scene.Objects)
            if (o.Vfx is { } fx)
                parts.Add(new VfxPart(fx, ProjectExport.Unique(files, "obj_" + ProjectExport.CleanFileName(o.Id)), o.Id, null, -1, o.Name));
        for (int a = 0; a < scene.Actions.Count; a++)
            foreach (var e in scene.Actions[a].Effects)
                if (e is { Kind: AnimEffectKind.Vfx, Enabled: true, Vfx: { } fx } && scene.Find(e.ObjectId) is not null)
                    parts.Add(new VfxPart(fx, ProjectExport.Unique(files, "fx_" + ProjectExport.CleanFileName(e.Id)), e.ObjectId, e, a, fx.Name));
        return parts;
    }

    private static string VfxFolder(string folder, string name) => Path.Combine(folder, name + VfxFolderSuffix);

    /// <summary>
    /// VFX 파일 경로(Unity는 .meta까지): 치킥셀 런타임이면 런타임 한 벌과 VFX마다 효과 이진 파일, 엔진 파티클이면 VFX 내보내기 파일, 픽셀 프레임이면 VFX마다 아틀라스 PNG.
    /// </summary>
    private static IEnumerable<string> VfxOutputPaths(AnimScene scene, string folder, string name, AnimEngine engine, AnimVfxMode mode)
    {
        mode = EffectiveVfxMode(engine, mode);
        if (mode == AnimVfxMode.Runtime)
        {
            foreach (var f in RuntimeOutputPaths(scene, folder, name)) yield return f;
            yield break;
        }
        var sub = VfxFolder(folder, name);
        foreach (var p in VfxParts(scene))
        {
            if (mode == AnimVfxMode.Pixels)
            {
                var png = PixelSheetPath(sub, p);
                yield return png;
                if (engine == AnimEngine.Unity) yield return UnityMeta.GetMetaPath(png);
            }
            else if (engine == AnimEngine.Godot)
                foreach (var f in VfxGodotExport.OutputPaths(GodotEffect(scene, p).Fx, sub, p.File)) yield return f;
            else
                foreach (var f in VfxUnityExport.OutputPaths(p.Fx, sub, p.File))
                {
                    yield return f;
                    yield return UnityMeta.GetMetaPath(f);
                }
        }
    }

    /// <summary>
    /// 다른 VFX 방식으로 써 두었던 VFX 파일(이번에 쓴 <paramref name="written"/>에 없는 것 — Unity <c>.meta</c>, Godot <c>.import</c>까지)을 지우고,
    /// VFX 폴더가 비면 폴더(Unity는 폴더 <c>.meta</c>도)를 지운다. 치킥셀 런타임 한 벌(다른 내보내기도 씀)은 두고 VFX 폴더의 효과 파일만 지운다.
    /// </summary>
    private static void DeleteOtherVfxMode(AnimScene scene, string folder, string name, AnimEngine engine, AnimVfxMode mode, IReadOnlyList<string> written)
    {
        var keep = new HashSet<string>(written, StringComparer.OrdinalIgnoreCase);
        var runtime = UnityRuntimeFolder(folder);
        foreach (var other in Enum.GetValues<AnimVfxMode>())
        {
            if (EffectiveVfxMode(engine, other) == mode) continue;
            foreach (var path in VfxOutputPaths(scene, folder, name, engine, other))
            {
                if (keep.Contains(path) || path.StartsWith(runtime, StringComparison.OrdinalIgnoreCase)) continue;
                File.Delete(path);
                if (engine == AnimEngine.Godot) File.Delete(path + ".import");
            }
        }
        var sub = VfxFolder(folder, name);
        if (Directory.Exists(sub) && !Directory.EnumerateFileSystemEntries(sub).Any())
        {
            Directory.Delete(sub);
            if (engine == AnimEngine.Unity) File.Delete(UnityMeta.GetMetaPath(sub));
        }
    }

    /// <summary>
    /// 엔진으로 옮기며 VFX가 달라지는 점: VFX마다 엔진 내보내기 안내(Godot "AnimationPlayer가 켬"은 여기서는 애니메이션이 켜므로 뺌),
    /// 오브젝트·부모가 VFX가 남아 있는 동안 꺼지는 것, 미리 보는 법. VFX가 없거나 픽셀 프레임(<see cref="AnimVfxMode.Pixels"/> — 치킥셀 그대로)이면 빈 목록.
    /// 치킥셀 런타임(<see cref="AnimVfxMode.Runtime"/>)은 잔상 방출기의 Read/Write 안내와 미리 보는 법(Godot는 아직 없어 픽셀 프레임으로 — 그 안내만).
    /// </summary>
    public static IReadOnlyList<AnimVfxExportNote> VfxNotes(AnimScene scene, AnimEngine engine, AnimVfxMode mode = AnimVfxMode.Runtime)
    {
        var notes = new List<AnimVfxExportNote>();
        var parts = VfxParts(scene);
        if (parts.Count == 0) return notes;
        if (mode == AnimVfxMode.Runtime && engine == AnimEngine.Godot)
        {
            notes.Add(new AnimVfxExportNote("", AnimVfxExportNoteKind.GodotNoRuntime));
            return notes;
        }
        if (mode == AnimVfxMode.Pixels) return notes;
        if (mode == AnimVfxMode.Runtime)
        {
            foreach (var p in parts)
                foreach (var e in p.Fx.Emitters)
                    if (e.Enabled && e.Texture == VfxBuiltinTextures.Actor)
                        notes.Add(new AnimVfxExportNote(p.Label, AnimVfxExportNoteKind.ActorReadable, new VfxExportNote(VfxExportNoteKind.ActorSkipped, e.Name)));
        }
        else
            foreach (var p in parts)
            {
                var converted = engine == AnimEngine.Godot ? GodotEffect(scene, p).Converted : [];
                foreach (var n in engine == AnimEngine.Godot ? VfxGodotExport.Notes(p.Fx) : VfxUnityExport.Notes(p.Fx))
                {
                    if (n.Kind == VfxExportNoteKind.AnimationPlayerStarts) continue;
                    bool timed = n.Kind == VfxExportNoteKind.DistanceIgnored && converted.Contains(n.Emitter);
                    notes.Add(new AnimVfxExportNote(p.Label, timed ? AnimVfxExportNoteKind.DistanceAsTime : AnimVfxExportNoteKind.Vfx, n));
                }
            }
        var scenes = new Dictionary<int, AnimScene>();
        AnimScene Of(int action) => action == scene.ActiveAction || action < 0 ? scene
            : scenes.TryGetValue(action, out var s) ? s : scenes[action] = scene.WithAction(action);
        foreach (var p in parts)
        {
            bool hidden = p.Action >= 0
                ? HiddenEarly(Of(p.Action), p)
                : Enumerable.Range(0, scene.Actions.Count).Any(a => HiddenEarly(Of(a), p));
            if (hidden) notes.Add(new AnimVfxExportNote(p.Label, AnimVfxExportNoteKind.HiddenWithOwner));
        }
        notes.Add(new AnimVfxExportNote("", mode == AnimVfxMode.Runtime ? AnimVfxExportNoteKind.UnityRuntime
            : engine == AnimEngine.Godot ? AnimVfxExportNoteKind.GodotMethodTracks : AnimVfxExportNoteKind.UnityPlayMode));
        return notes;
    }

    /// <summary>VFX가 남아 있는 동안 엔진 노드가 꺼지는지(효과: 주인·부모, VFX 오브젝트: 부모 — 자기 켜짐은 방출만 바꿈).</summary>
    private static bool HiddenEarly(AnimScene scene, VfxPart p)
    {
        if (scene.Find(p.OwnerId) is not { } owner) return false;
        double start, end;
        AnimObject? from;
        if (p.Effect is { } e)
        {
            (start, end, from) = (e.From, e.To + 1 + e.TailFrames(scene.Fps), owner);
        }
        else
        {
            if (scene.VfxSpan(owner) is not { } span) return false;
            (start, end, from) = (span.Start, span.End, scene.Find(owner.ParentId));
        }
        if (from is null) return false;
        return ChainFrames(scene, from).Any(f => f >= start && f < end && !scene.IsShown(from, f));
    }

    /// <summary>오브젝트와 부모 사슬의 켜짐이 바뀔 수 있는 프레임(0과 켜짐 키 프레임, 차례대로 하나씩).</summary>
    private static List<int> ChainFrames(AnimScene scene, AnimObject o)
    {
        var frames = new SortedSet<int> { 0 };
        var seen = new HashSet<string>();
        for (var p = o; p is not null && seen.Add(p.Id); p = scene.Find(p.ParentId))
            if (p.TrackOf(AnimProperty.Active) is { } t)
                foreach (var k in t.Keys)
                    if (k.Frame > 0) frames.Add(k.Frame);
        return [.. frames];
    }

    /// <summary>
    /// 애니메이션 하나에서 VFX의 때(프레임): 노드를 켜는 때·끄는 때(효과만 — VFX 오브젝트는 노드 켜짐을 따름, 끝까지면 무한대),
    /// 방출이 바뀌는 때(처음 것이 시작 — 켜짐). 이 애니메이션에 없으면 null.
    /// </summary>
    private static (double On, double Off, List<(double Frame, bool Emit)> Emission)? VfxTiming(AnimScene scene, VfxPart p, int action)
    {
        if (p.Effect is { } e)
        {
            if (p.Action != action) return null;
            return (e.From, e.To + 1 + e.TailFrames(scene.Fps), [(e.From, true), (e.To + 1, false)]);
        }
        if (scene.Find(p.OwnerId) is not { } o || scene.VfxSpan(o) is not { } span) return null;
        var emission = new List<(double, bool)>();
        foreach (int f in ChainFrames(scene, o))
        {
            if (f < span.Start) continue;
            bool on = scene.IsShown(o, f);
            if (emission.Count == 0 ? on : emission[^1].Item2 != on) emission.Add((f, on));
        }
        return (span.Start, span.End, emission);
    }

    /// <summary>
    /// 노드 켜짐이 바뀌는 키(<see cref="ActiveKeys(AnimObject)"/>와 같음). VFX 오브젝트는 자기 켜짐이 방출만 바꾸고 남은 파티클이 사라질 때까지
    /// 노드를 켜 두어야 하므로 켜짐 ∪ VFX가 사는 동안(<see cref="AnimScene.VfxSpan"/>).
    /// </summary>
    private static List<(int Frame, bool On)>? ActiveKeys(AnimScene scene, AnimObject o)
    {
        if (o.Vfx is null || scene.VfxSpan(o) is not { } span) return ActiveKeys(o);
        var keys = new List<(int Frame, bool On)>();
        int length = Length(scene);
        for (int f = 0; f <= length; f++)
        {
            bool on = NodeActiveAt(scene, o, f, span);
            if (keys.Count == 0 || keys[^1].On != on) keys.Add((f, on));
        }
        return keys.Count > 1 ? keys : null;
    }

    /// <summary>프레임 <paramref name="f"/>에 엔진 노드가 켜져 있는지(VFX 오브젝트는 VFX가 사는 동안도).</summary>
    private static bool NodeActiveAt(AnimScene scene, AnimObject o, int f)
        => o.Vfx is not null && scene.VfxSpan(o) is { } span ? NodeActiveAt(scene, o, f, span) : o.IsActiveAt(f);

    private static bool NodeActiveAt(AnimScene scene, AnimObject o, int f, (int Start, double End) span)
        => o.IsActiveAt(f) || (f >= span.Start && f < span.End);

    /// <summary>
    /// 회전을 따르지 않는 효과의 반대 회전(도, 엔진 z — 반시계 +): 주인의 세계 회전(<see cref="AnimVfxRenderer"/>와 같은 잼)을 프레임마다
    /// 이어 붙인 값(±180°를 넘어도 끊기지 않게). Unity 자식 회전 = −값, Godot 자식 회전 = 값(시계 + 라디안으로).
    /// </summary>
    private static double[] OwnerTurns(AnimScene scene, AnimObject owner, int length)
    {
        var turns = new double[length + 1];
        for (int f = 0; f <= length; f++)
        {
            var m = scene.WorldMatrix(owner, f);
            double t = -Math.Atan2(-m.M21, m.M22) * (180 / Math.PI);
            if (f > 0) t += Math.Round((turns[f - 1] - t) / 360) * 360;
            turns[f] = t;
        }
        return turns;
    }

    /// <summary>방출 계단(프레임)을 시각(초) 계단으로: 처음 값부터, 바뀌는 때만.</summary>
    private static List<(double Time, bool On)> Seconds(IEnumerable<(double Frame, bool On)> steps, double fps)
        => [.. steps.Select(s => (s.Frame / fps, s.On))];

    /// <summary>시각 <paramref name="t"/>의 계단 값(첫 키 앞은 첫 값).</summary>
    private static bool StepAt(IReadOnlyList<(double Time, bool On)> steps, double t)
    {
        bool on = steps.Count > 0 && steps[0].On;
        foreach (var s in steps)
        {
            if (s.Time > t + 1e-9) break;
            on = s.On;
        }
        return on;
    }

    // ───────────── Unity VFX 프리팹 읽기 ─────────────

    /// <summary>
    /// 써 둔 VFX 프리팹에서 넣을 때 필요한 것: guid, 맨 위 GameObject·Transform, 방출을 켜고 끌 ParticleSystem(맨 위 기준 경로 — 처음부터 방출이 켜진 것만),
    /// 리본 TrailRenderer(경로, 굵기, 레거시 클립의 Emitting 계단 — 없으면 늘 켬), 그리는 컴포넌트(정렬 순서), 레거시 Animation(뺌).
    /// </summary>
    private sealed class UnityVfxPrefab
    {
        public string Guid = "";
        public long RootGameObject, RootTransform;
        public List<(string Path, long Id)> Emitters = [];
        public List<(string Path, long Id, double Width, List<(double Time, bool On)>? Steps)> Trails = [];
        public List<(long Id, int Order)> Renderers = [];
        public List<long> Animations = [];
    }

    private sealed class UnityDoc(int classId, long id)
    {
        public int ClassId = classId;
        public long Id = id;
        public readonly List<string> Lines = [];

        /// <summary>들여쓰기 2칸 필드 값(없으면 null).</summary>
        public string? Field(string name, int indent = 2)
        {
            var prefix = new string(' ', indent) + name + ":";
            foreach (var l in Lines)
                if (l.StartsWith(prefix, StringComparison.Ordinal) && (l.Length == prefix.Length || l[prefix.Length] == ' '))
                    return l[prefix.Length..].Trim();
            return null;
        }

        public long FileId(string name) => Field(name) is { } v && Regex.Match(v, @"fileID: (-?\d+)") is { Success: true } m ? long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
    }

    private static List<UnityDoc> UnityDocs(string text)
    {
        var docs = new List<UnityDoc>();
        UnityDoc? doc = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("--- !u!", StringComparison.Ordinal))
            {
                var m = Regex.Match(line, @"^--- !u!(\d+) &(-?\d+)");
                doc = m.Success ? new UnityDoc(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)) : null;
                if (doc is not null) docs.Add(doc);
                continue;
            }
            doc?.Lines.Add(line);
        }
        return docs;
    }

    /// <summary>YAML 스칼라(따옴표를 풂).</summary>
    private static string YamlText(string value) => MiniYaml.Parse("v: " + value)["v"]?.Text ?? value;

    private static UnityVfxPrefab ReadUnityVfx(string prefab, IReadOnlyList<string> written)
    {
        var info = new UnityVfxPrefab { Guid = UnityMeta.TryRead(UnityMeta.GetMetaPath(prefab))?.Guid ?? "" };
        var docs = UnityDocs(File.ReadAllText(prefab));
        var names = new Dictionary<long, string>();
        var transformOf = new Dictionary<long, long>();
        var father = new Dictionary<long, long>();
        foreach (var d in docs)
        {
            if (d.ClassId == 1) names[d.Id] = YamlText(d.Field("m_Name") ?? "");
            else if (d.ClassId == 4)
            {
                long go = d.FileId("m_GameObject");
                transformOf[go] = d.Id;
                father[d.Id] = d.FileId("m_Father");
                if (father[d.Id] == 0) (info.RootGameObject, info.RootTransform) = (go, d.Id);
            }
        }
        var goOfTransform = transformOf.ToDictionary(kv => kv.Value, kv => kv.Key);
        string PathOf(long go)
        {
            var parts = new List<string>();
            for (long t = transformOf.GetValueOrDefault(go); t != 0 && t != info.RootTransform; t = father.GetValueOrDefault(t))
                parts.Insert(0, names.GetValueOrDefault(goOfTransform.GetValueOrDefault(t), ""));
            return string.Join('/', parts);
        }

        // 리본 레거시 클립: 경로마다 m_Emitting 계단
        var steps = new Dictionary<string, List<(double, bool)>>(StringComparer.Ordinal);
        if (written.FirstOrDefault(f => f.EndsWith(ProjectExport.ClipExtension, StringComparison.OrdinalIgnoreCase)) is { } clip && File.Exists(clip))
        {
            var keys = new List<(double, bool)>();
            double time = 0;
            foreach (var raw in File.ReadAllLines(clip))
            {
                var l = raw.Trim();
                if (l.StartsWith("time: ", StringComparison.Ordinal)) time = double.Parse(l[6..], CultureInfo.InvariantCulture);
                else if (l.StartsWith("value: ", StringComparison.Ordinal) && raw.StartsWith("        ", StringComparison.Ordinal))
                    keys.Add((time, double.Parse(l[7..], CultureInfo.InvariantCulture) >= 0.5));
                else if (l.StartsWith("path: ", StringComparison.Ordinal) && raw.StartsWith("    path", StringComparison.Ordinal))
                {
                    steps[YamlText(l[6..])] = keys;
                    keys = [];
                }
            }
        }

        foreach (var d in docs)
        {
            long go = d.FileId("m_GameObject");
            switch (d.ClassId)
            {
                case 198 when go != info.RootGameObject:
                    // EmissionModule: 아래 enabled
                    int i = d.Lines.IndexOf("  EmissionModule:");
                    if (i >= 0 && d.Lines.Skip(i + 1).FirstOrDefault(l => l.StartsWith("    enabled:", StringComparison.Ordinal)) is { } en && en.EndsWith(" 1", StringComparison.Ordinal))
                        info.Emitters.Add((PathOf(go), d.Id));
                    break;
                case 199 when d.Field("m_Enabled") == "1":
                    info.Renderers.Add((d.Id, int.Parse(d.Field("m_SortingOrder") ?? "0", CultureInfo.InvariantCulture)));
                    break;
                case 96:
                    info.Renderers.Add((d.Id, int.Parse(d.Field("m_SortingOrder") ?? "0", CultureInfo.InvariantCulture)));
                    var path = PathOf(go);
                    info.Trails.Add((path, d.Id, double.Parse(d.Field("widthMultiplier", 4) ?? "1", CultureInfo.InvariantCulture), steps.GetValueOrDefault(path)));
                    break;
                case 111:
                    info.Animations.Add(d.Id);
                    break;
            }
        }
        return info;
    }

    /// <summary>VFX를 Unity 프리팹으로 쓰고 읽어 둔다.</summary>
    private static List<VfxPart> WriteUnityVfx(AnimScene scene, string folder, string name)
    {
        var parts = VfxParts(scene);
        var sub = VfxFolder(folder, name);
        foreach (var p in parts)
        {
            var written = VfxUnityExport.Write(p.Fx, sub, p.File);
            p.Unity = ReadUnityVfx(Path.Combine(sub, p.File + VfxUnityExport.PrefabExtension), written);
        }
        return parts;
    }

    /// <summary>
    /// 주인 노드에 넣을 VFX 프리팹: 붙는 점(피벗 + 붙는 점, 유닛), 크기(VFX 1px = 장면 1px), 회전을 따르지 않으면 0프레임 반대 회전, 켜짐(효과는 첫 애니메이션
    /// 0프레임에 켜져 있을 때만), 그리는 차례(<paramref name="order"/>부터 VFX 안 차례대로), 리본 굵기, 레거시 Animation 뺌(때는 애니메이션 클립이 정함).
    /// </summary>
    private static UnityAssetWriter.NestedPrefab UnityNested(VfxPart p, AnimScene first, double ppu, int order)
    {
        var u = p.Unity!;
        float k = (float)(p.Fx.PixelsPerUnit / ppu);
        var mods = new List<UnityAssetWriter.Modification>();
        int rank = 0;
        foreach (var (id, _) in u.Renderers.OrderBy(r => r.Order))
            mods.Add(new(id, "m_SortingOrder", (order + rank++).ToString(CultureInfo.InvariantCulture)));
        if (k != 1)
            foreach (var t in u.Trails)
                mods.Add(new(t.Id, "m_Parameters.widthMultiplier", (t.Width * k).ToString("0.#######", CultureInfo.InvariantCulture)));
        var e = p.Effect;
        float rotation = 0;
        if (e is { FollowRotation: false } && first.Find(p.OwnerId) is { } owner) rotation = (float)-OwnerTurns(first, owner, 0)[0];
        var position = e is null ? Vector3.Zero : new Vector3((float)(e.OffsetX / ppu), (float)(-e.OffsetY / ppu), 0);
        bool active = e is null || (p.Action == 0 && e.From <= 0);
        return new UnityAssetWriter.NestedPrefab(p.NodeName, u.Guid, u.RootGameObject, u.RootTransform, position, rotation, k, active, mods, u.Animations);
    }

    /// <summary>애니메이션 하나의 클립에 VFX 곡선을 더한다: 노드 켜짐(효과), 방출(ParticleSystem·TrailRenderer), 회전을 따르지 않으면 반대 회전.</summary>
    private static void UnityVfxCurves(Take take, int action, IReadOnlyList<VfxPart> parts, List<UnityAssetWriter.VectorCurve> vectors, List<UnityAssetWriter.FloatCurve> floats)
    {
        var scene = take.Scene;
        double fps = Fps(scene);
        int length = Length(scene);
        double end = length / fps;
        static UnityAssetWriter.CurveKey Key(double t, bool on) => new((float)t, on ? 1 : 0, float.PositiveInfinity, float.PositiveInfinity);
        static List<UnityAssetWriter.CurveKey> Keys(IEnumerable<(double Time, bool On)> steps)
        {
            var keys = new List<UnityAssetWriter.CurveKey>();
            foreach (var (t, on) in steps)
                if (keys.Count == 0 || (keys[^1].Value >= 0.5f) != on)
                {
                    if (keys.Count > 0 && Math.Abs(keys[^1].Time - t) < 1e-6) keys[^1] = Key(t, on);
                    else keys.Add(Key(keys.Count == 0 ? 0 : t, on));
                }
            return keys;
        }
        foreach (var p in parts)
        {
            if (take.Items.FirstOrDefault(i => i.Object.Id == p.OwnerId) is not { } owner) continue;
            var path = owner.Path + "/" + p.NodeName;
            var timing = VfxTiming(scene, p, action);
            if (p.Effect is { } e)
            {
                // 효과 노드: 이 애니메이션에 없으면 늘 꺼 둠
                var active = new List<(double, bool)> { (0, timing is { On: <= 0 }) };
                if (timing is { } tm)
                {
                    active.Add((tm.On / fps, true));
                    if (tm.Off / fps < end - 1e-9) active.Add((tm.Off / fps, false));
                }
                floats.Add(new UnityAssetWriter.FloatCurve(path, "m_IsActive", 1, Keys(active)));
                if (timing is not null && !e.FollowRotation && scene.Find(p.OwnerId) is { } o)
                {
                    var turns = OwnerTurns(scene, o, length);
                    var z = AnimCurves.Sampled(f => -turns[f], length, fps);
                    // 움직이지 않아도 둔다(프리팹 회전 = 첫 애니메이션 0프레임 반대 회전과 다를 수 있음)
                    if (AnimCurves.IsFlat(z)) z = [z[0] with { Time = 0 }];
                    var flat = AnimCurves.Resample(AnimCurves.Constant(0), [.. z.Select(h => h.Time)]);
                    vectors.Add(new UnityAssetWriter.VectorCurve(path, UnityAssetWriter.VectorKind.Euler, ToUnity(flat), ToUnity(flat), ToUnity(z), UnityRotationOrder));
                }
            }
            if (timing is not { } t || t.Emission.Count == 0) continue;
            var emission = Seconds(t.Emission, fps);
            foreach (var (psPath, _) in p.Unity!.Emitters)
                floats.Add(new UnityAssetWriter.FloatCurve(path + "/" + psPath, "EmissionModule.enabled", 198, Keys(emission)));
            // 리본: VFX 안 때(레거시 클립 계단 — 노드가 켜진 때부터) 그리고 방출
            double on = t.On / fps;
            foreach (var trail in p.Unity.Trails)
            {
                var times = emission.Select(s => s.Time).Concat(trail.Steps?.Select(s => on + s.Time) ?? []).Append(0).Distinct().Order();
                var steps = times.Select(x => (x, StepAt(emission, x) && (trail.Steps is null || StepAt(trail.Steps, x - on)))).ToList();
                floats.Add(new UnityAssetWriter.FloatCurve(trail.Path.Length == 0 ? path : path + "/" + trail.Path, "m_Emitting", 96, Keys(steps)));
            }
        }
    }

    // ───────────── Godot VFX 씬 읽기 ─────────────

    /// <summary>써 둔 VFX 씬에서 넣을 때 필요한 것: 경로, 파티클 노드·리본 노드 이름(맨 위의 자식), AnimationPlayer와 처음 틀 애니메이션 이름.</summary>
    private sealed class GodotVfxScene
    {
        public string Path = "";
        public List<string> Particles = [];
        public List<string> Ribbons = [];
        public string? Player;
        public string? Autoplay;
    }

    private static readonly Regex GodotNodeLine = new(@"^\[node name=""((?:[^""\\]|\\.)*)"" type=""(\w+)"" parent=""\.""\]$", RegexOptions.Compiled);

    private static GodotVfxScene ReadGodotVfx(string tscn)
    {
        var info = new GodotVfxScene { Path = tscn };
        string? type = null;
        foreach (var raw in File.ReadAllLines(tscn))
        {
            if (raw.StartsWith('['))
            {
                type = null;
                var m = GodotNodeLine.Match(raw);
                if (!m.Success) continue;
                var name = m.Groups[1].Value.Replace("\\\"", "\"").Replace("\\\\", "\\");
                type = m.Groups[2].Value;
                if (type == "GPUParticles2D") info.Particles.Add(name);
                else if (type == "Line2D") info.Ribbons.Add(name);
                else if (type == "AnimationPlayer") info.Player = name;
            }
            else if (type == "AnimationPlayer" && raw.StartsWith("autoplay = ", StringComparison.Ordinal))
                info.Autoplay = YamlText(raw["autoplay = ".Length..]);
        }
        return info;
    }

    private static List<VfxPart> WriteGodotVfx(AnimScene scene, string folder, string name)
    {
        var parts = VfxParts(scene);
        var sub = VfxFolder(folder, name);
        foreach (var p in parts)
        {
            VfxGodotExport.Write(GodotEffect(scene, p).Fx, sub, p.File);
            p.Godot = ReadGodotVfx(Path.Combine(sub, p.File + VfxGodotExport.SceneExtension));
        }
        return parts;
    }

    /// <summary>
    /// Godot에 넣을 VFX: Godot에는 움직인 거리로 방출이 없어, 이 장면에서 붙는 점이 방출하는 동안 움직인 평균 빠르기(px/초)만큼 거리 방출을 초당 방출로
    /// 더한 사본(바꾼 방출기 이름들 — 바꿀 것이 없으면 그대로). 효과는 그 애니메이션, VFX 오브젝트는 고른 애니메이션에서 잰다.
    /// </summary>
    private static (VfxEffect Fx, HashSet<string> Converted) GodotEffect(AnimScene scene, VfxPart p)
    {
        var converted = new HashSet<string>(StringComparer.Ordinal);
        var fx = p.Fx;
        if (!fx.Emitters.Any(e => e.Enabled && e.Kind == VfxEmitterKind.Particles && e.RateOverDistance > 0 && !fx.IsSubEmitterTarget(e))) return (fx, converted);
        int action = p.Action >= 0 ? p.Action : scene.ActiveAction;
        var s = action == scene.ActiveAction ? scene : scene.WithAction(action);
        var copy = fx.Clone();
        foreach (var e in copy.Emitters)
        {
            if (!e.Enabled || e.Kind != VfxEmitterKind.Particles || e.RateOverDistance <= 0 || copy.IsSubEmitterTarget(e)) continue;
            double speed = GodotSpeed(s, p, action, e);
            if (speed <= 1e-6) continue;
            e.Rate = VfxGodotExport.DistanceTimeRate(e, speed);
            e.RateOverDistance = 0;
            converted.Add(e.Name);
        }
        return converted.Count == 0 ? (fx, converted) : (copy, converted);
    }

    /// <summary>방출기 <paramref name="e"/>의 붙는 점 빠르기(방출 모양의 옮김은 회전을 따르면 오브젝트와 함께 돈다 — 칼끝처럼 그 점의 빠르기).</summary>
    private static double GodotSpeed(AnimScene scene, VfxPart p, int action, VfxEmitter e)
    {
        bool follow = p.Effect?.FollowRotation ?? true;
        return AttachSpeed(scene, p, action, follow ? e.Shape.OffsetX : 0, follow ? -e.Shape.OffsetY : 0);
    }

    /// <summary>
    /// Godot 미리보기(<see cref="VfxLook.Godot"/>)가 거리 방출을 초당 방출로 바꿀 빠르기(px/초): Godot 내보내기(<see cref="GodotEffect"/>)와 같은 셈 —
    /// 지금 애니메이션에서 효과 <paramref name="effect"/>(또는 VFX 오브젝트 <paramref name="vfxObject"/>)가 붙는 점이 방출하는 동안 움직인 평균 빠르기. 같은 옮김은 한 번만 잰다.
    /// </summary>
    internal static Func<VfxEmitter, double> GodotDistanceSpeeds(AnimScene scene, AnimEffect? effect, AnimObject? vfxObject)
    {
        var p = effect is { Vfx: { } fx }
            ? new VfxPart(fx, "", effect.ObjectId, effect, scene.ActiveAction, fx.Name)
            : new VfxPart(vfxObject!.Vfx!, "", vfxObject.Id, null, -1, vfxObject.Name);
        var known = new Dictionary<(double, double), double>();
        return e =>
        {
            var key = (e.Shape.OffsetX, e.Shape.OffsetY);
            if (!known.TryGetValue(key, out double speed)) known[key] = speed = GodotSpeed(scene, p, scene.ActiveAction, e);
            return speed;
        };
    }

    /// <summary>
    /// 방출하는 동안(장면 길이 안) 붙는 점 + (<paramref name="dx"/>, <paramref name="dy"/>)(오브젝트 그림 px)이 움직인 평균 빠르기
    /// (장면 px/초 — 프레임마다 잰 길이의 합 / 시간).
    /// </summary>
    private static double AttachSpeed(AnimScene scene, VfxPart p, int action, double dx, double dy)
    {
        if (scene.Find(p.OwnerId) is not { } o || VfxTiming(scene, p, action) is not { } t) return 0;
        double fps = Fps(scene);
        int length = Length(scene);
        double ox = o.PivotX + (p.Effect?.OffsetX ?? 0) + dx, oy = o.PivotY + (p.Effect?.OffsetY ?? 0) + dy;
        Vector2 At(int f) { var v = Vector3.Transform(new Vector3((float)ox, (float)oy, 0), scene.WorldMatrix(o, f)); return new Vector2(v.X, v.Y); }
        double distance = 0;
        int frames = 0;
        for (int i = 0; i < t.Emission.Count; i++)
        {
            if (!t.Emission[i].Emit) continue;
            int from = (int)Math.Ceiling(t.Emission[i].Frame), to = (int)Math.Min(length, i + 1 < t.Emission.Count ? t.Emission[i + 1].Frame : length);
            for (int f = from; f < to; f++)
            {
                distance += Vector2.Distance(At(f), At(f + 1));
                frames++;
            }
        }
        return frames == 0 ? 0 : distance / (frames / fps);
    }

    /// <summary>
    /// 주인 노드 아래 VFX 씬 인스턴스: 붙는 점, 회전을 따르지 않으면 0프레임 반대 회전, 효과는 처음에 숨김(첫 애니메이션 0프레임에 켜져 있지 않으면)·
    /// 뒤에 그리면 show_behind_parent. VFX 안 AnimationPlayer의 자동 재생과 리본 방출은 끄고 애니메이션의 메서드 트랙이 켠다.
    /// </summary>
    private static void GodotVfxNode(System.Text.StringBuilder nodes, VfxPart p, string resource, Item owner, AnimScene first)
    {
        var g = p.Godot!;
        var path = owner.Path + "/" + p.NodeName;
        nodes.Append(CultureInfo.InvariantCulture,
            $"[node name={ProjectExport.GodotString(p.NodeName)} parent={ProjectExport.GodotString(owner.Path)} instance=ExtResource(\"{resource}\")]\n");
        if (p.Effect is { } e)
        {
            if (e.OffsetX != 0 || e.OffsetY != 0) nodes.Append(CultureInfo.InvariantCulture, $"position = Vector2({Num(e.OffsetX)}, {Num(e.OffsetY)})\n");
            if (!e.FollowRotation && first.Find(p.OwnerId) is { } o && OwnerTurns(first, o, 0)[0] is var turn && turn != 0)
                nodes.Append(CultureInfo.InvariantCulture, $"rotation = {Num(turn * Math.PI / 180)}\n");
            if (!(p.Action == 0 && e.From <= 0)) nodes.Append("visible = false\n");
            if (!e.Front) nodes.Append("show_behind_parent = true\n");
        }
        nodes.Append('\n');
        if (g.Player is { } player)
            nodes.Append(CultureInfo.InvariantCulture, $"[node name={ProjectExport.GodotString(player)} parent={ProjectExport.GodotString(path)}]\nautoplay = \"\"\n\n");
        foreach (var r in g.Ribbons)
            nodes.Append(CultureInfo.InvariantCulture, $"[node name={ProjectExport.GodotString(r)} parent={ProjectExport.GodotString(path)}]\nemitting = false\n\n");
    }

    /// <summary>
    /// 애니메이션 하나의 VFX 트랙: 효과 노드 visible(이 애니메이션에 없으면 늘 숨김)·반대 회전, 방출이 켜지는 때 VFX AnimationPlayer play(처음 애니메이션)와
    /// 리본 restart, 꺼지는 때 AnimationPlayer stop·파티클 set_emitting(false)·리본 emitting = false.
    /// </summary>
    private static void GodotVfxTracks(Take take, int action, IReadOnlyList<VfxPart> parts,
        Action<string, int, IReadOnlyList<(double Time, double Transition, string Value)>> track,
        Action<string, IReadOnlyList<(double Time, string Method, string Args)>> method)
    {
        var scene = take.Scene;
        double fps = Fps(scene);
        int length = Length(scene);
        double end = length / fps;
        foreach (var p in parts)
        {
            if (take.Items.FirstOrDefault(i => i.Object.Id == p.OwnerId) is not { } owner) continue;
            var path = owner.Path + "/" + p.NodeName;
            var timing = VfxTiming(scene, p, action);
            if (p.Effect is { } e)
            {
                var visible = new List<(double, double, string)> { (0, 1, timing is { On: <= 0 } ? "true" : "false") };
                if (timing is { } tm)
                {
                    if (tm.On > 0) visible.Add((tm.On / fps, 1, "true"));
                    if (tm.Off / fps < end - 1e-9) visible.Add((tm.Off / fps, 1, "false"));
                }
                track(path + ":visible", 1, visible);
                if (timing is not null && !e.FollowRotation && scene.Find(p.OwnerId) is { } o)
                {
                    var turns = OwnerTurns(scene, o, length);
                    var keys = AnimCurves.Sampled(f => turns[f] * Math.PI / 180, length, fps);
                    // 움직이지 않아도 둔다(앞 애니메이션의 반대 회전이 남지 않게)
                    if (AnimCurves.IsFlat(keys)) keys = [keys[0] with { Time = 0 }];
                    track(path + ":rotation", 0, [.. keys.Select(k => (k.Time, 1.0, Num(k.Value)))]);
                }
            }
            if (timing is not { } t || t.Emission.Count == 0) continue;
            var g = p.Godot!;
            var steps = Seconds(t.Emission, fps);
            if (g.Player is { } player)
                method(path + "/" + player, [.. steps.Select(s => s.On ? (s.Time, "play", ProjectExport.GodotString(g.Autoplay ?? "")) : (s.Time, "stop", ""))]);
            var stops = steps.Where(s => !s.On).ToList();
            foreach (var n in g.Particles)
                method(path + "/" + n, [.. stops.Select(s => (s.Time, "set_emitting", "false"))]);
            foreach (var n in g.Ribbons)
                method(path + "/" + n, [.. steps.Select(s => s.On ? (s.Time, "restart", "") : (s.Time, "set", "\"emitting\", false"))]);
        }
    }
}
