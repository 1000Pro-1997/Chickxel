using System.Globalization;
using System.Text;

namespace Chickxel.Core.IO;

/// <summary>Godot 글 리소스의 값 종류.</summary>
internal enum GodotKind
{
    Null,
    Bool,
    Number,
    /// <summary>글(<c>"…"</c>, 이름 <c>&amp;"…"</c>, 노드 경로 <c>^"…"</c>).</summary>
    String,
    Array,
    Dictionary,
    /// <summary>생성자 꼴(<c>Vector2(1, 2)</c>, <c>SubResource("id")</c>, <c>PackedFloat32Array(…)</c>): <see cref="GodotValue.Text"/> = 이름, <see cref="GodotValue.Items"/> = 인자.</summary>
    Call,
}

/// <summary>Godot 글 리소스의 값 하나(Variant). <see cref="Source"/>는 파일에 적힌 글 그대로.</summary>
internal sealed class GodotValue
{
    public static readonly GodotValue Null = new() { Kind = GodotKind.Null, Source = "null" };

    public GodotKind Kind { get; init; }
    public double Number { get; init; }
    public string Text { get; init; } = "";
    public IReadOnlyList<GodotValue> Items { get; init; } = [];
    public IReadOnlyList<KeyValuePair<GodotValue, GodotValue>> Pairs { get; init; } = [];
    public string Source { get; init; } = "";

    public bool IsCall(string name) => Kind == GodotKind.Call && Text == name;

    /// <summary>수(불은 0·1, 수가 아니면 <paramref name="fallback"/>).</summary>
    public double AsNumber(double fallback = 0) => Kind switch
    {
        GodotKind.Number => Number,
        GodotKind.Bool => Number,
        _ => fallback,
    };

    public bool AsBool(bool fallback = false) => Kind is GodotKind.Bool or GodotKind.Number ? Number != 0 : fallback;

    /// <summary>글(글이 아니면 null). 노드 경로 생성자 <c>NodePath("…")</c>도 그 안의 글.</summary>
    public string? AsString() => Kind == GodotKind.String ? Text : IsCall("NodePath") && Items.Count == 1 ? Items[0].AsString() : null;

    /// <summary>생성자 인자 <paramref name="index"/>의 수(없으면 <paramref name="fallback"/>).</summary>
    public double Arg(int index, double fallback = 0) => Kind == GodotKind.Call && index < Items.Count ? Items[index].AsNumber(fallback) : fallback;

    /// <summary>사전에서 글 키의 값(없으면 null).</summary>
    public GodotValue? this[string key]
    {
        get
        {
            foreach (var (k, v) in Pairs)
                if (k.Kind == GodotKind.String && k.Text == key) return v;
            return null;
        }
    }
}

/// <summary>Godot 글 리소스의 구획 하나: <c>[tag attr=값 …]</c>와 그 아래 <c>이름 = 값</c> 줄들.</summary>
internal sealed class GodotSection(string tag)
{
    public string Tag { get; } = tag;
    public Dictionary<string, GodotValue> Attributes { get; } = new(StringComparer.Ordinal);
    public List<KeyValuePair<string, GodotValue>> Properties { get; } = [];

    /// <summary>속성 값(없으면 null — 같은 이름이 여럿이면 뒤 것).</summary>
    public GodotValue? this[string name]
    {
        get
        {
            for (int i = Properties.Count - 1; i >= 0; i--)
                if (Properties[i].Key == name) return Properties[i].Value;
            return null;
        }
    }

    public string? Attribute(string name) => Attributes.TryGetValue(name, out var v) ? v.AsString() : null;
}

/// <summary>
/// Godot 4 글 리소스(<c>.tscn</c>·<c>.tres</c>) 읽기: 구획과 속성, 값(수·불·글·배열·사전·생성자 꼴)을 그대로 나무로 만든다(뜻은 읽는 쪽이 정함).
/// 남이 준 파일이므로 깊이와 값 개수에 한도를 둔다. 형식이 틀리면 <see cref="InvalidDataException"/>.
/// </summary>
internal static class GodotText
{
    private const int MaxDepth = 64, MaxValues = 4_000_000;

