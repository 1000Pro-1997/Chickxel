using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>Unity·Godot 내보내기가 함께 쓰는 변환.</summary>
internal static class VfxExportShared
{
    /// <summary>엔진으로 내보내는 방출기인지: 꺼졌거나 대상 그림(잔상)을 쓰면 빠진다.</summary>
    public static bool Exported(VfxEmitter e) => e.Enabled && !IsActor(e);

    public static bool IsActor(VfxEmitter e) => e.Kind == VfxEmitterKind.Particles && e.Texture == VfxBuiltinTextures.Actor;

    /// <summary>리본 색(앞 0 → 끝 1): 처음 색(t = 0) × 수명에 따른 색의 정지점마다.</summary>
    public static VfxGradient RibbonColors(VfxEmitter e)
    {
        var head = e.StartColor.Evaluate(0);
        var keys = e.ColorOverLife.Keys.Count == 0 ? [new VfxColorKey(0, Color32.White), new VfxColorKey(1, Color32.White)] : e.ColorOverLife.Keys;
        return new VfxGradient { Keys = keys.Select(k => k with { Color = Multiply(head, k.Color) }).ToList() };
    }

    private static Color32 Multiply(Color32 a, Color32 b)
        => new((byte)Math.Round(a.R * b.R / 255.0), (byte)Math.Round(a.G * b.G / 255.0), (byte)Math.Round(a.B * b.B / 255.0), (byte)Math.Round(a.A * b.A / 255.0));

    /// <summary>
    /// 중심점(<see cref="VfxTexture.PivotX"/>/<see cref="VfxTexture.PivotY"/>)이 있는 그림: 엔진 파티클은 그림 한가운데를 자리·회전축으로 쓰므로
    /// 프레임 둘레에 빈칸을 덧대 중심점이 한가운데에 오게 한다(반 픽셀 단위로 맞춤). 중심점이 없거나 이미 한가운데면 그대로.
    /// </summary>
    public static VfxTexture PivotCentred(VfxTexture t)
    {
        int fw = Math.Max(1, t.FrameWidth), fh = Math.Max(1, t.FrameHeight);
        // 왼쪽 덧댐 − 오른쪽 덧댐 = 가로 − 2 × 중심점(위·아래도 같음)
        int dx = double.IsFinite(t.PivotX) ? (int)Math.Round(fw - 2 * t.PivotX) : 0;
        int dy = double.IsFinite(t.PivotY) ? (int)Math.Round(fh - 2 * t.PivotY) : 0;
        dx = Math.Clamp(dx, -4 * fw, 4 * fw);
        dy = Math.Clamp(dy, -4 * fh, 4 * fh);
        if (dx == 0 && dy == 0) return t;
        int left = Math.Max(0, dx), top = Math.Max(0, dy);
        int w = fw + Math.Abs(dx), h = fh + Math.Abs(dy);
        var frames = new List<PixelImage>(Math.Max(1, t.FrameCount));
        for (int i = 0; i < Math.Max(1, t.FrameCount); i++)
        {
            var f = t.Frame(i);
            var p = new PixelImage(w, h);
            for (int y = 0; y < fh; y++) Array.Copy(f.Pixels, y * fw, p.Pixels, (top + y) * w + left, fw);
            frames.Add(p);
        }
        var padded = VfxTexture.FromFrames(t.Id, t.Name, frames);
        return padded;
    }
}
