#if !MOBILE
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.App.Ai;
using Chickxel.App.Localization;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.Core.Vfx;

namespace Chickxel.App;

/// <summary>
/// 칙셀 창을 띄우지 않고 파일을 보고 고치는 명령(<c>tools</c>·<c>call</c>·<c>batch</c>·<c>view</c>·<c>new</c>·<c>vfx-list</c>).
/// 고치는 일은 AI 채팅·MCP와 같은 도구(<see cref="PixelTools"/>)를 창 없는 편집기 자리(<see cref="HeadlessAiHost"/>)에서 돌려서 한다 —
/// 도구 이름·인자·결과가 MCP와 같으므로 AI가 같은 설명서로 쓴다. 바뀐 파일은 명령이 끝날 때 한 번 저장한다(오류가 나면 저장하지 않음).
/// </summary>
internal static class HeadlessCommands
{
    public const string Tools = "tools", Call = "call", Batch = "batch", View = "view", New = "new", VfxList = "vfx-list";
    private static readonly HashSet<string> Names = [Tools, Call, Batch, View, New, VfxList];

    /// <summary>창·사용자 답·다른 탭이 있어야 하는 도구(창 없이 돌 때 목록에서 빼고 부르면 거부).</summary>
    private static readonly HashSet<string> WindowOnly =
    [
        "generate_pixel_art", "ask_user", "offer_store_asset", "open_file", "new_project",
        "get_effect_maker_source", "set_effect_maker_source", "set_effect_maker_preview", "check_effect_maker",
        "get_model_maker_state", "set_model_maker_model", "render_model_maker_preview", "set_model_maker_view",
        "get_brush_tip_maker", "set_brush_tip_maker", "get_brush_maker", "set_brush_maker",
        "get_animation", "add_animation_object", "set_animation_object", "remove_animation_object", "set_animation_keys",
        "set_animation_scene", "set_animation_action", "render_animation", "export_animation",
    ];

    /// <summary>프로젝트도 VFX도 아닌 것만 읽는 도구(어느 대상에나 씀).</summary>
    private static readonly HashSet<string> Neutral =
    [
        "search_references", "get_reference", "get_style_rules", "add_reference", "set_reference_info", "list_brushes", "list_effect_types",
        "get_script_api", "list_script_effects", "get_script_effect_source", "search_store_assets", "list_folder_images", "get_folder_image",
    ];

    private const string VfxPrefix = "vfx:";

    public static bool IsCommand(string[] args) => args.Length > 0 && Names.Contains(args[0]);

    public static int Run(string[] args, string program, TextWriter output, TextWriter error)
    {
        if (args.Skip(1).Any(a => a is "--help" or "-h" or "/?"))
        {
            output.WriteLine(CommandHelp(args[0], program));
            return 0;
        }
        try
        {
            var o = Options.Parse(args.Skip(1));
            return args[0] switch
            {
                Tools => ListTools(o, output, error),
                Call => RunCall(o, output, error),
                Batch => RunBatch(o, output, error),
                View => RunView(o, output, error),
                New => RunNew(o, output, error),
                _ => ListVfx(o, output),
            };
        }
        catch (UsageException e)
        {
            error.WriteLine(e.Message);
            error.WriteLine();
            error.WriteLine(UiStrings.FormatHeadless_Usage(program: program));
            return 2;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ToolError)
        {
            error.WriteLine(e.Message);
            return 1;
        }
    }

    /// <summary>쓰는 법(<c>--help</c> 끝에 붙임).</summary>
    public static string Usage(string program) => UiStrings.FormatHeadless_Usage(program: program);

    /// <summary>명령 하나의 자세한 쓰는 법(<c>call --help</c> 등). 대상을 받는 명령은 대상 설명을 붙인다.</summary>
    public static string CommandHelp(string command, string program) => command switch
    {
        Tools => UiStrings.FormatHeadless_HelpTools(program: program),
        Call => UiStrings.FormatHeadless_HelpCall(program: program) + "\n\n" + UiStrings.Headless_HelpTargets,
        Batch => UiStrings.FormatHeadless_HelpBatch(program: program) + "\n\n" + UiStrings.Headless_HelpTargets,
        View => UiStrings.FormatHeadless_HelpView(program: program) + "\n\n" + UiStrings.Headless_HelpTargets,
        New => UiStrings.FormatHeadless_HelpNew(program: program),
        _ => UiStrings.FormatHeadless_HelpVfxList(program: program),
    };

