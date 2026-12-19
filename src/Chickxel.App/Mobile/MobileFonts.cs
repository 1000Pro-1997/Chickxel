using System.Diagnostics.CodeAnalysis;
using Avalonia.Media.Fonts;
using Avalonia.Platform;

namespace Chickxel.App;

/// <summary>
/// 모바일 화면 글꼴: Android의 한·중·일 글꼴(Noto Sans CJK)은 보통 굵기 하나뿐이라, 시스템 글꼴 목록으로 굵은 글씨를 찾으면 한글이 없는
/// 글꼴(Roboto)로 떨어져 네모로 보인다. 글꼴 파일을 직접 읽어 굵은 글씨는 굵게 흉내 내 만든다(<see cref="AppTheme.FontFamily"/>).
/// </summary>
internal sealed class MobileFonts : FontCollectionBase
{
    /// <summary>이 모음의 글꼴 이름(<see cref="AppTheme.FontFamily"/>에 씀).</summary>
    public const string FamilyUri = "fonts:ChickxelMobile#" + FamilyName;

    private const string FamilyName = "Chickxel CJK";

    /// <summary>찾아볼 글꼴 파일(앞에 있는 것부터). AOSP·Pixel·삼성 기기 모두 이 파일을 둔다.</summary>
    private static readonly string[] Candidates = ["/system/fonts/NotoSansCJK-Regular.ttc", "/system/fonts/NotoSansCJKkr-Regular.otf"];

    private readonly List<FontFamily> _families = [];
    private string? _path;
    private IFontManagerImpl? _fontManager;

    public override Uri Key { get; } = new("fonts:ChickxelMobile");

    public override int Count => _families.Count;

    public override FontFamily this[int index] => _families[index];

    public override IEnumerator<FontFamily> GetEnumerator() => _families.GetEnumerator();

    /// <summary>앱 시작 때 한 번(글꼴 파일이 없는 기기면 아무것도 안 함 — 기본 글꼴로 그림).</summary>
    public static void Install()
    {
        if (OperatingSystem.IsAndroid()) FontManager.Current.AddFontCollection(new MobileFonts());
    }

    public override void Initialize(IFontManagerImpl fontManager)
    {
        _fontManager = fontManager;
        _path = Candidates.FirstOrDefault(File.Exists);
        if (_path is null || !Create(FontSimulations.None, out var regular)) return;
        _families.Add(new FontFamily(Key, FamilyName));
        _glyphTypefaceCache.GetOrAdd(FamilyName, _ => new()).TryAdd(Regular, regular);
    }

    public override bool TryGetGlyphTypeface(string familyName, FontStyle style, FontWeight weight, FontStretch stretch,
        [NotNullWhen(true)] out IGlyphTypeface? glyphTypeface)
    {
        glyphTypeface = null;
        if (!_glyphTypefaceCache.TryGetValue(FamilyName, out var faces)) return false;
        // 굵기·기울임만 가린다(굵게 = 600 이상).
        var key = new FontCollectionKey(style == FontStyle.Normal ? FontStyle.Normal : FontStyle.Oblique,
            weight >= FontWeight.SemiBold ? FontWeight.Bold : FontWeight.Normal, FontStretch.Normal);
        if (faces.TryGetValue(key, out glyphTypeface) && glyphTypeface is not null) return true;
        var sim = (key.Weight == FontWeight.Bold ? FontSimulations.Bold : FontSimulations.None)
                  | (key.Style == FontStyle.Oblique ? FontSimulations.Oblique : FontSimulations.None);
        if (Create(sim, out glyphTypeface))
        {
            faces.TryAdd(key, glyphTypeface);
            return true;
        }
        return faces.TryGetValue(Regular, out glyphTypeface) && glyphTypeface is not null;
    }

    private static readonly FontCollectionKey Regular = new(FontStyle.Normal, FontWeight.Normal, FontStretch.Normal);

    /// <summary>
    /// 글꼴 파일 스트림으로 글리프 서체 만들기(<c>IFontManagerImpl.TryCreateGlyphTypeface(Stream, FontSimulations, out)</c>). Avalonia 참조 어셈블리에는
    /// 숨겨진 플랫폼 API라 리플렉션으로 부른다(내장 글꼴 모음 <c>EmbeddedFontCollection</c>이 쓰는 것과 같은 길).
    /// </summary>
    private static readonly System.Reflection.MethodInfo? CreateFromStream = typeof(IFontManagerImpl).GetMethod("TryCreateGlyphTypeface",
        [typeof(Stream), typeof(FontSimulations), typeof(IGlyphTypeface).MakeByRefType()]);

    private bool Create(FontSimulations simulations, [NotNullWhen(true)] out IGlyphTypeface? glyphTypeface)
    {
        glyphTypeface = null;
        if (_path is null || _fontManager is null || CreateFromStream is null) return false;
        object?[] args = [File.OpenRead(_path), simulations, null];
        if (CreateFromStream.Invoke(_fontManager, args) is not true) return false;
        glyphTypeface = (IGlyphTypeface)args[2]!;
        return true;
    }
}
