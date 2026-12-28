using System.Drawing;
using System.Text.Json;
using Chickxel.Core.Animation;
using Chickxel.Core.Cli;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

namespace Chickxel.Core.Tests;

public class BatchExportTests
{
    private static readonly BatchExportHost Host = new();

    /// <summary>프레임 3장(태그 walk 1~2·hit 3), 자리 있는 레이어, 타일맵 레이어가 있는 문서.</summary>
    private static SpriteProject Sample(int seed = 1)
    {
        var p = new SpriteProject(8, 8);
        p.AddFrame();
        p.AddFrame();
        for (int f = 0; f < 3; f++) p.SetCel(0, f, TestUtil.RandomImage(8, 8, seed * 10 + f, opaque: true));
        p.AddTag("walk", 0, 1);
        p.AddTag("hit", 2, 2);
        var arm = p.AddPart(null, "Arm", 4, 4, new Point(2, 2));
        p.SetCel(p.IndexOf(arm), 0, TestUtil.RandomImage(4, 4, seed * 10 + 7, opaque: true));
        var tile = new PixelImage(4, 4);
        tile.Clear(new Color32(0, 200, 0));
        var ts = Tileset.Create("ground", 4, 4) with { Floors = [new TileFloor(1, "바닥")], Tiles = [new TileDef { Id = 1, Image = tile, Floor = 1 }] };
        var map = p.AddTilemapLayer(ts);
        p.BeginTileStroke(map);
        p.SetStrokeTileMap(map.Tiles!.Map.Place(ts, 1, new Point(1, 1), new TileCell(1)));
        Assert.True(p.CommitTileStroke("찍기"));
        return p;
    }

