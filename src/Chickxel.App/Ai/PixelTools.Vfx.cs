using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.App.Ai;

/// <summary>
/// VFX 도구(VFX 탭의 AI 칸 — <see cref="McpScope.Vfx"/> — 과, VFX 탭이 열려 있으면 채팅에서도): 지금 효과 읽기·바꾸기(실행 취소 한 단계 —
/// <see cref="VfxWorkspace.ApplyFromAi"/>), 방출기 일부 고치기·더하기·빼기, 프리셋 불러오기(권하는 움직임 미리보기도), 글자 줄로 파티클 그림 그리기,
/// 미리보기 띠 그림(움직임 길을 따라 — 리본·잔상·이동 먼지가 보이게). 값은 VFX 파일과 같은 JSON(<see cref="VfxJson"/>)으로 주고받는다. 내보내기는 사람이 내보내기 단추로 한다.
/// </summary>
public sealed partial class PixelTools
{
    private const string GetVfxGuideTool = "get_vfx_guide";
    private const string GetVfxTool = "get_vfx";
    private const string SetVfxTool = "set_vfx";
    private const string SetVfxEmitterTool = "set_vfx_emitter";
    private const string AddVfxEmitterTool = "add_vfx_emitter";
    private const string RemoveVfxEmitterTool = "remove_vfx_emitter";
    private const string PreviewVfxTool = "preview_vfx";
    private const string ListVfxPresetsTool = "list_vfx_presets";
    private const string LoadVfxPresetTool = "load_vfx_preset";
    private const string SetVfxTextureTool = "set_vfx_texture";

    /// <summary>VFX 탭 도구(효과 파일은 문서가 아니므로 "지금 그림만"이어도 됨).</summary>
    internal static readonly string[] VfxTools =
    [
        GetVfxGuideTool, GetVfxTool, SetVfxTool, SetVfxEmitterTool, AddVfxEmitterTool, RemoveVfxEmitterTool, PreviewVfxTool,
        ListVfxPresetsTool, LoadVfxPresetTool, SetVfxTextureTool,
    ];

    /// <summary>VFX AI 칸(<see cref="McpScope.Vfx"/>)이 쓸 수 있는 도구: VFX 도구와 열린 그림 보기(참고 그림 — 문서는 고치지 않음).</summary>
    public static readonly IReadOnlySet<string> VfxScopeTools = new HashSet<string>([.. VfxTools, "get_document", "get_image", "get_pixels"], StringComparer.Ordinal);

    /// <summary>미리보기 띠의 프레임 수 기본값·최대.</summary>
    private const int VfxStripFrames = 8, MaxVfxStripFrames = 16;

    /// <summary>프리셋 한 줄 설명(id → 영어).</summary>
    private static readonly Dictionary<string, string> VfxPresetNotes = new(StringComparer.Ordinal)
    {
        ["explosion"] = "one-shot blast: white flash, fiery debris with gravity, sparks, dark smoke",
        ["hit-sparks"] = "short impact: flash and fast sparks flying out, for melee/bullet hits",
        ["slash"] = "sword arc swipe with streak sparks",
        ["muzzle-flash"] = "very short forward flash cone and sparks for guns",
        ["blood-splatter"] = "red droplets bursting sideways and falling",
        ["dash-dust"] = "dust puffs left behind at the feet when dashing",
        ["fire"] = "looping flame: rising flame sprites, embers, smoke",
        ["lightning"] = "electric burst with bolts and blue-white sparks",
        ["frost-nova"] = "icy ring expanding outward with flakes",
        ["poison-cloud"] = "looping green toxic cloud with bubbles",
        ["energy-charge"] = "particles pulled into the center while charging",
        ["shield-pulse"] = "expanding ring pulse around a character",
        ["black-hole"] = "swirling particles spiralling inward",
        ["holy-pillar"] = "rising column of golden light",
        ["heal"] = "green pluses and sparkles rising from the feet",
        ["power-up"] = "looping aura rising around a character",
        ["pickup-sparkle"] = "small star burst when collecting an item",
        ["sparkle-glint"] = "occasional twinkling star glints",
        ["rain"] = "looping screen-wide falling rain streaks",
        ["snow"] = "looping slowly drifting snowflakes",
        ["smoke"] = "looping soft smoke rising and fading",
        ["embers"] = "looping glowing embers floating upward",
        ["fireflies"] = "looping wandering glowing dots",
        ["falling-leaves"] = "looping leaves tumbling down",
        ["bubbles"] = "looping bubbles rising and wobbling",
        ["sword-trail"] = "ribbon arc behind a sword swing (white-hot to blue fade) with a few sparks — preview motion Swing",
        ["dash-afterimage"] = "fading cyan afterimages of the character (actor:sprite, rateOverDistance) plus dust — preview motion Dash",
        ["run-dust"] = "dust puffs and pebbles kicked up at the feet while moving (rateOverDistance) — preview motion Walk",
        ["magic-trail"] = "glowing ribbon with sparkles left along the path of a moving orb — preview motion Circle",
        ["footstep-sparks"] = "small sparks from the feet while walking (rateOverDistance) — preview motion Walk",
    };

