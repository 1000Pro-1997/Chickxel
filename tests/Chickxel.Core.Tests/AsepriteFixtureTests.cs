using System.Drawing;
using System.Text.Json.Nodes;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>
/// Aseprite 1.3.18로 만든 실제 파일(<c>tests/fixtures/aseprite/*.aseprite</c> — <c>make-fixtures.lua</c>)을 가져와, 같은 Aseprite가 프레임마다 합쳐 내보낸
/// PNG(<c>이름_프레임.png</c>)와 픽셀 단위로 견준다. 구조(레이어 나무·링크·태그·슬라이스 → 영역·사용자 데이터·팔레트·블렌드 모드)도 확인한다.
/// </summary>
public class AsepriteFixtureTests
{
    private static string Path(string name) => TestUtil.Fixture(System.IO.Path.Combine("aseprite", name));

    private static AsepriteImportResult Import(string name) => AsepriteImport.Load(Path(name + ".aseprite"));

    /// <summary>두 색의 가장 큰 채널 차이(알파 0끼리는 색을 보지 않아 0).</summary>
    private static int Diff(Color32 e, Color32 a)
        => e.A == 0 && a.A == 0 ? 0 : Math.Max(Math.Max(Math.Abs(e.R - a.R), Math.Abs(e.G - a.G)), Math.Max(Math.Abs(e.B - a.B), Math.Abs(e.A - a.A)));

    /// <summary>
    /// 프레임마다 합친 그림이 Aseprite가 내보낸 PNG와 같은지(채널마다 <paramref name="tolerance"/>까지 — 알파 0끼리는 색을 보지 않음).
    /// <paramref name="expect"/>가 있으면 Aseprite의 픽셀을 그것으로 바꾼 값과 견준다.
    /// </summary>
    private static void AssertMatchesExport(string name, int tolerance = 0, Func<Color32, Color32>? expect = null)
    {
        var project = Import(name).Project;
        for (int f = 0; f < project.Frames.Count; f++)
        {
            var expected = PngIO.Load(Path($"{name}_{f}.png"));
            var actual = project.Flatten(f);
            Assert.Equal(expected.Size, actual.Size);
            int worst = 0;
            string? where = null;
            for (int i = 0; i < expected.Pixels.Length; i++)
            {
                Color32 e = expect is null ? expected.Pixels[i] : expect(expected.Pixels[i]), a = actual.Pixels[i];
                int diff = Diff(e, a);
                if (diff <= worst) continue;
                worst = diff;
                where = $"({i % expected.Width}, {i / expected.Width}): expected {e.ToHex()} but was {a.ToHex()}";
            }
            Assert.True(worst <= tolerance, $"{name} frame {f}: largest channel difference {worst} at {where}");
        }
    }

    [Theory]
    [InlineData("layers")]
    [InlineData("opaque")]
    [InlineData("gray")]
    [InlineData("indexed-bg")]
    [InlineData("tilemap")]
    public void Flatten_MatchesAsepriteExportExactly(string name) => AssertMatchesExport(name);

    /// <summary>
    /// 반투명 픽셀이 다른 그림 위에 겹치는 곳: Aseprite는 정수 나눗셈(버림), Chickxel 합성은 실수 반올림이라 겹친 반투명 레이어 하나에 채널마다 1까지 다를 수 있다
    /// (이 파일은 반투명 레이어가 둘까지 겹쳐 2).
    /// </summary>
    [Fact]
    public void Flatten_SemiTransparentOverlap_MatchesWithinRounding() => AssertMatchesExport("opacity", tolerance: 2);

    // ───────────── 구조 ─────────────

