using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>미리보기 병아리가 휘두르기(<see cref="VfxMotion.Swing"/>) 때 손에 드는 소품(미리보기 전용 — 내보내기와 상관없음).</summary>
public enum VfxPreviewProp
{
    /// <summary>빈손.</summary>
    None,
    ShortSword,
    Sword,
    Katana,
    Axe,
    Spear,
    Staff,
}

/// <summary>
/// 소품 그림(코드로 그린 작은 픽셀 아트, 16×14 마을 병아리에 맞춘 8~18px 길이). 그림은 날이 오른쪽(회전 0° = +x)을 향하고,
/// 손에 쥐는 점(<see cref="VfxPropSprite.GripX"/>·<see cref="VfxPropSprite.GripY"/> — 돌리는 중심)과 그 점에서 끝 픽셀 가운데까지의 거리(<see cref="VfxPropSprite.Reach"/>)를 지닌다.
/// 휘두를 때 효과 회전 방향으로 돌아가는 쪽(시계 방향 = 그림 아래쪽)에 날·도끼날을 둔다.
/// </summary>
public static class VfxPreviewProps
{
    /// <summary>휘두르기의 기본 소품: 끝이 손에서 13px — 칼 궤적 프리셋의 리본 옮김(13px)과 같다.</summary>
    public const VfxPreviewProp Default = VfxPreviewProp.Sword;

    private static readonly Dictionary<char, Color32> Palette = new()
    {
        ['s'] = new(238, 242, 246), ['m'] = new(160, 170, 182), ['d'] = new(98, 106, 120), ['w'] = new(255, 255, 255),
        ['g'] = new(224, 176, 64), ['G'] = new(150, 108, 34), ['b'] = new(126, 78, 42), ['B'] = new(84, 50, 26),
        ['r'] = new(196, 52, 60), ['R'] = new(120, 28, 40), ['c'] = new(120, 230, 255), ['C'] = new(220, 250, 255), ['o'] = new(96, 70, 150),
    };

    private static readonly Lazy<VfxPropSprite?[]> Sprites = new(() =>
    [
        null,
        Make(["....g......",
              "Gbbbgsssssw",
              "GBBBgmmmm..",
              "....g......"], 2.5, 2, 8),
        Make(["....g...........",
              "Gbbbgssssssssssw",
              "GBBBgmmmmmmmmm..",
              "....g..........."], 2.5, 2, 13),
        Make(["..............sssw",
              "....G.....ssssmmm.",
              "rRrRGsssssmmmm....",
              "RrRrGmmmmm........",
              "....G............."], 2.5, 3, 15),
        Make(["..........dd.",
              "bbbbbbbbbdmmd",
              "BBBBBBBBBdmmd",
              ".........dmmd",
              "........dmmmd",
              ".......dmmmsd",
              ".......wsssw."], 2.5, 2, 10),
        Make(["................dm...",
              "bbbbbbbbbbbbbbgdssssw",
              "BBBBBBBBBBBBBBgdmmm..",
              "................dm..."], 4.5, 2, 16),
        Make(["............oo..",
              "...........ocCo.",
              "bbbbbbbbbbGoCwco",
              "BBBBBBBBBBGocccc",
              "...........occo.",
              "............oo.."], 2.5, 3, 11),
    ]);

    private static VfxPropSprite Make(string[] rows, double gripX, double gripY, double reach)
    {
        var img = new PixelImage(rows[0].Length, rows.Length);
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                if (Palette.TryGetValue(rows[y][x], out var c)) img[x, y] = c;
        return new VfxPropSprite(img, gripX, gripY, reach);
    }

    /// <summary>소품 그림(빈손이나 모르는 값이면 null).</summary>
    public static VfxPropSprite? Get(VfxPreviewProp prop) => (uint)prop < (uint)Sprites.Value.Length ? Sprites.Value[(int)prop] : null;

    /// <summary>
    /// <paramref name="sprite"/>를 쥔 점이 <paramref name="target"/>의 (<paramref name="gripX"/>, <paramref name="gripY"/>) px(왼쪽 위 원점, 아래 +)에 오게
    /// <paramref name="degrees"/>°(반시계 +, 0 = 오른쪽)만큼 돌려 가장 가까운 픽셀로 덮어 그린다.
    /// </summary>
    public static void Draw(PixelImage target, VfxPropSprite sprite, double gripX, double gripY, double degrees)
    {
        var img = sprite.Image;
        double rad = degrees * (Math.PI / 180), cos = Math.Cos(rad), sin = Math.Sin(rad);
        double reach = sprite.Radius;
        int x0 = Math.Max(0, (int)Math.Floor(gripX - reach)), x1 = Math.Min(target.Width - 1, (int)Math.Ceiling(gripX + reach));
        int y0 = Math.Max(0, (int)Math.Floor(gripY - reach)), y1 = Math.Min(target.Height - 1, (int)Math.Ceiling(gripY + reach));
        for (int y = y0; y <= y1; y++)
        {
            // 판(아래 +) → 쥔 점에서 본 월드(위 +) → 돌림을 되돌림 → 그림(아래 +)
            double wy = gripY - (y + 0.5);
            for (int x = x0; x <= x1; x++)
            {
                double wx = x + 0.5 - gripX;
                double lx = wx * cos + wy * sin, ly = -wx * sin + wy * cos;
                int u = (int)Math.Floor(sprite.GripX + lx), v = (int)Math.Floor(sprite.GripY - ly);
                if ((uint)u >= (uint)img.Width || (uint)v >= (uint)img.Height) continue;
                var c = img[u, v];
                if (c.A != 0) target[x, y] = Color32.BlendOver(target[x, y], c);
            }
        }
    }

    /// <summary>고르기 목록 아이콘: 소품을 45° 들어 올린 그림(빈 둘레는 잘라 냄). 빈손이면 null.</summary>
    public static PixelImage? Icon(VfxPreviewProp prop)
    {
        if (Get(prop) is not { } sprite) return null;
        int side = (int)Math.Ceiling(sprite.Radius * 2) + 2;
        var canvas = new PixelImage(side, side);
        Draw(canvas, sprite, side / 2.0, side / 2.0, 45);
        var b = canvas.GetOpaqueBounds();
        var icon = new PixelImage(b.Width, b.Height);
        icon.Composite(canvas, -b.X, -b.Y);
        return icon;
    }
}

/// <summary>소품 그림: 그림, 쥔 점(px, 왼쪽 위 원점·아래 +), 쥔 점에서 날 방향으로 끝 픽셀 가운데까지(px).</summary>
public sealed record VfxPropSprite(PixelImage Image, double GripX, double GripY, double Reach)
{
    /// <summary>쥔 점에서 그림 귀퉁이까지 가장 먼 거리(돌려 그릴 둘레).</summary>
    public double Radius { get; } = Math.Sqrt(Math.Pow(Math.Max(GripX, Image.Width - GripX), 2) + Math.Pow(Math.Max(GripY, Image.Height - GripY), 2));
}
