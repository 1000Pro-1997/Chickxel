using System.Globalization;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.Animation;
using Chickxel.Core.Model;

namespace Chickxel.App.Ai;

/// <summary>
/// '애니메이션' 탭 도구(<see cref="AnimationEditor"/>): 장면 읽기, 오브젝트 넣기(그림 파일·열린 문서·빈 오브젝트)·고치기·지우기, 키프레임 넣기·지우기(여러 개를 한 번에),
/// 장면 설정, 프레임 그려 보기, 새 문서 탭으로 만들기. 탭이 닫혀 있으면 고치는 도구가 연다. 고치는 호출마다 그 탭의 실행 취소 한 단계.
/// 오브젝트는 id나 이름으로 가리킨다. 문서는 고치지 않으므로 "지금 그림만" 범위에서도 쓸 수 있다(새 탭으로 만들기만 빼고).
/// </summary>
public sealed partial class PixelTools
{
    private const string GetAnimationTool = "get_animation";
    private const string AddAnimObjectTool = "add_animation_object";
    private const string SetAnimObjectTool = "set_animation_object";
    private const string RemoveAnimObjectTool = "remove_animation_object";
    private const string SetAnimKeysTool = "set_animation_keys";
    private const string SetAnimSceneTool = "set_animation_scene";
    private const string SetAnimActionTool = "set_animation_action";
    private const string RenderAnimationTool = "render_animation";
    private const string ExportAnimationTool = "export_animation";

    /// <summary>애니메이션 탭 도구(도구 묶음 — <see cref="AiToolGroup.Animation"/>).</summary>
    internal static readonly string[] AnimationTools =
        [GetAnimationTool, AddAnimObjectTool, SetAnimObjectTool, RemoveAnimObjectTool, SetAnimKeysTool, SetAnimSceneTool, SetAnimActionTool, RenderAnimationTool, ExportAnimationTool];

    /// <summary>render_animation이 한 번에 돌려줄 프레임 수 상한.</summary>
    private const int MaxAnimRenders = 8;
    /// <summary>set_animation_keys 한 번의 키 묶음 수 상한.</summary>
    private const int MaxAnimKeyEntries = 2000;
    /// <summary>위치 값 범위(그림 픽셀).</summary>
    private const float AnimCoordLimit = 100000;

    private static readonly (string Name, AnimProperty Property)[] AnimPropertyNames =
    [
        ("position_x", AnimProperty.PositionX), ("position_y", AnimProperty.PositionY), ("position_z", AnimProperty.PositionZ),
        ("rotation_x", AnimProperty.RotationX), ("rotation_y", AnimProperty.RotationY), ("rotation_z", AnimProperty.RotationZ),
        ("scale_x", AnimProperty.ScaleX), ("scale_y", AnimProperty.ScaleY), ("opacity", AnimProperty.Opacity), ("clip", AnimProperty.Clip),
    ];

    private static readonly (string Name, AnimEase Ease)[] AnimEaseNames =
    [
        ("linear", AnimEase.Linear), ("ease_in", AnimEase.EaseIn), ("ease_out", AnimEase.EaseOut), ("ease_in_out", AnimEase.EaseInOut), ("step", AnimEase.Step),
        ("back_in", AnimEase.BackIn), ("back_out", AnimEase.BackOut), ("elastic_out", AnimEase.ElasticOut), ("bounce_out", AnimEase.BounceOut),
        ("cubic_in", AnimEase.CubicIn), ("cubic_out", AnimEase.CubicOut), ("cubic_in_out", AnimEase.CubicInOut), ("back_in_out", AnimEase.BackInOut),
        ("elastic_in", AnimEase.ElasticIn), ("bounce_in", AnimEase.BounceIn),
    ];

    private const string AnimSpace =
        "Scene space has no canvas: units are picture pixels, the origin is the stage center, +x right, +y DOWN, +z toward the viewer (only orders drawing unless perspective is on). " +
        "Rotation is in degrees (X then Y then Z; Z spins in the picture plane, positive = clockwise on screen; X/Y tilt the flat picture in 3D, or turn the model of a 3D object). " +
        "Scale 1 = original size (negative flips). Opacity 0-1. A child's values are relative to its parent (it follows the parent).";

