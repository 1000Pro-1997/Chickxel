using System.Globalization;
using System.Text;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

// Unity YAML 조각: Unity 6000.3이 직접 저장한 ParticleSystem·ParticleSystemRenderer 틀(Templates/UnityParticleSystem.yaml)의 값을 경로로 바꾸고,
// MinMaxCurve·MinMaxGradient를 Unity가 쓰는 꼴 그대로 만든다(serializedVersion은 틀·Unity 저장본과 같게).
public static partial class VfxUnityExport
{
    private const string TemplateResource = "Chickxel.Vfx.UnityParticleSystem.yaml";

    private static readonly Lazy<string> TemplateText = new(() =>
    {
        using var s = typeof(VfxUnityExport).Assembly.GetManifestResourceStream(TemplateResource)
            ?? throw new InvalidOperationException("missing resource " + TemplateResource);
        using var r = new StreamReader(s, Encoding.UTF8);
        return r.ReadToEnd().Replace("\r\n", "\n");
    });

    /// <summary>
    /// 틀 YAML의 줄 목록. 경로는 점으로 이은 키(<c>ParticleSystem.InitialModule.startLifetime</c>)이고 각 키는 부모보다 2칸 안쪽에서 찾는다.
    /// 값 바꾸기는 그 키의 줄(과 자식 줄)을 통째로 갈아 끼운다.
    /// </summary>
    internal sealed class YamlTemplate
    {
        private readonly List<string> _lines;

        public YamlTemplate(string text) => _lines = [.. text.TrimEnd('\n').Split('\n')];

        private static int IndentOf(string line)
        {
            int i = 0;
            while (i < line.Length && line[i] == ' ') i++;
            return i;
        }

        /// <summary>키 줄 다음부터 그 키의 자식이 끝나는 줄(제외). 같은 들여쓰기의 <c>- </c> 줄(Unity 목록)도 자식이다(<c>---</c> 문서 구분은 아님).</summary>
        private int BlockEnd(int keyLine, int keyIndent)
        {
            int j = keyLine + 1;
            for (; j < _lines.Count; j++)
            {
                var l = _lines[j];
                int ind = IndentOf(l);
                if (ind > keyIndent) continue;
                if (ind == keyIndent && ind < l.Length && l[ind] == '-' && !l.StartsWith("---", StringComparison.Ordinal)) continue;
                break;
            }
            return j;
        }

        private (int Line, int Indent) Find(string path)
        {
            int start = 0, end = _lines.Count, indent = 0;
            int found = -1;
            foreach (var key in path.Split('.'))
            {
                found = -1;
                for (int i = start; i < end; i++)
                {
                    var l = _lines[i];
                    if (IndentOf(l) != indent || l.Length < indent + key.Length + 1) continue;
                    if (string.CompareOrdinal(l, indent, key, 0, key.Length) != 0 || l[indent + key.Length] != ':') continue;
                    found = i;
                    break;
                }
                if (found < 0) throw new InvalidOperationException("Unity template path not found: " + path);
                start = found + 1;
                end = BlockEnd(found, indent);
                indent += 2;
            }
            return (found, indent - 2);
        }

        /// <summary>한 줄 값(<c>키: 값</c>)으로 바꾼다.</summary>
        public void Set(string path, string value)
        {
            var (line, indent) = Find(path);
            int end = BlockEnd(line, indent);
            string key = path[(path.LastIndexOf('.') + 1)..];
            _lines.RemoveRange(line, end - line);
            _lines.Insert(line, new string(' ', indent) + key + ": " + value);
        }

        public void Set(string path, double value) => Set(path, F(value));

        public void Set(string path, bool value) => Set(path, value ? "1" : "0");

        /// <summary>자식 줄들로 바꾼다(<paramref name="children"/>는 키 들여쓰기 기준 상대 줄 — 맵 자식은 2칸, 목록은 <c>- </c>로 시작).</summary>
        public void SetBlock(string path, IReadOnlyList<string> children)
        {
            var (line, indent) = Find(path);
            int end = BlockEnd(line, indent);
            string key = path[(path.LastIndexOf('.') + 1)..];
            var pad = new string(' ', indent);
            _lines.RemoveRange(line, end - line);
            var add = new List<string>(children.Count + 1) { pad + key + ":" };
            foreach (var c in children) add.Add(pad + c);
            _lines.InsertRange(line, add);
        }

        public void Replace(string token, string value)
        {
            for (int i = 0; i < _lines.Count; i++)
                if (_lines[i].Contains(token, StringComparison.Ordinal)) _lines[i] = _lines[i].Replace(token, value, StringComparison.Ordinal);
        }

