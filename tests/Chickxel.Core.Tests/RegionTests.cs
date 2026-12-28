using System.Drawing;
using System.IO.Compression;
using System.Text.Json.Nodes;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>영역(히트박스·액션 포인트)과 사용자 데이터: 키 규칙, 프레임·캔버스 변경 따라가기, 실행취소, 파일·기록 왕복.</summary>
public class RegionTests
{
    private static RegionShape Box(int x, int y, int w, int h) => new(new Rectangle(x, y, w, h));

    /// <summary>16×12, 프레임 <paramref name="frames"/>개.</summary>
    private static SpriteProject Project(int frames = 4)
    {
        var p = new SpriteProject(16, 12);
        for (int i = 1; i < frames; i++) p.AddFrame();
        return p;
    }

    /// <summary>프레임마다 보이는 모양(없으면 null).</summary>
    private static RegionShape?[] Shapes(SpriteProject p, int region = 0)
        => [.. Enumerable.Range(0, p.Frames.Count).Select(f => p.Regions[region].ShapeAt(f))];

    [Fact]
    public void Keys_HoldUntilNextKey_NothingBeforeFirstKey_EmptyKeyEndsIt()
    {
        var p = Project(6);
        p.AddRegion("hit", RegionKind.Box, 1, Box(1, 2, 3, 4));
        p.SetRegionKey(0, 3, Box(5, 5, 2, 2));
        p.SetRegionKey(0, 4, null);

        Assert.Equal([null, Box(1, 2, 3, 4), Box(1, 2, 3, 4), Box(5, 5, 2, 2), null, null], Shapes(p));
        Assert.Equal([1, 3, 4], p.Regions[0].Keys.Select(k => k.Frame));
        Assert.True(p.Regions[0].HasKey(3));
        Assert.False(p.Regions[0].HasKey(2));

        // 키를 빼면 앞 키의 모양이 이어진다
        p.RemoveRegionKey(0, 3);
        Assert.Equal([null, Box(1, 2, 3, 4), Box(1, 2, 3, 4), Box(1, 2, 3, 4), null, null], Shapes(p));
    }

    [Fact]
    public void SetRegionShape_EditsGoverningKey_OrAddsKeyWhereRegionIsAbsent()
    {
        var p = Project(5);
        p.AddRegion("hit", RegionKind.Box, 1, Box(1, 1, 2, 2));
        p.SetRegionKey(0, 3, null);

        // 키가 이어지는 프레임에서 고치면 그 키가 바뀐다(이어지는 프레임이 함께)
        p.SetRegionShape(0, 2, Box(4, 4, 2, 2));
        Assert.Equal([null, Box(4, 4, 2, 2), Box(4, 4, 2, 2), null, null], Shapes(p));
        Assert.Equal([1, 3], p.Regions[0].Keys.Select(k => k.Frame));

        // 영역이 없는 프레임에서는 그 프레임에 키가 생긴다
        p.SetRegionShape(0, 4, Box(7, 7, 1, 1));
        p.SetRegionShape(0, 0, Box(0, 0, 1, 1));
        Assert.Equal([Box(0, 0, 1, 1), Box(4, 4, 2, 2), Box(4, 4, 2, 2), null, Box(7, 7, 1, 1)], Shapes(p));
    }

    [Fact]
    public void Shapes_AreNormalizedForKind()
    {
        var p = Project(1);
        // 상자: 크기 1 이상, 가운데 칸은 상자 안으로(비면 없앰)
        p.AddRegion("box", RegionKind.Box, 0, new RegionShape(new Rectangle(2, 2, 0, -3), new Rectangle(-1, 0, 5, 1), new Point(1, 1)));
        Assert.Equal(new RegionShape(new Rectangle(2, 2, 1, 1), new Rectangle(0, 0, 1, 1), new Point(1, 1)), p.Regions[0].ShapeAt(0));
        // 점: 크기 0, 가운데 칸·피벗 없음. 캔버스 밖 자리도 그대로
        p.AddRegion("point", RegionKind.Point, 0, new RegionShape(new Rectangle(-3, 20, 4, 4), new Rectangle(0, 0, 1, 1), new Point(1, 1)));
        Assert.Equal(RegionShape.At(-3, 20), p.Regions[1].ShapeAt(0));
    }

