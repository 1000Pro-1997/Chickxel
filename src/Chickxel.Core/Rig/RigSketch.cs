using System.Drawing;
using System.Numerics;
using Chickxel.Core.Model;

namespace Chickxel.Core.Rig;

/// <summary>뼈대를 창 없이 보이고 고치는 모양(AI 도구): 부위 이름·글자 지도, 부위 색과 뼈를 겹친 그림, 프레임을 늘어놓은 그림, 글자 지도로 칠하기.</summary>
public static class RigSketch
{
    private static readonly (RigPart Part, char Code, string Four, string Two)[] Names =
    [
        (RigPart.Body, 'B', "body", "body"),
        (RigPart.Tail, 'T', "tail", "tail"),
        (RigPart.NearHind, 'H', "near_hind_leg", "near_leg"),
        (RigPart.NearFore, 'F', "near_front_leg", "near_arm"),
        (RigPart.FarHind, 'h', "far_hind_leg", "far_leg"),
        (RigPart.FarFore, 'f', "far_front_leg", "far_arm"),
    ];

    /// <summary>생김새마다 쓰는 부위(두 발에는 꼬리가 없음 — 창과 같음).</summary>
    public static IEnumerable<RigPart> PartsOf(RigKind kind) => Names.Select(n => n.Part).Where(p => kind == RigKind.Quadruped || p != RigPart.Tail);

    public static string NameOf(RigPart part, RigKind kind)
    {
        var n = Names.First(n => n.Part == part);
        return kind == RigKind.Quadruped ? n.Four : n.Two;
    }

    /// <summary>이 생김새의 부위 이름을 읽는다(모르는 이름이면 null).</summary>
    public static RigPart? Parse(string name, RigKind kind)
    {
        ArgumentNullException.ThrowIfNull(name);
        var key = name.Trim().ToLowerInvariant();
        foreach (var part in PartsOf(kind))
            if (NameOf(part, kind) == key) return part;
        return null;
    }

    public static char CodeOf(RigPart part) => part == RigPart.None ? '.' : Names.First(n => n.Part == part).Code;

    /// <summary>지도 글자의 부위('.'·공백·모르는 글자는 null).</summary>
    public static RigPart? FromCode(char code, RigKind kind)
    {
        foreach (var n in Names)
            if (n.Code == code && (kind == RigKind.Quadruped || n.Part != RigPart.Tail)) return n.Part;
        return null;
    }

    /// <summary>영역의 부위 지도(줄마다 글자, 투명 = '.').</summary>
    public static IReadOnlyList<string> Rows(SpriteRig rig, Rectangle area)
    {
        ArgumentNullException.ThrowIfNull(rig);
        return [.. Enumerable.Range(area.Y, area.Height).Select(y => string.Concat(Enumerable.Range(area.X, area.Width).Select(x => CodeOf(rig.Parts[y * rig.Width + x]))))];
    }

    /// <summary>
    /// 부위들을 칠하고, 없던 부위(그림에도 뼈에도)는 칠한 모양에서 뼈를 만든다(<see cref="RigEdit.Trace"/> — 창에서 새로 칠할 때와 같음).
    /// 뼈를 만들지 못한 새 부위는 <paramref name="boneless"/>에 담는다(그릴 때 몸으로 봄).
    /// </summary>
    public static SpriteRig PaintParts(SpriteRig rig, IReadOnlyList<(RigPart Part, IReadOnlyList<int> Cells)> strokes, out IReadOnlyList<RigPart> boneless)
    {
        ArgumentNullException.ThrowIfNull(rig);
        ArgumentNullException.ThrowIfNull(strokes);
        var before = rig;
        foreach (var (part, cells) in strokes) rig = rig.Paint(cells, part);
        var lost = new List<RigPart>();
        foreach (var part in strokes.Select(s => s.Part).Distinct())
        {
            if (part is RigPart.Body or RigPart.None || !rig.IsDrawn(part) || before.IsDrawn(part) && before.Chain(part) is not null) continue;
            rig = rig.Trace(part);
            if (rig.Chain(part) is null) lost.Add(part);
        }
        boneless = lost;
        return rig;
    }

