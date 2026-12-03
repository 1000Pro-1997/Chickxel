using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.Model;
using Chickxel.Core.Pixelate;
using Chickxel.Core.Scene3D;

namespace Chickxel.App.Ai;

/// <summary>
/// 3D 모델 탭 도구(그 탭의 AI 칸 — <see cref="McpScope.ModelMaker"/> — 에서만 보임): 탭 상태 읽기, AI가 쓴 OBJ 메시 + 재질 색을 검사해 사용자 폴더
/// (<see cref="AiModelsFolder"/>)에 OBJ·MTL로 저장하고 탭에 불러오기(사용자가 그 파일을 연 것과 같음), 원본·픽셀 결과 그려 보기, 보기(카메라·빛·크기) 바꾸기.
/// OBJ 검사는 줄 번호를 붙인 오류(하나라도 있으면 아무것도 바꾸지 않음)와 주의(열린 모서리·감는 방향이 어긋난 면·안팎이 뒤집힌 덩어리·볼록하지 않은 면 등)를 돌려준다.
/// 면 법선은 기본으로 면마다 계산해 넣어(<c>shading = "flat"</c>) 픽셀 아트에 맞는 각진 명암이 되게 한다(넣지 않으면 그리기가 꼭짓점마다 매끈한 법선을 만듦).
/// </summary>
public sealed partial class PixelTools
{
    private const string GetModelStateTool = "get_model_maker_state";
    private const string SetModelTool = "set_model_maker_model";
    private const string RenderModelTool = "render_model_maker_preview";
    private const string SetModelViewTool = "set_model_maker_view";

    /// <summary>AI가 만드는 모델의 삼각형 수 한도(넘으면 오류 — <see cref="AiCli.ModelMakerSystemPrompt"/>와 맞춤).</summary>
    public const int ModelTriangleLimit = 4000;
    /// <summary>이보다 많으면 주의(픽셀 결과에 보이지 않는 잔 면).</summary>
    private const int ModelTriangleWarn = 2000;
    /// <summary>OBJ 글 최대 길이(문자).</summary>
    private const int MaxObjLength = 400_000;
    /// <summary>재질 수 최대.</summary>
    private const int MaxModelMaterials = 32;
    /// <summary>오류·주의 줄을 몇 개까지 보일지(나머지는 수만).</summary>
    private const int MaxModelNotes = 30;
    /// <summary>그려 보기의 원본 칸 긴 변.</summary>
    private const int ModelPreviewSide = 256;
    /// <summary>OBJ 머리에 적는 표시: 이 파일의 <c>vn</c>은 도구가 면마다 넣은 것(상태 읽기에서 빼고 돌려줌).</summary>
    private const string FlatNormalsMark = "# chickxel: flat normals added per face";

    /// <summary>3D 모델 탭 도구(그 AI 칸에서만 — 채팅·외부 연결에는 보이지 않음).</summary>
    public static readonly IReadOnlySet<string> ModelMakerTools = new HashSet<string>([GetModelStateTool, SetModelTool, RenderModelTool, SetModelViewTool], StringComparer.Ordinal);

    /// <summary>3D 모델 AI 칸(<see cref="McpScope.ModelMaker"/>)이 쓸 수 있는 도구: 3D 모델 탭 도구와 열린 그림 보기(참고 그림 — 문서는 고치지 않음).</summary>
    public static readonly IReadOnlySet<string> ModelMakerScopeTools = new HashSet<string>([.. ModelMakerTools, "get_document", "get_image", "get_pixels"], StringComparer.Ordinal);

    /// <summary>AI가 만든 모델을 저장하는 폴더(앱 폴더의 <c>AI Models/&lt;이름&gt;/</c> — 사용자가 다시 열거나 다른 앱에서 쓸 수 있음).</summary>
    internal static string AiModelsFolder => Path.Combine(Platform.AppFolder, "AI Models");

