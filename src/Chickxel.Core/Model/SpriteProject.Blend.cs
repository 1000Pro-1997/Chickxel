using System.Drawing;
using Chickxel.Core.Edit;
using Chickxel.Core.Localization;

namespace Chickxel.Core.Model;

// 레이어 블렌드 모드·클리핑·마스크: 속성 바꾸기(실행취소), 마스크 더하기·적용, 그리고 형제 줄에 클리핑·마스크 규칙을 입혀 합성 순서표에 넣기.
// 규칙(같은 부모 아래 형제 줄, 아래 → 위 — 부모 자신의 그림이 그 줄의 맨 아래 자리):
//  - 마스크 레이어는 그려지지 않고, 바로 밑의 마스크가 아닌 형제(자손까지) 하나를 가린다. 이어 놓인 마스크들은 같은 형제를 가린다. 밑에 아무것도 없으면 아무 일도 하지 않는다.
//  - 클리핑한 레이어는 밑으로 가장 가까운 클리핑하지 않은 형제(바탕)의 그려진 자리 안에서만 보인다. 바탕 + 그 위에 이어진 클리핑 레이어들이 한 묶음이고,
//    묶음은 따로 합친 뒤 바탕의 불투명도·블렌드 모드로 한 번에 얹는다(Photoshop의 클리핑 묶음과 같음 — 클리핑한 레이어의 블렌드 모드는 바탕 색과만 섞인다).
//  - 블렌드 모드가 보통이 아닌 부모는 자손까지 따로 합친 그림을 그 모드로 얹는다(불투명도 < 255인 부모와 같은 길).
// 이 기능을 쓰는 형제 줄만 느린 길(EmitStack)로 가고, 나머지는 예전과 같은 단계가 그대로 나온다.
public sealed partial class SpriteProject
{
    /// <summary>블렌드 모드·클리핑·마스크를 쓰는 레이어가 하나라도 있는지(파일 판·효과 끈 화면의 합성 길을 정함).</summary>
    public bool UsesLayerBlending
    {
        get
        {
            foreach (var layer in _layers)
                if (layer.HasBlending) return true;
            return false;
        }
    }

    /// <summary>마스크 레이어이거나 마스크 레이어의 자손인지(마스크의 모양을 이루는 레이어 — 자신은 그려지지 않으므로 레이어를 따로 내보낼 때 뺀다).</summary>
    public bool IsMaskShape(Layer layer)
    {
        for (Layer? at = layer; at is not null; at = at.Parent)
            if (at.IsMask) return true;
        return false;
    }

    /// <summary>
    /// 레이어 <paramref name="layer"/>의 클리핑 바탕이 되는 레이어: 같은 부모 아래에서 밑으로 가장 가까운, 마스크도 아니고 (바탕이 있는) 클리핑도 아닌 형제.
    /// 그런 형제가 없으면 부모(부모 자신의 그림이 바탕), 최상위면 null(바탕 없음 — 클리핑이 쓰이지 않음). 화면이 클리핑이 실제로 걸리는지 알릴 때 쓴다.
    /// </summary>
    public Layer? ClipBaseOf(Layer layer)
    {
        Layer? found = null;
        foreach (var sibling in layer.Parent is { } parent ? ChildrenOf(parent) : [.. _layers.Where(l => l.Parent is null)])
        {
            if (ReferenceEquals(sibling, layer)) break;
            if (sibling.IsMask) continue;
            // 바탕 없이 클리핑을 켠 맨 아래 레이어는 그대로 그려지므로 그 위 레이어들의 바탕이 된다
            if (!sibling.ClipToBelow || (found is null && layer.Parent is null)) found = sibling;
        }
        return found ?? layer.Parent;
    }

