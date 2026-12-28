using Chickxel.Core.Localization;
using Chickxel.Core.Model;

namespace Chickxel.Core.Edit;

/// <summary>
/// 인덱스 색 모드의 색 맞추기. 팔레트는 불투명한 서로 다른 색(최대 <see cref="MaxColors"/>개)이고, "맞는 픽셀"은 완전 투명(알파 0)이거나
/// 팔레트의 한 색과 정확히 같은 픽셀이다. 맞지 않는 픽셀은 알파가 문턱(<see cref="AlphaThreshold"/>) 아래면 투명, 아니면 불투명으로 만든 뒤
/// 팔레트에 없는 색이면 가장 가까운 팔레트 색(<see cref="PaletteRemap"/> 기본 거리 — 가중 RGB 'redmean', 같은 거리면 앞쪽 칸)으로 바꾼다.
/// 색마다 결과를 기억하므로 한 스레드에서만 쓴다(문서·내보내기마다 따로 만든다).
/// </summary>
public sealed class IndexedPalette
{
    /// <summary>팔레트에 담을 수 있는 색 수(8비트 인덱스 PNG·GIF의 한도).</summary>
    public const int MaxColors = 256;

    /// <summary>이 값보다 알파가 작은 픽셀은 투명, 같거나 크면 불투명이 된다.</summary>
    public const byte AlphaThreshold = 128;

    private readonly Color32[] _colors;
    private readonly Dictionary<uint, int> _index;
    private readonly PaletteRemap _remap;

    /// <param name="colors">팔레트(투명에 가까운 색·겹치는 색은 <see cref="Normalize"/>처럼 빼고 본다). 남는 색이 없으면 <see cref="ArgumentException"/>.</param>
    public IndexedPalette(IReadOnlyList<Color32> colors)
    {
        Source = colors;
        _colors = Normalize(colors);
        if (_colors.Length == 0) throw new ArgumentException(DomainStrings.Palette_NoOpaqueColors, nameof(colors));
        if (_colors.Length > MaxColors) throw new ArgumentException(DomainStrings.FormatIndexed_PaletteFull(max: MaxColors), nameof(colors));
        _index = new Dictionary<uint, int>(_colors.Length);
        for (int i = 0; i < _colors.Length; i++) _index[_colors[i].Argb] = i;
        _remap = new PaletteRemap(_colors);
    }

    /// <summary>만들 때 받은 목록 그대로(같은 팔레트인지 참조로 알아볼 때).</summary>
    public IReadOnlyList<Color32> Source { get; }

    /// <summary>팔레트 색(칸 차례, 모두 불투명).</summary>
    public IReadOnlyList<Color32> Colors => _colors;

    public int Count => _colors.Length;

    /// <summary>
    /// 팔레트로 쓸 색 목록으로 다듬는다: 알파가 문턱보다 작은 색은 빼고, 나머지는 불투명으로 만들고, 같은 색은 처음 것만 남긴다(차례 유지).
    /// </summary>
    public static Color32[] Normalize(IEnumerable<Color32> colors)
    {
        var seen = new HashSet<uint>();
        var list = new List<Color32>();
        foreach (var c in colors)
        {
            if (c.A < AlphaThreshold) continue;
            uint argb = c.Argb | 0xFF000000u;
            if (seen.Add(argb)) list.Add(new Color32(argb));
        }
        return [.. list];
    }

    /// <summary>색의 칸 번호(불투명으로 보고 찾음). 팔레트에 없으면 -1.</summary>
    public int IndexOf(Color32 color) => _index.TryGetValue(color.Argb | 0xFF000000u, out int i) ? i : -1;

    /// <summary>불투명으로 본 색이 팔레트에 있는지.</summary>
    public bool Contains(Color32 color) => _index.ContainsKey(color.Argb | 0xFF000000u);

