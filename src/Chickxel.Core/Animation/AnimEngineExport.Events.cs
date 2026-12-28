using System.Globalization;
using System.Text;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;

namespace Chickxel.Core.Animation;

// 이벤트 마커(AnimAction.Events) → 엔진. 마커가 하나도 없으면 아무것도 더하지 않는다(파일·내용 모두 마커가 없던 때와 같음).
//  - Unity: 클립의 m_Events(time = 프레임 ÷ fps). 보통 이벤트는 functionName = 마커 이름을 C# 식별자로 고친 것(UnityFunctionNames), 값은 data(글)·
//    floatParameter·intParameter. 소리 마커는 functionName = PlaySound, objectReferenceParameter = 내보내기 폴더에 복사한 소리 파일의 AudioClip, data = 마커 이름.
//    받는 쪽: 프리팹 맨 위(Animator가 있는 오브젝트)에 다는 {이름}Events.cs — 이름마다 메서드가 있고 EventFired(C# event)·onEvent(UnityEvent)로 이름과
//    AnimationEvent를 알리며, PlaySound는 AudioSource.PlayOneShot으로 튼다.
//  - Godot: 씬 맨 위에 {이름}_events.gd(signal anim_event(event_name, value))를 달고, 메서드 트랙이 emit_anim_event(이름, 값)를 부른다. 소리 마커는
//    AudioStreamPlayer 노드의 오디오 트랙(씬 옆에 복사한 소리 파일), 이름이 있으면 anim_event(이름, 소리 파일 이름)도.
public static partial class AnimEngineExport
{
    /// <summary>Unity 받는 스크립트에서 소리 마커가 부르는 메서드 이름.</summary>
    internal const string UnitySoundFunction = "PlaySound";

    /// <summary>Godot 받는 스크립트의 메서드(메서드 트랙이 부름)와 시그널 이름.</summary>
    internal const string GodotEventMethod = "emit_anim_event", GodotEventSignal = "anim_event";

    /// <summary>Godot 소리 마커를 트는 노드 이름(맨 위 단계 — 오브젝트는 이 이름을 쓰지 못함).</summary>
    private const string GodotSoundPlayerName = "AudioStreamPlayer";

    /// <summary>
    /// 내보낼 이벤트 계획: 받는 스크립트 파일 이름, Unity 클래스·함수 이름(마커 이름 → 함수), 복사할 소리 파일(원본 전체 경로 → 내보낼 파일 이름, 처음 나온 차례).
    /// </summary>
    private sealed class EventPlan
    {
        public required string ScriptFile { get; init; }
        public string ClassName { get; init; } = "";
        public Dictionary<string, string> Functions { get; init; } = new(StringComparer.Ordinal);
        public List<(string Source, string File)> Sounds { get; } = [];

