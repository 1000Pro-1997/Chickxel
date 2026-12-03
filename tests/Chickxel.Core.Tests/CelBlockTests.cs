using System.Drawing;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>타임라인 셀 묶음(행 × 프레임) 옮기기·복사·붙여넣기, 프레임·레이어 붙여넣기, 여러 레이어 효과 영구 적용.</summary>
public class CelBlockTests
{
    private static readonly Color32 Red = new(255, 0, 0), Green = new(0, 255, 0), Blue = new(0, 0, 255);

    private static PixelImage Dot(int w, int h, int x, int y, Color32 c)
    {
        var img = new PixelImage(w, h);
        img.Set(x, y, c);
        return img;
    }

    /// <summary>4×4, 레이어 하나, 프레임 <paramref name="frames"/>개.</summary>
    private static SpriteProject Frames(int frames)
    {
        var p = new SpriteProject(4, 4);
        for (int i = 1; i < frames; i++) p.AddFrame();
        return p;
    }

    private static Color32 At(SpriteProject p, int layer, int frame, int x, int y) => p.GetCel(layer, frame)?.Get(x, y) ?? default;

    [Fact]
    public void MoveCelBlock_Move_ClearsSource_AddsMissingFrames_OneUndoStep()
    {
        var p = Frames(2);
        p.SetCel(0, 0, Dot(4, 4, 0, 0, Red));
        p.SetCel(0, 1, Dot(4, 4, 1, 1, Green));
        int steps = p.History.UndoCount;

        p.MoveCelBlock("옮기기", [0], 0, 2, [0], 0, 2, copy: false);
        Assert.Equal(4, p.Frames.Count);
        Assert.True(p.IsCelEmpty(0, 0));
        Assert.True(p.IsCelEmpty(0, 1));
        Assert.Equal(Red, At(p, 0, 2, 0, 0));
        Assert.Equal(Green, At(p, 0, 3, 1, 1));
        Assert.Equal(steps + 1, p.History.UndoCount);

        Assert.True(p.Undo());
        Assert.Equal(2, p.Frames.Count);
        Assert.Equal(Red, At(p, 0, 0, 0, 0));
        Assert.Equal(Green, At(p, 0, 1, 1, 1));
    }

    [Fact]
    public void MoveCelBlock_Copy_KeepsSource_SameRowJoinsLinkGroup_OtherRowNewGroup()
    {
        var p = Frames(4);
        p.SetCel(0, 0, Dot(4, 4, 0, 0, Red));
        Assert.Equal(1, p.LinkCels([(0, 0), (0, 1)]));
        p.AddLayer();

        p.MoveCelBlock("복사", [0], 0, 2, [0, 1], 0, 2, copy: true);
        Assert.Equal([0, 1, 2, 3], p.LinkedFrames(0, 0));
        Assert.Equal(Red, At(p, 0, 3, 0, 0));

        // 다른 행: 옮긴 칸끼리 새 묶음, 원래 묶음과는 따로
        p.MoveCelBlock("복사", [0], 0, 2, [0, 1], 1, 0, copy: true);
        Assert.Equal([0, 1], p.LinkedFrames(1, 0));
        Assert.NotSame(p.GetCel(0, 0), p.GetCel(1, 0));
    }

    [Fact]
    public void CanPlaceCelBlock_NeedsRoomAndSameCelSize()
    {
        var p = new SpriteProject(4, 4);
        var first = p.Layers[0];
        var other = p.AddLayer();
        var part = p.AddPart(null, "부위", 2, 2, Point.Empty);
        int normal = p.IndexOf(first), second = p.IndexOf(other), small = p.IndexOf(part);
        List<int> visible = [small, second, normal];

        Assert.True(p.CanPlaceCelBlock([normal], visible, 1));
        Assert.True(p.CanPlaceCelBlock([normal, second], visible, 1));
        Assert.False(p.CanPlaceCelBlock([normal], visible, 0)); // 부위는 셀 크기가 다름
        Assert.False(p.CanPlaceCelBlock([normal, second], visible, 2)); // 둘째 행은 놓을 자리가 없음
        Assert.True(p.CanPlaceCelBlock([small], visible, 0));
    }

