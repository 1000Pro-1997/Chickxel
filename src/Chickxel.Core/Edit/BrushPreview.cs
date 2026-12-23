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

    /// <summary>모양 미리보기에 쓰는 브러시(물결 획 하나 — 붓 모양 만들기·AI 견본): 이 모양 14px 도장을 1px마다 찍는 끊기지 않은 획.</summary>
    public static BrushPreset TipSample(BrushTip tip) => new() { Tip = tip, Size = 14, Spacing = 1 };

    /// <summary>
    /// 모양 카드(상점·에셋 관리자 미리보기): 왼쪽 칸에 모양 하나를 정수 배율로 크게, 오른쪽에 그 모양으로 쭉 그은 획 셋 — 가로(위), 물결(아래), 세로(오른쪽 끝).
    /// 투명한 바탕, <paramref name="color"/>(기본 <see cref="DefaultPrimary"/>)로 칠하고 모양의 불투명도를 그대로 쓴다. 획 도장 크기는 카드 높이의 1/6.
    /// </summary>
    public static PixelImage TipCard(BrushTip tip, int width, int height, Color32? color = null)
    {
        var ink = color ?? DefaultPrimary;
        var card = new PixelImage(width, height);
        // 왼쪽: 모양 하나(둘레 4px 남기고 칸에 맞는 정수 배율)
        int box = Math.Min(height, width * 3 / 8);
        var img = tip.Image;
        int scale = Math.Max(1, (box - 8) / Math.Max(img.Width, img.Height));
        int ox = (box - img.Width * scale) / 2, oy = (height - img.Height * scale) / 2;
        for (int y = 0; y < img.Height * scale; y++)
            for (int x = 0; x < img.Width * scale; x++)
            {
                byte a = img.Pixels[y / scale * img.Width + x / scale].A;
                if (a > 0 && card.Contains(ox + x, oy + y)) card.Set(ox + x, oy + y, ink.WithAlpha(a));
            }
        // 오른쪽: 쭉 그은 획 셋
        int size = Math.Max(3, height / 6);
        var preset = new BrushPreset { Tip = tip, Size = size, Spacing = 1 };
        double m = size / 2.0 + 2, left = box + m, column = width - m, right = column - size - 4, top = height / 4.0, low = height * 0.7, amp = height / 10.0;
        if (right - left > size)
        {
            StrokeAlong(card, preset, ink, Steps(left, right).Select(x => (x, top)));
            StrokeAlong(card, preset, ink, Steps(left, right).Select(x => (x, low - Math.Sin((x - left) / (right - left) * Math.PI * 2) * amp)));
        }
        StrokeAlong(card, preset, ink, Steps(m, height - m).Select(y => (column, y)));
        return card;

        static IEnumerable<double> Steps(double from, double to)
        {
            int n = Math.Max(2, (int)Math.Ceiling((to - from) * 2));
            for (int i = 0; i <= n; i++) yield return from + (to - from) * i / n;
        }
    }

    /// <summary><paramref name="points"/>를 따라 한 획을 고른 필압으로 칠한다(칠한 칸 위에 겹쳐 섞음).</summary>
    private static void StrokeAlong(PixelImage image, BrushPreset preset, Color32 ink, IEnumerable<(double X, double Y)> points)
    {
        var stroke = new BrushStroke(preset, seed: 12345);
        foreach (var (x, y) in points) stroke.MoveTo(new BrushInput(x, y));
        BrushPaint.Paint(image, stroke, ink, ink);
    }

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
        BrushPaint.Paint(image, stroke, primary ?? DefaultPrimary, secondary ?? DefaultSecondary);
        return image;
    }
}

/// <summary>다 그은 획(<see cref="BrushStroke"/>)을 그림에 한 번에 칠한다(미리보기·AI 브러시 획·브러시 만들기 연습 칸이 같이 씀).</summary>
public static class BrushPaint
{
    /// <summary>
    /// 획의 도장을 차례로 칠한다: 칸마다 획 시작 때의 색 위에 섞기 모드로 — 보통은 가장 진한 덮음만 남기고(한 획 안에서 겹쳐도 더 진해지지 않음),
    /// 겹쳐 진해지기면 도장마다 쌓는다(<see cref="BrushComposite.Combine"/>). 끝 가늘게는 획 길이로 정하고, 물감 섞기는 칠하는 그림의 색을 묻힌다.
    /// 바뀐 칸 수를 돌려준다.
    /// </summary>
    public static int Paint(PixelImage image, BrushStroke stroke, Color32 primary, Color32 secondary)
    {
        var p = stroke.Preset;
        var applied = new Dictionary<System.Drawing.Point, (byte Alpha, Color32 Below)>();
        var cells = new List<(System.Drawing.Point Cell, float Coverage)>();
        double total = stroke.Length;
        // 물감 섞기는 획 시작 때의 색(이번 획이 덮기 전)을 묻힌다
        stroke.Sampler = p.Mix > 0
            ? cell => applied.TryGetValue(cell, out var under) ? under.Below : image.Contains(cell.X, cell.Y) ? image.Get(cell.X, cell.Y) : Color32.Transparent
            : null;
        stroke.ResetMix();
        foreach (var dab in stroke.Dabs)
        {
            var resolved = stroke.Resolve(dab, primary, secondary, total);
            stroke.Cells(resolved, cells);
            byte cap = BrushComposite.ToByte(resolved.Cap);
            foreach (var (cell, coverage) in cells)
            {
                if (!image.Contains(cell.X, cell.Y)) continue;
                byte a = BrushComposite.ToByte(coverage);
                if (a == 0) continue;
                byte? had = null;
                Color32 below;
                if (applied.TryGetValue(cell, out var previous))
                {
                    had = previous.Alpha;
                    below = previous.Below;
                }
                else below = image.Get(cell.X, cell.Y);
                if (BrushComposite.Combine(p, had, a, cap) is not { } alpha) continue;
                applied[cell] = (alpha, below);
                image.Set(cell.X, cell.Y, BrushComposite.Apply(below, resolved.Color, alpha, p.Blend));
            }
        }
        stroke.Sampler = null;
        return applied.Count(pair => image.Get(pair.Key.X, pair.Key.Y) != pair.Value.Below);
    }
}