    public static Color32 Tint(RigPart part) => part switch
    {
        RigPart.Body => new(90, 130, 220),
        RigPart.Tail => new(240, 170, 60),
        RigPart.NearHind => new(235, 80, 80),
        RigPart.NearFore => new(80, 205, 100),
        RigPart.FarHind => new(165, 50, 110),
        RigPart.FarFore => new(40, 140, 130),
        _ => default,
    };

    /// <summary>한 칸을 <paramref name="scale"/>px로 키운 원본에 부위 색을 겹치고, 그림에 있는 부위의 뼈(선)와 관절(네모 + 번호)을 그린다.</summary>
    public static PixelImage Overlay(PixelImage image, SpriteRig rig, int scale)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(rig);
        ArgumentOutOfRangeException.ThrowIfLessThan(scale, 1);
        var o = new PixelImage(image.Width * scale, image.Height * scale);
        for (int y = 0; y < o.Height; y++)
            for (int x = 0; x < o.Width; x++)
            {
                int i = y / scale * image.Width + x / scale;
                var c = image.Pixels[i];
                if (c.A == 0) continue;
                var t = Tint(rig.Parts[i]);
                o.Pixels[y * o.Width + x] = Color32.BlendOver(c, new Color32(t.R, t.G, t.B, 110));
            }
        var black = new Color32(0, 0, 0);
        var chains = rig.Chains.Where(c => c.Part == RigPart.Body || rig.IsDrawn(c.Part)).ToList();
        foreach (var chain in chains)
            for (int j = 1; j < chain.Joints.Count; j++)
            {
                Line(chain.Joints[j - 1] * scale, chain.Joints[j] * scale, 2, black);
                Line(chain.Joints[j - 1] * scale, chain.Joints[j] * scale, 1, new(255, 255, 255));
            }
        foreach (var chain in chains)
            for (int j = 0; j < chain.Joints.Count; j++)
            {
                int x = (int)(chain.Joints[j].X * scale), y = (int)(chain.Joints[j].Y * scale);
                Box(x - 4, y - 4, 9, 9, black);
                Box(x - 3, y - 3, 7, 7, Tint(chain.Part));
                Box(x + 5, y - 6, 8, 12, black);
                Digit(j % 10, x + 6, y - 5);
            }
        return o;

        void Box(int left, int top, int w, int h, Color32 c)
        {
            for (int y = Math.Max(0, top); y < Math.Min(o.Height, top + h); y++)
                for (int x = Math.Max(0, left); x < Math.Min(o.Width, left + w); x++) o.Pixels[y * o.Width + x] = c;
        }

        void Line(Vector2 a, Vector2 b, int r, Color32 c)
        {
            int n = Math.Max(1, (int)Math.Ceiling(Vector2.Distance(a, b)));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector2.Lerp(a, b, (float)i / n);
                Box((int)p.X - r, (int)p.Y - r, r * 2, r * 2, c);
            }
        }

        // 3×5 숫자를 두 배로
        void Digit(int d, int left, int top)
        {
            string bits = Digits[d];
            for (int i = 0; i < bits.Length; i++)
                if (bits[i] == '1') Box(left + i % 3 * 2, top + i / 3 * 2, 2, 2, new(255, 255, 255));
        }
    }

    private static readonly string[] Digits =
    [
        "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001",
        "111100111001111", "111100111101111", "111001010010010", "111101111101111", "111101111001111",
    ];

    /// <summary>프레임들을 왼쪽 위부터 차례로 늘어놓은 그림(칸 사이 1px 회색 줄).</summary>
    public static PixelImage Sheet(IReadOnlyList<PixelImage> images, int columns)
    {
        ArgumentNullException.ThrowIfNull(images);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        if (images.Count == 0) throw new ArgumentException(null, nameof(images));
        columns = Math.Min(columns, images.Count);
        int w = images[0].Width, h = images[0].Height, rows = (images.Count + columns - 1) / columns;
        var o = new PixelImage(columns * (w + 1) - 1, rows * (h + 1) - 1);
        for (int y = 0; y < o.Height; y++)
            for (int x = 0; x < o.Width; x++)
            {
                int n = y / (h + 1) * columns + x / (w + 1), px = x % (w + 1), py = y % (h + 1);
                o.Pixels[y * o.Width + x] = px == w || py == h ? new Color32(128, 128, 128) : n < images.Count ? images[n].Pixels[py * w + px] : default;
            }
        return o;
    }
}