    [Fact]
    public void Names_AreUnique_AndRequired()
    {
        var p = Project(1);
        p.AddRegion("hit", RegionKind.Box, 0, Box(0, 0, 1, 1));
        Assert.Throws<ArgumentException>(() => p.AddRegion("hit", RegionKind.Box, 0, Box(0, 0, 1, 1)));
        Assert.Throws<ArgumentException>(() => p.AddRegion("  ", RegionKind.Box, 0, Box(0, 0, 1, 1)));
        Assert.Equal("hit_1", p.UniqueRegionName("hit"));
        p.AddRegion("hurt", RegionKind.Box, 0, Box(0, 0, 1, 1));
        Assert.Throws<ArgumentException>(() => p.SetRegion(1, p.Regions[1] with { Name = "hit" }));
        // 자기 이름 그대로는 된다
        p.SetRegion(1, p.Regions[1] with { Name = "hurt", UserData = "x" });
        Assert.Equal("x", p.Regions[1].UserData);
        // 색은 차례대로
        Assert.NotEqual(p.Regions[0].Color, p.Regions[1].Color);
    }

    [Fact]
    public void Edits_AreOneUndoStepEach_AndSameValueAddsNone()
    {
        var p = Project(3);
        int start = p.History.UndoCount;
        p.AddRegion("hit", RegionKind.Box, 0, Box(1, 1, 2, 2));
        p.SetRegion(0, p.Regions[0] with { UserData = "damage=3", Color = new Color32(1, 2, 3) });
        p.SetRegionKey(0, 1, Box(3, 3, 2, 2));
        p.AddRegion("muzzle", RegionKind.Point, 0, RegionShape.At(4, 5));
        p.MoveRegion(1, 0);
        p.RemoveRegion(1);
        Assert.Equal(start + 6, p.History.UndoCount);
        Assert.Equal(["muzzle"], p.Regions.Select(r => r.Name));

        // 같은 값으로 바꾸면 기록하지 않는다
        p.SetRegion(0, p.Regions[0] with { });
        p.SetRegionKey(0, 0, RegionShape.At(4, 5));
        p.RemoveRegionKey(0, 2);
        Assert.Equal(start + 6, p.History.UndoCount);

        Assert.True(p.Undo()); // 삭제 되돌리기
        Assert.Equal(["muzzle", "hit"], p.Regions.Select(r => r.Name));
        Assert.True(p.Undo()); // 순서
        Assert.Equal(["hit", "muzzle"], p.Regions.Select(r => r.Name));
        Assert.True(p.Undo());
        Assert.True(p.Undo()); // 키
        Assert.Equal([0], p.Regions[0].Keys.Select(k => k.Frame));
        Assert.Equal("damage=3", p.Regions[0].UserData);
        Assert.True(p.Undo());
        Assert.Equal("", p.Regions[0].UserData);
        Assert.True(p.Undo());
        Assert.Empty(p.Regions);
        for (int i = 0; i < 6; i++) Assert.True(p.Redo());
        Assert.Equal(["muzzle"], p.Regions.Select(r => r.Name));
    }

    [Fact]
    public void UserData_OnLayersAndTags_UndoesAndCopiesWithLayer()
    {
        var p = Project(2);
        p.AddTag("walk", 0, 1);
        p.SetLayerUserData(0, "layer-data");
        p.SetTagUserData(0, "tag-data");
        Assert.Equal("layer-data", p.Layers[0].UserData);
        Assert.Equal("tag-data", p.Tags[0].UserData);

        var copy = p.DuplicateLayer(0);
        Assert.Equal("layer-data", copy.UserData);
        p.Undo();

        p.SetTagUserData(0, null);
        Assert.Equal("", p.Tags[0].UserData);
        p.Undo();
        Assert.Equal("tag-data", p.Tags[0].UserData);
        p.Undo();
        p.Undo();
        Assert.Equal("", p.Layers[0].UserData);
        Assert.Equal("", p.Tags[0].UserData);
        p.Redo();
        Assert.Equal("layer-data", p.Layers[0].UserData);
    }

