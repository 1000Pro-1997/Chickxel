using System.Drawing;
using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>
/// 가져온 레이어 하나와 그 PSD 기록. 블렌드 모드·클리핑은 <see cref="Layer"/>에, 마스크는 그 바로 위의 마스크 레이어 <see cref="MaskLayer"/>에 옮겨져 있다.
/// 파일에 적힌 마스크 값 그대로(<see cref="PsdLayer.Mask"/>와 그 그림)도 함께 돌려준다.
/// </summary>
/// <param name="Layer">문서의 레이어.</param>
/// <param name="Source">PSD 레이어 기록(그룹이면 그룹 기록).</param>
/// <param name="MaskRect"><see cref="PsdLayer.Mask"/>의 그림이 덮는 영역(문서 좌표, 남기는 범위로 자른 것 — 이 밖은 <see cref="PsdMask.DefaultColor"/>). 마스크 그림이 없으면 빈 사각형.</param>
/// <param name="MaskData">파일의 마스크 그림(줄 순서 8비트, 0 = 가림, 255 = 보임 — <paramref name="MaskRect"/> 크기, 농도·반전은 입히지 않은 값). 없으면 null. 그룹의 마스크도 담는다.</param>
public sealed record PsdImportedLayer(Layer Layer, PsdLayer Source, Rectangle MaskRect, byte[]? MaskData)
{
    /// <summary>이 레이어의 마스크를 옮긴 마스크 레이어(문서에서 <see cref="Layer"/> 바로 위, 같은 부모). 마스크가 없거나 레이어로 옮기지 않았으면 null.</summary>
    public Layer? MaskLayer { get; init; }
}

/// <summary>PSD 가져오기 결과.</summary>
/// <param name="Project">레이어를 보존한 새 문서(프레임 1개, 저장한 적 없음).</param>
/// <param name="Layers">
/// 가져온 레이어마다의 PSD 기록(문서의 레이어 순서 — 아래 → 위). 마스크를 옮긴 마스크 레이어는 따로 줄을 두지 않고 그 레이어의
/// <see cref="PsdImportedLayer.MaskLayer"/>에 있다. 합성 그림 한 장으로 가져왔으면 비어 있다.
/// </param>
/// <param name="Warnings">옮기지 못했거나 바꿔 옮긴 것(화면이 한 번 알린다).</param>
/// <param name="FromComposite">레이어가 없어(또는 옮길 레이어가 하나도 없어) 합성 그림 한 장으로 가져왔는지.</param>
public sealed record PsdImportResult(SpriteProject Project, IReadOnlyList<PsdImportedLayer> Layers, IReadOnlyList<string> Warnings, bool FromComposite);

/// <summary>
/// PSD → 새 문서. 그룹은 자식이 있는 빈 레이어(레이어 나무 — 그리는 차례가 Photoshop과 같음), 그룹 안의 레이어는 자기 영역 크기의 자리 있는 레이어,
/// 맨 위 단계의 레이어는 일반 레이어(문서 밖 그림은 캔버스 밖 그림으로)가 된다. 이름·보임·불투명도(× 칠 불투명도)를 옮기고 프레임은 한 장이다.
/// <para>블렌드 모드는 <see cref="Layer.BlendMode"/>(같은 모드가 없으면 가장 가까운 모드 — <see cref="ToLayerBlend"/>), 클리핑은 <see cref="Layer.ClipToBelow"/>,
/// 레이어 마스크(그룹의 마스크·그려 둔 벡터 마스크 포함)는 가릴 레이어 바로 위의 마스크 레이어(<see cref="Layer.IsMask"/> — 알파 = 마스크 값, 불투명도 = 농도,
/// 꺼 둔 마스크는 숨긴 레이어)로 옮긴다.</para>
/// <para>조정 레이어와 픽셀이 없는 레이어(채우기·모양 등)는 건너뛰고, 글자·스마트 오브젝트는 파일에 그려 둔 픽셀로 가져온다. 옮기지 못한 것은 경고로 돌려준다.</para>
/// <para>한도: 문서는 <see cref="PixelImage.MaxSize"/>까지, 레이어 그림은 캔버스 둘레 <see cref="SpriteProject.OverflowBounds"/> 안만 남기고,
/// 풀어 둘 픽셀의 합은 <see cref="MaxPixels"/>까지다. 맨 위 단계 레이어를 일반 레이어(캔버스 크기)로 두면 그 합을 넘는 큰 문서는 모든 레이어를
/// 자리 있는 레이어(자기 영역 크기)로 가져오고, 그래도 넘으면 <see cref="InvalidDataException"/>.</para>
/// </summary>
public static class PsdImport
{
    /// <summary>레이어 그림을 풀어 둘 픽셀 수의 한도(가장 큰 캔버스 한 장 = 약 1GB).</summary>
    public const long MaxPixels = (long)PixelImage.MaxSize * PixelImage.MaxSize;