    [Fact]
    public void Layers_TreeVisibilityLocksAndFrameDurations()
    {
        var result = Import("layers");
        var p = result.Project;
        Layer L(string name) => p.Layers.Single(l => l.Name == name);
        // 파일 차례(아래 → 위): bg, body{ torso, head{ face, hat } }, fx{ spark }, front, locked — 목록에서는 자손이 부모 바로 아래
        Assert.Equal(["bg", "torso", "face", "hat", "head", "body", "spark", "fx", "front", "locked"], p.Layers.Select(l => l.Name));
        Assert.Null(L("bg").Parent);
        Assert.Same(L("body"), L("torso").Parent);
        Assert.Same(L("body"), L("head").Parent);
        Assert.Same(L("head"), L("face").Parent);
        Assert.Same(L("head"), L("hat").Parent);
        Assert.Same(L("fx"), L("spark").Parent);
        Assert.Equal(["bg", "torso", "face", "hat", "spark", "front", "locked"], p.DrawOrder().Where(l => !p.HasChildren(l)).Select(l => l.Name));
        Assert.False(L("hat").Visible);
        Assert.False(L("fx").Visible);
        Assert.True(L("spark").Visible);
        Assert.True(L("locked").Locked);
        Assert.False(L("front").Locked);
        Assert.True(L("head").Collapsed);
        Assert.False(L("body").Collapsed);
        Assert.Equal([80, 120, 250, 60], p.Frames.Select(f => f.DurationMs));
        Assert.Same(L("face"), result.Layers[result.Source.Layers.Single(l => l.Name == "face").Index]);
    }

    [Fact]
    public void Layers_LinkedCelsAndCelsOutsideCanvas()
    {
        var p = Import("layers").Project;
        int Index(string name) => p.Layers.ToList().FindIndex(l => l.Name == name);
        Assert.Equal([0, 1, 2, 3], p.LinkedFrames(Index("bg"), 0));
        Assert.Equal([1, 2], p.LinkedFrames(Index("torso"), 1));
        Assert.False(p.IsCelLinked(Index("torso"), 0));
        Assert.False(p.IsCelLinked(Index("face"), 0));
        int front = Index("front");
        // 1번 프레임: 캔버스보다 큰 셀(-3, -2) — 캔버스 밖 픽셀이 남는다
        var (image, origin) = p.GetFullCel(front, 0);
        Assert.True(origin.X < 0 && origin.Y < 0);
        Assert.True(image.Width > p.Width && image.Height > p.Height);
        // 3번 프레임: 빈 그림, 4번 프레임: 완전히 캔버스 밖(캔버스 안 셀은 없고 밖 그림만)
        Assert.True(p.IsCelEmpty(front, 2));
        Assert.Null(p.GetCelOverflow(front, 2));
        Assert.True(p.IsCelEmpty(front, 3));
        Assert.Equal(new Point(-10, -10), p.GetCelOverflow(front, 3)!.Value.Origin);
    }

