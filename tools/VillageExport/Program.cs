// 칙셀 마을(village.html)용으로 village-unified.chickxel을 내보낸다: docs/assets/village/world.png(그림 모음) + world.json.
// 지도는 앱과 똑같은 그리는 차례(바닥 → 기준선 순서로 세운 것 → 머리 위)로 그림 하나하나를 적고, 움직이는 타일은 한 바퀴를 같은 간격으로 찍어
// 바뀌는 그림 차례로 적는다. 걸을 수 있는 곳(4px 칸), 놀 거리 자리(낚시·침대·의자·상자·꽃·문), 밭 묶음, 작물·물고기·병아리 그림도 함께 낸다.
using System.Drawing;
using System.Security.Cryptography;
using System.Text.Json;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

string folder = Path.GetFullPath(args.Length == 0 ? "../CHICKXEL_Village" : args.Single());
string output = Path.GetFullPath("docs/assets/village");
Directory.CreateDirectory(output);
var warnings = new List<string>();
var map = ProjectIO.Load(Path.Combine(folder, "village-unified.chickxel"), warnings);
if (warnings.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, warnings));
var layer = map.Layers.Single(l => l.IsTilemap);
var data = layer.Tiles!;
var ts = map.TilesetOf(layer)!;
const int C = 16, G = 4;
if (ts.CellWidth != C || ts.CellHeight != C || data.Origin != Point.Empty || map.Width % C != 0 || map.Height % C != 0)
    throw new InvalidDataException("The village map must use 16px cells starting at (0, 0).");
int cols = map.Width / C, rows = map.Height / C;

// ───── 층·세트 이름 ─────
int FloorId(string name) => ts.Floors.FirstOrDefault(f => f.Name == name)?.Id ?? throw new InvalidDataException($"Missing floor: {name}");
int ground = FloorId("지형"), walls = FloorId("벽"), things = FloorId("물건"), decor = FloorId("장식"), plotFloor = FloorId("밭"), fences = FloorId("울타리");
AutoTileSet Set(string name) => ts.AutoTiles.FirstOrDefault(a => a.Name == name) ?? throw new InvalidDataException($"Missing autotile set: {name}");
int waterSet = Set("물").Id, bridgeSet = Set("나무 다리").Id, hillSet = Set("언덕").Id, doorSet = Set("나무 문").Id;
string TileName(TileCell cell) => ts.Find(cell.Tile)?.Name ?? "";

// 밭 칸 위에 처음부터 놓인 작물(밀 세트·화분 그림): 정적 그림에서 빼고 그 밭 묶음의 첫 작물로
var plotCells = data.Map.Floor(plotFloor).Keys.ToHashSet();
var startCrops = data.Map.Floor(things).Where(kv => plotCells.Contains(kv.Key))
    .ToDictionary(kv => kv.Key, kv => TileName(kv.Value).StartsWith("밀") ? "wheat" : "carrot");
bool Dynamic(PlacedTile owner) => owner.Floor == things && startCrops.ContainsKey(owner.At);

// ───── 그림 모음(같은 픽셀은 한 장) ─────
var atlas = new List<PixelImage>();
var byPixels = new Dictionary<string, int>();
int Add(PixelImage image)
{
    var bytes = new byte[image.Pixels.Length * 4 + 8];
    BitConverter.TryWriteBytes(bytes.AsSpan(0), image.Width);
    BitConverter.TryWriteBytes(bytes.AsSpan(4), image.Height);
    for (int i = 0; i < image.Pixels.Length; i++)
    {
        var p = image.Pixels[i];
        (bytes[8 + i * 4], bytes[9 + i * 4], bytes[10 + i * 4], bytes[11 + i * 4]) = (p.R, p.G, p.B, p.A);
    }
    string key = Convert.ToHexString(SHA256.HashData(bytes));
    if (byPixels.TryGetValue(key, out int id)) return id;
    atlas.Add(image);
    return byPixels[key] = atlas.Count - 1;
}

// ───── 움직이는 타일의 한 바퀴: 장 길이의 최대공약수 간격, 한 바퀴 길이의 최소공배수 ─────
var usedSets = data.Map.All.Select(c => c.Cell.AutoTile).Where(id => id != 0).ToHashSet();
var usedTiles = data.Map.All.Select(c => c.Cell.Tile).Concat(ts.AutoTiles.Where(a => a.IsCorner && usedSets.Contains(a.Id))
    .SelectMany(a => a.CornerTiles.Concat(a.CornerVariants.Values.SelectMany(v => v)))).ToHashSet();
