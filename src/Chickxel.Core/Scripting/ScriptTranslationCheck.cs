namespace Chickxel.Core.Scripting;

/// <summary>
/// 스크립트 효과가 앱의 모든 화면 언어(<see cref="AppLanguages"/>)로 번역됐는지: 선언 언어가 아닌 언어마다 <c>translations</c>에 이름·설명(선언에 있으면)과
/// 모든 설정·고르기 항목·설정 묶음 제목의 이름이 있어야 한다. AI 효과 만들기가 빠진 번역을 채우게 알린다.
/// </summary>
public static class ScriptTranslationCheck
{
    /// <summary>앱의 화면 언어(효과 번역을 꼭 적을 언어).</summary>
    public static IReadOnlyList<string> AppLanguages { get; } = ["en", "ko", "ja", "zh-Hans", "zh-Hant", "es", "fr", "de", "pt-BR", "ru", "tr", "id", "vi", "th"];

    /// <summary>번역해야 할 이름 키(설정 키, <c>"설정키.항목값"</c>, <c>"group:제목"</c>).</summary>
    public static IReadOnlyList<string> LabelKeys(ScriptEffectProgram program)
    {
        var keys = new List<string>();
        foreach (var setting in program.Settings)
        {
            keys.Add(setting.Key);
            keys.AddRange(setting.Choices.Select(choice => ScriptTranslation.ChoiceKey(setting.Key, choice.Value)));
        }
        keys.AddRange(program.Settings.Select(s => s.Group).OfType<string>().Distinct(StringComparer.Ordinal).Select(ScriptTranslation.GroupKey));
        return keys;
    }

    /// <summary>빠진 번역(언어마다 한 줄, 영어 — 모델이 읽음). 다 있으면 빈 목록.</summary>
    public static IReadOnlyList<string> Missing(ScriptEffectProgram program)
    {
        var keys = LabelKeys(program);
        var lines = new List<string>();
        foreach (var language in AppLanguages)
        {
            if (Covers(program.Language, language)) continue;
            var translation = program.Translations.FirstOrDefault(pair => Covers(pair.Key, language)).Value;
            if (translation is null)
            {
                lines.Add($"{language}: no translation");
                continue;
            }
            var missing = new List<string>();
            if (string.IsNullOrWhiteSpace(translation.Name)) missing.Add("name");
            if (program.Description is not null && string.IsNullOrWhiteSpace(translation.Description)) missing.Add("description");
            var labels = keys.Where(key => !translation.Labels.ContainsKey(key)).ToList();
            if (labels.Count > 0) missing.Add("labels " + string.Join(", ", labels.Take(12)) + (labels.Count > 12 ? $" (+{labels.Count - 12} more)" : ""));
            if (missing.Count > 0) lines.Add($"{language}: missing {string.Join("; ", missing)}");
        }
        return lines;
    }

    // code(번역·선언 언어)가 앱 언어 language를 채우는지: 같은 코드, 또는 지역 없는 코드(pt가 pt-BR을, en이 en을)와 그 지역 코드(en-US가 en을)
    private static bool Covers(string? code, string language)
    {
        if (code is null) return false;
        if (string.Equals(code, language, StringComparison.OrdinalIgnoreCase)) return true;
        string Base(string c) => c.Split('-')[0];
        // zh-Hans·zh-Hant는 글자가 달라 서로 채우지 않는다
        if (language.StartsWith("zh", StringComparison.OrdinalIgnoreCase) || code.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return false;
        return string.Equals(Base(code), Base(language), StringComparison.OrdinalIgnoreCase);
    }
}
