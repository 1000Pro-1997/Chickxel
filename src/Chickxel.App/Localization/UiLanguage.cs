using System.Globalization;
using System.Resources;
using System.Text;
using Chickxel.Core.Localization;

namespace Chickxel.App.Localization;

/// <summary>
/// 고를 수 있는 화면 언어. <see cref="Csv"/> = 언어 폴더에 그 언어의 CSV가 있음(내장·함께 담은 언어면 그 위에 덮어씀).
/// <see cref="Bundled"/> = 앱에 번역 CSV를 담아 내보내는 언어(<see cref="UiLanguage.Bundled"/>).
/// </summary>
public sealed record UiLanguageInfo(string Code, string Name, bool BuiltIn, bool Csv, bool Bundled = false)
{
    /// <summary>언어 목록에 보일 이름.</summary>
    public string Label => BuiltIn || Bundled
        ? Csv ? UiStrings.FormatLanguage_WithCsv(Name) : Name
        : $"{Name} ({Code})";
}

/// <summary>
/// 화면 언어. 내장 언어 = 한국어(기본 리소스)·영어(*.en.resx). 함께 담은 언어(<see cref="Bundled"/>) = 앱에 넣은 번역 CSV(<c>Localization/Languages</c>).
/// 언어 폴더(<see cref="Folder"/>)의 <c>&lt;언어 코드&gt;.csv</c>는 같은 코드의 내장·함께 담은 언어 위에 덮어쓰고(지우면 원래 문구로 돌아감),
/// 그 밖의 코드면 새 언어가 된다(빈 칸은 영어).
/// 앱이 뜨기 전에 한 번 정한다(정적 필드에 담긴 문구도 있으므로 바꾸면 다시 시작).
/// </summary>
public static class UiLanguage
{
    public const string Korean = "ko";
    public const string English = "en";

    private static readonly (string Code, string Name)[] BuiltIns = [(Korean, "한국어"), (English, "English")];

    /// <summary>
    /// 앱에 번역 CSV를 담아 내보내는 언어(코드, 그 언어로 쓴 이름) — 목록에 이 순서로 보인다. 파일 = <c>Localization/Languages/&lt;코드&gt;.csv</c>.
    /// 칸마다 번역한 영어 원문(#source)을 적어 두어, 앱에서 영어 문구가 바뀌면 그 문구는 다시 번역할 때까지 영어로 보인다.
    /// </summary>
    public static readonly (string Code, string Name)[] Bundled =
    [
        ("zh-Hans", "简体中文"), ("zh-Hant", "繁體中文"), ("ja", "日本語"), ("es", "Español"),
        ("pt-BR", "Português (Brasil)"), ("de", "Deutsch"), ("fr", "Français"), ("ru", "Русский"), ("tr", "Türkçe"),
        ("id", "Bahasa Indonesia"), ("vi", "Tiếng Việt"), ("th", "ไทย"),
    ];

    /// <summary>번역할 문구 표(CSV 키의 앞부분)와 그 리소스.</summary>
    private static readonly (string Table, ResourceManager Resources)[] Tables =
    [
        (nameof(UiStrings), UiStrings.ResourceManager),
        (nameof(MainStrings), MainStrings.ResourceManager),
        (nameof(StartStrings), StartStrings.ResourceManager),
        (nameof(CoreStrings), CoreStrings.ResourceManager),
        (nameof(DomainStrings), DomainStrings.ResourceManager),
        (nameof(ScriptApiStrings), ScriptApiStrings.ResourceManager),
        (nameof(ScriptGuideStrings), ScriptGuideStrings.ResourceManager),
    ];

    /// <summary>CSV로 더한 언어를 두는 폴더(<c>&lt;설정 폴더&gt;/Chickxel/Languages</c>).</summary>
    public static string Folder => Path.Combine(Platform.AppFolder, "Languages");

