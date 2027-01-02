using System.Text.Json.Nodes;
using Chickxel.Core.IO;

namespace Chickxel.Core.Tests;

/// <summary>Antigravity CLI(<c>agy</c>)와 주고받는 글 읽기·쓰기. 예시 글은 agy 1.6.7이 실제로 낸 모양.</summary>
public class AntigravityProtocolTests
{
    [Fact]
    public void Models_merge_thinking_levels_and_skip_orchestrators()
    {
        var models = AntigravityProtocol.ParseModels(
            "Fetching available models...\n" +
            "gemini-4-neon-high\tGemini Neon (High)\r\n" +
            "gemini-4-neon-xhigh\tGemini Neon (XHigh)\n" +
            "gemini-helium-low\tGemini Helium (Low)\n" +
            "gemini-pro-orchestrator-neon\tOrchestrator (Neon)\n" +
            "gemini-pro-orchestrator\tOrchestrator (Carbon)\n" +
            "claude-opus-5-5-medium\tClaude Opus 5.5 (Medium)\n");
        Assert.Equal(
            [new("gemini-4-neon", "Gemini Neon"), new("gemini-helium", "Gemini Helium"), new("claude-opus-5-5", "Claude Opus 5.5")],
            models);
        // 저장해 둔 목록(꼬리표 없음)도 같은 함수로 읽는다.
        Assert.Equal(models, AntigravityProtocol.ParseModels(string.Join('\n', models.Select(m => m.Id + "\t" + m.Name))));
        Assert.Empty(AntigravityProtocol.ParseModels("Error: not signed in"));
    }

    private const string Usage = """
        {"status":"SUCCESS","command":{"name":"usage","data":{"groups":[
          {"name":"Gemini Models","buckets":[
            {"id":"gemini-weekly","window":"weekly","remaining_fraction":0.75,"reset_time":"2027-01-09T04:43:55Z"},
            {"id":"gemini-5h","window":"5h","remaining_fraction":0.9,"reset_time":"2027-01-02T09:43:55Z"}]},
          {"name":"Claude and GPT models","buckets":[
            {"id":"3p-weekly","window":"weekly","remaining_fraction":1},
            {"id":"3p-5h","window":"5h","remaining_fraction":0.5},
            {"id":"3p-other","window":"monthly","remaining_fraction":0.1}]}]}}}
        """;