    /// <summary>픽셀 하나를 맞춘 색: 완전 투명은 그대로, 문턱 아래는 투명, 나머지는 불투명한 팔레트 색(없는 색이면 가장 가까운 색).</summary>
    public Color32 Snap(Color32 color)
    {
        if (color.A < AlphaThreshold) return color.A == 0 ? color : default;
        uint argb = color.Argb | 0xFF000000u;
        return _index.ContainsKey(argb) ? new Color32(argb) : _remap.Nearest(new Color32(argb));
    }

    /// <summary>픽셀이 들어갈 칸 번호: 문턱 아래(투명)면 -1, 아니면 그 색(없는 색이면 가장 가까운 색)의 칸.</summary>
    public int SnapIndex(Color32 color)
    {
        if (color.A < AlphaThreshold) return -1;
        uint argb = color.Argb | 0xFF000000u;
        return _index.TryGetValue(argb, out int i) ? i : _index[_remap.Nearest(new Color32(argb)).Argb];
    }

    /// <summary>그림의 모든 픽셀이 맞는지(완전 투명이거나 팔레트 색).</summary>
    public bool Conforms(PixelImage image) => FirstViolation(image.Pixels) < 0;

    /// <summary>맞지 않는 픽셀 수.</summary>
    public long CountViolations(PixelImage image)
    {
        long n = 0;
        uint last = 0;
        bool lastOk = true;
        foreach (var c in image.Pixels)
        {
            if (c.Argb != last)
            {
                last = c.Argb;
                lastOk = c.A == 0 || (c.A == 255 && _index.ContainsKey(c.Argb));
            }
            if (!lastOk) n++;
        }
        return n;
    }

    private int FirstViolation(Color32[] px)
    {
        uint last = 0;
        for (int i = 0; i < px.Length; i++)
        {
            var c = px[i];
            if (c.Argb == last) continue;
            if (c.A != 0 && (c.A != 255 || !_index.ContainsKey(c.Argb))) return i;
            last = c.Argb;
        }
        return -1;
    }

    /// <summary>그림을 그 자리에서 맞춘다. 바뀐 픽셀 수를 돌려준다.</summary>
    public int Conform(PixelImage image) => ConformFrom(image.Pixels, 0, null);

    /// <summary>
    /// 스트로크 확정용: <paramref name="before"/>(같은 크기, 이미 맞는 그림)와 달라진 픽셀만 그 자리에서 맞춘다. 바뀐 픽셀 수를 돌려준다.
    /// </summary>
    public int ConformChanged(PixelImage image, PixelImage before) => ConformFrom(image.Pixels, 0, before.Pixels);

    /// <summary>맞춘 사본(이미 맞으면 null). 원본은 그대로.</summary>
    public PixelImage? Conformed(PixelImage image)
    {
        int first = FirstViolation(image.Pixels);
        if (first < 0) return null;
        var copy = image.Clone();
        ConformFrom(copy.Pixels, first, null);
        return copy;
    }

    /// <summary>
    /// 인덱스 모드로 바꿀 때의 그림 하나: <paramref name="dither"/>가 있으면 팔레트에 없는 색을 두 팔레트 색 무늬로 바꾼 뒤(<see cref="PaletteRemap.Apply"/>) 맞춘다.
    /// 바뀐 것이 없으면 null. 원본은 그대로.
    /// </summary>
    public PixelImage? Converted(PixelImage image, PaletteDither dither)
    {
        if (dither == PaletteDither.None) return Conformed(image);
        if (Conforms(image)) return null;
        var copy = image.Clone();
        _remap.Apply(copy, dither);
        ConformFrom(copy.Pixels, 0, null);
        return copy;
    }

    private int ConformFrom(Color32[] px, int start, Color32[]? before)
    {
        int changed = 0;
        // 같은 색이 이어지는 일이 많아 바로 앞 결과를 다시 쓴다(완전 투명 0은 그대로).
        uint last = 0, lastOut = 0;
        for (int i = start; i < px.Length; i++)
        {
            uint v = px[i].Argb;
            if (before is not null && before[i].Argb == v) continue;
            if (v != last)
            {
                last = v;
                lastOut = Snap(px[i]).Argb;
            }
            if (lastOut == v) continue;
            px[i] = new Color32(lastOut);
            changed++;
        }
        return changed;
    }
}
