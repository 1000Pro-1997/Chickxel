using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Edit;

namespace Chickxel.Core.IO;

/// <summary>
/// 브러시 값 하나의 JSON(브러시 파일·상점 에셋·내 브러시 모음이 같이 씀):
/// <code>{ "name": "…", "shape": "circle", "size": 3, "spacing": 1, "texture": "none", "density": 100, "opacity": 100, "softness": 0,
///   "startTaper": 0, "endTaper": 0, "taperMinSize": 0, "taperOpacity": false, "pressureSize": 0, "pressureOpacity": 0, "speedSize": 0,
///   "positionJitter": 0, "sizeJitter": 0, "hueJitter": 0, "saturationJitter": 0, "brightnessJitter": 0, "colorSource": "primary", "colorPeriod": 32 }</code>
/// 없는 키는 기본값. 엄격하게 읽으면(상점 에셋) 모르는 키·범위 밖 값·틀린 이름을 문제로 남기고, 느슨하게 읽으면(내 브러시) 범위 안으로 맞춘다.
/// </summary>
public static class BrushFormat
{
    /// <summary>브러시 파일·에셋 파일 머리의 형식 표시.</summary>
    public const string FileFormat = "chickxel-brush";
    public const int FileVersion = 1;

    private sealed record IntField(string Key, int Min, int Max, Func<BrushPreset, int> Get, Func<BrushPreset, int, BrushPreset> Set);

    private static readonly IntField[] Ints =
    [
        new("size", 1, BrushFootprint.MaxSize, p => p.Size, (p, v) => p with { Size = v }),
        new("spacing", 1, BrushPreset.MaxSpacing, p => p.Spacing, (p, v) => p with { Spacing = v }),
        new("density", 1, 100, p => p.Density, (p, v) => p with { Density = v }),
        new("opacity", 1, 100, p => p.Opacity, (p, v) => p with { Opacity = v }),
        new("softness", 0, 100, p => p.Softness, (p, v) => p with { Softness = v }),
        new("startTaper", 0, BrushPreset.MaxTaper, p => p.StartTaper, (p, v) => p with { StartTaper = v }),
        new("endTaper", 0, BrushPreset.MaxTaper, p => p.EndTaper, (p, v) => p with { EndTaper = v }),
        new("taperMinSize", 0, 100, p => p.TaperMinSize, (p, v) => p with { TaperMinSize = v }),
        new("pressureSize", 0, 100, p => p.PressureSize, (p, v) => p with { PressureSize = v }),
        new("pressureOpacity", 0, 100, p => p.PressureOpacity, (p, v) => p with { PressureOpacity = v }),
        new("speedSize", -100, 100, p => p.SpeedSize, (p, v) => p with { SpeedSize = v }),
        new("positionJitter", 0, BrushPreset.MaxPositionJitter, p => p.PositionJitter, (p, v) => p with { PositionJitter = v }),
        new("sizeJitter", 0, 100, p => p.SizeJitter, (p, v) => p with { SizeJitter = v }),
        new("hueJitter", 0, BrushPreset.MaxHueJitter, p => p.HueJitter, (p, v) => p with { HueJitter = v }),
        new("saturationJitter", 0, 100, p => p.SaturationJitter, (p, v) => p with { SaturationJitter = v }),
        new("brightnessJitter", 0, 100, p => p.BrightnessJitter, (p, v) => p with { BrightnessJitter = v }),
        new("colorPeriod", BrushPreset.MinColorPeriod, BrushPreset.MaxColorPeriod, p => p.ColorPeriod, (p, v) => p with { ColorPeriod = v }),
    ];

    private static readonly HashSet<string> Keys = [.. Ints.Select(f => f.Key), "name", "shape", "texture", "taperOpacity", "colorSource", "tip", "tipAlpha"];