    /// <summary>
    /// 합성 그림이 없거나 가짜일 때 레이어를 합쳐 썸네일을 만드는 한도: 문서 크기도, 풀어 둘 레이어 픽셀의 합도 이 값까지(넘으면 썸네일 없음 — 약 64MB).
    /// </summary>
    private const long MaxPreviewFlattenPixels = 4096L * 4096;

    /// <summary>
    /// 그룹 깊이 한도(맨 위 단계 = 0 — Aseprite 가져오기와 같은 값, Photoshop이 만드는 깊이는 10 안팎): 문서의 레이어 나무는 그리기·순회에서 되부름을 타므로
    /// 그룹을 수천 단계 겹친 파일이 스택을 넘치지 않게 한다. 넘으면 <see cref="InvalidDataException"/>.
    /// </summary>
    public const int MaxGroupDepth = AsepriteReader.MaxGroupDepth;

    /// <summary>
    /// 망가지거나 조작된 파일 때문에 판독 중에 난 예상 밖 예외를 <see cref="InvalidDataException"/>으로 바꾼다(<see cref="ImportGuard.Run"/> — 취소는 그대로).
    /// </summary>
    private static T Guarded<T>(Func<T> read) => ImportGuard.Run(read, () => CoreStrings.Psd_Truncated);

    public static PsdImportResult Import(string path, WorkProgress? progress = null)
        => Guarded(() =>
        {
            using var file = PsdFile.Open(path);
            return Import(file, Path.GetFileNameWithoutExtension(path), progress);
        });

    /// <summary>연 PSD를 새 문서로. <paramref name="name"/>은 합성 그림 한 장으로 가져올 때의 레이어 이름. 취소하면 <see cref="OperationCanceledException"/>.</summary>
    public static PsdImportResult Import(PsdFile file, string? name = null, WorkProgress? progress = null)
        => Build(file, name, progress, progress?.Cancellation ?? CancellationToken.None, flattenBudget: null)!;