    // ───────────── tools ─────────────

    private static int ListTools(Options o, TextWriter output, TextWriter error)
    {
        using var host = new HeadlessAiHost(Environment.CurrentDirectory);
        var list = new PixelTools(host).ListTools().OfType<JsonObject>()
            .Where(t => !WindowOnly.Contains(Name(t))).ToList();
        if (o.Positional.Count > 0)
        {
            var name = o.Positional[0];
            var tool = list.FirstOrDefault(t => Name(t) == name);
            if (tool is null)
            {
                // 이름이 꼭 맞지 않으면 그 낱말이 이름에 든 도구만 보인다(tools layer → 레이어 도구들).
                list = [.. list.Where(t => Name(t).Contains(name, StringComparison.OrdinalIgnoreCase))];
                if (list.Count == 0)
                {
                    error.WriteLine(UiStrings.FormatHeadless_NoTool(name: name));
                    return 1;
                }
                if (o.Json)
                {
                    output.WriteLine(new JsonArray([.. list.Select(t => t.DeepClone())]).ToJsonString(Pretty));
                    return 0;
                }
                WriteList(list, output);
                return 0;
            }
            output.WriteLine(o.Json ? tool.ToJsonString(Pretty) : $"{name}\n\n{tool["description"]}\n\n{tool["inputSchema"]?.ToJsonString(Pretty)}");
            return 0;
        }
        if (o.Json)
        {
            output.WriteLine(new JsonArray([.. list.Select(t => t.DeepClone())]).ToJsonString(Pretty));
            return 0;
        }
        WriteList(list, output);
        return 0;
    }

    private static void WriteList(List<JsonObject> list, TextWriter output)
    {
        int width = list.Max(t => Name(t).Length) + 2;
        foreach (var t in list.OrderBy(t => IsVfxTool(Name(t))).ThenBy(Name, StringComparer.Ordinal))
            output.WriteLine(Name(t).PadRight(width) + FirstSentence(t["description"]?.GetValue<string>() ?? ""));
        output.WriteLine();
        output.WriteLine(UiStrings.FormatHeadless_ToolsHint(count: list.Count, example: Name(list.OrderBy(Name, StringComparer.Ordinal).First())));

        static string FirstSentence(string text)
        {
            int end = text.IndexOf(". ", StringComparison.Ordinal);
            var s = end > 0 ? text[..(end + 1)] : text;
            return s.Length > 110 ? s[..107] + "..." : s;
        }
    }

    // ───────────── call · batch ─────────────

    private static int RunCall(Options o, TextWriter output, TextWriter error)
    {
        if (o.Positional.Count is < 2 or > 3) throw new UsageException(UiStrings.Headless_CallArgs);
        var args = o.Positional.Count == 3 ? ReadArgs(o.Positional[2]) : null;
        return RunCalls(o, o.Positional[0], [(o.Positional[1], args)], output, error);
    }

    private static int RunBatch(Options o, TextWriter output, TextWriter error)
    {
        if (o.Positional.Count != 2) throw new UsageException(UiStrings.Headless_BatchArgs);
        var root = JsonNode.Parse(ReadText(o.Positional[1])) as JsonArray ?? throw new InvalidDataException(UiStrings.Headless_BatchShape);
        var calls = new List<(string, JsonObject?)>();
        foreach (var item in root)
        {
            if (item is not JsonObject call || (call["tool"] ?? call["name"])?.GetValue<string>() is not { Length: > 0 } tool)
                throw new InvalidDataException(UiStrings.Headless_BatchShape);
            calls.Add((tool, (call["args"] ?? call["arguments"])?.DeepClone() as JsonObject));
        }
        return RunCalls(o, o.Positional[0], calls, output, error);
    }

