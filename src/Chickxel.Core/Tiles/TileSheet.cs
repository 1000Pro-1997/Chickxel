using System.Drawing;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tiles;

/// <summary>
/// 타일 시트의 칸 둘레 여백: 칸마다 사방 <see cref="Padding"/>px(시트 바깥 여백 = <see cref="Padding"/>, 칸 사이 = 2 × <see cref="Padding"/>)을 두고,
/// <see cref="Extrude"/>면 그 여백을 칸 가장자리 픽셀로 채운다(엔진이 확대·이동할 때 옆 칸 색이 번지지 않게).
/// </summary>
public sealed record TileSheetOptions
{
    public const int MaxPadding = 8;

    private readonly int _padding;

    public int Padding { get => _padding; init => _padding = Math.Clamp(value, 0, MaxPadding); }

    public bool Extrude { get; init; }
}

/// <summary>
/// 시트에 든 타일 하나: 첫 그림의 칸 번호 <paramref name="Index"/>(움직이는 타일의 그림들은 같은 줄에 이어진 칸),
/// 칸 자리 <paramref name="Slot"/>(차지 칸 왼쪽 위 기준 px — 그림은 그 안의 <see cref="TileDef.DrawOffset"/> 자리).
/// </summary>
public sealed record TileSheetTile(TileDef Def, int Index, Rectangle Slot);

/// <summary>
/// 타일 시트 한 장: 칸 크기와 차지 칸 기준 자리가 같은 타일들을 같은 크기 칸의 격자로 담은 그림.
/// 칸 번호 = 줄 × <see cref="Columns"/> + 열(Tiled의 타일 Id, Godot의 아틀라스 좌표). 타일은 Id 차례로 놓여 타일을 더해도 앞 타일의 자리는 그대로다.
/// </summary>
public sealed class TileSheet
{
    internal TileSheet(Tileset tileset, string suffix, Size slotSize, Point offset, int columns, int rows, int padding, PixelImage image, IReadOnlyList<TileSheetTile> tiles)
    {
        Tileset = tileset;
        Suffix = suffix;
        SlotSize = slotSize;
        Offset = offset;
        Columns = columns;
        Rows = rows;
        Padding = padding;
        Image = image;
        Tiles = tiles;
    }

    public Tileset Tileset { get; }

    /// <summary>파일 이름 뒤에 붙는 것: 칸이 타일셋 칸 크기 그대로면 빈 글, 아니면 <c>_{가로}x{세로}</c>(+ 자리가 다르면 <c>_{x}_{y}</c>).</summary>
    public string Suffix { get; }

    public Size SlotSize { get; }

    /// <summary>칸 왼쪽 아래가 차지 칸 왼쪽 아래에서 떨어진 거리(px, 아래가 +y) — Tiled 타일셋의 <c>tileoffset</c>.</summary>
    public Point Offset { get; }

    public int Columns { get; }

    public int Rows { get; }

    /// <summary>칸 둘레 여백(px).</summary>
    public int Padding { get; }

    /// <summary>시트 바깥 여백(px).</summary>
    public int Margin => Padding;

    /// <summary>칸 사이 간격(px).</summary>
    public int Spacing => Padding * 2;

    public PixelImage Image { get; }

    /// <summary>담은 타일(Id 차례).</summary>
    public IReadOnlyList<TileSheetTile> Tiles { get; }

    /// <summary>칸 번호 → (열, 줄).</summary>
    public Point SlotCell(int index) => new(index % Columns, index / Columns);

    /// <summary>칸 번호 → 시트 안 사각형(왼쪽 위 원점 px).</summary>
    public Rectangle SlotRect(int index)
    {
        var c = SlotCell(index);
        return new Rectangle(Margin + c.X * (SlotSize.Width + Spacing), Margin + c.Y * (SlotSize.Height + Spacing), SlotSize.Width, SlotSize.Height);
    }
}

