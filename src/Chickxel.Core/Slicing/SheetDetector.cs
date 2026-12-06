using System.Drawing;
using Chickxel.Core.Model;

namespace Chickxel.Core.Slicing;

/// <summary>
/// 시트를 어떻게 나눌지 짐작한 결과: 격자면 그 격자(<see cref="Grid"/>)와 열·행 수, 격자를 못 찾고 그림이 여럿이면 자동(덩어리마다 — <see cref="Grid"/> = null).
/// </summary>
public sealed record SheetGuess(GridSettings? Grid, int Columns, int Rows)
{
    /// <summary>격자가 아니라 덩어리마다 자르는 게 맞는 시트인지.</summary>
    public bool Auto => Grid is null;

    /// <summary>열·행 수만으로 나눈 것과 같은 격자인지(여백·간격 없이 칸 크기 = 그림 크기 ÷ 칸 수).</summary>
    public bool ByCount(int width, int height)
        => Grid is { OffsetX: 0, OffsetY: 0, PadX: 0, PadY: 0 } g && g.CellW == width / Columns && g.CellH == height / Rows;
}

/// <summary>
/// 칸 정보 없는 시트를 칸으로 나누는 짐작. 가로·세로 축마다 칸 수 n에 대해 칸 크기 = 축 길이 ÷ n(간격이 있으면 그만큼 뺌)으로 두고, 여백(처음 칸 앞)과
/// 칸 사이 간격을 0부터 조금씩 늘려 가며 잃는 그림(칸 경계가 가르는 칠한 픽셀 쌍 + 칸 밖에 남는 칠한 픽셀)이 가장 적은 배치를 찾는다 — 같으면 덜 조절한 쪽.
/// 두 축의 칸 수 조합 중 잃는 그림이 거의 없고(칠한 픽셀의 1% 이하), 그림 있는 칸 수가 덩어리 수에 가장 가까운(칸 하나에 그림 하나) 것을 고른다.
/// 그런 격자가 없으면 그림이 여럿일 때 자동(덩어리마다).
/// </summary>
public static class SheetDetector
{
    /// <summary>이보다 작은 칸은 짐작하지 않는다.</summary>
    private const int MinCell = 4;
    /// <summary>축마다 살펴볼 칸 수 상한.</summary>
    private const int MaxCount = 128;
    /// <summary>칸 사이 간격 상한(칸 크기의 ¼과 이것 중 작은 쪽).</summary>
    private const int MaxPad = 8;

    /// <summary>한 축의 배치: 칸 수, 칸 크기, 여백, 간격, 잃는 그림.</summary>
    private readonly record struct Layout(int Count, int Size, int Offset, int Pad, long Cost);

