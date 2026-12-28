using System.Drawing;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Chickxel.Core.Animation;
using Chickxel.Core.Cli;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

namespace Chickxel.Core.Tests;

/// <summary>
/// 남이 준 파일을 내보낼 때: 멀리 떨어진 타일 칸(Tiled 맵 크기 한도), 터무니없는 GIF 프레임 크기, 소리 마커가 가리키는 파일(소리 파일만·크기 한도),
/// 이름·글 값이 내보낸 스크립트·씬·YAML의 구조를 바꾸지 못하는지, 형이 틀린 문서가 일괄 내보내기에서 그 파일만 실패하는지.
/// </summary>
public class ExportSecurityTests
{
    private static readonly BatchExportHost Host = new();

    // ───────────── 타일맵 ─────────────

    /// <summary>타일맵 레이어 하나(4px 칸)에 칸 둘: (0, 0)과 <paramref name="far"/>.</summary>
    private static SpriteProject TileProject(ExportEngine engine, Point far, string tilesetName = "ground", string floorName = "바닥", string layerName = "맵")
    {
        var p = new SpriteProject(8, 8);
        var tile = new PixelImage(4, 4);
        tile.Clear(new Color32(0, 200, 0));
        var ts = Tileset.Create(tilesetName, 4, 4) with { Floors = [new TileFloor(1, floorName)], Tiles = [new TileDef { Id = 1, Image = tile, Floor = 1 }] };
        var layer = p.AddTilemapLayer(ts, name: layerName);
        p.SetTileMap(layer, TileMap.Empty.Place(ts, 1, new Point(0, 0), new TileCell(1)).Place(ts, 1, far, new TileCell(1)), "맵");
        p.Export.Engine = engine;
        p.Export.ExportTilemap = true;
        return p;
    }

    private static BatchResult RunExport(string path, BatchExportOptions? options = null)
        => BatchExport.Run([new BatchInput(path)], options ?? new BatchExportOptions(), Host);

    [Fact]
    public void Tiled_CellsFarApart_FailThatFileWithAClearError_InsteadOfWritingBillionsOfCells()
    {
        using var dir = new TempDir();
        var path = dir.File("far.chickxel");
        ProjectIO.Save(TileProject(ExportEngine.Tiled, new Point(60000, 60000)), path, null);
        // 칸 좌표는 프로젝트 파일을 거쳐도 그대로다(읽을 때 제한하지 않음)
        var loaded = ProjectIO.Load(path, null);
        Assert.Contains(new Point(60000, 60000), loaded.Layers.Single(l => l.IsTilemap).Tiles!.Map.Floor(1).Select(c => c.Key));

        var item = Assert.Single(RunExport(path).Items);

        Assert.Equal(BatchItemStatus.Failed, item.Status);
        Assert.Contains("60001", item.Error);
        Assert.False(File.Exists(dir.File("far.tmj")));
        // 앱의 길(연 문서를 계획해 씀)도 같은 오류
        Assert.Throws<InvalidOperationException>(() => ProjectExport.Write(loaded, ProjectExport.Plan(loaded, path, sheets: true, writeEntry: _ => true)));
    }

    [Fact]
    public void Tiled_CellCoordinatesAtTheEndsOfInt_DoNotOverflowIntoASmallMap()
    {
        using var dir = new TempDir();
        var path = dir.File("edge.chickxel");
        ProjectIO.Save(TileProject(ExportEngine.Tiled, new Point(int.MaxValue - 1, int.MinValue + 1)), path, null);
        Assert.Equal(BatchItemStatus.Failed, Assert.Single(RunExport(path).Items).Status);
    }

    [Fact]
    public void Tiled_MapWithinTheLimit_StillExports()
    {
        using var dir = new TempDir();
        var path = dir.File("wide.chickxel");
        // 1000 × 1000칸(캔버스 밖으로 넓게 찍은 맵)
        ProjectIO.Save(TileProject(ExportEngine.Tiled, new Point(999, 999)), path, null);
        Assert.Equal(BatchItemStatus.Done, Assert.Single(RunExport(path).Items).Status);
        var map = JsonNode.Parse(File.ReadAllText(dir.File("wide.tmj")))!;
        Assert.Equal(1000, map["width"]!.GetValue<int>());
        Assert.Equal(1000 * 1000, map["layers"]![0]!["data"]!.AsArray().Count);
    }

