using System.Buffers.Binary;
using System.Drawing;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

namespace Chickxel.Core.Tests;

/// <summary>
/// 타일맵 내보내기: 타일 시트(결정성·여백), Tiled(.tsj·.tmj)·Godot(.tres·.tscn)·Unity(.meta·.asset·.prefab) 내용, 다시 내보내도 guid 유지, 프로젝트 파일 왕복.
/// </summary>
public class TileExportTests
{
    private static PixelImage Pattern(int w, int h, int seed, bool holes = false)
    {
        var img = new PixelImage(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (holes && (x + y) % 5 == 0) continue;
                img[x, y] = new Color32((byte)(x * 9 + seed * 37), (byte)(y * 11 + seed * 59), (byte)((x ^ y) * 7 + seed * 83), 255);
            }
        return img;
    }

    /// <summary>
    /// 16×16 칸. 1 = 보통, 2 = 2×2 큰 타일, 3 = 위로 솟은 16×32, 4 = 움직이는 타일(3장·200ms), 5 = 옆으로 넘친 24×16(차지 칸 가운데),
    /// 6 = 2×1, 7 = 칸 가운데에 맞지 않는 10×21, 9 = 솟은 움직이는 타일(2장·300ms). 층 1 바닥 · 2 물건 · 3 자유 · 4 숨김.
    /// </summary>
    private static Tileset Main() => Tileset.Create("기본", 16, 16) with
    {
        Floors = [new TileFloor(1, "바닥"), new TileFloor(2, "물건"), new TileFloor(3, "자유"), new TileFloor(4, "숨김")],
        Tiles =
        [
            new TileDef { Id = 1, Name = "ground", Image = Pattern(16, 16, 1), Floor = 1 },
            new TileDef { Id = 2, Name = "big", Image = Pattern(32, 32, 2), Width = 2, Height = 2, Floor = 2 },
            new TileDef { Id = 3, Name = "tree", Image = Pattern(16, 32, 3, holes: true), DrawOffset = new Point(0, -16), Floor = 2 },
            new TileDef { Id = 4, Name = "water", Image = Pattern(16, 16, 4), Frames = [Pattern(16, 16, 4), Pattern(16, 16, 5), Pattern(16, 16, 6)], FrameMs = 200, Floor = 1 },
            new TileDef { Id = 5, Name = "wide", Image = Pattern(24, 16, 7, holes: true), DrawOffset = new Point(-4, 0), Floor = 2 },
            new TileDef { Id = 6, Name = "long", Image = Pattern(32, 16, 8), Width = 2, Height = 1, Floor = 2 },
            new TileDef { Id = 7, Name = "lamp", Image = Pattern(10, 21, 9), DrawOffset = new Point(3, -5), Floor = 2 },
            new TileDef { Id = 9, Name = "flag", Image = Pattern(16, 24, 10), DrawOffset = new Point(0, -8), Frames = [Pattern(16, 24, 10), Pattern(16, 24, 11)], FrameMs = 300, Floor = 2 },
        ],
    };

    private static Tileset Second() => Tileset.Create("둘째", 16, 16) with
    {
        Floors = [new TileFloor(1, "바닥"), new TileFloor(2, "물건")],
        Tiles =
        [
            new TileDef { Id = 1, Name = "sand", Image = Pattern(16, 16, 12), Floor = 1 },
            new TileDef { Id = 2, Name = "rock", Image = Pattern(16, 20, 13, holes: true), DrawOffset = new Point(0, -4), Floor = 2 },
        ],
    };

    private static int B(int id) => TileSources.Global(1, id);

