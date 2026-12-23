using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.App.Ai;

/// <summary>
/// 브러시 만들기 도구(기능 제작의 "브러시" 쪽 AI 칸 — <see cref="McpScope.BrushMaker"/> — 에서만 보임): 고른 브러시의 값 읽기와 바꾸기.
/// 값은 브러시 파일과 같은 JSON(<see cref="BrushFormat.Write"/>)으로 주고받는다. 올리기·내보내기는 사람이 단추로 한다.
/// </summary>
public sealed partial class PixelTools
{
    private const string GetBrushMakerTool = "get_brush_maker";
    private const string SetBrushMakerTool = "set_brush_maker";

    /// <summary>브러시 만들기 도구(그 AI 칸에서만 — 채팅·외부 연결에는 보이지 않음).</summary>
    public static readonly IReadOnlySet<string> BrushMakerTools = new HashSet<string>([GetBrushMakerTool, SetBrushMakerTool], StringComparer.Ordinal);

    /// <summary>브러시 AI 칸(<see cref="McpScope.BrushMaker"/>)이 쓸 수 있는 도구: 브러시 도구와 열린 그림 보기(참고 그림 — 문서는 고치지 않음).</summary>
    public static readonly IReadOnlySet<string> BrushMakerScopeTools = new HashSet<string>([.. BrushMakerTools, "get_document", "get_image", "get_pixels"], StringComparer.Ordinal);

