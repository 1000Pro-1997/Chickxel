using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Chickxel.Core.IO;

/// <summary>Antigravity 모델 하나: CLI에 넘기는 값(생각 정도 꼬리표를 뗀 것)과 이름.</summary>
public sealed record AntigravityModel(string Id, string Name);

/// <summary>Antigravity 사용 한도 하나: 창 이름(<c>five_hour</c>·<c>seven_day</c>), 쓴 비율(0~1), 다시 차는 때.</summary>
public sealed record AntigravityLimit(string Window, double Used, DateTimeOffset? ResetsAt);

/// <summary>
/// Google Antigravity CLI(<c>agy</c>)와 주고받는 글의 모양: 전용 에이전트 파일, 도구 안내, 모델 목록·사용량 읽기, 도구 호출 판별.
/// 프로세스를 띄우고 대화하는 쪽은 앱의 <c>AntigravitySession</c>이고, 여기에는 실행 없이 확인할 수 있는 것만 둔다.
/// </summary>
public static partial class AntigravityProtocol
{
    /// <summary>MCP 도구를 부르는 agy 기본 도구. 인자는 <c>ServerName</c>·<c>ToolName</c>·<c>Arguments</c>.</summary>
    public const string McpCallTool = "call_mcp_tool";

    /// <summary>agy의 웹 검색 도구.</summary>
    public const string WebSearchTool = "search_web";

    /// <summary>전용 에이전트 이름(<c>--agent</c>). 웹 검색을 켠 것과 끈 것이 따로다.</summary>
    public static string AgentName(bool webSearch) => webSearch ? "chickxel-web" : "chickxel";

    /// <summary>
    /// 작업 폴더의 <c>.agents/agents/&lt;이름&gt;.md</c>에 쓸 전용 에이전트. 기본 시스템 프롬프트와 기본 도구(파일·터미널·하위 에이전트)를 빼고
    /// MCP 호출용 도구만 남긴다. 대화를 이어 가면 이 글은 처음 것으로 고정되므로, 바뀌는 안내는 여기 쓰지 않고 세션마다 따로 넘긴다.
    /// </summary>
    public static string AgentFile(bool webSearch)
        => $"""
            ---
            name: {AgentName(webSearch)}
            description: Pixel-art assistant inside Chickxel. Works only through the chickxel MCP tools.
            tools: {(webSearch ? "[" + WebSearchTool + "]" : "[]")}
            excludeDefaultComponents: true
            mainAgent: true
            subagent: false
            commandExecutionPolicy: "off"
            ---

            You are the assistant inside Chickxel, a pixel-art and sprite editor. Follow the Chickxel instructions given for this session.

            """.ReplaceLineEndings("\n");

    /// <summary>
    /// 시스템 프롬프트 뒤에 붙이는 도구 안내. agy는 MCP 도구의 입력 형식을 파일로만 남기고 AI에게 보여 주지 않는데 전용 에이전트에는 파일 읽기가 없으므로,
    /// 이름·설명·입력 스키마를 여기 적는다(없으면 <c>w</c> 대신 <c>width</c>처럼 짐작해 부름). <paramref name="tools"/>는 <c>tools/list</c>의 배열.
    /// </summary>
    public static string ToolGuide(string server, JsonArray tools)
    {
        var text = new StringBuilder();
        text.Append(
            $"""
            # Calling the {server} tools

            Every tool named in these instructions is a tool of the MCP server "{server}". Call each one with `{McpCallTool}`: ServerName "{server}", ToolName the tool's name, Arguments an object that matches the tool's input schema below exactly (same property names and types). These descriptions are complete: do not look for schema files and do not list resources. Other MCP servers are not available.

            """.ReplaceLineEndings("\n"));
        foreach (var tool in tools.OfType<JsonObject>())
        {
            if (Str(tool["name"]) is not { Length: > 0 } name) continue;
            text.Append("\n## ").Append(name).Append('\n');
            if (Str(tool["description"]) is { Length: > 0 } description) text.Append(description.Trim()).Append('\n');
            text.Append("Input schema: ").Append(tool["inputSchema"]?.ToJsonString(Readable) ?? "{}").Append('\n');
        }
        return text.ToString();
    }

