using System.Buffers.Binary;
using System.IO.Compression;
using Chickxel.Core.Effects;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>인덱스 PNG 쓰기·팔레트 읽기와 인덱스 색 모드 문서의 내보내기·팔레트 PNG 열기.</summary>
public class IndexedPngTests
{
    private static readonly Color32 Red = new(255, 0, 0), Green = new(0, 255, 0), Blue = new(0, 0, 255);

    /// <summary>서로 다른 불투명 색 <paramref name="count"/>개.</summary>
    private static Color32[] Palette(int count)
        => [.. Enumerable.Range(0, count).Select(i => new Color32((byte)(i * 37), (byte)(255 - i), (byte)(i * 101 + 7)))];

    /// <summary>팔레트 색을 고루 쓰는 그림(가로가 8의 배수가 아니라 줄 끝 비트 채움도 지난다). <paramref name="holes"/>면 투명 픽셀도.</summary>
    private static PixelImage Picture(Color32[] palette, bool holes, int w = 13, int h = 7)
    {
        var image = new PixelImage(w, h);
        for (int i = 0; i < image.Pixels.Length; i++)
            image.Pixels[i] = holes && i % 5 == 3 ? default : palette[(i * 7 + i / w) % palette.Length];
        return image;
    }

    private static (int BitDepth, int ColorType) Header(byte[] png) => (png[24], png[25]);

