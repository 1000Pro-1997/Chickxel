using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia.Threading;
using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

/// <summary>
/// CLI 없이 API를 직접 부르는 AI(베타): OpenAI 호환 채팅 API(<c>/chat/completions</c>, 스트리밍·함수 호출)에 대화와 편집기 도구 목록을 보내고,
/// 모델이 부른 도구는 앱 안의 MCP 서버(<see cref="McpServer"/>)로 실행해 결과를 돌려주는 일을 차례가 끝날 때까지 되풀이한다(<see cref="ApiChatSession"/>).
/// 키는 <see cref="AiKeys"/>에 저장하고, 로그인 확인은 모델 목록 요청으로 한다(키가 맞는지·서버에 닿는지도 함께 봄).
/// </summary>
public abstract class ApiProvider : AiProvider
{
    public static readonly ApiProvider OpenRouter = new OpenRouterProvider();
    public static readonly ApiProvider Grok = new XaiProvider();
    public static readonly ApiProvider DeepSeek = new DeepSeekProvider();
    public static readonly ApiProvider Ollama = new OllamaProvider();

    /// <summary>채팅 창 AI 목록에서 CLI 뒤에 오는 차례.</summary>
    public static new IReadOnlyList<ApiProvider> All { get; } = [OpenRouter, Grok, DeepSeek, Ollama];

    /// <summary>모델 목록 요청으로 받아 둔 모델 id(AI id → 목록). 로그인 확인 때 채운다.</summary>
    private static readonly Dictionary<string, IReadOnlyList<string>> s_models = new(StringComparer.Ordinal);

    internal static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

    public override bool IsApi => true;
    public override bool IsBeta => true;
    public override string ProductName => Name + " API";
    public override string Command => Id;
    public override string AccountText => UiStrings.AiKey_AuthName;
    public override string ChooserTip => UiStrings.FormatApi_ChooserTip(name: Name);
    public override IReadOnlyList<string> LoginArgs { get; } = [];
    public override bool LoginTakesCode => false;
    public override bool SupportsHiddenLogin => false;
    public override IReadOnlyList<string>? LogoutArgs => null;
    public override IReadOnlyList<(string Title, string Command)> InstallCommands { get; } = [];
    public override string PathExample => "";
    public override string NpmPackage => "";
    public override string? GetPathOverride(AppSettings settings) => null;
    public override void SetPathOverride(AppSettings settings, string? path) { }
    public override string? GetModel(AppSettings settings) => settings.ApiModels?.GetValueOrDefault(Id);