    /// <summary>지금 쓰는 언어 코드(<see cref="Apply"/>로 정함).</summary>
    public static string Current { get; private set; } = English;

    /// <summary>컴퓨터 화면 언어(<see cref="Apply"/>가 CurrentUICulture를 바꾸기 전 값 — 처음 쓰기 전에 정적 초기화로 잡음). 설정 초기화가 언어를 다시 고를 때도 쓴다.</summary>
    public static CultureInfo SystemCulture { get; } = CultureInfo.CurrentUICulture;

    public static bool IsBuiltIn(string code) => BuiltIns.Any(b => Same(b.Code, code));

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static string CsvPath(string code) => Path.Combine(Folder, code + ".csv");

    /// <summary>내장 언어, 함께 담은 언어, 언어 폴더의 CSV 언어(코드 순).</summary>
    public static IReadOnlyList<UiLanguageInfo> Available()
    {
        var custom = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (Directory.Exists(Folder))
        {
            foreach (var path in Directory.EnumerateFiles(Folder, "*.csv"))
            {
                var code = Path.GetFileNameWithoutExtension(path);
                if (!TranslationCsv.IsValidCode(code)) continue;
                if (IsBuiltIn(code) || IsBundled(code))
                {
                    custom[code] = code; // 이름은 내장·함께 담은 것을 쓰므로 읽지 않는다.
                    continue;
                }
                if (ReadUserFile(code) is not { Column: { } column }) continue;
                custom[code] = column.Name;
            }
        }
        var list = BuiltIns.Select(b => new UiLanguageInfo(b.Code, b.Name, true, custom.Remove(b.Code))).ToList();
        list.AddRange(Bundled.Select(b => new UiLanguageInfo(b.Code, b.Name, false, custom.Remove(b.Code), true)));
        list.AddRange(custom.OrderBy(c => c.Key, StringComparer.OrdinalIgnoreCase).Select(c => new UiLanguageInfo(c.Key, c.Value, false, true)));
        return list;
    }

