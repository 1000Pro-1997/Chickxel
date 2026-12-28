using System.Drawing;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

namespace Chickxel.Core.IO;

/// <summary>내보낼 칸 하나: 기준 위치(일반 층은 칸, 자유 층은 픽셀)와 칸(타일 Id는 레이어의 합친 타일셋 기준).</summary>
public readonly record struct TileExportCell(Point At, TileCell Cell);

/// <summary>
/// 내보낼 층 하나(엔진의 레이어 하나 이상이 됨): 이름, 층 Id, 그리기 묶음(위치로 그리는 타일셋만 — 층 차례 타일셋은 null), 자유 층인지, 보이는지,
/// 그리는 차례대로의 칸. 세운 것 묶음(<see cref="YSort"/>)은 엔진에서 기준선 차례로 그려야 하는 층이다.
/// </summary>
public sealed record TileExportPart(string Name, int Floor, TileDrawClass? Class, bool Free, bool Visible, IReadOnlyList<TileExportCell> Cells)
{
    public bool YSort => Class == TileDrawClass.Sorted;
}

/// <summary>
/// 내보낼 타일맵 레이어 하나: 합친 타일셋(<see cref="Tileset"/>)과 그 원본 타일셋들(<see cref="Sources"/>, 자리 차례), 격자 원점(캔버스 px), 층들(아래 → 위, 그릴 칸이 있는 것만).
/// </summary>
public sealed class TileExportLayer
{
    internal TileExportLayer(string name, bool visible, byte opacity, Tileset tileset, IReadOnlyList<Tileset> sources, Point origin, IReadOnlyList<TileExportPart> parts)
    {
        Name = name;
        Visible = visible;
        Opacity = opacity;
        Tileset = tileset;
        Sources = sources;
        Origin = origin;
        Parts = parts;
    }

    public string Name { get; }
    public bool Visible { get; }
    public byte Opacity { get; }
    public Tileset Tileset { get; }
    public IReadOnlyList<Tileset> Sources { get; }
    public Point Origin { get; }
    public IReadOnlyList<TileExportPart> Parts { get; }

    /// <summary>합친 타일셋의 타일 Id → 원본 타일셋과 그 안의 Id(없는 자리면 null).</summary>
    public (Tileset Source, int Id)? SourceOf(int tile)
    {
        int slot = TileSources.Slot(tile);
        return tile >= 0 && slot < Sources.Count ? (Sources[slot], TileSources.Local(tile)) : null;
    }
}

/// <summary>
/// 엔진·Tiled로 내보낼 타일맵 내용: 문서의 타일맵 레이어들(아래 → 위)과 그 레이어들이 쓰는 타일셋(처음 쓰인 차례).
/// 맵은 자동 타일 규칙이 이미 적용된 결과 칸이고, 모서리 격자 세트로 찍은 칸은 화면에 그려지는 모서리 그림 칸으로 나간다.
/// </summary>
public sealed class TileExportScene
{
    private TileExportScene(Size canvas, IReadOnlyList<TileExportLayer> layers, IReadOnlyList<Tileset> tilesets)
    {
        Canvas = canvas;
        Layers = layers;
        Tilesets = tilesets;
    }

    public Size Canvas { get; }
    public IReadOnlyList<TileExportLayer> Layers { get; }
    public IReadOnlyList<Tileset> Tilesets { get; }

    /// <summary>문서에 타일셋이 있는 타일맵 레이어가 있는지(내보낼 것이 있는지).</summary>
    public static bool Has(SpriteProject project) => project.Layers.Any(l => l.IsTilemap && project.TilesetOf(l) is not null);

    /// <summary>타일셋만 내보낼 때: 레이어 없이 타일셋 하나.</summary>
    public static TileExportScene ForTileset(Tileset tileset) => new(Size.Empty, [], [tileset]);

