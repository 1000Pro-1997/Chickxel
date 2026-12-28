using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

// 색 모드·문서 팔레트의 파일 형식(project.json의 colorMode·palette, 편집 기록의 상태 사본도 같은 꼴). 둘 다 없어도 되는 값이라 파일 버전은 그대로다:
// 이 값을 모르는 예전 판은 그림(RGBA 셀)을 그대로 열고, 다시 저장하면 RGB 문서가 된다.
public static partial class ProjectIO
{
    private const string IndexedModeName = "Indexed";

    /// <summary>색 모드를 파일에 쓰는 값(RGB는 생략).</summary>
    internal static string? ColorModeDto(ColorMode mode) => mode == ColorMode.Indexed ? IndexedModeName : null;

    /// <summary>문서 팔레트를 파일에 쓰는 값("#RRGGBB" 목록, 비면 생략).</summary>
    internal static List<string>? PaletteDto(IReadOnlyList<Color32> palette) => palette.Count == 0 ? null : [.. palette.Select(c => c.ToHex())];

    /// <summary>
    /// 파일의 색 모드·팔레트를 읽는다: 읽지 못하는 색·겹치는 색은 빼고 <see cref="IndexedPalette.MaxColors"/>개까지만 쓴다.
    /// 인덱스 모드인데 쓸 수 있는 색이 없으면 RGB 모드(손상된 파일).
    /// </summary>
    internal static (ColorMode Mode, Color32[] Palette) ReadIndexed(string? mode, List<string>? palette)
    {
        var colors = new List<Color32>();
        foreach (var hex in palette ?? [])
            if (Color32.TryParseHex(hex, out var c)) colors.Add(c);
        var normalized = IndexedPalette.Normalize(colors);
        if (normalized.Length > IndexedPalette.MaxColors) normalized = normalized[..IndexedPalette.MaxColors];
        bool indexed = string.Equals(mode, IndexedModeName, StringComparison.OrdinalIgnoreCase) && normalized.Length > 0;
        return (indexed ? ColorMode.Indexed : ColorMode.Rgba, normalized);
    }

    /// <summary>
    /// 그림 파일 <paramref name="imagePath"/>를 가져와 만든 새 프로젝트: 그 파일이 팔레트 PNG(색 형식 3)이면 인덱스 색 모드로 시작하고 그 팔레트를 문서 팔레트로 둔다
    /// (<see cref="SpriteProject.StartIndexed"/> — 투명에 가까운 칸·겹치는 칸은 빼고 칸 차례는 그대로). 팔레트 PNG가 아니면 그대로(RGB). 인덱스 모드로 시작했으면 true.
    /// </summary>
    internal static bool StartIndexedFromPng(SpriteProject project, string imagePath)
    {
        if (!imagePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return false;
        Color32[]? palette;
        try
        {
            palette = PngIO.ReadPalette(imagePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // 그림은 이미 읽었다 — 팔레트를 다시 읽지 못하면 RGB 문서로 둔다.
            return false;
        }
        return palette is not null && project.StartIndexed(palette);
    }
}