    [Fact]
    public void PasteCelBlock_NormalTakesOtherSize_PartSkipsMismatch_CountsWritten()
    {
        var src = new SpriteProject(6, 6);
        src.SetCel(0, 0, Dot(6, 6, 5, 5, Red));
        var clip = src.CopyCelBlock([0], [0]);

        var p = new SpriteProject(4, 4);
        var normal = p.Layers[0];
        var part = p.AddPart(null, "부위", 2, 2, Point.Empty);
        int canvas = p.IndexOf(normal), small = p.IndexOf(part);

        // 일반 레이어: 크기가 달라도 왼쪽 위를 맞춰 놓는다(캔버스 밖 픽셀은 캔버스 밖 그림)
        Assert.Equal(1, p.PasteCelBlock("붙이기", clip.Rows, clip.FrameCount, [canvas], 0, 0));
        Assert.True(p.IsCelEmpty(canvas, 0));
        Assert.NotNull(p.GetCelOverflow(canvas, 0));

        // 자리 있는 레이어: 셀 크기가 다르면 건너뛴다(기록은 남음)
        int steps = p.History.UndoCount;
        Assert.Equal(0, p.PasteCelBlock("붙이기", clip.Rows, clip.FrameCount, [small], 0, 0));
        Assert.Equal(steps + 1, p.History.UndoCount);
        Assert.True(p.IsCelEmpty(small, 0));
    }

    [Fact]
    public void PasteCelBlock_RowsOutsideVisible_Skipped_FramesPastEndAdded_EmptyCopiesClear()
    {
        var src = Frames(2);
        src.AddLayer();
        src.SetCel(1, 0, Dot(4, 4, 0, 0, Red));
        src.SetCel(0, 1, Dot(4, 4, 1, 1, Green));
        // 행 1(위) → 행 0(아래), 프레임 0~1
        var clip = src.CopyCelBlock([1, 0], [0, 1]);
        Assert.Equal(2, clip.FrameCount);

        var p = Frames(1);
        p.SetCel(0, 0, Dot(4, 4, 3, 3, Blue));
        // 보이는 행이 하나라 둘째 행은 건너뛴다. 프레임 3부터라 모자라는 프레임을 붙인다.
        Assert.Equal(2, p.PasteCelBlock("붙이기", clip.Rows, clip.FrameCount, [0], 0, 3));
        Assert.Equal(5, p.Frames.Count);
        Assert.Equal(Red, At(p, 0, 3, 0, 0));
        Assert.True(p.IsCelEmpty(0, 4));
        Assert.Equal(Blue, At(p, 0, 0, 3, 3));

        // 빈 칸 사본은 놓을 자리의 그림을 비운다
        Assert.Equal(2, p.PasteCelBlock("붙이기", clip.Rows, clip.FrameCount, [0], -1, 0));
        Assert.True(p.IsCelEmpty(0, 0));
        Assert.Equal(Green, At(p, 0, 1, 1, 1));
    }

    [Fact]
    public void CopyFrames_PasteFrames_InsertsWithDurations_DropsRemovedLayers_KeepsLinks()
    {
        var p = Frames(3);
        var top = p.AddLayer();
        p.SetCel(0, 0, Dot(4, 4, 0, 0, Red));
        Assert.Equal(1, p.LinkCels([(0, 0), (0, 1)]));
        p.SetCel(p.IndexOf(top), 1, Dot(4, 4, 2, 2, Green));
        p.SetFrameDuration(0, 250);
        p.SetFrameDuration(1, 40);

        var clip = p.CopyFrames([0, 1]);
        Assert.True(clip.WholeFrames);
        Assert.Equal([250, 40], clip.Durations);
        Assert.Single(clip.Frames[0]); // 빈 셀은 담지 않음
        Assert.Equal(2, clip.Frames[1].Count);

        p.DeleteLayer(p.IndexOf(top));
        int steps = p.History.UndoCount;
        p.PasteFrames("프레임 붙이기", clip, 3);
        Assert.Equal(steps + 1, p.History.UndoCount);
        Assert.Equal(5, p.Frames.Count);
        Assert.Equal((250, 40), (p.Frames[3].DurationMs, p.Frames[4].DurationMs));
        Assert.Equal([0, 1, 3, 4], p.LinkedFrames(0, 3)); // 같은 묶음에 들어감
        Assert.Single(p.Layers);

        Assert.True(p.Undo());
        Assert.Equal(3, p.Frames.Count);
    }

    [Fact]
    public void ClipLayers_OnlyWhileAllSourcesRemain_DuplicateLayersOneStep()
    {
        var p = new SpriteProject(4, 4);
        var g = p.AddEmptyParent("몸");
        var arm = p.AddPart(g, "팔", 2, 2, Point.Empty);
        var other = p.AddLayer();

        var sources = p.TopmostLayers([arm, g, other, g]);
        Assert.Equal([g, other], sources); // 고른 조상의 자손은 뺀다(처음 순서, 겹침 한 번)

        var clip = p.CopyCelBlock([p.IndexOf(g), p.IndexOf(other)], [0], sourceLayers: sources);
        Assert.Same(sources, p.ClipLayers(clip));
        Assert.Null(p.ClipLayers(p.CopyCelBlock([0], [0])));

        int count = p.Layers.Count, steps = p.History.UndoCount;
        var copies = p.DuplicateLayers("레이어 붙이기", sources);
        Assert.Equal(2, copies.Count);
        Assert.Equal(count + 3, p.Layers.Count); // 몸(자식째) + 다른 레이어
        Assert.Single(p.ChildrenOf(copies[0]));
        Assert.Equal(steps + 1, p.History.UndoCount);

        p.Undo();
        p.DeleteLayer(p.IndexOf(other));
        Assert.Null(p.ClipLayers(clip)); // 원래 레이어가 사라짐
    }