        /// <summary>소리 마커가 가리키는 내보낸 파일의 번호(<see cref="Sounds"/> — 없으면 −1).</summary>
        public int SoundIndex(AnimEvent e) => Sounds.FindIndex(s => string.Equals(s.Source, SoundKey(e.Sound), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>소리 파일을 구별하는 열쇠(전체 경로 — 경로로 쓸 수 없는 글이면 그대로).</summary>
    private static string SoundKey(string sound)
    {
        try { return Path.GetFullPath(sound.Trim()); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return sound.Trim(); }
    }

    /// <summary>내보내는 마커들(애니메이션 차례 → 프레임 차례). 이름 없는 보통 이벤트·파일 없는 소리 마커는 빠진다(<see cref="AnimEvent.Exported"/>).</summary>
    private static IEnumerable<AnimEvent> ExportedEvents(AnimScene scene) => scene.Actions.SelectMany(a => a.Events).Where(e => e.Exported);

    /// <summary>장면의 이벤트 계획(내보낼 마커가 없으면 null).</summary>
    private static EventPlan? PlanEvents(AnimScene scene, string name, AnimEngine engine)
    {
        var events = ExportedEvents(scene).ToList();
        if (events.Count == 0) return null;
        string className = UnityIdentifier(name) + "Events";
        var plan = new EventPlan
        {
            ScriptFile = engine == AnimEngine.Unity ? className + ".cs" : name + "_events.gd",
            ClassName = className,
            Functions = UnityFunctionNames(events.Where(e => e.Kind == AnimEventKind.Event).Select(e => e.Name.Trim()), className),
        };
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in events.Where(e => e.Kind == AnimEventKind.Sound))
        {
            if (plan.SoundIndex(e) >= 0) continue;
            var source = SoundKey(e.Sound);
            // 같은 이름의 다른 파일은 이름 뒤에 숫자(확장자 앞)
            string file = ProjectExport.CleanFileName(Path.GetFileName(source)), stem = Path.GetFileNameWithoutExtension(file), extension = Path.GetExtension(file);
            for (int n = 2; !used.Add(file); n++) file = stem + "_" + n.ToString(CultureInfo.InvariantCulture) + extension;
            plan.Sounds.Add((source, file));
        }
        return plan;
    }

    /// <summary>
    /// 쓰기 전에: 소리 파일이 모두 있고 엔진이 읽는 형식(wav·ogg·mp3)이며 너무 크지 않은지(<see cref="AnimEvent.CheckSoundFile"/>). 아니면 까닭을 적은 <see cref="IOException"/>.
    /// </summary>
    private static void CheckSounds(EventPlan plan)
    {
        foreach (var (source, _) in plan.Sounds)
            switch (AnimEvent.CheckSoundFile(source))
            {
                case AnimSoundFile.NotSound: throw new IOException(DomainStrings.FormatAnimEvent_SoundFormat(path: source));
                case AnimSoundFile.Missing: throw new IOException(DomainStrings.FormatAnimEvent_SoundMissing(path: source));
                case AnimSoundFile.TooLarge: throw new IOException(DomainStrings.FormatAnimEvent_SoundTooLarge(path: source, mb: AnimEvent.MaxSoundBytes >> 20));
            }
    }

    /// <summary>이벤트 때문에 더 쓰는 파일(받는 스크립트, 소리 파일 — Unity는 .meta까지).</summary>
    private static IEnumerable<string> EventOutputPaths(AnimScene scene, string folder, string name, AnimEngine engine)
    {
        if (PlanEvents(scene, name, engine) is not { } plan) yield break;
        foreach (var file in plan.Sounds.Select(s => s.File).Prepend(plan.ScriptFile))
        {
            var path = Path.Combine(folder, file);
            yield return path;
            if (engine == AnimEngine.Unity) yield return UnityMeta.GetMetaPath(path);
        }
    }

    /// <summary>소리 파일을 내보내기 폴더에 복사한다(내용이 같으면 그대로 — 엔진이 다시 가져오지 않게).</summary>
    private static void CopySound(string source, string target)
    {
        if (File.Exists(target) && SameContent(source, target)) return;
        string temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.Copy(source, temporary, overwrite: true);
            // 원본이 읽기 전용이어도 다음에 덮어쓸 수 있게
            File.SetAttributes(temporary, File.GetAttributes(temporary) & ~FileAttributes.ReadOnly);
            FileReplace.Commit(temporary, target);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static bool SameContent(string a, string b)
    {
        if (new FileInfo(a).Length != new FileInfo(b).Length) return false;
        using var x = File.OpenRead(a);
        using var y = File.OpenRead(b);
        Span<byte> p = stackalloc byte[4096], q = stackalloc byte[4096];
        while (true)
        {
            int n = x.ReadAtLeast(p, p.Length, throwOnEndOfStream: false), m = y.ReadAtLeast(q, q.Length, throwOnEndOfStream: false);
            if (n != m || !p[..n].SequenceEqual(q[..m])) return false;
            if (n == 0) return true;
        }
    }

    // ───────────── Unity ─────────────

    /// <summary>C# 예약어(함수 이름으로 쓰지 못함).</summary>
    private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const", "continue", "decimal", "default", "delegate", "do",
        "double", "else", "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int",
        "interface", "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override", "params", "private", "protected",
        "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true",
        "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",
    };

    /// <summary>
    /// 받는 스크립트에서 함수 이름으로 쓰지 않는 이름: Unity가 스스로 부르는 메시지(인자가 다르면 오류), MonoBehaviour가 물려받은 멤버, 스크립트 자신의 멤버.
    /// </summary>
    private static readonly HashSet<string> UnityReservedNames = new(StringComparer.Ordinal)
    {
        // Unity 메시지
        "Awake", "Start", "Update", "FixedUpdate", "LateUpdate", "Reset", "OnEnable", "OnDisable", "OnDestroy", "OnValidate", "OnGUI",
        "OnAnimatorIK", "OnAnimatorMove", "OnApplicationFocus", "OnApplicationPause", "OnApplicationQuit", "OnAudioFilterRead",
        "OnBecameInvisible", "OnBecameVisible", "OnBeforeTransformParentChanged", "OnCanvasGroupChanged", "OnCanvasHierarchyChanged",
        "OnCollisionEnter", "OnCollisionEnter2D", "OnCollisionExit", "OnCollisionExit2D", "OnCollisionStay", "OnCollisionStay2D",
        "OnConnectedToServer", "OnControllerColliderHit", "OnDidApplyAnimationProperties", "OnDisconnectedFromServer", "OnDrawGizmos", "OnDrawGizmosSelected",
        "OnFailedToConnect", "OnFailedToConnectToMasterServer", "OnJointBreak", "OnJointBreak2D", "OnMasterServerEvent",
        "OnMouseDown", "OnMouseDrag", "OnMouseEnter", "OnMouseExit", "OnMouseOver", "OnMouseUp", "OnMouseUpAsButton", "OnNetworkInstantiate",
        "OnParticleCollision", "OnParticleSystemStopped", "OnParticleTrigger", "OnParticleUpdateJobScheduled", "OnPlayerConnected", "OnPlayerDisconnected",
        "OnPostRender", "OnPreCull", "OnPreRender", "OnRectTransformDimensionsChange", "OnRectTransformRemoved", "OnRenderImage", "OnRenderObject",
        "OnSerializeNetworkView", "OnServerInitialized", "OnTransformChildrenChanged", "OnTransformParentChanged",
        "OnTriggerEnter", "OnTriggerEnter2D", "OnTriggerExit", "OnTriggerExit2D", "OnTriggerStay", "OnTriggerStay2D", "OnWillRenderObject",
        // 물려받은 멤버
        "Invoke", "InvokeRepeating", "CancelInvoke", "IsInvoking", "StartCoroutine", "StopCoroutine", "StopAllCoroutines", "print",
        "GetComponent", "GetComponentInChildren", "GetComponentInParent", "GetComponents", "GetComponentsInChildren", "GetComponentsInParent", "TryGetComponent",
        "GetComponentIndex", "CompareTag", "SendMessage", "SendMessageUpwards", "BroadcastMessage", "GetInstanceID", "GetEntityId", "GetHashCode", "Equals",
        "ToString", "GetType", "MemberwiseClone", "Finalize", "ReferenceEquals", "Destroy", "DestroyImmediate", "DestroyObject", "DontDestroyOnLoad",
        "FindObjectOfType", "FindObjectsOfType", "FindObjectsByType", "FindFirstObjectByType", "FindAnyObjectByType", "FindObjectsOfTypeAll", "FindSceneObjectsOfType",
        "Instantiate", "InstantiateAsync", "name", "tag", "transform", "gameObject", "enabled", "isActiveAndEnabled", "hideFlags", "useGUILayout", "runInEditMode",
        "destroyCancellationToken", "didStart", "didAwake", "rigidbody", "rigidbody2D", "camera", "light", "animation", "constantForce", "renderer", "audio",
        "networkView", "collider", "collider2D", "hingeJoint", "particleSystem",
        // 받는 스크립트의 멤버
        UnitySoundFunction, "EventFired", "onEvent", "audioSource", "NamedEvent", "Raise",
    };

    /// <summary>
    /// 글을 C# 식별자로: 유니코드 정규화(NFC — C#이 식별자를 그렇게 비교), 글자·숫자·밑줄이 아닌 문자는 <c>_</c>, 숫자로 시작하면 앞에 <c>_</c>, 비면 <c>_</c>.
    /// </summary>
    internal static string UnityIdentifier(string name)
    {
        var sb = new StringBuilder(name.Length + 1);
        foreach (var ch in name.Trim().Normalize())
            sb.Append(char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_');
        if (sb.Length == 0 || char.IsDigit(sb[0])) sb.Insert(0, '_');
        return sb.ToString();
    }

    /// <summary>
    /// Unity 함수 이름 규칙(마커 이름 → AnimationEvent.functionName, 처음 나온 차례): 마커 이름을 C# 식별자로 고치고(<see cref="UnityIdentifier"/>),
    /// C# 예약어·Unity가 쓰는 이름(<see cref="UnityReservedNames"/>)·받는 스크립트 클래스 이름이면 뒤에 <c>_</c>, 그래도 다른 마커의 함수와 겹치면 뒤에 <c>_2</c>, <c>_3</c> ….
    /// 받는 스크립트가 알리는 이름은 고치기 전 마커 이름 그대로다.
    /// </summary>
    internal static Dictionary<string, string> UnityFunctionNames(IEnumerable<string> names, string className)
    {
        var functions = new Dictionary<string, string>(StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (functions.ContainsKey(name)) continue;
            var function = UnityIdentifier(name);
            if (CSharpKeywords.Contains(function) || UnityReservedNames.Contains(function) || function == className) function += "_";
            var unique = function;
            for (int n = 2; !used.Add(unique); n++) unique = function + "_" + n.ToString(CultureInfo.InvariantCulture);
            functions[name] = unique;
        }
        return functions;
    }

    /// <summary>C# 글 리터럴.</summary>
    private static string CSharpString(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (var ch in s)
            sb.Append(ch switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                _ when char.IsControl(ch) || ch is '\u2028' or '\u2029' or '\u0085' => "\\u" + ((int)ch).ToString("X4", CultureInfo.InvariantCulture),
                _ => ch.ToString(),
            });
        return sb.Append('"').ToString();
    }

    /// <summary>Unity 받는 스크립트(프리팹 맨 위에 붙음 — 다시 내보내면 덮어쓰므로 사용자는 다른 스크립트에서 구독).</summary>
    internal static string UnityReceiverScript(string className, IReadOnlyDictionary<string, string> functions)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.Append(s).Append('\n');
        L("// Generated by Chickxel from the animation's event markers. Exporting again overwrites this file:");
        L("// keep your own code in another script and subscribe to EventFired (code) or onEvent (Inspector).");
        L("using System;");
        L("using UnityEngine;");
        L("using UnityEngine.Events;");
        L();
        L("[DisallowMultipleComponent]");
        L($"public class {className} : MonoBehaviour");
        L("{");
        L("    [Serializable]");
        L("    public class NamedEvent : UnityEvent<string, AnimationEvent> { }");
        L();
        L("    /// <summary>");
        L("    /// Raised when a clip passes an event marker: the marker's name and the AnimationEvent");
        L("    /// (its value is in stringParameter, intParameter or floatParameter).");
        L("    /// </summary>");
        L("    public event Action<string, AnimationEvent> EventFired;");
        L();
        L("    /// <summary>The same as EventFired, for hooking up in the Inspector.</summary>");
        L("    public NamedEvent onEvent = new NamedEvent();");
        L();
        L("    /// <summary>Plays the sound markers. Left empty, an AudioSource on this object is used (added when missing).</summary>");
        L("    public AudioSource audioSource;");
        if (functions.Count > 0)
        {
            L();
            L("    // One method for each marker name: the clips call them by name (AnimationEvent.functionName).");
            foreach (var (name, function) in functions)
                L($"    public void {function}(AnimationEvent e) => Raise({CSharpString(name)}, e);");
        }
        L();
        L("    /// <summary>");
        L("    /// Sound markers: plays the AudioClip in objectReferenceParameter. A sound marker that has a name");
        L("    /// (stringParameter) is raised like the other markers too.");
        L("    /// </summary>");
        L($"    public void {UnitySoundFunction}(AnimationEvent e)");
        L("    {");
        L("        if (e.objectReferenceParameter is AudioClip clip)");
        L("        {");
        L("            if (audioSource == null && !TryGetComponent(out audioSource))");
        L("            {");
        L("                audioSource = gameObject.AddComponent<AudioSource>();");
        L("                audioSource.playOnAwake = false;");
        L("            }");
        L("            audioSource.PlayOneShot(clip);");
        L("        }");
        L("        if (!string.IsNullOrEmpty(e.stringParameter)) Raise(e.stringParameter, e);");
        L("    }");
        L();
        L("    void Raise(string eventName, AnimationEvent e)");
        L("    {");
        L("        EventFired?.Invoke(eventName, e);");
        L("        onEvent.Invoke(eventName, e);");
        L("    }");
        L("}");
        return sb.ToString();
    }