    private static IEnumerable<JsonObject> ModelMakerToolDefinitions()
    {
        yield return Tool(GetModelStateTool,
            "Read the 3D Model tab: whether a model is loaded, its name, source (\"ai\" = made with set_model_maker_model, \"file\" = a file the user opened, \"app\" = a scene from another Chickxel tool), " +
            "file path, triangle and vertex counts, materials with their colors, the base colors in use, bounds (min, max, size; +Y up, front faces +Z), " +
            "and for an AI-made model its OBJ text, materials and shading so you can edit it. Also the output (pixel size, color count, outline), frames (still/turntable), " +
            "camera (yaw, pitch, roll, projection, zoom) and light (yaw, pitch, back, ambient, strength, shade steps). Doesn't change anything.",
            new JsonObject());
        yield return Tool(SetModelTool,
            "Build the model yourself and load it into the 3D Model tab, replacing the current model (the user's camera, light, size and presets stay). " +
            "`obj` is a Wavefront OBJ: `v x y z` vertices, `f a b c ...` faces with 1-based vertex indices (negative = relative), `usemtl <material>` before faces, optional `o`/`g` part names and # comments. " +
            "+Y is up, the front faces +Z, +X is the picture's right. Faces with more than 3 corners must be flat and convex. Wind faces counter-clockwise seen from outside; keep every part a closed solid. " +
            $"At most {ModelTriangleLimit} triangles (aim for 50-800). `materials` maps every material name used by usemtl to its base color \"#RRGGBB\". " +
            "If the OBJ has errors nothing changes and every error comes back with its line number; fix them and call again. On success it returns the triangle count, bounds, " +
            "triangles per material and warnings (open edges, faces wound against their neighbors, inside-out parts, concave or degenerate faces) to fix. " +
            "The files are saved as <name>.obj and <name>.mtl in the user's \"AI Models\" folder (the same name updates the same model). Then look at it with render_model_maker_preview.",
            new JsonObject
            {
                ["obj"] = Str("Complete OBJ text (v, f, usemtl, optional o/g and # comments; no mtllib, vn or vt needed)."),
                ["materials"] = new JsonObject
                {
                    ["type"] = "object",
                    ["additionalProperties"] = new JsonObject { ["type"] = "string" },
                    ["description"] = "Material name (no spaces) -> base color \"#RRGGBB\" (or \"#RRGGBBAA\" for see-through). Every usemtl name must be here.",
                },
                ["name"] = Str("Short model name in the user's language (file and folder name). Default \"model\"."),
                ["shading"] = Enum("flat (default): one normal per face, crisp facets for pixel art. smooth: normals averaged over shared vertices (round organic shapes).", "flat", "smooth"),
            },
            "obj", "materials");
        yield return Tool(RenderModelTool,
            "Look at the model in the 3D Model tab: returns two PNGs, first the smooth view of the model, then the pixel result exactly as it will be imported (output size, colors, outline; " +
            "enlarged with nearest neighbor; the light gray checkerboard is transparent background). Uses the tab's current camera, light and frame. Doesn't change anything.",
            new JsonObject());
        yield return Tool(SetModelViewTool,
            "Change how the 3D Model tab looks at the model (only when the user asks, or when the current view hides what matters). Only the given values change. " +
            "yaw rotates the camera around the model (positive shows its right, +X, side), pitch looks from above (positive), zoom 100 = fit. " +
            "Light yaw/pitch are relative to the camera (positive yaw = from the right, positive pitch = from above). Returns the new view; then render_model_maker_preview.",
            new JsonObject
            {
                ["yaw"] = Num("Camera yaw in degrees (-360 to 360).", -360, 360),
                ["pitch"] = Num("Camera pitch in degrees (-90 to 90).", -90, 90),
                ["roll"] = Num("Camera roll in degrees (-180 to 180).", -180, 180),
                ["zoom"] = Num("Zoom in percent (10 to 1000, 100 = the model fits).", 10, 1000),
                ["projection"] = Enum("Camera projection.", "orthographic", "perspective"),
                ["light_yaw"] = Num("Light yaw in degrees relative to the camera (-90 to 90).", -90, 90),
                ["light_pitch"] = Num("Light pitch in degrees (-90 to 90).", -90, 90),
                ["light_back"] = Bool("Put the light behind the model (rim light)."),
                ["ambient"] = Num("Ambient light in percent (0 to 100): brightness of faces turned away from the light.", 0, 100),
                ["light_strength"] = Num("Light strength in percent (0 to 200).", 0, 200),
                ["shade_steps"] = Int("Brightness steps (0 = smooth, 2-16 = cel shading).", 0, 16),
                ["width"] = Int("Output width in pixels (8 to 512).", 8, 512),
                ["height"] = Int("Output height in pixels (8 to 512).", 8, 512),
            });
    }

    private static JsonObject Num(string description, double minimum, double maximum)
        => new() { ["type"] = "number", ["description"] = description, ["minimum"] = minimum, ["maximum"] = maximum };

    /// <summary>열린 '3D 모델' 탭(맡겨 연 3D 모델 가져오기 — 탭 안이든 따로 뜬 창이든). 없으면 도구 오류.</summary>
    private ModelImportDialog RequireModelMaker()
        => _host is MainForm main && main.WorkspaceTool(MainForm.Workspace.ModelImport) is ModelImportDialog dlg
            ? dlg
            : throw new ToolError(UiStrings.Ai_ModelMaker_Closed);

    // ───────────── 상태 ─────────────

    private JsonObject GetModelMakerState()
    {
        var dlg = RequireModelMaker();
        var o = new JsonObject { ["loaded"] = dlg.HasModel };
        if (dlg.LoadedScene is { } scene)
        {
            string? path = dlg.ModelPath;
            bool ai = path is not null && IsAiModel(path);
            o["name"] = dlg.ModelName;
            o["source"] = ai ? "ai" : path is not null ? "file" : "app";
            if (path is not null) o["file"] = path;
            o["triangles"] = Triangles(scene);
            o["vertices"] = scene.Meshes.Sum(m => m.Primitives.Sum(p => p.Positions.Length));
            o["materials"] = new JsonArray([.. scene.Materials.Select(m => (JsonNode)new JsonObject { ["name"] = m.Name, ["color"] = LinearHex(m.BaseColor) })]);
            var used = ModelColors.Used(scene);
            o["base_colors"] = new JsonArray([.. used.Take(16).Select(c => (JsonNode?)c.ToHex())]);
            if (dlg.ChangedColors > 0) o["recolored_in_tab"] = dlg.ChangedColors;
            if (scene.Animations.Count > 0) o["animations"] = scene.Animations.Count;
            var poses = ModelFrames.Pose(scene, ModelFrames.Plan(scene, new ModelFrameOptions()));
            o["bounds"] = BoundsJson(ModelFrames.Fit(poses));
            if (ai) AddAiSource(o, path!);
        }
        var r = dlg.RenderSettings;
        var f = dlg.FrameOptions;
        o["output"] = new JsonObject
        {
            ["width"] = r.Width,
            ["height"] = r.Height,
            ["colors"] = r.Colors,
            ["outline"] = r.HasOutline,
        };
        o["frames"] = new JsonObject
        {
            ["mode"] = f.Mode.ToString().ToLowerInvariant(),
            ["turntable_frames"] = f.TurntableFrames,
        };
        o["camera"] = new JsonObject
        {
            ["yaw"] = r.Yaw,
            ["pitch"] = r.Pitch,
            ["roll"] = r.Roll,
            ["projection"] = r.Projection == ModelProjection.Perspective ? "perspective" : "orthographic",
            ["zoom"] = Math.Round(r.Zoom * 100),
        };
        o["light"] = new JsonObject
        {
            ["yaw"] = r.LightYaw,
            ["pitch"] = r.LightPitch,
            ["back"] = r.LightBack,
            ["ambient"] = Math.Round(r.Ambient * 100),
            ["strength"] = Math.Round(r.LightStrength * 100),
            ["shade_steps"] = r.ShadeSteps,
        };
        return TextResult(o.ToJsonString(JsonOptions));
    }

