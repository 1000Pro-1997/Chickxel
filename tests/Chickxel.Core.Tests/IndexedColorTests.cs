using System.Drawing;
using System.IO.Compression;
using System.Text.Json.Nodes;
using Chickxel.Core.Edit;
using Chickxel.Core.Effects;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>인덱스 색 모드: 불변식을 직접 세어 보는 도우미(프로젝트의 검사와 따로).</summary>
internal static class IndexedAssert
{
    /// <summary>
    /// 인덱스 모드의 불변식: 저장된 모든 셀(모든 스킨)과 캔버스 밖 그림의 픽셀이 완전 투명이거나 문서 팔레트의 한 색(불투명)과 정확히 같다.
    /// </summary>
    public static void Holds(SpriteProject p)
    {
        Assert.True(p.IsIndexed);
        Assert.InRange(p.Palette.Count, 1, SpriteProject.MaxPaletteColors);
        Assert.All(p.Palette, c => Assert.Equal(255, c.A));
        Assert.Equal(p.Palette.Count, p.Palette.Distinct().Count());
        var palette = p.Palette.Select(c => c.Argb).ToHashSet();
        foreach (var (layer, _, cel) in p.StoredCels) Check(cel, $"셀({layer.Name})");
        for (int l = 0; l < p.Layers.Count; l++)
        {
            if (p.Layers[l].Kind != LayerKind.Normal) continue;
            var active = p.Layers[l].ActiveSkin!;
            foreach (var skin in p.Layers[l].Skins)
            {
                p.SetActiveSkin(p.Layers[l], skin);
                for (int f = 0; f < p.Frames.Count; f++)
                    if (p.GetCelOverflow(l, f) is { } o) Check(o.Image, "캔버스 밖");
            }
            p.SetActiveSkin(p.Layers[l], active);
        }
        Assert.Equal(0, p.CountIndexedViolations());

        void Check(PixelImage image, string what)
        {
            foreach (var c in image.Pixels)
                Assert.True(c.A == 0 || palette.Contains(c.Argb), $"{what}: 팔레트에 없는 픽셀 {c.ToHex()}");
        }
    }
}

public class IndexedColorTests
{
    private static readonly Color32 Red = new(255, 0, 0), Green = new(0, 255, 0), Blue = new(0, 0, 255), Black = Color32.Black, White = Color32.White;

    private static bool Draw(SpriteProject p, int x, int y, Color32 color, int layer = 0, int frame = 0)
    {
        var img = p.BeginCelStroke(layer, frame);
        img[x, y] = color;
        return p.CommitCelStroke("연필");
    }

    /// <summary>빨강·초록·파랑 팔레트의 4×4 인덱스 문서.</summary>
    private static SpriteProject Rgb(int size = 4)
    {
        var p = new SpriteProject(size, size);
        p.ConvertToIndexed([Red, Green, Blue]);
        return p;
    }

    // ───────────── 전환 ─────────────

    [Fact]
    public void ConvertToIndexed_WithUsedColors_KeepsOpaquePixels_ThresholdsAlpha_AndUndoes()
    {
        var p = new SpriteProject(4, 2);
        var cel = new PixelImage(4, 2);
        cel[0, 0] = Red;
        cel[1, 0] = Green;
        cel[2, 0] = Blue.WithAlpha(200); // 문턱 이상 → 불투명 파랑
        cel[3, 0] = Red.WithAlpha(100);  // 문턱 아래 → 투명
        cel[0, 1] = Red.WithAlpha(128);
        p.SetCel(0, 0, cel.Clone());
        int steps = p.History.UndoCount;

        var used = p.UsedColors();
        Assert.Equal([Red, Blue, Green], used); // 많이 쓰인 순(빨강 2), 같으면 색 값 순 — 문턱 아래 픽셀은 세지 않음
        p.ConvertToIndexed(used);

        Assert.Equal(steps + 1, p.History.UndoCount);
        Assert.Equal(ColorMode.Indexed, p.ColorMode);
        Assert.Equal(used, p.Palette);
        var after = p.GetCel(0, 0)!;
        Assert.Equal([Red, Green, Blue, default, Red, default, default, default], after.Pixels);
        IndexedAssert.Holds(p);

        p.Undo();
        Assert.Equal(ColorMode.Rgba, p.ColorMode);
        Assert.Empty(p.Palette);
        Assert.Equal(cel.Pixels, p.GetCel(0, 0)!.Pixels);
        p.Redo();
        Assert.True(p.IsIndexed);
        Assert.Equal([Red, Green, Blue, default, Red, default, default, default], p.GetCel(0, 0)!.Pixels);
    }