    [Fact]
    public void Layers_TagsSlicesAndUserData()
    {
        var result = Import("layers");
        var tags = result.Project.Tags;
        // Aseprite는 태그를 시작 프레임 차례(같으면 긴 것 먼저)로 적는다
        Assert.Equal(["pp", "idle", "walk", "ppr"], tags.Select(t => t.Name));
        Assert.Equal([(0, 3), (0, 1), (1, 3), (2, 3)], tags.Select(t => (t.From, t.To)));
        Assert.Equal([TagDirection.PingPong, TagDirection.Forward, TagDirection.Reverse, TagDirection.PingPong], tags.Select(t => t.Direction));
        Assert.Equal([false, true, false, true], tags.Select(t => t.Loop));
        Assert.Equal(new Color32(255, 0, 0), tags[1].Color);
        Assert.Equal(new Color32(0, 0, 255), tags[3].Color);

        // 문서에 자리가 없는 값은 읽은 내용(Source)에 그대로 있다
        var source = result.Source;
        Assert.Equal([AsepriteTagDirection.PingPong, AsepriteTagDirection.Forward, AsepriteTagDirection.Reverse, AsepriteTagDirection.PingPongReverse],
            source.Tags.Select(t => t.Direction));
        Assert.Equal([1, 0, 3, 0], source.Tags.Select(t => t.Repeat));
        Assert.Equal("tag note", source.Tags[1].UserData!.Text);
        Assert.Equal(new AsepriteUserData("sprite note", new Color32(10, 20, 30), false), source.UserData);
        var bg = source.Layers.Single(l => l.Name == "bg");
        Assert.Equal(new AsepriteUserData("background layer", new Color32(200, 100, 50), true), bg.UserData);
        var frontIndex = source.Layers.Single(l => l.Name == "front").Index;
        var big = source.Frames[0].Cels.Single(c => c.LayerIndex == frontIndex);
        Assert.Equal(new AsepriteUserData("big cel", new Color32(1, 2, 3, 4), false), big.UserData);
        Assert.Equal((-3, -2, 30, 20), (big.X, big.Y, big.Width, big.Height));

        Assert.Equal(["plain", "hit"], source.Slices.Select(s => s.Name));
        var hit = source.Slices[1];
        Assert.True(hit.IsNinePatch);
        Assert.True(hit.HasPivot);
        Assert.Equal([new AsepriteSliceKey(0, new Rectangle(2, 3, 10, 8), new Rectangle(1, 2, 6, 4), new Point(5, 7))], hit.Keys);
        Assert.Equal(new AsepriteUserData("slice note", new Color32(0, 255, 0), false), hit.UserData);
        Assert.Equal([new AsepriteSliceKey(0, new Rectangle(-2, 0, 4, 4), null, null)], source.Slices[0].Keys);

        // 슬라이스 → 영역(Aseprite의 목록 차례 = 파일의 거꾸로), 레이어·태그·슬라이스의 글 → 사용자 데이터
        var p = result.Project;
        Assert.Equal(["hit", "plain"], p.Regions.Select(r => r.Name));
        var region = p.Regions[0];
        Assert.Equal(RegionKind.Box, region.Kind);
        Assert.Equal(new Color32(0, 255, 0), region.Color);
        Assert.Equal("slice note", region.UserData);
        Assert.Equal([new RegionKey(0, new RegionShape(new Rectangle(2, 3, 10, 8), new Rectangle(1, 2, 6, 4), new Point(5, 7)))], region.Keys);
        Assert.Equal([new RegionKey(0, new RegionShape(new Rectangle(-2, 0, 4, 4)))], p.Regions[1].Keys);
        // 색을 고르지 않은 슬라이스는 보이게 차례 색을 준다
        Assert.Equal(Region.DefaultColors[1], p.Regions[1].Color);
        Assert.Equal("", p.Regions[1].UserData);
        Assert.Equal("background layer", p.Layers.Single(l => l.Name == "bg").UserData);
        Assert.Equal(["", "tag note", "", ""], tags.Select(t => t.UserData));
        Assert.All(p.Layers.Where(l => l.Name != "bg"), l => Assert.Equal("", l.UserData));

        // 자리가 없는 것만 알린다: 문서·셀의 글 2개, 문서·레이어·셀의 색 3개, 속성 표 1개
        Assert.Equal(
        [
            CoreStrings.FormatAseprite_Warn_PingPongReverse(names: "ppr"),
            CoreStrings.FormatAseprite_Warn_Repeats(names: "walk"),
            CoreStrings.FormatAseprite_Warn_UserData(count: 2),
            CoreStrings.FormatAseprite_Warn_UserDataColors(count: 3),
            CoreStrings.FormatAseprite_Warn_UserDataProperties(count: 1),
        ], result.Warnings);
    }

