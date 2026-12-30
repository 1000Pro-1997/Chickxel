#if !MOBILE
using System.Text;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>
/// 터미널에 픽셀 그림을 그린다: 한 글자 칸에 위아래 두 픽셀(반 칸 블록 + 24비트 색). 터미널 폭에 맞게 정수 배로 키우거나 줄인다.
/// 투명한 픽셀은 터미널 바탕 그대로, <c>checker</c>면 어두운 바둑판으로 보인다.
/// </summary>
internal static class TerminalImage
{
    private const string Reset = "\x1b[0m";
    private static readonly Color32 CheckerA = new(38, 38, 44), CheckerB = new(52, 52, 60);

    public static void Write(TextWriter output, PixelImage image, int indent = 0, bool checker = false, int? maxColumns = null, int maxLines = 40)
    {
        foreach (var line in Lines(image, checker, (maxColumns ?? Width() - indent - 1), maxLines))
            output.WriteLine(new string(' ', indent) + line);
    }

    /// <summary>그림을 터미널 줄로(각 줄 끝에서 색을 되돌림).</summary>
    public static List<string> Lines(PixelImage image, bool checker, int maxColumns, int maxLines)
    {
        maxColumns = Math.Max(8, maxColumns);
        int maxRows = Math.Max(2, maxLines) * 2;
        // 키울 배수(정수) 또는 줄일 간격(정수 — 가장 가까운 픽셀을 뽑음)
        int up = Math.Max(1, Math.Min(maxColumns / Math.Max(1, image.Width), maxRows / Math.Max(1, image.Height)));
        int down = Math.Max(1, Math.Max((image.Width + maxColumns - 1) / maxColumns, (image.Height + maxRows - 1) / maxRows));
        if (down > 1) up = 1;
        up = Math.Min(up, 8);
        int width = image.Width * up / down, height = image.Height * up / down;

        Color32? Pixel(int x, int y)
        {
            if (y >= height) return checker ? Checker(x, y) : null;
            var c = image.Get(x * down / up, y * down / up);
            if (c.A < 128) return checker ? Checker(x, y) : null;
            return c;
        }

        Color32 Checker(int x, int y) => ((x / 4 + y / 4) & 1) == 0 ? CheckerA : CheckerB;

        var lines = new List<string>();
        for (int y = 0; y < height; y += 2)
        {
            var line = new StringBuilder();
            for (int x = 0; x < width; x++)
            {
                var top = Pixel(x, y);
                var bottom = Pixel(x, y + 1);
                if (top is { } t && bottom is { } b) line.Append($"\x1b[38;2;{t.R};{t.G};{t.B};48;2;{b.R};{b.G};{b.B}m\u2580");
                else if (top is { } t2) line.Append($"\x1b[49;38;2;{t2.R};{t2.G};{t2.B}m\u2580");
                else if (bottom is { } b2) line.Append($"\x1b[49;38;2;{b2.R};{b2.G};{b2.B}m\u2584");
                else line.Append("\x1b[0m ");
            }
            lines.Add(line.Append(Reset).ToString());
        }
        return lines;
    }

    private static int Width()
    {
        try { return Console.WindowWidth > 0 ? Console.WindowWidth : 80; }
        catch (IOException) { return 80; }
    }
}
#endif