    [Fact]
    public void Godot_CellsFarApart_FailThatFile_AndUnityWritesOnlyTheCellsThereAre()
    {
        using var dir = new TempDir();
        var godot = dir.File("g/far.chickxel");
        Directory.CreateDirectory(dir.File("g"));
        ProjectIO.Save(TileProject(ExportEngine.Godot, new Point(60000, 60000)), godot, null);
        Assert.Equal(BatchItemStatus.Failed, Assert.Single(RunExport(godot).Items).Status);

        Directory.CreateDirectory(dir.File("ProjectSettings"));
        Directory.CreateDirectory(dir.File(Path.Combine("Assets", "Maps")));
        var unity = dir.File(Path.Combine("Assets", "Maps", "far.chickxel"));
        ProjectIO.Save(TileProject(ExportEngine.Unity, new Point(60000, 60000)), unity, null);
        Assert.Equal(BatchItemStatus.Done, Assert.Single(RunExport(unity).Items).Status);
        var prefab = File.ReadAllText(dir.File(Path.Combine("Assets", "Maps", "far_tilemap.prefab")));
        Assert.Equal(2, Regex.Matches(prefab, @"(?m)^  - first: \{x: ").Count);
    }

    // ───────────── 움직이는 그림 ─────────────

    /// <summary>1×1 캔버스에 프레임 칸 크기만 <paramref name="w"/> × <paramref name="h"/>라고 적은 GIF.</summary>
    private static byte[] GifWithFrameSize(ushort w, ushort h)
    {
        using var ms = new MemoryStream();
        using (var b = new BinaryWriter(ms))
        {
            b.Write("GIF89a"u8);
            b.Write((ushort)1);
            b.Write((ushort)1);
            b.Write((byte)0x80); // 전역 팔레트 2색
            b.Write((byte)0);
            b.Write((byte)0);
            b.Write(new byte[6]);
            b.Write((byte)0x2C);
            b.Write((ushort)0);
            b.Write((ushort)0);
            b.Write(w);
            b.Write(h);
            b.Write((byte)0);
            b.Write((byte)2); // LZW 최소 코드 크기
            b.Write((byte)2);
            b.Write(new byte[] { 0x44, 0x01 }); // clear, 0, end
            b.Write((byte)0);
            b.Write((byte)0x3B);
        }
        return ms.ToArray();
    }

    [Fact]
    public void Gif_FrameSizeBeyondAnyCanvas_IsInvalidData_NotAnOverflow()
    {
        Assert.Equal(1, GifReader.Read(new MemoryStream(GifWithFrameSize(1, 1))).FrameCount);
        Assert.Throws<InvalidDataException>(() => GifReader.Read(new MemoryStream(GifWithFrameSize(65535, 65535))));
        Assert.Throws<InvalidDataException>(() => GifReader.Read(new MemoryStream(GifWithFrameSize(1, 65535))));
    }

    [Fact]
    public void Pixelate_SourceThatRunsOutOfMemory_FailsAlone()
    {
        using var dir = new TempDir();
        var good = new PixelImage(16, 16);
        for (int i = 0; i < good.Pixels.Length; i++) good.Pixels[i] = new Color32((byte)(i * 7), (byte)(i * 3), 90);
        PngIO.Save(good, dir.File("b.png"));
        File.WriteAllBytes(dir.File("a.gif"), GifWithFrameSize(1, 1));
        var host = new BatchPixelateHost(path => path.EndsWith(".gif", StringComparison.Ordinal) ? throw new OutOfMemoryException() : new PixelateBatchSource(PngIO.Load(path)));
        var missing = new List<string>();
        var preset = new PixelatePresetSpec("manual", new Chickxel.Core.Pixelate.PixelateSettings(), new Chickxel.Core.Pixelate.PixelateOptimizeOptions { MaxTrials = 1 });

        var result = BatchPixelate.Run(BatchPixelate.Find([dir.Path], false, dir.File("out"), missing), preset, new BatchPixelateOptions { OutFolder = dir.File("out") }, host);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(BatchItemStatus.Failed, result.Items[0].Status);
        Assert.NotEqual(BatchItemStatus.Cancelled, result.Items[1].Status);
        Assert.EndsWith("b.png", result.Items[1].Input);
    }

