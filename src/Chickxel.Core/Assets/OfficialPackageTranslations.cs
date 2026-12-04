using System.Text.Json.Nodes;

namespace Chickxel.Core.Assets;

/// <summary>
/// 공식 패키지(작성자 <c>chickxel</c> — 모양 펜 세트, 공식 효과)의 목록 이름·요약 번역 표(내장 리소스 <c>Assets/OfficialPackageTranslations.json</c> —
/// 패키지 ID → 언어 코드 → <c>{ name, summary }</c>). 코드에 적은 번역(모양 펜 세트의 한국어 등)에 이 표의 다른 언어를 더한다.
/// 표를 고치면 그 패키지의 바이트가 바뀌므로 버전을 올린다.
/// </summary>
public static class OfficialPackageTranslations
{
    private const string ResourceName = "Chickxel.Assets.OfficialPackageTranslations.json";

    private static readonly Lazy<Dictionary<string, Dictionary<string, AssetTranslation>>> Table = new(Load);

    /// <summary><paramref name="packageId"/>의 번역: 코드의 <paramref name="language"/> 번역 다음에 표의 다른 언어(표의 차례).</summary>
    public static IReadOnlyDictionary<string, AssetTranslation> With(string packageId, string language, AssetTranslation translation)
        => With(packageId, new Dictionary<string, AssetTranslation>(StringComparer.OrdinalIgnoreCase) { [language] = translation });

    /// <summary><paramref name="packageId"/>의 번역: 코드가 만든 <paramref name="first"/> 다음에 표에만 있는 언어(표의 차례).</summary>
    public static IReadOnlyDictionary<string, AssetTranslation> With(string packageId, IReadOnlyDictionary<string, AssetTranslation> first)
    {
        var result = new Dictionary<string, AssetTranslation>(first, StringComparer.OrdinalIgnoreCase);
        if (Table.Value.TryGetValue(packageId, out var more))
            foreach (var (code, value) in more) result.TryAdd(code, value);
        return result;
    }

    private static Dictionary<string, Dictionary<string, AssetTranslation>> Load()
    {
        using var stream = typeof(OfficialPackageTranslations).Assembly.GetManifestResourceStream(ResourceName)
                           ?? throw new InvalidOperationException(ResourceName);
        var table = new Dictionary<string, Dictionary<string, AssetTranslation>>(StringComparer.Ordinal);
        foreach (var (id, node) in JsonNode.Parse(stream)!.AsObject())
        {
            if (!AssetTranslations.TryRead(node, out var translations, out string? bad))
                throw new InvalidDataException($"{ResourceName}: {id}: {bad}");
            table[id] = new Dictionary<string, AssetTranslation>(translations, StringComparer.OrdinalIgnoreCase);
        }
        return table;
    }
}
