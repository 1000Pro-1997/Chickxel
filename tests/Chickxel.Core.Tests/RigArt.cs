using System.Numerics;
using Chickxel.Core.Model;

namespace Chickxel.Core.Tests;

/// <summary>뼈 심기 시험 그림: 캡슐·타원으로 그린 옆모습(오른쪽 보기).</summary>
internal static class RigArt
{
    public static Color32 C(string h) { Color32.TryParseHex(h, out var c); return c; }
    sealed class Pen(int w, int h, float s)
    {
        public readonly PixelImage I = new(w, h);
        public void Cap(Color32 c, float r0, float r1, params float[] xy)
        {
            int n = xy.Length / 2;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                var p = new Vector2((x + .5f) / s, (y + .5f) / s);
                for (int i = 0; i + 1 < n; i++)
                {
                    Vector2 a = new(xy[i * 2], xy[i * 2 + 1]), b = new(xy[i * 2 + 2], xy[i * 2 + 3]), d = b - a;
                    float t = Math.Clamp(Vector2.Dot(p - a, d) / Math.Max(1e-6f, d.LengthSquared()), 0, 1), g = (i + t) / (n - 1);
                    if (Vector2.Distance(p, a + d * t) <= r0 + (r1 - r0) * g) { I.Set(x, y, c); break; }
                }
            }
        }
        public void Ell(Color32 c, float cx, float cy, float rx, float ry)
        {
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            { float dx = ((x + .5f) / s - cx) / rx, dy = ((y + .5f) / s - cy) / ry; if (dx * dx + dy * dy <= 1) I.Set(x, y, c); }
        }
        public void Dot(Color32 c, float x, float y) => I.Set((int)(x * s), (int)(y * s), c);
        public void Recolor(Func<int, int, Color32, Color32> f) { for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { var c = I.Get(x, y); if (c.A > 0) I.Set(x, y, f(x, y, c)); } }
        public void Outline(Color32 c)
        {
            var src = I.Clone();
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                if (src.Get(x, y).A == 0 && (src.Get(x - 1, y).A > 0 || src.Get(x + 1, y).A > 0 || src.Get(x, y - 1).A > 0 || src.Get(x, y + 1).A > 0)) I.Set(x, y, c);
        }
    }
    // 단위 좌표: 폭 64 × 높이 40 큰 고양잇과
    public static PixelImage BigCat(float s, string baseC, string farC, bool fourLegs, string? belly = null, string? stripe = null, string? outline = null, bool stride = false)
    {
        var p = new Pen((int)(66 * s) + 2, (int)(42 * s) + 2, s);
        Color32 b = C(baseC), f = C(farC);
        if (fourLegs)
        {
            if (stride) { p.Cap(f, 3.2f, 1.5f, 17, 20, 22, 27, 19, 32, 24, 37); p.Cap(f, 1.5f, 1.4f, 24, 37.6f, 26.5f, 37.6f); p.Cap(f, 2.6f, 1.4f, 44, 20, 40, 28, 37, 33, 34, 37); p.Cap(f, 1.5f, 1.4f, 34, 37.6f, 36.5f, 37.6f); }
            else { p.Cap(f, 3.2f, 1.5f, 19, 20, 22.5f, 27, 19.5f, 32, 21.5f, 37); p.Cap(f, 1.5f, 1.4f, 21.5f, 37.6f, 24, 37.6f); p.Cap(f, 2.6f, 1.4f, 46, 20, 47.5f, 28, 47.5f, 33, 48, 37); p.Cap(f, 1.5f, 1.4f, 48, 37.6f, 50.5f, 37.6f); }
        }
        p.Cap(b, 1.7f, 1.3f, 12, 16, 7, 18, 4, 23, 4.5f, 28, 2.5f, 31);               // 꼬리
        p.Cap(b, 6.2f, 6.4f, 17, 18, 28, 19.3f, 42, 18.5f);                           // 몸통
        p.Ell(b, 16, 18, 6.5f, 6.8f); p.Ell(b, 43, 18.5f, 6.6f, 7.2f);
        p.Cap(b, 4.6f, 3.8f, 45, 16, 52, 12.5f);                                      // 목
        p.Ell(b, 55, 11.5f, 5.2f, 4.6f); p.Ell(b, 59.3f, 13.3f, 3f, 2.5f);            // 머리·주둥이
        p.Ell(b, 52.6f, 7.3f, 1.6f, 1.9f);                                            // 귀
        if (stride) { p.Cap(b, 4.6f, 1.6f, 15, 20, 15, 27, 10, 32, 8.5f, 37); p.Cap(b, 1.6f, 1.5f, 8.5f, 37.6f, 11.5f, 37.6f); p.Cap(b, 3.1f, 1.5f, 43, 20, 46, 28, 49.5f, 33, 52, 37); p.Cap(b, 1.6f, 1.5f, 52, 37.6f, 54.8f, 37.6f); }
        else { p.Cap(b, 4.6f, 1.6f, 15, 20, 17.5f, 27, 13.5f, 32, 15, 37); p.Cap(b, 1.6f, 1.5f, 15, 37.6f, 18, 37.6f); p.Cap(b, 3.1f, 1.5f, 41.5f, 20, 41, 28, 41.5f, 33, 41.5f, 37); p.Cap(b, 1.6f, 1.5f, 41.5f, 37.6f, 44.5f, 37.6f); }
        if (belly is not null) p.Recolor((x, y, c) => c == b && y / s > 21.5f && y / s < 27 && x / s > 20 && x / s < 46 ? C(belly) : c);
        if (stripe is not null) p.Recolor((x, y, c) => c == b && y / s < 24 && x / s > 10 && x / s < 50 && ((int)(x / s + y / s * .35f) % 5) == 0 ? C(stripe) : c);
        p.Dot(C("#F2D14A"), 57, 11);
        if (outline is not null) p.Outline(C(outline));
        return p.I;
    }
    public static PixelImage Dog16()
    {
        string[] r = [
            "................", "...........oo...", "..........obbo..", "o.........obbeo.", "bo........obbbbo", ".bo.ooooooobbbo.", ".obobbbbbbbbbo..", "..obbbbbbbbbo...", "..obbbbbbbbbo...", "..obbwwwwbbbo...", "..obbooooobbo...", "..obo....obbo...", "..obo....obo....", "..obo....obo....", "..obbo...obbo...", "..oooo...oooo..." ];
        var i = new PixelImage(16, 16);
        for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) i.Set(x, y, r[y][x] switch { 'o' => C("#3A2416"), 'b' => C("#C98A4B"), 'w' => C("#F2DDB8"), 'e' => C("#111111"), _ => default });
        return i;
    }
    // 옆모습 사람(긴 머리 비율): 머리·몸통·팔·다리, 외곽선
    public static PixelImage Hero(float s, bool outline)
    {
        var p = new Pen((int)(30 * s) + 2, (int)(48 * s) + 2, s);
        p.Cap(C("#2F4A78"), 2.6f, 2.1f, 14.5f, 29, 15.5f, 36, 14.5f, 43); p.Cap(C("#5A3A22"), 1.9f, 1.8f, 14.3f, 44.5f, 18.5f, 44.8f);   // 다리·신발
        p.Cap(C("#B8433A"), 4.3f, 3.8f, 14.5f, 18.5f, 14.5f, 29);                                                                       // 윗옷
        p.Cap(C("#F0BE94"), 1.6f, 1.6f, 15, 12, 15, 16);
        p.Ell(C("#F0BE94"), 15.5f, 8, 5.6f, 6); p.Ell(C("#6B3F22"), 13.6f, 5.8f, 5.8f, 5.2f); p.Ell(C("#F0BE94"), 18, 9, 3.4f, 4);
        p.Dot(C("#1B1B26"), 19, 8.3f); p.Dot(C("#1B1B26"), 19, 9.3f);
        p.Cap(C("#933029"), 1.9f, 1.6f, 14, 18.5f, 13.6f, 24, 14.6f, 28); p.Ell(C("#F0BE94"), 15, 29.4f, 1.6f, 1.6f);                     // 팔·손
        if (outline) p.Outline(C("#1E1620"));
        return p.I;
    }
}
