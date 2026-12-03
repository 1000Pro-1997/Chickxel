using System.Drawing;
using Chickxel.Core.AiDraw;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

public class AiPixelViewTests
{
    private static readonly Color32 Red = new(255, 0, 0), Blue = new(0, 0, 255);

    private static PixelImage Decode(string base64) => PngIO.Load(new MemoryStream(Convert.FromBase64String(base64)));

    // ───────────── 키운 PNG ─────────────

    [Fact]
    public void Enlarge_defaults_to_the_largest_scale_keeping_the_long_side_within_512()
    {
        var src = new PixelImage(20, 10);
        src.Set(0, 0, Red);
        var (png, scale, step) = AiPixelView.Enlarge(src, null);
        Assert.Equal(16, scale);
        Assert.Equal(1, step);
        var image = Decode(png);
        Assert.Equal(20 * scale, image.Width);
        Assert.Equal(10 * scale, image.Height);
        // 불투명 픽셀은 배율만큼 그대로 커진다.
        Assert.Equal(Red, image.Get(scale - 1, scale - 1));
    }

    [Fact]
    public void Enlarge_uses_the_requested_scale_but_never_past_the_max_side()
    {
        var src = new PixelImage(300, 100);
        Assert.Equal(4, AiPixelView.Enlarge(new PixelImage(10, 10), 4).Scale);
        Assert.Equal(AiPixelView.MaxImageSide / 300, AiPixelView.Enlarge(src, 16).Scale);
    }

    [Fact]
    public void Enlarge_shrinks_by_an_integer_step_when_the_image_is_too_large()
    {
        var src = new PixelImage(AiPixelView.MaxImageSide + 1, 4);
        var (png, scale, step) = AiPixelView.Enlarge(src, null);
        Assert.Equal(1, scale);
        Assert.Equal(3, step);
        var image = Decode(png);
        Assert.Equal((src.Width + 2) / 3, image.Width);
        Assert.Equal(2, image.Height);
    }

    [Fact]
    public void Enlarge_draws_transparent_pixels_over_a_checkerboard()
    {
        var image = Decode(AiPixelView.Enlarge(new PixelImage(4, 4), 4).Base64Png);
        // 8×8 칸 체커: 왼쪽 위 칸은 흰색, 그 오른쪽 칸은 연회색.
        Assert.Equal(new Color32(0xFF, 0xFF, 0xFF), image.Get(0, 0));
        Assert.Equal(new Color32(0xE4, 0xE4, 0xE4), image.Get(8, 0));
    }

    // ───────────── 글자 픽셀 ─────────────

    [Fact]
    public void Rows_lists_legend_transparency_x_ruler_and_numbered_rows()
    {
        var src = new PixelImage(3, 2);
        src.Set(0, 0, Red);
        src.Set(1, 0, Blue);
        src.Set(2, 1, Red);
        var text = AiPixelView.Rows(src, new Rectangle(0, 0, 3, 2), Point.Empty);
        Assert.Equal("legend:\nA = #FF0000\nB = #0000FF\n. = transparent\nrows:\n  012\n0|AB.\n1|..A", text);
    }

    [Fact]
    public void Rows_writes_tens_rulers_and_sign_line_for_negative_x()
    {
        var src = new PixelImage(1, 1);
        src.Set(0, 0, Red);
        // 그림의 (0,0)이 (-1, 9)에 놓였다: x -1..10, y 9..10 영역.
        var text = AiPixelView.Rows(src, new Rectangle(-1, 9, 12, 2), new Point(-1, 9))!;
        var lines = text.Split('\n');
        Assert.Equal("rows:", lines[3]);
        Assert.Equal("   -" + new string(' ', 11), lines[4]);
        Assert.Equal("   000000000001", lines[5]);
        Assert.Equal("   101234567890", lines[6]);
        Assert.Equal(" 9|A...........", lines[7]);
        Assert.Equal("10|............", lines[8]);
    }

    [Fact]
    public void Rows_returns_null_when_colors_outnumber_the_legend_codes()
    {
        int count = AiPixelView.LegendCodes.Length + 1;
        var src = new PixelImage(count, 1);
        for (int x = 0; x < count; x++) src.Set(x, 0, new Color32((byte)x, 1, 1));
        Assert.Null(AiPixelView.Rows(src, new Rectangle(0, 0, count, 1), Point.Empty));
        Assert.NotNull(AiPixelView.Rows(src, new Rectangle(0, 0, count - 1, 1), Point.Empty));
    }

    [Fact]
    public void StripRowNumbers_removes_row_prefixes_only_when_every_row_has_one()
    {
        string[] rows = [" 9|AB", "10|.A", "-1|B."];
        AiPixelView.StripRowNumbers(rows, barIsLegendCode: false);
        Assert.Equal(new[] { "AB", ".A", "B." }, rows);

        string[] mixed = ["9|AB", "AB"];
        AiPixelView.StripRowNumbers(mixed, barIsLegendCode: false);
        Assert.Equal(new[] { "9|AB", "AB" }, mixed);

        string[] bar = ["1|A"];
        AiPixelView.StripRowNumbers(bar, barIsLegendCode: true);
        Assert.Equal(new[] { "1|A" }, bar);
    }
}
