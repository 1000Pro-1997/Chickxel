using System.Globalization;
using System.Text.RegularExpressions;
using Chickxel.Core.Animation;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>
/// 애니메이션 VFX → 엔진(<see cref="AnimEngineExport"/>): VFX를 따로 써서 주인 아래 넣고(Unity Nested Prefab — 다시 내보내도 같은 guid, Godot 씬 인스턴스),
/// 효과 From~To·VFX 오브젝트 켜짐에 맞춰 켜고 방출을 멈춤.
/// </summary>
public class AnimVfxExportTests
{
    private const int Fps = 10;
    private const AnimVfxMode Particles = AnimVfxMode.Particles;

    /// <summary>되풀이 효과: 초당 방출 "Puffs"(수명 0.5초) + 리본 "Trail".</summary>
    private static VfxEffect Dust() => new()
    {
        Name = "Dust",
        Duration = 1,
        Loop = true,
        Emitters =
        [
            new VfxEmitter { Name = "Puffs", Rate = 20, Lifetime = new(0.5), Texture = "builtin:pixel" },
            new VfxEmitter { Name = "Trail", Kind = VfxEmitterKind.Ribbon, TrailLifetime = 0.2, TrailWidth = 4 },
        ],
    };

    /// <summary>한 번 효과: 0초에 10개 터짐.</summary>
    private static VfxEffect Burst() => new()
    {
        Name = "Burst",
        Duration = 0.5,
        Loop = false,
        Emitters = [new VfxEmitter { Name = "Pop", Rate = 0, Bursts = [new VfxBurst(0, 10)], Lifetime = new(0.4), Texture = "builtin:pixel" }],
    };

    /// <summary>칼(효과 5~12프레임) + 자식 VFX 오브젝트 Boom(20프레임에 켜짐).</summary>
    internal static (AnimScene Scene, AnimObject Sword, AnimEffect Effect) Scene()
    {
        var sword = new AnimObject { Name = "Sword", Frames = [new PixelImage(4, 1)], FrameDurations = [100] };
        sword.Frames[0].Set(0, 0, new Color32(255, 0, 0));
        sword.Set(AnimProperty.PositionX, 0, 0);
        sword.Set(AnimProperty.PositionX, 50, 30);
        var boom = new AnimObject { Name = "Boom", ParentId = sword.Id, Vfx = Burst() };
        boom.Set(AnimProperty.Active, 0, 0);
        boom.Set(AnimProperty.Active, 1, 20);
        var scene = new AnimScene { Fps = Fps, PixelsPerUnit = 16, Perspective = false, Objects = [sword, boom] };
        var effect = new AnimEffect { ObjectId = sword.Id, Kind = AnimEffectKind.Vfx, Vfx = Dust(), From = 5, To = 12, OffsetX = 3 };
        scene.Action.Effects.Add(effect);
        return (scene, sword, effect);
    }

