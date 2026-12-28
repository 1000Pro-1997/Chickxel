using System.Drawing;
using Chickxel.Core.Edit;
using Chickxel.Core.Localization;

namespace Chickxel.Core.Model;

// 자손까지 효과의 픽셀 책임: 부모 덩어리에 입힌 효과(외곽선·색 덮기 등)가 바꾼 픽셀을 그 덩어리 안의 레이어 하나에 넘긴다 — 사람이 레이어마다 그려 넣은 것처럼.
// 그림 위 픽셀은 그 자리에서 맨 위에 보이는 레이어, 빈 자리에 새로 생긴 픽셀(외곽선·그림자)은 가장 가까운 그림 픽셀의 레이어.
// 애니메이션 탭은 이렇게 나눈 그림을 레이어마다 가져가고(부품을 따로 돌려도 효과가 그 부품을 따라감), 영구 적용은 나눈 픽셀을 각 레이어 셀에 굽는다.
public sealed partial class SpriteProject
{
    /// <summary>
    /// 프레임 <paramref name="frameIndex"/>에 <paramref name="root"/>와 그 자손 레이어마다의 그림(캔버스 크기): 자기 그림(<see cref="FlattenOwn"/>)에
    /// 그 레이어를 덮는 덩어리들(안쪽부터)의 자손까지 효과가 바꾼 픽셀 중 그 레이어 몫을 더한 것. 이 그림들을 차례대로 겹치면 그리기에서 보이는 덩어리 그림과 같다
    /// (불투명도는 빼고). 숨긴 레이어는 덩어리에 들지 않고 자기 그림만.
    /// </summary>
    public Dictionary<Layer, PixelImage> OwnedImages(Layer root, int frameIndex) => OwnedImages(root, frameIndex, SubtreeEffectsOf);