    /// <param name="cells">false면 칸을 모으지 않는다(레이어·타일셋 목록만 — 결과 파일 이름을 정할 때).</param>
    public static TileExportScene Build(SpriteProject project, bool cells = true)
    {
        var layers = new List<TileExportLayer>();
        var tilesets = new List<Tileset>();
        foreach (var layer in project.DrawOrder())
        {
            if (!layer.IsTilemap || layer.Tiles is not { } data || project.TilesetOf(layer) is not { } tileset) continue;
            var sources = project.TilesetSources(layer);
            foreach (var s in sources)
                if (s.CellSize == tileset.CellSize && !tilesets.Contains(s)) tilesets.Add(s);
            layers.Add(new TileExportLayer(layer.Name, project.IsLayerVisible(layer), layer.Opacity, tileset, sources, data.Origin, cells ? Parts(tileset, data) : []));
        }
        return new TileExportScene(project.Size, layers, tilesets);
    }

    /// <summary>
    /// 레이어의 층들(아래 → 위): 층 차례 타일셋은 층마다 하나, 위치로 그리는 타일셋은 바닥 묶음을 층마다 → 세운 것 묶음을 층마다 → 머리 위 묶음을 층마다
    /// (레이어로 변환과 같은 이름). 그릴 칸이 없는 층은 뺀다.
    /// </summary>
    private static List<TileExportPart> Parts(Tileset tileset, TilemapData data)
    {
        var parts = new List<TileExportPart>();
        void Add(TileFloor floor, string name, TileDrawClass? kind)
        {
            bool free = data.IsFreeFloor(floor.Id);
            var cells = TileMapRenderer.DrawnCells(tileset, data.Map, floor.Id, free, kind);
            if (cells.Count > 0) parts.Add(new TileExportPart(name, floor.Id, kind, free, data.ShowsFloor(floor.Id), cells.ConvertAll(c => new TileExportCell(c.At, c.Cell))));
        }
        if (tileset.SortMode != TileSortMode.ByPosition)
        {
            foreach (var floor in tileset.Floors) Add(floor, floor.Name, null);
            return parts;
        }
        foreach (var floor in tileset.Floors) Add(floor, floor.Name, TileDrawClass.Ground);
        foreach (var floor in tileset.Floors) Add(floor, DomainStrings.FormatTile_PartFloorSorted(floor: floor.Name), TileDrawClass.Sorted);
        foreach (var floor in tileset.Floors) Add(floor, DomainStrings.FormatTile_PartFloorOverhead(floor: floor.Name), TileDrawClass.Overhead);
        return parts;
    }
}

/// <summary>
/// 격자 층의 칸 하나를 엔진 레이어에 놓은 것: 엔진의 칸 좌표(<see cref="Anchor"/>), 그림이 놓이는 자리(<see cref="ImageRect"/>, 격자 원점 기준 px),
/// 엔진이 한 레이어 안에서 그리는 차례 열쇠(<see cref="OrderA"/> → <see cref="OrderB"/> → <see cref="OrderC"/>, 작은 것 먼저 — 같은 <see cref="Batch"/> 안에서만).
/// </summary>
internal sealed class TilePlaced<T>
{
    public required TileExportCell Cell { get; init; }
    public required TileDef Def { get; init; }
    public required Point Anchor { get; init; }
    public required Rectangle ImageRect { get; init; }
    public long OrderA { get; init; }
    public long OrderB { get; init; }
    public long OrderC { get; init; }
    /// <summary>엔진이 차례를 지켜 주는 묶음(Unity: 같은 텍스처의 타일끼리만 — 텍스처가 다른 타일은 한 Tilemap 안에서 앞뒤가 정해지지 않는다). 기본은 모두 한 묶음.</summary>
    public string Batch { get; init; } = "";
    public required T Data { get; init; }
    internal int Layer;

    public bool DrawsBefore(TilePlaced<T> other)
        => Batch == other.Batch && (OrderA != other.OrderA ? OrderA < other.OrderA : OrderB != other.OrderB ? OrderB < other.OrderB : OrderC < other.OrderC);
}

/// <summary>타일 내보내기의 공통 계산: 뒤집기·회전한 칸 자리, 뒤집기 비트, 엔진 레이어 나누기.</summary>
internal static class TileExportMath
{
    /// <summary>나눈 레이어 수 한도(넘으면 마지막 레이어에 넣음 — 그 칸들은 겹친 곳의 앞뒤가 달라질 수 있다).</summary>
    public const int MaxSplit = 32;