    // ───────────── 프레임 변경 ─────────────

    /// <summary>프레임 5개: 0 없음, 1~2 A, 3 B, 4 없음.</summary>
    private static (SpriteProject P, RegionShape A, RegionShape B) Keyed()
    {
        var p = Project(5);
        RegionShape a = Box(1, 1, 2, 2), b = Box(5, 5, 3, 3);
        p.AddRegion("hit", RegionKind.Box, 1, a);
        p.SetRegionKey(0, 3, b);
        p.SetRegionKey(0, 4, null);
        return (p, a, b);
    }

    [Fact]
    public void AddFrame_HoldsThePreviousShape_AndLaterKeysShift()
    {
        var (p, a, b) = Keyed();
        p.AddFrame(3); // A와 B 사이
        Assert.Equal([null, a, a, a, b, null], Shapes(p));
        Assert.Equal([1, 4, 5], p.Regions[0].Keys.Select(k => k.Frame));
        p.AddFrame(0); // 맨 앞: 영역 없음
        Assert.Equal([null, null, a, a, a, b, null], Shapes(p));
        p.Undo();
        p.Undo();
        Assert.Equal([null, a, a, b, null], Shapes(p));
    }

    [Fact]
    public void DeleteFrames_KeepsEachRemainingFramesShape()
    {
        var (p, a, b) = Keyed();
        // 키가 있는 프레임 1을 지워도 프레임 2는 A 그대로(키가 옮겨 옴)
        p.DeleteFrame(1);
        Assert.Equal([null, a, b, null], Shapes(p));
        Assert.Equal([1, 2, 3], p.Regions[0].Keys.Select(k => k.Frame));
        // B와 '없음' 키 프레임을 함께 지우면 A가 끝까지
        p.DeleteFrames(2, 2);
        Assert.Equal([null, a], Shapes(p));
        p.Undo();
        p.Undo();
        Assert.Equal([null, a, a, b, null], Shapes(p));
        Assert.Equal([1, 3, 4], p.Regions[0].Keys.Select(k => k.Frame));
    }

    [Fact]
    public void MoveFrame_ShapesFollowTheirFrames()
    {
        var (p, a, b) = Keyed();
        var frames = p.Frames.ToArray();
        p.MoveFrame(3, 0); // B 프레임을 맨 앞으로
        Assert.Same(frames[3], p.Frames[0]);
        Assert.Equal([b, null, a, a, null], Shapes(p));
        p.MoveFrame(0, 4); // 맨 끝으로
        Assert.Equal([null, a, a, null, b], Shapes(p));
        // 키 없이 이어받던 프레임(예전 2)도 자기 모양을 갖고 옮겨 간다
        p.MoveFrame(2, 0);
        Assert.Equal([a, null, a, null, b], Shapes(p));
    }

    [Fact]
    public void DuplicateAndExtendFrames_CopiesShowTheSourceShape()
    {
        var (p, a, b) = Keyed();
        p.DuplicateFrame(3);
        Assert.Equal([null, a, a, b, b, null], Shapes(p));
        p.Undo();

        // 반복으로 늘리기: 1, 2, 3, 1, 2, 3 — 사본 자리마다 원래 프레임의 모양
        p.ExtendFrames(1, 3, 6, FrameExtendMode.Loop);
        Assert.Equal([null, a, a, b, a, a, b, null], Shapes(p));
        p.Undo();

        // 같은 비율: 프레임마다 두 번
        p.ExtendFrames(0, 4, 10, FrameExtendMode.Stretch);
        Assert.Equal([null, null, a, a, a, a, b, b, null, null], Shapes(p));
        p.Undo();
        Assert.Equal([null, a, a, b, null], Shapes(p));
        Assert.All(p.Frames, f => Assert.Null(f.CopiedFrom));
    }

    // ───────────── 캔버스 변경 ─────────────

