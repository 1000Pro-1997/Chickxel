using System.Drawing;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Chickxel.Core.Localization;
using Chickxel.Core.Tiles;

namespace Chickxel.Core.IO;

/// <summary>맵이 가리키는 타일셋 하나: 시트들과, 시트마다 쓴 <c>.tsj</c> 경로(맵 파일 기준 상대 경로).</summary>
public sealed record TiledTilesetRef(TileSheetSet Set, IReadOnlyList<string> Sources);

/// <summary>
/// Tiled JSON 맵 형식(<c>.tmj</c> 맵, <c>.tsj</c> 타일셋 — 형식 버전 1.10) 쓰기.
/// <list type="bullet">
/// <item>타일셋: 시트 한 장(<see cref="TileSheet"/>)이 그림 하나짜리 타일셋 하나(<c>margin</c>·<c>spacing</c>·<c>tileoffset</c>), 움직이는 타일은 <c>animation</c>.
/// 타일 Id = 시트의 칸 번호.</item>
/// <item>맵: 맵 칸 크기 = 격자 층이 있는 첫 타일맵 레이어의 칸 크기. 그 격자의 층은 tile layer(gid + 뒤집기 비트 31·30·29 — 시계 방향 90° = 전치 + 좌우),
/// 자유 층과 칸 크기가 다른 레이어의 층은 object layer의 tile object(그리는 차례 = <c>draworder: index</c>).
/// 큰 타일은 Tiled 규칙대로 차지 칸의 왼쪽 아래 칸에 놓는다. 뒤집기 비트로 같은 자리에 그릴 수 없는 칸(차지 칸 가운데에 맞지 않는 그림을 뒤집거나 돌린 것)은
/// 그 층 바로 위의 object layer로 나간다.</item>
/// <item>맵 (0, 0) = 캔버스와 쓰인 칸을 모두 담는 칸 범위의 왼쪽 위. 그 자리의 캔버스 좌표는 맵 속성 <c>chickxel:originX</c>·<c>chickxel:originY</c>.</item>
/// </list>
/// </summary>
public static class TiledExport
{
    public const string MapExtension = ".tmj";
    public const string TilesetExtension = ".tsj";

    private const string FormatVersion = "1.10";
    private const string TiledVersion = "1.10.2";

    public const uint FlipH = 0x80000000, FlipV = 0x40000000, FlipD = 0x20000000;

    /// <summary>
    /// 맵 하나의 칸 수(가로 × 세로) 최대. tile layer는 맵 범위의 모든 칸을 적으므로, 손상되거나 조작된 파일의 멀리 떨어진 칸 때문에 끝없이 쓰지 않게 막는다
    /// (프로젝트 파일 한 맵이 담는 칸 수 최대와 같음 — 4096 × 4096칸).
    /// </summary>
    public const int MaxMapCells = TileMapCodec.MaxCells;

