using System.Globalization;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.AiDraw;
using Chickxel.Core.Model;
using ImageAnchor = Chickxel.Core.Model.Anchor;

namespace Chickxel.App.Ai;

// 인자 읽기: MCP 인자(JSON)를 검증한 값으로. 틀리면 도구 오류(ToolError).
public sealed partial class PixelTools
{
    /// <summary>인자 값(없거나 JSON null이면 null).</summary>
    private static JsonNode? Arg(JsonObject? a, string key) => a is not null && a.TryGetPropertyValue(key, out var n) ? n : null;

    private static string Show(JsonNode n)
    {
        var s = n.ToJsonString(JsonOptions);
        return s.Length > 40 ? s[..40] + "…" : s;
    }

    private static string? AsString(JsonNode? n) => n is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    private static bool TryInt(JsonNode n, out int value)
    {
        value = 0;
        if (n is not JsonValue v) return false;
        if (v.TryGetValue(out int i)) { value = i; return true; }
        if (v.TryGetValue(out double d) && Math.Abs(d) <= int.MaxValue && d == Math.Floor(d)) { value = (int)d; return true; }
        if (v.TryGetValue(out string? s) && int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out i)) { value = i; return true; }
        return false;
    }

    private static int? OptInt(JsonObject? a, string key, int min = int.MinValue, int max = int.MaxValue)
    {
        if (Arg(a, key) is not { } n) return null;
        if (!TryInt(n, out int v)) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_OptInt_38C98D8657,key,Show(n)));
        if (v < min || v > max) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_OptInt_9BB1F7C63A,key,min,max,v));
        return v;
    }

    private static int ReqInt(JsonObject? a, string key, int min = int.MinValue, int max = int.MaxValue)
        => OptInt(a, key, min, max) ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ReqInt_27A61716E9,key));

    /// <summary>번호 인자(0 ~ count-1).</summary>
    private static int? OptIndex(JsonObject? a, string key, int count, string what)
    {
        if (Arg(a, key) is not { } n) return null;
        if (!TryInt(n, out int v)) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_OptIndex_D858DEC2E1,key,Show(n)));
        if (v < 0 || v >= count) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_OptIndex_4F2BADBB8B,key,v,what,count - 1));
        return v;
    }

    private static int ReqIndex(JsonObject? a, string key, int count, string what)
        => OptIndex(a, key, count, what) ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ReqIndex_6802669E97,key));

    private static bool? OptBool(JsonObject? a, string key)
    {
        if (Arg(a, key) is not { } n) return null;
        if (n is JsonValue v)
        {
            if (v.TryGetValue(out bool b)) return b;
            if (v.TryGetValue(out string? s) && bool.TryParse(s.Trim(), out b)) return b;
        }
        throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_OptBool_180F2686A9,key,Show(n)));
    }

    private static string? OptString(JsonObject? a, string key)
    {
        if (Arg(a, key) is not { } n) return null;
        return AsString(n) ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_OptString_BD6F3666E6,key,Show(n)));
    }

    private static string ReqString(JsonObject? a, string key)
        => OptString(a, key) ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ReqString_E51CB43389,key));

    private static JsonArray ReqArray(JsonObject? a, string key)
        => Arg(a, key) as JsonArray ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ReqArray_C2A791FDD4,key));

    private static string? OptEnum(JsonObject? a, string key, params string[] values)
    {
        if (OptString(a, key) is not { } s) return null;
        var v = s.Trim().ToLowerInvariant();
        if (!values.Contains(v))
            throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_OptEnum_C7C7FFC14E,key,string.Join(", ", values.Select(x => $"\"{x}\"")),s));
        return v;
    }

    private static string ReqEnum(JsonObject? a, string key, params string[] values)
        => OptEnum(a, key, values) ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ReqEnum_8ADDDC09D0,key));

    private static Color32? OptColor(JsonObject? a, string key)
        => OptString(a, key) is { } s ? ParseColor(s, key) : null;

    private static Color32 ReqColor(JsonObject? a, string key)
        => OptColor(a, key) ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ReqColor_C60084F177,key));

    /// <summary>"#RRGGBB" / "#RRGGBBAA" / "transparent". 알파 0은 모두 같은 투명으로 맞춘다.</summary>
    private static Color32 ParseColor(string text, string key)
    {
        var s = text.Trim();
        if (s.Equals("transparent", StringComparison.OrdinalIgnoreCase) || s.Equals("none", StringComparison.OrdinalIgnoreCase))
            return Color32.Transparent;
        if (!Color32.TryParseHex(s, out var c))
            throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_ParseColor_D545855664,key,text));
        return c.A == 0 ? Color32.Transparent : c;
    }

    /// <summary>0~1 실수 인자.</summary>
    private static double? OptUnit(JsonObject? a, string key)
    {
        if (Arg(a, key) is not { } n) return null;
        double v;
        if (n is JsonValue jv && jv.TryGetValue(out double d)) v = d;
        else if (n is JsonValue sv && sv.TryGetValue(out string? s) && double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) v = d;
        else throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_OptUnit_EAACA0D2C0,key,Show(n)));
        if (double.IsNaN(v) || v < 0 || v > 1) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_OptUnit_128FE4737A,key,v));
        return v;
    }

    private static readonly string[] AnchorNames =
        ["top-left", "top", "top-right", "left", "center", "right", "bottom-left", "bottom", "bottom-right"];

    private static ImageAnchor ParseAnchor(JsonObject? a) => (OptEnum(a, "anchor", AnchorNames) ?? "center") switch
    {
        "top-left" => ImageAnchor.TopLeft,
        "top" => ImageAnchor.TopCenter,
        "top-right" => ImageAnchor.TopRight,
        "left" => ImageAnchor.MiddleLeft,
        "right" => ImageAnchor.MiddleRight,
        "bottom-left" => ImageAnchor.BottomLeft,
        "bottom" => ImageAnchor.BottomCenter,
        "bottom-right" => ImageAnchor.BottomRight,
        _ => ImageAnchor.Center,
    };

    // ───────────── 문서 인자(프레임·레이어·영역) ─────────────

    private int Frame(JsonObject? a) => OptIndex(a, "frame", Ctx.FrameCount, UiStrings.S_PixelTools_Frame_CAED4A473B) ?? Ctx.CurrentFrame;

    private int LayerIndex(JsonObject? a) => OptLayer(a) ?? Ctx.CurrentLayer;

    private int? OptLayer(JsonObject? a) => OptIndex(a, "layer", Ctx.LayerCount, UiStrings.S_PixelTools_OptLayer_44CE7E7287);

    /// <summary>영역 인자(x, y, width, height; 기본 = 캔버스 전체)를 캔버스로 자른다. 비면 오류.</summary>
    private static Rectangle Region(JsonObject? a, int w, int h)
    {
        int x = OptInt(a, "x", -CoordLimit, CoordLimit) ?? 0, y = OptInt(a, "y", -CoordLimit, CoordLimit) ?? 0;
        int rw = OptInt(a, "width", 1, CoordLimit) ?? w - x, rh = OptInt(a, "height", 1, CoordLimit) ?? h - y;
        var r = rw <= 0 || rh <= 0 ? Rectangle.Empty : Rectangle.Intersect(new Rectangle(x, y, rw, rh), new Rectangle(0, 0, w, h));
        if (r.Width <= 0 || r.Height <= 0) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_Region_1F9F69DB71,w,h));
        return r;
    }

    /// <summary>도형 좌표: 캔버스 주변 여유(한 변의 2배, 최소 64)까지만 허용(거대한 점 목록 방지).</summary>
    private static int Coord(JsonObject? a, string key, int extent)
    {
        int margin = Math.Max(extent * 2, 64);
        return ReqInt(a, key, -margin, extent - 1 + margin);
    }

    /// <summary>
    /// 픽셀 도구의 대상 셀: 바꾸는 도구를 시작하고(떠 있는 선택 내려놓기) <c>frame</c>·<c>layer</c> 인자를 읽어 잠금을 검사한다
    /// (<see cref="AiEditorCommands.EditableCel"/>).
    /// </summary>
    private CelTarget EditTarget(JsonObject? a)
    {
        var p = _editor.BeginMutation();
        int frame = Frame(a), layer = LayerIndex(a);
        return AiEditorCommands.EditableCel(p, frame, layer);
    }

    /// <summary><c>parent</c> 인자: 레이어 번호 또는 이름, -1·없음 = 맨 위 단계(null).</summary>
    private static Layer? ParentArg(SpriteProject p, JsonObject? a)
    {
        if (Arg(a, "parent") is not { } n) return null;
        if (n is JsonValue v && v.TryGetValue(out string? text) && !int.TryParse(text.Trim(), out _))
        {
            var name = text.Trim();
            var matches = p.Layers.Where(l => l.Name == name).ToList();
            if (matches.Count == 0) matches = p.Layers.Where(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0) throw new ToolError(UiStrings.FormatAiTree_NoLayerNamed(name: name));
            if (matches.Count > 1) throw new ToolError(UiStrings.FormatAiTree_LayerNameAmbiguous(name: name));
            return matches[0];
        }
        int index = ReqInt(a, "parent", -1, p.Layers.Count - 1);
        return index < 0 ? null : p.Layers[index];
    }

    /// <summary>draw_pixels 모양 인자: 왼쪽 위 x·y, 줄(get_pixels의 "y|" 머리는 뗌), 범례(글자 → 칠할 색, 공백은 늘 그대로 둠).</summary>
    private (int X, int Y, string[] Rows, Dictionary<char, Color32> Legend) RowsArgs(JsonObject? a)
    {
        int x0 = ReqInt(a, "x", -CoordLimit, CoordLimit), y0 = ReqInt(a, "y", -CoordLimit, CoordLimit);
        var rowNodes = ReqArray(a, "rows");
        var rows = new string[rowNodes.Count];
        for (int i = 0; i < rows.Length; i++)
            rows[i] = AsString(rowNodes[i]) ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_DrawPixels_F2344C45D2,i));
        AiPixelView.StripRowNumbers(rows, (Arg(a, "legend") as JsonObject)?.ContainsKey("|") == true);
        if (Arg(a, "legend") is not JsonObject legendNode) throw new ToolError(UiStrings.S_PixelTools_DrawPixels_BF7428FA5E);
        var legend = new Dictionary<char, Color32>();
        foreach (var (key, value) in legendNode)
        {
            if (key.Length != 1) throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_DrawPixels_6BDAD1B426,key));
            if (key[0] == ' ') continue; // 공백은 항상 "그대로 둠"
            var text = AsString(value) ?? throw new ToolError(string.Format(global::System.Globalization.CultureInfo.CurrentCulture,UiStrings.S_PixelTools_DrawPixels_0668E3491C,key));
            legend[key[0]] = Paint(ParseColor(text, $"legend[\"{key}\"]"));
        }
        if (legend.Count == 0) throw new ToolError(UiStrings.S_PixelTools_DrawPixels_CFA63047A0);
        return (x0, y0, rows, legend);
    }
}
