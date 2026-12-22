using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

/// <summary>AI가 사용자에게 권하는 상점 에셋 하나(채팅 입력란 위 카드): 목록 항목, 미리보기 PNG(없으면 null), AI가 든 까닭.</summary>
public sealed record StoreAssetOffer(RemoteCatalogEntry Entry, byte[]? Preview, string Reason);

/// <summary>
/// 홈페이지 에셋 도구(<see cref="AiToolGroup.StoreAssets"/>)와 브러시 도구: 온라인 목록에서 그림에 맞는 효과·브러시를 찾고(<c>search_store_assets</c>),
/// 사용자에게 받을지 묻고 받으면 설치한다(<c>offer_store_asset</c> — 받기는 서버가 내려받기 수를 세고, 앱이 조회 수도 하나 올림). 이번 차례에 받은 것은
/// <see cref="TurnDownloads"/>에 남아 채팅이 차례 끝에 "마음에 드셨나요?"(좋아요)를 묻는다. 브러시 도구는 내 브러시·받은 브러시를 보고(<c>list_brushes</c>)
/// 브러시 도구와 같은 엔진으로 획을 칠한다(<c>paint_brush_stroke</c>).
/// </summary>
public sealed partial class PixelTools
{
    private const string SearchStoreTool = "search_store_assets";
    private const string OfferStoreTool = "offer_store_asset";
    private const string ListBrushesTool = "list_brushes";
    private const string BrushStrokeTool = "paint_brush_stroke";
    /// <summary>홈페이지 에셋 도구 묶음(<see cref="AiToolGroup.StoreAssets"/>).</summary>
    public static readonly string[] StoreTools = [SearchStoreTool, OfferStoreTool];
    private const int MaxStrokePoints = 2000;

    /// <summary>마지막으로 읽은 온라인 목록(찾기 결과의 패키지를 권할 때 다시 받지 않게).</summary>
    private RemoteCatalogSnapshot? _storeSnapshot;

    /// <summary>이번 차례에 사용자가 받은 상점 패키지(패키지 ID, 보일 이름, 종류 글) — 채팅이 차례 끝에 좋아요를 묻고 비운다.</summary>
    public List<(string PackageId, string Name)> TurnDownloads { get; } = [];

