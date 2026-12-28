using System.Drawing;
using System.IO.Compression;
using System.Text.Json.Nodes;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

namespace Chickxel.Core.Tests;

/// <summary>
/// 레이어 블렌드 모드·클리핑·마스크: 모드 식(사양 식과 ±1), 합성 규칙(클리핑 묶음·마스크·부모 덩어리·불투명도·효과·타일맵·스킨), 기본값이면 예전과 같은 결과,
/// 효과 끈 화면·썸네일·내보내기 합성, 파일·실행취소·기록, 복제·합치기.
/// </summary>
public class LayerBlendTests
{
    private static readonly Color32 Red = new(255, 0, 0);
    private static readonly Color32 Blue = new(0, 0, 255);
    private static readonly Color32 White = new(255, 255, 255);

    public static TheoryData<LayerBlendMode> Modes => new(Enum.GetValues<LayerBlendMode>());

    // ───────────── 기준 식(W3C Compositing and Blending Level 1, 0~1 실수) ─────────────

    private static double Lum(double[] c) => 0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2];

    private static double[] ClipColor(double[] c)
    {
        double l = Lum(c), n = c.Min(), x = c.Max();
        if (n < 0) c = [.. c.Select(v => l + (v - l) * l / (l - n))];
        if (x > 1) c = [.. c.Select(v => l + (v - l) * (1 - l) / (x - l))];
        return c;
    }

    private static double[] SetLum(double[] c, double l)
    {
        double d = l - Lum(c);
        return ClipColor([c[0] + d, c[1] + d, c[2] + d]);
    }

    private static double Sat(double[] c) => c.Max() - c.Min();

    private static double[] SetSat(double[] c, double s)
    {
        double max = c.Max(), min = c.Min();
        return max > min ? [.. c.Select(v => (v - min) * s / (max - min))] : [0, 0, 0];
    }

    private static double Separable(LayerBlendMode mode, double cb, double cs)
    {
        static double Multiply(double b, double s) => b * s;
        static double Screen(double b, double s) => b + s - b * s;
        static double HardLight(double b, double s) => s <= 0.5 ? Multiply(b, 2 * s) : Screen(b, 2 * s - 1);
        return mode switch
        {
            LayerBlendMode.Normal => cs,
            LayerBlendMode.Multiply => Multiply(cb, cs),
            LayerBlendMode.Screen => Screen(cb, cs),
            LayerBlendMode.Overlay => HardLight(cs, cb),
            LayerBlendMode.Darken => Math.Min(cb, cs),
            LayerBlendMode.Lighten => Math.Max(cb, cs),
            LayerBlendMode.ColorDodge => cb == 0 ? 0 : cs == 1 ? 1 : Math.Min(1, cb / (1 - cs)),
            LayerBlendMode.ColorBurn => cb == 1 ? 1 : cs == 0 ? 0 : 1 - Math.Min(1, (1 - cb) / cs),
            LayerBlendMode.HardLight => HardLight(cb, cs),
            LayerBlendMode.SoftLight => cs <= 0.5
                ? cb - (1 - 2 * cs) * cb * (1 - cb)
                : cb + (2 * cs - 1) * ((cb <= 0.25 ? ((16 * cb - 12) * cb + 4) * cb : Math.Sqrt(cb)) - cb),
            LayerBlendMode.Difference => Math.Abs(cb - cs),
            LayerBlendMode.Exclusion => cb + cs - 2 * cb * cs,
            LayerBlendMode.Addition => Math.Min(1, cb + cs),
            LayerBlendMode.Subtract => Math.Max(0, cb - cs),
            LayerBlendMode.Divide => cb == 0 ? 0 : cb >= cs ? 1 : cb / cs,
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
    }

    private static double[] Mixed(LayerBlendMode mode, double[] cb, double[] cs) => mode switch
    {
        LayerBlendMode.Hue => SetLum(SetSat(cs, Sat(cb)), Lum(cb)),
        LayerBlendMode.Saturation => SetLum(SetSat(cb, Sat(cs)), Lum(cb)),
        LayerBlendMode.Color => SetLum(cs, Lum(cb)),
        LayerBlendMode.Luminosity => SetLum(cb, Lum(cs)),
        _ => [Separable(mode, cb[0], cs[0]), Separable(mode, cb[1], cs[1]), Separable(mode, cb[2], cs[2])],
    };

    /// <summary>사양의 합성 식: co = αs(1 − αb)Cs + αb(1 − αs)Cb + αsαb·B(Cb, Cs), αo = αs + αb(1 − αs). 색마다 0~255 실수(알파 포함).</summary>
    private static double[] Reference(Color32 dst, Color32 src, LayerBlendMode mode, double opacity = 1)
    {
        double ab = dst.A / 255.0, a = src.A / 255.0 * opacity;
        double[] cb = [dst.R / 255.0, dst.G / 255.0, dst.B / 255.0], cs = [src.R / 255.0, src.G / 255.0, src.B / 255.0];
        double ao = a + ab * (1 - a);
        if (ao == 0) return [0, 0, 0, 0];
        var mix = ab == 0 ? cs : Mixed(mode, cb, cs);
        return [.. Enumerable.Range(0, 3).Select(i => (a * (1 - ab) * cs[i] + ab * (1 - a) * cb[i] + a * ab * mix[i]) / ao * 255), ao * 255];
    }

    /// <summary>레이어 불투명도를 곱한 픽셀(합성은 알파 × 불투명도를 8비트로 반올림한 뒤 섞는다 — 예전 보통 합성과 같은 규칙).</summary>
    private static Color32 Faded(Color32 c, int opacity) => c.WithAlpha((byte)((c.A * opacity + 127) / 255));

    private static void AssertNear(double[] expected, Color32 actual, string what)
    {
        double[] got = [actual.R, actual.G, actual.B, actual.A];
        // 알파 0이면 색은 뜻이 없다
        for (int i = expected[3] < 0.5 ? 3 : 0; i < 4; i++)
            Assert.True(Math.Abs(expected[i] - got[i]) <= 1.0, $"{what}: 채널 {i} 기대 {expected[i]:0.##}, 결과 {got[i]}");
    }

    private static readonly Color32[] Samples =
    [
        new(0, 0, 0), new(255, 255, 255), new(128, 128, 128), new(255, 0, 0), new(0, 255, 0), new(0, 0, 255), new(30, 200, 90), new(250, 240, 10),
        new(64, 64, 200, 128), new(200, 30, 60, 64), new(10, 20, 30, 250), new(128, 0, 255, 1), new(77, 150, 33, 200), new(63, 64, 65), new(191, 127, 128),
    ];

    [Theory]
    [MemberData(nameof(Modes))]
    public void EveryMode_MatchesTheSpecFormula_WithinOne(LayerBlendMode mode)
    {
        foreach (var dst in Samples)
            foreach (var src in Samples)
                AssertNear(Reference(dst, src, mode), LayerBlend.Over(dst, src, mode), $"{mode} {src} 위 {dst}");
        // 투명한 바탕에는 위 색 그대로, 투명한 위 색은 바탕 그대로
        Assert.Equal(new Color32(10, 20, 30, 40), LayerBlend.Over(default, new Color32(10, 20, 30, 40), mode));
        Assert.Equal(new Color32(10, 20, 30, 40), LayerBlend.Over(new Color32(10, 20, 30, 40), default, mode));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public void Flatten_BlendsTheUpperLayerWithEverythingBelow(LayerBlendMode mode)
    {
        // 16×15 = 아래 견본 × 위 견본 조합 전부, 위 레이어 불투명도 180
        int n = Samples.Length;
        var p = new SpriteProject(n, n);
        var bottom = new PixelImage(n, n);
        var top = new PixelImage(n, n);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bottom[x, y] = Samples[x];
                top[x, y] = Samples[y];
            }
        p.SetCel(0, 0, bottom);
        var upper = p.AddLayer();
        p.SetCel(1, 0, top);
        p.SetLayerBlending(1, blend: mode, opacity: 180);
        var flat = p.Flatten(0);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                AssertNear(Reference(Samples[x], Faded(Samples[y], 180), mode), flat[x, y], $"{mode} ({x}, {y})");
        // 화면(효과 끔)·내보내기 합성도 같은 그림
        Assert.True(p.PlanFrameRaw(0).Render().ContentEquals(flat));
        Assert.True(p.FlattenDressed(0, null).ContentEquals(flat));
        Assert.Same(upper, p.Layers[1]);
    }

    // ───────────── 기본값이면 예전과 같은 결과 ─────────────

    [Fact]
    public void DefaultLayers_RenderExactlyLikePlainSourceOver()
    {
        var p = new SpriteProject(9, 7);
        p.SetCel(0, 0, TestUtil.RandomImage(9, 7, 1));
        p.AddLayer();
        p.SetCel(1, 0, TestUtil.RandomImage(9, 7, 2));
        p.SetLayerProperties(1, opacity: 140);
        var group = p.AddEmptyParent("G");
        var a = p.AddPart(group, "A", 4, 3, new Point(1, 2));
        p.SetCel(p.IndexOf(a), 0, TestUtil.RandomImage(4, 3, 3));
        var b = p.AddPart(group, "B", 5, 5, new Point(3, 1));
        p.SetCel(p.IndexOf(b), 0, TestUtil.RandomImage(5, 5, 4));
        p.SetLayerProperties(p.IndexOf(group), opacity: 99);
        Assert.False(p.UsesLayerBlending);

        var expected = new PixelImage(9, 7);
        expected.Composite(p.GetCel(0, 0)!);
        expected.Composite(p.GetCel(1, 0)!, 0, 0, 140);
        var block = new PixelImage(9, 7);
        block.Composite(p.GetCel(a, p.Frames[0])!, 1, 2);
        block.Composite(p.GetCel(b, p.Frames[0])!, 3, 1);
        expected.Composite(block, 0, 0, 99);
        Assert.True(p.Flatten(0).ContentEquals(expected));
        // 블렌드 합성 함수도 보통 모드면 같은 바이트
        var again = new PixelImage(9, 7);
        again.Composite(p.GetCel(0, 0)!, 0, 0, 255, LayerBlendMode.Normal);
        again.Composite(p.GetCel(1, 0)!, 0, 0, 140, LayerBlendMode.Normal);
        again.Composite(block, 0, 0, 99, LayerBlendMode.Normal);
        Assert.True(again.ContentEquals(expected));
    }

    // ───────────── 클리핑 ─────────────

    private static PixelImage Filled(int w, int h, Color32 c, Rectangle? area = null)
    {
        var image = new PixelImage(w, h);
        image.FillRect(area ?? image.Bounds, c);
        return image;
    }

    /// <summary>4×4: 바닥(초록 전체) · 바탕(빨강, 왼쪽 2열 — (0,0)은 반투명) · 그 위 레이어(파랑 전체).</summary>
    private static (SpriteProject P, Layer Floor, Layer Base, Layer Top) ClipScene()
    {
        var p = new SpriteProject(4, 4);
        p.SetCel(0, 0, Filled(4, 4, new Color32(0, 255, 0)));
        var basis = p.AddLayer();
        var shape = Filled(4, 4, Red, new Rectangle(0, 0, 2, 4));
        shape[0, 0] = new Color32(255, 0, 0, 128);
        p.SetCel(1, 0, shape);
        var top = p.AddLayer();
        p.SetCel(2, 0, Filled(4, 4, Blue));
        return (p, p.Layers[0], basis, top);
    }

    [Fact]
    public void ClippedLayer_ShowsOnlyInsideTheBase_AndBlendsWithTheBaseColor()
    {
        var (p, _, basis, top) = ClipScene();
        p.SetLayerBlending(2, clip: true);
        var flat = p.Flatten(0);
        Assert.Equal(Blue, flat[1, 1]); // 바탕 안: 클리핑한 레이어
        Assert.Equal(new Color32(0, 255, 0), flat[3, 3]); // 바탕 밖: 바닥 그대로
        // 반투명 바탕 픽셀: 묶음 색은 파랑(바탕 색을 다 덮음), 알파는 바탕 알파 그대로 → 초록 위에 128/255
        AssertNear(Reference(new Color32(0, 255, 0), new Color32(0, 0, 255, 128), LayerBlendMode.Normal), flat[0, 0], "반투명 바탕");
        Assert.Same(basis, p.ClipBaseOf(top));

        // 클리핑한 레이어의 블렌드 모드는 바탕 색과 섞이고(곱하기: 빨강 × 회색), 불투명도는 그 레이어에만
        p.SetCel(2, 0, Filled(4, 4, new Color32(128, 128, 128)));
        p.SetLayerBlending(2, blend: LayerBlendMode.Multiply);
        AssertNear([128, 0, 0, 255], p.Flatten(0)[1, 1], "곱하기 클리핑");
        p.SetLayerBlending(2, blend: LayerBlendMode.Normal, opacity: 128);
        AssertNear([255 - 127 * 128 / 255.0, 128 * 128 / 255.0, 128 * 128 / 255.0, 255], p.Flatten(0)[1, 1], "반투명 클리핑");
    }

    [Fact]
    public void ClipGroup_SharesOneBase_FollowsItsOpacityBlendAndVisibility()
    {
        var (p, _, basis, _) = ClipScene();
        var third = p.AddLayer();
        p.SetCel(3, 0, Filled(4, 4, White, new Rectangle(0, 2, 4, 2)));
        p.SetLayerBlending(2, clip: true);
        p.SetLayerBlending(3, clip: true);
        Assert.Same(basis, p.ClipBaseOf(third)); // 연달아 클리핑한 레이어는 같은 바탕
        var flat = p.Flatten(0);
        Assert.Equal((Blue, White, new Color32(0, 255, 0)), (flat[1, 0], flat[1, 3], flat[3, 3]));

        // 바탕의 불투명도·블렌드 모드는 묶음 전체에
        p.SetLayerBlending(1, opacity: 128);
        AssertNear(Reference(new Color32(0, 255, 0), White, LayerBlendMode.Normal, 128 / 255.0), p.Flatten(0)[1, 3], "묶음 불투명도");
        p.SetLayerBlending(1, opacity: 255, blend: LayerBlendMode.Difference);
        AssertNear([255, 0, 255, 255], p.Flatten(0)[1, 3], "묶음 블렌드"); // |초록 − 흰색|
        p.SetLayerBlending(1, blend: LayerBlendMode.Normal);

        // 바탕을 숨기면 클리핑한 레이어도 함께 숨는다
        p.SetLayerProperties(1, visible: false);
        Assert.True(p.Flatten(0).ContentEquals(Filled(4, 4, new Color32(0, 255, 0))));
        p.SetLayerProperties(1, visible: true);
        // 클리핑한 레이어 하나만 숨기면 나머지는 그대로
        p.SetLayerProperties(2, visible: false);
        Assert.Equal((Red, White), (p.Flatten(0)[1, 0], p.Flatten(0)[1, 3]));
    }

    [Fact]
    public void BottomTopLevelLayer_HasNoBase_SoClippingDoesNothing()
    {
        var (p, floor, _, top) = ClipScene();
        var before = p.Flatten(0);
        p.SetLayerBlending(0, clip: true);
        Assert.Null(p.ClipBaseOf(floor));
        Assert.True(p.Flatten(0).ContentEquals(before));
        // 그 위에서 클리핑한 레이어들은 그 맨 아래 레이어가 바탕
        p.SetLayerBlending(1, clip: true);
        p.SetLayerBlending(2, clip: true);
        Assert.Same(floor, p.ClipBaseOf(top));
        Assert.Equal(Blue, p.Flatten(0)[3, 3]);
    }

    [Fact]
    public void FirstChild_ClipsToTheParentsOwnPicture()
    {
        var p = new SpriteProject(4, 4);
        var parent = p.AddPart(null, "몸", 4, 4, Point.Empty);
        p.SetCel(p.IndexOf(parent), 0, Filled(4, 4, Red, new Rectangle(1, 1, 2, 2)));
        var shade = p.AddPart(parent, "그늘", 4, 4, Point.Empty);
        p.SetCel(p.IndexOf(shade), 0, Filled(4, 4, Blue, new Rectangle(0, 0, 4, 2)));
        var above = p.AddPart(parent, "위", 2, 1, new Point(0, 3));
        p.SetCel(p.IndexOf(above), 0, Filled(2, 1, White));
        p.SetLayerBlending(p.IndexOf(shade), clip: true);
        Assert.Same(parent, p.ClipBaseOf(shade));
        var flat = p.Flatten(0);
        Assert.Equal((Blue, Red, default(Color32), White), (flat[1, 1], flat[1, 2], flat[0, 0], flat[0, 3]));
        // 부모 불투명도는 덩어리 전체에 한 번
        p.SetLayerProperties(p.IndexOf(parent), opacity: 128);
        Assert.Equal((new Color32(0, 0, 255, 128), new Color32(255, 255, 255, 128)), (p.Flatten(0)[1, 1], p.Flatten(0)[0, 3]));
        // 부모 그림이 없는 프레임에서는 클리핑한 자식이 보이지 않는다
        p.SetCel(p.IndexOf(parent), 0, null);
        Assert.Equal(default, p.Flatten(0)[1, 1]);
        Assert.Equal(new Color32(255, 255, 255, 128), p.Flatten(0)[0, 3]);
    }

    // ───────────── 마스크 ─────────────

    [Fact]
    public void MaskLayer_MultipliesTheAlphaOfTheSiblingBelow_AndIsNotDrawn()
    {
        var (p, _, _, top) = ClipScene(); // 초록 바닥 · 빨강 왼쪽 2열 · 파랑 전체
        var maskImage = Filled(4, 4, White, new Rectangle(0, 0, 4, 2));
        maskImage[3, 0] = new Color32(0, 0, 0, 128); // 색은 상관없고 알파만 쓴다
        var mask = p.AddLayer();
        p.SetCel(3, 0, maskImage);
        p.SetLayerBlending(3, mask: true);
        var flat = p.Flatten(0);
        Assert.Equal(Blue, flat[2, 1]); // 마스크 안: 파랑
        Assert.Equal(Red, flat[1, 3]); // 마스크 밖: 파랑이 가려져 그 아래(빨강)
        Assert.Equal(new Color32(0, 255, 0), flat[3, 3]);
        AssertNear(Reference(new Color32(0, 255, 0), new Color32(0, 0, 255, 128), LayerBlendMode.Normal), flat[3, 0], "반투명 마스크");

        // 세기(마스크 레이어 불투명도): 낮추면 가려진 자리가 덜 가려진다
        p.SetLayerBlending(3, opacity: 128);
        AssertNear(Reference(Red, new Color32(0, 0, 255, 127), LayerBlendMode.Normal), p.Flatten(0)[1, 3], "마스크 세기");
        p.SetLayerBlending(3, opacity: 255);
        // 숨긴 마스크·그림 없는 마스크는 가리지 않는다
        p.SetLayerProperties(3, visible: false);
        Assert.Equal(Blue, p.Flatten(0)[1, 3]);
        p.SetLayerProperties(3, visible: true);
        p.SetCel(3, 0, new PixelImage(4, 4));
        Assert.Equal(Blue, p.Flatten(0)[1, 3]);
        p.SetCel(3, 0, null);
        Assert.Equal(Blue, p.Flatten(0)[1, 3]);
        Assert.Same(top, p.Layers[2]);
        Assert.Same(mask, p.Layers[3]);
    }

    [Fact]
    public void Masks_Stack_AndMaskAWholeBlock_AndCombineWithClipping()
    {
        var p = new SpriteProject(4, 4);
        p.SetCel(0, 0, Filled(4, 4, new Color32(0, 255, 0)));
        var group = p.AddEmptyParent("G");
        var a = p.AddPart(group, "A", 4, 4, Point.Empty);
        p.SetCel(p.IndexOf(a), 0, Filled(4, 4, Red, new Rectangle(0, 0, 2, 4)));
        var b = p.AddPart(group, "B", 4, 4, Point.Empty);
        p.SetCel(p.IndexOf(b), 0, Filled(4, 4, Blue, new Rectangle(2, 0, 2, 4)));
        var m1 = p.AddMaskLayer(p.IndexOf(group));
        var m2 = p.AddLayer();
        p.SetLayerBlending(p.IndexOf(m2), mask: true);
        Assert.True(p.Flatten(0)[0, 0] == Red && p.Flatten(0)[3, 3] == Blue); // 다 불투명한 마스크 + 그림 없는 마스크

        // 마스크 둘: 위쪽 두 줄 ∩ 왼쪽 세 열만 남는다(부모 덩어리의 자손까지)
        p.SetCel(p.IndexOf(m1), 0, Filled(4, 4, White, new Rectangle(0, 0, 4, 2)));
        p.SetCel(p.IndexOf(m2), 0, Filled(4, 4, White, new Rectangle(0, 0, 3, 4)));
        var flat = p.Flatten(0);
        var green = new Color32(0, 255, 0);
        Assert.Equal((Red, Blue, green, green), (flat[0, 0], flat[2, 1], flat[3, 0], flat[0, 2]));

        // 마스크로 가린 덩어리가 바탕이면 클리핑한 레이어도 가려진 모양 안에만
        var top = p.AddLayer();
        p.SetCel(p.IndexOf(top), 0, Filled(4, 4, White));
        p.SetLayerBlending(p.IndexOf(top), clip: true);
        Assert.Same(group, p.ClipBaseOf(top));
        flat = p.Flatten(0);
        Assert.Equal((White, White, green, green), (flat[0, 0], flat[2, 1], flat[3, 0], flat[0, 2]));
        // 클리핑한 레이어 자신의 마스크
        var m3 = p.AddMaskLayer(p.IndexOf(top));
        p.SetCel(p.IndexOf(m3), 0, Filled(4, 4, White, new Rectangle(0, 0, 1, 4)));
        flat = p.Flatten(0);
        Assert.Equal((White, Blue, green), (flat[0, 0], flat[2, 1], flat[3, 0]));
    }

    [Fact]
    public void AddMaskLayer_CoversEveryFrameWithOneLinkedOpaqueCel_OneUndoStep()
    {
        var p = new SpriteProject(4, 4);
        p.AddFrame();
        p.SetCel(0, 0, Filled(4, 4, Red));
        p.SetCel(0, 1, Filled(4, 4, Blue));
        var before = (p.Flatten(0), p.Flatten(1));
        int undo = p.History.UndoCount;
        var mask = p.AddMaskLayer(0);
        Assert.Equal(undo + 1, p.History.UndoCount);
        Assert.True(mask is { IsMask: true, Kind: LayerKind.Normal, Parent: null });
        Assert.Equal(1, p.IndexOf(mask));
        Assert.True(p.AreCelsLinked(1, 0, 1));
        Assert.True(p.GetCel(1, 0)!.ContentEquals(Filled(4, 4, White)));
        Assert.True(p.Flatten(0).ContentEquals(before.Item1) && p.Flatten(1).ContentEquals(before.Item2));

        // 지우개로 지운 자리가 가려진다(링크라 모든 프레임에)
        p.BeginCelStroke(1, 0).Set(2, 2, default);
        Assert.True(p.CommitCelStroke("지우기"));
        Assert.Equal((default(Color32), default(Color32), Red), (p.Flatten(0)[2, 2], p.Flatten(1)[2, 2], p.Flatten(0)[0, 0]));
        p.Undo();
        p.Undo();
        Assert.Single(p.Layers);
        p.Redo();
        Assert.True(p.Layers[1].IsMask);

        // 부모 아래 레이어의 마스크는 같은 부모 아래 자리 있는 레이어(캔버스 크기), 자동 배치 부모 아래는 거부
        var group = p.AddEmptyParent("G");
        var part = p.AddPart(group, "A", 2, 2, new Point(1, 1));
        var partMask = p.AddMaskLayer(p.IndexOf(part));
        Assert.True(partMask.IsPart && ReferenceEquals(partMask.Parent, group) && partMask.PartRect == new Rectangle(0, 0, 4, 4));
        Assert.Equal([part, partMask], p.ChildrenOf(group));
        PartsTests.AssertHierarchy(p);
        p.SetChildLayout(group, new GroupLayout());
        Assert.Throws<InvalidOperationException>(() => p.AddMaskLayer(p.IndexOf(part)));
    }

    // ───────────── 부모 덩어리·효과·타일맵·스킨 ─────────────

    [Fact]
    public void ParentWithBlendMode_BlendsItsWholeBlockOnce()
    {
        var p = new SpriteProject(2, 1);
        p.SetCel(0, 0, Filled(2, 1, new Color32(200, 100, 50)));
        var group = p.AddEmptyParent("G");
        var a = p.AddPart(group, "A", 2, 1, Point.Empty);
        p.SetCel(p.IndexOf(a), 0, Filled(2, 1, new Color32(128, 128, 128)));
        var b = p.AddPart(group, "B", 1, 1, Point.Empty);
        p.SetCel(p.IndexOf(b), 0, Filled(1, 1, new Color32(255, 255, 255, 128)));
        p.SetLayerBlending(p.IndexOf(group), blend: LayerBlendMode.Multiply, opacity: 200);

        var block = new PixelImage(2, 1);
        block.Composite(p.GetCel(a, p.Frames[0])!);
        block.Composite(p.GetCel(b, p.Frames[0])!);
        var flat = p.Flatten(0);
        for (int x = 0; x < 2; x++)
            AssertNear(Reference(new Color32(200, 100, 50), block[x, 0], LayerBlendMode.Multiply, 200 / 255.0), flat[x, 0], $"덩어리 {x}");

        // 부모가 보통 모드면 자식의 블렌드 모드는 덩어리 아래 그림과 바로 섞인다
        p.SetLayerBlending(p.IndexOf(group), blend: LayerBlendMode.Normal, opacity: 255);
        p.SetLayerBlending(p.IndexOf(a), blend: LayerBlendMode.Multiply);
        AssertNear(Reference(new Color32(200, 100, 50), new Color32(128, 128, 128), LayerBlendMode.Multiply), p.Flatten(0)[1, 0], "자식 블렌드");
        // 접힌 부모 칸 썸네일: 덩어리만 따로(아래 그림 없이) 그리므로 자식 그림 그대로
        Assert.Equal(new Color32(128, 128, 128), p.PlanCelThumbnail(p.IndexOf(group), 0, withChildren: true)!.Render()[1, 0]);
    }

    [Fact]
    public void Effects_AreAppliedBeforeBlendClipAndMask()
    {
        // 1px 빨강 점 + 파랑 외곽선(자기 셀 효과) → 십자 모양 5px이 마스크·클리핑의 모양이 된다
        var p = new SpriteProject(5, 5);
        p.SetCel(0, 0, Filled(5, 5, new Color32(0, 255, 0)));
        var dot = p.AddLayer();
        p.SetCel(1, 0, Filled(5, 5, Red, new Rectangle(2, 2, 1, 1)));
        p.SetLayerEffects(1, [new OutlineEffect { Color = Blue }]);
        var cover = p.AddLayer();
        p.SetCel(2, 0, Filled(5, 5, White));
        p.SetLayerBlending(2, clip: true);
        var flat = p.Flatten(0);
        var green = new Color32(0, 255, 0);
        Assert.Equal((White, White, green), (flat[2, 2], flat[2, 1], flat[1, 1])); // 외곽선까지가 바탕

        // 효과 입은 레이어를 마스크로: 외곽선까지 십자 모양으로 아래 형제(초록 바닥)를 가린다
        p.SetLayerBlending(2, clip: false);
        p.SetLayerProperties(2, visible: false);
        p.SetLayerBlending(1, mask: true);
        flat = p.Flatten(0);
        Assert.Equal((green, green, default(Color32)), (flat[2, 2], flat[2, 1], flat[1, 1]));
        // 효과 끈 화면: 마스크 그림 그대로(점 하나)
        var raw = p.PlanFrameRaw(0).Render();
        Assert.Equal((green, default(Color32)), (raw[2, 2], raw[2, 1]));
        Assert.Same(dot, p.Layers[1]);
        Assert.Same(cover, p.Layers[2]);
    }

    [Fact]
    public void SubtreeEffect_AndBlendMode_OnTheSameParent()
    {
        var p = new SpriteProject(5, 5);
        p.SetCel(0, 0, Filled(5, 5, new Color32(100, 100, 100)));
        var group = p.AddEmptyParent("G");
        var a = p.AddPart(group, "A", 1, 1, new Point(2, 2));
        p.SetCel(p.IndexOf(a), 0, Filled(1, 1, White));
        p.SetLayerEffects(p.IndexOf(group), [new OutlineEffect { Color = new Color32(255, 0, 0), IncludeChildren = true }]);
        p.SetLayerBlending(p.IndexOf(group), blend: LayerBlendMode.Multiply);
        var flat = p.Flatten(0);
        AssertNear([100, 100, 100, 255], flat[2, 2], "흰색 × 회색");
        AssertNear([100, 0, 0, 255], flat[2, 1], "외곽선(빨강) × 회색");
        Assert.Equal(new Color32(100, 100, 100), flat[0, 0]);
    }

    [Fact]
    public void TilemapLayer_CanBlendAndBeMasked()
    {
        var ts = Tileset.Create("t", 4, 4) with
        {
            Floors = [new TileFloor(1, "바닥")],
            Tiles = [new TileDef { Id = 1, Image = TestUtil.RandomImage(4, 4, 7), Floor = 1 }],
        };
        var p = new SpriteProject(8, 4);
        var grey = new Color32(128, 128, 128);
        p.SetCel(0, 0, Filled(8, 4, grey));
        var tiles = p.AddTilemapLayer(ts);
        p.SetTileMap(tiles, TileMap.Empty.With(1, new Point(0, 0), new TileCell(1)).With(1, new Point(1, 0), new TileCell(1)), "칸");
        var plain = p.Flatten(0);
        var tile = p.PlanFrame(0, layerFilter: l => l.IsTilemap).Render();
        Assert.False(tile.IsRegionEmpty(tile.Bounds));

        p.SetLayerBlending(p.IndexOf(tiles), blend: LayerBlendMode.Multiply);
        var flat = p.Flatten(0);
        for (int i = 0; i < flat.Pixels.Length; i++)
            AssertNear(Reference(grey, tile.Pixels[i], LayerBlendMode.Multiply), flat.Pixels[i], $"타일 {i}");

        // 오른쪽 칸을 가리는 마스크
        p.SetLayerBlending(p.IndexOf(tiles), blend: LayerBlendMode.Normal);
        var mask = p.AddMaskLayer(p.IndexOf(tiles));
        p.SetCel(p.IndexOf(mask), 0, Filled(8, 4, White, new Rectangle(0, 0, 4, 4)));
        flat = p.Flatten(0);
        Assert.True(flat.Crop(new Rectangle(0, 0, 4, 4)).ContentEquals(plain.Crop(new Rectangle(0, 0, 4, 4))));
        Assert.True(flat.Crop(new Rectangle(4, 0, 4, 4)).ContentEquals(Filled(4, 4, grey)));
    }

    [Fact]
    public void DressedExport_UsesTheSkinCelAsClipBaseAndMask()
    {
        var p = new SpriteProject(4, 1);
        var body = p.Layers[0];
        p.SetCel(0, 0, Filled(4, 1, Red, new Rectangle(0, 0, 2, 1)));
        var wide = p.AddSkin(body, "넓은");
        p.SetCel(0, 0, Filled(4, 1, Red, new Rectangle(0, 0, 3, 1)));
        p.SetActiveSkin(body, body.Skins[0]);
        var top = p.AddLayer();
        p.SetCel(1, 0, Filled(4, 1, Blue));
        p.SetLayerBlending(1, clip: true);
        Assert.Equal((Blue, default(Color32)), (p.Flatten(0)[1, 0], p.Flatten(0)[2, 0]));
        var dressed = p.FlattenDressed(0, new Dictionary<Layer, Skin> { [body] = wide });
        Assert.Equal((Blue, Blue, default(Color32)), (dressed[1, 0], dressed[2, 0], dressed[3, 0]));
        // 뺀 레이어(숨긴 것처럼)가 바탕이면 클리핑한 레이어도 빠진다
        Assert.True(p.FlattenDressed(0, null, [body]).IsRegionEmpty(new Rectangle(0, 0, 4, 1)));
        Assert.Same(top, p.Layers[1]);
    }

    // ───────────── 주변 그림(자기 그림 거르기) ─────────────

    [Fact]
    public void FilteredPlans_KeepTheShapeOfClippedAndMaskedLayers()
    {
        var (p, _, basis, top) = ClipScene();
        p.SetLayerBlending(2, clip: true);
        // 바탕 그림을 걸러도(다른 레이어 흐리게·부위 화면의 주변) 클리핑한 레이어는 바탕 모양 안에만 남는다
        var around = p.PlanFrame(0, layerFilter: l => !ReferenceEquals(l, basis)).Render();
        Assert.Equal((Blue, new Color32(0, 255, 0)), (around[1, 1], around[3, 3]));
        var raw = p.PlanFrameRaw(0, l => !ReferenceEquals(l, basis)).Render();
        Assert.True(raw.ContentEquals(around));
        // 클리핑한 레이어만 골라 그려도(보이는 대로 복사) 같은 모양
        var only = p.PlanFrame(0, layerFilter: l => ReferenceEquals(l, top)).Render();
        Assert.Equal((Blue, default(Color32)), (only[1, 1], only[3, 3]));

        // 마스크 그림을 걸러도 대상은 가려진 그대로
        p.SetLayerBlending(2, clip: false);
        var mask = p.AddMaskLayer(2);
        p.SetCel(3, 0, Filled(4, 4, White, new Rectangle(0, 0, 4, 1)));
        var withoutMask = p.PlanFrame(0, layerFilter: l => !ReferenceEquals(l, mask)).Render();
        Assert.True(withoutMask.ContentEquals(p.Flatten(0)));
        Assert.Equal((Blue, Red), (withoutMask[0, 0], withoutMask[0, 2]));
    }

    // ───────────── 파일·실행취소·기록 ─────────────

    private static int FileVersion(MemoryStream file)
    {
        using var zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
        using var json = zip.GetEntry(ProjectIO.ProjectEntryName)!.Open();
        return JsonNode.Parse(json)!["version"]!.GetValue<int>();
    }

    [Fact]
    public void File_KeepsBlendClipMask_AndOnlyThenUsesTheNewerVersion()
    {
        var (p, _, _, _) = ClipScene();
        using var plain = new MemoryStream();
        ProjectIO.Save(p, plain, null);
        Assert.Equal(ProjectIO.CurrentVersion, FileVersion(plain)); // 기능을 쓰지 않으면 예전 판 그대로

        p.SetLayerBlending(1, blend: LayerBlendMode.SoftLight);
        p.SetLayerBlending(2, clip: true, opacity: 77);
        var mask = p.AddMaskLayer(2);
        p.SetCel(3, 0, Filled(4, 4, White, new Rectangle(1, 1, 2, 2)));
        using var file = new MemoryStream();
        ProjectIO.Save(p, file, null);
        Assert.Equal(ProjectIO.LayerBlendVersion, FileVersion(file));
        file.Position = 0;
        var q = ProjectIO.Load(file, null);
        Assert.Equal(p.Layers.Select(l => (l.BlendMode, l.ClipToBelow, l.IsMask, l.Opacity)), q.Layers.Select(l => (l.BlendMode, l.ClipToBelow, l.IsMask, l.Opacity)));
        Assert.True(q.Flatten(0).ContentEquals(p.Flatten(0)));
        Assert.True(q.Layers[3].IsMask && mask.IsMask);
        // 저장 썸네일도 같은 합성
        file.Position = 0;
        using (var zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true))
        using (var png = zip.GetEntry(ProjectIO.ThumbnailEntryName)!.Open())
        {
            var bytes = new MemoryStream();
            png.CopyTo(bytes);
            bytes.Position = 0;
            Assert.True(PngIO.Load(bytes).ContentEquals(p.Flatten(0)));
        }
    }

    [Fact]
    public void OlderFiles_LoadWithDefaults_AndNewerFilesAreRejected()
    {
        static MemoryStream Zip(string json)
        {
            var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            using (var w = new StreamWriter(zip.CreateEntry("project.json").Open()))
                w.Write(json);
            ms.Position = 0;
            return ms;
        }
        var old = ProjectIO.Load(Zip("""{ "version": 7, "width": 2, "height": 2, "layers": [ { "name": "A", "opacity": 200 }, { "name": "B" } ], "frames": [ {} ] }"""), null);
        Assert.All(old.Layers, l => Assert.False(l.HasBlending));
        Assert.Equal(200, (int)old.Layers[0].Opacity);
        var current = ProjectIO.Load(Zip("""
            { "version": 9, "width": 2, "height": 2, "frames": [ {} ],
              "layers": [ { "name": "A" }, { "name": "B", "blend": "ColorBurn", "clip": true }, { "name": "M", "mask": true } ] }
            """), null);
        Assert.Equal((LayerBlendMode.ColorBurn, true, false), (current.Layers[1].BlendMode, current.Layers[1].ClipToBelow, current.Layers[1].IsMask));
        Assert.True(current.Layers[2].IsMask);
        var newer = Assert.Throws<InvalidDataException>(() => ProjectIO.Load(Zip("""{ "version": 10, "width": 2, "height": 2 }"""), null));
        Assert.Contains("10", newer.Message);
    }

    [Fact]
    public void SetLayerBlending_IsOneUndoStep_AndHistorySurvivesSaving()
    {
        using var tmp = new TempDir();
        var (p, _, _, _) = ClipScene();
        var before = p.Flatten(0);
        int undo = p.History.UndoCount;
        Assert.False(p.SetLayerBlending(2)); // 바뀌는 것이 없으면 기록 없음
        Assert.False(p.SetLayerBlending(2, blend: LayerBlendMode.Normal, clip: false, mask: false, opacity: 255));
        Assert.Equal(undo, p.History.UndoCount);
        Assert.True(p.SetLayerBlending(2, blend: LayerBlendMode.Screen, clip: true, opacity: 100));
        Assert.Equal(undo + 1, p.History.UndoCount);
        var after = p.Flatten(0);
        Assert.False(after.ContentEquals(before));
        p.Undo();
        Assert.Equal((LayerBlendMode.Normal, false, (byte)255), (p.Layers[2].BlendMode, p.Layers[2].ClipToBelow, p.Layers[2].Opacity));
        Assert.True(p.Flatten(0).ContentEquals(before));
        p.Redo();
        Assert.Equal((LayerBlendMode.Screen, true, (byte)100), (p.Layers[2].BlendMode, p.Layers[2].ClipToBelow, p.Layers[2].Opacity));
        p.AddMaskLayer(1);

        // 기록 저장 왕복: 다시 연 문서에서 실행취소·다시 실행이 같은 상태를 낸다
        var file = tmp.File("a.chickxel");
        ProjectIO.Save(p, file, null);
        var dir = tmp.File("history");
        UndoHistoryIO.Write(UndoHistoryIO.Capture(p, 1000)!, dir);
        var q = ProjectIO.Load(file, null);
        Assert.Equal(p.History.UndoCount, UndoHistoryIO.Read(q, dir));
        q.Undo(); // 마스크 더하기
        Assert.Equal(3, q.Layers.Count);
        Assert.True(q.Flatten(0).ContentEquals(after));
        q.Undo(); // 블렌드·클리핑·불투명도
        Assert.False(q.UsesLayerBlending);
        Assert.True(q.Flatten(0).ContentEquals(before));
        q.Redo();
        q.Redo();
        Assert.Equal(p.Layers.Select(l => (l.BlendMode, l.ClipToBelow, l.IsMask, l.Opacity)), q.Layers.Select(l => (l.BlendMode, l.ClipToBelow, l.IsMask, l.Opacity)));
        Assert.True(q.Flatten(0).ContentEquals(p.Flatten(0)));
    }

    [Fact]
    public void Preview_ShowsWithoutHistory_CancelRestores_CommitIsOneUndoStep()
    {
        var (p, _, _, _) = ClipScene();
        var before = p.Flatten(0);
        int undo = p.History.UndoCount;
        var original = LayerBlending.Of(p.Layers[2]);
        // 고르는 동안: 화면은 바뀌고 기록은 없다
        p.PreviewLayerBlending(2, new LayerBlending(LayerBlendMode.Multiply, true, false, 128));
        var shown = p.Flatten(0);
        Assert.False(shown.ContentEquals(before));
        p.PreviewLayerBlending(2, new LayerBlending(LayerBlendMode.Difference, true, false, 200));
        Assert.Equal(undo, p.History.UndoCount);
        // 취소: 처음 값으로
        p.EndLayerBlendingPreview(2, original, commit: false);
        Assert.Equal(original, LayerBlending.Of(p.Layers[2]));
        Assert.Equal(undo, p.History.UndoCount);
        Assert.True(p.Flatten(0).ContentEquals(before));
        // 확인: 여러 번 고쳐도 한 단계
        p.PreviewLayerBlending(2, new LayerBlending(LayerBlendMode.Difference, false, false, 200));
        p.PreviewLayerBlending(2, new LayerBlending(LayerBlendMode.Multiply, true, false, 128));
        p.EndLayerBlendingPreview(2, original, commit: true);
        Assert.Equal(undo + 1, p.History.UndoCount);
        Assert.True(p.Flatten(0).ContentEquals(shown));
        p.Undo();
        Assert.Equal(original, LayerBlending.Of(p.Layers[2]));
        // 고른 값이 처음과 같으면 기록 없음
        p.PreviewLayerBlending(2, original);
        p.EndLayerBlendingPreview(2, original, commit: true);
        Assert.Equal(undo, p.History.UndoCount);
    }

    // ───────────── 복제·합치기 ─────────────

    [Fact]
    public void DuplicateAndPaste_KeepBlendClipMask()
    {
        var (p, _, _, _) = ClipScene();
        p.SetLayerBlending(2, blend: LayerBlendMode.Overlay, clip: true);
        var copy = p.DuplicateLayer(2);
        Assert.Equal((LayerBlendMode.Overlay, true, false), (copy.BlendMode, copy.ClipToBelow, copy.IsMask));
        var mask = p.AddMaskLayer(1);
        var maskCopy = p.DuplicateLayer(p.IndexOf(mask));
        Assert.True(maskCopy.IsMask);
        var pasted = p.DuplicateLayers("붙이기", [copy]);
        Assert.Equal((LayerBlendMode.Overlay, true), (pasted[0].BlendMode, pasted[0].ClipToBelow));
    }

    [Fact]
    public void MergeDown_KeepsWhatWasVisible_ForClippingMaskAndBlend()
    {
        // 클리핑한 레이어를 바탕에 합치기: 바탕 모양 안에만 합쳐져 화면이 그대로
        var (p, _, _, _) = ClipScene();
        p.SetLayerBlending(2, clip: true, opacity: 150, blend: LayerBlendMode.Multiply);
        var seen = p.Flatten(0);
        p.MergeLayerDown(2);
        Assert.Equal(2, p.Layers.Count);
        Assert.False(p.Layers[1].HasBlending);
        Assert.True(p.Flatten(0).ContentEquals(seen));
        Assert.Equal(default, p.GetCel(1, 0)![3, 3]);
        p.Undo();
        Assert.True(p.Layers[2].ClipToBelow && p.Flatten(0).ContentEquals(seen));

        // 마스크를 아래와 합치기 = 마스크 적용(세기까지), 그림 없는 프레임은 그대로
        var (m, _, _, _) = ClipScene();
        m.AddFrame();
        m.SetCel(2, 1, Filled(4, 4, Blue));
        var mask = m.AddMaskLayer(2);
        m.UnlinkCels([(3, 0), (3, 1)]);
        m.SetCel(3, 0, Filled(4, 4, White, new Rectangle(0, 0, 4, 2)));
        m.SetCel(3, 1, null);
        m.SetLayerBlending(3, opacity: 200);
        var (seen0, seen1) = (m.Flatten(0), m.Flatten(1));
        m.MergeLayerDown(3);
        Assert.Equal(3, m.Layers.Count);
        Assert.DoesNotContain(mask, m.Layers);
        Assert.True(m.Flatten(0).ContentEquals(seen0) && m.Flatten(1).ContentEquals(seen1));
        Assert.Equal(55, (int)m.GetCel(2, 0)![0, 3].A); // 255 × (1 − 200/255)
        Assert.Equal(255, (int)m.GetCel(2, 1)![0, 3].A);

        // 블렌드 모드 레이어를 불투명한 아래 레이어에 합치기: 그 모드로 섞은 색이 남는다
        var b = new SpriteProject(1, 1);
        b.SetCel(0, 0, Filled(1, 1, new Color32(200, 100, 50)));
        b.AddLayer();
        b.SetCel(1, 0, Filled(1, 1, new Color32(128, 128, 128)));
        b.SetLayerBlending(1, blend: LayerBlendMode.Screen);
        var blended = b.Flatten(0);
        b.MergeLayerDown(1);
        Assert.True(b.Flatten(0).ContentEquals(blended));
    }

    // ───────────── 3D 레이어 · 시트 내보내기 ─────────────

    [Fact]
    public void ModelLayer_CanBlendAndBeMasked_AndTheSheetExportMatchesTheScreen()
    {
        using var tmp = new TempDir();
        var p = new SpriteProject(48, 48);
        var under = new Color32(200, 100, 50);
        p.SetCel(0, 0, Filled(48, 48, under));
        var model = p.AddModelLayer(Model3DLayerTests.BoxModel(tmp), new Size(32, 32));
        p.SetLayerProperties(0, visible: false);
        var alone = p.Flatten(0);
        p.SetLayerProperties(0, visible: true);
        Assert.Contains(alone.Pixels.ToArray(), c => c.A > 0);

        p.SetLayerBlending(p.IndexOf(model), blend: LayerBlendMode.Multiply);
        var blended = p.Flatten(0);
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 48; x++)
                Assert.Equal(LayerBlend.Over(under, alone[x, y], LayerBlendMode.Multiply), blended[x, y]);

        // 마스크: 위쪽 절반만 남긴다(아래쪽은 바탕 그대로)
        var mask = p.AddMaskLayer(p.IndexOf(model));
        p.SetCel(p.IndexOf(mask), 0, Filled(48, 48, White, new Rectangle(0, 0, 48, 24)));
        var masked = p.Flatten(0);
        for (int y = 0; y < 48; y++)
            for (int x = 0; x < 48; x++)
                Assert.Equal(y < 24 ? blended[x, y] : under, masked[x, y]);

        // 프레임 시트 내보내기도 화면과 같은 합성
        Assert.True(ProjectExport.BuildSheet(p, "x").Image.ContentEquals(masked));
    }

    // ───────────── 레이어를 따로 내보내는 경로 ─────────────

    [Fact]
    public void PartsAtlasAndAnimationImport_LeaveMaskLayersOut_AndKeepEachLayersOwnPicture()
    {
        var p = new SpriteProject(4, 4);
        var body = p.AddPart(null, "몸", 4, 4, Point.Empty);
        p.SetCel(p.IndexOf(body), 0, Filled(4, 4, Red));
        var arm = p.AddPart(body, "팔", 2, 2, Point.Empty);
        p.SetCel(p.IndexOf(arm), 0, Filled(2, 2, Blue));
        p.SetLayerBlending(p.IndexOf(arm), blend: LayerBlendMode.Multiply, clip: true);
        var mask = p.AddMaskLayer(p.IndexOf(arm));

        // 아틀라스: 마스크 레이어는 스프라이트가 되지 않고, 다른 레이어는 블렌드·클리핑·마스크를 입히지 않은 자기 그림 그대로
        var parts = ProjectExport.BuildPartsSheet(p, "p");
        Assert.Equal(2, parts.Entries.Count);
        Assert.DoesNotContain(parts.Entries, e => ReferenceEquals(e.Part, mask));
        var armRect = parts.Entries.Single(e => ReferenceEquals(e.Part, arm)).Rect;
        Assert.Equal(Blue, parts.Image[armRect.X, armRect.Y]);

        // 애니메이션 탭: 마스크 레이어는 숨긴 오브젝트
        var objects = Chickxel.Core.Animation.AnimProjectImport.FromProject(p);
        Assert.Equal([mask.Name], objects.Where(o => !o.Visible).Select(o => o.SourceLayer).ToArray());
    }
}
