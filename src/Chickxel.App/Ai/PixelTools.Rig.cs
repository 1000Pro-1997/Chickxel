using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.AiDraw;
using Chickxel.Core.Model;
using Chickxel.Core.Rig;

namespace Chickxel.App.Ai;

/// <summary>
/// 뼈 심어 움직이기 도구(편집 메뉴의 창 <see cref="SpriteRigDialog"/>과 같은 계산): 찾은 뼈·부위와 만든 동작을 그림으로 보기(<see cref="PreviewRigTool"/> — 아무것도 바꾸지 않음),
/// 같은 인자로 새 문서 만들기(<see cref="RigTool"/>). 고친 것은 기억하지 않는다 — 부를 때마다 그림에서 다시 찾고 인자의 고치기를 차례로(칠하기 → 관절) 더한다.
/// 계산은 작업 스레드에서 한다(<see cref="CallAsync"/>).
/// </summary>
public sealed partial class PixelTools
{
    private const string PreviewRigTool = "preview_rig_animation";
    private const string RigTool = "create_rig_animation";

    /// <summary>부위 지도를 묻지 않아도 붙이는 그림의 한도(한 변 px).</summary>
    private const int RigMapSide = 64;

    private static readonly string[] RigMotions = ["idle", "walk", "run"];

    private static IEnumerable<JsonObject> RigToolDefinitions()
    {
        yield return Tool(PreviewRigTool,
            "Rig and Animate, step 1: put bones into ONE side-view character picture (find body, tail, arms, legs and joints automatically) and look at the idle, walk or run animation made from it. " +
            "Changes nothing. Returns the picture with part colors, bones and numbered joints, the joint coordinates, a part map, the frames of each motion in reading order, and automatic checks. " +
            "Look at the images: if a part or joint is wrong, call again with `paint` / `joints` (edits are NOT remembered: pass all of them every time), then pass the same arguments to " + RigTool + ". " +
            "Works for side views only (not front or back views), up to " + RigEdit.MaxSize + "x" + RigEdit.MaxSize + " px. Coordinates are source-picture pixels with y down; the center of pixel (3,4) is 3.5,4.5.",
            RigProperties());
        var make = RigProperties();
        make["title"] = Str("Temporary title of the new document, short and in the user's language (optional).");
        yield return Tool(RigTool,
            "Rig and Animate, step 2: make the animation(s) as a NEW unsaved document (one layer, one tag per motion: idle, walk, run) and open it in a new tab; the source document is not changed. " +
            "Takes the same arguments as " + PreviewRigTool + "; preview first and fix what the checks or the images show. Moves the original pixels, so the drawing keeps its look. " +
            "Returns the frames, the checks and the speed the character should move at in a game.",
            make);
    }