    [Fact]
    public void ConvertToIndexed_ReducedColors_LimitsPaletteAndAllCels()
    {
        var p = new SpriteProject(32, 32);
        p.SetCel(0, 0, TestUtil.RandomImage(32, 32, seed: 3, opaque: true));
        p.AddFrame();
        p.SetCel(0, 1, TestUtil.RandomImage(32, 32, seed: 4));
        var part = p.AddPart(null, "부위", 8, 8);
        p.SetCel(p.IndexOf(part), 0, TestUtil.RandomImage(8, 8, seed: 5, opaque: true));
        Assert.True(p.UsedColors().Count > 256);

        var reduced = p.ReducedColors(16);
        Assert.InRange(reduced.Count, 2, 16);
        p.ConvertToIndexed(reduced);

        IndexedAssert.Holds(p);
        Assert.Equal(reduced, p.Palette);
        // 줄이기 전에 색이 이미 적으면 그 색 그대로
        var few = new SpriteProject(2, 1);
        var cel = new PixelImage(2, 1);
        cel[0, 0] = Red;
        cel[1, 0] = new Color32(1, 2, 3);
        few.SetCel(0, 0, cel);
        Assert.Equal(few.UsedColors(), few.ReducedColors(16));
    }

    [Fact]
    public void ConvertToIndexed_NearestColor_AndDither()
    {
        var p = new SpriteProject(8, 8);
        var gray = new PixelImage(8, 8);
        gray.Clear(new Color32(128, 128, 128));
        p.SetCel(0, 0, gray);

        p.ConvertToIndexed([Black, White]);
        Assert.Single(p.GetCel(0, 0)!.Pixels.Distinct()); // 디더 없음: 가장 가까운 한 색
        p.Undo();

        p.ConvertToIndexed([Black, White], PaletteDither.Bayer4);
        Assert.Equal([Black, White], p.GetCel(0, 0)!.Pixels.Distinct().OrderBy(c => c.Argb)); // 디더: 두 색 무늬
        IndexedAssert.Holds(p);
    }

    [Fact]
    public void ConvertToIndexed_RejectsEmptyAndOversizedPalettes()
    {
        var p = new SpriteProject(2, 2);
        Assert.Throws<ArgumentException>(() => p.ConvertToIndexed([]));
        Assert.Throws<ArgumentException>(() => p.ConvertToIndexed([Red.WithAlpha(10)]));
        Assert.Throws<ArgumentException>(() => p.ConvertToIndexed(Enumerable.Range(0, 257).Select(i => new Color32((uint)(0xFF000000 | i)))));
        Assert.Equal(ColorMode.Rgba, p.ColorMode);
        Assert.Equal(0, p.History.UndoCount);

        // 겹치는 색·반투명 색은 다듬는다
        p.ConvertToIndexed([Red, Red, Green.WithAlpha(200), Blue.WithAlpha(0)]);
        Assert.Equal([Red, Green], p.Palette);
    }

    [Fact]
    public void ConvertToRgba_KeepsPaletteAndPicture_AndLiftsTheLimit()
    {
        var p = Rgb();
        Draw(p, 0, 0, Red);
        p.ConvertToRgba();

        Assert.Equal(ColorMode.Rgba, p.ColorMode);
        Assert.Equal([Red, Green, Blue], p.Palette);
        Assert.Equal(Red, p.GetCel(0, 0)![0, 0]);
        var odd = new Color32(12, 34, 56, 78);
        Draw(p, 1, 1, odd);
        Assert.Equal(odd, p.GetCel(0, 0)![1, 1]);

        // RGB 모드의 팔레트 편집은 그림을 건드리지 않는다
        p.SetPaletteColor(0, White);
        Assert.Equal(Red, p.GetCel(0, 0)![0, 0]);
        p.RemovePaletteColors([0, 1, 2]);
        Assert.Empty(p.Palette);
    }