    /// <summary>
    /// 6×4칸 캔버스. 레이어 "맵"(타일셋 둘): 바닥 층을 모두 채움((0,0) = 움직이는 타일, 오른쪽 두 줄 = 둘째 타일셋, (1,0)은 좌우 뒤집기, (2,0)은 시계 90°),
    /// 물건 층에 큰 타일 (0,1) · 솟은 나무 (3,2) 좌우 뒤집기 · 2×1을 돌린 것 (2,0) · 둘째 타일셋 바위 (5,3), 자유 층에 픽셀 (5,37) 큰 타일 · (40,9) 돌린 깃발, 숨긴 층에 하나.
    /// 레이어 "위"(원점 (24,−8), 불투명도 128): 나무 하나.
    /// </summary>
    private static SpriteProject Sample(ExportEngine engine)
    {
        var a = Main();
        var p = new SpriteProject(6 * 16, 4 * 16);
        var layer = p.AddTilemapLayer(a, name: "맵");
        p.AddLayerTileset(layer, Second());
        var ts = p.TilesetOf(layer)!;
        var map = TileMap.Empty;
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 6; x++)
                map = map.Place(ts, 1, new Point(x, y), new TileCell(x == 0 && y == 0 ? 4 : x > 3 ? B(1) : 1,
                    (x, y) switch { (1, 0) => TileTransform.FlipX, (2, 0) => TileTransform.Rotate90, _ => TileTransform.None }));
        map = map.Place(ts, 2, new Point(0, 1), new TileCell(2))
            .Place(ts, 2, new Point(3, 2), new TileCell(3, TileTransform.FlipX))
            .Place(ts, 2, new Point(2, 0), new TileCell(6, TileTransform.Rotate90))
            .Place(ts, ts.Find(B(2))!.Floor, new Point(5, 3), new TileCell(B(2)))
            .Place(ts, 4, new Point(1, 1), new TileCell(1));
        p.SetTileMap(layer, map, "맵");
        p.SetTileFloorFreePlacement(layer, 3, true);
        p.SetTileMap(layer, layer.Tiles!.Map.With(3, new Point(5, 37), new TileCell(2)).With(3, new Point(40, 9), new TileCell(9, TileTransform.Rotate90)), "자유");
        p.SetTileFloorState(layer, 4, hidden: true);
        var second = p.AddTilemapLayer(a, name: "위");
        p.SetTileMap(second, TileMap.Empty.Place(a, 2, new Point(1, 1), new TileCell(3)), "위");
        second.Tiles = second.Tiles! with { Origin = new Point(24, -8) };
        second.Opacity = 128;
        p.Export.Engine = engine;
        p.Export.ExportTilemap = true;
        return p;
    }

    private static string Export(TempDir dir, SpriteProject p)
    {
        var path = dir.File("map.chickxel");
        ProjectIO.SaveWithExport(p, null, path);
        return path;
    }

    // ───────────── 시트 ─────────────

    [Fact]
    public void Sheet_SameInput_SameLayoutAndPixels()
    {
        var options = new TileSheetOptions { Padding = 2, Extrude = true };
        var a = TileSheetSet.Build(Main(), options);
        var b = TileSheetSet.Build(Main(), options);
        Assert.Equal(a.Sheets.Count, b.Sheets.Count);
        for (int i = 0; i < a.Sheets.Count; i++)
        {
            Assert.Equal(a.Sheets[i].Suffix, b.Sheets[i].Suffix);
            Assert.Equal(a.Sheets[i].Tiles.Select(t => (t.Def.Id, t.Index, t.Slot)), b.Sheets[i].Tiles.Select(t => (t.Def.Id, t.Index, t.Slot)));
            Assert.True(a.Sheets[i].Image.Pixels.AsSpan().SequenceEqual(b.Sheets[i].Image.Pixels));
        }
        Assert.Equal(a.Sheets.Select(s => s.Suffix), TileSheetSet.Suffixes(Main()));
    }

    [Fact]
    public void Sheet_HoldsEveryTileAndFrame_AtItsSlot()
    {
        var ts = Main();
        var set = TileSheetSet.Build(ts, new TileSheetOptions());
        // 칸 크기 그대로인 타일(1·4), 큰 타일(2), 솟은 것(3), 옆으로 넘친 것(5), 2×1(6), 어긋난 것(7), 솟은 움직이는 타일(9)이 크기·자리별 시트로
        Assert.Equal(["", "_32x32", "_16x32", "_24x16_-4_0", "_32x16", "_10x22_3_0", "_16x24"], set.Sheets.Select(s => s.Suffix));
        foreach (var def in ts.Tiles)
        {
            var (sheet, tile) = set.Find(def.Id)!.Value;
            for (int f = 0; f < def.FrameCount; f++)
            {
                var rect = sheet.SlotRect(tile.Index + f);
                var frame = def.FrameImage(f);
                for (int y = 0; y < frame.Height; y++)
                    for (int x = 0; x < frame.Width; x++)
                        Assert.Equal(frame[x, y], sheet.Image[rect.X + def.DrawOffset.X - tile.Slot.X + x, rect.Y + def.DrawOffset.Y - tile.Slot.Y + y]);
            }
        }
        // 움직이는 타일의 그림은 같은 줄에 이어진 칸
        var water = set.Find(4)!.Value;
        Assert.Equal(water.Sheet.SlotCell(water.Tile.Index).Y, water.Sheet.SlotCell(water.Tile.Index + 2).Y);
    }

    [Fact]
    public void Sheet_Padding_SeparatesSlots_AndExtrudeRepeatsEdgePixels()
    {
        var ts = Main();
        var plain = TileSheetSet.Build(ts, new TileSheetOptions { Padding = 2 }).Sheets[0];
        var extruded = TileSheetSet.Build(ts, new TileSheetOptions { Padding = 2, Extrude = true }).Sheets[0];
        Assert.Equal(2, plain.Margin);
        Assert.Equal(4, plain.Spacing);
        var first = plain.SlotRect(0);
        Assert.Equal(new Rectangle(2, 2, 16, 16), first);
        Assert.Equal(new Rectangle(22, 2, 16, 16), plain.SlotRect(1));
        // 여백은 투명, extrude면 가장자리 픽셀
        Assert.Equal(default, plain.Image[0, 5]);
        Assert.Equal(extruded.Image[2, 5], extruded.Image[0, 5]);
        Assert.Equal(extruded.Image[2, 2], extruded.Image[1, 0]);
        Assert.Equal(extruded.Image[17, 9], extruded.Image[19, 9]);
        Assert.Equal(plain.Image[2, 5], extruded.Image[2, 5]);
    }

    [Fact]
    public void Sheet_AddingTile_KeepsEarlierSlots()
    {
        var ts = Main();
        var more = ts with { Tiles = [.. ts.Tiles, new TileDef { Id = 20, Image = Pattern(16, 16, 20), Floor = 1 }] };
        var before = TileSheetSet.Build(ts, new TileSheetOptions());
        var after = TileSheetSet.Build(more, new TileSheetOptions());
        foreach (var def in ts.Tiles)
        {
            Assert.Equal(before.Find(def.Id)!.Value.Tile.Index, after.Find(def.Id)!.Value.Tile.Index);
            Assert.Equal(before.Find(def.Id)!.Value.Sheet.Suffix, after.Find(def.Id)!.Value.Sheet.Suffix);
        }
    }

    // ───────────── 자리 계산(엔진이 그리는 규칙대로 놓았을 때 Chickxel과 같은 자리) ─────────────

    public static IEnumerable<object[]> TileAndTransform()
        => from id in new[] { 1, 2, 3, 5, 6, 7, 9 } from t in Enumerable.Range(0, 8) select new object[] { id, t };

    [Theory]
    [MemberData(nameof(TileAndTransform))]
    public void Tiled_NativeCell_DrawsSlotWhereChickxelDoes(int id, int transform)
    {
        var ts = Main();
        var def = ts.Find(id)!;
        var t = (TileTransform)transform;
        var slot = TileSheetSet.SlotOf(ts, def);
        var at = new Point(3, 5);
        var want = TileExportMath.SlotAfter(ts, def, slot, t);
        want.Offset(at.X * 16, at.Y * 16);
        if (TiledExport.NativeCell(ts, def, slot, at, t) is not { } cell)
        {
            // 비트로 못 놓는 것은 차지 칸 가운데에 맞지 않는 그림을 뒤집거나 돌린 것뿐
            Assert.True(t != TileTransform.None && id is 3 or 7 or 9 or 2 or 6 or 5, $"{id} {t}");
            return;
        }
        // Tiled: 칸의 왼쪽 아래 + tileoffset에 시트 칸의 왼쪽 아래를 맞춰 그린다(전치면 가로·세로가 바뀜)
        var offset = new Point(slot.Left, slot.Bottom - def.Height * 16);
        var size = t.SwapsAxes() ? new Size(slot.Height, slot.Width) : slot.Size;
        var drawn = new Rectangle(cell.X * 16 + offset.X, (cell.Y + 1) * 16 + offset.Y - size.Height, size.Width, size.Height);
        Assert.Equal(want, drawn);
    }

    [Theory]
    [MemberData(nameof(TileAndTransform))]
    public void Unity_Place_PutsPivotSoTheSlotLandsWhereChickxelDoes(int id, int transform)
    {
        var ts = Main();
        var def = ts.Find(id)!;
        var t = (TileTransform)transform;
        var set = TileSheetSet.Build(ts, new TileSheetOptions());
        var tile = set.Find(id)!.Value.Tile;
        var at = new Point(3, 5);
        var want = TileExportMath.SlotAfter(ts, def, tile.Slot, t);
        want.Offset(at.X * 16, at.Y * 16);
        var (cell, shift) = UnityTileExport.Place(ts, def, at, t);
        var pivot = UnityTileExport.PivotOf(ts, tile);
        var (m00, m01, m10, m11) = UnityTileExport.Matrix(t);
        // Unity: 칸 가운데(+ 이동)에 피벗을 두고 스프라이트 사각형(피벗 기준, y 위로)을 행렬로 옮긴다
        float cx = cell.X * 16 + 8 + shift.X, cy = cell.Y * 16 + 8 + shift.Y;
        float l = -pivot.X * tile.Slot.Width, r = l + tile.Slot.Width, b = -pivot.Y * tile.Slot.Height, top = b + tile.Slot.Height;
        var xs = new[] { (l, b), (r, b), (l, top), (r, top) }.Select(c => cx + m00 * c.Item1 + m01 * c.Item2).ToList();
        var ys = new[] { (l, b), (r, b), (l, top), (r, top) }.Select(c => cy + m10 * c.Item1 + m11 * c.Item2).ToList();
        // 캔버스 좌표(y 아래로)
        Assert.Equal(want.Left, xs.Min(), 3);
        Assert.Equal(want.Right, xs.Max(), 3);
        Assert.Equal(want.Top, -ys.Max(), 3);
        Assert.Equal(want.Bottom, -ys.Min(), 3);
        // 방향: 스프라이트의 왼쪽 아래 구석이 Chickxel이 그 픽셀을 옮기는 구석으로
        var corner = t.ApplyToRect(new Rectangle(tile.Slot.Left, tile.Slot.Bottom - 1, 1, 1), TileExportMath.Box(ts, def)).Rect;
        corner.Offset(at.X * 16, at.Y * 16);
        float px = cx + m00 * (l + 0.5f) + m01 * (b + 0.5f), py = -(cy + m10 * (l + 0.5f) + m11 * (b + 0.5f));
        Assert.Equal(corner.X + 0.5f, px, 3);
        Assert.Equal(corner.Y + 0.5f, py, 3);
    }

    // ───────────── Tiled ─────────────

    private static uint Gid(JsonNode layer, int x, int y) => layer["data"]![y * layer["width"]!.GetValue<int>() + x]!.GetValue<uint>();

    [Fact]
    public void Tiled_WritesTilesetsAndMap()
    {
        using var dir = new TempDir();
        Export(dir, Sample(ExportEngine.Tiled));
        var map = JsonNode.Parse(File.ReadAllText(dir.File("map.tmj")))!;
        Assert.Equal("orthogonal", map["orientation"]!.GetValue<string>());
        Assert.Equal(16, map["tilewidth"]!.GetValue<int>());
        // 맵 범위 = 캔버스(6×4) + 위 레이어가 위로 반 칸 나간 줄
        Assert.Equal(6, map["width"]!.GetValue<int>());
        Assert.Equal(0, map["properties"]!.AsArray().First(p => p!["name"]!.GetValue<string>() == "chickxel:originX")!["value"]!.GetValue<int>());

        // 타일셋: 시트마다 .tsj, firstgid는 앞 시트의 타일 수만큼 뒤
        var sets = map["tilesets"]!.AsArray();
        Assert.Equal("map_기본.tsj", sets[0]!["source"]!.GetValue<string>());
        Assert.Equal(1u, sets[0]!["firstgid"]!.GetValue<uint>());
        Assert.Contains(sets, s => s!["source"]!.GetValue<string>() == "map_둘째.tsj");
        Assert.Equal(9, sets.Count);
        uint next = 1;
        foreach (var s in sets)
        {
            Assert.Equal(next, s!["firstgid"]!.GetValue<uint>());
            var tsj = JsonNode.Parse(File.ReadAllText(dir.File(s["source"]!.GetValue<string>())))!;
            Assert.True(File.Exists(dir.File(tsj["image"]!.GetValue<string>())));
            next += tsj["tilecount"]!.GetValue<uint>();
        }
        // 움직이는 타일: animation(그림마다 tileid·duration)
        var main = JsonNode.Parse(File.ReadAllText(dir.File("map_기본.tsj")))!;
        var anim = main["tiles"]!.AsArray().Single()!;
        Assert.Equal(1, anim["id"]!.GetValue<int>());
        Assert.Equal([1, 2, 3], anim["animation"]!.AsArray().Select(f => f!["tileid"]!.GetValue<int>()));
        Assert.All(anim["animation"]!.AsArray(), f => Assert.Equal(200, f!["duration"]!.GetValue<int>()));
        // 솟은 타일의 시트는 tileoffset 없이(칸 왼쪽 아래에 맞음), 옆으로 넘친 것은 x −4
        var wide = JsonNode.Parse(File.ReadAllText(dir.File("map_기본_24x16_-4_0.tsj")))!;
        Assert.Equal(-4, wide["tileoffset"]!["x"]!.GetValue<int>());

        // 레이어: 타일맵 레이어마다 group, 층마다 tile layer, 자유 층은 objectgroup
        var groups = map["layers"]!.AsArray();
        Assert.Equal(["맵", "위"], groups.Select(g => g!["name"]!.GetValue<string>()));
        Assert.All(groups, g => Assert.Equal("group", g!["type"]!.GetValue<string>()));
        Assert.Equal(0.502, groups[1]!["opacity"]!.GetValue<double>(), 3);
        var layers = groups[0]!["layers"]!.AsArray();
        Assert.Equal(["바닥", "물건", "자유", "숨김"], layers.Select(l => l!["name"]!.GetValue<string>()));
        Assert.Equal(["tilelayer", "tilelayer", "objectgroup", "tilelayer"], layers.Select(l => l!["type"]!.GetValue<string>()));
        Assert.False(layers[3]!["visible"]!.GetValue<bool>());
        var ground = layers[0]!;
        int row0 = ground["height"]!.GetValue<int>() - 4;
        Assert.Equal(24, ground["data"]!.AsArray().Count(g => g!.GetValue<uint>() != 0));
        // (0,0) = 움직이는 타일(시트 칸 1 → gid 2), (1,0) 좌우 뒤집기, (2,0) 시계 90° = 전치 + 좌우, (4,0) = 둘째 타일셋
        Assert.Equal(2u, Gid(ground, 0, row0));
        Assert.Equal(1u | TiledExport.FlipH, Gid(ground, 1, row0));
        Assert.Equal(1u | TiledExport.FlipH | TiledExport.FlipD, Gid(ground, 2, row0));
        uint secondFirst = sets.First(s => s!["source"]!.GetValue<string>() == "map_둘째.tsj")!["firstgid"]!.GetValue<uint>();
        Assert.Equal(secondFirst, Gid(ground, 4, row0));
        // 큰 타일(차지 칸 (0,1)~(1,2))은 왼쪽 아래 칸 (0,2)에
        var things = layers[1]!;
        uint big = sets[1]!["firstgid"]!.GetValue<uint>();
        Assert.Equal(big, Gid(things, 0, row0 + 2));
        Assert.Equal(0u, Gid(things, 0, row0 + 1));
        // 2×1을 시계 90°(차지 칸 (2,0)~(2,1)) → 왼쪽 아래 칸 (2,1)
        Assert.Equal(TiledExport.FlipH | TiledExport.FlipD, Gid(things, 2, row0 + 1) & 0xE0000000);
        // 자유 층: tile object 둘(그리는 차례 그대로), 돌린 것은 rotation 90
        Assert.Equal("index", layers[2]!["draworder"]!.GetValue<string>());
        var objects = layers[2]!["objects"]!.AsArray();
        Assert.Equal(2, objects.Count);
        Assert.Contains(objects, o => o!["rotation"]!.GetValue<int>() == 90);
        var bigObject = objects.First(o => o!["rotation"]!.GetValue<int>() == 0)!;
        Assert.Equal(big, bigObject["gid"]!.GetValue<uint>());
        Assert.Equal(5, bigObject["x"]!.GetValue<double>());
        Assert.Equal(37 + 32 + row0 * 16, bigObject["y"]!.GetValue<double>());
        // 위 레이어: 원점이 격자에서 반 칸 어긋남 → 칸은 한 줄 위, 남는 8px는 offsety
        var up = groups[1]!["layers"]![0]!;
        Assert.Equal(8, up["offsety"]!.GetValue<int>());
        Assert.Equal(8, up["offsetx"]!.GetValue<int>());
    }

    // ───────────── Godot ─────────────

    private static List<(int X, int Y, int Source, int AtlasX, int AtlasY, int Alt)> GodotCells(string tscn, string node)
    {
        var m = Regex.Match(tscn, @"\[node name=""" + Regex.Escape(node) + @""" type=""TileMapLayer""[^\[]*?tile_map_data = PackedByteArray\(""([^""]*)""\)", RegexOptions.Singleline);
        Assert.True(m.Success, node);
        var data = Convert.FromBase64String(m.Groups[1].Value);
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(data));
        var cells = new List<(int, int, int, int, int, int)>();
        for (int o = 2; o < data.Length; o += 12)
            cells.Add((BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(o)), BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(o + 2)),
                BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(o + 4)), BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(o + 6)),
                BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(o + 8)), BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(o + 10))));
        return cells;
    }

    [Fact]
    public void Godot_WritesTileSetAndScene()
    {
        using var dir = new TempDir();
        // Godot 프로젝트 안이면 경로는 res://
        File.WriteAllText(dir.File("project.godot"), "");
        Export(dir, Sample(ExportEngine.Godot));
        // 레이어 둘이 쓰는 타일셋 목록이 달라 TileSet 둘
        var tres = File.ReadAllText(dir.File("map_tileset.tres"));
        Assert.True(File.Exists(dir.File("map_tileset_2.tres")));
        Assert.StartsWith("[gd_resource type=\"TileSet\"", tres);
        Assert.Contains("path=\"res://map_기본.png\"", tres);
        Assert.Contains("path=\"res://map_둘째.png\"", tres);
        Assert.Contains("texture_region_size = Vector2i(16, 16)", tres);
        Assert.Contains("texture_region_size = Vector2i(32, 32)", tres);
        Assert.Contains("tile_size = Vector2i(16, 16)", tres);
        // 움직이는 타일(시트 칸 1부터 3장, 0.2초)
        Assert.Contains("1:0/animation_frame_2/duration = 0.2", tres);
        Assert.DoesNotContain("1:0/animation_frame_3/", tres);
        // 큰 타일은 왼쪽 아래 칸에 놓고 그림을 위·오른쪽으로(texture_origin), 솟은 나무는 위로 8px
        Assert.Contains("0:0/0/texture_origin = Vector2i(-8, 8)", tres);
        Assert.Contains("0:0/0/texture_origin = Vector2i(0, 8)", tres);

        var tscn = File.ReadAllText(dir.File("map_tilemap.tscn"));
        Assert.StartsWith("[gd_scene", tscn);
        Assert.Contains("[ext_resource type=\"TileSet\" path=\"res://map_tileset.tres\"", tscn);
        Assert.Contains("[node name=\"맵\" type=\"Node2D\" parent=\".\"]", tscn);
        Assert.Contains("modulate = Color(1, 1, 1, 0.501961)", tscn);
        Assert.Contains("position = Vector2(24, -8)", tscn);
        var ground = GodotCells(tscn, "바닥");
        Assert.Equal(24, ground.Count);
        Assert.Contains((0, 0, 0, 1, 0, 0), ground);
        Assert.Contains((1, 0, 0, 0, 0, GodotTileExport.FlipH), ground);
        Assert.Contains((2, 0, 0, 0, 0, GodotTileExport.FlipH | GodotTileExport.Transpose), ground);
        Assert.Equal(8, ground.Count(c => c.Source != 0 && c.Alt == 0));
        var things = GodotCells(tscn, "물건");
        // 큰 타일은 왼쪽 아래 칸 (0,2), 2×1을 돌린 것은 (2,1)
        Assert.Contains(things, c => (c.X, c.Y) == (0, 2) && c.Alt == 0);
        // 2×1을 시계 90° 돌리면 그림 가운데가 반 칸 옮겨 가 변환 비트로는 같은 자리에 오지 않는다 → 뒤집기·자리를 담은 alternative 타일(Id = 변환 값 4)
        Assert.Contains(things, c => (c.X, c.Y, c.Source, c.AtlasX, c.AtlasY, c.Alt) == (2, 1, 4, 0, 0, (int)TileTransform.Rotate90));
        Assert.Matches(@"0:0/4 = 4\n0:0/4/flip_h = true\n0:0/4/transpose = true\n0:0/4/texture_origin = Vector2i\(0, 8\)\n", tres);
        Assert.Contains(things, c => (c.X, c.Y) == (3, 2) && c.Alt == GodotTileExport.FlipH);
        Assert.Equal(4, things.Count);
        // 숨긴 층, 자유 층(Sprite2D · 움직이는 타일은 AnimatedSprite2D)
        Assert.Matches(@"\[node name=""숨김"" type=""TileMapLayer"" parent=""맵""\]\s+visible = false", tscn);
        Assert.Contains("[node name=\"자유\" type=\"Node2D\" parent=\"맵\"]", tscn);
        Assert.Single(Regex.Matches(tscn, @"type=""Sprite2D"" parent=""맵/자유"""));
        Assert.Single(Regex.Matches(tscn, @"type=""AnimatedSprite2D"" parent=""맵/자유"""));
        Assert.Contains("rotation = 1.5707964", tscn);
        Assert.Contains("\"speed\": 3.333333", tscn);
    }

    [Fact]
    public void Godot_ByPosition_SortedPartsShareYSortParent()
    {
        var ts = Tileset.Create("탑뷰", 16, 16) with
        {
            SortMode = TileSortMode.ByPosition,
            Floors = [new TileFloor(1, "바닥"), new TileFloor(2, "물건")],
            Tiles =
            [
                new TileDef { Id = 1, Image = Pattern(16, 16, 1), Floor = 1 },
                new TileDef { Id = 2, Image = Pattern(16, 32, 2), DrawOffset = new Point(0, -16), Floor = 2, DrawClass = TileDrawClass.Sorted },
                new TileDef { Id = 3, Image = Pattern(16, 24, 3), DrawOffset = new Point(0, -8), Floor = 1, DrawClass = TileDrawClass.Sorted },
            ],
        };
        var p = new SpriteProject(32, 48);
        var layer = p.AddTilemapLayer(ts, name: "맵");
        p.SetTileMap(layer, TileMap.Empty.Place(ts, 1, new Point(0, 0), new TileCell(1)).Place(ts, 2, new Point(0, 1), new TileCell(2)).Place(ts, 1, new Point(1, 2), new TileCell(3)), "맵");
        p.Export.Engine = ExportEngine.Godot;
        p.Export.ExportTilemap = true;
        using var dir = new TempDir();
        Export(dir, p);
        var tscn = File.ReadAllText(dir.File("map_tilemap.tscn"));
        var sorted = Regex.Match(tscn, @"\[node name=""([^""]+)"" type=""Node2D"" parent=""맵""\]\s+y_sort_enabled = true");
        Assert.True(sorted.Success);
        Assert.Equal(2, Regex.Matches(tscn, @"type=""TileMapLayer"" parent=""맵/" + Regex.Escape(sorted.Groups[1].Value) + @"""\]\s+y_sort_enabled = true").Count);
        // 기준선(차지 칸 아래)은 칸 가운데에서 8px 아래
        Assert.Contains("y_sort_origin = 8", File.ReadAllText(dir.File("map_tileset.tres")));

        // Tiled·Unity는 y 정렬이 없어 세운 것 묶음을 그리는 차례 하나로 합친다
        var merged = TileExportMath.MergeSorted(TileExportScene.Build(p).Layers[0]);
        Assert.Equal(2, merged.Count);
        Assert.Equal([new Point(0, 1), new Point(1, 2)], merged[1].Cells.Select(c => c.At));
    }

    // ───────────── Unity ─────────────

    private static string UnityProject(TempDir dir, bool extras)
    {
        Directory.CreateDirectory(dir.File("ProjectSettings"));
        Directory.CreateDirectory(dir.File(Path.Combine("Assets", "Maps")));
        Directory.CreateDirectory(dir.File("Packages"));
        File.WriteAllText(dir.File(Path.Combine("Packages", "manifest.json")),
            "{ \"dependencies\": { \"com.unity.2d.tilemap\": \"1.0.0\"" + (extras ? ", \"com.unity.2d.tilemap.extras\": \"6.0.1\"" : "") + " } }");
        return dir.File(Path.Combine("Assets", "Maps", "map.chickxel"));
    }

    [Fact]
    public void Unity_WritesSprites_Tiles_AndPrefab()
    {
        using var dir = new TempDir();
        var path = UnityProject(dir, extras: true);
        var folder = Path.GetDirectoryName(path)!;
        ProjectIO.SaveWithExport(Sample(ExportEngine.Unity), null, path);

        // 시트 .meta: 타일·그림마다 스프라이트, 피벗 = 차지 칸 왼쪽 아래 칸 가운데
        var meta = UnityMeta.Read(Path.Combine(folder, "map_기본.png.meta"));
        Assert.Equal(["기본_1", "기본_4_0", "기본_4_1", "기본_4_2"], meta.Sprites.Select(s => s.Name));
        Assert.Equal(new Pivot(0.5f, 0.5f), meta.Sprites[0].Pivot);
        var big = UnityMeta.Read(Path.Combine(folder, "map_기본_32x32.png.meta")).Sprites.Single();
        Assert.Equal(new Pivot(0.25f, 0.25f), big.Pivot);
        var tree = UnityMeta.Read(Path.Combine(folder, "map_기본_16x32.png.meta")).Sprites.Single();
        Assert.Equal(new Pivot(0.5f, 0.25f), tree.Pivot);

        // 타일 에셋: 타일마다 오브젝트(fileID = 타일 Id에서), 움직이는 타일은 AnimatedTile
        var asset = File.ReadAllText(Path.Combine(folder, "map_기본.asset"));
        Assert.Equal(8, Regex.Matches(asset, @"--- !u!114 &").Count);
        Assert.Contains($"--- !u!114 &{UnityTileExport.TileFileId(1)}\n", asset);
        Assert.Contains("m_EditorClassIdentifier: UnityEngine.dll::UnityEngine.Tilemaps.Tile", asset);
        Assert.Equal(2, Regex.Matches(asset, "guid: " + UnityTileExport.AnimatedTileScriptGuid).Count);
        Assert.Contains("m_MinSpeed: 5\n", asset);
        Assert.Contains($"m_Sprite: {{fileID: {meta.Sprites[0].InternalId}, guid: {meta.Guid}, type: 3}}", asset);
        var assetMeta = File.ReadAllText(Path.Combine(folder, "map_기본.asset.meta"));
        Assert.Contains($"mainObjectFileID: {UnityTileExport.TileFileId(1)}", assetMeta);

        // 프리팹: 레이어마다 Grid, 층마다 Tilemap + TilemapRenderer, 자유 층은 SpriteRenderer
        var prefab = File.ReadAllText(Path.Combine(folder, "map_tilemap.prefab"));
        Assert.Equal(2, Regex.Matches(prefab, @"\nGrid:\n").Count);
        Assert.Equal(4, Regex.Matches(prefab, @"\nTilemap:\n").Count);
        Assert.Equal(4, Regex.Matches(prefab, @"\nTilemapRenderer:\n").Count);
        Assert.Equal(2, Regex.Matches(prefab, @"\nSpriteRenderer:\n").Count);
        Assert.Contains("m_CellSize: {x: 1, y: 1, z: 0}", prefab);
        // 바닥 24칸 + 물건 4 + 숨김 1 + 위 레이어 1
        Assert.Equal(30, Regex.Matches(prefab, @"  - first: \{x: -?\d+, y: -?\d+, z: 0\}\n    second:\n      serializedVersion: 2\n      m_TileIndex").Count);
        // 칸 (0,0) → Unity 칸 (0,−1), 큰 타일(차지 칸 (0,1)~(1,2))은 왼쪽 아래 칸 → (0,−3)
        Assert.Contains("  - first: {x: 0, y: -1, z: 0}\n    second:\n      serializedVersion: 2\n      m_TileIndex", prefab);
        Assert.Contains("  - first: {x: 0, y: -3, z: 0}", prefab);
        // 좌우 뒤집기·시계 90° 행렬
        Assert.Contains("      e00: -1\n      e01: 0\n      e02: 0\n      e03: 0\n      e10: 0\n      e11: 1\n", prefab);
        Assert.Contains("      e00: 0\n      e01: 1\n      e02: 0\n      e03: 0\n      e10: -1\n      e11: 0\n", prefab);
        // 움직이는 타일 칸
        Assert.Contains("  m_AnimatedTiles:\n  - first: {x: 0, y: -1, z: 0}", prefab);
        Assert.Contains("m_AnimationSpeed: 5\n", prefab);
        // 숨긴 층은 꺼진 오브젝트, 위 레이어는 알파 0.5·자리 (24, −8)px ÷ PPU 16(캔버스 피벗 = 가운데 (48, 32))
        Assert.Contains("m_Name: 숨김", prefab);
        Assert.Contains("m_IsActive: 0", prefab);
        Assert.Contains("m_Color: {r: 1, g: 1, b: 1, a: 0.5019608}", prefab);
        Assert.Contains("m_LocalPosition: {x: -1.5, y: 2.5, z: 0}", prefab);
        // 정렬 순서는 아래 → 위로 늘어난다
        var orders = Regex.Matches(prefab, @"m_SortingOrder: (\d+)").Select(m => int.Parse(m.Groups[1].Value)).ToList();
        Assert.Equal(orders.Count, orders.Distinct().Count());
    }

    [Fact]
    public void Unity_ReExport_KeepsGuidsAndFileIds_AndDoesNotRewriteUnchangedFiles()
    {
        using var dir = new TempDir();
        var path = UnityProject(dir, extras: true);
        var folder = Path.GetDirectoryName(path)!;
        var p = Sample(ExportEngine.Unity);
        ProjectIO.SaveWithExport(p, null, path);
        // 타일 내보내기가 쓴 파일(평탄화 시트 map.png·map.png.meta는 기존 내보내기가 매번 다시 쓴다)
        var files = Directory.GetFiles(folder)
            .Where(f => !f.EndsWith(".chickxel", StringComparison.Ordinal) && !Path.GetFileName(f).StartsWith("map.png", StringComparison.Ordinal))
            .OrderBy(f => f, StringComparer.Ordinal).ToList();
        Assert.Contains(files, f => f.EndsWith("map_tilemap.prefab", StringComparison.Ordinal));
        var before = files.ToDictionary(f => f, File.ReadAllText);
        var stamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        foreach (var f in files) File.SetLastWriteTimeUtc(f, stamp);
        ProjectIO.SaveWithExport(p, null, path);
        foreach (var f in files) Assert.Equal(before[f], File.ReadAllText(f));
        Assert.Empty(files.Where(f => File.GetLastWriteTimeUtc(f) != stamp).Select(f => Path.GetFileName(f)));

        // 타일을 더해 다시 내보내도 앞 타일의 guid·fileID·스프라이트 ID는 그대로
        var layer = p.Layers.First(l => l.IsTilemap);
        var ts = p.TilesetSources(layer)[0];
        p.EditTileset("타일 더하기", ts with { Tiles = [.. ts.Tiles, new TileDef { Id = 30, Image = Pattern(16, 16, 30), Floor = 1 }] });
        ProjectIO.SaveWithExport(p, null, path);
        string Guid(string f) => UnityMeta.Read(f).Guid!;
        foreach (var f in files.Where(f => f.EndsWith(".meta", StringComparison.Ordinal)))
            Assert.Equal(Regex.Match(before[f], @"guid: (\w+)").Groups[1].Value, Guid(f));
        var sheetMeta = Path.Combine(folder, "map_기본.png.meta");
        var old = UnityMeta.Parse(before[sheetMeta]).Sprites.ToDictionary(s => s.Name, s => s.InternalId);
        var now = UnityMeta.Read(sheetMeta).Sprites.ToDictionary(s => s.Name, s => s.InternalId);
        Assert.Equal(5, now.Count);
        foreach (var (name, id) in old) Assert.Equal(id, now[name]);
        var asset = File.ReadAllText(Path.Combine(folder, "map_기본.asset"));
        Assert.Contains($"--- !u!114 &{UnityTileExport.TileFileId(30)}\n", asset);
        Assert.StartsWith(before[Path.Combine(folder, "map_기본.asset")].TrimEnd('\n').Split("--- !u!114 &")[1], asset.Split("--- !u!114 &")[1]);
    }

    [Fact]
    public void Unity_WithoutTilemapExtras_AnimatedTilesBecomePlainTiles()
    {
        using var dir = new TempDir();
        var path = UnityProject(dir, extras: false);
        var folder = Path.GetDirectoryName(path)!;
        ProjectIO.SaveWithExport(Sample(ExportEngine.Unity), null, path);
        var asset = File.ReadAllText(Path.Combine(folder, "map_기본.asset"));
        Assert.DoesNotContain(UnityTileExport.AnimatedTileScriptGuid, asset);
        Assert.Equal(8, Regex.Matches(asset, "UnityEngine.Tilemaps.Tile\n").Count);
        Assert.Contains("m_AnimatedTiles: {}", File.ReadAllText(Path.Combine(folder, "map_tilemap.prefab")));
        // 프로젝트 밖 폴더는 패키지가 있다고 본다
        Assert.True(UnityTileExport.UsesAnimatedTile(Path.GetTempPath()));
    }

    // ───────────── 설정 · 계획 ─────────────

    [Fact]
    public void Settings_RoundTripThroughProjectFile_AndOlderVersionsSeeEngineNone()
    {
        using var dir = new TempDir();
        var p = Sample(ExportEngine.Tiled);
        p.Export.TilePadding = 3;
        p.Export.TileExtrude = true;
        var path = dir.File("map.chickxel");
        ProjectIO.Save(p, path, null);
        var loaded = ProjectIO.Load(path, null);
        Assert.Equal(ExportEngine.Tiled, loaded.Export.Engine);
        Assert.Equal(3, loaded.Export.TilePadding);
        Assert.True(loaded.Export.TileExtrude);
        Assert.True(loaded.Export.ExportTilemap);
        // 파일의 engine에는 예전 버전이 아는 값만
        using (var zip = ZipFile.OpenRead(path))
        {
            using var s = zip.GetEntry(ProjectIO.ProjectEntryName)!.Open();
            var export = JsonNode.Parse(s)!["export"]!;
            Assert.NotEqual("Tiled", export["engine"]?.ToString());
            Assert.True(export["tiles"]!["tiled"]!.GetValue<bool>());
        }

        var godot = Sample(ExportEngine.Godot);
        godot.Export.ExportTilemap = false;
        ProjectIO.Save(godot, path, null);
        loaded = ProjectIO.Load(path, null);
        Assert.Equal(ExportEngine.Godot, loaded.Export.Engine);
        Assert.False(loaded.Export.ExportTilemap);
        Assert.False(loaded.Export.WritesTilemap);

        // 프리셋도 같은 값을 담고 되돌린다
        var back = ExportPresets.Parse(ExportPresets.Serialize([ExportPreset.Capture(p.Export, "타일")])).Single();
        Assert.DoesNotContain("\"Tiled\"", ExportPresets.Serialize([ExportPreset.Capture(p.Export, "타일")]).Replace("\"tiled\"", ""), StringComparison.Ordinal);
        var target = new SpriteProject(4, 4);
        back.ApplyTo(target.Export);
        Assert.Equal(ExportEngine.Tiled, target.Export.Engine);
        Assert.Equal(3, target.Export.TilePadding);
        Assert.True(target.Export.TileExtrude);
    }

    [Fact]
    public void Plan_ListsTileFiles_OnlyWhenTurnedOnAndThereIsATilemap()
    {
        using var dir = new TempDir();
        var path = dir.File("map.chickxel");
        var p = Sample(ExportEngine.Godot);
        Assert.True(ProjectExport.WritesTiles(p));
        var tiles = ProjectExport.GetTilePaths(p, path).Select(Path.GetFileName).ToList();
        Assert.Equal("map_tilemap.tscn", tiles[0]);
        Assert.Contains("map_tileset.tres", tiles);
        Assert.Contains("map_기본_32x32.png", tiles);
        Assert.Equal(tiles, ProjectExport.Plan(p, path).TilePaths!.Select(Path.GetFileName));

        p.Export.ExportTilemap = false;
        Assert.Empty(ProjectExport.GetTilePaths(p, path));
        // 타일맵 레이어가 없는 문서
        var plain = new SpriteProject(4, 4);
        plain.Export.Engine = ExportEngine.Tiled;
        Assert.False(ProjectExport.WritesTiles(plain));
        Assert.Empty(ProjectExport.GetTilePaths(plain, path));
    }

    [Fact]
    public void TurningOff_MakesEarlierTileFilesStale()
    {
        using var dir = new TempDir();
        var p = Sample(ExportEngine.Tiled);
        var path = Export(dir, p);
        Assert.True(File.Exists(dir.File("map.tmj")));
        p.Export.Engine = ExportEngine.None;
        var stale = ProjectExport.Plan(p, path).Stale.Select(Path.GetFileName).ToList();
        Assert.Contains("map.tmj", stale);
        Assert.Contains("map_기본.tsj", stale);
        Assert.Contains("map_기본.png", stale);
        Assert.DoesNotContain("map.png", stale);
    }

    [Theory]
    [InlineData(ExportEngine.Tiled, new[] { "기본.png", "기본.tsj", "기본_32x32.png", "기본_32x32.tsj" })]
    [InlineData(ExportEngine.Godot, new[] { "기본.tres", "기본.png", "기본_32x32.png" })]
    [InlineData(ExportEngine.Unity, new[] { "기본.asset", "기본.asset.meta", "기본.png", "기본.png.meta", "기본_32x32.png.meta" })]
    public void ExportTileset_WritesTilesetFilesWithoutAMap(ExportEngine engine, string[] expected)
    {
        using var dir = new TempDir();
        var results = ProjectExport.ExportTileset(Main(), engine, dir.Path, new TileSheetOptions { Padding = 1 }, new SpriteSettings());
        var written = Directory.GetFiles(dir.Path).Select(Path.GetFileName).ToList();
        foreach (var name in expected) Assert.Contains(name, written);
        Assert.All(results, r => Assert.True(File.Exists(r.ImagePath)));
        Assert.Equal(ProjectExport.GetTilesetExportPaths(Main(), engine, dir.Path).Select(Path.GetFileName).Order(), written.Order());
        Assert.DoesNotContain(written, f => f!.EndsWith(".tmj", StringComparison.Ordinal) || f.EndsWith(".tscn", StringComparison.Ordinal) || f.EndsWith(".prefab", StringComparison.Ordinal));
        if (engine == ExportEngine.Tiled)
        {
            var tsj = JsonNode.Parse(File.ReadAllText(dir.File("기본.tsj")))!;
            Assert.Equal(1, tsj["margin"]!.GetValue<int>());
            Assert.Equal(2, tsj["spacing"]!.GetValue<int>());
            Assert.Equal("기본.png", tsj["image"]!.GetValue<string>());
        }
        if (engine == ExportEngine.Godot)
        {
            var tres = File.ReadAllText(dir.File("기본.tres"));
            Assert.Contains("margins = Vector2i(1, 1)", tres);
            Assert.Contains("separation = Vector2i(2, 2)", tres);
        }
    }

    [Fact]
    public void BuiltInTilesets_ExportToEveryFormat()
    {
        foreach (var entry in BuiltInTilesets.All)
        {
            var ts = entry.Create();
            var set = TileSheetSet.Build(ts, new TileSheetOptions { Padding = 1, Extrude = true });
            Assert.Equal(ts.Tiles.Length, set.Sheets.Sum(s => s.Tiles.Count));
            foreach (var engine in new[] { ExportEngine.Tiled, ExportEngine.Godot, ExportEngine.Unity })
            {
                using var dir = new TempDir();
                var p = new SpriteProject(8 * ts.CellWidth, 6 * ts.CellHeight);
                var layer = p.AddTilemapLayer(ts);
                var map = TileMap.Empty;
                int i = 0;
                foreach (var def in ts.Tiles.Take(40))
                {
                    map = map.Place(ts, def.Floor, new Point(i % 8, i / 8 % 6), new TileCell(def.Id, ts.CanRotate ? (TileTransform)(i % 8) : (TileTransform)(i % 4)));
                    i++;
                }
                p.SetTileMap(layer, map, "맵");
                p.Export.Engine = engine;
                p.Export.ExportTilemap = true;
                Export(dir, p);
                var drawn = TileExportScene.Build(p).Layers.Sum(l => l.Parts.Sum(part => part.Cells.Count));
                Assert.True(drawn > 0);
                string mapFile = dir.File(engine switch { ExportEngine.Tiled => "map.tmj", ExportEngine.Godot => "map_tilemap.tscn", _ => "map_tilemap.prefab" });
                Assert.True(File.Exists(mapFile), mapFile);
                if (engine == ExportEngine.Tiled)
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(mapFile));
                    int cells = 0;
                    void Count(JsonElement layers)
                    {
                        foreach (var l in layers.EnumerateArray())
                        {
                            if (l.TryGetProperty("layers", out var inner)) Count(inner);
                            if (l.TryGetProperty("data", out var data)) cells += data.EnumerateArray().Count(g => g.GetUInt32() != 0);
                            if (l.TryGetProperty("objects", out var objects)) cells += objects.GetArrayLength();
                        }
                    }
                    Count(doc.RootElement.GetProperty("layers"));
                    Assert.Equal(drawn, cells);
                }
            }
        }
    }
}
