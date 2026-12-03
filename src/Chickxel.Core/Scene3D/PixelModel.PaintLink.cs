namespace Chickxel.Core.Scene3D;

/// <summary>색만 칠할 때 같이 칠할 다른 면(<see cref="PixelModel.LinkedCells"/>).</summary>
public enum PixelModelPaintLink
{
    /// <summary>칠하는 캔버스만.</summary>
    Visible,
    /// <summary>옆면도 같이: 칠한 칸이 가리키는 3D 칸이 칠하는 면과 맞닿는 네 쪽에서도 보이면(모서리 칸) 그 쪽 면의 그 칸 — 모서리를 돌아 이어짐.</summary>
    Sides,
    /// <summary>반대면도 같이: 맞은편 면(정면 ↔ 뒷면, 왼쪽 ↔ 오른쪽, 위 ↔ 아래)의 같은 줄·깊이 칸.</summary>
    Opposite,
    /// <summary>여기를 지나는 모든 면: 그 3D 칸을 지나는 세 축(가로줄·세로줄·깊이)이 닿는 다섯 쪽 면 모두 — 숨은 겹도.</summary>
    All,
}

// 색만 칠하기의 면 연결: 캔버스 칸 하나가 가리키는 3D 칸(Pick)에서 다른 쪽 면의 캔버스 칸으로.
public sealed partial class PixelModel
{
    /// <summary>
    /// 면 <paramref name="face"/>(null = 정면)의 캔버스 칸 (<paramref name="cx"/>, <paramref name="cy"/>)을 칠할 때 같이 칠할 다른 캔버스 칸
    /// (면 번호 — 정면은 −1, 캔버스 좌표). 그 칸이 가리키는 3D 칸(<see cref="Pick"/>)을 지나는 줄의 면 칸: 옆면·윗면·아랫면은 (가로줄 또는 세로줄, 깊이),
    /// 뒷면은 (가로줄, 정면 x), 정면은 (x, y)이고 칠한 칸이어야 한다. 옆면(<see cref="PixelModelPaintLink.Sides"/>)은 그 칸이 가리키는 3D 칸이 같은 칸일 때만,
    /// 반대면은 그 줄 끝의 가장 가까운 면 하나, 모든 면은 그 줄을 지나는 면 모두. 안쪽 면·3D 도형 면은 빼고, 3D 칸이 없으면 없음.
    /// </summary>
    public IEnumerable<(int Face, int X, int Y)> LinkedCells(PixelModelSolid solid, PixelModelFace? face, int cx, int cy, PixelModelPaintLink link)
    {
        ArgumentNullException.ThrowIfNull(solid);
        if (link == PixelModelPaintLink.Visible || Pick(solid, face, cx, cy) is not var (x, y, z)) yield break;
        var from = face?.Side ?? PixelModelSide.Front;
        var opposite = from switch
        {
            PixelModelSide.Front => PixelModelSide.Back,
            PixelModelSide.Back => PixelModelSide.Front,
            PixelModelSide.Left => PixelModelSide.Right,
            PixelModelSide.Right => PixelModelSide.Left,
            PixelModelSide.Top => PixelModelSide.Bottom,
            _ => PixelModelSide.Top,
        };
        foreach (var side in Enum.GetValues<PixelModelSide>())
        {
            bool adjacent = side != from && side != opposite;
            if (link switch
                {
                    PixelModelPaintLink.Sides => !adjacent,
                    PixelModelPaintLink.Opposite => side != opposite,
                    _ => side == from,
                })
                continue;
            if (side == PixelModelSide.Front)
            {
                // 정면 칸 (x, y)는 그 줄의 가장 앞 칸을 가리킴 — 옆면이면 그게 바로 이 3D 칸일 때만
                if (Front.Contains(x, y) && Front.Get(x, y).A > 0 && (!adjacent || link == PixelModelPaintLink.All || Pick(solid, null, x, y) == (x, y, z)))
                    yield return (-1, x, y);
                continue;
            }
            int best = -1;
            int bestDistance = int.MaxValue;
            (int X, int Y) bestCell = default;
            for (int i = 0; i < _faces.Count; i++)
            {
                var g = _faces[i];
                if (g.Side != side || g.IsInner || g.First < 0) continue;
                var cell = side switch
                {
                    PixelModelSide.Back => g.CanvasPoint(y, x),
                    PixelModelSide.Left or PixelModelSide.Right => g.CanvasPoint(y, z),
                    _ => g.CanvasPoint(x, z),
                };
                if (!g.Accepts(cell.X, cell.Y)) continue;
                if (link == PixelModelPaintLink.All)
                {
                    yield return (i, cell.X, cell.Y);
                    continue;
                }
                // 그 쪽 면이 여럿(덩어리마다·겹마다)이면 그 3D 칸에 가장 가까운 면(그 쪽 축으로 잰 거리) — 옆면은 바로 이 3D 칸을 가리키는 면만
                if (Pick(solid, g, cell.X, cell.Y) is not var (px, py, pz)) continue;
                if (adjacent && (px, py, pz) != (x, y, z)) continue;
                int distance = side switch
                {
                    PixelModelSide.Back => Math.Abs(pz - z),
                    PixelModelSide.Left or PixelModelSide.Right => Math.Abs(px - x),
                    _ => Math.Abs(py - y),
                };
                if (distance < bestDistance) (best, bestDistance, bestCell) = (i, distance, cell);
            }
            if (best >= 0) yield return (best, bestCell.X, bestCell.Y);
        }
    }
}