    public static List<GodotSection> Parse(string text)
    {
        var p = new Parser(text);
        var sections = new List<GodotSection>();
        GodotSection? current = null;
        while (true)
        {
            p.SkipBlank();
            if (p.End) break;
            if (p.Peek == '[')
            {
                current = p.Header();
                sections.Add(current);
                continue;
            }
            var name = p.PropertyName();
            var value = p.Value(0);
            // 구획 앞의 속성(없어야 함)은 버린다
            current?.Properties.Add(new(name, value));
        }
        return sections;
    }

    private sealed class Parser(string s)
    {
        private int _i;
        private int _values;

        public bool End => _i >= s.Length;
        public char Peek => s[_i];

        private InvalidDataException Bad()
        {
            int line = 1;
            for (int k = 0; k < _i && k < s.Length; k++)
                if (s[k] == '\n') line++;
            return new InvalidDataException(Localization.CoreStrings.FormatEngineImport_GodotSyntax(line: line));
        }

        /// <summary>빈칸·줄 바꿈·주석(<c>;</c>부터 줄 끝)을 넘긴다.</summary>
        public void SkipBlank()
        {
            while (_i < s.Length)
            {
                char c = s[_i];
                if (c is ' ' or '\t' or '\r' or '\n') _i++;
                else if (c == ';')
                    while (_i < s.Length && s[_i] != '\n') _i++;
                else break;
            }
        }

        private void SkipSpaces()
        {
            while (_i < s.Length && s[_i] is ' ' or '\t') _i++;
        }

        private void Expect(char c)
        {
            SkipBlank();
            if (_i >= s.Length || s[_i] != c) throw Bad();
            _i++;
        }

        private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c is '_' or '.' or '/' or '-' or '@';

        public GodotSection Header()
        {
            _i++; // [
            SkipSpaces();
            int start = _i;
            while (_i < s.Length && IsWord(s[_i])) _i++;
            if (_i == start) throw Bad();
            var section = new GodotSection(s[start.._i]);
            while (true)
            {
                SkipBlank();
                if (_i >= s.Length) throw Bad();
                if (s[_i] == ']')
                {
                    _i++;
                    return section;
                }
                start = _i;
                while (_i < s.Length && IsWord(s[_i])) _i++;
                if (_i == start) throw Bad();
                var name = s[start.._i];
                Expect('=');
                section.Attributes[name] = Value(0);
            }
        }

        public string PropertyName()
        {
            string name;
            if (s[_i] == '"') name = String();
            else
            {
                int start = _i;
                while (_i < s.Length && s[_i] is not ('=' or '\n')) _i++;
                name = s[start.._i].Trim();
            }
            if (name.Length == 0) throw Bad();
            Expect('=');
            return name;
        }

