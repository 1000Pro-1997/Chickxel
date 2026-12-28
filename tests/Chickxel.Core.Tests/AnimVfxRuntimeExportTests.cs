using System.Globalization;
using System.Text.RegularExpressions;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>
/// 애니메이션 VFX → Unity 치킥셀 런타임(<see cref="AnimVfxMode.Runtime"/>, 기본): 런타임 한 벌(DLL·스크립트)은 프로젝트에 하나, VFX마다 효과 이진 파일,
/// 프리팹에는 주인 아래 ChickxelVfx 노드, 클립에는 phase·emit 곡선. Godot는 아직 없어 픽셀 프레임으로.
/// </summary>
public class AnimVfxRuntimeExportTests
{
    private const int Fps = 10;

    private static List<(double Time, double Value)>? Curve(string clip, string path, string attribute)
    {
        var m = Regex.Match(clip, @"- serializedVersion: 2\n    curve:\n((?:(?!    attribute:).)*?)    attribute: " + Regex.Escape(attribute) + @"\n    path: " + Regex.Escape(path) + "\n",
            RegexOptions.Singleline);
        if (!m.Success) return null;
        return [.. Regex.Matches(m.Groups[1].Value, @"time: (\S+)\n\s+value: (\S+)\n")
            .Select(k => (double.Parse(k.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(k.Groups[2].Value, CultureInfo.InvariantCulture)))];
    }

    private static void AssertKeys(List<(double Time, double Value)>? keys, params (double Time, double Value)[] expected)
    {
        Assert.NotNull(keys);
        Assert.Equal(expected.Length, keys.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].Time, keys[i].Time, 1e-4);
            Assert.Equal(expected[i].Value, keys[i].Value, 1e-6);
        }
    }

    [Fact]
    public void Unity_WritesRuntimeOnce_EffectBytes_AndComponentNodes()
    {
        using var dir = new TempDir();
        var (scene, sword, effect) = AnimVfxExportTests.Scene();
        var boom = scene.Objects.First(o => o.Vfx is not null);
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        Assert.Equal(written.Order(), AnimEngineExport.OutputPaths(scene, dir.Path, "hero", AnimEngine.Unity).Order());

        // 런타임 한 벌: 프로젝트 밖이라 내보내는 폴더 아래 Chickxel/VfxRuntime — 진짜 DLL(MZ)과 컴포넌트 스크립트, 각각 .meta
        var runtime = Path.Combine(dir.Path, "Chickxel", "VfxRuntime");
        var dll = Path.Combine(runtime, "ChickxelVfxRuntime.dll");
        var script = Path.Combine(runtime, "ChickxelVfx.cs");
        Assert.Contains(dll, written);
        Assert.Contains(script, written);
        Assert.Equal("MZ", System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(dll), 0, 2));
        Assert.Contains("PluginImporter", File.ReadAllText(UnityMeta.GetMetaPath(dll)));
        Assert.Contains("class ChickxelVfx : MonoBehaviour", File.ReadAllText(script));
        var scriptGuid = UnityMeta.Read(UnityMeta.GetMetaPath(script)).Guid;

        // VFX마다 효과 이진 파일(.bytes, TextAsset 메타) — 읽으면 같은 효과
        var fxBytes = Path.Combine(dir.Path, "hero_VFX", "fx_" + effect.Id + ".bytes");
        var objBytes = Path.Combine(dir.Path, "hero_VFX", "obj_" + boom.Id + ".bytes");
        Assert.Contains(fxBytes, written);
        Assert.Contains(objBytes, written);
        Assert.Equal(VfxJson.Serialize(effect.Vfx!), VfxJson.Serialize(VfxBinary.Read(File.ReadAllBytes(fxBytes))));
        Assert.Contains("TextScriptImporter", File.ReadAllText(UnityMeta.GetMetaPath(fxBytes)));
        var fxGuid = UnityMeta.Read(UnityMeta.GetMetaPath(fxBytes)).Guid;

        // 프리팹: 주인(Sword) 아래 Dust 노드(붙는 점 3px = 0.1875유닛)에 ChickxelVfx 컴포넌트(효과 참조, 시드, fps, 픽셀/유닛, 불투명도는 주인 SpriteRenderer)
        var prefab = File.ReadAllText(Path.Combine(dir.Path, "hero.prefab"));
        Assert.Contains($"m_Script: {{fileID: 11500000, guid: {scriptGuid}, type: 3}}", prefab);
        Assert.Contains($"effect: {{fileID: 4900000, guid: {fxGuid}, type: 3}}", prefab);
        Assert.Contains($"seed: {effect.Seed}", prefab);
        Assert.Contains("fps: 10", prefab);
        Assert.Contains("pixelsPerUnit: 16", prefab);
        Assert.Equal(2, Regex.Matches(prefab, "MonoBehaviour:").Count);
        long swordRenderer = UnityAssetWriter.Id("renderer", "Sword");
        Assert.Contains($"alphaFrom: {{fileID: {swordRenderer}}}", prefab);
        // 잔상 방출기가 없으면 그림을 읽지 않음
        Assert.Contains("actorFrom: {fileID: 0}", prefab);
        Assert.Matches(@"m_Name: Dust\n(?:.*\n)*?  m_LocalPosition: \{x: 0\.1875, y: 0, z: 0\}", prefab);
        // 효과는 5프레임에 시작하니 처음에는 시작 전, VFX 오브젝트 Boom은 20프레임부터
        Assert.Equal(2, Regex.Matches(prefab, @"  phase: -1\n").Count);
        // 그리는 차례: 뒤 효과·앞 효과 칸이 있어 주인 그림이 가운데
        Assert.Matches(@"m_Name: Sword\n(?:.*\n)*?  m_SortingOrder: 1\n", prefab);

        // 클립: phase는 5프레임(0.5초)까지 −1, 그 뒤 1초에 1씩 끝(5.1초 = 51프레임)까지, emit은 13프레임에 끔
        var clip = File.ReadAllText(Path.Combine(dir.Path, "hero.anim"));
        double end = scene.Length / (double)Fps;
        AssertKeys(Curve(clip, "Sword/Dust", "phase"), (0, -1), (0.5, 0), (end, end - 0.5));
        AssertKeys(Curve(clip, "Sword/Dust", "emit"), (0.5, 1), (1.3, 0));
        Assert.Contains($"attribute: phase\n    path: Sword/Dust\n    classID: 114\n    script: {{fileID: 11500000, guid: {scriptGuid}, type: 3}}", clip);
        // VFX 오브젝트: 20프레임에 켜지며 시작, 방출은 켜짐을 따름
        AssertKeys(Curve(clip, "Sword/Boom/VFX", "phase"), (0, -1), (2, 0), (end, end - 2));
        AssertKeys(Curve(clip, "Sword/Boom/VFX", "emit"), (2, 1));

        // 다시 내보내도 guid·내용이 같음
        var runtimeMeta = File.ReadAllText(UnityMeta.GetMetaPath(dll));
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        Assert.Equal(runtimeMeta, File.ReadAllText(UnityMeta.GetMetaPath(dll)));
        Assert.Equal(prefab, File.ReadAllText(Path.Combine(dir.Path, "hero.prefab")));
        Assert.Equal(scriptGuid, UnityMeta.Read(UnityMeta.GetMetaPath(script)).Guid);
    }

    [Fact]
    public void Unity_RuntimeFolder_IsTheProjectAssetsFolder_WhenInsideAUnityProject()
    {
        using var dir = new TempDir();
        var project = Path.Combine(dir.Path, "Game");
        Directory.CreateDirectory(Path.Combine(project, "ProjectSettings"));
        var folder = Path.Combine(project, "Assets", "Art", "Hero");
        Directory.CreateDirectory(folder);
        Assert.Equal(Path.Combine(project, "Assets", "Chickxel", "VfxRuntime"), AnimEngineExport.UnityRuntimeFolder(folder));
        // Assets 폴더가 있어도 ProjectSettings가 없으면 Unity 프로젝트가 아님
        var loose = Path.Combine(dir.Path, "Assets", "Hero");
        Directory.CreateDirectory(loose);
        Assert.Equal(Path.Combine(loose, "Chickxel", "VfxRuntime"), AnimEngineExport.UnityRuntimeFolder(loose));

        var (scene, _, _) = AnimVfxExportTests.Scene();
        var written = AnimEngineExport.Export(scene, folder, "hero", AnimEngine.Unity);
        Assert.Contains(Path.Combine(project, "Assets", "Chickxel", "VfxRuntime", "ChickxelVfxRuntime.dll"), written);
        // 다른 내보내기도 같은 한 벌을 쓴다(둘이면 Unity가 같은 클래스를 두 번 컴파일하지 못함)
        var other = Path.Combine(project, "Assets", "Art", "Villain");
        var written2 = AnimEngineExport.Export(scene, other, "villain", AnimEngine.Unity);
        Assert.Contains(Path.Combine(project, "Assets", "Chickxel", "VfxRuntime", "ChickxelVfx.cs"), written2);
        Assert.DoesNotContain(written2, p => p.Contains(Path.Combine("Villain", "Chickxel"), StringComparison.Ordinal));
    }

    [Fact]
    public void Unity_SwitchingModes_RemovesTheOtherModesFiles_ButKeepsTheSharedRuntime()
    {
        using var dir = new TempDir();
        var (scene, _, effect) = AnimVfxExportTests.Scene();
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity, vfx: AnimVfxMode.Pixels);
        var frames = Path.Combine(dir.Path, "hero_VFX", "fx_" + effect.Id + "_frames.png");
        Assert.True(File.Exists(frames));
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity, vfx: AnimVfxMode.Runtime);
        Assert.False(File.Exists(frames));
        var bytes = Path.Combine(dir.Path, "hero_VFX", "fx_" + effect.Id + ".bytes");
        var dll = Path.Combine(dir.Path, "Chickxel", "VfxRuntime", "ChickxelVfxRuntime.dll");
        Assert.True(File.Exists(bytes));
        Assert.True(File.Exists(dll));
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity, vfx: AnimVfxMode.Particles);
        Assert.False(File.Exists(bytes));
        Assert.False(File.Exists(UnityMeta.GetMetaPath(bytes)));
        Assert.True(File.Exists(dll));
        Assert.DoesNotContain("ChickxelVfx", File.ReadAllText(Path.Combine(dir.Path, "hero.prefab")));
    }

    [Fact]
    public void Godot_FallsBackToPixelFrames_AndSaysSo()
    {
        using var dir = new TempDir();
        var (scene, _, effect) = AnimVfxExportTests.Scene();
        Assert.Equal(AnimVfxMode.Pixels, AnimEngineExport.EffectiveVfxMode(AnimEngine.Godot, AnimVfxMode.Runtime));
        Assert.Equal(AnimVfxMode.Runtime, AnimEngineExport.EffectiveVfxMode(AnimEngine.Unity, AnimVfxMode.Runtime));
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot);
        Assert.Contains(Path.Combine(dir.Path, "hero_VFX", "fx_" + effect.Id + "_frames.png"), written);
        Assert.DoesNotContain(written, p => p.EndsWith(".bytes", StringComparison.Ordinal) || p.EndsWith(".dll", StringComparison.Ordinal));
        var notes = AnimEngineExport.VfxNotes(scene, AnimEngine.Godot, AnimVfxMode.Runtime);
        Assert.Equal([AnimVfxExportNoteKind.GodotNoRuntime], notes.Select(n => n.Kind));
    }

    [Fact]
    public void Unity_Notes_ListAfterimageEmitters_AndThePreviewRule()
    {
        var (scene, _, effect) = AnimVfxExportTests.Scene();
        effect.Vfx!.Emitters.Add(new VfxEmitter { Name = "Ghost", Texture = VfxBuiltinTextures.Actor });
        var notes = AnimEngineExport.VfxNotes(scene, AnimEngine.Unity, AnimVfxMode.Runtime);
        Assert.Contains(notes, n => n.Kind == AnimVfxExportNoteKind.ActorReadable && n.Name == "Dust" && n.Vfx?.Emitter == "Ghost");
        Assert.Equal(AnimVfxExportNoteKind.UnityRuntime, notes[^1].Kind);
        Assert.DoesNotContain(notes, n => n.Kind == AnimVfxExportNoteKind.UnityPlayMode);

        // 잔상이 있으면 주인 그림을 읽을 수 있게 아틀라스를 Read/Write로, 노드는 주인 그림을 가리킴
        using var dir = new TempDir();
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity);
        Assert.True(UnityMeta.Read(UnityMeta.GetMetaPath(Path.Combine(dir.Path, "hero.png"))).Readable);
        var prefab = File.ReadAllText(Path.Combine(dir.Path, "hero.prefab"));
        Assert.Contains($"actorFrom: {{fileID: {UnityAssetWriter.Id("renderer", "Sword")}}}", prefab);
    }
}
