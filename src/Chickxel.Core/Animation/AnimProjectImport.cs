using System.Drawing;
using Chickxel.Core.Model;

namespace Chickxel.Core.Animation;

/// <summary>
/// Chickxel 문서를 레이어 그대로 애니메이션 오브젝트로 바꾼다: 맨 위 단계 레이어마다 뿌리 오브젝트, 그 아래는 레이어 나무 그대로(그룹 레이어의 자식 레이어 = 자식 오브젝트).
/// 문서 파일 자체는 오브젝트가 되지 않는다. 레이어 오브젝트는 그 레이어 자기 그림(효과 포함, 부모 덩어리 효과 중 그 레이어 몫 포함 — <see cref="SpriteProject.OwnedImages"/>, 프레임마다)을 모든 프레임에 걸쳐 그림이 있는 범위로 잘라 쓰고,
/// 피벗은 레이어 피벗(첫 프레임), 위치는 문서에서와 같은 자리에 보이도록 부모 피벗 기준(뿌리는 캔버스 피벗 기준 — 캔버스 피벗이 장면 원점에)으로 둔다.
/// 자기 그림이 없는 레이어(그룹만 하는 레이어)는 그림 없는 오브젝트. 숨긴 레이어는 숨긴 오브젝트.
/// </summary>
public static class AnimProjectImport
{
    /// <summary>오브젝트 목록(계층 차례 — 맨 위 단계 레이어를 아래 → 위 차례로, 각 레이어 뒤에 그 자손).</summary>
    public static List<AnimObject> FromProject(SpriteProject project)
    {
        var durations = project.Frames.Select(f => Math.Max(1, f.DurationMs)).ToList();
        var canvasPivot = Pixel(project.GetFramePivot(0), new Rectangle(0, 0, project.Width, project.Height));
        var list = new List<AnimObject>();
        var owned = new Dictionary<(Layer, int), Dictionary<Layer, PixelImage>>();
        foreach (var layer in project.Layers.Where(l => l.Parent is null))
            AddLayer(project, layer, null, canvasPivot, durations, list, owned);
        return list;
    }

    private static void AddLayer(SpriteProject project, Layer layer, AnimObject? parent, PointF parentPivot, List<int> durations, List<AnimObject> list,
        Dictionary<(Layer, int), Dictionary<Layer, PixelImage>> owned)
    {
        var o = LayerImage(project, layer, durations, owned);
        o.ParentId = parent?.Id;
        // 마스크 레이어는 문서에서 그려지지 않는다(가리는 일은 오브젝트로 옮기지 못하므로 숨긴 오브젝트로만 둔다)
        o.Visible = layer.Visible && !layer.IsMask;
        // 불투명도는 그림에 굽지 않고 오브젝트 값으로(애니메이션도 자손까지 곱함 — 문서처럼 부모가 자식을 함께 옅게)
        if (layer.Opacity < 255) o.Values[AnimProperty.Opacity] = layer.Opacity / 255f;
        // 위치는 부모 피벗에서 이 피벗까지(문서에서와 같은 자리에 보이게)
        var pivot = new PointF(o.PivotX + o.SourceOrigin!.Value.X, o.PivotY + o.SourceOrigin.Value.Y);
        o.Values[AnimProperty.PositionX] = pivot.X - parentPivot.X;
        o.Values[AnimProperty.PositionY] = pivot.Y - parentPivot.Y;
        list.Add(o);
        foreach (var child in project.ChildrenOf(layer))
            AddLayer(project, child, o, pivot, durations, list, owned);
    }

    /// <summary>
    /// 레이어 하나의 그림 부분(부모·위치 없이): 이름, 프레임(자기 그림만 — 효과 포함, 모든 프레임에 걸쳐 그림이 있는 범위로 잘라 냄)·길이·스킨·태그·3D 모델,
    /// 피벗(잘라 낸 그림 기준 — 레이어 피벗, 첫 프레임), 넣어 온 레이어 이름과 잘라 낸 자리(<see cref="AnimObject.SourceOrigin"/>).
    /// 문서가 바뀌면 이것으로 다시 가져온다(<see cref="AnimScene.UpdateFromSource"/>).
    /// </summary>
    public static AnimObject LayerImage(SpriteProject project, Layer layer)
        => LayerImage(project, layer, [.. project.Frames.Select(f => Math.Max(1, f.DurationMs))], null);

