using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.IO;

namespace Chickxel.App.Ai;

/// <summary>
/// Google Antigravity CLI(<c>agy</c>, 베타). 사용자가 <c>agy login</c>으로 로그인한 Google 계정(Google AI Pro·Ultra 등)의 사용 한도로 대화한다.
/// Gemini CLI와는 다른 프로그램이며 계정·한도도 따로다. 로그인 정보는 agy가 운영체제 키 보관함에 두고 Chickxel은 읽지 않는다.
/// 대화는 agy가 외부 화면용으로 제공하는 ACP 서버(<c>agy acp</c>)로 한다(<see cref="AntigravitySession"/>).
/// </summary>
public sealed class AntigravityProvider : AiProvider
{
    /// <summary>모델 목록을 아직 읽지 못했을 때 보일 것(값 → 이름).</summary>
    private static readonly AntigravityModel[] KnownModels =
    [
        new("gemini-4-neon", "Gemini Neon"),
        new("gemini-4-carbon", "Gemini Carbon"),
        new("gemini-helium", "Gemini Helium"),
        new("gemini-4-hydrogen", "Gemini Hydrogen"),
        new("claude-opus-5-5", "Claude Opus 5.5"),
        new("claude-sonnet-5-5", "Claude Sonnet 5.5"),
    ];

    public override string Id => "antigravity";
    public override string Name => "Antigravity";
    public override bool IsBeta => true;
    public override string ProductName => "Antigravity CLI";
    public override string Command => "agy";
    /// <summary>npm으로 받는 프로그램이 아니고 스스로 업데이트하므로 새 버전을 확인하지 않는다.</summary>
    public override string? NpmPackage => null;
    public override string AccountText => UiStrings.Antigravity_AccountText;
    public override string ChooserTip => UiStrings.Antigravity_ChooserTip;
    public override IReadOnlyList<string> LoginArgs { get; } = ["login"];
    public override bool LoginTakesCode => false;
    public override bool SupportsHiddenLogin => false;
    public override string PathExample => UiStrings.FormatAntigravity_PathExample(path: OperatingSystem.IsWindows() ? @"C:\Users\me\AppData\Local\agy\bin\agy.exe" : "/Users/me/.local/bin/agy");
    public override IReadOnlyList<string> EffortLevels { get; } = ["low", "medium", "high", "xhigh"];

    public override IReadOnlyList<(string Title, string Command)> InstallCommands
    {
        get
        {
            (string, string) unix = ("macOS · Linux", AntigravityConfig.UnixInstall);
            (string, string) win = ("Windows (PowerShell)", AntigravityConfig.WindowsInstall);
            return OperatingSystem.IsWindows() ? [win, unix] : [unix, win];
        }
    }

    public override string? GetPathOverride(AppSettings settings) => settings.AntigravityPath;
    public override void SetPathOverride(AppSettings settings, string? path) => settings.AntigravityPath = path;
    public override string? GetModel(AppSettings settings) => settings.AntigravityModel;
    public override void SetModel(AppSettings settings, string? model) => settings.AntigravityModel = model;

    /// <summary>공식 설치 스크립트가 넣는 곳(Windows). macOS·Linux는 <c>~/.local/bin</c>이라 공통 탐색이 찾는다.</summary>
    protected override IEnumerable<string> ExtraCandidates()
    {
        if (OperatingSystem.IsWindows() && Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) is { Length: > 0 } local)
            yield return Path.Combine(local, "agy", "bin", "agy.exe");
    }

    public override async Task<AuthStatus> GetAuthStatusAsync(string path, CancellationToken cancellationToken = default)
    {
        // 끝 코드 0 = 로그인됨("Signed in as … (Google OAuth)."), 1 = 로그인 안 됨
        var run = await AiCli.RunAsync(path, ["login", "--status"], cancellationToken).ConfigureAwait(false);
        if (run.Error is { } error) return new AuthStatus(false, null, null, null, error);
        var text = AiCli.StripAnsi((run.Stdout + "\n" + run.Stderr).Trim());
        if (run.ExitCode != 0) return new AuthStatus(false, null, null, null, run.ExitCode == 1 ? null : AiCli.Tail(text, 600));
        await AntigravityConfig.LoadModelsAsync(path, cancellationToken).ConfigureAwait(false);
        var (email, method) = AntigravityProtocol.ParseSignedIn(text);
        return new AuthStatus(true, email, null, method is null || method.Contains("Google", StringComparison.OrdinalIgnoreCase) ? UiStrings.Antigravity_Auth_Google : method, null);
    }

    public override IReadOnlyList<ModelChoice> Models(AppSettings settings)
    {
        var models = AntigravityConfig.Models is { Count: > 0 } loaded ? loaded : KnownModels;
        var standard = settings.AntigravityDefaultModel;
        var list = new List<ModelChoice>
        {
            new(null, standard is null ? UiStrings.Antigravity_Model_Default
                    : string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_CodexCli_Models_7FE99F2479, models.FirstOrDefault(m => m.Id == standard)?.Name ?? standard),
                UiStrings.Antigravity_Model_DefaultTip),
        };
        foreach (var m in models) list.Add(new ModelChoice(m.Id, m.Name, m.Id));
        if (settings.AntigravityModel is { Length: > 0 } custom && list.All(c => c.Value != custom))
            list.Add(new ModelChoice(custom, custom, UiStrings.S_CodexCli_Models_58FF126F54));
        return list;
    }

    public override bool RememberResolved(AppSettings settings, string? requested, string actual)
    {
        if (requested is not null || settings.AntigravityDefaultModel == actual) return false;
        settings.AntigravityDefaultModel = actual;
        return true;
    }

    public override IChatSession CreateSession(string path, McpServer mcp, Func<string> systemPrompt, McpScope scope) => new AntigravitySession(path, mcp, systemPrompt, scope);
}

