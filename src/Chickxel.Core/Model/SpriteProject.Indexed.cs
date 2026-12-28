using System.Drawing;
using Chickxel.Core.Edit;
using Chickxel.Core.Localization;
using Chickxel.Core.Pixelate;

namespace Chickxel.Core.Model;

/// <summary>문서의 색 모드.</summary>
public enum ColorMode
{
    /// <summary>RGBA: 픽셀마다 아무 색·알파.</summary>
    Rgba,
    /// <summary>
    /// 인덱스 색: 저장된 셀 픽셀은 완전 투명이거나 문서 팔레트(<see cref="SpriteProject.Palette"/>)의 한 색과 정확히 같다.
    /// 팔레트 칸의 색을 바꾸면 그 색 픽셀이 문서 전체에서 따라 바뀐다.
    /// </summary>
    Indexed,
}

// 인덱스 색 모드와 문서 팔레트. 셀은 늘 RGBA로 저장하고(파일 형식·도구는 그대로), 인덱스 모드에서는 편집이 확정될 때마다 새로 들어온 픽셀을
// 팔레트에 맞춘다: 구조 편집은 Edit 끝(ConformEdit), 스트로크는 확정 때(ConformStroke), 파일은 읽은 뒤(ConformLoaded).
// 타일맵 레이어는 셀이 없고 타일셋 그림(여러 문서가 같이 쓰는 에셋)을 그리므로 맞추지 않는다 — 레이어 효과처럼 그릴 때 계산하는 것이다.
public sealed partial class SpriteProject
{
    /// <summary>문서 팔레트에 담을 수 있는 색 수.</summary>
    public const int MaxPaletteColors = IndexedPalette.MaxColors;

    private ColorMode _colorMode;
    /// <summary>문서 팔레트(불투명한 서로 다른 색, 칸 차례). 바꿀 때마다 새 배열로 갈아 끼운다(실행취소 사본이 참조만 담음).</summary>
    private Color32[] _palette = [];
    private IndexedPalette? _indexed;

    /// <summary>색 모드. 바꿀 때는 <see cref="ConvertToIndexed"/>·<see cref="ConvertToRgba"/>(실행취소됨).</summary>
    public ColorMode ColorMode => _colorMode;

    /// <summary>인덱스 색 모드인지.</summary>
    public bool IsIndexed => _colorMode == ColorMode.Indexed;

    /// <summary>
    /// 문서 팔레트(칸 차례, 모두 불투명·서로 다른 색, 최대 <see cref="MaxPaletteColors"/>개). 인덱스 모드에서는 하나 이상이고 셀 픽셀이 이 색들로 제한된다.
    /// RGB 모드에서는 문서에 함께 저장되는 색 목록일 뿐이다(비어 있을 수 있음). 바꿀 때는 팔레트 메서드로(실행취소됨).
    /// </summary>
    public IReadOnlyList<Color32> Palette => _palette;

    /// <summary>인덱스 모드의 색 맞추기(지금 팔레트 기준 — 팔레트가 바뀌면 새로 만든다). RGB 모드면 null. UI 스레드 전용.</summary>
    public IndexedPalette? Indexed
    {
        get
        {
            if (_colorMode != ColorMode.Indexed) return null;
            if (_indexed is null || !ReferenceEquals(_indexed.Source, _palette)) _indexed = new IndexedPalette(_palette);
            return _indexed;
        }
    }

    /// <summary>문서 팔레트에서 색의 칸 번호(불투명으로 보고 찾음, 없으면 -1).</summary>
    public int PaletteIndexOf(Color32 color)
    {
        uint argb = color.Argb | 0xFF000000u;
        for (int i = 0; i < _palette.Length; i++)
            if (_palette[i].Argb == argb) return i;
        return -1;
    }

    // ───────────── 색 모드 ─────────────