    private static AnimObject LayerImage(SpriteProject project, Layer layer, List<int> durations, Dictionary<(Layer, int), Dictionary<Layer, PixelImage>>? owned)
    {
        var root = layer;
        while (root.Parent is { } up) root = up;
        // 자기 그림만(자식은 따로 오브젝트 — 부모 덩어리 효과가 바꾼 픽셀은 레이어마다 나눠 받음) 프레임마다 캔버스 크기로.
        // 스킨이 둘 이상이면 스킨마다(잠깐 입혀 그리고 되돌림 — 문서 보기는 그대로, 나눈 그림도 그 스킨으로 다시)
        List<PixelImage> Draw(bool shared)
        {
            var images = new List<PixelImage>();
            for (int f = 0; f < project.Frames.Count; f++)
            {
                Dictionary<Layer, PixelImage>? all = null;
                if (!shared || owned is null || !owned.TryGetValue((root, f), out all))
                {
                    all = project.OwnedImages(root, f);
                    if (shared && owned is not null) owned[(root, f)] = all;
                }
                images.Add(all[layer]);
            }
            return images;
        }
        var skins = new List<(Skin Skin, List<PixelImage> Images)>();
        List<PixelImage> full;
        if (layer.Model is null && layer.Skins.Count > 1)
        {
            var was = layer.ActiveSkinRaw;
            try
            {
                foreach (var skin in layer.Skins)
                {
                    layer.SetActiveSkinRaw(skin);
                    skins.Add((skin, Draw(false)));
                }
            }
            finally
            {
                layer.SetActiveSkinRaw(was);
            }
            full = skins.First(k => ReferenceEquals(k.Skin, layer.ActiveSkin)).Images;
        }
        else full = Draw(true);
        var bounds = Rectangle.Empty;
        foreach (var image in skins.Count > 0 ? skins.SelectMany(k => k.Images) : full)
        {
            var b = image.GetOpaqueBounds();
            if (b.Width > 0 && b.Height > 0) bounds = bounds.IsEmpty ? b : Rectangle.Union(bounds, b);
        }
        var area = layer.IsPart ? project.GetPartRect(layer, 0) : new Rectangle(0, 0, project.Width, project.Height);
        var pivot = Pixel(project.GetLayerPivot(layer, 0), area);
        var o = new AnimObject
        {
            Name = layer.Name,
            SourceLayer = layer.Name,
            SourceOrigin = new PointF(bounds.X, bounds.Y),
        };
        if (!bounds.IsEmpty)
        {
            o.FrameDurations.AddRange(durations);
            if (skins.Count > 0)
            {
                // 스킨: 모두 같은 범위로 잘라(피벗 같음) 담고 문서에서 보던 스킨을 입힘
                o.Skins.AddRange(skins.Select(k => new AnimSkin(k.Skin.Name, [.. k.Images.Select(i => i.Crop(bounds))])));
                o.SetSkin(skins.FindIndex(k => ReferenceEquals(k.Skin, layer.ActiveSkin)));
            }
            else o.Frames.AddRange(full.Select(i => i.Crop(bounds)));
            // 문서 태그는 그림 애니메이션 키가 태그로 고를 수 있게
            if (full.Count > 1) o.Tags.AddRange(project.Tags.Select(t => new AnimFrameTag(t.Name, t.From, t.To)));
            // 태그로 나뉜 문서는 처음엔 첫 태그만 튼다(태그가 없으면 전체)
            if (o.Tags.Count > 0) o.BaseClip = new AnimClip(AnimClipKind.Tag, o.Tags[0].Name);
            // 3D 레이어: 프레임마다 변형과 레이어 그림 자리(잘라 낸 그림 기준), 셀을 지운 프레임은 안 보임, 효과 피벗 — 돌리면 모델을 돌려 다시 그리고 레이어 효과를 입힌다
            if (layer.Model is { } model)
                o.Model = new AnimModel(model, layer.PartSize, [.. Enumerable.Range(0, full.Count).Select(f =>
                {
                    var at = project.GetPartOffset(layer, f);
                    return new AnimModelPose(project.GetModelTransform(layer, f), at.X - bounds.X, at.Y - bounds.Y, project.GetCel(layer, project.Frames[f]) is null,
                        project.EffectPivot(layer, f));
                })], project.OwnEffectsOf(layer));
        }
        // 피벗은 잘라 낸 그림 기준
        o.PivotX = pivot.X - bounds.X;
        o.PivotY = pivot.Y - bounds.Y;
        return o;
    }

    /// <summary>
    /// 오브젝트 피벗(잘라 낸 그림 기준 픽셀 — <see cref="AnimObject.SourceOrigin"/>로 캔버스 자리)을 레이어 <paramref name="layer"/>의 피벗(그 레이어 공간 0~1, 첫 프레임 기준)으로.
    /// </summary>
    public static Pivot LayerPivotOf(SpriteProject project, Layer layer, AnimObject o)
    {
        var origin = o.SourceOrigin ?? default;
        float x = o.PivotX + origin.X, y = o.PivotY + origin.Y;
        var area = layer.IsPart ? project.GetPartRect(layer, 0) : new Rectangle(0, 0, project.Width, project.Height);
        return new Pivot((x - area.X) / area.Width, 1 - (y - area.Y) / area.Height);
    }

    /// <summary>0~1 피벗(아래 왼쪽 원점)을 <paramref name="area"/> 안의 픽셀 자리(왼쪽 위 원점)로.</summary>
    private static PointF Pixel(Pivot p, Rectangle area) => new(area.X + p.X * area.Width, area.Y + (1 - p.Y) * area.Height);
}
