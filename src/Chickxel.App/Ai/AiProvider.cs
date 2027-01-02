using Chickxel.App.Localization;
using System.Text.Json.Nodes;

namespace Chickxel.App.Ai;

/// <summary>AI가 부른 도구(이름은 MCP 서버 접두어를 뗀 것).</summary>
public sealed record ToolUseInfo(string Id, string Name, JsonObject? Input);

/// <summary>도구 결과: 오류인지와 짧은 글.</summary>
public sealed record ToolResultInfo(string ToolUseId, bool IsError, string Text);

/// <summary>한 차례(turn)의 끝. <see cref="NeedsLogin"/>: 로그인이 풀려 실패함(로그인 화면으로 돌아감).</summary>
public sealed record TurnResult(bool IsError, string? Subtype, string? Text, double? CostUsd, double? DurationMs, bool NeedsLogin = false);

/// <summary>CLI 프로세스가 뜻밖에 끝남.</summary>
public sealed record ExitInfo(int ExitCode, string StderrTail);

/// <summary>모델 목록 한 칸: CLI에 넘길 값(null = CLI 기본값), 목록에 보일 이름, 도움말.</summary>
public sealed record ModelChoice(string? Value, string Label, string? Tip);

/// <summary>사용 한도 창 하나(예: 5시간·주간): 이름 열쇠(<c>five_hour</c>·<c>seven_day</c>·분 단위 길이 등), 쓴 비율(0~1), 다시 차는 때.</summary>
public sealed record AiRateWindow(string Key, double Used, DateTimeOffset? ResetsAt, int? WindowMinutes = null);

/// <summary>
/// CLI가 알려 준 사용량: 지금 세션의 문맥(마지막 요청에 들어간 토큰 수 · 모델 문맥 창 크기, 모르면 null)과 계정의 사용 한도 창들.
/// </summary>
public sealed record AiUsage(long? ContextTokens, long? ContextWindow, IReadOnlyList<AiRateWindow> Limits)
{
    /// <summary>문맥을 쓴 비율(0~1, 모르면 null).</summary>
    public double? ContextUsed => ContextTokens is { } t && ContextWindow is long w and > 0 ? Math.Clamp((double)t / w, 0, 1) : null;
}

/// <summary>
/// 대화 하나(CLI 프로세스를 띄워 메시지를 보내고 답·도구 호출을 이벤트로 알림). 이벤트는 모두 UI 스레드에서 발생한다.
/// <see cref="Cancel"/>·<see cref="Restart"/> 뒤의 <see cref="Send"/>는 같은 대화를 이어 가고, <see cref="Reset"/>은 대화를 잊는다.
/// </summary>
public interface IChatSession : IDisposable
{
    /// <summary>모델(null = CLI 기본값). 다음에 프로세스를 띄울 때 적용된다.</summary>
    string? Model { get; set; }

    /// <summary>생각 정도(<see cref="AiProvider.EffortLevels"/>의 값, null = CLI 기본값). 다음에 프로세스를 띄울 때 적용된다. 고를 수 없는 CLI는 무시한다.</summary>
    string? Effort { get => null; set { } }

    /// <summary>새 대화를 시작할 때의 작업 폴더(없으면 CLI마다 정한 곳).</summary>
    string? WorkingDirectory { get; set; }

    /// <summary>CLI 세션 ID(이어 가기용, 아직 없으면 null). 대화를 저장할 때 남긴다.</summary>
    string? SessionId { get; }

    /// <summary>이 세션을 이어 갈 때 쓸 작업 폴더(세션 기록이 그 폴더에 묶이는 CLI만, 아니면 null).</summary>
    string? SessionDirectory { get; }

    /// <summary>답을 기다리는 중.</summary>
    bool IsTurnActive { get; }

