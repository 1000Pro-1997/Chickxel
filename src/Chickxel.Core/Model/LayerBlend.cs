namespace Chickxel.Core.Model;

/// <summary>
/// 레이어 블렌드 모드: 레이어 그림(위 색 Cs)이 그 아래 합성 결과(바탕 색 Cb)와 섞이는 식. W3C Compositing and Blending Level 1(= PDF 블렌드 모드,
/// Aseprite·Photoshop과 같은 식)이고, <see cref="Addition"/>·<see cref="Subtract"/>·<see cref="Divide"/>는 Aseprite와 같다. 파일에는 이름으로 적는다.
/// </summary>
public enum LayerBlendMode
{
    /// <summary>그대로 덮는다(Cs).</summary>
    Normal,
    /// <summary>곱하기: Cb × Cs(늘 어두워짐).</summary>
    Multiply,
    /// <summary>스크린: Cb + Cs − Cb × Cs(늘 밝아짐).</summary>
    Screen,
    /// <summary>오버레이: 바탕이 어두우면 곱하기, 밝으면 스크린(<see cref="HardLight"/>의 위·아래를 바꾼 것).</summary>
    Overlay,
    /// <summary>어둡게: min(Cb, Cs).</summary>
    Darken,
    /// <summary>밝게: max(Cb, Cs).</summary>
    Lighten,
    /// <summary>색상 닷지: Cb ÷ (1 − Cs).</summary>
    ColorDodge,
    /// <summary>색상 번: 1 − (1 − Cb) ÷ Cs.</summary>
    ColorBurn,
    /// <summary>하드 라이트: 위 색이 어두우면 곱하기, 밝으면 스크린.</summary>
    HardLight,
    /// <summary>소프트 라이트(W3C 식).</summary>
    SoftLight,
    /// <summary>차이: |Cb − Cs|.</summary>
    Difference,
    /// <summary>제외: Cb + Cs − 2 × Cb × Cs.</summary>
    Exclusion,
    /// <summary>더하기(선형 닷지): min(1, Cb + Cs).</summary>
    Addition,
    /// <summary>빼기: max(0, Cb − Cs).</summary>
    Subtract,
    /// <summary>나누기: Cb ÷ Cs(바탕이 0이면 0).</summary>
    Divide,
    /// <summary>색조: 위 색의 색조, 바탕의 채도·밝기.</summary>
    Hue,
    /// <summary>채도: 위 색의 채도, 바탕의 색조·밝기.</summary>
    Saturation,
    /// <summary>색: 위 색의 색조·채도, 바탕의 밝기.</summary>
    Color,
    /// <summary>밝기: 위 색의 밝기, 바탕의 색조·채도.</summary>
    Luminosity,
}

/// <summary>
/// 블렌드 모드 픽셀 식(straight 알파). 알파 합성은 source-over 그대로이고 색만 모드대로 섞는다:
/// 결과 색 × 결과 알파 = αs(1 − αb)Cs + αb(1 − αs)Cb + αsαb·B(Cb, Cs). 바탕이 투명한 자리는 위 색 그대로다.
/// </summary>
public static class LayerBlend
{
    /// <summary><paramref name="src"/>를 <paramref name="dst"/> 위에 <paramref name="mode"/>로 합성한 색(<see cref="LayerBlendMode.Normal"/>이면 <see cref="Color32.BlendOver"/>와 같다).</summary>
    public static Color32 Over(Color32 dst, Color32 src, LayerBlendMode mode)
    {
        if (mode == LayerBlendMode.Normal || dst.A == 0 || src.A == 0) return Color32.BlendOver(dst, src);
        float sa = src.A / 255f, da = dst.A / 255f;
        float sr = src.R / 255f, sg = src.G / 255f, sb = src.B / 255f;
        float dr = dst.R / 255f, dg = dst.G / 255f, db = dst.B / 255f;
        var (r, g, b) = Mix(mode, dr, dg, db, sr, sg, sb);
        float both = sa * da, onlySrc = sa - both, onlyDst = da - both, oa = sa + onlyDst;
        return new Color32(To8((onlySrc * sr + onlyDst * dr + both * r) / oa), To8((onlySrc * sg + onlyDst * dg + both * g) / oa),
            To8((onlySrc * sb + onlyDst * db + both * b) / oa), To8(oa));
    }

    /// <summary>
    /// 클리핑 합성: <paramref name="dst"/>의 알파는 그대로 두고 색만 <paramref name="src"/> 쪽으로 그 알파만큼 옮긴다(색 = Cb + αs(B(Cb, Cs) − Cb)).
    /// 바탕이 투명한 자리에는 그리지 않는다.
    /// </summary>
    public static Color32 Atop(Color32 dst, Color32 src, LayerBlendMode mode)
    {
        if (dst.A == 0 || src.A == 0) return dst;
        float sa = src.A / 255f;
        float sr = src.R / 255f, sg = src.G / 255f, sb = src.B / 255f;
        float dr = dst.R / 255f, dg = dst.G / 255f, db = dst.B / 255f;
        var (r, g, b) = mode == LayerBlendMode.Normal ? (sr, sg, sb) : Mix(mode, dr, dg, db, sr, sg, sb);
        return new Color32(To8(dr + (r - dr) * sa), To8(dg + (g - dg) * sa), To8(db + (b - db) * sa), dst.A);
    }