    [Fact]
    public void ResizeCanvas_MovesAndScalesKeys()
    {
        var p = Project(2);
        p.AddRegion("hit", RegionKind.Box, 0, new RegionShape(new Rectangle(2, 3, 4, 5), new Rectangle(1, 1, 2, 3), new Point(2, 4)));
        p.AddRegion("muzzle", RegionKind.Point, 1, RegionShape.At(6, 7));

        // 자르기·넓히기: 왼쪽 위 기준이면 그대로, 오른쪽 아래 기준이면 늘어난 만큼 옮겨 간다
        p.ResizeCanvas(20, 16, Anchor.TopLeft);
        Assert.Equal(new Rectangle(2, 3, 4, 5), p.Regions[0].ShapeAt(0)!.Value.Bounds);
        p.ResizeCanvas(24, 18, Anchor.BottomRight);
        Assert.Equal(new RegionShape(new Rectangle(6, 5, 4, 5), new Rectangle(1, 1, 2, 3), new Point(2, 4)), p.Regions[0].ShapeAt(0));
        Assert.Equal(RegionShape.At(10, 9), p.Regions[1].ShapeAt(1));
        p.Undo();
        p.Undo();

        // 그림을 2배로: 좌표·크기·가운데 칸·피벗 모두 2배
        p.ResizeCanvasAndScale(32, 24, new Rectangle(0, 0, 32, 24));
        Assert.Equal(new RegionShape(new Rectangle(4, 6, 8, 10), new Rectangle(2, 2, 4, 6), new Point(4, 8)), p.Regions[0].ShapeAt(0));
        Assert.Equal(RegionShape.At(12, 14), p.Regions[1].ShapeAt(1));
        p.Undo();
        Assert.Equal(new Rectangle(2, 3, 4, 5), p.Regions[0].ShapeAt(0)!.Value.Bounds);
    }

    [Fact]
    public void FlipAndRotateCanvas_MoveKeysWithThePicture()
    {
        var p = Project(1);
        var shape = new RegionShape(new Rectangle(2, 3, 4, 5), new Rectangle(1, 1, 2, 3), new Point(1, 4));
        p.AddRegion("hit", RegionKind.Box, 0, shape);
        p.AddRegion("muzzle", RegionKind.Point, 0, RegionShape.At(6, 7));

        p.FlipCanvasHorizontal(); // 16×12
        Assert.Equal(new RegionShape(new Rectangle(10, 3, 4, 5), new Rectangle(1, 1, 2, 3), new Point(3, 4)), p.Regions[0].ShapeAt(0));
        Assert.Equal(RegionShape.At(10, 7), p.Regions[1].ShapeAt(0));
        p.FlipCanvasHorizontal();
        Assert.Equal(shape, p.Regions[0].ShapeAt(0));

        p.FlipCanvasVertical();
        Assert.Equal(new RegionShape(new Rectangle(2, 4, 4, 5), new Rectangle(1, 1, 2, 3), new Point(1, 1)), p.Regions[0].ShapeAt(0));
        Assert.Equal(RegionShape.At(6, 5), p.Regions[1].ShapeAt(0));
        p.FlipCanvasVertical();

        // 시계 방향 90°: (x, y) → (H − y, x), 가로·세로가 바뀐다
        p.RotateCanvas90(clockwise: true);
        Assert.Equal(new Size(12, 16), p.Size);
        Assert.Equal(new RegionShape(new Rectangle(4, 2, 5, 4), new Rectangle(1, 1, 3, 2), new Point(1, 1)), p.Regions[0].ShapeAt(0));
        Assert.Equal(RegionShape.At(5, 6), p.Regions[1].ShapeAt(0));
        p.RotateCanvas90(clockwise: false);
        Assert.Equal(shape, p.Regions[0].ShapeAt(0));
        Assert.Equal(RegionShape.At(6, 7), p.Regions[1].ShapeAt(0));
    }

    // ───────────── 파일 ─────────────

