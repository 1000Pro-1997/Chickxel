using System.Text.RegularExpressions;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Tests;

/// <summary>
/// VFX → Unity(<see cref="VfxUnityExport"/>): 파일 구성(프리팹·텍스처·머티리얼과 메타), 다시 내보내도 guid·참조 유지, 방출기 값이 모듈 값으로 옮겨짐,
/// 하위 방출 대상이 부모의 자식 Sub Emitter가 됨.
/// </summary>
public class VfxUnityExportTests
{
    private static VfxEffect Sample() => new()
    {
        Name = "Boom",
        Duration = 1.5,
        Loop = false,
        PixelsPerUnit = 16,
        Emitters =
        [
            new VfxEmitter
            {
                Name = "Sparks", Rate = 20, Bursts = [new VfxBurst(0.25, 30), new VfxBurst(2, 99)], Lifetime = new(0.5, 1.0),
                Direction = 90, Spread = 30, Speed = new(32, 64), GravityY = -160, Texture = "builtin:soft", Order = 3,
                SubEmitter = "Pop", SubCount = 7,
            },
            new VfxEmitter { Name = "Pop", Rate = 50, Texture = "builtin:star", Blend = VfxBlend.Additive, Trail = true },
            new VfxEmitter { Name = "Off", Enabled = false },
        ],
    };

    [Fact]
    public void Write_CreatesPrefabTexturesAndMaterials_WithMetas()
    {
        using var dir = new TempDir();
        var fx = Sample();
        var expected = VfxUnityExport.OutputPaths(fx, dir.Path, "boom");
        Assert.Empty(Directory.GetFiles(dir.Path));

        var written = VfxUnityExport.Write(fx, dir.Path, "boom");

        Assert.Equal(expected, written);
        Assert.Equal(dir.File("boom.prefab"), written[0]);
        Assert.Equal(2, written.Count(p => p.EndsWith(".png")));
        // 머티리얼: soft(보통), star(더하기), 꼬리(더하기)
        Assert.Equal(3, written.Count(p => p.EndsWith(".mat")));
        foreach (var p in written)
        {
            Assert.True(File.Exists(p), p);
            Assert.Matches("^guid: [0-9a-f]{32}$", File.ReadAllLines(UnityMeta.GetMetaPath(p))[1]);
        }
        var texMeta = File.ReadAllText(UnityMeta.GetMetaPath(dir.File("boom_soft.png")));
        Assert.Contains("    filterMode: 0", texMeta);
        Assert.Contains("  alphaIsTransparency: 1", texMeta);
        Assert.Contains("  textureType: 0", texMeta);
        Assert.Contains("    textureCompression: 0", texMeta);
        // 맨 위 + 방출기 2개(꺼진 방출기 없음)
        var prefab = File.ReadAllText(written[0]);
        Assert.Equal(3, Regex.Matches(prefab, @"^--- !u!198 ", RegexOptions.Multiline).Count);
        Assert.DoesNotContain("m_Name: Off", prefab);
    }

    [Fact]
    public void Rewrite_KeepsGuids_AndReferencesStayConnected()
    {
        using var dir = new TempDir();
        var fx = Sample();
        var paths = VfxUnityExport.Write(fx, dir.Path, "boom");
        var guids = paths.ToDictionary(p => p, Guid);

        fx.Emitters[0].Rate = 5;
        fx.Emitters[0].Order = 9;
        VfxUnityExport.Write(fx, dir.Path, "boom");

        foreach (var p in paths) Assert.Equal(guids[p], Guid(p));
        var prefab = File.ReadAllText(dir.File("boom.prefab"));
        Assert.Contains($"guid: {guids[dir.File("boom_soft.mat")]}, type: 2", prefab);
        Assert.Contains($"guid: {guids[dir.File("boom_star_add.mat")]}, type: 2", prefab);
        Assert.Contains($"guid: {guids[dir.File("boom_soft.png")]}, type: 3", File.ReadAllText(dir.File("boom_soft.mat")));
        Assert.Contains("m_SortingOrder: 9", prefab);

        static string Guid(string path) => UnityMeta.TryRead(UnityMeta.GetMetaPath(path))!.Guid!;
    }