    /// <summary>
    /// 가져온 문서를 Aseprite 형식 JSON으로 내보내면 <c>meta.slices</c>가 Aseprite가 같은 파일에서 낸 JSON(<c>layers.json</c>)과 같다(이름·차례·색·data·키).
    /// 색을 고르지 않은 슬라이스(Aseprite JSON에 <c>color</c>가 없음)만 다르다 — 영역이 캔버스에 보이게 차례 색을 주므로 우리 쪽에는 <c>color</c>가 있다.
    /// </summary>
    [Fact]
    public void Layers_ExportedAsJson_WritesTheSameSlicesAsAseprite()
    {
        using var dir = new TempDir();
        var p = Import("layers").Project;
        p.Export.Engine = ExportEngine.Json;
        ProjectIO.SaveWithExport(p, null, dir.File("layers.chickxel"));
        var ours = JsonNode.Parse(File.ReadAllText(dir.File("layers.json")))!["meta"]!;
        var theirs = JsonNode.Parse(File.ReadAllText(Path("layers.json")))!["meta"]!;
        var slices = ours["slices"]!.AsArray();
        var expected = theirs["slices"]!.AsArray();
        Assert.Equal(expected.Count, slices.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            var slice = slices[i]!.AsObject();
            if (!expected[i]!.AsObject().ContainsKey("color")) Assert.True(slice.Remove("color"));
            Assert.Equal(expected[i]!.ToJsonString(), slice.ToJsonString());
        }
        // 태그·레이어의 data도 같은 자리에 나온다
        string? Data(JsonNode meta, string list, string name) => (string?)meta[list]!.AsArray().Single(n => (string?)n!["name"] == name)!["data"];
        Assert.Equal("tag note", Data(theirs, "frameTags", "idle"));
        Assert.Equal("tag note", Data(ours, "frameTags", "idle"));
        Assert.Equal("background layer", Data(theirs, "layers", "bg"));
        Assert.Equal("background layer", Data(ours, "layers", "bg"));
    }

    [Fact]
    public void Layers_SavedAsChickxel_ComesBackTheSame()
    {
        var p = Import("layers").Project;
        using var stream = new MemoryStream();
        ProjectIO.Save(p, stream, null);
        stream.Position = 0;
        var back = ProjectIO.Load(stream, null);
        Assert.Equal(p.Layers.Select(l => (l.Name, l.Parent?.Name, l.Visible, l.Locked, l.UserData)), back.Layers.Select(l => (l.Name, l.Parent?.Name, l.Visible, l.Locked, l.UserData)));
        Assert.Equal(p.Tags.Select(t => (t.Name, t.From, t.To, t.Direction, t.Loop, t.UserData)), back.Tags.Select(t => (t.Name, t.From, t.To, t.Direction, t.Loop, t.UserData)));
        Assert.Equal(2, back.Regions.Count);
        Assert.Equal(p.Regions, back.Regions);
        Assert.Equal(p.ColorMode, back.ColorMode);
        Assert.Equal(p.Palette, back.Palette);
        Assert.Equal(p.Frames.Select(f => f.DurationMs), back.Frames.Select(f => f.DurationMs));
        for (int f = 0; f < p.Frames.Count; f++) Assert.Equal(p.Flatten(f).Pixels, back.Flatten(f).Pixels);
        int bg = back.Layers.ToList().FindIndex(l => l.Name == "bg");
        Assert.Equal([0, 1, 2, 3], back.LinkedFrames(bg, 0));
    }

    /// <summary>레이어 이름(Aseprite Lua의 모드 이름 — <c>COLOR_DODGE</c>, <c>HSL_HUE</c>)에 맞는 문서의 블렌드 모드.</summary>
    private static LayerBlendMode ModeNamed(string name)
        => Enum.Parse<LayerBlendMode>(name.Replace("HSL_", "").Replace("_", ""), ignoreCase: true);

    /// <summary>
    /// 블렌드 모드 18가지가 문서의 같은 모드로 오고(경고 없음), 불투명한 바탕 위의 불투명한 그림은 Aseprite가 합친 그림과 반올림 차이 안에서 같다.
    /// </summary>
    [Fact]
    public void Blend_ModesBecomeLayerBlendModesAndMatchAsepriteOnAnOpaqueBackdrop()
    {
        var result = Import("blend");
        // base(Normal) 위에 모드마다 레이어 하나 — 파일 값 1~18 차례
        Assert.Equal(Enumerable.Range(0, 19).Select(i => (AsepriteBlendMode)i), result.Source.Layers.Select(l => l.BlendMode));
        Assert.Equal(Enumerable.Range(0, 19), result.Source.Layers.Select(l => l.BlendModeValue));
        var layers = result.Project.Layers;
        Assert.Equal(19, layers.Count);
        Assert.Equal(LayerBlendMode.Normal, layers[0].BlendMode);
        Assert.Equal(layers.Skip(1).Select(l => ModeNamed(l.Name)), layers.Skip(1).Select(l => l.BlendMode));
        Assert.Equal(18, layers.Select(l => l.BlendMode).Distinct().Count() - 1);
        Assert.Empty(result.Warnings);
        AssertMatchesExport("blend", tolerance: 1);
    }