    public override void SetModel(AppSettings settings, string? model)
    {
        settings.ApiModels ??= new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(model)) settings.ApiModels.Remove(Id);
        else settings.ApiModels[Id] = model;
    }

    /// <summary>API 주소(끝의 /는 뗌). 채팅 탭은 이것을 "CLI 경로"처럼 쓴다(바뀌면 세션을 새로 만듦).</summary>
    public override string? Locate(AppSettings settings) => BaseUrl(settings).TrimEnd('/');

    protected virtual string BaseUrl(AppSettings settings) => DefaultBaseUrl;

    /// <summary>API 주소의 기본값.</summary>
    public abstract string DefaultBaseUrl { get; }

    /// <summary>키가 있어야 하는지(Ollama는 키 없이 이 컴퓨터의 서버에 붙음).</summary>
    public virtual bool NeedsKey => true;

    /// <summary>사용자 메시지·도구 결과의 그림을 모델에 보낼 수 있는지(못 보내면 글만 보내고 알림).</summary>
    public virtual bool AcceptsImages => true;

    /// <summary>모델을 고르지 않았을 때 쓰는 모델(null = 받아 둔 목록의 첫 모델).</summary>
    protected abstract string? DefaultModel { get; }

    /// <summary>쓸 모델: 고른 모델, 없으면 기본 모델, 그것도 없으면 받아 둔 목록의 첫 모델(없으면 null).</summary>
    internal string? ResolveModel(string? model)
        => !string.IsNullOrEmpty(model) ? model : DefaultModel ?? FetchedModels.FirstOrDefault();

    private IReadOnlyList<string> FetchedModels
    {
        get
        {
            lock (s_models) return s_models.GetValueOrDefault(Id) ?? [];
        }
    }

    internal virtual string ChatUrl(string baseUrl) => baseUrl + "/chat/completions";

    /// <summary>OpenAI 호환 API 대신 Ollama의 자체 채팅 API(<c>/api/chat</c> — 문맥 길이를 정할 수 있음)를 쓰는지.</summary>
    internal virtual bool NativeOllama => false;

    protected virtual string ModelsUrl(string baseUrl) => baseUrl + "/models";

    /// <summary>모델 목록 응답에서 채팅·도구 호출에 쓸 모델 id만 고른다.</summary>
    protected virtual IEnumerable<string> ParseModels(JsonNode? root)
        => (root?["data"] as JsonArray ?? []).Select(m => AiCli.Str(m?["id"])).OfType<string>();

    /// <summary>요청마다 붙이는 머리(키는 <see cref="Authorize"/>가 붙임).</summary>
    internal virtual void AddHeaders(HttpRequestMessage request) { }

    internal void Authorize(HttpRequestMessage request)
    {
        if (ApiKey is { } key) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        AddHeaders(request);
    }

    public override async Task<AuthStatus> GetAuthStatusAsync(string path, CancellationToken cancellationToken = default)
    {
        if (NeedsKey && ApiKey is null) return new AuthStatus(false, null, null, null, null);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, ModelsUrl(path));
            Authorize(request);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            using var response = await Http.SendAsync(request, timeout.Token).ConfigureAwait(false);
            var body = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return new AuthStatus(false, null, null, null, UiStrings.FormatAiKey_Invalid(error: ApiChatSession.ErrorText(body, response.StatusCode)));
            if (!response.IsSuccessStatusCode)
                return new AuthStatus(false, null, null, null, UiStrings.FormatAiKey_Unreachable(name: Name, error: ApiChatSession.ErrorText(body, response.StatusCode)));
            var models = ParseModels(JsonNode.Parse(body)).Distinct(StringComparer.Ordinal).ToList();
            lock (s_models) s_models[Id] = models;
            if (models.Count == 0 && DefaultModel is null) return new AuthStatus(false, null, null, null, UiStrings.AiKey_NoModels);
            return new AuthStatus(true, null, null, NeedsKey ? UiStrings.AiKey_AuthName : path == DefaultBaseUrl ? AccountText : path, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException or InvalidOperationException or UriFormatException)
        {
            if (cancellationToken.IsCancellationRequested) throw;
            return new AuthStatus(false, null, null, null, UiStrings.FormatAiKey_Unreachable(name: Name, error: ex.Message));
        }
    }

    public override IReadOnlyList<ModelChoice> Models(AppSettings settings)
    {
        var fetched = FetchedModels;
        var list = new List<ModelChoice> { new(null, UiStrings.FormatAiKey_ModelDefault(model: ResolveModel(null) ?? "?"), null) };
        list.AddRange(fetched.Select(id => new ModelChoice(id, id, null)));
        if (GetModel(settings) is { Length: > 0 } custom && list.All(c => c.Value != custom))
            list.Add(new ModelChoice(custom, custom, UiStrings.S_CodexCli_Models_58FF126F54));
        return list;
    }

    public override IChatSession CreateSession(string path, McpServer mcp, Func<string> systemPrompt, McpScope scope)
        => new ApiChatSession(this, path, mcp, systemPrompt, scope);
}

/// <summary>OpenRouter: 여러 회사의 모델을 키 하나로(도구 호출을 받는 모델만 목록에 보임).</summary>
internal sealed class OpenRouterProvider : ApiProvider
{
    public override string Id => "openrouter";
    public override string Name => "OpenRouter";
    public override string DefaultBaseUrl => "https://openrouter.ai/api/v1";
    public override string? ApiKeyUrl => "https://openrouter.ai/keys";
    /// <summary>요청에 맞는 모델을 OpenRouter가 고름(도구를 보내면 도구 호출을 받는 모델로).</summary>
    protected override string? DefaultModel => "openrouter/auto";

    protected override IEnumerable<string> ParseModels(JsonNode? root)
        => (root?["data"] as JsonArray ?? [])
            .Where(m => (m?["supported_parameters"] as JsonArray)?.Any(p => AiCli.Str(p) == "tools") == true)
            .Select(m => AiCli.Str(m?["id"])).OfType<string>().Order(StringComparer.Ordinal);

    internal override void AddHeaders(HttpRequestMessage request)
    {
        // OpenRouter 앱 표시(선택 사항)
        request.Headers.TryAddWithoutValidation("HTTP-Referer", AppInfo.WebsiteUrl);
        request.Headers.TryAddWithoutValidation("X-Title", "Chickxel");
    }
}

/// <summary>xAI Grok.</summary>
internal sealed class XaiProvider : ApiProvider
{
    public override string Id => "grok";
    public override string Name => "Grok";
    public override string ProductName => "xAI API";
    public override string DefaultBaseUrl => "https://api.x.ai/v1";
    public override string? ApiKeyUrl => "https://console.x.ai";
    protected override string? DefaultModel => "grok-4.7";