    private static IEnumerable<JsonObject> VfxToolDefinitions()
    {
        const string where = "Works on the effect open in the VFX tab (the user must have the VFX tab open). ";
        yield return Tool(GetVfxGuideTool,
            "Reference for Chickxel VFX particle effects: every JSON key with units and ranges, builtin texture ids, preset ids, engine export caveats and design tips. Read it before designing an effect.",
            new JsonObject());
        yield return Tool(GetVfxTool,
            where + "Read the current effect as VFX JSON (textures listed without image data), its asset name and whether it is a received (read-only) asset.",
            new JsonObject());
        yield return Tool(SetVfxTool,
            where + "Replace the whole effect with the given VFX JSON (see get_vfx_guide) as one undo step. Textures listed without png keep their current image by id; if \"textures\" is omitted all current textures are kept. " +
            "Returns the values that were adjusted to the allowed ranges and a preview strip (frames left to right over the effect, dark background).",
            new JsonObject { ["vfx"] = new JsonObject { ["type"] = "object", ["description"] = "The complete effect JSON: {name, duration, loop, pixelsPerUnit, emitters:[...], textures?:[...]}." } },
            "vfx");
        yield return Tool(SetVfxEmitterTool,
            where + "Change some keys of one emitter (cheaper than set_vfx for tweaks): the given keys replace the emitter's values, \"shape\" merges its inner keys, null resets a key to its default. One undo step; returns adjusted values and a preview strip.",
            new JsonObject
            {
                ["emitter"] = Str("Name of the emitter to change."),
                ["values"] = new JsonObject { ["type"] = "object", ["description"] = "Emitter JSON keys to change (see get_vfx_guide)." },
                ["rename"] = Str("New emitter name (sub-emitter references follow). Omit to keep the name."),
            },
            "emitter", "values");
        yield return Tool(AddVfxEmitterTool,
            where + "Add an emitter built from the given emitter JSON (missing keys take defaults; give it a unique name). One undo step; returns adjusted values and a preview strip.",
            new JsonObject { ["values"] = new JsonObject { ["type"] = "object", ["description"] = "Emitter JSON (see get_vfx_guide)." } },
            "values");
        yield return Tool(RemoveVfxEmitterTool,
            where + "Remove one emitter by name (sub-emitter references to it are cleared). One undo step; returns a preview strip.",
            new JsonObject { ["emitter"] = Str("Name of the emitter to remove.") },
            "emitter");
        yield return Tool(PreviewVfxTool,
            where + "Render a preview strip of the current effect without changing its emitters: frames spread evenly over the time, left to right, on a dark background. " +
            "With a motion the effect origin moves along a test path (and rotates with it) so ribbons, rateOverDistance emission and actor afterimages show; the default is the effect's previewMotion. " +
            "Afterimages show the Chickxel Village chick (16x14, walking along the path; holding the previewProp in Swing) unless the user enabled a reference image.",
            new JsonObject
            {
                ["frames"] = Int($"Number of frames (default {VfxStripFrames}).", 1, MaxVfxStripFrames),
                ["seconds"] = new JsonObject { ["type"] = "number", ["description"] = "Time span to show (default: one loop, or until a one-shot effect ends, at least one motion period; max 10)." },
                ["motion"] = Enum("Test path for the effect origin: None (still), Swing (sword arc, rotating), Dash (fast run forward), Circle (orbit), Walk (steady walk). Also stores it as the effect's previewMotion (one undo step), so the tab preview and the thumbnail use it.",
                    System.Enum.GetNames<VfxMotion>()),
                ["speed"] = new JsonObject
                {
                    ["type"] = "number", ["minimum"] = VfxMotionPath.MinSpeed, ["maximum"] = VfxMotionPath.MaxSpeed,
                    ["description"] = $"Motion speed multiplier {VfxMotionPath.MinSpeed}-{VfxMotionPath.MaxSpeed} (walk pace, swing speed, dash and orbit speed). Also stores it as the effect's previewSpeed (one undo step).",
                },
                ["prop"] = Enum("What the chick holds in the Swing motion (the origin is its grip; the default Sword's tip is 13 px from the grip, matching a ribbon offsetX of 13). Also stores it as the effect's previewProp (one undo step).",
                    System.Enum.GetNames<VfxPreviewProp>()),
            });
        yield return Tool(ListVfxPresetsTool,
            "List the builtin VFX presets (id, name, category, one-line description). load_vfx_preset puts one in the VFX tab as a starting point.",
            new JsonObject());
        yield return Tool(LoadVfxPresetTool,
            where + "Replace the current effect with a builtin preset (one undo step); its previewMotion is the preset's suggested motion. Returns its JSON summary and a preview strip; then refine it with set_vfx or set_vfx_emitter.",
            new JsonObject { ["id"] = Str("Preset id from list_vfx_presets.") },
            "id");
        yield return Tool(SetVfxTextureTool,
            where + $"Draw a small pixel texture and add it to the effect (or replace the texture with the same id) as one undo step. Up to {VfxAiEdit.MaxTextureSide}x{VfxAiEdit.MaxTextureSide} px and {VfxAiEdit.MaxTextureFrames} frames, all frames the same size. " +
            "Each frame is an array of equal-length row strings, top row first; each character is a palette key, '.' is transparent. " +
            "White/grey textures are tinted by the particle color (startColor x colorOverLife), so draw in white and greys unless the texture needs fixed colors. Set an emitter's \"texture\" to the id to use it. Returns the texture enlarged.",
            new JsonObject
            {
                ["id"] = Str("Texture id (letters, digits, '-' — must not start with 'builtin:' or 'actor:')."),
                ["name"] = Str("Display name (short, in the user's language)."),
                ["frames"] = new JsonObject
                {
                    ["type"] = "array",
                    ["description"] = "Frames: each frame is an array of row strings.",
                    ["items"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
                },
                ["palette"] = new JsonObject { ["type"] = "object", ["description"] = "Character → color \"#RRGGBB\" or \"#RRGGBBAA\" (one-character keys; '.' is always transparent)." },
                ["pivotX"] = new JsonObject { ["type"] = "number", ["description"] = "Pivot x in frame pixels from the left (the point placed on the particle position and rotated around). Omit for the frame centre." },
                ["pivotY"] = new JsonObject { ["type"] = "number", ["description"] = "Pivot y in frame pixels from the top. Omit for the frame centre." },
            },
            "id", "frames", "palette");
    }

    // ───────────── 실행 ─────────────

    private VfxWorkspace RequireVfx()
        => _host is MainForm { CurrentVfxWorkspace: { } workspace } ? workspace : throw new ToolError(UiStrings.Ai_Vfx_Closed);

    private static JsonObject GetVfxGuide() => TextResult(VfxGuide());

    private JsonObject GetVfx()
    {
        var ws = RequireVfx();
        var o = new JsonObject
        {
            ["asset"] = ws.Current.Name,
            ["received"] = ws.IsReceived,
            ["vfx"] = VfxJson.Write(ws.Current, includeTextures: false),
        };
        return TextResult(o.ToJsonString(JsonOptions));
    }

    private JsonObject SetVfx(JsonObject? a)
    {
        var ws = RequireVfx();
        if (Arg(a, "vfx") is not JsonObject given) throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: "vfx must be an object"));
        var json = (JsonObject)given.DeepClone();
        if (!json.ContainsKey("textures")) json["textures"] = VfxJson.Write(ws.Current, includeTextures: false)["textures"]!.DeepClone();
        return ApplyVfx(ws, json);
    }

    private JsonObject SetVfxEmitter(JsonObject? a)
    {
        var ws = RequireVfx();
        string name = ReqString(a, "emitter");
        if (Arg(a, "values") is not JsonObject values) throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: "values must be an object"));
        var json = VfxJson.Write(ws.Current, includeTextures: false);
        var emitters = (JsonArray)json["emitters"]!;
        int index = ws.Current.Emitters.FindIndex(e => e.Name == name);
        if (index < 0) throw new ToolError(UiStrings.FormatAi_Vfx_NoEmitter(name: name, names: EmitterNames(ws.Current)));
        var merged = VfxAiEdit.MergeEmitter((JsonObject)emitters[index]!, values);
        merged["name"] = name;
        if (OptString(a, "rename")?.Trim() is { Length: > 0 } rename && rename != name)
        {
            merged["name"] = rename;
            VfxAiEdit.RenameSubEmitterRefs(emitters, name, rename);
            if (merged["subEmitter"] is JsonValue v && v.TryGetValue<string>(out var sub) && sub == name) merged["subEmitter"] = rename;
        }
        emitters[index] = merged;
        return ApplyVfx(ws, json);
    }

    private JsonObject AddVfxEmitter(JsonObject? a)
    {
        var ws = RequireVfx();
        if (Arg(a, "values") is not JsonObject values) throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: "values must be an object"));
        if (ws.Current.Emitters.Count >= VfxEffect.MaxEmitters) throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: $"an effect has at most {VfxEffect.MaxEmitters} emitters"));
        var json = VfxJson.Write(ws.Current, includeTextures: false);
        ((JsonArray)json["emitters"]!).Add(values.DeepClone());
        return ApplyVfx(ws, json);
    }

    private JsonObject RemoveVfxEmitter(JsonObject? a)
    {
        var ws = RequireVfx();
        string name = ReqString(a, "emitter");
        int index = ws.Current.Emitters.FindIndex(e => e.Name == name);
        if (index < 0) throw new ToolError(UiStrings.FormatAi_Vfx_NoEmitter(name: name, names: EmitterNames(ws.Current)));
        var json = VfxJson.Write(ws.Current, includeTextures: false);
        var emitters = (JsonArray)json["emitters"]!;
        emitters.RemoveAt(index);
        VfxAiEdit.RenameSubEmitterRefs(emitters, name, "");
        return ApplyVfx(ws, json);
    }

    private JsonObject PreviewVfx(JsonObject? a)
    {
        var ws = RequireVfx();
        int frames = OptInt(a, "frames", 1, MaxVfxStripFrames) ?? VfxStripFrames;
        double? seconds = Arg(a, "seconds") is { } s
            ? (s is JsonValue v && v.TryGetValue<double>(out var d) && d > 0 && d <= VfxSheetBake.MaxAutoSeconds ? d
                : throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: $"seconds must be a number above 0 and at most {VfxSheetBake.MaxAutoSeconds}")))
            : null;
        if (OptString(a, "motion") is { } m)
            ws.PreviewMotion = System.Enum.TryParse<VfxMotion>(m, ignoreCase: true, out var motion) && System.Enum.IsDefined(motion) ? motion
                : throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: "motion must be one of " + string.Join(", ", System.Enum.GetNames<VfxMotion>())));
        if (Arg(a, "speed") is { } sp)
            ws.PreviewSpeed = sp is JsonValue sv && sv.TryGetValue<double>(out var speed) && speed >= VfxMotionPath.MinSpeed && speed <= VfxMotionPath.MaxSpeed ? speed
                : throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: $"speed must be a number from {VfxMotionPath.MinSpeed} to {VfxMotionPath.MaxSpeed}"));
        if (OptString(a, "prop") is { } pr)
            ws.PreviewProp = System.Enum.TryParse<VfxPreviewProp>(pr, ignoreCase: true, out var prop) && System.Enum.IsDefined(prop) ? prop
                : throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: "prop must be one of " + string.Join(", ", System.Enum.GetNames<VfxPreviewProp>())));
        return VfxStrip(ws, frames, seconds, ws.Current.Name);
    }

    private static JsonObject ListVfxPresets()
    {
        var list = new JsonArray();
        foreach (var p in VfxPresets.All)
            list.Add(new JsonObject
            {
                ["id"] = p.Id, ["name"] = p.EnglishName, ["category"] = p.Category, ["description"] = VfxPresetNotes.GetValueOrDefault(p.Id, p.EnglishName),
                ["motion"] = p.Motion.ToString(),
            });
        return TextResult(list.ToJsonString(JsonOptions));
    }

    private JsonObject LoadVfxPreset(JsonObject? a)
    {
        var ws = RequireVfx();
        string id = ReqString(a, "id");
        var preset = VfxPresets.Find(id) ?? throw new ToolError(UiStrings.FormatAi_Vfx_NoPreset(id: id));
        var fx = preset.Create();
        ws.ApplyFromAi(fx);
        var summary = string.Join(", ", ws.Current.Emitters.Select(e => e.Name));
        return VfxStrip(ws, VfxStripFrames, null, UiStrings.FormatAi_Vfx_Applied(name: ws.Current.Name) + "\nemitters: " + summary);
    }

    private JsonObject SetVfxTexture(JsonObject? a)
    {
        var ws = RequireVfx();
        string id = ReqString(a, "id").Trim();
        if (Arg(a, "palette") is not JsonObject palette) throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: "palette must be an object"));
        double pivotX = OptNumber(a, "pivotX", 0, VfxAiEdit.MaxTextureSide) ?? double.NaN, pivotY = OptNumber(a, "pivotY", 0, VfxAiEdit.MaxTextureSide) ?? double.NaN;
        VfxTexture texture;
        try { texture = VfxAiEdit.ParseTexture(id, OptString(a, "name") ?? id, ReqArray(a, "frames"), palette, pivotX, pivotY); }
        catch (ArgumentException e) { throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: e.Message)); }
        var fx = ws.Current.Clone();
        int at = fx.Textures.FindIndex(t => t.Id == texture.Id);
        if (at >= 0) fx.Textures[at] = texture;
        else if (fx.Textures.Count >= VfxEffect.MaxTextures) throw new ToolError(UiStrings.FormatAi_Vfx_BadArgs(detail: $"an effect has at most {VfxEffect.MaxTextures} textures"));
        else fx.Textures.Add(texture);
        ws.ApplyFromAi(fx);
        // 프레임을 가로로 늘어놓아(1px 틈) 어두운 바탕 위에 크게
        int w = texture.FrameWidth, h = texture.FrameHeight, n = texture.FrameCount;
        var sheet = new PixelImage(n * (w + 1) - 1, h);
        var back = new Color32(32, 32, 32, 255);
        Array.Fill(sheet.Pixels, back);
        for (int i = 0; i < n; i++)
        {
            var frame = texture.Frame(i);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    sheet[i * (w + 1) + x, y] = Color32.BlendOver(back, frame[x, y]);
        }
        var (png, zoom) = Enlarge(sheet, null);
        return ImageResult(png, UiStrings.FormatAi_Vfx_TextureSet(id: texture.Id, width: w, height: h, frames: n, zoom: zoom));
    }

    /// <summary>JSON을 읽어(없는 그림 데이터는 지금 효과에서) 실행 취소 한 단계로 적용하고, 맞춘 값과 미리보기 띠를 돌려준다.</summary>
    private static JsonObject ApplyVfx(VfxWorkspace ws, JsonObject json)
    {
        var warnings = new List<string>();
        var fx = VfxJson.Read(json, warnings, texturesFrom: ws.Current);
        ws.ApplyFromAi(fx);
        var text = new StringBuilder(UiStrings.FormatAi_Vfx_Applied(name: ws.Current.Name));
        if (warnings.Count > 0) text.Append('\n').Append(UiStrings.FormatAi_Vfx_Warnings(list: string.Join("; ", warnings.Distinct())));
        return VfxStrip(ws, VfxStripFrames, null, text.ToString());
    }

    private static string EmitterNames(VfxEffect fx) => string.Join(", ", fx.Emitters.Select(e => e.Name));

    /// <summary>
    /// 효과를 처음부터 돌려 <paramref name="seconds"/>(null = 자동 — 한 바퀴 또는 끝날 때까지, 움직임이 있으면 적어도 그 한 바퀴) 동안 고르게 떠 낸 <paramref name="frames"/>장을
    /// 어두운 바탕 위에 가로로 늘어놓아 크게 그린 그림과 글. 효과 자리는 탭 미리보기의 움직임 길을 따라가고, 대상 그림(잔상)은 미리보기의 것.
    /// </summary>
    private static JsonObject VfxStrip(VfxWorkspace ws, int frames, double? seconds, string text)
    {
        var fx = ws.Current;
        var motion = ws.PreviewMotion;
        double span = Math.Max(0.05, seconds ?? VfxWorkspace.StripSeconds(fx, motion));
        var baked = VfxSheetBake.Bake(fx, ws.StripOptions(motion, span, Math.Clamp(frames * 2 / span, 1, 60)));
        if (motion != VfxMotion.None)
            text += "\nmotion: " + motion + string.Create(CultureInfo.InvariantCulture, $" x{fx.PreviewSpeed:0.##}") + (motion == VfxMotion.Swing ? ", prop: " + fx.PreviewProp : "");
        int count = baked.Frames.Count, w = baked.FrameWidth, h = baked.FrameHeight;
        frames = Math.Min(frames, count);
        const int gap = 2;
        var sheet = new PixelImage(frames * (w + gap) - gap, h);
        var back = new Color32(24, 24, 32, 255);
        var line = new Color32(70, 70, 80, 255);
        Array.Fill(sheet.Pixels, line);
        var times = new StringBuilder();
        for (int i = 0; i < frames; i++)
        {
            int k = Math.Min(count - 1, (int)((i + 0.5) * count / frames));
            var f = baked.Frames[k];
            int ox = i * (w + gap);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    sheet[ox + x, y] = Color32.BlendOver(back, f[x, y]);
            if (i > 0) times.Append(", ");
            times.Append((k / baked.Fps).ToString("0.00", CultureInfo.InvariantCulture));
        }
        var (png, zoom) = Enlarge(sheet, null);
        return ImageResult(png, text + "\n" + UiStrings.FormatAi_Vfx_Picture(frames: frames, times: times.ToString(), width: w, height: h, zoom: zoom));
    }

    /// <summary>소품마다 쥔 점에서 끝까지의 거리(안내 글 — 리본 옮김을 맞출 때).</summary>
    private static string PropTips()
        => string.Join(", ", System.Enum.GetValues<VfxPreviewProp>().Where(p => VfxPreviewProps.Get(p) is not null)
            .Select(p => string.Create(CultureInfo.InvariantCulture, $"{p} {VfxPreviewProps.Get(p)!.Reach} px")));

    /// <summary>get_vfx_guide 글(키·단위·범위·기본 그림·프리셋·엔진 차이·좋은 픽셀 아트 VFX 요령).</summary>
    private static string VfxGuide()
    {
        var sb = new StringBuilder();
        sb.Append($$"""
            # Chickxel VFX JSON

            Coordinates: units are pixels; +x right, +y UP; angles in degrees counter-clockwise, 0 = right, 90 = up, 180 = left, 270 (or -90) = down. Time in seconds. The effect origin is (0,0).
            The origin can move and rotate while the effect plays (the user drags it in the preview, the preview "motion" moves it along a test path, and in the Animation tab it follows the object it is attached to, rotating with it): shape, offset, direction and local-space particles rotate with the origin; gravity stays in the world.
            Value forms: a range is a number or [min, max] (random per particle); a curve is [[t, value], ...] with t 0-1 over the particle's life (linear between keys, up to 8 keys; a plain number = constant);
            a gradient is [[t, "#RRGGBBAA"], ...] (up to 8 keys; a plain "#RRGGBB" string = solid). Out-of-range numbers are clamped and reported.

            ## Effect
            - name: string (1-64). duration: 0.05-60 s, one emission cycle. loop: true repeats the cycle forever (ambient/aura/fire); false = one-shot (hits, explosions).
            - pixelsPerUnit: 1-1024 (default 16) — engine scale for export (Unity units, Godot ignores).
            - previewMotion: "None" | "Swing" | "Dash" | "Circle" | "Walk" [None] — preview-only path so trails, dust and afterimages move in the tab preview, the preview strips and the asset thumbnail; not exported. Set it for movement effects (Swing for sword trails, Dash for afterimages, Walk for footstep dust, Circle for projectile trails).
            - previewSpeed: 0.25-3 [1] — preview-only speed multiplier of that path (walk pace, swing speed, dash and orbit speed); the chick's walk cycle follows the distance walked so its steps stay in time.
            - previewProp: "None" | "ShortSword" | "Sword" | "Katana" | "Axe" | "Spear" | "Staff" [Sword] — preview-only: what the chick holds in the Swing motion (rotating with the origin, grip = origin). Tip distance from the grip: {{PropTips()}} — put Swing ribbons' shape offsetX at the tip.
            - emitters: up to 16 (drawn by "order", then list order). textures: up to 32 custom textures [{id, name, frameWidth, frameHeight, columns, rows, frameCount, pivotX?, pivotY?, png?}] — use set_vfx_texture to draw them; omit png to keep an existing one. pivotX/pivotY = the point (frame pixels from the top-left, y down) placed on the particle position and rotated around; omit for the frame centre (e.g. a sword-blade texture pivoted at its hilt).

            ## Emitter keys (defaults in brackets)
            - name (unique, 1-40), enabled [true], kind "Particles" | "Ribbon" [Particles], delay 0-60 s [0] (waits once at effect start, even for loops), order -100-100 [0] (higher draws on top).
            - rate 0-1000 particles/s during duration [10]; rateOverDistance 0-10 particles per pixel the origin travels [0] (added to rate, spread evenly along the travelled path — dust while running, afterimages while dashing; nothing while standing still); bursts [{time, count}] up to 16 (time within each cycle, count 1-5000); maxParticles 1-5000 [200] alive at once.
            - lifetime range 0.01-60 s [[0.6,1.0]]. worldSpace [true]: particles stay where they were born when the effect moves; false = they move with the effect.
            - shape {kind, radius [8], thickness 0-1 [0], arc 1-360 [360], width [16], height [16], offsetX, offsetY, angle} — kind: "Point" | "Circle" (filled disc) | "Ring" (circle edge; thickness = band as fraction of radius) | "Box" (width x height) | "Line" (horizontal, length = width, rotated by angle). arc limits Circle/Ring to an arc starting at angle 0 going CCW.
            - direction -360-360 [90] and spread 0-180 [15] (half-angle each side; 180 = all directions); speed range px/s along that direction [[30,60]]; radialSpeed range px/s outward from the shape center (negative = inward) [0] — use spread 180 + speed for a burst from a point, radialSpeed for bursts from rings/circles.
            - gravityX, gravityY px/s² [0] (gravity = negative gravityY, e.g. -150; rising smoke/fire = small positive). radialAccel range (outward, negative = pull in) [0], tangentialAccel range (CCW swirl) [0].
            - drag 0-50 /s [0]: velocity shrinks by e^-drag per second — 3-8 gives a fast burst that eases out and stops (great for hits and explosions).
            - noiseStrength 0-2000 px/s [0] and noiseFrequency 0.01-20 [1]: wobble/turbulence (smoke, fireflies, magic).
            - startRotation range degrees [0], angularVelocity range deg/s (+ = CCW) [0], alignToVelocity [false] (texture points along motion — streaks, sparks, rain).
            - startSize range 0-64 [1] = scale of the texture's own pixel size (1 = drawn at native size); sizeOverLife curve 0-16 [1] multiplies it (e.g. [[0,1],[1,0]] shrink, [[0,0.3],[0.2,1.2],[1,1.6]] puff).
            - startColor gradient [white]: each particle picks a random point of it at birth (use 2-3 keys for color variation). colorOverLife gradient [white → transparent]: multiplied over life — use it for fading alpha and white-hot → dark ramps.
            - texture: a builtin id, a custom texture id or "actor:sprite" [builtin:dot]. "actor:sprite" = the picture of whatever the effect is attached to (the Animation-tab object, or in the VFX preview the reference image / the Chickxel Village chick), captured when each particle is born, drawn with its pivot and rotation and tinted by the particle color — afterimages. Engines cannot do this, so such emitters are left out of Unity/Godot exports. frameMode for multi-frame textures: "OverLifetime" (plays once over life) | "Fps" (loops at frameRate 0.1-120 [12]) | "Random" (one random frame per particle).
            - blend: "Alpha" | "Additive" (adds light: glows, sparks, fire, magic; looks best on dark backgrounds).
            - trail [false], trailLifetime 0.01-5 s [0.15], trailWidth 0.5-256 px [2]: a ribbon behind each particle, tapering to 0, colored like the particle.
            - Ribbon emitters (kind "Ribbon"): draw one band through the path of the origin (+ shape offsetX/offsetY, rotated with the origin) over the last trailLifetime seconds; width trailWidth at the head tapering to 0 at the tail; color = startColor (its first key) x colorOverLife (t 0 = head, 1 = tail); blend, order, delay and worldSpace apply (worldSpace true = the path stays in the world, false = it moves with the effect). rate, bursts, speed, forces, texture and sub-emitters are ignored. It only shows while the origin moves — sword swings, dash streaks, magic projectiles.
            - subEmitter: name of another emitter; subTrigger "Death" | "Birth" [Death]; subCount 1-500 [5]. The target emitter never emits on its own — it only spawns subCount particles at each parent particle's death/birth position (fireworks, splashes, impact debris). A target may not have its own subEmitter and cannot be itself.

            ## Builtin textures (white — tinted by the particle color)

            """);
        sb.Append(string.Join(", ", VfxBuiltinTextures.All.Select(t => string.Create(CultureInfo.InvariantCulture, $"{t.Id} ({t.FrameWidth}x{t.FrameHeight}{(t.FrameCount > 1 ? $", {t.FrameCount} frames" : "")})"))));
        sb.Append("\n\n## Presets (load_vfx_preset)\n");
        foreach (var p in VfxPresets.All)
            sb.Append("- ").Append(p.Id).Append(" (").Append(p.Category).Append("): ").Append(VfxPresetNotes.GetValueOrDefault(p.Id, p.EnglishName)).Append('\n');
        sb.Append("""

            ## Engine export (done by the user with the Export button: Unity prefab, Godot 4 scene or sprite sheet)
            - The preview is the reference; engines match timing, directions, colors and sizes closely, motion roughly.
            - Godot 4 (GPUParticles2D + ParticleProcessMaterial): emission is spread over the lifetime (rate x max lifetime particles), so capping with maxParticles lowers the rate; drag, noise (turbulence), radialSpeed and arcs/rotated boxes are approximated; trails draw a ribbon instead of the particle texture and need the Forward+ or Mobile renderer.
            - Unity (prefab, one child ParticleSystem per emitter, sub-emitter targets as Sub Emitters): drag becomes Limit Velocity dampening, noise the Noise module (different noise function), rotated boxes and trail lengths are approximated.
            - Very high maxParticles, many emitters and long trails cost performance in games; the sprite-sheet export always matches the preview exactly (baked standing still, so ribbons, rateOverDistance and actor:sprite show nothing in the sheet).
            - Ribbons: Unity TrailRenderer (always leaves its path in the world), Godot Line2D with a small path-recording script. rateOverDistance: Unity Rate over Distance (forces world space); Godot has none and emits over time only. actor:sprite emitters are skipped.

            ## Preview motion and the Animation tab
            - previewMotion (or preview_vfx motion, which sets it): None | Swing | Dash | Circle | Walk moves the origin along a test path (sized for the 16x14 Chickxel Village chick: Walk goes 64 px in 2 s, Dash 48 px, Circle radius 16) so ribbons, rateOverDistance and afterimages show. Presets come with a suggested motion (list_vfx_presets). Without a motion such emitters look empty — check them with a motion.
            - The preview character is the Chickxel Village chick (feet = origin; it faces the way it travels and steps one walk frame per 2 px). In Swing it stands facing right with its hand at the origin, holding previewProp along the origin rotation; actor:sprite afterimages capture the chick (and the prop). A reference image from the user's drawing replaces the chick when the user turns it on.
            - The user can drag a VFX from the Animation tab's effects pane onto an object: as a sub-effect it is drawn at the object's pivot (+ an offset) behind or in front of it, following its motion and rotation; as a child VFX object it is a node in the hierarchy with its own keys. Movement effects made here (trails, dust, afterimages) are driven by the object's real motion there.

            ## Designing good pixel-art game VFX
            - Layer 3-5 emitters with clear jobs: a 1-3 frame bright flash (big soft/circle burst, lifetime 0.05-0.15, Additive), the main body (flames, energy, debris), fast sparks (spark/streak, alignToVelocity, drag) and lingering smoke or dust (smoke texture, Alpha, slow, noise, fades out).
            - Color ramps go white-hot → yellow → orange → red → dark smoke for fire; white → cyan → blue for ice/electric; white → light green → green for heal/poison. Put the ramp in colorOverLife and end with alpha 0.
            - Hits and impacts are short: lifetimes 0.1-0.5 s, one-shot (loop false), bursts at time 0, high speed with drag 4-10 so particles snap out and ease to a stop.
            - Additive for anything that glows; Alpha for smoke, dust, blood, leaves, solid debris.
            - Use sizeOverLife: sparks shrink to 0, smoke grows, flashes pop big then vanish. Keep startSize mostly 1-3 so pixels stay crisp.
            - Vary things with ranges (speed, lifetime, size, rotation) and 2-3 startColor keys so it does not look uniform.
            - Characters are about 16-32 px tall: a hit effect is ~16-48 px across, an explosion ~48-96 px. Check the size in the strip.
            - Keep maxParticles modest (sparks 10-40, smoke 10-30, ambient loops under 200 total) — games run many effects at once.
            - Custom textures: small (3-16 px), white/grey shapes with transparent edges; several frames for flicker or animated flames (frameMode OverLifetime or Fps).

            ## Movement effects
            - Sword trail: a Ribbon emitter (trailLifetime 0.1-0.25, trailWidth 4-10, shape offsetX = the blade tip distance from the grip — 13 for the default Sword prop; the blade points along the origin rotation, 0 = right), startColor white, colorOverLife white → light blue → transparent, Additive; add a few short sparks with rateOverDistance 0.1-0.3 at the same offset. Loop true so it is always ready; it shows only while swinging. Preview with motion Swing.
            - Afterimages: texture "actor:sprite", rateOverDistance 0.05-0.15 (one copy every 7-20 px) or a steady rate 15-30, speed 0, lifetime 0.2-0.4, worldSpace true, startColor a tint (cyan, purple, white), colorOverLife alpha 0.6 → 0, Alpha or Additive blend, order -1 so it stays behind. Preview with motion Dash.
            - Movement dust: shape Box (width ~ feet width, height 1-2, offsetY 0 at the feet pivot), rateOverDistance 0.1-0.4, direction 90 spread 60-90, low speed 5-20 with drag 3-6, smoke or soft texture, sizeOverLife growing, grey/brown Alpha fading out, worldSpace true; a few pebbles with gravity. Preview with motion Walk or Dash.
            - Magic projectile trail: a Ribbon plus sparkles with rateOverDistance 0.2-0.5, noise and Additive blend. Preview with motion Circle.
            """);
        return sb.ToString();
    }
}