    /// <summary>AI가 만든 모델이면 그 OBJ(도구가 넣은 면 법선은 빼고 — AI가 보낸 모양 그대로)·재질 색·명암 방식을 붙인다.</summary>
    private static void AddAiSource(JsonObject o, string objPath)
    {
        try
        {
            var lines = File.ReadAllLines(objPath);
            bool flat = lines.Any(l => l.Trim() == FlatNormalsMark);
            var obj = new StringBuilder();
            foreach (var line in lines)
            {
                var t = line.Trim();
                if (t.StartsWith('#') || t.StartsWith("mtllib", StringComparison.Ordinal)) continue;
                if (flat && t.StartsWith("vn ", StringComparison.Ordinal)) continue;
                obj.Append(flat && t.StartsWith("f ", StringComparison.Ordinal) ? WithoutNormals(t) : t).Append('\n');
            }
            o["shading"] = flat ? "flat" : "smooth";
            o["obj"] = obj.ToString();
            var mtl = Path.ChangeExtension(objPath, ".mtl");
            if (File.Exists(mtl)) o["material_colors"] = MaterialColors(File.ReadAllLines(mtl));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            o["obj_error"] = e.Message;
        }
    }

    /// <summary>면 줄의 법선 번호를 뺀다("1//4" → "1", "1/2/4" → "1/2").</summary>
    private static string WithoutNormals(string face)
    {
        var parts = face.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 1; i < parts.Length; i++)
        {
            var bits = parts[i].Split('/');
            parts[i] = bits.Length < 3 ? parts[i] : bits[1].Length > 0 ? bits[0] + "/" + bits[1] : bits[0];
        }
        return string.Join(' ', parts);
    }

    /// <summary>MTL 줄 → { 재질 이름: "#RRGGBB" }(Kd는 선형이라 sRGB로 바꿈, 불투명도 d가 1보다 작으면 알파까지).</summary>
    private static JsonObject MaterialColors(string[] mtl)
    {
        var colors = new JsonObject();
        string? name = null;
        Vector3 kd = new(0.8f);
        float alpha = 1;
        void Flush()
        {
            if (name is not null) colors[name] = LinearHex(new Vector4(kd, alpha));
        }
        foreach (var raw in mtl)
        {
            var parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            if (parts[0] == "newmtl" && parts.Length > 1)
            {
                Flush();
                name = parts[1];
                kd = new Vector3(0.8f);
                alpha = 1;
            }
            else if (parts[0] == "Kd" && parts.Length >= 4
                     && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float r)
                     && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float g)
                     && float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float b))
                kd = new Vector3(r, g, b);
            else if (parts[0] == "d" && parts.Length >= 2 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float d))
                alpha = Math.Clamp(d, 0, 1);
        }
        Flush();
        return colors;
    }

    private static bool IsAiModel(string path)
    {
        var root = Path.GetFullPath(AiModelsFolder) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(root, OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
    }

    private static int Triangles(ModelScene scene)
    {
        long n = 0;
        foreach (var node in scene.Nodes)
            if ((uint)node.Mesh < (uint)scene.Meshes.Count)
                foreach (var p in scene.Meshes[node.Mesh].Primitives) n += p.Indices.Length / 3;
        return (int)Math.Min(n, int.MaxValue);
    }

    private static JsonObject BoundsJson(ModelBounds b)
    {
        static JsonArray V(Vector3 v) => new(Round(v.X), Round(v.Y), Round(v.Z));
        return new JsonObject { ["min"] = V(b.Min), ["max"] = V(b.Max), ["size"] = V(b.Max - b.Min) };
    }

    private static double Round(float v) => Math.Round(v, 3);

    /// <summary>선형 색(재질 바탕 색) → "#RRGGBB"(알파가 1보다 작으면 "#RRGGBBAA").</summary>
    private static string LinearHex(Vector4 c)
    {
        static byte Srgb(float v)
        {
            v = Math.Clamp(float.IsFinite(v) ? v : 0, 0, 1);
            double s = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
            return (byte)Math.Clamp(Math.Round(s * 255), 0, 255);
        }
        return new Color32(Srgb(c.X), Srgb(c.Y), Srgb(c.Z), (byte)Math.Clamp(Math.Round(c.W * 255), 0, 255)).ToHex();
    }

    // ───────────── 모델 넣기 ─────────────

    private JsonObject SetModelMakerModel(JsonObject? a)
    {
        var dlg = RequireModelMaker();
        string obj = ReqString(a, "obj");
        var materials = Arg(a, "materials") as JsonObject ?? throw new ToolError(string.Format(CultureInfo.CurrentCulture, UiStrings.S_PixelTools_ReqIndex_6802669E97, "materials"));
        bool flat = (OptEnum(a, "shading", "flat", "smooth") ?? "flat") == "flat";
        string name = SafeModelName(OptString(a, "name"));

        var check = ObjCheck.Run(obj, materials, flat);
        if (check.Errors.Count > 0)
            return TextResult(UiStrings.Ai_ModelMaker_Invalid + "\n" + Notes(check.Errors) + (check.Warnings.Count > 0 ? "\nwarnings:\n" + Notes(check.Warnings) : ""), isError: true);

        string dir = ModelFolder(name, dlg.ModelPath);
        string fileName = Path.GetFileName(dir);
        string objPath = Path.Combine(dir, fileName + ".obj");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, fileName + ".mtl"), check.Mtl(name));
            File.WriteAllText(objPath, check.Obj(name, fileName + ".mtl"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ToolError(UiStrings.FormatAi_ModelMaker_SaveFailed(message: e.Message));
        }
        ModelScene scene;
        try
        {
            scene = ModelLoader.Load(objPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            throw new ToolError(UiStrings.FormatAi_ModelMaker_LoadFailed(message: e.Message));
        }
        dlg.ShowAiModel(objPath, scene);

        var stats = new JsonObject
        {
            ["file"] = objPath,
            ["triangles"] = check.TriangleCount,
            ["vertices"] = check.VertexCount,
            ["bounds"] = BoundsJson(check.Bounds),
            ["triangles_per_material"] = new JsonObject([.. check.MaterialTriangles.Select(p => KeyValuePair.Create(p.Key, (JsonNode?)p.Value))]),
            ["open_edges"] = check.OpenEdges,
            ["edges_wound_against_neighbor"] = check.FlippedEdges,
            ["inside_out_parts"] = check.InsideOutParts,
        };
        var text = UiStrings.FormatAi_ModelMaker_Loaded(name: fileName, triangles: check.TriangleCount) + "\n" + stats.ToJsonString(JsonOptions);
        if (check.Warnings.Count > 0) text += "\nwarnings:\n" + Notes(check.Warnings);
        return TextResult(text);
    }

    /// <summary>오류·주의 줄(앞 <see cref="MaxModelNotes"/>개, 나머지는 수).</summary>
    private static string Notes(List<string> notes)
        => string.Join("\n", notes.Take(MaxModelNotes).Select(n => "- " + n))
           + (notes.Count > MaxModelNotes ? string.Create(CultureInfo.InvariantCulture, $"\n- ... and {notes.Count - MaxModelNotes} more") : "");

    /// <summary>파일·폴더 이름으로 쓸 모델 이름(못 쓰는 글자는 _, 앞뒤 빈칸·점 없앰, 40자까지, 비면 "model").</summary>
    private static string SafeModelName(string? name)
    {
        var bad = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':', '*', '?', '"', '<', '>', '|']).ToHashSet();
        var s = new string([.. (name ?? "").Trim().Select(c => bad.Contains(c) || char.IsControl(c) ? '_' : c)]).Trim().Trim('.').Trim();
        if (s.Length > 40) s = s[..40].Trim();
        return s.Length == 0 ? "model" : s;
    }

    /// <summary>
    /// 모델을 저장할 폴더: <c>AI Models/&lt;이름&gt;</c>. 같은 이름의 폴더가 이미 있으면 지금 탭에 열린 모델이 그 폴더의 것일 때만 덮어쓰고(같은 모델을 고침),
    /// 아니면 "이름 2", "이름 3"…으로 새 폴더(사용자가 전에 만든 모델을 지우지 않게).
    /// </summary>
    private static string ModelFolder(string name, string? currentPath)
    {
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        string? current = currentPath is null ? null : Path.GetDirectoryName(Path.GetFullPath(currentPath));
        for (int n = 1; ; n++)
        {
            var dir = Path.GetFullPath(Path.Combine(AiModelsFolder, n == 1 ? name : string.Create(CultureInfo.InvariantCulture, $"{name} {n}")));
            if (!Directory.Exists(dir) || string.Equals(dir, current, comparison)) return dir;
        }
    }

    // ───────────── 그려 보기·보기 바꾸기 ─────────────

    private async Task<JsonObject> RenderModelMakerPreviewAsync(JsonObject? a)
    {
        _ = a;
        var dlg = RequireModelMaker();
        if (!dlg.HasModel) throw new ToolError(UiStrings.Ai_ModelMaker_NoModel);
        var (original, pixel, view) = await dlg.RenderForAiAsync(ModelPreviewSide);
        var colors = pixel.Pixels.Where(c => c.A > 0).Distinct().Count();
        var text = UiStrings.FormatAi_ModelMaker_Preview(width: pixel.Width, height: pixel.Height, colors: colors)
                   + "\n" + string.Create(CultureInfo.InvariantCulture, $"view: yaw {view.Yaw:0.#}, pitch {view.Pitch:0.#}, light yaw {view.LightYaw:0.#}, light pitch {view.LightPitch:0.#}");
        var (smooth, _) = Enlarge(original, 1);
        var (result, zoom) = Enlarge(pixel, null);
        return new JsonObject
        {
            ["content"] = new JsonArray(
                new JsonObject { ["type"] = "text", ["text"] = "1) smooth view of the model:" },
                new JsonObject { ["type"] = "image", ["data"] = smooth, ["mimeType"] = "image/png" },
                new JsonObject { ["type"] = "text", ["text"] = $"2) pixel result ({zoom}):" },
                new JsonObject { ["type"] = "image", ["data"] = result, ["mimeType"] = "image/png" },
                new JsonObject { ["type"] = "text", ["text"] = text }),
            ["isError"] = false,
        };
    }

    private JsonObject SetModelMakerView(JsonObject? a)
    {
        var dlg = RequireModelMaker();
        var r = dlg.RenderSettings;
        float F(string key, float now, double min, double max) => OptNumber(a, key, min, max) is { } v ? (float)v : now;
        var look = r with
        {
            Yaw = F("yaw", r.Yaw, -360, 360),
            Pitch = F("pitch", r.Pitch, -90, 90),
            Roll = F("roll", r.Roll, -180, 180),
            Zoom = OptNumber(a, "zoom", 10, 1000) is { } zoom ? (float)(zoom / 100) : r.Zoom,
            Projection = OptEnum(a, "projection", "orthographic", "perspective") is { } p
                ? p == "perspective" ? ModelProjection.Perspective : ModelProjection.Orthographic
                : r.Projection,
            LightYaw = F("light_yaw", r.LightYaw, -90, 90),
            LightPitch = F("light_pitch", r.LightPitch, -90, 90),
            LightBack = OptBool(a, "light_back") ?? r.LightBack,
            Ambient = OptNumber(a, "ambient", 0, 100) is { } ambient ? (float)(ambient / 100) : r.Ambient,
            LightStrength = OptNumber(a, "light_strength", 0, 200) is { } strength ? (float)(strength / 100) : r.LightStrength,
            ShadeSteps = OptInt(a, "shade_steps", 0, 16) ?? r.ShadeSteps,
            Width = OptInt(a, "width", 8, 512) ?? r.Width,
            Height = OptInt(a, "height", 8, 512) ?? r.Height,
        };
        dlg.ApplyAiView(look);
        var now = dlg.RenderSettings;
        var view = new JsonObject
        {
            ["width"] = now.Width,
            ["height"] = now.Height,
            ["yaw"] = now.Yaw,
            ["pitch"] = now.Pitch,
            ["roll"] = now.Roll,
            ["projection"] = now.Projection == ModelProjection.Perspective ? "perspective" : "orthographic",
            ["zoom"] = Math.Round(now.Zoom * 100),
            ["light_yaw"] = now.LightYaw,
            ["light_pitch"] = now.LightPitch,
            ["light_back"] = now.LightBack,
            ["ambient"] = Math.Round(now.Ambient * 100),
            ["light_strength"] = Math.Round(now.LightStrength * 100),
            ["shade_steps"] = now.ShadeSteps,
        };
        return TextResult(UiStrings.Ai_ModelMaker_ViewSet + "\n" + view.ToJsonString(JsonOptions));
    }

    /// <summary>실수 인자(<paramref name="min"/>~<paramref name="max"/>, 없으면 null).</summary>
    private static double? OptNumber(JsonObject? a, string key, double min, double max)
    {
        if (Arg(a, key) is not { } n) return null;
        if (Number(n) is not double v || !double.IsFinite(v))
            throw new ToolError(string.Format(CultureInfo.CurrentCulture, UiStrings.S_PixelTools_OptInt_38C98D8657, key, Show(n)));
        if (v < min || v > max)
            throw new ToolError(string.Format(CultureInfo.CurrentCulture, UiStrings.S_PixelTools_OptInt_9BB1F7C63A, key, min, max, v));
        return v;
    }

    // ───────────── OBJ 검사 ─────────────

    /// <summary>
    /// AI가 쓴 OBJ 글 검사와 저장할 OBJ·MTL 만들기. 오류(줄 번호 — 하나라도 있으면 저장하지 않음): 모르는 재질·재질 없는 면·꼭짓점이 셋보다 적은 면·없는 꼭짓점 번호·
    /// 숫자가 아닌 좌표·삼각형 수 한도·잘못된 색. 주의: 넓이 없는 면·평평하지 않거나 오목한 면, 열린 모서리(한 면에만 쓰인 모서리 — 구멍),
    /// 이웃과 반대로 감긴 면(같은 방향으로 두 번 쓰인 모서리), 닫힌 덩어리인데 부피가 음수(안팎이 뒤집힘), 무시한 줄.
    /// 모서리는 꼭짓점 번호가 아니라 자리(1/10000 단위로 맞춤)로 이어 본다(면마다 따로 쓴 꼭짓점도 같은 모서리).
    /// <paramref name="flat"/>이면 법선이 없는 면마다 면 법선을 넣어 각진 명암이 되게 한다.
    /// </summary>
    private sealed class ObjCheck
    {
        public readonly List<string> Errors = [], Warnings = [];
        public int TriangleCount, VertexCount, OpenEdges, FlippedEdges, InsideOutParts;
        public ModelBounds Bounds = ModelBounds.Empty;
        public readonly SortedDictionary<string, int> MaterialTriangles = new(StringComparer.Ordinal);

        private readonly bool _flat;
        private readonly List<(string Name, Color32 Color)> _materials = [];
        private readonly List<Vector3> _positions = [];
        /// <summary>저장할 OBJ 본문 줄(머리·mtllib는 <see cref="Obj"/>가 붙임).</summary>
        private readonly List<string> _out = [];
        private int _texCount, _normalCount, _outNormals;
        /// <summary>AI가 쓴 법선 번호(0부터) → 저장할 OBJ의 법선 번호(1부터).</summary>
        private readonly List<int> _normalMap = [];
        /// <summary>면마다: 시작 줄, 덩어리 이름, 자리 번호들(같은 자리 = 같은 번호).</summary>
        private readonly List<(int Line, string Part, int[] Spots)> _faces = [];
        private readonly Dictionary<(long, long, long), int> _spotIds = [];
        private readonly List<Vector3> _spots = [];

        private ObjCheck(bool flat) => _flat = flat;

        public static ObjCheck Run(string obj, JsonObject materials, bool flat)
        {
            var c = new ObjCheck(flat);
            c.ReadMaterials(materials);
            if (obj.Length > MaxObjLength) c.Errors.Add(string.Create(CultureInfo.InvariantCulture, $"the OBJ is too long ({obj.Length} characters, at most {MaxObjLength})"));
            else c.Read(obj);
            if (c.Errors.Count == 0) c.CheckEdges();
            return c;
        }

        private void ReadMaterials(JsonObject materials)
        {
            if (materials.Count == 0) Errors.Add("materials is empty: give every usemtl name a \"#RRGGBB\" color");
            if (materials.Count > MaxModelMaterials) Errors.Add(string.Create(CultureInfo.InvariantCulture, $"too many materials ({materials.Count}, at most {MaxModelMaterials})"));
            foreach (var (name, node) in materials)
            {
                if (name.Length == 0 || name.Any(char.IsWhiteSpace) || name.Any(char.IsControl))
                {
                    Errors.Add($"material name \"{name}\" must not be empty or contain spaces");
                    continue;
                }
                if (node is not JsonValue v || !v.TryGetValue(out string? hex) || !Color32.TryParseHex(hex.Trim(), out var color))
                {
                    Errors.Add($"material \"{name}\": color must be \"#RRGGBB\" or \"#RRGGBBAA\", got {node?.ToJsonString() ?? "null"}");
                    continue;
                }
                _materials.Add((name, color));
            }
        }

        private void Read(string obj)
        {
            string? material = null;
            string part = "";
            int lineNo = 0;
            var refs = new List<(int V, int T, int N)>(8);
            foreach (var raw in obj.Split('\n'))
            {
                lineNo++;
                var line = raw.Trim();
                if (line.Length == 0) continue;
                if (line[0] == '#')
                {
                    _out.Add(line);
                    continue;
                }
                var tokens = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                var key = tokens[0];
                switch (key)
                {
                    case "v":
                    {
                        if (!Floats(tokens, out var nums) || nums.Length is not (3 or 6 or 4 or 7))
                        {
                            Errors.Add($"line {lineNo}: a vertex needs three numbers \"v x y z\" (optionally followed by r g b 0-1): {line}");
                            _positions.Add(Vector3.Zero);
                            continue;
                        }
                        var p = new Vector3(nums[0], nums[1], nums[2]);
                        _positions.Add(p);
                        Bounds = Bounds.Union(new ModelBounds(p, p));
                        _out.Add(line);
                        break;
                    }
                    case "vt":
                        if (!Floats(tokens, out var uv) || uv.Length < 1) Errors.Add($"line {lineNo}: vt needs numbers: {line}");
                        _texCount++;
                        _out.Add(line);
                        break;
                    case "vn":
                        if (!Floats(tokens, out var normal) || normal.Length < 3) Errors.Add($"line {lineNo}: vn needs three numbers: {line}");
                        _normalCount++;
                        _normalMap.Add(++_outNormals);
                        _out.Add(line);
                        break;
                    case "f":
                    {
                        refs.Clear();
                        bool ok = true;
                        for (int i = 1; i < tokens.Length && ok; i++) ok = Ref(tokens[i], lineNo, refs);
                        if (!ok) continue;
                        if (refs.Count < 3)
                        {
                            Errors.Add($"line {lineNo}: a face needs at least 3 vertices: {line}");
                            continue;
                        }
                        if (material is null)
                        {
                            Errors.Add($"line {lineNo}: face before any usemtl (every face needs a material)");
                            continue;
                        }
                        Face(lineNo, part, material, refs);
                        break;
                    }
                    case "usemtl":
                    {
                        var name = line[6..].Trim();
                        if (!_materials.Any(m => m.Name == name))
                            Errors.Add($"line {lineNo}: unknown material \"{name}\" (materials: {string.Join(", ", _materials.Select(m => m.Name))})");
                        material = name;
                        _out.Add("usemtl " + name);
                        break;
                    }
                    case "o" or "g":
                        part = line[1..].Trim();
                        _out.Add(line);
                        break;
                    case "s":
                        _out.Add(line);
                        break;
                    case "mtllib":
                        Warnings.Add($"line {lineNo}: mtllib ignored (the materials come from `materials`)");
                        break;
                    default:
                        Warnings.Add($"line {lineNo}: \"{key}\" ignored (only v, f, usemtl, o, g, s, vn, vt and comments are read)");
                        break;
                }
            }
            if (TriangleCount == 0 && Errors.Count == 0) Errors.Add("the OBJ has no faces");
            if (TriangleCount > ModelTriangleLimit)
                Errors.Add(string.Create(CultureInfo.InvariantCulture, $"{TriangleCount} triangles, at most {ModelTriangleLimit}: simplify the model (aim for 50-800)"));
            else if (TriangleCount > ModelTriangleWarn)
                Warnings.Add(string.Create(CultureInfo.InvariantCulture, $"{TriangleCount} triangles: more than the pixel result can show; simplify (aim for 50-800)"));
            VertexCount = _positions.Count;
            foreach (var (name, _) in _materials)
                if (!MaterialTriangles.ContainsKey(name)) Warnings.Add($"material \"{name}\" is not used by any face");
        }

        private static bool Floats(string[] tokens, out float[] nums)
        {
            nums = new float[tokens.Length - 1];
            for (int i = 1; i < tokens.Length; i++)
                if (!float.TryParse(tokens[i], NumberStyles.Float, CultureInfo.InvariantCulture, out nums[i - 1]) || !float.IsFinite(nums[i - 1])) return false;
            return true;
        }

        /// <summary>면의 "v", "v/vt", "v//vn", "v/vt/vn" 하나를 0부터 센 번호로(음수 = 지금까지의 뒤에서부터). 틀리면 오류를 남기고 false.</summary>
        private bool Ref(string token, int lineNo, List<(int V, int T, int N)> refs)
        {
            var bits = token.Split('/');
            int t = -1, n = -1;
            if (bits.Length > 3 || !Index(bits[0], _positions.Count, out int v)
                || (bits.Length >= 2 && bits[1].Length > 0 && !Index(bits[1], _texCount, out t)))
            {
                Errors.Add($"line {lineNo}: \"{token}\" is not a valid vertex reference (vertices so far: {_positions.Count}; indices start at 1, negative counts back)");
                return false;
            }
            if (bits.Length == 3 && bits[2].Length > 0 && !Index(bits[2], _normalCount, out n))
            {
                Errors.Add($"line {lineNo}: \"{token}\" refers to a missing normal (normals so far: {_normalCount})");
                return false;
            }
            refs.Add((v, t, n));
            return true;
        }

        private static bool Index(string s, int count, out int index)
        {
            index = -1;
            if (!int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int i) || i == 0) return false;
            index = i > 0 ? i - 1 : count + i;
            return (uint)index < (uint)count;
        }

        /// <summary>면 하나: 넓이·평평함·볼록함 주의, 삼각형 수, 모서리용 자리 번호, 저장할 줄(번호는 모두 절대 번호로 — 법선을 끼워 넣어도 맞게).</summary>
        private void Face(int lineNo, string part, string material, List<(int V, int T, int N)> refs)
        {
            int n = refs.Count;
            // 뉴얼 방식 법선(다각형에도 튼튼함)
            var normal = Vector3.Zero;
            for (int i = 0; i < n; i++)
            {
                var a = _positions[refs[i].V];
                var b = _positions[refs[(i + 1) % n].V];
                normal += new Vector3((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y));
            }
            float length = normal.Length();
            if (length < 1e-12f || !float.IsFinite(length))
            {
                // 그려지지 않는 면 — 저장하지 않는다(평면 명암에서 법선 없는 면이 섞이면 그 재질 전체가 매끈한 명암이 됨)
                Warnings.Add($"line {lineNo}: face has no area (repeated or collinear vertices); it was left out");
                return;
            }
            if (n > 3)
            {
                var unit = normal / length;
                var p0 = _positions[refs[0].V];
                for (int i = 1; i + 1 < n; i++)
                {
                    var cross = Vector3.Cross(_positions[refs[i].V] - p0, _positions[refs[i + 1].V] - p0);
                    if (Vector3.Dot(cross, unit) < -1e-9f)
                    {
                        Warnings.Add($"line {lineNo}: {n}-sided face is concave or self-crossing; split it into triangles or convex pieces");
                        break;
                    }
                }
                float size = 0;
                for (int i = 1; i < n; i++) size = MathF.Max(size, Vector3.Distance(_positions[refs[i].V], p0));
                for (int i = 1; i < n; i++)
                    if (MathF.Abs(Vector3.Dot(_positions[refs[i].V] - p0, unit)) > size * 0.02f)
                    {
                        Warnings.Add($"line {lineNo}: {n}-sided face is not flat; split it into triangles");
                        break;
                    }
            }
            TriangleCount += n - 2;
            MaterialTriangles[material] = MaterialTriangles.GetValueOrDefault(material) + n - 2;
            _faces.Add((lineNo, part, [.. refs.Select(r => Spot(_positions[r.V]))]));

            bool addNormal = _flat && refs.Any(r => r.N < 0);
            int added = 0;
            if (addNormal)
            {
                var unit = normal / length;
                _out.Add(string.Create(CultureInfo.InvariantCulture, $"vn {unit.X:0.######} {unit.Y:0.######} {unit.Z:0.######}"));
                added = ++_outNormals;
            }
            var face = new StringBuilder("f");
            foreach (var (v, t, nIndex) in refs)
            {
                int outNormal = nIndex >= 0 ? _normalMap[nIndex] : added;
                face.Append(' ').Append((v + 1).ToString(CultureInfo.InvariantCulture));
                if (t >= 0 || outNormal > 0) face.Append('/');
                if (t >= 0) face.Append((t + 1).ToString(CultureInfo.InvariantCulture));
                if (outNormal > 0) face.Append('/').Append(outNormal.ToString(CultureInfo.InvariantCulture));
            }
            _out.Add(face.ToString());
        }

        /// <summary>자리(1/10000 단위로 맞춤)의 번호 — 같은 자리에 따로 쓴 꼭짓점도 같은 번호.</summary>
        private int Spot(Vector3 p)
        {
            var key = ((long)Math.Round(p.X * 10000.0), (long)Math.Round(p.Y * 10000.0), (long)Math.Round(p.Z * 10000.0));
            if (_spotIds.TryGetValue(key, out int id)) return id;
            id = _spots.Count;
            _spots.Add(p);
            _spotIds.Add(key, id);
            return id;
        }

        /// <summary>모서리 검사: 열린 모서리·이웃과 반대로 감긴 면, 모서리로 이어진 덩어리마다 닫혔으면 부피 부호(음수 = 안팎이 뒤집힘).</summary>
        private void CheckEdges()
        {
            // 방향 없는 모서리 → (쓰인 수, 한 방향(작은 번호 → 큰 번호)으로 쓰인 수, 처음 쓴 면)
            var edges = new Dictionary<(int, int), (int Uses, int Forward, int Face)>();
            var parent = Enumerable.Range(0, _faces.Count).ToArray();
            int Find(int x)
            {
                while (parent[x] != x) x = parent[x] = parent[parent[x]];
                return x;
            }
            for (int f = 0; f < _faces.Count; f++)
            {
                var spots = _faces[f].Spots;
                for (int i = 0; i < spots.Length; i++)
                {
                    int a = spots[i], b = spots[(i + 1) % spots.Length];
                    if (a == b) continue;
                    var key = a < b ? (a, b) : (b, a);
                    if (edges.TryGetValue(key, out var e))
                    {
                        parent[Find(f)] = Find(e.Face);
                        edges[key] = (e.Uses + 1, e.Forward + (a < b ? 1 : 0), e.Face);
                    }
                    else edges[key] = (1, a < b ? 1 : 0, f);
                }
            }
            var openFaces = new HashSet<int>();
            var flippedLines = new SortedSet<int>();
            foreach (var (_, e) in edges)
            {
                if (e.Uses == 1)
                {
                    OpenEdges++;
                    openFaces.Add(Find(e.Face));
                }
                else if (e.Uses == 2 && e.Forward != 1)
                {
                    FlippedEdges++;
                    flippedLines.Add(_faces[e.Face].Line);
                }
            }
            // 덩어리마다 부피(닫힌 것만)
            var volume = new Dictionary<int, double>();
            for (int f = 0; f < _faces.Count; f++)
            {
                var s = _faces[f].Spots;
                var p0 = _spots[s[0]];
                double v = 0;
                for (int i = 1; i + 1 < s.Length; i++) v += Vector3.Dot(p0, Vector3.Cross(_spots[s[i]], _spots[s[i + 1]]));
                int root = Find(f);
                volume[root] = volume.GetValueOrDefault(root) + v;
            }
            var firstFace = new Dictionary<int, int>();
            for (int f = _faces.Count - 1; f >= 0; f--) firstFace[Find(f)] = f;
            foreach (var (root, v) in volume)
            {
                if (openFaces.Contains(root) || v >= 0) continue;
                InsideOutParts++;
                var (line, part, _) = _faces[firstFace[root]];
                Warnings.Add($"the part starting at line {line}{(part.Length > 0 ? $" ({part})" : "")} is inside-out: its faces are wound clockwise seen from outside; reverse the vertex order of its faces");
            }
            if (OpenEdges > 0)
            {
                var lines = openFaces.Select(r => _faces[firstFace.GetValueOrDefault(r, r)]).Select(x => x.Part.Length > 0 ? $"line {x.Line} ({x.Part})" : $"line {x.Line}").Take(5);
                Warnings.Add(string.Create(CultureInfo.InvariantCulture, $"{OpenEdges} open edges (holes or missing faces) in the parts starting at {string.Join(", ", lines)}; close every part"));
            }
            if (FlippedEdges > 0)
                Warnings.Add(string.Create(CultureInfo.InvariantCulture, $"{FlippedEdges} edges are shared by faces wound in opposite directions, e.g. faces at lines {string.Join(", ", flippedLines.Take(5))}; wind all faces of a part counter-clockwise seen from outside"));
        }

        /// <summary>저장할 OBJ(머리 주석·mtllib, 평면 명암이면 표시 줄).</summary>
        public string Obj(string name, string mtlFile)
        {
            var sb = new StringBuilder();
            sb.Append("# ").Append(name).Append(" - made by the Chickxel 3D Model AI\n");
            if (_flat) sb.Append(FlatNormalsMark).Append('\n');
            sb.Append("mtllib ").Append(mtlFile).Append('\n');
            foreach (var line in _out) sb.Append(line).Append('\n');
            return sb.ToString();
        }

        /// <summary>저장할 MTL: 재질마다 Kd(선형 — 받은 sRGB 색을 바꿈)와 불투명도 d.</summary>
        public string Mtl(string name)
        {
            var sb = new StringBuilder();
            sb.Append("# ").Append(name).Append(" - made by the Chickxel 3D Model AI\n");
            foreach (var (material, color) in _materials)
            {
                sb.Append("\nnewmtl ").Append(material).Append('\n');
                sb.Append(string.Create(CultureInfo.InvariantCulture,
                    $"Kd {OkLab.ToLinear(color.R):0.######} {OkLab.ToLinear(color.G):0.######} {OkLab.ToLinear(color.B):0.######}\n"));
                if (color.A < 255) sb.Append(string.Create(CultureInfo.InvariantCulture, $"d {color.A / 255.0:0.###}\n"));
            }
            return sb.ToString();
        }
    }
}