    /// <summary>
    /// 레이어의 겹치는 방식 바꾸기(null인 값은 그대로, 실행취소 한 단계): 블렌드 모드, 아래 레이어에 클리핑, 마스크 레이어 여부, 불투명도.
    /// 바뀌는 것이 없으면 기록 없이 false.
    /// </summary>
    public bool SetLayerBlending(int index, LayerBlendMode? blend = null, bool? clip = null, bool? mask = null, byte? opacity = null)
    {
        var layer = _layers[index];
        if (blend is { } mode && !Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(blend));
        if ((blend ?? layer.BlendMode) == layer.BlendMode && (clip ?? layer.ClipToBelow) == layer.ClipToBelow && (mask ?? layer.IsMask) == layer.IsMask
            && (opacity ?? layer.Opacity) == layer.Opacity)
            return false;
        Edit(DomainStrings.Blend_Change, ProjectChange.Layers, () =>
        {
            if (blend is { } b) layer.BlendMode = b;
            if (clip is { } c) layer.ClipToBelow = c;
            if (mask is { } m) layer.IsMask = m;
            if (opacity is { } o) layer.Opacity = o;
        });
        return true;
    }

    /// <summary>
    /// 겹치기 설정 미리보기(창에서 고르는 동안): 실행취소 기록·수정됨 표시 없이 바꾸고 다시 그리게 한다.
    /// 끝낼 때 <see cref="EndLayerBlendingPreview"/>를 반드시 부른다.
    /// </summary>
    public void PreviewLayerBlending(int index, LayerBlending shown)
    {
        shown.ApplyTo(_layers[index]);
        NotifyChanged(ProjectChange.Layers, markDirty: false);
    }

    /// <summary>
    /// 겹치기 설정 미리보기 끝: 레이어를 미리보기 전 값(<paramref name="original"/>)으로 되돌리고, <paramref name="commit"/>이면 미리보던 값을
    /// <see cref="SetLayerBlending"/>으로 확정한다(실행취소 한 단계 = 창 한 번, 바뀐 것이 없으면 기록 없음).
    /// </summary>
    public void EndLayerBlendingPreview(int index, LayerBlending original, bool commit)
    {
        var layer = _layers[index];
        var previewed = LayerBlending.Of(layer);
        original.ApplyTo(layer);
        if (!commit || !SetLayerBlending(index, previewed.Mode, previewed.Clip, previewed.Mask, previewed.Opacity))
            NotifyChanged(ProjectChange.Layers, markDirty: false);
    }