    /// <summary>그림·영상 생성 모델은 채팅에 쓰지 않는다.</summary>
    protected override IEnumerable<string> ParseModels(JsonNode? root)
        => base.ParseModels(root).Where(id => !id.Contains("imagine", StringComparison.OrdinalIgnoreCase) && !id.Contains("image", StringComparison.OrdinalIgnoreCase)
                                              && !id.Contains("video", StringComparison.OrdinalIgnoreCase));
}

/// <summary>DeepSeek(그림은 받지 않음 — 첨부 그림은 빼고 보냄).</summary>
internal sealed class DeepSeekProvider : ApiProvider
{
    public override string Id => "deepseek";
    public override string Name => "DeepSeek";
    public override string DefaultBaseUrl => "https://api.deepseek.com";
    public override string? ApiKeyUrl => "https://platform.deepseek.com/api_keys";
    public override bool AcceptsImages => false;
    protected override string? DefaultModel => "deepseek-flash";
}

/// <summary>Ollama: 이 컴퓨터(또는 설정한 주소)에서 도는 Ollama 서버의 OpenAI 호환 API. 키 없이, 받아 둔 모델로.</summary>
internal sealed class OllamaProvider : ApiProvider
{
    public const string DefaultUrl = "http://localhost:11434";

    public override string Id => "ollama";
    public override string Name => "Ollama";
    public override string ProductName => "Ollama";
    public override string DefaultBaseUrl => DefaultUrl;
    public override string? ApiKeyUrl => null;
    public override bool NeedsKey => false;
    public override string AccountText => UiStrings.AiKey_OllamaAccount;
    public override string ChooserTip => UiStrings.Api_OllamaChooserTip;
    protected override string? DefaultModel => null;

    public override IReadOnlyList<(string Title, string Command)> InstallCommands { get; } =
        [("Ollama", "https://ollama.com/download"), ("ollama pull", "ollama pull qwen3")];

    protected override string BaseUrl(AppSettings settings) => settings.OllamaUrl is { Length: > 0 } url ? url : DefaultUrl;

    /// <summary>OpenAI 호환 API는 문맥 길이를 정할 수 없어(기본 4096 — 도구 목록이 잘림) 자체 API를 쓴다.</summary>
    internal override string ChatUrl(string baseUrl) => baseUrl + "/api/chat";
    internal override bool NativeOllama => true;
    protected override string ModelsUrl(string baseUrl) => baseUrl + "/api/tags";

    protected override IEnumerable<string> ParseModels(JsonNode? root)
        => (root?["models"] as JsonArray ?? []).Select(m => AiCli.Str(m?["name"]) ?? AiCli.Str(m?["model"])).OfType<string>();
}

/// <summary>
/// API AI와의 대화 하나: 대화 기록(메시지)을 들고 있다가 보낼 때마다 시스템 프롬프트·기록·도구 목록과 함께 채팅 API를 스트리밍으로 부르고,
/// 모델이 도구를 부르면 MCP 서버로 실행해 결과를 기록에 넣고 다시 부른다(차례가 끝날 때까지, 최대 <see cref="MaxSteps"/>번).
/// 생각(<c>reasoning_content</c>·<c>reasoning</c>)은 도구 호출이 있는 기록에서 되돌려 보낸다(DeepSeek 생각 모드의 요구). 기록은 차례마다
/// 설정 폴더의 <c>ai-api-chats/&lt;세션 id&gt;.json</c>에 남겨(그림은 빼고) 저장한 대화를 이어 갈 수 있게 한다. 이벤트는 모두 UI 스레드에서 발생한다.
/// </summary>
public sealed class ApiChatSession : IChatSession
{
    /// <summary>한 차례에서 모델을 부르는 최대 횟수(도구를 부르고 다시 부르는 것까지).</summary>
    public const int MaxSteps = 80;

    private readonly ApiProvider _provider;
    private readonly string _baseUrl;
    private readonly McpServer _mcp;
    private readonly Func<string> _systemPrompt;
    private readonly McpScope _scope;
    private List<JsonObject> _messages = [];
    private CancellationTokenSource? _cts;
    private int _generation;
    private bool _loadPending;
    private int _rpcId;

    public ApiChatSession(ApiProvider provider, string baseUrl, McpServer mcp, Func<string> systemPrompt, McpScope scope)
    {
        _provider = provider;
        _baseUrl = baseUrl;
        _mcp = mcp;
        _systemPrompt = systemPrompt;
        _scope = scope;
    }

