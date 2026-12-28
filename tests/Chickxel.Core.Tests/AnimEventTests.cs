using System.Text.Json.Nodes;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// 애니메이션 이벤트·소리 마커(<see cref="AnimEvent"/>): 모델(차례·길이·애니메이션 복제·밀고 당기기), 애니메이션 파일 왕복과 예전 파일,
/// Unity 클립의 m_Events·받는 스크립트·프리팹, Godot 메서드·오디오 트랙, 마커가 없을 때 내보낸 것이 그대로인지.
/// </summary>
public class AnimEventTests
{
    /// <summary>오브젝트 둘, 애니메이션 둘(walk 37프레임 되풀이, hit 12프레임 한 번), 24fps.</summary>
    private static AnimScene Scene()
    {
        var red = new PixelImage(4, 4);
        red.Clear(new Color32(255, 0, 0));
        var body = new AnimObject { Name = "Body", Frames = [red], FrameDurations = [100], PivotX = 2, PivotY = 4 };
        body.Set(AnimProperty.PositionX, 0, 0);
        body.Set(AnimProperty.PositionX, 16, 36);
        var arm = new AnimObject { Name = "Arm", ParentId = body.Id, Frames = [red], FrameDurations = [100] };
        var scene = new AnimScene { Fps = 24, PixelsPerUnit = 16, Objects = [body, arm] };
        scene.Actions[0].Name = "walk";
        scene.SelectAction(scene.AddAction("hit"));
        body.Set(AnimProperty.PositionY, 0, 0);
        body.Set(AnimProperty.PositionY, -8, 11);
        scene.Actions[1].Loop = false;
        scene.SelectAction(0);
        return scene;
    }