/// <summary>
/// 타일셋 하나의 시트들(<see cref="Build"/>): 타일과 움직이는 타일의 모든 그림을 담는다. 같은 타일셋·같은 설정이면 늘 같은 배치와 같은 그림이 나온다.
/// <para>
/// 칸: 그림이 차지 칸 안에 들면 차지 칸 크기, 밖으로 나오면 그림 크기(엔진이 칸 가운데를 정수 픽셀에 놓도록 타일셋 칸과 홀짝을 맞춤).
/// 칸 크기와 차지 칸 기준 자리가 같은 타일끼리 한 장에 모은다 — 대부분의 타일은 타일셋 칸 크기 한 장에 들고, 위로 솟은 나무 같은 큰 그림만 따로 장이 생긴다.
/// </para>
/// </summary>
public sealed class TileSheetSet
{
    /// <summary>한 줄의 칸 수(움직이는 타일의 그림이 더 많으면 그만큼, 시트가 너무 길어지면 두 배씩).</summary>
    public const int BaseColumns = 16;

    private const int LongSide = 8192;

    private readonly Dictionary<int, (TileSheet Sheet, TileSheetTile Tile)> _byId = new();

    private TileSheetSet(Tileset tileset, IReadOnlyList<TileSheet> sheets)
    {
        Tileset = tileset;
        Sheets = sheets;
        foreach (var sheet in sheets)
            foreach (var tile in sheet.Tiles)
                _byId[tile.Def.Id] = (sheet, tile);
    }

    public Tileset Tileset { get; }

    /// <summary>시트들(가장 작은 타일 Id 차례).</summary>
    public IReadOnlyList<TileSheet> Sheets { get; }

    /// <summary>타일이 든 시트와 자리(없는 타일이면 null).</summary>
    public (TileSheet Sheet, TileSheetTile Tile)? Find(int tileId) => _byId.TryGetValue(tileId, out var hit) ? hit : null;

    /// <summary>
    /// 타일의 시트 칸 자리(차지 칸 왼쪽 위 기준 px). 그림이 차지 칸 안이면 차지 칸, 아니면 그림 사각형이고,
    /// 칸과 타일셋 칸의 크기 차가 홀수면 오른쪽·위로 1px 넓힌다.
    /// </summary>
    public static Rectangle SlotOf(Tileset tileset, TileDef def)
    {
        var box = new Rectangle(0, 0, def.Width * tileset.CellWidth, def.Height * tileset.CellHeight);
        var image = new Rectangle(def.DrawOffset, def.Image.Size);
        var slot = box.Contains(image) ? box : image;
        if (((slot.Width - tileset.CellWidth) & 1) != 0) slot.Width++;
        if (((slot.Height - tileset.CellHeight) & 1) != 0)
        {
            slot.Y--;
            slot.Height++;
        }
        return slot;
    }

    /// <summary>타일셋의 시트들을 만든다. 시트 한 장이 그림 크기 한도(<see cref="PixelImage.MaxSize"/>)를 넘으면 <see cref="InvalidOperationException"/>.</summary>
    public static TileSheetSet Build(Tileset tileset, TileSheetOptions options)
    {
        int pad = options.Padding;
        var sheets = new List<TileSheet>();
        foreach (var group in Groups(tileset))
        {
            var (size, offset) = group.Key;
            var defs = group.OrderBy(t => t.Def.Id).ToList();
            int stepX = size.Width + pad * 2, stepY = size.Height + pad * 2;
            int columns = BaseColumns;
            while (columns < defs.Max(t => t.Def.FrameCount)) columns *= 2;
            List<TileSheetTile> tiles;
            int count;
            while (true)
            {
                (tiles, count) = Layout(defs, columns);
                int rows = (count + columns - 1) / columns;
                if ((long)rows * stepY <= LongSide || (long)columns * 2 * stepX > LongSide) break;
                columns *= 2;
            }
            int usedRows = Math.Max(1, (count + columns - 1) / columns);
            if (usedRows == 1) columns = Math.Max(1, count);
            long width = (long)columns * stepX, height = (long)usedRows * stepY;
            if (width > PixelImage.MaxSize || height > PixelImage.MaxSize)
                throw new InvalidOperationException(DomainStrings.FormatTileExport_SheetTooLarge(name: tileset.Name, max: PixelImage.MaxSize));
            var image = new PixelImage((int)width, (int)height);
            var sheet = new TileSheet(tileset, SuffixOf(tileset, size, offset), size, offset, columns, usedRows, pad, image, tiles);
            foreach (var tile in tiles)
                for (int f = 0; f < tile.Def.FrameCount; f++)
                {
                    var rect = sheet.SlotRect(tile.Index + f);
                    image.Blit(tile.Def.FrameImage(f), rect.X + tile.Def.DrawOffset.X - tile.Slot.X, rect.Y + tile.Def.DrawOffset.Y - tile.Slot.Y);
                    if (options.Extrude && pad > 0) Extrude(image, rect, pad);
                }
            sheets.Add(sheet);
        }
        return new TileSheetSet(tileset, sheets);
    }