    [Fact]
    public void Usage_reads_the_group_of_the_model()
    {
        var gemini = AntigravityProtocol.ParseUsage(Usage, "gemini-4-neon");
        Assert.Equal(["five_hour", "seven_day"], gemini.Select(l => l.Window));
        Assert.Equal(0.1, gemini[0].Used, 6);
        Assert.Equal(0.25, gemini[1].Used, 6);
        Assert.Equal(new DateTimeOffset(2027, 1, 2, 9, 43, 55, TimeSpan.Zero), gemini[0].ResetsAt);
        Assert.Equal(gemini, AntigravityProtocol.ParseUsage(Usage, null));

        var claude = AntigravityProtocol.ParseUsage(Usage, "claude-opus-5-5");
        Assert.Equal([0.5, 0.0], claude.Select(l => l.Used));
        Assert.All(claude, l => Assert.Null(l.ResetsAt));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"command\":{\"data\":{\"groups\":[{\"buckets\":3}]}}}")]
    public void Usage_ignores_unknown_output(string json) => Assert.Empty(AntigravityProtocol.ParseUsage(json, null));

    [Fact]
    public void Signed_in_line()
    {
        Assert.Equal(("me@example.com", "Google OAuth"), AntigravityProtocol.ParseSignedIn("Signed in as me@example.com (Google OAuth)."));
        Assert.Equal((null, null), AntigravityProtocol.ParseSignedIn("Not signed in."));
    }

    private static JsonObject Call(string server, string tool, string arguments = "{\"x\":1}") => new()
    {
        ["toolCallId"] = "call_1",
        ["name"] = "call_mcp_tool",
        ["title"] = "MCP Tool " + tool,
        ["rawInput"] = new JsonObject { ["ServerName"] = server, ["ToolName"] = tool, ["Arguments"] = JsonNode.Parse(arguments) },
    };

    [Fact]
    public void Tool_call_names_the_mcp_tool()
    {
        var (name, input) = AntigravityProtocol.ReadToolCall(Call("chickxel", "fill_rect"), out var server);
        Assert.Equal(("chickxel", "fill_rect", 1), (server, name, (int)input!["x"]!));
        // 인자를 글로 적어 보내도 읽는다.
        (_, input) = AntigravityProtocol.ReadToolCall(Call("chickxel", "fill_rect", "\"{\\\"x\\\":2}\""), out _);
        Assert.Equal(2, (int)input!["x"]!);

        (name, input) = AntigravityProtocol.ReadToolCall(new JsonObject { ["name"] = "search_web", ["rawInput"] = new JsonObject { ["query"] = "q" } }, out server);
        Assert.Null(server);
        Assert.Equal(("search_web", "q"), (name, (string)input!["query"]!));
    }

    [Fact]
    public void Only_chickxel_tools_and_requested_web_search_are_allowed()
    {
        static JsonObject Plain(string name) => new() { ["name"] = name, ["rawInput"] = new JsonObject() };
        Assert.True(AntigravityProtocol.Allows(Call("chickxel", "get_document"), "chickxel", webSearch: false));
        Assert.False(AntigravityProtocol.Allows(Call("unityMCP", "read_console"), "chickxel", webSearch: true));
        Assert.False(AntigravityProtocol.Allows(Call("", "get_document"), "chickxel", webSearch: true));
        Assert.True(AntigravityProtocol.Allows(Plain("search_web"), "chickxel", webSearch: true));
        Assert.False(AntigravityProtocol.Allows(Plain("search_web"), "chickxel", webSearch: false));
        foreach (var name in new[] { "run_command", "read_file", "write_file", "edit_file", "call_mcp_tool", "chickxel" })
            Assert.False(AntigravityProtocol.Allows(Plain(name), "chickxel", webSearch: true), name);
        // 인자가 없는 MCP 호출은 어느 서버인지 모르므로 막는다.
        Assert.False(AntigravityProtocol.Allows(new JsonObject { ["name"] = "call_mcp_tool" }, "chickxel", webSearch: true));
    }

    [Fact]
    public void Permission_answers_pick_the_matching_option()
    {
        var options = JsonNode.Parse("""[{"optionId":"allow","name":"Allow","kind":"allow_once"},{"optionId":"deny","name":"Deny","kind":"reject_once"}]""") as JsonArray;
        Assert.Equal("allow", AntigravityProtocol.PermissionOption(options, allow: true));
        Assert.Equal("deny", AntigravityProtocol.PermissionOption(options, allow: false));
        Assert.Null(AntigravityProtocol.PermissionOption(null, allow: true));
        // 거절할 것이 없다고 허락을 고르지 않는다.
        var allowOnly = JsonNode.Parse("""[{"optionId":"allow","kind":"allow_always"}]""") as JsonArray;
        Assert.Null(AntigravityProtocol.PermissionOption(allowOnly, allow: false));
    }

    [Theory]
    [InlineData("xhigh", "low,medium,high,xhigh", "xhigh")]
    [InlineData("xhigh", "low,medium,high", "high")]
    [InlineData("low", "medium,high", null)]
    [InlineData("high", "", null)]
    public void Level_falls_back_to_the_nearest_lower_one(string level, string offered, string? expected)
        => Assert.Equal(expected, AntigravityProtocol.ClampLevel(level, offered.Split(',', StringSplitOptions.RemoveEmptyEntries)));

    [Fact]
    public void Agent_files_drop_the_default_tools()
    {
        var plain = AntigravityProtocol.AgentFile(webSearch: false);
        Assert.StartsWith("---\nname: chickxel\n", plain);
        Assert.Contains("\ntools: []\n", plain);
        Assert.Contains("\nexcludeDefaultComponents: true\n", plain);
        Assert.DoesNotContain('\r', plain);
        var web = AntigravityProtocol.AgentFile(webSearch: true);
        Assert.StartsWith("---\nname: chickxel-web\n", web);
        Assert.Contains("\ntools: [search_web]\n", web);
    }

    [Fact]
    public void Tool_guide_lists_every_schema()
    {
        var tools = JsonNode.Parse("""
            [{"name":"fill_rect","description":"Fills a rectangle <now>.","inputSchema":{"type":"object","properties":{"w":{"type":"integer"}},"required":["w"]}},
             {"name":"get_document","description":"Reads."},
             {"description":"no name"}]
            """)!.AsArray();
        var guide = AntigravityProtocol.ToolGuide("chickxel", tools);
        Assert.Contains("ServerName \"chickxel\"", guide);
        Assert.Contains("## fill_rect\nFills a rectangle <now>.\nInput schema: {\"type\":\"object\",\"properties\":{\"w\":{\"type\":\"integer\"}},\"required\":[\"w\"]}\n", guide);
        Assert.Contains("## get_document\nReads.\nInput schema: {}\n", guide);
        Assert.Equal(2, guide.Split("\n## ").Length - 1);
    }
}