        public override string ToString() => string.Join('\n', _lines) + "\n";
    }

    // ───────────── 값 꼴 ─────────────

    /// <summary>Unity 곡선 키(기울기는 초당이 아니라 곡선 x(0~1)당).</summary>
    internal readonly record struct UKey(double Time, double Value, double InSlope, double OutSlope);

    /// <summary>MinMaxCurve 하나: 모드(0 상수, 1 곡선, 2 두 곡선 사이, 3 두 상수 사이), 곱(scalar)·최솟값, 큰·작은 곡선(곱으로 나눈 값).</summary>
    internal sealed record MinMax(int State, double Scalar, double MinScalar, IReadOnlyList<UKey> Max, IReadOnlyList<UKey> Min)
    {
        private static readonly IReadOnlyList<UKey> One = [new(0, 1, 0, 0), new(1, 1, 0, 0)];
        private static readonly IReadOnlyList<UKey> Zero = [new(0, 0, 0, 0), new(1, 0, 0, 0)];

        public static MinMax Constant(double v) => new(0, v, v, One, Zero);

        /// <summary>두 값 사이 무작위(같으면 상수).</summary>
        public static MinMax Range(double a, double b) => a == b ? Constant(a) : new(3, b, a, One, Zero);

        public static MinMax Range(VfxRange r, double scale) => Range(r.Min * scale, r.Max * scale);

        /// <summary>곡선(값 그대로의 키 → 가장 큰 절댓값을 곱으로 빼낸다).</summary>
        public static MinMax Curve(IReadOnlyList<UKey> keys)
        {
            double m = keys.Max(k => Math.Abs(k.Value));
            if (m < 1e-9) return new(1, 0, 0, keys.Select(k => k with { Value = 0, InSlope = 0, OutSlope = 0 }).ToList(), Zero);
            return new(1, m, m, Scale(keys, 1 / m), Zero);
        }

        /// <summary>두 곡선 사이 무작위(같은 곱으로 나눔).</summary>
        public static MinMax TwoCurves(IReadOnlyList<UKey> min, IReadOnlyList<UKey> max)
        {
            double m = Math.Max(min.Max(k => Math.Abs(k.Value)), max.Max(k => Math.Abs(k.Value)));
            if (m < 1e-9) return Curve(max);
            return new(2, m, m, Scale(max, 1 / m), Scale(min, 1 / m));
        }

        private static List<UKey> Scale(IReadOnlyList<UKey> keys, double s)
            => keys.Select(k => new UKey(k.Time, k.Value * s, k.InSlope * s, k.OutSlope * s)).ToList();
    }

    /// <summary>점들을 곧게 잇는 Unity 키(양쪽 Linear 탄젠트).</summary>
    internal static List<UKey> LinearKeys(IReadOnlyList<(double T, double V)> points)
    {
        var keys = new List<UKey>(points.Count);
        for (int i = 0; i < points.Count; i++)
        {
            double inS = i > 0 ? Slope(points[i - 1], points[i]) : 0;
            double outS = i < points.Count - 1 ? Slope(points[i], points[i + 1]) : 0;
            keys.Add(new UKey(points[i].T, points[i].V, inS, outS));
        }
        return keys;

        static double Slope((double T, double V) a, (double T, double V) b)
            => b.T - a.T < 1e-6 ? double.PositiveInfinity : (b.V - a.V) / (b.T - a.T);
    }

    /// <summary>VFX 곡선 → Unity 키(값에 <paramref name="scale"/>을 곱함, 점이 없으면 1, 점 하나면 상수).</summary>
    internal static List<UKey> CurveKeys(VfxCurve c, double scale)
    {
        var pts = c.Keys.Select(k => (Math.Clamp(k.T, 0, 1), k.V * scale)).ToList();
        if (pts.Count == 0) pts = [(0, scale), (1, scale)];
        if (pts.Count == 1) pts = [(0, pts[0].Item2), (1, pts[0].Item2)];
        return LinearKeys(pts);
    }

    internal static List<string> MinMaxLines(MinMax c)
    {
        var l = new List<string>(48)
        {
            "  serializedVersion: 2",
            $"  minMaxState: {c.State}",
            $"  scalar: {F(c.Scalar)}",
            $"  minScalar: {F(c.MinScalar)}",
        };
        AddCurve(l, "maxCurve", c.Max);
        AddCurve(l, "minCurve", c.Min);
        return l;
    }