    // ───────────── 팔레트 칸 ─────────────

    [Fact]
    public void SetPaletteColor_RecolorsEveryCel_InOneUndoStep()
    {
        var p = Rgb();
        Draw(p, 0, 0, Red);
        Draw(p, 1, 0, Green);
        p.AddFrame();
        Draw(p, 2, 2, Red, frame: 1);
        var top = p.AddLayer(name: "위");
        Draw(p, 3, 3, Red, layer: 1);
        var skin = p.AddSkin(top, "갑옷");
        p.SetActiveSkin(top, skin);
        Draw(p, 0, 3, Red, layer: 1);
        p.SetActiveSkin(top, top.Skins[0]);
        var part = p.AddPart(null, "부위", 2, 2);
        Draw(p, 1, 1, Red, layer: p.IndexOf(part));
        // 캔버스 밖 그림과 잠긴 레이어도 따라 바뀐다
        var big = new PixelImage(6, 1);
        big.Clear(Red);
        p.SetFullCel(0, 1, big, new Point(-1, 0));
        p.SetLayerProperties(1, locked: true);
        // 링크된 셀은 바뀐 뒤에도 같은 그림을 같이 쓴다
        p.AddFrame();
        p.LinkCels([(0, 1), (0, 2)]);
        Assert.Same(p.GetCel(0, 1), p.GetCel(0, 2));
        int steps = p.History.UndoCount;
        var orange = new Color32(255, 128, 0);

        p.SetPaletteColor(0, orange);

        Assert.Equal(steps + 1, p.History.UndoCount);
        Assert.Equal([orange, Green, Blue], p.Palette);
        IndexedAssert.Holds(p);
        Assert.Equal(orange, p.GetCel(0, 0)![0, 0]);
        Assert.Equal(Green, p.GetCel(0, 0)![1, 0]);
        Assert.Equal(orange, p.GetCel(0, 1)![2, 0]);
        Assert.Equal(orange, p.GetCelOverflow(0, 1)!.Value.Image.Pixels[0]);
        Assert.Equal(orange, p.GetCel(1, 0)![3, 3]);
        Assert.Equal(orange, p.GetOwnCel(top, p.Frames[0], skin)![0, 3]);
        Assert.Equal(orange, p.GetCel(p.IndexOf(part), 0)![1, 1]);
        Assert.Same(p.GetCel(0, 1), p.GetCel(0, 2));
        Assert.DoesNotContain(Red, p.StoredCels.SelectMany(c => c.Cel.Pixels));

        p.Undo();
        Assert.Equal([Red, Green, Blue], p.Palette);
        Assert.Equal(Red, p.GetCel(0, 0)![0, 0]);
        Assert.Equal(Red, p.GetCelOverflow(0, 1)!.Value.Image.Pixels[0]);
        Assert.DoesNotContain(orange, p.StoredCels.SelectMany(c => c.Cel.Pixels));
        IndexedAssert.Holds(p);
        p.Redo();
        Assert.Equal(orange, p.GetCel(1, 0)![3, 3]);
        IndexedAssert.Holds(p);
    }

    [Fact]
    public void SetPaletteColor_SameColorIsNoOp_DuplicateIsRejected()
    {
        var p = Rgb();
        int steps = p.History.UndoCount;
        p.SetPaletteColor(0, Red.WithAlpha(10)); // 불투명으로 보면 같은 색
        Assert.Equal(steps, p.History.UndoCount);
        Assert.Throws<ArgumentException>(() => p.SetPaletteColor(0, Green));
        Assert.Equal([Red, Green, Blue], p.Palette);
    }

    [Fact]
    public void RemovePaletteColors_MovesPixelsToNearestRemainingColor()
    {
        var p = new SpriteProject(4, 1);
        var darkRed = new Color32(200, 0, 0);
        p.ConvertToIndexed([Red, darkRed, Blue]);
        Draw(p, 0, 0, Red);
        Draw(p, 1, 0, darkRed);
        Draw(p, 2, 0, Blue);
        int steps = p.History.UndoCount;

        Assert.Equal(1, p.RemovePaletteColors([1]));

        Assert.Equal(steps + 1, p.History.UndoCount);
        Assert.Equal([Red, Blue], p.Palette);
        Assert.Equal([Red, Red, Blue, default], p.GetCel(0, 0)!.Pixels);
        IndexedAssert.Holds(p);
        p.Undo();
        Assert.Equal([Red, darkRed, Blue, default], p.GetCel(0, 0)!.Pixels);

        // 마지막 색까지는 지울 수 없다
        Assert.Throws<InvalidOperationException>(() => p.RemovePaletteColors([0, 1, 2]));
        Assert.Equal(3, p.Palette.Count);
    }