    private static IEnumerable<JsonObject> AnimationToolDefinitions()
    {
        var vec3 = (string what) => new JsonObject
        {
            ["type"] = "object",
            ["description"] = what + " Give only the axes to change.",
            ["properties"] = new JsonObject { ["x"] = new JsonObject { ["type"] = "number" }, ["y"] = new JsonObject { ["type"] = "number" }, ["z"] = new JsonObject { ["type"] = "number" } },
        };
        var vec2 = (string what) => new JsonObject
        {
            ["type"] = "object",
            ["description"] = what + " Give only the axes to change.",
            ["properties"] = new JsonObject { ["x"] = new JsonObject { ["type"] = "number" }, ["y"] = new JsonObject { ["type"] = "number" } },
        };
        string[] eases = [.. AnimEaseNames.Select(e => e.Name)];
        var clip = new JsonObject
        {
            ["type"] = "object",
            ["description"] = "Picture animation key (objects with several picture frames): what to play from this key on. kind all = every frame, tag = a frame tag of the imported document, " +
                "frame = hold one frame (`from`), range = frames `from`..`to` (0-based, inclusive). loop: loop (default), once (stop on the last frame), pingpong. speed: playback speed factor (default 1).",
            ["properties"] = new JsonObject
            {
                ["kind"] = Enum("What to play.", "all", "tag", "frame", "range"),
                ["tag"] = Str("Tag name (kind tag)."),
                ["from"] = Int("First picture frame (kind frame/range).", 0),
                ["to"] = Int("Last picture frame (kind range).", 0),
                ["loop"] = Enum("After the last frame.", "loop", "once", "pingpong"),
                ["speed"] = Num("Speed factor.", 0.05, 100),
            },
        };
        yield return Tool(GetAnimationTool,
            "Read the Animation tab (a Unity-like keyframe stage, separate from the drawing document): whether it is open, fps, length (frames, from the last key), current frame, " +
            "perspective, camera_distance, background, pixels_per_unit, export settings, the open documents you can add, and every object in hierarchy order (back to front): " +
            "id, name, parent id, depth, kind (image = a picture, empty = a group handle without picture, model3d = a 3D object layer whose rotation turns the model itself), " +
            "picture size and frame count, frame tags, pivot (picture pixels, the point that position refers to and rotation/scale turn around), base values (used where a value has no keys) " +
            "and keys per property {frame, value, ease} (ease shapes the change toward the next key). " + AnimSpace + " Doesn't change anything; call it first.",
            new JsonObject());
        yield return Tool(AddAnimObjectTool,
            "Add objects to the Animation tab (opens the tab if needed; one undo step). source file = a picture file (PNG, GIF/WebP/APNG frames, JPG, BMP) or a .chickxel document from `path`; " +
            "source document = an open document tab (`document` = its name or index from get_animation `documents`) — documents come in with their layer tree as objects (3D object layers become model3d objects " +
            "you can turn in 3D); source empty = an object without picture to group and move children. Pictures get their pivot at the picture center and sit at the origin; " +
            "`position` moves the new root object(s). Returns the new objects (ids). Then key them with set_animation_keys.",
            new JsonObject
            {
                ["source"] = Enum("What to add.", "file", "document", "empty"),
                ["path"] = Str("File path (source file)."),
                ["document"] = Str("Open document name or index (source document)."),
                ["name"] = Str("Name for the new root object (default: the file/document name; empty objects get a default name)."),
                ["parent"] = Str("Parent object id or name for the new root object(s) (default: none)."),
                ["position"] = vec3("Base position of the new root object(s) relative to the parent (scene pixels)."),
            },
            "source");
        yield return Tool(SetAnimObjectTool,
            "Change an object in the Animation tab (one undo step): name, visible, parent (\"\" = none; its place on screen stays), pivot (picture pixels), " +
            "and base values (position, rotation, scale, opacity) used where that value has no keys — to animate use set_animation_keys instead (a value with keys ignores its base value).",
            new JsonObject
            {
                ["object"] = Str("Object id or name."),
                ["name"] = Str("New name."),
                ["visible"] = Bool("Show or hide (with its children)."),
                ["parent"] = Str("New parent object id or name, or \"\" for none."),
                ["pivot"] = vec2("Pivot in the object's picture pixels (0,0 = top-left of its first frame)."),
                ["position"] = vec3("Base position (scene pixels, relative to the parent)."),
                ["rotation"] = vec3("Base rotation in degrees."),
                ["scale"] = vec2("Base scale (1 = original)."),
                ["opacity"] = Num("Base opacity 0-1.", 0, 1),
            },
            "object");
        yield return Tool(RemoveAnimObjectTool,
            "Remove objects from the Animation tab (one undo step). Their children move up to the removed object's parent.",
            new JsonObject
            {
                ["objects"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" }, ["description"] = "Object ids or names." },
            },
            "objects");
        yield return Tool(SetAnimKeysTool,
            "Set and delete keyframes in the current animation of the Animation tab, many at once (one undo step; a different motion goes in its own animation — set_animation_action). Each entry of `keys` puts keys on one object at one frame for the values it gives " +
            "(position/rotation x,y,z; scale x,y; opacity; clip) and `ease` (default linear, or keep the key's ease) shapes the change from that key to the next one. " +
            "The first key of a value set at a frame other than 0 also keys frame 0 with the value before (like recording), so give frame 0 yourself when it should start elsewhere. " +
            "The animation length is the last key + 1; values hold before the first and after the last key. Frames count at the scene fps (default 24). " +
            "`delete` entries remove keys: by object, optional frame and optional property (all keys of the object when both are omitted). Deletes run before sets. " +
            "Typical: spin = rotation z 0 at frame 0 and 360 at frame 24; hop = position y 0 → -12 (ease_out) → 0 (ease_in); fade = opacity 1 → 0. " + AnimSpace,
            new JsonObject
            {
                ["keys"] = new JsonObject
                {
                    ["type"] = "array",
                    ["description"] = "Keys to set.",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["object"] = Str("Object id or name."),
                            ["frame"] = Int("Scene frame (0-based).", 0, AnimationEditor.MaxFrame),
                            ["position"] = vec3("Position at this frame (relative to the parent)."),
                            ["rotation"] = vec3("Rotation in degrees at this frame (can go past 360 for full turns)."),
                            ["scale"] = vec2("Scale at this frame."),
                            ["opacity"] = Num("Opacity 0-1 at this frame.", 0, 1),
                            ["clip"] = clip,
                            ["ease"] = Enum("How the values move from this key to the next one: " + string.Join(", ", eases) + ".", eases),
                        },
                        ["required"] = new JsonArray("object", "frame"),
                    },
                },
                ["delete"] = new JsonObject
                {
                    ["type"] = "array",
                    ["description"] = "Keys to delete.",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["object"] = Str("Object id or name."),
                            ["frame"] = Int("Only the keys at this frame.", 0),
                            ["property"] = Enum("Only this value's keys.", [.. AnimPropertyNames.Select(p => p.Name)]),
                        },
                        ["required"] = new JsonArray("object"),
                    },
                },
            });
        yield return Tool(SetAnimSceneTool,
            "Change Animation tab scene settings (one undo step; only the given values) and/or move the current frame (playhead).",
            new JsonObject
            {
                ["fps"] = Int("Frames per second.", 1, 120),
                ["perspective"] = Bool("Perspective camera (z changes size); off = orthographic."),
                ["camera_distance"] = Num("Perspective camera distance in scene pixels.", 10, 100000),
                ["background"] = Str($"Background color {ColorFormat}."),
                ["pixels_per_unit"] = Num("Game engine pixels per unit.", 0.01, 10000),
                ["export_scale"] = Int("Pixels per picture pixel when made into a document.", 1, 16),
                ["export_smooth"] = Bool("Smooth edges when made into a document."),
                ["frame"] = Int("Move the current frame here.", 0, AnimationEditor.MaxFrame),
            });
        yield return Tool(SetAnimActionTool,
            "Manage the animations of the Animation tab file (like Unity animation clips: one per motion — idle, walk, attack, jump...; objects are shared, keys belong to one animation). " +
            "Keys from set_animation_keys go into the current animation. Before keying a motion that is not the current animation's motion, make a new animation for it with `new` " +
            "(a short name for the motion) instead of adding the keys after the current animation's last frame. If the current animation has no keys yet, use `rename` to name it for the motion instead. " +
            "Steps run in this order: delete, select, new, rename, loop. One undo step each (selecting is not an edit).",
            new JsonObject
            {
                ["select"] = Str("Switch to this animation (name or 0-based index)."),
                ["new"] = Str("Add a new animation with this name and switch to it."),
                ["copy_keys"] = Bool("With `new`: start from a copy of the current animation's keys (default: no keys)."),
                ["rename"] = Str("New name for the current animation."),
                ["loop"] = Bool("Whether the current animation loops in game engines (walk/idle = true, attack/jump = false)."),
                ["delete"] = Str("Delete this animation (name or 0-based index; not the last remaining one)."),
            });
        yield return Tool(RenderAnimationTool,
            "Look at the Animation tab: renders frames as PNGs exactly as 'make into a document' does at scale 1 (same area for every frame — the area every frame's pictures cover — so motion is comparable; " +
            "enlarged with nearest neighbor, light gray checkerboard = transparent). Default: up to 6 frames spread over the length. Check the motion after setting keys. Doesn't change anything.",
            new JsonObject
            {
                ["frames"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "integer", ["minimum"] = 0 }, ["description"] = $"Frames to render (at most {MaxAnimRenders})." },
                ["scale"] = Int("Integer zoom factor. Default: the largest factor <= 16 that keeps the long side <= 512 px.", 1, 16),
            });
        yield return Tool(ExportAnimationTool,
            "Make the Animation tab's animation into a new document tab (every frame drawn at the export scale, frame length = 1/fps) and switch to it — like the 'New tab' button. " +
            "Only when the user asks for the result as a picture/document.",
            new JsonObject());
    }

    // ───────────── 탭·인자 ─────────────

    /// <summary>애니메이션 탭(닫혀 있으면 <paramref name="open"/>일 때 열고, 아니면 null).</summary>
    private AnimationEditor? Animation(bool open)
    {
        if (_host is not MainForm main) throw new ToolError(UiStrings.Ai_Animation_Unavailable);
        return open ? main.AnimationForAi() : main.WorkspaceTool(MainForm.Workspace.Animation) as AnimationEditor;
    }

    /// <summary>오브젝트 인자(id, 아니면 이름 — 같은 이름이 여럿이면 오류).</summary>
    private static AnimObject AnimObjectArg(AnimScene scene, JsonNode? node, string key)
    {
        var text = (node is null ? null : AsString(node))?.Trim();
        if (string.IsNullOrEmpty(text)) throw new ToolError(string.Format(CultureInfo.CurrentCulture, UiStrings.S_PixelTools_ReqString_E51CB43389, key));
        if (scene.Find(text) is { } byId) return byId;
        var matches = scene.Objects.Where(o => o.Name == text).ToList();
        if (matches.Count == 0) matches = scene.Objects.Where(o => string.Equals(o.Name, text, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 1) return matches[0];
        var known = string.Join(", ", scene.Objects.Take(30).Select(o => $"\"{o.Name}\" ({o.Id})"));
        throw new ToolError(matches.Count == 0
            ? UiStrings.FormatAi_Animation_NoObject(name: text, objects: known.Length == 0 ? "-" : known)
            : UiStrings.FormatAi_Animation_ObjectAmbiguous(name: text));
    }

    /// <summary>실수 인자(범위 검사, <see cref="OptNumber"/>를 float로).</summary>
    private static float? OptFloat(JsonObject? a, string key, double min, double max) => OptNumber(a, key, min, max) is double v ? (float)v : null;

    /// <summary>{x, y, z} 인자의 주어진 축(없으면 null).</summary>
    private static (float? X, float? Y, float? Z) VecArg(JsonObject? a, string key, double limit)
    {
        if (Arg(a, key) is not { } n) return (null, null, null);
        if (n is not JsonObject o) throw new ToolError(UiStrings.FormatAi_VectorArg(key: key));
        return (OptFloat(o, "x", -limit, limit), OptFloat(o, "y", -limit, limit), OptFloat(o, "z", -limit, limit));
    }

    private static AnimEase? EaseArg(JsonObject? a)
        => OptEnum(a, "ease", [.. AnimEaseNames.Select(e => e.Name)]) is { } s ? AnimEaseNames.First(e => e.Name == s).Ease : null;

    private static string EaseName(AnimEase e) => AnimEaseNames.First(x => x.Ease == e).Name;

    private static string PropertyName(AnimProperty p) => AnimPropertyNames.First(x => x.Property == p).Name;

    /// <summary>값 인자(위치·회전·크기·불투명도)를 (속성, 값) 목록으로 — 주어진 축만.</summary>
    private static List<(AnimProperty Property, float Value)> AnimValues(JsonObject? a)
    {
        var list = new List<(AnimProperty, float)>();
        void Add(AnimProperty p, float? v)
        {
            if (v is { } value) list.Add((p, value));
        }
        var (px, py, pz) = VecArg(a, "position", AnimCoordLimit);
        Add(AnimProperty.PositionX, px);
        Add(AnimProperty.PositionY, py);
        Add(AnimProperty.PositionZ, pz);
        var (rx, ry, rz) = VecArg(a, "rotation", 100000);
        Add(AnimProperty.RotationX, rx);
        Add(AnimProperty.RotationY, ry);
        Add(AnimProperty.RotationZ, rz);
        var (sx, sy, _) = VecArg(a, "scale", 1000);
        Add(AnimProperty.ScaleX, sx);
        Add(AnimProperty.ScaleY, sy);
        Add(AnimProperty.Opacity, OptFloat(a, "opacity", 0, 1));
        return list;
    }

    private static AnimClip ClipArg(JsonObject o)
    {
        var kind = OptEnum(o, "kind", "all", "tag", "frame", "range") switch
        {
            "tag" => AnimClipKind.Tag,
            "frame" => AnimClipKind.Frame,
            "range" => AnimClipKind.Range,
            _ => AnimClipKind.All,
        };
        var loop = OptEnum(o, "loop", "loop", "once", "pingpong") switch
        {
            "once" => AnimClipLoop.Once,
            "pingpong" => AnimClipLoop.PingPong,
            _ => AnimClipLoop.Loop,
        };
        int from = OptInt(o, "from", 0, 100000) ?? 0;
        return new AnimClip(kind, OptString(o, "tag"), from, OptInt(o, "to", 0, 100000) ?? from, loop, OptFloat(o, "speed", 0.05, 100) ?? 1);
    }

    // ───────────── 읽기 ─────────────

    private JsonObject GetAnimation()
    {
        var editor = Animation(open: false);
        var o = new JsonObject { ["open"] = editor is not null };
        if (_host is MainForm main)
            o["documents"] = new JsonArray([.. main.AnimationDocuments().Select((d, i) => (JsonNode)new JsonObject { ["index"] = i, ["name"] = d.Name })]);
        if (editor is null)
        {
            o["note"] = "The Animation tab is closed; add_animation_object or set_animation_scene opens it.";
            return TextResult(o.ToJsonString(JsonOptions));
        }
        var scene = editor.Scene;
        if (editor.ScenePath is { } path) o["file"] = path;
        o["animations"] = new JsonArray([.. scene.Actions.Select((x, i) => (JsonNode)new JsonObject
        {
            ["index"] = i, ["name"] = AnimationEditor.ActionName(x), ["loop"] = x.Loop, ["current"] = i == scene.ActiveAction,
        })]);
        o["animations_note"] = $"Keys, length and objects' keys below are the current animation's. Use {SetAnimActionTool} to make a new animation for a different motion.";
        o["fps"] = scene.Fps;
        o["length"] = scene.Length;
        o["frame"] = editor.Frame;
        o["perspective"] = scene.Perspective;
        if (scene.Perspective) o["camera_distance"] = scene.CameraDistance;
        o["background"] = scene.Background.A == 0 ? "transparent" : scene.Background.ToHex();
        o["pixels_per_unit"] = scene.PixelsPerUnit;
        o["export_scale"] = scene.ExportScale;
        o["export_smooth"] = scene.ExportSmooth;
        if (editor.SelectedId is { } selected) o["selected"] = selected;
        var objects = new JsonArray();
        foreach (var (obj, depth) in scene.Tree())
        {
            var j = new JsonObject
            {
                ["id"] = obj.Id, ["name"] = obj.Name, ["depth"] = depth,
                ["kind"] = obj.IsModel ? "model3d" : obj.Frames.Count == 0 ? "empty" : "image",
            };
            if (obj.ParentId is { } parent && scene.Find(parent) is not null) j["parent"] = parent;
            if (!obj.Visible) j["visible"] = false;
            if (obj.Frames.FirstOrDefault() is { } first)
            {
                j["size"] = new JsonArray(first.Width, first.Height);
                if (obj.Frames.Count > 1)
                {
                    j["picture_frames"] = obj.Frames.Count;
                    j["picture_frame_ms"] = new JsonArray([.. obj.FrameDurations.Take(64).Select(d => (JsonNode)d)]);
                }
                if (obj.Tags.Count > 0)
                    j["tags"] = new JsonArray([.. obj.Tags.Select(t => (JsonNode)new JsonObject { ["name"] = t.Name, ["from"] = t.From, ["to"] = t.To })]);
                j["pivot"] = new JsonArray(Round(obj.PivotX), Round(obj.PivotY));
            }
            j["base"] = new JsonObject
            {
                ["position"] = new JsonArray(Round(obj.BaseValue(AnimProperty.PositionX)), Round(obj.BaseValue(AnimProperty.PositionY)), Round(obj.BaseValue(AnimProperty.PositionZ))),
                ["rotation"] = new JsonArray(Round(obj.BaseValue(AnimProperty.RotationX)), Round(obj.BaseValue(AnimProperty.RotationY)), Round(obj.BaseValue(AnimProperty.RotationZ))),
                ["scale"] = new JsonArray(Round(obj.BaseValue(AnimProperty.ScaleX)), Round(obj.BaseValue(AnimProperty.ScaleY))),
                ["opacity"] = Round(obj.BaseValue(AnimProperty.Opacity)),
            };
            var keys = new JsonObject();
            foreach (var (name, property) in AnimPropertyNames)
            {
                if (obj.TrackOf(property) is not { } track) continue;
                keys[name] = new JsonArray([.. track.Keys.Select(k => (JsonNode)KeyJson(k, property))]);
            }
            if (keys.Count > 0) j["keys"] = keys;
            objects.Add(j);
        }
        o["objects"] = objects;
        o["space"] = AnimSpace;
        return TextResult(o.ToJsonString(JsonOptions));

        static JsonObject KeyJson(AnimKey k, AnimProperty property)
        {
            var j = new JsonObject { ["frame"] = k.Frame };
            if (property == AnimProperty.Clip)
            {
                var c = k.Clip ?? AnimClip.Default;
                j["clip"] = new JsonObject
                {
                    ["kind"] = c.Kind.ToString().ToLowerInvariant(), ["tag"] = c.Tag, ["from"] = c.From, ["to"] = c.To,
                    ["loop"] = c.Loop.ToString().ToLowerInvariant(), ["speed"] = c.Speed,
                };
            }
            else j["value"] = Round(k.Value);
            if (k.Ease != AnimEase.Linear) j["ease"] = EaseName(k.Ease);
            return j;
        }
    }

    private JsonObject RenderAnimation(JsonObject? a)
    {
        var editor = Animation(open: false) ?? throw new ToolError(UiStrings.Ai_Animation_Closed);
        var scene = editor.Scene;
        int length = scene.Length;
        var frames = new List<int>();
        if (Arg(a, "frames") is JsonArray list)
        {
            foreach (var n in list)
            {
                if (!TryInt(n!, out int f) || f < 0 || f > AnimationEditor.MaxFrame) throw new ToolError(UiStrings.FormatAi_Animation_BadFrame(value: Show(n!)));
                if (!frames.Contains(f)) frames.Add(f);
            }
            if (frames.Count > MaxAnimRenders) throw new ToolError(UiStrings.FormatAi_Animation_TooManyRenders(count: MaxAnimRenders));
        }
        else
        {
            int count = Math.Min(6, length);
            for (int i = 0; i < count; i++) frames.Add(count == 1 ? 0 : (int)Math.Round(i * (length - 1) / (double)(count - 1)));
            frames = [.. frames.Distinct()];
        }
        if (frames.Count == 0) frames.Add(0);
        int? zoom = OptInt(a, "scale", 1, 16);
        var content = new JsonArray();
        System.Drawing.Rectangle? area = null;
        foreach (int f in frames)
        {
            if (editor.AiRender(f, area) is not { } drawn) throw new ToolError(UiStrings.Anim_ExportEmpty);
            area = drawn.Area;
            var (png, z) = Enlarge(drawn.Image, zoom);
            content.Add(new JsonObject { ["type"] = "image", ["data"] = png, ["mimeType"] = "image/png" });
            content.Add(new JsonObject { ["type"] = "text", ["text"] = $"frame {f} ({z})" });
        }
        var r = area!.Value;
        content.Add(new JsonObject
        {
            ["type"] = "text",
            ["text"] = $"area x={r.X} y={r.Y} width={r.Width} height={r.Height} (scene pixels), length {length} frames at {scene.Fps} fps",
        });
        return new JsonObject { ["content"] = content, ["isError"] = false };
    }

    // ───────────── 고치기 ─────────────

    private JsonObject AddAnimationObject(JsonObject? a)
    {
        var source = ReqEnum(a, "source", "file", "document", "empty");
        var name = OptString(a, "name")?.Trim();
        var (px, py, pz) = VecArg(a, "position", AnimCoordLimit);
        // 인자를 다 읽은 뒤 탭을 연다(틀린 호출로 탭이 열리지 않게)
        string? path = source == "file" ? ReqString(a, "path").Trim() : null;
        string? document = source == "document" ? ReqString(a, "document").Trim() : null;
        if (path is not null && !File.Exists(path)) throw new ToolError(UiStrings.FormatAi_Animation_NoFile(path: path));
        var editor = Animation(open: true)!;
        var scene = editor.Scene;
        AnimObject? parent = Arg(a, "parent") is { } pn && AsString(pn) is { Length: > 0 } ? AnimObjectArg(scene, pn, "parent") : null;
        List<AnimObject> added;
        switch (source)
        {
            case "file":
                added = editor.AiAddFile(path!) ?? throw new ToolError(UiStrings.FormatAi_Animation_CantRead(path: path!));
                break;
            case "document":
            {
                var docs = editor.AiDocuments();
                var doc = int.TryParse(document, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) && i >= 0 && i < docs.Count
                    ? docs[i]
                    : docs.FirstOrDefault(d => d.Name == document) ?? docs.FirstOrDefault(d => string.Equals(d.Name, document, StringComparison.OrdinalIgnoreCase))
                      ?? throw new ToolError(UiStrings.FormatAi_Animation_NoDocument(name: document!, documents: string.Join(", ", docs.Select(d => $"\"{d.Name}\""))));
                added = editor.AiAddDocument(doc);
                if (added.Count == 0) throw new ToolError(UiStrings.Anim_ExportEmpty);
                break;
            }
            default:
            {
                var o = new AnimObject { Name = editor.AiUniqueName(string.IsNullOrEmpty(name) ? UiStrings.Anim_EmptyName : name) };
                editor.AiEdit(() => scene.Objects.Add(o), o);
                added = [o];
                name = null;
                break;
            }
        }
        // 뿌리 이름·부모·자리: 넣은 단계에 이어 한 단계 더(넣기와 따로 되돌릴 수 있음)
        var roots = added.Where(o => o.ParentId is null || !added.Any(x => x.Id == o.ParentId)).ToList();
        if (!string.IsNullOrEmpty(name) || parent is not null || px is not null || py is not null || pz is not null)
            editor.AiEdit(() =>
            {
                foreach (var root in roots)
                {
                    if (!string.IsNullOrEmpty(name) && roots.Count == 1) root.Name = editor.AiUniqueName(name);
                    if (parent is not null && scene.CanParent(root, parent)) root.ParentId = parent.Id;
                    if (px is { } x) root.Values[AnimProperty.PositionX] = x;
                    if (py is { } y) root.Values[AnimProperty.PositionY] = y;
                    if (pz is { } z) root.Values[AnimProperty.PositionZ] = z;
                }
            }, roots[0]);
        var result = new JsonArray([.. added.Select(o => (JsonNode)new JsonObject
        {
            ["id"] = o.Id, ["name"] = o.Name, ["parent"] = o.ParentId,
            ["kind"] = o.IsModel ? "model3d" : o.Frames.Count == 0 ? "empty" : "image",
            ["size"] = o.Frames.FirstOrDefault() is { } f ? new JsonArray(f.Width, f.Height) : null,
        })]);
        return TextResult($"{AddAnimObjectTool}: added {added.Count} object(s): " + result.ToJsonString(JsonOptions));
    }

    private JsonObject SetAnimationObject(JsonObject? a)
    {
        var editor = Animation(open: true)!;
        var scene = editor.Scene;
        var target = AnimObjectArg(scene, Arg(a, "object"), "object");
        var name = OptString(a, "name")?.Trim();
        bool? visible = OptBool(a, "visible");
        AnimObject? newParent = null;
        bool reparent = false;
        if (Arg(a, "parent") is { } pn)
        {
            reparent = true;
            if (AsString(pn) is { Length: > 0 }) newParent = AnimObjectArg(scene, pn, "parent");
            if (!scene.CanParent(target, newParent)) throw new ToolError(UiStrings.FormatAi_Animation_ParentLoop(name: target.Name));
        }
        float? pivotX = null, pivotY = null;
        if (Arg(a, "pivot") is { } pv)
        {
            if (pv is not JsonObject po) throw new ToolError(UiStrings.FormatAi_VectorArg(key: "pivot"));
            pivotX = OptFloat(po, "x", -AnimCoordLimit, AnimCoordLimit);
            pivotY = OptFloat(po, "y", -AnimCoordLimit, AnimCoordLimit);
        }
        var values = AnimValues(a);
        var keyed = values.Where(v => target.TrackOf(v.Property) is not null).Select(v => PropertyName(v.Property)).ToList();
        editor.AiEdit(() =>
        {
            if (!string.IsNullOrEmpty(name)) target.Name = name;
            if (visible is { } vis) target.Visible = vis;
            if (reparent && newParent?.Id != target.ParentId) scene.Move(target, newParent, null, editor.Frame);
            if (pivotX is { } x) target.PivotX = x;
            if (pivotY is { } y) target.PivotY = y;
            foreach (var (p, v) in values) target.Values[p] = v;
        }, target);
        var note = keyed.Count > 0 ? $" Note: {string.Join(", ", keyed)} have keys, so their base value is not used; change the keys with set_animation_keys." : "";
        return TextResult($"{SetAnimObjectTool}: \"{target.Name}\" ({target.Id}) changed.{note}");
    }

    private JsonObject RemoveAnimationObject(JsonObject? a)
    {
        var editor = Animation(open: false) ?? throw new ToolError(UiStrings.Ai_Animation_Closed);
        var scene = editor.Scene;
        var targets = ReqArray(a, "objects").Select(n => AnimObjectArg(scene, n, "objects")).Distinct().ToList();
        editor.AiEdit(() =>
        {
            foreach (var o in targets)
            {
                foreach (var c in scene.Objects.Where(c => c.ParentId == o.Id)) c.ParentId = o.ParentId;
                scene.Objects.Remove(o);
            }
        });
        editor.AiSelect(null);
        return TextResult($"{RemoveAnimObjectTool}: removed {string.Join(", ", targets.Select(o => $"\"{o.Name}\""))}.");
    }

    private JsonObject SetAnimationKeys(JsonObject? a)
    {
        var editor = Animation(open: true)!;
        var scene = editor.Scene;
        var sets = Arg(a, "keys") as JsonArray;
        var deletes = Arg(a, "delete") as JsonArray;
        if ((sets?.Count ?? 0) + (deletes?.Count ?? 0) == 0) throw new ToolError(UiStrings.Ai_Animation_NoKeys);
        if ((sets?.Count ?? 0) + (deletes?.Count ?? 0) > MaxAnimKeyEntries) throw new ToolError(UiStrings.FormatAi_Animation_TooManyKeys(count: MaxAnimKeyEntries));
        // 모두 먼저 읽고 검사한 뒤 한 번에 고친다(틀린 항목이 있으면 아무것도 바꾸지 않음)
        var removePlan = new List<(AnimObject Object, int? Frame, AnimProperty? Property)>();
        foreach (var node in deletes ?? [])
        {
            if (node is not JsonObject d) throw new ToolError(UiStrings.FormatAi_VectorArg(key: "delete"));
            var o = AnimObjectArg(scene, Arg(d, "object"), "object");
            int? frame = OptInt(d, "frame", 0, AnimationEditor.MaxFrame);
            AnimProperty? property = OptEnum(d, "property", [.. AnimPropertyNames.Select(p => p.Name)]) is { } pn ? AnimPropertyNames.First(p => p.Name == pn).Property : null;
            removePlan.Add((o, frame, property));
        }
        var setPlan = new List<(AnimObject Object, int Frame, List<(AnimProperty Property, float Value)> Values, AnimClip? Clip, AnimEase? Ease)>();
        foreach (var node in sets ?? [])
        {
            if (node is not JsonObject k) throw new ToolError(UiStrings.FormatAi_VectorArg(key: "keys"));
            var o = AnimObjectArg(scene, Arg(k, "object"), "object");
            int frame = ReqInt(k, "frame", 0, AnimationEditor.MaxFrame);
            var values = AnimValues(k);
            AnimClip? clipKey = Arg(k, "clip") is JsonObject c ? ClipArg(c) : null;
            if (values.Count == 0 && clipKey is null) throw new ToolError(UiStrings.FormatAi_Animation_EmptyKey(name: o.Name, frame: frame));
            setPlan.Add((o, frame, values, clipKey, EaseArg(k)));
        }
        int removed = 0, set = 0;
        editor.AiEdit(() =>
        {
            foreach (var (o, frame, property) in removePlan)
                foreach (var (p, track) in o.Tracks.ToList())
                {
                    if (property is { } only && p != only) continue;
                    if (frame is { } f) removed += track.Remove(f) ? 1 : 0;
                    else
                    {
                        removed += track.Keys.Count;
                        o.Tracks.Remove(p);
                    }
                }
            foreach (var (o, frame, values, clipKey, ease) in setPlan)
            {
                foreach (var (p, v) in values)
                {
                    o.Set(p, v, frame);
                    if (ease is { } e) o.Tracks[p].Set(o.Tracks[p].At(frame)!.Value with { Ease = e, Shape = null });
                    set++;
                }
                if (clipKey is not null)
                {
                    var track = o.Tracks.TryGetValue(AnimProperty.Clip, out var t) ? t : o.Tracks[AnimProperty.Clip] = new AnimTrack();
                    track.Set(new AnimKey(frame, 0, ease ?? track.At(frame)?.Ease ?? AnimEase.Linear, clipKey));
                    set++;
                }
            }
        }, setPlan.FirstOrDefault().Object);
        return TextResult($"{SetAnimKeysTool}: set {set} key(s), deleted {removed}. Length now {scene.Length} frames at {scene.Fps} fps. Look at it with render_animation.");
    }

    private JsonObject SetAnimationScene(JsonObject? a)
    {
        int? fps = OptInt(a, "fps", 1, 120);
        bool? perspective = OptBool(a, "perspective");
        float? distance = OptFloat(a, "camera_distance", 10, 100000);
        Color32? background = OptColor(a, "background");
        float? ppu = OptFloat(a, "pixels_per_unit", 0.01, 10000);
        int? exportScale = OptInt(a, "export_scale", 1, 16);
        bool? smooth = OptBool(a, "export_smooth");
        int? frame = OptInt(a, "frame", 0, AnimationEditor.MaxFrame);
        var editor = Animation(open: true)!;
        var scene = editor.Scene;
        if (fps is not null || perspective is not null || distance is not null || background is not null || ppu is not null || exportScale is not null || smooth is not null)
            editor.AiEdit(() =>
            {
                if (fps is { } f) scene.Fps = f;
                if (perspective is { } p) scene.Perspective = p;
                if (distance is { } d) scene.CameraDistance = d;
                if (background is { } b) scene.Background = b;
                if (ppu is { } u) scene.PixelsPerUnit = u;
                if (exportScale is { } s) scene.ExportScale = s;
                if (smooth is { } sm) scene.ExportSmooth = sm;
            });
        if (frame is { } at) editor.AiSetFrame(at);
        return TextResult($"{SetAnimSceneTool}: fps {scene.Fps}, length {scene.Length}, perspective {scene.Perspective}, frame {editor.Frame}.");
    }

    private JsonObject SetAnimationAction(JsonObject? a)
    {
        string? select = OptString(a, "select")?.Trim(), made = OptString(a, "new")?.Trim(), rename = OptString(a, "rename")?.Trim(), delete = OptString(a, "delete")?.Trim();
        bool copy = OptBool(a, "copy_keys") ?? false;
        bool? loop = OptBool(a, "loop");
        var editor = Animation(open: true)!;
        var scene = editor.Scene;
        bool Taken(string name, AnimAction? except = null) => scene.Actions.Any(x => x != except && string.Equals(AnimationEditor.ActionName(x), name, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(delete)) editor.RemoveActionAt(ActionIndex(delete));
        if (!string.IsNullOrEmpty(select))
        {
            int index = ActionIndex(select);
            if (index != scene.ActiveAction) editor.SelectAction(index);
        }
        if (!string.IsNullOrEmpty(made))
        {
            if (Taken(made)) throw new ToolError(UiStrings.FormatAi_Animation_ActionExists(name: made));
            editor.NewAction(made, copy);
        }
        if (!string.IsNullOrEmpty(rename))
        {
            if (Taken(rename, scene.Action)) throw new ToolError(UiStrings.FormatAi_Animation_ActionExists(name: rename));
            editor.SetActionName(rename);
        }
        if (loop is { } l && l != scene.Action.Loop) editor.AiEdit(() => scene.Action.Loop = l);
        var list = string.Join(", ", scene.Actions.Select((x, i) => (i == scene.ActiveAction ? "*" : "") + $"{i} \"{AnimationEditor.ActionName(x)}\""));
        return TextResult($"{SetAnimActionTool}: current animation \"{AnimationEditor.ActionName(scene.Action)}\" (loop {scene.Action.Loop}, length {scene.Length}); animations: {list}.");

        int ActionIndex(string text)
        {
            var exact = scene.Actions.FindIndex(x => AnimationEditor.ActionName(x) == text);
            if (exact >= 0) return exact;
            var loose = scene.Actions.FindIndex(x => string.Equals(AnimationEditor.ActionName(x), text, StringComparison.OrdinalIgnoreCase));
            if (loose >= 0) return loose;
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n < scene.Actions.Count) return n;
            throw new ToolError(UiStrings.FormatAi_Animation_NoAction(name: text, animations: string.Join(", ", scene.Actions.Select(x => $"\"{AnimationEditor.ActionName(x)}\""))));
        }
    }

    private JsonObject ExportAnimation()
    {
        var editor = Animation(open: false) ?? throw new ToolError(UiStrings.Ai_Animation_Closed);
        if (editor.AiExport(out var error) is not { } made) throw new ToolError(error ?? UiStrings.Anim_ExportEmpty);
        return TextResult($"{ExportAnimationTool}: opened a new document tab with {made.Frames} frames of {made.Width}x{made.Height}.");
    }
}