    public static SheetGuess? Guess(PixelImage image)
    {
        int w = image.Width, h = image.Height;
        var px = image.Pixels;
        // 축마다: 경계 i(i−1과 i 사이)를 가로지르는 칠한 픽셀 쌍 수, 줄마다 칠한 픽셀 수. 칸 안 칠한 픽셀 수를 바로 세는 2D 누적 합.
        var cutX = new long[w + 1];
        var cutY = new long[h + 1];
        var col = new long[w];
        var row = new long[h];
        var sum = new int[(w + 1) * (h + 1)];
        long total = 0;
        for (int y = 0; y < h; y++)
        {
            int line = 0;
            for (int x = 0; x < w; x++)
            {
                bool on = px[y * w + x].A > 0;
                if (on)
                {
                    col[x]++;
                    row[y]++;
                    total++;
                    line++;
                    if (x > 0 && px[y * w + x - 1].A > 0) cutX[x]++;
                    if (y > 0 && px[(y - 1) * w + x].A > 0) cutY[y]++;
                }
                sum[(y + 1) * (w + 1) + x + 1] = sum[y * (w + 1) + x + 1] + line;
            }
        }
        if (total == 0) return null;
        int Filled(int x, int y, int cw, int ch)
            => sum[(y + ch) * (w + 1) + x + cw] - sum[y * (w + 1) + x + cw] - sum[(y + ch) * (w + 1) + x] + sum[y * (w + 1) + x];

        int blobs = AutoSlicer.Slice(image, 2).Count;
        var xs = Layouts(cutX, col);
        var ys = Layouts(cutY, row);
        long tolerance = total / 100;
        (Layout X, Layout Y, int Cells, int Miss, long Cost, int Adjust)? best = null;
        foreach (var lx in xs)
            foreach (var ly in ys)
            {
                // 칸이 덩어리보다 훨씬 많은 격자는 볼 것도 없음(잘게 쪼갠 격자)
                if (lx.Count * ly.Count < 2 || lx.Count * ly.Count > blobs * 4 + 4) continue;
                long cost = lx.Cost + ly.Cost;
                if (cost > tolerance) continue;
                int cells = 0;
                for (int j = 0; j < ly.Count; j++)
                    for (int i = 0; i < lx.Count; i++)
                        if (Filled(lx.Offset + i * (lx.Size + lx.Pad), ly.Offset + j * (ly.Size + ly.Pad), lx.Size, ly.Size) > 0) cells++;
                if (cells < 2) continue;
                int miss = Math.Abs(cells - blobs);
                int adjust = lx.Offset + ly.Offset + lx.Pad + ly.Pad;
                if (best is not { } b || miss < b.Miss || (miss == b.Miss && (cost < b.Cost || (cost == b.Cost && adjust < b.Adjust))))
                    best = (lx, ly, cells, miss, cost, adjust);
            }
        if (best is { } pick)
        {
            var grid = new GridSettings
            {
                CellW = pick.X.Size, CellH = pick.Y.Size,
                OffsetX = pick.X.Offset, OffsetY = pick.Y.Offset,
                PadX = pick.X.Pad, PadY = pick.Y.Pad,
            };
            return new SheetGuess(grid, pick.X.Count, pick.Y.Count);
        }
        return blobs >= 2 ? new SheetGuess(null, 0, 0) : null;
    }

    /// <summary>한 축에서 칸 수마다 잃는 그림이 가장 적은 배치(같으면 여백·간격을 덜 쓴 것). 칸 수 1(축 전체 한 칸)도 넣는다.</summary>
    private static List<Layout> Layouts(long[] cut, long[] line)
    {
        int length = line.Length;
        var prefix = new long[length + 1];
        for (int i = 0; i < length; i++) prefix[i + 1] = prefix[i] + line[i];
        var result = new List<Layout> { new(1, length, 0, 0, 0) };
        for (int n = 2; n <= Math.Min(MaxCount, length / MinCell); n++)
        {
            Layout? best = null;
            int maxPad = Math.Min(MaxPad, length / n / 4);
            for (int pad = 0; pad <= maxPad; pad++)
            {
                int size = (length - (n - 1) * pad) / n;
                if (size < MinCell) break;
                int spare = length - n * size - (n - 1) * pad;
                for (int offset = 0; offset <= spare; offset++)
                {
                    long cost = 0;
                    int end = 0;
                    for (int i = 0; i < n; i++)
                    {
                        int start = offset + i * (size + pad);
                        // 칸 앞 빈자리(여백·간격)에 남는 그림과 칸 시작 경계가 가르는 그림
                        cost += prefix[start] - prefix[end];
                        if (start > 0) cost += cut[start];
                        end = start + size;
                        if (end < length && (pad > 0 || i == n - 1)) cost += cut[end];
                    }
                    cost += prefix[length] - prefix[end];
                    if (best is not { } b || cost < b.Cost || (cost == b.Cost && offset + pad < b.Offset + b.Pad))
                        best = new Layout(n, size, offset, pad, cost);
                }
            }
            if (best is { } found) result.Add(found);
        }
        return result;
    }
}