    private static byte To8(float v) => (byte)Math.Clamp(MathF.Round(v * 255f), 0, 255);

    /// <summary>B(Cb, Cs): 바탕 색 (<paramref name="dr"/>, <paramref name="dg"/>, <paramref name="db"/>)과 위 색을 섞은 색(모두 0~1).</summary>
    private static (float R, float G, float B) Mix(LayerBlendMode mode, float dr, float dg, float db, float sr, float sg, float sb) => mode switch
    {
        LayerBlendMode.Hue => SetLum(SetSat(sr, sg, sb, Sat(dr, dg, db)), Lum(dr, dg, db)),
        LayerBlendMode.Saturation => SetLum(SetSat(dr, dg, db, Sat(sr, sg, sb)), Lum(dr, dg, db)),
        LayerBlendMode.Color => SetLum((sr, sg, sb), Lum(dr, dg, db)),
        LayerBlendMode.Luminosity => SetLum((dr, dg, db), Lum(sr, sg, sb)),
        _ => (Channel(mode, dr, sr), Channel(mode, dg, sg), Channel(mode, db, sb)),
    };

    /// <summary>채널마다 따로 셈하는 모드의 B(cb, cs).</summary>
    private static float Channel(LayerBlendMode mode, float b, float s) => mode switch
    {
        LayerBlendMode.Multiply => b * s,
        LayerBlendMode.Screen => b + s - b * s,
        LayerBlendMode.Overlay => HardLight(s, b),
        LayerBlendMode.Darken => MathF.Min(b, s),
        LayerBlendMode.Lighten => MathF.Max(b, s),
        LayerBlendMode.ColorDodge => b <= 0 ? 0 : s >= 1 ? 1 : MathF.Min(1, b / (1 - s)),
        LayerBlendMode.ColorBurn => b >= 1 ? 1 : s <= 0 ? 0 : 1 - MathF.Min(1, (1 - b) / s),
        LayerBlendMode.HardLight => HardLight(b, s),
        LayerBlendMode.SoftLight => s <= 0.5f
            ? b - (1 - 2 * s) * b * (1 - b)
            : b + (2 * s - 1) * ((b <= 0.25f ? ((16 * b - 12) * b + 4) * b : MathF.Sqrt(b)) - b),
        LayerBlendMode.Difference => MathF.Abs(b - s),
        LayerBlendMode.Exclusion => b + s - 2 * b * s,
        LayerBlendMode.Addition => MathF.Min(1, b + s),
        LayerBlendMode.Subtract => MathF.Max(0, b - s),
        LayerBlendMode.Divide => b <= 0 ? 0 : b >= s ? 1 : b / s,
        _ => s,
    };

    private static float HardLight(float b, float s) => s <= 0.5f ? b * (2 * s) : b + (2 * s - 1) - b * (2 * s - 1);

    private static float Lum(float r, float g, float b) => 0.3f * r + 0.59f * g + 0.11f * b;

    private static float Sat(float r, float g, float b) => MathF.Max(r, MathF.Max(g, b)) - MathF.Min(r, MathF.Min(g, b));

    /// <summary>밝기를 <paramref name="lum"/>으로 맞추고 0~1을 벗어난 채널은 밝기를 지킨 채 안으로 당긴다(사양의 SetLum·ClipColor).</summary>
    private static (float R, float G, float B) SetLum((float R, float G, float B) c, float lum)
    {
        float d = lum - Lum(c.R, c.G, c.B);
        float r = c.R + d, g = c.G + d, b = c.B + d;
        float l = Lum(r, g, b), min = MathF.Min(r, MathF.Min(g, b)), max = MathF.Max(r, MathF.Max(g, b));
        if (min < 0)
        {
            float k = l / (l - min);
            (r, g, b) = (l + (r - l) * k, l + (g - l) * k, l + (b - l) * k);
        }
        if (max > 1)
        {
            float k = (1 - l) / (max - l);
            (r, g, b) = (l + (r - l) * k, l + (g - l) * k, l + (b - l) * k);
        }
        return (r, g, b);
    }

    /// <summary>색조는 두고 채도만 <paramref name="sat"/>으로(사양의 SetSat: 가장 큰 채널 = sat, 가장 작은 채널 = 0, 가운데는 비례).</summary>
    private static (float R, float G, float B) SetSat(float r, float g, float b, float sat)
    {
        float max = MathF.Max(r, MathF.Max(g, b)), min = MathF.Min(r, MathF.Min(g, b));
        if (max <= min) return (0, 0, 0);
        float k = sat / (max - min);
        return ((r - min) * k, (g - min) * k, (b - min) * k);
    }
}

/// <summary>
/// 레이어 하나의 겹치기 설정 한 벌(블렌드 모드·아래 레이어에 클리핑·마스크 레이어·불투명도). 설정 창이 고르는 동안의 미리보기와 되돌리기에 주고받는다
/// (<see cref="SpriteProject.PreviewLayerBlending"/>).
/// </summary>
public readonly record struct LayerBlending(LayerBlendMode Mode, bool Clip, bool Mask, byte Opacity)
{
    public static LayerBlending Of(Layer layer) => new(layer.BlendMode, layer.ClipToBelow, layer.IsMask, layer.Opacity);

    internal void ApplyTo(Layer layer)
    {
        layer.BlendMode = Mode;
        layer.ClipToBelow = Clip;
        layer.IsMask = Mask;
        layer.Opacity = Opacity;
    }
}