/// <summary>Antigravity CLI의 설치 명령, Chickxel 전용 폴더, 모델 목록, 오류 판별.</summary>
internal static class AntigravityConfig
{
    internal const string UnixInstall = "curl -fsSL https://antigravity.google/cli/install.sh | bash";
    internal const string WindowsInstall = "irm https://antigravity.google/cli/install.ps1 | iex";

    private static string Folder => Path.Combine(Platform.AppFolder, "Antigravity");

    /// <summary>
    /// <c>--gemini-dir</c>로 넘기는 전용 설정·대화 기록 폴더. 사용자의 <c>~/.gemini</c>에 있는 MCP 서버·hooks·skills가 섞이지 않고, 사용자 파일도 고치지 않는다.
    /// 로그인은 운영체제 키 보관함에 있어 그대로 쓴다.
    /// </summary>
    internal static string DataFolder => Path.Combine(Folder, "data");

    /// <summary>모든 대화가 도는 작업 폴더(전용 에이전트 파일만 있음).</summary>
    internal static string WorkFolder => Path.Combine(Folder, "work");

    private static string ModelsFile => Path.Combine(Folder, "models.txt");

    /// <summary>읽어 둔 모델 목록(아직이면 빈 목록).</summary>
    internal static IReadOnlyList<AntigravityModel> Models { get; private set; } = [];

    private static readonly ConcurrentDictionary<string, Task> ModelLoads = new();