    [Fact]
    public void CelQueries_PreviousCel_Content_Linkable_Linked()
    {
        var p = Frames(4);
        p.SetCel(0, 1, Dot(4, 4, 0, 0, Red));
        Assert.Equal(1, p.PreviousCelFrame(0, 3));
        Assert.Equal(-1, p.PreviousCelFrame(0, 1));
        Assert.Equal(-1, p.PreviousCelFrame(0, 0));

        Assert.True(p.HasCelContent([(0, 0), (0, 1)]));
        Assert.False(p.HasCelContent([(0, 2), (0, 3)]));

        Assert.False(p.CanLinkCels([(0, 1)])); // 한 프레임뿐
        Assert.False(p.CanLinkCels([(0, 2), (0, 3)])); // 그림 없음
        Assert.True(p.CanLinkCels([(0, 1), (0, 2)]));

        Assert.False(p.AnyCelLinked([(0, 1), (0, 2)]));
        p.LinkCels([(0, 1), (0, 2)]);
        Assert.True(p.AnyCelLinked([(0, 0), (0, 2)]));
    }

    [Fact]
    public void EffectsForPaste_FirstEffectStopsClippingToPrevious()
    {
        var outline = new OutlineEffect { ClipToPrevious = true };
        var overlay = new ColorOverlayEffect { ClipToPrevious = true };
        var pasted = SpriteProject.EffectsForPaste([outline, overlay]);
        Assert.False(pasted[0].ClipToPrevious);
        Assert.IsType<OutlineEffect>(pasted[0]);
        Assert.Same(overlay, pasted[1]);
        Assert.True(outline.ClipToPrevious); // 원본은 그대로
        Assert.Empty(SpriteProject.EffectsForPaste([]));
    }

    [Fact]
    public void BakeEffects_SeveralLayers_OneUndoStep_CountsEffectsAbove()
    {
        var p = new SpriteProject(6, 6);
        var top = p.AddLayer();
        p.SetCel(0, 0, Dot(6, 6, 2, 2, Red));
        p.SetCel(p.IndexOf(top), 0, Dot(6, 6, 3, 3, Red));
        var overlay = new ColorOverlayEffect { Color = Color32.White, Amount = 100 };
        var outline = new OutlineEffect { Color = Color32.Black };
        p.SetLayerEffects(0, [overlay, outline]);
        p.SetLayerEffects(p.IndexOf(top), [outline]);
        List<(Layer Layer, int[] Indices)> targets = [(p.Layers[0], [1]), (top, [0])];
        Assert.Equal(1, SpriteProject.ExtraBakedEffects(targets)); // 0번 레이어는 위의 색 덮기까지
        int steps = p.History.UndoCount, prepared = 0;

        var results = p.BakeEffects("굽기", targets, prepare => { prepared++; return prepare(); });
        Assert.Equal(2, prepared);
        Assert.Equal([p.Layers[0], top], results.Select(r => r.Layer));
        Assert.Equal(2, results[0].Result.Baked.Count);
        Assert.Empty(p.Layers[0].Effects);
        Assert.Empty(top.Effects);
        Assert.Equal(steps + 1, p.History.UndoCount);

        Assert.True(p.Undo());
        Assert.Equal(2, p.Layers[0].Effects.Count);
        Assert.Single(top.Effects);
    }

    [Fact]
    public void BakeEffects_LockedLayer_ThrowsAndRollsBackEarlierLayers()
    {
        var p = new SpriteProject(6, 6);
        var locked = p.AddLayer();
        var cel = Dot(6, 6, 2, 2, Red);
        p.SetCel(0, 0, cel);
        var outline = new OutlineEffect { Color = Color32.Black };
        p.SetLayerEffects(0, [outline]);
        p.SetLayerEffects(p.IndexOf(locked), [outline]);
        locked.Locked = true;
        int steps = p.History.UndoCount;

        Assert.Throws<InvalidOperationException>(() => p.BakeEffects("굽기", [(p.Layers[0], [0]), (locked, [0])], prepare => prepare()));
        Assert.Single(p.Layers[0].Effects);
        Assert.Same(cel, p.GetCel(0, 0));
        Assert.Equal(steps, p.History.UndoCount);
    }
}
