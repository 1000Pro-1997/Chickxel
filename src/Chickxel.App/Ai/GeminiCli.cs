using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

/// <summary>
/// Google Gemini CLI(<c>gemini</c>, 베타). 2026년 6월부터 개인 Google 로그인(무료·AI Pro·Ultra)은 Gemini CLI에서 막혀,
/// 유료 Gemini API 키·Vertex AI·기업용 Gemini Code Assist로 인증한 사용자만 쓸 수 있다. 인증은 Gemini CLI가 보관하고(Chickxel은 키를 받지 않음),
/// 로그인 상태는 프로세스를 띄우지 않고 Gemini CLI와 같은 곳(환경 변수, <c>~/.gemini/settings.json</c>의 인증 방식, <c>~/.gemini/.env</c>)에서 본다.
/// 대화는 <see cref="GeminiSession"/>.
/// </summary>
public sealed class GeminiProvider : AiProvider
{
    public override string Id => "gemini";
    public override string Name => "Gemini";
    public override bool IsBeta => true;
    public override string ProductName => "Gemini CLI";
    public override string Command => "gemini";
    public override string NpmPackage => "@google/gemini-cli";
    public override string AccountText => UiStrings.Gemini_AccountText;
    public override string ChooserTip => UiStrings.Gemini_ChooserTip;
    /// <summary>로그인 명령이 따로 없다: 인자 없이 띄운 대화형 <c>gemini</c>가 처음에 인증 방식을 묻는다.</summary>
    public override IReadOnlyList<string> LoginArgs { get; } = [];
    public override bool LoginTakesCode => false;
    /// <summary>Gemini CLI는 이 변수의 키로 Gemini API를 쓴다(시스템 설정에서 인증 방식도 API 키로 정함 — <see cref="GeminiConfig.WriteSystemSettings"/>).</summary>
    public override string? ApiKeyVariable => "GEMINI_API_KEY";
    public override string? ApiKeyUrl => "https://aistudio.google.com/apikey";
    public override bool SupportsHiddenLogin => false;
    public override IReadOnlyList<string>? LogoutArgs => null;
    public override string PathExample => UiStrings.Gemini_PathExample;

    public override IReadOnlyList<(string Title, string Command)> InstallCommands
    {
        get
        {
            (string, string) npm = ("npm (macOS · Linux · Windows)", "npm install -g @google/gemini-cli");
            (string, string) brew = ("Homebrew (macOS)", "brew install gemini-cli");
            return OperatingSystem.IsMacOS() ? [brew, npm] : [npm];
        }
    }

    public override string? GetPathOverride(AppSettings settings) => settings.GeminiPath;
    public override void SetPathOverride(AppSettings settings, string? path) => settings.GeminiPath = path;
    public override string? GetModel(AppSettings settings) => settings.GeminiModel;
    public override void SetModel(AppSettings settings, string? model) => settings.GeminiModel = model;

    public override Task<AuthStatus> GetAuthStatusAsync(string path, CancellationToken cancellationToken = default)
        => Task.FromResult(ApiKeyStatus ?? GeminiConfig.Auth());

    public override IReadOnlyList<ModelChoice> Models(AppSettings settings)
    {
        var list = new List<ModelChoice>
        {
            new(null, UiStrings.Gemini_Model_Default, UiStrings.Gemini_Model_DefaultTip),
            new("pro", "Pro", UiStrings.Gemini_Model_ProTip),
            new("flash", "Flash", UiStrings.Gemini_Model_FlashTip),
            new("flash-lite", "Flash Lite", UiStrings.Gemini_Model_FlashLiteTip),
        };
        if (settings.GeminiModel is { Length: > 0 } custom && list.All(c => c.Value != custom))
            list.Add(new ModelChoice(custom, custom, UiStrings.S_CodexCli_Models_58FF126F54));
        return list;
    }

    public override IChatSession CreateSession(string path, McpServer mcp, Func<string> systemPrompt, McpScope scope) => new GeminiSession(path, mcp, systemPrompt, scope);
}

/// <summary>Gemini CLI 설정 폴더·인증 확인·Chickxel이 넘기는 시스템 설정 파일.</summary>
internal static class GeminiConfig
{
    /// <summary>MCP 토큰을 넘기는 환경 변수(설정 파일에는 토큰 대신 이 변수 이름만 씀 — Gemini CLI가 설정 글의 <c>${…}</c>를 풀어 씀).</summary>
    internal const string TokenVariable = "CHICKXEL_MCP_TOKEN";

