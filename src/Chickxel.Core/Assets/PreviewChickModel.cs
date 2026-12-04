using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.Core.Assets;

/// <summary>
/// 3D 변형 효과(<c>transform</c>)의 미리보기용 3D 병아리: 미리보기 그림의 불투명 부분을 정면으로 삼아 둥글게 돌린 픽셀 3D 모델(<see cref="PixelModelShape.Round"/>,
/// 깊이 = 너비)을 만들고, 정면 정사영·칸 하나 = 1px·정면에서 오는 빛으로 그린다 — 변형하지 않으면 원래 그림과 같은 크기·같은 자리이고,
/// 돌리면 옆이 드러나며 비스듬한 면은 어두워진다. 그림의 바깥 외곽선(실루엣 가장자리의 어두운 색)은 돌린 옆면을 덮는 두꺼운 테가 되므로
/// 가장 가까운 안쪽 색으로 바꿔 만든다(<see cref="Front"/>). 효과 만들기·효과 상자·패키지 미리보기가 3D 오브젝트 레이어에서처럼 모델을 다시 그리게
/// <see cref="ScriptLayerContext.Model"/>로 넘긴다.
/// </summary>
internal static class PreviewChickModel
{
    /// <summary>같은 그림의 모델을 다시 쓰는 캐시(그림 내용 해시 → 담은 모델). 넘치면 비운다.</summary>
    private static readonly ConcurrentDictionary<string, ModelSource> s_sources = new(StringComparer.Ordinal);
    private const int MaxCached = 64;

    /// <summary>정면에서 오는 빛(주변광 + 세기 = 1 — 정면을 보는 칸은 원래 색 그대로).</summary>
    private const float Ambient = 0.45f, Strength = 0.55f;

    /// <summary>켜진 효과 중 3D 변형을 선언한 스크립트가 있는지 — 있을 때만 모델을 만든다.</summary>
    public static bool Wanted(IReadOnlyList<LayerEffect> effects)
        => effects.Any(e => e is ScriptEffect { Enabled: true } script && Effects.ScriptDefinition.TransformsModel(script));

    /// <summary>
    /// <paramref name="image"/>(효과 원본) 전체 크기로 그리는 3D 병아리. 불투명 픽셀이 없거나 불투명 범위가 <see cref="PixelModel.MaxSize"/>를 넘으면 null(평평한 그림으로 입힘).
    /// 회전 중심은 불투명 범위의 가운데다.
    /// </summary>
    public static ScriptModelLayer? For(PixelImage image)
    {
        var bounds = image.GetOpaqueBounds();
        if (bounds.IsEmpty || bounds.Width > PixelModel.MaxSize || bounds.Height > PixelModel.MaxSize) return null;
        var front = image.Crop(bounds);
        var source = SourceOf(front);
        float w = bounds.Width, h = bounds.Height, d = Depth(front);
        var fit = new ModelBounds(new Vector3(-w / 2, -h / 2, -d / 2), new Vector3(w / 2, h / 2, d / 2));
        int shortSide = Math.Min(image.Width, image.Height);
        var settings = new ModelRenderSettings
        {
            Width = image.Width, Height = image.Height, Yaw = 0, Pitch = 0, Projection = ModelProjection.Orthographic,
            // 월드 1 = 1px(ModelRenderer.ProjectOrthographic: px/단위 = 짧은 변/2 × 확대 / 반지름), 맞춤 가운데 = 불투명 범위 가운데
            Zoom = 2 * fit.Radius / shortSide,
            PanX = (bounds.X + w / 2 - image.Width / 2f) / shortSide, PanY = (bounds.Y + h / 2 - image.Height / 2f) / shortSide,
            LightYaw = 0, LightPitch = 0, Ambient = Ambient, LightStrength = Strength,
            Supersample = 1, OutlineOuter = false,
        };
        // 셀(외곽선 있는 원래 그림)과 모델 그림이 다르므로 변형이 없어도 모델로 그린다 — 칸마다 외곽선이 생겼다 사라지지 않게
        return new ScriptModelLayer(ModelObject.Create(source, settings, fit), ModelTransform.Identity, image.Size, CelIsRender: false);
    }

    /// <summary><see cref="For"/>의 모델을 담은 그리기 문맥(다른 레이어·테두리 없음). 모델을 만들 수 없으면 null.</summary>
    public static ScriptLayerContext? Context(PixelImage image)
        => For(image) is { } model ? new ScriptLayerContext(null, default, new Dictionary<string, LayerNeighbor>(), new Dictionary<string, string[]>(), model) : null;

    private static int Depth(PixelImage front) => Math.Clamp(front.Width, 1, PixelModel.MaxSize);

    private static ModelSource SourceOf(PixelImage front)
    {
        var key = $"{front.Width}x{front.Height}:" + Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(front.Pixels.AsSpan())));
        if (s_sources.TryGetValue(key, out var known)) return known;
        var model = new PixelModel(Front(front), Depth(front)) { Shape = PixelModelShape.Round };
        var source = ModelSource.FromPixelModel(model, "chick");
        if (s_sources.Count >= MaxCached) s_sources.Clear();
        return s_sources.GetOrAdd(key, source);
    }

    /// <summary>
    /// 3D 병아리의 정면 그림: <paramref name="image"/>에서 외곽선 색 — 실루엣 가장자리(상하좌우로 빈 칸·그림 밖에 닿는) 픽셀에 가장 많은 색이 안쪽 픽셀 평균보다
    /// 확실히 어두우면 그 색 — 의 픽셀을 모두 뺀다(투명, 몸 안의 같은 색 선·볏도). 외곽선이 없거나 빼면 아무것도 남지 않으면 그대로.
    /// 자리는 그대로라 남은 칸은 원래 그림과 같은 자리에 그려진다.
    /// </summary>
    internal static PixelImage Front(PixelImage image)
    {
        int w = image.Width, h = image.Height;
        var px = image.Pixels;
        bool Opaque(int x, int y) => (uint)x < (uint)w && (uint)y < (uint)h && px[y * w + x].A > 0;
        var counts = new Dictionary<Color32, int>();
        double innerLight = 0;
        int inner = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = px[y * w + x];
                if (c.A == 0) continue;
                if (!Opaque(x - 1, y) || !Opaque(x + 1, y) || !Opaque(x, y - 1) || !Opaque(x, y + 1)) counts[c] = counts.GetValueOrDefault(c) + 1;
                else
                {
                    innerLight += Light(c);
                    inner++;
                }
            }
        if (counts.Count == 0 || inner == 0) return image;
        var outline = counts.MaxBy(kv => kv.Value).Key;
        if (Light(outline) > 0.6 * innerLight / inner) return image;
        var result = image.Clone();
        bool any = false;
        for (int i = 0; i < px.Length; i++)
        {
            if (px[i] == outline) result.Pixels[i] = Color32.Transparent;
            else any |= px[i].A > 0;
        }
        return any ? result : image;
    }

    /// <summary>밝기(sRGB 가중 합, 0~255).</summary>
    private static double Light(Color32 c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
}
