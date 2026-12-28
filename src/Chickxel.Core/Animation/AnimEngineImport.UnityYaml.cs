using System.Globalization;
using System.Text;
using Chickxel.Core.IO;
using Chickxel.Core.Localization;

namespace Chickxel.Core.Animation;

// Unity가 YAML로 저장한 에셋(프리팹·클립·Controller) 읽기: 파일을 오브젝트 문서(--- !u!종류 &fileID)로 나누고, 문서마다 MiniYaml로 읽는다.
// Unity는 80자를 넘는 줄을 접어 쓰므로(흐름 매핑·긴 이름) 읽기 전에 이어진 줄을 한 줄로 편다.
public static partial class AnimEngineImport
{
    /// <summary>Unity 에셋 파일 안의 오브젝트 하나: 종류(classID), fileID, 다른 프리팹에서 온 조각인지(stripped), 내용(처음 읽을 때 해석).</summary>
    private sealed class UnityDoc(int classId, long id, bool stripped, string[] lines, int start, int end, string fileName)
    {
        public int ClassId { get; } = classId;
        public long Id { get; } = id;
        public bool Stripped { get; } = stripped;
        private YamlNode? _body;

        /// <summary>오브젝트 내용(맨 위 키 — <c>GameObject:</c> 등 — 아래의 매핑).</summary>
        public YamlNode Body
        {
            get
            {
                if (_body is not null) return _body;
                var text = Unfold(lines, start, end);
                if (YamlTooDeep(text)) throw new InvalidDataException(CoreStrings.FormatEngineImport_UnityUnreadable(name: fileName));
                var root = MiniYaml.Parse(text);
                return _body = root is YamlMapping { Entries.Count: > 0 } map ? map.Entries[0].Value : new YamlMapping();
            }
        }