    private static readonly JsonWriterOptions Json = new() { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>시트 한 장의 타일 수(Tiled 타일셋의 <c>tilecount</c> — 빈 칸 포함).</summary>
    public static int TileCount(TileSheet sheet) => sheet.Columns * sheet.Rows;

    /// <summary>타일셋(<c>.tsj</c>) 글: <paramref name="image"/> = 시트 그림 경로(타일셋 파일 기준 상대 경로).</summary>
    public static string Tileset(TileSheet sheet, string name, string image)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, Json))
        {
            w.WriteStartObject();
            w.WriteNumber("columns", sheet.Columns);
            w.WriteString("image", image.Replace('\\', '/'));
            w.WriteNumber("imageheight", sheet.Image.Height);
            w.WriteNumber("imagewidth", sheet.Image.Width);
            w.WriteNumber("margin", sheet.Margin);
            w.WriteString("name", name);
            w.WriteNumber("spacing", sheet.Spacing);
            w.WriteNumber("tilecount", TileCount(sheet));
            w.WriteString("tiledversion", TiledVersion);
            w.WriteNumber("tileheight", sheet.SlotSize.Height);
            if (!sheet.Offset.IsEmpty)
            {
                w.WriteStartObject("tileoffset");
                w.WriteNumber("x", sheet.Offset.X);
                w.WriteNumber("y", sheet.Offset.Y);
                w.WriteEndObject();
            }
            var animated = sheet.Tiles.Where(t => t.Def.IsAnimated).ToList();
            if (animated.Count > 0)
            {
                w.WriteStartArray("tiles");
                foreach (var tile in animated)
                {
                    w.WriteStartObject();
                    w.WriteStartArray("animation");
                    for (int f = 0; f < tile.Def.FrameCount; f++)
                    {
                        w.WriteStartObject();
                        w.WriteNumber("duration", Math.Max(TileDef.MinFrameMs, tile.Def.FrameMs));
                        w.WriteNumber("tileid", tile.Index + f);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteNumber("id", tile.Index);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }
            w.WriteNumber("tilewidth", sheet.SlotSize.Width);
            w.WriteString("type", "tileset");
            w.WriteString("version", FormatVersion);
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>
    /// 뒤집기 비트로 칸을 놓을 수 있으면 Tiled 칸 좌표(레이어 격자 기준)를 돌려준다. Tiled는 칸 그림을 그 자리에서 뒤집고(전치는 가로·세로를 바꿔) 칸의 왼쪽 아래에 맞춰 그리므로,
    /// 뒤집고 돌린 뒤에도 시트 칸의 왼쪽 아래가 격자 칸 경계에서 같은 만큼 떨어져 있을 때만 된다.
    /// </summary>
    internal static Point? NativeCell(Tileset tileset, TileDef def, Rectangle slot, Point at, TileTransform transform)
    {
        var after = TileExportMath.SlotAfter(tileset, def, slot, transform);
        int dx = after.Left - slot.Left, dy = after.Bottom - slot.Bottom + def.Height * tileset.CellHeight;
        if (dx % tileset.CellWidth != 0 || dy % tileset.CellHeight != 0) return null;
        return new Point(at.X + dx / tileset.CellWidth, at.Y + dy / tileset.CellHeight - 1);
    }

    /// <summary>gid에 붙일 뒤집기 비트(tile layer의 칸).</summary>
    internal static uint CellFlags(TileTransform transform)
    {
        var (h, v, d) = TileExportMath.Flags(transform);
        return (h ? FlipH : 0) | (v ? FlipV : 0) | (d ? FlipD : 0);
    }

    private sealed record ObjectItem(uint Gid, double X, double Y, int Width, int Height, int Rotation);

    private abstract record LayerItem(string Name, bool Visible);

    private sealed record TileLayerItem(string Name, bool Visible, Dictionary<Point, uint> Cells, Point Offset, Point Shift) : LayerItem(Name, Visible);

    private sealed record ObjectLayerItem(string Name, bool Visible, List<ObjectItem> Objects, Point Origin) : LayerItem(Name, Visible);

    private sealed record GroupItem(string Name, bool Visible, byte Opacity, List<LayerItem> Layers);

    /// <summary>
    /// 맵(<c>.tmj</c>) 글. <paramref name="tilesets"/>는 <paramref name="scene"/>의 타일셋(<see cref="TileExportScene.Tilesets"/>)마다 하나 — 그 차례·시트 차례로 firstgid를 매긴다.
    /// </summary>
    public static string Map(TileExportScene scene, IReadOnlyList<TiledTilesetRef> tilesets)
    {
        // gid: 타일셋 차례 → 시트 차례로 1부터
        var firstGid = new Dictionary<TileSheet, uint>();
        uint next = 1;
        foreach (var set in tilesets)
            foreach (var sheet in set.Set.Sheets)
            {
                firstGid[sheet] = next;
                next += (uint)TileCount(sheet);
            }
        var setOf = tilesets.ToDictionary(t => t.Set.Tileset, t => t.Set);

        // 맵 격자 = 격자 층이 있는 첫 레이어(없으면 첫 레이어)
        var gridLayer = scene.Layers.FirstOrDefault(l => l.Parts.Any(p => !p.Free)) ?? scene.Layers.FirstOrDefault();
        var cell = gridLayer?.Tileset.CellSize ?? scene.Tilesets.FirstOrDefault()?.CellSize ?? new Size(16, 16);
        var gridOrigin = gridLayer?.Origin ?? Point.Empty;

        var groups = new List<GroupItem>();
        foreach (var layer in scene.Layers)
        {
            var ts = layer.Tileset;
            bool onGrid = ts.CellSize == cell;
            // 이 레이어의 격자 원점이 맵 격자에서 어긋난 만큼: 칸 수(Shift)와 남는 픽셀(Offset)
            var shift = new Point(TileExportMath.FloorDiv(layer.Origin.X - gridOrigin.X, cell.Width), TileExportMath.FloorDiv(layer.Origin.Y - gridOrigin.Y, cell.Height));
            var offset = new Point(layer.Origin.X - gridOrigin.X - shift.X * cell.Width, layer.Origin.Y - gridOrigin.Y - shift.Y * cell.Height);
            var items = new List<LayerItem>();
            foreach (var part in TileExportMath.MergeSorted(layer))
            {
                var native = new List<TilePlaced<uint>>();
                var objects = new List<ObjectItem>();
                foreach (var c in part.Cells)
                {
                    if (ts.Find(c.Cell.Tile) is not { } def || layer.SourceOf(c.Cell.Tile) is not { } source
                        || !setOf.TryGetValue(source.Source, out var set) || set.Find(source.Id) is not { } found) continue;
                    uint gid = firstGid[found.Sheet] + (uint)found.Tile.Index;
                    var transform = c.Cell.Transform;
                    if (!part.Free && onGrid && NativeCell(ts, def, found.Tile.Slot, c.At, transform) is { } anchor && ts.PlacementAt(part.Floor, c.At, c.Cell) is { } placed)
                    {
                        native.Add(new TilePlaced<uint>
                        {
                            Cell = c, Def = def, Anchor = anchor, ImageRect = placed.Rect, OrderA = anchor.Y, OrderB = anchor.X, Data = gid | CellFlags(transform),
                        });
                        continue;
                    }
                    objects.Add(ObjectOf(ts, def, found.Sheet, found.Tile.Slot, gid, c, part.Free));
                }
                var split = TileExportMath.Split(ts, native);
                for (int i = 0; i < split.Count; i++)
                {
                    var cells = new Dictionary<Point, uint>();
                    foreach (var p in split[i]) cells[p.Anchor] = p.Data;
                    items.Add(new TileLayerItem(TileExportMath.SplitName(part.Name, i), part.Visible, cells, offset, shift));
                }
                if (objects.Count > 0)
                    items.Add(new ObjectLayerItem(split.Count == 0 ? part.Name : DomainStrings.FormatTileExport_ObjectLayer(floor: part.Name), part.Visible, objects, layer.Origin));
            }
            groups.Add(new GroupItem(layer.Name, layer.Visible, layer.Opacity, items));
        }

        // 맵 범위(맵 격자의 칸): 캔버스 + 쓰인 칸
        int x0 = 0, y0 = 0, x1 = 0, y1 = 0;
        bool any = false;
        void Cover(int left, int top, int right, int bottom)
        {
            if (!any) (x0, y0, x1, y1, any) = (left, top, right, bottom, true);
            else (x0, y0, x1, y1) = (Math.Min(x0, left), Math.Min(y0, top), Math.Max(x1, right), Math.Max(y1, bottom));
        }
        if (scene.Canvas.Width > 0 && scene.Canvas.Height > 0)
            Cover(TileExportMath.FloorDiv(-gridOrigin.X, cell.Width), TileExportMath.FloorDiv(-gridOrigin.Y, cell.Height),
                -TileExportMath.FloorDiv(gridOrigin.X - scene.Canvas.Width, cell.Width), -TileExportMath.FloorDiv(gridOrigin.Y - scene.Canvas.Height, cell.Height));
        foreach (var g in groups)
            foreach (var item in g.Layers.OfType<TileLayerItem>())
                foreach (var at in item.Cells.Keys)
                    Cover(at.X + item.Shift.X, at.Y + item.Shift.Y, at.X + item.Shift.X + 1, at.Y + item.Shift.Y + 1);
        if (!any) Cover(0, 0, 1, 1);
        // 칸 좌표는 파일에서 온 값이라 범위가 얼마든지 클 수 있다: 모든 칸을 적기 전에 크기를 본다
        long wide = (long)x1 - x0, high = (long)y1 - y0;
        if (wide * high > MaxMapCells) throw new InvalidOperationException(DomainStrings.FormatTileExport_MapTooLarge(width: wide, height: high, max: MaxMapCells));
        int width = (int)wide, height = (int)high;
        // 맵 (0, 0)의 캔버스 좌표
        var mapOrigin = new Point(gridOrigin.X + x0 * cell.Width, gridOrigin.Y + y0 * cell.Height);

        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, Json))
        {
            int layerId = 1, objectId = 1;
            w.WriteStartObject();
            w.WriteNumber("compressionlevel", -1);
            w.WriteNumber("height", height);
            w.WriteBoolean("infinite", false);
            w.WriteStartArray("layers");
            bool grouped = groups.Count > 1;
            foreach (var g in groups)
            {
                if (grouped)
                {
                    w.WriteStartObject();
                    w.WriteNumber("id", layerId++);
                    w.WriteStartArray("layers");
                }
                foreach (var item in g.Layers)
                {
                    w.WriteStartObject();
                    if (item is TileLayerItem tiles)
                    {
                        var data = new StringBuilder("[");
                        for (int y = 0; y < height; y++)
                            for (int x = 0; x < width; x++)
                            {
                                if (data.Length > 1) data.Append(',');
                                data.Append(tiles.Cells.TryGetValue(new Point(x + x0 - tiles.Shift.X, y + y0 - tiles.Shift.Y), out uint gid) ? gid.ToString(CultureInfo.InvariantCulture) : "0");
                            }
                        w.WritePropertyName("data");
                        w.WriteRawValue(data.Append(']').ToString(), skipInputValidation: true);
                        w.WriteNumber("height", height);
                    }
                    else w.WriteString("draworder", "index");
                    w.WriteNumber("id", layerId++);
                    w.WriteString("name", item.Name);
                    if (item is ObjectLayerItem list)
                    {
                        w.WriteStartArray("objects");
                        foreach (var o in list.Objects)
                        {
                            w.WriteStartObject();
                            w.WriteNumber("gid", o.Gid);
                            w.WriteNumber("height", o.Height);
                            w.WriteNumber("id", objectId++);
                            w.WriteString("name", "");
                            w.WriteNumber("rotation", o.Rotation);
                            w.WriteString("type", "");
                            w.WriteBoolean("visible", true);
                            w.WriteNumber("width", o.Width);
                            w.WriteNumber("x", o.X + list.Origin.X - mapOrigin.X);
                            w.WriteNumber("y", o.Y + list.Origin.Y - mapOrigin.Y);
                            w.WriteEndObject();
                        }
                        w.WriteEndArray();
                    }
                    if (item is TileLayerItem { Offset: { IsEmpty: false } off })
                    {
                        w.WriteNumber("offsetx", off.X);
                        w.WriteNumber("offsety", off.Y);
                    }
                    w.WriteNumber("opacity", grouped ? 1 : Math.Round(g.Opacity / 255.0, 3));
                    w.WriteString("type", item is TileLayerItem ? "tilelayer" : "objectgroup");
                    w.WriteBoolean("visible", item.Visible && (grouped || g.Visible));
                    if (item is TileLayerItem) w.WriteNumber("width", width);
                    w.WriteNumber("x", 0);
                    w.WriteNumber("y", 0);
                    w.WriteEndObject();
                }
                if (grouped)
                {
                    w.WriteEndArray();
                    w.WriteString("name", g.Name);
                    w.WriteNumber("opacity", Math.Round(g.Opacity / 255.0, 3));
                    w.WriteString("type", "group");
                    w.WriteBoolean("visible", g.Visible);
                    w.WriteNumber("x", 0);
                    w.WriteNumber("y", 0);
                    w.WriteEndObject();
                }
            }
            w.WriteEndArray();
            w.WriteNumber("nextlayerid", layerId);
            w.WriteNumber("nextobjectid", objectId);
            w.WriteString("orientation", "orthogonal");
            w.WriteStartArray("properties");
            WriteIntProperty(w, "chickxel:originX", mapOrigin.X);
            WriteIntProperty(w, "chickxel:originY", mapOrigin.Y);
            w.WriteEndArray();
            w.WriteString("renderorder", "right-down");
            w.WriteString("tiledversion", TiledVersion);
            w.WriteNumber("tileheight", cell.Height);
            w.WriteStartArray("tilesets");
            foreach (var set in tilesets)
                for (int i = 0; i < set.Set.Sheets.Count; i++)
                {
                    w.WriteStartObject();
                    w.WriteNumber("firstgid", firstGid[set.Set.Sheets[i]]);
                    w.WriteString("source", set.Sources[i].Replace('\\', '/'));
                    w.WriteEndObject();
                }
            w.WriteEndArray();
            w.WriteNumber("tilewidth", cell.Width);
            w.WriteString("type", "map");
            w.WriteString("version", FormatVersion);
            w.WriteNumber("width", width);
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static void WriteIntProperty(Utf8JsonWriter w, string name, int value)
    {
        w.WriteStartObject();
        w.WriteString("name", name);
        w.WriteString("type", "int");
        w.WriteNumber("value", value);
        w.WriteEndObject();
    }

    /// <summary>
    /// tile object 하나(레이어 격자 원점 기준 px). Tiled는 오브젝트 원점(그림 왼쪽 아래, 타일셋의 <c>tileoffset</c>만큼 옮김)을 축으로 시계 방향 회전하고 뒤집기는 그림 자리에서 하므로,
    /// 뒤집고 돌린 시트 칸이 Chickxel과 같은 자리에 오도록 원점을 거꾸로 구한다. 90° 회전이 든 것 = 회전 90° + (상하 → 좌우, 좌우 → 상하) 뒤집기.
    /// </summary>
    private static ObjectItem ObjectOf(Tileset tileset, TileDef def, TileSheet sheet, Rectangle slot, uint gid, TileExportCell c, bool free)
    {
        var transform = c.Cell.Transform;
        var dest = TileExportMath.SlotAfter(tileset, def, slot, transform);
        dest.Offset(TileExportMath.PixelAt(tileset, c.At, free));
        bool fx = (transform & TileTransform.FlipX) != 0, fy = (transform & TileTransform.FlipY) != 0;
        if ((transform & TileTransform.Rotate90) == 0)
            return new ObjectItem(gid | (fx ? FlipH : 0) | (fy ? FlipV : 0), dest.Left - sheet.Offset.X, dest.Bottom - sheet.Offset.Y, slot.Width, slot.Height, 0);
        return new ObjectItem(gid | (fy ? FlipH : 0) | (fx ? FlipV : 0), dest.Left + sheet.Offset.Y, dest.Top - sheet.Offset.X, slot.Width, slot.Height, 90);
    }
}