    /// <summary>
    /// 블렌드 모드 × 바탕 알파(<c>blend-alpha</c> — x 0~7 불투명, 8~13 반투명, 14~15 투명 / 위 그림은 반투명 픽셀·레이어 불투명도 섞임, 맨 아래 두 띠는 그룹 안의 레이어).
    /// 불투명한 바탕: Aseprite와 채널마다 1까지(Aseprite는 정수 연산, 문서 합성은 실수 반올림). 투명한 바탕: 위 그림 그대로라 완전히 같다.
    /// 반투명한 바탕: 알파만 같다 — 색은 Aseprite 고유 식(바탕 알파로 보통 합성과 섞음)과 문서의 W3C 식이 달라 견주지 않는다(이 파일에서 채널 차이 60까지).
    /// </summary>
    [Fact]
    public void BlendAlpha_MatchesAsepriteOnOpaqueAndEmptyBackdrops_AndKeepsAlphaOnTranslucentOnes()
    {
        var result = Import("blend-alpha");
        Assert.Empty(result.Warnings);
        var project = result.Project;
        Assert.Equal(LayerBlendMode.Screen, project.Layers.Single(l => l.Name == "g-screen").BlendMode);
        Assert.Equal((LayerBlendMode.Multiply, (byte)200), (project.Layers.Single(l => l.Name == "deep-multiply").BlendMode, project.Layers.Single(l => l.Name == "deep-multiply").Opacity));
        var expected = PngIO.Load(Path("blend-alpha_0.png"));
        var actual = project.Flatten(0);
        Assert.Equal(expected.Size, actual.Size);
        // 띠(두 줄)마다 그 줄을 그리는 레이어: 파일 차례에서 base와 그룹을 뺀 것
        var strips = result.Source.Layers.Where(l => l.Kind == AsepriteLayerKind.Image).Skip(1).Select(l => l.Name).ToArray();
        Assert.Equal(expected.Height / 2, strips.Length);
        for (int y = 0; y < expected.Height; y++)
            for (int x = 0; x < expected.Width; x++)
            {
                Color32 e = expected[x, y], a = actual[x, y];
                string where = $"{strips[y / 2]} ({x}, {y}): expected {e.ToHex()} but was {a.ToHex()}";
                if (x < 8) Assert.True(Diff(e, a) <= 1, where);
                else if (x < 14) Assert.Equal(e.A, a.A);
                else Assert.True(e == a || (e.A == 0 && a.A == 0), where);
            }
    }

    /// <summary>파일 브라우저 썸네일·끌어 놓기용 합친 그림은 문서로 연 뒤 합친 그림과 같다(블렌드 모드·인덱스 색 포함).</summary>
    [Theory]
    [InlineData("blend")]
    [InlineData("blend-alpha")]
    [InlineData("indexed")]
    public void Decode_GivesTheSamePictureAsTheOpenedDocument(string name)
    {
        var project = Import(name).Project;
        var decoded = AsepriteImport.Decode(Path(name + ".aseprite"));
        Assert.Equal(project.Frames.Count, decoded.Images.Count);
        for (int f = 0; f < project.Frames.Count; f++) Assert.Equal(project.Flatten(f).Pixels, decoded.Images[f].Pixels);
        Assert.Equal(project.Flatten(0).Pixels, AsepriteImport.Decode(Path(name + ".aseprite"), maxFrames: 1).Images[0].Pixels);
    }