        /// <summary>내용에 그 글이 있는지(해석하지 않고 훑음).</summary>
        public bool Mentions(string text)
        {
            for (int i = start; i < end; i++)
                if (lines[i].Contains(text, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// 맨 위 칸 <paramref name="key"/>의 참조(<c>{fileID: …, guid: …}</c>)를 내용을 해석하지 않고 그 줄에서 읽는다(없으면 0·null — 접혀 다음 줄로 넘어간 것까지).
        /// </summary>
        public (long Id, string? Guid) InlineReference(string key)
        {
            string head = "  " + key + ":";
            for (int i = start; i < end; i++)
            {
                if (!lines[i].StartsWith(head, StringComparison.Ordinal)) continue;
                var text = lines[i];
                if (!text.Contains('}') && i + 1 < end) text += " " + lines[i + 1].Trim();
                return (long.TryParse(Field(text, "fileID: "), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? id : 0,
                    Field(text, "guid: ") is { Length: 32 } guid ? guid.ToLowerInvariant() : null);
            }
            return (0, null);

            static string? Field(string text, string name)
            {
                int at = text.IndexOf(name, StringComparison.Ordinal);
                if (at < 0) return null;
                at += name.Length;
                int stop = text.AsSpan(at).IndexOfAny(',', '}', ' ');
                return (stop < 0 ? text[at..] : text.Substring(at, stop)).TrimEnd('\r');
            }
        }
    }

    /// <summary>Unity 에셋 글을 오브젝트 문서들로 나눈다. YAML이 아니면(바이너리로 저장한 에셋) <see cref="InvalidDataException"/>.</summary>
    private static List<UnityDoc> UnityDocs(string text, string fileName)
    {
        if (!text.StartsWith("%YAML", StringComparison.Ordinal) && !text.Contains("--- !u!", StringComparison.Ordinal))
            throw new InvalidDataException(CoreStrings.FormatEngineImport_UnityNotText(name: fileName));
        var lines = text.Split('\n');
        var docs = new List<UnityDoc>();
        int classId = 0, start = -1;
        long id = 0;
        bool stripped = false;
        void Close(int end)
        {
            if (start >= 0) docs.Add(new UnityDoc(classId, id, stripped, lines, start, end, fileName));
        }
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (!line.StartsWith("--- !u!", StringComparison.Ordinal)) continue;
            Close(i);
            start = -1;
            // --- !u!종류 &fileID [stripped]
            var parts = line.TrimEnd('\r').Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || !parts[2].StartsWith('&')
                || !int.TryParse(parts[1].AsSpan(3), NumberStyles.Integer, CultureInfo.InvariantCulture, out classId)
                || !long.TryParse(parts[2].AsSpan(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out id)) continue;
            stripped = parts.Length > 3 && parts[3] == "stripped";
            start = i + 1;
        }
        Close(lines.Length);
        return docs;
    }

    /// <summary>
    /// 접어 쓴 줄을 편다: 닫히지 않은 흐름 매핑·시퀀스(<c>{…</c>, <c>[…</c>)와 따옴표 글, 그리고 값이 있는 키 줄 뒤에 키보다 더 들여 쓴 줄(긴 글의 이어진 줄)을
    /// 앞줄에 한 칸 띄워 붙인다.
    /// </summary>
    private static string Unfold(string[] lines, int start, int end)
    {
        var sb = new StringBuilder();
        string? head = null;
        var value = new StringBuilder();
        int keyColumn = 0;
        // 0 = 이을 수 없음, 1 = 따옴표 없는 글, 2 = 열린 흐름, 3 = 열린 따옴표
        int open = 0;
        var scan = new OpenScan();
        void Flush()
        {
            if (head is null) return;
            sb.Append(head).Append(value).Append('\n');
            head = null;
            value.Clear();
        }
        for (int i = start; i < end; i++)
        {
            var raw = lines[i].TrimEnd('\r', ' ');
            if (raw.Length == 0) continue;
            int indent = 0;
            while (indent < raw.Length && raw[indent] == ' ') indent++;
            if (head is not null && (open >= 2 || (open == 1 && indent > keyColumn)))
            {
                var more = raw.AsSpan(indent);
                // 큰따옴표 글: 줄 끝의 \는 띄어 쓰지 않고 잇기
                if (open == 3 && value.Length > 0 && value[^1] == '\\' && EndsWithOddBackslashes(value))
                {
                    value.Length--;
                    scan.DropEscape();
                }
                else
                {
                    value.Append(' ');
                    scan.Add(" ");
                }
                value.Append(more);
                open = scan.Add(more);
                continue;
            }
            Flush();
            // 키(또는 "- " 항목) 뒤의 값 자리를 찾는다
            int column = indent;
            while (column + 1 < raw.Length && raw[column] == '-' && raw[column + 1] == ' ') column += 2;
            int valueAt = ValueStart(raw, column);
            if (valueAt < 0)
            {
                // 키가 없는 줄("- 값"): 항목 글
                head = raw[..column];
                value.Append(raw, column, raw.Length - column);
                keyColumn = Math.Max(indent, column - 2);
            }
            else
            {
                head = raw[..valueAt];
                value.Append(raw, valueAt, raw.Length - valueAt);
                keyColumn = column;
            }
            scan = new OpenScan();
            open = scan.Add(raw.AsSpan(valueAt < 0 ? column : valueAt));
        }
        Flush();
        return sb.ToString();
    }

    private static bool EndsWithOddBackslashes(StringBuilder s)
    {
        int n = 0;
        for (int i = s.Length - 1; i >= 0 && s[i] == '\\'; i--) n++;
        return n % 2 == 1;
    }

    /// <summary>줄에서 키 다음 값이 시작하는 자리(<c>키: </c> 뒤 — 값이 없으면 줄 끝). 키가 없으면 −1.</summary>
    private static int ValueStart(string line, int from)
    {
        int i = from;
        if (i < line.Length && line[i] is '\'' or '"')
        {
            char q = line[i];
            for (i++; i < line.Length; i++)
            {
                if (q == '"' && line[i] == '\\') i++;
                else if (line[i] == q)
                {
                    if (q == '\'' && i + 1 < line.Length && line[i + 1] == '\'') i++;
                    else break;
                }
            }
            i++;
        }
        else if (i < line.Length && line[i] is '{' or '[') return -1;
        for (; i < line.Length; i++)
        {
            if (line[i] != ':') continue;
            if (i == line.Length - 1) return line.Length;
            if (line[i + 1] != ' ') continue;
            int v = i + 1;
            while (v < line.Length && line[v] == ' ') v++;
            return v;
        }
        return -1;
    }

    /// <summary>
    /// 값 글이 다음 줄로 이어질 수 있는 상태를 붙는 글만 보며 따라간다(이어진 줄마다 처음부터 다시 훑지 않게 — 줄이 아주 많이 이어진 값도 한 번에 읽음):
    /// 1 = 따옴표 없는 글, 2 = 닫히지 않은 흐름, 3 = 닫히지 않은 따옴표, 0 = 값이 없거나 다 닫힌 흐름·따옴표.
    /// </summary>
    private struct OpenScan
    {
        private int _depth;
        private char _quote;
        private bool _started, _plain, _skip;

        private readonly int State => !_started ? 0 : _plain ? 1 : _quote != '\0' ? 3 : _depth > 0 ? 2 : 0;

        /// <summary>줄 끝의 <c>\</c>(다음 줄과 띄지 않고 잇는 표시)를 뗐을 때: 그 뒤 글자를 건너뛰지 않는다.</summary>
        public void DropEscape() => _skip = false;

        public int Add(ReadOnlySpan<char> text)
        {
            if (text.Length == 0) return State;
            if (!_started)
            {
                _started = true;
                _plain = text[0] is not ('{' or '[' or '\'' or '"');
            }
            if (_plain) return 1;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (_skip)
                {
                    _skip = false;
                    continue;
                }
                if (_quote != '\0')
                {
                    if (_quote == '"' && c == '\\') _skip = true;
                    else if (c == _quote)
                    {
                        if (_quote == '\'' && i + 1 < text.Length && text[i + 1] == '\'') i++;
                        else _quote = '\0';
                    }
                    continue;
                }
                if (c is '\'' or '"') _quote = c;
                else if (c is '{' or '[') _depth++;
                else if (c is '}' or ']') _depth--;
            }
            return State;
        }
    }

    /// <summary>YAML 글의 겹침 한도(들여쓰기 단계, 한 줄 안의 흐름 괄호·겹친 시퀀스). Unity 에셋은 열 단계 안팎이다.</summary>
    private const int MaxYamlDepth = 64;

    /// <summary>
    /// YAML 글의 겹침이 한도를 넘는지. <see cref="MiniYaml"/>은 겹친 만큼 깊이 들어가며 읽으므로, 남이 준 파일은 읽기 전에 이것으로 걸러 낸다
    /// (따옴표 안의 괄호도 세므로 실제보다 깊게 볼 수 있음 — 한도가 넉넉해 보통 파일은 걸리지 않음).
    /// </summary>
    private static bool YamlTooDeep(string text)
    {
        var indents = new List<int>();
        for (int at = 0; at < text.Length;)
        {
            int stop = text.IndexOf('\n', at);
            if (stop < 0) stop = text.Length;
            var line = text.AsSpan(at, stop - at).TrimEnd();
            at = stop + 1;
            int i = 0;
            while (i < line.Length && line[i] == ' ') i++;
            if (i == line.Length) continue;
            while (indents.Count > 0 && indents[^1] >= i) indents.RemoveAt(indents.Count - 1);
            indents.Add(i);
            int depth = indents.Count;
            // "- - - 값": 한 줄에 겹친 시퀀스
            while (i + 1 < line.Length && line[i] == '-' && line[i + 1] == ' ')
            {
                depth++;
                i += 2;
                while (i < line.Length && line[i] == ' ') i++;
            }
            if (depth > MaxYamlDepth) return true;
            int flow = 0;
            for (; i < line.Length; i++)
            {
                if (line[i] is '{' or '[')
                {
                    if (++flow > MaxYamlDepth) return true;
                }
                else if (line[i] is '}' or ']') flow = Math.Max(0, flow - 1);
            }
        }
        return false;
    }

    // ───────────── 값 읽기 ─────────────

    private static double Number(YamlNode? node, double fallback = 0)
        => node?.Text is { Length: > 0 } s && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static long Integer(YamlNode? node, long fallback = 0)
        => node?.Text is { Length: > 0 } s && long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    /// <summary>오브젝트 참조 <c>{fileID: …, guid: …}</c>의 fileID(없으면 0)와 guid(같은 파일 안이면 null).</summary>
    private static (long Id, string? Guid) Reference(YamlNode? node)
        => (Integer(node?["fileID"]), node?["guid"]?.Text is { Length: 32 } guid ? guid.ToLowerInvariant() : null);
}