    /// <summary>대상을 한 번 열어 도구를 차례로 부르고, 모두 성공했고 바뀌었으면 저장한다. 첫 오류에서 멈춘다(저장하지 않음).</summary>
    private static int RunCalls(Options o, string spec, List<(string Tool, JsonObject? Args)> calls, TextWriter output, TextWriter error)
    {
        using var target = Target.Open(spec, create: true);
        var tools = new PixelTools(target.Host);
        var results = new JsonArray();
        bool ok = true;
        bool rich = !o.Json && calls.Count > 1;
        Action restore = static () => { };
        bool color = !o.Json && CommandLine.TryEnableTerminalColor(out restore);
        try
        {
            foreach (var (tool, args) in calls)
            {
                var result = Invoke(target, tools, tool, args);
                bool failed = result["isError"]?.GetValue<bool>() == true;
                var content = Content(result, tool, o.ImagesFolder);
                results.Add(new JsonObject { ["tool"] = tool, ["ok"] = !failed, ["content"] = content });
                if (!o.Json)
                {
                    if (rich) output.WriteLine($"[{results.Count}/{calls.Count}] {tool}");
                    WriteContent(content, failed ? error : output, color);
                    if (rich) output.WriteLine();
                }
                if (failed)
                {
                    ok = false;
                    break;
                }
            }

            string? saved = null;
            if (ok && !o.DryRun) saved = target.Save(o.Out);
            if (o.Json)
            {
                var report = new JsonObject { ["ok"] = ok, ["saved"] = saved };
                if (calls.Count == 1) report["content"] = results[0]?["content"]?.DeepClone();
                else report["results"] = results;
                output.WriteLine(report.ToJsonString(Pretty));
            }
            else if (saved is not null) output.WriteLine(UiStrings.FormatHeadless_Saved(path: saved));
            else if (!ok && target.Changed) error.WriteLine(UiStrings.Headless_NotSaved);
            return ok ? 0 : 1;
        }
        finally { restore(); }
    }