    private Dictionary<Layer, PixelImage> OwnedImages(Layer root, int frameIndex, Func<Layer, IReadOnlyList<LayerEffect>> subtreeOf)
    {
        var images = new Dictionary<Layer, PixelImage>();
        Own(root);
        return images;

        // 덩어리 그리는 차례(자기 그림 → 보이는 자식 덩어리들, 아래 → 위)
        List<Layer> Own(Layer layer)
        {
            images[layer] = FlattenOwn(layer, frameIndex);
            var order = new List<Layer> { layer };
            foreach (var child in ChildrenOf(layer))
            {
                var inner = Own(child);
                // 마스크 레이어는 덩어리에 그려지지 않으므로 효과가 바꾼 픽셀을 받지 않는다(자기 그림만)
                if (child.Visible && !child.IsMask) order.AddRange(inner);
            }
            var effects = subtreeOf(layer);
            if (order.Count > 1 && LayerEffects.AnyEnabled(effects) && SubtreeEffectsAt(layer, effects, frameIndex) is { Count: > 0 } at)
                Distribute(order, at);
            return order;
        }

        void Distribute(List<Layer> order, IReadOnlyList<LayerEffect> effects)
        {
            int w = _width, h = _height;
            var composite = new PixelImage(w, h);
            var owner = new int[w * h];
            Array.Fill(owner, -1);
            for (int i = 0; i < order.Count; i++)
            {
                var image = images[order[i]];
                composite.Composite(image, 0, 0, i == 0 ? (byte)255 : order[i].Opacity);
                for (int p = 0; p < owner.Length; p++)
                    if (image.Pixels[p].A > 0) owner[p] = i;
            }
            var (result, ex, ey) = LayerEffects.Render(composite, effects);
            int[]? nearest = null;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int rx = x - ex, ry = y - ey, p = y * w + x;
                    var c = rx >= 0 && ry >= 0 && rx < result.Width && ry < result.Height ? result.Pixels[ry * result.Width + rx] : Color32.Transparent;
                    if (c == composite.Pixels[p]) continue;
                    if (owner[p] >= 0)
                    {
                        // 그림 위: 맨 위 레이어가 결과 색을 갖고, 아래 레이어는 그 자리를 비움(겹쳐도 결과 그대로)
                        foreach (var layer in order) images[layer].Pixels[p] = Color32.Transparent;
                        images[order[owner[p]]].Pixels[p] = c;
                    }
                    else
                    {
                        nearest ??= Nearest(owner, w, h);
                        if (nearest[p] >= 0) images[order[nearest[p]]].Pixels[p] = c;
                    }
                }
        }
    }

    /// <summary>칸마다 가장 가까운(8방향 걸음 수) 주인 있는 칸의 주인. 주인이 하나도 없으면 모두 -1.</summary>
    private static int[] Nearest(int[] owner, int w, int h)
    {
        var near = (int[])owner.Clone();
        var queue = new Queue<int>();
        for (int p = 0; p < near.Length; p++)
            if (near[p] >= 0) queue.Enqueue(p);
        while (queue.Count > 0)
        {
            int p = queue.Dequeue(), x = p % w, y = p / w;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int q = ny * w + nx;
                    if (near[q] >= 0) continue;
                    near[q] = near[p];
                    queue.Enqueue(q);
                }
        }
        return near;
    }

    /// <summary>
    /// 자손까지 효과 <paramref name="baked"/>(<paramref name="layer"/>의)를 구울 때 레이어·프레임마다 바뀔 픽셀(캔버스 자리 → 색). 그 효과 없이 나눈 그림과 그 효과만 더해 나눈 그림의 차이.
    /// </summary>
    private List<(Layer Layer, int Frame, List<(Point At, Color32 Color)> Pixels)> PlanSubtreeBake(Layer layer, IReadOnlyList<LayerEffect> baked)
    {
        var list = new List<(Layer, int, List<(Point, Color32)>)>();
        for (int f = 0; f < _frames.Count; f++)
        {
            if (SubtreeEffectsAt(layer, baked, f).Count == 0) continue;
            var before = OwnedImages(layer, f, l => ReferenceEquals(l, layer) ? [] : SubtreeEffectsOf(l));
            var after = OwnedImages(layer, f, l => ReferenceEquals(l, layer) ? baked : SubtreeEffectsOf(l));
            foreach (var (l, image) in after)
            {
                var old = before[l];
                List<(Point, Color32)>? pixels = null;
                for (int p = 0; p < image.Pixels.Length; p++)
                    if (image.Pixels[p] != old.Pixels[p]) (pixels ??= []).Add((new Point(p % _width, p / _width), image.Pixels[p]));
                if (pixels is null) continue;
                if (l.IsModel || IsLayerLocked(l)) throw new InvalidOperationException(DomainStrings.Project_CannotBakeLockedLayerEffects);
                list.Add((l, f, pixels));
            }
        }
        return list;
    }

    /// <summary><see cref="PlanSubtreeBake"/>의 픽셀을 각 레이어 지금 스킨 셀에 넣는다(부위는 넘치면 넓힘). 바꾼 셀 수와 넓혔는지.</summary>
    private (int Cels, bool Grown) ApplySubtreeBake(List<(Layer Layer, int Frame, List<(Point At, Color32 Color)> Pixels)> plan)
    {
        bool grown = false;
        foreach (var group in plan.GroupBy(p => p.Layer).Where(g => g.Key.IsPart))
        {
            var part = group.Key;
            var keep = new Rectangle(Point.Empty, part.PartSize);
            var area = keep;
            foreach (var (_, f, pixels) in group)
            {
                var at = GetPartOffset(part, f);
                foreach (var (p, _) in pixels)
                    area = Rectangle.Union(area, new Rectangle(p.X - at.X, p.Y - at.Y, 1, 1));
            }
            if (area == keep) continue;
            ValidatePartSize(area.Width, area.Height);
            GrowPart(part, part.PartSize, keep, area);
            grown = true;
        }
        var changes = new List<(CelKey Key, PixelImage? Before, PixelImage After)>();
        foreach (var (layer, f, pixels) in plan)
        {
            var key = new CelKey(layer, _frames[f], ActiveKey(layer));
            var before = _cels.GetValueOrDefault(key);
            var size = CelSize(layer);
            var after = before?.Clone() ?? new PixelImage(size.Width, size.Height);
            var at = layer.IsPart ? GetPartOffset(layer, f) : Point.Empty;
            foreach (var (p, c) in pixels)
            {
                int x = p.X - at.X, y = p.Y - at.Y;
                if (x >= 0 && y >= 0 && x < after.Width && y < after.Height) after.Pixels[y * after.Width + x] = c;
            }
            changes.Add((key, before, after));
        }
        PutKeepingLinks(changes);
        return (changes.Count, grown);
    }
}
