using System.Drawing;

namespace Chickxel.Core.Tiles;

// 내보내기(Tiled·Godot·Unity)용: 층 하나에서 실제로 그리는 칸을 그리는 차례대로 돌려준다.
public static partial class TileMapRenderer
{
    /// <summary>
    /// 층 <paramref name="floor"/>에서 그리는 칸을 그리는 차례대로(타일셋에 없는 타일은 뺌). 모서리 격자 세트로 찍은 칸은 화면과 같이 모서리 그림 칸으로 바뀌어 나온다
    /// (<c>At</c> = 모서리 남동쪽 칸). <paramref name="kind"/>가 있으면 그 그리기 묶음만(위치로 그리는 타일셋).
    /// 차례는 <see cref="DrawOrder"/>와 같은 기준이고, 기준이 모두 같은 칸은 위치 차례로 둔다(다시 내보내도 같은 결과).
    /// </summary>
    public static List<(Point At, TileCell Cell)> DrawnCells(Tileset tileset, TileMap map, int floor, bool free, TileDrawClass? kind = null)
    {
        bool byPosition = tileset.SortMode == TileSortMode.ByPosition;
        // 맵의 칸 차례(사전 차례)는 실행마다 달라질 수 있으므로 위치로 먼저 줄 세운다(같은 자리의 모서리 그림들은 나온 차례 그대로).
        var drawn = Drawn(tileset, map, floor, free).Select((d, i) => (d.At, d.Cell, Seq: i)).ToList();
        var list = new List<(int A, int B, int C, int D, int Seq, Point At, TileCell Cell)>(drawn.Count);
        foreach (var d in drawn.OrderBy(d => d.At.Y).ThenBy(d => d.At.X).ThenBy(d => d.Seq))
        {
            if (tileset.Find(d.Cell.Tile) is null) continue;
            var draw = tileset.DrawClassOf(d.Cell);
            if (byPosition && kind is { } only && draw != only) continue;
            int rank = tileset.FloorRankOf(d.Cell);
            int row = free ? d.At.Y : d.At.Y * tileset.CellHeight, x = free ? d.At.X : d.At.X * tileset.CellWidth;
            int seq = list.Count;
            if (!byPosition)
                list.Add((rank, row + tileset.Footprint(d.Cell).Height * tileset.CellHeight, x, 0, seq, d.At, d.Cell));
            else
            {
                int line = tileset.SortLineAt(d.At, d.Cell, free);
                list.Add(draw == TileDrawClass.Sorted ? (line, rank, row, x, seq, d.At, d.Cell) : (rank, line, -row, x, seq, d.At, d.Cell));
            }
        }
        list.Sort((a, b) => a.A != b.A ? a.A.CompareTo(b.A)
            : a.B != b.B ? a.B.CompareTo(b.B)
            : a.C != b.C ? a.C.CompareTo(b.C)
            : a.D != b.D ? a.D.CompareTo(b.D)
            : a.Seq.CompareTo(b.Seq));
        return list.ConvertAll(e => (e.At, e.Cell));
    }
}