    /// <summary>Unity 클립의 값 곡선 하나(경로·속성)의 키(시각, 값). 없으면 null.</summary>
    private static List<(double Time, double Value)>? Curve(string clip, string path, string attribute)
    {
        var m = Regex.Match(clip, @"- serializedVersion: 2\n    curve:\n((?:(?!    attribute:).)*?)    attribute: " + Regex.Escape(attribute) + @"\n    path: " + Regex.Escape(path) + "\n",
            RegexOptions.Singleline);
        if (!m.Success) return null;
        return [.. Regex.Matches(m.Groups[1].Value, @"time: (\S+)\n\s+value: (\S+)\n")
            .Select(k => (double.Parse(k.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(k.Groups[2].Value, CultureInfo.InvariantCulture)))];
    }

    private static void AssertSteps(List<(double Time, double Value)>? keys, params (double Time, double Value)[] expected)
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
    public void Unity_NestsEachVfxPrefab_WithStableGuids_AndKeysActivationAndEmission()
    {
        using var dir = new TempDir();
        var (scene, _, effect) = Scene();
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity, vfx: Particles);
        var vfxPrefab = Path.Combine(dir.Path, "hero_VFX", "fx_" + effect.Id + ".prefab");
        Assert.Contains(vfxPrefab, written);
        Assert.Equal(written.Order(), AnimEngineExport.OutputPaths(scene, dir.Path, "hero", AnimEngine.Unity, Particles).Order());
        var guid = UnityMeta.Read(UnityMeta.GetMetaPath(vfxPrefab)).Guid;
        var prefabPath = Path.Combine(dir.Path, "hero.prefab");
        var prefab = File.ReadAllText(prefabPath);

        // 효과·VFX 오브젝트마다 PrefabInstance(원본 guid) + 주인 Transform의 자식인 stripped Transform
        Assert.Contains($"m_SourcePrefab: {{fileID: 100100000, guid: {guid}, type: 3}}", prefab);
        Assert.Equal(2, Regex.Matches(prefab, @"--- !u!1001 &").Count);
        foreach (Match m in Regex.Matches(prefab, @"--- !u!4 &(\d+) stripped"))
            Assert.Contains($"  - {{fileID: {m.Groups[1].Value}}}", prefab);
        // 처음에는 꺼 둠(클립이 From에 켬)
        Assert.Matches(@"propertyPath: m_Name\n      value: Dust\n(?:.*\n){2}      propertyPath: m_IsActive\n      value: 0", prefab);

        // 다시 내보내도 guid와 프리팹이 같음(씬의 참조가 끊기지 않음)
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity, vfx: Particles);
        Assert.Equal(guid, UnityMeta.Read(UnityMeta.GetMetaPath(vfxPrefab)).Guid);
        Assert.Equal(prefab, File.ReadAllText(prefabPath));

        // 효과: 5프레임에 켜고, 13프레임에 방출(파티클·리본)을 멈추고, 남은 것이 사라진 뒤 끔
        var clip = File.ReadAllText(Path.Combine(dir.Path, "hero.anim"));
        double off = (13 + effect.TailFrames(Fps)) / Fps;
        AssertSteps(Curve(clip, "Sword/Dust", "m_IsActive"), (0, 0), (0.5, 1), (off, 0));
        AssertSteps(Curve(clip, "Sword/Dust/Puffs", "EmissionModule.enabled"), (0, 1), (1.3, 0));
        AssertSteps(Curve(clip, "Sword/Dust/Trail", "m_Emitting"), (0, 1), (1.3, 0));