    private static JsonObject RigProperties()
    {
        static JsonObject Num(string description, double min, double max) => new() { ["type"] = "number", ["minimum"] = min, ["maximum"] = max, ["description"] = description };
        static JsonObject List(string description, JsonObject item, params string[] required)
            => new() { ["type"] = "array", ["description"] = description, ["items"] = new JsonObject { ["type"] = "object", ["properties"] = item, ["required"] = Strings(required) } };
        static JsonObject Settings(string motion) => new()
        {
            ["type"] = "object",
            ["description"] = $"Settings of {motion}.",
            ["properties"] = new JsonObject
            {
                ["frames"] = Int("Frame count.", WalkOptions.MinFrames, WalkOptions.MaxFrames),
                ["cycle_ms"] = Int("Length of one cycle in ms.", 100, 5000),
                ["stride"] = Num("Distance per cycle as a multiple of leg length (walk, run).", 0.1, 3),
                ["lift"] = Num("How high feet are lifted, as a fraction of leg length (walk, run).", 0, 0.6),
                ["bob"] = Int("Up-and-down body movement in px.", 0, 8),
                ["tail_swing"] = Num("Tail swing in degrees (quadruped).", 0, 60),
                ["arm_swing"] = Num("Arm swing in degrees (biped walk, run).", 0, 80),
                ["far_shade"] = Num("How much darker the copied far legs are (0-0.9).", 0, 0.9),
            },
        };
        const string partNames = "quadruped: body, tail, near_hind_leg, near_front_leg, far_hind_leg, far_front_leg; biped: body, near_leg, near_arm, far_leg, far_arm";
        return new JsonObject
        {
            ["frame"] = FrameProp(),
            ["layer"] = Int("Use only this layer's own picture (its coordinates). Default: all visible layers of the frame combined, which suits a character split into parts. " +
                "Pass the character's layer when a background or other things are visible too.", 0),
            ["region"] = new JsonObject
            {
                ["type"] = "object",
                ["description"] = "Use only this rectangle of the picture (e.g. one character of several). Default: everything.",
                ["properties"] = new JsonObject { ["x"] = Int("Left."), ["y"] = Int("Top."), ["width"] = Int("Width.", 1), ["height"] = Int("Height.", 1) },
                ["required"] = Strings("x", "y", "width", "height"),
            },
            ["motions"] = new JsonObject { ["type"] = "array", ["items"] = Enum("Motion.", RigMotions), ["description"] = "Motions to make (default [\"walk\"]). All three go into one document." },
            ["kind"] = Enum("biped = two legs (people, birds), quadruped = four legs (dogs, horses). Default: guessed.", "biped", "quadruped"),
            ["facing"] = Enum("Way the character faces. Default: guessed.", "right", "left"),
            ["paint"] = List("Correct which pixels belong to which part (" + partNames + "). Give a rectangle (x, y, width, height), or x, y and `rows` where every character except space and '.' is painted. " +
                "Transparent pixels are ignored. Applied in order. Bones of a part that did not exist are made from the painted shape. " +
                "Part \"body_behind\" marks leg/arm pixels that hide body behind them (filled with body color when the limb moves away), \"no_body_behind\" unmarks them.",
                new JsonObject
                {
                    ["part"] = Str("Part name."),
                    ["x"] = Int("Left."),
                    ["y"] = Int("Top."),
                    ["width"] = Int("Rectangle width.", 1),
                    ["height"] = Int("Rectangle height.", 1),
                    ["rows"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" }, ["description"] = "Shape instead of a rectangle." },
                }, "part", "x", "y"),
            ["joints"] = List("Move joints (after painting). `joint` is the number from the preview. Hips, knees and ankles should sit in the middle of the leg. " +
                "While a far leg or arm is not drawn in the picture it follows the near one.",
                new JsonObject { ["part"] = Str("Part name."), ["joint"] = Int("Joint number.", 0), ["x"] = Num("New x.", -2, RigEdit.MaxSize + 2), ["y"] = Num("New y.", -2, RigEdit.MaxSize + 2) },
                "part", "joint", "x", "y"),
            ["settings"] = new JsonObject
            {
                ["type"] = "object",
                ["description"] = "Motion settings to change; anything left out keeps a default that fits the character.",
                ["properties"] = new JsonObject { ["idle"] = Settings("idle"), ["walk"] = Settings("walk"), ["run"] = Settings("run") },
            },
            ["part_map"] = Bool($"Include the part map as text. Default: only when the character is at most {RigMapSide}x{RigMapSide}."),
        };
    }

    /// <summary>인자를 읽어 만든 일감(계산은 작업 스레드에서).</summary>
    private sealed record RigJob(PixelImage Source, SpriteRig Rig, WalkOptions[] Wanted, IReadOnlyList<RigPart> Guessed, IReadOnlyList<RigPart> Boneless, bool Map);

    private async Task<JsonObject> RigAnimationAsync(string tool, JsonObject? a, CancellationToken ct, bool external)
    {
        bool make = tool == RigTool;
        if (make && !external && Scope is not null) throw new ToolError(UiStrings.Ai_Scope_FileOnly);
        var source = RigSource(a);
        var (job, made, sketch) = await Task.Run(() =>
        {
            var job = ReadRig(source, a);
            IReadOnlyList<(RigMotion Motion, WalkResult Walk)> made = [.. job.Wanted.Select(o => (o.Motion, SpriteWalk.Render(source, job.Rig, o, ct)))];
            return (job, made, RigImages(job, made));
        }, ct);
        var text = RigReport(job, made);
        if (make)
        {
            ct.ThrowIfCancellationRequested();
            var sheet = SpriteWalk.Join(made);
            _host.OpenDocument(SpriteProject.FromFrames(sheet.Images, sheet.DurationsMs, null, sheet.Tags), OptString(a, "title"));
            text = $"{tool}: made a new unsaved document (now the open one): {sheet.Images.Count} frames of {sheet.Images[0].Width}x{sheet.Images[0].Height}, tags " +
                string.Join(", ", sheet.Tags.Select(t => $"{t.Name} {t.From}-{t.To}")) + ".\n" + text;
        }
        var content = new JsonArray();
        foreach (var png in sketch) content.Add(new JsonObject { ["type"] = "image", ["data"] = png, ["mimeType"] = "image/png" });
        content.Add(new JsonObject { ["type"] = "text", ["text"] = text });
        return new JsonObject { ["content"] = content, ["isError"] = false };
    }

    /// <summary>뼈를 심을 그림의 사본(UI 스레드): 고른 레이어의 셀 또는 보이는 레이어 합성, 영역 밖은 지움.</summary>
    private PixelImage RigSource(JsonObject? a)
    {
        var p = _editor.RequireProject();
        int frame = Frame(a);
        int? layer = OptLayer(a);
        var (w, h) = AiEditorCommands.SourceSize(p, layer);
        if (w > RigEdit.MaxSize || h > RigEdit.MaxSize) throw new ToolError(UiStrings.FormatRig_TooLarge(size: RigEdit.MaxSize));
        var image = AiEditorCommands.Source(p, frame, layer).Clone();
        if (Arg(a, "region") is JsonObject region)
        {
            var r = Region(region, w, h);
            for (int i = 0; i < image.Pixels.Length; i++)
                if (!r.Contains(i % w, i / w)) image.Pixels[i] = default;
        }
        var box = image.GetOpaqueBounds();
        if (box.Width <= 0) throw new ToolError(UiStrings.Rig_Empty);
        if (box is { Width: < 5 } or { Height: < 6 }) throw new ToolError(UiStrings.Rig_TooSmall);
        return image;
    }

    private static RigJob ReadRig(PixelImage source, JsonObject? a)
    {
        var kind = OptEnum(a, "kind", "biped", "quadruped") switch { "biped" => RigKind.Biped, "quadruped" => RigKind.Quadruped, _ => RigAutoFit.GuessKind(source) };
        bool left = OptEnum(a, "facing", "right", "left") is { } facing ? facing == "left" : RigAutoFit.GuessFacesLeft(source, kind);
        var fitted = RigAutoFit.Fit(source, kind, left);
        var start = fitted ?? RigEdit.Template(source, kind, left);
        RigPart[] guessed = fitted is not null ? [] : kind == RigKind.Quadruped ? [RigPart.NearHind, RigPart.NearFore] : [RigPart.NearHind];

        var rig = start;
        var boneless = new HashSet<RigPart>();
        foreach (var o in Items(a, "paint"))
        {
            var name = ReqString(o, "part");
            var cells = PaintCells(o, source.Width, source.Height);
            if (name is "body_behind" or "no_body_behind")
            {
                rig = rig.PaintUnder(cells, name == "body_behind");
                continue;
            }
            var part = PartArg(name, kind);
            rig = RigSketch.PaintParts(rig, [(part, cells)], out var lost);
            boneless.UnionWith(lost);
        }
        boneless.RemoveWhere(part => rig.Chain(part) is not null || !rig.IsDrawn(part));
        foreach (var o in Items(a, "joints"))
        {
            var part = PartArg(ReqString(o, "part"), kind);
            if (rig.Chain(part) is not { } chain) throw new ToolError($"{RigSketch.NameOf(part, kind)} has no bones. Paint that part first.");
            int joint = ReqInt(o, "joint", 0, chain.Joints.Count - 1);
            float Axis(string key, int size) => OptFloat(o, key, -2, size + 2) ?? throw new ToolError(string.Format(CultureInfo.CurrentCulture, UiStrings.S_PixelTools_ReqInt_27A61716E9, key));
            rig = rig.MoveJoint(part, joint, new Vector2(Axis("x", source.Width), Axis("y", source.Height)));
        }
        // 짐작으로 놓은 다리를 손대면 그 다리는 더 짐작이 아니다(창과 같음)
        guessed = [.. guessed.Where(p => ReferenceEquals(start.Chain(p), rig.Chain(p)) && !Enumerable.Range(0, rig.Parts.Count).Any(i => (start.Parts[i] == p) != (rig.Parts[i] == p)))];

        var box = source.GetOpaqueBounds();
        int leg = (int)WalkGait.LegHeight(rig, box.Bottom);
        var motions = Arg(a, "motions") is null ? ["walk"] : ReqArray(a, "motions").Select(n => AsString(n)?.Trim().ToLowerInvariant()).ToArray();
        if (motions.Length == 0 || motions.Any(m => m is null || !RigMotions.Contains(m))) throw new ToolError("motions: use one or more of idle, walk, run.");
        WalkOptions[] wanted = [.. RigMotions.Where(m => motions.Contains(m)).Select(m => RigOptions(a, m, WalkOptions.For(kind, leg, System.Enum.Parse<RigMotion>(m, ignoreCase: true))))];
        return new RigJob(source, rig, wanted, guessed, [.. boneless], OptBool(a, "part_map") ?? (box.Width <= RigMapSide && box.Height <= RigMapSide));
    }

    private static WalkOptions RigOptions(JsonObject? a, string motion, WalkOptions o)
    {
        if (Arg(a, "settings") is not JsonObject all || Arg(all, motion) is not JsonObject s) return o;
        return o with
        {
            Frames = OptInt(s, "frames", WalkOptions.MinFrames, WalkOptions.MaxFrames) ?? o.Frames,
            CycleMs = OptInt(s, "cycle_ms", 100, 5000) ?? o.CycleMs,
            Stride = OptFloat(s, "stride", 0.1, 3) ?? o.Stride,
            Lift = OptFloat(s, "lift", 0, 0.6) ?? o.Lift,
            Bob = OptInt(s, "bob", 0, 8) ?? o.Bob,
            TailSwing = OptFloat(s, "tail_swing", 0, 60) ?? o.TailSwing,
            ArmSwing = OptFloat(s, "arm_swing", 0, 80) ?? o.ArmSwing,
            FarShade = OptFloat(s, "far_shade", 0, 0.9) ?? o.FarShade,
        };
    }

    /// <summary>객체 목록 인자(없으면 빈 목록).</summary>
    private static IEnumerable<JsonObject> Items(JsonObject? a, string key)
        => Arg(a, key) is null ? [] : ReqArray(a, key).Select(n => n as JsonObject ?? throw new ToolError($"{key}: every item must be an object."));

    private static RigPart PartArg(string name, RigKind kind)
        => RigSketch.Parse(name, kind) ?? throw new ToolError($"unknown part \"{name}\". This character is a {kind.ToString().ToLowerInvariant()}: " +
            string.Join(", ", RigSketch.PartsOf(kind).Select(p => RigSketch.NameOf(p, kind))) + ".");

    /// <summary>칠할 칸: 사각형 또는 줄 모양(공백과 '.'은 빈칸). 그림 밖은 뺀다.</summary>
    private static List<int> PaintCells(JsonObject o, int w, int h)
    {
        int x0 = ReqInt(o, "x", -CoordLimit, CoordLimit), y0 = ReqInt(o, "y", -CoordLimit, CoordLimit);
        var cells = new List<int>();
        if (Arg(o, "rows") is not null)
        {
            var rows = ReqArray(o, "rows").Select(n => AsString(n) ?? throw new ToolError("rows: every row must be a string.")).ToList();
            for (int y = 0; y < rows.Count; y++)
                for (int x = 0; x < rows[y].Length; x++)
                    if (rows[y][x] is not (' ' or '.') && x0 + x is var px && y0 + y is var py && px >= 0 && py >= 0 && px < w && py < h) cells.Add(py * w + px);
            return cells;
        }
        var r = Rectangle.Intersect(new Rectangle(x0, y0, ReqInt(o, "width", 1, CoordLimit), ReqInt(o, "height", 1, CoordLimit)), new Rectangle(0, 0, w, h));
        for (int y = r.Top; y < r.Bottom; y++)
            for (int x = r.Left; x < r.Right; x++) cells.Add(y * w + x);
        return cells;
    }

    /// <summary>보여 줄 PNG들: 부위·뼈 그림, 동작마다 프레임을 늘어놓은 그림.</summary>
    private static List<string> RigImages(RigJob job, IReadOnlyList<(RigMotion Motion, WalkResult Walk)> made)
    {
        int scale = Math.Clamp(768 / Math.Max(job.Source.Width, job.Source.Height), 2, 24);
        var images = new List<string> { AiPixelView.Enlarge(RigSketch.Overlay(job.Source, job.Rig, scale), 1).Base64Png };
        foreach (var (_, walk) in made)
        {
            var sheet = RigSketch.Sheet(walk.Images, RigColumns);
            images.Add(AiPixelView.Enlarge(sheet, Math.Clamp(1024 / Math.Max(sheet.Width, sheet.Height), 1, 16)).Base64Png);
        }
        return images;
    }

    private const int RigColumns = 4;

    private static string RigReport(RigJob job, IReadOnlyList<(RigMotion Motion, WalkResult Walk)> made)
    {
        var (rig, kind) = (job.Rig, job.Rig.Kind);
        var sb = new System.Text.StringBuilder();
        string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        string Name(RigPart p) => RigSketch.NameOf(p, kind);
        sb.Append($"Image 1: parts and bones. Images 2+: frames of {string.Join(", ", made.Select(m => m.Motion.ToString().ToLowerInvariant()))}, left to right, {RigColumns} per row.\n");
        sb.Append($"kind: {kind.ToString().ToLowerInvariant()}, facing: {(rig.FacesLeft ? "left" : "right")}, source {rig.Width}x{rig.Height}\n");
        sb.Append("joints (number: x,y):\n");
        foreach (var chain in rig.Chains)
        {
            bool copied = chain.Part is RigPart.FarHind or RigPart.FarFore && !rig.IsDrawn(chain.Part);
            if (!copied && chain.Part != RigPart.Body && !rig.IsDrawn(chain.Part)) continue;
            sb.Append($"  {Name(chain.Part)}: ").Append(copied
                ? "not drawn, copied from the near one"
                : string.Join("  ", chain.Joints.Select((j, i) => $"{i}: {N(j.X)},{N(j.Y)}"))).Append('\n');
        }
        if (job.Map)
        {
            var box = job.Source.GetOpaqueBounds();
            sb.Append("part map (" + string.Join(", ", RigSketch.PartsOf(kind).Select(p => $"{RigSketch.CodeOf(p)} = {Name(p)}")) + $"), first column x = {box.X}:\n");
            var rows = RigSketch.Rows(rig, box);
            for (int y = 0; y < rows.Count; y++) sb.Append(CultureInfo.InvariantCulture, $"{box.Y + y,3}|{rows[y]}\n");
        }
        if (job.Guessed.Count > 0 && made.Any(m => m.Motion != RigMotion.Idle))
            sb.Append($"WARNING: no legs were found; these bones are only a guess: {string.Join(", ", job.Guessed.Select(Name))}. Paint the legs and move their joints, or make only idle if the character has no legs.\n");
        if (job.Boneless.Count > 0) sb.Append($"WARNING: too few pixels to make bones, treated as body: {string.Join(", ", job.Boneless.Select(Name))}.\n");
        foreach (var (motion, walk) in made)
        {
            var c = walk.Check;
            var problems = new List<string>();
            void Add(int count, string text) { if (count > 0) problems.Add($"{count} {text}"); }
            Add(c.Airborne, "frame(s) with no leg on the ground (paint the legs)");
            Add(c.Slips, "frame(s) where a planted foot slips");
            Add(c.Floating, "frame(s) where a planted foot floats");
            Add(c.Unreached, "place(s) where a leg cannot reach the ground (lower stride or fix joints)");
            Add(c.Broken, "place(s) where a leg is torn (fix parts)");
            Add(c.NewColors, "new color(s)");
            sb.Append($"{motion.ToString().ToLowerInvariant()}: {walk.Images.Count} frames, {walk.DurationsMs.Sum()} ms, checks: {(problems.Count == 0 ? "passed" : string.Join("; ", problems))}");
            if (walk.Cycle.Stride > 0) sb.Append($"; moves {walk.Cycle.Stride} px per cycle = {N(walk.Cycle.Stride * 1000.0 / walk.DurationsMs.Sum())} px per second in a game");
            sb.Append('\n');
        }
        return sb.ToString().TrimEnd();
    }
}