    /// <summary>브러시 값의 JSON(이름표는 넣지 않음).</summary>
    public static JsonObject Write(BrushPreset preset)
    {
        var p = preset.Normalized();
        var o = new JsonObject
        {
            ["name"] = p.Name,
            ["shape"] = EnumName(p.Shape),
            ["texture"] = EnumName(p.Texture),
            ["taperOpacity"] = p.TaperOpacity,
            ["colorSource"] = EnumName(p.ColorSource),
        };
        foreach (var f in Ints) o[f.Key] = f.Get(p);
        // 커스텀 모양은 있을 때만 쓴다(1.14.170 앱은 모르는 키를 받지 않음 — 그런 브러시는 1.14.171부터).
        if (p.Tip is { } tip)
        {
            o["tip"] = Convert.ToBase64String(tip.Png);
            o["tipAlpha"] = p.TipAlpha;
        }
        return o;
    }

    /// <summary>
    /// 브러시 값을 읽는다(이름표 <paramref name="id"/>). 엄격하면 문제를 <paramref name="context"/>에 남기고 문제가 있으면 null, 느슨하면 틀린 값을 기본값·범위 안으로 맞춘다.
    /// </summary>
    public static BrushPreset? Read(JsonObject o, string id, AssetReadContext context, string prefix = "")
    {
        int before = context.Issues.Count;
        bool strict = context.Strict;
        if (strict)
            foreach (var (key, _) in o)
                if (!Keys.Contains(key)) context.Bad(prefix + key);

        var name = AssetJson.String(o["name"]) ?? "";
        if (strict && !AssetManifest.IsValidName(name)) context.Bad(prefix + "name");
        var preset = new BrushPreset
        {
            Id = id,
            Name = name,
            Shape = ReadEnum(o["shape"], BrushShape.Circle, prefix + "shape", context),
            Texture = ReadEnum(o["texture"], BrushTexture.None, prefix + "texture", context),
            ColorSource = ReadEnum(o["colorSource"], BrushColorSource.Primary, prefix + "colorSource", context),
        };
        if (o["tip"] is { } tipNode)
        {
            if (ReadTip(tipNode) is { } tip) preset = preset with { Tip = tip };
            else if (strict) context.Bad(prefix + "tip");
        }
        if (o["tipAlpha"] is { } tipAlpha)
        {
            if (AssetJson.TryBool(tipAlpha, out bool value)) preset = preset with { TipAlpha = value };
            else if (strict) context.Bad(prefix + "tipAlpha");
        }
        if (o["taperOpacity"] is { } taperOpacity)
        {
            if (AssetJson.TryBool(taperOpacity, out bool value)) preset = preset with { TaperOpacity = value };
            else if (strict) context.Bad(prefix + "taperOpacity");
        }
        foreach (var f in Ints)
        {
            if (o[f.Key] is not { } node) continue;
            if (AssetJson.TryInt(node, out int value) && (!strict || value >= f.Min && value <= f.Max)) preset = f.Set(preset, value);
            else if (strict) context.Bad(prefix + f.Key);
        }
        return context.Issues.Count > before ? null : preset.Normalized();
    }

    /// <summary>base64 PNG 모양(<see cref="BrushTip.FromPng"/>). 아니면 null.</summary>
    internal static BrushTip? ReadTip(JsonNode node) => AssetJson.String(node) is { Length: > 0 } text ? ParseTip(text) : null;

    /// <summary>base64 PNG 글을 모양으로(<see cref="BrushTip.FromPng"/>). 아니면 null.</summary>
    public static BrushTip? ParseTip(string base64)
    {
        if (base64.Length > BrushTip.MaxPngBytes * 4 / 3 + 8) return null;
        try { return BrushTip.FromPng(Convert.FromBase64String(base64)); }
        catch (FormatException) { return null; }
    }

    private static T ReadEnum<T>(JsonNode? node, T fallback, string field, AssetReadContext context) where T : struct, Enum
    {
        if (node is null) return fallback;
        if (AssetJson.String(node) is { Length: > 0 } text && !char.IsAsciiDigit(text[0]) && text[0] != '-'
            && Enum.TryParse(text, ignoreCase: true, out T named) && Enum.IsDefined(named)) return named;
        if (AssetJson.TryInt(node, out int number) && Enum.IsDefined(typeof(T), number)) return (T)(object)number;
        if (context.Strict) context.Bad(field);
        return fallback;
    }