    private static void AddCurve(List<string> l, string name, IReadOnlyList<UKey> keys)
    {
        l.Add($"  {name}:");
        l.Add("    serializedVersion: 2");
        l.Add("    m_Curve:");
        foreach (var k in keys)
        {
            // 양쪽 Linear(2) + 끊김(1): 1 | 2 << 1 | 2 << 5. 무한 기울기 쪽은 Constant(3).
            int mode = 1 | (double.IsInfinity(k.InSlope) ? 3 : 2) << 1 | (double.IsInfinity(k.OutSlope) ? 3 : 2) << 5;
            l.Add("    - serializedVersion: 3");
            l.Add($"      time: {F(k.Time)}");
            l.Add($"      value: {F(k.Value)}");
            l.Add($"      inSlope: {F(k.InSlope)}");
            l.Add($"      outSlope: {F(k.OutSlope)}");
            l.Add($"      tangentMode: {mode}");
            l.Add("      weightedMode: 0");
            l.Add("      inWeight: 0.33333334");
            l.Add("      outWeight: 0.33333334");
        }
        l.Add("    m_PreInfinity: 2");
        l.Add("    m_PostInfinity: 2");
        l.Add("    m_RotationOrder: 4");
    }

    /// <summary>
    /// MinMaxGradient: 모드(0 색 하나, 1 그라데이션, 4 그라데이션에서 무작위 색)와 그라데이션. VFX 정지점(RGBA)은 Unity의 색 키와 알파 키로 같은 자리에 나눠 넣는다
    /// (Unity는 키마다 <c>keyN</c>의 rgb = 색 키 N, a = 알파 키 N을 함께 적는다).
    /// </summary>
    internal static List<string> GradientLines(int state, VfxGradient g)
    {
        var keys = GradientKeys(g);
        var first = keys[0].Color;
        var l = new List<string>(64)
        {
            "  serializedVersion: 2",
            $"  minMaxState: {state}",
            $"  minColor: {Rgba(Color32.White)}",
            $"  maxColor: {Rgba(first)}",
            "  maxGradient:",
        };
        AddGradient(l, keys);
        l.Add("  minGradient:");
        AddGradient(l, [new VfxColorKey(0, Color32.White), new VfxColorKey(1, Color32.White)]);
        return l;
    }

    /// <summary>Unity 그라데이션에 넣을 정지점: 없으면 흰색 둘, 하나면 양 끝에 같은 색, 최대 8개.</summary>
    private static List<VfxColorKey> GradientKeys(VfxGradient g) => g.Keys.Count switch
    {
        0 => [new VfxColorKey(0, Color32.White), new VfxColorKey(1, Color32.White)],
        1 => [g.Keys[0] with { T = 0 }, g.Keys[0] with { T = 1 }],
        _ => g.Keys.Take(VfxGradient.MaxKeys).ToList(),
    };

    private static void AddGradient(List<string> l, IReadOnlyList<VfxColorKey> keys)
    {
        l.Add("    serializedVersion: 2");
        for (int i = 0; i < 8; i++)
            l.Add($"    key{i}: " + (i < keys.Count ? Rgba(keys[i].Color) : "{r: 0, g: 0, b: 0, a: 0}"));
        for (int i = 0; i < 8; i++) l.Add($"    ctime{i}: {(i < keys.Count ? Time16(keys[i].T) : 0)}");
        for (int i = 0; i < 8; i++) l.Add($"    atime{i}: {(i < keys.Count ? Time16(keys[i].T) : 0)}");
        l.Add("    m_Mode: 0");
        l.Add("    m_ColorSpace: -1");
        l.Add($"    m_NumColorKeys: {keys.Count}");
        l.Add($"    m_NumAlphaKeys: {keys.Count}");
    }

    private static int Time16(double t) => (int)Math.Round(Math.Clamp(t, 0, 1) * 65535);

    private static string Rgba(Color32 c) => $"{{r: {F(c.R / 255.0)}, g: {F(c.G / 255.0)}, b: {F(c.B / 255.0)}, a: {F(c.A / 255.0)}}}";

    internal static string F(double v)
    {
        if (double.IsPositiveInfinity(v)) return "Infinity";
        if (double.IsNegativeInfinity(v)) return "-Infinity";
        if (!double.IsFinite(v) || Math.Abs(v) < 1e-9) return "0";
        // float 왕복 최단 표기(Unity 저장본과 같은 자릿수 — 예: 1.6666666, 1E-05).
        return ((float)v).ToString(CultureInfo.InvariantCulture);
    }

    private static string V3(double x, double y, double z) => $"{{x: {F(x)}, y: {F(y)}, z: {F(z)}}}";
}