    [Fact]
    public void AddAndReorder_DoNotTouchPixels()
    {
        var p = Rgb();
        Draw(p, 0, 0, Red);
        Draw(p, 1, 0, Blue);
        var cel = p.GetCel(0, 0)!;

        Assert.Equal(3, p.AddPaletteColor(White));
        Assert.Equal(1, p.AddPaletteColor(Green)); // 이미 있는 색
        Assert.Equal(0, p.AddPaletteColor(Black, 0));
        Assert.Equal([Black, Red, Green, Blue, White], p.Palette);
        p.MovePaletteColor(0, 4);
        Assert.Equal([Red, Green, Blue, White, Black], p.Palette);
        Assert.True(p.SetPalette([White, Black, Blue, Green, Red]));
        Assert.False(p.SetPalette([White, Black, Blue, Green, Red]));

        Assert.Same(cel, p.GetCel(0, 0)); // 그림은 그대로(새로 만들지도 않음)
        IndexedAssert.Holds(p);
        p.Undo();
        p.Undo();
        Assert.Equal([Black, Red, Green, Blue, White], p.Palette);

        var full = new SpriteProject(1, 1);
        full.ConvertToIndexed(Enumerable.Range(0, 256).Select(i => new Color32((byte)i, 0, 0)));
        Assert.Throws<InvalidOperationException>(() => full.AddPaletteColor(Blue));
    }

    [Fact]
    public void SetPalette_DroppedColorsGoToNearest()
    {
        var p = Rgb();
        Draw(p, 0, 0, Red);
        Draw(p, 1, 0, Green);
        p.SetPalette([new Color32(250, 10, 10), Green]);
        Assert.Equal(new Color32(250, 10, 10), p.GetCel(0, 0)![0, 0]);
        Assert.Equal(Green, p.GetCel(0, 0)![1, 0]);
        IndexedAssert.Holds(p);
        Assert.Throws<ArgumentException>(() => p.SetPalette([]));
    }

    // ───────────── 정리 ─────────────

    [Fact]
    public void Usage_Unused_Merge()
    {
        var p = new SpriteProject(4, 2);
        var nearRed = new Color32(250, 4, 4);
        p.ConvertToIndexed([Red, nearRed, Green, Blue, White]);
        Draw(p, 0, 0, Red);
        Draw(p, 1, 0, nearRed);
        Draw(p, 2, 0, nearRed);
        Draw(p, 3, 0, Green);
        p.AddFrame();
        p.LinkCels([(0, 0), (0, 1)]); // 같이 쓰는 그림은 한 번만 센다

        var (counts, other) = p.PaletteUsage();
        Assert.Equal([1L, 2, 1, 0, 0], counts);
        Assert.Equal(0, other);

        // 거의 같은 색 합치기: 앞 칸(빨강)이 남고 뒤 칸 픽셀이 그리로
        Assert.Equal(new Dictionary<int, int> { [1] = 0 }, SpriteProject.SimilarPaletteColors(p.Palette, 0.05));
        Assert.Empty(SpriteProject.SimilarPaletteColors(p.Palette, 0));
        Assert.Equal(1, p.MergeSimilarPaletteColors(0.05));
        Assert.Equal([Red, Green, Blue, White], p.Palette);
        Assert.Equal([Red, Red, Red, Green], p.GetCel(0, 0)!.Pixels[..4]);
        IndexedAssert.Holds(p);

        Assert.Equal(2, p.RemoveUnusedPaletteColors());
        Assert.Equal([Red, Green], p.Palette);
        Assert.Equal(0, p.RemoveUnusedPaletteColors());

        // 두 칸 합치기
        p.MergePaletteColors(1, 0);
        Assert.Equal([Red], p.Palette);
        Assert.Equal([Red, Red, Red, Red], p.GetCel(0, 0)!.Pixels[..4]);
        p.Undo();
        Assert.Equal(Green, p.GetCel(0, 0)![3, 0]);

        // 빈 문서에서 안 쓰는 색을 지워도 첫 칸은 남는다
        var empty = Rgb();
        Assert.Equal(2, empty.RemoveUnusedPaletteColors());
        Assert.Equal([Red], empty.Palette);
    }