    private static IEnumerable<JsonObject> StoreToolDefinitions()
    {
        yield return Tool(SearchStoreTool,
            "Search the Chickxel online asset store (chickxel.com) for layer effects and Brush-tool brushes made by Chickxel and the community. " +
            "Use it before drawing when a ready-made effect (outline, glow, shine, sparkle, shake, dissolve, ...) or brush (spray, chalk, dither, scatter, " +
            "tapered ink, ...) could give the requested look better than drawing it pixel by pixel. Returns JSON packages [{id, name, summary, kind (effect/brush), " +
            "tags, installed: asset ids when the user already has it}], best matches first. Read-only; needs the internet.",
            new JsonObject
            {
                ["query"] = Str("What you are looking for, in English (e.g. \"outline glow\", \"spray paint\", \"grass\")."),
                ["kind"] = Enum("Kind of asset (default any).", "effect", "brush", "any"),
                ["limit"] = Int("Maximum number of packages (default 8).", 1, 20),
            },
            "query");
        yield return Tool(OfferStoreTool,
            "Offer one store package from search_store_assets to the user when it fits the request exactly. A card above the chat input shows its preview, " +
            "your reason and Download / No thanks buttons (and a link to its web page); this waits for the answer. On Download it is installed and the result tells " +
            "you the asset id to use: add_effect with type = that id for an effect, paint_brush_stroke with brush = that id for a brush. Then draw with it. " +
            "If the user declines, continue without it and do not offer it again. Offer at most two packages per request; do not offer one that is already installed (use it directly).",
            new JsonObject
            {
                ["id"] = Str("Package id from search_store_assets."),
                ["reason"] = Str("One short sentence in the user's language: why this asset fits what they asked for."),
            },
            "id", "reason");
        yield return Tool(ListBrushesTool,
            "List the Brush-tool brushes you can paint with in paint_brush_stroke: the user's own brushes and received ones (from the store or files). " +
            "Returns JSON [{id, name, source (mine/received), shape, size, spacing, texture, opacity, softness, taper, pressure, jitter, colorSource}].",
            new JsonObject());
        yield return Tool(BrushStrokeTool,
            "Paint one stroke with a Brush-tool brush (as if the user dragged the Brush tool along `points`): the brush's tip shape, size, spacing, texture, " +
            "opacity, soft edge, start/end taper, pressure response, jitter and color source all apply, and overlaps within the stroke don't build up. " +
            "Use several calls for several strokes. One undo step.",
            new JsonObject
            {
                ["brush"] = Str("Brush id or name from list_brushes (or an id returned by offer_store_asset)."),
                ["points"] = new JsonObject
                {
                    ["type"] = "array",
                    ["minItems"] = 1,
                    ["maxItems"] = MaxStrokePoints,
                    ["items"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "number" }, ["minItems"] = 2, ["maxItems"] = 2 },
                    ["description"] = "Stroke path as [x, y] pixel coordinates in the cel (fractions allowed). The brush stamps along the path at its own spacing.",
                },
                ["pressure"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject { ["type"] = "number", ["minimum"] = 0, ["maximum"] = 1 },
                    ["description"] = "Optional pen pressure 0-1 per point (same length as points), for brushes that react to pressure. Default 1 (full pressure).",
                },
                ["color"] = ColorProp("Primary color (the brush's main color)."),
                ["secondary_color"] = ColorProp("Secondary color for brushes that use both colors (random or along the stroke). Default: same as color."),
                ["seed"] = Int("Random seed for jitter and spray texture (default random).", 0),
                ["frame"] = FrameProp(),
                ["layer"] = LayerProp(),
            },
            "brush", "points", "color");
    }

    // ───────────── 상점 ─────────────

    private async Task<JsonObject> SearchStoreAsync(JsonObject? a, CancellationToken ct)
    {
        var query = ReqString(a, "query").Trim();
        var kind = OptEnum(a, "kind", "effect", "brush", "any") ?? "any";
        int limit = OptInt(a, "limit", 1, 20) ?? 8;
        var snapshot = await AppAssets.Remote.FetchCatalogAsync(ct);
        if (snapshot.Packages.Count == 0 && snapshot.Error is { } error) throw new ToolError(UiStrings.FormatAiStore_Offline(error: error.Message));
        _storeSnapshot = snapshot;
        string[] kinds = kind switch
        {
            "effect" => [AssetKinds.EffectScript],
            "brush" => [AssetKinds.Brush],
            _ => [AssetKinds.EffectScript, AssetKinds.Brush],
        };
        var found = StoreSearch.Find(snapshot.Packages, query, kinds, limit, AppAssets.Options.AppVersion);
        var list = new JsonArray();
        foreach (var p in found)
        {
            var installed = Installed(p.Id);
            list.Add(new JsonObject
            {
                ["id"] = p.Id,
                ["name"] = p.DisplayName,
                ["summary"] = p.DisplaySummary,
                ["kind"] = p.Kinds.ContainsKey(AssetKinds.Brush) ? "brush" : "effect",
                ["tags"] = new JsonArray([.. p.Tags.Select(t => (JsonNode)JsonValue.Create(t)!)]),
                ["installed"] = new JsonArray([.. installed.Select(e => (JsonNode)JsonValue.Create(e.Id)!)]),
            });
        }
        return TextResult(new JsonObject { ["packages"] = list }.ToJsonString(JsonOptions));
    }

    /// <summary>설치된 에셋 중 상점 패키지 <paramref name="packageId"/>에서 온 것.</summary>
    private static List<AssetEntry> Installed(string packageId)
        => AppAssets.Catalog.All.Where(e => e.Store?.PackageId == packageId).ToList();

    private async Task<JsonObject> OfferStoreAsync(JsonObject? a, CancellationToken ct)
    {
        var id = ReqString(a, "id").Trim();
        var reason = ReqString(a, "reason").Trim();
        var snapshot = _storeSnapshot ?? await AppAssets.Remote.FetchCatalogAsync(ct);
        _storeSnapshot = snapshot;
        if (snapshot.Find(id) is not { } entry) throw new ToolError(UiStrings.FormatAiStore_NotFound(id: id));
        if (Installed(id) is { Count: > 0 } already) return TextResult(UseText(already, UiStrings.FormatAiStore_AlreadyInstalled(name: entry.DisplayName)));
        if (entry.IncompatibleReason(AppAssets.Options.AppVersion) is { } incompatible) throw new ToolError(incompatible);

        byte[]? preview = null;
        try { preview = await AppAssets.Remote.GetPreviewAsync(entry, ct); }
        catch (RemoteAssetException) { }
        var accepted = await _host.OfferStoreAssetAsync(new StoreAssetOffer(entry, preview, reason), ct);
        if (accepted is null) throw new ToolError(UiStrings.AiQuestion_Cancelled);
        if (accepted == false) return TextResult(UiStrings.FormatAiStore_Declined(name: entry.DisplayName));
        if (_host is not Visual owner || await AppAssets.InstallRemoteAsync(owner, entry, null, ct) is not { Count: > 0 } installed)
            throw new ToolError(UiStrings.FormatAiStore_InstallFailed(name: entry.DisplayName));
        // 받기는 서버가 내려받기 수를 센다. 조회 수는 앱이 알린다(실패해도 그리기는 계속).
        _ = CountViewAsync(entry.Id);
        if (!TurnDownloads.Any(d => d.PackageId == entry.Id)) TurnDownloads.Add((entry.Id, entry.DisplayName));
        return TextResult(UseText(installed, UiStrings.FormatAiStore_Installed(name: entry.DisplayName)));
    }

    private static async Task CountViewAsync(string packageId)
    {
        try { await AppCommunity.Client.ViewAssetAsync(packageId); }
        catch (Chickxel.Core.Community.CommunityException) { }
    }

    /// <summary>받은 에셋을 어떻게 쓰는지(모델에게): 효과는 add_effect type, 브러시는 paint_brush_stroke brush.</summary>
    private static string UseText(IReadOnlyList<AssetEntry> installed, string head)
    {
        var lines = new List<string> { head };
        foreach (var e in installed)
            lines.Add(e.Kind == AssetKinds.Brush
                ? $"- brush \"{e.DisplayName}\": paint_brush_stroke with brush = \"{e.Id}\""
                : e.Kind == AssetKinds.EffectScript
                    ? $"- effect \"{e.DisplayName}\": add_effect with type = \"{e.Id}\" (see list_effect_types for its settings)"
                    : $"- {e.Kind} \"{e.DisplayName}\" (id {e.Id})");
        return string.Join("\n", lines);
    }

    // ───────────── 브러시 ─────────────

    /// <summary>쓸 수 있는 브러시: 내 브러시와 받은 브러시(받은 브러시는 방금 설치해 도구 상태에 아직 없을 수 있어 저장소에서도 찾음).</summary>
    private IEnumerable<(BrushPreset Preset, bool Mine)> Brushes()
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in Ctx.Brushes.Presets)
            if (seen.Add(p.Id)) yield return (p, true);
        foreach (var p in Ctx.InstalledBrushes)
            if (seen.Add(p.Id)) yield return (p, false);
        foreach (var e in AppAssets.Catalog.Brushes)
            if (e.Brush is { } b && seen.Add(e.Id)) yield return (b with { Id = e.Id, Name = e.DisplayName }, false);
    }

    private JsonObject ListBrushes()
    {
        var list = new JsonArray();
        foreach (var (p, mine) in Brushes())
            list.Add(new JsonObject
            {
                ["id"] = p.Id, ["name"] = p.Name, ["source"] = mine ? "mine" : "received",
                ["shape"] = p.Tip is not null ? "custom" : p.Shape.ToString().ToLowerInvariant(), ["size"] = p.Size, ["spacing"] = p.Spacing,
                ["texture"] = p.Texture == BrushTexture.None ? "none" : $"{p.Texture.ToString().ToLowerInvariant()} {p.Density}%",
                ["opacity"] = p.Opacity, ["softness"] = p.Softness,
                ["taper"] = p.StartTaper > 0 || p.EndTaper > 0 ? $"start {p.StartTaper}px, end {p.EndTaper}px" : "none",
                ["pressure"] = $"size {p.PressureSize}%, opacity {p.PressureOpacity}%",
                ["jitter"] = $"position {p.PositionJitter}px, size {p.SizeJitter}%, hue {p.HueJitter}, brightness {p.BrightnessJitter}",
                ["colorSource"] = p.ColorSource.ToString().ToLowerInvariant(),
            });
        return TextResult(new JsonObject { ["brushes"] = list }.ToJsonString(JsonOptions));
    }

    private JsonObject PaintBrushStroke(string tool, JsonObject? a)
    {
        var key = ReqString(a, "brush").Trim();
        var brushes = Brushes().Select(b => b.Preset).ToList();
        var preset = brushes.FirstOrDefault(b => b.Id == key)
                     ?? brushes.FirstOrDefault(b => string.Equals(b.Name, key, StringComparison.CurrentCultureIgnoreCase))
                     ?? throw new ToolError(UiStrings.FormatAiBrush_NotFound(brush: key));
        if (a?["points"] is not JsonArray points || points.Count is 0 or > MaxStrokePoints) throw new ToolError(UiStrings.AiBrush_BadPoints);
        var pressures = a["pressure"] as JsonArray;
        var t = EditTarget(a);
        var color = Paint(ReqColor(a, "color"));
        var secondary = a["secondary_color"] is null ? color : Paint(ReqColor(a, "secondary_color"));
        uint seed = OptInt(a, "seed", 0) is { } s ? (uint)s : (uint)Random.Shared.Next();
        var stroke = new BrushStroke(preset, seed);
        for (int i = 0; i < points.Count; i++)
        {
            if (points[i] is not JsonArray { Count: 2 } xy || !TryNumber(xy[0], out double x) || !TryNumber(xy[1], out double y)
                || Math.Abs(x) > CoordLimit || Math.Abs(y) > CoordLimit)
                throw new ToolError(UiStrings.AiBrush_BadPoints);
            float pressure = pressures is not null && i < pressures.Count && TryNumber(pressures[i], out double pr) ? (float)Math.Clamp(pr, 0, 1) : 1f;
            stroke.MoveTo(new BrushInput(x, y, pressure, 0));
        }
        int changed = _editor.PaintBrush(tool, t, stroke, color, secondary);
        return Done(tool, changed, t);
    }

    private static bool TryNumber(JsonNode? node, out double value)
    {
        value = 0;
        return node is JsonValue v && (v.TryGetValue(out value) || v.TryGetValue(out int i) && (value = i) == i) && double.IsFinite(value);
    }
}