var animated = ts.Tiles.Where(t => t.IsAnimated && usedTiles.Contains(t.Id)).ToList();
Console.WriteLine($"animated tiles: {string.Join(", ", animated.GroupBy(t => (t.FrameCount, t.FrameMs)).Select(g => $"{g.Count()}×({g.Key.FrameCount} frames, {g.Key.FrameMs} ms)"))}");
long step = animated.Count == 0 ? 1000 : animated.Select(t => (long)t!.FrameMs).Aggregate(Gcd);
long cycle = animated.Count == 0 ? step : animated.Select(t => (long)t!.FrameMs * t.FrameCount).Aggregate(Lcm);
int samples = (int)(cycle / step);
if (samples > 64) throw new InvalidDataException($"Animation cycle too long: {samples} samples of {step} ms.");

var anims = new List<int[]>();
var animIds = new Dictionary<string, int>();
// 그림 번호: 0 이상 = 멈춘 그림, 음수 = 움직이는 그림 −(번호 + 1)
int ImageRef(IReadOnlyList<PixelImage> frames)
{
    var ids = frames.Select(Add).ToArray();
    if (ids.All(i => i == ids[0])) return ids[0];
    string key = string.Join(",", ids);
    if (!animIds.TryGetValue(key, out int a)) { anims.Add(ids); animIds[key] = a = anims.Count - 1; }
    return -(a + 1);
}
List<List<TileDraw>> Sample(TileDrawClass kind) => Enumerable.Range(0, samples).Select(k =>
    TileMapRenderer.DrawOrder(ts, data.Map, data.Origin, map.Bounds, timeMs: k * step, classes: c => c == kind, freeFloor: data.IsFreeFloor)
        .Where(d => !Dynamic(d.Tile)).ToList()).ToList();

var groundDraws = new List<int[]>();
var lowSamples = Sample(TileDrawClass.Ground);
for (int i = 0; i < lowSamples[0].Count; i++)
{
    var d = lowSamples[0][i];
    groundDraws.Add([ImageRef(lowSamples.Select(s => s[i].Image).ToList()), d.Rect.X, d.Rect.Y]);
}
var sortedDraws = new List<int[]>();
var sortedOwners = new List<PlacedTile>();
var standSamples = Sample(TileDrawClass.Sorted);
for (int i = 0; i < standSamples[0].Count; i++)
{
    var d = standSamples[0][i];
    bool free = data.IsFreeFloor(d.Tile.Floor);
    int line = ts.SortLineAt(d.Tile.At, d.Tile.Cell, free);
    sortedDraws.Add([ImageRef(standSamples.Select(s => s[i].Image).ToList()), d.Rect.X, d.Rect.Y, line]);
    sortedOwners.Add(d.Tile);
}
var overheadDraws = new List<int[]>();
var highSamples = Sample(TileDrawClass.Overhead);
for (int i = 0; i < highSamples[0].Count; i++)
{
    var d = highSamples[0][i];
    overheadDraws.Add([ImageRef(highSamples.Select(s => s[i].Image).ToList()), d.Rect.X, d.Rect.Y]);
}

// ───── 땅 칸: 세트, 높이(언덕 위 = 1) ─────
int SetAt(int x, int y) => x < 0 || y < 0 || x >= cols || y >= rows ? -1
    : data.Map.Floor(ground).TryGetValue(new Point(x, y), out var cell) ? cell.AutoTile : -1;
bool Water(int x, int y) => SetAt(x, y) == waterSet;
bool Bridge(int x, int y) => SetAt(x, y) == bridgeSet;
var upper = new bool[cols, rows];
for (int y = 0; y < rows; y++) for (int x = 0; x < cols; x++) upper[x, y] = SetAt(x, y) == hillSet;
// 언덕을 지나는 좁은 길(흙길 등): 양옆(동서 또는 남북)이 언덕 위인 땅도 언덕 위
for (bool grew = true; grew;)
{
    grew = false;
    for (int y = 0; y < rows; y++)
        for (int x = 0; x < cols; x++)
        {
            if (upper[x, y] || Water(x, y) || SetAt(x, y) < 0) continue;
            bool U(int a, int b) => a >= 0 && b >= 0 && a < cols && b < rows && upper[a, b];
            if (U(x - 1, y) && U(x + 1, y) || U(x, y - 1) && U(x, y + 1)) { upper[x, y] = grew = true; }
        }
}
var stairs = data.Map.Floor(decor).Where(kv => TileName(kv.Value).Contains("계단")).Select(kv => kv.Key).ToHashSet();

