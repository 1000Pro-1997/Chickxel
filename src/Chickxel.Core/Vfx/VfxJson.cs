using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>
/// VFX JSON(에셋 파일 · AI 도구 · 실행 취소 스냅숏이 같은 형식).
/// 범위는 숫자 하나 또는 [최소, 최대], 곡선은 [[t, v], …], 그라데이션은 [[t, "#RRGGBBAA"], …], 그림은 PNG base64.
/// 읽기는 너그럽다: 모르는 키·틀린 값은 경고로 남기고 건너뛰며, 숫자는 허용 범위로 자른다(<see cref="Normalize"/>).
/// </summary>
public static class VfxJson
{
    public const int SchemaVersion = 1;
    /// <summary>그림 한 장의 최대 가로·세로(px).</summary>
    public const int MaxTextureSize = 1024;
    /// <summary>거리 방출 최대(1px마다 방출 수).</summary>
    public const double MaxRateOverDistance = 10;

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static string Serialize(VfxEffect effect, bool indented = true, bool includeTextures = true)
        => Write(effect, includeTextures).ToJsonString(indented ? Indented : null);

    public static JsonObject Write(VfxEffect effect, bool includeTextures = true)
    {
        var emitters = new JsonArray();
        foreach (var e in effect.Emitters) emitters.Add(WriteEmitter(e));
        var o = new JsonObject
        {
            ["schemaVersion"] = SchemaVersion,
            ["name"] = effect.Name,
            ["duration"] = effect.Duration,
            ["loop"] = effect.Loop,
            ["pixelsPerUnit"] = effect.PixelsPerUnit,
            ["previewMotion"] = effect.PreviewMotion.ToString(),
            ["previewSpeed"] = effect.PreviewSpeed,
            ["previewProp"] = effect.PreviewProp.ToString(),
            ["emitters"] = emitters,
        };
        if (includeTextures)
        {
            var textures = new JsonArray();
            foreach (var t in effect.Textures) textures.Add(WriteTexture(t));
            o["textures"] = textures;
        }
        else o["textures"] = new JsonArray(effect.Textures.Select(t => (JsonNode)WritePivot(t, new JsonObject
        {
            ["id"] = t.Id, ["name"] = t.Name, ["frameWidth"] = t.FrameWidth, ["frameHeight"] = t.FrameHeight, ["frameCount"] = t.FrameCount,
        })).ToArray());
        return o;
    }

    private static JsonObject WriteEmitter(VfxEmitter e)
    {
        var bursts = new JsonArray();
        foreach (var b in e.Bursts) bursts.Add(new JsonObject { ["time"] = b.Time, ["count"] = b.Count });
        return new JsonObject
        {
            ["name"] = e.Name,
            ["enabled"] = e.Enabled,
            ["kind"] = e.Kind.ToString(),
            ["delay"] = e.Delay,
            ["rate"] = e.Rate,
            ["rateOverDistance"] = e.RateOverDistance,
            ["bursts"] = bursts,
            ["maxParticles"] = e.MaxParticles,
            ["lifetime"] = Range(e.Lifetime),
            ["worldSpace"] = e.WorldSpace,
            ["shape"] = new JsonObject
            {
                ["kind"] = e.Shape.Kind.ToString(),
                ["radius"] = e.Shape.Radius,
                ["thickness"] = e.Shape.Thickness,
                ["arc"] = e.Shape.Arc,
                ["width"] = e.Shape.Width,
                ["height"] = e.Shape.Height,
                ["offsetX"] = e.Shape.OffsetX,
                ["offsetY"] = e.Shape.OffsetY,
                ["angle"] = e.Shape.Angle,
            },
            ["direction"] = e.Direction,
            ["spread"] = e.Spread,
            ["speed"] = Range(e.Speed),
            ["radialSpeed"] = Range(e.RadialSpeed),
            ["gravityX"] = e.GravityX,
            ["gravityY"] = e.GravityY,
            ["radialAccel"] = Range(e.RadialAccel),
            ["tangentialAccel"] = Range(e.TangentialAccel),
            ["drag"] = e.Drag,
            ["noiseStrength"] = e.NoiseStrength,
            ["noiseFrequency"] = e.NoiseFrequency,
            ["startRotation"] = Range(e.StartRotation),
            ["angularVelocity"] = Range(e.AngularVelocity),
            ["alignToVelocity"] = e.AlignToVelocity,
            ["startSize"] = Range(e.StartSize),
            ["sizeOverLife"] = Curve(e.SizeOverLife),
            ["startColor"] = Gradient(e.StartColor),
            ["colorOverLife"] = Gradient(e.ColorOverLife),
            ["texture"] = e.Texture,
            ["frameMode"] = e.FrameMode.ToString(),
            ["frameRate"] = e.FrameRate,
            ["blend"] = e.Blend.ToString(),
            ["order"] = e.Order,
            ["trail"] = e.Trail,
            ["trailLifetime"] = e.TrailLifetime,
            ["trailWidth"] = e.TrailWidth,
            ["subEmitter"] = e.SubEmitter,
            ["subTrigger"] = e.SubTrigger.ToString(),
            ["subCount"] = e.SubCount,
        };
    }