    /// <summary>
    /// 컴퓨터 언어(<paramref name="system"/>, 예: "zh-TW" → "zh-TW"·"zh-Hant"·"zh" 순)에 맞는 언어 코드.
    /// 정확히 맞는 것이 없으면 같은 언어의 다른 지역(예: "pt-PT" → "pt-BR"), 그것도 없으면 영어.
    /// </summary>
    public static string Detect(CultureInfo system, IReadOnlyList<UiLanguageInfo> available)
    {
        for (var c = system; !string.IsNullOrEmpty(c.Name); c = c.Parent)
        {
            if (available.FirstOrDefault(l => Same(l.Code, c.Name)) is { } match) return match.Code;
        }
        var language = system.TwoLetterISOLanguageName;
        if (language.Length > 0 && available.FirstOrDefault(l => l.Code.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase)) is { } region)
            return region.Code;
        return English;
    }

    /// <summary>
    /// <paramref name="code"/>를 화면 문구 언어로 정한다. CSV가 있으면 그 번역을 먼저 쓰고, 빈 칸은 같은 내장 언어(없으면 영어) 문구.
    /// 내장에 없는 코드인데 CSV를 읽지 못하면 영어. 숫자·날짜 형식(CurrentCulture)은 바꾸지 않는다.
    /// </summary>
    public static void Apply(string code)
    {
        bool builtIn = IsBuiltIn(code);
        var overlay = TranslationCsv.IsValidCode(code) ? LoadOverlay(code) : null;
        if (!builtIn && overlay is null) code = English;
        Current = builtIn ? BuiltIns.First(b => Same(b.Code, code)).Code
            : Bundled.FirstOrDefault(b => Same(b.Code, code)).Code ?? code;
        var english = CultureInfo.GetCultureInfo(English);
        CultureInfo culture;
        try
        {
            culture = CultureInfo.GetCultureInfo(Current);
        }
        catch (CultureNotFoundException)
        {
            culture = english;
        }
        Translations.Use(overlay, builtIn ? culture : english);
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    /// <summary>
    /// 언어 폴더의 CSV 번역(표, 키) → 문구. 없거나 읽지 못하면 null. 내장에 없는 언어는 번역할 때와 영어 원문이 달라진 문구를 빼서(<see cref="FreshValues"/>)
    /// 그 문구는 영어로 보인다.
    /// </summary>
    private static Dictionary<(string Table, string Key), string>? LoadOverlay(string code)
    {
        if (ReadFile(code) is not { Column: { } column } file) return null;
        var values = IsBuiltIn(code) ? column.Values : FreshValues(column.Values, file.Source, EnglishValues());
        var overlay = new Dictionary<(string Table, string Key), string>();
        foreach (var (key, value) in values)
        {
            if (Split(key) is { } id) overlay[id] = value;
        }
        return overlay;
    }

    private static (string Table, string Key)? Split(string key)
    {
        int dot = key.IndexOf('.');
        return dot > 0 && dot < key.Length - 1 ? (key[..dot], key[(dot + 1)..]) : null;
    }

    /// <summary>
    /// 이 언어의 번역: 함께 담은 CSV 위에 언어 폴더의 <c>&lt;코드&gt;.csv</c>를 칸마다 덮은 것(언어 열 — 없으면 첫 언어 열)과
    /// 칸마다 번역할 때의 영어 원문(<see cref="TranslationCsv.SourceColumn"/> — 예전 파일에는 없어 빠짐). 둘 다 없거나 읽지 못하면 null.
    /// </summary>
    private static (TranslationColumn? Column, IReadOnlyDictionary<string, string>? Source)? ReadFile(string code)
    {
        var user = ReadUserFile(code);
        var bundled = Bundled.FirstOrDefault(b => Same(b.Code, code));
        if (bundled.Code is null || ReadBundled(bundled.Code) is not { Column: { } shipped } file) return user;
        if (user is not { Column: { } mine } own) return file;
        var values = new Dictionary<string, string>(shipped.Values, StringComparer.Ordinal);
        var source = new Dictionary<string, string>(file.Source ?? new Dictionary<string, string>(), StringComparer.Ordinal);
        foreach (var (key, value) in mine.Values)
        {
            values[key] = value;
            if (own.Source is not null && own.Source.TryGetValue(key, out var was)) source[key] = was;
            else source.Remove(key);
        }
        return (new TranslationColumn(bundled.Code, bundled.Name, values), source);
    }

    /// <summary>언어 폴더의 <c>&lt;코드&gt;.csv</c>(<see cref="ReadFile"/> 참고). 없거나 읽지 못하면 null.</summary>
    private static (TranslationColumn? Column, IReadOnlyDictionary<string, string>? Source)? ReadUserFile(string code)
    {
        var path = CsvPath(code);
        if (!File.Exists(path)) return null;
        try
        {
            using var reader = new StreamReader(path, Encoding.UTF8);
            return ReadSheet(reader, code);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>앱에 담은 <c>&lt;코드&gt;.csv</c>. 없으면 null.</summary>
    private static (TranslationColumn? Column, IReadOnlyDictionary<string, string>? Source)? ReadBundled(string code)
    {
        using var stream = typeof(UiLanguage).Assembly.GetManifestResourceStream($"Chickxel.Languages.{code}.csv");
        if (stream is null) return null;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return ReadSheet(reader, code);
    }

    private static (TranslationColumn? Column, IReadOnlyDictionary<string, string>? Source) ReadSheet(TextReader reader, string code)
    {
        var sheet = TranslationCsv.Read(reader);
        var column = sheet.Columns.FirstOrDefault(c => Same(c.Code, code)) ?? sheet.Columns.FirstOrDefault();
        var source = sheet.Notes.FirstOrDefault(n => Same(n.Code, TranslationCsv.SourceColumn))?.Values;
        return (column, source);
    }

    private static bool IsBundled(string code) => Bundled.Any(b => Same(b.Code, code));

    /// <summary>
    /// 지금도 맞는 번역만: 원문을 적어 둔 칸은 그 원문이 지금 영어 문구와 같을 때만 남긴다(앱에서 문구를 고치면 그 번역은 영어로 돌아감).
    /// 원문이 없는 칸(예전 파일)은 그대로 둔다.
    /// </summary>
    private static Dictionary<string, string> FreshValues(IReadOnlyDictionary<string, string> values, IReadOnlyDictionary<string, string>? source,
        IReadOnlyDictionary<string, string> english)
        => values.Where(v => source is null || !source.TryGetValue(v.Key, out var was) || english.TryGetValue(v.Key, out var now) && was == now)
            .ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal);

    /// <summary>모든 문구 키의 지금 영어 문구(영어 리소스, 없으면 기본 리소스 — 번역이 비었을 때 화면에 보이는 것과 같음).</summary>
    private static Dictionary<string, string> EnglishValues()
    {
        var english = CultureInfo.GetCultureInfo(English);
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (table, resources) in Tables)
        {
            var set = resources.GetResourceSet(CultureInfo.InvariantCulture, true, true)!;
            foreach (System.Collections.DictionaryEntry e in set)
            {
                if (resources.GetString((string)e.Key, english) is { } s) values[table + "." + (string)e.Key] = s;
            }
        }
        return values;
    }

    /// <summary>모든 문구 키(표 순서, 표 안에서는 키 순).</summary>
    private static List<string> AllKeys()
    {
        var keys = new List<string>();
        foreach (var (table, resources) in Tables)
        {
            var set = resources.GetResourceSet(CultureInfo.InvariantCulture, true, true)!;
            keys.AddRange(set.Cast<System.Collections.DictionaryEntry>()
                .Select(e => (string)e.Key)
                .Order(StringComparer.Ordinal)
                .Select(k => table + "." + k));
        }
        return keys;
    }

    /// <summary>내장 언어의 리소스 문구(CSV를 덮기 전). 한국어 = 기본 리소스, 그 밖 = 그 언어 위성 리소스에 있는 것만.</summary>
    private static Dictionary<string, string> BuiltInValues(string code)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var culture = Same(code, Korean) ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(code);
        foreach (var (table, resources) in Tables)
        {
            if (resources.GetResourceSet(culture, true, false) is not { } set) continue;
            foreach (System.Collections.DictionaryEntry e in set)
            {
                if (e.Value is string s) values[table + "." + (string)e.Key] = s;
            }
        }
        return values;
    }

    /// <summary>
    /// 내보낸 번역 CSV 맨 위 <c>#rule</c> 줄에 적는 번역 규칙(번역자와 번역 AI가 읽음 — 어느 언어로 옮기든 읽도록 영어).
    /// 앱 문구의 형식(자리 표시자, 메뉴 액세스 키, 단축키 괄호, 코드 이름)과 복수형이 없다는 제약을 알린다.
    /// </summary>
    private static readonly string[] TranslationRules =
    [
        "TRANSLATION RULES for Chickxel (a pixel-art editor). Rows starting with # are notes and are ignored on import. Translate from the en column into your language's column; never change the key column. An empty cell shows the English text.",
        "Add a new language as a new column: the first-row header is the language code (e.g. ru, ja, pt-BR), the #name row is the language's own name (e.g. Русский).",
        "Placeholders: keep every {0}, {1}, {name}, {count}... exactly as written (same braces, same name). You may move them within the sentence, but never translate, drop or add them. Doubled braces {{ and }} are literal braces; keep them doubled.",
        "Plurals: each text has ONE form used for every number. In languages whose words change with the number (Russian, Ukrainian, Polish, Czech, Arabic...), do not pick a form that is only right for some numbers. Rephrase as label + colon + number (\"Кадров: {0}\" instead of \"{0} кадров\"), or use a wording that is correct for any number.",
        "Menu access keys: an underscore before a letter (_File, F_rame) marks the Alt key. Keep exactly one underscore before a letter of your translation; if your script has no Latin letters, append it as (_F) like the Korean text does.",
        "Keyboard shortcuts in parentheses, such as (Ctrl+S) or (Shift+G, Ctrl+Z), stay exactly as they are (the app reads them); separate several shortcuts with a comma. Do not translate key names (Ctrl, Shift, Alt, Enter, Esc, Space, F1).",
        "Keep unchanged: text in `backticks`, code and API names (effect, ctx, render, img.data...), JSON keys, file names and extensions, URLs, and product names (Chickxel, Unity, Aseprite, Claude, Codex, Gemini, Antigravity, Discord, Lospec).",
        "Keep line breaks inside a cell, the trailing … on commands that open a window, and symbols such as ×, %, px, °.",
        "Space is tight: keep menu items, buttons, tabs and labels about as short as the English. Tooltips and notes may be longer.",
        "Use the neutral, concise tone of software UIs in your language, and translate the same concept with the same word everywhere (layer, frame, cel, palette, effect, tile, tilemap, skin, pivot, preset).",
    ];

    /// <summary>
    /// 번역 CSV로 내보낸다: 모든 문구 키 × (내장 언어(CSV를 덮은 결과) + CSV로 더한 언어).
    /// CSV로 더한 언어는 지금도 맞는 번역만 채우고, 그 옆 참고 열(<c>#코드 …</c>)에 번역할 문구(새 문구·영어 원문이 바뀐 문구)와 바뀐 문구의 예전 번역을 적는다 —
    /// 빈 칸을 채워 다시 넣으면 된다. 새 언어는 이 파일에 언어 코드 열을 더해 번역한 뒤 <see cref="ImportCsv"/>로 넣는다.
    /// </summary>
    public static void ExportCsv(string path)
    {
        var keys = AllKeys();
        var english = EnglishValues();
        var columns = new List<TranslationColumn>();
        foreach (var lang in Available())
        {
            var values = lang.BuiltIn ? BuiltInValues(lang.Code) : new Dictionary<string, string>(StringComparer.Ordinal);
            var file = lang.Csv || lang.Bundled ? ReadFile(lang.Code) : null;
            if (file is { Column: { } column })
            {
                if (lang.BuiltIn)
                    foreach (var (key, value) in column.Values) values[key] = value;
                else
                {
                    values = FreshValues(column.Values, file.Value.Source, english);
                    columns.Add(new TranslationColumn(lang.Code, lang.Name, values));
                    var status = new Dictionary<string, string>(StringComparer.Ordinal);
                    var old = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (var key in keys)
                    {
                        if (values.ContainsKey(key)) continue;
                        if (column.Values.TryGetValue(key, out var stale))
                        {
                            status[key] = UiStrings.Language_CsvStatusChanged;
                            old[key] = stale;
                        }
                        else status[key] = UiStrings.Language_CsvStatusNew;
                    }
                    columns.Add(new TranslationColumn("#" + lang.Code + " " + UiStrings.Language_CsvStatusHeader, "", status));
                    columns.Add(new TranslationColumn("#" + lang.Code + " " + UiStrings.Language_CsvOldHeader, "", old));
                    continue;
                }
            }
            columns.Add(new TranslationColumn(lang.Code, lang.Name, values));
        }
        using var writer = new StreamWriter(path, false, new UTF8Encoding(true));
        TranslationCsv.Write(writer, keys, columns, TranslationRules);
    }

    /// <summary>CSV로 넣은 언어 하나: 코드·이름·담은 문구 수(내장 언어는 내장 문구와 다른 것만).</summary>
    public sealed record ImportedLanguage(string Code, string Name, int Count);

    /// <summary><see cref="ImportCsv"/> 결과. <see cref="InvalidCodes"/> = 언어 코드로 쓸 수 없어 건너뛴 열, <see cref="UnknownKeys"/> = 앱에 없는 키 수.</summary>
    public sealed record ImportResult(IReadOnlyList<ImportedLanguage> Languages, IReadOnlyList<string> InvalidCodes, int UnknownKeys);

    /// <summary>
    /// 번역 CSV의 언어 열마다 언어 폴더에 <c>&lt;코드&gt;.csv</c>를 쓴다(같은 코드가 있으면 덮어씀).
    /// 내장 언어 열은 내장 문구와 다른 칸만 담고(다른 것이 없으면 그 언어의 CSV를 지움), 앱에 없는 키는 버린다.
    /// </summary>
    /// <exception cref="InvalidDataException">번역 CSV 형식이 아님.</exception>
    public static ImportResult ImportCsv(string path)
    {
        TranslationSheet sheet;
        using (var reader = new StreamReader(path, Encoding.UTF8)) sheet = TranslationCsv.Read(reader);
        var known = AllKeys();
        var knownSet = known.ToHashSet(StringComparer.Ordinal);
        int unknown = sheet.Keys.Count(k => !knownSet.Contains(k));
        var imported = new List<ImportedLanguage>();
        var invalid = new List<string>();
        Directory.CreateDirectory(Folder);
        Dictionary<string, string>? english = null;
        foreach (var column in sheet.Columns)
        {
            if (!TranslationCsv.IsValidCode(column.Code))
            {
                invalid.Add(column.Code);
                continue;
            }
            var builtIn = BuiltIns.FirstOrDefault(b => Same(b.Code, column.Code));
            var bundled = Bundled.FirstOrDefault(b => Same(b.Code, column.Code));
            var code = builtIn.Code ?? bundled.Code ?? column.Code;
            // 내장·함께 담은 언어는 그 문구와 다른 칸만 담는다(함께 담은 번역은 지금도 맞는 것만 — 바뀐 영어 문구의 새 번역은 담음).
            Dictionary<string, string>? baseValues = null;
            if (builtIn.Code is not null) baseValues = BuiltInValues(code);
            else if (bundled.Code is not null && ReadBundled(code) is { Column: { } shipped } file)
                baseValues = FreshValues(shipped.Values, file.Source, english ??= EnglishValues());
            var values = column.Values
                .Where(v => knownSet.Contains(v.Key) && (baseValues is null || !baseValues.TryGetValue(v.Key, out var b) || b != v.Value))
                .ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal);
            var name = builtIn.Name ?? bundled.Name ?? column.Name;
            var target = CsvPath(code);
            // 이름만 대소문자가 다른 같은 언어 파일도 덮어쓴다(macOS·Linux는 다른 파일로 봄).
            foreach (var old in Directory.EnumerateFiles(Folder, "*.csv").Where(p => Same(Path.GetFileNameWithoutExtension(p), code)))
                File.Delete(old);
            if (values.Count > 0 || baseValues is null && builtIn.Code is null)
            {
                // 새 언어는 번역마다 그때의 영어 원문을 함께 적어 둔다 — 앱에서 그 영어 문구가 바뀌면 그 번역은 영어로 보이고, 다음에 받은 CSV에서 다시 번역할 칸이 된다.
                var columns = new List<TranslationColumn> { new(code, name, values) };
                if (builtIn.Code is null)
                {
                    english ??= EnglishValues();
                    var source = values.Keys.Where(english.ContainsKey).ToDictionary(k => k, k => english[k], StringComparer.Ordinal);
                    columns.Add(new TranslationColumn(TranslationCsv.SourceColumn, "", source));
                }
                using var writer = new StreamWriter(target, false, new UTF8Encoding(true));
                TranslationCsv.Write(writer, known.Where(values.ContainsKey).ToList(), columns);
            }
            imported.Add(new ImportedLanguage(code, name, values.Count));
        }
        return new ImportResult(imported, invalid, unknown);
    }
}