    // ───────────── 편집 길마다 불변식 ─────────────

    [Fact]
    public void Stroke_SnapsOffPaletteAndSemiTransparentPixels()
    {
        var p = Rgb();
        var img = p.BeginCelStroke(0, 0);
        img[0, 0] = new Color32(250, 20, 10);          // 팔레트 밖 → 빨강
        img[1, 0] = new Color32(10, 20, 240, 200);     // 반투명(문턱 이상) → 불투명 파랑
        img[2, 0] = Green.WithAlpha(100);              // 문턱 아래 → 투명
        img[3, 0] = Green;
        Assert.True(p.CommitCelStroke("연필"));

        Assert.Equal([Red, Blue, default, Green], p.GetCel(0, 0)!.Pixels[..4]);
        IndexedAssert.Holds(p);
        p.Undo();
        Assert.True(p.IsCelEmpty(0, 0));
        p.Redo();
        Assert.Equal([Red, Blue, default, Green], p.GetCel(0, 0)!.Pixels[..4]);

        // 맞추고 나면 바뀐 것이 없는 스트로크는 기록하지 않는다
        int steps = p.History.UndoCount;
        Assert.False(Draw(p, 0, 1, Green.WithAlpha(50)));
        Assert.False(Draw(p, 0, 0, new Color32(255, 1, 1)));
        Assert.Equal(steps, p.History.UndoCount);
        Assert.Equal(Red, p.GetCel(0, 0)![0, 0]);
        IndexedAssert.Holds(p);
    }

    [Fact]
    public void Stroke_OutsideCanvas_IsSnapped()
    {
        var p = Rgb();
        p.BeginCelStroke(0, 0)[0, 0] = Red;
        Assert.True(p.SetStrokeOutside(-2, 0, new Color32(10, 250, 30)));
        Assert.True(p.SetStrokeOutside(-3, 0, new Color32(10, 250, 30, 90)));
        Assert.True(p.CommitCelStroke("연필"));

        var (image, origin) = p.GetCelOverflow(0, 0)!.Value;
        Assert.Equal((new Point(-2, 0), Green), (origin, image[0, 0]));
        IndexedAssert.Holds(p);
    }