    [Fact]
    public void EmitterValues_MapToModules_InUnityUnits()
    {
        using var dir = new TempDir();
        VfxUnityExport.Write(Sample(), dir.Path, "boom");
        var prefab = File.ReadAllText(dir.File("boom.prefab"));
        var sparks = Component(prefab, "Sparks", 198);

        Assert.Equal("1.5", Value(sparks, "lengthInSec"));
        Assert.Equal("0", Value(sparks, "looping"));
        Assert.Equal("3", Value(sparks, "InitialModule.startLifetime.minMaxState"));
        Assert.Equal("1", Value(sparks, "InitialModule.startLifetime.scalar"));
        Assert.Equal("0.5", Value(sparks, "InitialModule.startLifetime.minScalar"));
        // 속력 px/s ÷ 16, 중력 px/s² ÷ 16(Force over Lifetime, 월드)
        Assert.Equal("4", Value(sparks, "InitialModule.startSpeed.scalar"));
        Assert.Equal("2", Value(sparks, "InitialModule.startSpeed.minScalar"));
        Assert.Equal("1", Value(sparks, "ForceModule.enabled"));
        Assert.Equal("-10", Value(sparks, "ForceModule.y.scalar"));
        Assert.Equal("1", Value(sparks, "ForceModule.inWorldSpace"));
        // 점 모양: 방향 90 ± 30 → 호 60°, 30°부터
        Assert.Equal("10", Value(sparks, "ShapeModule.type"));
        Assert.Equal("60", Value(sparks, "ShapeModule.arc.value"));
        Assert.Equal("{x: 0, y: 0, z: 60}", Value(sparks, "ShapeModule.m_Rotation"));
        // 초당 20, 길이 안의 버스트만(2초 버스트는 길이 1.5 밖)
        Assert.Equal("20", Value(sparks, "EmissionModule.rateOverTime.scalar"));
        Assert.Equal("1", Value(sparks, "EmissionModule.m_BurstCount"));
        Assert.Contains("    - serializedVersion: 2\n      time: 0.25\n", sparks);

        var renderer = Component(prefab, "Sparks", 199);
        Assert.Equal("3", Value(renderer, "m_SortingOrder"));
    }

    [Fact]
    public void SubEmitterTarget_IsChildSubEmitter_ThatOnlyBurstsOnTrigger()
    {
        using var dir = new TempDir();
        VfxUnityExport.Write(Sample(), dir.Path, "boom");
        var prefab = File.ReadAllText(dir.File("boom.prefab"));
        var sparks = Component(prefab, "Sparks", 198);
        var pop = Component(prefab, "Pop", 198);
        var popId = Regex.Match(pop, @"^--- !u!198 &(\d+)", RegexOptions.Multiline).Groups[1].Value;

        Assert.Equal("1", Value(sparks, "SubModule.enabled"));
        Assert.Contains($"      emitter: {{fileID: {popId}}}\n      type: 2\n", sparks);
        Assert.Equal("0", Value(pop, "looping"));
        Assert.Equal("0", Value(pop, "EmissionModule.rateOverTime.scalar"));
        Assert.Equal("1", Value(pop, "EmissionModule.m_BurstCount"));
        Assert.Contains("      countCurve:\n        serializedVersion: 2\n        minMaxState: 0\n        scalar: 7\n", pop);
        Assert.Equal("1", Value(pop, "TrailModule.enabled"));
        // 자식: Pop의 Transform 부모 = Sparks의 Transform
        var sparksTransform = Regex.Match(Object(prefab, "Sparks"), @"component: \{fileID: (\d+)\}").Groups[1].Value;
        Assert.Contains($"m_Father: {{fileID: {sparksTransform}}}", Transform(prefab, "Pop"));
    }

    [Fact]
    public void MultiFrameTexture_IsRelaidWithoutEmptyTiles()
    {
        using var dir = new TempDir();
        var frames = Enumerable.Range(0, 6).Select(_ => new PixelImage(5, 3)).ToList();
        var fx = new VfxEffect
        {
            Textures = [VfxTexture.FromFrames("t1", "Blob", frames)],
            Emitters = [new VfxEmitter { Name = "A", Texture = "t1", FrameMode = VfxFrameMode.Fps, FrameRate = 8 }],
        };
        VfxUnityExport.Write(fx, dir.Path, "fx");

        var png = PngIO.Load(dir.File("fx_Blob.png"));
        Assert.Equal((15, 6), (png.Width, png.Height));
        var ps = Component(File.ReadAllText(dir.File("fx.prefab")), "A", 198);
        Assert.Equal("1", Value(ps, "UVModule.enabled"));
        Assert.Equal("3", Value(ps, "UVModule.tilesX"));
        Assert.Equal("2", Value(ps, "UVModule.tilesY"));
        Assert.Equal("2", Value(ps, "UVModule.timeMode"));
        Assert.Equal("8", Value(ps, "UVModule.fps"));
        // 가로세로 비 5:3 → 시작 크기 = 높이(3 px ÷ 16), Size over Lifetime x 곱 = 5/3
        Assert.Equal("0.1875", Value(ps, "InitialModule.startSize.scalar"));
        Assert.Equal("1", Value(ps, "SizeModule.separateAxes"));
        Assert.Equal("1.6666666", Value(ps, "SizeModule.curve.scalar"));
    }