        public GodotValue Value(int depth)
        {
            if (depth > MaxDepth || ++_values > MaxValues) throw Bad();
            SkipBlank();
            if (_i >= s.Length) throw Bad();
            int start = _i;
            char c = s[_i];
            if (c == '"') return new GodotValue { Kind = GodotKind.String, Text = String(), Source = s[start.._i] };
            if (c is '&' or '^' or '@' && _i + 1 < s.Length && s[_i + 1] == '"')
            {
                _i++;
                return new GodotValue { Kind = GodotKind.String, Text = String(), Source = s[start.._i] };
            }
            if (c == '[')
            {
                _i++;
                var items = List(']', depth);
                return new GodotValue { Kind = GodotKind.Array, Items = items, Source = s[start.._i] };
            }
            if (c == '{')
            {
                _i++;
                var pairs = new List<KeyValuePair<GodotValue, GodotValue>>();
                while (true)
                {
                    SkipBlank();
                    if (_i >= s.Length) throw Bad();
                    if (s[_i] == '}')
                    {
                        _i++;
                        break;
                    }
                    if (s[_i] == ',')
                    {
                        _i++;
                        continue;
                    }
                    var key = Value(depth + 1);
                    Expect(':');
                    pairs.Add(new(key, Value(depth + 1)));
                }
                return new GodotValue { Kind = GodotKind.Dictionary, Pairs = pairs, Source = s[start.._i] };
            }
            if (char.IsDigit(c) || c is '-' or '+' or '.')
            {
                _i++;
                while (_i < s.Length && (char.IsLetterOrDigit(s[_i]) || s[_i] is '.' or '_' || (s[_i] is '-' or '+' && s[_i - 1] is 'e' or 'E'))) _i++;
                var token = s[start.._i];
                double number = token switch
                {
                    "-inf" or "-inf_neg" => double.NegativeInfinity,
                    "+inf" => double.PositiveInfinity,
                    _ when double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) => v,
                    _ => throw Bad(),
                };
                return new GodotValue { Kind = GodotKind.Number, Number = number, Source = token };
            }
            if (!char.IsLetter(c) && c != '_') throw Bad();
            while (_i < s.Length && (char.IsLetterOrDigit(s[_i]) || s[_i] == '_')) _i++;
            var word = s[start.._i];
            SkipSpaces();
            // 형 있는 배열·사전: Array[int]([…]), Dictionary[String, int]({…}) — 형은 넘기고 안의 값
            if (_i < s.Length && s[_i] == '[' && word is "Array" or "Dictionary")
            {
                int nest = 0;
                do
                {
                    if (s[_i] == '[') nest++;
                    else if (s[_i] == ']') nest--;
                    _i++;
                } while (_i < s.Length && nest > 0);
                Expect('(');
                var inner = Value(depth + 1);
                Expect(')');
                return inner;
            }
            if (_i < s.Length && s[_i] == '(')
            {
                _i++;
                var args = List(')', depth);
                return new GodotValue { Kind = GodotKind.Call, Text = word, Items = args, Source = s[start.._i] };
            }
            return word switch
            {
                "true" => new GodotValue { Kind = GodotKind.Bool, Number = 1, Source = word },
                "false" => new GodotValue { Kind = GodotKind.Bool, Number = 0, Source = word },
                "null" or "nil" => GodotValue.Null,
                "inf" => new GodotValue { Kind = GodotKind.Number, Number = double.PositiveInfinity, Source = word },
                "inf_neg" => new GodotValue { Kind = GodotKind.Number, Number = double.NegativeInfinity, Source = word },
                "nan" => new GodotValue { Kind = GodotKind.Number, Number = double.NaN, Source = word },
                _ => throw Bad(),
            };
        }

        private List<GodotValue> List(char close, int depth)
        {
            var items = new List<GodotValue>();
            while (true)
            {
                SkipBlank();
                if (_i >= s.Length) throw Bad();
                if (s[_i] == close)
                {
                    _i++;
                    return items;
                }
                if (s[_i] == ',')
                {
                    _i++;
                    continue;
                }
                items.Add(Value(depth + 1));
            }
        }

        private string String()
        {
            _i++; // "
            var sb = new StringBuilder();
            while (true)
            {
                if (_i >= s.Length) throw Bad();
                char c = s[_i++];
                if (c == '"') return sb.ToString();
                if (c != '\\')
                {
                    sb.Append(c);
                    continue;
                }
                if (_i >= s.Length) throw Bad();
                char e = s[_i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u' or 'U':
                    {
                        int digits = e == 'u' ? 4 : 6;
                        if (_i + digits > s.Length || !int.TryParse(s.AsSpan(_i, digits), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code)) throw Bad();
                        _i += digits;
                        sb.Append(code is >= 0 and <= 0x10FFFF and not (>= 0xD800 and <= 0xDFFF) ? char.ConvertFromUtf32(code) : "\uFFFD");
                        break;
                    }
                    default: sb.Append(e); break;
                }
            }
        }
    }
}