    /// <summary>받는 스크립트와 소리 파일을 쓰고(.meta의 guid는 그대로 둠) 스크립트 guid와 소리 파일마다 guid(<see cref="EventPlan.Sounds"/> 차례)를 돌려준다.</summary>
    private static (string Script, List<string> Sounds) WriteUnityEvents(EventPlan plan, string folder)
    {
        var scriptPath = Path.Combine(folder, plan.ScriptFile);
        var scriptGuid = UnityAssetWriter.EnsureMeta(scriptPath, UnityAssetWriter.ScriptMeta);
        UnityAssetWriter.WriteIfChanged(scriptPath, UnityReceiverScript(plan.ClassName, plan.Functions));
        var sounds = new List<string>();
        foreach (var (source, file) in plan.Sounds)
        {
            var target = Path.Combine(folder, file);
            sounds.Add(UnityAssetWriter.EnsureMeta(target, UnityAssetWriter.AudioMeta));
            CopySound(source, target);
        }
        return (scriptGuid, sounds);
    }

    /// <summary>애니메이션 하나의 클립 이벤트(프레임 차례 — 같은 프레임은 마커 차례).</summary>
    private static List<UnityAssetWriter.ClipEvent> UnityClipEvents(Take take, EventPlan plan, IReadOnlyList<string> soundGuids)
    {
        double fps = Fps(take.Scene);
        var list = new List<UnityAssetWriter.ClipEvent>();
        foreach (var e in take.Scene.Action.Events.Where(e => e.Exported))
        {
            float time = (float)(e.Frame / fps);
            if (e.Kind == AnimEventKind.Sound)
                list.Add(new UnityAssetWriter.ClipEvent(time, UnitySoundFunction, e.Name.Trim(), ObjectGuid: plan.SoundIndex(e) is >= 0 and var i ? soundGuids[i] : null));
            else
                list.Add(new UnityAssetWriter.ClipEvent(time, plan.Functions[e.Name.Trim()],
                    e.ValueKind == AnimEventValueKind.Text ? e.Text : "",
                    e.ValueKind == AnimEventValueKind.Float ? e.Float : 0,
                    e.ValueKind == AnimEventValueKind.Int ? e.Int : 0));
        }
        return list;
    }