    [Fact]
    public void Ribbon_IsChildTrailRenderer_TimedByLegacyAnimation()
    {
        using var dir = new TempDir();
        var fx = new VfxEffect
        {
            Name = "Slash", Duration = 1, Loop = false, PixelsPerUnit = 16,
            Emitters =
            [
                new VfxEmitter
                {
                    Name = "Swing", Kind = VfxEmitterKind.Ribbon, TrailLifetime = 0.3, TrailWidth = 4, Delay = 0.2, Order = 2, Blend = VfxBlend.Additive,
                    Shape = new VfxShape { OffsetX = 8, OffsetY = 16 }, StartColor = VfxGradient.Solid(new Color32(255, 0, 0, 255)),
                    ColorOverLife = VfxGradient.Of(new(0, Color32.White), new(1, new Color32(255, 255, 255, 0))),
                },
            ],
        };
        var written = VfxUnityExport.Write(fx, dir.Path, "slash");

        Assert.Equal(VfxUnityExport.OutputPaths(fx, dir.Path, "slash"), written);
        Assert.Equal(["slash.prefab", "slash_trail_add.mat", "slash_ribbons.anim"], written.Select(Path.GetFileName));
        var prefab = File.ReadAllText(dir.File("slash.prefab"));
        Assert.Equal(1, Regex.Matches(prefab, @"^--- !u!198 ", RegexOptions.Multiline).Count); // 맨 위만 ParticleSystem
        var trail = Component(prefab, "Swing", 96);
        Assert.Equal("0.3", Value(trail, "m_Time"));
        Assert.Equal("0.25", Value(trail, "m_Parameters.widthMultiplier"));
        Assert.Equal("{r: 1, g: 0, b: 0, a: 1}", Value(trail, "m_Parameters.colorGradient.key0"));
        Assert.Equal("{r: 1, g: 0, b: 0, a: 0}", Value(trail, "m_Parameters.colorGradient.key1"));
        Assert.Equal("2", Value(trail, "m_SortingOrder"));
        Assert.Equal("0", Value(trail, "m_Emitting")); // 지연 동안 꺼짐
        Assert.Equal("0", Value(trail, "m_Parameters.numCapVertices")); // 우리 리본처럼 끝을 막지 않음(거의 멈춘 앞쪽에 동그라미가 남지 않게)
        Assert.Contains($"guid: {Guid(dir.File("slash_trail_add.mat"))}, type: 2", trail);
        Assert.Contains("m_LocalPosition: {x: 0.5, y: 1, z: 0}", Transform(prefab, "Swing"));

        // 맨 위 Animation이 클립을 자동 재생, 클립은 Swing의 m_Emitting을 0 → 0.2초 켬 → 1.2초 끔
        var anim = Component(prefab, "Slash", 111);
        Assert.Equal("1", Value(anim, "m_PlayAutomatically"));
        Assert.Contains($"guid: {Guid(dir.File("slash_ribbons.anim"))}, type: 2", anim);
        var clip = File.ReadAllText(dir.File("slash_ribbons.anim"));
        Assert.Contains("    attribute: m_Emitting\n    path: Swing\n    classID: 96\n", clip);
        Assert.Equal(["0", "0.2", "1.2"], Regex.Matches(clip, @"^        time: (\S+)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value));
        Assert.Equal(["0", "1", "0"], Regex.Matches(clip, @"^        value: (\S+)$", RegexOptions.Multiline).Select(m => m.Groups[1].Value));

        static string Guid(string path) => UnityMeta.TryRead(UnityMeta.GetMetaPath(path))!.Guid!;
    }

    [Fact]
    public void RateOverDistance_ForcesWorldSpace_ActorEmitterSkipped_WithNotes()
    {
        using var dir = new TempDir();
        var fx = new VfxEffect
        {
            Name = "Walk", PixelsPerUnit = 16,
            Emitters =
            [
                new VfxEmitter { Name = "Dust", Rate = 0, RateOverDistance = 0.5, WorldSpace = false },
                new VfxEmitter { Name = "Ghost", Texture = VfxBuiltinTextures.Actor },
                new VfxEmitter { Name = "Tail", Kind = VfxEmitterKind.Ribbon, WorldSpace = false },
            ],
        };
        var written = VfxUnityExport.Write(fx, dir.Path, "walk");
        var prefab = File.ReadAllText(dir.File("walk.prefab"));

        var dust = Component(prefab, "Dust", 198);
        Assert.Equal("8", Value(dust, "EmissionModule.rateOverDistance.scalar")); // 0.5/px × 16 px/유닛
        Assert.Equal("1", Value(dust, "moveWithTransform"));
        Assert.DoesNotContain("m_Name: Ghost", prefab);
        Assert.DoesNotContain(written, p => p.EndsWith(".anim")); // 되풀이·지연 없는 리본은 늘 켜짐
        Assert.Equal("1", Value(Component(prefab, "Tail", 96), "m_Emitting"));
        Assert.Equal(
        [
            new VfxExportNote(VfxExportNoteKind.DistanceForcesWorld, "Dust"),
            new VfxExportNote(VfxExportNoteKind.ActorSkipped, "Ghost"),
            new VfxExportNote(VfxExportNoteKind.RibbonWorldOnly, "Tail"),
        ], VfxUnityExport.Notes(fx));
    }

    [Fact]
    public void TexturePivot_IsCentredByPadding()
    {
        using var dir = new TempDir();
        var img = new PixelImage(4, 2);
        img.Pixels[0] = new Color32(255, 0, 0, 255);
        var tex = VfxTexture.FromFrames("t1", "Flag", [img]);
        tex.PivotX = 0;
        tex.PivotY = 0;
        VfxUnityExport.Write(new VfxEffect { Textures = [tex], Emitters = [new VfxEmitter { Name = "A", Texture = "t1" }] }, dir.Path, "fx");

        // 왼쪽 위 중심점 → 왼쪽·위에 4·2 px 덧대 중심점이 한가운데(4, 2)
        var png = PngIO.Load(dir.File("fx_Flag.png"));
        Assert.Equal((8, 4), (png.Width, png.Height));
        Assert.Equal(new Color32(255, 0, 0, 255), png.Get(4, 2));
        Assert.Equal(0, png.Get(0, 0).A);
    }

    // ───────────── YAML 읽기 ─────────────

    private static IEnumerable<string> Docs(string yaml) => yaml.Split("\n--- ").Select(d => d.StartsWith("--- ") ? d : "--- " + d);

    private static string Object(string yaml, string name)
        => Docs(yaml).Single(d => d.StartsWith("--- !u!1 ") && d.Contains($"\n  m_Name: {name}\n"));

    private static string Transform(string yaml, string name)
    {
        var go = Regex.Match(Object(yaml, name), @"^--- !u!1 &(\d+)").Groups[1].Value;
        return Docs(yaml).Single(d => d.StartsWith("--- !u!4 ") && d.Contains($"m_GameObject: {{fileID: {go}}}"));
    }

    /// <summary>이름이 <paramref name="name"/>인 오브젝트의 컴포넌트 문서(classID).</summary>
    private static string Component(string yaml, string name, int classId)
    {
        var go = Regex.Match(Object(yaml, name), @"^--- !u!1 &(\d+)").Groups[1].Value;
        return Docs(yaml).Single(d => d.StartsWith($"--- !u!{classId} ") && d.Contains($"m_GameObject: {{fileID: {go}}}"));
    }

    /// <summary>컴포넌트 문서 안의 키 경로(점으로 이음, 첫 키는 컴포넌트 바로 아래) 값.</summary>
    private static string Value(string doc, string path)
    {
        var lines = doc.Split('\n');
        int start = 0, indent = 2;
        string? value = null;
        foreach (var key in path.Split('.'))
        {
            int i = Array.FindIndex(lines, start, l => l.StartsWith(new string(' ', indent) + key + ":"));
            Assert.True(i >= 0, path);
            value = lines[i][(indent + key.Length + 1)..].Trim();
            start = i + 1;
            indent += 2;
        }
        return value!;
    }
}