    /// <summary>Gemini CLI 설정 폴더(<c>$GEMINI_CLI_HOME/.gemini</c> 또는 <c>~/.gemini</c>).</summary>
    internal static string Folder
        => Path.Combine(Environment.GetEnvironmentVariable("GEMINI_CLI_HOME") is { Length: > 0 } home ? AiCli.ExpandHome(home) : AiCli.Home, ".gemini");

    /// <summary>
    /// 인증 상태(프로세스를 띄우지 않음): Gemini CLI가 헤드리스로 쓰는 순서와 같게 사용자 설정의 인증 방식, 인증 환경 변수, <c>.env</c>의 API 키를 본다.
    /// 아무것도 없으면 로그인 안 됨(터미널에서 <c>gemini</c>를 띄워 인증 방식을 고르게 함).
    /// </summary>
    internal static AuthStatus Auth()
    {
        if (SelectedAuthType() is { } type) return new AuthStatus(true, null, null, AuthName(type), null);
        if (Environment.GetEnvironmentVariable("GOOGLE_GENAI_USE_GCA") == "true") return new AuthStatus(true, null, null, AuthName("oauth-personal"), null);
        if (Environment.GetEnvironmentVariable("GOOGLE_GENAI_USE_VERTEXAI") == "true") return new AuthStatus(true, null, null, AuthName("vertex-ai"), null);
        if (Environment.GetEnvironmentVariable("GOOGLE_GEMINI_BASE_URL") is { Length: > 0 }) return new AuthStatus(true, null, null, AuthName("gateway"), null);
        if (ApiKey() is not null) return new AuthStatus(true, null, null, AuthName("gemini-api-key"), null);
        return new AuthStatus(false, null, null, null, null);
    }

    private static string AuthName(string type) => type switch
    {
        "gemini-api-key" => UiStrings.Gemini_Auth_ApiKey,
        "vertex-ai" => "Vertex AI",
        "oauth-personal" => UiStrings.Gemini_Auth_Google,
        "compute-default-credentials" or "cloud-shell" => "Google Cloud",
        _ => type,
    };