    /// <summary>
    /// 인덱스 색 모드로 바꾼다(실행취소 한 단계): 문서 팔레트를 <paramref name="palette"/>(<see cref="IndexedPalette.Normalize"/>로 다듬음)로 두고 저장된 모든 셀
    /// (모든 레이어·프레임·스킨, 캔버스 밖 그림, 잠긴 레이어 포함)을 맞춘다 — 알파는 문턱(<see cref="IndexedPalette.AlphaThreshold"/>)으로 투명/불투명,
    /// 팔레트에 없는 색은 가장 가까운 색(<paramref name="dither"/>가 있으면 두 팔레트 색 무늬). 이미 인덱스 모드면 팔레트를 바꾸고 다시 맞춘다.
    /// 남는 색이 없거나 <see cref="MaxPaletteColors"/>개를 넘으면 <see cref="ArgumentException"/>.
    /// </summary>
    public void ConvertToIndexed(IEnumerable<Color32> palette, PaletteDither dither = PaletteDither.None)
    {
        var colors = RequirePalette(palette, allowEmpty: false);
        var target = new IndexedPalette(colors);
        Edit(DomainStrings.Indexed_ConvertToIndexed, ProjectChange.Pixels | ProjectChange.Settings, () =>
        {
            if (dither != PaletteDither.None) MapStoredImages(image => target.Converted(image, dither));
            _palette = colors;
            _colorMode = ColorMode.Indexed;
            _indexed = target;
        });
    }

    /// <summary>RGB 색 모드로 바꾼다(실행취소 한 단계): 그림과 문서 팔레트는 그대로 두고 제한만 푼다. 이미 RGB면 아무것도 하지 않는다.</summary>
    public void ConvertToRgba()
    {
        if (_colorMode == ColorMode.Rgba) return;
        Edit(DomainStrings.Indexed_ConvertToRgba, ProjectChange.Settings, () => _colorMode = ColorMode.Rgba);
    }

    // ───────────── 문서 팔레트 ─────────────