    /// <summary>브러시 JSON 키 설명(도구 설명에 붙음 — 키를 더하면 여기에 적는다).</summary>
    private const string BrushKeysNote =
        "Brush JSON keys (integers unless noted; values outside the range are rejected; set a key to null to reset it to its default): " +
        "shape: \"square\" | \"circle\" | \"diamond\" — stamp shape (circle is a pixel-art circle; sizes 1-2 look square). " +
        "size: 1-32 — stamp side in pixels. " +
        "spacing: 1-64 — pixels between stamps (1 = continuous line, larger = dotted/stamped). " +
        "texture: \"none\" | \"noise\" (random spray per stamp) | \"ordered\" (4x4 Bayer dither fixed to the canvas) | \"horizontalLines\" | \"verticalLines\" | \"diagonalLines\" | \"grid\" | \"halftone\" (comic dots) | \"grain\" (paper grain fixed to the canvas) | \"image\" (needs textureImage; leave it to the user) — paints only part of the stamp. " +
        "density: 1-100 — % of texture pixels painted (only with a texture). " +
        "textureScale: 1-8 — enlarges canvas-fixed textures; textureAngle: 0-179 — rotates them (horizontalLines + angle = hatching, grid + angle = cross-hatching); textureInvert: true/false — swap painted and skipped texture pixels. " +
        "opacity: 1-100 — %; without buildUp, overlapping within one stroke never gets darker. " +
        "buildUp: true/false — overlapping stamps in one stroke build up toward opacity; flow: 1-100 — % each stamp adds when buildUp is on (low flow + buildUp = soft airbrushy shading). " +
        "airbrush: true/false — keeps spraying while the pointer rests; airbrushRate: 1-60 — stamps per second. " +
        "blend: \"normal\" | \"multiply\" (shadows) | \"screen\" (light) | \"overlay\" | \"add\" (glow) | \"darken\" | \"lighten\" | \"behind\" (only fills transparent/under existing pixels) | \"recolor\" (changes color only where pixels exist, keeps their alpha). " +
        "mix: 0-100 — % wet paint: picks up the canvas color under the brush and drags it along. " +
        "engine: \"stamp\" (default) | \"bristle\" (hairs across the stroke, each its own line, uneven ink) | \"ribbon\" (flat calligraphy ribbon along the stamp angle) | \"sketch\" (adds thin lines to nearby earlier points like pencil sketching) | \"particle\" (sparks fly backwards and fall). " +
        "hairs: 2-48 — bristle hairs / ribbon density / particles per stamp; inkLength: 0-2048 — px after which bristle hairs run dry (0 = never); reach: 2-128 — px of sketch lines / particle flight; sketchDensity: 1-100 — % of nearby points sketch connects. " +
        "dualMode: \"off\" | \"intersect\" (paint only where a second scattered stamp overlaps) | \"subtract\" (cut the second stamps out); dualShape: \"square\" | \"circle\" | \"diamond\"; dualSize: 1-32; dualScatter: 0-32 px; dualCount: 1-8 second stamps per stamp. " +
        "dynamics: array (up to 8) of input→value links {\"input\", \"target\", \"min\", \"max\", \"curve\", \"length\"}: input = \"pressure\" | \"speed\" | \"distance\" (repeats every length px) | \"fade\" (0 at the stroke start → 1 after length px) | \"direction\" (stroke direction, one turn = 0→1) | \"random\" (per stamp) | \"tilt\" | \"tiltDirection\" | \"twist\" (pen only; 0 with a mouse); " +
        "target and min/max meaning: size, opacity, flow, roundness = % multiplier 0-200 (100 = unchanged); angle, hue = degrees -180-180 added; scatter = px 0-32; saturation, brightness = %p -100-100 added; colorMix = % 0-100 toward the secondary color. " +
        "value = min + (max - min) * curve(input); curve = \"x,y x,y …\" 2-16 points with 0-100 coordinates, x from 0 to 100 (\"0,0 100,100\" linear, \"0,0 50,100 100,0\" peak, \"0,100 100,0\" inverted); length: 2-2048 px for distance/fade. " +
        "Ideas: fade→size for tapering in, distance→hue for rainbow pulses, random→angle for scattered leaves, direction→hue for direction-colored strokes, speed→opacity for dry fast strokes. " +
        "softness: 0-100 — edge fade (0 = crisp, 100 = fades from center to edge; not used with a custom tip). " +
        "softEdge: \"linear\" | \"smooth\" | \"edge\" (solid center, fades only near the edge) | \"dither\" (fades with fixed dither dots, every painted pixel opaque — pixel art). " +
        "angle: 0-359 — stamp rotation in degrees clockwise (visible with roundness < 100 or a custom tip). " +
        "followStroke: true/false — rotate the stamp along the stroke direction (angle is added). " +
        "roundness: 5-100 — % stamp height (lower = flat nib/calligraphy). " +
        "count: 1-16 — stamps per position (with positionJitter = scatter). " +
        "startTaper: 0-512 — px at the stroke start that grow from thin (0 = off). " +
        "endTaper: 0-512 — px at the stroke end that thin out (0 = off). " +
        "taperMinSize: 0-100 — thinnest taper size, % of size. " +
        "taperOpacity: true/false — tapered parts also fade. " +
        "pressureSize: 0-100 — % pen pressure effect on size (mouse = full pressure). " +
        "pressureOpacity: 0-100 — % pen pressure effect on opacity. " +
        "speedSize: -100-100 — speed effect on size (positive = faster is thicker, negative = faster is thinner). " +
        "positionJitter: 0-32 — px random stamp offset. " +
        "sizeJitter: 0-100 — % a stamp may shrink randomly. " +
        "angleJitter: 0-180 — degrees of random rotation per stamp. " +
        "opacityJitter: 0-100 — % a stamp may fade randomly. " +
        "flipJitter: true/false — randomly mirror stamps. " +
        "hueJitter: 0-180 — degrees of random hue shift. " +
        "saturationJitter: 0-100, brightnessJitter: 0-100 — %p random saturation/brightness shift. " +
        "colorSource: \"primary\" (the pressed button's color) | \"secondary\" (the other color) | \"random\" (one of the two colors per stamp) | \"alongStroke\" (alternates between the two colors along the stroke) | \"randomBlend\" (random mix of the two per stamp) | \"rainbow\" (hue cycles along the stroke) | \"alongOnce\" (primary turns into secondary once, then stays). " +
        "colorPeriod: 2-512 — px from one color to the other for alongStroke/alongOnce, or per hue cycle for rainbow. " +
        "colorCurve: \"pingPong\" | \"smooth\" | \"repeat\" | \"step\" (hard stripes) — how the two colors change along the stroke. " +
        "secondaryOpacity: 1-100 — % opacity on the secondary-color side for two-color sources (multiplied with opacity). " +
        "tip: base64 PNG custom stamp, tipAlpha: true/false, extraTips (more stamps), tipOrder: \"sequence\" | \"random\", textureImage — images set by the user on the Brush Shape page; keep them unchanged (omit them). ";

