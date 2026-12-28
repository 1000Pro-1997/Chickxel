using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>
/// 그림들을 인덱스 PNG로 쓸 때 달라지는 것: 팔레트에 맞추느라 바뀔 픽셀 수(반투명이거나 팔레트에 없는 색 — 레이어 효과·불투명도·타일이 만든 색)와,
/// 칸이 모자라(256색 + 투명 픽셀) 인덱스 PNG 대신 RGBA PNG로 쓰일 그림이 있는지.
/// </summary>
public readonly record struct IndexedPngCheck(long Snapped, bool NoRoom);

// 인덱스 색 모드 문서의 내보내기: 저장된 픽셀은 팔레트 색뿐이지만 합성 결과에는 효과·불투명도·타일 때문에 팔레트 밖 색이 있을 수 있다.
// 인덱스 PNG로 쓸 때 그런 픽셀은 가장 가까운 팔레트 색이 되고, 내보내기 창이 CheckIndexedPng로 그 사실을 미리 알린다.
public static partial class ProjectExport
{
    /// <summary>지금 계산하는 시트(<see cref="UseSheet"/> 안이면 그것, 아니면 프로젝트의 시트)를 인덱스 PNG로 쓸 때의 팔레트. RGBA로 쓰면 null.</summary>
    public static IReadOnlyList<Color32>? IndexedPngPalette(SpriteProject project) => IndexedPngPalette(project, Sheet(project));

    /// <summary>
    /// 시트 <paramref name="sheet"/>를 인덱스 PNG로 쓸 때의 팔레트: 문서가 인덱스 색 모드이고, 형식이 PNG이고, <see cref="ExportSettings.IndexedPng"/>가 켜져 있고,
    /// 색 바꾸기용 흰색 명암(<see cref="ExportSettings.TintBase"/> — 팔레트와 다른 색을 만든다)이 꺼져 있을 때의 문서 팔레트. 아니면 null(RGBA).
    /// </summary>
    public static IReadOnlyList<Color32>? IndexedPngPalette(SpriteProject project, ExportSettings sheet)
        => project.IsIndexed && sheet is { IndexedPng: true, ImageFormat: ExportImageFormat.Png, TintBase: false } ? project.Palette : null;

    /// <summary>애니메이션 줄 <paramref name="export"/>(프레임마다 PNG)를 인덱스 PNG로 쓸 때의 팔레트. 아니면 null(RGBA).</summary>
    public static IReadOnlyList<Color32>? IndexedPngPalette(SpriteProject project, AnimationExport export)
        => project.IsIndexed && export is { IndexedPng: true, Format: AnimationExportFormat.FramePngs } ? project.Palette : null;

    /// <summary>그림들(파일 하나에 한 장)을 <paramref name="palette"/>의 인덱스 PNG로 쓰면 달라지는 것.</summary>
    public static IndexedPngCheck CheckIndexedPng(IEnumerable<PixelImage> images, IReadOnlyList<Color32> palette)
    {
        var p = new IndexedPalette(palette);
        long snapped = 0;
        bool noRoom = false;
        foreach (var image in images)
        {
            snapped += p.CountViolations(image);
            noRoom |= p.Count >= IndexedPalette.MaxColors && image.Pixels.Any(c => c.A < IndexedPalette.AlphaThreshold);
        }
        return new IndexedPngCheck(snapped, noRoom);
    }
}
