using Chickxel.Core.Model;

namespace Chickxel.Core.Edit;

/// <summary>
/// 브러시 미리보기: 투명한 그림 위에 왼쪽에서 오른쪽으로 물결 획 하나를 그린다. 필압은 0.3 → 1 → 0.3, 속도는 가운데가 빠르게 해서
/// 가늘게·필압·속도 설정이 보이고, 끝 가늘게는 획을 마친 길이로 칠한다(도구 설정·상점 미리보기가 같이 씀). 무작위 값은 늘 같은 씨앗.
/// </summary>
public static class BrushPreview
{
    /// <summary>미리보기 기본 색(기본색 · 보조색 자리) — 밝은 바탕·어두운 바탕 모두에서 보이는 색.</summary>
    public static readonly Color32 DefaultPrimary = new(70, 150, 255), DefaultSecondary = new(255, 110, 80);

    public static PixelImage Render(BrushPreset preset, int width, int height, Color32? primary = null, Color32? secondary = null)
    {
        var image = new PixelImage(width, height);
        var stroke = new BrushStroke(preset, seed: 12345);
        var p = stroke.Preset;
        // 브러시가 그림 밖으로 나가지 않게 둘레를 남긴다(크기·위치 흔들림만큼).
        double margin = Math.Min(Math.Min(width, height) / 2.0 - 1, p.Size / 2.0 + p.PositionJitter + 1);
        double x0 = margin, x1 = width - margin, mid = height / 2.0, amp = Math.Max(0, height / 2.0 - margin) * 0.8;
        int steps = Math.Max(2, (int)Math.Ceiling((x1 - x0) * 2));
        for (int i = 0; i <= steps; i++)
        {
            double t = i / (double)steps;
            double x = x0 + (x1 - x0) * t;
            double y = mid - Math.Sin(t * Math.PI * 2) * amp;
            float pressure = (float)(0.3 + 0.7 * Math.Sin(t * Math.PI));
            double speed = BrushStroke.FastSpeed * Math.Sin(t * Math.PI);
            stroke.MoveTo(new BrushInput(x, y, pressure, speed));
        }
        var c1 = primary ?? DefaultPrimary;
        var c2 = secondary ?? DefaultSecondary;
        var applied = new Dictionary<System.Drawing.Point, byte>();
        var cells = new List<(System.Drawing.Point Cell, float Coverage)>();
        double total = stroke.Length;
        foreach (var dab in stroke.Dabs)
        {
            var resolved = stroke.Resolve(dab, c1, c2, total);
            stroke.Cells(resolved, cells);
            foreach (var (cell, coverage) in cells)
            {
                if (!image.Contains(cell.X, cell.Y)) continue;
                byte a = BrushComposite.ToByte(coverage);
                if (a == 0 || applied.TryGetValue(cell, out var previous) && previous > a) continue;
                applied[cell] = a;
                image.Set(cell.X, cell.Y, BrushComposite.Apply(Color32.Transparent, resolved.Color, a));
            }
        }
        return image;
    }
}