    private static JsonObject WriteTexture(VfxTexture t)
    {
        using var ms = new MemoryStream();
        PngIO.Save(t.Sheet, ms);
        var o = new JsonObject
        {
            ["id"] = t.Id,
            ["name"] = t.Name,
            ["frameWidth"] = t.FrameWidth,
            ["frameHeight"] = t.FrameHeight,
            ["columns"] = t.Columns,
            ["rows"] = t.Rows,
            ["frameCount"] = t.FrameCount,
        };
        WritePivot(t, o);
        o["png"] = Convert.ToBase64String(ms.ToArray());
        return o;
    }

    /// <summary>중심점 키(한가운데 = NaN이면 쓰지 않음).</summary>
    private static JsonObject WritePivot(VfxTexture t, JsonObject o)
    {
        if (double.IsFinite(t.PivotX)) o["pivotX"] = t.PivotX;
        if (double.IsFinite(t.PivotY)) o["pivotY"] = t.PivotY;
        return o;
    }

    private static JsonNode Range(VfxRange r) => r.IsConstant ? JsonValue.Create(r.Min) : new JsonArray(r.Min, r.Max);

    private static JsonArray Curve(VfxCurve c) => new(c.Keys.Select(k => (JsonNode)new JsonArray(k.T, k.V)).ToArray());

    private static JsonArray Gradient(VfxGradient g) => new(g.Keys.Select(k => (JsonNode)new JsonArray(k.T, Hex(k.Color))).ToArray());

    private static string Hex(Color32 c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}{c.A:X2}";

    // ── 읽기