    /// <summary>차지 칸의 크기(px, 돌리기 전).</summary>
    public static Size Box(Tileset tileset, TileDef def) => new(def.Width * tileset.CellWidth, def.Height * tileset.CellHeight);

    /// <summary>뒤집고 돌린 시트 칸의 자리(뒤집고 돌린 차지 칸 왼쪽 위 기준 px).</summary>
    public static Rectangle SlotAfter(Tileset tileset, TileDef def, Rectangle slot, TileTransform t) => t.ApplyToRect(slot, Box(tileset, def)).Rect;

    /// <summary>칸의 기준 위치(격자 원점 기준 px).</summary>
    public static Point PixelAt(Tileset tileset, Point at, bool free) => free ? at : new Point(at.X * tileset.CellWidth, at.Y * tileset.CellHeight);

    /// <summary>
    /// 전치(왼쪽 위–오른쪽 아래 대각선으로 뒤집기) → 좌우 → 상하 차례로 입히는 엔진(Tiled의 뒤집기 비트, Godot의 alternative 비트)의 값:
    /// 시계 방향 90° = 전치 + 좌우.
    /// </summary>
    public static (bool FlipH, bool FlipV, bool Transpose) Flags(TileTransform t)
    {
        bool r = (t & TileTransform.Rotate90) != 0;
        return (((t & TileTransform.FlipX) != 0) ^ r, (t & TileTransform.FlipY) != 0, r);
    }

    /// <summary>
    /// 그리는 차례대로의 칸들을 엔진 레이어들로 나눈다. 엔진은 한 레이어 안에서 정해진 차례(<see cref="TilePlaced{T}.DrawsBefore"/>)로만 그리므로,
    /// 같은 엔진 칸에 둘이 놓이거나(모서리 격자 그림) 그림이 겹치는 두 칸의 차례가 엔진 차례와 반대면(또는 엔진이 둘의 차례를 정해 주지 않으면) 뒤에 그릴 칸을 다음 레이어로 보낸다.
    /// 겹치지 않거나 차례가 같으면 모두 첫 레이어에 남는다. 돌려주는 레이어 안의 칸은 받은 차례 그대로.
    /// </summary>
    public static List<List<TilePlaced<T>>> Split<T>(Tileset tileset, IReadOnlyList<TilePlaced<T>> cells)
    {
        var layers = new List<List<TilePlaced<T>>>();
        var taken = new List<HashSet<Point>>();
        var buckets = new Dictionary<Point, List<TilePlaced<T>>>();
        var masks = new Dictionary<(int, TileTransform), bool[]>();
        int cw = tileset.CellWidth, ch = tileset.CellHeight;
        foreach (var cell in cells)
        {
            var r = cell.ImageRect;
            int x0 = FloorDiv(r.Left, cw), x1 = FloorDiv(r.Right - 1, cw), y0 = FloorDiv(r.Top, ch), y1 = FloorDiv(r.Bottom - 1, ch);
            int layer = 0;
            for (int by = y0; by <= y1; by++)
                for (int bx = x0; bx <= x1; bx++)
                {
                    if (!buckets.TryGetValue(new Point(bx, by), out var near)) continue;
                    foreach (var other in near)
                    {
                        int need = other.Layer + (other.DrawsBefore(cell) ? 0 : 1);
                        if (need > layer && Overlap(tileset, masks, other, cell)) layer = need;
                    }
                }
            while (layer < taken.Count && layer < MaxSplit - 1 && taken[layer].Contains(cell.Anchor)) layer++;
            layer = Math.Min(layer, MaxSplit - 1);
            while (layers.Count <= layer)
            {
                layers.Add([]);
                taken.Add([]);
            }
            cell.Layer = layer;
            layers[layer].Add(cell);
            taken[layer].Add(cell.Anchor);
            for (int by = y0; by <= y1; by++)
                for (int bx = x0; bx <= x1; bx++)
                {
                    if (!buckets.TryGetValue(new Point(bx, by), out var list)) buckets[new Point(bx, by)] = list = [];
                    list.Add(cell);
                }
        }
        return layers;
    }

