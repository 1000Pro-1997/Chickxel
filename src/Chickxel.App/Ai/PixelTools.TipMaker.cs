using System.Text;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.Edit;
using Chickxel.Core.Model;

namespace Chickxel.App.Ai;

/// <summary>
/// 붓 모양 만들기 도구(AI 기능 제작의 "붓 모양" 쪽 AI 칸 — <see cref="McpScope.TipMaker"/> — 에서만 보임): 그리는 모양 읽기와 바꾸기.
/// 모양은 칸마다 불투명도(16단계 16진수 한 글자, <c>.</c> = 투명)를 적은 줄들로 주고받는다. 저장·올리기는 사람이 단추로 한다.
/// </summary>
public sealed partial class PixelTools
{
    private const string GetTipMakerTool = "get_brush_tip_maker";
    private const string SetTipMakerTool = "set_brush_tip_maker";

    /// <summary>붓 모양 만들기 도구(그 AI 칸에서만 — 채팅·외부 연결에는 보이지 않음).</summary>
    public static readonly IReadOnlySet<string> TipMakerTools = new HashSet<string>([GetTipMakerTool, SetTipMakerTool], StringComparer.Ordinal);

    /// <summary>붓 모양 AI 칸(<see cref="McpScope.TipMaker"/>)이 쓸 수 있는 도구: 붓 모양 도구와 열린 그림 보기(참고 그림 — 문서는 고치지 않음).</summary>
    public static readonly IReadOnlySet<string> TipMakerScopeTools = new HashSet<string>([.. TipMakerTools, "get_document", "get_image", "get_pixels"], StringComparer.Ordinal);

    private const string TipRowsNote =
        "Rows: one string per row from top to bottom, one character per pixel from left to right: '.' = transparent, " +
        "a hex digit 1-9 or a-f = opacity in 15 steps (f = fully opaque, 8 = about half). Rows may differ in length (shorter rows are padded with transparent). ";

    private static IEnumerable<JsonObject> TipMakerToolDefinitions()
    {
        yield return Tool(GetTipMakerTool,
            "Read the brush shape being made in the Brush Shape maker: its name, size, whether it is saved, the rows (" + TipRowsNote.TrimEnd() +
            ") and a picture of the shape and of a sample stroke drawn with it.",
            new JsonObject());
        yield return Tool(SetTipMakerTool,
            $"Replace the brush shape in the Brush Shape maker (one undo step for the user; not saved — the user saves or publishes it). At most {BrushTip.MaxSide}×{BrushTip.MaxSide} pixels. " +
            TipRowsNote + "Returns a picture of the shape and of a sample stroke drawn with it (the brush stamps the shape along the stroke, scaled to the brush size).",
            new JsonObject
            {
                ["rows"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" }, ["description"] = "Pixel rows, top to bottom." },
                ["name"] = Str("Name of the shape (short, in the user's language). Omit to keep the current name."),
            },
            "rows");
    }

    private static BrushTipMakerView RequireTipMaker()
        => EffectMakerWindow.Current is { IsShown: true } window
            ? window.ShowTipMaker()
            : throw new ToolError(UiStrings.Ai_TipMaker_Closed);

    private static JsonObject GetTipMaker()
    {
        var view = RequireTipMaker();
        var image = view.Image;
        var o = new JsonObject
        {
            ["name"] = view.TipName,
            ["width"] = image.Width,
            ["height"] = image.Height,
            ["saved"] = view.AssetId is not null && !view.Dirty,
            ["rows"] = new JsonArray([.. TipRows(image).Select(r => (JsonNode?)r)]),
        };
        return TipPicture(view, o.ToJsonString(JsonOptions));
    }

    private static JsonObject SetTipMaker(JsonObject? a)
    {
        var view = RequireTipMaker();
        var rows = ReqArray(a, "rows").Select(n => n?.GetValue<string>() ?? "").ToList();
        while (rows.Count > 0 && rows[^1].Trim('.', ' ').Length == 0) rows.RemoveAt(rows.Count - 1);
        int width = rows.Count == 0 ? 0 : rows.Max(r => r.Length);
        if (rows.Count == 0 || width == 0) throw new ToolError(UiStrings.Ai_TipMaker_Empty);
        if (width > BrushTip.MaxSide || rows.Count > BrushTip.MaxSide)
            throw new ToolError(UiStrings.FormatAi_TipMaker_TooBig(max: BrushTip.MaxSide, width: width, height: rows.Count));
        var image = new PixelImage(width, rows.Count);
        for (int y = 0; y < rows.Count; y++)
            for (int x = 0; x < rows[y].Length; x++)
            {
                char c = char.ToLowerInvariant(rows[y][x]);
                int level = c is '.' or ' ' or '0' ? 0 : c is >= '1' and <= '9' ? c - '0' : c is >= 'a' and <= 'f' ? c - 'a' + 10
                    : throw new ToolError(UiStrings.FormatAi_TipMaker_BadChar(row: y, column: x, character: rows[y][x].ToString()));
                if (level > 0) image.Pixels[y * width + x] = new Color32(255, 255, 255, (byte)(level * 17));
            }
        if (BrushTip.FromImage(image) is null) throw new ToolError(UiStrings.Ai_TipMaker_Empty);
        view.SetFromAi(image, OptString(a, "name")?.Trim());
        return TipPicture(view, UiStrings.FormatAi_TipMaker_Set(width: width, height: rows.Count));
    }

    /// <summary>모양의 줄 글(<see cref="TipRowsNote"/>).</summary>
    private static IEnumerable<string> TipRows(PixelImage image)
    {
        var sb = new StringBuilder(image.Width);
        for (int y = 0; y < image.Height; y++)
        {
            sb.Clear();
            for (int x = 0; x < image.Width; x++)
            {
                int level = (image.Pixels[y * image.Width + x].A + 8) / 17;
                sb.Append(level == 0 ? '.' : "0123456789abcdef"[level]);
            }
            yield return sb.ToString();
        }
    }

    /// <summary>모양(검정 바탕 위 흰색)과 그 모양으로 그은 견본 획을 나란히 그린 그림과 글.</summary>
    private static JsonObject TipPicture(BrushTipMakerView view, string text)
    {
        var image = view.Image;
        const int strokeW = 96, strokeH = 48;
        int side = Math.Max(image.Width, image.Height);
        var sheet = new PixelImage(side + 4 + strokeW, Math.Max(side, strokeH));
        var black = new Color32(0, 0, 0, 255);
        for (int i = 0; i < sheet.Pixels.Length; i++) sheet.Pixels[i] = black;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                sheet.Pixels[y * sheet.Width + x] = Color32.BlendOver(black, image.Pixels[y * image.Width + x]);
        if (view.CurrentTip is { } tip)
        {
            var stroke = BrushPreview.Render(BrushPreview.TipSample(tip), strokeW, strokeH, new Color32(255, 255, 255, 255));
            for (int y = 0; y < strokeH; y++)
                for (int x = 0; x < strokeW; x++)
                    sheet.Pixels[y * sheet.Width + side + 4 + x] = Color32.BlendOver(black, stroke.Pixels[y * strokeW + x]);
        }
        var (png, zoom) = Enlarge(sheet, null);
        return ImageResult(png, text + "\n" + UiStrings.FormatAi_TipMaker_Picture(zoom: zoom));
    }
}