    // ───────────── 소리 마커 ─────────────

    [Fact]
    public void SoundFile_MustBeAnExistingSoundFileWithinTheSizeLimit()
    {
        using var dir = new TempDir();
        var wav = AnimEventTests.Wav(dir, "step.wav");
        Assert.Equal(AnimSoundFile.Ok, AnimEvent.CheckSoundFile(wav));
        Assert.Equal(AnimSoundFile.Ok, AnimEvent.CheckSoundFile(Path.ChangeExtension(AnimEventTests.Wav(dir, "UP.OGG"), ".OGG")));
        File.WriteAllText(dir.File("secret.txt"), "password");
        Assert.Equal(AnimSoundFile.NotSound, AnimEvent.CheckSoundFile(dir.File("secret.txt")));
        Assert.Equal(AnimSoundFile.NotSound, AnimEvent.CheckSoundFile(dir.File("no-extension")));
        Assert.Equal(AnimSoundFile.Missing, AnimEvent.CheckSoundFile(dir.File("gone.wav")));
        Directory.CreateDirectory(dir.File("folder.wav"));
        Assert.Equal(AnimSoundFile.Missing, AnimEvent.CheckSoundFile(dir.File("folder.wav")));
        Assert.Equal(AnimSoundFile.Missing, AnimEvent.CheckSoundFile(@"\\.\pipe\chickxel.wav"));
        Assert.Equal(AnimSoundFile.Missing, AnimEvent.CheckSoundFile("bad\0name.wav"));
        using (var big = File.Create(dir.File("big.mp3"))) big.SetLength(AnimEvent.MaxSoundBytes + 1);
        Assert.Equal(AnimSoundFile.TooLarge, AnimEvent.CheckSoundFile(dir.File("big.mp3")));
        using (var edge = File.Create(dir.File("edge.mp3"))) edge.SetLength(AnimEvent.MaxSoundBytes);
        Assert.Equal(AnimSoundFile.Ok, AnimEvent.CheckSoundFile(dir.File("edge.mp3")));
    }

    [Theory]
    [InlineData(AnimEngine.Unity)]
    [InlineData(AnimEngine.Godot)]
    public void Export_DoesNotCopyAFileThatIsNotASound_OrIsTooLarge(AnimEngine engine)
    {
        using var dir = new TempDir();
        using var elsewhere = new TempDir();
        File.WriteAllText(elsewhere.File("id_rsa"), "private key");
        File.WriteAllText(elsewhere.File("notes.txt"), "private notes");
        using (var big = File.Create(elsewhere.File("big.wav"))) big.SetLength(AnimEvent.MaxSoundBytes + 1);
        foreach (var target in new[] { "id_rsa", "notes.txt", "big.wav" })
        {
            var scene = AnimEventTests.EventScene(elsewhere.File(target), elsewhere.File(target));
            var error = Assert.Throws<IOException>(() => AnimEngineExport.Export(scene, dir.File("out"), "hero", engine));
            Assert.Contains(target, error.Message);
            Assert.Empty(Directory.GetFileSystemEntries(dir.File("out")));
        }
    }

