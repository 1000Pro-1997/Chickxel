using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Scene3D;

namespace Chickxel.App.Ai;

/// <summary>
/// 문서의 3D 오브젝트 레이어 도구: 레이어 읽기(크기·모델·회전 중심·프레임마다 변형), 프레임마다 돌리고 옮기고 크기 바꾸기(여러 프레임을 한 번에, 사이 프레임을 이어 채우기),
/// 회전 중심 옮기기, 3D 모델 파일을 새 3D 레이어로 넣기. 바꾸는 호출은 실행취소 한 단계("AI: 도구이름")이고 잠긴 레이어는 고치지 않는다.
/// 이동은 월드 단위 또는 화면 픽셀(오른쪽·아래 — <see cref="ModelObject.ScreenAxes"/>로 월드로 바꿈)로 받는다.
/// </summary>
public sealed partial class PixelTools
{
    private const string GetModelLayerTool = "get_model_layer";
    private const string SetModelTransformTool = "set_model_transform";
    private const string SetModelPivotTool = "set_model_pivot";
    private const string AddModelLayerTool = "add_model_layer";

    /// <summary>3D 오브젝트 레이어 도구(도구 묶음 — <see cref="AiToolGroup.Model3D"/>).</summary>
    internal static readonly string[] Model3DTools = [GetModelLayerTool, SetModelTransformTool, SetModelPivotTool, AddModelLayerTool];

    private const string ModelSpace =
        "Rotation is in degrees around the model's own pivot: x tips it forward/back, y turns it left/right (positive shows its right side), z tilts it sideways; full turns can go past 360. " +
        "Scale multiplies the model along its own x/y/z axes (1 = original). Position is in world units (+x right, +y up, +z toward the camera at the default view); " +
        "position_px moves it on screen in layer pixels (+x right, +y DOWN) instead. The layer grows when the object moves or turns past its edge; nothing is cropped.";