    private static string EnumName<T>(T value) where T : struct, Enum
    {
        var s = value.ToString();
        return char.ToLowerInvariant(s[0]) + s[1..];
    }

    // ───────────── 브러시 파일(내보내기·가져오기·상점 에셋) ─────────────

    /// <summary>브러시 하나를 담는 파일 글: <c>{ "format": "chickxel-brush", "version": 1, "brush": { … } }</c>.</summary>
    public static string SerializeFile(BrushPreset preset)
        => new JsonObject { ["format"] = FileFormat, ["version"] = FileVersion, ["brush"] = Write(preset) }.ToJsonString(Indented);

    /// <summary>파일 내용(UTF-8)을 엄격하게 읽는다(이름표 = <see cref="AssetReadContext.AssetId"/>). 문제가 있으면 <paramref name="context"/>에 남기고 null.</summary>
    public static BrushPreset? ReadFile(ReadOnlySpan<byte> utf8, AssetReadContext context, string id)
    {
        if (utf8.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) utf8 = utf8[3..];
        JsonNode? node;
        try { node = JsonNode.Parse(utf8, documentOptions: new JsonDocumentOptions { MaxDepth = context.Limits.MaxJsonDepth }); }
        catch (JsonException)
        {
            context.Add(AssetIssueCode.InvalidJson);
            return null;
        }
        if (node is not JsonObject o)
        {
            context.Add(AssetIssueCode.InvalidJson);
            return null;
        }
        if (AssetJson.String(o["format"]) != FileFormat)
        {
            context.Bad("format");
            return null;
        }
        if (!AssetJson.TryInt(o["version"], out int version) || version < 1)
        {
            context.Bad("version");
            return null;
        }
        if (version > FileVersion)
        {
            context.Add(AssetIssueCode.FutureSchema, version.ToString(CultureInfo.InvariantCulture));
            return null;
        }
        if (context.Strict)
            foreach (var (key, _) in o)
                if (key is not ("format" or "version" or "brush")) context.Bad(key);
        if (o["brush"] is not JsonObject brush)
        {
            context.Bad("brush");
            return null;
        }
        int before = context.Issues.Count;
        var preset = Read(brush, id, context, "brush.");
        return context.Issues.Count > before ? null : preset;
    }

    /// <summary>
    /// 사용자가 고른 브러시 파일을 새 브러시로 읽는다(새 이름표, 범위 밖 값은 맞춤 — 이름이 비면 <paramref name="fallbackName"/>). 브러시 파일이 아니면 null.
    /// </summary>
    public static BrushPreset? ParseFile(string text, string fallbackName)
    {
        var context = new AssetReadContext("brush", strict: false);
        var preset = ReadFile(Encoding.UTF8.GetBytes(text), context, Guid.NewGuid().ToString("N"));
        if (preset is null) return null;
        return preset.Name.Length == 0 ? preset with { Name = fallbackName } : preset;
    }

    internal static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
}

/// <summary>브러시 에셋(<c>brush</c>): 영구 ID와 브러시 값(이름표 = 에셋 ID).</summary>
public sealed record BrushAsset(string Id, BrushPreset Preset) : IAssetData
{
    public string Name => Preset.Name;

    /// <summary>브러시의 지금 값을 에셋으로(이름표는 <paramref name="id"/>).</summary>
    public static BrushAsset From(BrushPreset preset, string id = "") => new(id, preset.Normalized() with { Id = id });
}

/// <summary>브러시 에셋 파일(<c>assets/brushes/*.json</c>) = 브러시 파일(<see cref="BrushFormat.SerializeFile"/>)과 같은 내용. ID는 manifest가 붙인다.</summary>
public static class BrushAssetFormat
{
    public static ReadOnlyMemory<byte> Write(BrushPreset preset) => Encoding.UTF8.GetBytes(BrushFormat.SerializeFile(preset));

    public static BrushAsset? Read(ReadOnlyMemory<byte> data, AssetReadContext context)
        => BrushFormat.ReadFile(data.Span, context, context.AssetId) is { } preset ? new BrushAsset(context.AssetId, preset) : null;