// ───── 걸을 수 있는 곳(4px 칸) ─────
int gw = map.Width / G, gh = map.Height / G;
var blocked = new bool[gw, gh];
void BlockRect(int x0, int y0, int w, int h)
{
    for (int gy = Math.Max(0, y0 / G); gy <= Math.Min(gh - 1, (y0 + h - 1) / G); gy++)
        for (int gx = Math.Max(0, x0 / G); gx <= Math.Min(gw - 1, (x0 + w - 1) / G); gx++) blocked[gx, gy] = true;
}
void BlockCell(Point at, int inset = 0) => BlockRect(at.X * C + inset, at.Y * C + inset, C - inset * 2, C - inset * 2);
for (int y = 0; y < rows; y++)
    for (int x = 0; x < cols; x++)
    {
        var at = new Point(x, y);
        if (SetAt(x, y) < 0 || Water(x, y)) { BlockCell(at); continue; }
        if (upper[x, y] || stairs.Contains(at)) continue;
        // 언덕 남쪽 아래 칸 = 절벽 옆면(계단 칸만 오르내림)
        if (y > 0 && upper[x, y - 1]) { BlockCell(at); continue; }
        // 언덕과 맞닿은 서·동·북쪽 가장자리 한 줄(4px)은 막아 언덕 위로 바로 오르지 못하게
        if (x > 0 && upper[x - 1, y]) BlockRect(x * C, y * C, G, C);
        if (x < cols - 1 && upper[x + 1, y]) BlockRect(x * C + C - G, y * C, G, C);
        if (y < rows - 1 && upper[x, y + 1] && !stairs.Contains(new Point(x, y + 1))) BlockRect(x * C, y * C + C - G, C, G);
    }
// 계단 위 언덕 칸 ↔ 계단만 잇는다: 계단 칸 양옆은 막음
foreach (var s in stairs) { BlockRect(s.X * C, s.Y * C, 3, C); BlockRect(s.X * C + C - 3, s.Y * C, 3, C); }
foreach (var (at, cell) in data.Map.Floor(walls))
    if (cell.AutoTile != doorSet) BlockCell(at);
foreach (var (at, _) in data.Map.Floor(fences)) BlockCell(at, 2);
foreach (var (at, cell) in data.Map.Floor(things))
    if (!startCrops.ContainsKey(at)) BlockCell(at, Named(cell, "chair", "의자") ? 3 : 1);
foreach (var (at, cell) in data.Map.Floor(decor))
    if (TileName(cell).Contains("table")) BlockCell(at, 1);
// 자유 층(나무): 기준선 위 줄기 자리만
foreach (var f in ts.Floors.Where(f => data.IsFreeFloor(f.Id)))
    foreach (var (at, cell) in data.Map.Floor(f.Id))
    {
        if (ts.PlacementAt(f.Id, at, cell, free: true) is not { } p) continue;
        int line = ts.SortLineAt(at, cell, true), cx = p.Rect.X + p.Rect.Width / 2;
        BlockRect(cx - 4, line - 5, 8, 5);
    }

// ───── 놀 거리 자리(세상 px) ─────
(int X, int Y) Center(Point at) => (at.X * C + C / 2, at.Y * C + C / 2);
var doorCell = data.Map.Floor(walls).Where(kv => kv.Value.AutoTile == doorSet).Select(kv => kv.Key).ToList();
var spawn = doorCell.Count > 0 ? Center(new Point(doorCell[0].X, doorCell[0].Y + 1)) : Center(new Point(cols / 2, rows / 2));
var fish = new List<int[]>();
int[][] dirs = [[0, 1, 0], [1, 0, 1], [0, -1, 2], [-1, 0, 3]]; // 남·동·북·서 = 병아리 시트 줄
for (int y = 0; y < rows; y++)
    for (int x = 0; x < cols; x++)
    {
        if (!Bridge(x, y)) continue;
        foreach (var d in dirs)
        {
            int ax = x + d[0], ay = y + d[1], bx = x - d[0], by = y - d[1];
            bool behind = Bridge(bx, by) || SetAt(bx, by) >= 0 && !Water(bx, by);
            if (Water(ax, ay) && behind) fish.Add([x * C + C / 2 + d[0] * 5, y * C + C / 2 + d[1] * 5, d[2]]);
        }
    }
