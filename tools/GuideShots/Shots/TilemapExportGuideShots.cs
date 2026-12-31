using System.Drawing;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Tiles;

namespace GuideShots;

/// <summary>
/// 타일맵 내보내기 쪽(tilemap-export) 비교 그림: 기본 샌드박스 타일셋의 실제 타일 시트(<see cref="TileSheetSet.Build"/>)를
/// 여백 0 · 여백 2px · 여백 2px + 가장자리 늘이기로 만들어 같은 칸 범위를 나란히 놓는다. 투명한 곳은 바둑판으로 보인다.
/// </summary>
internal static class TilemapExportGuideShots
{
    private const int Zoom = 6, Columns = 6, Rows = 2;

    [Shot("tilemap-export-compare")]
    public static void PaddingCompare(ShotKit k)
    {
        var tileset = BuiltInTilesets.Sandbox();
        PixelImage Sheet(int padding, bool extrude)
        {
            var set = TileSheetSet.Build(tileset, new TileSheetOptions { Padding = padding, Extrude = extrude });
            // 타일셋 칸 크기 그대로인 시트(이름 끝이 붙지 않는 시트)
            var sheet = set.Sheets.First(s => s.Suffix.Length == 0);
            int step = sheet.SlotSize.Width + padding * 2;
            return sheet.Image.Crop(new Rectangle(0, 0, Math.Min(sheet.Image.Width, Columns * step), Math.Min(sheet.Image.Height, Rows * (sheet.SlotSize.Height + padding * 2))));
        }
        PixelImage[] parts = [Sheet(0, false), Sheet(2, false), Sheet(2, true)];

        const int pad = 8, gap = 24;
        int h = parts.Max(p => p.Height) * Zoom;
        int w = pad * 2 + gap * (parts.Length - 1) + parts.Sum(p => p.Width * Zoom);
        var image = new PixelImage(w, pad * 2 + h);
        int x = pad;
        foreach (var part in parts)
        {
            Paste(image, part, x, pad);
            x += part.Width * Zoom + gap;
        }
        var file = Path.Combine(ShotKit.OutDir, "tilemap-export-compare.png");
        Directory.CreateDirectory(ShotKit.OutDir);
        PngIO.Save(image, file);
        k.Saved.Add(Path.GetRelativePath(ShotKit.Root, file));
    }

    /// <summary><paramref name="part"/>를 <see cref="Zoom"/>배로 키워 바둑판(투명 표시) 위에 놓는다.</summary>
    private static void Paste(PixelImage sheet, PixelImage part, int dx, int dy)
    {
        var light = new Color32(236, 236, 236, 255);
        var dark = new Color32(200, 200, 200, 255);
        for (int y = 0; y < part.Height * Zoom; y++)
            for (int x = 0; x < part.Width * Zoom; x++)
            {
                var back = ((x / Zoom + y / Zoom) & 1) == 0 ? light : dark;
                var c = part[x / Zoom, y / Zoom];
                int a = c.A;
                sheet[dx + x, dy + y] = new Color32(
                    (byte)((c.R * a + back.R * (255 - a)) / 255),
                    (byte)((c.G * a + back.G * (255 - a)) / 255),
                    (byte)((c.B * a + back.B * (255 - a)) / 255), 255);
            }
    }
}