    /// <summary>사용자 설정(<c>settings.json</c>)에서 고른 인증 방식(<c>security.auth.selectedType</c>, 예전 <c>selectedAuthType</c>). 없으면 null.</summary>
    private static string? SelectedAuthType()
    {
        try
        {
            var file = Path.Combine(Folder, "settings.json");
            if (!File.Exists(file)) return null;
            var root = JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return AiCli.Str(root?["security"]?["auth"]?["selectedType"]) is { Length: > 0 } type ? type
                : AiCli.Str(root?["selectedAuthType"]) is { Length: > 0 } legacy ? legacy : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Gemini API 키: 환경 변수 <c>GEMINI_API_KEY</c>·<c>GOOGLE_API_KEY</c>, 없으면 Gemini CLI가 읽는 <c>~/.gemini/.env</c>·<c>~/.env</c>의 같은 이름.
    /// Gemini CLI가 운영체제 키 보관함에 넣은 키는 읽지 않는다. 없으면 null.
    /// </summary>
    internal static string? ApiKey()
    {
        foreach (var name in KeyNames)
            if (Environment.GetEnvironmentVariable(name) is { Length: > 0 } key) return key.Trim();
        foreach (var file in new[] { Path.Combine(Folder, ".env"), Path.Combine(AiCli.Home, ".env") })
            if (EnvFileKey(file) is { } key) return key;
        return null;
    }

    private static readonly string[] KeyNames = ["GEMINI_API_KEY", "GOOGLE_API_KEY"];

    /// <summary><c>.env</c> 파일의 <c>GEMINI_API_KEY=…</c>(따옴표·<c>export</c> 허용). 없거나 읽지 못하면 null.</summary>
    private static string? EnvFileKey(string file)
    {
        try
        {
            if (!File.Exists(file)) return null;
            foreach (var raw in File.ReadLines(file))
            {
                var line = raw.Trim();
                if (line.StartsWith("export ", StringComparison.Ordinal)) line = line[7..].TrimStart();
                int eq = line.IndexOf('=');
                if (eq <= 0 || !KeyNames.Contains(line[..eq].Trim(), StringComparer.Ordinal)) continue;
                var value = line[(eq + 1)..].Trim().Trim('"', '\'');
                if (value.Length > 0) return value;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
        return null;
    }

    /// <summary>Chickxel이 Gemini CLI를 띄우는 임시 폴더.</summary>
    internal static string TempFolder => Path.Combine(Path.GetTempPath(), "chickxel-gemini");

    /// <summary>
    /// <c>GEMINI_CLI_SYSTEM_SETTINGS_PATH</c>로 넘길 시스템 설정(사용자 설정보다 앞섬 — 사용자 파일은 고치지 않음): chickxel MCP 서버(묻지 않고 허용,
    /// 그림 생성처럼 오래 걸리는 도구도 기다림), 그 서버만 허용, 기본 도구는 웹 검색(<paramref name="webSearch"/>일 때)이나 읽기 하나만,
    /// 작업 폴더 신뢰 확인 끔, GEMINI.md 같은 문맥 파일 읽지 않음. 토큰은 <see cref="TokenVariable"/> 환경 변수로 넘긴다. 파일 경로를 돌려준다.
    /// </summary>
    internal static string WriteSystemSettings(McpServer mcp, bool webSearch)
    {
        mcp.Start();
        var settings = new JsonObject
        {
            ["mcpServers"] = new JsonObject
            {
                [McpServer.ServerName] = new JsonObject
                {
                    ["httpUrl"] = mcp.Url,
                    ["headers"] = new JsonObject { ["Authorization"] = "Bearer ${" + TokenVariable + "}" },
                    ["trust"] = true,
                    ["timeout"] = CodexSession.ToolTimeoutSeconds * 1000,
                },
            },
            ["mcp"] = new JsonObject { ["allowed"] = new JsonArray(McpServer.ServerName) },
            ["tools"] = new JsonObject { ["core"] = webSearch ? new JsonArray("google_web_search", "web_fetch") : new JsonArray("read_file") },
            ["security"] = AiProvider.Gemini.ApiKey is null
                ? new JsonObject { ["folderTrust"] = new JsonObject { ["enabled"] = false } }
                // Chickxel에 넣은 API 키로 쓰면 사용자 설정의 인증 방식(Google 로그인 등) 대신 API 키를 쓰게 한다
                : new JsonObject { ["folderTrust"] = new JsonObject { ["enabled"] = false }, ["auth"] = new JsonObject { ["selectedType"] = "gemini-api-key" } },
            ["context"] = new JsonObject { ["fileName"] = "CHICKXEL-NO-CONTEXT.md" },
        };
        Directory.CreateDirectory(TempFolder);
        var file = Path.Combine(TempFolder, (webSearch ? "system-settings-web" : "system-settings") + (AiProvider.Gemini.ApiKey is null ? "" : "-key") + ".json");
        // 다른 세션이 읽는 중일 수 있으므로 새 파일에 쓴 뒤 바꿔 넣는다(내용은 같은 서버면 늘 같음).
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(temp, settings.ToJsonString(), new UTF8Encoding(false));
        File.Move(temp, file, overwrite: true);
        return file;
    }

    /// <summary>Gemini CLI의 MCP 도구 이름(<c>mcp_chickxel_get_document</c> 등)에서 chickxel 접두어를 뗀다.</summary>
    internal static string ToolName(string name)
    {
        foreach (var prefix in new[] { "mcp_" + McpServer.ServerName + "_", McpServer.ServerName + "__", McpServer.ServerName + "_" })
            if (name.StartsWith(prefix, StringComparison.Ordinal)) return name[prefix.Length..];
        return name;
    }

    /// <summary>인증이 없거나 풀렸거나 막힌 계정이라는 오류 글인지(로그인 화면으로 돌아감).</summary>
    internal static bool IsAuthError(string text)
        => text.Contains("API key not valid", StringComparison.OrdinalIgnoreCase) || text.Contains("API_KEY_INVALID", StringComparison.Ordinal)
           || text.Contains("Please set an Auth method", StringComparison.OrdinalIgnoreCase) || text.Contains("IneligibleTier", StringComparison.Ordinal)
           || text.Contains("no longer supported for Gemini Code Assist", StringComparison.OrdinalIgnoreCase)
           || text.Contains("UNAUTHENTICATED", StringComparison.Ordinal) || text.Contains("401", StringComparison.Ordinal);
}

/// <summary>
/// Gemini CLI 대화 하나(베타). 메시지마다 헤드리스 <c>gemini -o stream-json</c>(이어 가면 <c>--resume &lt;세션&gt;</c>) 프로세스를 하나 띄워
/// JSONL 이벤트를 읽는다. 메시지는 표준 입력으로, 첨부 그림은 작업 폴더에 저장해 <c>@attach/…</c>로 붙인다(Gemini CLI가 그림으로 읽어 보냄).
/// 시스템 프롬프트는 <c>GEMINI_SYSTEM_MD</c> 파일로 기본 시스템 프롬프트를 대신하고, MCP·도구는 <see cref="GeminiConfig.WriteSystemSettings"/>의 시스템 설정으로 정한다.
/// 사용자의 Gemini CLI 인증·기본 모델은 그대로 쓴다. 이어 가기에 실패하면 새 대화로 같은 메시지를 다시 보낸다. 이벤트는 모두 UI 스레드에서 발생한다.
/// </summary>
public sealed class GeminiSession : IChatSession
{
    private readonly string _geminiPath;
    private readonly McpServer _mcp;
    private readonly Func<string> _systemPrompt;
    private readonly McpScope _scope;
    private readonly HashSet<string> _shownNotices = new(StringComparer.Ordinal);
    /// <summary>이 세션의 시스템 프롬프트 파일(프로세스를 띄울 때마다 다시 씀).</summary>
    private readonly string _promptFile = Path.Combine(GeminiConfig.TempFolder, "prompt-" + Guid.NewGuid().ToString("N") + ".md");
    private Process? _process;
    /// <summary>프로세스 세대. 끝낸 프로세스에서 늦게 온 이벤트를 걸러 낸다.</summary>
    private int _generation;
    private string? _pendingText, _lastError;
    private List<string> _pendingImages = [];
    private bool _resuming, _sawInit;
    /// <summary>스트리밍 중인 답 글(도구 호출·차례 끝에서 한 블록으로 마침).</summary>
    private readonly StringBuilder _text = new();
    private bool _textOpen;
    private McpCounters _mcpSince;
    private bool _mcpProblemShown;

    public GeminiSession(string geminiPath, McpServer mcp, Func<string> systemPrompt, McpScope scope)
    {
        _geminiPath = geminiPath;
        _mcp = mcp;
        _systemPrompt = systemPrompt;
        _scope = scope;
    }

    public string? Model { get; set; }

    /// <summary>Gemini CLI는 프로젝트 폴더의 GEMINI.md·파일을 읽지 않도록 늘 같은 빈 작업 폴더에서 돈다(세션 기록도 그 폴더에 묶임 — 이 값은 쓰지 않음).</summary>
    public string? WorkingDirectory { get; set; }

    /// <summary>Gemini CLI 세션 ID(이어 가기용).</summary>
    public string? SessionId { get; private set; }

    /// <summary>늘 같은 작업 폴더에서 돌므로 남길 폴더가 없다.</summary>
    public string? SessionDirectory => null;

    public bool IsTurnActive { get; private set; }

    // Gemini CLI는 실제 모델 ID를 차례마다 알려 주지 않는다(init의 model은 넘긴 값 그대로).
    public event Action<string>? ModelResolved { add { } remove { } }
    public event Action? TextStarted;
    public event Action<string>? TextDelta;
    public event Action<string, string?>? BlockStarted;
    public event Action<int>? BlockProgress;
    public event Action<string>? AssistantText;
    public event Action<ToolUseInfo>? ToolUse;
    public event Action<ToolResultInfo>? ToolResult;
    public event Action<TurnResult>? TurnCompleted;
    public event Action<ExitInfo>? Exited;
    public event Action<string>? Notice;
    public event Action<string>? McpProblem;

    private static string WorkFolder => Path.Combine(GeminiConfig.TempFolder, "work");

    public void Send(string text, IReadOnlyList<byte[]> pngImages)
    {
        DeleteImages();
        var dir = Path.Combine(WorkFolder, "attach");
        Directory.CreateDirectory(dir);
        var images = new List<string>(pngImages.Count);
        foreach (var png in pngImages)
        {
            var file = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".png");
            File.WriteAllBytes(file, png);
            images.Add(file);
        }
        _pendingText = text.Length > 0 ? text : UiStrings.S_CodexCli_Send_08F762A264;
        _pendingImages = images;
        IsTurnActive = true;
        try
        {
            StartProcess();
        }
        catch
        {
            IsTurnActive = false;
            DeleteImages();
            throw;
        }
    }

    public void Cancel()
    {
        KillProcess();
        IsTurnActive = false;
        _pendingText = null;
        _textOpen = false;
        _text.Clear();
        DeleteImages();
    }

    public void Restart() => Cancel();

    public void Reset()
    {
        Cancel();
        SessionId = null;
        _shownNotices.Clear();
        _mcpProblemShown = false;
    }

    public void Resume(string sessionId, string? directory)
    {
        Reset();
        SessionId = sessionId;
    }

    public void Dispose()
    {
        Cancel();
        try
        {
            File.Delete(_promptFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void StartProcess()
    {
        Directory.CreateDirectory(WorkFolder);
        var settingsFile = GeminiConfig.WriteSystemSettings(_mcp, AiCli.AllowsWebSearch(_scope));
        File.WriteAllText(_promptFile, _systemPrompt(), new UTF8Encoding(false));
        var args = new List<string> { "-o", "stream-json", "--allowed-mcp-server-names", McpServer.ServerName, "--skip-trust" };
        if (SessionId is not null) args.AddRange(["--resume", SessionId]);
        if (!string.IsNullOrEmpty(Model)) args.AddRange(["-m", Model]);

        var psi = AiCli.CreateStartInfo(_geminiPath, args, WorkFolder, true);
        psi.Environment["GEMINI_CLI_SYSTEM_SETTINGS_PATH"] = settingsFile;
        psi.Environment["GEMINI_SYSTEM_MD"] = _promptFile;
        psi.Environment[GeminiConfig.TokenVariable] = _mcp.TokenFor(_scope);
        psi.Environment["NO_COLOR"] = "1";
        AiProvider.Gemini.ApplyApiKey(psi);
        var p = new Process { StartInfo = psi };
        var stderr = new StringBuilder();
        _mcpSince = _mcp.Counters;
        p.Start();
        var stderrDone = AiCli.CollectErrorTail(p, stderr);
        int gen = ++_generation;
        _process = p;
        _resuming = SessionId is not null;
        _sawInit = false;
        _lastError = null;
        _textOpen = false;
        _text.Clear();
        var stdin = p.StandardInput;
        var prompt = PromptWithImages();
        _ = Task.Run(() =>
        {
            try
            {
                stdin.Write(prompt);
                stdin.Close();
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
            {
                // 프로세스가 죽었으면 읽기 스레드가 끝을 알린다.
            }
        });
        AiCli.StartJsonLineReader(p, "gemini-stdout", stderr, stderrDone, stripAnsi: true,
            obj => Handle(gen, obj), (code, tail) => OnExit(gen, code, tail));
    }

    /// <summary>보낼 글 뒤에 첨부 그림을 작업 폴더 기준 <c>@</c> 경로로 붙인다(붙인 순서 = 글 속 [Image #N] 순서).</summary>
    private string PromptWithImages()
    {
        var text = _pendingText ?? "";
        if (_pendingImages.Count == 0) return text;
        var refs = string.Join(' ', _pendingImages.Select(f => "@attach/" + Path.GetFileName(f)));
        return text + "\n\n" + string.Format(global::System.Globalization.CultureInfo.InvariantCulture, "Attached images, in order: {0}", refs);
    }

    private void KillProcess()
    {
        _generation++;
        var p = _process;
        _process = null;
        if (p is not null) AiCli.Kill(p);
    }

    private void DeleteImages()
    {
        foreach (var f in _pendingImages)
        {
            try
            {
                File.Delete(f);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
        _pendingImages = [];
    }

    /// <summary>프로세스가 끝남: 차례가 끝나지 않았으면 이어 가기 실패(새 대화로 다시)·인증 문제·오류로 마친다.</summary>
    private void OnExit(int gen, int code, string stderrTail)
    {
        if (gen != _generation) return;
        _process = null;
        if (!IsTurnActive)
        {
            DeleteImages();
            return;
        }
        if (_resuming && !_sawInit && _pendingText is not null && !GeminiConfig.IsAuthError(stderrTail))
        {
            RestartFresh();
            return;
        }
        FlushText();
        IsTurnActive = false;
        _pendingText = null;
        DeleteImages();
        if (_lastError is not null || GeminiConfig.IsAuthError(stderrTail))
        {
            var message = _lastError ?? stderrTail;
            TurnCompleted?.Invoke(new TurnResult(true, null, message, null, null, GeminiConfig.IsAuthError(message) || GeminiConfig.IsAuthError(stderrTail)));
        }
        else
            Exited?.Invoke(new ExitInfo(code, stderrTail));
    }

    /// <summary>이전 대화를 이어 가지 못함(세션 기록 없음 등): 새 대화로 같은 메시지를 다시 보낸다.</summary>
    private void RestartFresh()
    {
        KillProcess();
        SessionId = null;
        Notice?.Invoke(UiStrings.S_CodexCli_RestartFresh_C0DA978EB6);
        try
        {
            StartProcess();
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            IsTurnActive = false;
            _pendingText = null;
            DeleteImages();
            Exited?.Invoke(new ExitInfo(-1, ex.Message));
        }
    }

    private void Handle(int gen, JsonObject o)
    {
        if (gen != _generation) return;
        switch (AiCli.Str(o["type"]))
        {
            case "init":
                _sawInit = true;
                if (AiCli.Str(o["session_id"]) is { Length: > 0 } id) SessionId = id;
                break;
            case "message" when AiCli.Str(o["role"]) == "assistant":
                if (AiCli.Str(o["content"]) is not { Length: > 0 } delta) break;
                if (!_textOpen)
                {
                    _textOpen = true;
                    _text.Clear();
                    BlockStarted?.Invoke("text", null);
                    TextStarted?.Invoke();
                }
                _text.Append(delta);
                BlockProgress?.Invoke(delta.Length);
                TextDelta?.Invoke(delta);
                break;
            case "tool_use":
                FlushText();
                var name = GeminiConfig.ToolName(AiCli.Str(o["tool_name"]) ?? "?");
                BlockStarted?.Invoke("tool_use", name);
                ToolUse?.Invoke(new ToolUseInfo(AiCli.Str(o["tool_id"]) ?? "", name, o["parameters"] as JsonObject));
                break;
            case "tool_result":
                var error = AiCli.Str(o["error"]?["message"]);
                bool failed = error is not null || AiCli.Str(o["status"]) == "error";
                ToolResult?.Invoke(new ToolResultInfo(AiCli.Str(o["tool_id"]) ?? "", failed, Short(error ?? AiCli.Str(o["output"]) ?? "")));
                break;
            case "error":
                // 경고(반복 감지 등)는 알리기만 하고, 오류는 기억해 두었다가 차례가 실패하면 이유로 쓴다.
                if (AiCli.Str(o["message"]) is { Length: > 0 } message)
                {
                    if (AiCli.Str(o["severity"]) == "error") _lastError = message;
                    ShowNotice(message);
                }
                break;
            case "result":
                FlushText();
                if (AiCli.Str(o["status"]) == "error")
                {
                    var reason = AiCli.Str(o["error"]?["message"]) ?? _lastError ?? UiStrings.S_CodexCli_Handle_5F455D112B;
                    Finish(new TurnResult(true, null, reason, null, null, GeminiConfig.IsAuthError(reason)));
                    break;
                }
                if (!_mcpProblemShown && !_mcp.ToolsListedSince(_mcpSince))
                {
                    _mcpProblemShown = true;
                    McpProblem?.Invoke(_mcp.DescribeProblem(_mcpSince, null));
                }
                Finish(new TurnResult(false, null, null, null, AiCli.Num(o["stats"]?["duration_ms"])));
                break;
        }
    }

    /// <summary>스트리밍하던 답 글을 한 블록으로 마친다.</summary>
    private void FlushText()
    {
        if (!_textOpen) return;
        _textOpen = false;
        var text = _text.ToString();
        _text.Clear();
        if (text.Trim().Length > 0) AssistantText?.Invoke(text.Trim());
    }

    private void Finish(TurnResult result)
    {
        if (!IsTurnActive) return;
        IsTurnActive = false;
        _pendingText = null;
        TurnCompleted?.Invoke(result);
    }

    private void ShowNotice(string text)
    {
        if (_shownNotices.Add(text)) Notice?.Invoke(text);
    }

    private static string Short(string text)
    {
        text = text.Trim();
        return text.Length > 300 ? text[..300] + "…" : text;
    }
}