    /// <summary>에셋으로 저장·게시할 수 있는 브러시인지(이름 1~100자). 틀리면 <see cref="InvalidDataException"/>.</summary>
    public static void Validate(BrushPreset preset)
    {
        var context = new AssetReadContext(preset.Name, strict: true);
        if (Read(Write(preset), context) is null)
            throw new InvalidDataException(string.Join(Environment.NewLine, context.Issues.Select(issue => issue.Message)));
    }
}

/// <summary>
/// 내 브러시 모음(<c>&lt;설정 폴더&gt;/Brushes/brushes.json</c>): <c>{ "version": 1, "brushes": [ { "id": "…", …브러시 값… }, … ] }</c>.
/// 파일이 없으면 기본 브러시로 시작하고, 읽을 수 없으면 그 파일을 <c>.bad</c>로 옮겨 두고 기본 브러시로 시작한다(덮어써 잃지 않게).
/// </summary>
public sealed class BrushLibrary
{
    public const string FileName = "brushes.json";
    /// <summary>브러시 하나를 담는 파일(내보내기·가져오기)의 확장자.</summary>
    public const string FileExtension = ".chickxel-brush";
    public const int Version = 1;

    public List<BrushPreset> Presets { get; } = [];

    public BrushPreset? Find(string? id) => id is null ? null : Presets.Find(p => p.Id == id);

    /// <summary>이름이 겹치지 않는 이름(겹치면 " (2)" …). <paramref name="exceptId"/>의 이름은 셈하지 않는다.</summary>
    public string UniqueName(string name, string? exceptId = null)
    {
        var taken = Presets.Where(p => p.Id != exceptId).Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!taken.Contains(name)) return name;
        int n = 2;
        while (taken.Contains($"{name} ({n})")) n++;
        return $"{name} ({n})";
    }

    /// <summary><paramref name="preset"/>(같은 이름표)을 갈아 끼운다. 없으면 false.</summary>
    public bool Replace(BrushPreset preset)
    {
        int i = Presets.FindIndex(p => p.Id == preset.Id);
        if (i < 0) return false;
        Presets[i] = preset.Normalized();
        return true;
    }

    public string Serialize()
    {
        var list = new JsonArray();
        foreach (var p in Presets)
        {
            var o = BrushFormat.Write(p);
            o.Insert(0, "id", p.Id);
            list.Add(o);
        }
        return new JsonObject { ["version"] = Version, ["brushes"] = list }.ToJsonString(BrushFormat.Indented);
    }

    /// <summary>JSON을 읽는다(값은 범위 안으로 맞춤, 이름표가 없거나 겹치는 브러시는 뺌). 모음 파일이 아니면 null.</summary>
    public static BrushLibrary? Parse(string json)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject o || o["brushes"] is not JsonArray list) return null;
            var library = new BrushLibrary();
            var context = new AssetReadContext(FileName, strict: false);
            foreach (var item in list)
            {
                if (item is not JsonObject b || AssetJson.String(b["id"]) is not { Length: > 0 } id || library.Find(id) is not null) continue;
                b.Remove("id");
                if (BrushFormat.Read(b, id, context) is { } preset) library.Presets.Add(preset);
            }
            return library;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>파일에서 읽는다(없으면 <paramref name="defaults"/>, 깨졌으면 <c>.bad</c>로 옮기고 <paramref name="defaults"/>).</summary>
    public static BrushLibrary Load(string path, IEnumerable<BrushPreset> defaults)
    {
        BrushLibrary Fresh()
        {
            var library = new BrushLibrary();
            library.Presets.AddRange(defaults.Select(p => p.Normalized()));
            return library;
        }
        if (!File.Exists(path)) return Fresh();
        string json;
        try { json = File.ReadAllText(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return Fresh(); }
        if (Parse(json) is { } loaded) return loaded;
        try { File.Move(path, path + ".bad", overwrite: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return Fresh();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        AtomicFile.WriteText(path, Serialize());
    }
}
