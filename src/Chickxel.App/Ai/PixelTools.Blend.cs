using System.Text.Json.Nodes;
using Chickxel.Core.Model;

namespace Chickxel.App.Ai;

// 레이어 블렌드 모드·클리핑·마스크를 AI 도구가 읽고(get_document) 쓰는(set_layer) 이름.
public sealed partial class PixelTools
{
    /// <summary>블렌드 모드의 도구 이름(<see cref="LayerBlendMode"/> 차례).</summary>
    private static readonly string[] BlendNames =
    [
        "normal", "multiply", "screen", "overlay", "darken", "lighten", "color_dodge", "color_burn", "hard_light", "soft_light", "difference", "exclusion",
        "addition", "subtract", "divide", "hue", "saturation", "color", "luminosity",
    ];

    private static LayerBlendMode? ParseBlend(JsonObject? a)
        => OptEnum(a, "blend", BlendNames) is { } name ? (LayerBlendMode)Array.IndexOf(BlendNames, name) : null;

    /// <summary>레이어 줄에 기본값이 아닌 블렌드 모드·클리핑·마스크를 적는다(<c>blend</c>·<c>clip</c>·<c>mask</c>).</summary>
    private static void AddBlending(JsonObject o, Layer layer)
    {
        if (layer.BlendMode != LayerBlendMode.Normal) o["blend"] = BlendNames[(int)layer.BlendMode];
        if (layer.ClipToBelow) o["clip"] = true;
        if (layer.IsMask) o["mask"] = true;
    }

    /// <summary>set_layer 결과에 붙이는 글(기본값이면 "").</summary>
    private static string BlendingText(Layer layer)
        => (layer.BlendMode != LayerBlendMode.Normal ? $", blend {BlendNames[(int)layer.BlendMode]}" : "") + (layer.ClipToBelow ? ", clip" : "") + (layer.IsMask ? ", mask" : "");
}