    /// <summary>PNG의 덩어리 종류 차례.</summary>
    private static List<string> Chunks(byte[] png)
    {
        var list = new List<string>();
        for (int at = 8; at + 8 <= png.Length;)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
            list.Add(System.Text.Encoding.ASCII.GetString(png, at + 4, 4));
            at += 12 + length;
        }
        return list;
    }

    [Theory]
    [InlineData(1, false, 1)]
    [InlineData(2, false, 1)]
    [InlineData(1, true, 1)]
    [InlineData(2, true, 2)]   // 2색 + 투명 = 3칸
    [InlineData(3, false, 2)]
    [InlineData(4, false, 2)]
    [InlineData(4, true, 4)]   // 5칸
    [InlineData(5, false, 4)]
    [InlineData(15, true, 4)]  // 16칸
    [InlineData(16, false, 4)]
    [InlineData(16, true, 8)]  // 17칸
    [InlineData(17, false, 8)]
    [InlineData(255, true, 8)] // 256칸
    [InlineData(256, false, 8)]
    public void SaveIndexed_RoundTrips_WithTheSmallestBitDepth(int colors, bool holes, int depth)
    {
        var palette = Palette(colors);
        var image = Picture(palette, holes);
        using var ms = new MemoryStream();

        var info = PngIO.SaveIndexed(image, palette, ms);

        var png = ms.ToArray();
        Assert.Equal((depth, 3), Header(png));
        Assert.Equal(new IndexedPngInfo(depth, colors + (holes ? 1 : 0), holes, 0), info);
        Assert.Equal(holes ? ["IHDR", "PLTE", "tRNS", "IDAT", "IEND"] : ["IHDR", "PLTE", "IDAT", "IEND"], Chunks(png));
        // 다시 읽으면 같은 그림
        Assert.Equal(image.Pixels, PngIO.Load(new MemoryStream(png)).Pixels);
        // PLTE는 팔레트 칸 차례 그대로, 투명 칸은 맨 뒤(tRNS 알파 0)
        var read = PngIO.ReadPalette(new MemoryStream(png))!;
        Assert.Equal(palette, read[..colors]);
        if (holes) Assert.Equal(0, read[colors].A);
        Assert.Equal(colors + (holes ? 1 : 0), read.Length);
    }

    [Fact]
    public void SaveIndexed_SnapsOffPaletteAndSemiTransparentPixels()
    {
        var image = new PixelImage(4, 1);
        image[0, 0] = new Color32(250, 10, 10);       // 팔레트 밖 → 빨강
        image[1, 0] = Blue.WithAlpha(200);            // 반투명 → 불투명 파랑
        image[2, 0] = Green.WithAlpha(40);            // 문턱 아래 → 투명
        image[3, 0] = Green;
        using var ms = new MemoryStream();

        var info = PngIO.SaveIndexed(image, [Red, Green, Blue], ms);

        Assert.Equal(3, info.Snapped);
        Assert.True(info.Transparent);
        Assert.Equal([Red, Blue, default, Green], PngIO.Load(new MemoryStream(ms.ToArray())).Pixels);
    }

    [Fact]
    public void SaveIndexed_FullPaletteWithTransparency_HasNoRoom()
    {
        var palette = Palette(256);
        Assert.Throws<InvalidOperationException>(() => PngIO.SaveIndexed(Picture(palette, holes: true), palette, new MemoryStream()));
        Assert.Throws<ArgumentException>(() => PngIO.SaveIndexed(new PixelImage(1, 1), [], new MemoryStream()));
        Assert.Throws<ArgumentException>(() => PngIO.SaveIndexed(new PixelImage(1, 1), Palette(256).Append(new Color32(1, 1, 1)).ToArray(), new MemoryStream()));
    }

    [Fact]
    public void SaveIndexed_ToPath_ReplacesTheFile()
    {
        using var tmp = new TempDir();
        var path = tmp.File("a.png");
        File.WriteAllText(path, "old");
        PngIO.SaveIndexed(Picture([Red, Green], holes: false), [Red, Green], path);
        Assert.Equal((1, 3), Header(File.ReadAllBytes(path)));
        Assert.Equal([Red, Green], PngIO.ReadPalette(path));
        Assert.Single(Directory.GetFiles(tmp.Path));
    }

    // ───────────── 팔레트 읽기 ─────────────

    private static byte[] Chunk(string type, byte[] data, int? declaredLength = null)
    {
        var bytes = new byte[12 + data.Length];
        BinaryPrimitives.WriteInt32BigEndian(bytes, declaredLength ?? data.Length);
        System.Text.Encoding.ASCII.GetBytes(type, bytes.AsSpan(4));
        data.CopyTo(bytes, 8);
        return bytes; // CRC는 읽을 때 보지 않는다
    }

    private static byte[] Png(int colorType, params byte[][] chunks)
    {
        var ihdr = new byte[13];
        ihdr[3] = 1;
        ihdr[7] = 1;
        ihdr[8] = 8;
        ihdr[9] = (byte)colorType;
        return [137, 80, 78, 71, 13, 10, 26, 10, .. Chunk("IHDR", ihdr), .. chunks.SelectMany(c => c)];
    }

    [Fact]
    public void ReadPalette_ReturnsNullForNonPalettePng_AndReadsAlpha()
    {
        using var rgba = new MemoryStream();
        PngIO.Save(TestUtil.RandomImage(3, 3), rgba);
        rgba.Position = 0;
        Assert.Null(PngIO.ReadPalette(rgba));

        var png = Png(3, Chunk("gAMA", new byte[4]), Chunk("PLTE", [1, 2, 3, 4, 5, 6, 7, 8, 9]), Chunk("tRNS", [0, 128]), Chunk("IDAT", [0]));
        Assert.Equal([new Color32(1, 2, 3, 0), new Color32(4, 5, 6, 128), new Color32(7, 8, 9)], PngIO.ReadPalette(new MemoryStream(png)));
    }

    [Fact]
    public void ReadPalette_RejectsBadInput_WithoutTrustingDeclaredSizes()
    {
        Assert.Throws<InvalidDataException>(() => PngIO.ReadPalette(new MemoryStream([1, 2, 3, 4, 5, 6, 7, 8])));
        Assert.Throws<InvalidDataException>(() => PngIO.ReadPalette(new MemoryStream(Png(3, Chunk("IDAT", [0])))));           // 팔레트 없음
        Assert.Throws<InvalidDataException>(() => PngIO.ReadPalette(new MemoryStream(Png(3, Chunk("PLTE", [1, 2, 3, 4])))));  // 3의 배수가 아님
        Assert.Throws<InvalidDataException>(() => PngIO.ReadPalette(new MemoryStream(Png(3, Chunk("PLTE", new byte[257 * 3])))));
        Assert.Throws<InvalidDataException>(() => PngIO.ReadPalette(new MemoryStream(Png(3, Chunk("PLTE", [1, 2, 3]), Chunk("tRNS", new byte[257])))));
        // 선언된 길이가 터무니없이 큰 덩어리: 그만큼 할당하지 않고 바로 거절한다
        Assert.Throws<InvalidDataException>(() => PngIO.ReadPalette(new MemoryStream(Png(3, Chunk("PLTE", [1, 2, 3], declaredLength: int.MaxValue)))));
        Assert.Throws<InvalidDataException>(() => PngIO.ReadPalette(new MemoryStream(Png(3, Chunk("PLTE", [1, 2, 3], declaredLength: -5)))));
        // 중간에 끝난 파일
        Assert.Throws<InvalidDataException>(() => PngIO.ReadPalette(new MemoryStream(Png(3, Chunk("PLTE", [1, 2, 3, 4, 5, 6])[..12]))));
    }

    // ───────────── 팔레트 PNG 열기 ─────────────

    [Fact]
    public void OpeningPalettePng_StartsIndexedWithItsPalette()
    {
        using var tmp = new TempDir();
        var path = tmp.File("pal.png");
        var palette = new[] { Blue, Red, new Color32(9, 9, 9), Green }; // 쓰지 않는 칸(9,9,9)도 팔레트에 남는다
        var image = new PixelImage(4, 2);
        image[0, 0] = Red;
        image[1, 0] = Green;
        image[3, 1] = Blue;
        PngIO.SaveIndexed(image, palette, path);

        var result = ProjectImport.Open(path, null);

        var p = result.Project;
        Assert.True(result.Imported);
        Assert.Equal(ColorMode.Indexed, p.ColorMode);
        Assert.Equal(palette, p.Palette); // 맨 뒤 투명 칸은 뺌
        Assert.Equal(image.Pixels, p.GetCel(0, 0)!.Pixels);
        Assert.False(p.IsDirty);
        Assert.False(p.History.CanUndo);
        IndexedAssert.Holds(p);
        // 팔레트 색을 바꾸면 그림이 따라 바뀐다
        p.SetPaletteColor(1, new Color32(200, 100, 0));
        Assert.Equal(new Color32(200, 100, 0), p.GetCel(0, 0)![0, 0]);

        // RGBA PNG는 그대로 RGB 문서
        var rgbaPath = tmp.File("rgba.png");
        PngIO.Save(image, rgbaPath);
        var rgba = ProjectImport.Open(rgbaPath, null).Project;
        Assert.Equal(ColorMode.Rgba, rgba.ColorMode);
        Assert.Empty(rgba.Palette);
    }

    // ───────────── 내보내기 ─────────────

    /// <summary>빨강·초록·파랑 팔레트의 2프레임 인덱스 문서(시트는 저장할 때 내보냄).</summary>
    private static SpriteProject IndexedDoc()
    {
        var p = new SpriteProject(4, 4);
        p.ConvertToIndexed([Red, Green, Blue]);
        p.SetCel(0, 0, Filled(Red, Green));
        p.AddFrame();
        p.SetCel(0, 1, Filled(Blue, Green));
        return p;

        static PixelImage Filled(Color32 a, Color32 b)
        {
            var image = new PixelImage(4, 4);
            image[1, 1] = a;
            image[2, 1] = a;
            image[1, 2] = b;
            return image;
        }
    }

    [Fact]
    public void SheetExport_WritesIndexedPng_ByDefault_AndRgbaWhenTurnedOff()
    {
        using var tmp = new TempDir();
        var path = tmp.File("hero.chickxel");
        var p = IndexedDoc();
        Assert.True(p.Export.IndexedPng);
        Assert.Equal(p.Palette, ProjectExport.IndexedPngPalette(p));

        ProjectIO.SaveWithExport(p, null, path);

        var sheet = tmp.File("hero.png");
        var bytes = File.ReadAllBytes(sheet);
        Assert.Equal((2, 3), Header(bytes)); // 3색 + 투명 = 4칸 → 2비트
        Assert.Equal([Red, Green, Blue, default], PngIO.ReadPalette(sheet));
        var indexedPixels = PngIO.Load(sheet).Pixels;

        // 설정은 파일에 남고(끈 것만 적음), 끄면 같은 그림의 RGBA PNG
        Assert.True(ProjectIO.Load(path, null).Export.IndexedPng);
        p.Edit("설정", ProjectChange.Settings, () => p.Export.IndexedPng = false);
        Assert.Null(ProjectExport.IndexedPngPalette(p));
        ProjectIO.SaveWithExport(p, null, path);
        Assert.Equal((8, 6), Header(File.ReadAllBytes(sheet)));
        Assert.Equal(indexedPixels, PngIO.Load(sheet).Pixels);
        Assert.False(ProjectIO.Load(path, null).Export.IndexedPng);
        p.Undo();
        Assert.True(p.Export.IndexedPng);

        // RGB 문서·JPG·색 바꾸기용 내보내기는 인덱스 PNG가 아니다
        p.Edit("설정", ProjectChange.Settings, () => p.Export.TintBase = true);
        Assert.Null(ProjectExport.IndexedPngPalette(p));
        p.Undo();
        p.Edit("설정", ProjectChange.Settings, () => p.Export.ImageFormat = ExportImageFormat.Tga);
        Assert.Null(ProjectExport.IndexedPngPalette(p));
        p.Undo();
        p.ConvertToRgba();
        Assert.Null(ProjectExport.IndexedPngPalette(p));
        ProjectIO.SaveWithExport(p, null, path);
        Assert.Equal((8, 6), Header(File.ReadAllBytes(sheet)));
    }

    [Fact]
    public void SheetExport_SnapsColorsMadeByEffects_AndTheCheckReportsThem()
    {
        using var tmp = new TempDir();
        var path = tmp.File("fx.chickxel");
        var p = IndexedDoc();
        var purple = new Color32(120, 0, 130);
        p.SetLayerEffects(0, [new OutlineEffect { Color = purple, Diagonal = true }]);
        IndexedAssert.Holds(p); // 효과는 저장된 픽셀을 바꾸지 않는다
        Assert.Contains(purple, p.Flatten(0).Pixels);

        var frames = Enumerable.Range(0, p.Frames.Count).Select(f => p.Flatten(f)).ToList();
        var check = ProjectExport.CheckIndexedPng(frames, p.Palette);
        Assert.Equal(frames.Sum(f => f.Pixels.Count(c => c == purple)), check.Snapped);
        Assert.False(check.NoRoom);
        Assert.Equal(new IndexedPngCheck(0, false), ProjectExport.CheckIndexedPng([p.GetCel(0, 0)!], p.Palette));

        ProjectIO.SaveWithExport(p, null, path);

        var sheet = PngIO.Load(tmp.File("fx.png"));
        Assert.Equal((2, 3), Header(File.ReadAllBytes(tmp.File("fx.png"))));
        Assert.DoesNotContain(purple, sheet.Pixels);
        Assert.All(sheet.Pixels, c => Assert.True(c.A == 0 || p.Palette.Contains(c)));
    }

    [Fact]
    public void CheckIndexedPng_ReportsNoRoom_AndTheFileFallsBackToRgba()
    {
        using var tmp = new TempDir();
        var palette = Palette(256);
        var holes = Picture(palette, holes: true);
        Assert.True(ProjectExport.CheckIndexedPng([holes], palette).NoRoom);
        Assert.False(ProjectExport.CheckIndexedPng([Picture(palette, holes: false)], palette).NoRoom);

        var path = tmp.File("full_001.png");
        AnimationExportWriter.SaveFramePng(holes, path, palette);
        Assert.Equal((8, 6), Header(File.ReadAllBytes(path)));
        Assert.Equal(holes.Pixels, PngIO.Load(path).Pixels);
    }

    [Fact]
    public void FramePngs_AndGif_UseTheDocumentPalette()
    {
        using var tmp = new TempDir();
        var path = tmp.File("hero.chickxel");
        var p = IndexedDoc();
        p.Edit("목록", ProjectChange.Settings, () =>
        {
            p.Export.ExportOnSave = false;
            p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport { Format = AnimationExportFormat.FramePngs, Path = "frames", OnSave = true }));
            p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport { Format = AnimationExportFormat.FramePngs, Path = "rgba", OnSave = true, IndexedPng = false }));
            p.Export.Entries.Add(ExportEntry.ForAnimation(new AnimationExport { Format = AnimationExportFormat.Gif, Path = "hero.gif", OnSave = true }));
        });

        ProjectIO.SaveWithExport(p, null, path);

        for (int f = 0; f < 2; f++)
        {
            var indexed = tmp.File($"frames/hero_{f + 1:000}.png");
            Assert.Equal((2, 3), Header(File.ReadAllBytes(indexed)));
            Assert.Equal([Red, Green, Blue, default], PngIO.ReadPalette(indexed));
            Assert.Equal(p.Flatten(f).Pixels, PngIO.Load(indexed).Pixels);
            Assert.Equal((8, 6), Header(File.ReadAllBytes(tmp.File($"rgba/hero_{f + 1:000}.png"))));
        }
        // 끈 설정은 파일에 남는다
        var loaded = ProjectIO.Load(path, null).Export.Animations.ToList();
        Assert.Equal([true, false, true], loaded.Select(a => a.IndexedPng));

        // GIF 전역 팔레트: 0번 투명, 그 뒤로 문서 팔레트 칸 차례(정렬하지 않음)
        var gif = File.ReadAllBytes(tmp.File("hero.gif"));
        Assert.True((gif[10] & 0x80) != 0);
        Assert.Equal(4, 1 << ((gif[10] & 7) + 1));
        Assert.Equal(new byte[] { 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255 }, gif[13..25]);
        var decoded = GifReader.Read(new MemoryStream(gif));
        Assert.Equal(p.Flatten(1).Pixels, decoded.Images[1].Pixels);
    }

    [Fact]
    public void Gif_WithDocumentPalette_MapsOtherColorsToTheNearestEntry()
    {
        var image = new PixelImage(2, 1);
        image[0, 0] = new Color32(240, 20, 20);
        image[1, 0] = Blue;
        using var ms = new MemoryStream();

        var info = GifWriter.Write([new GifFrame(image, 100)], ms, new GifOptions { Palette = [Blue, Green, Red] });

        Assert.Equal((3, true, false), (info.Colors, info.ExactPalette, info.Transparent));
        var gif = ms.ToArray();
        Assert.Equal(new byte[] { 0, 0, 255, 0, 255, 0, 255, 0, 0 }, gif[13..22]); // 투명이 없으면 0번부터 팔레트
        Assert.Equal([Red, Blue], GifReader.Read(new MemoryStream(gif)).Images[0].Pixels);

        // 팔레트가 없으면 예전과 같다(그림의 색을 정렬한 팔레트)
        using var plain = new MemoryStream();
        Assert.Equal(2, GifWriter.Write([new GifFrame(image, 100)], plain, new GifOptions()).Colors);
    }
}