    [Fact]
    public void Tilemap_TilesetsAndTileValuesAreKeptAndLayersBecomePixels()
    {
        var result = Import("tilemap");
        var source = result.Source;
        // 타일셋마다 0번은 빈 타일
        Assert.Equal([(8, 8, 4), (6, 4, 3)], source.Tilesets.Select(t => (t.TileWidth, t.TileHeight, t.TileCount)));
        Assert.Equal(["map tiles", "wide tiles"], source.Tilesets.Select(t => t.Name));
        Assert.All(source.Tilesets, t => Assert.True(t.ZeroIsEmpty && t.Pixels is not null));
        var map = source.Layers.Single(l => l.Name == "map");
        Assert.Equal(AsepriteLayerKind.Tilemap, map.Kind);
        Assert.Same(source.Tilesets[0], source.FindTileset(map.TilesetId));
        var cel = source.Frames[0].Cels.Single(c => c.LayerIndex == map.Index);
        Assert.Equal(AsepriteCelKind.CompressedTilemap, cel.Kind);
        Assert.Equal((-4, 2, 4, 3), (cel.X, cel.Y, cel.Width, cel.Height));
        Assert.Equal((0x1FFFFFFFu, 0x80000000u, 0x40000000u, 0x20000000u), (cel.TileIdMask, cel.TileXFlipMask, cel.TileYFlipMask, cel.TileDiagonalFlipMask));
        Assert.Equal([1u, 0x80000001u, 0x40000001u, 0xC0000001u, 0x20000001u, 0xA0000001u, 0x60000001u, 0xE0000001u, 2u, 0x80000003u, 0u, 0x20000002u], cel.Tiles!);

        var layer = result.Project.Layers.Single(l => l.Name == "map");
        Assert.Equal(LayerKind.Normal, layer.Kind);
        Assert.Same(layer, result.Layers[map.Index]);
        Assert.Equal([CoreStrings.FormatAseprite_Warn_Tilemaps(count: 2)], result.Warnings);
    }

    [Fact]
    public void ColorModes_PaletteTransparentIndexAndBackgroundLayer()
    {
        var gray = Import("gray");
        Assert.Equal(AsepriteColorMode.Grayscale, gray.Source.ColorMode);
        Assert.Empty(gray.Warnings);
        // 회색 파일의 팔레트(밝기 단계)는 문서 팔레트로 들이지 않는다
        Assert.Equal((ColorMode.Rgba, 0), (gray.Project.ColorMode, gray.Project.Palette.Count));

        var indexed = Import("indexed");
        Assert.Equal(AsepriteColorMode.Indexed, indexed.Source.ColorMode);
        Assert.Equal(3, indexed.Source.TransparentIndex);
        Assert.Equal(8, indexed.Source.Palette.Count);
        Assert.Equal(new Color32(220, 40, 40), indexed.Source.Palette[2]);
        Assert.Equal(new Color32(150, 60, 200, 128), indexed.Source.Palette[6]);
        Assert.False(indexed.Source.Layers[0].Background);
        // 셀 픽셀은 팔레트 번호 그대로 남아 있다
        var cel = indexed.Source.Frames[0].Cels[0];
        Assert.Equal(16 * 16, cel.Pixels!.Length);
        Assert.Equal((0 + 0 * 3 + 1) % 8, cel.Pixels[0]);

        var background = Import("indexed-bg");
        Assert.True(background.Source.Layers[0].Background);
        Assert.False(background.Source.Layers[1].Background);
        // 배경 레이어에서는 투명 번호(3)도 그 색으로 보인다
        Assert.DoesNotContain(background.Project.Flatten(0).Pixels, c => c.A == 0);
    }

    /// <summary>문서의 저장된 그림(셀·캔버스 밖 그림)이 모두 완전 투명이거나 팔레트 색인지.</summary>
    private static void AssertPixelsAreInPalette(SpriteProject p)
    {
        Assert.Equal(0, p.CountIndexedViolations());
        var colors = p.Palette.ToHashSet();
        for (int l = 0; l < p.Layers.Count; l++)
            for (int f = 0; f < p.Frames.Count; f++)
            {
                if (p.GetCel(l, f) is { } cel) Assert.All(cel.Pixels, c => Assert.True(c.A == 0 || colors.Contains(c)));
                if (p.GetCelOverflow(l, f) is { } overflow) Assert.All(overflow.Image.Pixels, c => Assert.True(c.A == 0 || colors.Contains(c)));
            }
    }

