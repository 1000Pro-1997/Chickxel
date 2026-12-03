using System.Drawing;
using System.Globalization;
using System.Text;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.AiDraw;

/// <summary>
/// AI 도구가 그림을 모델에게 보이는 모양: 보기 좋게 키운 PNG(<see cref="Enlarge"/>)와 draw_pixels 줄과 같은 글자 픽셀(<see cref="Rows"/>),
/// 그리고 그 글자 줄을 다시 받을 때 줄 머리 떼기(<see cref="StripRowNumbers"/>).
/// </summary>
public static class AiPixelView
{
    /// <summary>키운 결과 긴 변 최대(넘으면 축소).</summary>
    public const int MaxImageSide = 2048;

    /// <summary>글자 픽셀 범례 글자('.' = 투명은 따로). 색이 이보다 많으면 <see cref="Rows"/>는 null.</summary>
    public const string LegendCodes = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    private static readonly Color32 CheckerLight = new(0xFF, 0xFF, 0xFF);
    private static readonly Color32 CheckerDark = new(0xE4, 0xE4, 0xE4);

    /// <summary>
    /// 그림을 보기 좋게 키운 PNG(base64)와 확대 배율(<c>Scale</c>)·축소 간격(<c>Step</c>, 1 = 축소 없음). 배율 기본값 = 긴 변이 512px를 넘지 않는 가장 큰 정수(16까지),
    /// 아주 크면 정수 배 축소. 투명한 곳은 연회색 체커 위에 그린다.
    /// </summary>
    public static (string Base64Png, int Scale, int Step) Enlarge(PixelImage src, int? requested)
    {
        int w = src.Width, h = src.Height;
        int longSide = Math.Max(w, h), scale = 1, step = 1;
        if (longSide > MaxImageSide) step = (longSide + 1023) / 1024; // 너무 크면 정수 배 축소(가장 가까운 픽셀)
        else scale = Math.Max(1, Math.Min(requested ?? Math.Clamp(512 / longSide, 1, 16), MaxImageSide / longSide));
        int outW = step > 1 ? (w + step - 1) / step : w * scale;
        int outH = step > 1 ? (h + step - 1) / step : h * scale;

        var output = new PixelImage(outW, outH);
        var dst = output.Pixels;
        for (int oy = 0; oy < outH; oy++)
        {
            int sy = step > 1 ? Math.Min(oy * step, h - 1) : oy / scale;
            for (int ox = 0; ox < outW; ox++)
            {
                int sx = step > 1 ? Math.Min(ox * step, w - 1) : ox / scale;
                var c = src.Pixels[sy * w + sx];
                if (c.A == 255) { dst[oy * outW + ox] = c; continue; }
                var bg = (((ox >> 3) + (oy >> 3)) & 1) == 0 ? CheckerLight : CheckerDark;
                dst[oy * outW + ox] = c.A == 0 ? bg : Color32.BlendOver(bg, c);
            }
        }

        using var ms = new MemoryStream();
        PngIO.Save(output, ms);
        return (Convert.ToBase64String(ms.GetBuffer(), 0, (int)ms.Length), scale, step);
    }

    /// <summary>
    /// 영역의 픽셀을 draw_pixels 모양 글로: "legend:" 줄들(<c>A = #RRGGBB</c>, 투명 = '.'), "rows:" 아래 x 눈금 줄(백·십·일의 자리, 캔버스 좌표)과
    /// 줄마다 "y|" 머리 + 픽셀 글자. 색이 <see cref="LegendCodes"/>보다 많으면 null. 눈금은 AI가 넓은 그림에서 칸을 세다 틀리는 것을 줄인다(측정: 측정/2026-11-14-AI-픽셀-표현.md).
    /// <paramref name="origin"/> = <paramref name="src"/>의 (0,0) 픽셀이 놓인 좌표(<paramref name="r"/>·눈금은 그 좌표계).
    /// </summary>
    public static string? Rows(PixelImage src, Rectangle r, Point origin)
    {
        var codes = new Dictionary<Color32, char>();
        var legend = new List<(char Code, Color32 Color)>();
        bool anyTransparent = false;
        var rows = new string[r.Height];
        var chars = new char[r.Width];
        for (int y = 0; y < r.Height; y++)
        {
            for (int x = 0; x < r.Width; x++)
            {
                var c = src.Get(r.X + x - origin.X, r.Y + y - origin.Y);
                if (c.A == 0)
                {
                    chars[x] = '.';
                    anyTransparent = true;
                    continue;
                }
                if (!codes.TryGetValue(c, out var code))
                {
                    if (codes.Count >= LegendCodes.Length) return null;
                    code = LegendCodes[codes.Count];
                    codes[c] = code;
                    legend.Add((code, c));
                }
                chars[x] = code;
            }
            rows[y] = new string(chars);
        }

        var sb = new StringBuilder();
        sb.Append("legend:\n");
        foreach (var (code, color) in legend) sb.Append(code).Append(" = ").Append(color.ToHex()).Append('\n');
        if (anyTransparent) sb.Append(". = transparent\n");
        sb.Append("rows:\n");
        int lastX = r.X + r.Width - 1, lastY = r.Y + r.Height - 1;
        int pad = Math.Max(lastY.ToString(CultureInfo.InvariantCulture).Length, r.Y.ToString(CultureInfo.InvariantCulture).Length);
        // 음수 x(타일 좌표의 기준 칸 왼쪽)는 부호 줄('-') + 절댓값 자리 줄로 적는다.
        if (r.X < 0)
        {
            sb.Append(' ', pad + 1);
            for (int x = r.X; x <= lastX; x++) sb.Append(x < 0 ? '-' : ' ');
            sb.Append('\n');
        }
        int widest = Math.Max(Math.Abs(r.X), Math.Abs(lastX));
        foreach (int place in widest >= 100 ? new[] { 100, 10, 1 } : widest >= 10 ? new[] { 10, 1 } : new[] { 1 })
        {
            sb.Append(' ', pad + 1);
            for (int x = r.X; x <= lastX; x++) sb.Append((char)('0' + Math.Abs(x) / place % 10));
            sb.Append('\n');
        }
        for (int y = 0; y < rows.Length; y++)
            sb.Append((r.Y + y).ToString(CultureInfo.InvariantCulture).PadLeft(pad)).Append('|').Append(rows[y]).Append('\n');
        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>
    /// <see cref="Rows"/> 글을 그대로 옮긴 줄("12|AAB.")이면 앞의 "y|"를 뗀다. 모든 줄이 그 모양이고 '|'가 범례 글자가 아닐 때만
    /// (<paramref name="barIsLegendCode"/>가 false) — 그 밖에는 손대지 않는다.
    /// </summary>
    public static void StripRowNumbers(string[] rows, bool barIsLegendCode)
    {
        if (rows.Length == 0 || barIsLegendCode) return;
        var bars = new int[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            int j = 0;
            while (j < rows[i].Length && rows[i][j] == ' ') j++;
            if (j < rows[i].Length && rows[i][j] == '-') j++;
            int digits = j;
            while (j < rows[i].Length && char.IsAsciiDigit(rows[i][j])) j++;
            if (j == digits || j >= rows[i].Length || rows[i][j] != '|') return;
            bars[i] = j;
        }
        for (int i = 0; i < rows.Length; i++) rows[i] = rows[i][(bars[i] + 1)..];
    }
}