    /// <summary>시트로 나눈 타일들(가장 작은 타일 Id 차례): 칸 크기와 차지 칸 기준 자리(<see cref="TileSheet.Offset"/>)가 같은 타일끼리.</summary>
    private static IEnumerable<IGrouping<(Size Size, Point Offset), (TileDef Def, Rectangle Slot)>> Groups(Tileset tileset)
        => tileset.Tiles
            .GroupBy(t => t.Id).Select(g => g.First())
            .Select(t => (Def: t, Slot: SlotOf(tileset, t)))
            .GroupBy(t => (t.Slot.Size, Offset: new Point(t.Slot.Left, t.Slot.Bottom - t.Def.Height * tileset.CellHeight)))
            .OrderBy(g => g.Min(t => t.Def.Id));

    /// <summary>만들 시트들의 파일 이름 끝(<see cref="TileSheet.Suffix"/>, <see cref="Build"/>의 시트 차례) — 그림을 만들지 않고 결과 파일 이름만 셀 때.</summary>
    public static IReadOnlyList<string> Suffixes(Tileset tileset) => Groups(tileset).Select(g => SuffixOf(tileset, g.Key.Size, g.Key.Offset)).ToList();

    /// <summary>타일을 Id 차례로 칸에 놓는다: 움직이는 타일의 그림들은 한 줄에 이어 놓고, 줄에 남은 칸이 모자라면 다음 줄에서 시작한다.</summary>
    private static (List<TileSheetTile> Tiles, int Count) Layout(List<(TileDef Def, Rectangle Slot)> defs, int columns)
    {
        var tiles = new List<TileSheetTile>(defs.Count);
        int index = 0;
        foreach (var (def, slot) in defs)
        {
            int col = index % columns;
            if (col + def.FrameCount > columns) index += columns - col;
            tiles.Add(new TileSheetTile(def, index, slot));
            index += def.FrameCount;
        }
        return (tiles, index);
    }

    private static string SuffixOf(Tileset tileset, Size size, Point offset)
    {
        if (size == tileset.CellSize && offset.IsEmpty) return "";
        var suffix = FormattableString.Invariant($"_{size.Width}x{size.Height}");
        return offset.IsEmpty ? suffix : suffix + FormattableString.Invariant($"_{offset.X}_{offset.Y}");
    }

    /// <summary>칸 가장자리 픽셀을 둘레 여백으로 늘인다(모서리는 꼭짓점 픽셀).</summary>
    private static void Extrude(PixelImage image, Rectangle rect, int pad)
    {
        for (int y = rect.Top - pad; y < rect.Bottom + pad; y++)
        {
            int sy = Math.Clamp(y, rect.Top, rect.Bottom - 1);
            for (int x = rect.Left - pad; x < rect.Right + pad; x++)
            {
                if (rect.Contains(x, y)) continue;
                image[x, y] = image[Math.Clamp(x, rect.Left, rect.Right - 1), sy];
            }
        }
    }
}