    private static JsonObject Invoke(Target target, PixelTools tools, string tool, JsonObject? args)
    {
        string? refusal = WindowOnly.Contains(tool) ? UiStrings.Headless_NeedsWindow
            : IsVfxTool(tool) && target.Vfx is null ? UiStrings.Headless_VfxOnly
            : !IsVfxTool(tool) && !Neutral.Contains(tool) && target.Vfx is not null ? UiStrings.Headless_ProjectOnly
            : null;
        if (refusal is not null)
            return new JsonObject { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = $"{tool}: {refusal}" }), ["isError"] = true };
        return tools.CallAsync(tool, args, null, CancellationToken.None, external: true).GetAwaiter().GetResult();
    }

    /// <summary>결과 내용: 글은 그대로, 그림은 PNG 파일로 써서 그 경로로 바꾼다(AI가 그 파일을 열어 본다).</summary>
    private static JsonArray Content(JsonObject result, string tool, string? folder)
    {
        var list = new JsonArray();
        if (result["content"] is not JsonArray content) return list;
        foreach (var item in content.OfType<JsonObject>())
        {
            if (item["type"]?.GetValue<string>() == "image" && item["data"]?.GetValue<string>() is { } data)
            {
                folder ??= Path.Combine(Path.GetTempPath(), "chickxel");
                Directory.CreateDirectory(folder);
                var path = UniquePath(Path.Combine(folder, $"{tool}-{DateTime.Now:HHmmss}.png"));
                File.WriteAllBytes(path, Convert.FromBase64String(data));
                list.Add(new JsonObject { ["type"] = "image", ["path"] = path });
            }
            else list.Add(item.DeepClone());
        }
        return list;
    }

    private static void WriteContent(JsonArray content, TextWriter output, bool color)
    {
        foreach (var item in content.OfType<JsonObject>())
        {
            if (item["path"]?.GetValue<string>() is { } path)
            {
                output.WriteLine(UiStrings.FormatHeadless_Image(path: path));
                if (color && TryDecode(path) is { } image) TerminalImage.Write(output, image, indent: 2);
            }
            else if (item["text"]?.GetValue<string>() is { } text) output.WriteLine(text);
        }
    }

    private static PixelImage? TryDecode(string path)
    {
        try { return PngIO.Load(path); }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException) { return null; }
    }

    // ───────────── view ─────────────

    private static int RunView(Options o, TextWriter output, TextWriter error)
    {
        if (o.Positional.Count != 1) throw new UsageException(UiStrings.Headless_ViewArgs);
        using var target = Target.Open(o.Positional[0], create: false);
        PixelImage image;
        string info;
        if (target.Vfx is { } vfx)
        {
            var fx = vfx.Current;
            var motion = fx.PreviewMotion;
            double seconds = VfxWorkspace.StripSeconds(fx, motion);
            int count = Math.Clamp(o.Count ?? 6, 1, 16);
            var frames = VfxSheetBake.Bake(fx, vfx.StripOptions(motion, seconds, count / seconds)).Frames.Take(count).ToList();
            image = Montage(frames);
            info = UiStrings.FormatHeadless_ViewVfx(name: fx.Name, emitters: fx.Emitters.Count, frames: frames.Count, seconds: seconds.ToString("0.##", CultureInfo.CurrentCulture));
        }
        else
        {
            var p = target.Host.Context.Project!;
            int frame = o.Frame ?? 0;
            if (frame < 0 || frame >= p.Frames.Count) throw new UsageException(UiStrings.FormatHeadless_BadFrame(frame: frame, count: p.Frames.Count));
            if (o.Layer is { } layer && (layer < 0 || layer >= p.Layers.Count))
                throw new UsageException(UiStrings.FormatHeadless_BadLayer(layer: layer, count: p.Layers.Count));
            image = o.AllFrames
                ? Montage([.. Enumerable.Range(0, p.Frames.Count).Select(f => AiEditorCommands.Source(p, f, o.Layer))])
                : AiEditorCommands.Source(p, frame, o.Layer);
            info = UiStrings.FormatHeadless_ViewProject(name: p.DisplayName, width: p.Width, height: p.Height,
                frame: o.AllFrames ? p.Frames.Count : frame + 1, frames: p.Frames.Count, layers: p.Layers.Count);
        }

        if (!CommandLine.TryEnableTerminalColor(out var restore))
        {
            output.WriteLine(info);
            error.WriteLine(UiStrings.Headless_NoColorView);
            return 1;
        }
        try
        {
            output.WriteLine();
            TerminalImage.Write(output, image, indent: 2, checker: true);
            output.WriteLine();
            output.WriteLine("  " + info);
        }
        finally { restore(); }
        return 0;
    }

    /// <summary>그림들을 가로로 1픽셀씩 띄워 한 장으로.</summary>
    private static PixelImage Montage(IReadOnlyList<PixelImage> images)
    {
        if (images.Count == 1) return images[0];
        int width = images.Sum(i => i.Width) + images.Count - 1, height = images.Max(i => i.Height);
        var sheet = new PixelImage(Math.Min(width, PixelImage.MaxSize), Math.Min(height, PixelImage.MaxSize));
        int x = 0;
        foreach (var image in images)
        {
            sheet.Composite(image, x, 0);
            x += image.Width + 1;
        }
        return sheet;
    }

    // ───────────── new · vfx-list ─────────────

    private static int RunNew(Options o, TextWriter output, TextWriter error)
    {
        if (o.Positional.Count != 1) throw new UsageException(UiStrings.Headless_NewArgs);
        var path = Path.GetFullPath(o.Positional[0]);
        if (!SpriteProject.IsProjectFile(path)) path += SpriteProject.FileExtension;
        if (File.Exists(path))
        {
            error.WriteLine(UiStrings.FormatHeadless_FileExists(path: path));
            return 1;
        }
        var (w, h) = o.Size ?? (32, 32);
        if (w < 1 || h < 1 || w > PixelImage.MaxSize || h > PixelImage.MaxSize)
            throw new UsageException(UiStrings.FormatHeadless_BadSize(width: w, height: h, max: PixelImage.MaxSize));
        var p = HeadlessAiHost.NewProject(w, h, o.Background);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        ProjectIO.SaveWithExport(p, App.PathCipher, path);
        output.WriteLine(o.Json ? new JsonObject { ["ok"] = true, ["saved"] = path }.ToJsonString(Pretty) : UiStrings.FormatHeadless_Saved(path: path));
        return 0;
    }

    private static int ListVfx(Options o, TextWriter output)
    {
        var mine = MyVfx().ToList();
        if (o.Json)
        {
            output.WriteLine(new JsonArray([.. mine.Select(e => new JsonObject { ["id"] = e.Id, ["name"] = e.DisplayName, ["target"] = VfxPrefix + e.Id })]).ToJsonString(Pretty));
            return 0;
        }
        if (mine.Count == 0) output.WriteLine(UiStrings.Headless_NoVfx);
        foreach (var e in mine) output.WriteLine($"{VfxPrefix}{e.Id}  {e.DisplayName}");
        return 0;
    }

    private static IEnumerable<AssetEntry> MyVfx()
        => AppAssets.Catalog.Available(AssetKinds.Vfx).Where(e => e.Data is VfxAsset && AppAssets.IsMine(e));

    // ───────────── 대상 ─────────────

    /// <summary>고칠 것 하나: 프로젝트(.chickxel·그림) 또는 VFX(JSON 파일·내 VFX 에셋).</summary>
    private sealed class Target : IDisposable
    {
        public required HeadlessAiHost Host { get; init; }
        public HeadlessVfx? Vfx { get; init; }
        private string? _vfxPath, _assetId;
        private bool _isNew;

        public bool Changed => Vfx is { } v ? v.Changed : Host.Context.Project?.IsDirty == true;

        public static Target Open(string spec, bool create)
        {
            if (spec.StartsWith(VfxPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var key = spec[VfxPrefix.Length..];
                var entry = AppAssets.Catalog.Available(AssetKinds.Vfx).FirstOrDefault(e => e.Id == key && e.Data is VfxAsset)
                    ?? MyVfx().FirstOrDefault(e => string.Equals(e.DisplayName, key, StringComparison.OrdinalIgnoreCase));
                if (entry is null && !create) throw new FileNotFoundException(UiStrings.FormatHeadless_NoVfxAsset(name: key));
                var effect = entry is { Data: VfxAsset asset } ? asset.Effect.Clone() : HeadlessVfx.NewEffect(key);
                var host = new HeadlessAiHost(Environment.CurrentDirectory);
                var vfx = new HeadlessVfx(effect);
                host.Vfx = vfx;
                // 받은 VFX는 고치면 내 사본으로 저장한다(VFX 탭과 같음).
                return new Target { Host = host, Vfx = vfx, _assetId = entry is not null && AppAssets.IsMine(entry) ? entry.Id : null, _isNew = entry is null };
            }

            var full = Path.GetFullPath(spec);
            var folder = Path.GetDirectoryName(full)!;
            if (IsVfxFile(full))
            {
                bool exists = File.Exists(full);
                if (!exists && !create) throw new FileNotFoundException(UiStrings.FormatHeadless_NoTarget(path: full));
                var warnings = new List<string>();
                var effect = exists
                    ? VfxJson.Parse(File.ReadAllText(full), warnings) ?? throw new InvalidDataException(UiStrings.FormatHeadless_NotVfx(path: full))
                    : HeadlessVfx.NewEffect(Path.GetFileNameWithoutExtension(full));
                var host = new HeadlessAiHost(folder);
                var vfx = new HeadlessVfx(effect);
                host.Vfx = vfx;
                return new Target { Host = host, Vfx = vfx, _vfxPath = full, _isNew = !exists };
            }

            if (!File.Exists(full)) throw new FileNotFoundException(UiStrings.FormatHeadless_NoTarget(path: full));
            var project = SpriteProject.IsProjectFile(full)
                ? ProjectIO.Load(full, App.PathCipher)
                : ProjectImport.Open(full, App.PathCipher).Project;
            // 그림에서 만든 프로젝트는 그림 옆 .chickxel로 저장한다.
            project.Path ??= ProjectImport.GetProjectPathForPng(full);
            var projectHost = new HeadlessAiHost(folder);
            projectHost.Load(project);
            return new Target { Host = projectHost };
        }

        /// <summary>바뀌었으면 저장하고 그 경로(또는 에셋 대상)를 돌려준다. 안 바뀌었으면 null.</summary>
        public string? Save(string? outPath)
        {
            if (!Changed && outPath is null) return null;
            if (Vfx is { } v)
            {
                if (outPath is not null || _vfxPath is not null)
                {
                    var path = Path.GetFullPath(outPath ?? _vfxPath!);
                    File.WriteAllText(path, VfxJson.Serialize(v.Current));
                    return path;
                }
                var saved = AppAssets.Store.SaveVfx(_assetId, v.Current);
                return VfxPrefix + saved.Id;
            }
            var p = Host.Context.Project!;
            var target = Path.GetFullPath(outPath ?? p.Path!);
            if (outPath is not null && !SpriteProject.IsProjectFile(target)) target += SpriteProject.FileExtension;
            ProjectIO.SaveWithExport(p, App.PathCipher, target);
            return target;
        }

        public void Dispose() => Host.Dispose();
    }

    private static bool IsVfxFile(string path) => path.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

    private static bool IsVfxTool(string name) => name.Contains("vfx", StringComparison.Ordinal);

    // ───────────── 인자 ─────────────

    private sealed class Options
    {
        public List<string> Positional { get; } = [];
        public bool Json { get; private set; }
        public bool DryRun { get; private set; }
        public bool AllFrames { get; private set; }
        public string? Out { get; private set; }
        public string? ImagesFolder { get; private set; }
        public int? Frame { get; private set; }
        public int? Layer { get; private set; }
        public int? Count { get; private set; }
        public (int, int)? Size { get; private set; }
        public Color32? Background { get; private set; }

        public static Options Parse(IEnumerable<string> args)
        {
            var o = new Options();
            using var e = args.GetEnumerator();
            bool literal = false;
            while (e.MoveNext())
            {
                var arg = e.Current;
                if (literal || !arg.StartsWith("--", StringComparison.Ordinal) || arg == "-")
                {
                    o.Positional.Add(arg);
                    continue;
                }
                if (arg == "--")
                {
                    literal = true;
                    continue;
                }
                var (name, value) = arg.IndexOf('=') is var eq and > 0 ? (arg[..eq], arg[(eq + 1)..]) : (arg, null);
                string Value() => value ?? (e.MoveNext() ? e.Current : throw new UsageException(UiStrings.FormatHeadless_NeedsValue(option: name)));
                int Number() => int.TryParse(Value(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n
                    : throw new UsageException(UiStrings.FormatHeadless_NeedsValue(option: name));
                switch (name)
                {
                    case "--json": o.Json = true; break;
                    case "--dry-run": o.DryRun = true; break;
                    case "--frames": o.AllFrames = true; break;
                    case "--out": o.Out = Value(); break;
                    case "--images": o.ImagesFolder = Path.GetFullPath(Value()); break;
                    case "--frame": o.Frame = Number(); break;
                    case "--layer": o.Layer = Number(); break;
                    case "--count": o.Count = Number(); break;
                    case "--size":
                        var parts = Value().ToLowerInvariant().Split('x', '×', ',');
                        o.Size = parts.Length == 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h) ? (w, h)
                            : throw new UsageException(UiStrings.FormatHeadless_NeedsValue(option: name));
                        break;
                    case "--background":
                        o.Background = Color32.TryParseHex(Value(), out var c) ? c : throw new UsageException(UiStrings.FormatHeadless_NeedsValue(option: name));
                        break;
                    default: throw new UsageException(UiStrings.FormatHeadless_UnknownOption(option: name));
                }
            }
            return o;
        }
    }

    private sealed class UsageException(string message) : Exception(message);

    /// <summary>인자 JSON: 글 그대로, <c>@파일</c>, <c>-</c>(표준 입력).</summary>
    private static JsonObject? ReadArgs(string text)
    {
        var json = ReadText(text);
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonNode.Parse(json) as JsonObject ?? throw new InvalidDataException(UiStrings.FormatHeadless_BadArgs(error: "not an object"));
        }
        catch (JsonException e)
        {
            throw new InvalidDataException(UiStrings.FormatHeadless_BadArgs(error: e.Message), e);
        }
    }

    private static string ReadText(string text) => text switch
    {
        // @-도 표준 입력(PowerShell -File로 넘기면 - 하나는 옵션 이름으로 읽혀 걸린다).
        "-" or "@-" => Console.In.ReadToEnd(),
        ['@', .. var path] => File.ReadAllText(path),
        _ when !text.TrimStart().StartsWith('{') && !text.TrimStart().StartsWith('[') && File.Exists(text) => File.ReadAllText(text),
        _ => text,
    };

    private static string UniquePath(string path)
    {
        if (!File.Exists(path)) return path;
        var stem = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path));
        for (int i = 2; ; i++)
            if (!File.Exists($"{stem}-{i}.png")) return $"{stem}-{i}.png";
    }

    private static string Name(JsonObject tool) => tool["name"]?.GetValue<string>() ?? "";

    private static readonly JsonSerializerOptions Pretty = new(PixelTools.JsonOptions) { WriteIndented = true };
}
#endif
