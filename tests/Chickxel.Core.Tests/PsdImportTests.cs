using System.Buffers.Binary;
using System.Drawing;
using System.IO.Compression;
using System.Text;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;
using Xunit;

namespace Chickxel.Core.Tests;

/// <summary>
/// PSD 가져오기: 실제 프로그램(Photoshop 2021·Krita·psd-tools)이 쓴 파일(<c>tests/fixtures/psd</c> — 기대 그림은 그 프로그램이 낸 PNG)과
/// 손으로 만든 바이트(압축 방식·색 모드·경계·악성 사례).
/// </summary>
public class PsdImportTests
{
    private static string Fixture(string name) => TestUtil.Fixture(Path.Combine("psd", name));

    private static PixelImage Png(string name) => PngIO.Load(Fixture(name));

    /// <summary>보이는 색이 같은지(알파 0은 색과 관계없이 같음). <paramref name="tolerance"/>는 채널마다 허용하는 차이.</summary>
    private static void AssertSame(PixelImage expected, PixelImage actual, int tolerance = 0)
    {
        Assert.Equal(expected.Size, actual.Size);
        for (int i = 0; i < expected.Pixels.Length; i++)
        {
            var (e, a) = (expected.Pixels[i], actual.Pixels[i]);
            if (Color32.SameVisible(e, a)) continue;
            int diff = Math.Max(Math.Max(Math.Abs(e.R - a.R), Math.Abs(e.G - a.G)), Math.Max(Math.Abs(e.B - a.B), Math.Abs(e.A - a.A)));
            Assert.True(diff <= tolerance, $"({i % expected.Width}, {i / expected.Width}): {e} != {a}");
        }
    }

    private static string Tree(SpriteProject p)
        => string.Join(" | ", Enumerable.Range(0, p.Layers.Count).Reverse().Select(i =>
        {
            var l = p.Layers[i];
            return $"{new string('>', p.DepthOf(l))}{l.Name}:{(l.IsPart ? "P" : "N")}{(l.Visible ? "" : "h")}{l.Opacity}";
        }));

    /// <summary>블렌드 모드·클리핑·마스크를 쓰는 레이어들(위 → 아래).</summary>
    private static string Roles(SpriteProject p)
        => string.Join(" | ", p.Layers.Reverse().Where(l => l.HasBlending).Select(l =>
            $"{l.Name}:{(l.IsMask ? "mask" : "")}{(l.ClipToBelow ? "clip" : "")}{(l.BlendMode != LayerBlendMode.Normal ? l.BlendMode.ToString() : "")}"));