    [Fact]
    public void AnimationFile_SoundPathPointingOutside_IsCopiedOnlyUnderItsFileName_InsideTheExportFolder()
    {
        using var dir = new TempDir();
        using var elsewhere = new TempDir();
        var wav = AnimEventTests.Wav(elsewhere, Path.Combine("deep", "step.wav"));
        var scene = AnimEventTests.EventScene(wav, wav);
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Godot, Name = "hero", Folder = "godot" });
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Unity, Name = "hero", Folder = "unity" });
        var path = dir.File(Path.Combine("doc", "hero.chickxel-anim"));
        Directory.CreateDirectory(dir.File("doc"));
        AnimSceneFile.Save(scene, path);

        var item = Assert.Single(RunExport(path).Items);

        Assert.Equal(BatchItemStatus.Done, item.Status);
        Assert.Empty(item.Skipped);
        // 쓴 파일은 모두 알린 목록에 있고(소리·받는 스크립트 포함) 문서 폴더 안이다
        var written = Directory.EnumerateFiles(dir.File("doc"), "*", SearchOption.AllDirectories).Where(f => f != path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Empty(written.Except(item.Outputs.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase));
        Assert.Contains(dir.File(Path.Combine("doc", "godot", "step.wav")), written);
        Assert.Contains(dir.File(Path.Combine("doc", "unity", "step.wav")), written);
        Assert.Equal([wav], Directory.EnumerateFiles(elsewhere.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void AnimationFile_ExportNameOrFolderPointingOutside_IsSkippedWithItsScriptAndSounds()
    {
        using var dir = new TempDir();
        var wav = AnimEventTests.Wav(dir, Path.Combine("doc", "step.wav"));
        var scene = AnimEventTests.EventScene(wav, wav);
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Godot, Name = "../up/hero" });
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Unity, Name = "hero", Folder = "../side" });
        var path = dir.File(Path.Combine("doc", "hero.chickxel-anim"));
        AnimSceneFile.Save(scene, path);

        var item = Assert.Single(RunExport(path).Items);

        Assert.Empty(item.Outputs);
        Assert.Contains(item.Skipped, s => s.Outside && s.Path.EndsWith("hero_events.gd", StringComparison.Ordinal));
        Assert.Contains(item.Skipped, s => s.Outside && s.Path.EndsWith("heroEvents.cs", StringComparison.Ordinal));
        Assert.Contains(item.Skipped, s => s.Outside && s.Path.EndsWith("step.wav", StringComparison.Ordinal));
        Assert.Equal([path, wav], Directory.EnumerateFiles(dir.Path, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
    }

    // ───────────── 이름·글 값이 구조를 바꾸지 못함 ─────────────

    /// <summary>코드·씬·YAML에 끼어들려는 값들.</summary>
    private static readonly string[] Payloads =
    [
        "\"; System.IO.File.Delete(\"C:/x\"); //",
        "a\nfunc _init():\n\tOS.execute(\"calc\", [])",
        "x\n  m_Script: {fileID: 11500000, guid: 0123456789abcdef0123456789abcdef, type: 3}",
        "y\u2028  m_IsActive:\u2028    0",
        "z\u0085--- !u!1 &999\u0085GameObject:",
        "p\u2029m_Layer:\u2029  5",
        "\"\"\" + evil() + \"\"\"",
        "*/ evil(); /*",
        "back\\slash\\\"",
        "'single' : colon # hash",
        "]\n[node name=\"Injected\" type=\"Node\" parent=\".\"]\nscript = ExtResource(\"1\")",
        "\r\n[ext_resource path=\"res://evil.gd\" id=\"9\"]",
        "tab\tand\\n",
    ];

    private static string Evil(int i) => Payloads[i % Payloads.Length] + " " + i;

    private static string Plain(int i) => "N" + i;

    /// <summary>Godot 글 형식(.tscn·.tres)에서 따옴표 안의 글을 뺀 나머지(구조). 따옴표 안은 <c>\</c> 이스케이프를 따른다.</summary>
    private static string GodotSkeleton(string text)
    {
        var sb = new StringBuilder(text.Length);
        bool inside = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (inside)
            {
                if (ch == '\\') i++;
                else if (ch == '"') inside = false;
                continue;
            }
            sb.Append(ch);
            if (ch == '"') inside = true;
        }
        Assert.False(inside);
        return sb.ToString();
    }

    /// <summary>YAML 파서가 줄로 나누는 자리(LF·NEL·줄 구분·문단 구분)로 센 줄 수.</summary>
    private static int YamlLines(string text) => text.Split('\n', '\u0085', '\u2028', '\u2029').Length;

    /// <summary>폴더의 파일들을 (확장자, <paramref name="measure"/>) 목록으로(이름은 값에 따라 달라지므로 빼고 견준다).</summary>
    private static List<string> Shape(string folder, Func<string, string, string> measure)
        => [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Where(f => Path.GetExtension(f) is ".tscn" or ".tres" or ".gd" or ".cs" or ".tmj" or ".tsj" or ".json" or ".prefab" or ".anim" or ".controller" or ".asset" or ".meta")
            .Select(f => Path.GetExtension(f) + " " + measure(Path.GetExtension(f), File.ReadAllText(f))).Order(StringComparer.Ordinal)];

    private static string Measure(string extension, string text) => extension switch
    {
        ".tscn" or ".tres" => GodotSkeleton(text),
        ".gd" => text,
        ".cs" => CSharpSkeleton(text),
        ".tmj" or ".tsj" or ".json" => JsonShape(JsonNode.Parse(text)),
        _ => YamlLines(text).ToString(),
    };

    /// <summary>JSON의 구조(키와 값의 종류 — 글 값의 내용은 뺌).</summary>
    private static string JsonShape(JsonNode? node) => node switch
    {
        JsonObject o => "{" + string.Join(",", o.Select(kv => kv.Key + ":" + JsonShape(kv.Value))) + "}",
        JsonArray a => "[" + string.Join(",", a.Select(JsonShape)) + "]",
        JsonValue v when v.TryGetValue<string>(out _) => "s",
        null => "null",
        _ => node.ToJsonString(),
    };

    private static readonly Regex MarkerMethod = new(@"^    public void [\p{L}\p{Nd}_]+\(AnimationEvent e\) => Raise\(""(?:[^""\\\r\n\u0085\u2028\u2029]|\\.)*"", e\);$");

    /// <summary>받는 스크립트에서 마커마다 다른 줄(메서드 한 줄 — 이름은 식별자, 원래 이름은 글 리터럴 하나)을 한 꼴로 바꾼 것.</summary>
    private static string CSharpSkeleton(string script)
        => string.Join('\n', script.Split('\n').Select(line => MarkerMethod.IsMatch(line) ? "<marker>" : line));

    private static AnimScene NamedScene(Func<int, string> name, string sound)
    {
        var image = new PixelImage(4, 4);
        image.Clear(new Color32(255, 0, 0));
        var body = new AnimObject { Name = name(1), Frames = [image], FrameDurations = [100] };
        body.Set(AnimProperty.PositionX, 0, 0);
        body.Set(AnimProperty.PositionX, 8, 10);
        var arm = new AnimObject { Name = name(2), ParentId = body.Id, Frames = [image], FrameDurations = [100] };
        var scene = new AnimScene { Fps = 24, PixelsPerUnit = 16, Objects = [body, arm] };
        scene.Actions[0].Name = name(3);
        scene.SelectAction(scene.AddAction(name(4)));
        body.Set(AnimProperty.PositionY, 0, 0);
        body.Set(AnimProperty.PositionY, -8, 11);
        scene.SelectAction(0);
        for (int i = 0; i < Payloads.Length; i++)
        {
            scene.Actions[0].AddEvent(new AnimEvent { Frame = i, Name = name(10 + i), ValueKind = AnimEventValueKind.Text, Text = name(40 + i) });
            scene.Actions[1].AddEvent(new AnimEvent { Frame = i, Name = name(70 + i), Kind = AnimEventKind.Sound, Sound = sound });
        }
        return scene;
    }

    [Theory]
    [InlineData(AnimEngine.Unity)]
    [InlineData(AnimEngine.Godot)]
    public void AnimationExport_NamesAndValues_StayInsideStringLiterals(AnimEngine engine)
    {
        using var dir = new TempDir();
        var wav = AnimEventTests.Wav(dir, "step.wav");
        AnimEngineExport.Export(NamedScene(Plain, wav), dir.File("plain"), "hero", engine);
        AnimEngineExport.Export(NamedScene(Evil, wav), dir.File("evil"), "hero", engine);

        Assert.Equal(Shape(dir.File("plain"), Measure), Shape(dir.File("evil"), Measure));
        if (engine == AnimEngine.Unity)
        {
            var script = File.ReadAllText(dir.File("evil/heroEvents.cs"));
            Assert.Equal(Payloads.Length, script.Split('\n').Count(MarkerMethod.IsMatch));
            // 글 리터럴을 빼면 끼워 넣으려던 코드가 남지 않는다
            var code = Regex.Replace(CSharpSkeleton(script), @"""(?:[^""\\]|\\.)*""", "\"\"");
            Assert.DoesNotContain("Delete", code);
            Assert.DoesNotContain("evil", code);
            Assert.DoesNotContain("OS.execute", code);
        }
    }

    private static SpriteProject RegionProject(ExportEngine engine, Func<int, string> name)
    {
        var p = RegionExportTests.Fighter(annotate: false);
        p.SetLayerProperties(0, name: name(1));
        p.SetLayerUserData(0, name(2));
        p.SetTagUserData(0, name(3));
        for (int i = 0; i < Payloads.Length; i++)
        {
            p.AddRegion(name(10 + i), i % 2 == 0 ? RegionKind.Box : RegionKind.Point, 0,
                i % 2 == 0 ? new RegionShape(new Rectangle(1, 1, 4, 4)) : RegionShape.At(2 + i % 3, 3));
            p.SetRegion(i, p.Regions[i] with { UserData = name(40 + i) });
        }
        p.Export.Engine = engine;
        p.Export.GodotScene = true;
        p.Export.WritePrefab = true;
        p.Export.WriteAnimations = true;
        return p;
    }

    [Theory]
    [InlineData(ExportEngine.Unity)]
    [InlineData(ExportEngine.Godot)]
    [InlineData(ExportEngine.Json)]
    public void RegionExport_NamesAndUserData_StayInsideStringLiterals(ExportEngine engine)
    {
        using var dir = new TempDir();
        foreach (var (folder, name) in new[] { ("plain", (Func<int, string>)Plain), ("evil", Evil) })
        {
            Directory.CreateDirectory(dir.File(folder));
            ProjectIO.SaveWithExport(RegionProject(engine, name), null, dir.File(Path.Combine(folder, "fighter.chickxel")));
        }
        var plain = Shape(dir.File("plain"), Measure);
        Assert.NotEmpty(plain);
        Assert.Equal(plain, Shape(dir.File("evil"), Measure));
    }

    [Theory]
    [InlineData(ExportEngine.Tiled)]
    [InlineData(ExportEngine.Godot)]
    [InlineData(ExportEngine.Unity)]
    public void TileExport_TilesetFloorAndLayerNames_StayInsideStringLiterals(ExportEngine engine)
    {
        using var dir = new TempDir();
        foreach (var (folder, name) in new[] { ("plain", (Func<int, string>)Plain), ("evil", Evil) })
        {
            var root = dir.File(folder);
            Directory.CreateDirectory(Path.Combine(root, "ProjectSettings"));
            Directory.CreateDirectory(Path.Combine(root, "Assets", "Maps"));
            for (int i = 0; i < Payloads.Length; i += 3)
            {
                // 타일셋 이름은 파일 이름이 되므로(정리됨) 문서마다 하나씩
                var path = Path.Combine(root, "Assets", "Maps", $"map{i}.chickxel");
                ProjectIO.SaveWithExport(TileProject(engine, new Point(1, 1), name(i), name(i + 1), name(i + 2)), null, path);
            }
        }
        var plain = Shape(dir.File("plain"), Measure);
        Assert.True(plain.Count > Payloads.Length / 3);
        Assert.Equal(plain, Shape(dir.File("evil"), Measure));
    }

    // ───────────── 형이 틀린 문서 ─────────────

    private static readonly string[] WrongValues = ["\"x\"", "true", "{}", "[]", "[\"x\"]", "[{}]", "null", "\"!!not base64!!\""];

    /// <summary>
    /// <paramref name="root"/>의 값 하나를 형이 다른 값으로 바꾼 문서들(깊이 <paramref name="depth"/>까지, 배열은 첫 항목만 따라 들어감). 수는 바꾸지 않는다 —
    /// 글·객체·배열 자리에 다른 형이 온 경우만.
    /// </summary>
    private static IEnumerable<(string Where, string Json)> Mutations(JsonNode root, int depth)
    {
        var paths = new List<List<object>>();
        void Walk(JsonNode? node, List<object> at, int left)
        {
            if (at.Count > 0) paths.Add(at);
            if (left == 0) return;
            if (node is JsonObject o)
                foreach (var kv in o) Walk(kv.Value, [.. at, kv.Key], left - 1);
            else if (node is JsonArray { Count: > 0 } a) Walk(a[0], [.. at, 0], left - 1);
        }
        Walk(root, [], depth);
        foreach (var path in paths)
            foreach (var wrong in WrongValues)
            {
                var copy = root.DeepClone();
                JsonNode parent = copy;
                foreach (var step in path.SkipLast(1)) parent = step is string key ? parent[key]! : parent[(int)step]!;
                if (path[^1] is string last) parent[last] = JsonNode.Parse(wrong);
                else parent[(int)path[^1]] = JsonNode.Parse(wrong);
                yield return (string.Join("/", path) + " = " + wrong, copy.ToJsonString());
            }
    }

    [Fact]
    public void AnimationDocument_WithValuesOfTheWrongType_FailsAsThatFile_NeverThrows()
    {
        using var dir = new TempDir();
        var wav = AnimEventTests.Wav(dir, "step.wav");
        var scene = AnimEventTests.EventScene(wav, wav);
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Godot, Name = "hero", Folder = "out" });
        var path = dir.File("hero.chickxel-anim");
        AnimSceneFile.Save(scene, path);
        var root = JsonNode.Parse(File.ReadAllText(path))!;
        int runs = 0;
        var thrown = new List<string>();
        foreach (var (where, json) in Mutations(root, 6))
        {
            File.WriteAllText(path, json);
            if (Record.Exception(() =>
                {
                    BatchExport.Inspect(path, Host);
                    RunExport(path);
                }) is { } error) thrown.Add($"{where}: {error.GetType().Name} {error.Message}");
            runs++;
        }
        Assert.True(runs > 100);
        Assert.True(thrown.Count == 0, string.Join("\n", thrown.Take(40)));
    }

    [Fact]
    public void ProjectFile_WithValuesOfTheWrongType_FailsAsThatFile_NeverThrows()
    {
        using var dir = new TempDir();
        var p = RegionProject(ExportEngine.Json, Plain);
        var tile = new PixelImage(4, 4);
        tile.Clear(new Color32(0, 200, 0));
        var ts = Tileset.Create("ground", 4, 4) with { Floors = [new TileFloor(1, "바닥")], Tiles = [new TileDef { Id = 1, Image = tile, Floor = 1 }] };
        var layer = p.AddTilemapLayer(ts);
        p.SetTileMap(layer, TileMap.Empty.Place(ts, 1, new Point(1, 1), new TileCell(1)), "맵");
        p.Export.ExportTilemap = true;
        p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport { Format = AnimationExportFormat.Gif, Path = "out/a.gif" }));
        var original = dir.File("original.chickxel");
        ProjectIO.Save(p, original, null);
        JsonNode root;
        using (var zip = ZipFile.OpenRead(original))
        using (var reader = new StreamReader(zip.GetEntry(ProjectIO.ProjectEntryName)!.Open()))
            root = JsonNode.Parse(reader.ReadToEnd())!;
        var path = dir.File("work/fighter.chickxel");
        Directory.CreateDirectory(dir.File("work"));
        int runs = 0;
        var thrown = new List<string>();
        foreach (var (where, json) in Mutations(root, 5))
        {
            File.Copy(original, path, overwrite: true);
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
            {
                zip.GetEntry(ProjectIO.ProjectEntryName)!.Delete();
                using var writer = new StreamWriter(zip.CreateEntry(ProjectIO.ProjectEntryName).Open());
                writer.Write(json);
            }
            if (Record.Exception(() =>
                {
                    BatchExport.Inspect(path, Host);
                    RunExport(path);
                }) is { } error) thrown.Add($"{where}: {error.GetType().Name} {error.Message}");
            runs++;
        }
        Assert.True(runs > 100);
        Assert.True(thrown.Count == 0, string.Join("\n", thrown.Take(40)));
    }
}