    /// <summary>답 글 블록이 새로 시작됨(스트리밍).</summary>
    event Action? TextStarted;
    /// <summary>스트리밍 중인 답 글 조각.</summary>
    event Action<string>? TextDelta;
    /// <summary>응답 블록이 시작됨(진행 표시용): 종류("thinking" / "tool_use" / "text")와 도구 이름(도구일 때).</summary>
    event Action<string, string?>? BlockStarted;
    /// <summary>지금 블록에 받은 글자 수(진행 표시용).</summary>
    event Action<int>? BlockProgress;
    /// <summary>다 받은 답 글 블록.</summary>
    event Action<string>? AssistantText;
    event Action<ToolUseInfo>? ToolUse;
    event Action<ToolResultInfo>? ToolResult;
    event Action<TurnResult>? TurnCompleted;
    /// <summary>프로세스가 뜻밖에 끝남(차례 중이었으면 그 차례도 끝남).</summary>
    event Action<ExitInfo>? Exited;
    /// <summary>사용자에게 알릴 짧은 안내(이어 가기 실패·CLI 경고 등).</summary>
    event Action<string>? Notice;
    /// <summary>CLI가 chickxel MCP에 연결하지 못함(세션 프로세스마다 한 번). 글은 짐작한 원인과 확인할 것.</summary>
    event Action<string>? McpProblem;
    /// <summary>CLI가 알려 준 실제 모델 ID(기본값·별칭이 가리킨 것). 알려 주지 않는 CLI는 부르지 않는다.</summary>
    event Action<string>? ModelResolved;
    /// <summary>사용량(문맥·사용 한도)을 새로 알게 됨. 알려 주지 않는 CLI는 부르지 않는다.</summary>
    event Action<AiUsage>? UsageUpdated { add { } remove { } }

    /// <summary>메시지(글 + PNG 이미지)를 보낸다. 프로세스를 띄우지 못하면 예외(Win32Exception 등).</summary>
    void Send(string text, IReadOnlyList<byte[]> pngImages);

    /// <summary>지금 차례를 멈춘다(프로세스를 끝냄). 다음 <see cref="Send"/>는 같은 대화를 이어 간다.</summary>
    void Cancel();

    /// <summary>설정(모델 등)을 바꾼 뒤: 프로세스를 끝내고 다음 <see cref="Send"/>에서 같은 대화를 이어 다시 띄운다.</summary>
    void Restart();

    /// <summary>새 대화: 프로세스를 끝내고 대화를 잊는다.</summary>
    void Reset();

    /// <summary>저장한 대화를 이어 간다: 프로세스를 끝내고 다음 <see cref="Send"/>가 <paramref name="sessionId"/> 세션을 <paramref name="directory"/>에서 이어 간다.</summary>
    void Resume(string sessionId, string? directory);
}

/// <summary>
/// 채팅에 쓰는 AI CLI 하나(Claude Code / Codex / Antigravity CLI / Gemini CLI): 찾기·설치 안내·로그인·모델 목록·대화 만들기.
/// 로그인 정보는 각 CLI가 보관하며 Chickxel은 읽지 않는다.
/// </summary>
public abstract class AiProvider
{
    public static readonly AiProvider Claude = new ClaudeProvider();
    public static readonly AiProvider Codex = new CodexProvider();
    public static readonly AiProvider Antigravity = new AntigravityProvider();
    public static readonly AiProvider Gemini = new GeminiProvider();

    /// <summary>채팅 창 AI 목록 순서: CLI 넷, 그 뒤에 API로 직접 부르는 AI(베타 — <see cref="ApiProvider"/>).</summary>
    public static IReadOnlyList<AiProvider> All { get; } = [Claude, Codex, Antigravity, Gemini, .. ApiProvider.All];

    /// <summary>CLI로 부르는 AI(설치·로그인·업데이트 점검 대상).</summary>
    public static IReadOnlyList<AiProvider> Clis { get; } = [Claude, Codex, Antigravity, Gemini];

    /// <summary>설정 값으로 찾는다(모르는 값·null = Claude).</summary>
    public static AiProvider FromId(string? id) => All.FirstOrDefault(p => p.Id == id) ?? Claude;