    public string? Model { get; set; }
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
    /// <summary>프로세스가 없으므로 부르지 않는다.</summary>
    public event Action<ExitInfo>? Exited { add { } remove { } }
    public event Action<string>? Notice;
    public event Action<string>? McpProblem;
    /// <summary>모델 이름을 그대로 보내므로 부르지 않는다.</summary>
    public event Action<string>? ModelResolved { add { } remove { } }

    private static string ChatsFolder => Path.Combine(Platform.AppFolder, "ai-api-chats");

    public void Send(string text, IReadOnlyList<byte[]> pngImages)
    {
        if (_loadPending) LoadHistory();
        SessionId ??= Guid.NewGuid().ToString("N");
        Repair();
        if (text.Length == 0) text = UiStrings.S_CodexCli_Send_08F762A264;
        JsonNode content;
        if (pngImages.Count > 0 && _provider.AcceptsImages)
        {
            var parts = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text });
            foreach (var png in pngImages) parts.Add(ImagePart("image/png", Convert.ToBase64String(png)));
            content = parts;
        }
        else
        {
            if (pngImages.Count > 0) Notice?.Invoke(UiStrings.Api_NoImages);
            content = text;
        }
        _messages.Add(new JsonObject { ["role"] = "user", ["content"] = content });
        _cts?.Cancel();
        _cts = new CancellationTokenSource();
        int gen = ++_generation;
        IsTurnActive = true;
        var model = _provider.ResolveModel(Model);
        var prompt = _systemPrompt();
        var token = _cts.Token;
        _ = Task.Run(() => RunTurnAsync(gen, model, prompt, token));
    }

    public void Cancel()
    {
        _generation++;
        _cts?.Cancel();
        _cts = null;
        IsTurnActive = false;
    }

    public void Restart() => Cancel();

    public void Reset()
    {
        Cancel();
        SessionId = null;
        _messages = [];
        _loadPending = false;
    }

    public void Resume(string sessionId, string? directory)
    {
        Reset();
        SessionId = sessionId;
        _loadPending = true;
    }

    public void Dispose() => Cancel();

    // ───────────── 차례 ─────────────

    private async Task RunTurnAsync(int gen, string? model, string systemPrompt, CancellationToken ct)
    {
        var started = DateTime.UtcNow;
        try
        {
            if (model is null) throw new ApiException(0, UiStrings.AiKey_NoModels);
            var tools = await ListToolsAsync(gen, ct).ConfigureAwait(false);
            for (int step = 0; step < MaxSteps; step++)
            {
                JsonObject request;
                if (_provider.NativeOllama) request = OllamaRequest(model, systemPrompt, tools);
                else
                {
                    request = new JsonObject
                    {
                        ["model"] = model,
                        ["stream"] = true,
                        ["messages"] = new JsonArray([new JsonObject { ["role"] = "system", ["content"] = systemPrompt }, .. _messages.Select(m => m.DeepClone())]),
                    };
                    if (tools.Count > 0) request["tools"] = tools.DeepClone();
                }
                var reply = await StreamAsync(gen, request, ct).ConfigureAwait(false);
                var assistant = new JsonObject { ["role"] = "assistant", ["content"] = reply.Text.Length > 0 || reply.Calls.Count == 0 ? reply.Text : null };
                if (reply.ReasoningContent.Length > 0) assistant["reasoning_content"] = reply.ReasoningContent;
                if (reply.Reasoning.Length > 0) assistant["reasoning"] = reply.Reasoning;
                if (reply.Calls.Count > 0)
                    assistant["tool_calls"] = new JsonArray([.. reply.Calls.Select(c => (JsonNode)new JsonObject
                    {
                        ["id"] = c.Id,
                        ["type"] = "function",
                        ["function"] = new JsonObject { ["name"] = c.Name, ["arguments"] = c.Arguments.ToString() },
                    })]);
                ct.ThrowIfCancellationRequested();
                _messages.Add(assistant);
                if (reply.Text.Length > 0) Post(gen, () => AssistantText?.Invoke(reply.Text));
                if (reply.Calls.Count == 0)
                {
                    SaveHistory();
                    Finish(gen, new TurnResult(false, null, null, null, (DateTime.UtcNow - started).TotalMilliseconds));
                    return;
                }
                var images = new List<(string Mime, string Data)>();
                foreach (var call in reply.Calls)
                {
                    JsonObject? input = null;
                    string? badArguments = null;
                    try
                    {
                        input = call.Arguments.Length == 0 ? new JsonObject() : JsonNode.Parse(call.Arguments.ToString()) as JsonObject;
                    }
                    catch (JsonException ex)
                    {
                        badArguments = ex.Message;
                    }
                    var info = new ToolUseInfo(call.Id, call.Name, input);
                    Post(gen, () => ToolUse?.Invoke(info));
                    var result = badArguments is not null || input is null
                        ? new ToolOutcome(true, "Invalid JSON arguments: " + (badArguments ?? "not an object"), [])
                        : await CallToolAsync(call.Name, input, ct).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    Post(gen, () => ToolResult?.Invoke(new ToolResultInfo(call.Id, result.IsError, result.Text)));
                    _messages.Add(new JsonObject { ["role"] = "tool", ["tool_call_id"] = call.Id, ["content"] = result.Text.Length > 0 ? result.Text : "(no output)" });
                    images.AddRange(result.Images);
                }
                // 도구 결과의 그림(캔버스 모습 등)은 tool 메시지에 넣을 수 없으므로 바로 뒤에 사용자 메시지로 붙인다
                if (images.Count > 0 && _provider.AcceptsImages)
                {
                    var parts = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = "Images returned by the tool calls above." });
                    foreach (var (mime, data) in images) parts.Add(ImagePart(mime, data));
                    _messages.Add(new JsonObject { ["role"] = "user", ["content"] = parts });
                }
                SaveHistory();
            }
            Finish(gen, new TurnResult(true, null, UiStrings.FormatApi_ToolLimit(count: MaxSteps), null, (DateTime.UtcNow - started).TotalMilliseconds));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // 멈춤: 화면이 차례를 끝냈다
        }
        catch (ApiException ex)
        {
            Finish(gen, new TurnResult(true, null, ex.Message, null, null, NeedsLogin: ex.Status is 401 or 403));
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or InvalidOperationException or UriFormatException)
        {
            Finish(gen, new TurnResult(true, null, UiStrings.FormatAiKey_Unreachable(name: _provider.Name, error: ex.Message), null, null));
        }
        finally
        {
            if (!ct.IsCancellationRequested) SaveHistory();
        }
    }

    private void Finish(int gen, TurnResult result)
        => Post(gen, () =>
        {
            IsTurnActive = false;
            TurnCompleted?.Invoke(result);
        });

    /// <summary>지금 세대의 차례일 때만 UI 스레드에서 부른다(멈춘 차례에서 늦게 온 것은 버림).</summary>
    private void Post(int gen, Action action)
        => Dispatcher.UIThread.Post(() =>
        {
            if (gen == _generation) action();
        });

    private sealed record ToolCallPart(string Id, string Name, StringBuilder Arguments);

    private sealed record Reply(string Text, string ReasoningContent, string Reasoning, List<ToolCallPart> Calls);

    /// <summary>채팅 API를 스트리밍으로 한 번 부른다: 답 글·생각은 조각마다 알리고, 도구 호출은 다 모아 돌려준다.</summary>
    private async Task<Reply> StreamAsync(int gen, JsonObject body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _provider.ChatUrl(_baseUrl))
        {
            Content = new StringContent(body.ToJsonString(), new UTF8Encoding(false), "application/json"),
        };
        _provider.Authorize(request);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var response = await ApiProvider.Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new ApiException((int)response.StatusCode, UiStrings.FormatApi_Error(name: _provider.Name, status: (int)response.StatusCode, message: ErrorText(error, response.StatusCode)));
        }
        var text = new StringBuilder();
        var reasoningContent = new StringBuilder();
        var reasoning = new StringBuilder();
        var calls = new List<ToolCallPart>();
        var byIndex = new Dictionary<int, ToolCallPart>();
        bool textOpen = false, thinking = false;
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (await reader.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
        {
            string data;
            if (_provider.NativeOllama) data = line.Trim();
            else
            {
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                data = line[5..].Trim();
                if (data == "[DONE]") break;
            }
            if (data.Length == 0) continue;
            JsonNode? chunk;
            try
            {
                chunk = JsonNode.Parse(data);
            }
            catch (JsonException)
            {
                continue;
            }
            if (chunk?["error"] is JsonNode err)
                throw new ApiException(0, UiStrings.FormatApi_Error(name: _provider.Name, status: 0,
                    message: (err is JsonObject eo ? AiCli.Str(eo["message"]) : AiCli.Str(err)) ?? err.ToJsonString()));
            var delta = _provider.NativeOllama ? OllamaDelta(chunk, calls.Count) : chunk?["choices"] is JsonArray { Count: > 0 } choices ? choices[0]?["delta"] : null;
            if (delta is null) continue;
            var thought = AiCli.Str(delta["reasoning_content"]);
            var thought2 = AiCli.Str(delta["reasoning"]);
            if (!string.IsNullOrEmpty(thought) || !string.IsNullOrEmpty(thought2))
            {
                if (!thinking)
                {
                    thinking = true;
                    Post(gen, () => BlockStarted?.Invoke("thinking", null));
                }
                if (!string.IsNullOrEmpty(thought)) reasoningContent.Append(thought);
                if (!string.IsNullOrEmpty(thought2)) reasoning.Append(thought2);
                int n = reasoningContent.Length + reasoning.Length;
                Post(gen, () => BlockProgress?.Invoke(n));
            }
            if (AiCli.Str(delta["content"]) is { Length: > 0 } piece)
            {
                if (!textOpen)
                {
                    textOpen = true;
                    Post(gen, () =>
                    {
                        BlockStarted?.Invoke("text", null);
                        TextStarted?.Invoke();
                    });
                }
                text.Append(piece);
                Post(gen, () => TextDelta?.Invoke(piece));
            }
            if (delta["tool_calls"] is JsonArray toolCalls)
                foreach (var tc in toolCalls)
                {
                    if (tc is null) continue;
                    var id = AiCli.Str(tc["id"]);
                    int index = tc["index"] is JsonValue iv && iv.TryGetValue(out int i) ? i
                        : id is not null && calls.All(c => c.Id != id) ? calls.Count : Math.Max(0, calls.Count - 1);
                    if (!byIndex.TryGetValue(index, out var call))
                    {
                        call = new ToolCallPart(id ?? "call_" + Guid.NewGuid().ToString("N")[..12], "", new StringBuilder());
                        byIndex[index] = call;
                        calls.Add(call);
                    }
                    var fn = tc["function"];
                    if (AiCli.Str(fn?["name"]) is { Length: > 0 } name && call.Name.Length == 0)
                    {
                        var named = call with { Name = name };
                        calls[calls.IndexOf(call)] = named;
                        byIndex[index] = call = named;
                        Post(gen, () => BlockStarted?.Invoke("tool_use", name));
                    }
                    // 인자는 보통 JSON 글 조각이지만, 한 번에 객체로 주는 서버(Ollama 등)도 있다
                    if (fn?["arguments"] is JsonValue av && av.TryGetValue(out string? part)) call.Arguments.Append(part);
                    else if (fn?["arguments"] is JsonObject whole) call.Arguments.Append(whole.ToJsonString());
                    int length = call.Arguments.Length;
                    Post(gen, () => BlockProgress?.Invoke(length));
                }
        }
        return new Reply(text.ToString(), reasoningContent.ToString(), reasoning.ToString(), [.. calls.Where(c => c.Name.Length > 0)]);
    }

    /// <summary>Ollama 문맥 길이(토큰): 시스템 프롬프트와 도구 목록만 해도 1만 토큰이 넘는다.</summary>
    private const int OllamaContext = 32768;

    /// <summary>기록(OpenAI 모양)을 Ollama 자체 API 요청으로: 그림은 <c>images</c>(base64), 도구 호출 인자는 객체, 도구 결과에는 도구 이름.</summary>
    private JsonObject OllamaRequest(string model, string systemPrompt, JsonArray tools)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var messages = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = systemPrompt } };
        foreach (var m in _messages)
        {
            var role = AiCli.Str(m["role"]);
            var o = new JsonObject { ["role"] = role };
            if (m["content"] is JsonArray parts)
            {
                o["content"] = string.Join("\n", parts.Where(part => AiCli.Str(part?["type"]) == "text").Select(part => AiCli.Str(part?["text"])));
                var images = new JsonArray();
                foreach (var part in parts)
                    if (AiCli.Str(part?["type"]) == "image_url" && AiCli.Str(part?["image_url"]?["url"]) is { } url && url.IndexOf(',') is var comma and > 0)
                        images.Add(url[(comma + 1)..]);
                if (images.Count > 0) o["images"] = images;
            }
            else o["content"] = AiCli.Str(m["content"]) ?? "";
            if (m["tool_calls"] is JsonArray calls)
            {
                var list = new JsonArray();
                foreach (var call in calls)
                {
                    var name = AiCli.Str(call?["function"]?["name"]) ?? "";
                    if (AiCli.Str(call?["id"]) is { } id) names[id] = name;
                    JsonNode args;
                    try
                    {
                        args = JsonNode.Parse(AiCli.Str(call?["function"]?["arguments"]) is { Length: > 0 } text ? text : "{}") ?? new JsonObject();
                    }
                    catch (JsonException)
                    {
                        args = new JsonObject();
                    }
                    list.Add(new JsonObject { ["function"] = new JsonObject { ["name"] = name, ["arguments"] = args } });
                }
                o["tool_calls"] = list;
            }
            if (role == "tool" && AiCli.Str(m["tool_call_id"]) is { } callId && names.TryGetValue(callId, out var toolName)) o["tool_name"] = toolName;
            messages.Add(o);
        }
        var request = new JsonObject { ["model"] = model, ["stream"] = true, ["messages"] = messages, ["options"] = new JsonObject { ["num_ctx"] = OllamaContext } };
        if (tools.Count > 0) request["tools"] = tools.DeepClone();
        return request;
    }

    /// <summary>Ollama 자체 API의 스트림 한 줄을 OpenAI 모양의 조각(delta)으로(도구 호출은 한 번에 다 오므로 새 번호를 붙임).</summary>
    private static JsonObject? OllamaDelta(JsonNode? chunk, int firstIndex)
    {
        if (chunk?["message"] is not JsonObject m) return null;
        var delta = new JsonObject { ["content"] = AiCli.Str(m["content"]), ["reasoning"] = AiCli.Str(m["thinking"]) };
        if (m["tool_calls"] is JsonArray calls)
        {
            var list = new JsonArray();
            int index = firstIndex;
            foreach (var call in calls)
                list.Add(new JsonObject
                {
                    ["index"] = index++,
                    ["id"] = AiCli.Str(call?["id"]),
                    ["function"] = new JsonObject { ["name"] = AiCli.Str(call?["function"]?["name"]), ["arguments"] = call?["function"]?["arguments"]?.DeepClone() },
                });
            delta["tool_calls"] = list;
        }
        return delta;
    }

    // ───────────── 편집기 도구(MCP) ─────────────

    private sealed record ToolOutcome(bool IsError, string Text, List<(string Mime, string Data)> Images);

    /// <summary>MCP 서버의 도구 목록을 채팅 API의 함수 목록으로. 받지 못하면 도구 없이 대화하고 한 번 알린다.</summary>
    private async Task<JsonArray> ListToolsAsync(int gen, CancellationToken ct)
    {
        var tools = new JsonArray();
        try
        {
            var result = await McpCallAsync("tools/list", new JsonObject(), ct).ConfigureAwait(false);
            foreach (var tool in result?["tools"] as JsonArray ?? [])
            {
                if (AiCli.Str(tool?["name"]) is not { } name) continue;
                var schema = tool?["inputSchema"]?.DeepClone() as JsonObject ?? new JsonObject();
                schema.Remove("$schema");
                schema["type"] = "object";
                if (schema["properties"] is null) schema["properties"] = new JsonObject();
                tools.Add(new JsonObject
                {
                    ["type"] = "function",
                    ["function"] = new JsonObject { ["name"] = name, ["description"] = AiCli.Str(tool?["description"]) ?? "", ["parameters"] = schema },
                });
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or InvalidOperationException or ApiException)
        {
            if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
            Post(gen, () => McpProblem?.Invoke(_mcp.DescribeProblem(default, ex.Message)));
        }
        return tools;
    }

    private async Task<ToolOutcome> CallToolAsync(string name, JsonObject arguments, CancellationToken ct)
    {
        JsonNode? result;
        try
        {
            result = await McpCallAsync("tools/call", new JsonObject { ["name"] = name, ["arguments"] = arguments.DeepClone() }, ct).ConfigureAwait(false);
        }
        catch (ApiException ex)
        {
            return new ToolOutcome(true, ex.Message, []);
        }
        var texts = new List<string>();
        var images = new List<(string Mime, string Data)>();
        foreach (var item in result?["content"] as JsonArray ?? [])
        {
            switch (AiCli.Str(item?["type"]))
            {
                case "text" when AiCli.Str(item?["text"]) is { } t:
                    texts.Add(t);
                    break;
                case "image" when AiCli.Str(item?["data"]) is { } data:
                    images.Add((AiCli.Str(item?["mimeType"]) ?? "image/png", data));
                    break;
            }
        }
        bool isError = AiCli.Bool(result?["isError"]) ?? false;
        if (images.Count > 0 && !_provider.AcceptsImages) texts.Add("(The tool also returned an image this model cannot see.)");
        return new ToolOutcome(isError, string.Join("\n", texts), images);
    }

    /// <summary>앱 안의 MCP 서버에 JSON-RPC 요청 하나(이 세션 범위의 토큰). 오래 걸리는 도구는 SSE로 오므로 둘 다 읽는다.</summary>
    private async Task<JsonNode?> McpCallAsync(string method, JsonObject parameters, CancellationToken ct)
    {
        _mcp.Start();
        int id = Interlocked.Increment(ref _rpcId);
        var body = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters };
        using var request = new HttpRequestMessage(HttpMethod.Post, _mcp.Url)
        {
            Content = new StringContent(body.ToJsonString(), new UTF8Encoding(false), "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _mcp.TokenFor(_scope));
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Accept.ParseAdd("text/event-stream");
        using var response = await ApiProvider.Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) throw new ApiException((int)response.StatusCode, "MCP " + method + ": HTTP " + (int)response.StatusCode);
        JsonNode? message = null;
        if (response.Content.Headers.ContentType?.MediaType == "text/event-stream")
        {
            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (await reader.ReadLineAsync(ct).ConfigureAwait(false) is { } line)
            {
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                var node = JsonNode.Parse(line[5..].Trim());
                if (node?["id"] is JsonValue v && v.TryGetValue(out int got) && got == id)
                {
                    message = node;
                    break;
                }
            }
        }
        else message = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        if (message?["error"] is JsonNode error) throw new ApiException(0, AiCli.Str(error["message"]) ?? error.ToJsonString());
        return message?["result"];
    }

    // ───────────── 기록 ─────────────

    private static JsonObject ImagePart(string mime, string base64)
        => new() { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = $"data:{mime};base64,{base64}" } };

    /// <summary>
    /// 멈추거나 실패해 도구 결과가 빠진 도구 호출(그대로 보내면 API가 거절함)에 "멈춤" 결과를 채운다.
    /// </summary>
    private void Repair()
    {
        for (int i = 0; i < _messages.Count; i++)
        {
            if (_messages[i]["tool_calls"] is not JsonArray calls) continue;
            var answered = new HashSet<string>(StringComparer.Ordinal);
            int j = i + 1;
            for (; j < _messages.Count && AiCli.Str(_messages[j]["role"]) == "tool"; j++)
                if (AiCli.Str(_messages[j]["tool_call_id"]) is { } id) answered.Add(id);
            int insert = j;
            foreach (var call in calls)
                if (AiCli.Str(call?["id"]) is { } id && !answered.Contains(id))
                    _messages.Insert(insert++, new JsonObject { ["role"] = "tool", ["tool_call_id"] = id, ["content"] = "(stopped by the user before this tool ran)" });
        }
    }

    private string? HistoryPath => SessionId is { } id && id.All(char.IsAsciiLetterOrDigit) ? Path.Combine(ChatsFolder, id + ".json") : null;

    /// <summary>기록을 파일에 남긴다(그림은 자리 글로 바꿈 — 파일이 커지지 않게). 실패하면 그대로(이어 가기만 못 함).</summary>
    private void SaveHistory()
    {
        if (HistoryPath is not { } path) return;
        try
        {
            var list = new JsonArray();
            foreach (var m in _messages.ToList())
            {
                var copy = (JsonObject)m.DeepClone();
                if (copy["content"] is JsonArray parts)
                    for (int i = 0; i < parts.Count; i++)
                        if (AiCli.Str(parts[i]?["type"]) == "image_url") parts[i] = new JsonObject { ["type"] = "text", ["text"] = "[image]" };
                list.Add(copy);
            }
            Directory.CreateDirectory(ChatsFolder);
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temp, new JsonObject { ["provider"] = _provider.Id, ["messages"] = list }.ToJsonString(), new UTF8Encoding(false));
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
        }
    }

    private void LoadHistory()
    {
        _loadPending = false;
        if (HistoryPath is not { } path) return;
        try
        {
            if (!File.Exists(path))
            {
                Notice?.Invoke(UiStrings.Api_ResumeMissing);
                return;
            }
            if (JsonNode.Parse(File.ReadAllText(path))?["messages"] is JsonArray list)
                _messages = [.. list.OfType<JsonObject>().Select(m => (JsonObject)m.DeepClone())];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Notice?.Invoke(UiStrings.Api_ResumeMissing);
        }
    }

    /// <summary>API 오류 본문에서 사람이 읽을 글(<c>error.message</c> 등), 없으면 상태 코드.</summary>
    internal static string ErrorText(string body, HttpStatusCode status)
    {
        try
        {
            var root = JsonNode.Parse(body);
            var error = root?["error"];
            var message = (error is JsonObject eo ? AiCli.Str(eo["message"]) : AiCli.Str(error)) ?? AiCli.Str(root?["message"]) ?? AiCli.Str(root?["detail"]);
            if (!string.IsNullOrWhiteSpace(message)) return message;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
        }
        var trimmed = body.Trim();
        return trimmed.Length is > 0 and < 300 ? trimmed : $"HTTP {(int)status} {status}";
    }

    private sealed class ApiException(int status, string message) : Exception(message)
    {
        public int Status { get; } = status;
    }
}