    private static IEnumerable<JsonObject> BrushMakerToolDefinitions()
    {
        yield return Tool(GetBrushMakerTool,
            "Read the brush selected in the Brush maker: its name, whether it is a received (read-only) brush — editing one makes the user's own copy named \"<name> copy\" — " +
            "its settings as brush JSON, and a picture of sample strokes drawn with it. " + BrushKeysNote,
            new JsonObject());
        yield return Tool(SetBrushMakerTool,
            "Change the settings of the brush selected in the Brush maker (saved to the user's brushes at once; a received brush is copied first). " +
            "Give only the keys to change; the others keep their current values. Returns a picture of sample strokes drawn with the changed brush. " + BrushKeysNote,
            new JsonObject
            {
                ["brush"] = new JsonObject { ["type"] = "object", ["description"] = "Brush JSON keys to change (see the key list)." },
                ["name"] = Str("New name of the brush (short, in the user's language). Omit to keep the current name."),
            },
            "brush");
    }

    private static BrushMakerView RequireBrushMaker()
        => EffectMakerWindow.Current is { IsShown: true } window
            ? window.ShowBrushMaker()
            : throw new ToolError(UiStrings.Ai_BrushMaker_Closed);

    private static JsonObject GetBrushMaker()
    {
        var view = RequireBrushMaker();
        var preset = view.Brush;
        var settings = BrushFormat.Write(preset);
        settings.Remove("name");
        var o = new JsonObject
        {
            ["name"] = preset.Name,
            ["received"] = view.IsReceived,
            ["brush"] = settings,
        };
        return BrushPicture(preset, o.ToJsonString(JsonOptions));
    }

    private static JsonObject SetBrushMaker(JsonObject? a)
    {
        var view = RequireBrushMaker();
        var current = view.Brush;
        if (a?["brush"] is not JsonObject changes) throw new ToolError(UiStrings.FormatAi_BrushMaker_BadFields(fields: "brush"));
        var name = OptString(a, "name")?.Trim() is { Length: > 0 } given ? given : null;
        var json = BrushFormat.Write(current);
        foreach (var (key, value) in changes)
            if (key != "name") json[key] = value?.DeepClone();
        // 이름은 아래에서 따로 바꾼다(엄격하게 읽을 때 걸리지 않게 맞는 이름을 넣어 둠)
        json["name"] = AssetManifest.IsValidName(current.Name) ? current.Name : "brush";
        var context = new AssetReadContext("brush", strict: true) { AssetId = current.Id };
        if (BrushFormat.Read(json, current.Id, context) is not { } next)
            throw new ToolError(UiStrings.FormatAi_BrushMaker_BadFields(fields: string.Join(", ", context.Issues.Select(i => i.Detail ?? i.Message).Distinct())));
        var result = view.SetFromAi(next with { Id = current.Id, Name = current.Name }, name);
        return BrushPicture(result, UiStrings.FormatAi_BrushMaker_Set(name: result.Name));
    }

    /// <summary>브러시로 그은 견본 획(어두운 바탕 위, 기본색·보조색 기본값)을 크게 그린 그림과 글.</summary>
    private static JsonObject BrushPicture(BrushPreset preset, string text)
    {
        const int width = 160, height = 48;
        var stroke = BrushPreview.Render(preset, width, height);
        var sheet = new PixelImage(width, height);
        var back = new Color32(32, 32, 32, 255);
        for (int i = 0; i < sheet.Pixels.Length; i++) sheet.Pixels[i] = Color32.BlendOver(back, stroke.Pixels[i]);
        var (png, zoom) = Enlarge(sheet, null);
        return ImageResult(png, text + "\n" + UiStrings.FormatAi_BrushMaker_Picture(zoom: zoom));
    }
}