    /// <summary>설정에 저장하는 값.</summary>
    public abstract string Id { get; }
    /// <summary>창 제목·차례 이름("Claude" / "Codex" / "Gemini").</summary>
    public abstract string Name { get; }
    /// <summary>AI 목록에 보일 이름(베타면 꼬리표를 붙임).</summary>
    public string DisplayName => IsBeta ? string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.BetaName, Name) : Name;
    /// <summary>아직 시험 중인 연결(목록 이름에 베타를 붙임).</summary>
    public virtual bool IsBeta => false;
    /// <summary>설치할 프로그램 이름("Claude Code" / "Codex CLI" / "Gemini CLI").</summary>
    public abstract string ProductName { get; }
    /// <summary>실행 파일 이름(확장자 없음).</summary>
    public abstract string Command { get; }
    /// <summary>로그인 안내에 쓰는 계정 설명.</summary>
    public abstract string AccountText { get; }
    /// <summary>AI 목록 항목의 풍선 도움말(어떤 프로그램과 계정으로 대화하는지).</summary>
    public virtual string ChooserTip
        => string.Format(global::System.Globalization.CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_ChatWindow_02EFD3D4E7, Name, ProductName, AccountText);
    /// <summary>로그인 명령 인자(숨은 로그인·터미널 로그인).</summary>
    public abstract IReadOnlyList<string> LoginArgs { get; }
    /// <summary>숨은 로그인이 브라우저가 보여 준 인증 코드를 입력받는지.</summary>
    public abstract bool LoginTakesCode { get; }
    /// <summary>창 없이 로그인 명령을 돌려 주소를 보여 주는 로그인을 쓸 수 있는지(아니면 터미널 로그인만).</summary>
    public virtual bool SupportsHiddenLogin => true;
    /// <summary>로그아웃 명령 인자(null = CLI에 로그아웃 명령이 없음 — 상태 창에서 단추를 감춤).</summary>
    public virtual IReadOnlyList<string>? LogoutArgs => ["logout"];
    /// <summary>설치 명령(제목, 명령) — 이 OS에 맞는 것이 먼저.</summary>
    public abstract IReadOnlyList<(string Title, string Command)> InstallCommands { get; }
    /// <summary>경로 직접 지정 칸의 예.</summary>
    public abstract string PathExample { get; }
    /// <summary>최신 버전을 확인할 npm 패키지(<see cref="AiUpdateCheck"/>). null = 스스로 업데이트하는 CLI라 확인하지 않음.</summary>
    public abstract string? NpmPackage { get; }

    public abstract string? GetPathOverride(AppSettings settings);
    public abstract void SetPathOverride(AppSettings settings, string? path);
    public abstract string? GetModel(AppSettings settings);
    public abstract void SetModel(AppSettings settings, string? model);

    /// <summary>실행 파일을 찾는다(설정에서 정한 경로 → PATH·흔한 설치 위치). 못 찾으면 null. API AI는 부를 주소(<see cref="ApiProvider"/>).</summary>
    public virtual string? Locate(AppSettings settings) => AiCli.Locate(Command, GetPathOverride(settings), ExtraCandidates());

    /// <summary>CLI 없이 API를 직접 부르는 AI인지(<see cref="ApiProvider"/>).</summary>
    public virtual bool IsApi => false;

    /// <summary>
    /// 로그인 대신 API 키로 쓸 때 CLI에 키를 넘기는 환경 변수(null = 키로 쓸 수 없음). 키는 <see cref="AiKeys"/>에 저장하고 세션 프로세스를 띄울 때 넣는다.
    /// </summary>
    public virtual string? ApiKeyVariable => null;

    /// <summary>API 키를 받는 곳(키 넣는 칸의 "키 받는 곳 열기" 단추). null이면 단추를 감춘다.</summary>
    public virtual string? ApiKeyUrl => null;

    /// <summary>저장한 API 키(없으면 null).</summary>
    public string? ApiKey => AiKeys.Get(Id);

    /// <summary>API 키로 로그인한 상태(키가 저장돼 있으면). 아니면 null.</summary>
    protected AuthStatus? ApiKeyStatus => ApiKeyVariable is not null && ApiKey is not null ? new AuthStatus(true, null, null, UiStrings.AiKey_AuthName, null) : null;

    /// <summary>저장한 API 키를 CLI 프로세스의 환경 변수(<see cref="ApiKeyVariable"/>)로 넣는다(없으면 그대로).</summary>
    public void ApplyApiKey(System.Diagnostics.ProcessStartInfo psi)
    {
        if (ApiKeyVariable is { } variable && ApiKey is { } key) psi.Environment[variable] = key;
    }

    /// <summary>상태 점검용: 직접 지정 경로부터 자동 탐색 경로까지, 실제 파일이 있는 후보를 순서대로 돌려준다.</summary>
    internal IEnumerable<string> LocateCandidates(AppSettings settings)
        => AiCli.LocateCandidates(Command, GetPathOverride(settings), ExtraCandidates());

    /// <summary>직접 지정한 경로를 제외하고 자동 탐색한다(설치 후 새 경로 확인용).</summary>
    public string? LocateAutomatically() => AiCli.Locate(Command, null, ExtraCandidates());

    /// <summary>PATH·흔한 설치 폴더 다음에 살필 곳(앱에 들어 있는 CLI 등).</summary>
    protected virtual IEnumerable<string> ExtraCandidates() => [];

    /// <summary>로그인 상태. 실행 실패·시간 초과는 <see cref="AuthStatus.Error"/>에 담는다.</summary>
    public abstract Task<AuthStatus> GetAuthStatusAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>모델 목록(첫 칸 = CLI 기본값, 무엇을 가리키는지 알면 이름에 붙임).</summary>
    public abstract IReadOnlyList<ModelChoice> Models(AppSettings settings);

    /// <summary>고를 수 있는 생각 정도(CLI에 넘기는 값, 낮은 것부터). 비었으면 이 AI는 생각 정도를 고를 수 없다(고르기 칸을 감춤).</summary>
    public virtual IReadOnlyList<string> EffortLevels => [];

    /// <summary>설정에 남은 생각 정도(null = CLI 기본값, 목록에 없는 값도 null).</summary>
    public string? GetEffort(AppSettings settings)
        => settings.AiEffort?.GetValueOrDefault(Id) is { } e && EffortLevels.Contains(e) ? e : null;

    /// <summary>생각 정도를 설정에 남긴다(null = CLI 기본값).</summary>
    public void SetEffort(AppSettings settings, string? effort)
    {
        if (effort is null) settings.AiEffort?.Remove(Id);
        else (settings.AiEffort ??= new Dictionary<string, string>())[Id] = effort;
    }

    /// <summary>세션이 알려 준 실제 모델을 기억한다(<paramref name="requested"/> = 보낸 값, null = 기본값). 목록 이름이 바뀌면 true.</summary>
    public virtual bool RememberResolved(AppSettings settings, string? requested, string actual) => false;

    /// <summary>
    /// 대화를 만든다. <paramref name="systemPrompt"/>: 프로세스를 띄울 때마다 부르는 시스템 프롬프트 — 채팅 창은 <see cref="AiCli.ChatSystemPrompt"/>(설정에 따라 바뀜), 효과 만들기 AI 칸은 <see cref="AiCli.EffectMakerSystemPrompt"/>.
    /// <paramref name="scope"/>: CLI에 넘길 MCP 토큰의 범위(효과 만들기 AI 칸 = <see cref="McpScope.EffectMaker"/> — 서버가 도구를 막음).
    /// </summary>
    public abstract IChatSession CreateSession(string path, McpServer mcp, Func<string> systemPrompt, McpScope scope);
}
