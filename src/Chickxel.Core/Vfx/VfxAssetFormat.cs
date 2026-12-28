using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.Model;

namespace Chickxel.Core.Vfx;

/// <summary>VFX 에셋: 영구 ID와 효과(이름은 효과 이름).</summary>
public sealed record VfxAsset(string Id, VfxEffect Effect) : IAssetData
{
    public string Name => Effect.Name;
}

/// <summary>
/// VFX 에셋 JSON — 패키지의 <c>assets/vfx/*.json</c>과 개인 에셋이 같이 쓴다. 본문은 <see cref="VfxJson"/>(그림은 PNG base64로 안에 든다)에 <c>id</c>를 더한 것.
/// 엄격 모드(설치할 패키지)는 모르는 키, 고쳐야 했던 값(<see cref="VfxJson.Normalize"/> 경고)을 문제로 남긴다. 느슨한 모드는 고친 값으로 읽는다.
/// </summary>
public static class VfxAssetFormat
{
    private static readonly HashSet<string> Keys = ["schemaVersion", "id", "name", "duration", "loop", "pixelsPerUnit", "previewMotion", "previewSpeed", "previewProp", "emitters", "textures"];
    private static readonly HashSet<string> TextureKeys = ["id", "name", "frameWidth", "frameHeight", "columns", "rows", "frameCount", "pivotX", "pivotY", "png"];

    /// <summary>파일 바이트를 읽는다(깊이 한도, 그림 PNG 글은 <see cref="AssetPackageLimits.MaxVfxBytes"/> 안, 그 밖 글은 <see cref="AssetPackageLimits.MaxStringLength"/> 안).</summary>
    public static VfxAsset? Read(ReadOnlyMemory<byte> data, AssetReadContext context)
        => AssetJson.Parse(data.Span, context.Path, context.Limits.MaxJsonDepth, context.Limits.MaxStringLength, context.Issues,
                ("textures", context.Limits.MaxVfxBytes)) is { } node
            ? Read(node, context) : null;

    public static JsonObject Write(string id, VfxEffect effect)
    {
        var o = new JsonObject { ["schemaVersion"] = VfxJson.SchemaVersion, ["id"] = id };
        foreach (var (key, value) in VfxJson.Write(effect))
            if (key != "schemaVersion") o[key] = value?.DeepClone();
        return o;
    }