    [Fact]
    public void EveryEditPath_KeepsTheInvariant()
    {
        var p = new SpriteProject(8, 8);
        p.ConvertToIndexed([Red, Green, Blue, Black, White]);
        void Check() => IndexedAssert.Holds(p);

        // 셀 통째로 바꾸기·캔버스 밖까지 놓기
        p.SetCel(0, 0, TestUtil.RandomImage(8, 8, seed: 11));
        Check();
        p.SetFullCel(0, 0, TestUtil.RandomImage(14, 10, seed: 12), new Point(-3, -1));
        Check();
        Assert.NotNull(p.GetCelOverflow(0, 0));

        // 여러 셀 변환
        p.AddFrame();
        p.SetCel(0, 1, TestUtil.RandomImage(8, 8, seed: 13, opaque: true));
        Assert.True(p.MapCels("색 조정", (_, _) => true, cel =>
        {
            var copy = cel.Clone();
            for (int i = 0; i < copy.Pixels.Length; i++)
                if (copy.Pixels[i].A != 0) copy.Pixels[i] = new Color32((byte)(copy.Pixels[i].R / 2 + 60), 90, (byte)(i * 7), 180);
            return copy;
        }) > 0);
        Check();

        // 옮기기·뒤집기·회전·캔버스 크기와 그림 크기·찌그러뜨리기
        Assert.Equal(1, p.ShiftCels("옮기기", [(0, 0)], 3, 2));
        Check();
        p.FlipCanvasHorizontal();
        p.RotateCanvas90();
        Check();
        p.ResizeCanvasAndScale(12, 10, new Rectangle(0, 0, 12, 10));
        Check();
        p.ResizeCanvas(9, 9, Anchor.Center);
        Check();
        p.WarpCanvas(9, 9, [(1, 0), (9, 1), (8, 9), (0, 8)], ResampleMode.Nearest);
        Check();

        // 레이어 변형(회전)
        var t = SpriteProject.LayerTransform.Create(p, 0, 0, null, wholeLayer: false)!;
        Assert.True(t.Commit("변형", t.Box.Identity with { Angle = 30, ScaleX = 1.3 }, ResampleMode.RotSprite, null));
        Check();

        // 반투명 레이어를 아래로 합치기(섞인 색이 생김)
        var top = p.AddLayer(name: "위");
        p.SetCel(1, 0, TestUtil.RandomImage(9, 9, seed: 14, opaque: true));
        p.SetLayerProperties(1, opacity: 120);
        p.MergeLayerDown(1);
        Check();
        Assert.Single(p.Layers);

        // 효과 굽기(외곽선 색이 팔레트 밖)
        p.SetLayerEffects(0, [new OutlineEffect { Color = new Color32(90, 30, 200), Diagonal = true }]);
        p.BakeLayerEffects(0, [0]);
        Check();

        // 자리 있는 레이어: 크기 바꾸기(늘이기)·스킨·셀 갈아 끼우기
        var part = p.AddPart(null, "부위", 4, 4);
        int pi = p.IndexOf(part);
        p.SetCel(pi, 0, TestUtil.RandomImage(4, 4, seed: 15));
        p.ResizePartScaled(pi, new Rectangle(0, 0, 6, 5), new Rectangle(0, 0, 6, 5));
        var skin = p.AddSkin(part, "다른 옷");
        p.SetActiveSkin(part, skin);
        p.PlaceCel(pi, 1, TestUtil.RandomImage(6, 5, seed: 16));
        Check();

        // 프레임 복제·다른(RGB) 문서에서 복사한 프레임 붙여넣기
        p.DuplicateFrame(0);
        var other = new SpriteProject(9, 9);
        var otherCel = TestUtil.RandomImage(9, 9, seed: 17);
        other.SetCel(0, 0, otherCel.Clone());
        other.SetFullCel(0, 0, TestUtil.RandomImage(13, 9, seed: 18, opaque: true), new Point(-2, 0));
        var otherStored = other.GetCel(0, 0)!.Clone();
        var otherOverflow = other.GetCelOverflow(0, 0)!.Value.Image.Clone();
        p.PasteFrames("프레임 붙여넣기", other.CopyFrames([0]), p.Frames.Count);
        Check();
        // 복사해 온 원본 문서의 그림은 건드리지 않는다(같이 쓰던 캔버스 밖 그림 포함)
        Assert.Equal(otherStored.Pixels, other.GetCel(0, 0)!.Pixels);
        Assert.Equal(otherOverflow.Pixels, other.GetCelOverflow(0, 0)!.Value.Image.Pixels);

        // 지금까지의 모든 단계를 되돌리고 다시 실행해도 단계마다 맞는다
        int undone = 0;
        while (p.History.CanUndo && p.IsIndexed)
        {
            p.Undo();
            undone++;
            if (p.IsIndexed) Check();
        }
        for (int i = 0; i < undone; i++)
        {
            p.Redo();
            Check();
        }
        GC.KeepAlive(top);
    }

    [Fact]
    public void RgbMode_IsUntouched()
    {
        var p = new SpriteProject(4, 4);
        var cel = TestUtil.RandomImage(4, 4, seed: 21);
        p.SetCel(0, 0, cel);
        Assert.Same(cel, p.GetCel(0, 0)); // 넣은 그림 그대로(사본을 만들지 않음)
        var odd = new Color32(1, 2, 3, 4);
        Draw(p, 0, 0, odd);
        Assert.Equal(odd, p.GetCel(0, 0)![0, 0]);
        Assert.Null(p.Indexed);
        Assert.Equal(0, p.CountIndexedViolations());
    }

    // ───────────── 파일 ─────────────

    private static SpriteProject Reload(SpriteProject p)
    {
        using var ms = new MemoryStream();
        ProjectIO.Save(p, ms, null);
        ms.Position = 0;
        return ProjectIO.Load(ms, null);
    }

