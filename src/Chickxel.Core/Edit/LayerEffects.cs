using System.Buffers;
using System.Drawing;
using Chickxel.Core.Effects;
using Chickxel.Core.Model;

namespace Chickxel.Core.Edit;

/// <summary>효과가 그림 밖으로 넓히는 여백(px, 왼쪽·위·오른쪽·아래).</summary>
public readonly record struct EffectPadding(int Left, int Top, int Right, int Bottom)
{
    public bool IsNone => Left == 0 && Top == 0 && Right == 0 && Bottom == 0;
}

/// <summary>효과가 캔버스 밖으로 나간 부분을 담도록 캔버스를 늘리는 방식.</summary>
public enum EffectCanvasExpandMode
{
    /// <summary>필요한 방향만 필요한 픽셀 수만큼 늘린다.</summary>
    Minimum,
    /// <summary>필요한 크기를 담는 범위에서 원래 캔버스 가로세로 비율을 유지한다.</summary>
    KeepRatio,
    /// <summary>원래 캔버스의 중심을 유지하며 사방에 같은 여백을 더한다.</summary>
    KeepCenter,
}

/// <summary>효과를 담을 새 캔버스 크기와 그 안에서 원래 캔버스 왼쪽 위가 놓일 자리.</summary>
public readonly record struct EffectCanvasExpansion(int Width, int Height, int OffsetX, int OffsetY, bool RatioPreserved)
{
    public bool IsNone(int oldWidth, int oldHeight)
        => Width == oldWidth && Height == oldHeight && OffsetX == 0 && OffsetY == 0;

    /// <summary>
    /// 원래 <paramref name="width"/>×<paramref name="height"/> 캔버스와 효과 결과 <paramref name="effectBounds"/>를 모두 담는 가장 작은 확대.
    /// 비율 유지 결과가 이미지 최대 크기를 넘으면 효과를 자르지 않는 최소 확대를 돌려주고 <see cref="RatioPreserved"/>는 false다.
    /// </summary>
    public static EffectCanvasExpansion FromBounds(int width, int height, Rectangle effectBounds, EffectCanvasExpandMode mode)
    {
        if (width < 1 || height < 1 || width > PixelImage.MaxSize || height > PixelImage.MaxSize)
            throw new ArgumentOutOfRangeException(nameof(width), Chickxel.Core.Localization.DomainStrings.FormatCanvas_InvalidSize(max: PixelImage.MaxSize, width: width, height: height));
        var required = effectBounds.IsEmpty
            ? new Rectangle(0, 0, width, height)
            : Rectangle.Union(new Rectangle(0, 0, width, height), effectBounds);
        long left = Math.Max(0L, -(long)required.Left), top = Math.Max(0L, -(long)required.Top);
        long right = Math.Max(0L, (long)required.Right - width), bottom = Math.Max(0L, (long)required.Bottom - height);
        long minimumWidth = width + left + right, minimumHeight = height + top + bottom;
        if (minimumWidth > PixelImage.MaxSize || minimumHeight > PixelImage.MaxSize)
            throw new InvalidOperationException(Chickxel.Core.Localization.DomainStrings.FormatCanvas_EffectTooLarge(width: minimumWidth, height: minimumHeight, max: PixelImage.MaxSize));

        int resultWidth = (int)minimumWidth, resultHeight = (int)minimumHeight;
        bool kept = mode == EffectCanvasExpandMode.KeepRatio;
        if (mode == EffectCanvasExpandMode.KeepCenter)
        {
            long margin = Math.Max(Math.Max(left, right), Math.Max(top, bottom));
            if (width + 2 * margin > PixelImage.MaxSize || height + 2 * margin > PixelImage.MaxSize)
                throw new InvalidOperationException(Chickxel.Core.Localization.DomainStrings.FormatCanvas_EffectTooLarge(
                    width: width + 2 * margin, height: height + 2 * margin, max: PixelImage.MaxSize));
            left = top = margin;
            resultWidth = width + (int)(2 * margin);
            resultHeight = height + (int)(2 * margin);
        }
        if (kept)
        {
            double scale = Math.Max((double)resultWidth / width, (double)resultHeight / height);
            int ratioWidth = Math.Max(resultWidth, (int)Math.Ceiling(width * scale - 1e-9));
            int ratioHeight = Math.Max(resultHeight, (int)Math.Ceiling(height * scale - 1e-9));
            if (ratioWidth <= PixelImage.MaxSize && ratioHeight <= PixelImage.MaxSize)
            {
                int extraX = ratioWidth - resultWidth, extraY = ratioHeight - resultHeight;
                left += extraX / 2;
                top += extraY / 2;
                resultWidth = ratioWidth;
                resultHeight = ratioHeight;
            }
            else
            {
                kept = false;
            }
        }
        return new EffectCanvasExpansion(resultWidth, resultHeight, (int)left, (int)top, kept);
    }
}

/// <summary>
/// 레이어 효과(<see cref="LayerEffect"/>) 그리기. 미루는 효과(잔상·<c>deferred</c> 스크립트 — <see cref="IsDeferred"/>)를 뺀 효과는 목록 순서대로 적용하고, 미루는 효과는 그 뒤에 그린다
/// (잔상은 다른 효과가 각 프레임에 적용된 모습을 현재 그림 뒤에 합성한다). 꺼진 효과는 건너뛴다.
/// 모양은 알파가 0이 아닌 픽셀이다. 바깥 외곽선·그림자·반사·터지기·늘었다 줄기는 그림 밖으로 번지므로 <see cref="Render(PixelImage, IReadOnlyList{LayerEffect})"/>는 그만큼(<see cref="Padding"/>)
/// 넓힌 이미지와 원래 그림의 왼쪽 위가 놓인 자리를 돌려준다. 이미지 밖은 투명으로 본다.
/// 그리기 함수는 받은 목록을 프레임 범위(<see cref="LayerEffect.Frames"/>)와 관계없이 그린다 — 프레임 하나를 그릴 때는 부르는 쪽이
/// <see cref="At"/>으로 그 프레임에 입힐 효과만 골라(움직이는 효과는 그 프레임의 진행을 채워) 넘긴다.
/// </summary>
public static class LayerEffects
{
    /// <summary>켜진 효과가 하나라도 있는지(어느 프레임이든).</summary>
    public static bool AnyEnabled(IReadOnlyList<LayerEffect> effects)
    {
        for (int i = 0; i < effects.Count; i++)
            if (effects[i].Enabled) return true;
        return false;
    }

    /// <summary>프레임 <paramref name="frameIndex"/>에 입혀질(켜져 있고 범위 안 — 또는 범위 끝 모습을 이어 가는) 효과가 하나라도 있는지.</summary>
    public static bool AnyActive(IReadOnlyList<LayerEffect> effects, int frameIndex)
    {
        for (int i = 0; i < effects.Count; i++)
            if (effects[i].Enabled && effects[i].ActiveAt(frameIndex)) return true;
        return false;
    }