int[] Spot(Point at, int face, int dy = 0) { var (cx, cy) = Center(at); return [cx, cy + dy, face]; }
bool Named(TileCell cell, params string[] words) => TileName(cell) is var n && words.Any(n.Contains);
var chairs = data.Map.Floor(things).Where(kv => Named(kv.Value, "chair", "의자")).Select(kv => Spot(kv.Key, 0, 3)).ToList();
// 침대: 누울 자리 + 침대 그림(세운 것 번호)과 이불이 시작하는 줄(그림 위에서, 빨간 이불색이 반 넘는 첫 줄 — 나무색은 초록이 파랑보다 훨씬 높아 빠짐)
// — 누우면 그 줄 아래를 병아리 위에 다시 그려 덮는다
var beds = data.Map.Floor(things).Where(kv => Named(kv.Value, "bed", "침대")).Select(kv =>
{
    int draw = sortedOwners.FindIndex(o => o.Floor == things && o.At == kv.Key);
    var image = draw >= 0 && sortedDraws[draw][0] >= 0 ? atlas[sortedDraws[draw][0]] : null;
    int blanket = image is null ? -1 : Enumerable.Range(0, image.Height).FirstOrDefault(y =>
        Enumerable.Range(0, image.Width).Count(x => image[x, y] is var p && p.A != 0 && p.R > p.G + 80 && Math.Abs(p.G - p.B) < 30) * 2 > image.Width, -1);
    return Spot(kv.Key, 0, 1).Concat(new[] { draw, blanket }).ToArray();
}).ToList();
var chests = data.Map.Floor(things).Where(kv => Named(kv.Value, "chest", "상자", "crate")).Select(kv => Spot(kv.Key, 2)).ToList();
var flowers = data.Map.Floor(decor).Concat(data.Map.Floor(things))
    .Where(kv => TileName(kv.Value) is var n && (n.Contains("flower") || n.Contains("꽃") || n.Contains("sunflower")))
    .Select(kv => { var (cx, cy) = Center(kv.Key); return new[] { cx, cy }; }).ToList();