    /// <summary>JSON 글을 읽는다. 형식이 아예 틀리면 null과 그 까닭, 아니면 효과와 경고들(값을 고친 것·건너뛴 것).</summary>
    public static VfxEffect? Parse(string json, List<string> warnings, VfxEffect? texturesFrom = null)
    {
        JsonNode? node;
        try { node = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 32 }); }
        catch (JsonException ex)
        {
            warnings.Add("JSON: " + ex.Message);
            return null;
        }
        if (node is not JsonObject o)
        {
            warnings.Add("JSON: the root must be an object");
            return null;
        }
        return Read(o, warnings, texturesFrom);
    }

    /// <summary>
    /// JSON 객체를 읽는다. <paramref name="texturesFrom"/>을 주면 <c>png</c>가 없는 그림(같은 id)은 그 효과의 그림을 그대로 쓴다
    /// (AI가 그림 데이터 없이 고친 JSON을 돌려줄 때).
    /// </summary>
    public static VfxEffect Read(JsonObject o, List<string> warnings, VfxEffect? texturesFrom = null)
    {
        var fx = new VfxEffect
        {
            Name = Str(o, "name", "VFX"),
            Duration = Num(o, "duration", 1),
            Loop = Bool(o, "loop", true),
            PixelsPerUnit = (int)Num(o, "pixelsPerUnit", 16),
            PreviewMotion = Enum(o, "previewMotion", VfxMotion.None, warnings),
            PreviewSpeed = Num(o, "previewSpeed", 1),
            PreviewProp = Enum(o, "previewProp", VfxPreviewProps.Default, warnings),
        };
        if (o["textures"] is JsonArray textures)
            foreach (var t in textures)
            {
                if (t is not JsonObject to) continue;
                string id = Str(to, "id", "");
                if (to["png"] is null && texturesFrom?.Textures.FirstOrDefault(x => x.Id == id) is { } kept)
                {
                    var copy = kept.Clone();
                    copy.PivotX = Num(to, "pivotX", copy.PivotX);
                    copy.PivotY = Num(to, "pivotY", copy.PivotY);
                    fx.Textures.Add(copy);
                    continue;
                }
                if (ReadTexture(to, warnings) is { } tex) fx.Textures.Add(tex);
            }
        if (o["emitters"] is JsonArray emitters)
            foreach (var e in emitters)
                if (e is JsonObject eo) fx.Emitters.Add(ReadEmitter(eo, warnings));
        Normalize(fx, warnings);
        return fx;
    }

    private static VfxTexture? ReadTexture(JsonObject o, List<string> warnings)
    {
        string id = Str(o, "id", "");
        try
        {
            var png = Convert.FromBase64String(Str(o, "png", ""));
            var sheet = PngIO.Load(new MemoryStream(png));
            var t = new VfxTexture
            {
                Id = id,
                Name = Str(o, "name", id),
                FrameWidth = (int)Num(o, "frameWidth", sheet.Width),
                FrameHeight = (int)Num(o, "frameHeight", sheet.Height),
                Columns = (int)Num(o, "columns", 1),
                Rows = (int)Num(o, "rows", 1),
                FrameCount = (int)Num(o, "frameCount", 1),
                Sheet = sheet,
                PivotX = Num(o, "pivotX", double.NaN),
                PivotY = Num(o, "pivotY", double.NaN),
            };
            if (t.FrameWidth < 1 || t.FrameHeight < 1 || t.FrameWidth > MaxTextureSize || t.FrameHeight > MaxTextureSize
                || t.Columns < 1 || t.Rows < 1 || t.Columns * t.FrameWidth > sheet.Width || t.Rows * t.FrameHeight > sheet.Height
                || t.FrameCount < 1 || t.FrameCount > t.Columns * t.Rows)
            {
                warnings.Add($"texture '{id}': frame layout does not fit the sheet; skipped");
                return null;
            }
            return t;
        }
        catch (Exception ex) when (ex is FormatException or InvalidDataException or ArgumentException or IOException)
        {
            warnings.Add($"texture '{id}': {ex.Message}; skipped");
            return null;
        }
    }

    private static readonly HashSet<string> EmitterKeys =
    [
        "name", "enabled", "delay", "rate", "bursts", "maxParticles", "lifetime", "worldSpace", "shape", "direction", "spread", "speed", "radialSpeed",
        "gravityX", "gravityY", "radialAccel", "tangentialAccel", "drag", "noiseStrength", "noiseFrequency", "startRotation", "angularVelocity",
        "alignToVelocity", "startSize", "sizeOverLife", "startColor", "colorOverLife", "texture", "frameMode", "frameRate", "blend", "order",
        "trail", "trailLifetime", "trailWidth", "subEmitter", "subTrigger", "subCount", "kind", "rateOverDistance",
    ];

    private static VfxEmitter ReadEmitter(JsonObject o, List<string> warnings)
    {
        var d = new VfxEmitter();
        foreach (var key in o.Select(p => p.Key))
            if (!EmitterKeys.Contains(key)) warnings.Add($"emitter '{Str(o, "name", "")}': unknown key '{key}' ignored");
        var e = new VfxEmitter
        {
            Name = Str(o, "name", d.Name),
            Enabled = Bool(o, "enabled", true),
            Kind = Enum(o, "kind", d.Kind, warnings),
            Delay = Num(o, "delay", 0),
            Rate = Num(o, "rate", d.Rate),
            RateOverDistance = Num(o, "rateOverDistance", 0),
            MaxParticles = (int)Num(o, "maxParticles", d.MaxParticles),
            Lifetime = Rng(o, "lifetime", d.Lifetime, warnings),
            WorldSpace = Bool(o, "worldSpace", d.WorldSpace),
            Direction = Num(o, "direction", d.Direction),
            Spread = Num(o, "spread", d.Spread),
            Speed = Rng(o, "speed", d.Speed, warnings),
            RadialSpeed = Rng(o, "radialSpeed", d.RadialSpeed, warnings),
            GravityX = Num(o, "gravityX", 0),
            GravityY = Num(o, "gravityY", 0),
            RadialAccel = Rng(o, "radialAccel", d.RadialAccel, warnings),
            TangentialAccel = Rng(o, "tangentialAccel", d.TangentialAccel, warnings),
            Drag = Num(o, "drag", 0),
            NoiseStrength = Num(o, "noiseStrength", 0),
            NoiseFrequency = Num(o, "noiseFrequency", d.NoiseFrequency),
            StartRotation = Rng(o, "startRotation", d.StartRotation, warnings),
            AngularVelocity = Rng(o, "angularVelocity", d.AngularVelocity, warnings),
            AlignToVelocity = Bool(o, "alignToVelocity", false),
            StartSize = Rng(o, "startSize", d.StartSize, warnings),
            SizeOverLife = Crv(o, "sizeOverLife", d.SizeOverLife, warnings),
            StartColor = Grad(o, "startColor", d.StartColor, warnings),
            ColorOverLife = Grad(o, "colorOverLife", d.ColorOverLife, warnings),
            Texture = Str(o, "texture", d.Texture),
            FrameMode = Enum(o, "frameMode", d.FrameMode, warnings),
            FrameRate = Num(o, "frameRate", d.FrameRate),
            Blend = Enum(o, "blend", d.Blend, warnings),
            Order = (int)Num(o, "order", 0),
            Trail = Bool(o, "trail", false),
            TrailLifetime = Num(o, "trailLifetime", d.TrailLifetime),
            TrailWidth = Num(o, "trailWidth", d.TrailWidth),
            SubEmitter = Str(o, "subEmitter", ""),
            SubTrigger = Enum(o, "subTrigger", d.SubTrigger, warnings),
            SubCount = (int)Num(o, "subCount", d.SubCount),
        };
        if (o["bursts"] is JsonArray bursts)
            foreach (var b in bursts)
                if (b is JsonObject bo) e.Bursts.Add(new VfxBurst(Num(bo, "time", 0), (int)Num(bo, "count", 1)));
        if (o["shape"] is JsonObject s)
            e.Shape = new VfxShape
            {
                Kind = Enum(s, "kind", VfxShapeKind.Point, warnings),
                Radius = Num(s, "radius", 8),
                Thickness = Num(s, "thickness", 0),
                Arc = Num(s, "arc", 360),
                Width = Num(s, "width", 16),
                Height = Num(s, "height", 16),
                OffsetX = Num(s, "offsetX", 0),
                OffsetY = Num(s, "offsetY", 0),
                Angle = Num(s, "angle", 0),
            };
        return e;
    }

    /// <summary>값을 허용 범위로 맞춘다(고친 것은 경고로). 이름이 겹치는 방출기는 뒤에 번호를 붙이고, 없는 그림·하위 방출 대상은 비운다.</summary>
    public static void Normalize(VfxEffect fx, List<string> warnings)
    {
        fx.Name = Trim(fx.Name, 64, "VFX");
        fx.Duration = Clamp(fx.Duration, 0.05, 60, "duration", warnings);
        fx.PixelsPerUnit = (int)Clamp(fx.PixelsPerUnit, 1, 1024, "pixelsPerUnit", warnings);
        fx.PreviewSpeed = Clamp(fx.PreviewSpeed, VfxMotionPath.MinSpeed, VfxMotionPath.MaxSpeed, "previewSpeed", warnings);
        if (!System.Enum.IsDefined(fx.PreviewMotion)) fx.PreviewMotion = VfxMotion.None;
        if (!System.Enum.IsDefined(fx.PreviewProp)) fx.PreviewProp = VfxPreviewProps.Default;
        if (fx.Emitters.Count > VfxEffect.MaxEmitters)
        {
            warnings.Add($"only the first {VfxEffect.MaxEmitters} emitters are kept");
            fx.Emitters.RemoveRange(VfxEffect.MaxEmitters, fx.Emitters.Count - VfxEffect.MaxEmitters);
        }
        if (fx.Textures.Count > VfxEffect.MaxTextures)
        {
            warnings.Add($"only the first {VfxEffect.MaxTextures} textures are kept");
            fx.Textures.RemoveRange(VfxEffect.MaxTextures, fx.Textures.Count - VfxEffect.MaxTextures);
        }
        var textureIds = new HashSet<string>();
        foreach (var t in fx.Textures.ToList())
        {
            if (string.IsNullOrWhiteSpace(t.Id) || t.Id.StartsWith(VfxBuiltinTextures.Prefix, StringComparison.Ordinal) || t.Id == VfxBuiltinTextures.Actor || !textureIds.Add(t.Id))
            {
                warnings.Add($"texture id '{t.Id}' is empty, reserved or repeated; skipped");
                fx.Textures.Remove(t);
                continue;
            }
            // 중심점: 없으면(NaN) 한가운데, 있으면 프레임 안으로
            if (!double.IsNaN(t.PivotX)) t.PivotX = Clamp(t.PivotX, 0, t.FrameWidth, $"texture '{t.Id}' pivotX", warnings);
            if (!double.IsNaN(t.PivotY)) t.PivotY = Clamp(t.PivotY, 0, t.FrameHeight, $"texture '{t.Id}' pivotY", warnings);
        }
        var names = new HashSet<string>();
        foreach (var e in fx.Emitters)
        {
            string baseName = Trim(e.Name, 40, "Emitter"), name = baseName;
            for (int n = 2; !names.Add(name); n++) name = $"{baseName} {n}";
            e.Name = name;
        }
        foreach (var e in fx.Emitters)
        {
            string w = $"emitter '{e.Name}'";
            e.Delay = Clamp(e.Delay, 0, 60, w + " delay", warnings);
            e.Rate = Clamp(e.Rate, 0, 1000, w + " rate", warnings);
            e.RateOverDistance = Clamp(e.RateOverDistance, 0, MaxRateOverDistance, w + " rateOverDistance", warnings);
            e.MaxParticles = (int)Clamp(e.MaxParticles, 1, VfxEmitter.MaxParticlesLimit, w + " maxParticles", warnings);
            e.Lifetime = e.Lifetime.Clamp(0.01, 60);
            e.Bursts = e.Bursts.Select(b => new VfxBurst(Math.Clamp(Fin(b.Time), 0, 60), Math.Clamp(b.Count, 1, VfxEmitter.MaxParticlesLimit)))
                .OrderBy(b => b.Time).Take(16).ToList();
            var s = e.Shape;
            s.Radius = Clamp(s.Radius, 0, 4096, w + " shape.radius", warnings);
            s.Thickness = Clamp(s.Thickness, 0, 1, w + " shape.thickness", warnings);
            s.Arc = Clamp(s.Arc, 1, 360, w + " shape.arc", warnings);
            s.Width = Clamp(s.Width, 0, 4096, w + " shape.width", warnings);
            s.Height = Clamp(s.Height, 0, 4096, w + " shape.height", warnings);
            s.OffsetX = Clamp(s.OffsetX, -4096, 4096, w + " shape.offsetX", warnings);
            s.OffsetY = Clamp(s.OffsetY, -4096, 4096, w + " shape.offsetY", warnings);
            s.Angle = Clamp(s.Angle, -360, 360, w + " shape.angle", warnings);
            e.Direction = Clamp(e.Direction, -360, 360, w + " direction", warnings);
            e.Spread = Clamp(e.Spread, 0, 180, w + " spread", warnings);
            e.Speed = e.Speed.Clamp(-10000, 10000);
            e.RadialSpeed = e.RadialSpeed.Clamp(-10000, 10000);
            e.GravityX = Clamp(e.GravityX, -10000, 10000, w + " gravityX", warnings);
            e.GravityY = Clamp(e.GravityY, -10000, 10000, w + " gravityY", warnings);
            e.RadialAccel = e.RadialAccel.Clamp(-10000, 10000);
            e.TangentialAccel = e.TangentialAccel.Clamp(-10000, 10000);
            e.Drag = Clamp(e.Drag, 0, 50, w + " drag", warnings);
            e.NoiseStrength = Clamp(e.NoiseStrength, 0, 2000, w + " noiseStrength", warnings);
            e.NoiseFrequency = Clamp(e.NoiseFrequency, 0.01, 20, w + " noiseFrequency", warnings);
            e.StartRotation = e.StartRotation.Clamp(-360, 360);
            e.AngularVelocity = e.AngularVelocity.Clamp(-3600, 3600);
            e.StartSize = e.StartSize.Clamp(0, 64);
            e.SizeOverLife = NormalizeCurve(e.SizeOverLife, 0, 16);
            e.StartColor = NormalizeGradient(e.StartColor);
            e.ColorOverLife = NormalizeGradient(e.ColorOverLife);
            if (e.Texture != VfxBuiltinTextures.Actor
                && (!e.Texture.StartsWith(VfxBuiltinTextures.Prefix, StringComparison.Ordinal) ? !textureIds.Contains(e.Texture) : VfxBuiltinTextures.Get(e.Texture) is null))
            {
                warnings.Add($"{w}: texture '{e.Texture}' not found; using builtin:dot");
                e.Texture = VfxBuiltinTextures.Dot;
            }
            e.FrameRate = Clamp(e.FrameRate, 0.1, 120, w + " frameRate", warnings);
            e.Order = (int)Clamp(e.Order, -100, 100, w + " order", warnings);
            e.TrailLifetime = Clamp(e.TrailLifetime, 0.01, 5, w + " trailLifetime", warnings);
            e.TrailWidth = Clamp(e.TrailWidth, 0.5, 256, w + " trailWidth", warnings);
            e.SubCount = (int)Clamp(e.SubCount, 1, 500, w + " subCount", warnings);
        }
        foreach (var e in fx.Emitters)
            if (e.SubEmitter.Length > 0 && (e.SubEmitter == e.Name || fx.FindEmitter(e.SubEmitter) is not { } target || target.SubEmitter.Length > 0))
            {
                warnings.Add($"emitter '{e.Name}': subEmitter '{e.SubEmitter}' must name another emitter that has no sub-emitter of its own; cleared");
                e.SubEmitter = "";
            }
    }

    private static VfxCurve NormalizeCurve(VfxCurve c, double low, double high)
    {
        var keys = c.Keys.Select(k => new VfxKey(Math.Clamp(Fin(k.T), 0, 1), Math.Clamp(Fin(k.V), low, high))).OrderBy(k => k.T).ToList();
        if (keys.Count == 0) keys = [new(0, 1), new(1, 1)];
        if (keys.Count == 1) keys = [keys[0] with { T = 0 }, keys[0] with { T = 1 }];
        if (keys.Count > VfxCurve.MaxKeys) keys = [.. keys.Take(VfxCurve.MaxKeys - 1), keys[^1]];
        return new VfxCurve { Keys = keys };
    }

    private static VfxGradient NormalizeGradient(VfxGradient g)
    {
        var keys = g.Keys.Select(k => k with { T = Math.Clamp(Fin(k.T), 0, 1) }).OrderBy(k => k.T).ToList();
        if (keys.Count == 0) keys = [new(0, Color32.White), new(1, Color32.White)];
        if (keys.Count == 1) keys = [keys[0] with { T = 0 }, keys[0] with { T = 1 }];
        if (keys.Count > VfxGradient.MaxKeys) keys = [.. keys.Take(VfxGradient.MaxKeys - 1), keys[^1]];
        return new VfxGradient { Keys = keys };
    }

    private static double Fin(double v) => double.IsFinite(v) ? v : 0;

    private static double Clamp(double v, double low, double high, string what, List<string> warnings)
    {
        double c = Math.Clamp(Fin(v), low, high);
        if (c != v) warnings.Add(string.Create(CultureInfo.InvariantCulture, $"{what} {v} → {c} (allowed {low}..{high})"));
        return c;
    }

    private static string Trim(string? s, int max, string fallback)
    {
        s = s?.Trim();
        if (string.IsNullOrEmpty(s)) return fallback;
        return s.Length > max ? s[..max] : s;
    }

    private static string Str(JsonObject o, string key, string fallback)
        => o[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : fallback;

    private static bool Bool(JsonObject o, string key, bool fallback)
        => o[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : fallback;

    private static double Num(JsonObject o, string key, double fallback) => Number(o[key]) ?? fallback;

    private static double? Number(JsonNode? n)
    {
        if (n is not JsonValue v) return null;
        if (v.TryGetValue<double>(out var d)) return d;
        if (v.TryGetValue<int>(out var i)) return i;
        if (v.TryGetValue<long>(out var l)) return l;
        return null;
    }

    private static VfxRange Rng(JsonObject o, string key, VfxRange fallback, List<string> warnings)
    {
        var n = o[key];
        if (n is null) return fallback;
        if (Number(n) is { } one) return new VfxRange(one);
        if (n is JsonArray { Count: 2 } a && Number(a[0]) is { } min && Number(a[1]) is { } max) return new VfxRange(min, max);
        warnings.Add($"'{key}' must be a number or [min, max]; default used");
        return fallback;
    }

    private static VfxCurve Crv(JsonObject o, string key, VfxCurve fallback, List<string> warnings)
    {
        var n = o[key];
        if (n is null) return fallback.Clone();
        if (Number(n) is { } one) return VfxCurve.Constant(one);
        if (n is JsonArray a)
        {
            var keys = new List<VfxKey>();
            foreach (var k in a)
                if (k is JsonArray { Count: 2 } p && Number(p[0]) is { } t && Number(p[1]) is { } v) keys.Add(new VfxKey(t, v));
            if (keys.Count > 0) return new VfxCurve { Keys = keys };
        }
        warnings.Add($"'{key}' must be a number or [[t, value], …]; default used");
        return fallback.Clone();
    }

    private static VfxGradient Grad(JsonObject o, string key, VfxGradient fallback, List<string> warnings)
    {
        var n = o[key];
        if (n is null) return fallback.Clone();
        if (n is JsonValue v && v.TryGetValue<string>(out var single) && Color32.TryParseHex(single, out var c)) return VfxGradient.Solid(c);
        if (n is JsonArray a)
        {
            var keys = new List<VfxColorKey>();
            foreach (var k in a)
                if (k is JsonArray { Count: 2 } p && Number(p[0]) is { } t && p[1] is JsonValue cv && cv.TryGetValue<string>(out var hex) && Color32.TryParseHex(hex, out var color))
                    keys.Add(new VfxColorKey(t, color));
            if (keys.Count > 0) return new VfxGradient { Keys = keys };
        }
        warnings.Add($"'{key}' must be a color \"#RRGGBB(AA)\" or [[t, \"#RRGGBBAA\"], …]; default used");
        return fallback.Clone();
    }

    private static T Enum<T>(JsonObject o, string key, T fallback, List<string> warnings) where T : struct, System.Enum
    {
        if (o[key] is not JsonValue v || !v.TryGetValue<string>(out var s)) return fallback;
        if (System.Enum.TryParse<T>(s, true, out var r) && System.Enum.IsDefined(r)) return r;
        warnings.Add($"'{key}': unknown value '{s}' (use {string.Join(", ", System.Enum.GetNames<T>())}); default used");
        return fallback;
    }
}