    /// <summary>
    /// 범위 뒤 칸에 효과 끝 모습 이어 가기(<see cref="AnimatedEffect.HoldEnd"/>): 프레임 <paramref name="frameIndex"/>에서 이어 갈 효과의 목록 자리, 그 효과의 범위 끝 프레임,
    /// 이 프레임의 그림이 범위 끝 프레임과 같은지(<paramref name="sameDrawing"/> — 링크된 셀). 켜져 있고 이어 가기를 켠 움직이는 효과 중 범위가 이 프레임 앞에서 끝난 것 —
    /// 그림이 다르면 옮긴 거리를 알리는 효과(<see cref="CanMovePivot"/>)만. 없으면 null.
    /// 찾은 효과는 범위 끝 프레임의 조건(진행·피벗·다른 프레임·다른 레이어·태그)으로 맞춘 뒤 <see cref="Pin"/>해 이 프레임 목록의 그 자리에 넣는다 —
    /// 같은 그림이면 범위 끝 프레임의 결과를 그대로 다시 그리고, 다른 그림이면 범위 끝에서 옮긴 자리로 그 그림을 옮기기만 한다.
    /// </summary>
    public static List<HeldEnd>? HeldEnds(IReadOnlyList<LayerEffect> effects, int frameIndex, Func<int, int, bool> sameDrawing)
    {
        List<HeldEnd>? held = null;
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i] is not AnimatedEffect { Enabled: true, HoldEnd: true, Frames: { } range } effect || frameIndex <= range.To) continue;
            bool linked = sameDrawing(frameIndex, range.To);
            if (!linked && !CanMovePivot(effect)) continue;
            (held ??= []).Add(new HeldEnd(i, range.To, linked));
        }
        return held;
    }

    /// <summary>
    /// 범위 끝 프레임에 맞춘(<see cref="At"/>의 결과) 효과를 다른 프레임 목록에 넣을 사본: <see cref="At"/>·<see cref="WithScriptLayers"/>·<see cref="WithFrameTag"/>가 다시 맞추지 않는다.
    /// <paramref name="held"/>가 링크된 칸이면 끝 모습 그대로, 아니면 범위 끝 프레임 원본 <paramref name="endSource"/>에서 알린 이동만큼 그림을 옮기는 사본
    /// (<see cref="AnimatedEffect.HeldMoveSource"/>). 링크되지 않았는데 범위 끝 프레임 원본이 없으면 옮길 거리를 모르므로 null(이어 가지 않음).
    /// </summary>
    public static LayerEffect? Pin(LayerEffect resolved, HeldEnd held, PixelImage? endSource)
        => held.Linked ? resolved with { Pinned = true }
            : endSource is not null && resolved is AnimatedEffect animated ? animated with { Pinned = true, HeldMoveSource = endSource }
            : null;

    /// <summary>
    /// 프레임 <paramref name="frameIndex"/>에 입혀질 효과 중 원본 없이 그림을 만드는 효과(<see cref="EffectDefinition.GeneratesContent"/>, 글씨 — 그리고
    /// <c>ctx.frameSource</c>로 다른 프레임을 읽는 스크립트(<see cref="ScriptDefinition.ReadsFrameSources"/>, 변신처럼 빈 사이 프레임을 채움))가 있는지 —
    /// 있으면 셀이 없는 프레임도 빈 그림을 원본으로 그린다.
    /// </summary>
    public static bool GeneratesContent(IReadOnlyList<LayerEffect> effects, int frameIndex)
    {
        for (int i = 0; i < effects.Count; i++)
        {
            var effect = effects[i];
            if (!effect.Enabled || !effect.ActiveAt(frameIndex)) continue;
            if (EffectRegistry.Of(effect) is { GeneratesContent: true } || effect is ScriptEffect script && ScriptDefinition.ReadsFrameSources(script)) return true;
        }
        return false;
    }

    /// <summary>
    /// 켜진 효과 중 다른 프레임 그림을 보는 효과(<see cref="EffectDefinition.UsesOtherFrames"/>, 잔상·<c>ctx.frameSource</c>를 쓰는 스크립트)가 있는지 —
    /// 있을 때만 <see cref="At"/>에 다른 프레임 원본을 넘긴다.
    /// </summary>
    public static bool UsesOtherFrames(IReadOnlyList<LayerEffect> effects)
    {
        for (int i = 0; i < effects.Count; i++)
            if (effects[i].Enabled && EffectRegistry.Of(effects[i]) is { } definition && definition.UsesOtherFrames(effects[i])) return true;
        return false;
    }

    /// <summary>
    /// 레이어 효과 목록이 <paramref name="before"/>에서 <paramref name="after"/>로 바뀔 때 그 레이어 결과가 달라질 수 있는 프레임 번호(프레임 <paramref name="frameCount"/>개 중).
    /// null이면 모든 프레임. 프레임마다 실제로 그릴 목록(<see cref="At"/> — 범위 밖 효과를 빼고 움직이는 효과의 진행을 채움)과 범위 뒤에 이어 가는 끝 모습
    /// (<see cref="AnimatedEffect.HoldEnd"/>)을 비교하므로, 일부 프레임에만 넣거나 고친 효과는 그 프레임만 다시 그린다.
    /// 다만 다른 프레임에 다른 효과를 입힌 그림을 보는 효과(잔상·<c>ctx.renderedFrameSource</c>를 쓰는 미루는 스크립트)가 있으면 순서가 중요하다:
    /// 그 그림은 미루지 않는 효과로만 그리므로, 미루지 않는 효과가 어느 프레임에서든 바뀌었으면 모든 프레임(어느 프레임이 어느 프레임을 볼지 모름),
    /// 미루는 효과만 바뀌었으면 그 프레임만이다. 다른 레이어를 읽는 스크립트처럼 목록 밖에 달린 결과는 부르는 쪽이 따로 다룬다.
    /// </summary>
    public static HashSet<int>? ChangedFrames(IReadOnlyList<LayerEffect> before, IReadOnlyList<LayerEffect> after, int frameCount)
    {
        var frames = new HashSet<int>();
        bool othersChanged = false;
        var beforeOthers = before.Where(e => !IsDeferred(e)).ToArray();
        var afterOthers = after.Where(e => !IsDeferred(e)).ToArray();
        for (int f = 0; f < frameCount; f++)
        {
            if (!SameAt(before, after, f, frameCount)) frames.Add(f);
            if (!othersChanged && !SameAt(beforeOthers, afterOthers, f, frameCount)) othersChanged = true;
        }
        bool readsRendered = before.Concat(after).Any(e => e.Enabled && WantsRenderedFrames(e));
        return othersChanged && readsRendered ? null : frames;
    }

    /// <summary>두 목록이 프레임 <paramref name="frame"/>에서 같은 그림을 그리는지: 그 프레임에 그릴 목록(그리지 않는 것을 뺀)과 이어 가는 끝 모습이 값으로 같은지.</summary>
    private static bool SameAt(IReadOnlyList<LayerEffect> a, IReadOnlyList<LayerEffect> b, int frame, int frameCount)
    {
        if (!new EffectListKey(Drawn(At(a, frame, frameCount))).Equals(new EffectListKey(Drawn(At(b, frame, frameCount))))) return false;
        return HeldAt(a, frame).SequenceEqual(HeldAt(b, frame));

        // 범위가 이 프레임 앞에서 끝나고 끝 모습을 이어 가는 효과(링크 여부는 그림에 달렸으므로 모두 넣어 보수적으로 비교)
        static IEnumerable<LayerEffect> HeldAt(IReadOnlyList<LayerEffect> list, int frame)
            => list.Where(e => e is AnimatedEffect { Enabled: true, HoldEnd: true, Frames: { } r } && frame > r.To);
    }

    /// <summary>
    /// 실제로 그리는 효과만 남긴 목록(<see cref="Apply(PixelImage, IReadOnlyList{LayerEffect}, Rectangle)"/>와 같은 규칙): 꺼진 클리핑 효과는 빼고, 꺼진(범위 밖이라 끈 것 포함)
    /// 기준 효과는 그 뒤에 이어진 클리핑 효과와 함께 뺀다(기준이 없으면 클리핑 효과는 그리지 않음). 범위 효과를 넣고 빼도 다른 프레임 목록이 달라지지 않게.
    /// </summary>
    private static List<LayerEffect> Drawn(IReadOnlyList<LayerEffect> effects)
    {
        var list = new List<LayerEffect>(effects.Count);
        bool skipClipped = false;
        foreach (var e in effects)
        {
            if (e.ClipToPrevious)
            {
                if (e.Enabled && !skipClipped) list.Add(e);
                continue;
            }
            skipClipped = !e.Enabled;
            if (e.Enabled) list.Add(e);
        }
        return list;
    }

    /// <summary>
    /// 켜진 효과 중 다른 레이어나 효과 원본 테두리를 읽는 스크립트 효과(<c>ctx.layer</c> 등, <c>ctx.slice</c> — <see cref="ScriptDefinition.UsesOtherLayers"/>)가
    /// 있는지 — 있으면 이 레이어 결과는 자기 셀·효과 밖(고른 레이어의 셀·효과·이름, 9-slice 테두리)에도 달려 있다.
    /// </summary>
    public static bool UsesOtherLayers(IReadOnlyList<LayerEffect> effects)
    {
        for (int i = 0; i < effects.Count; i++)
            if (effects[i] is ScriptEffect { Enabled: true } script && ScriptDefinition.UsesOtherLayers(script)) return true;
        return false;
    }

    /// <summary>켜진 효과 중 다른 레이어를 읽는 스크립트 효과(<c>ctx.layer</c>·<c>ctx.layerWithEffects</c>·<c>ctx.layerEffects</c>)가 있는지.</summary>
    public static bool ReadsOtherLayers(IReadOnlyList<LayerEffect> effects)
    {
        for (int i = 0; i < effects.Count; i++)
            if (effects[i] is ScriptEffect { Enabled: true } script && ScriptDefinition.ReadsOtherLayers(script)) return true;
        return false;
    }

    /// <summary>
    /// 그릴 효과 목록(<see cref="At"/>의 결과)의 켜진 스크립트 효과 중 다른 레이어나 <c>ctx.slice</c>를 읽거나 <c>transform</c>을 선언한 것에 <paramref name="layers"/>를 채운 사본
    /// (<see cref="ScriptEffect.Layers"/>). <paramref name="layers"/>가 null이거나 바꿀 것이 없으면 <paramref name="effects"/> 그대로.
    /// <paramref name="layers"/>는 <see cref="SpriteProject.ScriptLayersAt"/>로 그 레이어·프레임에 맞춰 얻는다.
    /// </summary>
    public static IReadOnlyList<LayerEffect> WithScriptLayers(IReadOnlyList<LayerEffect> effects, ScriptLayerContext? layers)
    {
        if (layers is null) return effects;
        LayerEffect[]? copy = null;
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i] is not ScriptEffect { Enabled: true, Pinned: false } script || !ScriptDefinition.NeedsLayerContext(script)) continue;
            copy ??= [.. effects];
            copy[i] = script with { Layers = layers };
        }
        return copy ?? effects;
    }

    /// <summary>켜진 효과 중 그 프레임이 든 태그 이름(<c>ctx.frameTag</c> — <see cref="ScriptDefinition.ReadsFrameTag"/>)을 읽는 스크립트 효과가 있는지.</summary>
    public static bool ReadsFrameTag(IReadOnlyList<LayerEffect> effects)
    {
        for (int i = 0; i < effects.Count; i++)
            if (effects[i] is ScriptEffect { Enabled: true } script && ScriptDefinition.ReadsFrameTag(script)) return true;
        return false;
    }

    /// <summary>
    /// 그릴 효과 목록(<see cref="At"/>의 결과)의 켜진 스크립트 효과 중 <c>ctx.frameTag</c>를 읽는 것에 태그 이름 <paramref name="tag"/>를 채운 사본
    /// (<see cref="AnimatedEffect.FrameTag"/>). <paramref name="tag"/>가 비었거나 바꿀 것이 없으면 <paramref name="effects"/> 그대로.
    /// <paramref name="tag"/>는 <see cref="SpriteProject.FrameTagFor"/>로 그 프레임에 맞춰 얻는다.
    /// </summary>
    public static IReadOnlyList<LayerEffect> WithFrameTag(IReadOnlyList<LayerEffect> effects, string tag)
    {
        if (tag.Length == 0) return effects;
        LayerEffect[]? copy = null;
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i] is not ScriptEffect { Enabled: true, Pinned: false } script || !ScriptDefinition.ReadsFrameTag(script)) continue;
            copy ??= [.. effects];
            copy[i] = script with { FrameTag = tag };
        }
        return copy ?? effects;
    }

    /// <summary>
    /// 겹침 규칙(<see cref="ScriptLayerContext"/>): 다른 레이어를 효과까지 그릴 때 그 안에서 건너뛰는 효과 — 다른 레이어를 효과까지 입혀 읽는 스크립트 효과를 끈 목록
    /// (꺼진 효과와 같이 건너뛰므로 그 효과에 맞춰 자르던 효과도 함께 빠진다). 바꿀 것이 없으면 <paramref name="effects"/> 그대로.
    /// </summary>
    internal static IReadOnlyList<LayerEffect> WithoutRenderedLayerReaders(IReadOnlyList<LayerEffect> effects)
    {
        static bool Reads(LayerEffect e) => e is ScriptEffect { Enabled: true } script && ScriptDefinition.ReadsRenderedLayers(script);
        return effects.Any(Reads) ? [.. effects.Select(e => Reads(e) ? e with { Enabled = false } : e)] : effects;
    }

    /// <summary>
    /// 프레임 <paramref name="frameIndex"/>(프레임 <paramref name="frameCount"/>개 중)에 그릴 효과: 범위 밖 효과를 빼고(순서 그대로, 꺼진 효과도 남음 — 그리기가 건너뜀),
    /// 움직이는 효과(<see cref="AnimatedEffect"/>)는 그 프레임의 진행과 <paramref name="pivot"/>(효과 원본 왼쪽 위 기준 px), 다른 프레임 원본
    /// <paramref name="frameSource"/>(프레임 번호 → 그 프레임 효과 원본, 잔상용 — <see cref="AnimatedEffect.FrameSource"/>)를 채운 사본으로 바꾼다.
    /// 움직이는 색 그라데이션이 있는 다른 효과도 범위 안 진행을 채운 사본으로 바꾼다.
    /// 바꿀 것이 없으면 <paramref name="effects"/> 그대로(복사 없음). <paramref name="cache"/>가 있으면 잔상용으로 그린 앞 프레임 그림을 다시 쓴다.
    /// </summary>
    public static IReadOnlyList<LayerEffect> At(IReadOnlyList<LayerEffect> effects, int frameIndex, int frameCount, PointF? pivot = null,
        Func<int, PixelImage?>? frameSource = null, Func<int, PointF?>? framePivot = null, EffectRenderCache? cache = null)
        => Resolve(effects, frameIndex, frameCount, pivot, frameSource, inRangeOnly: true, framePivot, cache);

    /// <summary>
    /// 프레임 범위와 관계없이 모든 효과를 프레임 <paramref name="frameIndex"/>로 움직인 목록(범위 밖이면 가까운 끝의 모습) — 효과 창 미리보기용.
    /// </summary>
    public static IReadOnlyList<LayerEffect> Animate(IReadOnlyList<LayerEffect> effects, int frameIndex, int frameCount, PointF? pivot = null,
        Func<int, PixelImage?>? frameSource = null, Func<int, PointF?>? framePivot = null, EffectRenderCache? cache = null)
        => Resolve(effects, frameIndex, frameCount, pivot, frameSource, inRangeOnly: false, framePivot, cache);

    /// <summary>
    /// 목록 자리와 관계없이 다른 효과를 모두 입힌 뒤에 그리는 효과(미루는 효과): 잔상과 <c>deferred: true</c>로 선언한 실행할 수 있는 스크립트 효과.
    /// 미루는 효과끼리는 목록 차례로, 클리핑되지 않은 것을 먼저 그리고 클리핑된 것(기준 효과가 있을 때만)을 그 뒤에 그린다(<see cref="Apply(PixelImage, IReadOnlyList{LayerEffect}, Rectangle)"/>).
    /// 다른 프레임에 다른 효과를 입힌 그림(<see cref="AnimatedEffect.RenderedFrameSource"/>)은 미루지 않는 효과만으로 그린다.
    /// </summary>
    public static bool IsDeferred(LayerEffect effect)
        => effect is AfterimageEffect || effect is ScriptEffect script && ScriptDefinition.IsDeferred(script);

    // 다른 프레임에 다른 효과를 입힌 그림을 받는 미루는 효과: 잔상과 ctx.renderedFrameSource를 쓰는 미루는 스크립트
    private static bool WantsRenderedFrames(LayerEffect effect)
        => effect is AfterimageEffect || effect is ScriptEffect script && ScriptDefinition.IsDeferred(script) && ScriptDefinition.ReadsRenderedFrames(script);

    private static IReadOnlyList<LayerEffect> Resolve(IReadOnlyList<LayerEffect> effects, int frameIndex, int frameCount, PointF? pivot,
        Func<int, PixelImage?>? frameSource, bool inRangeOnly, Func<int, PointF?>? framePivot = null, EffectRenderCache? cache = null)
    {
        bool preservePositions = inRangeOnly && effects.Any(e => e.ClipToPrevious);
        Func<int, PixelImage, (PixelImage Image, int OffsetX, int OffsetY)>? rendered = null;
        if (frameSource is not null && effects.Any(e => e.Enabled && !e.Pinned && WantsRenderedFrames(e) && (!inRangeOnly || e.AppliesTo(frameIndex)))
            && effects.Any(e => e.Enabled && !IsDeferred(e)))
        {
            // 다른 프레임 모습에는 이 프레임에만 넣은 끝 모습(Pin한 효과)을 넣지 않는다
            var others = effects.Where(e => !IsDeferred(e) && !e.Pinned).ToArray();
            rendered = (f, raw) =>
            {
                var previous = At(others, f, frameCount, framePivot?.Invoke(f) ?? pivot);
                var padding = Padding(others, raw.Width, raw.Height);
                return cache is null
                    ? Render(raw, previous, padding)
                    : cache.Ghost(new CacheKey("ghost", raw, f, new EffectListKey(previous), padding), hooks => Render(raw, previous, padding, hooks));
            };
        }
        List<LayerEffect>? list = null;
        for (int i = 0; i < effects.Count; i++)
        {
            var e = effects[i];
            // Pin한 효과(범위 끝 프레임에 맞춘 끝 모습 — HeldEnds)는 다시 맞추지 않고 그대로
            LayerEffect? r = e.Pinned ? e : inRangeOnly && !e.AppliesTo(frameIndex)
                ? preservePositions ? e with { Enabled = false } : null
                : e is AnimatedEffect animated && WantsRenderedFrames(e)
                    ? animated.AtFrame(frameIndex, frameCount, pivot, frameSource) with
                    {
                        RenderedFrameSource = e.ClipToPrevious && rendered is not null
                            ? ClippedGhostSource(effects, i, frameCount, framePivot, pivot, cache)
                            : rendered,
                    }
                    : e is AnimatedEffect other ? other.AtFrame(frameIndex, frameCount, pivot, e is ScriptEffect ? frameSource : null) : e;
            if (r is { Enabled: true } && r is not AnimatedEffect && r.HasAnimatedColorGradient())
            {
                var (from, to) = r.Frames is { } range ? (range.From, range.To) : (0, Math.Max(0, frameCount - 1));
                r = r with { GradientTime = Math.Clamp((double)(frameIndex - from) / Math.Max(1, to - from), 0, 1) };
            }
            if (list is null && !ReferenceEquals(r, e))
            {
                list = new List<LayerEffect>(effects.Count);
                for (int k = 0; k < i; k++) list.Add(effects[k]);
            }
            if (list is not null && r is not null) list.Add(r);
        }
        return list ?? effects;
    }

    private static Func<int, PixelImage, (PixelImage Image, int OffsetX, int OffsetY)>? ClippedGhostSource(
        IReadOnlyList<LayerEffect> effects, int index, int frameCount, Func<int, PointF?>? framePivot, PointF? pivot, EffectRenderCache? cache)
    {
        int anchor = index - 1;
        while (anchor >= 0 && effects[anchor].ClipToPrevious) anchor--;
        if (anchor < 0 || IsDeferred(effects[anchor])) return null;
        var group = effects.Take(anchor + 1).Where(e => !IsDeferred(e)).ToArray();
        var before = group[..^1];
        return (frame, raw) =>
        {
            var framePosition = framePivot?.Invoke(frame) ?? pivot;
            var padding = Padding(group, raw.Width, raw.Height);
            var resolved = At(group, frame, frameCount, framePosition);
            var prefix = At(before, frame, frameCount, framePosition);
            (PixelImage Image, int OffsetX, int OffsetY) Ghost(EffectRunHooks? hooks)
            {
                var (image, dx, dy) = Render(raw, resolved, padding, hooks);
                if (ReferenceEquals(image, raw))
                    return (new PixelImage(raw.Width, raw.Height), 0, 0);
                var (prior, _, _) = Render(raw, prefix, padding, hooks);
                for (int i = 0; i < image.Pixels.Length; i++)
                    if (image.Pixels[i] == prior.Pixels[i]) image.Pixels[i] = Color32.Transparent;
                return (image, dx, dy);
            }
            return cache is null
                ? Ghost(null)
                : cache.Ghost(new CacheKey("clipped-ghost", raw, frame, new EffectListKey(resolved), new EffectListKey(prefix), padding), Ghost);
        };
    }

    /// <summary>
    /// 영구 적용할 효과 번호(목록 순서): 고른 효과(꺼져 있어도)와 그보다 위(앞)의 켜진 효과 모두.
    /// 미루는 효과(잔상 등 — <see cref="IsDeferred"/>)를 고르면 앞뒤의 켜진 효과까지 구워야 각 프레임의 완성된 모습이 잔상에도 남는다. 고른 것이 없으면 빈 목록.
    /// 모르는 효과(<see cref="MissingEffect"/>)는 그리지 않으므로 굽지 않고 목록에 남긴다.
    /// </summary>
    public static IReadOnlyList<int> BakeSet(IReadOnlyList<LayerEffect> effects, IEnumerable<int> selected)
    {
        var chosen = selected.Where(i => i >= 0 && i < effects.Count).ToHashSet();
        if (chosen.Count == 0) return [];
        var group = new HashSet<int>();
        foreach (int selectedIndex in chosen)
        {
            int first = selectedIndex;
            while (first > 0 && effects[first].ClipToPrevious) first--;
            int lastInGroup = first;
            while (lastInGroup + 1 < effects.Count && effects[lastInGroup + 1].ClipToPrevious) lastInGroup++;
            for (int i = first; i <= lastInGroup; i++) group.Add(i);
        }
        int last = chosen.Any(i => IsDeferred(effects[i])) ? effects.Count - 1 : group.Max();
        return Enumerable.Range(0, last + 1).Where(i => effects[i] is not MissingEffect && (group.Contains(i) || effects[i].Enabled)).ToList();
    }

    /// <summary>
    /// <paramref name="width"/>×<paramref name="height"/> 그림에 켜진 효과들이 그림 밖으로 넓힐 수 있는 최대 여백(차례대로 쌓임: 외곽선 뒤 그림자면 외곽선까지 그림자가 진다).
    /// 프레임 범위·진행은 보지 않으므로 어느 프레임의 효과 묶음 여백보다도 작지 않다(효과를 빼면 여백은 줄기만 함) — 모든 프레임 같은 크기로 넓힐 때 쓴다.
    /// 효과마다 그 정의의 여백 함수(<see cref="EffectDefinition.Padding"/>)에 그때까지 넓힌 크기를 넘겨 더한다. 클리핑된 효과도 넓힌다(기준 층에서 그린 결과는 기준 픽셀 밖으로 번짐).
    /// 모르는 효과는 여백이 없다.
    /// 넓힌 크기가 <see cref="PixelImage.MaxSize"/>를 넘는 축은 여백 없이(그 축은 이미지 끝에서 잘림).
    /// </summary>
    public static EffectPadding Padding(IReadOnlyList<LayerEffect> effects, int width, int height)
    {
        int l = 0, t = 0, r = 0, b = 0;
        foreach (var e in effects)
        {
            if (!e.Enabled || EffectRegistry.Of(e) is not { } definition) continue;
            var add = definition.Padding(e, width + l + r, height + t + b);
            l += add.Left;
            t += add.Top;
            r += add.Right;
            b += add.Bottom;
        }
        var p = new EffectPadding(l, t, r, b);
        if (width + p.Left + p.Right > PixelImage.MaxSize) p = p with { Left = 0, Right = 0 };
        if (height + p.Top + p.Bottom > PixelImage.MaxSize) p = p with { Top = 0, Bottom = 0 };
        return p;
    }

    /// <summary>
    /// <paramref name="padding"/>을 넓혀 셀 자리 <paramref name="cel"/>(그리는 그림 좌표)에서 그림 전체(0, 0, <paramref name="area"/>)까지 덮게 한다(줄이지는 않음).
    /// 자리 있는 레이어(부위·3D 오브젝트)에 다른 레이어를 읽는 효과가 있을 때 — 일반 레이어처럼 캔버스 전체를 보고 거기까지 그리게.
    /// </summary>
    public static EffectPadding Covering(EffectPadding padding, Rectangle cel, Size area)
        => new(Math.Max(padding.Left, cel.Left), Math.Max(padding.Top, cel.Top),
            Math.Max(padding.Right, area.Width - cel.Right), Math.Max(padding.Bottom, area.Height - cel.Bottom));

    /// <summary>
    /// 효과를 입힌 그림. 켜진 효과가 없으면 <paramref name="source"/> 그대로(복사 없음, 위치 0,0).
    /// 있으면 여백만큼 넓힌 새 이미지와, 원래 그림 왼쪽 위를 기준으로 그 이미지의 왼쪽 위 위치(여백만큼 음수)를 돌려준다.
    /// </summary>
    public static (PixelImage Image, int OffsetX, int OffsetY) Render(PixelImage source, IReadOnlyList<LayerEffect> effects)
        => Render(source, effects, Padding(effects, source.Width, source.Height));

    /// <summary>
    /// 여백을 정해 두고 효과를 입힌 그림(<paramref name="padding"/>은 <paramref name="effects"/>의 여백 이상 — 프레임마다 효과가 달라도 같은 크기로).
    /// 여백이 없고 켜진 효과도 없으면 <paramref name="source"/> 그대로(복사 없음, 위치 0,0).
    /// </summary>
    public static (PixelImage Image, int OffsetX, int OffsetY) Render(PixelImage source, IReadOnlyList<LayerEffect> effects, EffectPadding padding)
        => Render(source, effects, padding, null);

    /// <summary>
    /// <see cref="Render(PixelImage, IReadOnlyList{LayerEffect}, EffectPadding)"/>를 레이어 <paramref name="owner"/>의 효과로 그린다: 효과마다 <paramref name="cancel"/>을 확인하고
    /// 스크립트 효과 실패를 그 레이어에 기록한다(<see cref="Scripting.ScriptEffectRuntime"/>). 결과 그림은 같다.
    /// </summary>
    public static (PixelImage Image, int OffsetX, int OffsetY) Render(PixelImage source, IReadOnlyList<LayerEffect> effects, EffectPadding padding,
        Layer? owner, CancellationToken cancel)
        => Render(source, effects, padding, new EffectRunHooks { Cancellation = cancel, Owner = owner });

    /// <inheritdoc cref="Render(PixelImage, IReadOnlyList{LayerEffect}, EffectPadding)"/>
    internal static (PixelImage Image, int OffsetX, int OffsetY) Render(PixelImage source, IReadOnlyList<LayerEffect> effects, EffectPadding padding,
        EffectRunHooks? hooks)
    {
        if (padding.IsNone && !AnyEnabled(effects)) return (source, 0, 0);
        var (image, x, y, _) = RenderMoves(source, effects, padding, hooks);
        return (image, x, y);
    }

    /// <summary>
    /// <see cref="Render(PixelImage, IReadOnlyList{LayerEffect}, EffectPadding)"/>와 같은 그림과, 피벗 같이 옮기기가 켜진 효과들이 그림을 옮겼다고 알린 거리의 합
    /// (<see cref="PivotShift"/>와 같은 값 — 굽기에서 그 거리만큼 그림 대신 부위 위치를 옮길 때 쓴다).
    /// </summary>
    internal static (PixelImage Image, int OffsetX, int OffsetY, PointF Shift) RenderWithShift(PixelImage source, IReadOnlyList<LayerEffect> effects, EffectPadding padding)
    {
        if (padding.IsNone && !AnyEnabled(effects)) return (source, 0, 0, PointF.Empty);
        var (image, x, y, moves) = RenderMoves(source, effects, padding, null);
        return (image, x, y, moves.Shift);
    }

    /// <summary>여백을 넓혀 다시 그리는 최대 횟수(넓힌 자리에서 효과가 더 멀리 옮길 수 있음 — 경로 레이어가 더 보이는 등).</summary>
    private const int MaxGrowPasses = 3;

    /// <summary>
    /// 여백을 넣어 효과를 입히고, 효과가 알린 이동(<c>ctx.movePivot</c>·흔들기 등)으로 그림이 여백보다 멀리 옮겨 갔으면 그 방향 여백을 이동 거리만큼 넓혀
    /// 다시 그린다(옮겨 간 그림이 잘리지 않게 — 넓힐 필요가 없으면 한 번). 이동을 알리지 않는 효과는 정한 여백 그대로다.
    /// 돌려주는 위치는 실제로 쓴 여백 기준이다(넓혔으면 정한 여백보다 크다).
    /// </summary>
    private static (PixelImage Image, int OffsetX, int OffsetY, EffectMoves Moves) RenderMoves(PixelImage source, IReadOnlyList<LayerEffect> effects,
        EffectPadding padding, EffectRunHooks? hooks)
    {
        bool wasRepeating = hooks?.Repeating ?? false;
        try
        {
            for (int pass = 0; ; pass++)
            {
                var image = new PixelImage(source.Width + padding.Left + padding.Right, source.Height + padding.Top + padding.Bottom);
                image.Blit(source, padding.Left, padding.Top);
                var moves = Apply(image, effects, new Rectangle(padding.Left, padding.Top, source.Width, source.Height), hooks);
                if (pass == MaxGrowPasses || GrownFor(padding, moves, source.Width, source.Height) is not { } grown)
                    return (image, -padding.Left, -padding.Top, moves);
                padding = grown;
                if (hooks is not null) hooks.Repeating = true;
            }
        }
        finally
        {
            if (hooks is not null) hooks.Repeating = wasRepeating;
        }
    }

    /// <summary>
    /// 알린 이동이 여백보다 먼 방향만 여백을 이동 거리만큼 더 넓힌 여백(넓힐 방향이 없거나 이미지 최대 크기를 넘으면 null).
    /// 여백은 효과가 정한 그림 크기·번짐을 담고 있으므로 이동 거리를 그 위에 더한다.
    /// </summary>
    private static EffectPadding? GrownFor(EffectPadding padding, EffectMoves moves, int width, int height)
    {
        static int Need(float distance) => distance > 0 ? (int)Math.Ceiling(distance) : 0;
        int left = Need(-moves.MinX), right = Need(moves.MaxX), top = Need(-moves.MinY), bottom = Need(moves.MaxY);
        var grown = new EffectPadding(
            left > padding.Left ? padding.Left + left : padding.Left,
            top > padding.Top ? padding.Top + top : padding.Top,
            right > padding.Right ? padding.Right + right : padding.Right,
            bottom > padding.Bottom ? padding.Bottom + bottom : padding.Bottom);
        if (grown == padding) return null;
        if (width + grown.Left + grown.Right > PixelImage.MaxSize || height + grown.Top + grown.Bottom > PixelImage.MaxSize) return null;
        return grown;
    }

    /// <summary>효과를 입힌 그림을 원래 크기로 자른 것(밖으로 번진 부분은 버림). 켜진 효과가 없으면 <paramref name="source"/> 그대로.</summary>
    public static PixelImage RenderClipped(PixelImage source, IReadOnlyList<LayerEffect> effects)
    {
        if (!AnyEnabled(effects)) return source;
        var (image, x, y) = Render(source, effects);
        return image.Crop(new Rectangle(-x, -y, source.Width, source.Height));
    }

    /// <summary>
    /// 켜진 효과를 차례로 <paramref name="image"/>에 바로 입힌다(크기는 그대로 — 번질 자리는 부르는 쪽이 미리 넓혀 둔다).
    /// <paramref name="source"/> = 효과 원본(셀, 그룹이면 캔버스)이 이 이미지 안에 놓인 자리: 터지기의 조각 격자·무작위와 직접 중심·피벗의 기준이다.
    /// <para>
    /// 클리핑(<see cref="LayerEffect.ClipToPrevious"/>): 앞의 클리핑되지 않은 효과(기준 효과)가 바꾼 픽셀만 담은 층(기준 층 — 나머지는 투명)이 따로 그려졌다고 보고,
    /// 클리핑된 효과는 그 층만 있는 그림에 그린다(결과는 기준 픽셀 밖으로도 번진다 — 빗방울에서 피어오르는 불꽃). 이어진 클리핑 효과는 앞 클리핑 효과가 고친 층을 받는다.
    /// 고친 층은 기준 효과 전 그림(기준 효과가 투명하게 지운 자리는 투명) 위에 얹고, 층이 기준 층과 같은 픽셀은 기준 효과를 입힌 그림 그대로다(<see cref="ClipGroup"/>).
    /// </para>
    /// <para>
    /// 피벗 같이 옮기기: 켜진 효과가 그림을 옮겼다고 알리면(<see cref="EffectDefinition.Render"/>의 결과 — 스크립트의 <c>ctx.movePivot</c>) 그 효과의
    /// <see cref="LayerEffect.MovePivot"/>가 켜져 있을 때 그 거리를 쌓아 두고, 뒤에 그리는 효과는 모두 피벗(<see cref="AnimatedEffect.PivotPoint"/>, 없으면 원본 가운데)에 쌓인 거리를 더해 그린다.
    /// 클리핑된 효과는 쌓인 거리만큼 옮긴 피벗으로 그리지만 자기 이동은 쌓지 않는다(기준 층만 옮기므로 — 옮겨 간 범위는 여백 넓히기에 센다). 미루는 효과는 미루지 않는 효과를 모두 그린 뒤의
    /// 거리로 그리고, 클리핑되지 않은 미루는 효과의 이동은 그 뒤에 그리는 미루는 효과에 더한다. 아무 효과도 알리지 않으면 피벗은 그대로(결과도 그대로)다.
    /// </para>
    /// </summary>
    public static void Apply(PixelImage image, IReadOnlyList<LayerEffect> effects, Rectangle source) => Apply(image, effects, source, null);

    /// <summary>
    /// <see cref="Apply(PixelImage, IReadOnlyList{LayerEffect}, Rectangle)"/>에 <paramref name="hooks"/>를 끼운 것: 효과마다 취소를 확인하고,
    /// 켜진 효과(잔상 포함) 하나가 끝날 때마다 알리며, 중간 결과 열쇠가 있으면 효과 1~k까지의 결과를 캐시에서 꺼내 k+1번째부터 계산하고
    /// 새로 계산한 중간 결과를 담는다. 결과 그림은 끼우지 않았을 때와 같다. 돌려주는 값은 모든 효과를 그린 뒤까지 알린 이동(쌓인 피벗 이동 — <see cref="PivotShift"/>,
    /// 그림이 옮겨 간 범위).
    /// </summary>
    internal static EffectMoves Apply(PixelImage image, IReadOnlyList<LayerEffect> effects, Rectangle source, EffectRunHooks? hooks)
    {
        var cancel = hooks?.Cancellation ?? CancellationToken.None;
        var done = hooks is { Repeating: false } ? hooks.EffectDone : null;
        var checkpoints = EffectCheckpoints.For(image, effects, source, hooks);
        // 3D 오브젝트 레이어: transform 스크립트의 변형을 목록 차례로 모아 모델을 다시 그린 그림에서 시작한다(다른 효과보다 먼저 — 그 효과 자리의 render는 그대로).
        // 그 그림은 효과 1~k의 중간 결과 열쇠에 담기지 않으므로 중간 결과 캐시는 쓰지 않는다
        if (RedrawModel(image, effects, source, hooks)) checkpoints = null;
        // 앞 효과가 알린 이동(피벗 같이 옮기기는 뒤 효과의 피벗에 더하고, 그림이 옮겨 간 범위는 여백 넓히기에 쓴다). 중간 결과를 꺼내면 그 자리까지의 것도 같이 꺼낸다
        var moves = default(EffectMoves);
        int start = checkpoints?.Restore(image, out moves) ?? 0;
        // 미루는 효과(잔상·deferred 스크립트)는 효과마다 한 번 가린다(스크립트는 해석 결과를 찾는다)
        Span<bool> deferred = effects.Count <= 256 ? stackalloc bool[effects.Count] : new bool[effects.Count];
        for (int i = 0; i < deferred.Length; i++) deferred[i] = IsDeferred(effects[i]);
        // 미루는 클리핑 효과는 끝에 그리므로 그 기준 층을 같이 둔다
        List<(LayerEffect Effect, ClipGroup Clip)>? clippedDeferred = null;
        ClipGroup? clip = null;
        // 만든 클리핑 묶음(빌린 배열을 끝에서 돌려준다 — 중간에 취소·오류로 나가면 돌려주지 않고 버린다)
        List<ClipGroup>? groups = null;
        for (int index = start; index < effects.Count; index++)
        {
            cancel.ThrowIfCancellationRequested();
            var effect = effects[index];
            if (deferred[index])
            {
                if (effect.ClipToPrevious && effect.Enabled && clip is not null)
                    (clippedDeferred ??= []).Add((effect, clip));
                if (!effect.ClipToPrevious) clip = null;
                continue;
            }
            // 꺼진 효과와 모르는 효과(그리지 않음)는 건너뛴다. 정의는 효과마다 한 번 찾는다.
            if (!effect.Enabled || EffectRegistry.Of(effect) is not { } definition)
            {
                if (!effect.ClipToPrevious) clip = null;
                continue;
            }
            if (effect.ClipToPrevious)
            {
                if (clip is not null)
                {
                    var moved = RenderOne(definition, clip.Layer, Shifted(effect, moves.Shift, source), source, hooks);
                    moves = moves.Reach(moved);
                    clip.Show(image.Pixels);
                }
                checkpoints?.Store(index, image, moves);
                done?.Invoke(image);
                continue;
            }

            // 이어진 클리핑 효과 중 켜진 것이 있을 때만 기준 효과 전 그림을 남긴다(모두 꺼져 있으면 묶음을 쓰지 않으므로 결과는 같다)
            Color32[]? anchorBefore = null;
            if (HasClippedFollower(effects, index))
            {
                anchorBefore = ArrayPool<Color32>.Shared.Rent(image.Pixels.Length);
                image.Pixels.AsSpan().CopyTo(anchorBefore);
            }
            var reported = RenderOne(definition, image, Shifted(effect, moves.Shift, source), source, hooks);
            moves = moves.Add(reported, effect.MovePivot);
            clip = anchorBefore is null ? null : new ClipGroup(anchorBefore, image);
            if (clip is not null) (groups ??= []).Add(clip);
            checkpoints?.Store(index, image, moves);
            done?.Invoke(image);
        }
        // 미루는 효과는 다른 효과가 각 프레임에 적용된 모습 뒤에 합성한다. 목록 위치로 현재 프레임의 움직임을 다시 입히지 않는다.
        int ghosts = 0;
        for (int index = 0; index < effects.Count; index++)
            if (deferred[index] && effects[index] is { Enabled: true, ClipToPrevious: false } effect)
            {
                cancel.ThrowIfCancellationRequested();
                var reported = RenderDeferred(image, Shifted(effect, moves.Shift, source), source, hooks);
                moves = moves.Add(reported, effect.MovePivot);
                ghosts++;
                done?.Invoke(image);
            }
        if (clippedDeferred is not null)
            foreach (var (effect, group) in clippedDeferred)
            {
                cancel.ThrowIfCancellationRequested();
                // 기준 층만 있는 그림에 그리고(다른 프레임 모습도 기준 층만 — ClippedGhostSource) 다 그린 그림 위에 얹는다
                var layer = group.NewLayer();
                moves = moves.Reach(RenderDeferred(layer, Shifted(effect, moves.Shift, source), source, hooks));
                group.ShowOver(image.Pixels, layer.Pixels);
                ghosts++;
                done?.Invoke(image);
            }
        if (done is not null)
            // 기준 효과 영역이 없어 건너뛴 클리핑된 미루는 효과도 끝낸 것으로 센다
            for (int index = 0; index < effects.Count; index++)
                if (deferred[index] && effects[index].Enabled && --ghosts < 0) done(image);
        if (groups is not null)
            foreach (var group in groups) group.Return();
        return moves;
    }

    // index 바로 뒤에 이어진 클리핑 효과(ClipToPrevious) 중 켜진 것이 있는지 — 있으면 그 효과들이 기준 효과의 묶음을 쓴다
    private static bool HasClippedFollower(IReadOnlyList<LayerEffect> effects, int index)
    {
        for (int i = index + 1; i < effects.Count && effects[i].ClipToPrevious; i++)
            if (effects[i].Enabled) return true;
        return false;
    }

    /// <summary>
    /// 켜진 스크립트 효과 중 <c>transform</c>을 선언하고 3D 모델을 받은 것(<see cref="ScriptLayerContext.Model"/>)이 있으면, 그 프레임의 변형에서 시작해 효과 차례대로
    /// <c>transform</c>을 거친 변형으로 모델을 <paramref name="image"/> 전체(여백 포함, 원본 셀은 <paramref name="source"/> 자리)에 다시 그린다. 변형이 그대로면 그리지 않고 false.
    /// 실패한 <c>transform</c>은 그 효과만 건너뛴다(<see cref="Scripting.ScriptEffectRuntime.Transform"/>).
    /// </summary>
    private static bool RedrawModel(PixelImage image, IReadOnlyList<LayerEffect> effects, Rectangle source, EffectRunHooks? hooks)
    {
        ScriptModelLayer? model = null;
        var pose = Scene3D.ModelTransform.Identity;
        var cancel = hooks?.Cancellation ?? CancellationToken.None;
        for (int i = 0; i < effects.Count; i++)
        {
            if (effects[i] is not ScriptEffect { Enabled: true, Layers.Model: { } m } script || !ScriptDefinition.TransformsModel(script)) continue;
            if (model is null) (model, pose) = (m, m.Pose);
            pose = Scripting.ScriptEffectRuntime.Transform(script, pose, hooks?.Owner, cancel) ?? pose;
        }
        if (model is null || pose == model.Pose && model.CelIsRender || source.Size != model.Size) return false;
        var area = new Rectangle(-source.X, -source.Y, image.Width, image.Height);
        image.CopyFrom(model.Object.Expand(model.Size, area).RenderFrame(pose, area.Size, cancel));
        return true;
    }

    /// <summary>
    /// 효과가 그림을 옮긴 거리를 알릴 수 있는지(<see cref="EffectDefinition.MayMovePivot"/> — 흔들기·둥실둥실, 원문에 <c>ctx.movePivot</c>이 있는 실행할 수 있는 스크립트).
    /// 아니면 피벗 같이 옮기기(<see cref="LayerEffect.MovePivot"/>)가 아무 일도 하지 않으므로 설정 화면에 그 줄을 보이지 않는다.
    /// </summary>
    public static bool CanMovePivot(LayerEffect effect) => EffectRegistry.Of(effect) is { } definition && definition.MayMovePivot(effect);

    /// <summary>
    /// 켜진 효과 중 그림을 옮긴 거리를 알릴 수 있고(<see cref="EffectDefinition.MayMovePivot"/>) 피벗 같이 옮기기(<see cref="LayerEffect.MovePivot"/>)가 켜진,
    /// 클리핑되지 않은 효과가 있는지 — 없으면 피벗 이동은 늘 0이라 <see cref="PivotShift"/>가 효과를 그리지 않는다.
    /// </summary>
    public static bool MayMovePivot(IReadOnlyList<LayerEffect> effects)
    {
        for (int i = 0; i < effects.Count; i++)
            if (effects[i] is { Enabled: true, MovePivot: true, ClipToPrevious: false } e && EffectRegistry.Of(e) is { } definition && definition.MayMovePivot(e))
                return true;
        return false;
    }

    /// <summary>
    /// 효과 목록(<see cref="At"/>의 결과 — 그 프레임에 맞춘 것)을 <paramref name="source"/>에 입혔을 때 끝에 쌓인 피벗 이동(px): 피벗 같이 옮기기가 켜진 효과들이 알린 거리의 합
    /// (<see cref="Apply(PixelImage, IReadOnlyList{LayerEffect}, Rectangle)"/>와 같은 규칙). 캔버스가 피벗 표시를 효과가 옮긴 자리에 그릴 때 쓴다.
    /// 알릴 수 있는 효과가 없으면(<see cref="MayMovePivot"/>) 그리지 않고 0. 그리므로 효과 하나 그리기만큼 걸린다.
    /// </summary>
    public static PointF PivotShift(PixelImage source, IReadOnlyList<LayerEffect> effects, CancellationToken cancel = default)
    {
        if (!MayMovePivot(effects)) return PointF.Empty;
        // 그리는 것과 같이 옮겨 간 만큼 넓혀서(좁은 여백에서 잘린 경로 등으로 이동이 달라지지 않게)
        return RenderMoves(source, effects, Padding(effects, source.Width, source.Height), new EffectRunHooks { Cancellation = cancel }).Moves.Shift;
    }

    // 미루는 효과 하나: 잔상은 잔상 렌더러, 스크립트는 효과 정의의 렌더러(실패 기록·알림 포함). 알린 이동(px)을 돌려준다
    private static PointF RenderDeferred(PixelImage image, LayerEffect effect, Rectangle source, EffectRunHooks? hooks)
    {
        if (effect is AfterimageEffect after)
        {
            AfterimageRender.Apply(image, after, source);
            return PointF.Empty;
        }
        return EffectRegistry.Of(effect) is { } definition ? RenderOne(definition, image, effect, source, hooks) : PointF.Empty;
    }

    /// <summary>
    /// 효과 하나를 입히고 알린 이동(px)을 돌려준다. 링크되지 않은 범위 뒤 칸에 끝 모습의 자리만 이어 가는 사본(<see cref="AnimatedEffect.HeldMoveSource"/>)이면
    /// 범위 끝 프레임 원본에 그 효과를 입혀 알린 이동만 재고, <paramref name="image"/>는 그 거리(가까운 정수 px)만큼 옮기기만 한다 — 알린 이동은 그대로 돌려준다.
    /// 잴 때도 이 그림과 같은 여백으로 넓힌 자리에 원본을 둔다 — 다른 레이어(경로 등)를 원본 자리에 맞춰 읽는 효과는 넓힌 자리까지 보고 거리를 정하므로
    /// 여백 없이 재면 범위 끝 프레임과 다른(대개 0) 거리를 알린다.
    /// </summary>
    private static PointF RenderOne(EffectDefinition definition, PixelImage image, LayerEffect effect, Rectangle source, EffectRunHooks? hooks)
    {
        if (effect is not AnimatedEffect { HeldMoveSource: { } end }) return definition.Render(image, effect, source, hooks);
        var area = new PixelImage(end.Width + image.Width - source.Width, end.Height + image.Height - source.Height);
        area.Blit(end, source.X, source.Y);
        var moved = definition.Render(area, effect, new Rectangle(source.X, source.Y, end.Width, end.Height), hooks);
        ShakeRender.Shift(image, (int)Math.Floor(moved.X + 0.5), (int)Math.Floor(moved.Y + 0.5));
        return moved;
    }

    /// <summary>
    /// 앞 효과가 알린 이동 <paramref name="shift"/>만큼 피벗을 옮긴 사본(피벗이 있는 움직이는 효과만 — 피벗이 없으면 원본 가운데에서 옮긴다).
    /// 옮길 것이 없으면 <paramref name="effect"/> 그대로.
    /// </summary>
    private static LayerEffect Shifted(LayerEffect effect, PointF shift, Rectangle source)
    {
        if (shift.IsEmpty || effect is not AnimatedEffect animated) return effect;
        var pivot = animated.PivotPoint ?? new PointF(source.Width / 2f, source.Height / 2f);
        return animated with { PivotPoint = new PointF(pivot.X + shift.X, pivot.Y + shift.Y) };
    }

    /// <summary>
    /// 클리핑 묶음 하나(<see cref="Apply(PixelImage, IReadOnlyList{LayerEffect}, Rectangle)"/>): 기준 효과가 바꾼 픽셀(기준 층 — 나머지는 투명),
    /// 그 아래 그림(기준 효과 전 그림 — 기준 효과가 투명하게 지운 자리는 투명: 지운 원본이 되살아나지 않게)과 기준 효과를 입힌 그림.
    /// 클리핑된 효과는 <see cref="Layer"/>(처음엔 기준 층)를 차례로 고치고, <see cref="Show"/>가 그 층을 아래 그림 위에 얹는다.
    /// </summary>
    private sealed class ClipGroup
    {
        // 크기를 모르므로 한 줄로 보고 같은 길이 토막으로 나눠 돈다
        private const int Chunk = 4096;
        private readonly int _width, _height;
        // 빌린 배열(ArrayPool — 앞의 _width×_height칸만 씀). Apply가 끝나면 Return으로 돌려준다
        private readonly bool[] _changed;
        private readonly Color32[] _under, _anchored;
        private PixelImage? _layer;

        /// <summary>
        /// <paramref name="before"/> = 기준 효과 전 그림(<see cref="ArrayPool{T}"/>에서 빌린 배열 — 묶음이 가져가 아래 그림으로 고치고 <see cref="Return"/>에서 돌려줌),
        /// <paramref name="anchored"/> = 기준 효과를 입힌 그림.
        /// </summary>
        public ClipGroup(Color32[] before, PixelImage anchored)
        {
            _width = anchored.Width;
            _height = anchored.Height;
            int n = anchored.Pixels.Length;
            _anchored = ArrayPool<Color32>.Shared.Rent(n);
            anchored.Pixels.AsSpan().CopyTo(_anchored);
            _changed = ArrayPool<bool>.Shared.Rent(n);
            _under = before;
            Chunks(n, (start, length) =>
            {
                for (int i = start, end = start + length; i < end; i++)
                {
                    _changed[i] = before[i] != _anchored[i];
                    if (_changed[i] && _anchored[i].A == 0) before[i] = Color32.Transparent;
                }
            });
        }

        /// <summary>빌린 배열을 돌려준다(이 묶음을 더 쓰지 않을 때 한 번).</summary>
        public void Return()
        {
            ArrayPool<Color32>.Shared.Return(_under);
            ArrayPool<Color32>.Shared.Return(_anchored);
            ArrayPool<bool>.Shared.Return(_changed);
        }

        /// <summary>이어진 클리핑 효과가 차례로 고치는 층(처음엔 기준 층).</summary>
        public PixelImage Layer => _layer ??= NewLayer();

        /// <summary>기준 층만 있는 새 그림.</summary>
        public PixelImage NewLayer()
        {
            var layer = new PixelImage(_width, _height);
            var px = layer.Pixels;
            for (int i = 0; i < px.Length; i++)
                if (_changed[i]) px[i] = _anchored[i];
            return layer;
        }

        /// <summary>
        /// <see cref="Layer"/>를 아래 그림 위에 보통 합성해 <paramref name="target"/>에 쓴다. 층이 기준 층과 같은 픽셀은 기준 효과를 입힌 그림 그대로다
        /// (반투명 픽셀도 바이트까지 — 클리핑 효과가 건드리지 않은 자리는 바뀌지 않음).
        /// </summary>
        public void Show(Color32[] target) => Compose(target, Layer.Pixels, final: false);

        /// <summary>
        /// 미루는 클리핑 효과가 그린 층 <paramref name="layer"/>를 다 그린 그림 <paramref name="target"/>에 얹는다: 기준 층과 같은 픽셀은 그대로,
        /// 기준 픽셀 자리는 아래 그림 위에, 그 밖은 다 그린 그림 위에.
        /// </summary>
        public void ShowOver(Color32[] target, Color32[] layer) => Compose(target, layer, final: true);

        private void Compose(Color32[] target, Color32[] layer, bool final)
            => Chunks(target.Length, (start, length) =>
            {
                for (int i = start, end = start + length; i < end; i++)
                {
                    var top = layer[i];
                    if (top == (_changed[i] ? _anchored[i] : Color32.Transparent))
                    {
                        if (!final) target[i] = _anchored[i];
                    }
                    else target[i] = Color32.BlendOver(final && !_changed[i] ? target[i] : _under[i], top);
                }
            });

        private static void Chunks(int length, Action<int, int> body)
            => EffectParallel.For(0, (length + Chunk - 1) / Chunk, Chunk, c => body(c * Chunk, Math.Min(Chunk, length - c * Chunk)));
    }

    /// <summary>피벗 자리(이미지 기준): 없으면 원본 가운데.</summary>
    internal static (double X, double Y) PivotIn(PointF? pivot, Rectangle source)
        => pivot is { } p ? (source.X + p.X, source.Y + p.Y) : (source.X + source.Width / 2.0, source.Y + source.Height / 2.0);

    internal static int FloorDiv(int a, int b) => (int)Math.Floor((double)a / b);

    /// <summary>시드·조각 자리·용도로 정해지는 0 이상 1 미만의 수(늘 같음).</summary>
    internal static double Random(int seed, int x, int y, int salt)
    {
        uint h = (uint)seed * 0x9E3779B1u ^ (uint)x * 0x85EBCA77u ^ (uint)y * 0xC2B2AE3Du ^ (uint)(salt + 1) * 0x27D4EB2Fu;
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        h *= 0x297A2D39u;
        h ^= h >> 15;
        return h / 4294967296.0;
    }

    /// <summary>스크린(밝게 더하기)을 <paramref name="amount"/>/255만큼(알파는 그대로).</summary>
    internal static Color32 Screen(Color32 dst, Color32 color, int amount)
    {
        byte S(byte d, byte c)
        {
            int screen = 255 - (255 - d) * (255 - c) / 255;
            return (byte)(d + ((screen - d) * amount + 127) / 255);
        }
        return new Color32(S(dst.R, color.R), S(dst.G, color.G), S(dst.B, color.B), dst.A);
    }

    // ───────────── 도우미 ─────────────

    /// <summary>알파가 0이 아닌 픽셀을 <paramref name="mask"/>의 앞 <paramref name="w"/>×<paramref name="h"/>칸에 쓴다.</summary>
    internal static void Mask(Color32[] px, bool[] mask, int w, int h)
        => EffectParallel.For(0, h, w, y =>
        {
            var row = px.AsSpan(y * w, w);
            var mark = mask.AsSpan(y * w, w);
            for (int x = 0; x < row.Length; x++) mark[x] = row[x].A != 0;
        });

    /// <summary>한 칸 넓히기(4방향 = 십자, 8방향 = 모서리 포함)를 <paramref name="dst"/>(<paramref name="src"/>와 다른 배열)에 쓴다.</summary>
    internal static void Dilate(bool[] src, bool[] dst, int w, int h, bool diagonal)
        => EffectParallel.For(0, h, w, y =>
        {
            for (int x = 0, i = y * w; x < w; x++, i++) dst[i] = src[i] || Any(src, w, h, x, y, diagonal);
        });

    /// <summary>한 칸 깎기(이웃 4/8방향 중 하나라도 비었거나 이미지 밖이면 빠짐)를 <paramref name="dst"/>(<paramref name="src"/>와 다른 배열)에 쓴다.</summary>
    internal static void Erode(bool[] src, bool[] dst, int w, int h, bool diagonal)
        => EffectParallel.For(0, h, w, y =>
        {
            for (int x = 0, i = y * w; x < w; x++, i++) dst[i] = src[i] && All(src, w, h, x, y, diagonal);
        });

    private static readonly (int X, int Y)[] Cross = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    internal static readonly (int X, int Y)[] Square = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, -1), (-1, 1), (1, 1)];

    private static bool Any(bool[] m, int w, int h, int x, int y, bool diagonal)
    {
        foreach (var (dx, dy) in diagonal ? Square : Cross)
        {
            int nx = x + dx, ny = y + dy;
            if ((uint)nx < (uint)w && (uint)ny < (uint)h && m[ny * w + nx]) return true;
        }
        return false;
    }

    private static bool All(bool[] m, int w, int h, int x, int y, bool diagonal)
    {
        foreach (var (dx, dy) in diagonal ? Square : Cross)
        {
            int nx = x + dx, ny = y + dy;
            if ((uint)nx >= (uint)w || (uint)ny >= (uint)h || !m[ny * w + nx]) return false;
        }
        return true;
    }

    /// <summary><paramref name="dst"/>의 RGB를 섞기 방법대로 <paramref name="color"/>와 섞은 결과 쪽으로 <paramref name="amount"/>/255만큼(알파는 그대로).</summary>
    internal static Color32 Blend(Color32 dst, Color32 color, int amount, EffectBlend blend)
    {
        switch (blend)
        {
            case EffectBlend.Screen:
                return Screen(dst, color, amount);
            case EffectBlend.Multiply:
                var m = new Color32((byte)((dst.R * color.R + 127) / 255), (byte)((dst.G * color.G + 127) / 255), (byte)((dst.B * color.B + 127) / 255));
                return Mix(dst, m, amount);
            default:
                return Mix(dst, color, amount);
        }
    }

    /// <summary><paramref name="dst"/>의 RGB를 <paramref name="color"/> 쪽으로 <paramref name="amount"/>/255만큼(알파는 그대로).</summary>
    internal static Color32 Mix(Color32 dst, Color32 color, int amount)
    {
        if (amount <= 0) return dst;
        int keep = 255 - amount;
        byte M(byte d, byte c) => (byte)((d * keep + c * amount + 127) / 255);
        return new Color32(M(dst.R, color.R), M(dst.G, color.G), M(dst.B, color.B), dst.A);
    }
}

