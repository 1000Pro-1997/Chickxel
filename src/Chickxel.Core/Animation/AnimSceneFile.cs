using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.Core.IO;
using Chickxel.Core.Model;

namespace Chickxel.Core.Animation;

/// <summary>
/// 애니메이션 파일(.chickxel-anim): JSON 하나에 무대·카메라·오브젝트(이름·부모·피벗·기본값·키)를 담고, 그림은 프레임마다 PNG를 base64로 적는다(파일 하나로 옮길 수 있게).
/// </summary>
public static class AnimSceneFile
{
    public const string Extension = ".chickxel-anim";
    private const string Format = "chickxel-animation";
    private const int Version = 1;

    public static void Save(AnimScene scene, string path)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, ToJson(scene).ToJsonString(new JsonSerializerOptions { WriteIndented = false }));
        File.Move(tmp, path, overwrite: true);
    }

    public static AnimScene Load(string path) => FromJson(JsonNode.Parse(File.ReadAllText(path)) ?? throw new InvalidDataException("empty"));

    public static JsonObject ToJson(AnimScene scene)
    {
        var objects = new JsonArray();
        foreach (var o in scene.Objects)
        {
            var values = new JsonObject();
            foreach (var (p, v) in o.Values) values[Name(p)] = v;
            var tracks = new JsonObject();
            foreach (var (p, t) in o.Tracks)
            {
                if (t.Keys.Count == 0) continue;
                tracks[Name(p)] = new JsonArray([.. t.Keys.Select(k => (JsonNode)new JsonObject
                {
                    ["f"] = k.Frame,
                    ["v"] = k.Value,
                    ["e"] = k.Ease == AnimEase.Linear ? null : k.Ease.ToString(),
                })]);
            }
            objects.Add(new JsonObject
            {
                ["id"] = o.Id,
                ["name"] = o.Name,
                ["parent"] = o.ParentId,
                ["source"] = o.Source,
                ["visible"] = o.Visible ? null : false,
                ["pivotX"] = o.PivotX,
                ["pivotY"] = o.PivotY,
                ["frames"] = new JsonArray([.. o.Frames.Select(f => (JsonNode)Png(f))]),
                ["durations"] = new JsonArray([.. o.FrameDurations.Select(d => (JsonNode)d)]),
                ["values"] = values,
                ["tracks"] = tracks,
            });
        }
        return new JsonObject
        {
            ["format"] = Format,
            ["version"] = Version,
            ["ppu"] = scene.PixelsPerUnit,
            ["fps"] = scene.Fps,
            ["background"] = scene.Background.Argb,
            ["perspective"] = scene.Perspective,
            ["camera"] = scene.CameraDistance,
            ["exportScale"] = scene.ExportScale,
            ["exportSmooth"] = scene.ExportSmooth,
            ["objects"] = objects,
        };
    }

    public static AnimScene FromJson(JsonNode root)
    {
        if ((string?)root["format"] != Format) throw new InvalidDataException("not a Chickxel animation");
        var scene = new AnimScene
        {
            PixelsPerUnit = Math.Clamp((float?)root["ppu"] ?? SpriteSettings.DefaultPixelsPerUnit, 0.01f, 10000f),
            Fps = Math.Clamp((int?)root["fps"] ?? 24, 1, 120),
            Background = new Color32((uint?)root["background"] ?? 0),
            Perspective = (bool?)root["perspective"] ?? true,
            CameraDistance = Math.Max(10, (float?)root["camera"] ?? 400),
            ExportScale = Math.Clamp((int?)root["exportScale"] ?? 4, 1, 32),
            ExportSmooth = (bool?)root["exportSmooth"] ?? true,
        };
        foreach (var node in root["objects"]?.AsArray() ?? [])
        {
            if (node is null) continue;
            var o = new AnimObject
            {
                Id = (string?)node["id"] ?? Guid.NewGuid().ToString("N"),
                Name = (string?)node["name"] ?? "",
                ParentId = (string?)node["parent"],
                Source = (string?)node["source"],
                Visible = (bool?)node["visible"] ?? true,
                PivotX = (float?)node["pivotX"] ?? 0,
                PivotY = (float?)node["pivotY"] ?? 0,
            };
            foreach (var f in node["frames"]?.AsArray() ?? [])
                if ((string?)f is { } data) o.Frames.Add(PngIO.Load(new MemoryStream(Convert.FromBase64String(data))));
            var durations = node["durations"]?.AsArray().Select(d => (int?)d ?? 100).ToList() ?? [];
            for (int i = 0; i < o.Frames.Count; i++) o.FrameDurations.Add(i < durations.Count ? Math.Max(1, durations[i]) : 100);
            if (node["values"] is JsonObject values)
                foreach (var (name, v) in values)
                    if (Parse(name) is { } p && (float?)v is { } value) o.Values[p] = value;
            if (node["tracks"] is JsonObject tracks)
                foreach (var (name, keys) in tracks)
                {
                    if (Parse(name) is not { } p || keys is not JsonArray list) continue;
                    var track = new AnimTrack();
                    foreach (var k in list)
                        if (k is not null && (int?)k["f"] is { } frame && (float?)k["v"] is { } value)
                            track.Set(new AnimKey(Math.Max(0, frame), value, Enum.TryParse<AnimEase>((string?)k["e"], out var ease) ? ease : AnimEase.Linear));
                    if (track.Keys.Count > 0) o.Tracks[p] = track;
                }
            scene.Objects.Add(o);
        }
        // 없는 부모·고리를 이루는 부모는 끊는다
        foreach (var o in scene.Objects)
            if (o.ParentId is not null && (scene.Find(o.ParentId) is not { } parent || !scene.CanParent(o, parent))) o.ParentId = null;
        return scene;
    }

    private static string Name(AnimProperty p) => p.ToString();

    private static AnimProperty? Parse(string name) => Enum.TryParse<AnimProperty>(name, out var p) ? p : null;

    private static string Png(PixelImage image)
    {
        using var ms = new MemoryStream();
        PngIO.Save(image, ms);
        return Convert.ToBase64String(ms.ToArray());
    }
}