    /// <summary>
    /// 가져오기 본체. <paramref name="flattenBudget"/>을 주면 합쳐서 그림 한 장만 낼 때다: 모든 레이어를 자리 있는 레이어(자기 영역 크기 — 메모리가 가장 적게 듦)로 두고,
    /// 풀어 둘 픽셀의 합(마스크 포함)이 그 값을 넘으면 아무것도 풀지 않고 끝낸다 — <paramref name="quiet"/>면(썸네일) null, 아니면 <see cref="InvalidDataException"/>.
    /// 합칠 때 겹친 단계마다 잡는 캔버스 크기 작업 그림(<see cref="ImportGuard.ScratchLevels"/>)이 한도를 넘는 문서도 같다.
    /// </summary>
    private static PsdImportResult? Build(PsdFile file, string? name, WorkProgress? progress, CancellationToken token, long? flattenBudget, bool quiet = false)
    {
        var project = SpriteProject.CreateBlank(file.Width, file.Height);
        var frame = new Frame();
        project.AddFrameRaw(frame);
        var warnings = new Warnings(file);
        var nodes = BuildTree(file, warnings);
        var keep = project.OverflowBounds;
        bool tight = Plan(file, nodes, keep, warnings, out long tightTotal);
        if (flattenBudget is { } budget)
        {
            if (tightTotal > budget) return quiet ? null : throw new InvalidDataException(CoreStrings.FormatPsd_TooManyPixels(pixels: tightTotal, max: budget));
            tight = true;
        }

        if (nodes.Count == 0)
        {
            // 레이어가 없는 파일(또는 옮길 레이어가 하나도 없는 파일)은 합성 그림 한 장으로. 가짜 합성 그림(호환성 최대화 끔)은 쓰지 않는다.
            if (!file.HasComposite || (file.Layers.Count > 0 && !file.HasRealComposite)) throw new InvalidDataException(CoreStrings.Psd_NoImage);
            var flat = SpriteProject.FromImage(file.ReadComposite(token), string.IsNullOrWhiteSpace(name) ? null : name);
            return new PsdImportResult(flat, [], warnings.ToList(tight: false), true);
        }

        // 그룹 기록은 자식들 뒤에 오므로 레이어를 먼저 모두 만들고(이름이 겹치지 않게 차례로) 부모·그림을 잇는다.
        var names = new ImportLayerNames();
        foreach (var node in nodes)
        {
            var source = node.Source;
            var blend = ToLayerBlend(source.BlendMode, out bool exact);
            node.Layer = new Layer(names.Unique(source.Name.Length > 0 ? source.Name : names.Next()))
            {
                Visible = source.Visible,
                Opacity = (byte)((source.Opacity * source.FillOpacity + 127) / 255),
                Collapsed = source.Section == PsdSection.ClosedGroup,
                BlendMode = blend,
                ClipToBelow = node.Clip,
            };
            project.AddLayerRaw(node.Layer);
            if (!exact) warnings.Substituted.Add($"{node.Layer.Name} ({BlendName(source)} → {Spaced(blend.ToString())})");
            if (blend == LayerBlendMode.Normal) continue;
            // 이 레이어의 블렌드가 Photoshop에서 어느 그룹의 바탕까지 닿는지: 통과 그룹은 지나가고 그 밖의 그룹(따로 모아 얹는 그룹)에서 멈춘다.
            for (var up = node.Parent; up is not null; up = up.Parent)
            {
                up.Reached = true;
                if (up.Source.BlendMode != PsdBlendMode.PassThrough) break;
            }
        }
        var imported = new List<PsdImportedLayer>(nodes.Count);
        var order = new List<Layer>(nodes.Count);
        using var stage = progress?.Begin(Math.Max(1, nodes.Sum(n => n.Pixels)));
        foreach (var node in nodes)
        {
            token.ThrowIfCancellationRequested();
            var (source, layer) = (node.Source, node.Layer!);
            var image = node.IsGroup ? null : file.ReadLayerImage(source, keep, token);
            if (image is not null && image.IsRegionEmpty(image.Bounds)) image = null;
            var origin = Rectangle.Intersect(source.Rect, keep).Location;
            if (node.IsGroup || node.Parent is not null || tight)
            {
                // 나무에 드는 레이어는 자리 있는 레이어뿐이다: 그룹·빈 레이어는 캔버스 크기, 그림이 있으면 그 영역.
                layer.Kind = LayerKind.Part;
                layer.Parent = node.Parent?.Layer;
                layer.PartSize = image?.Size ?? project.Size;
                layer.PartOffset = image is null ? Point.Empty : origin;
                if (image is not null) project.SetCelRaw(layer, frame, image);
            }
            else if (image is not null) SetNormalCel(project, layer, frame, image, origin);
            var mask = file.ReadMask(source, keep, token);
            var maskLayer = AddMaskLayer(project, frame, node, mask, keep, tight, warnings);
            order.Add(layer);
            if (maskLayer is not null) order.Add(maskLayer);
            if (node.IsGroup) warnings.CountGroup(node, maskLayer);
            imported.Add(new PsdImportedLayer(layer, source, mask?.Rect ?? Rectangle.Empty, mask?.Data) { MaskLayer = maskLayer });
            stage?.Step(node.Pixels);
        }
        // 마스크 레이어는 가릴 레이어 바로 위(같은 부모)에 온다.
        if (order.Count > nodes.Count) project.ReplaceLayersRaw(order);
        // 따로 모아 얹는 덩어리(불투명도·블렌드 모드가 있는 그룹, 클리핑·마스크)가 겹친 단계마다 합칠 때 캔버스 크기 작업 그림을 잡는다.
        if (ImportGuard.MaxScratchLevels(project, flattenBudget ?? MaxPixels) is var allowed && ImportGuard.ScratchLevels(project) > allowed)
            return quiet ? null : throw new InvalidDataException(CoreStrings.FormatPsd_TooDeep(max: allowed));
        return new PsdImportResult(project, imported, warnings.ToList(tight), false);
    }

    // ───────────── 블렌드 모드 ─────────────

    /// <summary>
    /// PSD 블렌드 모드에 해당하는 문서의 블렌드 모드. 그룹의 통과(pass through)는 보통이다(문서의 부모 레이어는 보통 모드면 자식을 따로 모으지 않는다).
    /// 같은 식의 모드가 없으면 가장 가까운 모드를 돌려주고 <paramref name="exact"/>가 false다: 선형 번 → 곱하기, 어두운 색상 → 어둡게, 밝은 색상 → 밝게,
    /// 선명한 라이트·선형 라이트·핀 라이트·하드 혼합 → 하드 라이트, 디졸브와 모르는 키 → 보통.
    /// </summary>
    public static LayerBlendMode ToLayerBlend(PsdBlendMode mode, out bool exact)
    {
        exact = true;
        switch (mode)
        {
            case PsdBlendMode.Normal or PsdBlendMode.PassThrough: return LayerBlendMode.Normal;
            case PsdBlendMode.Darken: return LayerBlendMode.Darken;
            case PsdBlendMode.Multiply: return LayerBlendMode.Multiply;
            case PsdBlendMode.ColorBurn: return LayerBlendMode.ColorBurn;
            case PsdBlendMode.Lighten: return LayerBlendMode.Lighten;
            case PsdBlendMode.Screen: return LayerBlendMode.Screen;
            case PsdBlendMode.ColorDodge: return LayerBlendMode.ColorDodge;
            case PsdBlendMode.LinearDodge: return LayerBlendMode.Addition;
            case PsdBlendMode.Overlay: return LayerBlendMode.Overlay;
            case PsdBlendMode.SoftLight: return LayerBlendMode.SoftLight;
            case PsdBlendMode.HardLight: return LayerBlendMode.HardLight;
            case PsdBlendMode.Difference: return LayerBlendMode.Difference;
            case PsdBlendMode.Exclusion: return LayerBlendMode.Exclusion;
            case PsdBlendMode.Subtract: return LayerBlendMode.Subtract;
            case PsdBlendMode.Divide: return LayerBlendMode.Divide;
            case PsdBlendMode.Hue: return LayerBlendMode.Hue;
            case PsdBlendMode.Saturation: return LayerBlendMode.Saturation;
            case PsdBlendMode.Color: return LayerBlendMode.Color;
            case PsdBlendMode.Luminosity: return LayerBlendMode.Luminosity;
        }
        exact = false;
        return mode switch
        {
            PsdBlendMode.LinearBurn => LayerBlendMode.Multiply,
            PsdBlendMode.DarkerColor => LayerBlendMode.Darken,
            PsdBlendMode.LighterColor => LayerBlendMode.Lighten,
            PsdBlendMode.VividLight or PsdBlendMode.LinearLight or PsdBlendMode.PinLight or PsdBlendMode.HardMix => LayerBlendMode.HardLight,
            _ => LayerBlendMode.Normal,
        };
    }