    /// <summary>목록: 프로젝트 시트(JSON 데이터) + 배율 2 시트 줄(Godot) + GIF(walk) + 프레임마다 PNG.</summary>
    private static void AddExportList(SpriteProject p)
    {
        p.Export.Engine = ExportEngine.Json;
        var big = p.Export.CloneSheet();
        big.FileName = "hero_big";
        big.Folder = "big";
        big.Common.Scale = 2;
        big.Engine = ExportEngine.Godot;
        big.GodotScene = true;
        big.ExportOnSave = false;
        p.Export.Entries.Add(ExportEntry.ForSheet(big));
        p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport { Format = AnimationExportFormat.Gif, Path = "anim/walk.gif", TagName = "walk", Scale = 2, OnSave = true }));
        p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport { Format = AnimationExportFormat.FramePngs, Path = "frames" }));
    }

    private static string Save(SpriteProject p, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ProjectIO.Save(p, path, null);
        return path;
    }

    private static BatchResult Run(BatchExportOptions options, params string[] inputs)
    {
        var missing = new List<string>();
        var found = BatchExport.Find(inputs, recursive: true, missing);
        Assert.Empty(missing);
        return BatchExport.Run(found, options, Host);
    }

    /// <summary>폴더 아래 모든 파일(상대 경로 → 바이트), <paramref name="except"/> 확장자는 빼고.</summary>
    private static SortedDictionary<string, byte[]> Files(string folder, params string[] except)
    {
        var map = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var f in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            if (!except.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                map[Path.GetRelativePath(folder, f).Replace('\\', '/')] = File.ReadAllBytes(f);
        return map;
    }

    [Fact]
    public void SavedList_WritesTheSameBytesAsTheAppExport_ForEveryRow()
    {
        using var dir = new TempDir();
        var p = Sample();
        AddExportList(p);
        var reference = Save(p, dir.File("ref/hero.chickxel"));
        File.Copy(reference, Save(p, dir.File("cli/hero.chickxel")), overwrite: true);

        // 앱의 길: 연 문서로 모든 줄을 계획해 쓴다
        var opened = ProjectIO.Load(reference, null);
        ProjectExport.Write(opened, ProjectExport.Plan(opened, reference, sheets: true, writeEntry: _ => true));

        var result = Run(new BatchExportOptions(), dir.File("cli/hero.chickxel"));

        Assert.Equal(0, result.ExitCode);
        var item = Assert.Single(result.Items);
        Assert.Equal(BatchItemStatus.Done, item.Status);
        var expected = Files(dir.File("ref"));
        var actual = Files(dir.File("cli"));
        Assert.Equal(expected.Keys, actual.Keys);
        foreach (var (name, bytes) in expected) Assert.True(bytes.AsSpan().SequenceEqual(actual[name]), name);
        // 결과로 알린 파일 = 새로 생긴 파일 전부(프로젝트 파일 빼고)
        Assert.Equal(actual.Keys.Where(k => k != "hero.chickxel"),
            item.Outputs.Select(o => Path.GetRelativePath(dir.File("cli"), o).Replace('\\', '/')).Order(StringComparer.Ordinal));
        Assert.Contains("hero.png", actual.Keys);
        Assert.Contains("hero.json", actual.Keys);
        Assert.Contains("big/hero_big.tscn", actual.Keys);
        Assert.Contains("anim/walk.gif", actual.Keys);
        Assert.Contains("frames/hero_003.png", actual.Keys);
    }

    [Fact]
    public void ExportingDoesNotTouchTheProjectFile()
    {
        using var dir = new TempDir();
        var p = Sample();
        AddExportList(p);
        var path = Save(p, dir.File("hero.chickxel"));
        var before = File.ReadAllBytes(path);
        var stamp = File.GetLastWriteTimeUtc(path);

        Run(new BatchExportOptions(), path);

        Assert.True(before.AsSpan().SequenceEqual(File.ReadAllBytes(path)));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(path));
    }

    [Fact]
    public void OnSaveOnly_MakesWhatSavingInTheAppMakes()
    {
        using var dir = new TempDir();
        var p = Sample();
        AddExportList(p);
        var path = Save(p, dir.File("hero.chickxel"));

        var item = Assert.Single(Run(new BatchExportOptions { OnSaveOnly = true }, path).Items);

        Assert.True(File.Exists(dir.File("hero.png")));
        Assert.True(File.Exists(dir.File("anim/walk.gif")));
        Assert.False(Directory.Exists(dir.File("big")));
        Assert.False(Directory.Exists(dir.File("frames")));
        Assert.Equal(3, item.Outputs.Count); // 시트·JSON·GIF
    }

    [Fact]
    public void DryRun_ListsTheFiles_AndWritesNothing()
    {
        using var dir = new TempDir();
        var p = Sample();
        AddExportList(p);
        var path = Save(p, dir.File("hero.chickxel"));

        var result = Run(new BatchExportOptions { DryRun = true }, path);

        var item = Assert.Single(result.Items);
        Assert.Equal(BatchItemStatus.Planned, item.Status);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["hero.chickxel"], Files(dir.Path).Keys);
        string[] expected = ["hero.png", "hero.json", "big/hero_big.png", "big/hero_big.tres", "big/hero_big.tscn", "anim/walk.gif",
            "frames/hero_001.png", "frames/hero_002.png", "frames/hero_003.png"];
        Assert.Equal(expected.Order(), item.Outputs.Select(o => Path.GetRelativePath(dir.Path, o).Replace('\\', '/')).Order());
    }

    [Fact]
    public void SavedPathsOutsideTheProjectFolder_AreSkippedAndReported_UnlessAllowed()
    {
        using var dir = new TempDir();
        var p = Sample();
        p.Export.Folder = Path.GetFullPath(dir.File("elsewhere"));                      // 절대 경로
        p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport { Format = AnimationExportFormat.Gif, Path = "../up/escape.gif" })); // ..
        var named = p.Export.CloneSheet();
        named.Folder = null;
        named.FileName = "../../sneaky";                                               // 이름의 폴더 부분은 쓰이지 않는다(이름만)
        p.Export.Entries.Add(ExportEntry.ForSheet(named));
        p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport { Format = AnimationExportFormat.Gif, Path = "ok/inside.gif" }));
        var path = Save(p, dir.File("deep/proj/hero.chickxel"));

        var result = Run(new BatchExportOptions(), path);

        var item = Assert.Single(result.Items);
        Assert.Equal(1, result.ExitCode);
        Assert.Equal([Path.GetFullPath(dir.File("deep/proj/sneaky.png")), Path.GetFullPath(dir.File("deep/proj/ok/inside.gif"))], item.Outputs);
        Assert.True(File.Exists(dir.File("deep/proj/ok/inside.gif")));
        Assert.True(File.Exists(dir.File("deep/proj/sneaky.png")));
        Assert.Equal(2, item.Skipped.Count);
        Assert.False(Directory.Exists(dir.File("elsewhere")));
        Assert.False(Directory.Exists(dir.File("deep/up")));
        Assert.Equal(["deep/proj/hero.chickxel", "deep/proj/ok/inside.gif", "deep/proj/sneaky.png"], Files(dir.Path).Keys);
        Assert.Contains(item.Skipped, s => s.Path == Path.GetFullPath(dir.File("elsewhere/hero.png")));

        var allowed = Run(new BatchExportOptions { AllowOutside = true }, path);

        Assert.Equal(0, allowed.ExitCode);
        Assert.Empty(allowed.Items[0].Skipped);
        Assert.True(File.Exists(dir.File("elsewhere/hero.png")));
        Assert.True(File.Exists(dir.File("deep/up/escape.gif")));
    }

    [Fact]
    public void OutFolder_RebasesSavedRelativePaths_AndIsTheBoundary()
    {
        using var dir = new TempDir();
        var p = Sample();
        AddExportList(p);
        p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport { Format = AnimationExportFormat.Apng, Path = "../beside.png" }));
        var path = Save(p, dir.File("src/hero.chickxel"));

        var result = Run(new BatchExportOptions { OutFolder = dir.File("build") }, path);

        var item = Assert.Single(result.Items);
        Assert.True(File.Exists(dir.File("build/hero.png")));
        Assert.True(File.Exists(dir.File("build/big/hero_big.png")));
        Assert.True(File.Exists(dir.File("build/anim/walk.gif")));
        Assert.Equal(["hero.chickxel"], Files(dir.File("src")).Keys);          // 원본 폴더에는 아무것도 생기지 않음
        Assert.False(File.Exists(dir.File("build/hero.chickxel")));            // 기준 경로의 프로젝트 파일은 만들지 않음
        Assert.Equal(Path.GetFullPath(dir.File("beside.png")), Assert.Single(item.Skipped).Path);
        Assert.False(File.Exists(dir.File("beside.png")));
    }

    [Fact]
    public void FolderInput_KeepsSubfolders_UnderTheOutFolder()
    {
        using var dir = new TempDir();
        Save(Sample(1), dir.File("art/hero.chickxel"));
        Save(Sample(2), dir.File("art/npc/hero.chickxel"));
        var missing = new List<string>();

        var flat = BatchExport.Find([dir.File("art")], recursive: false, missing);
        var deep = BatchExport.Find([dir.File("art")], recursive: true, missing);
        var result = BatchExport.Run(deep, new BatchExportOptions { OutFolder = dir.File("out"), Format = BatchExportFormat.Png }, Host);

        Assert.Single(flat);
        Assert.Equal(2, deep.Count);
        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(dir.File("out/hero.png")));
        Assert.True(File.Exists(dir.File("out/npc/hero.png")));
        Assert.False(File.ReadAllBytes(dir.File("out/hero.png")).AsSpan().SequenceEqual(File.ReadAllBytes(dir.File("out/npc/hero.png"))));
    }

    [Fact]
    public void TwoInputsMakingTheSameFile_TheSecondFails_AndTheFirstStays()
    {
        using var dir = new TempDir();
        var a = Save(Sample(1), dir.File("a/hero.chickxel"));
        var b = Save(Sample(2), dir.File("b/hero.chickxel"));

        var result = Run(new BatchExportOptions { OutFolder = dir.File("out"), Format = BatchExportFormat.Png }, a, b);

        Assert.Equal(1, result.ExitCode);
        Assert.Equal(BatchItemStatus.Done, result.Items[0].Status);
        Assert.Equal(BatchItemStatus.Failed, result.Items[1].Status);
        // 먼저 쓴 입력의 결과가 그대로 남는다
        Run(new BatchExportOptions { OutFolder = dir.File("alone"), Format = BatchExportFormat.Png }, a);
        Assert.True(File.ReadAllBytes(dir.File("alone/hero.png")).AsSpan().SequenceEqual(File.ReadAllBytes(dir.File("out/hero.png"))));
    }

    [Fact]
    public void BrokenFile_FailsAlone_AndTheRestStillExport()
    {
        using var dir = new TempDir();
        File.WriteAllText(dir.File("a-broken.chickxel"), "not a zip");
        Save(Sample(), dir.File("b-good.chickxel"));
        File.WriteAllText(dir.File("c-broken.chickxel-anim"), "{ \"format\": \"other\" }");
        var seen = new Observer();
        var missing = new List<string>();

        var result = BatchExport.Run(BatchExport.Find([dir.Path, dir.File("nope.chickxel")], false, missing), new BatchExportOptions(), Host, seen);

        Assert.Equal(["nope.chickxel"], missing.Select(Path.GetFileName));
        Assert.Equal(1, result.ExitCode);
        Assert.Equal([BatchItemStatus.Failed, BatchItemStatus.Done, BatchItemStatus.Failed], result.Items.Select(i => i.Status));
        Assert.All(result.Items.Where(i => i.Status == BatchItemStatus.Failed), i => Assert.False(string.IsNullOrWhiteSpace(i.Error)));
        Assert.True(File.Exists(dir.File("b-good.png")));
        Assert.Equal(["0/3", "0 done", "1/3", "1 done", "2/3", "2 done"], seen.Log);
    }

    private sealed class Observer : IBatchObserver
    {
        public List<string> Log { get; } = [];
        public void Started(int index, int count, string path, WorkProgress work) => Log.Add($"{index}/{count}");
        public void Finished(int index, int count, BatchItemResult result) => Log.Add($"{index} done");
    }

    [Fact]
    public void ProjectWithoutExportRows_IsPassedOver_NotAFailure()
    {
        using var dir = new TempDir();
        var p = Sample();
        p.Export.ExportFrames = p.Export.ExportParts = false;
        var path = Save(p, dir.File("hero.chickxel"));

        var result = Run(new BatchExportOptions(), path);

        Assert.Equal(BatchItemStatus.Nothing, Assert.Single(result.Items).Status);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["hero.chickxel"], Files(dir.Path).Keys);
        Assert.Equal((0, 0), (BatchExport.Inspect(path, Host).Rows, BatchExport.Inspect(path, Host).OnSaveRows));
    }

    [Fact]
    public void Inspect_CountsSavedRows_WithoutDecodingCels()
    {
        using var dir = new TempDir();
        var p = Sample();
        AddExportList(p);
        var path = Save(p, dir.File("hero.chickxel"));
        File.WriteAllText(dir.File("bad.chickxel"), "x");

        var info = BatchExport.Inspect(path, Host);

        Assert.Equal((4, 2, null), (info.Rows, info.OnSaveRows, info.Error));
        Assert.NotNull(BatchExport.Inspect(dir.File("bad.chickxel"), Host).Error);
    }

    [Fact]
    public void RowWhoseTagIsGone_IsSkipped_LikeInTheApp()
    {
        using var dir = new TempDir();
        var p = Sample();
        p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport { Format = AnimationExportFormat.Gif, Path = "gone.gif", TagName = "jump" }));
        var path = Save(p, dir.File("hero.chickxel"));

        var result = Run(new BatchExportOptions(), path);

        var item = Assert.Single(result.Items);
        Assert.Equal(1, result.ExitCode);
        Assert.True(File.Exists(dir.File("hero.png")));
        Assert.False(File.Exists(dir.File("gone.gif")));
        Assert.Equal(Path.GetFullPath(dir.File("gone.gif")), Assert.Single(item.Skipped).Path);
    }

    // ───────────── 형식 하나 ─────────────

    [Fact]
    public void Format_Gif_WithTag_MatchesTheAppAnimationExport()
    {
        using var dir = new TempDir();
        var path = Save(Sample(), dir.File("hero.chickxel"));
        var reference = ProjectIO.Load(path, null);
        AnimationExportWriter.Export(reference, new AnimationExport { Format = AnimationExportFormat.Gif, Path = dir.File("ref.gif"), TagName = "walk", Scale = 3 }, path);

        var result = Run(new BatchExportOptions { Format = BatchExportFormat.Gif, Tag = "walk", Scale = 3, OutFolder = dir.File("out") }, path);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal([Path.GetFullPath(dir.File("out/hero_walk.gif"))], result.Items[0].Outputs);
        Assert.True(File.ReadAllBytes(dir.File("ref.gif")).AsSpan().SequenceEqual(File.ReadAllBytes(dir.File("out/hero_walk.gif"))));
    }

    [Fact]
    public void Format_Frames_WithRange_WritesThoseFramesInOrder()
    {
        using var dir = new TempDir();
        var path = Save(Sample(), dir.File("hero.chickxel"));
        var p = ProjectIO.Load(path, null);

        var result = Run(new BatchExportOptions { Format = BatchExportFormat.Frames, Frames = (2, 3), OutFolder = dir.File("out") }, path);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(["hero_001.png", "hero_002.png"], Files(dir.File("out")).Keys);
        Assert.True(PngIO.Load(dir.File("out/hero_001.png")).ContentEquals(ProjectExport.CompositeFrame(p, 1, ProjectExport.NewCache())));
        Assert.True(PngIO.Load(dir.File("out/hero_002.png")).ContentEquals(ProjectExport.CompositeFrame(p, 2, ProjectExport.NewCache())));
    }

    [Fact]
    public void Format_Sheet_WithTagAndScale_ExportsOnlyThoseFramesEnlarged()
    {
        using var dir = new TempDir();
        var path = Save(Sample(), dir.File("hero.chickxel"));

        var whole = Run(new BatchExportOptions { Format = BatchExportFormat.Json, OutFolder = dir.File("all") }, path);
        var small = Run(new BatchExportOptions { Format = BatchExportFormat.Json, Tag = "hit", OutFolder = dir.File("small") }, path);
        var hit = Run(new BatchExportOptions { Format = BatchExportFormat.Json, Tag = "hit", Scale = 2, OutFolder = dir.File("hit") }, path);

        Assert.Equal((0, 0, 0), (whole.ExitCode, small.ExitCode, hit.ExitCode));
        using var all = JsonDocument.Parse(File.ReadAllText(dir.File("all/hero.json")));
        using var one = JsonDocument.Parse(File.ReadAllText(dir.File("hit/hero.json")));
        Assert.Equal(3, FrameCount(all));
        Assert.Equal(1, FrameCount(one));
        Assert.Equal(8, PngIO.Load(dir.File("small/hero.png")).Height);
        Assert.Equal(16, PngIO.Load(dir.File("hit/hero.png")).Height);
        // 남긴 프레임은 원래 세 번째 프레임의 그림
        Assert.True(PngIO.Load(dir.File("small/hero.png")).ContentEquals(ProjectExport.CompositeFrame(ProjectIO.Load(path, null), 2, ProjectExport.NewCache())));

        static int FrameCount(JsonDocument d)
            => d.RootElement.GetProperty("frames") is { ValueKind: JsonValueKind.Array } a ? a.GetArrayLength() : d.RootElement.GetProperty("frames").EnumerateObject().Count();
    }

    [Fact]
    public void Format_Unity_WritesMeta_AndAtlasWritesTheLayerAtlas()
    {
        using var dir = new TempDir();
        var path = Save(Sample(), dir.File("hero.chickxel"));

        var unity = Run(new BatchExportOptions { Format = BatchExportFormat.Unity, OutFolder = dir.File("unity") }, path);
        var atlas = Run(new BatchExportOptions { Format = BatchExportFormat.Atlas, OutFolder = dir.File("atlas") }, path);

        Assert.Equal((0, 0), (unity.ExitCode, atlas.ExitCode));
        Assert.Equal(["hero.png", "hero.png.meta"], Files(dir.File("unity")).Keys);
        Assert.Equal(["hero.png", "hero.png.meta"], unity.Items[0].Outputs.Select(Path.GetFileName));
        Assert.Equal(["hero_parts.png"], Files(dir.File("atlas")).Keys);
        Assert.Equal(4, PngIO.Load(dir.File("atlas/hero_parts.png")).Height); // 자리 있는 레이어(4×4) 한 칸
    }

    [Fact]
    public void Format_WrongTagOrRange_FailsWithoutWriting()
    {
        using var dir = new TempDir();
        var path = Save(Sample(), dir.File("hero.chickxel"));

        var tag = Run(new BatchExportOptions { Format = BatchExportFormat.Gif, Tag = "jump", OutFolder = dir.File("out") }, path);
        var range = Run(new BatchExportOptions { Format = BatchExportFormat.Png, Frames = (2, 9), OutFolder = dir.File("out") }, path);
        var mp4 = Run(new BatchExportOptions { Format = BatchExportFormat.Mp4, OutFolder = dir.File("out") }, path);

        Assert.All(new[] { tag, range, mp4 }, r => Assert.Equal((1, BatchItemStatus.Failed), (r.ExitCode, r.Items[0].Status)));
        Assert.Contains("walk", tag.Items[0].Error); // 있는 태그 이름을 알림
        Assert.False(Directory.Exists(dir.File("out")));
    }

    // ───────────── 타일맵 내보내기가 켜진 문서 ─────────────

    /// <summary>프로젝트 시트 = Tiled(늘 타일맵도 씀), 목록의 시트 줄 = Godot + '타일맵도 내보내기'(여백 1 · 가장자리 늘이기).</summary>
    private static void AddTilemapRows(SpriteProject p)
    {
        p.Export.Engine = ExportEngine.Tiled;
        var godot = p.Export.CloneSheet();
        godot.FileName = "hero_godot";
        godot.Folder = "godot";
        godot.Engine = ExportEngine.Godot;
        godot.ExportTilemap = true;
        godot.TilePadding = 1;
        godot.TileExtrude = true;
        p.Export.Entries.Add(ExportEntry.ForSheet(godot));
    }

    [Fact]
    public void SavedTilemapExport_WritesTheSameBytesAsTheAppExport_AndReportsEveryFile()
    {
        using var dir = new TempDir();
        var p = Sample();
        AddTilemapRows(p);
        var reference = Save(p, dir.File("ref/hero.chickxel"));
        File.Copy(reference, Save(p, dir.File("cli/hero.chickxel")), overwrite: true);
        var opened = ProjectIO.Load(reference, null);
        ProjectExport.Write(opened, ProjectExport.Plan(opened, reference, sheets: true, writeEntry: _ => true));

        var dry = Assert.Single(Run(new BatchExportOptions { DryRun = true }, dir.File("cli/hero.chickxel")).Items);
        Assert.Equal(["hero.chickxel"], Files(dir.File("cli")).Keys);
        var item = Assert.Single(Run(new BatchExportOptions(), dir.File("cli/hero.chickxel")).Items);

        var expected = Files(dir.File("ref"));
        var actual = Files(dir.File("cli"));
        Assert.Equal(expected.Keys, actual.Keys);
        foreach (var (name, bytes) in expected) Assert.True(bytes.AsSpan().SequenceEqual(actual[name]), name);
        Assert.All(new[] { "hero.tmj", "godot/hero_godot_tilemap.tscn", "godot/hero_godot_tileset.tres" }, name => Assert.Contains(name, actual.Keys));
        Assert.Contains(actual.Keys, k => k.EndsWith(".tsj", StringComparison.Ordinal));
        // 알린 파일 = 새로 생긴 파일 전부(타일맵 파일까지), 미리 보기도 같은 목록
        Assert.Equal(actual.Keys.Where(k => k != "hero.chickxel"),
            item.Outputs.Select(o => Path.GetRelativePath(dir.File("cli"), o).Replace('\\', '/')).Order(StringComparer.Ordinal));
        Assert.Equal(item.Outputs, dry.Outputs);
    }

    [Fact]
    public void TilemapFilesOfARowOutsideTheFolder_AreSkippedWithTheRow()
    {
        using var dir = new TempDir();
        var p = Sample();
        AddTilemapRows(p);
        p.Export.Entries[0].Sheet!.Folder = "../elsewhere";
        var path = Save(p, dir.File("proj/hero.chickxel"));

        var result = Run(new BatchExportOptions(), path);

        var item = Assert.Single(result.Items);
        Assert.Equal(1, result.ExitCode);
        Assert.False(Directory.Exists(dir.File("elsewhere")));
        Assert.Contains(item.Skipped, s => s.Outside && s.Path == Path.GetFullPath(dir.File("elsewhere/hero_godot_tilemap.tscn")));
        Assert.Contains(Path.GetFullPath(dir.File("proj/hero.tmj")), item.Outputs); // 안에 있는 프로젝트 시트의 타일맵은 그대로 나감
        Assert.True(File.Exists(dir.File("proj/hero.tmj")));
    }

    [Fact]
    public void Format_Engine_AlsoWritesTheTilemap_WhenTheProjectHasItTurnedOn()
    {
        using var dir = new TempDir();
        var p = Sample();
        p.Export.ExportTilemap = true;
        var path = Save(p, dir.File("hero.chickxel"));

        var godot = Run(new BatchExportOptions { Format = BatchExportFormat.Godot, OutFolder = dir.File("godot") }, path);
        var unity = Run(new BatchExportOptions { Format = BatchExportFormat.Unity, OutFolder = dir.File("unity") }, path);
        var png = Run(new BatchExportOptions { Format = BatchExportFormat.Png, OutFolder = dir.File("png") }, path);

        Assert.Equal((0, 0, 0), (godot.ExitCode, unity.ExitCode, png.ExitCode));
        Assert.Contains("hero_tilemap.tscn", Files(dir.File("godot")).Keys);
        Assert.Contains("hero_tilemap.prefab", Files(dir.File("unity")).Keys);
        // 알린 파일 = 폴더에 생긴 파일 전부(Unity는 .meta까지)
        Assert.Equal(Files(dir.File("godot")).Keys, godot.Items[0].Outputs.Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(Files(dir.File("unity")).Keys, unity.Items[0].Outputs.Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(["hero.png"], Files(dir.File("png")).Keys); // 엔진이 없는 형식은 타일맵을 쓰지 않음
    }

    // ───────────── 애니메이션 문서 ─────────────

    private static AnimScene Scene()
    {
        var image = new PixelImage(2, 2);
        image.Clear(new Color32(255, 0, 0));
        var o = new AnimObject { Name = "Hero", Frames = [image], FrameDurations = [100] };
        var scene = new AnimScene { Fps = 10, Objects = [o] };
        scene.Action.Name = "Walk";
        o.Set(AnimProperty.PositionX, 0, 0);
        o.Set(AnimProperty.PositionX, 4, 3);
        scene.SelectAction(scene.AddAction("Hit"));
        o.Set(AnimProperty.PositionY, 0, 0);
        o.Set(AnimProperty.PositionY, 6, 5);
        scene.SelectAction(0);
        return scene;
    }

    [Fact]
    public void AnimationDocument_SavedList_MatchesTheAnimationTabExport_AndRefusesOutsideRows()
    {
        using var dir = new TempDir();
        var scene = Scene();
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Gif, Name = "hero" });
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Godot, Name = "hero", Folder = "godot" });
        scene.Exports.Add(new AnimExportEntry { Kind = AnimExportKind.Apng, Name = "hero", Folder = ".." });
        Directory.CreateDirectory(dir.File("anim"));
        var path = dir.File("anim/hero.chickxel-anim");
        AnimSceneFile.Save(scene, path);
        // 애니메이션 탭의 길: 애니메이션마다 그려 쓴다
        var loaded = AnimSceneFile.Load(path);
        Directory.CreateDirectory(dir.File("ref"));
        for (int a = 0; a < 2; a++)
            AnimFileExport.Write(AnimFileExport.Render(loaded, a)!, AnimFileFormat.Gif, AnimFileExport.OutputPath(loaded, a, dir.File("ref"), "hero", AnimFileFormat.Gif), loaded.Actions[a].Loop);

        var result = Run(new BatchExportOptions(), path);

        var item = Assert.Single(result.Items);
        Assert.Equal(1, result.ExitCode); // 밖을 가리키는 줄을 건너뜀
        Assert.Equal(2, item.Skipped.Count);
        Assert.False(File.Exists(dir.File("hero@Walk.png")));
        foreach (var name in new[] { "hero@Walk.gif", "hero@Hit.gif" })
            Assert.True(File.ReadAllBytes(dir.File("ref/" + name)).AsSpan().SequenceEqual(File.ReadAllBytes(dir.File("anim/" + name))), name);
        Assert.True(File.Exists(dir.File("anim/godot/hero.tscn")));
        Assert.Equal((3, 0), (BatchExport.Inspect(path, Host).Rows, BatchExport.Inspect(path, Host).OnSaveRows));
    }

    [Fact]
    public void AnimationDocument_Format_PicksOneAnimation_AndMp4GoesThroughTheHost()
    {
        using var dir = new TempDir();
        var path = dir.File("hero.chickxel-anim");
        AnimSceneFile.Save(Scene(), path);
        var written = new List<(string Path, int Frames, int Ms)>();
        var host = new BatchExportHost(Mp4: (frames, ms, file, _, _) => written.Add((file, frames.Count, ms)));
        var inputs = BatchExport.Find([path], false, []);

        var gif = BatchExport.Run(inputs, new BatchExportOptions { Format = BatchExportFormat.Gif, Tag = "Hit", OutFolder = dir.File("out") }, host);
        var mp4 = BatchExport.Run(inputs, new BatchExportOptions { Format = BatchExportFormat.Mp4, OutFolder = dir.File("out") }, host);
        var noFfmpeg = BatchExport.Run(inputs, new BatchExportOptions { Format = BatchExportFormat.Mp4, OutFolder = dir.File("none") }, Host);
        var sheet = BatchExport.Run(inputs, new BatchExportOptions { Format = BatchExportFormat.Png, OutFolder = dir.File("none") }, Host);
        var range = BatchExport.Run(inputs, new BatchExportOptions { Format = BatchExportFormat.Gif, Frames = (1, 2), OutFolder = dir.File("none") }, Host);

        Assert.Equal(0, gif.ExitCode);
        Assert.Equal(["hero@Hit.gif"], Files(dir.File("out")).Keys);
        Assert.Equal(0, mp4.ExitCode);
        Assert.Equal(["hero@Walk.mp4", "hero@Hit.mp4"], written.Select(w => Path.GetFileName(w.Path)));
        Assert.All(new[] { noFfmpeg, sheet, range }, r => Assert.Equal((1, BatchItemStatus.Failed), (r.ExitCode, r.Items[0].Status)));
    }

    // ───────────── 명령줄 끝에서 끝까지 ─────────────

    private static CliHost CliHost() => new()
    {
        Program = "Chickxel.exe",
        Version = "9.8.7",
        Pixelate = new BatchPixelateHost(_ => null),
    };

    private static (int Exit, string Out, string Err) Cli(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        int exit = CliRunner.Run(args, CliHost(), output, error);
        return (exit, output.ToString(), error.ToString());
    }

    [Fact]
    public void Cli_ExitCodes_ZeroOkOneFailedTwoUsage()
    {
        using var dir = new TempDir();
        var good = Save(Sample(), dir.File("good.chickxel"));
        File.WriteAllText(dir.File("bad.chickxel"), "x");
        Directory.CreateDirectory(dir.File("empty"));

        Assert.Equal(0, Cli("export", good, "--dry-run").Exit);
        Assert.Equal(1, Cli("export", dir.File("bad.chickxel")).Exit);
        Assert.Equal(1, Cli("export", dir.File("missing.chickxel")).Exit);
        Assert.Equal(1, Cli("export", dir.File("empty")).Exit); // 찾은 파일 없음
        var usage = Cli("export", good, "--bogus");
        Assert.Equal(2, usage.Exit);
        Assert.Contains("--bogus", usage.Err);
        Assert.Contains("Chickxel.exe export --help", usage.Err);
        Assert.Equal("", usage.Out);
        Assert.False(File.Exists(dir.File("good.png"))); // 쓰는 법이 틀리면 아무것도 하지 않음
        Assert.Equal(2, Cli("frobnicate").Exit);
    }

    [Fact]
    public void Cli_Json_IsOneDocument_WithTheSameFactsAsTheRun()
    {
        using var dir = new TempDir();
        var good = Save(Sample(), dir.File("good.chickxel"));
        File.WriteAllText(dir.File("bad.chickxel"), "x");

        var (exit, text, err) = Cli("export", dir.Path, "--json");

        Assert.Equal(1, exit);
        using var doc = JsonDocument.Parse(text);
        var root = doc.RootElement;
        Assert.Equal("export", root.GetProperty("command").GetString());
        Assert.Equal(1, root.GetProperty("exitCode").GetInt32());
        Assert.Equal((1, 1), (root.GetProperty("summary").GetProperty("ok").GetInt32(), root.GetProperty("summary").GetProperty("failed").GetInt32()));
        var items = root.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(["failed", "ok"], items.Select(i => i.GetProperty("status").GetString()));
        Assert.Equal(Path.GetFullPath(dir.File("good.png")), items[1].GetProperty("outputs")[0].GetString());
        Assert.Contains("bad.chickxel", err); // 실패 글은 오류 출력으로도
        Assert.True(File.Exists(dir.File("good.png")));
        Assert.Equal(good, items[1].GetProperty("input").GetString());
    }

    [Fact]
    public void Cli_Quiet_PrintsOnlyProblems_AndLogKeepsACopy()
    {
        using var dir = new TempDir();
        Save(Sample(), dir.File("good.chickxel"));
        File.WriteAllText(dir.File("bad.chickxel"), "x");

        var quiet = Cli("export", dir.Path, "--quiet", "--log", dir.File("logs/run.log"));
        var loud = Cli("export", dir.Path, "--dry-run");

        Assert.Equal("", quiet.Out);
        Assert.Contains("bad.chickxel", quiet.Err);
        Assert.Equal(quiet.Err, File.ReadAllText(dir.File("logs/run.log")));
        Assert.Contains("[1/2]", loud.Out);
        Assert.Contains("good.png", loud.Out);
    }

    [Fact]
    public void Cli_Help_NamesTheProgram_EveryFormat_AndEveryOption()
    {
        var main = Cli("--help");
        var export = Cli("export", "--help");
        var pixelate = Cli("help", "pixelate");

        Assert.Equal((0, 0, 0), (main.Exit, export.Exit, pixelate.Exit));
        Assert.Contains("Chickxel.exe export", main.Out);
        Assert.Contains("9.8.7", main.Out);
        Assert.Contains("macOS", main.Out);
        Assert.All(BatchExportFormats.Names, name => Assert.Contains(name, export.Out));
        Assert.All(new[] { "--out", "--format", "--scale", "--tag", "--frames", "--recursive", "--on-save", "--allow-outside", "--dry-run" }, o => Assert.Contains(o, export.Out));
        Assert.All(new[] { "--preset", "--list-presets", "--export-preset", "--out", "--format", "--recursive", "--dry-run", BatchPixelate.DefaultFolderName, "\"Seconds\"" },
            o => Assert.Contains(o, pixelate.Out));
        Assert.Equal("Chickxel 9.8.7", Cli("--version").Out.Trim());
    }
}