    /// <summary>
    /// 그 계정이 쓸 수 있는 모델을 <c>agy models</c>로 읽는다(실행 파일마다 앱을 켜 둔 동안 한 번). 지난번에 읽어 둔 것이 있으면 그것을 바로 쓰고 새 목록은 뒤에서 받는다.
    /// </summary>
    internal static async Task LoadModelsAsync(string path, CancellationToken cancellationToken)
    {
        if (Models.Count == 0) Models = ReadSavedModels();
        var load = ModelLoads.GetOrAdd(path, static p => FetchModelsAsync(p));
        if (Models.Count == 0) await load.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task FetchModelsAsync(string path)
    {
        var run = await AiCli.RunAsync(path, ["models"], CancellationToken.None, timeoutSeconds: 15).ConfigureAwait(false);
        if (run.Error is not null || run.ExitCode != 0 || AntigravityProtocol.ParseModels(run.Stdout) is not { Count: > 0 } models)
        {
            ModelLoads.TryRemove(path, out _);
            return;
        }
        Models = models;
        try
        {
            Directory.CreateDirectory(Folder);
            await File.WriteAllTextAsync(ModelsFile, string.Join('\n', models.Select(m => m.Id + "\t" + m.Name))).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 다음에 다시 받으면 된다.
        }
    }

    private static IReadOnlyList<AntigravityModel> ReadSavedModels()
    {
        try
        {
            return File.Exists(ModelsFile) ? AntigravityProtocol.ParseModels(File.ReadAllText(ModelsFile)) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>작업 폴더에 전용 에이전트 파일 둘을 쓴다(내용이 같으면 그대로 둠 — 다른 창의 대화가 읽는 중일 수 있음).</summary>
    internal static void WriteAgents()
    {
        var dir = Path.Combine(WorkFolder, ".agents", "agents");
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(DataFolder);
        foreach (var web in new[] { false, true })
        {
            var file = Path.Combine(dir, AntigravityProtocol.AgentName(web) + ".md");
            var text = AntigravityProtocol.AgentFile(web);
            if (File.Exists(file) && File.ReadAllText(file) == text) continue;
            File.WriteAllText(file, text, new UTF8Encoding(false));
        }
    }

    /// <summary>
    /// 전용 설정 폴더(<paramref name="dataFolder"/>)에 chickxel MCP 서버를 적는다. agy는 띄울 때 이 파일을 읽어 연결하므로 세션이 열리면 토큰을 뺀다(<see cref="HideMcpToken"/>).
    /// ACP로 넘긴 MCP 서버는 도구 호출이 3분에서 끊기고 늘릴 수 없어(그림 생성·사용자에게 묻기는 더 걸림) 시간 제한을 정할 수 있는 이 파일을 쓴다.
    /// </summary>
    internal static void WriteMcpConfig(string dataFolder, McpServer mcp, McpScope scope) => WriteMcpConfig(dataFolder, new JsonObject
    {
        ["serverUrl"] = mcp.Url,
        ["headers"] = new JsonObject { ["Authorization"] = "Bearer " + mcp.TokenFor(scope) },
        ["timeoutSeconds"] = CodexSession.ToolTimeoutSeconds,
    });

    /// <summary>
    /// 적어 둔 MCP 서버에서 토큰을 뺀다. 파일이나 항목을 지우면 안 된다 — agy는 연결해 둔 서버라도 차례마다 이 파일에 이름이 있는지 보고 도구를 내준다(주소·토큰은 다시 보지 않음).
    /// </summary>
    internal static void HideMcpToken(string dataFolder, McpServer mcp)
    {
        try
        {
            WriteMcpConfig(dataFolder, new JsonObject { ["serverUrl"] = mcp.Url });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 다음에 띄울 때 새로 쓴다(토큰은 앱을 켤 때마다 바뀜).
        }
    }

    /// <summary>도는 대화가 차례를 시작하며 읽는 중일 수 있으므로 옆에 쓰고 한 번에 바꾼다.</summary>
    private static void WriteMcpConfig(string dataFolder, JsonObject server)
    {
        var file = McpConfigFile(dataFolder);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = $"{file}.{Environment.ProcessId}.tmp";
        File.Delete(temp);
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (var stream = new FileStream(temp, options))
            stream.Write(Encoding.UTF8.GetBytes(new JsonObject { ["mcpServers"] = new JsonObject { [McpServer.ServerName] = server } }.ToJsonString()));
        for (int tries = 0; ; tries++)
        {
            try
            {
                File.Move(temp, file, overwrite: true);
                return;
            }
            catch (Exception ex) when (tries < 10 && (ex is IOException or UnauthorizedAccessException))
            {
                // Windows에서는 agy가 읽는 동안 바꿀 수 없다(아주 잠깐).
                Thread.Sleep(10);
            }
        }
    }

    private static string McpConfigFile(string dataFolder) => Path.Combine(dataFolder, "config", "mcp_config.json");

    /// <summary>
    /// agy를 띄워 세션이 열릴 때까지 잡는 잠금: 다른 대화나 다른 Chickxel 창이 같은 때 띄워 서로의 MCP 설정을 읽는 일을 막는다. 누가 잡고 있으면 null.
    /// </summary>
    internal static IDisposable? TryLockStart()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            return new FileStream(Path.Combine(Folder, "start.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>로그인이 없거나 풀렸다는 오류인지(로그인 화면으로 돌아감).</summary>
    internal static bool IsAuthError(int code, string text)
        => code == -32000 || text.Contains("UNAUTHENTICATED", StringComparison.Ordinal) || text.Contains("Authentication required", StringComparison.OrdinalIgnoreCase)
           || text.Contains("not signed in", StringComparison.OrdinalIgnoreCase) || text.Contains("agy login", StringComparison.OrdinalIgnoreCase);
}

/// <summary>ACP 오류 응답.</summary>
internal sealed record AcpError(int Code, string Message);

/// <summary>
/// <c>agy acp</c> 프로세스 하나와 주고받는 JSON-RPC(표준 입출력 한 줄에 하나). 요청의 답·알림·agy가 물은 것을 모두 UI 스레드에서 알린다.
/// 권한을 물으면 <paramref name="allow"/>가 정하는 대로 답하고, 그 밖의 요청(파일·터미널)은 지원하지 않는다고 답한다.
/// </summary>
internal sealed class AcpConnection
{
    private readonly Process _process;
    private readonly StreamWriter _stdin;
    private readonly Dictionary<int, Action<JsonObject?, AcpError?>> _waiting = [];
    private readonly Action<JsonObject> _onUpdate;
    private readonly Func<JsonObject, bool> _allow;
    private Task _writes = Task.CompletedTask;
    private int _lastId;
    private bool _closed;

    /// <param name="onUpdate"><c>session/update</c>의 <c>update</c>.</param>
    /// <param name="allow">도구 호출(<c>toolCall</c>)을 허락할지.</param>
    /// <param name="onExit">닫지 않았는데 프로세스가 끝남(종료 코드, 표준 오류 끝부분).</param>
    internal AcpConnection(string path, string agent, string dataFolder, Action<JsonObject> onUpdate, Func<JsonObject, bool> allow, Action<int, string> onExit)
    {
        _onUpdate = onUpdate;
        _allow = allow;
        var psi = AiCli.CreateStartInfo(path, ["acp", "--process-per-session", "--disable-telemetry", "--gemini-dir", dataFolder, "--agent", agent], AntigravityConfig.WorkFolder, true);
        // 로그인한 계정으로만 쓴다(Gemini CLI용으로 둔 API 키가 있어도 그 요금으로 나가지 않게).
        psi.Environment.Remove("GEMINI_API_KEY");
        psi.Environment.Remove("GOOGLE_API_KEY");
        psi.Environment["NO_COLOR"] = "1";
        _process = new Process { StartInfo = psi };
        var stderr = new StringBuilder();
        _process.Start();
        var stderrDone = AiCli.CollectErrorTail(_process, stderr);
        _stdin = _process.StandardInput;
        AiCli.StartJsonLineReader(_process, "agy-stdout", stderr, stderrDone, stripAnsi: true, Handle, (code, tail) =>
        {
            if (_closed) return;
            _closed = true;
            onExit(code, tail);
        });
    }

    internal void Request(string method, JsonObject parameters, Action<JsonObject?, AcpError?> done)
    {
        int id = ++_lastId;
        _waiting[id] = done;
        Write(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters });
    }

    internal void Notify(string method, JsonObject parameters)
        => Write(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method, ["params"] = parameters });

    /// <summary>첫 인사(<c>initialize</c>). 파일·터미널은 내주지 않는다고 알린다.</summary>
    internal void Initialize(Action<JsonObject?, AcpError?> done) => Request("initialize", new JsonObject
    {
        ["protocolVersion"] = 1,
        ["clientCapabilities"] = new JsonObject
        {
            ["fs"] = new JsonObject { ["readTextFile"] = false, ["writeTextFile"] = false },
            ["terminal"] = false,
        },
        ["clientInfo"] = new JsonObject { ["name"] = "chickxel", ["title"] = "Chickxel", ["version"] = AppInfo.VersionText },
    }, done);

    /// <summary>
    /// 더 듣지 않고 끝낸다: 도는 차례가 있으면(<paramref name="sessionId"/>) 멈추라고 하고 입력을 닫아 대화 기록을 마무리할 시간을 준 뒤, 그래도 남아 있으면 강제로 끝낸다.
    /// </summary>
    internal void Close(string? sessionId = null)
    {
        if (_closed) return;
        if (sessionId is not null) Notify("session/cancel", new JsonObject { ["sessionId"] = sessionId });
        _closed = true;
        _waiting.Clear();
        _writes = _writes.ContinueWith(async _ =>
        {
            try
            {
                _stdin.Close();
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await _process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException or OperationCanceledException)
            {
                AiCli.Kill(_process);
            }
        }, TaskScheduler.Default).Unwrap();
    }

    /// <summary><see cref="Close"/>하고 프로세스가 끝날 때까지 기다린다.</summary>
    internal Task CloseAsync()
    {
        Close();
        return _writes;
    }

    private void Write(JsonObject message)
    {
        if (_closed) return;
        var line = message.ToJsonString();
        _writes = _writes.ContinueWith(_ =>
        {
            try
            {
                _stdin.Write(line);
                _stdin.Write('\n');
                _stdin.Flush();
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
            {
                // 프로세스가 죽었으면 읽기 스레드가 끝을 알린다.
            }
        }, TaskScheduler.Default);
    }

    private void Handle(JsonObject message)
    {
        if (_closed) return;
        if (AiCli.Str(message["method"]) is { } method)
        {
            var parameters = message["params"] as JsonObject;
            if (message["id"] is { } id) Answer(method, id.DeepClone(), parameters);
            else if (method == "session/update" && parameters?["update"] is JsonObject update) _onUpdate(update);
            return;
        }
        if (AiCli.Num(message["id"]) is not { } answered || !_waiting.Remove((int)answered, out var done)) return;
        if (message["error"] is JsonObject error) done(null, new AcpError((int)(AiCli.Num(error["code"]) ?? 0), AiCli.Str(error["message"]) ?? error.ToJsonString()));
        else done(message["result"] as JsonObject ?? [], null);
    }

    private void Answer(string method, JsonNode id, JsonObject? parameters)
    {
        var answer = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id };
        if (method == "session/request_permission")
        {
            var allowed = parameters?["toolCall"] is JsonObject call && _allow(call);
            answer["result"] = new JsonObject
            {
                ["outcome"] = AntigravityProtocol.PermissionOption(parameters?["options"] as JsonArray, allowed) is { } option
                    ? new JsonObject { ["outcome"] = "selected", ["optionId"] = option }
                    : new JsonObject { ["outcome"] = "cancelled" },
            };
        }
        else answer["error"] = new JsonObject { ["code"] = -32601, ["message"] = "Method not found: " + method };
        Write(answer);
    }
}

/// <summary>
/// Antigravity 대화 하나(베타). <c>agy acp</c> 프로세스를 띄워 두고 메시지마다 <c>session/prompt</c>로 글과 그림을 보낸다. 끝낸 뒤에는 <c>session/resume</c>으로 이어 간다.
/// 전용 에이전트(<see cref="AntigravityProtocol.AgentFile"/>)라 파일·터미널 도구가 없고, chickxel MCP 도구와 (채팅에서 사용자가 시킬 때의) 웹 검색만 허락한다.
/// 시스템 프롬프트와 도구 형식은 세션을 열거나 이을 때마다 새로 넘긴다. 이벤트는 모두 UI 스레드에서 발생한다.
/// </summary>
public sealed class AntigravitySession : IChatSession
{
    /// <summary>사용 한도를 다시 물어볼 때까지의 간격.</summary>
    private static readonly TimeSpan UsageInterval = TimeSpan.FromSeconds(60);

    private readonly string _path;
    private readonly McpServer _mcp;
    private readonly Func<string> _systemPrompt;
    private readonly McpScope _scope;
    private readonly HashSet<string> _shownNotices = new(StringComparer.Ordinal);
    private AcpConnection? _connection;
    /// <summary>프로세스 세대. 끝낸 프로세스에 걸어 둔 일이 늦게 이어지는 것을 막는다.</summary>
    private int _generation;
    /// <summary>띄우는 동안 잡은 잠금(<see cref="AntigravityConfig.TryLockStart"/>).</summary>
    private IDisposable? _startLock;
    private bool _starting;
    /// <summary>열린 세션에 넘긴 시스템 프롬프트(설정이 바뀌면 프로세스를 다시 띄움).</summary>
    private string? _openPrompt;
    /// <summary>세션이 열려 메시지를 보낼 수 있음.</summary>
    private bool _ready;
    private bool _canAppendPrompt, _sendPromptAsText;
    private JsonArray? _pending;
    private string? _currentModel, _defaultModel, _error;
    private readonly StringBuilder _text = new();
    private string? _messageId;
    private bool _textOpen, _thinking;
    private readonly HashSet<string> _toolsShown = new(StringComparer.Ordinal), _toolsDone = new(StringComparer.Ordinal);
    private McpCounters _mcpSince;
    private bool _mcpProblemShown;
    private long? _contextTokens, _contextWindow;
    private IReadOnlyList<AiRateWindow> _limits = [];
    private DateTime _usageAsked;

    public AntigravitySession(string path, McpServer mcp, Func<string> systemPrompt, McpScope scope)
    {
        _path = path;
        _mcp = mcp;
        _systemPrompt = systemPrompt;
        _scope = scope;
    }

    public string? Model { get; set; }
    public string? Effort { get; set; }

    /// <summary>늘 같은 빈 작업 폴더에서 돈다(이 값은 쓰지 않음).</summary>
    public string? WorkingDirectory { get; set; }

    public string? SessionId { get; private set; }
    public string? SessionDirectory => null;
    public bool IsTurnActive { get; private set; }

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
    public event Action<string>? ModelResolved;
    public event Action<AiUsage>? UsageUpdated;

    private bool WebSearch => AiCli.AllowsWebSearch(_scope);

    public void Send(string text, IReadOnlyList<byte[]> pngImages)
    {
        var prompt = new JsonArray();
        foreach (var png in pngImages)
            prompt.Add(new JsonObject { ["type"] = "image", ["mimeType"] = "image/png", ["data"] = Convert.ToBase64String(png) });
        prompt.Add(new JsonObject { ["type"] = "text", ["text"] = text.Length > 0 ? text : UiStrings.S_CodexCli_Send_08F762A264 });
        _pending = prompt;
        IsTurnActive = true;
        StartTurn();
        if (_connection is not null && _ready && _openPrompt == _systemPrompt())
        {
            Prompt(_generation);
            return;
        }
        Disconnect();
        try
        {
            Connect();
        }
        catch
        {
            Disconnect();
            IsTurnActive = false;
            _pending = null;
            throw;
        }
    }

    public void Cancel()
    {
        Disconnect();
        IsTurnActive = false;
        _pending = null;
        StartTurn();
    }

    public void Restart() => Cancel();

    public void Reset()
    {
        Cancel();
        SessionId = null;
        _shownNotices.Clear();
        _mcpProblemShown = false;
        _contextTokens = null;
    }

    public void Resume(string sessionId, string? directory)
    {
        Reset();
        SessionId = sessionId;
    }

    public void Dispose() => Cancel();

    /// <summary>차례마다 새로 모으는 것을 비운다.</summary>
    private void StartTurn()
    {
        _error = null;
        _textOpen = _thinking = false;
        _messageId = null;
        _text.Clear();
        _toolsShown.Clear();
        _toolsDone.Clear();
    }

    private void Disconnect()
    {
        _generation++;
        _ready = false;
        _connection?.Close(IsTurnActive ? SessionId : null);
        _connection = null;
        EndStart();
    }

    /// <summary>다 띄웠거나 그만둠: MCP 설정 파일에서 토큰을 빼고 잠금을 놓는다.</summary>
    private void EndStart()
    {
        if (!_starting) return;
        _starting = false;
        AntigravityConfig.HideMcpToken(AntigravityConfig.DataFolder, _mcp);
        _startLock?.Dispose();
        _startLock = null;
    }

    private void Connect()
    {
        _mcp.Start();
        AntigravityConfig.WriteAgents();
        int gen = ++_generation;
        if (AntigravityConfig.TryLockStart() is { } held) Launch(gen, held);
        else _ = LaunchLaterAsync(gen);
    }

    /// <summary>다른 대화가 띄우는 중: 끝나기를 기다렸다 띄운다(20초가 지나도 잡고 있으면 기다리지 않음 — 그쪽은 이미 설정을 읽었음).</summary>
    private async Task LaunchLaterAsync(int gen)
    {
        IDisposable? held = null;
        for (int i = 0; i < 200 && held is null; i++)
        {
            await Task.Delay(100);
            if (gen != _generation) return;
            held = AntigravityConfig.TryLockStart();
        }
        try
        {
            Launch(gen, held);
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            OnExit(-1, ex.Message);
        }
    }

    private void Launch(int gen, IDisposable? held)
    {
        _startLock = held;
        _starting = true;
        _mcpSince = _mcp.Counters;
        bool web = WebSearch;
        AntigravityConfig.WriteMcpConfig(AntigravityConfig.DataFolder, _mcp, _scope);
        _connection = new AcpConnection(_path, AntigravityProtocol.AgentName(web), AntigravityConfig.DataFolder,
            update => { if (gen == _generation) Update(update); },
            Allow,
            (code, tail) => { if (gen == _generation) OnExit(code, tail); });
        _connection.Initialize((result, error) =>
        {
            if (gen != _generation) return;
            if (error is not null)
            {
                Fail(error);
                return;
            }
            _canAppendPrompt = AiCli.Bool(result?["agentCapabilities"]?["_meta"]?["antigravity"]?["systemPrompt"]?["append"]) ?? false;
            Open(gen);
        });
    }

    /// <summary>새 세션을 열거나(<see cref="SessionId"/>가 없으면) 이어 간다. 이어 가지 못하면 새 대화로 같은 메시지를 보낸다.</summary>
    private void Open(int gen)
    {
        var resume = SessionId;
        _openPrompt = _systemPrompt();
        var parameters = new JsonObject { ["cwd"] = AntigravityConfig.WorkFolder, ["mcpServers"] = new JsonArray() };
        if (resume is not null) parameters["sessionId"] = resume;
        _sendPromptAsText = !_canAppendPrompt;
        if (_canAppendPrompt)
            parameters["_meta"] = new JsonObject { ["antigravity"] = new JsonObject { ["systemPrompt"] = new JsonObject { ["append"] = Instructions() } } };
        _connection!.Request(resume is null ? "session/new" : "session/resume", parameters, (result, error) =>
        {
            if (gen != _generation) return;
            if (error is not null)
            {
                if (resume is null || AntigravityConfig.IsAuthError(error.Code, error.Message))
                {
                    Fail(error);
                    return;
                }
                SessionId = null;
                Notice?.Invoke(UiStrings.S_CodexCli_RestartFresh_C0DA978EB6);
                Open(gen);
                return;
            }
            EndStart();
            SessionId = AiCli.Str(result!["sessionId"]) ?? resume;
            _currentModel = Option(result, "model")?.Current;
            if (resume is null && _currentModel is { } standard)
            {
                _defaultModel = standard;
                if (Model is null) ModelResolved?.Invoke(standard);
            }
            SetMode(gen, result);
        });
    }

    /// <summary>시스템 프롬프트 + 이 범위에서 쓸 수 있는 도구의 형식.</summary>
    private string Instructions() => _openPrompt + "\n\n" + AntigravityProtocol.ToolGuide(McpServer.ServerName, _mcp.ListTools(_scope));

    /// <summary>세션 설정(<c>configOptions</c>) 하나의 지금 값과 고를 수 있는 값.</summary>
    private static (string? Current, List<string> Offered)? Option(JsonObject? result, string id)
        => (result?["configOptions"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(o => AiCli.Str(o["id"]) == id) is { } option
            ? (AiCli.Str(option["currentValue"]), (option["options"] as JsonArray ?? []).OfType<JsonObject>().Select(v => AiCli.Str(v["value"])).OfType<string>().ToList())
            : null;

    /// <summary>자동 승인 모드로 열렸으면 물어보는 모드로 바꾼다(허락은 <see cref="Allow"/>가 정함). 그다음 모델.</summary>
    private void SetMode(int gen, JsonObject opened)
    {
        if (Option(opened, "mode") is not { Current: not "default" } mode || !mode.Offered.Contains("default")) SetModel(gen, opened);
        else SetOption(gen, "mode", "default", opened, next => SetModel(gen, next));
    }

    /// <summary>고른 모델(기본값이면 이어 가는 대화가 쓰던 모델 대신 계정 기본 모델)로 맞춘다. 그다음 생각 정도.</summary>
    private void SetModel(int gen, JsonObject opened)
    {
        var wanted = Model ?? _defaultModel;
        if (wanted is null || wanted == _currentModel) SetEffort(gen, opened);
        else
            SetOption(gen, "model", wanted, opened, next =>
            {
                _currentModel = wanted;
                SetEffort(gen, next);
            });
    }

    private void SetEffort(int gen, JsonObject opened)
    {
        if (Effort is { } effort && Option(opened, "thought_level") is { } level && AntigravityProtocol.ClampLevel(effort, level.Offered) is { } value && value != level.Current)
            SetOption(gen, "thought_level", value, opened, _ => Ready(gen));
        else Ready(gen);
    }

    private void SetOption(int gen, string id, string value, JsonObject opened, Action<JsonObject> next)
        => _connection!.Request("session/set_config_option", new JsonObject { ["sessionId"] = SessionId, ["configId"] = id, ["value"] = value }, (result, error) =>
        {
            if (gen != _generation) return;
            if (error is not null) Fail(error);
            else next(result?["configOptions"] is null ? opened : result);
        });

    private void Ready(int gen)
    {
        _ready = true;
        Prompt(gen);
    }

    private void Prompt(int gen)
    {
        if (_pending is not { } prompt) return;
        _pending = null;
        if (_sendPromptAsText)
        {
            // 시스템 프롬프트를 따로 받지 않는 버전: 이 프로세스의 첫 메시지 앞에 붙인다.
            _sendPromptAsText = false;
            prompt.Insert(0, new JsonObject { ["type"] = "text", ["text"] = "<chickxel_instructions>\n" + Instructions() + "\n</chickxel_instructions>" });
        }
        _connection!.Request("session/prompt", new JsonObject { ["sessionId"] = SessionId, ["prompt"] = prompt }, (answer, error) =>
        {
            if (gen != _generation) return;
            FlushText();
            if (error is not null)
            {
                Fail(error);
                return;
            }
            if (_error is { } reason)
            {
                Finish(new TurnResult(true, null, reason, null, null, AntigravityConfig.IsAuthError(0, reason)));
                return;
            }
            if (!_mcpProblemShown && !_mcp.ToolsListedSince(_mcpSince))
            {
                _mcpProblemShown = true;
                McpProblem?.Invoke(_mcp.DescribeProblem(_mcpSince, null));
            }
            Finish(new TurnResult(false, null, null, null, null));
            _ = AskUsageAsync();
        });
    }

    /// <summary>agy가 물은 도구 호출을 허락할지. 막은 것은 대화에 알린다(거절하면 agy가 말없이 차례를 끝냄).</summary>
    private bool Allow(JsonObject call)
    {
        if (AntigravityProtocol.Allows(call, McpServer.ServerName, WebSearch)) return true;
        var (name, _) = AntigravityProtocol.ReadToolCall(call, out var server);
        ShowNotice(UiStrings.FormatAntigravity_ToolBlocked(tool: string.IsNullOrEmpty(server) ? name : server + "/" + name));
        return false;
    }

    private void Update(JsonObject update)
    {
        switch (AiCli.Str(update["sessionUpdate"]))
        {
            case "agent_thought_chunk" when IsTurnActive:
                FlushText();
                if (!_thinking)
                {
                    _thinking = true;
                    BlockStarted?.Invoke("thinking", null);
                }
                BlockProgress?.Invoke(AiCli.Str(update["content"]?["text"])?.Length ?? 0);
                break;
            case "agent_message_chunk" when IsTurnActive && AiCli.Str(update["content"]?["text"]) is { Length: > 0 } text:
                _thinking = false;
                AddText(text, AiCli.Str(update["messageId"]));
                break;
            case "tool_call" or "tool_call_update" when IsTurnActive:
                _thinking = false;
                ShowTool(update);
                break;
            case "usage_update" when AiCli.Num(update["used"]) is double used and > 0:
                _contextTokens = (long)used;
                if (AiCli.Num(update["size"]) is double size and > 0) _contextWindow = (long)size;
                UsageUpdated?.Invoke(new AiUsage(_contextTokens, _contextWindow, _limits));
                break;
        }
    }

    private void AddText(string delta, string? messageId)
    {
        if (_textOpen && messageId != _messageId) FlushText();
        // agy는 한도 초과 같은 오류를 답 글처럼 보내고 앞에 경고 기호를 붙인다.
        if (!_textOpen && (_error is not null && messageId == _messageId || delta.AsSpan().TrimStart().StartsWith("\u26A0")))
        {
            _messageId = messageId;
            _error = ((_error ?? "") + delta).TrimStart().TrimStart('\u26A0', '\uFE0F').Trim();
            return;
        }
        if (!_textOpen)
        {
            _textOpen = true;
            _messageId = messageId;
            _text.Clear();
            BlockStarted?.Invoke("text", null);
            TextStarted?.Invoke();
        }
        _text.Append(delta);
        BlockProgress?.Invoke(delta.Length);
        TextDelta?.Invoke(delta);
    }

    /// <summary>도구 호출 하나의 진행: 처음 보이면 시작, 끝나면 결과(상태는 여러 번 옴).</summary>
    private void ShowTool(JsonObject call)
    {
        var id = AiCli.Str(call["toolCallId"]) ?? "";
        if (_toolsShown.Add(id))
        {
            FlushText();
            var (name, input) = AntigravityProtocol.ReadToolCall(call, out _);
            if (name == AntigravityProtocol.WebSearchTool) name = "web_search";
            BlockStarted?.Invoke("tool_use", name);
            ToolUse?.Invoke(new ToolUseInfo(id, name, input?.DeepClone() as JsonObject));
        }
        if (AiCli.Str(call["status"]) is not ("completed" or "failed") || !_toolsDone.Add(id)) return;
        var output = AiCli.Str(call["rawOutput"]) ?? call["rawOutput"]?.ToJsonString()
                     ?? string.Join('\n', (call["content"] as JsonArray ?? []).Select(c => AiCli.Str(c?["content"]?["text"])).OfType<string>());
        ToolResult?.Invoke(new ToolResultInfo(id, AiCli.Str(call["status"]) == "failed", Short(output)));
    }

    /// <summary>스트리밍하던 답 글을 한 블록으로 마친다.</summary>
    private void FlushText()
    {
        if (!_textOpen) return;
        _textOpen = false;
        var text = _text.ToString().Trim();
        _text.Clear();
        if (text.Length > 0) AssistantText?.Invoke(text);
    }

    private void Fail(AcpError error)
    {
        bool login = AntigravityConfig.IsAuthError(error.Code, error.Message);
        // 세션을 제대로 열지 못한 프로세스는 다시 쓰지 않는다.
        if (!_ready || login) Disconnect();
        Finish(new TurnResult(true, null, error.Message, null, null, login));
    }

    private void Finish(TurnResult result)
    {
        if (!IsTurnActive) return;
        IsTurnActive = false;
        _pending = null;
        TurnCompleted?.Invoke(result);
    }

    private void OnExit(int code, string tail)
    {
        _generation++;
        _connection = null;
        _ready = false;
        EndStart();
        FlushText();
        bool active = IsTurnActive;
        IsTurnActive = false;
        _pending = null;
        if (active && AntigravityConfig.IsAuthError(0, tail)) TurnCompleted?.Invoke(new TurnResult(true, null, tail, null, null, true));
        else if (active) Exited?.Invoke(new ExitInfo(code, tail));
        // 쉬는 동안 끝난 것은 알리지 않는다. 다음 메시지에서 다시 띄워 이어 간다.
    }

    /// <summary>차례가 끝난 뒤 계정의 사용 한도를 묻는다(모델 요청이 아니라 사용량이 들지 않음, 1분에 한 번까지). 실패하면 그대로 둔다.</summary>
    private async Task AskUsageAsync()
    {
        if (DateTime.UtcNow - _usageAsked < UsageInterval) return;
        _usageAsked = DateTime.UtcNow;
        var model = _currentModel;
        var run = await AiCli.RunAsync(_path, ["usage", "--json"], CancellationToken.None, timeoutSeconds: 15);
        if (run.Error is not null || run.ExitCode != 0) return;
        _limits = [.. AntigravityProtocol.ParseUsage(run.Stdout, model).Select(l => new AiRateWindow(l.Window, l.Used, l.ResetsAt))];
        if (_limits.Count > 0) UsageUpdated?.Invoke(new AiUsage(_contextTokens, _contextWindow, _limits));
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