    // ───────────── Godot ─────────────

    /// <summary>Godot 받는 스크립트(씬 맨 위 노드에 붙음).</summary>
    internal static string GodotReceiverScript()
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.Append(s).Append('\n');
        L("# Generated by Chickxel from the animation's event markers. Exporting again overwrites this file:");
        L($"# keep your own code in another script and connect to the {GodotEventSignal} signal.");
        L("extends Node2D");
        L();
        L("## Emitted when the playing animation passes an event marker. value is the marker's value");
        L("## (String, int or float; null when it has none). A sound marker that has a name emits it");
        L("## with the sound's file name.");
        L($"signal {GodotEventSignal}(event_name: String, value: Variant)");
        L();
        L();
        L("# Called by the method tracks of the AnimationPlayer.");
        L($"func {GodotEventMethod}(event_name: String, value: Variant = null) -> void:");
        L($"\t{GodotEventSignal}.emit(event_name, value)");
        return sb.ToString();
    }

    /// <summary>씬 안에서 받는 스크립트·소리 파일을 가리키는 리소스 id(그림·VFX 리소스의 <c>숫자_이름</c> id와 겹치지 않음).</summary>
    private const string GodotEventScriptId = "events_script";

    private static string GodotSoundId(int sound) => "events_sound_" + (sound + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>받는 스크립트와 소리 파일을 씬 옆에 쓰고 그 ext_resource 줄을 <paramref name="sb"/>에 더한다.</summary>
    private static void WriteGodotEvents(StringBuilder sb, EventPlan plan, string folder, string tscn)
    {
        var script = Path.Combine(folder, plan.ScriptFile);
        UnityAssetWriter.WriteIfChanged(script, GodotReceiverScript());
        sb.Append(CultureInfo.InvariantCulture,
            $"[ext_resource type=\"Script\" path={ProjectExport.GodotString(ProjectExport.GodotPath(tscn, script))} id=\"{GodotEventScriptId}\"]\n");
        for (int i = 0; i < plan.Sounds.Count; i++)
        {
            var target = Path.Combine(folder, plan.Sounds[i].File);
            CopySound(plan.Sounds[i].Source, target);
            sb.Append(CultureInfo.InvariantCulture,
                $"[ext_resource type=\"AudioStream\" path={ProjectExport.GodotString(ProjectExport.GodotPath(tscn, target))} id=\"{GodotSoundId(i)}\"]\n");
        }
    }

    /// <summary>
    /// 애니메이션 하나의 이벤트 트랙: 맨 위 노드의 메서드 트랙(이름·값 — 소리 마커는 이름이 있을 때 이름·소리 파일 이름)과 소리 노드의 오디오 트랙.
    /// </summary>
    private static void GodotEventTracks(Take take, EventPlan plan,
        Action<string, IReadOnlyList<(double Time, string Method, string Args)>> method, Action<string, IReadOnlyList<(double Time, string Stream)>> audio)
    {
        double fps = Fps(take.Scene);
        var calls = new List<(double, string, string)>();
        var clips = new List<(double, string)>();
        foreach (var e in take.Scene.Action.Events.Where(e => e.Exported))
        {
            double time = e.Frame / fps;
            string name = e.Name.Trim();
            if (e.Kind == AnimEventKind.Sound)
            {
                int sound = plan.SoundIndex(e);
                if (sound < 0) continue;
                clips.Add((time, $"ExtResource(\"{GodotSoundId(sound)}\")"));
                if (name.Length > 0) calls.Add((time, GodotEventMethod, ProjectExport.GodotString(name) + ", " + ProjectExport.GodotString(plan.Sounds[sound].File)));
                continue;
            }
            string value = e.ValueKind switch
            {
                AnimEventValueKind.Text => ProjectExport.GodotString(e.Text),
                AnimEventValueKind.Int => e.Int.ToString(CultureInfo.InvariantCulture),
                AnimEventValueKind.Float => Num(e.Float),
                _ => "null",
            };
            calls.Add((time, GodotEventMethod, ProjectExport.GodotString(name) + ", " + value));
        }
        // Godot 트랙은 한 시각에 키가 하나뿐이라, 같은 프레임의 마커는 트랙을 나눈다(n번째 것은 n번째 트랙)
        foreach (var track in Layers(calls, c => c.Item1)) method(".", track);
        foreach (var track in Layers(clips, c => c.Item1)) audio(GodotSoundPlayerName, track);
    }

    /// <summary>시각이 같은 것끼리 겹치지 않게 여러 목록으로 나눈다(같은 시각의 n번째 것은 n번째 목록 — 차례는 그대로).</summary>
    private static List<List<T>> Layers<T>(IReadOnlyList<T> items, Func<T, double> time)
    {
        var layers = new List<List<T>>();
        var seen = new Dictionary<double, int>();
        foreach (var item in items)
        {
            int layer = seen.GetValueOrDefault(time(item));
            seen[time(item)] = layer + 1;
            if (layer == layers.Count) layers.Add([]);
            layers[layer].Add(item);
        }
        return layers;
    }
}