    private static SpriteProject SaveAndReload(SpriteProject p)
    {
        var path = Path.Combine(Path.GetTempPath(), $"psd-import-{Guid.NewGuid():N}.chickxel");
        try
        {
            ProjectIO.Save(p, path, null);
            return ProjectIO.Load(path, null);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ───────────── 실제 프로그램이 쓴 파일 ─────────────

    [Fact]
    public void Photoshop_LayerTree_KeepsGroupsOpacityVisibilityAndMatchesExport()
    {
        var result = PsdImport.Import(Fixture("ps-layers.psd"));
        var p = result.Project;
        Assert.False(result.FromComposite);
        Assert.Empty(result.Warnings);
        Assert.Equal(new Size(24, 16), p.Size);
        Assert.Single(p.Frames);
        // 위 → 아래. 그룹 = 자식이 있는 빈 레이어, 그룹 안 = 자리 있는 레이어, 맨 위 단계 = 일반 레이어
        Assert.Equal("한글 レイヤー:N255 | empty:N255 | glass:N255 | edge:N255 | body:P255 | >hidden:Ph255 | >inner:P153 | >>dot2:P128 | >>dot1:P255 | >torso:P255 | base:N255", Tree(p));
        var body = p.Layers.Single(l => l.Name == "body");
        var inner = p.Layers.Single(l => l.Name == "inner");
        Assert.Equal(["torso", "inner", "hidden"], p.ChildrenOf(body).Select(l => l.Name));
        Assert.Equal(["dot1", "dot2"], p.ChildrenOf(inner).Select(l => l.Name));
        Assert.Null(p.GetOwnCel(body, p.Frames[0]));
        Assert.Equal(new Rectangle(10, 7, 4, 4), p.Layers.Single(l => l.Name == "dot2").PartRect);
        Assert.Equal(new Rectangle(0, 0, 24, 16), body.PartRect);
        // 문서 밖으로 나간 레이어: 캔버스 안은 셀, 밖은 캔버스 밖 그림
        int edge = p.Layers.ToList().FindIndex(l => l.Name == "edge");
        var (full, origin) = p.GetFullCel(edge, 0);
        Assert.Equal(new Point(-3, -2), origin);
        Assert.Equal(new Color32(0, 220, 220), full.Get(0, 0));
        Assert.Equal(new Color32(0, 220, 220), p.GetCel(edge, 0)!.Get(2, 3));
        Assert.True(p.GetCel(edge, 0)!.Get(3, 3).IsTransparent);
        Assert.True(p.IsCelEmpty(p.Layers.ToList().FindIndex(l => l.Name == "empty"), 0));
        // 그리는 차례가 Photoshop과 같다: 평탄화 = Photoshop이 낸 PNG
        AssertSame(Png("ps-layers.png"), p.Flatten(0));
    }

    [Theory]
    [InlineData("ps-layers-large.psb", "ps-layers.png")] // 큰 문서 형식(8바이트 길이, 4바이트 RLE 줄 길이)
    [InlineData("ps-16bit.psd", "ps-layers.png")] // 16비트: 레이어가 'Lr16' 블록에, 예측 있는 ZIP
    [InlineData("ps-gray.psd", "ps-gray.png")]
    [InlineData("kr-groups.psd", "kr-groups.png")] // Krita: 그룹 중첩·숨김·불투명도·문서 밖
    [InlineData("pt-normal.psd", "pt-normal.png")] // psd-tools: 그대로·RLE·ZIP·예측 ZIP, 접은 그룹
    public void RealFiles_FlattenMatchesTheProgramExport(string psd, string png)
        => AssertSame(Png(png), PsdImport.Import(Fixture(psd)).Project.Flatten(0));

    [Theory]
    [InlineData("ps-features.psd", "ps-features.png", 1)] // Photoshop: 곱하기·스크린 80%·오버레이 그룹·클리핑·마스크·칠 불투명도
    [InlineData("ps-masks.psd", "ps-masks.png", 1)] // Photoshop: 가리기 마스크·농도·사용자 + 벡터·꺼 둔 마스크·그룹 마스크·연결 끊은 마스크
    [InlineData("pt-features.psd", "pt-features.png", 1)] // psd-tools: 곱하기 + 불투명도, 클리핑, 마스크(0·128·255)
    [InlineData("pt-clipmask.psd", "pt-clipmask.png", 1)] // psd-tools: 마스크 있는 클리핑 바탕·마스크 있는 클리핑 레이어·그룹 마스크·문서 밖으로 나간 마스크
    [InlineData("pt-blend.psd", "pt-blend.png", 1)] // psd-tools: 블렌드 모드 18가지 × (불투명·반투명한 바탕, 불투명·반투명한 위 레이어)
    public void RealFiles_BlendClippingAndMasks_FlattenLikeTheProgram_AndSurviveSaving(string psd, string png, int tolerance)
    {
        var p = PsdImport.Import(Fixture(psd)).Project;
        Assert.True(p.UsesLayerBlending);
        var flat = p.Flatten(0);
        AssertSame(Png(png), flat, tolerance);
        // 저장하고 다시 열어도 블렌드 모드·클리핑·마스크가 그대로다
        var loaded = SaveAndReload(p);
        Assert.Equal(Tree(p), Tree(loaded));
        Assert.Equal(Roles(p), Roles(loaded));
        AssertSame(flat, loaded.Flatten(0));
    }

    [Theory]
    [InlineData("ps-layers.psd", "ps-layers.png", 0)] // 흰 바탕에 섞인 합성 그림을 되돌림(불투명·완전 투명은 정확)
    [InlineData("ps-16bit.psd", "ps-layers.png", 0)]
    [InlineData("ps-gray.psd", "ps-gray.png", 1)] // 반투명 픽셀은 되돌릴 때 반올림 1
    [InlineData("ps-features.psd", "ps-features.png", 0)]
    [InlineData("ps-special.psd", "ps-special.png", 0)]
    [InlineData("kr-groups.psd", "kr-groups.png", 0)] // Krita는 색을 섞지 않고 적는다(되돌리지 않음)
    [InlineData("ps-32bit.psd", "ps-32bit.png", 1)] // 선형 프로필 → sRGB 곡선
    [InlineData("ps-32bit-noprofile.psd", "ps-32bit.png", 1)] // 프로필이 없으면 선형으로 본다
    [InlineData("ps-lab.psd", "ps-lab.png", 1)]
    public void RealFiles_CompositeMatchesTheProgramExport(string psd, string png, int tolerance)
    {
        using var file = PsdFile.Open(Fixture(psd));
        Assert.True(file.HasRealComposite);
        AssertSame(Png(png), file.ReadComposite(), tolerance);
    }

    [Theory]
    [InlineData("ps-indexed.psd", "ps-indexed.png", PsdColorMode.Indexed)] // 팔레트 + 투명 인덱스
    [InlineData("ps-bitmap.psd", "ps-bitmap.png", PsdColorMode.Bitmap)]
    [InlineData("ps-flat.psd", "ps-flat.png", PsdColorMode.Rgb)]
    public void Photoshop_FilesWithoutLayers_ImportTheComposite(string psd, string png, PsdColorMode mode)
    {
        using var file = PsdFile.Open(Fixture(psd));
        Assert.Equal(mode, file.ColorMode);
        Assert.Empty(file.Layers);
        var result = PsdImport.Import(file, "flat");
        Assert.True(result.FromComposite);
        var layer = Assert.Single(result.Project.Layers);
        Assert.Equal("flat", layer.Name);
        Assert.Equal(LayerKind.Normal, layer.Kind);
        AssertSame(Png(png), result.Project.Flatten(0));
    }

    [Fact]
    public void Photoshop_SavedSelectionChannel_IsNotTransparency()
    {
        // 레이어가 없는 파일의 넷째 채널은 저장한 선택 영역이다(레이어 수가 음수일 때만 투명도) — 불투명하게 읽고 한 번 알린다.
        using var file = PsdFile.Open(Fixture("ps-flat.psd"));
        Assert.Equal(4, file.Channels);
        Assert.False(file.HasTransparency);
        Assert.Equal(1, file.ExtraChannels);
        var result = PsdImport.Import(file);
        Assert.All(result.Project.Flatten(0).Pixels, c => Assert.Equal(255, c.A));
        Assert.Equal([CoreStrings.FormatPsd_WarnExtraChannels(count: 1)], result.Warnings);
    }

    [Fact]
    public void Photoshop_DeepColor_ReducesToEightBitsAndWarns()
    {
        var sixteen = PsdImport.Import(Fixture("ps-16bit.psd"));
        Assert.Equal([CoreStrings.FormatPsd_WarnDepth(depth: 16)], sixteen.Warnings);
        // 32비트: 불투명·완전 투명 픽셀은 8비트 원본과 1 이내(반투명한 곳은 Photoshop이 선형 빛으로 섞어 다름 — 경고)
        var result = PsdImport.Import(Fixture("ps-32bit.psd"));
        Assert.Equal([CoreStrings.Psd_WarnDepth32], result.Warnings);
        var p = result.Project;
        Assert.Equal(11, p.Layers.Count);
        int torso = p.Layers.ToList().FindIndex(l => l.Name == "torso");
        Assert.All(p.GetCel(torso, 0)!.Pixels, c => Assert.Equal(new Color32(200, 40, 40), c));
        var eightBit = PsdImport.Import(Fixture("ps-layers.psd")).Project;
        for (int i = 0; i < p.Layers.Count; i++)
        {
            Assert.Equal(eightBit.Layers[i].Name, p.Layers[i].Name);
            if (eightBit.GetCel(i, 0) is { } cel) AssertSame(cel, p.GetCel(i, 0)!, tolerance: 1);
            else Assert.Null(p.GetCel(i, 0));
        }
    }

    [Theory]
    [InlineData("ps-cmyk.psd", PsdColorMode.Cmyk, "CMYK")]
    [InlineData("ps-lab.psd", PsdColorMode.Lab, "Lab")]
    public void Photoshop_CmykAndLab_KeepStructureAndAlphaAndWarn(string psd, PsdColorMode mode, string name)
    {
        using var file = PsdFile.Open(Fixture(psd));
        Assert.Equal(mode, file.ColorMode);
        var result = PsdImport.Import(file);
        Assert.Equal([CoreStrings.FormatPsd_WarnColorMode(mode: name)], result.Warnings);
        var rgb = PsdImport.Import(Fixture("ps-layers.psd")).Project;
        Assert.Equal(Tree(rgb), Tree(result.Project));
        // 모양(알파)은 RGB 문서와 같다 — 색만 근사
        var (want, got) = (rgb.Flatten(0), result.Project.Flatten(0));
        for (int i = 0; i < want.Pixels.Length; i++) Assert.InRange(got.Pixels[i].A - want.Pixels[i].A, -1, 1);
    }

    [Fact]
    public void Photoshop_Lab_OpaquePixelsConvertWithinOne()
    {
        // 불투명한 레이어 픽셀은 Photoshop의 Lab → sRGB 변환과 1 이내(반투명한 곳은 Lab에서 섞여 다름).
        // Photoshop이 RGB → Lab으로 바꿀 때 디더를 넣어 한 색(200, 40, 40)이던 칠이 픽셀마다 ±2쯤 흔들린다 — 그래서 Photoshop이 낸 PNG의 같은 자리와 견준다.
        var p = PsdImport.Import(Fixture("ps-lab.psd")).Project;
        var torso = p.Layers.Single(l => l.Name == "torso");
        Assert.Equal(new Rectangle(6, 4, 8, 8), torso.PartRect);
        var cel = p.GetCel(p.IndexOf(torso), 0)!;
        var want = Png("ps-lab.png");
        // 다른 레이어가 덮지 않는 왼쪽 두 열(문서 x = 6·7)
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 2; x++)
            {
                var (c, e) = (cel.Get(x, y), want.Get(6 + x, 4 + y));
                Assert.Equal(255, c.A);
                Assert.InRange(c.R, e.R - 1, e.R + 1);
                Assert.InRange(c.G, e.G - 1, e.G + 1);
                Assert.InRange(c.B, e.B - 1, e.B + 1);
                Assert.InRange(c.R, 197, 203);
                Assert.InRange(c.G, 37, 43);
                Assert.InRange(c.B, 37, 43);
            }
    }

    [Fact]
    public void Photoshop_BlendClippingMaskAndFillOpacity_AreCarriedIntoTheDocument()
    {
        var result = PsdImport.Import(Fixture("ps-features.psd"));
        var p = result.Project;
        PsdImportedLayer Of(string name) => result.Layers.Single(l => l.Layer.Name == name);
        // 결과의 줄은 가져온 레이어마다 하나다(마스크 레이어는 그 레이어의 MaskLayer에)
        Assert.Equal(p.Layers.Where(l => !l.IsMask), result.Layers.Select(l => l.Layer));
        Assert.Equal("overlay group:Overlay | masked 마스크:mask | clipped:clip | screen:Screen | mul:Multiply", Roles(p));

        Assert.Equal(PsdBlendMode.Multiply, Of("mul").Source.BlendMode);
        Assert.Equal(PsdBlendMode.Screen, Of("screen").Source.BlendMode);
        Assert.Equal(204, Of("screen").Layer.Opacity);
        Assert.False(Of("clipbase").Source.Clipping);
        Assert.True(Of("clipped").Source.Clipping);
        Assert.Same(Of("clipbase").Layer, p.ClipBaseOf(Of("clipped").Layer));
        // 그룹의 블렌드 모드는 구역 구분 블록에 있다
        Assert.Equal(PsdBlendMode.Overlay, Of("overlay group").Source.BlendMode);
        Assert.True(Of("overlay group").Source.IsGroup);
        Assert.Equal(PsdBlendMode.Normal, Of("in group").Source.BlendMode);
        // 칠 불투명도는 불투명도에 곱한다: 80% × 50%
        Assert.Equal((204, 128), (Of("fillop").Source.Opacity, Of("fillop").Source.FillOpacity));
        Assert.Equal(102, Of("fillop").Layer.Opacity);

        // 선택 영역만 보이는 마스크: 영역 (13,10) 6×4는 모두 255, 밖은 기본값 0 → 바로 위의 마스크 레이어(그 영역만 불투명)
        var masked = Of("masked");
        var mask = masked.Source.Mask!;
        Assert.Equal(new Rectangle(13, 10, 6, 4), mask.Rect);
        Assert.Equal(0, mask.DefaultColor);
        Assert.False(mask.Disabled);
        Assert.Equal(new Rectangle(13, 10, 6, 4), masked.MaskRect);
        Assert.Equal(24, masked.MaskData!.Length);
        Assert.All(masked.MaskData, v => Assert.Equal(255, v));
        var maskLayer = masked.MaskLayer!;
        Assert.Equal(p.IndexOf(masked.Layer) + 1, p.IndexOf(maskLayer));
        Assert.Equal((true, true, 255, LayerKind.Normal), (maskLayer.IsMask, maskLayer.Visible, (int)maskLayer.Opacity, maskLayer.Kind));
        var shape = p.GetCel(p.IndexOf(maskLayer), 0)!;
        for (int y = 0; y < shape.Height; y++)
            for (int x = 0; x < shape.Width; x++)
                Assert.Equal(mask.Rect.Contains(x, y) ? 255 : 0, shape.Get(x, y).A);
        Assert.Null(Of("mul").MaskData);
        Assert.Null(Of("mul").MaskLayer);

        Assert.Empty(result.Warnings);
        AssertSame(Png("ps-features.png"), p.Flatten(0), tolerance: 1);
    }

    [Fact]
    public void PsdTools_MaskPixelsAndBlendOpacity_AreRead()
    {
        var result = PsdImport.Import(Fixture("pt-features.psd"));
        PsdImportedLayer Of(string name) => result.Layers.Single(l => l.Layer.Name == name);
        Assert.Equal(PsdBlendMode.Multiply, Of("multiply").Source.BlendMode);
        Assert.Equal((LayerBlendMode.Multiply, 200), (Of("multiply").Layer.BlendMode, (int)Of("multiply").Layer.Opacity));
        Assert.True(Of("clipped").Source.Clipping);
        Assert.True(Of("clipped").Layer.ClipToBelow);
        Assert.Same(Of("clip base").Layer, result.Project.ClipBaseOf(Of("clipped").Layer));
        var masked = Of("masked");
        Assert.Equal(new Rectangle(11, 6, 6, 4), masked.MaskRect);
        Assert.Equal(0, masked.MaskData![0]);
        Assert.Equal(128, masked.MaskData[^1]);
        Assert.Equal(22, masked.MaskData.Count(v => v == 255));
        // 맨 위 단계 레이어의 마스크는 캔버스 크기의 일반 마스크 레이어: 알파 = 마스크 값, 사각형 밖은 0
        var shape = result.Project.GetCel(result.Project.IndexOf(masked.MaskLayer!), 0)!;
        Assert.Equal((0, 255, 128, 0), (shape.Get(11, 6).A, shape.Get(12, 6).A, shape.Get(16, 9).A, shape.Get(10, 6).A));
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Photoshop_Masks_UserVectorGroupDisabledAndDensity_CarryWhatThePictureNeeds()
    {
        using var file = PsdFile.Open(Fixture("ps-masks.psd"));
        var result = PsdImport.Import(file);
        var p = result.Project;
        PsdImportedLayer Of(string name) => result.Layers.Single(l => l.Layer.Name == name);
        PsdMask Mask(string name) => Of(name).Source.Mask! with { Channel = null };
        Assert.Equal("unlinked 마스크:N255 | unlinked:N255 | gmask 마스크:N255 | gmask:P255 | >child:P255 | disabled 마스크:Nh255 | disabled:N255"
            + " | both 마스크:N255 | both:N255 | density 마스크:N128 | density:N255 | hide 마스크:N255 | hide:N255 | base:N255", Tree(p));

        // 선택 영역을 가린 마스크: 그림은 가린 영역(0)만이고 그 밖은 기본색 255(보임). 사각형은 문서 좌표(레이어는 (1, 1)에 있다).
        Assert.Equal(new PsdMask(new Rectangle(3, 2, 3, 3), 255, Disabled: false, RelativeToLayer: false, Invert: false, FromVector: false, Density: 255), Mask("hide"));
        Assert.Equal(new Rectangle(3, 2, 3, 3), Of("hide").MaskRect);
        Assert.Equal(new byte[9], Of("hide").MaskData);
        // 농도 50%: 값으로만 담기고 그림(모두 255)에는 입혀 있지 않다
        Assert.Equal(new PsdMask(new Rectangle(12, 2, 4, 4), 0, false, false, false, false, Density: 128), Mask("density"));
        Assert.All(Of("density").MaskData!, v => Assert.Equal(255, v));
        // 사용자 마스크 + 벡터 마스크: Mask는 둘을 합쳐 그려 둔 그림(왼쪽 한 줄은 벡터 마스크 밖 = 0), 사용자 마스크만은 UserMask에 따로
        var both = Of("both");
        Assert.True(both.Source.HasVectorMask);
        Assert.Equal(new PsdMask(new Rectangle(3, 10, 6, 4), 0, false, false, false, FromVector: true, Density: 255), Mask("both"));
        Assert.Equal(new Rectangle(3, 10, 6, 4), both.MaskRect);
        Assert.Equal(Enumerable.Range(0, 24).Select(i => (byte)(i % 6 == 0 ? 0 : 255)), both.MaskData);
        Assert.Equal(new PsdMask(new Rectangle(2, 10, 7, 4), 0, false, false, false, FromVector: false, Density: 255), both.Source.UserMask! with { Channel = null });
        var user = file.ReadMask(both.Source, both.Source.UserMask!, p.OverflowBounds)!.Value;
        Assert.Equal(new Rectangle(2, 10, 7, 4), user.Rect);
        Assert.All(user.Data, v => Assert.Equal(255, v));
        // 꺼 둔 마스크
        Assert.Equal(new PsdMask(new Rectangle(13, 10, 2, 2), 0, Disabled: true, false, false, false, 255), Mask("disabled"));
        // 그룹의 마스크(그룹 기록에 있다)
        Assert.True(Of("gmask").Source.IsGroup);
        Assert.Equal(new PsdMask(new Rectangle(18, 8, 5, 7), 0, false, false, false, false, 255), Mask("gmask"));
        Assert.Equal(35, Of("gmask").MaskData!.Length);
        Assert.Null(Of("child").Source.Mask);
        // 연결을 끊은 마스크: 플래그 비트 0이 서지만 사각형은 그대로 문서 좌표
        Assert.Equal(new PsdMask(new Rectangle(20, 2, 2, 2), 255, false, RelativeToLayer: true, false, false, 255), Mask("unlinked"));
        Assert.Null(Of("hide").Source.UserMask);

        // 마스크마다 가릴 레이어 바로 위(같은 부모)의 마스크 레이어가 된다: 농도 = 불투명도, 꺼 둔 마스크 = 숨긴 레이어, 그룹의 마스크는 그룹 위
        Assert.All(result.Layers.Where(l => l.MaskLayer is not null), l =>
        {
            Assert.Equal(p.IndexOf(l.Layer) + 1, p.IndexOf(l.MaskLayer!));
            Assert.Same(l.Layer.Parent, l.MaskLayer!.Parent);
        });
        Assert.Equal(["hide", "density", "both", "disabled", "gmask", "unlinked"], result.Layers.Where(l => l.MaskLayer is not null).Select(l => l.Layer.Name));
        Assert.Equal(128, Of("density").MaskLayer!.Opacity);
        Assert.False(Of("disabled").MaskLayer!.Visible);
        // 그림 밖이 보이는 마스크(기본색 255)는 캔버스를 다 덮고 가린 자리만 비어 있다
        var hide = p.GetCel(p.IndexOf(Of("hide").MaskLayer!), 0)!;
        Assert.Equal(24 * 16 - 9, hide.Pixels.Count(c => c.A == 255));
        Assert.Equal(0, hide.Get(4, 3).A);
        // 벡터 마스크는 그려 둔 그림(사용자 마스크와 합친 것)으로 온다
        Assert.Equal([CoreStrings.FormatPsd_WarnVectorAsPixels(count: 1)], result.Warnings);
        AssertSame(Png("ps-masks.png"), file.ReadComposite());
        AssertSame(Png("ps-masks.png"), p.Flatten(0), tolerance: 1);
    }

    [Fact]
    public void Photoshop_MaskParameters_FollowTheSeparateUserMask()
    {
        // 마스크 매개변수(농도)는 따로 둔 사용자 마스크 사각형 뒤에 온다(사양 문서의 순서와 다름 — Photoshop 2021이 쓴 파일)
        using var file = PsdFile.Open(Fixture("ps-maskparams.psd"));
        var result = PsdImport.Import(file);
        PsdImportedLayer Of(string name) => result.Layers.Single(l => l.Layer.Name == name);
        // 사용자 마스크만 + 농도 40%: 길이 20, 채움 자리에 매개변수
        Assert.Equal(new PsdMask(new Rectangle(2, 2, 3, 3), 0, false, false, false, false, Density: 102), Of("user params").Source.Mask! with { Channel = null });
        // 벡터 마스크만 + 벡터 마스크 농도 60%: 그려 둔 그림이 Mask에(FromVector)
        var vector = Of("vector params").Source;
        Assert.Equal(new PsdMask(new Rectangle(8, 1, 6, 5), 0, false, false, false, FromVector: true, Density: 255) { VectorDensity = 153 }, vector.Mask! with { Channel = null });
        Assert.Null(vector.UserMask);
        Assert.Equal(12, Of("vector params").MaskData!.Count(v => v == 255));
        // 둘 다 + 사용자 마스크 농도 80%: 사각형 둘 뒤에 매개변수
        var all = Of("all params").Source;
        Assert.Equal(new PsdMask(new Rectangle(4, 8, 7, 2), 0, false, false, false, FromVector: true, Density: 204), all.Mask! with { Channel = null });
        Assert.Equal(new PsdMask(new Rectangle(2, 8, 9, 2), 0, false, false, false, FromVector: false, Density: 204), all.UserMask! with { Channel = null });
        Assert.Equal(18, file.ReadMask(all, all.UserMask!, result.Project.OverflowBounds)!.Value.Data.Count(v => v == 255));
        // 벡터 마스크 둘은 그려 둔 그림으로 오고, 사용자 마스크와 합쳐 그린 그림에는 농도를 입히지 못한다
        Assert.Equal([CoreStrings.FormatPsd_WarnVectorAsPixels(count: 2), CoreStrings.FormatPsd_WarnMaskDensity(count: 1)], result.Warnings);
        Assert.Equal(102, Of("user params").MaskLayer!.Opacity);
        Assert.Equal(153, Of("vector params").MaskLayer!.Opacity);
        Assert.Equal(255, Of("all params").MaskLayer!.Opacity);
        AssertSame(Png("ps-maskparams.png"), file.ReadComposite());
        // 마스크 하나만 쓴 두 레이어는 농도까지 Photoshop의 그림과 같다. 둘 다 쓰고 사용자 마스크 농도를 낮춘 레이어(아래 5줄)는
        // 벡터 마스크만의 그림이 파일에 없어 정확히 되살릴 수 없다.
        var (want, got) = (Png("ps-maskparams.png"), result.Project.Flatten(0));
        for (int y = 0; y < 7; y++)
            for (int x = 0; x < want.Width; x++)
            {
                var (e, a) = (want.Get(x, y), got.Get(x, y));
                Assert.True(Math.Abs(e.R - a.R) <= 1 && Math.Abs(e.G - a.G) <= 1 && Math.Abs(e.B - a.B) <= 1 && e.A == a.A, $"({x}, {y}): {e} != {a}");
            }

        // 페더까지 준 파일: 매개변수는 사용자 마스크 농도 · 페더(8바이트 실수) · 벡터 마스크 농도 · 페더 차례(준 것만)
        using var feathered = PsdFile.Open(Fixture("ps-maskfeather.psd"));
        var one = feathered.Layers.Single(l => l.Name == "user feather").Mask!;
        Assert.Equal(new PsdMask(new Rectangle(2, 2, 3, 3), 0, false, false, false, false, Density: 102) { Feather = 1.5 }, one with { Channel = null });
        var four = feathered.Layers.Single(l => l.Name == "both feather");
        Assert.Equal(new PsdMask(new Rectangle(4, 8, 7, 2), 0, false, false, false, FromVector: true, Density: 204) { Feather = 0.5, VectorDensity = 179, VectorFeather = 2 },
            four.Mask! with { Channel = null });
        Assert.Equal(new Rectangle(2, 8, 9, 2), four.UserMask!.Rect);
        Assert.True(four.UserMask.HasData);
        AssertSame(Png("ps-maskfeather.png"), feathered.ReadComposite());
        // 페더는 옮기지 않고 알린다
        Assert.Equal(
        [
            CoreStrings.FormatPsd_WarnVectorAsPixels(count: 1),
            CoreStrings.FormatPsd_WarnMaskDensity(count: 1),
            CoreStrings.FormatPsd_WarnMaskFeather(count: 2),
        ], PsdImport.Import(feathered).Warnings);
    }

    [Fact]
    public void Photoshop_SpecialLayers_ImportRenderedPixelsOrSkipWithWarnings()
    {
        using var file = PsdFile.Open(Fixture("ps-special.psd"));
        Assert.Equal(
            [("base", PsdLayerKind.Pixels), ("label", PsdLayerKind.Text), ("solid", PsdLayerKind.Fill), ("styled", PsdLayerKind.Pixels), ("invert", PsdLayerKind.Adjustment)],
            file.Layers.Select(l => (l.Name, l.Kind)));
        Assert.True(file.Layers.Single(l => l.Name == "styled").HasEffects);
        var result = PsdImport.Import(file);
        // 글자·채우기 레이어는 파일에 그려 둔 픽셀로, 조정 레이어는 건너뜀
        Assert.Equal("styled:N255 | solid:N77 | label:N255 | base:N255", Tree(result.Project));
        int solid = result.Project.Layers.ToList().FindIndex(l => l.Name == "solid");
        Assert.All(result.Project.GetCel(solid, 0)!.Pixels, c => Assert.Equal(new Color32(30, 160, 60), c));
        int label = result.Project.Layers.ToList().FindIndex(l => l.Name == "label");
        Assert.False(result.Project.IsCelEmpty(label, 0));
        Assert.Equal(
        [
            CoreStrings.FormatPsd_WarnEffects(count: 1),
            CoreStrings.FormatPsd_WarnAdjustments(count: 1),
            CoreStrings.FormatPsd_WarnText(count: 1),
        ], result.Warnings);
    }

    [Fact]
    public void Krita_ClosedAndNestedGroups_KeepTheTree()
    {
        var p = PsdImport.Import(Fixture("kr-groups.psd")).Project;
        Assert.Equal("far:N255 | actors:P204 | >ghost:Ph255 | >items:P255 | >>green:P127 | >>gold:P255 | >red:P255 | base:N255", Tree(p));
        var closed = PsdImport.Import(Fixture("pt-normal.psd")).Project;
        Assert.Equal("outside:N255 | outer:P255 | >closed:P255 | >>rle:Ph255 | >>zip-predict:P255 | >zip:P255 | raw:N255", Tree(closed));
        Assert.True(closed.Layers.Single(l => l.Name == "closed").Collapsed);
        Assert.False(closed.Layers.Single(l => l.Name == "outer").Collapsed);
    }

    [Fact]
    public void Preview_SkipsPixelsOfTheComposite()
    {
        using var file = PsdFile.Open(Fixture("ps-layers.psd"));
        var full = file.ReadComposite();
        var preview = file.ReadCompositePreview(8);
        Assert.Equal(new Size(8, 6), preview.Size); // 24×16을 3칸마다
        for (int y = 0; y < preview.Height; y++)
            for (int x = 0; x < preview.Width; x++)
                Assert.True(Color32.SameVisible(full.Get(x * 3, y * 3), preview.Get(x, y)));
        AssertSame(full, PsdImport.LoadFlat(Fixture("ps-layers.psd")));
        Assert.Equal(new Size(24, 16), PsdImport.ReadSize(Fixture("ps-layers.psd")));
        Assert.Equal(new Size(8, 6), PsdImport.LoadPreview(Fixture("ps-layers.psd"), 8)!.Size);
    }

    [Fact]
    public void MediaFormats_TreatPsdAsImageButNotAsExportedChild()
    {
        Assert.Equal(MediaKind.Image, MediaFormats.KindOf("a.PSD"));
        Assert.Equal(MediaKind.Image, MediaFormats.KindOf("a.psb"));
        Assert.True(MediaFormats.IsPsd("x/y.Psd"));
        Assert.False(MediaFormats.IsRaster("a.psd"));
        Assert.False(MediaFormats.NeedsFfmpeg("a.psd"));
        Assert.Contains(".psd", MediaFormats.AllExtensions);
        // 프로젝트와 이름이 같은 PSD는 내보낸 결과가 아니라 원본이다: 프로젝트 묶음에 넣지 않는다
        var root = Path.Combine(Path.GetTempPath(), "psd-family");
        string project = Path.Combine(root, "hero.chickxel"), psd = Path.Combine(root, "hero.psd"), png = Path.Combine(root, "hero.png");
        var family = ProjectFamily.Group([project], [psd, png], _ => [], _ => true);
        Assert.Equal([png], family[project]);
    }

    // ───────────── 손으로 만든 파일 ─────────────

    /// <summary>레이어 기록 하나(시험용 PSD 만들기).</summary>
    private sealed class L(string name, Rectangle rect)
    {
        public string Name = name;
        public Rectangle Rect = rect;
        public List<(int Id, byte[] Data)> Channels = [];
        public string Blend = "norm";
        public byte Opacity = 255, Clipping, Flags;
        public byte[] Mask = [];
        public List<(string Key, byte[] Data)> Blocks = [];

        public L With(Action<L> change)
        {
            change(this);
            return this;
        }
    }

    private sealed class Big(bool psb)
    {
        public readonly MemoryStream Stream = new();

        public Big U8(int v)
        {
            Stream.WriteByte((byte)v);
            return this;
        }

        public Big U16(int v) => U8(v >> 8).U8(v);
        public Big U32(long v) => U16((int)(v >> 16) & 0xFFFF).U16((int)v & 0xFFFF);
        public Big Len(long v) => psb ? U32(v >> 32).U32(v & 0xFFFFFFFF) : U32(v);
        public Big Text(string s) => Bytes(Encoding.Latin1.GetBytes(s));

        public Big Bytes(ReadOnlySpan<byte> b)
        {
            Stream.Write(b);
            return this;
        }

        public byte[] ToArray() => Stream.ToArray();
    }

    /// <summary>레이어 정보(레이어 수 · 기록들 · 채널 데이터). <paramref name="count"/>를 주면 적는 레이어 수를 바꾼다.</summary>
    private static byte[] LayerInfo(IReadOnlyList<L> layers, bool psb = false, int? count = null)
    {
        var b = new Big(psb);
        b.U16(count ?? layers.Count);
        foreach (var l in layers)
        {
            b.U32(l.Rect.Top).U32(l.Rect.Left).U32(l.Rect.Bottom).U32(l.Rect.Right).U16(l.Channels.Count);
            foreach (var (id, data) in l.Channels) b.U16(id).Len(data.Length);
            b.Text("8BIM").Text(l.Blend).U8(l.Opacity).U8(l.Clipping).U8(l.Flags).U8(0);
            var extra = new Big(psb);
            extra.U32(l.Mask.Length).Bytes(l.Mask).U32(0);
            var name = Encoding.UTF8.GetBytes(l.Name);
            // 파스칼 이름은 그것만으로 4바이트 배수가 되게 채운다(앞의 마스크 데이터 길이와 무관).
            extra.U8(name.Length).Bytes(name).Bytes(new byte[(4 - ((name.Length + 1) & 3)) & 3]);
            foreach (var (key, data) in l.Blocks)
            {
                extra.Text("8BIM").Text(key).U32(data.Length).Bytes(data);
                if (data.Length % 2 != 0) extra.U8(0);
            }
            b.U32(extra.Stream.Length).Bytes(extra.ToArray());
        }
        foreach (var l in layers)
            foreach (var (_, data) in l.Channels) b.Bytes(data);
        if (b.Stream.Length % 2 != 0) b.U8(0);
        return b.ToArray();
    }

    /// <summary>
    /// PSD 파일. <paramref name="info"/> = 레이어 정보(<see cref="LayerInfo"/>, 없으면 레이어 없는 파일), <paramref name="blockKey"/>를 주면 레이어 정보를
    /// 그 키의 추가 정보 블록('Lr16' 등)에 넣는다. <paramref name="image"/> = 합성 그림(압축 방식 포함).
    /// </summary>
    private static byte[] Psd(int width, int height, int channels, int depth, int mode, byte[]? info = null, byte[]? image = null, bool psb = false,
        string? blockKey = null, byte[]? colorData = null, byte[]? resources = null)
    {
        var b = new Big(psb);
        b.Text("8BPS").U16(psb ? 2 : 1).Bytes(new byte[6]).U16(channels).U32(height).U32(width).U16(depth).U16(mode);
        b.U32(colorData?.Length ?? 0).Bytes(colorData ?? []);
        b.U32(resources?.Length ?? 0).Bytes(resources ?? []);
        if (info is null) b.Len(0);
        else
        {
            var section = new Big(psb);
            if (blockKey is null) section.Len(info.Length).Bytes(info).U32(0);
            else section.Len(0).U32(0).Text("8BIM").Text(blockKey).Len(info.Length).Bytes(info);
            b.Len(section.Stream.Length).Bytes(section.ToArray());
        }
        b.Bytes(image ?? []);
        return b.ToArray();
    }

    private static byte[] Resource(int id, byte[] data)
    {
        var b = new Big(false).Text("8BIM").U16(id).U16(0).U32(data.Length).Bytes(data);
        if (data.Length % 2 != 0) b.U8(0);
        return b.ToArray();
    }

    private static byte[] Raw(params byte[] samples) => [0, 0, .. samples];

    /// <summary>PackBits: 같은 바이트가 이어지면 반복, 아니면 그대로.</summary>
    private static byte[] Pack(ReadOnlySpan<byte> row)
    {
        var o = new List<byte>();
        for (int i = 0; i < row.Length;)
        {
            int run = 1;
            while (i + run < row.Length && run < 128 && row[i + run] == row[i]) run++;
            if (run > 1)
            {
                o.Add((byte)(257 - run));
                o.Add(row[i]);
                i += run;
                continue;
            }
            int start = i;
            while (i < row.Length && i - start < 128 && (i + 1 >= row.Length || row[i + 1] != row[i])) i++;
            o.Add((byte)(i - start - 1));
            o.AddRange(row[start..i]);
        }
        return [.. o];
    }

    private static byte[] RleRows(byte[] samples, int rowBytes, bool psb, bool header)
    {
        var table = new Big(false);
        var data = new Big(false);
        for (int y = 0; y * rowBytes < samples.Length; y++)
        {
            var packed = Pack(samples.AsSpan(y * rowBytes, rowBytes));
            if (psb) table.U32(packed.Length);
            else table.U16(packed.Length);
            data.Bytes(packed);
        }
        return [.. header ? new byte[] { 0, 1 } : [], .. table.ToArray(), .. data.ToArray()];
    }

    private static byte[] Rle(byte[] samples, int rowBytes, bool psb = false) => RleRows(samples, rowBytes, psb, header: true);

    private static byte[] Deflate(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new ZLibStream(ms, CompressionLevel.SmallestSize, leaveOpen: true)) z.Write(data);
        return ms.ToArray();
    }

    /// <summary>ZIP(예측 포함): 8비트는 바이트 차분, 16비트는 큰 끝 값 차분, 32비트는 자릿수별로 모은 뒤 바이트 차분.</summary>
    private static byte[] Zip(byte[] samples, int rowBytes, int depth = 8, bool predict = false)
    {
        var data = (byte[])samples.Clone();
        if (predict)
            for (int at = 0; at < data.Length; at += rowBytes)
            {
                var row = data.AsSpan(at, rowBytes);
                if (depth == 16)
                {
                    for (int i = rowBytes - 2; i >= 2; i -= 2)
                    {
                        int v = (row[i] << 8 | row[i + 1]) - (row[i - 2] << 8 | row[i - 1]);
                        row[i] = (byte)(v >> 8);
                        row[i + 1] = (byte)v;
                    }
                    continue;
                }
                if (depth == 32)
                {
                    var copy = row.ToArray();
                    int width = rowBytes / 4;
                    for (int x = 0; x < width; x++)
                        for (int k = 0; k < 4; k++) row[k * width + x] = copy[4 * x + k];
                }
                for (int i = rowBytes - 1; i >= 1; i--) row[i] -= row[i - 1];
            }
        return [0, (byte)(predict ? 3 : 2), .. Deflate(data)];
    }

    /// <summary>그림의 채널 한 장(줄 순서 8비트): 0 = R, 1 = G, 2 = B, -1 = A.</summary>
    private static byte[] Plane(PixelImage image, int channel)
        => [.. image.Pixels.Select(c => channel switch { 0 => c.R, 1 => c.G, 2 => c.B, _ => c.A })];

    private static L RgbaLayer(string name, Point at, PixelImage image, Func<byte[], byte[]>? encode = null)
    {
        encode ??= s => Raw(s);
        var layer = new L(name, new Rectangle(at, image.Size));
        foreach (int id in (int[])[-1, 0, 1, 2]) layer.Channels.Add((id, encode(Plane(image, id))));
        return layer;
    }

    private static byte[] Section(int type, string? blend = null)
    {
        var b = new Big(false).U32(type);
        if (blend is not null) b.Text("8BIM").Text(blend);
        return b.ToArray();
    }

    private static L Folder(string name, bool closed = false, string? blend = null, string key = "lsct")
        => new L(name, Rectangle.Empty) { Blend = "pass" }.With(l => l.Blocks.Add((key, Section(closed ? 2 : 1, blend))));

    private static L GroupEnd() => new L("</Layer group>", Rectangle.Empty).With(l => l.Blocks.Add(("lsct", Section(3))));

    private static PsdImportResult Import(byte[] bytes, string? name = null)
    {
        using var file = PsdFile.Open(new MemoryStream(bytes));
        return PsdImport.Import(file, name);
    }

    private static InvalidDataException Rejects(byte[] bytes) => Assert.Throws<InvalidDataException>(() => Import(bytes));

    private static PixelImage Sprite(int w, int h, int seed, bool opaque = false)
    {
        var image = TestUtil.RandomImage(w, h, seed, opaque);
        // 완전 투명 픽셀도 섞는다
        if (!opaque)
            for (int i = 0; i < image.Pixels.Length; i += 5) image.Pixels[i] = default;
        return image;
    }

    [Fact]
    public void Composite_Raw_RgbWithoutLayers()
    {
        // 2×1: 빨강, 초록(줄 순서로 R·G·B 채널이 차례로)
        var result = Import(Psd(2, 1, 3, 8, 3, image: Raw(255, 0, 0, 255, 0, 0)), "pic");
        Assert.True(result.FromComposite);
        Assert.Empty(result.Warnings);
        Assert.Equal("pic", result.Project.Layers[0].Name);
        Assert.Equal([new Color32(255, 0, 0), new Color32(0, 255, 0)], result.Project.GetCel(0, 0)!.Pixels);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void LayerChannels_AllCompressionsDecodeTheSamePixels(int compression)
    {
        var image = Sprite(9, 7, 3);
        Func<byte[], byte[]> encode = compression switch
        {
            0 => s => Raw(s),
            1 => s => Rle(s, 9),
            2 => s => Zip(s, 9),
            _ => s => Zip(s, 9, predict: true),
        };
        var result = Import(Psd(12, 10, 4, 8, 3, LayerInfo([RgbaLayer("a", new Point(2, 1), image, encode)], count: -1)));
        var cel = result.Project.GetCel(0, 0)!;
        AssertSame(image, cel.Crop(new Rectangle(2, 1, 9, 7)));
        Assert.True(cel.Get(0, 0).IsTransparent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Composite_RleAndZip_WithWhiteMatteRemoved(bool psb)
    {
        // 투명도가 있는 문서(레이어 수 음수)의 합성 그림: 흰 바탕에 섞인 색 + 알파 채널
        var straight = new PixelImage(3, 2, [new(200, 40, 40), new(0, 0, 0, 0), new(10, 20, 30, 128), new(255, 255, 255), new(0, 0, 0), new(90, 60, 30, 64)]);
        var matted = new PixelImage(3, 2, [.. straight.Pixels.Select(c =>
        {
            byte Mix(byte v) => (byte)Math.Round((v * c.A + 255 * (255 - c.A)) / 255.0);
            return new Color32(Mix(c.R), Mix(c.G), Mix(c.B), c.A);
        })]);
        byte[] planes = [.. Plane(matted, 0), .. Plane(matted, 1), .. Plane(matted, 2), .. Plane(matted, -1)];
        var info = LayerInfo([RgbaLayer("a", Point.Empty, straight)], psb, count: -1);
        foreach (var image in (byte[][])[Raw(planes), [0, 1, .. RleRows(planes, 3, psb, header: false)], Zip(planes, 3), Zip(planes, 3, predict: true)])
        {
            using var file = PsdFile.Open(new MemoryStream(Psd(3, 2, 4, 8, 3, info, image, psb)));
            Assert.True(file.HasTransparency);
            Assert.Equal(psb, file.IsLargeDocument);
            AssertSame(straight, file.ReadComposite(), tolerance: 2);
            // 레이어 그림은 원래 값 그대로
            AssertSame(straight, PsdImport.Import(file).Project.Flatten(0));
        }
    }

    [Fact]
    public void Composite_StraightAlpha_IsLeftAlone()
    {
        // 색을 흰 바탕에 섞지 않고 적은 파일(완전 투명한 검정이 있음)은 되돌리지 않는다.
        var straight = new PixelImage(2, 1, [new(0, 0, 0, 0), new(10, 20, 30, 128)]);
        byte[] planes = [.. Plane(straight, 0), .. Plane(straight, 1), .. Plane(straight, 2), .. Plane(straight, -1)];
        using var file = PsdFile.Open(new MemoryStream(Psd(2, 1, 4, 8, 3, LayerInfo([RgbaLayer("a", Point.Empty, straight)], count: -1), Raw(planes))));
        Assert.Equal(straight.Pixels, file.ReadComposite().Pixels);
    }

    [Fact]
    public void FakeComposite_IsNotUsed()
    {
        // 버전 정보 리소스(1057)의 hasRealMergedData = 0: "호환성 최대화"를 끈 파일 — 합성 그림 자리는 믿지 않는다.
        var image = Sprite(4, 4, 5, opaque: true);
        var white = Raw(Enumerable.Repeat((byte)255, 48).ToArray());
        var version = Resource(1057, [0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1]);
        var bytes = Psd(4, 4, 3, 8, 3, LayerInfo([RgbaLayer("art", Point.Empty, image)]), white, resources: version);
        using (var file = PsdFile.Open(new MemoryStream(bytes)))
        {
            Assert.False(file.HasRealComposite);
            AssertSame(image, PsdImport.Import(file).Project.Flatten(0));
        }
        var path = Path.Combine(Path.GetTempPath(), $"psd-fake-{Guid.NewGuid():N}.psd");
        try
        {
            File.WriteAllBytes(path, bytes);
            // 썸네일·한 장 그림도 레이어를 합쳐 만든다
            AssertSame(image, PsdImport.LoadFlat(path));
            AssertSame(image, PsdImport.LoadPreview(path, 64)!);
            // 레이어 영역의 합이 썸네일 한도(4096 × 4096 픽셀)를 넘는 문서는 그림을 풀지 않고 썸네일 없이 둔다(여기서는 채널 데이터가 아예 없다)
            var wide = Enumerable.Range(0, 5).Select(i => new L("w" + i, new Rectangle(0, 0, 2048, 2048)).With(l => l.Channels.Add((0, Raw())))).ToArray();
            File.WriteAllBytes(path, Psd(2048, 2048, 3, 8, 3, LayerInfo(wide), white, resources: version));
            Assert.Null(PsdImport.LoadPreview(path, 64));
            // 옮길 레이어가 하나도 없고(조정 레이어뿐) 합성 그림도 가짜면 읽을 그림이 없다
            var adjustment = new L("levels", Rectangle.Empty).With(l => l.Blocks.Add(("levl", new byte[4])));
            Assert.Equal(CoreStrings.Psd_NoImage, Rejects(Psd(4, 4, 3, 8, 3, LayerInfo([adjustment]), white, resources: version)).Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SixteenBit_LayersInLr16Block_RoundToEightBits()
    {
        // 16비트 값(큰 끝): 0x0000 → 0, 0x7FFF → 127, 0x8080 → 128, 0xFFFF → 255
        byte[] samples = [0x00, 0x00, 0x7F, 0xFF, 0x80, 0x80, 0xFF, 0xFF];
        byte[] opaque = [0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF];
        foreach (bool predict in (bool[])[false, true])
        {
            var layer = new L("deep", new Rectangle(0, 0, 4, 1));
            layer.Channels.Add((-1, Zip(opaque, 8, 16, predict)));
            foreach (int id in (int[])[0, 1, 2]) layer.Channels.Add((id, Zip(samples, 8, 16, predict)));
            var result = Import(Psd(4, 1, 3, 16, 3, LayerInfo([layer]), blockKey: "Lr16"));
            Assert.Equal([new Color32(0, 0, 0), new Color32(127, 127, 127), new Color32(128, 128, 128), new Color32(255, 255, 255)], result.Project.GetCel(0, 0)!.Pixels);
            Assert.Equal([CoreStrings.FormatPsd_WarnDepth(depth: 16)], result.Warnings);
        }
    }

    [Fact]
    public void ThirtyTwoBit_FloatsClampAndGetTheSrgbCurve()
    {
        // 선형 0, 0.2140(= sRGB 128), 1, 그리고 범위를 넘는 값·NaN
        float[] values = [0f, 0.21404114f, 1f, 4f, -1f, float.NaN];
        var samples = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleBigEndian(samples.AsSpan(4 * i), values[i]);
        var alpha = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleBigEndian(alpha.AsSpan(4 * i), i == 1 ? 0.5f : 1f);
        foreach (bool predict in (bool[])[false, true])
        {
            var layer = new L("hdr", new Rectangle(0, 0, 6, 1));
            layer.Channels.Add((-1, Zip(alpha, 24, 32, predict)));
            foreach (int id in (int[])[0, 1, 2]) layer.Channels.Add((id, Zip(samples, 24, 32, predict)));
            var cel = Import(Psd(6, 1, 3, 32, 3, LayerInfo([layer]), blockKey: "Lr32")).Project.GetCel(0, 0)!;
            // 알파는 곡선 없이 0.5 → 128
            Assert.Equal([new Color32(0, 0, 0), new Color32(128, 128, 128, 128), new Color32(255, 255, 255), new Color32(255, 255, 255), new Color32(0, 0, 0), new Color32(0, 0, 0)], cel.Pixels);
        }
    }

    [Fact]
    public void ColorModes_GrayIndexedCmykLabDuotoneBitmap()
    {
        // 회색 + 투명도
        var gray = new L("g", new Rectangle(0, 0, 2, 1));
        gray.Channels.Add((0, Raw(10, 200)));
        gray.Channels.Add((-1, Raw(255, 0)));
        Assert.Equal([new Color32(10, 10, 10), new Color32(200, 200, 200, 0)], Import(Psd(2, 1, 2, 8, 1, LayerInfo([gray]))).Project.GetCel(0, 0)!.Pixels);

        // 인덱스: 팔레트(빨강 256 · 초록 256 · 파랑 256) + 투명 인덱스(리소스 1047)
        var palette = new byte[768];
        (palette[1], palette[257], palette[513]) = (10, 20, 30);
        (palette[2], palette[258], palette[514]) = (200, 100, 50);
        var indexed = Import(Psd(3, 1, 1, 8, 2, image: Raw(1, 2, 7), colorData: palette, resources: Resource(1047, [0, 7])));
        Assert.Equal([new Color32(10, 20, 30), new Color32(200, 100, 50), default], indexed.Project.GetCel(0, 0)!.Pixels);

        // CMYK(뒤집힌 값: 255 = 잉크 없음): 색 × 검정 / 255
        var cmyk = Import(Psd(2, 1, 4, 8, 4, image: Raw(255, 0, 255, 255, 255, 255, 255, 128)));
        Assert.Equal([new Color32(255, 255, 255), new Color32(0, 128, 128)], cmyk.Project.GetCel(0, 0)!.Pixels);
        Assert.Equal([CoreStrings.FormatPsd_WarnColorMode(mode: "CMYK")], cmyk.Warnings);

        // Lab: L 100 = 흰색, L 0 = 검정, 중간 회색(L 약 53.6 → sRGB 128)
        var lab = Import(Psd(3, 1, 3, 8, 9, image: Raw(255, 0, 137, 128, 128, 128, 128, 128, 128))).Project.GetCel(0, 0)!.Pixels;
        Assert.Equal([new Color32(255, 255, 255), new Color32(0, 0, 0)], lab[..2]);
        Assert.InRange(lab[2].R, 127, 130);
        Assert.InRange(lab[2].R - lab[2].G, -1, 1);
        Assert.InRange(lab[2].R - lab[2].B, -1, 1);

        // 듀오톤은 회색으로(색 모드 데이터는 건너뜀)
        var duotone = Import(Psd(2, 1, 1, 8, 8, image: Raw(0, 77), colorData: new byte[40]));
        Assert.Equal([new Color32(0, 0, 0), new Color32(77, 77, 77)], duotone.Project.GetCel(0, 0)!.Pixels);
        Assert.Equal([CoreStrings.FormatPsd_WarnColorMode(mode: "Duotone")], duotone.Warnings);

        // 비트맵: 1 = 검정, 줄마다 바이트 단위로 채움(가로 10 → 2바이트)
        var bitmap = Import(Psd(10, 1, 1, 1, 0, image: Raw(0b1000_0001, 0b0100_0000))).Project.GetCel(0, 0)!.Pixels;
        Assert.Equal("1000000101", string.Concat(bitmap.Select(c => c == Color32.Black ? '1' : c == Color32.White ? '0' : '?')));
    }

    [Fact]
    public void UnsupportedModesAndVersions_AreRejectedWithClearMessages()
    {
        Assert.Equal(CoreStrings.Psd_InvalidFile, Rejects([.. "GIF89a"u8, .. new byte[40]]).Message);
        Assert.Equal(CoreStrings.Psd_InvalidFile, Rejects([]).Message);
        Assert.Equal(CoreStrings.Psd_Truncated, Rejects([.. "8BPS"u8, 0, 1]).Message);
        var ok = Psd(2, 1, 3, 8, 3, image: Raw(new byte[6]));
        byte[] With(int at, params byte[] values)
        {
            var copy = (byte[])ok.Clone();
            values.CopyTo(copy, at);
            return copy;
        }
        Assert.Equal(CoreStrings.FormatPsd_UnsupportedVersion(version: 3), Rejects(With(4, 0, 3)).Message);
        Assert.Equal(CoreStrings.FormatPsd_UnsupportedColorMode(mode: "Multichannel"), Rejects(With(24, 0, 7)).Message);
        Assert.Equal(CoreStrings.FormatPsd_UnsupportedColorMode(mode: "5"), Rejects(With(24, 0, 5)).Message);
        Assert.Equal(CoreStrings.FormatPsd_UnsupportedDepth(depth: 4), Rejects(With(22, 0, 4)).Message);
        Assert.Equal(CoreStrings.FormatPsd_UnsupportedDepth(depth: 1), Rejects(With(22, 0, 1)).Message); // 1비트는 비트맵만
        Assert.Equal(CoreStrings.Psd_InvalidHeader, Rejects(With(12, 0, 0)).Message); // 채널 0개
        Assert.Equal(CoreStrings.Psd_InvalidHeader, Rejects(With(12, 0, 2)).Message); // RGB인데 채널 2개
        Assert.Equal(CoreStrings.Psd_InvalidHeader, Rejects(With(14, 0, 0, 0, 0)).Message); // 세로 0
        Assert.Equal(CoreStrings.FormatPsd_BadCompression(value: 9), Rejects(Psd(2, 1, 3, 8, 3, image: [0, 9, .. new byte[6]])).Message);
    }

    [Fact]
    public void OversizedDocument_IsRejectedBeforeAllocating()
    {
        // 30000×30000(PSD 한도)·300000×300000(PSB 한도): 그림 데이터 없이 머리만 — 크기 오류로 끝난다
        Assert.Equal(CoreStrings.FormatPsd_ImageTooLarge(width: 30000, height: 30000, max: PixelImage.MaxSize), Rejects(Psd(30000, 30000, 3, 8, 3)).Message);
        Assert.Equal(CoreStrings.FormatPsd_ImageTooLarge(width: 300000, height: 2, max: PixelImage.MaxSize), Rejects(Psd(300000, 2, 3, 8, 3, psb: true)).Message);
        // 한도 안의 큰 문서인데 그림 데이터가 없음: 합성 그림을 잡지 않고 끝난다
        Assert.Equal(CoreStrings.Psd_NoImage, Rejects(Psd(16384, 16384, 3, 8, 3)).Message);
        Assert.Equal(CoreStrings.Psd_Truncated, Rejects(Psd(16384, 16384, 3, 8, 3, image: Raw(1, 2, 3))).Message);
    }

    [Fact]
    public void TruncatedFile_AnyCutIsACleanError()
    {
        // 그룹·마스크·RLE·ZIP·유니코드 이름이 든 파일을 모든 길이로 잘라 본다: 합성 그림 앞을 자른 것은 모두 InvalidDataException(다른 예외 없음),
        // 합성 그림만 잘린 것은 레이어로 읽으니 그대로 열린다.
        // 레이어 넷 + 마스크 레이어 하나
        var bytes = Sample();
        Assert.Equal(5, Import(bytes).Project.Layers.Count);
        int composite = 2 + 8 * 6 * 4;
        for (int cut = 0; cut < bytes.Length - composite; cut++) Rejects(bytes[..cut]);
        for (int cut = bytes.Length - composite; cut < bytes.Length; cut++) Assert.Equal(5, Import(bytes[..cut]).Project.Layers.Count);
    }

    [Fact]
    public void CorruptedBytes_NeverEscapeAsOtherExceptions()
    {
        // 바이트 하나씩을 여러 값으로 바꿔 본다(길이·개수·사각형·압축 방식이 모두 한 번씩 틀어짐): 읽히거나 InvalidDataException
        var bytes = Sample();
        foreach (byte value in (byte[])[0x00, 0x01, 0x7F, 0x80, 0xFF])
            for (int at = 0; at < bytes.Length; at++)
            {
                if (bytes[at] == value) continue;
                var copy = (byte[])bytes.Clone();
                copy[at] = value;
                try { Import(copy); }
                catch (InvalidDataException) { }
            }
    }

    /// <summary>여러 기능이 든 작은 파일(8×6): 레이어 + 그룹(접힘, 자식 2개: RLE·ZIP, 마스크·유니코드 이름) + 합성 그림.</summary>
    private static byte[] Sample()
    {
        var mask = new Big(false).U32(1).U32(1).U32(3).U32(4).U8(0).U8(0).U16(0).ToArray();
        var masked = RgbaLayer("m", new Point(1, 1), Sprite(4, 3, 2), s => Rle(s, 4))
            .With(l => l.Mask = mask)
            .With(l => l.Channels.Add((-2, Raw(1, 2, 3, 4, 5, 6))))
            .With(l => l.Blocks.Add(("luni", [0, 0, 0, 2, 0xD5, 0x5C, 0xAE, 0x00])));
        L[] layers =
        [
            RgbaLayer("base", Point.Empty, Sprite(8, 6, 1, opaque: true)),
            GroupEnd(),
            masked,
            RgbaLayer("z", new Point(-2, 2), Sprite(5, 5, 3), s => Zip(s, 5, predict: true)).With(l => l.Opacity = 128),
            Folder("group", closed: true),
        ];
        return Psd(8, 6, 4, 8, 3, LayerInfo(layers, count: -5), Raw(new byte[8 * 6 * 4]));
    }

    [Fact]
    public void Sample_ReadsEverything()
    {
        var result = Import(Sample());
        var p = result.Project;
        Assert.Equal("group:P255 | >z:P128 | >한글 마스크:P255 | >한글:P255 | base:N255", Tree(p));
        Assert.True(p.Layers[4].Collapsed);
        Assert.Equal(new Rectangle(-2, 2, 5, 5), p.Layers[3].PartRect); // 문서 밖으로 나간 자식은 자기 영역 그대로
        AssertSame(Sprite(5, 5, 3), p.GetCel(3, 0)!);
        AssertSame(Sprite(4, 3, 2), p.GetCel(1, 0)!);
        var masked = result.Layers[1];
        Assert.Equal(new Rectangle(1, 1, 3, 2), masked.Source.Mask!.Rect);
        Assert.Equal(new Rectangle(1, 1, 3, 2), masked.MaskRect);
        Assert.Equal([1, 2, 3, 4, 5, 6], masked.MaskData);
        // 그룹 안 레이어의 마스크는 그 영역 크기의 자리 있는 마스크 레이어(알파 = 마스크 값)로 바로 위에 온다
        Assert.Same(p.Layers[2], masked.MaskLayer);
        Assert.Equal((true, new Rectangle(1, 1, 3, 2)), (p.Layers[2].IsMask, p.Layers[2].PartRect));
        Assert.Equal([1, 2, 3, 4, 5, 6], p.GetCel(2, 0)!.Pixels.Select(c => (int)c.A));
        Assert.Empty(result.Warnings);
        // 마스크 밖(값 0)의 그림은 보이지 않는다: (4, 1)·(4, 3)은 마스크 사각형 밖이라 바탕 그대로
        var flat = p.Flatten(0);
        var below = Sprite(8, 6, 1, opaque: true);
        Assert.Equal((below.Get(4, 1), below.Get(4, 3)), (flat.Get(4, 1), flat.Get(4, 3)));
    }

    [Fact]
    public void LayerCount_NegativeMeansTransparency_AndWrongCountsAreErrors()
    {
        var layer = RgbaLayer("a", Point.Empty, Sprite(2, 2, 1));
        using (var positive = PsdFile.Open(new MemoryStream(Psd(2, 2, 4, 8, 3, LayerInfo([layer])))))
        {
            Assert.False(positive.HasTransparency);
            Assert.Equal(1, positive.ExtraChannels);
        }
        using (var negative = PsdFile.Open(new MemoryStream(Psd(2, 2, 4, 8, 3, LayerInfo([layer], count: -1)))))
        {
            Assert.True(negative.HasTransparency);
            Assert.Single(negative.Layers);
            Assert.Equal(0, negative.ExtraChannels);
        }
        // 기록은 하나인데 수는 3: 채널 데이터를 기록으로 읽다가 끝난다
        Rejects(Psd(2, 2, 4, 8, 3, LayerInfo([layer], count: 3)));
        Rejects(Psd(2, 2, 4, 8, 3, LayerInfo([layer], count: -3)));
        // 한도를 넘는 수는 기록을 읽기 전에 거른다(-32768은 32768개)
        Assert.Equal(CoreStrings.FormatPsd_TooManyLayers(count: 20000, max: PsdFile.MaxLayers), Rejects(Psd(2, 2, 4, 8, 3, LayerInfo([layer], count: 20000))).Message);
        Assert.Equal(CoreStrings.FormatPsd_TooManyLayers(count: 32768, max: PsdFile.MaxLayers), Rejects(Psd(2, 2, 4, 8, 3, LayerInfo([layer], count: -32768))).Message);
        // 수가 0이면 레이어 없는 파일
        Assert.True(Import(Psd(2, 1, 3, 8, 3, LayerInfo([], count: 0), Raw(new byte[6]))).FromComposite);
    }

    [Fact]
    public void ChannelLengthMismatch_IsAnError()
    {
        var image = Sprite(4, 4, 1);
        string message = CoreStrings.FormatPsd_ChannelLength(name: "a");
        // 그대로인데 데이터가 그림보다 짧음
        var shortRaw = RgbaLayer("a", Point.Empty, image).With(l => l.Channels[1] = (0, Raw(new byte[15])));
        Assert.Equal(message, Rejects(Psd(4, 4, 4, 8, 3, LayerInfo([shortRaw]))).Message);
        // 압축 방식 2바이트조차 없음
        var empty = RgbaLayer("a", Point.Empty, image).With(l => l.Channels[2] = (1, []));
        Assert.Equal(message, Rejects(Psd(4, 4, 4, 8, 3, LayerInfo([empty]))).Message);
        // RLE 줄 길이 표가 채널 길이를 넘음 / 줄 길이의 합이 채널 길이를 넘음
        var shortTable = RgbaLayer("a", Point.Empty, image).With(l => l.Channels[0] = (-1, [0, 1, 0, 2, 0, 2]));
        Assert.Equal(message, Rejects(Psd(4, 4, 4, 8, 3, LayerInfo([shortTable]))).Message);
        var longRows = RgbaLayer("a", Point.Empty, image).With(l => l.Channels[0] = (-1, [0, 1, 0, 2, 0, 2, 0, 2, 0, 9, 0xFD, 7, 0xFD, 7, 0xFD, 7, 0xFD, 7]));
        Assert.Equal(message, Rejects(Psd(4, 4, 4, 8, 3, LayerInfo([longRows]))).Message);
        // 기록에 적은 채널 길이가 구역을 넘음(선언만 크고 데이터가 없음)
        var bytes = Psd(4, 4, 4, 8, 3, LayerInfo([RgbaLayer("a", Point.Empty, image)]));
        int lengthAt = 26 + 4 + 4 + 4 + 4 + 2 + 16 + 2 + 2; // 머리 · 구역 길이들 · 레이어 수 · 사각형 · 채널 수 · 첫 채널 번호
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(lengthAt), 0x7FFFFFFF);
        Assert.Equal(message, Rejects(bytes).Message);
        // 넘치는 채널 번호·모르는 채널은 그림에 쓰지 않는다
        var extra = RgbaLayer("a", Point.Empty, image).With(l => l.Channels.Add((7, Raw(1, 2, 3))));
        AssertSame(image, Import(Psd(4, 4, 4, 8, 3, LayerInfo([extra]))).Project.GetCel(0, 0)!);
    }

    [Fact]
    public void RleRows_MustFillTheRowExactly()
    {
        var image = Sprite(4, 2, 1);
        byte[] Channel(params byte[] rows) => [0, 1, .. rows];
        L With(byte[] alpha) => RgbaLayer("a", Point.Empty, image).With(l => l.Channels[0] = (-1, alpha));
        // 줄이 모자람(3바이트만 냄) · 넘침(5바이트) · 그대로 복사가 데이터 끝을 넘음
        Assert.Equal(CoreStrings.Psd_BadRle, Rejects(Psd(4, 2, 4, 8, 3, LayerInfo([With(Channel(0, 2, 0, 2, 0xFE, 9, 0xFD, 9))]))).Message);
        Assert.Equal(CoreStrings.Psd_BadRle, Rejects(Psd(4, 2, 4, 8, 3, LayerInfo([With(Channel(0, 2, 0, 2, 0xFC, 9, 0xFD, 9))]))).Message);
        Assert.Equal(CoreStrings.Psd_BadRle, Rejects(Psd(4, 2, 4, 8, 3, LayerInfo([With(Channel(0, 2, 0, 2, 0x03, 9, 0xFD, 9))]))).Message);
        // 아무것도 안 하는 바이트(-128)와 줄 끝 채움 바이트는 무시한다
        var padded = Import(Psd(4, 2, 4, 8, 3, LayerInfo([With(Channel(0, 3, 0, 3, 0x80, 0xFD, 255, 0xFD, 255, 0))])));
        Assert.All(padded.Project.GetCel(0, 0)!.Pixels, c => Assert.Equal(255, c.A));
    }

    [Fact]
    public void CompressionBombs_DoNotAllocateTheDeclaredSize()
    {
        // 12×12 문서에 300000×300000 레이어를 선언한 작은 파일들 — 남기는 범위는 캔버스 둘레뿐이고, 데이터가 그 크기를 낼 수 없으면 그림을 잡기 전에 끝난다.
        var huge = new Rectangle(0, 0, 300000, 300000);
        // RLE: 줄 길이 표(300000줄 × 2바이트)는 있지만 줄마다 2바이트 — PackBits 2바이트는 128바이트까지만 낸다
        byte[] table = [0, 1, .. Enumerable.Repeat(new byte[] { 0, 2 }, 300000).SelectMany(x => x)];
        var rle = new L("bomb", huge).With(l => l.Channels.Add((0, table)));
        Assert.Equal(CoreStrings.Psd_BadRle, Rejects(Psd(12, 12, 3, 8, 3, LayerInfo([rle]))).Message);
        // ZIP: 0으로 찬 1MB를 줄인 1KB 남짓 — 9만 MB를 낼 수 없다
        var zip = new L("bomb", huge).With(l => l.Channels.Add((0, [0, 2, .. Deflate(new byte[1 << 20])])));
        Assert.Equal(CoreStrings.Psd_BadZip, Rejects(Psd(12, 12, 3, 8, 3, LayerInfo([zip]))).Message);
        // 그대로: 길이가 맞지 않음
        var raw = new L("bomb", huge).With(l => l.Channels.Add((0, Raw(new byte[64]))));
        Assert.Equal(CoreStrings.FormatPsd_ChannelLength(name: "bomb"), Rejects(Psd(12, 12, 3, 8, 3, LayerInfo([raw]))).Message);
        // 작은 그림에 큰 ZIP 데이터를 붙인 것은 필요한 만큼만 푼다(4×4 = 16바이트)
        var image = Sprite(4, 4, 1, opaque: true);
        var fat = RgbaLayer("fat", Point.Empty, image).With(l => l.Channels[1] = (0, [0, 2, .. Deflate([.. Plane(image, 0), .. new byte[8 << 20]])]));
        AssertSame(image, Import(Psd(4, 4, 4, 8, 3, LayerInfo([fat]))).Project.GetCel(0, 0)!);
        // ZIP 데이터가 모자라거나 깨짐
        var cut = RgbaLayer("cut", Point.Empty, image).With(l => l.Channels[1] = (0, [0, 2, .. Deflate(new byte[7])]));
        Assert.Equal(CoreStrings.Psd_BadZip, Rejects(Psd(4, 4, 4, 8, 3, LayerInfo([cut]))).Message);
        var junk = RgbaLayer("junk", Point.Empty, image).With(l => l.Channels[1] = (0, [0, 3, 1, 2, 3, 4, 5, 6, 7, 8]));
        Assert.Equal(CoreStrings.Psd_BadZip, Rejects(Psd(4, 4, 4, 8, 3, LayerInfo([junk]))).Message);
    }

    [Fact]
    public void PixelBudget_BigDocumentsUseTightLayersOrFail()
    {
        // 8192×8192 캔버스에 작은 레이어 5장: 일반 레이어(캔버스 크기)로 두면 5 × 6700만 픽셀 > 한도 → 모두 자리 있는 레이어로(그림은 자기 영역만)
        var image = Sprite(2, 2, 1, opaque: true);
        var layers = Enumerable.Range(0, 5).Select(i => RgbaLayer("s" + i, new Point(100 * i, 50), image)).ToArray();
        var result = Import(Psd(8192, 8192, 4, 8, 3, LayerInfo(layers)));
        Assert.All(result.Project.Layers, l => Assert.Equal((LayerKind.Part, new Size(2, 2)), (l.Kind, l.PartSize)));
        Assert.Equal(new Point(300, 50), result.Project.Layers[3].PartOffset);
        Assert.Equal([CoreStrings.FormatPsd_WarnExtraChannels(count: 1), CoreStrings.Psd_WarnTight], result.Warnings);
        // 4장이면 한도 안이라 일반 레이어(큰 셀을 실제로 잡으므로 여기서는 계획만 본다 — 3장 이하는 다른 시험들이 봄)

        // 자기 영역만으로도 한도를 넘으면 그림을 잡기 전에 오류: 16384×16384 레이어 2장(RLE 표만 있는 작은 파일)
        byte[] rows = [0, 1, .. Enumerable.Repeat(new byte[] { 1, 2 }, 16384).SelectMany(x => x)];
        var big = Enumerable.Range(0, 2).Select(i => new L("big" + i, new Rectangle(-4096, -4096, 16384, 16384)).With(l => l.Channels.Add((0, rows)))).ToArray();
        long total = 2L * 16384 * 16384;
        Assert.Equal(CoreStrings.FormatPsd_TooManyPixels(pixels: total, max: PsdImport.MaxPixels), Rejects(Psd(8192, 8192, 3, 8, 3, LayerInfo(big))).Message);
    }

    [Fact]
    public void LayerFarOutsideTheCanvas_IsCroppedToTheKeptArea()
    {
        // 캔버스(4×4) 둘레 4096픽셀까지만 남긴다: 왼쪽으로 5000 나간 6000×1 레이어는 4096 + 1000만 남는다
        var row = new byte[6000];
        for (int i = 0; i < row.Length; i++) row[i] = (byte)(i % 251);
        var wide = new L("wide", new Rectangle(-5000, 1, 6000, 1));
        foreach (int id in (int[])[0, 1, 2]) wide.Channels.Add((id, Rle(row, 6000)));
        var gone = RgbaLayer("gone", new Point(9000, 9000), Sprite(2, 2, 1));
        var result = Import(Psd(4, 4, 3, 8, 3, LayerInfo([wide, gone])));
        var p = result.Project;
        Assert.Equal(new Rectangle(-4096, -4096, 8196, 8196), p.OverflowBounds);
        var (full, origin) = p.GetFullCel(0, 0);
        Assert.Equal(new Point(-4096, 0), origin);
        byte At(int x) => (byte)((x + 5000) % 251);
        Assert.Equal(new Color32(At(-4096), At(-4096), At(-4096)), full.Get(0, 1));
        Assert.Equal(new Color32(At(3), At(3), At(3)), p.GetCel(0, 0)!.Get(3, 1));
        // 남기는 범위 밖에만 있는 레이어는 빈 레이어로 남는다
        Assert.True(p.IsCelEmpty(1, 0));
        Assert.Equal([CoreStrings.FormatPsd_WarnCropped(count: 2)], result.Warnings);
    }

    [Fact]
    public void Names_PascalUnicodeLimitsAndDuplicates()
    {
        var image = Sprite(1, 1, 1, opaque: true);
        byte[] Luni(string s, int? units = null) => [.. new Big(false).U32(units ?? s.Length).ToArray(), .. Encoding.BigEndianUnicode.GetBytes(s)];
        L[] layers =
        [
            RgbaLayer("pascal", Point.Empty, image),
            RgbaLayer("pascal", Point.Empty, image), // 같은 이름 → 번호
            RgbaLayer("", Point.Empty, image), // 빈 이름 → 새 레이어 이름
            RgbaLayer("p", Point.Empty, image).With(l => l.Blocks.Add(("luni", Luni("유니코드 \u0001이름\0")))), // 제어 문자 빼기
            RgbaLayer("fallback", Point.Empty, image).With(l => l.Blocks.Add(("luni", Luni("x", units: 5000)))), // 글자 수가 블록을 넘음 → 파스칼 이름
            RgbaLayer("long", Point.Empty, image).With(l => l.Blocks.Add(("luni", Luni(new string('가', 1000))))), // 255자까지
            RgbaLayer(new string('n', 255), Point.Empty, image),
        ];
        var names = Import(Psd(1, 1, 4, 8, 3, LayerInfo(layers))).Project.Layers.Select(l => l.Name).ToArray();
        Assert.Equal("pascal", names[0]);
        Assert.Equal("pascal 2", names[1]);
        Assert.False(string.IsNullOrWhiteSpace(names[2]));
        Assert.Equal("유니코드 이름", names[3]);
        Assert.Equal("fallback", names[4]);
        Assert.Equal(new string('가', 255), names[5]);
        Assert.Equal(new string('n', 255), names[6]);

        // 이름 길이 바이트가 남은 추가 데이터보다 김
        var bytes = Psd(1, 1, 4, 8, 3, LayerInfo([RgbaLayer("abc", Point.Empty, image)]));
        int nameAt = bytes.AsSpan().IndexOf("\u0003abc"u8);
        bytes[nameAt] = 200;
        Assert.Equal(CoreStrings.Psd_Truncated, Rejects(bytes).Message);
        // UTF-8이 아닌 파스칼 이름은 Latin-1로
        bytes[nameAt] = 3;
        bytes[nameAt + 1] = 0xE9;
        Assert.Equal("\u00E9bc", Import(bytes).Project.Layers[0].Name);
    }

    [Fact]
    public void Groups_UnbalancedMarkersAndDeepNesting()
    {
        var image = Sprite(1, 1, 1, opaque: true);
        L Leaf(string name) => RgbaLayer(name, Point.Empty, image);
        // 끝 표시 없는 그룹 기록 → 자식 없는 빈 레이어, 그룹 기록 없는 끝 표시 → 무시
        var loose = Import(Psd(1, 1, 4, 8, 3, LayerInfo([Leaf("a"), Folder("alone"), GroupEnd(), Leaf("b")]))).Project;
        Assert.Equal("b:N255 | alone:P255 | a:N255", Tree(loose));
        Assert.False(loose.HasChildren(loose.Layers[1]));

        // 12단계 중첩('lsdk' 포함)과 그룹의 숨김·불투명도
        var records = new List<L>();
        for (int i = 0; i < 12; i++) records.Add(GroupEnd());
        records.Add(Leaf("leaf"));
        for (int i = 11; i >= 0; i--) records.Add(Folder("g" + i, key: i > 5 ? "lsdk" : "lsct").With(l => (l.Opacity, l.Flags) = (i == 0 ? (byte)51 : (byte)255, (byte)(i == 3 ? 2 : 0))));
        var deep = Import(Psd(1, 1, 4, 8, 3, LayerInfo(records))).Project;
        var leaf = deep.Layers[0];
        Assert.Equal(12, deep.DepthOf(leaf));
        Assert.Equal(["g11", "g10", "g9", "g8", "g7", "g6", "g5", "g4", "g3", "g2", "g1", "g0"], deep.AncestorsOf(leaf).Select(l => l.Name));
        Assert.Equal(51, deep.Layers.Single(l => l.Name == "g0").Opacity);
        Assert.False(deep.Layers.Single(l => l.Name == "g3").Visible);
        Assert.False(deep.IsLayerVisible(leaf));
        // 그리는 차례 = 목록 순서(부모가 자손 바로 위)
        Assert.Equal(deep.Layers.Count - 1, deep.IndexOf(deep.Layers.Single(l => l.Name == "g0")));
    }

    [Fact]
    public void MaskData_ShortLongSeparateUserMaskVectorAndGroup()
    {
        var image = Sprite(2, 2, 1, opaque: true);
        byte[] Rect(int top, int left, int bottom, int right) => new Big(false).U32(top).U32(left).U32(bottom).U32(right).ToArray();
        // 20바이트: 사각형 · 기본색 255 · 플래그(비트 0 + 꺼짐) · 채움 2
        var simple = RgbaLayer("simple", Point.Empty, image)
            .With(l => l.Mask = [.. Rect(0, 0, 1, 2), 255, 0b011, 0, 0])
            .With(l => l.Channels.Add((-2, Raw(9, 8))));
        // 36바이트 + 매개변수: 앞쪽(채널 -2)은 벡터 마스크와 합쳐 그린 것, 사용자 마스크만은 뒤쪽 플래그 · 기본색 · 사각형과 채널 -3, 매개변수(두 농도)는 그 뒤
        var both = RgbaLayer("both", Point.Empty, image)
            .With(l => l.Mask = [.. Rect(0, 0, 2, 2), 0, 0b11000, 0b00100, 255, .. Rect(1, 0, 2, 1), 0b0101, 128, 153])
            .With(l => l.Channels.Add((-2, Raw(1, 2, 3, 4))))
            .With(l => l.Channels.Add((-3, Raw(77))))
            .With(l => l.Blocks.Add(("vmsk", new byte[8])));
        // 사각형이 뒤집힌 마스크 → 그림 없음
        var broken = RgbaLayer("broken", Point.Empty, image).With(l => l.Mask = [.. Rect(5, 5, 1, 1), 0, 0, 0, 0]);
        // 20바이트에 매개변수(농도 102): 채움 자리에 온다
        var dense = RgbaLayer("dense", Point.Empty, image)
            .With(l => l.Mask = [.. Rect(0, 0, 1, 1), 0, 0b10000, 0b0001, 102])
            .With(l => l.Channels.Add((-2, Raw(200))));
        // 벡터 마스크만: 그려 둔 그림이 채널 -2에
        var vector = RgbaLayer("vector", Point.Empty, image)
            .With(l => l.Mask = [.. Rect(0, 0, 1, 2), 0, 0b01000, 0, 0])
            .With(l => l.Channels.Add((-2, Raw(255, 0))))
            .With(l => l.Blocks.Add(("vmsk", new byte[8])));
        // 그룹의 마스크
        var group = Folder("g").With(l => l.Mask = [.. Rect(1, 1, 2, 2), 0, 0, 0, 0]).With(l => l.Channels.Add((-2, Raw(5))));
        using var file = PsdFile.Open(new MemoryStream(Psd(2, 2, 4, 8, 3, LayerInfo([simple, both, broken, dense, vector, GroupEnd(), RgbaLayer("in", Point.Empty, image), group]))));
        var result = PsdImport.Import(file);

        var first = result.Layers[0];
        Assert.Equal(new PsdMask(new Rectangle(0, 0, 2, 1), 255, Disabled: true, RelativeToLayer: true, Invert: false, FromVector: false, Density: 255),
            first.Source.Mask! with { Channel = null });
        Assert.Equal([9, 8], first.MaskData);
        Assert.Null(first.Source.UserMask);

        var second = result.Layers[1];
        Assert.Equal(new PsdMask(new Rectangle(0, 0, 2, 2), 0, Disabled: false, RelativeToLayer: false, Invert: false, FromVector: true, Density: 128) { VectorDensity = 153 },
            second.Source.Mask! with { Channel = null });
        Assert.Equal(new Rectangle(0, 0, 2, 2), second.MaskRect);
        Assert.Equal([1, 2, 3, 4], second.MaskData);
        Assert.Equal(new PsdMask(new Rectangle(0, 1, 1, 1), 255, Disabled: false, RelativeToLayer: false, Invert: true, FromVector: false, Density: 128) { VectorDensity = 153 },
            second.Source.UserMask! with { Channel = null });
        var separate = file.ReadMask(second.Source, second.Source.UserMask!, new Rectangle(0, 0, 2, 2))!.Value;
        Assert.Equal(new Rectangle(0, 1, 1, 1), separate.Rect);
        Assert.Equal([77], separate.Data);
        Assert.True(second.Source.HasVectorMask);

        Assert.False(result.Layers[2].Source.Mask!.HasData);
        Assert.Null(result.Layers[2].MaskData);
        Assert.Equal(102, result.Layers[3].Source.Mask!.Density);
        Assert.Equal([200], result.Layers[3].MaskData);
        Assert.True(result.Layers[4].Source.Mask!.FromVector);
        Assert.Equal([255, 0], result.Layers[4].MaskData);
        Assert.Null(result.Layers[5].MaskData);
        var folder = result.Layers[6];
        Assert.True(folder.Source.IsGroup);
        Assert.Equal(new Rectangle(1, 1, 1, 1), folder.MaskRect);
        Assert.Equal([5], folder.MaskData);
        // 마스크 레이어: 꺼 둔 마스크(simple)는 숨긴 레이어, 농도는 불투명도(합쳐 그린 both는 농도를 입히지 못해 255), 그림도 없고 기본색도 0인 마스크(broken)는
        // 다 가리므로 레이어를 숨긴다
        Assert.Equal("g 마스크:N255 | g:P255 | >in:P255 | vector 마스크:N255 | vector:N255 | dense 마스크:N102 | dense:N255 | broken:Nh255"
            + " | both 마스크:N255 | both:N255 | simple 마스크:Nh255 | simple:N255", Tree(result.Project));
        Assert.Equal([9, 8, 255, 255], result.Project.GetCel(1, 0)!.Pixels.Select(c => (int)c.A));
        Assert.Null(result.Layers[2].MaskLayer);
        Assert.Equal(
        [
            CoreStrings.FormatPsd_WarnVectorAsPixels(count: 2),
            CoreStrings.FormatPsd_WarnMaskDensity(count: 1),
            CoreStrings.FormatPsd_WarnMaskHidesAll(count: 1),
            CoreStrings.FormatPsd_WarnExtraChannels(count: 1),
        ], result.Warnings);
    }

    // ───────────── 블렌드 모드·클리핑·마스크를 문서에 잇기 ─────────────

    private static PixelImage Solid(int w, int h, Color32 color)
    {
        var image = new PixelImage(w, h);
        image.Clear(color);
        return image;
    }

    /// <summary>
    /// 레이어 기록에 마스크(사각형 · 기본색 · 플래그 + 채널 -2의 값)를 단다. 플래그: 2 = 꺼 둠, 4 = 반전. <paramref name="density"/>를 주면 농도 매개변수도 적는다.
    /// </summary>
    private static L Masked(L layer, Rectangle rect, byte fallback, int flags, byte[] values, byte? density = null)
    {
        var record = new Big(false).U32(rect.Top).U32(rect.Left).U32(rect.Bottom).U32(rect.Right).U8(fallback);
        layer.Mask = (density is { } d ? record.U8(flags | 0b10000).U8(1).U8(d) : record.U8(flags).U16(0)).ToArray();
        if (values.Length > 0) layer.Channels.Add((-2, Raw(values)));
        return layer;
    }

    [Fact]
    public void BlendModes_MapToTheDocumentModes_AndMissingOnesUseTheClosestAndAreNamed()
    {
        (string Key, string Mode)[] modes =
        [
            ("norm", "Normal"), ("dark", "Darken"), ("mul ", "Multiply"), ("idiv", "ColorBurn"), ("lite", "Lighten"), ("scrn", "Screen"), ("div ", "ColorDodge"),
            ("lddg", "Addition"), ("over", "Overlay"), ("sLit", "SoftLight"), ("hLit", "HardLight"), ("diff", "Difference"), ("smud", "Exclusion"),
            ("fsub", "Subtract"), ("fdiv", "Divide"), ("hue ", "Hue"), ("sat ", "Saturation"), ("colr", "Color"), ("lum ", "Luminosity"),
            // Chickxel에 없는 모드와 모르는 키 → 가장 가까운 모드
            ("diss", "Normal"), ("lbrn", "Multiply"), ("dkCl", "Darken"), ("lgCl", "Lighten"), ("vLit", "HardLight"), ("lLit", "HardLight"), ("pLit", "HardLight"),
            ("hMix", "HardLight"), ("????", "Normal"),
        ];
        var image = Sprite(2, 2, 1, opaque: true);
        L[] layers = [.. modes.Select((m, i) => RgbaLayer("L" + i, Point.Empty, image).With(l => l.Blend = m.Key)), GroupEnd(), RgbaLayer("child", Point.Empty, image), Folder("pass")];
        var result = Import(Psd(2, 2, 4, 8, 3, LayerInfo(layers, count: -layers.Length)));
        Assert.Equal(modes.Select(m => m.Mode), result.Project.Layers.Take(modes.Length).Select(l => l.BlendMode.ToString()));
        // 그룹의 통과는 보통이다(문서의 부모 레이어는 보통 모드면 자식을 따로 모으지 않는다)
        Assert.Equal(LayerBlendMode.Normal, result.Project.Layers[^1].BlendMode);
        Assert.Equal(
        [
            CoreStrings.FormatPsd_WarnBlendSubstituted(count: 9, layers: "L19 (Dissolve → Normal), L20 (Linear Burn → Multiply), L21 (Darker Color → Darken), "
                + "L22 (Lighter Color → Lighten), L23 (Vivid Light → Hard Light), L24 (Linear Light → Hard Light), …"),
        ], result.Warnings);
        // 실제 파일: psd-tools가 쓴 18가지 모드가 차례대로 온다
        Assert.Equal(modes[1..19].Select(m => m.Mode), PsdImport.Import(Fixture("pt-blend.psd")).Project.Layers.Skip(1).Select(l => l.BlendMode.ToString()));
    }

    [Fact]
    public void GroupBlending_IsReportedWhenAGroupMixesDifferentlyThanInPhotoshop()
    {
        var image = Sprite(2, 2, 1, opaque: true);
        L Mul(string name) => RgbaLayer(name, Point.Empty, image).With(l => l.Blend = "mul ");
        L[] Group(L folder, params L[] children) => [GroupEnd(), .. children, folder];
        L[] layers =
        [
            RgbaLayer("base", Point.Empty, image),
            // 통과 그룹 + 불투명도 255: 양쪽 다 안의 블렌드가 그룹 밖 그림과 섞인다
            .. Group(Folder("pass"), Mul("a")),
            // 통과 그룹 + 불투명도 50%: Photoshop은 밖과 섞고, 문서는 따로 모아 얹는다
            .. Group(Folder("pass half").With(l => l.Opacity = 128), Mul("b")),
            // 보통 모드 그룹(Photoshop은 따로 모음) + 불투명도 255: 문서는 따로 모으지 않는다
            .. Group(Folder("normal", blend: "norm"), Mul("c")),
            // 보통 모드 그룹 + 불투명도 50%, 블렌드 모드 그룹: 양쪽 다 따로 모은다
            .. Group(Folder("normal half", blend: "norm").With(l => l.Opacity = 128), Mul("d")),
            .. Group(Folder("screen", blend: "scrn"), Mul("e")),
            // 보통 레이어만 든 그룹은 어느 쪽이든 같다
            .. Group(Folder("plain", blend: "norm"), RgbaLayer("f", Point.Empty, image)),
            // 통과 그룹을 지나 바깥의 보통 모드 그룹까지 닿는 블렌드
            .. Group(Folder("outer", blend: "norm"), Group(Folder("inner"), Mul("g"))),
        ];
        var result = Import(Psd(2, 2, 4, 8, 3, LayerInfo(layers, count: -layers.Length)));
        Assert.Equal(LayerBlendMode.Screen, result.Project.Layers.Single(l => l.Name == "screen").BlendMode);
        Assert.Equal([CoreStrings.FormatPsd_WarnGroupBlending(count: 3, layers: "pass half, normal, outer")], result.Warnings);
    }

    [Fact]
    public void Clipping_WithoutAnImportedBase_IsReleased()
    {
        var image = Sprite(2, 2, 1, opaque: true);
        L Adjustment(string name) => RgbaLayer(name, Point.Empty, image).With(l => l.Blocks.Add(("levl", new byte[6])));
        L Clipped(L layer) => layer.With(l => l.Clipping = 1);
        L[] layers =
        [
            // 맨 아래 레이어에는 바탕이 없다
            Clipped(RgbaLayer("bottom", Point.Empty, image)),
            // 바탕이 조정 레이어(가져오지 않음)면 그 위의 클리핑을 푼다 — 그대로 두면 더 아래의 엉뚱한 레이어에 걸린다
            Adjustment("levels"),
            Clipped(RgbaLayer("lost", Point.Empty, image)),
            // 클리핑한 조정 레이어는 건너뛰어도 바탕이 그대로다
            RgbaLayer("base", Point.Empty, image),
            Clipped(Adjustment("clipped levels")),
            Clipped(RgbaLayer("kept", Point.Empty, image)),
            // 그룹 안의 맨 아래 레이어도 바탕이 없고, 그룹 자신은 그룹 밖의 바탕에 클리핑된다
            GroupEnd(),
            Clipped(RgbaLayer("first", Point.Empty, image)),
            Clipped(Folder("group")),
        ];
        var result = Import(Psd(2, 2, 4, 8, 3, LayerInfo(layers, count: -layers.Length)));
        var p = result.Project;
        Assert.Equal("group:clip | kept:clip", Roles(p));
        var basis = p.Layers.Single(l => l.Name == "base");
        Assert.Same(basis, p.ClipBaseOf(p.Layers.Single(l => l.Name == "kept")));
        Assert.Same(basis, p.ClipBaseOf(p.Layers.Single(l => l.Name == "group")));
        Assert.Equal([CoreStrings.FormatPsd_WarnClipping(count: 3), CoreStrings.FormatPsd_WarnAdjustments(count: 2)], result.Warnings);
    }

    [Fact]
    public void Masks_DefaultColorInvertDisabledDensityAndOutsideTheDocument_ShowLikePhotoshop()
    {
        Color32 red = new(220, 40, 40), green = new(40, 180, 80), blue = new(40, 80, 220), yellow = new(240, 220, 60), white = Color32.White;
        Color32 pink = new(250, 0, 250), cyan = new(0, 200, 220);
        L[] layers =
        [
            // 그림 밖이 가려지는 마스크(기본색 0): 사각형 (1, 0) 1×2의 값 255 · 100
            Masked(RgbaLayer("reveal", new Point(0, 0), Solid(2, 2, red)), new Rectangle(1, 0, 1, 2), 0, 0, [255, 100]),
            // 그림 밖이 보이는 마스크(기본색 255): (2, 0) 한 칸만 가린다
            Masked(RgbaLayer("hide", new Point(2, 0), Solid(2, 2, green)), new Rectangle(2, 0, 1, 1), 255, 0, [0]),
            // 반전 플래그: 값도 기본색도 뒤집는다(255 → 0, 55 → 200, 밖 0 → 255)
            Masked(RgbaLayer("inverted", new Point(4, 0), Solid(2, 2, blue)), new Rectangle(4, 0, 2, 1), 0, 4, [255, 55]),
            // 꺼 둔 마스크: 가리지 않는다(숨긴 마스크 레이어로 남는다)
            Masked(RgbaLayer("off", new Point(6, 0), Solid(2, 2, yellow)), new Rectangle(6, 0, 1, 1), 0, 2, [255]),
            // 문서 밖으로 나간 레이어와 마스크 사각형 (-3, 1) 4×3: 문서 안의 (0, 2)만 128
            Masked(RgbaLayer("edge", new Point(-1, 2), Solid(3, 2, white)), new Rectangle(-3, 1, 4, 3), 0, 0, [255, 255, 255, 255, 255, 255, 255, 128, 255, 255, 255, 255]),
            // 그림도 없고 기본색도 0: 다 가린다 → 숨긴 레이어
            Masked(RgbaLayer("gone", new Point(4, 2), Solid(2, 2, pink)), Rectangle.Empty, 0, 0, []),
            // 값이 모두 0이고 농도 40%: 어디서나 60%만큼 보인다 → 불투명도에 곱한다
            Masked(RgbaLayer("dim", new Point(6, 2), Solid(2, 2, cyan)), new Rectangle(6, 2, 2, 2), 0, 0, [0, 0, 0, 0], density: 102),
        ];
        var result = Import(Psd(8, 4, 4, 8, 3, LayerInfo(layers, count: -layers.Length)));
        var p = result.Project;
        Assert.Equal("dim:N153 | gone:Nh255 | edge 마스크:N255 | edge:N255 | off 마스크:Nh255 | off:N255 | inverted 마스크:N255 | inverted:N255"
            + " | hide 마스크:N255 | hide:N255 | reveal 마스크:N255 | reveal:N255", Tree(p));
        Assert.Equal([CoreStrings.FormatPsd_WarnMaskHidesAll(count: 1)], result.Warnings);
        // 문서 밖으로 나간 마스크 그림은 캔버스 밖 그림으로 남는다
        Assert.Equal(new Point(-3, 1), p.GetCelOverflow(p.IndexOf(p.Layers.Single(l => l.Name == "edge 마스크")), 0)!.Value.Origin);
        var want = new PixelImage(8, 4);
        want[1, 0] = red;
        want[1, 1] = red.WithAlpha(100);
        want[3, 0] = want[2, 1] = want[3, 1] = green;
        want[5, 0] = blue.WithAlpha(200);
        want[4, 1] = want[5, 1] = blue;
        want[6, 0] = want[7, 0] = want[6, 1] = want[7, 1] = yellow;
        want[0, 2] = white.WithAlpha(128);
        want[0, 3] = white;
        want[6, 2] = want[7, 2] = want[6, 3] = want[7, 3] = cyan.WithAlpha(153);
        AssertSame(want, p.Flatten(0));
        AssertSame(want, SaveAndReload(p).Flatten(0));
    }

    [Fact]
    public void ClippingAndMasks_Together_FollowTheClippingGroup_AlsoWhenFlatteningWithoutAComposite()
    {
        Color32 red = new(220, 40, 40), blue = new(40, 80, 220), green = new(40, 180, 80), white = Color32.White;
        L[] layers =
        [
            // 바탕의 마스크는 클리핑한 레이어까지 가린다: 바탕은 x = 1(255) · 2(128)에서만 보인다
            Masked(RgbaLayer("shape", new Point(0, 0), Solid(3, 1, red)), new Rectangle(1, 0, 2, 1), 0, 0, [255, 128]),
            // 클리핑한 레이어의 자기 마스크: x = 2 · 3에만 칠한다 → 바탕이 있는 x = 2에만 남는다
            Masked(RgbaLayer("paint", new Point(0, 0), Solid(4, 1, blue)), new Rectangle(2, 0, 2, 1), 0, 0, [255, 255]).With(l => l.Clipping = 1),
            // 그룹의 마스크(x = 1~3)는 자손 모두를 가린다 — 그 안의 클리핑 묶음(초록 바탕 x = 0 · 1 위의 흰색)까지
            GroupEnd(),
            RgbaLayer("g base", new Point(0, 1), Solid(2, 1, green)),
            RgbaLayer("g clip", new Point(0, 1), Solid(4, 1, white)).With(l => l.Clipping = 1),
            Masked(Folder("g"), new Rectangle(1, 1, 3, 1), 0, 0, [255, 255, 255]),
        ];
        // 버전 정보의 hasRealMergedData = 0: 합성 그림 자리를 믿지 않는 파일
        var version = Resource(1057, [0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1]);
        var bytes = Psd(4, 2, 3, 8, 3, LayerInfo(layers), Raw(new byte[4 * 2 * 3]), resources: version);
        var result = Import(bytes);
        var p = result.Project;
        Assert.Equal("g 마스크:N255 | g:P255 | >g clip:P255 | >g base:P255 | paint 마스크:N255 | paint:N255 | shape 마스크:N255 | shape:N255", Tree(p));
        Assert.Equal("g 마스크:mask | g clip:clip | paint 마스크:mask | paint:clip | shape 마스크:mask", Roles(p));
        Assert.Same(p.Layers[0], p.ClipBaseOf(p.Layers[2]));
        Assert.Empty(result.Warnings);
        var want = new PixelImage(4, 2);
        want[1, 0] = red;
        want[2, 0] = blue.WithAlpha(128);
        want[1, 1] = white;
        AssertSame(want, p.Flatten(0));
        // 합성 그림 없이 레이어를 합쳐 만드는 한 장 그림·썸네일에도 블렌드·클리핑·마스크가 입혀진다
        var path = Path.Combine(Path.GetTempPath(), $"psd-clipmask-{Guid.NewGuid():N}.psd");
        try
        {
            File.WriteAllBytes(path, bytes);
            AssertSame(want, PsdImport.LoadFlat(path));
            AssertSame(want, PsdImport.LoadPreview(path, 64)!);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void LayersWithoutPixels_AdjustmentAndFillAreSkipped_EmptyLayersStay()
    {
        var image = Sprite(2, 2, 1, opaque: true);
        L[] layers =
        [
            RgbaLayer("art", Point.Empty, image),
            new L("curves", Rectangle.Empty).With(l => l.Blocks.Add(("curv", new byte[6]))),
            // 조정 레이어의 픽셀 채널은 정해진 내용이 아니라서(보통 흰색) 그림이 있어도 가져오지 않는다
            RgbaLayer("levels", Point.Empty, image).With(l => l.Blocks.Add(("levl", new byte[6]))),
            new L("solid", Rectangle.Empty).With(l => l.Blocks.Add(("SoCo", new byte[6]))),
            new L("shape", Rectangle.Empty).With(l => l.Blocks.Add(("vmsk", new byte[6]))),
            new L("text without pixels", Rectangle.Empty).With(l => l.Blocks.Add(("TySh", new byte[6]))),
            RgbaLayer("text", Point.Empty, image).With(l => l.Blocks.Add(("TySh", new byte[6]))),
            RgbaLayer("smart", Point.Empty, image).With(l => l.Blocks.Add(("SoLd", new byte[5]))), // 홀수 길이 블록(채움 1)
            new L("empty", Rectangle.Empty),
            RgbaLayer("hidden clip", Point.Empty, image).With(l => (l.Flags, l.Clipping, l.Blend) = (2, 1, "mul ")),
            RgbaLayer("odd blend", Point.Empty, image).With(l => l.Blend = "zzzz"),
        ];
        var result = Import(Psd(2, 2, 4, 8, 3, LayerInfo(layers, count: -layers.Length)));
        Assert.Equal("odd blend:N255 | hidden clip:Nh255 | empty:N255 | smart:N255 | text:N255 | art:N255", Tree(result.Project));
        Assert.Equal(PsdBlendMode.Unknown, result.Layers[^1].Source.BlendMode);
        Assert.Equal("zzzz", result.Layers[^1].Source.BlendKey);
        // 숨긴 클리핑 레이어도 블렌드 모드·클리핑을 그대로 옮긴다(바탕 = 바로 밑의 빈 레이어)
        var clip = result.Project.Layers.Single(l => l.Name == "hidden clip");
        Assert.Equal((LayerBlendMode.Multiply, true), (clip.BlendMode, clip.ClipToBelow));
        Assert.Same(result.Project.Layers.Single(l => l.Name == "empty"), result.Project.ClipBaseOf(clip));
        Assert.Equal(
        [
            CoreStrings.FormatPsd_WarnBlendSubstituted(count: 1, layers: "odd blend ('zzzz' → Normal)"),
            CoreStrings.FormatPsd_WarnAdjustments(count: 2),
            CoreStrings.FormatPsd_WarnNoPixels(count: 3),
            CoreStrings.FormatPsd_WarnText(count: 1),
            CoreStrings.FormatPsd_WarnSmartObjects(count: 1),
        ], result.Warnings);
    }

    [Fact]
    public void InvalidLayerRecords_AreErrors()
    {
        var image = Sprite(2, 2, 1);
        // 뒤집힌 사각형 · 터무니없는 크기 · 채널 수
        Assert.Equal(CoreStrings.FormatPsd_InvalidLayer(index: 1), Rejects(Psd(2, 2, 4, 8, 3, LayerInfo([new L("bad", Rectangle.FromLTRB(5, 5, 1, 9))]))).Message);
        Assert.Equal(CoreStrings.FormatPsd_InvalidLayer(index: 2),
            Rejects(Psd(2, 2, 4, 8, 3, LayerInfo([RgbaLayer("ok", Point.Empty, image), new L("bad", new Rectangle(0, 0, 400000, 1))]))).Message);
        var bytes = Psd(2, 2, 4, 8, 3, LayerInfo([RgbaLayer("ok", Point.Empty, image)]));
        int channelsAt = 26 + 4 + 4 + 4 + 4 + 2 + 16;
        BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(channelsAt), 60000);
        Assert.Equal(CoreStrings.FormatPsd_InvalidLayer(index: 1), Rejects(bytes).Message);
        // 블렌드 서명이 아님
        bytes = Psd(2, 2, 4, 8, 3, LayerInfo([RgbaLayer("ok", Point.Empty, image)]));
        bytes[bytes.AsSpan().IndexOf("8BIMnorm"u8)] = (byte)'X';
        Assert.Equal(CoreStrings.FormatPsd_InvalidLayer(index: 1), Rejects(bytes).Message);
        // 구역 길이가 파일보다 김
        bytes = Psd(2, 2, 4, 8, 3, LayerInfo([RgbaLayer("ok", Point.Empty, image)]));
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(26 + 4 + 4), 0x10000000);
        Assert.Equal(CoreStrings.Psd_Truncated, Rejects(bytes).Message);
    }

    [Fact]
    public void LargeDocumentFormat_ByHand_UsesWideLengths()
    {
        var image = Sprite(5, 4, 7);
        var layer = RgbaLayer("psb", new Point(1, 1), image, s => Rle(s, 5, psb: true));
        var result = Import(Psd(8, 8, 4, 8, 3, LayerInfo([GroupEnd(), layer, Folder("g")], psb: true, count: -3), psb: true));
        Assert.Equal("g:P255 | >psb:P255", Tree(result.Project));
        AssertSame(image, result.Project.GetCel(0, 0)!);
        // 16비트 큰 문서: 'Lr16' 블록의 길이도 8바이트
        byte[] samples = [0x12, 0x34, 0xFF, 0xFF];
        var deep = new L("deep", new Rectangle(0, 0, 2, 1));
        foreach (int id in (int[])[0, 1, 2]) deep.Channels.Add((id, Zip(samples, 4, 16, predict: true)));
        var cel = Import(Psd(2, 1, 3, 16, 3, LayerInfo([deep], psb: true), psb: true, blockKey: "Lr16")).Project.GetCel(0, 0)!;
        Assert.Equal([new Color32(18, 18, 18), new Color32(255, 255, 255)], cel.Pixels);
    }

    [Fact]
    public void Cancel_StopsTheImport()
    {
        var progress = new WorkProgress();
        progress.Cancel();
        using var file = PsdFile.Open(Fixture("ps-layers.psd"));
        Assert.ThrowsAny<OperationCanceledException>(() => PsdImport.Import(file, progress: progress));
        // 취소하지 않으면 끝까지 차오른다
        var done = new WorkProgress();
        PsdImport.Import(Fixture("ps-layers.psd"), done);
        Assert.Equal(1, done.Fraction);
    }

    [Fact]
    public void ImportedProject_SavesAndReloadsAsChickxel()
    {
        var p = PsdImport.Import(Fixture("ps-layers.psd")).Project;
        Assert.Null(p.Path);
        var path = Path.Combine(Path.GetTempPath(), $"psd-import-{Guid.NewGuid():N}.chickxel");
        try
        {
            ProjectIO.Save(p, path, null);
            var loaded = ProjectIO.Load(path, null);
            Assert.Equal(Tree(p), Tree(loaded));
            AssertSame(Png("ps-layers.png"), loaded.Flatten(0));
            int edge = loaded.Layers.ToList().FindIndex(l => l.Name == "edge");
            Assert.Equal(new Point(-3, -2), loaded.GetFullCel(edge, 0).Origin);
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ───────────── 깊은 그룹·같은 이름(남이 준 파일 방어) ─────────────

    /// <summary>그룹을 <paramref name="depth"/>단계 겹치고 맨 안에 그림 레이어 하나를 둔 PSD(그룹 불투명도 <paramref name="opacity"/>).</summary>
    private static byte[] Nested(int depth, int size = 2, byte opacity = 255, PixelImage? leaf = null)
    {
        var records = new List<L>();
        for (int i = 0; i < depth; i++) records.Add(GroupEnd());
        records.Add(leaf is null ? new L("leaf", Rectangle.Empty) : RgbaLayer("leaf", Point.Empty, leaf));
        for (int i = 0; i < depth; i++) records.Add(Folder("g" + i).With(l => l.Opacity = opacity));
        return Psd(size, size, 4, 8, 3, LayerInfo(records));
    }

    [Fact]
    public void GroupsNestedToTheLimit_OpenAndRender()
    {
        var image = Sprite(2, 2, 5, opaque: true);
        var project = Import(Nested(PsdImport.MaxGroupDepth, leaf: image)).Project;
        Assert.Equal(PsdImport.MaxGroupDepth + 1, project.Layers.Count);
        Assert.Equal(PsdImport.MaxGroupDepth, project.Layers.Max(project.DepthOf));
        AssertSame(image, project.PlanFrame(0).Render());
        AssertSame(image, project.Flatten(0));
        Assert.Equal(project.Layers.Count, project.DrawOrder().Count);
        // 그룹마다 따로 모아 얹어도(불투명도 254 — 겹친 단계마다 작업 그림 한 장) 작은 캔버스에서는 그대로 열리고 그려진다
        var faded = Import(Nested(PsdImport.MaxGroupDepth, opacity: 254, leaf: image)).Project;
        Assert.Equal(image.Size, faded.PlanFrame(0).Render().Size);
    }

    [Fact]
    public void GroupsNestedDeeperThanTheLimit_AreRefused_NotAStackOverflow()
    {
        string message = CoreStrings.FormatPsd_TooDeep(max: PsdImport.MaxGroupDepth);
        Assert.Equal(message, Rejects(Nested(PsdImport.MaxGroupDepth + 1)).Message);
        // 레이어 수 한도까지 겹친 파일(되부름을 타면 스택이 넘치는 깊이)
        Assert.Equal(message, Rejects(Nested((PsdFile.MaxLayers - 1) / 2)).Message);
        // 짝 없는 그룹 끝 표시만 잔뜩 있어도 같다
        Assert.Equal(message, Rejects(Psd(2, 2, 4, 8, 3, LayerInfo([.. Enumerable.Range(0, 200).Select(_ => GroupEnd())]))).Message);
    }

    [Fact]
    public void IsolatedGroupsNestedOnAHugeCanvas_AreRefusedBeforeRenderingNeedsGigabytes()
    {
        // 가장 큰 캔버스에서는 따로 모아 얹는 그룹이 겹친 단계마다 1GB 작업 그림이 든다: 4단계까지만
        int side = PixelImage.MaxSize;
        Assert.Equal(5, Import(Nested(4, side, opacity: 128)).Project.Layers.Count);
        Assert.Equal(CoreStrings.FormatPsd_TooDeep(max: 4), Rejects(Nested(5, side, opacity: 128)).Message);
        // 통과 그룹(불투명도 255)은 작업 그림을 잡지 않으므로 깊어도 된다
        Assert.Equal(PsdImport.MaxGroupDepth + 1, Import(Nested(PsdImport.MaxGroupDepth, side)).Project.Layers.Count);
    }

    [Fact]
    public void ThousandsOfLayersWithTheSameName_OpenQuickly()
    {
        var records = Enumerable.Range(0, PsdFile.MaxLayers).Select(_ => new L("same", Rectangle.Empty)).ToList();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var project = Import(Psd(2, 2, 4, 8, 3, LayerInfo(records))).Project;
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"took {watch.Elapsed}");
        Assert.Equal(PsdFile.MaxLayers, project.Layers.Count);
        Assert.Equal("same", project.Layers[0].Name);
        Assert.Equal("same 2", project.Layers[1].Name);
        Assert.Equal($"same {PsdFile.MaxLayers}", project.Layers[^1].Name);
    }
}