/// <summary>
/// 프레임 하나에서 이어 갈 효과 끝 모습(<see cref="LayerEffects.HeldEnds"/>): 효과 목록 자리 <paramref name="Index"/>, 그 효과의 범위 끝 프레임 <paramref name="End"/>,
/// 이 프레임 그림이 범위 끝 프레임과 같은지 <paramref name="Linked"/>(링크된 셀 — 끝 모습 그대로, 아니면 옮긴 자리만).
/// </summary>
public readonly record struct HeldEnd(int Index, int End, bool Linked);

/// <summary>
/// 효과들이 알린 이동(<see cref="LayerEffects.Apply(PixelImage, IReadOnlyList{LayerEffect}, Rectangle)"/>): <see cref="Shift"/>는 피벗 같이 옮기기가 켜진 효과의 합(뒤 효과 피벗에 더함),
/// <see cref="MinX"/>~<see cref="MaxY"/>는 모든 효과가 알린 이동을 차례로 더해 가며 닿은 범위(그림이 원래 자리에서 옮겨 간 거리 — 여백 넓히기).
/// </summary>
internal readonly record struct EffectMoves(PointF Shift, PointF Sum, float MinX, float MinY, float MaxX, float MaxY)
{
    /// <summary>효과 하나가 알린 이동 <paramref name="reported"/>를 더한 것(<paramref name="movePivot"/>면 피벗 이동에도).</summary>
    public EffectMoves Add(PointF reported, bool movePivot)
    {
        if (reported.IsEmpty) return this;
        var sum = new PointF(Sum.X + reported.X, Sum.Y + reported.Y);
        return new EffectMoves(movePivot ? new PointF(Shift.X + reported.X, Shift.Y + reported.Y) : Shift, sum,
            Math.Min(MinX, sum.X), Math.Min(MinY, sum.Y), Math.Max(MaxX, sum.X), Math.Max(MaxY, sum.Y));
    }

    /// <summary>클리핑된 효과가 알린 이동 <paramref name="reported"/>: 기준 층만 옮기므로 쌓인 이동은 두고 닿은 범위만 넓힌다.</summary>
    public EffectMoves Reach(PointF reported)
    {
        if (reported.IsEmpty) return this;
        float x = Sum.X + reported.X, y = Sum.Y + reported.Y;
        return this with { MinX = Math.Min(MinX, x), MinY = Math.Min(MinY, y), MaxX = Math.Max(MaxX, x), MaxY = Math.Max(MaxY, y) };
    }
}
