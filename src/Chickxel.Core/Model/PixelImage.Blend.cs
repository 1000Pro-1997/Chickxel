namespace Chickxel.Core.Model;

// 레이어 블렌드 모드·클리핑·마스크 합성(렌더 순서표가 씀). 보통 합성(Normal, 클리핑 없음)은 Composite(source, dx, dy, opacity) 그대로다.
public sealed partial class PixelImage
{
    /// <summary>
    /// <paramref name="source"/> 전체를 (dx,dy)에 불투명도 <paramref name="opacity"/>(0~255)를 곱해 블렌드 모드 <paramref name="mode"/>로 합성한다(<see cref="LayerBlend.Over"/>).
    /// <paramref name="atop"/>이면 이 그림의 알파 안에서만 색을 바꾼다(클리핑 — <see cref="LayerBlend.Atop"/>).
    /// </summary>
    public void Composite(PixelImage source, int dx, int dy, byte opacity, LayerBlendMode mode, bool atop = false)
    {
        if (mode == LayerBlendMode.Normal && !atop)
        {
            Composite(source, dx, dy, opacity);
            return;
        }
        if (opacity == 0) return;
        int x0 = Math.Max(dx, 0), y0 = Math.Max(dy, 0);
        int x1 = Math.Min(dx + source.Width, Width), y1 = Math.Min(dy + source.Height, Height);
        if (x1 <= x0) return;
        var src = source.Pixels;
        var dst = Pixels;
        int sw = source.Width, w = Width;
        void Row(int y)
        {
            var from = src.AsSpan((y - dy) * sw + (x0 - dx), x1 - x0);
            var to = dst.AsSpan(y * w + x0, x1 - x0);
            for (int x = 0; x < to.Length; x++)
            {
                var s = from[x];
                if (s.A == 0) continue;
                if (opacity != 255) s = s.WithAlpha((byte)((s.A * opacity + 127) / 255));
                to[x] = atop ? LayerBlend.Atop(to[x], s, mode) : LayerBlend.Over(to[x], s, mode);
            }
        }
        if (ReferenceEquals(src, dst))
            for (int y = y0; y < y1; y++) Row(y);
        else
            Edit.EffectParallel.For(y0, y1, x1 - x0, Row);
    }

    /// <summary>
    /// 마스크: 이 그림의 알파에 (dx,dy)에 놓인 <paramref name="mask"/>의 알파를 곱한다(마스크가 덮지 않는 자리는 알파 0으로 본다).
    /// <paramref name="density"/>(0~255)는 마스크 세기 — 255면 그대로 곱하고, 낮출수록 가려진 자리가 덜 가려진다(0이면 그대로).
    /// 다 가려진 픽셀은 투명(색 없음)이 된다.
    /// </summary>
    public void MultiplyAlpha(PixelImage mask, int dx = 0, int dy = 0, byte density = 255)
    {
        if (density == 0) return;
        var px = Pixels;
        var m = mask.Pixels;
        int w = Width, mw = mask.Width, mh = mask.Height;
        Edit.EffectParallel.For(0, Height, w, y =>
        {
            var row = px.AsSpan(y * w, w);
            int my = y - dy;
            bool inside = (uint)my < (uint)mh;
            for (int x = 0; x < row.Length; x++)
            {
                var c = row[x];
                if (c.A == 0) continue;
                int mx = x - dx;
                int a = inside && (uint)mx < (uint)mw ? m[my * mw + mx].A : 0;
                if (a == 255) continue;
                int keep = 255 - ((255 - a) * density + 127) / 255;
                int alpha = (c.A * keep + 127) / 255;
                row[x] = alpha == 0 ? default : c.WithAlpha((byte)alpha);
            }
        });
    }
}