    private static JsonObject ProjectJson(byte[] zipBytes)
    {
        using var zip = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
        using var reader = new StreamReader(zip.GetEntry(ProjectIO.ProjectEntryName)!.Open());
        return JsonNode.Parse(reader.ReadToEnd())!.AsObject();
    }

    [Fact]
    public void File_RoundTripsModeAndPalette_WithoutBumpingTheVersion()
    {
        var p = Rgb();
        Draw(p, 1, 1, Green);
        p.AddPaletteColor(new Color32(1, 2, 3));
        using var ms = new MemoryStream();
        ProjectIO.Save(p, ms, null);

        var json = ProjectJson(ms.ToArray());
        Assert.Equal(ProjectIO.CurrentVersion, (int)json["version"]!);
        Assert.Equal("Indexed", (string)json["colorMode"]!);
        Assert.Equal(["#FF0000", "#00FF00", "#0000FF", "#010203"], json["palette"]!.AsArray().Select(n => (string)n!));

        var q = Reload(p);
        Assert.Equal(ColorMode.Indexed, q.ColorMode);
        Assert.Equal(p.Palette, q.Palette);
        Assert.Equal(Green, q.GetCel(0, 0)![1, 1]);
        IndexedAssert.Holds(q);
        // 읽은 문서에서도 팔레트 색을 바꾸면 그림이 따라 바뀐다
        q.SetPaletteColor(1, White);
        Assert.Equal(White, q.GetCel(0, 0)![1, 1]);

        // RGB 모드로 되돌려도 팔레트는 파일에 남는다
        p.ConvertToRgba();
        var r = Reload(p);
        Assert.Equal(ColorMode.Rgba, r.ColorMode);
        Assert.Equal(p.Palette, r.Palette);
    }

    [Fact]
    public void File_WithoutTheFields_OpensAsRgb()
    {
        // 팔레트를 쓰지 않은 문서는 예전과 같은 project.json(새 필드 없음)
        var p = new SpriteProject(4, 4);
        p.SetCel(0, 0, TestUtil.RandomImage(4, 4, seed: 31));
        using var ms = new MemoryStream();
        ProjectIO.Save(p, ms, null);
        var json = ProjectJson(ms.ToArray());
        Assert.False(json.ContainsKey("colorMode"));
        Assert.False(json.ContainsKey("palette"));
        var q = Reload(p);
        Assert.Equal(ColorMode.Rgba, q.ColorMode);
        Assert.Empty(q.Palette);
        Assert.Equal(p.GetCel(0, 0)!.Pixels, q.GetCel(0, 0)!.Pixels);

        // 이 기능이 없던 때 저장한 파일(버전 6 고정 파일)
        var old = ProjectIO.Load(TestUtil.Fixture(Path.Combine("tree", "group-skins-v6.chickxel")), null);
        Assert.Equal(ColorMode.Rgba, old.ColorMode);
        Assert.Empty(old.Palette);
    }