// 밭 묶음: 4방향으로 이어진 밭 칸
var plots = new List<object>();
var seen = new HashSet<Point>();
foreach (var start in plotCells.OrderBy(p => p.Y).ThenBy(p => p.X))
{
    if (!seen.Add(start)) continue;
    var group = new List<Point> { start };
    for (int i = 0; i < group.Count; i++)
        foreach (var d in dirs)
        {
            var n = new Point(group[i].X + d[0], group[i].Y + d[1]);
            if (plotCells.Contains(n) && seen.Add(n)) group.Add(n);
        }
    group.Sort((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
    string? crop = group.Select(p => startCrops.TryGetValue(p, out var c) ? c : null).FirstOrDefault(c => c is not null);
    plots.Add(new { cells = group.Select(p => new[] { p.X * C, p.Y * C }).ToArray(), crop, planted = group.Select(startCrops.ContainsKey).ToArray() });
}

// 문: 닫힘 → 열림 장(문 그림 크기가 같을 때만)
object? door = null;
if (doorCell.Count > 0)
{
    int index = sortedOwners.FindIndex(o => o.Floor == walls && o.At == doorCell[0]);
    var doc = LoadObject("door");
    var frames = Enumerable.Range(0, doc.Frames.Count).Select(f => doc.Flatten(f)).ToList();
    var drawn = index >= 0 ? atlas[sortedDraws[index][0] < 0 ? anims[-sortedDraws[index][0] - 1][0] : sortedDraws[index][0]] : null;
    door = new { draw = index, x = doorCell[0].X * C, y = doorCell[0].Y * C,
        frames = drawn is not null && frames[0].Size == drawn.Size ? frames.Select(Add).ToArray() : Array.Empty<int>() };
}

// ───── 움직이는 것들의 그림 ─────
var chickSheet = LoadObject("chick").Flatten(0);
if (chickSheet.Width != 96 || chickSheet.Height != 56) throw new InvalidDataException("chick: expected four directions of six 16×14 sprites.");
int chicks = Add(chickSheet), can = Add(LoadObject("watering-can").Flatten(0));
var wheat = ts.Tiles.Where(t => t.Name.StartsWith("밀 ")).OrderBy(t => t.Name).Select(t => Add(t.Image)).ToArray();
var cropArt = new Dictionary<string, int[]>();
foreach (var name in new[] { "carrot", "cabbage", "tomato", "pumpkin", "sunflower" })
{
    var doc = LoadObject(name);
    cropArt[name] = Enumerable.Range(0, doc.Frames.Count).Select(f => Add(doc.Flatten(f))).ToArray();
}
cropArt["wheat"] = wheat.Length > 0 ? wheat : [Add(LoadObject("wheat").Flatten(0))];
int[] stages = [Add(Seeds()), Add(Sprout(false)), Add(Sprout(true))];
int[] fishArt = [Add(Fish(0x5f9bd4, 0x2f5f99)), Add(Fish(0xf0a040, 0xb86a20)), Add(Fish(0xd8dee6, 0x8a96a3))];

var (sheet, rects) = Pack(atlas);
PngIO.Save(sheet, Path.Combine(output, "world.png"));
var walk = Enumerable.Range(0, gh).Select(y => string.Concat(Enumerable.Range(0, gw).Select(x => blocked[x, y] ? '1' : '0'))).ToArray();
var world = new
{
    version = 2, cell = C, grid = G, width = map.Width, height = map.Height, step, samples,
    size = new[] { sheet.Width, sheet.Height }, sprites = rects, anims,
    ground = groundDraws, sorted = sortedDraws, overhead = overheadDraws, walk,
    spawn = new[] { spawn.X, spawn.Y }, door, fish, chairs, beds, chests, flowers, plots,
    art = new { chicks, can, crops = cropArt, stages, fish = fishArt },
};
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
File.WriteAllText(Path.Combine(output, "world.json"), JsonSerializer.Serialize(world, json) + "\n");
foreach (var old in new[] { "tiles.png", "tilemap.json", "objects.png", "scene.json" })
    File.Delete(Path.Combine(output, old));
Console.WriteLine($"{map.Width}×{map.Height}: {groundDraws.Count} ground, {sortedDraws.Count} sorted, {overheadDraws.Count} overhead draws, " +
    $"{atlas.Count} sprites ({sheet.Width}×{sheet.Height}), {anims.Count} animations ({samples}×{step} ms), {plots.Count} plots, " +
    $"{fish.Count} fishing spots, {chairs.Count} chairs, {beds.Count} beds, {chests.Count} chests, {flowers.Count} flowers.");

SpriteProject LoadObject(string name) => ProjectIO.Load(Path.Combine(folder, "objects", name + ".chickxel"));

static long Gcd(long a, long b) => b == 0 ? a : Gcd(b, a % b);
static long Lcm(long a, long b) => a / Gcd(a, b) * b;

static Color32 Hex(int rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

// 막 심은 씨앗(흙 위 점 셋)
static PixelImage Seeds()
{
    var img = new PixelImage(7, 3);
    var dark = Hex(0x3a2112);
    img[1, 1] = dark; img[3, 2] = dark; img[5, 1] = dark;
    return img;
}

// 새싹: 작으면 잎 둘, 크면 줄기가 길고 잎 넷(왼쪽 위 빛)
static PixelImage Sprout(bool big)
{
    int h = big ? 9 : 5;
    var img = new PixelImage(7, h);
    Color32 stem = Hex(0x467727), leaf = Hex(0x79ab3e), dark = Hex(0x335a1d);
    for (int y = 2; y < h; y++) img[3, y] = stem;
    void Leaf(int x, int y, bool left) { img[x, y] = leaf; img[left ? x - 1 : x + 1, y - 1] = leaf; img[x, y + 1] = dark; }
    Leaf(2, 1, true); Leaf(4, 1, false);
    if (big) { Leaf(2, 4, true); Leaf(4, 5, false); }
    return img;
}

// 물고기(9×5): 몸, 배 밝은 줄, 꼬리, 눈
static PixelImage Fish(int body, int dark)
{
    var img = new PixelImage(9, 5);
    Color32 b = Hex(body), d = Hex(dark), eye = Hex(0x15151a), belly = Hex(0xf2f2ea);
    for (int x = 1; x <= 6; x++) for (int y = 1; y <= 3; y++) img[x, y] = b;
    for (int x = 2; x <= 5; x++) { img[x, 0] = d; img[x, 4] = d; img[x, 3] = belly; }
    img[0, 2] = d; img[7, 1] = d; img[7, 3] = d; img[8, 0] = d; img[8, 4] = d; img[7, 2] = b;
    img[2, 2] = eye;
    return img;
}

static (PixelImage Image, int[][] Rects) Pack(List<PixelImage> sprites)
{
    int width = Math.Max(512, sprites.Max(s => s.Width));
    var rects = new int[sprites.Count][];
    int x = 0, y = 0, rowHeight = 0;
    foreach (int i in Enumerable.Range(0, sprites.Count).OrderByDescending(i => sprites[i].Height))
    {
        var image = sprites[i];
        if (x + image.Width > width) { x = 0; y += rowHeight + 1; rowHeight = 0; }
        rects[i] = [x, y, image.Width, image.Height];
        x += image.Width + 1;
        rowHeight = Math.Max(rowHeight, image.Height);
    }
    var result = new PixelImage(width, y + rowHeight);
    for (int i = 0; i < sprites.Count; i++)
        result.Blit(sprites[i], sprites[i].Bounds, rects[i][0], rects[i][1]);
    return (result, rects);
}