    /// <summary>
    /// 칸 <paramref name="index"/>의 색을 바꾼다(실행취소 한 단계). 인덱스 모드면 문서 전체(모든 레이어·프레임·스킨의 셀과 캔버스 밖 그림, 잠긴 레이어 포함)에서
    /// 예전 색 픽셀이 새 색으로 바뀐다. 색은 불투명으로 본다. 같은 색이면 아무것도 하지 않고, 다른 칸에 이미 있는 색이면 <see cref="ArgumentException"/>
    /// (두 칸을 하나로 하려면 <see cref="MergePaletteColors"/>).
    /// </summary>
    public void SetPaletteColor(int index, Color32 color)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)index, (uint)_palette.Length, nameof(index));
        var next = Opaque(color);
        var old = _palette[index];
        if (old == next) return;
        if (PaletteIndexOf(next) >= 0) throw new ArgumentException(DomainStrings.Indexed_DuplicateColor, nameof(color));
        var colors = (Color32[])_palette.Clone();
        colors[index] = next;
        ApplyPalette(DomainStrings.Indexed_ChangeColor, colors, new Dictionary<uint, Color32> { [old.Argb] = next });
    }

    /// <summary>
    /// 색을 칸 <paramref name="index"/>(없으면 맨 끝)에 더한다(실행취소 한 단계, 그림은 그대로). 더한 칸 번호를 돌려준다.
    /// 이미 있는 색이면 더하지 않고 그 칸 번호를 돌려준다. 가득 찼으면 <see cref="InvalidOperationException"/>.
    /// </summary>
    public int AddPaletteColor(Color32 color, int? index = null)
    {
        var next = Opaque(color);
        if (PaletteIndexOf(next) is >= 0 and var existing) return existing;
        if (_palette.Length >= MaxPaletteColors) throw new InvalidOperationException(DomainStrings.FormatIndexed_PaletteFull(max: MaxPaletteColors));
        int at = Math.Clamp(index ?? _palette.Length, 0, _palette.Length);
        var colors = new List<Color32>(_palette);
        colors.Insert(at, next);
        ApplyPalette(DomainStrings.Indexed_AddColor, [.. colors], null);
        return at;
    }

    /// <summary>
    /// 칸들을 지운다(실행취소 한 단계). 인덱스 모드면 지운 색 픽셀은 남은 색 중 가장 가까운 색이 된다 — 마지막 색까지 지우려 하면 <see cref="InvalidOperationException"/>.
    /// 지운 칸 수를 돌려준다.
    /// </summary>
    public int RemovePaletteColors(IEnumerable<int> indices)
    {
        var drop = indices.Where(i => (uint)i < (uint)_palette.Length).ToHashSet();
        if (drop.Count == 0) return 0;
        var colors = _palette.Where((_, i) => !drop.Contains(i)).ToArray();
        if (IsIndexed && colors.Length == 0) throw new InvalidOperationException(DomainStrings.Indexed_NeedOneColor);
        ApplyPalette(DomainStrings.Indexed_RemoveColor, colors, null);
        return drop.Count;
    }

    /// <summary>칸을 <paramref name="from"/>에서 <paramref name="to"/>(옮긴 뒤의 번호)로 옮긴다(실행취소 한 단계, 그림은 그대로).</summary>
    public void MovePaletteColor(int from, int to)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)from, (uint)_palette.Length, nameof(from));
        to = Math.Clamp(to, 0, _palette.Length - 1);
        if (from == to) return;
        var colors = new List<Color32>(_palette);
        var c = colors[from];
        colors.RemoveAt(from);
        colors.Insert(to, c);
        ApplyPalette(DomainStrings.Indexed_MoveColor, [.. colors], null);
    }

    /// <summary>
    /// 문서 팔레트를 통째로 바꾼다(실행취소 한 단계 — 정렬·앱 팔레트 가져오기). <paramref name="palette"/>는 <see cref="IndexedPalette.Normalize"/>로 다듬는다.
    /// 인덱스 모드면 새 팔레트에 없는 색 픽셀은 가장 가까운 색이 되고(순서만 바꾸면 그림은 그대로), 남는 색이 없으면 <see cref="ArgumentException"/>.
    /// 같은 팔레트면 아무것도 하지 않고 false.
    /// </summary>
    public bool SetPalette(IEnumerable<Color32> palette, string? label = null)
    {
        var colors = RequirePalette(palette, allowEmpty: !IsIndexed);
        if (colors.AsSpan().SequenceEqual(_palette)) return false;
        ApplyPalette(label ?? DomainStrings.Indexed_SetPalette, colors, null);
        return true;
    }

    /// <summary>
    /// 칸 <paramref name="from"/>을 지우고 그 색 픽셀을 칸 <paramref name="into"/>의 색으로 바꾼다(실행취소 한 단계 — 인덱스 모드가 아니면 칸만 지움).
    /// </summary>
    public void MergePaletteColors(int from, int into)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)from, (uint)_palette.Length, nameof(from));
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)into, (uint)_palette.Length, nameof(into));
        if (from == into) return;
        ApplyPalette(DomainStrings.Indexed_MergeColors, _palette.Where((_, i) => i != from).ToArray(),
            new Dictionary<uint, Color32> { [_palette[from].Argb] = _palette[into] });
    }

    /// <summary>
    /// 거의 같은 색 합치기(실행취소 한 단계): 앞 칸부터 보며, 이미 남기기로 한 색과 OKLab 거리가 <paramref name="threshold"/> 이하인 칸은 지우고
    /// 그 색 픽셀을 가장 가까운 남긴 색으로 바꾼다(인덱스 모드가 아니면 칸만 지움). 합친(지운) 칸 수를 돌려준다(0이면 기록 없음).
    /// </summary>
    public int MergeSimilarPaletteColors(double threshold)
    {
        var plan = SimilarPaletteColors(_palette, threshold);
        if (plan.Count == 0) return 0;
        var map = plan.ToDictionary(kv => _palette[kv.Key].Argb, kv => _palette[kv.Value]);
        ApplyPalette(DomainStrings.Indexed_MergeColors, _palette.Where((_, i) => !plan.ContainsKey(i)).ToArray(), map);
        return plan.Count;
    }

    /// <summary>
    /// <see cref="MergeSimilarPaletteColors"/>가 합칠 칸: 지울 칸 번호 → 그 색이 합쳐질 칸 번호(미리 보기용). 문턱 0은 아무것도 합치지 않는다
    /// (팔레트 색은 서로 다르므로).
    /// </summary>
    public static IReadOnlyDictionary<int, int> SimilarPaletteColors(IReadOnlyList<Color32> palette, double threshold)
    {
        var plan = new Dictionary<int, int>();
        if (!(threshold > 0)) return plan;
        var labs = palette.Select(OkLab.FromColor).ToArray();
        var kept = new List<int>();
        for (int i = 0; i < palette.Count; i++)
        {
            int best = -1;
            float bestD = float.MaxValue;
            foreach (int k in kept)
            {
                float d = Lab.Distance(labs[i], labs[k]);
                if (d < bestD) { bestD = d; best = k; }
            }
            if (best >= 0 && bestD <= threshold) plan[i] = best;
            else kept.Add(i);
        }
        return plan;
    }

    /// <summary>
    /// 칸마다 그 색을 쓰는 픽셀 수(저장된 모든 셀과 캔버스 밖 그림 — 링크된 셀이 같이 쓰는 그림은 한 번만 셈)와, 투명이 아니면서 팔레트에 없는 픽셀 수
    /// (인덱스 모드에서는 늘 0).
    /// </summary>
    public (long[] Counts, long Other) PaletteUsage()
    {
        var counts = new long[_palette.Length];
        long other = 0;
        var index = new Dictionary<uint, int>(_palette.Length);
        for (int i = 0; i < _palette.Length; i++) index[_palette[i].Argb] = i;
        foreach (var image in StoredImages())
        {
            uint last = 0;
            int lastIndex = -2; // -2 = 투명
            foreach (var c in image.Pixels)
            {
                if (c.Argb != last)
                {
                    last = c.Argb;
                    lastIndex = c.A == 0 ? -2 : c.A == 255 && index.TryGetValue(c.Argb, out int i) ? i : -1;
                }
                if (lastIndex >= 0) counts[lastIndex]++;
                else if (lastIndex == -1) other++;
            }
        }
        return (counts, other);
    }

    /// <summary>안 쓰는 색(쓰인 픽셀 수 0) 칸을 지운다(실행취소 한 단계). 인덱스 모드에서 모든 칸이 안 쓰이면 첫 칸은 남긴다. 지운 칸 수를 돌려준다.</summary>
    public int RemoveUnusedPaletteColors()
    {
        var (counts, _) = PaletteUsage();
        var unused = Enumerable.Range(0, counts.Length).Where(i => counts[i] == 0).ToList();
        if (IsIndexed && unused.Count == counts.Length && unused.Count > 0) unused.RemoveAt(0);
        if (unused.Count == 0) return 0;
        var drop = unused.ToHashSet();
        ApplyPalette(DomainStrings.Indexed_RemoveUnused, _palette.Where((_, i) => !drop.Contains(i)).ToArray(), null);
        return unused.Count;
    }

    /// <summary>
    /// 저장된 그림에서 투명이 아닌 픽셀의 색(알파 문턱으로 불투명하게 본 색)을 많이 쓰인 순서로(같으면 색 값 순). 문턱 아래 픽셀은 세지 않는다.
    /// 인덱스 모드로 바꿀 때 "그림의 색 그대로"의 팔레트다.
    /// </summary>
    public List<Color32> UsedColors()
    {
        var counts = new Dictionary<uint, long>();
        foreach (var image in StoredImages())
        {
            uint last = 0;
            long run = 0;
            foreach (var c in image.Pixels)
            {
                uint argb = c.A < IndexedPalette.AlphaThreshold ? 0 : c.Argb | 0xFF000000u;
                if (argb == last) { run++; continue; }
                if (last != 0) counts[last] = counts.GetValueOrDefault(last) + run;
                last = argb;
                run = 1;
            }
            if (last != 0) counts[last] = counts.GetValueOrDefault(last) + run;
        }
        return counts.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Select(kv => new Color32(kv.Key)).ToList();
    }

    /// <summary>
    /// 저장된 그림의 색을 <paramref name="count"/>색 이하로 줄인 팔레트(인덱스 모드로 바꿀 때 "색 줄이기"): 이미 그 이하면 쓰인 색 그대로(많이 쓰인 순),
    /// 아니면 k-평균(<see cref="PaletteBuilder.KMeans"/>, OKLab)으로 고른 색. 그림이 비어 있으면 빈 목록.
    /// </summary>
    public List<Color32> ReducedColors(int count)
    {
        count = Math.Clamp(count, 1, MaxPaletteColors);
        var used = UsedColors();
        if (used.Count <= count) return used;
        var hist = PaletteBuilder.Histogram(StoredImages().Select(Thresholded));
        return [.. IndexedPalette.Normalize(PaletteBuilder.KMeans(hist, count).Palette)];

        // 문턱 아래 픽셀은 투명으로 보고 색을 세지 않는다(인덱스 모드에서 사라질 픽셀).
        static PixelImage Thresholded(PixelImage image)
        {
            if (!image.Pixels.Any(c => c.A != 0 && c.A < IndexedPalette.AlphaThreshold)) return image;
            var copy = image.Clone();
            var px = copy.Pixels;
            for (int i = 0; i < px.Length; i++)
                if (px[i].A < IndexedPalette.AlphaThreshold) px[i] = default;
            return copy;
        }
    }

    // ───────────── 불변식 ─────────────

    /// <summary>
    /// 인덱스 모드의 불변식을 어기는 픽셀 수: 저장된 셀·캔버스 밖 그림에서 완전 투명도 팔레트 색도 아닌 픽셀(RGB 모드면 0). 시험·진단용 — 정상이면 늘 0이다.
    /// </summary>
    public long CountIndexedViolations()
    {
        if (Indexed is not { } palette) return 0;
        long n = 0;
        foreach (var image in StoredImages()) n += palette.CountViolations(image);
        return n;
    }

    /// <summary>저장된 그림(셀 + 캔버스 밖 그림)을 같은 그림은 한 번씩.</summary>
    private IEnumerable<PixelImage> StoredImages()
    {
        var seen = new HashSet<PixelImage>(ReferenceEqualityComparer.Instance);
        foreach (var image in _cels.Values)
            if (seen.Add(image)) yield return image;
        foreach (var o in _overflow.Values)
            if (seen.Add(o.Image)) yield return o.Image;
    }

    private static Color32 Opaque(Color32 color) => new(color.Argb | 0xFF000000u);

    private Color32[] RequirePalette(IEnumerable<Color32> palette, bool allowEmpty)
    {
        var colors = IndexedPalette.Normalize(palette);
        if (colors.Length == 0 && !allowEmpty) throw new ArgumentException(DomainStrings.Palette_NoOpaqueColors, nameof(palette));
        if (colors.Length > MaxPaletteColors) throw new ArgumentException(DomainStrings.FormatIndexed_PaletteFull(max: MaxPaletteColors), nameof(palette));
        return colors;
    }

    /// <summary>
    /// 팔레트를 바꾸는 편집 하나: 인덱스 모드면 먼저 <paramref name="map"/>(예전 색 → 새 색)대로 픽셀을 바꾸고, 그래도 새 팔레트에 없는 색은
    /// Edit 끝(<see cref="ConformEdit"/>)에서 가장 가까운 색이 된다. RGB 모드면 팔레트만 바꾼다.
    /// </summary>
    private void ApplyPalette(string label, Color32[] colors, Dictionary<uint, Color32>? map)
    {
        Edit(label, IsIndexed ? ProjectChange.Pixels | ProjectChange.Settings : ProjectChange.Settings, () =>
        {
            if (IsIndexed && map is { Count: > 0 }) MapStoredImages(image => Recolored(image, map));
            _palette = colors;
        });
    }

    /// <summary><paramref name="map"/>에 든 색(불투명) 픽셀을 바꾼 사본. 그런 픽셀이 없으면 null.</summary>
    private static PixelImage? Recolored(PixelImage image, Dictionary<uint, Color32> map)
    {
        PixelImage? copy = null;
        var src = image.Pixels;
        uint last = 0;
        Color32 lastTo = default;
        bool lastHit = false;
        for (int i = 0; i < src.Length; i++)
        {
            uint v = src[i].Argb;
            if (v != last)
            {
                last = v;
                lastHit = map.TryGetValue(v, out lastTo);
            }
            if (!lastHit) continue;
            copy ??= image.Clone();
            copy.Pixels[i] = lastTo;
        }
        return copy;
    }

    /// <summary>
    /// 저장된 그림(셀 + 캔버스 밖 그림)마다 한 번씩 <paramref name="map"/>을 부르고 새 그림을 돌려주면 그것으로 바꿔 넣는다(null = 그대로).
    /// 같은 그림을 같이 쓰던 셀(링크)은 바꾼 뒤에도 같은 새 그림을 같이 쓰고 링크 색도 따라간다. Edit 안에서(또는 기록 없는 프로젝트에).
    /// </summary>
    private void MapStoredImages(Func<PixelImage, PixelImage?> map)
    {
        var done = new Dictionary<PixelImage, PixelImage?>(ReferenceEqualityComparer.Instance);
        PixelImage? Mapped(PixelImage image)
        {
            if (!done.TryGetValue(image, out var result)) done[image] = result = map(image);
            return result;
        }
        foreach (var key in _cels.Keys.ToList())
        {
            var cel = _cels[key];
            if (Mapped(cel) is not { } next) continue;
            InheritLinkTag(cel, next);
            _cels[key] = next;
        }
        // 캔버스 밖 그림은 내용을 꼭 맞게 감싸야 하므로(문턱 아래 픽셀이 투명이 되면 줄거나 없어짐) 다시 자른다. 같이 쓰던 그림은 바꾼 뒤에도 같이 쓴다.
        var fitted = new Dictionary<(PixelImage Image, Point Origin), CelOverflow?>();
        foreach (var (key, o) in _overflow.ToList())
        {
            if (Mapped(o.Image) is not { } next) continue;
            if (!fitted.TryGetValue((next, o.Origin), out var overflow)) fitted[(next, o.Origin)] = overflow = OutsideOf(next, o.Origin, Size);
            SetOverflow(key, overflow);
        }
    }

    /// <summary>
    /// Edit 끝(전 상태 <paramref name="before"/>): 인덱스 모드면 이번 편집에서 새로 들어온 셀 그림·캔버스 밖 그림을 팔레트에 맞춘다 — 셀을 바꾸는 모든 구조 편집
    /// (셀 바꿔 넣기·여러 셀 변환·옮기기·변형·크기 바꾸기·합치기·붙여넣기 등)이 이 한 곳을 지난다. 맞지 않는 그림은 맞춘 사본으로 갈아 끼운다
    /// (들어온 그림은 다른 문서·클립보드와 같이 쓸 수 있어 그 자리에서 고치지 않는다). 전 상태에 있던 그림은 이미 맞으므로 다시 보지 않고,
    /// 이번 편집에서 팔레트나 색 모드가 바뀌었으면 모든 그림을 본다. RGB 모드면 아무것도 하지 않는다.
    /// </summary>
    private void ConformEdit(Snapshot before)
    {
        if (Indexed is not { } palette) return;
        HashSet<PixelImage>? known = null;
        if (before.SameIndexed(this))
        {
            known = new HashSet<PixelImage>(ReferenceEqualityComparer.Instance);
            foreach (var kv in before.Cels) known.Add(kv.Value);
            foreach (var kv in before.Overflow) known.Add(kv.Value.Image);
        }
        MapStoredImages(image => known is not null && known.Contains(image) ? null : palette.Conformed(image));
    }

    /// <summary>
    /// 스트로크 확정 직전: 인덱스 모드면 이 스트로크에서 바뀐 픽셀을 그 자리에서 팔레트에 맞춘다(스트로크 그림은 이 문서의 셀이다). 바꾼 픽셀이 있으면 true.
    /// </summary>
    private bool ConformStroke(StrokeState s) => Indexed is { } palette && palette.ConformChanged(s.Image, s.Before) > 0;

    /// <summary>
    /// 파일 읽기·새 문서용(기록 없음): 색 모드와 문서 팔레트를 넣는다. 인덱스 모드인데 쓸 수 있는 색이 없으면 RGB 모드로 둔다(손상된 파일).
    /// 셀을 다 넣은 뒤 <see cref="ConformLoaded"/>를 부른다.
    /// </summary>
    internal void SetIndexedRaw(ColorMode mode, IEnumerable<Color32>? palette)
    {
        var colors = IndexedPalette.Normalize(palette ?? []);
        if (colors.Length > MaxPaletteColors) colors = colors[..MaxPaletteColors];
        _palette = colors;
        _colorMode = mode == ColorMode.Indexed && colors.Length > 0 ? ColorMode.Indexed : ColorMode.Rgba;
        _indexed = null;
    }

    /// <summary>
    /// 파일 읽기·새 문서용(기록 없음): 인덱스 모드면 넣은 셀을 모두 팔레트에 맞춘다 — 남이 준 파일은 팔레트 밖 색이 들어 있을 수 있다. 맞춘 그림이 있으면 true.
    /// </summary>
    internal bool ConformLoaded()
    {
        if (Indexed is not { } palette) return false;
        bool changed = false;
        MapStoredImages(image =>
        {
            var next = palette.Conformed(image);
            changed |= next is not null;
            return next;
        });
        return changed;
    }

    /// <summary>
    /// 팔레트 PNG를 연 새 문서를 인덱스 모드로 시작한다(기록 없음, 수정됨 표시는 그대로): 문서 팔레트 = <paramref name="palette"/>(다듬은 것), 셀을 맞춘다.
    /// 쓸 수 있는 색이 없으면 RGB 모드 그대로이고 false.
    /// </summary>
    public bool StartIndexed(IEnumerable<Color32> palette)
    {
        if (History.CanUndo || History.CanRedo) throw new InvalidOperationException();
        SetIndexedRaw(ColorMode.Indexed, palette);
        ConformLoaded();
        return IsIndexed;
    }

    private sealed partial class Snapshot
    {
        private ColorMode _colorMode;
        private Color32[] _palette = [];

        public ColorMode ColorMode => _colorMode;
        public Color32[] Palette => _palette;

        /// <summary>색 모드와 문서 팔레트가 이 상태와 같은지(팔레트는 바꿀 때마다 새 배열이라 참조로 견줌).</summary>
        public bool SameIndexed(SpriteProject p) => _colorMode == p._colorMode && ReferenceEquals(_palette, p._palette);

        private void RestoreIndexed(SpriteProject p)
        {
            p._colorMode = _colorMode;
            p._palette = _palette;
        }
    }
}