    /// <summary>VFX 에셋을 읽는다. 문제가 하나라도 있으면 <paramref name="context"/>에 남기고 null.</summary>
    public static VfxAsset? Read(JsonNode? node, AssetReadContext context)
    {
        int before = context.Issues.Count;
        if (node is not JsonObject o)
        {
            context.Add(AssetIssueCode.InvalidJson);
            return null;
        }
        if (!AssetJson.TryInt(o["schemaVersion"], out int schema) || schema < 1)
        {
            context.Bad("schemaVersion");
            return null;
        }
        if (schema > VfxJson.SchemaVersion)
        {
            context.Add(AssetIssueCode.FutureSchema, schema.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return null;
        }
        if (context.Strict)
        {
            foreach (var (key, _) in o)
                if (!Keys.Contains(key)) context.Bad(key);
            if (o["textures"] is JsonArray textures)
            {
                if (textures.Count > VfxEffect.MaxTextures) context.Bad("textures");
                foreach (var t in textures)
                {
                    if (t is not JsonObject to)
                    {
                        context.Bad("textures");
                        continue;
                    }
                    foreach (var (key, value) in to)
                        if (!TextureKeys.Contains(key) || key != "png" && value is JsonValue v && v.TryGetValue(out string? s) && s.Length > context.Limits.MaxStringLength)
                            context.Bad("textures." + key);
                }
            }
            else if (o["textures"] is not null) context.Bad("textures");
            if (o["emitters"] is not JsonArray) context.Bad("emitters");
            if (AssetJson.String(o["name"]) is not { Length: > 0 }) context.Bad("name");
        }
        string id = AssetJson.String(o["id"]) ?? "";
        if (context.AssetId.Length > 0) id = context.AssetId;

        var warnings = new List<string>();
        var effect = VfxJson.Read(o, warnings);
        if (context.Strict)
            foreach (var warning in warnings) context.Bad(warning);
        return context.Issues.Count > before ? null : new VfxAsset(id, effect);
    }

    /// <summary>
    /// 저장할 수 있는 효과인지(엄격하게 다시 읽어 고칠 값이 없어야 함). 틀리면 <see cref="InvalidDataException"/> — 개인 에셋 저장 전에 부른다.
    /// </summary>
    public static void Validate(VfxEffect effect)
    {
        var context = new AssetReadContext(effect.Name, strict: true);
        if (Read(Write("check", effect), context) is null)
            throw new InvalidDataException(string.Join(Environment.NewLine, context.Issues.Select(issue => issue.Message)));
    }

    /// <summary>
    /// 패키지 미리보기 정지 그림: 길이의 45% 시점(미리보기 길이 있으면 길을 미리보기 빠르기로 따라 움직이며 <see cref="VfxMotionPath.ShowcaseTime"/>까지,
    /// 잔상은 미리보기 병아리 — <see cref="VfxPreviewCharacter"/>, 휘두르기면 미리보기 소품을 듦)
    /// 까지 돌린 모습을 그려, 그린 픽셀을 감싸는 정사각형(여백 포함)으로 자른다. 아무것도 없으면 빈 16px.
    /// </summary>
    public static PixelImage Still(VfxEffect effect, int canvas = 768)
    {
        var motion = effect.PreviewMotion;
        double speed = VfxMotionPath.ClampSpeed(effect.PreviewSpeed), pathSize = VfxMotionPath.DefaultSize;
        var sim = new VfxSimulation(effect) { Actor = VfxPreviewCharacter.Frame(motion, 0, speed, pathSize, effect.PreviewProp) };
        double target = motion == VfxMotion.None ? effect.Duration * 0.45 : VfxMotionPath.ShowcaseTime(motion, speed), step = 1.0 / 60;
        while (sim.Time + 1e-9 < target) VfxMotionPath.Step(sim, motion, pathSize, Math.Min(step, target - sim.Time), 0, 0, speed, effect.PreviewProp);
        var img = new PixelImage(canvas, canvas);
        sim.Render(img, 0, 0);
        int minX = canvas, minY = canvas, maxX = -1, maxY = -1;
        for (int y = 0; y < canvas; y++)
            for (int x = 0; x < canvas; x++)
                if (img[x, y].A != 0)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
        if (maxX < 0) return new PixelImage(16, 16);
        int w = maxX - minX + 1, h = maxY - minY + 1, pad = Math.Max(2, Math.Max(w, h) / 10), size = Math.Max(w, h) + pad * 2;
        int ox = minX - (size - w) / 2, oy = minY - (size - h) / 2;
        var result = new PixelImage(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int sx = ox + x, sy = oy + y;
                if (sx >= 0 && sy >= 0 && sx < canvas && sy < canvas) result[x, y] = img[sx, sy];
            }
        return result;
    }

    /// <summary>미리보기 움짤 한 칸 간격(초).</summary>
    public const double ClipStep = 0.05;

    /// <summary>미리보기 움짤의 가장 긴 길이(초 — 칸이 너무 많아지지 않게).</summary>
    public const double MaxClipSeconds = 3;

    /// <summary>
    /// 패키지 미리보기 움짤의 칸들(<see cref="ClipStep"/>초 간격, 모든 칸이 같은 크기): 미리보기 움직임이 있으면 한 바퀴 돌린 뒤 다음 한 바퀴,
    /// 되풀이 효과는 한 번 돌린 뒤 다음 한 번(이어 돌아도 끊기지 않게), 한 번 효과는 처음부터 남은 파티클이 사라질 때까지(<see cref="MaxClipSeconds"/>까지).
    /// 미리보기 병아리(<see cref="VfxPreviewCharacter"/> — 길대로 걷고, 휘두르기면 소품을 듦)를 VFX 쪽 미리보기처럼 보일 때만(<see cref="VfxPreviewCharacter.Shows"/>) 효과 뒤에 함께 그리고,
    /// 모든 칸에서 그린 픽셀(병아리와 효과 전체)을 감싸는 정사각형(여백 포함)으로 자른다. 아무것도 없으면 빈 16px 한 장.
    /// </summary>
    public static List<PixelImage> Clip(VfxEffect effect, int canvas = 768)
    {
        var motion = effect.PreviewMotion;
        double speed = VfxMotionPath.ClampSpeed(effect.PreviewSpeed), pathSize = VfxMotionPath.DefaultSize, period = VfxMotionPath.Period(motion, speed);
        double duration = Math.Max(ClipStep, effect.Duration);
        (double warm, double length) = period > 0 ? (period, period)
            : effect.Loop ? (duration, duration)
            : (0, duration + VfxSimulation.TailSeconds(effect));
        length = Math.Min(length, MaxClipSeconds);
        var sim = new VfxSimulation(effect) { Actor = VfxPreviewCharacter.Frame(motion, 0, speed, pathSize, effect.PreviewProp) };
        void RunTo(double target)
        {
            while (sim.Time + 1e-9 < target) VfxMotionPath.Step(sim, motion, pathSize, Math.Min(1.0 / 60, target - sim.Time), 0, 0, speed, effect.PreviewProp);
        }
        bool character = VfxPreviewCharacter.Shows(effect);
        RunTo(warm);
        int count = Math.Max(1, (int)Math.Round(length / ClipStep));
        var frames = new List<PixelImage>(count);
        int minX = canvas, minY = canvas, maxX = -1, maxY = -1;
        for (int f = 0; f < count; f++)
        {
            RunTo(warm + f * ClipStep);
            var img = new PixelImage(canvas, canvas);
            if (character && sim.Actor is { } actor) VfxPreviewCharacter.Draw(img, actor, canvas / 2.0 + sim.OriginX, canvas / 2.0 - sim.OriginY);
            sim.Render(img, 0, 0, clear: false);
            for (int y = 0; y < canvas; y++)
                for (int x = 0; x < canvas; x++)
                    if (img.Pixels[y * canvas + x].A != 0)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
            frames.Add(img);
        }
        if (maxX < 0) return [new PixelImage(16, 16)];
        int w = maxX - minX + 1, h = maxY - minY + 1, pad = Math.Max(2, Math.Max(w, h) / 10), size = Math.Max(w, h) + pad * 2;
        int ox = minX - (size - w) / 2, oy = minY - (size - h) / 2;
        return [.. frames.Select(img =>
        {
            var cut = new PixelImage(size, size);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int sx = ox + x, sy = oy + y;
                    if (sx >= 0 && sy >= 0 && sx < canvas && sy < canvas) cut.Pixels[y * size + x] = img.Pixels[sy * canvas + sx];
                }
            return cut;
        })];
    }
}