    private static readonly JsonSerializerOptions Readable = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// <c>agy models</c> 출력(<c>값&lt;탭&gt;이름</c> 줄)을 모델 목록으로: 생각 정도마다 나뉜 줄(<c>-low</c>·<c>(Low)</c> 등)을 하나로 합친다.
    /// Orchestrator는 하위 에이전트에게 일을 넘기는 모델이라 전용 에이전트로는 쓸 수 없어 뺀다.
    /// </summary>
    public static IReadOnlyList<AntigravityModel> ParseModels(string output)
    {
        var list = new List<AntigravityModel>();
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int tab = line.IndexOf('\t');
            if (tab <= 0) continue;
            var id = LevelSuffix().Replace(line[..tab].Trim(), "");
            var name = LevelLabel().Replace(line[(tab + 1)..].Trim(), "");
            if (!ModelId().IsMatch(id) || name.Length == 0 || id.Contains("orchestrator", StringComparison.OrdinalIgnoreCase) || list.Any(m => m.Id == id)) continue;
            list.Add(new AntigravityModel(id, name));
        }
        return list;
    }

    /// <summary>
    /// <c>agy usage --json</c> 출력에서 <paramref name="model"/>이 쓰는 묶음의 한도(Gemini 모델과 Claude·GPT 모델은 한도가 따로). 읽지 못하면 빈 목록.
    /// </summary>
    public static IReadOnlyList<AntigravityLimit> ParseUsage(string json, string? model)
    {
        bool thirdParty = model is not null && !model.StartsWith("gemini", StringComparison.OrdinalIgnoreCase);
        var list = new List<AntigravityLimit>();
        try
        {
            if (JsonNode.Parse(json)?["command"]?["data"]?["groups"] is not JsonArray groups) return list;
            foreach (var bucket in groups.OfType<JsonObject>().SelectMany(g => g["buckets"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (Str(bucket["id"]) is not { } id || id.StartsWith("gemini", StringComparison.Ordinal) == thirdParty) continue;
                var window = Str(bucket["window"]) switch { "5h" => "five_hour", "weekly" => "seven_day", _ => null };
                if (window is null || bucket["remaining_fraction"] is not JsonValue v || !v.TryGetValue(out double remaining)) continue;
                DateTimeOffset? resets = DateTimeOffset.TryParse(Str(bucket["reset_time"]), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;
                list.Add(new AntigravityLimit(window, Math.Clamp(1 - remaining, 0, 1), resets));
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return [];
        }
        // 짧은 창(5시간)을 먼저
        return [.. list.OrderBy(l => l.Window == "five_hour" ? 0 : 1)];
    }

    /// <summary><c>agy login --status</c>의 "Signed in as 이메일 (방식)."에서 이메일과 방식. 모르는 글이면 둘 다 null.</summary>
    public static (string? Email, string? Method) ParseSignedIn(string output)
        => SignedIn().Match(output) is { Success: true } m ? (m.Groups["who"].Value, m.Groups["how"].Success ? m.Groups["how"].Value : null) : (null, null);

    /// <summary>
    /// ACP 도구 호출(<c>tool_call</c> 등)의 도구 이름과 인자. MCP 호출이면 <paramref name="server"/>에 서버 이름, 이름·인자는 그 안의 도구 것.
    /// </summary>
    public static (string Name, JsonObject? Input) ReadToolCall(JsonObject call, out string? server)
    {
        server = null;
        var name = Str(call["name"]) ?? Str(call["title"]) ?? "?";
        var input = call["rawInput"] as JsonObject ?? call["args"] as JsonObject;
        if (name != McpCallTool || input is null) return (name, input);
        server = Str(input["ServerName"]) ?? "";
        return (Str(input["ToolName"]) is { Length: > 0 } tool ? tool : name, Arguments(input["Arguments"]));
    }

    /// <summary>인자 묶음은 객체로 오지만 글로 적힌 JSON이어도 읽는다.</summary>
    private static JsonObject? Arguments(JsonNode? node)
    {
        if (node is JsonObject o) return o;
        if (Str(node) is not { Length: > 0 } text) return null;
        try
        {
            return JsonNode.Parse(text) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// agy가 허락을 물은 도구 호출을 허락할지: <paramref name="server"/>(chickxel) MCP 도구와, 켰을 때의 웹 검색만.
    /// 다른 MCP 서버·파일·명령은 모두 거절한다.
    /// </summary>
    public static bool Allows(JsonObject call, string server, bool webSearch)
    {
        var (name, _) = ReadToolCall(call, out var target);
        return target is not null ? target == server : webSearch && name == WebSearchTool;
    }

    /// <summary><c>session/request_permission</c>의 고를 것 가운데 허락(<paramref name="allow"/>) 또는 거절의 id. 없으면 null(취소로 답함).</summary>
    public static string? PermissionOption(JsonArray? options, bool allow)
    {
        var all = (options ?? []).OfType<JsonObject>().ToList();
        string[] kinds = allow ? ["allow_once", "allow_always"] : ["reject_once", "reject_always"];
        return kinds.Select(k => all.FirstOrDefault(o => Str(o["kind"]) == k)).FirstOrDefault(o => o is not null) is { } pick ? Str(pick["optionId"]) : null;
    }

    /// <summary>고른 생각 정도를 그 모델이 받는 값으로: 없으면 그보다 낮은 것 가운데 가장 높은 것, 그것도 없으면 null(모델 기본값).</summary>
    public static string? ClampLevel(string level, IReadOnlyCollection<string> offered)
    {
        if (offered.Contains(level)) return level;
        int at = Array.IndexOf(Levels, level);
        for (int i = at - 1; i >= 0; i--)
            if (offered.Contains(Levels[i])) return Levels[i];
        return null;
    }

    private static readonly string[] Levels = ["low", "medium", "high", "xhigh", "max"];

    private static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    [GeneratedRegex("-(?:low|medium|high|xhigh|max)$")]
    private static partial Regex LevelSuffix();

    [GeneratedRegex(@"\s*\((?:Low|Medium|High|XHigh|Extra|Max)\)$", RegexOptions.IgnoreCase)]
    private static partial Regex LevelLabel();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._/-]*$")]
    private static partial Regex ModelId();

    [GeneratedRegex(@"Signed in as (?<who>[^\s(]+)(?:\s*\((?<how>[^)]+)\))?", RegexOptions.IgnoreCase)]
    private static partial Regex SignedIn();
}