    /// <summary>짧은 PCM WAV(내용은 <paramref name="seed"/>마다 다름).</summary>
    internal static string Wav(TempDir dir, string name, byte seed = 1)
    {
        var data = Enumerable.Range(0, 64).Select(i => (byte)(i * seed)).ToArray();
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms))
        {
            w.Write("RIFF"u8);
            w.Write(36 + data.Length);
            w.Write("WAVEfmt "u8);
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(8000);
            w.Write(8000);
            w.Write((short)1);
            w.Write((short)8);
            w.Write("data"u8);
            w.Write(data.Length);
            w.Write(data);
        }
        var path = dir.File(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, ms.ToArray());
        return path;
    }

    /// <summary>마커를 고루 넣은 장면: 값 없음·정수·글·실수, 같은 프레임 둘, 이름 없는 소리·이름 있는 소리, 두 애니메이션이 같은 이름·같은 소리를 씀.</summary>
    internal static AnimScene EventScene(string step, string hit)
    {
        var scene = Scene();
        var walk = scene.Actions[0];
        walk.AddEvent(new AnimEvent { Frame = 0, Name = "Begin" });
        walk.AddEvent(new AnimEvent { Frame = 6, Name = "Footstep", ValueKind = AnimEventValueKind.Int, Int = 1 });
        walk.AddEvent(new AnimEvent { Frame = 12, Kind = AnimEventKind.Sound, Sound = step });
        walk.AddEvent(new AnimEvent { Frame = 18, Name = "Foot step", ValueKind = AnimEventValueKind.Text, Text = "left 발" });
        walk.AddEvent(new AnimEvent { Frame = 18, Name = "Update", ValueKind = AnimEventValueKind.Float, Float = 0.25f });
        walk.AddEvent(new AnimEvent { Frame = 30, Name = "Hit Sound", Kind = AnimEventKind.Sound, Sound = hit });
        var other = scene.Actions[1];
        other.AddEvent(new AnimEvent { Frame = 5, Name = "Footstep", ValueKind = AnimEventValueKind.Float, Float = 1.5f });
        other.AddEvent(new AnimEvent { Frame = 11, Name = "Step", Kind = AnimEventKind.Sound, Sound = step });
        return scene;
    }

    // ───────────── 모델 ─────────────

    [Fact]
    public void Events_StayInFrameOrder_SameFrameKeepsInsertionOrder()
    {
        var action = new AnimAction();
        action.AddEvent(new AnimEvent { Frame = 10, Name = "c" });
        action.AddEvent(new AnimEvent { Frame = 2, Name = "a" });
        action.AddEvent(new AnimEvent { Frame = 10, Name = "d" });
        action.AddEvent(new AnimEvent { Frame = 5, Name = "b" });
        action.AddEvent(new AnimEvent { Frame = -3, Name = "first" });
        Assert.Equal(["first", "a", "b", "c", "d"], action.Events.Select(e => e.Name));
        Assert.Equal(0, action.Events[0].Frame);
        Assert.Equal(10, action.LastEventFrame);
        Assert.Equal(-1, new AnimAction().LastEventFrame);
    }

    [Fact]
    public void Length_ReachesTheLastEvent()
    {
        var scene = Scene();
        Assert.Equal(37, scene.Length);
        scene.Action.AddEvent(new AnimEvent { Frame = 20, Name = "mid" });
        Assert.Equal(37, scene.Length);
        scene.Action.AddEvent(new AnimEvent { Frame = 47, Name = "late" });
        Assert.Equal(48, scene.Length);
        // 다른 애니메이션의 마커는 이 애니메이션 길이와 상관없음
        scene.SelectAction(1);
        Assert.Equal(12, scene.Length);
        // 키가 하나도 없어도 마커까지
        var empty = new AnimScene();
        empty.Action.AddEvent(new AnimEvent { Frame = 9, Name = "x" });
        Assert.Equal(10, empty.Length);
    }

    [Fact]
    public void Events_BelongToTheirAnimation_ThroughSelectDuplicateRemoveAndUndoCopies()
    {
        var scene = Scene();
        scene.Action.AddEvent(new AnimEvent { Frame = 3, Name = "walk only", ValueKind = AnimEventValueKind.Int, Int = 7 });
        scene.SelectAction(1);
        Assert.Empty(scene.Action.Events);
        scene.SelectAction(0);
        Assert.Equal("walk only", Assert.Single(scene.Action.Events).Name);

        // 실행 취소 사본은 따로(같은 id — 고른 마커를 되찾음)
        var undo = scene.Clone();
        scene.Action.Events[0].Name = "renamed";
        scene.Action.AddEvent(new AnimEvent { Frame = 8, Name = "added" });
        Assert.Equal("walk only", Assert.Single(undo.Action.Events).Name);
        Assert.Equal(scene.Action.Events[0].Id, undo.Action.Events[0].Id);

        // 복제한 애니메이션은 마커도 복사(새 id — 한쪽을 고쳐도 다른 쪽은 그대로)
        int copy = scene.AddAction("walk 2", copyCurrent: true);
        Assert.Equal(["renamed", "added"], scene.Actions[copy].Events.Select(e => e.Name));
        Assert.Empty(scene.Actions[copy].Events.Select(e => e.Id).Intersect(scene.Action.Events.Select(e => e.Id)));
        scene.Actions[copy].Events[0].Frame = 30;
        Assert.Equal(3, scene.Action.Events[0].Frame);
        // 빈 새 애니메이션은 마커 없음
        Assert.Empty(scene.Actions[scene.AddAction("empty")].Events);

        // 이름을 바꿔도 그대로, 지우면 그 애니메이션 마커만 없어짐
        scene.Action.Name = "run";
        Assert.Equal(2, scene.Action.Events.Count);
        Assert.True(scene.RemoveAction(0));
        Assert.DoesNotContain(scene.Actions, a => a.Events.Any(e => e.Name == "walk only"));
        Assert.Equal(["renamed", "added"], scene.Actions.Single(a => a.Name == "walk 2").Events.Select(e => e.Name));
    }

    [Fact]
    public void MoveEvents_ShiftsTheChosenMarkers_KeepsOrder_AndRefusesToGoBeforeZero()
    {
        var action = new AnimAction();
        var a = new AnimEvent { Frame = 2, Name = "a" };
        var b = new AnimEvent { Frame = 5, Name = "b" };
        var c = new AnimEvent { Frame = 9, Name = "c" };
        foreach (var e in new[] { a, b, c }) action.AddEvent(e);

        // 밀기: a·b를 6프레임 뒤로 — b가 c를 넘어감
        Assert.True(action.MoveEvents([a.Id, b.Id], 6));
        Assert.Equal([(8, "a"), (9, "c"), (11, "b")], action.Events.Select(e => (e.Frame, e.Name)));
        // 당기기: 하나라도 0 앞으로 나가면 아무것도 옮기지 않음
        Assert.False(action.MoveEvents([a.Id, b.Id, c.Id], -9));
        Assert.Equal([8, 9, 11], action.Events.Select(e => e.Frame));
        Assert.True(action.MoveEvents([a.Id, b.Id, c.Id], -8));
        Assert.Equal([(0, "a"), (1, "c"), (3, "b")], action.Events.Select(e => (e.Frame, e.Name)));
        // 같은 프레임에 겹쳐도 됨(먼저 있던 것이 앞)
        Assert.True(action.MoveEvents([b.Id], -2));
        Assert.Equal(["a", "c", "b"], action.Events.Select(e => e.Name));
        Assert.Equal([0, 1, 1], action.Events.Select(e => e.Frame));
        Assert.False(action.MoveEvents(["없는 id"], 1));
        Assert.False(action.MoveEvents([a.Id], AnimEvent.MaxFrame + 1));
    }

    // ───────────── 파일 ─────────────

    [Fact]
    public void File_RoundTripsEveryMarkerField_PerAnimation()
    {
        using var dir = new TempDir();
        var scene = EventScene(Wav(dir, "step.wav"), Wav(dir, "hit.wav", 3));
        var path = dir.File("hero" + AnimSceneFile.Extension);
        AnimSceneFile.Save(scene, path);
        var loaded = AnimSceneFile.Load(path);

        Assert.Equal(2, loaded.Actions.Count);
        for (int a = 0; a < 2; a++)
        {
            var expected = scene.Actions[a].Events;
            var actual = loaded.Actions[a].Events;
            Assert.Equal(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.Equal(expected[i].Id, actual[i].Id);
                Assert.Equal(expected[i].Frame, actual[i].Frame);
                Assert.Equal(expected[i].Name, actual[i].Name);
                Assert.Equal(expected[i].Kind, actual[i].Kind);
                Assert.Equal(expected[i].ValueKind, actual[i].ValueKind);
                Assert.Equal(expected[i].Sound, actual[i].Sound);
            }
        }
        var walk = loaded.Actions[0].Events;
        Assert.Equal(1, walk[1].Int);
        Assert.Equal("left 발", walk[3].Text);
        Assert.Equal(0.25f, walk[4].Float);
        Assert.Equal(1.5f, loaded.Actions[1].Events[0].Float);
        Assert.Equal(scene.Length, loaded.Length);
    }

    [Fact]
    public void File_StoresSoundPathsRelativeToTheAnimationFile()
    {
        using var dir = new TempDir();
        var sound = Wav(dir, Path.Combine("project", "sfx", "step.wav"));
        var scene = Scene();
        scene.Action.AddEvent(new AnimEvent { Frame = 1, Kind = AnimEventKind.Sound, Sound = sound });
        var path = dir.File(Path.Combine("project", "anim", "hero" + AnimSceneFile.Extension));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        AnimSceneFile.Save(scene, path);
        Assert.Equal("../sfx/step.wav", (string?)JsonNode.Parse(File.ReadAllText(path))!["actions"]![0]!["events"]![0]!["sound"]);
        // 저장해도 열려 있는 장면의 경로는 그대로
        Assert.Equal(sound, scene.Action.Events[0].Sound);

        // 폴더를 통째로 옮겨도 이어짐
        var moved = dir.File("moved");
        Directory.Move(dir.File("project"), moved);
        var loaded = AnimSceneFile.Load(Path.Combine(moved, "anim", "hero" + AnimSceneFile.Extension));
        Assert.Equal(Path.Combine(moved, "sfx", "step.wav"), loaded.Action.Events[0].Sound);
        Assert.True(File.Exists(loaded.Action.Events[0].Sound));

        // 남에게 주는 파일에는 이 컴퓨터의 폴더가 없음(파일 이름만)
        var shared = JsonNode.Parse(AnimSceneFile.ToSharingBytes(scene))!;
        Assert.Equal("step.wav", (string?)shared["actions"]![0]!["events"]![0]!["sound"]);
    }

    [Fact]
    public void File_WithoutEvents_IsTheOldFormat_AndOldFilesLoadWithNoMarkers()
    {
        var scene = Scene();
        var json = AnimSceneFile.ToJson(scene);
        Assert.All(json["actions"]!.AsArray(), a => Assert.Null(a!["events"]));
        Assert.Equal(1, (int?)json["version"]);

        // 예전 파일: actions에 events가 없음, 더 예전 파일: actions 자체가 없음
        var text = json.ToJsonString();
        Assert.DoesNotContain("\"events\":[", text);
        var old = JsonNode.Parse(text)!;
        foreach (var a in old["actions"]!.AsArray()) a!.AsObject().Remove("events");
        var loaded = AnimSceneFile.FromJson(old);
        Assert.All(loaded.Actions, a => Assert.Empty(a.Events));
        Assert.Equal(scene.Length, loaded.Length);
        old.AsObject().Remove("actions");
        old.AsObject().Remove("action");
        Assert.Empty(Assert.Single(AnimSceneFile.FromJson(old).Actions).Events);
    }

    [Fact]
    public void File_ReadsBrokenMarkersWithoutThrowing()
    {
        var json = AnimSceneFile.ToJson(Scene());
        json["actions"]![0]!["events"] = JsonNode.Parse("""
            [
              { "id": "same", "frame": 4, "name": "ok", "int": 3 },
              { "id": "same", "frame": -20, "name": 12, "kind": "Laser", "float": "x" },
              { "frame": 999999999, "name": "far", "kind": "Sound", "sound": 5, "text": "t" },
              "not an object", null, 7,
              { "frame": "soon", "name": "typed", "float": 2.5 }
            ]
            """);
        json["actions"]![1]!["events"] = "not a list";
        var events = AnimSceneFile.FromJson(JsonNode.Parse(json.ToJsonString())!).Actions[0].Events;
        Assert.Equal(4, events.Count);
        Assert.Equal(4, events.Select(e => e.Id).Distinct().Count());
        // 프레임 차례: −20 → 0, "soon" → 0, 4, 너무 큰 프레임 → 끝
        Assert.Equal([0, 0, 4, AnimEvent.MaxFrame], events.Select(e => e.Frame));
        Assert.Equal(["", "typed", "ok", "far"], events.Select(e => e.Name));
        Assert.Equal(AnimEventKind.Event, events[0].Kind);
        Assert.Equal(AnimEventValueKind.None, events[0].ValueKind);
        Assert.Equal((AnimEventValueKind.Float, 2.5f), (events[1].ValueKind, events[1].Float));
        Assert.Equal((AnimEventValueKind.Int, 3), (events[2].ValueKind, events[2].Int));
        Assert.Equal((AnimEventKind.Sound, "", "t"), (events[3].Kind, events[3].Sound, events[3].Text));
    }

    // ───────────── Unity ─────────────

    /// <summary>클립 YAML의 m_Events 항목들(필드 이름 → 값).</summary>
    private static List<Dictionary<string, string>> ClipEvents(string clip)
    {
        var lines = clip.Split('\n');
        int start = Array.FindIndex(lines, l => l.StartsWith("  m_Events:", StringComparison.Ordinal));
        Assert.True(start >= 0, "m_Events");
        var events = new List<Dictionary<string, string>>();
        for (int i = start + 1; i < lines.Length && lines[i].StartsWith("  ", StringComparison.Ordinal) && (lines[i].StartsWith("  - ", StringComparison.Ordinal) || lines[i].StartsWith("    ", StringComparison.Ordinal)); i++)
        {
            if (lines[i].StartsWith("  - ", StringComparison.Ordinal)) events.Add(new());
            var field = lines[i][4..];
            int colon = field.IndexOf(": ", StringComparison.Ordinal);
            events[^1][field[..colon]] = field[(colon + 2)..];
        }
        return events;
    }

    [Fact]
    public void Unity_ClipEvents_CarryTimeFunctionAndTheOneValue()
    {
        using var dir = new TempDir();
        using var sounds = new TempDir();
        var scene = EventScene(Wav(sounds, "step.wav"), Wav(sounds, "hit.wav", 3));
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        Assert.Equal(AnimEngineExport.OutputPaths(scene, dir.Path, "hero", AnimEngine.Unity), written);
        Assert.All(written, p => Assert.True(File.Exists(p), p));
        Assert.Equal(
            ["heroEvents.cs", "heroEvents.cs.meta", "step.wav", "step.wav.meta", "hit.wav", "hit.wav.meta"],
            written.Select(Path.GetFileName).Where(f => !f!.StartsWith("hero.", StringComparison.Ordinal) && !f.StartsWith("hero_", StringComparison.Ordinal)));
        string Guid(string file) => UnityMeta.Read(UnityMeta.GetMetaPath(dir.File(file))).Guid!;
        string Clip(string guid) => $"{{fileID: 8300000, guid: {guid}, type: 3}}";

        var walk = ClipEvents(File.ReadAllText(dir.File("hero_walk.anim")));
        Assert.Equal(
            [
                ("0", "Begin", "", "{fileID: 0}", "0", "0"),
                ("0.25", "Footstep", "", "{fileID: 0}", "0", "1"),
                ("0.5", "PlaySound", "", Clip(Guid("step.wav")), "0", "0"),
                ("0.75", "Foot_step", "left 발", "{fileID: 0}", "0", "0"),
                ("0.75", "Update_", "", "{fileID: 0}", "0.25", "0"),
                ("1.25", "PlaySound", "Hit Sound", Clip(Guid("hit.wav")), "0", "0"),
            ],
            walk.Select(e => (e["time"], e["functionName"], e["data"], e["objectReferenceParameter"], e["floatParameter"], e["intParameter"])));
        Assert.All(walk, e => Assert.Equal("0", e["messageOptions"]));

        var hit = ClipEvents(File.ReadAllText(dir.File("hero_hit.anim")));
        Assert.Equal(
            [("0.20833333", "Footstep", "", "{fileID: 0}", "1.5"), ("0.45833334", "PlaySound", "Step", Clip(Guid("step.wav")), "0")],
            hit.Select(e => (e["time"], e["functionName"], e["data"], e["objectReferenceParameter"], e["floatParameter"])));

        // 소리 파일은 그대로 복사
        Assert.Equal(File.ReadAllBytes(sounds.File("hit.wav")), File.ReadAllBytes(dir.File("hit.wav")));
        Assert.Contains("AudioImporter:", File.ReadAllText(dir.File("hit.wav.meta")));
    }

    [Fact]
    public void Unity_ReceiverScript_HasAMethodPerName_AndSitsOnThePrefabRoot()
    {
        using var dir = new TempDir();
        using var sounds = new TempDir();
        var scene = EventScene(Wav(sounds, "step.wav"), Wav(sounds, "hit.wav", 3));
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);

        var script = File.ReadAllText(dir.File("heroEvents.cs"));
        Assert.Contains("public class heroEvents : MonoBehaviour", script);
        Assert.Contains("public event Action<string, AnimationEvent> EventFired;", script);
        Assert.Contains("UnityEvent<string, AnimationEvent>", script);
        // 이름마다 메서드 하나(두 애니메이션이 같이 쓰는 이름도 하나) — 알리는 이름은 마커 이름 그대로
        Assert.Contains("public void Begin(AnimationEvent e) => Raise(\"Begin\", e);", script);
        Assert.Single(script.Split('\n'), l => l.Contains("public void Footstep(AnimationEvent e) => Raise(\"Footstep\", e);", StringComparison.Ordinal));
        Assert.Contains("public void Foot_step(AnimationEvent e) => Raise(\"Foot step\", e);", script);
        Assert.Contains("public void Update_(AnimationEvent e) => Raise(\"Update\", e);", script);
        Assert.DoesNotContain("void Update(", script);
        Assert.Contains("public void PlaySound(AnimationEvent e)", script);
        Assert.Contains("audioSource.PlayOneShot(clip);", script);
        Assert.Contains("MonoImporter:", File.ReadAllText(dir.File("heroEvents.cs.meta")));

        // 프리팹 맨 위 오브젝트(Animator가 있는 곳)에 스크립트 컴포넌트
        var prefab = File.ReadAllText(dir.File("hero.prefab"));
        var scriptGuid = UnityMeta.Read(UnityMeta.GetMetaPath(dir.File("heroEvents.cs"))).Guid;
        Assert.Contains($"m_Script: {{fileID: 11500000, guid: {scriptGuid}, type: 3}}", prefab);
        var root = prefab[..prefab.IndexOf("--- !u!4 ", StringComparison.Ordinal)];
        Assert.Equal(3, root.Split("  - component: ").Length - 1);
        var behaviour = prefab[prefab.IndexOf("--- !u!114 ", StringComparison.Ordinal)..];
        var rootId = root.Split('\n')[2]["--- !u!1 &".Length..];
        Assert.Contains($"  m_GameObject: {{fileID: {rootId}}}\n", behaviour[..behaviour.IndexOf("--- !u!1 ", StringComparison.Ordinal)]);
        Assert.Single(prefab.Split('\n'), l => l == "MonoBehaviour:");

        // 다시 내보내도 guid·내용 그대로(Unity에서 건 참조가 남음)
        var before = written.ToDictionary(p => p, File.ReadAllBytes);
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        Assert.All(written, p => Assert.Equal(before[p], File.ReadAllBytes(p)));
    }

    [Fact]
    public void Unity_FunctionNames_FollowTheNamingRule()
    {
        var names = AnimEngineExport.UnityFunctionNames(
            ["Footstep", "foot step", "foot-step", "3rd", "발소리", "class", "Update", "OnEnable", "PlaySound", "heroEvents", "Footstep", "  ", "a.b(c)"], "heroEvents");
        Assert.Equal("Footstep", names["Footstep"]);
        // 식별자가 아닌 문자는 _, 겹치면 번호
        Assert.Equal("foot_step", names["foot step"]);
        Assert.Equal("foot_step_2", names["foot-step"]);
        Assert.Equal("_3rd", names["3rd"]);
        Assert.Equal("발소리", names["발소리"]);
        // 예약어·Unity가 부르는 이름·스크립트 자신의 이름은 뒤에 _
        Assert.Equal("class_", names["class"]);
        Assert.Equal("Update_", names["Update"]);
        Assert.Equal("OnEnable_", names["OnEnable"]);
        Assert.Equal("PlaySound_", names["PlaySound"]);
        Assert.Equal("heroEvents_", names["heroEvents"]);
        Assert.Equal("a_b_c_", names["a.b(c)"]);
        Assert.Equal(names.Count, names.Values.Distinct().Count());
        Assert.Equal("_3D_한글", AnimEngineExport.UnityIdentifier(" 3D 한글 "));
    }

    [Fact]
    public void Export_SkipsUnnamedEvents_AndSoundMarkersWithoutAFile()
    {
        using var dir = new TempDir();
        var scene = Scene();
        scene.Action.AddEvent(new AnimEvent { Frame = 3, Name = "  " });
        scene.Action.AddEvent(new AnimEvent { Frame = 4, Name = "named but no file", Kind = AnimEventKind.Sound });
        var written = AnimEngineExport.Export(scene, dir.File("unity"), "hero", AnimEngine.Unity);
        Assert.DoesNotContain(written, p => p.EndsWith(".cs", StringComparison.Ordinal));
        Assert.Contains("  m_Events: []\n", File.ReadAllText(Path.Combine(dir.File("unity"), "hero_walk.anim")));
        AnimEngineExport.Export(scene, dir.File("godot"), "hero", AnimEngine.Godot);
        Assert.DoesNotContain("script = ", File.ReadAllText(Path.Combine(dir.File("godot"), "hero.tscn")));
    }

    [Theory]
    [InlineData(AnimEngine.Unity)]
    [InlineData(AnimEngine.Godot)]
    public void Export_FailsBeforeWritingAnything_WhenASoundIsMissingOrNotAnEngineFormat(AnimEngine engine)
    {
        using var dir = new TempDir();
        using var sounds = new TempDir();
        var scene = Scene();
        var missing = sounds.File("gone.wav");
        scene.Action.AddEvent(new AnimEvent { Frame = 3, Kind = AnimEventKind.Sound, Sound = missing });
        var error = Assert.Throws<IOException>(() => AnimEngineExport.Export(scene, dir.File("out"), "hero", engine));
        Assert.Contains(missing, error.Message);
        Assert.Empty(Directory.GetFiles(dir.File("out")));

        scene.Action.Events[0].Sound = Wav(sounds, "voice.flac");
        error = Assert.Throws<IOException>(() => AnimEngineExport.Export(scene, dir.File("out"), "hero", engine));
        Assert.Contains("voice.flac", error.Message);
        Assert.Empty(Directory.GetFiles(dir.File("out")));
    }

    [Fact]
    public void Export_GivesDifferentSoundsOfTheSameNameTheirOwnFiles()
    {
        using var dir = new TempDir();
        using var sounds = new TempDir();
        string a = Wav(sounds, Path.Combine("a", "step.wav")), b = Wav(sounds, Path.Combine("b", "Step.wav"), 5);
        var scene = Scene();
        scene.Action.AddEvent(new AnimEvent { Frame = 1, Kind = AnimEventKind.Sound, Sound = a });
        scene.Action.AddEvent(new AnimEvent { Frame = 2, Kind = AnimEventKind.Sound, Sound = b });
        scene.Action.AddEvent(new AnimEvent { Frame = 3, Kind = AnimEventKind.Sound, Sound = a });
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot);
        Assert.Equal(["hero.png", "hero.tscn", "hero_events.gd", "step.wav", "Step_2.wav"], written.Select(Path.GetFileName));
        Assert.Equal(File.ReadAllBytes(a), File.ReadAllBytes(dir.File("step.wav")));
        Assert.Equal(File.ReadAllBytes(b), File.ReadAllBytes(dir.File("Step_2.wav")));
        // 원본이 바뀌면 다시 내보낼 때 복사본도 바뀜
        Wav(sounds, Path.Combine("a", "step.wav"), 9);
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot);
        Assert.Equal(File.ReadAllBytes(a), File.ReadAllBytes(dir.File("step.wav")));
    }

    // ───────────── Godot ─────────────

    /// <summary>씬의 애니메이션 <paramref name="name"/> 안 <paramref name="type"/> 트랙들: (노드 경로, keys 블록 글).</summary>
    private static List<(string Path, string Keys)> Tracks(string tscn, string name, string type)
    {
        int at = tscn.IndexOf($"resource_name = \"{name}\"", StringComparison.Ordinal);
        Assert.True(at >= 0, name);
        var body = tscn[at..];
        body = body[..body.IndexOf("\n[", StringComparison.Ordinal)];
        var result = new List<(string, string)>();
        for (int n = 0; body.Contains($"tracks/{n}/type", StringComparison.Ordinal); n++)
        {
            if (!body.Contains($"tracks/{n}/type = \"{type}\"", StringComparison.Ordinal)) continue;
            string Field(string field)
            {
                var head = $"tracks/{n}/{field} = ";
                int from = body.IndexOf(head, StringComparison.Ordinal) + head.Length;
                // keys는 여러 줄(닫는 중괄호 줄까지), 나머지는 한 줄
                int to = field == "keys" ? body.IndexOf("\n}\n", from, StringComparison.Ordinal) + 2 : body.IndexOf('\n', from);
                return body[from..to];
            }
            result.Add((Field("path"), Field("keys")));
        }
        return result;
    }

    [Fact]
    public void Godot_MethodTracksCallTheReceiverOnTheRoot_AudioTracksPlayTheCopiedSounds()
    {
        using var dir = new TempDir();
        using var sounds = new TempDir();
        var scene = EventScene(Wav(sounds, "step.wav"), Wav(sounds, "hit.wav", 3));
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot);
        Assert.Equal(AnimEngineExport.OutputPaths(scene, dir.Path, "hero", AnimEngine.Godot), written);
        Assert.Equal(["hero.png", "hero.tscn", "hero_events.gd", "step.wav", "hit.wav"], written.Select(Path.GetFileName));
        Assert.All(written, p => Assert.True(File.Exists(p), p));

        var tscn = File.ReadAllText(dir.File("hero.tscn"));
        // 리소스: 그림 1 + 스크립트 1 + 소리 2 + 아틀라스 칸 1 + 애니메이션 2 + 라이브러리 1, 그리고 1
        Assert.StartsWith("[gd_scene load_steps=9 format=3]\n", tscn);
        Assert.Contains("[ext_resource type=\"Script\" path=\"hero_events.gd\" id=\"events_script\"]\n", tscn);
        Assert.Contains("[ext_resource type=\"AudioStream\" path=\"step.wav\" id=\"events_sound_1\"]\n", tscn);
        Assert.Contains("[ext_resource type=\"AudioStream\" path=\"hit.wav\" id=\"events_sound_2\"]\n", tscn);
        Assert.Contains("[node name=\"hero\" type=\"Node2D\"]\ntexture_filter = 1\nscript = ExtResource(\"events_script\")\n\n", tscn);
        Assert.Contains("[node name=\"AudioStreamPlayer\" type=\"AudioStreamPlayer\" parent=\".\"]\n", tscn);

        // walk: 같은 프레임(18)의 두 마커는 트랙을 나눔(Godot 트랙은 한 시각에 키 하나)
        var methods = Tracks(tscn, "walk", "method");
        Assert.Equal(2, methods.Count);
        Assert.All(methods, t => Assert.Equal("NodePath(\".\")", t.Path));
        Assert.Contains("\"times\": PackedFloat32Array(0.0, 0.25, 0.75, 1.25),", methods[0].Keys);
        Assert.Equal(4, methods[0].Keys.Split("\"method\": &\"emit_anim_event\"").Length - 1);
        Assert.Contains("\"args\": [\"Begin\", null]", methods[0].Keys);
        Assert.Contains("\"args\": [\"Footstep\", 1]", methods[0].Keys);
        Assert.Contains("\"args\": [\"Foot step\", \"left 발\"]", methods[0].Keys);
        // 이름 있는 소리 마커는 이름과 소리 파일 이름도 알림, 이름 없는 소리 마커(12프레임)는 알리지 않음
        Assert.Contains("\"args\": [\"Hit Sound\", \"hit.wav\"]", methods[0].Keys);
        Assert.Contains("\"times\": PackedFloat32Array(0.75),", methods[1].Keys);
        Assert.Contains("\"args\": [\"Update\", 0.25]", methods[1].Keys);

        var audio = Assert.Single(Tracks(tscn, "walk", "audio"));
        Assert.Equal("NodePath(\"AudioStreamPlayer\")", audio.Path);
        Assert.Contains("\"times\": PackedFloat32Array(0.5, 1.25)", audio.Keys);
        Assert.True(audio.Keys.IndexOf("ExtResource(\"events_sound_1\")", StringComparison.Ordinal) < audio.Keys.IndexOf("ExtResource(\"events_sound_2\")", StringComparison.Ordinal));

        // hit: 실수 값은 늘 소수점(정수로 읽히지 않게)
        var hit = Assert.Single(Tracks(tscn, "hit", "method"));
        Assert.Contains("\"times\": PackedFloat32Array(0.20833333, 0.45833333),", hit.Keys);
        Assert.Contains("\"args\": [\"Footstep\", 1.5]", hit.Keys);
        Assert.Contains("\"args\": [\"Step\", \"step.wav\"]", hit.Keys);
        Assert.Contains("ExtResource(\"events_sound_1\")", Assert.Single(Tracks(tscn, "hit", "audio")).Keys);

        var script = File.ReadAllText(dir.File("hero_events.gd"));
        Assert.Contains("extends Node2D\n", script);
        Assert.Contains("signal anim_event(event_name: String, value: Variant)\n", script);
        Assert.Contains("func emit_anim_event(event_name: String, value: Variant = null) -> void:\n\tanim_event.emit(event_name, value)\n", script);
    }

    [Fact]
    public void Godot_SoundPlayerNode_DoesNotClashWithAnObjectOfThatName()
    {
        using var dir = new TempDir();
        using var sounds = new TempDir();
        var scene = Scene();
        scene.Objects[0].Name = "AudioStreamPlayer";
        scene.Action.AddEvent(new AnimEvent { Frame = 1, Kind = AnimEventKind.Sound, Sound = Wav(sounds, "step.wav") });
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot);
        var tscn = File.ReadAllText(dir.File("hero.tscn"));
        Assert.Contains("[node name=\"AudioStreamPlayer_1\" type=\"Sprite2D\" parent=\".\"]\n", tscn);
        Assert.Contains("[node name=\"AudioStreamPlayer\" type=\"AudioStreamPlayer\" parent=\".\"]\n", tscn);
    }

    // ───────────── VFX와 함께 ─────────────

    [Theory]
    [InlineData(AnimVfxMode.Pixels)]
    [InlineData(AnimVfxMode.Particles)]
    public void Events_ExportNextToVfx_InEitherVfxMode(AnimVfxMode mode)
    {
        using var dir = new TempDir();
        using var sounds = new TempDir();
        // 칼(효과 2~6프레임) + 자식 VFX 오브젝트, 10fps 21프레임
        var sword = new AnimObject { Name = "Sword", Frames = [new PixelImage(4, 1)], FrameDurations = [100] };
        sword.Frames[0].Set(0, 0, new Color32(255, 0, 0));
        sword.Set(AnimProperty.PositionX, 0, 0);
        sword.Set(AnimProperty.PositionX, 50, 20);
        var burst = new Chickxel.Core.Vfx.VfxEffect
        {
            Name = "Burst",
            Duration = 0.5,
            Loop = false,
            Emitters = [new Chickxel.Core.Vfx.VfxEmitter { Name = "Pop", Rate = 0, Bursts = [new Chickxel.Core.Vfx.VfxBurst(0, 10)], Lifetime = new(0.4), Texture = "builtin:pixel" }],
        };
        var boom = new AnimObject { Name = "Boom", ParentId = sword.Id, Vfx = burst };
        var scene = new AnimScene { Fps = 10, PixelsPerUnit = 16, Perspective = false, Objects = [sword, boom] };
        scene.Action.Effects.Add(new AnimEffect { ObjectId = sword.Id, Kind = AnimEffectKind.Vfx, Vfx = burst.Clone(), From = 2, To = 6 });
        scene.Action.AddEvent(new AnimEvent { Frame = 2, Name = "Slash", ValueKind = AnimEventValueKind.Int, Int = 3 });
        scene.Action.AddEvent(new AnimEvent { Frame = 7, Name = "Whoosh", Kind = AnimEventKind.Sound, Sound = Wav(sounds, "whoosh.wav") });

        string unity = dir.File("unity"), godot = dir.File("godot");
        var unityFiles = AnimEngineExport.Export(scene, unity, "hero", AnimEngine.Unity, vfx: mode);
        Assert.Equal(AnimEngineExport.OutputPaths(scene, unity, "hero", AnimEngine.Unity, mode), unityFiles);
        Assert.All(unityFiles, f => Assert.True(File.Exists(f), f));
        var clip = File.ReadAllText(Path.Combine(unity, "hero.anim"));
        var soundGuid = UnityMeta.Read(UnityMeta.GetMetaPath(Path.Combine(unity, "whoosh.wav"))).Guid;
        Assert.Equal(
            [("0.2", "Slash", "", "3", "{fileID: 0}"), ("0.7", "PlaySound", "Whoosh", "0", $"{{fileID: 8300000, guid: {soundGuid}, type: 3}}")],
            ClipEvents(clip).Select(e => (e["time"], e["functionName"], e["data"], e["intParameter"], e["objectReferenceParameter"])));
        var prefab = File.ReadAllText(Path.Combine(unity, "hero.prefab"));
        Assert.Single(prefab.Split('\n'), l => l == "MonoBehaviour:");
        Assert.Contains($"guid: {UnityMeta.Read(UnityMeta.GetMetaPath(Path.Combine(unity, "heroEvents.cs"))).Guid}, type: 3}}", prefab);

        var godotFiles = AnimEngineExport.Export(scene, godot, "hero", AnimEngine.Godot, vfx: mode);
        Assert.Equal(AnimEngineExport.OutputPaths(scene, godot, "hero", AnimEngine.Godot, mode), godotFiles);
        Assert.All(godotFiles, f => Assert.True(File.Exists(f), f));
        var tscn = File.ReadAllText(Path.Combine(godot, "hero.tscn"));
        // 리소스 id가 VFX 것과 겹치지 않고, 적힌 리소스 수(load_steps − 1)가 실제 리소스 수와 같음
        var ids = System.Text.RegularExpressions.Regex.Matches(tscn, "^\\[(?:ext|sub)_resource [^\\]]* id=\"([^\"]+)\"", System.Text.RegularExpressions.RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.StartsWith($"[gd_scene load_steps={ids.Count + 1} format=3]\n", tscn);
        Assert.Contains("id=\"events_script\"", tscn);
        Assert.Contains("script = ExtResource(\"events_script\")\n", tscn);
        // VFX 메서드 트랙(파티클 방식)이 있어도 이벤트는 맨 위 노드의 트랙 하나, 소리는 오디오 트랙 하나
        var calls = Tracks(tscn, "hero", "method").Where(t => t.Path == "NodePath(\".\")").ToList();
        var call = Assert.Single(calls);
        Assert.Contains("\"times\": PackedFloat32Array(0.2, 0.7),", call.Keys);
        Assert.Contains("\"args\": [\"Slash\", 3]", call.Keys);
        Assert.Contains("\"args\": [\"Whoosh\", \"whoosh.wav\"]", call.Keys);
        var audio = Assert.Single(Tracks(tscn, "hero", "audio"));
        Assert.Contains("\"times\": PackedFloat32Array(0.7)", audio.Keys);
        Assert.Contains("ExtResource(\"events_sound_1\")", audio.Keys);
    }

    // ───────────── 마커가 없을 때 ─────────────

    [Fact]
    public void WithoutMarkers_ExportsAreWhatTheyWereBeforeMarkersExisted()
    {
        using var dir = new TempDir();
        using var sounds = new TempDir();
        var scene = Scene();
        string unity = dir.File("unity"), godot = dir.File("godot");
        var unityFiles = AnimEngineExport.Export(scene, unity, "hero", AnimEngine.Unity);
        var godotFiles = AnimEngineExport.Export(scene, godot, "hero", AnimEngine.Godot);
        Assert.Equal(
            ["hero.png", "hero.png.meta", "hero.prefab", "hero.prefab.meta", "hero_walk.anim", "hero_walk.anim.meta", "hero_hit.anim", "hero_hit.anim.meta",
                "hero.controller", "hero.controller.meta"],
            unityFiles.Select(Path.GetFileName));
        Assert.Equal(["hero.png", "hero.tscn"], godotFiles.Select(Path.GetFileName));
        Assert.Equal(unityFiles.Count, Directory.GetFiles(unity).Length);
        Assert.Equal(godotFiles.Count, Directory.GetFiles(godot).Length);

        var prefab = File.ReadAllText(Path.Combine(unity, "hero.prefab"));
        Assert.DoesNotContain("MonoBehaviour", prefab);
        Assert.Equal(2, prefab[..prefab.IndexOf("--- !u!4 ", StringComparison.Ordinal)].Split("  - component: ").Length - 1);
        foreach (var clip in new[] { "hero_walk.anim", "hero_hit.anim" })
            Assert.EndsWith("  m_Events: []\n", File.ReadAllText(Path.Combine(unity, clip)));
        var tscn = File.ReadAllText(Path.Combine(godot, "hero.tscn"));
        // 리소스: 그림 1 + 아틀라스 칸 1 + 애니메이션 2 + 라이브러리 1, 그리고 1
        Assert.StartsWith("[gd_scene load_steps=6 format=3]\n\n[ext_resource type=\"Texture2D\" path=\"hero.png\" id=\"1_atlas\"]\n\n[sub_resource", tscn);
        Assert.Contains("[node name=\"hero\" type=\"Node2D\"]\ntexture_filter = 1\n\n[node name=\"Body\"", tscn);
        foreach (var added in new[] { "script = ", "\"method\"", "\"audio\"", "AudioStreamPlayer", "type=\"Script\"", "type=\"AudioStream\"" })
            Assert.DoesNotContain(added, tscn);

        // 마커를 넣었다 모두 지우면 바이트까지 처음과 같음(같은 폴더에 다시 내보내 guid는 그대로)
        var before = unityFiles.Concat(godotFiles).ToDictionary(p => p, File.ReadAllBytes);
        var marked = scene.Clone();
        marked.Action.AddEvent(new AnimEvent { Frame = 2, Name = "Step", Kind = AnimEventKind.Sound, Sound = Wav(sounds, "step.wav") });
        AnimEngineExport.Export(marked, unity, "hero", AnimEngine.Unity);
        AnimEngineExport.Export(marked, godot, "hero", AnimEngine.Godot);
        Assert.NotEqual(before[Path.Combine(unity, "hero.prefab")], File.ReadAllBytes(Path.Combine(unity, "hero.prefab")));
        Assert.NotEqual(before[Path.Combine(godot, "hero.tscn")], File.ReadAllBytes(Path.Combine(godot, "hero.tscn")));
        marked.Action.Events.Clear();
        AnimEngineExport.Export(marked, unity, "hero", AnimEngine.Unity);
        AnimEngineExport.Export(marked, godot, "hero", AnimEngine.Godot);
        Assert.All(before, f => Assert.Equal(f.Value, File.ReadAllBytes(f.Key)));
    }

    [Fact]
    public void ObjectNamedLikeTheSoundPlayer_KeepsItsNameWhenThereAreNoSounds()
    {
        using var dir = new TempDir();
        var scene = Scene();
        scene.Objects[0].Name = "AudioStreamPlayer";
        scene.Action.AddEvent(new AnimEvent { Frame = 1, Name = "Step" });
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot);
        Assert.Contains("[node name=\"AudioStreamPlayer\" type=\"Sprite2D\" parent=\".\"]\n", File.ReadAllText(dir.File("hero.tscn")));
    }
}