    /// <summary>project.json의 colorMode·palette를 손으로 바꾼 파일.</summary>
    private static SpriteProject LoadEdited(SpriteProject p, Action<JsonObject> edit)
    {
        var ms = new MemoryStream();
        ProjectIO.Save(p, ms, null);
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Update, leaveOpen: true))
        {
            var entry = zip.GetEntry(ProjectIO.ProjectEntryName)!;
            JsonObject json;
            using (var reader = new StreamReader(entry.Open())) json = JsonNode.Parse(reader.ReadToEnd())!.AsObject();
            edit(json);
            entry.Delete();
            using var writer = new StreamWriter(zip.CreateEntry(ProjectIO.ProjectEntryName).Open());
            writer.Write(json.ToJsonString());
        }
        ms.Position = 0;
        return ProjectIO.Load(ms, null);
    }

    [Fact]
    public void File_FromOutside_IsConformedOrFallsBackToRgb()
    {
        var p = new SpriteProject(4, 4);
        var cel = TestUtil.RandomImage(4, 4, seed: 41);
        p.SetCel(0, 0, cel.Clone());
        p.SetFullCel(0, 0, TestUtil.RandomImage(7, 4, seed: 42), new Point(-2, 0));

        // 인덱스 모드라고 적었지만 셀에 팔레트 밖 색이 든 파일: 읽으면서 맞춘다
        var q = LoadEdited(p, json =>
        {
            json["colorMode"] = "Indexed";
            json["palette"] = new JsonArray("#FF0000", "#00ff00", "bogus", "#FF0000", "#0000FF80", "#00000010");
        });
        Assert.Equal([Red, Green, Blue], q.Palette); // 못 읽는 색·겹치는 색·투명에 가까운 색은 뺌
        IndexedAssert.Holds(q);

        // 쓸 색이 없는 인덱스 파일·모르는 모드 이름은 RGB로 연다(그림은 그대로)
        var stored = p.GetCel(0, 0)!.Pixels;
        var empty = LoadEdited(p, json => { json["colorMode"] = "Indexed"; json["palette"] = new JsonArray(); });
        Assert.Equal(ColorMode.Rgba, empty.ColorMode);
        Assert.Equal(stored, empty.GetCel(0, 0)!.Pixels);
        var unknown = LoadEdited(p, json => { json["colorMode"] = "Cmyk"; json["palette"] = new JsonArray("#112233"); });
        Assert.Equal(ColorMode.Rgba, unknown.ColorMode);
        Assert.Equal([new Color32(0x11, 0x22, 0x33)], unknown.Palette);
        Assert.Equal(stored, unknown.GetCel(0, 0)!.Pixels);

        // 256색을 넘는 팔레트는 앞의 256색만
        var many = LoadEdited(p, json =>
        {
            json["colorMode"] = "Indexed";
            json["palette"] = new JsonArray([.. Enumerable.Range(0, 300).Select(i => (JsonNode)$"#{i:X6}")]);
        });
        Assert.Equal(256, many.Palette.Count);
        IndexedAssert.Holds(many);
    }

    [Fact]
    public void SaveCopy_CarriesModeAndPalette()
    {
        using var tmp = new TempDir();
        var p = Rgb();
        Draw(p, 0, 0, Blue);
        var copy = ProjectIO.SnapshotForSave(p, tmp.File("a.chickxel"), null);
        Assert.Equal(ColorMode.Indexed, copy.ColorMode);
        Assert.Equal(p.Palette, copy.Palette);
        IndexedAssert.Holds(copy);
    }

    // ───────────── 편집 기록 파일 ─────────────

    [Fact]
    public void UndoHistoryFile_RestoresModeAndPaletteOfEveryStep()
    {
        using var tmp = new TempDir();
        var file = tmp.File("a.chickxel");
        var dir = tmp.File("history");
        var p = new SpriteProject(4, 4);
        Draw(p, 0, 0, new Color32(240, 10, 10));
        p.ConvertToIndexed([Red, Green, Blue]);
        Draw(p, 1, 1, Green);
        p.SetPaletteColor(1, White);
        p.RemovePaletteColors([2]);
        p.ConvertToRgba();
        p.Undo(); // 다시 실행 한 단계
        ProjectIO.Save(p, file, null);
        UndoHistoryIO.Write(UndoHistoryIO.Capture(p, 1000)!, dir);

        var q = ProjectIO.Load(file, null);
        Assert.Equal(p.History.UndoCount + 1, UndoHistoryIO.Read(q, dir));

        static (ColorMode, string, string) State(SpriteProject s)
            => (s.ColorMode, string.Join(",", s.Palette.Select(c => c.ToHex())), string.Join(",", s.GetCel(0, 0)?.Pixels.Select(c => c.Argb.ToString("X8")) ?? []));
        static List<(ColorMode, string, string)> Walk(SpriteProject s)
        {
            var states = new List<(ColorMode, string, string)> { State(s) };
            while (s.History.CanRedo) { s.Redo(); states.Add(State(s)); }
            while (s.History.CanUndo)
            {
                s.Undo();
                states.Add(State(s));
                if (s.IsIndexed) IndexedAssert.Holds(s);
            }
            return states;
        }
        var expected = Walk(p);
        Assert.Equal(expected, Walk(q));
        Assert.Contains(expected, s => s.Item1 == ColorMode.Indexed && s.Item2 == "#FF0000,#FFFFFF,#0000FF");

        // 읽은 기록의 인덱스 상태로 돌아가 이어서 편집해도 불변식이 지켜진다
        while (!q.IsIndexed) q.Redo();
        Draw(q, 2, 2, new Color32(3, 250, 3));
        IndexedAssert.Holds(q);
    }
}