        // VFX 오브젝트: 노드는 처음 켜지는 20프레임부터(남은 것이 사라질 때까지) 켜짐
        AssertSteps(Curve(clip, "Sword/Boom", "m_IsActive"), (0, 0), (2, 1));
    }

    [Fact]
    public void Godot_InstancesVfxScenes_AndStartsAndStopsThemWithTracks()
    {
        using var dir = new TempDir();
        var (scene, _, effect) = Scene();
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot, vfx: Particles);
        var tscn = File.ReadAllText(Path.Combine(dir.Path, "hero.tscn"));
        Assert.True(File.Exists(Path.Combine(dir.Path, "hero_VFX", "fx_" + effect.Id + ".tscn")));

        var ext = Regex.Match(tscn, $@"\[ext_resource type=""PackedScene"" path=""hero_VFX/fx_{effect.Id}\.tscn"" id=""(\w+)""\]");
        Assert.True(ext.Success);
        Assert.Contains($"[node name=\"Dust\" parent=\"Sword\" instance=ExtResource(\"{ext.Groups[1].Value}\")]\nposition = Vector2(3.0, 0.0)\nvisible = false\n", tscn);
        // VFX 씬은 스스로 시작하지 않고(자동 재생·리본 끔) 애니메이션이 켬
        Assert.Contains("[node name=\"AnimationPlayer\" parent=\"Sword/Dust\"]\nautoplay = \"\"\n", tscn);
        Assert.Contains("[node name=\"Trail\" parent=\"Sword/Dust\"]\nemitting = false\n", tscn);

        string Track(string path) => Regex.Match(tscn, $@"tracks/\d+/path = NodePath\(""{Regex.Escape(path)}""\)\n(?:tracks/\d+/\w+ = [^\n]*\n)*?tracks/\d+/keys = \{{\n(.*?)\n\}}\n",
            RegexOptions.Singleline).Groups[1].Value;
        Assert.Matches(@"PackedFloat32Array\(0\.5, 1\.3\)[\s\S]*""method"": &""play""[\s\S]*""method"": &""stop""", Track("Sword/Dust/AnimationPlayer"));
        Assert.Matches(@"PackedFloat32Array\(0\.5, 1\.3\)[\s\S]*&""restart""[\s\S]*""args"": \[""emitting"", false\][\s\S]*&""set""", Track("Sword/Dust/Trail"));
        Assert.Matches(@"PackedFloat32Array\(1\.3\)[\s\S]*&""set_emitting""", Track("Sword/Dust/Puffs"));
        Assert.Matches(@"PackedFloat32Array\(0\.0, 0\.5, " + Regex.Escape(AnimEngineExport.Num((13 + effect.TailFrames(Fps)) / Fps)) + @"\)[\s\S]*false, true, false", Track("Sword/Dust:visible"));
        // VFX 오브젝트는 처음 보이는 20프레임에 시작
        Assert.Matches(@"PackedFloat32Array\(2\.0\)[\s\S]*&""play""", Track("Sword/Boom/VFX/AnimationPlayer"));
    }

    [Fact]
    public void Godot_TurnsDistanceEmissionIntoRate_FromTheOwnersSpeed()
    {
        using var dir = new TempDir();
        var (scene, _, effect) = Scene();
        // 50px / 3초 이동, 거리 방출 0.5/px → 초당 약 8.3개, 수명 0.5초 → 5개
        effect.Vfx = new VfxEffect
        {
            Name = "Dust", Duration = 1, Loop = true,
            Emitters = [new VfxEmitter { Name = "Puffs", Rate = 0, RateOverDistance = 0.5, Lifetime = new(0.5), Texture = "builtin:pixel" }],
        };
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot, vfx: Particles);
        Assert.Equal(written.Order(), AnimEngineExport.OutputPaths(scene, dir.Path, "hero", AnimEngine.Godot, Particles).Order());
        var vfx = File.ReadAllText(Path.Combine(dir.Path, "hero_VFX", "fx_" + effect.Id + ".tscn"));
        Assert.Contains("type=\"GPUParticles2D\"", vfx);
        Assert.Contains("amount = 5\n", vfx);
        Assert.Contains(AnimEngineExport.VfxNotes(scene, AnimEngine.Godot, Particles), n => n.Kind == AnimVfxExportNoteKind.DistanceAsTime && n.Vfx?.Emitter == "Puffs");
    }

    [Fact]
    public void GodotLook_TurnsDistanceEmissionIntoTheSameRateAsTheExport()
    {
        using var dir = new TempDir();
        var (scene, _, effect) = Scene();
        var puffs = new VfxEmitter { Name = "Puffs", Rate = 0, RateOverDistance = 0.5, Lifetime = new(0.5), MaxParticles = 1000, Texture = "builtin:pixel" };
        effect.Vfx = new VfxEffect { Name = "Dust", Duration = 1, Loop = true, Emitters = [puffs] };
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot, vfx: Particles);
        var vfx = File.ReadAllText(Path.Combine(dir.Path, "hero_VFX", "fx_" + effect.Id + ".tscn"));
        // Godot 모습이 쓰는 빠르기 → 초당 방출 × 수명 = 내보낸 amount
        double rate = VfxGodotExport.DistanceTimeRate(puffs, AnimEngineExport.GodotDistanceSpeeds(scene, effect, null)(puffs));
        Assert.Contains($"amount = {(int)Math.Ceiling(rate * 0.5 - 1e-9)}\n", vfx);
        // 그 빠르기를 받은 Godot 모습 시뮬레이션은 제자리에서도 그 비율로 방출(거리로는 내지 않음)
        var sim = new VfxSimulation(effect.Vfx) { Look = VfxLook.Godot, DistanceSpeed = AnimEngineExport.GodotDistanceSpeeds(scene, effect, null) };
        for (int i = 0; i < 24; i++) sim.Step(1 / 60.0);
        Assert.Equal((int)Math.Floor(rate * 0.4 + 1e-9), sim.ParticleCount);
    }

    [Fact]
    public void Notes_WarnWhenTheOwnerTurnsOffWhileTheVfxIsAlive()
    {
        var (scene, sword, effect) = Scene();
        Assert.DoesNotContain(AnimEngineExport.VfxNotes(scene, AnimEngine.Unity, Particles), n => n.Kind == AnimVfxExportNoteKind.HiddenWithOwner);
        sword.Set(AnimProperty.Active, 1, 0);
        sword.Set(AnimProperty.Active, 0, effect.To + 1);
        Assert.Contains(AnimEngineExport.VfxNotes(scene, AnimEngine.Unity, Particles), n => n.Kind == AnimVfxExportNoteKind.HiddenWithOwner && n.Name == "Dust");
    }

    // ───────────── 픽셀 프레임(기본) ─────────────

    /// <summary>프레임마다 치킥셀이 그 VFX를 그리는지(효과는 주인 오브젝트, VFX 오브젝트는 자기 — 그린 VFX 한 장).</summary>
    private static bool[] Drawn(AnimScene scene, AnimObject of)
        => [.. Enumerable.Range(0, scene.Length).Select(f => AnimRenderer.Layout(scene, f, new AnimView(1, 0, 0), snap: true).Any(q => q.IsEffect && q.Object == of))];

    /// <summary>계단 키(시각, 값)를 장면 프레임마다 켜짐으로.</summary>
    private static bool[] PerFrame(IReadOnlyList<(double Time, double Value)> keys, int length)
        => [.. Enumerable.Range(0, length).Select(f => keys.Last(k => k.Time <= f / (double)Fps + 1e-6).Value >= 0.5)];

    /// <summary>Unity 프리팹에서 이름이 <paramref name="name"/>인 오브젝트의 SpriteRenderer 정렬 순서.</summary>
    private static int SortingOrder(string prefab, string name)
    {
        var go = Regex.Match(prefab, @"--- !u!1 &(\d+)\nGameObject:\n(?:  .*\n)*?  m_Name: " + Regex.Escape(name) + "\n").Groups[1].Value;
        var r = Regex.Match(prefab, @"--- !u!212 &\d+\nSpriteRenderer:\n(?:  .*\n)*?  m_GameObject: \{fileID: " + go + @"\}\n(?:  .*\n)*?  m_SortingOrder: (-?\d+)\n");
        Assert.True(r.Success, name);
        return int.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    [Fact]
    public void UnityPixels_KeyWhatChickxelDrawsPerFrame_RightBehindTheOwner_WithStableNames()
    {
        using var dir = new TempDir();
        var (scene, sword, effect) = Scene();
        var boom = scene.Objects[1];
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity, vfx: AnimVfxMode.Pixels);
        Assert.Equal(written.Order(), AnimEngineExport.OutputPaths(scene, dir.Path, "hero", AnimEngine.Unity, AnimVfxMode.Pixels).Order());
        // VFX마다 아틀라스 한 장(+ 스프라이트 칸 .meta)만 — 파티클 프리팹은 없음
        var sheet = Path.Combine(dir.Path, "hero_VFX", "fx_" + effect.Id + "_frames.png");
        var boomSheet = Path.Combine(dir.Path, "hero_VFX", "obj_" + boom.Id + "_frames.png");
        Assert.Equal(new[] { sheet, UnityMeta.GetMetaPath(sheet), boomSheet, UnityMeta.GetMetaPath(boomSheet) }.Order(),
            Directory.GetFiles(Path.Combine(dir.Path, "hero_VFX")).Order());
        var guid = UnityMeta.Read(UnityMeta.GetMetaPath(sheet)).Guid;
        var prefabPath = Path.Combine(dir.Path, "hero.prefab");
        var prefab = File.ReadAllText(prefabPath);
        Assert.DoesNotContain("--- !u!1001 &", prefab);

        // 그리는 차례: 뒤 효과는 칼 그림 바로 뒤, VFX 오브젝트는 자기 자리 앞
        Assert.Equal(SortingOrder(prefab, "Sword") - 1, SortingOrder(prefab, "Dust_VFX"));
        Assert.True(SortingOrder(prefab, "Boom_VFX") > SortingOrder(prefab, "Sword"));

        // 장면 프레임마다: 치킥셀이 그리는 프레임에만 켜짐, 그 프레임의 그림 자리(왼쪽 위 — 유닛, y 위), 스프라이트는 이 아틀라스에서
        var clip = File.ReadAllText(Path.Combine(dir.Path, "hero.anim"));
        int length = scene.Length;
        var drawn = Drawn(scene, sword);
        Assert.Contains(true, drawn);
        Assert.Equal(drawn, PerFrame(Curve(clip, "Dust_VFX", "m_IsActive")!, length));
        Assert.Equal(Drawn(scene, boom), PerFrame(Curve(clip, "Boom_VFX", "m_IsActive")!, length));
        var moves = Regex.Match(clip, @"      m_Curve:\n((?:(?!      m_PreInfinity).*\n)*?)      m_PreInfinity: 2\n      m_PostInfinity: 2\n      m_RotationOrder: 4\n    path: Dust_VFX\n");
        var keys = Regex.Matches(moves.Groups[1].Value, @"time: (\S+)\n        value: \{x: (\S+), y: (\S+), z: 0\}")
            .Select(m => (Time: double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                X: double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), Y: double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture))).ToList();
        for (int f = 0; f < length; f++)
        {
            if (AnimRenderer.VfxPixels(scene, f, effect, null) is not { } px) continue;
            var at = keys.Last(k => k.Time <= f / (double)Fps + 1e-6);
            Assert.Equal((px.X / 16.0, -px.Y / 16.0), (at.X, at.Y));
        }
        var sprites = Regex.Match(clip, @"((?:    - time: \S+\n      value: [^\n]*\n)+)    attribute: m_Sprite\n    path: Dust_VFX\n").Groups[1].Value;
        Assert.All(Regex.Matches(sprites, @"value: \{fileID: -?\d+, guid: (\w+), type: 3\}"), m => Assert.Equal(guid, m.Groups[1].Value));
        Assert.True(Regex.Matches(sprites, "time:").Count > 1);

        // 다시 내보내도 같은 guid·프리팹
        AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Unity, vfx: AnimVfxMode.Pixels);
        Assert.Equal(guid, UnityMeta.Read(UnityMeta.GetMetaPath(sheet)).Guid);
        Assert.Equal(prefab, File.ReadAllText(prefabPath));
    }

    [Fact]
    public void GodotPixels_ShowChickxelsPixelsPerFrame_InChickxelsDrawOrder()
    {
        using var dir = new TempDir();
        var (scene, sword, effect) = Scene();
        var boom = scene.Objects[1];
        var written = AnimEngineExport.Export(scene, dir.Path, "hero", AnimEngine.Godot);
        Assert.Equal(written.Order(), AnimEngineExport.OutputPaths(scene, dir.Path, "hero", AnimEngine.Godot).Order());
        var tscn = File.ReadAllText(Path.Combine(dir.Path, "hero.tscn"));
        var ext = Regex.Match(tscn, $@"\[ext_resource type=""Texture2D"" path=""hero_VFX/fx_{effect.Id}_frames\.png"" id=""(\w+)""\]");
        Assert.True(ext.Success);
        Assert.DoesNotContain("PackedScene", tscn);
        // 맨 위 아래 Sprite2D(왼쪽 위 기준). 차례: 뒤 효과(0) · 칼(1) · Boom · Boom 그림(3)
        Assert.Matches(@"\[node name=""Dust_VFX"" type=""Sprite2D"" parent="".""\]\nvisible = false\nz_as_relative = false\n", tscn);
        Assert.Contains("[node name=\"Sword\" type=\"Sprite2D\" parent=\".\"]\nz_index = 1\n", tscn);
        Assert.Matches(@"\[node name=""Boom_VFX"" type=""Sprite2D"" parent="".""\]\nvisible = false\nz_index = 3\n", tscn);

        string Track(string path) => Regex.Match(tscn, $@"tracks/\d+/path = NodePath\(""{Regex.Escape(path)}""\)\n(?:tracks/\d+/\w+ = [^\n]*\n)*?tracks/\d+/keys = \{{\n(.*?)\n\}}\n",
            RegexOptions.Singleline).Groups[1].Value;
        List<(double Time, string Value)> Keys(string path)
        {
            var t = Track(path);
            var times = Regex.Match(t, @"""times"": PackedFloat32Array\(([^)]*)\)").Groups[1].Value.Split(", ").Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToList();
            var values = Regex.Matches(Regex.Match(t, @"""values"": \[(.*)\]").Groups[1].Value, @"(?:SubResource\(""\w+""\)|Vector2\([^)]*\)|true|false|null)")
                .Select(m => m.Value).ToList();
            Assert.Equal(times.Count, values.Count);
            return [.. times.Zip(values)];
        }
        string At(List<(double Time, string Value)> keys, int f) => keys.Last(k => k.Time <= f / (double)Fps + 1e-6).Value;

        // 프레임마다: 치킥셀이 그리는 프레임에만 보이고, 그 그림(아틀라스 칸)과 자리가 치킥셀이 그린 픽셀과 같음
        var regions = Regex.Matches(tscn, @"\[sub_resource type=""AtlasTexture"" id=""(\w+)""\]\natlas = ExtResource\(""" + ext.Groups[1].Value + @"""\)\nregion = Rect2\((\d+), (\d+), (\d+), (\d+)\)")
            .ToDictionary(m => $"SubResource(\"{m.Groups[1].Value}\")", m => new System.Drawing.Rectangle(
                int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
                int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture)));
        var sheet = PngIO.Load(Path.Combine(dir.Path, "hero_VFX", "fx_" + effect.Id + "_frames.png"));
        var visible = Keys("Dust_VFX:visible");
        var texture = Keys("Dust_VFX:texture");
        var position = Keys("Dust_VFX:position");
        int length = scene.Length, shown = 0;
        Assert.Equal(Drawn(scene, sword), Enumerable.Range(0, length).Select(f => At(visible, f) == "true"));
        Assert.Equal(Drawn(scene, boom), Enumerable.Range(0, length).Select(f => At(Keys("Boom_VFX:visible"), f) == "true"));
        for (int f = 0; f < length; f++)
        {
            if (AnimRenderer.VfxPixels(scene, f, effect, null) is not { } px) continue;
            shown++;
            Assert.True(sheet.Crop(regions[At(texture, f)]).ContentEquals(px.Image), $"frame {f}");
            Assert.Equal($"Vector2({AnimEngineExport.Num(px.X)}, {AnimEngineExport.Num(px.Y)})", At(position, f));
        }
        Assert.True(shown > 1);
        // 그림·자리는 바뀌는 프레임에만 키(장면 프레임보다 많지 않음), 같은 그림은 칸 하나
        Assert.True(texture.Count <= length && regions.Count <= shown);
    }

    [Fact]
    public void SwitchingVfxMode_RemovesTheOtherModesFiles()
    {
        using var dir = new TempDir();
        var (scene, _, effect) = Scene();
        var sub = Path.Combine(dir.Path, "hero_VFX");
        foreach (var engine in new[] { AnimEngine.Unity, AnimEngine.Godot })
        {
            var particles = AnimEngineExport.Export(scene, dir.Path, "hero", engine, vfx: Particles);
            Assert.Contains(Path.Combine(sub, "fx_" + effect.Id + (engine == AnimEngine.Unity ? ".prefab" : ".tscn")), particles);
            var pixels = AnimEngineExport.Export(scene, dir.Path, "hero", engine, vfx: AnimVfxMode.Pixels);
            Assert.Equal(pixels.Where(p => p.StartsWith(sub, StringComparison.Ordinal)).Order(), Directory.GetFiles(sub).Order());
            particles = AnimEngineExport.Export(scene, dir.Path, "hero", engine, vfx: Particles);
            Assert.Equal(particles.Where(p => p.StartsWith(sub, StringComparison.Ordinal)).Order(), Directory.GetFiles(sub).Order());
            Directory.Delete(dir.Path, true);
        }
    }
}
