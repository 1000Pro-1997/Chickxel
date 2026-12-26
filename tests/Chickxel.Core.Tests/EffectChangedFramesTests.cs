using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// 효과 목록이 바뀔 때 다시 그려야 하는 프레임(<see cref="LayerEffects.ChangedFrames"/>): 알린 프레임 밖은 실제로 그림이 같아야 하고(빠뜨리면 낡은 그림이 남음),
/// 일부 프레임에만 넣은 효과는 그 프레임만 알려야 한다(모든 프레임을 다시 계산하지 않게).
/// </summary>
public class EffectChangedFramesTests
{
    private static readonly Color32 Red = new(255, 0, 0);
    private static readonly Color32 Black = new(0, 0, 0);
    private const int Frames = 6;

    /// <summary>프레임마다 빨간 점이 한 칸씩 옮겨 가는 8×8 그림(잔상이 앞 프레임을 보게).</summary>
    private static SpriteProject Moving()
    {
        var p = new SpriteProject(8, 8);
        for (int f = 0; f < Frames; f++)
        {
            if (f > 0) p.DuplicateFrame(f - 1);
            var cel = new PixelImage(8, 8);
            cel[1 + f, 3] = Red;
            p.SetCel(0, f, cel);
        }
        return p;
    }

    private static PixelImage[] RenderAll(SpriteProject p, IReadOnlyList<LayerEffect> effects)
    {
        p.SetLayerEffects(0, effects);
        return [.. Enumerable.Range(0, Frames).Select(f => p.Flatten(f))];
    }

    /// <summary>알린 프레임 밖은 그림이 같은지 보고 알린 프레임을 돌려준다(null = 모든 프레임).</summary>
    private static HashSet<int>? Check(IReadOnlyList<LayerEffect> before, IReadOnlyList<LayerEffect> after)
    {
        var p = Moving();
        var a = RenderAll(p, before);
        var b = RenderAll(p, after);
        var changed = LayerEffects.ChangedFrames(before, after, Frames);
        for (int f = 0; f < Frames; f++)
            if (changed is not null && !changed.Contains(f)) Assert.True(a[f].ContentEquals(b[f]), $"frame {f} changed but was not reported");
        return changed;
    }

    [Fact]
    public void Effect_added_to_some_frames_reports_only_those_frames()
    {
        var shadow = new ShadowEffect { Color = Black };
        var outline = new OutlineEffect { Color = Black, Frames = new FrameRange(2, 3) };
        Assert.Equal([2, 3], Check([shadow], [shadow, outline])!.Order());
        // 범위만 옮기면 옛 범위와 새 범위
        Assert.Equal([2, 3, 4], Check([shadow, outline], [shadow, outline with { Frames = new FrameRange(3, 4) }])!.Order());
    }

    [Fact]
    public void Range_effect_next_to_a_clipped_effect_reports_only_its_frames()
    {
        // 클리핑 효과가 있으면 범위 밖 효과는 꺼진 채 자리를 지킨다 — 그래도 다른 프레임 그림은 같다
        var outline = new OutlineEffect { Color = Black };
        var clipped = new ColorOverlayEffect { Color = Red, Amount = 100, ClipToPrevious = true };
        var late = new ShadowEffect { Color = Black, Frames = new FrameRange(4, 5) };
        Assert.Equal([4, 5], Check([outline, clipped], [outline, clipped, late])!.Order());
    }

    [Fact]
    public void Afterimage_sees_other_frames_so_order_decides()
    {
        var afterimage = new AfterimageEffect { Count = 2 };
        // 미루지 않는 효과를 일부 프레임에 넣으면 잔상이 그 프레임 모습을 다른 프레임에 그리므로 모든 프레임
        Assert.Null(Check([afterimage], [afterimage, new OutlineEffect { Color = Black, Frames = new FrameRange(1, 1) }]));
        // 잔상 자체를 일부 프레임에만 넣으면(다른 프레임 모습을 그리는 효과는 그대로) 그 프레임만
        var shadow = new ShadowEffect { Color = Black };
        Assert.Equal([4, 5], Check([shadow], [shadow, afterimage with { Frames = new FrameRange(4, 5) }])!.Order());
    }

    [Fact]
    public void Disabled_effect_changes_nothing()
        => Assert.Empty(Check([new ShadowEffect { Color = Black }],
            [new ShadowEffect { Color = Black }, new OutlineEffect { Color = Black, Enabled = false }])!);
}
