using System.Drawing;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Edit;

/// <summary>
/// 색 바꾸기용 그림(게임 엔진에서 스프라이트 색을 곱해 칠하는 바탕): 픽셀마다 빛의 밝기만 남긴 흰색~검정 명암으로 바꾸고, 한 묶음(같이 칠할 스프라이트들)에서
/// 가장 밝은 픽셀이 흰색이 되게 늘린다. Unity SpriteRenderer.color·Godot modulate처럼 색을 곱하면 가장 밝은 곳이 고른 색 그대로, 어두운 곳은 그만큼 어두운 그 색이 된다.
/// <para>
/// 밝기는 선형광 휘도(Rec. 709 — 0.2126 R + 0.7152 G + 0.0722 B, sRGB를 선형으로 풀어서)로 잰다: RGB 평균이나 sRGB 값 그대로보다 사람이 보는 밝기에 맞고(파랑이
/// 노랑보다 어둡게), 엔진이 선형 색 공간에서 곱할 때 원래 명암 비율이 그대로 남는다. 늘린 값은 다시 sRGB로 적는다. 알파는 그대로, 투명 픽셀은 건드리지 않는다.
/// 묶음이 모두 검정이면(밝기 0) 흰색으로 둔다(실루엣 — 고른 색 그대로).
/// </para>
/// </summary>
public static class TintBase
{
    /// <summary>선형 밝기 → sRGB 채널(0~255) 표(65536칸).</summary>
    private static readonly byte[] ToSrgb = BuildToSrgb();

    private static byte[] BuildToSrgb()
    {
        var t = new byte[65536];
        for (int i = 0; i < t.Length; i++)
        {
            double c = i / 65535.0;
            double s = c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055;
            t[i] = (byte)Math.Clamp((int)Math.Round(s * 255), 0, 255);
        }
        return t;
    }

    /// <summary>색의 선형광 휘도(0~1).</summary>
    public static float Luminance(Color32 c) => 0.2126f * OkLab.ToLinear(c.R) + 0.7152f * OkLab.ToLinear(c.G) + 0.0722f * OkLab.ToLinear(c.B);

    /// <summary>그림 전체를 한 묶음으로.</summary>
    public static void Apply(PixelImage image) => Apply([(image, image.Bounds)]);

    /// <summary>
    /// 여러 그림의 여러 영역을 한 묶음으로(가장 밝은 픽셀을 묶음 전체에서 찾음 — 애니메이션 프레임·나눈 파일이 같은 밝기로). 겹친 영역도 한 번만 바꾼다.
    /// </summary>
    public static void Apply(IEnumerable<(PixelImage Image, Rectangle Area)> areas)
    {
        var list = areas.Select(a => (a.Image, Area: Rectangle.Intersect(a.Area, a.Image.Bounds))).Where(a => a.Area.Width > 0 && a.Area.Height > 0).ToList();
        float max = 0;
        foreach (var (image, area) in list)
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++)
                    if (image.Pixels[y * image.Width + x] is { A: > 0 } c) max = Math.Max(max, Luminance(c));
        // 그림마다 바꾼 픽셀 표(겹친 영역을 두 번 늘리지 않게)
        var done = new Dictionary<PixelImage, bool[]>(ReferenceEqualityComparer.Instance);
        foreach (var (image, area) in list)
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++)
                {
                    int i = y * image.Width + x;
                    var c = image.Pixels[i];
                    if (c.A == 0) continue;
                    if (!done.TryGetValue(image, out var mask)) done[image] = mask = new bool[image.Pixels.Length];
                    if (mask[i]) continue;
                    mask[i] = true;
                    float v = max <= 0 ? 1 : Math.Min(1, Luminance(c) / max);
                    byte g = ToSrgb[(int)(v * 65535 + 0.5f)];
                    image.Pixels[i] = new Color32(g, g, g, c.A);
                }
    }
}