    private static IEnumerable<JsonObject> Model3DToolDefinitions()
    {
        var vec3 = (string what) => new JsonObject
        {
            ["type"] = "object",
            ["description"] = what + " Give only the axes to change.",
            ["properties"] = new JsonObject { ["x"] = new JsonObject { ["type"] = "number" }, ["y"] = new JsonObject { ["type"] = "number" }, ["z"] = new JsonObject { ["type"] = "number" } },
        };
        yield return Tool(GetModelLayerTool,
            "Read a 3D object layer of the open document (get_document lists them with model3d: true): its size and place on the canvas, the model (name, source kind), the pivot it turns around, " +
            "pixels per world unit, the camera/light it is drawn with, and its transform in every frame (runs of equal frames merged). " + ModelSpace + " Doesn't change anything.",
            new JsonObject { ["layer"] = Int("3D object layer index. Default: current layer.") });
        yield return Tool(SetModelTransformTool,
            "Turn, move and scale a 3D object layer per frame; the layer is redrawn from the model (no pixel editing). One undo step. Each entry of `keys` sets the given values at `frame` " +
            "(or every frame from `from` to `to`); values not given keep that frame's current value. With `interpolate` the frames between two consecutive entries are filled in " +
            "smoothly (linear, or `ease`), e.g. a turntable: keys [{frame:0, rotation:{y:0}}, {frame:7, rotation:{y:315}}] with interpolate over 8 frames. " +
            "`relative` adds rotation/position and multiplies scale onto the current values instead. Add frames first with add_frame when you need more. " + ModelSpace +
            " Check the result with get_image.",
            new JsonObject
            {
                ["layer"] = Int("3D object layer index. Default: current layer."),
                ["keys"] = new JsonObject
                {
                    ["type"] = "array",
                    ["description"] = "Values per frame, in frame order.",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject
                        {
                            ["frame"] = Int("Frame index.", 0),
                            ["from"] = Int("First frame of a range (instead of frame).", 0),
                            ["to"] = Int("Last frame of a range (inclusive).", 0),
                            ["rotation"] = vec3("Rotation in degrees."),
                            ["scale"] = vec3("Scale per model axis (or give `uniform`)."),
                            ["uniform"] = Num("Same scale on all three axes.", ModelTransform.MinScale, ModelTransform.MaxScale),
                            ["position"] = vec3("Position in world units."),
                            ["position_px"] = new JsonObject
                            {
                                ["type"] = "object",
                                ["description"] = "Position as an on-screen offset from the rest place in layer pixels (+x right, +y down); keeps the depth. Give x and y.",
                                ["properties"] = new JsonObject { ["x"] = new JsonObject { ["type"] = "number" }, ["y"] = new JsonObject { ["type"] = "number" } },
                            },
                        },
                    },
                },
                ["interpolate"] = Bool("Fill the frames between consecutive keys."),
                ["ease"] = Enum("Shape of the filled-in change (interpolate).", "linear", "ease_in", "ease_out", "ease_in_out"),
                ["relative"] = Bool("Add to (rotation, position) / multiply (scale) the current values."),
            },
            "keys");
        yield return Tool(SetModelPivotTool,
            "Move the point a 3D object layer turns and scales around (world units from the model's center; {0,0,0} = center, e.g. y = -half height = its feet). " +
            "The object stays where it is in every frame. One undo step.",
            new JsonObject
            {
                ["layer"] = Int("3D object layer index. Default: current layer."),
                ["pivot"] = vec3("New pivot offset from the model center in world units."),
            },
            "pivot");
        yield return Tool(AddModelLayerTool,
            "Add a 3D model file (glb, gltf, obj, fbx, …) as a new 3D object layer above the current layer: every frame starts unturned, drawn at the given pixel size. " +
            "The model file is stored inside the project. One undo step. Then turn it per frame with set_model_transform.",
            new JsonObject
            {
                ["path"] = Str("Model file path."),
                ["width"] = Int("Layer width in pixels (default 64).", 8, 512),
                ["height"] = Int("Layer height in pixels (default 64).", 8, 512),
                ["name"] = Str("Layer name (default: the file name)."),
            },
            "path");
    }

    // ───────────── 인자 ─────────────

    /// <summary>3D 오브젝트 레이어 인자(없으면 현재 레이어).</summary>
    private (int Index, Layer Layer) ModelLayerArg(SpriteProject p, JsonObject? a)
    {
        int index = LayerIndex(a);
        var layer = p.Layers[index];
        if (!layer.IsModel) throw new ToolError(UiStrings.FormatAi_Model3D_NotModel(index: index, name: layer.Name));
        return (index, layer);
    }

    private static JsonArray Vec(Vector3 v) => new(Round(v.X), Round(v.Y), Round(v.Z));

    // ───────────── 읽기 ─────────────

    private JsonObject GetModelLayer(JsonObject? a)
    {
        var p = _editor.RequireProject();
        var (index, layer) = ModelLayerArg(p, a);
        var model = layer.Model!;
        var axes = model.ScreenAxes(layer.PartSize);
        var r = model.Render;
        var o = new JsonObject
        {
            ["layer"] = index, ["name"] = layer.Name, ["locked"] = p.IsLayerLocked(index),
            ["width"] = layer.PartSize.Width, ["height"] = layer.PartSize.Height, ["x"] = layer.PartOffset.X, ["y"] = layer.PartOffset.Y,
            ["model"] = new JsonObject { ["name"] = model.Source.Name, ["source"] = model.Source.Kind.ToString().ToLowerInvariant() },
            ["pivot"] = Vec(model.Pivot),
            ["model_size"] = Vec(model.Fit.Max - model.Fit.Min),
            ["pixels_per_unit"] = Round(axes.PixelsPerUnit),
            ["camera"] = new JsonObject { ["yaw"] = r.Yaw, ["pitch"] = r.Pitch, ["projection"] = r.Projection.ToString().ToLowerInvariant() },
            ["light"] = new JsonObject { ["yaw"] = r.LightYaw, ["pitch"] = r.LightPitch, ["mode"] = r.LightMode.ToString().ToLowerInvariant() },
        };
        // 같은 변형이 이어지는 프레임은 묶어서
        var runs = new JsonArray();
        var transforms = p.GetModelTransforms(layer);
        for (int f = 0; f < transforms.Length;)
        {
            int end = f;
            while (end + 1 < transforms.Length && transforms[end + 1] == transforms[f]) end++;
            var t = transforms[f];
            var run = new JsonObject { ["from"] = f, ["to"] = end, ["rotation"] = Vec(t.Rotation) };
            if (t.Scale != Vector3.One) run["scale"] = Vec(t.Scale);
            if (t.Position != Vector3.Zero)
            {
                run["position"] = Vec(t.Position);
                var px = model.ProjectPivot(t, layer.PartSize) - model.ProjectPivot(ModelTransform.Identity, layer.PartSize);
                run["position_px"] = new JsonArray(Round(px.X), Round(px.Y));
            }
            if (p.GetCel(index, f) is null) run["hidden"] = true;
            runs.Add(run);
            f = end + 1;
        }
        o["frames"] = runs;
        o["space"] = ModelSpace;
        return TextResult(o.ToJsonString(JsonOptions));
    }

    // ───────────── 고치기 ─────────────

    private JsonObject SetModelTransform(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var (index, layer) = ModelLayerArg(p, a);
        AiEditorCommands.RequireUnlocked(p, index);
        var model = layer.Model!;
        var size = layer.PartSize;
        bool relative = OptBool(a, "relative") == true, interpolate = OptBool(a, "interpolate") == true;
        var ease = OptEnum(a, "ease", "linear", "ease_in", "ease_out", "ease_in_out") switch
        {
            "ease_in" => Chickxel.Core.Animation.AnimEase.EaseIn,
            "ease_out" => Chickxel.Core.Animation.AnimEase.EaseOut,
            "ease_in_out" => Chickxel.Core.Animation.AnimEase.EaseInOut,
            _ => Chickxel.Core.Animation.AnimEase.Linear,
        };
        var axes = model.ScreenAxes(size);
        var current = p.GetModelTransforms(layer);
        int count = current.Length;
        // 항목마다 (프레임 목록, 그 프레임의 새 변형) — 주지 않은 값은 그 프레임 값 그대로
        var keys = ReqArray(a, "keys");
        if (keys.Count == 0) throw new ToolError(UiStrings.Ai_Animation_NoKeys);
        var result = (ModelTransform[])current.Clone();
        var anchors = new List<(int Frame, ModelTransform Transform)>();
        foreach (var node in keys)
        {
            if (node is not JsonObject k) throw new ToolError(UiStrings.FormatAi_VectorArg(key: "keys"));
            int from, to;
            if (OptInt(k, "frame") is { } single)
            {
                if (single < 0 || single >= count) throw new ToolError(UiStrings.FormatAi_Model3D_BadFrame(frame: single, count: count));
                from = to = single;
            }
            else
            {
                from = ReqInt(k, "from", 0, count - 1);
                to = OptInt(k, "to", from, count - 1) ?? from;
            }
            var (rx, ry, rz) = VecArg(k, "rotation", 100000);
            var (sx, sy, sz) = VecArg(k, "scale", ModelTransform.MaxScale);
            float? uniform = OptFloat(k, "uniform", ModelTransform.MinScale, ModelTransform.MaxScale);
            var (wx, wy, wz) = VecArg(k, "position", 100000);
            Vector2? screen = null;
            if (Arg(k, "position_px") is { } sp)
            {
                if (sp is not JsonObject so) throw new ToolError(UiStrings.FormatAi_VectorArg(key: "position_px"));
                screen = new Vector2(OptFloat(so, "x", -100000, 100000) ?? 0, OptFloat(so, "y", -100000, 100000) ?? 0);
            }
            for (int f = from; f <= to; f++)
            {
                var t = current[f];
                var rot = t.Rotation;
                var scale = t.Scale;
                var pos = t.Position;
                if (relative)
                {
                    rot += new Vector3(rx ?? 0, ry ?? 0, rz ?? 0);
                    scale *= uniform is { } u ? new Vector3(u) : new Vector3(sx ?? 1, sy ?? 1, sz ?? 1);
                    pos += new Vector3(wx ?? 0, wy ?? 0, wz ?? 0);
                    if (screen is { } s) pos += (axes.Right * s.X - axes.Up * s.Y) / axes.PixelsPerUnit;
                }
                else
                {
                    rot = new Vector3(rx ?? rot.X, ry ?? rot.Y, rz ?? rot.Z);
                    scale = uniform is { } u ? new Vector3(u) : new Vector3(sx ?? scale.X, sy ?? scale.Y, sz ?? scale.Z);
                    pos = new Vector3(wx ?? pos.X, wy ?? pos.Y, wz ?? pos.Z);
                    if (screen is { } s)
                    {
                        // 화면 평면 성분은 바꾸고 깊이(카메라 쪽) 성분은 그대로
                        float depth = Vector3.Dot(pos, axes.Back);
                        pos = (axes.Right * s.X - axes.Up * s.Y) / axes.PixelsPerUnit + axes.Back * depth;
                    }
                }
                result[f] = new ModelTransform(pos, rot, scale);
            }
            anchors.Add((from, result[from]));
            if (to != from) anchors.Add((to, result[to]));
        }
        // 이어 채우기: 차례로 이웃한 두 키 사이 프레임(각도는 넣은 값 그대로 이어서 — 360을 넘는 바퀴도)
        if (interpolate)
        {
            anchors.Sort((x, y) => x.Frame.CompareTo(y.Frame));
            for (int i = 0; i + 1 < anchors.Count; i++)
            {
                var (fa, ta) = anchors[i];
                var (fb, tb) = anchors[i + 1];
                for (int f = fa + 1; f < fb; f++)
                {
                    float t = (float)Chickxel.Core.Animation.AnimTrack.Ease(ease, (f - fa) / (double)(fb - fa));
                    result[f] = new ModelTransform(Vector3.Lerp(ta.Position, tb.Position, t), Vector3.Lerp(ta.Rotation, tb.Rotation, t), Vector3.Lerp(ta.Scale, tb.Scale, t));
                }
            }
        }
        var changes = Enumerable.Range(0, count).Where(f => result[f] != current[f]).Select(f => (f, result[f])).ToList();
        if (changes.Count == 0) return TextResult($"{tool}: nothing changed.");
        p.Edit(AiEditorCommands.Label(tool), ProjectChange.Layers | ProjectChange.Pixels,
            () => p.SetModelTransformsFitted(layer, changes, Ctx.CurrentFrame, AiEditorCommands.Label(tool)));
        Ctx.SetCurrentLayer(p.IndexOf(layer));
        return TextResult($"{tool}: layer {p.IndexOf(layer)} \"{layer.Name}\" changed in {changes.Count} frame(s) ({string.Join(", ", Runs(changes.Select(c => c.f)))}); " +
            $"layer is now {layer.PartSize.Width}x{layer.PartSize.Height} at ({layer.PartOffset.X},{layer.PartOffset.Y}). Look at it with get_image.");
    }

    /// <summary>프레임 번호 목록을 "0-3, 5"처럼.</summary>
    private static IEnumerable<string> Runs(IEnumerable<int> frames)
    {
        int start = -1, last = -1;
        foreach (int f in frames)
        {
            if (start >= 0 && f == last + 1)
            {
                last = f;
                continue;
            }
            if (start >= 0) yield return start == last ? $"{start}" : $"{start}-{last}";
            start = last = f;
        }
        if (start >= 0) yield return start == last ? $"{start}" : $"{start}-{last}";
    }

    private JsonObject SetModelPivot(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var (index, layer) = ModelLayerArg(p, a);
        AiEditorCommands.RequireUnlocked(p, index);
        var old = layer.Model!.Pivot;
        var (x, y, z) = VecArg(a, "pivot", 100000);
        var pivot = new Vector3(x ?? old.X, y ?? old.Y, z ?? old.Z);
        p.Edit(AiEditorCommands.Label(tool), ProjectChange.Layers | ProjectChange.Pixels, () => p.SetModelPivot(layer, pivot));
        Ctx.SetCurrentLayer(index);
        return TextResult($"{tool}: layer {index} \"{layer.Name}\" pivot = ({Round(pivot.X)}, {Round(pivot.Y)}, {Round(pivot.Z)}).");
    }

    private JsonObject AddModelLayer(string tool, JsonObject? a)
    {
        var p = _editor.BeginMutation();
        var path = ReqString(a, "path").Trim();
        if (!File.Exists(path)) throw new ToolError(UiStrings.FormatAi_Animation_NoFile(path: path));
        int width = OptInt(a, "width", 8, 512) ?? 64, height = OptInt(a, "height", 8, 512) ?? 64;
        var name = OptString(a, "name")?.Trim();
        ModelObject model;
        PixelImage image;
        var size = new Size(width, height);
        try
        {
            model = ModelObject.Create(ModelSource.FromFile(path), new ModelRenderSettings { Width = width, Height = height });
            image = model.RenderFrame(ModelTransform.Identity, size);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or FormatException)
        {
            throw new ToolError(UiStrings.FormatAi_Animation_CantRead(path: path) + " " + ex.Message);
        }
        int at = Ctx.CurrentLayer + 1;
        var layer = p.Edit<Layer>(AiEditorCommands.Label(tool), ProjectChange.Layers | ProjectChange.Pixels,
            () => p.AddModelLayer(model, size, image, string.IsNullOrEmpty(name) ? null : name, index: at));
        int index = p.IndexOf(layer);
        Ctx.SetCurrentLayer(index);
        return TextResult(string.Format(CultureInfo.InvariantCulture, "{0}: added 3D object layer {1} \"{2}\" ({3}x{4}) for {5} frame(s).", tool, index, layer.Name, width, height, p.Frames.Count));
    }
}
