using System.Globalization;

namespace Chickxel.Core.Assets;

/// <summary>
/// 온라인 목록에서 말로 에셋 찾기(AI 채팅이 그림에 맞는 효과·브러시를 고를 때): 검색어 낱말마다 이름(모든 언어)·꼬리표·요약에 들어 있으면 점수를 주고
/// 높은 차례로 돌려준다. 맞는 낱말이 없으면 빼고, 이 앱 버전이 읽을 수 없는 패키지도 뺀다.
/// </summary>
public static class StoreSearch
{
    private const int NameScore = 4, TagScore = 3, SummaryScore = 1;

    /// <summary>
    /// <paramref name="kinds"/>(에셋 종류, 비면 모두) 중 <paramref name="query"/>에 맞는 패키지를 점수 높은 차례로 <paramref name="limit"/>개까지(같은 점수는 목록 차례).
    /// 검색어가 비면 종류만 맞는 것을 목록 차례로.
    /// </summary>
    public static IReadOnlyList<RemoteCatalogEntry> Find(IReadOnlyList<RemoteCatalogEntry> packages, string query, IReadOnlyCollection<string> kinds, int limit,
        IO.SemVersion? appVersion = null)
    {
        var words = Words(query);
        return packages
            .Where(p => (kinds.Count == 0 || p.Kinds.Keys.Any(kinds.Contains)) && p.IncompatibleReason(appVersion) is null)
            .Select((p, order) => (Package: p, Order: order, Score: words.Count == 0 ? 1 : Score(p, words)))
            .Where(r => r.Score > 0)
            .OrderByDescending(r => r.Score).ThenBy(r => r.Order)
            .Take(limit)
            .Select(r => r.Package)
            .ToList();
    }

    private static int Score(RemoteCatalogEntry p, IReadOnlyList<string> words)
    {
        var names = new List<string> { p.Name.ToLowerInvariant() };
        var summaries = new List<string> { p.Summary.ToLowerInvariant() };
        foreach (var t in p.Translations.Values)
        {
            names.Add((t.Name ?? "").ToLowerInvariant());
            summaries.Add((t.Summary ?? "").ToLowerInvariant());
        }
        var tags = p.Tags.Select(t => t.ToLowerInvariant()).ToList();
        int score = 0;
        foreach (var word in words)
        {
            if (names.Any(n => n.Contains(word, StringComparison.Ordinal))) score += NameScore;
            else if (tags.Any(t => t.Contains(word, StringComparison.Ordinal))) score += TagScore;
            else if (summaries.Any(s => s.Contains(word, StringComparison.Ordinal))) score += SummaryScore;
        }
        return score;
    }

    /// <summary>검색어의 낱말(소문자, 글자·숫자 이어진 것, 한 글자 영문·숫자는 뺌 — 한글·한자 한 글자는 둠).</summary>
    private static List<string> Words(string query)
    {
        var words = new List<string>();
        var current = new System.Text.StringBuilder();
        void Flush()
        {
            if (current.Length > 1 || current.Length == 1 && current[0] > 0x2E80) words.Add(current.ToString());
            current.Clear();
        }
        foreach (char c in query.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) current.Append(c);
            else Flush();
        }
        Flush();
        return words.Distinct().ToList();
    }
}