    private static SpriteProject Annotated()
    {
        var p = Project(4);
        p.AddTag("attack", 1, 2);
        p.SetTagUserData(0, "tag-data");
        p.SetLayerUserData(0, "layer \"data\"\n둘째 줄");
        p.AddRegion("hit", RegionKind.Box, 1, new RegionShape(new Rectangle(3, 2, 5, 6), new Rectangle(1, 1, 3, 4), new Point(2, 5)), new Color32(255, 0, 0));
        p.SetRegion(0, p.Regions[0] with { UserData = "damage=3" });
        p.SetRegionKey(0, 3, null);
        p.AddRegion("muzzle", RegionKind.Point, 0, RegionShape.At(9, 4));
        p.SetRegionKey(1, 2, RegionShape.At(-2, 14));
        return p;
    }

    [Fact]
    public void File_RoundTripsRegionsAndUserData_WithoutRaisingTheVersion()
    {
        using var dir = new TempDir();
        var p = Annotated();
        var path = dir.File("a.chickxel");
        ProjectIO.Save(p, path, null);
        var q = ProjectIO.Load(path, null);

        Assert.Equal(p.Regions, q.Regions);
        Assert.Equal(p.Layers[0].UserData, q.Layers[0].UserData);
        Assert.Equal("tag-data", q.Tags[0].UserData);

        using var zip = ZipFile.OpenRead(path);
        using var s = zip.GetEntry(ProjectIO.ProjectEntryName)!.Open();
        var json = JsonNode.Parse(s)!;
        Assert.Equal(ProjectIO.CurrentVersion, json["version"]!.GetValue<int>());
        Assert.Equal("point", json["regions"]![1]!["kind"]!.GetValue<string>());
        Assert.Null(json["regions"]![0]!["kind"]);
        // '없음' 키는 모양 없이 프레임만
        Assert.Null(json["regions"]![0]!["keys"]![1]!["bounds"]);
    }

    [Fact]
    public void File_WithoutTheFields_LoadsAsNoRegions_AndWritesNoFields()
    {
        using var dir = new TempDir();
        var path = dir.File("plain.chickxel");
        var p = Project(2);
        p.AddTag("walk", 0, 1);
        ProjectIO.Save(p, path, null);
        using (var zip = ZipFile.OpenRead(path))
        {
            using var s = zip.GetEntry(ProjectIO.ProjectEntryName)!.Open();
            var json = JsonNode.Parse(s)!;
            Assert.Null(json["regions"]);
            Assert.Null(json["layers"]![0]!["userData"]);
            Assert.Null(json["tags"]![0]!["userData"]);
        }
        var q = ProjectIO.Load(path, null);
        Assert.Empty(q.Regions);
        Assert.Equal("", q.Layers[0].UserData);
        Assert.Equal("", q.Tags[0].UserData);
    }