    /// <summary>두 칸의 그림이 투명하지 않은 픽셀끼리 겹치는지(움직이는 타일은 어느 그림에서든).</summary>
    private static bool Overlap<T>(Tileset tileset, Dictionary<(int, TileTransform), bool[]> masks, TilePlaced<T> a, TilePlaced<T> b)
    {
        var both = Rectangle.Intersect(a.ImageRect, b.ImageRect);
        if (both.Width < 1 || both.Height < 1) return false;
        var ma = Mask(tileset, masks, a);
        var mb = Mask(tileset, masks, b);
        for (int y = both.Top; y < both.Bottom; y++)
            for (int x = both.Left; x < both.Right; x++)
                if (ma[(y - a.ImageRect.Y) * a.ImageRect.Width + x - a.ImageRect.X] && mb[(y - b.ImageRect.Y) * b.ImageRect.Width + x - b.ImageRect.X])
                    return true;
        return false;
    }

    private static bool[] Mask<T>(Tileset tileset, Dictionary<(int, TileTransform), bool[]> masks, TilePlaced<T> p)
    {
        var key = (p.Def.Id, p.Cell.Cell.Transform);
        if (masks.TryGetValue(key, out var mask)) return mask;
        mask = new bool[p.ImageRect.Width * p.ImageRect.Height];
        for (int f = 0; f < p.Def.FrameCount; f++)
        {
            var px = tileset.TransformedImage(p.Def, p.Cell.Cell.Transform, f).Pixels;
            for (int i = 0; i < mask.Length && i < px.Length; i++)
                if (px[i].A != 0) mask[i] = true;
        }
        return masks[key] = mask;
    }

    /// <summary>
    /// y 정렬이 없는 형식(Tiled·Unity)용: 위치로 그리는 타일셋의 세운 것 묶음은 층과 상관없이 기준선 차례로 섞여 그려지므로, 격자 층의 세운 것 묶음들을
    /// (보이는 것끼리, 숨긴 것끼리) Chickxel이 그리는 차례 하나로 합친다(기준선 → 층 → 층 안 차례 → 줄 → 왼쪽). 합친 층의 이름은 "세운 것"이고 첫 묶음 자리에 온다.
    /// 자유 층과 그 밖의 묶음은 그대로.
    /// </summary>
    public static IReadOnlyList<TileExportPart> MergeSorted(TileExportLayer layer)
    {
        var ts = layer.Tileset;
        var result = new List<TileExportPart>();
        var done = new HashSet<TileExportPart>();
        foreach (var part in layer.Parts)
        {
            if (done.Contains(part)) continue;
            var group = part.YSort && !part.Free ? layer.Parts.Where(p => p.YSort && !p.Free && p.Visible == part.Visible).ToList() : [part];
            if (group.Count < 2)
            {
                result.Add(part);
                continue;
            }
            foreach (var p in group) done.Add(p);
            var cells = group.SelectMany(p => p.Cells.Select((c, i) => (Cell: c, Order: ts.FloorOrder(p.Floor), Seq: i)))
                .OrderBy(e => ts.SortLineAt(e.Cell.At, e.Cell.Cell)).ThenBy(e => e.Order).ThenBy(e => e.Seq)
                .Select(e => e.Cell).ToList();
            result.Add(new TileExportPart(DomainStrings.Tile_PartSorted, part.Floor, TileDrawClass.Sorted, false, part.Visible, cells));
        }
        return result;
    }

    public static int FloorDiv(int a, int b) => (int)Math.Floor((double)a / b);

    /// <summary>나눈 레이어의 이름: 첫 레이어는 그대로, 다음부터 <c>{이름} 2</c>, <c>{이름} 3</c> ….</summary>
    public static string SplitName(string name, int index) => index == 0 ? name : FormattableString.Invariant($"{name} {index + 1}");
}
