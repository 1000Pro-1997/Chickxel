using Chickxel.App.Localization;
using Chickxel.Core.Model;

namespace Chickxel.App;

/// <summary>레이어 블렌드 모드의 화면 이름·고르는 차례(블렌드·불투명도 창, 타임라인 레이어 줄).</summary>
internal static class LayerBlendUi
{
    /// <summary>모드 목록(고르는 차례 = <see cref="LayerBlendMode"/> 차례).</summary>
    public static readonly LayerBlendMode[] Modes = Enum.GetValues<LayerBlendMode>();

    public static string NameOf(LayerBlendMode mode) => mode switch
    {
        LayerBlendMode.Multiply => UiStrings.Blend_Mode_Multiply,
        LayerBlendMode.Screen => UiStrings.Blend_Mode_Screen,
        LayerBlendMode.Overlay => UiStrings.Blend_Mode_Overlay,
        LayerBlendMode.Darken => UiStrings.Blend_Mode_Darken,
        LayerBlendMode.Lighten => UiStrings.Blend_Mode_Lighten,
        LayerBlendMode.ColorDodge => UiStrings.Blend_Mode_ColorDodge,
        LayerBlendMode.ColorBurn => UiStrings.Blend_Mode_ColorBurn,
        LayerBlendMode.HardLight => UiStrings.Blend_Mode_HardLight,
        LayerBlendMode.SoftLight => UiStrings.Blend_Mode_SoftLight,
        LayerBlendMode.Difference => UiStrings.Blend_Mode_Difference,
        LayerBlendMode.Exclusion => UiStrings.Blend_Mode_Exclusion,
        LayerBlendMode.Addition => UiStrings.Blend_Mode_Addition,
        LayerBlendMode.Subtract => UiStrings.Blend_Mode_Subtract,
        LayerBlendMode.Divide => UiStrings.Blend_Mode_Divide,
        LayerBlendMode.Hue => UiStrings.Blend_Mode_Hue,
        LayerBlendMode.Saturation => UiStrings.Blend_Mode_Saturation,
        LayerBlendMode.Color => UiStrings.Blend_Mode_Color,
        LayerBlendMode.Luminosity => UiStrings.Blend_Mode_Luminosity,
        _ => UiStrings.Blend_Mode_Normal,
    };

    /// <summary>
    /// 레이어 이름 뒤에 붙이는 글: 블렌드 모드(보통이 아닐 때 — 마스크 레이어는 쓰지 않으므로 빼고)와 불투명도(255가 아닐 때, %). 둘 다 기본값이면 "".
    /// </summary>
    public static string TitleSuffix(Layer layer)
    {
        string? mode = layer.BlendMode != LayerBlendMode.Normal && !layer.IsMask ? NameOf(layer.BlendMode) : null;
        string? opacity = layer.Opacity < 255 ? $"{layer.Opacity * 100 / 255}%" : null;
        return mode is null && opacity is null ? "" : $" ({string.Join(", ", new[] { mode, opacity }.Where(s => s is not null))})";
    }
}