    /// <summary>
    /// 마스크 더하기(실행취소 한 단계): 레이어 <paramref name="index"/> 바로 위(같은 부모)에 캔버스를 다 덮는 불투명한 마스크 레이어를 만들어 돌려준다 —
    /// 지우개로 지운 자리가 가려지고 펜으로 칠한 자리가 다시 드러난다. 모든 프레임이 그림 하나를 같이 쓴다(링크 셀 — 프레임마다 다르게 하려면 링크를 푼다).
    /// 최상위면 일반 레이어, 부모 아래면 캔버스 크기의 자리 있는 레이어(자리 0,0)다. 자식을 자동 배치하는 부모 아래면 <see cref="InvalidOperationException"/>.
    /// </summary>
    public Layer AddMaskLayer(int index)
    {
        var target = _layers[index];
        if (target.IsAutoLaidOut) throw new InvalidOperationException(DomainStrings.Blend_NoMaskInAutoLayout);
        return Edit(DomainStrings.Blend_AddMask, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            var mask = new Layer(UniqueLayerName(DomainStrings.FormatBlend_MaskLayerName(layer: target.Name))) { IsMask = true, Pivot = Sprite.DefaultPivot };
            if (target.Parent is { } parent)
            {
                mask.Kind = LayerKind.Part;
                mask.Parent = parent;
                mask.PartSize = Size;
                mask.PartOffset = Point.Empty;
                mask.Pivot = Pivot.Center;
            }
            _layers.Insert(index + 1, mask);
            var fill = new PixelImage(_width, _height);
            fill.Clear(Color32.White);
            if (_frames.Count > 1) Tagged(fill, NextLinkColor(mask, null));
            foreach (var frame in _frames) _cels[new CelKey(mask, frame, null)] = fill;
            return mask;
        });
    }

    /// <summary>
    /// 마스크 적용(<see cref="MergeLayerDown"/>이 마스크 레이어를 아래와 합칠 때): 프레임마다 아래 레이어 셀의 알파에 마스크 그림(효과까지)의 알파를 마스크 세기대로 곱하고
    /// 마스크 레이어를 지운다. 그림이 없는 프레임의 마스크는 가리지 않으므로 그 프레임 셀은 그대로다. 캔버스 밖 그림은 보이지 않는 자리라 건드리지 않는다.
    /// </summary>
    private void MergeMaskDown(int index)
    {
        var mask = _layers[index];
        var lower = _layers[index - 1];
        Edit(DomainStrings.Project_MergeDown, ProjectChange.Layers | ProjectChange.Pixels, () =>
        {
            var merges = new List<(CelKey Key, PixelImage? Before, PixelImage After)>();
            foreach (var (key, cel) in CelsWithContentOf(mask, mask.Effects))
            {
                var lowerKey = new CelKey(lower, key.Frame, null);
                if (_cels.GetValueOrDefault(lowerKey) is not { } bottom) continue;
                var effects = EffectsAt(mask, _frames.IndexOf(key.Frame));
                var (shape, dx, dy) = LayerEffects.UsesOtherFrames(effects)
                    ? LayerEffects.Render(cel, effects, LayerEffects.Padding(mask.Effects, cel.Width, cel.Height))
                    : LayerEffects.Render(cel, effects);
                if (!HasContent(shape)) continue;
                var merged = bottom.Clone();
                merged.MultiplyAlpha(shape, dx, dy, mask.Opacity);
                merges.Add((lowerKey, bottom, merged));
            }
            PutKeepingLinks(merges);
            foreach (var (key, _) in CelsOf(mask)) _cels.Remove(key);
            RemoveOverflowOf(mask);
            if (ReferenceEquals(PivotLayer, mask)) PivotLayer = null;
            _layers.RemoveAt(index);
        });
    }

    /// <summary>아래로 합칠 때 위 레이어가 아래 레이어를 바탕으로 클리핑돼 있는지(그러면 아래 그림이 그려진 자리 안에만 합친다).</summary>
    private bool ClipsOnto(Layer upper, Layer lower) => upper.ClipToBelow && ReferenceEquals(ClipBaseOf(upper), lower);

    // ───────────── 합성 순서표 ─────────────

    /// <summary>형제 줄에서 클리핑·마스크 규칙이 걸리는 자리 하나: 마스크가 아닌 형제(null = 부모 자신의 그림)와 그 바로 위에 이어진 마스크들.</summary>
    private sealed class StackItem(Layer? layer)
    {
        public Layer? Layer { get; } = layer;
        public List<Layer>? Masks { get; set; }
    }

    /// <summary>형제 하나를 넣는 방식: 자기 불투명도·블렌드 모드 그대로, 불투명도 255·보통 모드로(따로 모을 때), 이미 그려진 자리 안에서만(클리핑).</summary>
    private enum Lay { Plain, Solid, Atop }

    /// <summary>
    /// 자기 그림 단계: 효과 없이 그리는 중(<see cref="BlockPass.Raw"/>)이면 셀 그대로 — 다만 칠한 픽셀이 없는 일반 레이어 셀은 효과가 그림을 만들 수 있으므로 효과까지
    /// (<see cref="PlanFrameRaw"/>와 같은 규칙) —, 아니면 자기 셀 효과 <paramref name="own"/>까지.
    /// </summary>
    private CelStep OwnStepOf(Layer layer, BlockPass pass, PixelImage cel, byte opacity, IReadOnlyList<LayerEffect> own,
        LayerBlendMode blend = LayerBlendMode.Normal, bool atop = false)
        => pass.Raw && (layer.IsPart || HasContent(cel))
            ? RawStep(layer, pass.Frame, cel, opacity, blend, atop)
            : CelStepOf(layer, pass.Frame, cel, opacity, pass.Cels, pass.Nested, own, blend, atop);

    /// <summary>최상위 레이어들을 넣는다(클리핑·마스크를 쓰는 최상위 레이어가 없으면 레이어마다 <see cref="EmitBlock"/> 그대로).</summary>
    private void EmitRoots(List<RenderStep> steps, BlockPass pass)
    {
        bool stacked = false;
        foreach (var layer in _layers)
            if (layer.Parent is null && (layer.ClipToBelow || layer.IsMask))
            {
                stacked = true;
                break;
            }
        if (stacked)
        {
            EmitStack(steps, null, null, [.. _layers.Where(l => l.Parent is null)], pass);
            return;
        }
        foreach (var layer in _layers)
            if (layer.Parent is null) EmitBlock(steps, layer, pass);
    }

    /// <summary>
    /// 부모 <paramref name="parent"/>의 자기 그림 단계 <paramref name="own"/>(없으면 null)과 자식 덩어리들을 넣는다(클리핑·마스크를 쓰는 자식이 없으면 차례대로 그대로).
    /// </summary>
    private void EmitChildren(List<RenderStep> steps, Layer parent, RenderStep? own, List<Layer> kids, BlockPass pass)
    {
        foreach (var kid in kids)
            if (kid.ClipToBelow || kid.IsMask)
            {
                EmitStack(steps, parent, own, kids, pass);
                return;
            }
        if (own is not null) steps.Add(own);
        foreach (var kid in kids) EmitBlock(steps, kid, pass);
    }

    /// <summary>
    /// 형제 줄 <paramref name="siblings"/>(아래 → 위)를 클리핑·마스크 규칙대로 넣는다. <paramref name="parent"/>가 있으면 그 자신의 그림(<paramref name="own"/>, 그림이 없으면 null)이
    /// 줄의 맨 아래 자리라 맨 아래 자식의 클리핑 바탕·마스크 대상이 된다. 최상위 줄(<paramref name="parent"/> null)의 맨 아래 레이어는 밑에 바탕이 없으므로 클리핑을 켜도 그대로 그린다.
    /// </summary>
    private void EmitStack(List<RenderStep> steps, Layer? parent, RenderStep? own, IReadOnlyList<Layer> siblings, BlockPass pass)
    {
        var items = new List<StackItem>();
        if (parent is not null) items.Add(new StackItem(null));
        foreach (var sibling in siblings)
        {
            if (!sibling.IsMask) items.Add(new StackItem(sibling));
            else if (items.Count > 0) (items[^1].Masks ??= []).Add(sibling);
        }
        for (int i = 0; i < items.Count;)
        {
            int end = i + 1;
            while (end < items.Count && items[end].Layer!.ClipToBelow) end++;
            EmitClipGroup(steps, parent, own, items, i, end, pass);
            i = end;
        }
    }

    /// <summary>
    /// 클리핑 묶음 하나(<paramref name="items"/>의 <paramref name="start"/> = 바탕, 그 뒤 <paramref name="end"/> 앞까지 = 클리핑한 레이어들)를 넣는다.
    /// 바탕을 숨겼거나 바탕 그림이 없으면 묶음이 통째로 보이지 않는다. 클리핑한 레이어가 없으면(또는 그릴 것이 없으면) 바탕만 그대로.
    /// 자기 그림을 거르는 중이면(<see cref="BlockPass.Filtered"/>) 바탕을 걸러도 클리핑한 레이어가 제 모양으로 남게, 묶음으로 합치지 않고 클리핑한 레이어마다
    /// 거르지 않은 바탕의 알파를 곱해 얹는다(주변 그림용 — 반투명한 바탕 가장자리에서 묶음 합성과 조금 다를 수 있음).
    /// </summary>
    private void EmitClipGroup(List<RenderStep> steps, Layer? parent, RenderStep? own, List<StackItem> items, int start, int end, BlockPass pass)
    {
        var basis = items[start];
        if (basis.Layer is { } shown && !pass.Shows(shown)) return;
        if (pass.Filtered && end > start + 1)
        {
            EmitItem(steps, parent, own, basis, pass, Lay.Plain);
            var open = Unfiltered(pass);
            var shape = new List<RenderStep>();
            EmitItem(shape, parent, basis.Layer is null ? OwnOf(parent!, open) : null, basis, open, Lay.Solid);
            if (shape.Count == 0) return;
            MaskSource[] within = [new MaskSource(shape, 255, EmptyPasses: false)];
            for (int k = start + 1; k < end; k++)
            {
                var layer = items[k].Layer!;
                var content = new List<RenderStep>();
                EmitItem(content, parent, null, items[k], pass, Lay.Solid);
                if (content.Count > 0) steps.Add(IsolatedOf(layer, content, within, layer.Opacity, layer.BlendMode, atop: false));
            }
            return;
        }
        var clipped = new List<RenderStep>();
        for (int k = start + 1; k < end; k++) EmitItem(clipped, parent, null, items[k], pass, Lay.Atop);
        if (clipped.Count == 0)
        {
            EmitItem(steps, parent, own, basis, pass, Lay.Plain);
            return;
        }
        var group = new List<RenderStep>();
        EmitItem(group, parent, own, basis, pass, Lay.Solid);
        if (group.Count == 0) return;
        group.AddRange(clipped);
        steps.Add(IsolatedOf(basis.Layer ?? parent!, group, null, basis.Layer?.Opacity ?? 255, basis.Layer?.BlendMode ?? LayerBlendMode.Normal, atop: false));
    }

    /// <summary>
    /// 자리 하나(<paramref name="item"/> — 형제 덩어리 또는 부모 자신의 그림 <paramref name="own"/>)를 <paramref name="how"/>대로 넣는다. 켜진 마스크가 있으면
    /// 그 덩어리를 따로 합쳐 마스크 알파를 곱한 뒤 얹는다. 숨겼거나 세기 0인 마스크는 가리지 않는다.
    /// </summary>
    private void EmitItem(List<RenderStep> steps, Layer? parent, RenderStep? own, StackItem item, BlockPass pass, Lay how)
    {
        List<MaskSource>? masks = null;
        if (item.Masks is not null)
            foreach (var mask in item.Masks)
            {
                if (!pass.Shows(mask) || mask.Opacity == 0) continue;
                var shape = new List<RenderStep>();
                EmitBlock(shape, mask, Unfiltered(pass), opacity: 255, blend: LayerBlendMode.Normal);
                if (shape.Count > 0) (masks ??= []).Add(new MaskSource(shape, mask.Opacity, EmptyPasses: true));
            }
        if (item.Layer is not { } layer)
        {
            if (own is null) return;
            steps.Add(masks is null ? own : IsolatedOf(parent!, [own], masks, 255, LayerBlendMode.Normal, atop: false));
            return;
        }
        if (masks is null)
        {
            if (how == Lay.Plain) EmitBlock(steps, layer, pass);
            else if (how == Lay.Solid) EmitBlock(steps, layer, pass, opacity: 255, blend: LayerBlendMode.Normal);
            else EmitBlock(steps, layer, pass, forceComposite: true, atop: true);
            return;
        }
        var content = new List<RenderStep>();
        EmitBlock(content, layer, pass, opacity: 255, blend: LayerBlendMode.Normal);
        if (content.Count == 0) return;
        steps.Add(how == Lay.Solid
            ? IsolatedOf(layer, content, masks, 255, LayerBlendMode.Normal, atop: false)
            : IsolatedOf(layer, content, masks, layer.Opacity, layer.BlendMode, atop: how == Lay.Atop));
    }

    /// <summary>부모 자신의 그림 단계(자기 셀 효과까지, 불투명도 255). 그림이 없으면 null.</summary>
    private CelStep? OwnOf(Layer parent, BlockPass pass)
        => pass.CelOf(parent) is { } cel ? OwnStepOf(parent, pass, cel, 255, parent.SplitEffects().Own) : null;

    /// <summary>자기 그림을 거르지 않는 설정(클리핑 바탕·마스크의 모양은 거르는 중에도 그 프레임 셀 그대로 쓴다).</summary>
    private static BlockPass Unfiltered(BlockPass pass)
    {
        if (!pass.Filtered) return pass;
        var cels = pass.Cels;
        int frame = pass.Frame;
        return pass with { CelOf = layer => cels(layer, frame), Filtered = false };
    }

    private IsolatedStep IsolatedOf(Layer layer, IReadOnlyList<RenderStep> parts, IReadOnlyList<MaskSource>? masks, byte opacity, LayerBlendMode blend, bool atop)
        => new(layer, parts, masks, opacity, blend, atop, _width, _height);

    /// <summary>자손 중에 블렌드 모드·클리핑·마스크를 쓰는 레이어가 있는지.</summary>
    private bool DescendantsBlend(Layer layer)
    {
        foreach (var descendant in DescendantsOf(layer))
            if (descendant.HasBlending) return true;
        return false;
    }

    /// <summary>
    /// 효과를 끈 프레임 합성 순서표(<see cref="PlanFrameRaw"/>)의, 블렌드 모드·클리핑·마스크를 쓰는 프로젝트용 길: 덩어리 규칙(<see cref="EmitBlock"/>) 그대로 그리되
    /// 레이어 효과만 뺀다. 그래서 부모의 불투명도는 자손까지 합친 그림에 한 번 입힌다(효과를 켠 화면과 같은 식).
    /// </summary>
    private RenderPlan PlanFrameRawBlended(int frameIndex, Func<Layer, bool>? layerFilter)
    {
        PixelImage? CelOf(Layer layer) => layerFilter is not null && !layerFilter(layer) ? null : RenderCel(layer, frameIndex);
        var pass = new BlockPass(frameIndex, layer => layer.Visible, CelOf, DefaultCels, ChildMap(), false, Raw: true, Filtered: layerFilter is not null);
        var steps = new List<RenderStep>();
        EmitRoots(steps, pass);
        return new RenderPlan(_width, _height, steps);
    }

    /// <summary>
    /// 접힌 부모 칸 썸네일(<see cref="PlanCelThumbnail"/>)의, 자손이 블렌드 모드·클리핑·마스크를 쓸 때의 길: 그 레이어 덩어리를 효과 없이 덩어리 규칙대로
    /// (그 레이어 자신의 보이기·블렌드 모드는 무시, <paramref name="skin"/>은 그 레이어에만). 그릴 셀이 없으면 null.
    /// </summary>
    private RenderPlan? PlanSubtreeRaw(Layer layer, int frameIndex, Skin? skin)
    {
        var frame = _frames[frameIndex];
        PixelImage? Cels(Layer l, int f)
            => f == frameIndex && skin is not null && ReferenceEquals(l, layer) ? GetOwnCel(l, frame, skin) : DefaultCels(l, f);
        var pass = new BlockPass(frameIndex, l => ReferenceEquals(l, layer) || l.Visible, l => Cels(l, frameIndex), Cels, ChildMap(), false, Raw: true);
        var steps = new List<RenderStep>();
        EmitBlock(steps, layer, pass, blend: LayerBlendMode.Normal);
        return steps.Count == 0 ? null : new RenderPlan(_width, _height, steps);
    }
}