    /// <summary>
    /// 인덱스 색 파일은 인덱스 문서가 된다: 문서 팔레트 = 파일 팔레트(칸 차례 그대로, 투명 번호의 칸 포함, 모두 불투명), 픽셀은 모두 팔레트 색이거나 투명.
    /// 저장하고 다시 열어도 같다.
    /// </summary>
    [Theory]
    [InlineData("indexed")]
    [InlineData("indexed-bg")]
    public void Indexed_OpensAsIndexedDocumentWithTheFilePalette(string name)
    {
        var result = Import(name);
        var p = result.Project;
        Assert.True(p.IsIndexed);
        Assert.Equal(8, p.Palette.Count);
        Assert.Equal(result.Source.Palette.Select(c => c.WithAlpha(255)), p.Palette);
        AssertPixelsAreInPalette(p);

        using var stream = new MemoryStream();
        ProjectIO.Save(p, stream, null);
        stream.Position = 0;
        var back = ProjectIO.Load(stream, null);
        Assert.True(back.IsIndexed);
        Assert.Equal(p.Palette, back.Palette);
        for (int f = 0; f < p.Frames.Count; f++) Assert.Equal(p.Flatten(f).Pixels, back.Flatten(f).Pixels);
    }

    /// <summary>
    /// 인덱스 문서에는 반투명한 픽셀이 없다: 알파 128인 팔레트 색(6번)으로 칠한 픽셀은 인덱스 문서의 규칙(알파 128 이상 → 불투명)대로 불투명해지고 그 수를 알린다.
    /// 그 밖의 픽셀은 Aseprite가 합친 그림과 완전히 같다.
    /// </summary>
    [Fact]
    public void Indexed_TranslucentPaletteColorBecomesOpaqueWithOneWarning()
    {
        var result = Import("indexed");
        int translucent = result.Source.Frames.SelectMany(f => f.Cels).Sum(c => c.Pixels!.Count(i => i == 6));
        Assert.True(translucent > 0);
        Assert.Equal([CoreStrings.FormatAseprite_Warn_IndexedAlpha(count: translucent)], result.Warnings);
        AssertMatchesExport("indexed", expect: c => c.A is > 0 and < 255 ? (c.A >= IndexedPalette.AlphaThreshold ? c.WithAlpha(255) : default) : c);
        Assert.Empty(Import("indexed-bg").Warnings);
    }

    /// <summary>
    /// RGBA 파일은 RGB 문서로 두고 파일의 팔레트를 문서 팔레트(색 목록)로 들인다 — 그림은 팔레트에 묶이지 않는다. 투명에 가까운 칸·겹치는 칸은 빼고,
    /// 색이 하나뿐인 팔레트(스크립트로 만든 파일의 기본 팔레트 — 256칸 모두 검정)는 들이지 않는다.
    /// </summary>
    [Fact]
    public void Rgba_KeepsTheFilePaletteAsTheDocumentColorList()
    {
        var result = Import("blend-alpha");
        Assert.Equal(
            [new Color32(0, 0, 0), new Color32(255, 255, 255), new Color32(200, 60, 60), new Color32(60, 160, 220), new Color32(60, 160, 220), new Color32(10, 20, 30, 40)],
            result.Source.Palette);
        var p = result.Project;
        Assert.Equal(ColorMode.Rgba, p.ColorMode);
        Assert.Equal([new Color32(0, 0, 0), new Color32(255, 255, 255), new Color32(200, 60, 60), new Color32(60, 160, 220)], p.Palette);

        var plain = Import("layers");
        Assert.Equal(256, plain.Source.Palette.Count);
        Assert.Single(plain.Source.Palette.Distinct());
        Assert.Equal((ColorMode.Rgba, 0), (plain.Project.ColorMode, plain.Project.Palette.Count));
    }

    [Fact]
    public void ZIndex_IsKeptInTheSourceAndReported()
    {
        var result = Import("zindex");
        Assert.Equal([2, 0], result.Source.Frames[0].Cels.Select(c => c.ZIndex));
        Assert.Equal([CoreStrings.Aseprite_Warn_ZIndex], result.Warnings);
    }
}