    /// <summary>저장한 파일의 <c>project.json</c>을 고쳐 다시 연다.</summary>
    private static SpriteProject LoadEdited(TempDir dir, SpriteProject p, Action<JsonNode> edit, List<string> warnings)
    {
        var path = dir.File("edited.chickxel");
        ProjectIO.Save(p, path, null);
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            var entry = zip.GetEntry(ProjectIO.ProjectEntryName)!;
            JsonNode json;
            using (var s = entry.Open()) json = JsonNode.Parse(s)!;
            edit(json);
            entry.Delete();
            using var w = new StreamWriter(zip.CreateEntry(ProjectIO.ProjectEntryName).Open());
            w.Write(json.ToJsonString());
        }
        return ProjectIO.Load(path, null, warnings);
    }

    [Fact]
    public void File_BadRegionEntries_AreDroppedOrRepaired()
    {
        using var dir = new TempDir();
        var warnings = new List<string>();
        var q = LoadEdited(dir, Project(2), json =>
        {
            var keys = new JsonArray(
                JsonNode.Parse("""{ "frame": 0, "bounds": [1, 1, 2, 2] }"""),
                JsonNode.Parse("""{ "frame": 99, "bounds": [1, 1, 2, 2] }"""), // 프레임 밖
                JsonNode.Parse("""{ "frame": -1 }"""),
                JsonNode.Parse("""{ "frame": 1, "bounds": [1, 2, 3] }"""), // 모양이 틀림
                JsonNode.Parse("""{ "frame": 1, "bounds": [2000000000, -2000000000, 2000000000, -5], "center": [0, 0, 9, 9] }"""));
            json["regions"] = new JsonArray(
                new JsonObject { ["name"] = "a", ["keys"] = keys, ["color"] = "nonsense", ["data"] = new string('x', Region.MaxUserDataLength + 50) },
                new JsonObject { ["name"] = "a", ["kind"] = "point", ["keys"] = new JsonArray(JsonNode.Parse("""{ "frame": 1, "bounds": [3, 4] }""")) },
                new JsonObject { ["name"] = "   " },
                null,
                new JsonObject { ["name"] = "future", ["kind"] = "polygon" });
        }, warnings);

        Assert.Equal(["a", "a_1", "future"], q.Regions.Select(r => r.Name));
        var a = q.Regions[0];
        Assert.Equal([0, 1], a.Keys.Select(k => k.Frame));
        Assert.Equal(Region.MaxUserDataLength, a.UserData.Length);
        var wild = a.ShapeAt(1)!.Value;
        Assert.Equal(new Rectangle(Region.CoordinateLimit, -Region.CoordinateLimit, Region.CoordinateLimit, 1), wild.Bounds);
        Assert.Equal(new Rectangle(0, 0, 9, 1), wild.Center);
        Assert.Equal(RegionKind.Point, q.Regions[1].Kind);
        Assert.Equal(RegionShape.At(3, 4), q.Regions[1].ShapeAt(1));
        Assert.Equal(RegionKind.Box, q.Regions[2].Kind);
        Assert.Empty(q.Regions[2].Keys);
        Assert.Single(warnings);
    }

    [Fact]
    public void File_TooManyRegions_KeepsTheLimit()
    {
        using var dir = new TempDir();
        var warnings = new List<string>();
        var q = LoadEdited(dir, Project(1), json =>
        {
            var list = new JsonArray();
            for (int i = 0; i < Region.MaxCount + 10; i++) list.Add(new JsonObject { ["name"] = "r" + i });
            json["regions"] = list;
        }, warnings);
        Assert.Equal(Region.MaxCount, q.Regions.Count);
        Assert.Throws<InvalidOperationException>(() => q.AddRegion("one more", RegionKind.Box, 0, Box(0, 0, 1, 1)));
    }

    [Fact]
    public void UndoHistoryFile_RestoresRegionsAndUserData()
    {
        using var dir = new TempDir();
        var p = Annotated();
        var path = dir.File("h.chickxel");
        ProjectIO.Save(p, path, null);
        var history = dir.File("history");
        UndoHistoryIO.Write(UndoHistoryIO.Capture(p, 1000)!, history);

        var q = ProjectIO.Load(path, null);
        Assert.True(UndoHistoryIO.Read(q, history) > 0);
        // 마지막 단계(점의 프레임 2 키)부터 거꾸로
        Assert.True(q.Undo());
        Assert.Equal([0], q.Regions[1].Keys.Select(k => k.Frame));
        Assert.True(q.Undo());
        Assert.Equal(["hit"], q.Regions.Select(r => r.Name));
        Assert.True(q.Undo()); // '없음' 키
        Assert.True(q.Undo()); // 사용자 데이터
        Assert.Equal("", q.Regions[0].UserData);
        Assert.True(q.Undo());
        Assert.Empty(q.Regions);
        Assert.True(q.Undo()); // 레이어 사용자 데이터
        Assert.Equal("", q.Layers[0].UserData);
        Assert.Equal("tag-data", q.Tags[0].UserData);
        Assert.True(q.Undo());
        Assert.Equal("", q.Tags[0].UserData);
        while (q.Redo()) { }
        Assert.Equal(p.Regions, q.Regions);
        Assert.Equal(p.Layers[0].UserData, q.Layers[0].UserData);
        Assert.Equal("tag-data", q.Tags[0].UserData);
    }
}