    /// <summary>알림에 적는 PSD 블렌드 모드 이름(Photoshop 영어 이름 — 모르는 키는 키 그대로).</summary>
    private static string BlendName(PsdLayer source)
        => source.BlendMode == PsdBlendMode.Unknown
            ? $"'{string.Concat(source.BlendKey.Select(c => char.IsControl(c) ? '?' : c))}'"
            : Spaced(source.BlendMode.ToString());

    /// <summary>붙여 쓴 이름을 낱말로 띄운다(LinearBurn → Linear Burn).</summary>
    private static string Spaced(string name) => string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + c : c.ToString()));

    // ───────────── 마스크 ─────────────

    /// <summary>마스크 그림 밖의 값(0 = 가림, 255 = 보임 — 반전 플래그까지).</summary>
    private static byte Outside(PsdMask mask) => mask.Invert ? (byte)(255 - mask.DefaultColor) : mask.DefaultColor;

    private static Rectangle Cover(Rectangle a, Rectangle b)
        => a.Width < 1 || a.Height < 1 ? b : b.Width < 1 || b.Height < 1 ? a : Rectangle.Union(a, b);

    /// <summary>
    /// 마스크 레이어의 그림이 덮을 영역(문서 좌표). 마스크 레이어는 그림이 없는 자리를 가리므로, 그림 밖이 가려지는 마스크(기본색 0)는 파일의 그림 영역만으로 되고,
    /// 그림 밖이 보이는 마스크는 가릴 대상의 영역 <paramref name="target"/>(일반 레이어 <paramref name="normal"/>이면 캔버스까지)을 다 덮어 기본색으로 채워야 한다.
    /// </summary>
    private static Rectangle MaskRegion(PsdMask mask, Rectangle target, Rectangle keep, Rectangle canvas, bool normal)
    {
        var region = mask.HasData ? Rectangle.Intersect(mask.Rect, keep) : Rectangle.Empty;
        if (Outside(mask) == 0) return region;
        region = Cover(region, target);
        return normal ? Cover(region, canvas) : region;
    }

    private static bool FitsImage(Rectangle region) => region.Width <= PixelImage.MaxSize && region.Height <= PixelImage.MaxSize;

    /// <summary>
    /// 마디의 레이어 마스크(<see cref="PsdLayer.Mask"/> — Photoshop이 적용하는 그대로의 그림, <paramref name="drawn"/> = 읽은 값)를 마스크 레이어로 만들어 문서에 더한다
    /// (차례는 부른 쪽이 가릴 레이어 바로 위로 맞춘다). 알파 = 마스크 값(반전 플래그는 값에 입힘), 불투명도 = 농도, 꺼 둔 마스크는 숨긴 레이어.
    /// 맨 위 단계는 일반 레이어, 부모가 있으면(또는 <paramref name="tight"/>) 자리 있는 레이어다. 만들지 않았으면 null:
    /// <list type="bullet">
    /// <item>보이는 자리(캔버스)에서 마스크 값이 한 가지뿐이면(그림이 없어 어디나 기본색이거나, 그림이 모두 0) 레이어로 두지 않고 대상 레이어에 입힌다 — 그림이 없는
    /// 마스크 레이어는 가리지 않기 때문이다: 다 가리면 대상을 숨기고(경고), 다 보이면 그대로 두고, 그 사이면 불투명도에 곱한다.</item>
    /// <item>사용자 마스크와 벡터 마스크를 합쳐 그린 그림은 농도를 따로 입힐 수 없어 그림 그대로 쓴다(경고). 페더는 옮기지 않는다(경고).</item>
    /// <item>그려 둔 그림이 없는 벡터 마스크, 그림 한 장에 담지 못하는 큰 마스크는 적용하지 않는다(경고).</item>
    /// </list>
    /// </summary>
    private static Layer? AddMaskLayer(SpriteProject project, Frame frame, Node node, (Rectangle Rect, byte[] Data)? drawn, Rectangle keep, bool tight, Warnings warnings)
    {
        var (source, target) = (node.Source, node.Layer!);
        if (source.Mask is not { } mask)
        {
            if (source.HasVectorMask) warnings.VectorMasks++;
            return null;
        }
        if (source.HasVectorMask && !mask.FromVector) warnings.VectorMasks++;
        var canvas = new Rectangle(Point.Empty, project.Size);
        bool normal = node.Parent is null && !tight;
        var region = MaskRegion(mask, node.Bounds, keep, canvas, normal);
        if (!FitsImage(region))
        {
            if (!mask.Disabled) warnings.Masks++;
            return null;
        }
        byte outside = Outside(mask);
        PixelImage? image = null;
        // 보이는 자리(캔버스)의 마스크 값이 한 가지뿐이면 그 값
        int? flat = outside;
        if (drawn is var (rect, data))
        {
            image = new PixelImage(region.Width, region.Height);
            if (outside != 0) image.Clear(Color32.White.WithAlpha(outside));
            for (int j = 0; j < rect.Height; j++)
            {
                var from = data.AsSpan(j * rect.Width, rect.Width);
                var to = image.Pixels.AsSpan((rect.Y - region.Y + j) * region.Width + rect.X - region.X, rect.Width);
                for (int x = 0; x < from.Length; x++)
                {
                    int value = mask.Invert ? 255 - from[x] : from[x];
                    to[x] = value == 0 ? default : Color32.White.WithAlpha((byte)value);
                }
            }
            var seen = Rectangle.Intersect(region, canvas);
            bool blank = seen.Width < 1 || seen.Height < 1 || image.IsRegionEmpty(new Rectangle(seen.X - region.X, seen.Y - region.Y, seen.Width, seen.Height));
            flat = blank ? 0 : null;
            if (blank && image.IsRegionEmpty(image.Bounds)) image = null;
        }
        // 합쳐 그린 그림(사용자 × 벡터)에는 어느 쪽 농도도 따로 입힐 수 없다.
        bool combined = mask.FromVector && source.UserMask is not null;
        byte density = combined ? (byte)255 : mask.FromVector ? mask.VectorDensity : mask.Density;
        if (!mask.Disabled)
        {
            if (flat is { } value && Rectangle.Intersect(node.Bounds, canvas) is { Width: > 0, Height: > 0 })
            {
                int shown = 255 - ((255 - value) * density + 127) / 255;
                if (shown == 0)
                {
                    if (target.Visible) warnings.HiddenByMask++;
                    target.Visible = false;
                }
                else target.Opacity = (byte)((target.Opacity * shown + 127) / 255);
                return null;
            }
            if (image is null) return null;
            if (combined && (mask.Density != 255 || mask.VectorDensity != 255)) warnings.MaskDensity++;
            if (mask.Feather != 0 || mask.VectorFeather != 0) warnings.MaskFeather++;
        }
        if (image is null) return null;
        if (mask.FromVector) warnings.VectorAsPixels++;
        var layer = new Layer(project.UniqueLayerName(DomainStrings.FormatBlend_MaskLayerName(layer: target.Name)))
        {
            IsMask = true,
            Visible = !mask.Disabled,
            Opacity = density,
        };
        project.AddLayerRaw(layer);
        if (normal) SetNormalCel(project, layer, frame, image, region.Location);
        else
        {
            layer.Kind = LayerKind.Part;
            layer.Parent = node.Parent?.Layer;
            layer.PartSize = image.Size;
            layer.PartOffset = region.Location;
            project.SetCelRaw(layer, frame, image);
        }
        return layer;
    }

    /// <summary>
    /// 문서 모습 그대로의 그림 한 장(레이어 구조 없이 — 캔버스에 끌어 놓기·픽셀로 정리 원본 등): 진짜 합성 그림이 있으면 그것, 없으면 레이어를 합친 그림.
    /// </summary>
    public static PixelImage LoadFlat(string path)
        => Guarded(() =>
        {
            using var file = PsdFile.Open(path);
            if (file.HasComposite && (file.HasRealComposite || file.Layers.Count == 0)) return file.ReadComposite();
            return Build(file, null, null, CancellationToken.None, MaxPixels)!.Project.Flatten(0);
        });

    /// <summary>
    /// 파일 목록 썸네일용 그림(긴 변 약 <paramref name="maxSide"/> 이하로 건너뛰며 읽은 합성 그림). 합성 그림이 없거나 가짜면 레이어를 합치되,
    /// 큰 문서는 만들지 않는다(null).
    /// </summary>
    public static PixelImage? LoadPreview(string path, int maxSide, CancellationToken token = default)
        => Guarded(() =>
        {
            using var file = PsdFile.Open(path);
            if (file.HasComposite && (file.HasRealComposite || file.Layers.Count == 0)) return file.ReadCompositePreview(maxSide, token);
            if ((long)file.Width * file.Height > MaxPreviewFlattenPixels) return null;
            return Build(file, null, null, token, MaxPreviewFlattenPixels, quiet: true)?.Project.Flatten(0);
        });

    /// <summary>문서 크기(픽셀을 풀지 않음).</summary>
    public static Size ReadSize(string path)
        => Guarded(() =>
        {
            using var file = PsdFile.Open(path);
            return new Size(file.Width, file.Height);
        });

    // ───────────── 나무 ─────────────

    private sealed class Node(PsdLayer source, bool isGroup)
    {
        public PsdLayer Source { get; } = source;
        public bool IsGroup { get; } = isGroup;
        public Node? Parent { get; set; }
        public Layer? Layer { get; set; }
        /// <summary>풀어 둘 픽셀 수(남기는 범위로 자른 영역).</summary>
        public long Pixels { get; set; }
        /// <summary>그림이 덮는 영역(문서 좌표, 남기는 범위로 자른 것 — 그룹이면 자손 영역의 합). 그림이 없으면 빈 사각형.</summary>
        public Rectangle Bounds { get; set; }
        /// <summary>아래 레이어에 클리핑하는지(바탕이 되는 기록을 가져올 때만).</summary>
        public bool Clip { get; set; }
        /// <summary>바로 위에 이 마디를 바탕으로 클리핑한 마디가 있는지.</summary>
        public bool ClipBase { get; set; }
        /// <summary>자손의 보통이 아닌 블렌드가 Photoshop에서 이 그룹의 바탕(그룹 안, 통과 그룹이면 그룹 밖)과 섞이는지.</summary>
        public bool Reached { get; set; }
    }

    /// <summary>
    /// 레이어 기록(아래 → 위)을 문서 레이어 순서의 마디들로: 그룹 끝 표시부터 그룹 기록까지가 그 그룹의 자식이고, 그룹 기록이 자식들 바로 위에 온다
    /// (문서의 "자손은 부모 바로 아래 번호들" 규칙과 같은 순서). 가져오지 않는 레이어는 뺀다(경고에 셈).
    /// <para>클리핑(<see cref="Node.Clip"/>): 같은 그룹 안에서 밑으로 가장 가까운 클리핑하지 않은 기록이 바탕이다(문서의 <see cref="Layer.ClipToBelow"/>와 같은 뜻).
    /// 그 바탕을 가져오지 않았거나(조정 레이어·픽셀 없는 레이어) 밑에 바탕이 없으면 클리핑을 푼다(경고에 셈) — 그대로 두면 엉뚱한 레이어에 걸린다.</para>
    /// </summary>
    private static List<Node> BuildTree(PsdFile file, Warnings warnings)
    {
        var nodes = new List<Node>(file.Layers.Count);
        var starts = new Stack<(int Start, Node? Basis)>();
        // 지금 형제 줄의 클리핑 바탕(가져오지 않는 기록이 바탕 자리에 있으면 null)
        Node? basis = null;
        void Place(Node node)
        {
            nodes.Add(node);
            if (!node.Source.Clipping) basis = node;
            else if (basis is null) warnings.Unclipped++;
            else (node.Clip, basis.ClipBase) = (true, true);
        }
        foreach (var source in file.Layers)
        {
            switch (source.Section)
            {
                case PsdSection.GroupEnd:
                    if (starts.Count >= MaxGroupDepth) throw new InvalidDataException(CoreStrings.FormatPsd_TooDeep(max: MaxGroupDepth));
                    starts.Push((nodes.Count, basis));
                    basis = null;
                    continue;
                case PsdSection.OpenGroup or PsdSection.ClosedGroup:
                    var group = new Node(source, isGroup: true);
                    // 짝이 되는 끝 표시가 없는 그룹 기록은 자식 없는 빈 레이어가 된다.
                    if (starts.Count > 0)
                    {
                        (int start, basis) = starts.Pop();
                        for (int i = start; i < nodes.Count; i++) nodes[i].Parent ??= group;
                    }
                    Place(group);
                    warnings.Count(source, group: true);
                    continue;
            }
            bool skipped = false;
            if (source.Kind == PsdLayerKind.Adjustment)
            {
                warnings.Adjustments++;
                skipped = true;
            }
            else if (!source.HasPixels && (source.Kind != PsdLayerKind.Pixels || source.HasVectorMask))
            {
                warnings.NoPixels++;
                skipped = true;
            }
            if (skipped)
            {
                if (!source.Clipping) basis = null;
                continue;
            }
            Place(new Node(source, isGroup: false));
            warnings.Count(source, group: false);
        }
        return nodes;
    }

    /// <summary>
    /// 풀어 둘 픽셀 수를 세어 한도를 본다. 맨 위 단계 레이어를 일반 레이어(캔버스 크기 + 캔버스 밖 그림)로 두면 한도를 넘는 문서는
    /// 모든 레이어를 자리 있는 레이어로 가져온다(true). 그래도 넘으면 <see cref="InvalidDataException"/>.
    /// <paramref name="tightTotal"/> = 모든 레이어를 자리 있는 레이어로 둘 때 풀어 둘 픽셀 수(마스크 레이어 그림 포함).
    /// 마디마다 그림 영역(<see cref="Node.Bounds"/> — 그룹은 자손의 합)도 채운다.
    /// </summary>
    private static bool Plan(PsdFile file, List<Node> nodes, Rectangle keep, Warnings warnings, out long tightTotal)
    {
        long canvas = (long)file.Width * file.Height, normalTotal = 0;
        tightTotal = 0;
        var bounds = new Rectangle(0, 0, file.Width, file.Height);
        // 일반 레이어: 캔버스 크기 셀 + 캔버스 밖 그림(읽은 그림을 잠깐 함께 들고 있음)
        long Normal(Rectangle area, long pixels) => pixels == 0 ? 0 : canvas + (bounds.Contains(area) ? 0 : pixels);
        foreach (var node in nodes)
        {
            var source = node.Source;
            if (!node.IsGroup)
            {
                var area = Rectangle.Intersect(source.Rect, keep);
                if (source.HasPixels && area != source.Rect) warnings.Cropped++;
                node.Pixels = (long)area.Width * area.Height;
                // 그룹 기록은 자손들 뒤에 오므로 그룹 차례에는 그 영역이 다 모여 있다
                for (var at = node; at is not null && node.Pixels > 0; at = at.Parent) at.Bounds = Cover(at.Bounds, area);
                tightTotal += node.Pixels;
                normalTotal += node.Parent is not null ? node.Pixels : Normal(area, node.Pixels);
            }
            if (source.Mask is not { } mask) continue;
            // 마스크 레이어의 그림(그룹에도 있음) + 파일에서 읽어 둔 값(픽셀당 1바이트)
            long read = mask.HasData && Rectangle.Intersect(mask.Rect, keep) is { Width: > 0, Height: > 0 } kept ? (long)kept.Width * kept.Height / 4 + 1 : 0;
            var part = MaskRegion(mask, node.Bounds, keep, bounds, normal: false);
            long partPixels = FitsImage(part) ? read + (long)part.Width * part.Height : 0;
            tightTotal += partPixels;
            if (node.Parent is not null) normalTotal += partPixels;
            else if (MaskRegion(mask, node.Bounds, keep, bounds, normal: true) is var whole && FitsImage(whole))
                normalTotal += read + Normal(whole, (long)whole.Width * whole.Height);
        }
        if (normalTotal <= MaxPixels) return false;
        if (tightTotal > MaxPixels) throw new InvalidDataException(CoreStrings.FormatPsd_TooManyPixels(pixels: tightTotal, max: MaxPixels));
        return true;
    }

    /// <summary>일반 레이어의 셀: 캔버스 안은 캔버스 크기 셀로, 캔버스 밖으로 나간 부분은 캔버스 밖 그림으로.</summary>
    private static void SetNormalCel(SpriteProject project, Layer layer, Frame frame, PixelImage image, Point origin)
    {
        var cel = image;
        if (origin != Point.Empty || image.Size != project.Size)
        {
            cel = new PixelImage(project.Width, project.Height);
            cel.Blit(image, origin.X, origin.Y);
            project.SetOverflowRaw(layer, frame, image, origin);
        }
        if (!cel.IsRegionEmpty(cel.Bounds)) project.SetCelRaw(layer, frame, cel);
    }

    // ───────────── 경고 ─────────────

    /// <summary>옮기지 못한 것의 수를 종류마다 세어 한 줄씩의 알림으로.</summary>
    private sealed class Warnings(PsdFile file)
    {
        /// <summary>알림 한 줄에 적는 레이어 이름 수(넘으면 줄임표).</summary>
        private const int MaxNames = 6;

        private int _effects, _text, _smart;

        /// <summary>같은 블렌드 모드가 없어 가장 가까운 모드로 가져온 레이어("이름 (원래 모드 → 가져온 모드)").</summary>
        public List<string> Substituted { get; } = [];
        /// <summary>안쪽의 블렌드가 Photoshop과 다르게 섞이는 그룹의 이름.</summary>
        public List<string> Groups { get; } = [];
        /// <summary>바탕을 가져오지 않아 클리핑을 푼 레이어 수.</summary>
        public int Unclipped { get; set; }
        /// <summary>마스크 레이어로 만들지 못한 레이어 마스크 수.</summary>
        public int Masks { get; set; }
        /// <summary>그려 둔 그림이 없어 적용하지 못한 벡터 마스크 수.</summary>
        public int VectorMasks { get; set; }
        /// <summary>그려 둔 그림을 마스크 레이어로 가져온 벡터 마스크 수.</summary>
        public int VectorAsPixels { get; set; }
        public int MaskDensity { get; set; }
        public int MaskFeather { get; set; }
        /// <summary>마스크가 다 가려 숨긴 레이어 수.</summary>
        public int HiddenByMask { get; set; }
        public int Adjustments { get; set; }
        public int NoPixels { get; set; }
        public int Cropped { get; set; }

        /// <summary>가져오는 레이어(또는 그룹)가 쓰는, 문서에 잇지 않는 기능을 센다.</summary>
        public void Count(PsdLayer source, bool group)
        {
            if (source.HasEffects) _effects++;
            if (group) return;
            if (source.Kind == PsdLayerKind.Text) _text++;
            if (source.Kind == PsdLayerKind.SmartObject) _smart++;
        }

        /// <summary>
        /// 그룹 안의 블렌드가 Photoshop과 다르게 섞이는지 본다(<paramref name="mask"/> = 그룹에 만든 마스크 레이어). 문서의 부모 레이어는 불투명도 255 미만이거나
        /// 블렌드 모드·켜진 마스크가 있을 때만 자손을 따로 모아 얹고(그 안의 블렌드는 그룹 밖 그림과 섞이지 않음), 그렇지 않으면 자손이 그룹 밖 그림과 바로 섞인다.
        /// Photoshop은 통과 그룹이면 늘 밖과 섞고 그 밖의 그룹은 늘 따로 모은다. 클리핑 묶음에 든 그룹은 양쪽 다 따로 모으므로 보지 않는다.
        /// </summary>
        public void CountGroup(Node node, Layer? mask)
        {
            if (!node.Reached || node.Clip || node.ClipBase) return;
            var layer = node.Layer!;
            bool gathered = layer.Opacity < 255 || layer.BlendMode != LayerBlendMode.Normal || mask is { Visible: true, Opacity: > 0 };
            if (gathered == (node.Source.BlendMode == PsdBlendMode.PassThrough)) Groups.Add(layer.Name);
        }

        public List<string> ToList(bool tight)
        {
            var list = new List<string>();
            void Add(int count, Func<object?, string> text)
            {
                if (count > 0) list.Add(text(count));
            }
            void AddNamed(List<string> names, Func<object?, object?, string> text)
            {
                if (names.Count > 0) list.Add(text(names.Count, string.Join(", ", names.Count > MaxNames ? [.. names.Take(MaxNames), "…"] : names)));
            }
            if (file.ColorMode is PsdColorMode.Cmyk or PsdColorMode.Lab or PsdColorMode.Duotone)
                list.Add(CoreStrings.FormatPsd_WarnColorMode(mode: file.ColorMode == PsdColorMode.Cmyk ? "CMYK" : file.ColorMode.ToString()));
            if (file.Depth == 32) list.Add(CoreStrings.Psd_WarnDepth32);
            else if (file.Depth == 16) list.Add(CoreStrings.FormatPsd_WarnDepth(depth: file.Depth));
            AddNamed(Substituted, (c, names) => CoreStrings.FormatPsd_WarnBlendSubstituted(count: c, layers: names));
            AddNamed(Groups, (c, names) => CoreStrings.FormatPsd_WarnGroupBlending(count: c, layers: names));
            Add(Unclipped, c => CoreStrings.FormatPsd_WarnClipping(count: c));
            Add(Masks, c => CoreStrings.FormatPsd_WarnMasks(count: c));
            Add(VectorMasks, c => CoreStrings.FormatPsd_WarnVectorMasks(count: c));
            Add(VectorAsPixels, c => CoreStrings.FormatPsd_WarnVectorAsPixels(count: c));
            Add(MaskDensity, c => CoreStrings.FormatPsd_WarnMaskDensity(count: c));
            Add(MaskFeather, c => CoreStrings.FormatPsd_WarnMaskFeather(count: c));
            Add(HiddenByMask, c => CoreStrings.FormatPsd_WarnMaskHidesAll(count: c));
            Add(_effects, c => CoreStrings.FormatPsd_WarnEffects(count: c));
            Add(Adjustments, c => CoreStrings.FormatPsd_WarnAdjustments(count: c));
            Add(NoPixels, c => CoreStrings.FormatPsd_WarnNoPixels(count: c));
            Add(_text, c => CoreStrings.FormatPsd_WarnText(count: c));
            Add(_smart, c => CoreStrings.FormatPsd_WarnSmartObjects(count: c));
            Add(Cropped, c => CoreStrings.FormatPsd_WarnCropped(count: c));
            Add(file.ExtraChannels, c => CoreStrings.FormatPsd_WarnExtraChannels(count: c));
            if (tight) list.Add(CoreStrings.Psd_WarnTight);
            return list;
        }
    }
}
