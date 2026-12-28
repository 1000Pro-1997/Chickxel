using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.Core.Effects;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;
using Chickxel.Core.Vfx;

namespace Chickxel.Core.Animation;

/// <summary>
/// 애니메이션 파일(.chickxel-anim): JSON 하나에 무대·카메라·오브젝트(이름·부모·피벗·기본값·키)를 담고, 그림은 프레임마다 PNG를 base64로 적는다(파일 하나로 옮길 수 있게).
/// </summary>
public static partial class AnimSceneFile
{
    public const string Extension = ".chickxel-anim";
    private const string Format = "chickxel-animation";
    private const int Version = 1;

    public static void Save(AnimScene scene, string path)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var tmp = path + ".tmp";
        var root = ToJson(scene);
        RelativeSounds(root, path);
        File.WriteAllText(tmp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = false }));
        File.Move(tmp, path, overwrite: true);
    }

    public static AnimScene Load(string path)
    {
        var scene = FromJson(JsonNode.Parse(File.ReadAllText(path)) ?? throw new InvalidDataException("empty"));
        ResolveSounds(scene, path);
        return scene;
    }

    /// <summary>
    /// 남에게 줄 애니메이션 파일 바이트(UTF-8 JSON — <see cref="Save"/>와 같은 내용, 모든 애니메이션 포함). 이 컴퓨터의 경로는 뺀다:
    /// 오브젝트를 넣어 온 곳(<see cref="AnimObject.Source"/>)은 파일 이름만, 내보내기 목록의 폴더는 비움(기본 폴더).
    /// </summary>
    public static byte[] ToSharingBytes(AnimScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var root = ToJson(scene);
        foreach (var o in root["objects"]!.AsArray().OfType<JsonObject>())
            if (o["source"]?.GetValue<string>() is { } source)
            {
                var name = source[(source.LastIndexOfAny(['/', '\\']) + 1)..];
                o["source"] = name.Length > 0 ? name : null;
            }
        if (root["exports"] is JsonArray exports)
            foreach (var e in exports.OfType<JsonObject>()) e["folder"] = null;
        StripSoundFolders(root);
        return JsonSerializer.SerializeToUtf8Bytes(root);
    }

    public static JsonObject ToJson(AnimScene scene)
    {
        var objects = new JsonArray();
        foreach (var o in scene.Objects)
        {
            var values = new JsonObject();
            foreach (var (p, v) in o.Values) values[Name(p)] = v;
            var tracks = TracksJson(o.Tracks);
            objects.Add(new JsonObject
            {
                ["id"] = o.Id,
                ["name"] = o.Name,
                ["parent"] = o.ParentId,
                ["source"] = o.Source,
                ["sourceLayer"] = o.SourceLayer,
                ["originX"] = o.SourceOrigin?.X,
                ["originY"] = o.SourceOrigin?.Y,
                ["model"] = o.Model is { } model ? ModelJson(model) : null,
                ["visible"] = o.Visible ? null : false,
                ["pivotX"] = o.PivotX,
                ["pivotY"] = o.PivotY,
                ["frames"] = new JsonArray([.. o.Frames.Select(f => (JsonNode)Png(f))]),
                // 스킨(둘 이상일 때): 이름과 프레임. 입힌 스킨 번호 — frames는 그 스킨 그림(예전 앱도 읽게)
                ["skins"] = o.Skins.Count == 0 ? null : new JsonArray([.. o.Skins.Select((k, i) => (JsonNode)new JsonObject
                {
                    ["name"] = k.Name,
                    ["frames"] = i == o.SkinIndex ? null : new JsonArray([.. k.Frames.Select(f => (JsonNode)Png(f))]),
                })]),
                ["skin"] = o.Skins.Count == 0 ? null : o.SkinIndex,
                ["durations"] = new JsonArray([.. o.FrameDurations.Select(d => (JsonNode)d)]),
                ["tags"] = o.Tags.Count == 0 ? null : new JsonArray([.. o.Tags.Select(t => (JsonNode)new JsonObject { ["name"] = t.Name, ["from"] = t.From, ["to"] = t.To })]),
                // 키가 없을 때 트는 것(전체면 적지 않음)
                ["clip"] = o.BaseClip == AnimClip.Default ? null : ClipJson(o.BaseClip),
                ["values"] = values,
                ["tracks"] = tracks,
                // VFX 오브젝트: 효과(그림 포함)·가져온 에셋·시드
                ["vfx"] = o.Vfx is { } fx ? VfxJson.Write(fx) : null,
                ["vfxAssetId"] = o.Vfx is null ? null : o.VfxAssetId,
                ["seed"] = o.Vfx is null || o.VfxSeed == 1 ? null : o.VfxSeed,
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
            ["exportInBetween"] = scene.ExportInBetween,
            ["objects"] = objects,
            // 애니메이션들: 고른 것의 키는 오브젝트의 tracks, 나머지는 여기에(오브젝트 id → tracks — 지운 오브젝트의 것은 뺌)
            ["action"] = scene.ActiveAction,
            ["actions"] = new JsonArray([.. scene.Actions.Select(a => (JsonNode)new JsonObject
            {
                ["name"] = a.Name,
                ["loop"] = a.Loop,
                ["tracks"] = a.Stored is { } stored
                    ? new JsonObject(stored.Where(o => scene.Find(o.Key) is not null)
                        .Select(o => KeyValuePair.Create(o.Key, (JsonNode?)TracksJson(o.Value))))
                    : null,
                ["effects"] = a.Effects.Count == 0 ? null : new JsonArray([.. a.Effects.Where(e => scene.Find(e.ObjectId) is not null).Select(e => (JsonNode)EffectJson(e))]),
                ["events"] = EventsJson(a.Events),
            })]),
            ["exports"] = scene.Exports.Count == 0 ? null : new JsonArray([.. scene.Exports.Select(e => (JsonNode)new JsonObject
            {
                ["kind"] = e.Kind.ToString(),
                ["name"] = e.Name,
                ["folder"] = e.Folder,
                ["actions"] = e.Actions is null ? null : new JsonArray([.. e.Actions.Select(a => (JsonNode)a)]),
                ["onSave"] = e.OnSave,
                ["vfxMode"] = e.IsEngine ? e.VfxMode.ToString() : null,
            })]),
        };
    }

    private static JsonObject EffectJson(AnimEffect e) => new()
    {
        ["id"] = e.Id,
        ["object"] = e.ObjectId,
        ["kind"] = e.Kind.ToString(),
        ["from"] = e.From,
        ["to"] = e.To,
        ["enabled"] = e.Enabled ? null : false,
        ["front"] = e.Front ? true : null,
        // VFX: 효과(그림 포함)·가져온 에셋·시드·붙는 점·회전 따름
        ["vfx"] = e.Vfx is { } fx ? VfxJson.Write(fx) : null,
        ["vfxAssetId"] = e.VfxAssetId,
        ["seed"] = e.Seed == 1 ? null : e.Seed,
        ["offsetX"] = e.OffsetX == 0 ? null : e.OffsetX,
        ["offsetY"] = e.OffsetY == 0 ? null : e.OffsetY,
        ["followRotation"] = e.FollowRotation ? null : false,
    };

    /// <summary>효과 한 줄(모르는 종류 — 예전의 베기 궤적 <c>Slash</c> 등 — ·오브젝트 없음은 null).</summary>
    private static AnimEffect? ReadEffect(JsonObject n)
    {
        if (!Enum.TryParse<AnimEffectKind>((string?)n["kind"], out var kind) || !Enum.IsDefined(kind) || (string?)n["object"] is not { } owner) return null;
        var e = new AnimEffect { Id = (string?)n["id"] ?? Guid.NewGuid().ToString("N")[..12], ObjectId = owner, Kind = kind };
        e.From = Math.Max(0, (int?)n["from"] ?? 0);
        e.To = Math.Max(e.From, (int?)n["to"] ?? e.From);
        e.Enabled = (bool?)n["enabled"] ?? true;
        e.Front = (bool?)n["front"] ?? false;
        e.Vfx = ReadVfx(n["vfx"]);
        e.VfxAssetId = (string?)n["vfxAssetId"];
        e.Seed = (int?)n["seed"] ?? 1;
        e.OffsetX = Finite((double?)n["offsetX"]);
        e.OffsetY = Finite((double?)n["offsetY"]);
        e.FollowRotation = (bool?)n["followRotation"] ?? true;
        return e;
    }

    /// <summary>넣어 둔 VFX(JSON 객체가 아니면 null — 틀린 값은 <see cref="VfxJson.Read"/>가 고침).</summary>
    private static VfxEffect? ReadVfx(JsonNode? node) => node is JsonObject o ? VfxJson.Read(o, []) : null;

    /// <summary>
    /// 내보내기 줄의 VFX 방식(<c>vfxMode</c>). 치킥셀 런타임이 생기기 전에 쓴 파일은 <c>vfx</c>에 그때의 기본값(픽셀 프레임 — "치킥셀과 같게")이나
    /// 고른 엔진 파티클을 적어 두었다: 엔진 파티클(엔진에서 고친 프리팹이 있을 수 있음)만 그대로 두고, 나머지와 값이 없는 줄은 지금 기본값(치킥셀 런타임)으로 연다.
    /// </summary>
    private static AnimVfxMode ReadVfxMode(JsonNode entry)
    {
        if (Enum.TryParse<AnimVfxMode>((string?)entry["vfxMode"], out var mode) && Enum.IsDefined(mode)) return mode;
        return (string?)entry["vfx"] == nameof(AnimVfxMode.Particles) ? AnimVfxMode.Particles : AnimVfxMode.Runtime;
    }

    private static double Finite(double? v) => v is { } x && double.IsFinite(x) ? x : 0;

    private static JsonObject TracksJson(IReadOnlyDictionary<AnimProperty, AnimTrack> source)
    {
        var tracks = new JsonObject();
        foreach (var (p, t) in source)
        {
            if (t.Keys.Count == 0) continue;
            tracks[Name(p)] = new JsonArray([.. t.Keys.Select(k => (JsonNode)new JsonObject
            {
                ["f"] = k.Frame,
                ["v"] = k.Value,
                ["e"] = k.Ease == AnimEase.Linear ? null : k.Ease.ToString(),
                ["c"] = k.Clip is { } c ? ClipJson(c) : null,
                ["s"] = k.Shape is { } s ? ShapeJson(s) : null,
                ["h"] = k.Handle == AnimHandleMode.Free ? null : k.Handle.ToString(),
            })]);
        }
        return tracks;
    }

    private static Dictionary<AnimProperty, AnimTrack> ReadTracks(JsonNode? node)
    {
        var result = new Dictionary<AnimProperty, AnimTrack>();
        if (node is not JsonObject tracks) return result;
        foreach (var (name, keys) in tracks)
        {
            if (Parse(name) is not { } p || keys is not JsonArray list) continue;
            var track = new AnimTrack();
            foreach (var k in list)
                if (k is not null && (int?)k["f"] is { } frame && (float?)k["v"] is { } value)
                    track.Set(new AnimKey(Math.Max(0, frame), value, Enum.TryParse<AnimEase>((string?)k["e"], out var ease) ? ease : AnimEase.Linear,
                        p == AnimProperty.Clip ? ParseClip(k["c"]) : null, p == AnimProperty.Clip ? null : ParseShape(k["s"]),
                        Enum.TryParse<AnimHandleMode>((string?)k["h"], out var handle) && handle != AnimHandleMode.Auto ? handle : AnimHandleMode.Free));
            if (track.Keys.Count > 0) result[p] = track;
        }
        return result;
    }

    /// <summary>
    /// 다듬은 모양: <c>p</c> = 모양점 {t, p, m(핸들 묶음 — 없으면 자동), i·o(들어오는·나가는 기울기), iw·ow(핸들 길이 — 기본 1/3이면 없음)},
    /// <c>a</c>·<c>b</c> = 끝 기울기(자동이면 없음), <c>aw</c>·<c>bw</c> = 끝 핸들 길이(기본이면 없음).
    /// </summary>
    private static JsonObject ShapeJson(AnimShape s)
    {
        static JsonNode Number(double v) => JsonValue.Create(Math.Round(v, 6))!;
        static JsonNode? Weight(double w) => Math.Abs(w - AnimShape.DefaultWeight) < 1e-9 ? null : Number(w);
        JsonNode Point(AnimShapePoint x)
        {
            var o = new JsonObject { ["t"] = Number(x.T), ["p"] = Number(x.P) };
            if (x.Mode == AnimHandleMode.Auto) return o;
            o["m"] = x.Mode.ToString();
            o["i"] = Number(x.In);
            o["o"] = Number(x.Out);
            o["iw"] = Weight(x.InWeight);
            o["ow"] = Weight(x.OutWeight);
            return o;
        }
        return new JsonObject
        {
            ["p"] = new JsonArray([.. s.Points.Select(Point)]),
            ["a"] = double.IsNaN(s.Start) ? null : Number(s.Start),
            ["b"] = double.IsNaN(s.End) ? null : Number(s.End),
            ["aw"] = Weight(s.StartWeight),
            ["bw"] = Weight(s.EndWeight),
        };
    }

    private static AnimShape? ParseShape(JsonNode? node)
    {
        if (node is not JsonObject n || n["p"] is not JsonArray list) return null;
        var points = new List<AnimShapePoint>();
        foreach (var item in list)
        {
            if (item is not JsonObject x || (double?)x["t"] is not { } t || (double?)x["p"] is not { } p) continue;
            var mode = Enum.TryParse<AnimHandleMode>((string?)x["m"], out var m) ? m : AnimHandleMode.Auto;
            points.Add(new AnimShapePoint(t, p, (double?)x["i"] ?? 0, (double?)x["o"] ?? 0,
                (double?)x["iw"] ?? AnimShape.DefaultWeight, (double?)x["ow"] ?? AnimShape.DefaultWeight, mode));
        }
        return new AnimShape(points, (double?)n["a"] ?? double.NaN, (double?)n["b"] ?? double.NaN,
            (double?)n["aw"] ?? AnimShape.DefaultWeight, (double?)n["bw"] ?? AnimShape.DefaultWeight);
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
            ExportSmooth = (bool?)root["exportSmooth"] ?? false,
            ExportInBetween = (bool?)root["exportInBetween"] ?? true,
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
                SourceLayer = (string?)node["sourceLayer"],
                SourceOrigin = (float?)node["originX"] is { } ox && (float?)node["originY"] is { } oy ? new System.Drawing.PointF(ox, oy) : null,
                Visible = (bool?)node["visible"] ?? true,
                PivotX = (float?)node["pivotX"] ?? 0,
                PivotY = (float?)node["pivotY"] ?? 0,
            };
            foreach (var f in node["frames"]?.AsArray() ?? [])
                if ((string?)f is { } data) o.Frames.Add(PngIO.Load(new MemoryStream(Convert.FromBase64String(data))));
            if (node["skins"] is JsonArray skinNodes && skinNodes.Count > 1)
            {
                int active = Math.Clamp((int?)node["skin"] ?? 0, 0, skinNodes.Count - 1);
                for (int i = 0; i < skinNodes.Count; i++)
                {
                    var frames = i == active ? [.. o.Frames]
                        : (skinNodes[i]?["frames"]?.AsArray() ?? []).Select(f => (string?)f is { } d ? PngIO.Load(new MemoryStream(Convert.FromBase64String(d))) : null)
                            .OfType<PixelImage>().ToList();
                    o.Skins.Add(new AnimSkin((string?)skinNodes[i]?["name"] ?? "", frames));
                }
                // 프레임 수가 다른 스킨(손상된 파일)은 빼지 않고 그대로 — 입힐 때 그 프레임 수로
                o.SetSkin(active);
            }
            var durations = node["durations"]?.AsArray().Select(d => (int?)d ?? 100).ToList() ?? [];
            for (int i = 0; i < o.Frames.Count; i++) o.FrameDurations.Add(i < durations.Count ? Math.Max(1, durations[i]) : 100);
            foreach (var t in node["tags"]?.AsArray() ?? [])
                if (t is not null && (string?)t["name"] is { } tagName)
                    o.Tags.Add(new AnimFrameTag(tagName, Math.Max(0, (int?)t["from"] ?? 0), Math.Max(0, (int?)t["to"] ?? 0)));
            if (node["values"] is JsonObject values)
                foreach (var (name, v) in values)
                    if (Parse(name) is { } p && (float?)v is { } value) o.Values[p] = value;
            foreach (var (p, t) in ReadTracks(node["tracks"])) o.Tracks[p] = t;
            if (node["clip"] is JsonObject baseClip) o.BaseClip = ParseClip(baseClip);
            if (node["model"] is JsonObject modelNode) o.Model = ParseModel(modelNode, o.Frames.Count);
            if (ReadVfx(node["vfx"]) is { } vfx)
            {
                o.Vfx = vfx;
                o.VfxAssetId = (string?)node["vfxAssetId"];
                o.VfxSeed = (int?)node["seed"] ?? 1;
            }
            scene.Objects.Add(o);
        }
        // 애니메이션들(예전 파일은 하나뿐 — 이름 없음). 고른 것의 키는 위 오브젝트에
        if (root["actions"] is JsonArray actions && actions.Count > 0)
        {
            int active = Math.Clamp((int?)root["action"] ?? 0, 0, actions.Count - 1);
            scene.Actions.Clear();
            for (int i = 0; i < actions.Count; i++)
            {
                var a = actions[i];
                var action = new AnimAction { Name = (string?)a?["name"] ?? "", Loop = (bool?)a?["loop"] ?? true, Stored = i == active ? null : new() };
                if (action.Stored is { } stored && a?["tracks"] is JsonObject byObject)
                    foreach (var (id, tracks) in byObject)
                        if (ReadTracks(tracks) is { Count: > 0 } read) stored[id] = read;
                foreach (var node in a?["effects"]?.AsArray() ?? [])
                    if (node is JsonObject effect && ReadEffect(effect) is { } read) action.Effects.Add(read);
                ReadEvents(a?["events"], action);
                scene.Actions.Add(action);
            }
            scene.SetActiveAction(active);
        }
        foreach (var e in root["exports"]?.AsArray() ?? [])
            if (e is not null && Enum.TryParse<AnimExportKind>((string?)e["kind"], out var kind) && Enum.IsDefined(kind))
                scene.Exports.Add(new AnimExportEntry
                {
                    Kind = kind,
                    Name = (string?)e["name"] ?? "",
                    Folder = (string?)e["folder"],
                    Actions = e["actions"] is JsonArray names ? [.. names.Select(n => (string?)n).OfType<string>()] : null,
                    OnSave = (bool?)e["onSave"] ?? false,
                    VfxMode = ReadVfxMode(e),
                });
        // 없는 부모·고리를 이루는 부모는 끊는다
        foreach (var o in scene.Objects)
            if (o.ParentId is not null && (scene.Find(o.ParentId) is not { } parent || !scene.CanParent(o, parent))) o.ParentId = null;
        return scene;
    }

    /// <summary>3D 오브젝트의 모델: 모델 조각(<see cref="ModelObjectCodec"/>, base64), 레이어 그림 크기, 그림 프레임마다 변형·자리·효과 피벗, 레이어 효과(<see cref="EffectCodec"/>).</summary>
    private static JsonObject ModelJson(AnimModel m) => new()
    {
        ["data"] = Convert.ToBase64String(ModelObjectCodec.ToBytes(m.Model)),
        ["width"] = m.Size.Width,
        ["height"] = m.Size.Height,
        ["poses"] = new JsonArray([.. m.Poses.Select(p => (JsonNode)new JsonObject
        {
            ["x"] = p.X,
            ["y"] = p.Y,
            ["position"] = Floats(p.Transform.Position),
            ["rotation"] = Floats(p.Transform.Rotation),
            ["scale"] = Floats(p.Transform.Scale),
            ["hidden"] = p.Hidden ? true : null,
            ["effectPivot"] = m.Effects.Count > 0 ? new JsonArray(p.EffectPivot.X, p.EffectPivot.Y) : null,
        })]),
        ["effects"] = m.Effects.Count > 0 ? new JsonArray([.. m.Effects.Select(e => (JsonNode)EffectCodec.Write(e))]) : null,
    };

    private static JsonArray Floats(Vector3 v) => [v.X, v.Y, v.Z];

    /// <summary>읽지 못하거나 자세 수가 그림 프레임 수와 다르면 null(넣어 온 그림만 쓰는 오브젝트로).</summary>
    private static AnimModel? ParseModel(JsonObject n, int frames)
    {
        try
        {
            if ((string?)n["data"] is not { } data || n["poses"] is not JsonArray poses || poses.Count != frames || frames == 0) return null;
            var model = ModelObjectCodec.FromBytes(Convert.FromBase64String(data));
            var size = new System.Drawing.Size(Math.Max(1, (int?)n["width"] ?? 1), Math.Max(1, (int?)n["height"] ?? 1));
            static Vector3 V(JsonNode? a, float fallback) => a is JsonArray { Count: 3 } v
                ? new Vector3((float?)v[0] ?? fallback, (float?)v[1] ?? fallback, (float?)v[2] ?? fallback)
                : new Vector3(fallback);
            static System.Drawing.PointF P(JsonNode? a) => a is JsonArray { Count: 2 } v ? new((float?)v[0] ?? 0, (float?)v[1] ?? 0) : default;
            List<LayerEffect> effects = n["effects"] is JsonArray list ? [.. list.OfType<JsonObject>().Select(EffectCodec.Read)] : [];
            return new AnimModel(model, size, [.. poses.Select(p => new AnimModelPose(
                new ModelTransform(V(p?["position"], 0), V(p?["rotation"], 0), V(p?["scale"], 1)).Sanitized(),
                (int?)p?["x"] ?? 0, (int?)p?["y"] ?? 0, (bool?)p?["hidden"] ?? false, P(p?["effectPivot"])))], effects);
        }
        catch (Exception ex) when (ex is InvalidDataException or FormatException or IOException)
        {
            return null;
        }
    }

    /// <summary>그림 애니메이션 키가 틀 것(기본값인 칸은 적지 않음).</summary>
    private static JsonObject ClipJson(AnimClip c) => new()
    {
        ["kind"] = c.Kind.ToString(),
        ["tag"] = c.Tag,
        ["from"] = c.From == 0 ? null : c.From,
        ["to"] = c.To == 0 ? null : c.To,
        ["loop"] = c.Loop == AnimClipLoop.Loop ? null : c.Loop.ToString(),
        ["speed"] = c.Speed == 1 ? null : c.Speed,
    };

    private static AnimClip ParseClip(JsonNode? n) => n is null ? AnimClip.Default : new AnimClip(
        Enum.TryParse<AnimClipKind>((string?)n["kind"], out var kind) ? kind : AnimClipKind.All,
        (string?)n["tag"],
        Math.Max(0, (int?)n["from"] ?? 0),
        Math.Max(0, (int?)n["to"] ?? 0),
        Enum.TryParse<AnimClipLoop>((string?)n["loop"], out var loop) ? loop : AnimClipLoop.Loop,
        Math.Clamp((float?)n["speed"] ?? 1, 0.05f, 100f));

    private static string Name(AnimProperty p) => p.ToString();

    private static AnimProperty? Parse(string name) => Enum.TryParse<AnimProperty>(name, out var p) ? p : null;

    private static string Png(PixelImage image)
    {
        using var ms = new MemoryStream();
        PngIO.Save(image, ms);
        return Convert.ToBase64String(ms.ToArray());
    }
}
