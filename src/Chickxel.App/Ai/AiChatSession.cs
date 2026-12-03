using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Chickxel.App.Localization;
using Chickxel.Core.IO;

namespace Chickxel.App.Ai;

/// <summary>
/// AI 대화 하나의 화면 없는 진행: CLI 세션과 그 경로, 지금 대화(<see cref="SavedChat"/>)와 저장할 줄, 차례(보내기 · 스트리밍 글 · 도구 호출 · 멈춤 · 끝 줄),
/// 차례 끝 저장(<see cref="ChatSaveQueue"/>)과 마지막으로 보던 대화 기억을 맡는다. AI 채팅 창의 탭과 도구 AI 칸(<see cref="ToolAiPanel"/>)이 함께 쓴다.
/// 세션 이벤트는 지금 세션 것만, 차례 이벤트는 차례가 도는 동안만 화면 쪽 이벤트로 넘기고, 화면은 그것을 받아 그린다(모두 UI 스레드).
/// 저장할 줄은 여기서 넣는다: 답 글·도구 줄·끝 줄. 화면이 그리는 안내·오류·캔버스 모습 같은 줄은 화면이 <see cref="Record"/>로 넣는다.
/// </summary>
internal sealed class AiChatSession
{
    private readonly Func<AiProvider> _provider;
    private readonly AppSettings _settings;
    private readonly ChatSaveQueue _saves;
    private readonly Func<Dictionary<string, string>> _lastOpen;
    private readonly bool _saveLastOpen;
    private readonly Func<ToolUseInfo, string> _toolText;
    private readonly Stopwatch _clock = new();
    /// <summary>스트리밍 중인 답 글(열린 블록이 있을 때만).</summary>
    private readonly StringBuilder _stream = new();
    /// <summary>도는 도구 호출 id → 호출(이 차례 것만).</summary>
    private readonly Dictionary<string, ToolCall> _tools = new();
    private bool _streamOpen;
    /// <summary>이 차례를 이어 보냈음(<see cref="FollowUp"/>) — 끝 줄의 시간은 CLI가 알린 시간 대신 전체 시간.</summary>
    private bool _continued;
    /// <summary>이 차례에서 이어 보내기 전까지 쓴 비용.</summary>
    private double _earlierCostUsd;

    /// <param name="provider">지금 AI(칸에서 바꿀 수 있음).</param>
    /// <param name="saves">대화 보관소와 밀린 저장 줄(창 하나가 여러 대화와 함께 쓸 수 있음).</param>
    /// <param name="lastOpen">설정의 "AI id → 마지막으로 보던 대화 id" 표(없으면 만들어 돌려줌).</param>
    /// <param name="saveLastOpen">마지막으로 보던 대화를 바꿀 때 설정을 바로 저장한다.</param>
    /// <param name="toolText">도구 호출 줄의 글(저장할 줄에도 씀).</param>
    public AiChatSession(Func<AiProvider> provider, AppSettings settings, ChatSaveQueue saves, Func<Dictionary<string, string>> lastOpen, bool saveLastOpen,
        Func<ToolUseInfo, string> toolText)
    {
        _provider = provider;
        _settings = settings;
        _saves = saves;
        _lastOpen = lastOpen;
        _saveLastOpen = saveLastOpen;
        _toolText = toolText;
    }

    /// <summary>AI가 부른 도구 하나: 이름, 저장할 줄(결과가 오면 화면이 글을 고침), 시작 시각(<see cref="Stopwatch.GetTimestamp"/>).</summary>
    public sealed class ToolCall(string name, ChatItem item, long started)
    {
        public string Name { get; } = name;
        public ChatItem Item { get; } = item;
        public long Started { get; set; } = started;
        public TimeSpan Elapsed => Stopwatch.GetElapsedTime(Started);
    }

    public IChatSession? Session { get; private set; }
    /// <summary>세션을 띄운 CLI 실행 파일(설정에서 바뀌면 다시 확인).</summary>
    public string? CliPath { get; set; }
    /// <summary>지금 대화(저장한 적이 있거나 첫 메시지를 보낸 대화). null = 아직 시작하지 않음.</summary>
    public SavedChat? Chat { get; private set; }
    /// <summary>지금 대화에 그린 줄(저장할 내용).</summary>
    public List<ChatItem> Items { get; private set; } = new();
    /// <summary>차례가 도는 중.</summary>
    public bool IsRunning { get; private set; }
    /// <summary>도는(또는 마지막) 차례가 시작된 뒤 걸린 시간.</summary>
    public TimeSpan TurnElapsed => _clock.Elapsed;
    /// <summary>열린 스트리밍 답 글(없으면 빈 글).</summary>
    public string StreamText => _stream.ToString();
    /// <summary>CLI 경로가 세션을 띄운 뒤 바뀌었는지(설정에서 바꿈 — 다시 확인해야 함).</summary>
    public bool CliPathChanged => CliPath != _provider().Locate(_settings);

    /// <summary>
    /// 차례가 오류 없이 끝날 때 같은 차례로 이어 보낼 메시지(글 + PNG). null이면 끝낸다. 만들거나 보내다 실패하면 그 글로 차례를 끝낸다.
    /// </summary>
    public Func<(string Message, IReadOnlyList<byte[]> Images)?>? FollowUp { get; set; }

    /// <summary>답 글 블록이 새로 열림(스트리밍).</summary>
    public event Action? StreamOpened;
    /// <summary>열린 블록에 글이 더 옴(<see cref="StreamText"/>).</summary>
    public event Action? StreamChanged;
    /// <summary>열린 블록이 닫힘(마지막 글 — 비었을 수 있음, 비지 않았으면 저장할 줄에 넣었음).</summary>
    public event Action<string>? StreamClosed;
    /// <summary>다 받은 답 글(열린 블록이 있었으면 그 블록의 마지막 글). 저장할 줄에 넣는다.</summary>
    public event Action<string>? Answer;
    /// <summary>도구 호출 시작(저장할 줄에 넣었음).</summary>
    public event Action<ToolUseInfo, ToolCall>? ToolStarted;
    /// <summary>도구 결과(호출을 모르면 null).</summary>
    public event Action<ToolResultInfo, ToolCall?>? ToolFinished;
    /// <summary>응답 블록 시작(진행 표시용): 종류와 도구 이름.</summary>
    public event Action<string, string?>? BlockStarted;
    /// <summary>지금 블록에 받은 글자 수(진행 표시용).</summary>
    public event Action<int>? BlockProgress;
    /// <summary>같은 차례로 이어 보냄(<see cref="FollowUp"/>).</summary>
    public event Action? TurnContinued;
    /// <summary>차례가 끝나는 중(오류 글 또는 null): 끝 줄 앞에 그릴 것(오류·캔버스 모습)을 붙인다.</summary>
    public event Action<string?>? TurnEnding;
    /// <summary>차례가 끝나 저장함: 오류 글(또는 null), 멈춤인지, 끝 줄 글(저장할 줄에 넣었음).</summary>
    public event Action<string?, bool, string>? TurnEnded;
    /// <summary>차례 밖의 오류(세션이 끝남·결과 오류).</summary>
    public event Action<string>? Problem;
    /// <summary>세션이 알린 짧은 안내.</summary>
    public event Action<string>? Notice;
    /// <summary>CLI가 편집기 MCP에 연결하지 못함(글 끝에 세션의 CLI 경로).</summary>
    public event Action<string>? McpProblem;
    /// <summary>로그인이 풀림(다시 확인).</summary>
    public event Action? LoginLost;
    /// <summary>CLI가 알려 준 실제 모델을 설정에 남김(모델 목록을 다시 채움).</summary>
    public event Action? ModelRemembered;
    /// <summary>대화를 저장하지 못함(그 글).</summary>
    public event Action<string>? SaveFailed;

    // ───────────── 세션 ─────────────

    /// <summary>새 세션을 붙인다(앞 세션은 끝냄). 이벤트는 이 세션이 지금 세션인 동안만 넘긴다.</summary>
    public void Attach(IChatSession s, string? model)
    {
        Session?.Dispose();
        Session = s;
        s.Model = model;
        var sessionPath = CliPath;
        s.TextStarted += () =>
        {
            if (IsCurrent(s) && IsRunning) OpenStream();
        };
        s.TextDelta += delta =>
        {
            if (!IsCurrent(s) || !IsRunning) return;
            if (!_streamOpen) OpenStream();
            _stream.Append(delta);
            StreamChanged?.Invoke();
        };
        s.AssistantText += text =>
        {
            if (!IsCurrent(s) || !IsRunning || text.Length == 0) return;
            _streamOpen = false;
            _stream.Clear();
            Answer?.Invoke(text);
            Record(new ChatItem { Kind = ChatItemKind.Assistant, Text = text });
        };
        s.ToolUse += info =>
        {
            if (!IsCurrent(s) || !IsRunning) return;
            CloseStream();
            var call = new ToolCall(info.Name, new ChatItem { Kind = ChatItemKind.Tool, Text = _toolText(info) }, Stopwatch.GetTimestamp());
            if (info.Id.Length > 0) _tools[info.Id] = call;
            Record(call.Item);
            ToolStarted?.Invoke(info, call);
        };
        s.BlockStarted += (kind, name) =>
        {
            if (IsCurrent(s) && IsRunning) BlockStarted?.Invoke(kind, name);
        };
        s.BlockProgress += chars =>
        {
            if (IsCurrent(s)) BlockProgress?.Invoke(chars);
        };
        s.ToolResult += info =>
        {
            if (!IsCurrent(s) || !IsRunning) return;
            _tools.Remove(info.ToolUseId, out var call);
            ToolFinished?.Invoke(info, call);
        };
        s.TurnCompleted += r =>
        {
            if (!IsCurrent(s)) return;
            string? error = r.IsError
                ? string.Format(CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_HookSession_E1F3DD4697, string.IsNullOrWhiteSpace(r.Text) ? r.Subtype ?? UiStrings.S_ChatWindow_HookSession_365CF8E859 : r.Text)
                : null;
            if (IsRunning && error is null && FollowUp is { } followUp)
            {
                try
                {
                    if (followUp() is { } next)
                    {
                        s.Send(next.Message, next.Images);
                        _earlierCostUsd += r.CostUsd ?? 0;
                        _continued = true;
                        TurnContinued?.Invoke();
                        return;
                    }
                }
                catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException or FormatException)
                {
                    error = ex.Message;
                }
            }
            if (IsRunning) EndTurn(error, r, cancelled: false);
            else if (error is not null) Problem?.Invoke(error);
            if (r.NeedsLogin) LoginLost?.Invoke();
        };
        s.Exited += info =>
        {
            if (!IsCurrent(s)) return;
            var message = string.Format(CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_HookSession_5674519D81, _provider().Name, info.ExitCode);
            if (info.StderrTail.Length > 0) message += "\n" + info.StderrTail;
            if (IsRunning) EndTurn(message, null, cancelled: false);
            else Problem?.Invoke(message);
        };
        s.Notice += text =>
        {
            if (IsCurrent(s)) Notice?.Invoke(text);
        };
        s.McpProblem += text =>
        {
            if (IsCurrent(s)) McpProblem?.Invoke(text + "\n" + UiStrings.FormatChat_McpCliPath(path: sessionPath ?? UiStrings.AiStatus_Unknown));
        };
        s.ModelResolved += model =>
        {
            if (IsCurrent(s) && _provider().RememberResolved(_settings, s.Model, model)) ModelRemembered?.Invoke();
        };
    }

    private bool IsCurrent(IChatSession s) => ReferenceEquals(s, Session);

    /// <summary>세션을 버린다(도는 차례는 멈춤, CLI 경로도 잊음 — 다시 확인할 때 새로 띄움).</summary>
    public void DropSession()
    {
        StopTurn();
        Session?.Dispose();
        Session = null;
        CliPath = null;
    }

    /// <summary>창·칸을 닫을 때: 밀린 저장을 끝내고 세션을 끝낸다(차례는 먼저 <see cref="StopTurn"/>).</summary>
    public void Close()
    {
        _saves.Flush();
        Session?.Dispose();
        Session = null;
    }

    /// <summary>모델을 바꿈: 도는 차례를 멈추고 같은 대화를 이어 다음 메시지부터 새 모델로 띄운다. 세션이 없으면 false.</summary>
    public bool ChangeModel(string? model)
    {
        if (Session is not { } s) return false;
        StopTurn();
        s.Model = model;
        s.Restart();
        return true;
    }

    // ───────────── 차례 ─────────────

    /// <summary>메시지(글 + 첨부 그림)를 세션에 보내고 차례를 연다. 보내지 못하면 그 오류 글(차례는 열지 않음).</summary>
    public string? StartTurn(string message, IReadOnlyList<ChatAttachment> attachments)
    {
        var s = Session ?? throw new InvalidOperationException("No chat session.");
        try
        {
            s.Send(message, attachments.Select(a => a.Png).ToList());
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            return string.Format(CultureInfo.CurrentCulture, UiStrings.S_ChatWindow_Send_E1ACACFBF7, _provider().Command, ex.Message);
        }
        IsRunning = true;
        _clock.Restart();
        _tools.Clear();
        _stream.Clear();
        _streamOpen = false;
        _earlierCostUsd = 0;
        _continued = false;
        return null;
    }

    /// <summary>도는 차례를 멈춘다(프로세스를 끝내고 멈춤 표시로 마무리).</summary>
    public void StopTurn()
    {
        if (!IsRunning) return;
        Session?.Cancel();
        EndTurn(null, null, cancelled: true);
    }

    /// <summary>
    /// 차례를 마무리한다: 스트리밍 글을 닫고, 화면이 끝 줄 앞에 붙일 것을 붙이게 한 뒤(<see cref="TurnEnding"/>) 끝 줄(멈춤·비용·시간)을 넣고 대화를 저장한다.
    /// 이어 보낸 차례면 시간은 전체 시간, 아니면 CLI가 알린 시간(없으면 전체 시간).
    /// </summary>
    public void EndTurn(string? error, TurnResult? result, bool cancelled)
    {
        if (!IsRunning) return;
        IsRunning = false;
        CloseStream();
        _tools.Clear();
        TurnEnding?.Invoke(error);
        double ms = _continued ? _clock.Elapsed.TotalMilliseconds : result?.DurationMs ?? _clock.Elapsed.TotalMilliseconds;
        var footer = ChatTurnFooter.Text(cancelled, _earlierCostUsd + (result?.CostUsd ?? 0), ms / 1000);
        Record(new ChatItem { Kind = ChatItemKind.Footer, Text = footer });
        Save();
        TurnEnded?.Invoke(error, cancelled, footer);
    }

    private void OpenStream()
    {
        CloseStream();
        _streamOpen = true;
        StreamOpened?.Invoke();
    }

    /// <summary>열린 스트리밍 글을 마무리한다(비지 않았으면 저장할 줄에 넣음).</summary>
    private void CloseStream()
    {
        if (_streamOpen)
        {
            var text = _stream.ToString();
            if (text.Length > 0) Record(new ChatItem { Kind = ChatItemKind.Assistant, Text = text });
            _streamOpen = false;
            StreamClosed?.Invoke(text);
        }
        _stream.Clear();
    }

    // ───────────── 저장한 대화 ─────────────

    /// <summary>대화 보관소(밀린 저장이 끝난 뒤).</summary>
    public ChatHistoryStore Store => _saves.Store;

    /// <summary>대화 줄을 저장할 내용에 더한다(다음 저장 때 파일에 들어감).</summary>
    public void Record(ChatItem item) => Items.Add(item);

    /// <summary>보낼 메시지 글로 만든 대화 제목(글이 없고 그림만이면 그림 제목).</summary>
    public static string TitleFor(string text)
        => ChatImageTokens.WithoutTokens(text).Length > 0 ? ChatHistoryStore.MakeTitle(ChatImageTokens.Plain(text, UiStrings.Chat_Image_Label).Trim()) : UiStrings.Chat_History_ImageTitle;

    /// <summary>
    /// 메시지를 보냄: 첫 메시지면 새 대화를 만들고(마지막으로 보던 대화로 기억), 차례를 모두 지운 대화면 제목을 이 메시지로 바꾼다.
    /// 그리고 사용자 줄(글 + 첨부 미리보기)을 저장할 내용에 넣어 돌려준다.
    /// </summary>
    public ChatItem RecordUser(string text, IReadOnlyList<ChatAttachment> attachments)
    {
        if (Chat is null)
        {
            var now = DateTime.UtcNow;
            Chat = new SavedChat
            {
                Id = ChatHistoryStore.NewId(),
                Provider = _provider().Id,
                Title = TitleFor(text),
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            RememberOpen(Chat.Id);
        }
        else if (!ChatRecap.HasTurns(Items)) Chat.Title = TitleFor(text);
        var item = new ChatItem
        {
            Kind = ChatItemKind.User,
            Text = text,
            ImageCount = attachments.Count,
            // 칩 번호와 맞도록 미리보기를 만들지 못한 그림은 빈 글로 자리를 지킨다.
            Images = attachments.Count == 0 ? null : [.. attachments.Select(a => ChatHistoryViews.SavedThumb(a) ?? "")],
        };
        Record(item);
        return item;
    }

    /// <summary>
    /// 지금 대화를 저장한다(세션 ID·작업 폴더·모델·고친 시각 포함 — 작업 스레드에서 앞 저장에 이어). 넘친 옛 대화는 보관소가 지운다.
    /// 새 세션 ID를 얻었으면 남은 대화 정리는 더 붙이지 않는다(<see cref="SavedChat.NeedsRecap"/>).
    /// </summary>
    public void Save()
    {
        if (Chat is not { } chat) return;
        if (Session is { } s)
        {
            chat.Model = s.Model;
            chat.SessionId = s.SessionId;
            chat.SessionDirectory = s.SessionDirectory;
        }
        if (chat.SessionId is not null) chat.NeedsRecap = false;
        chat.UpdatedUtc = DateTime.UtcNow;
        chat.Items = Items;
        _saves.Save(chat, ex => Dispatcher.UIThread.Post(() => SaveFailed?.Invoke(UiStrings.FormatChat_History_SaveFailed(message: ex.Message))));
    }

    /// <summary>새 대화: 세션의 대화를 잊고 지금 대화를 비운다(저장한 대화는 그대로).</summary>
    public void NewChat()
    {
        Session?.Reset();
        Chat = null;
        Items = new List<ChatItem>();
    }

    /// <summary>저장한 대화를 지금 대화로 삼는다(세션은 <see cref="ResumeChat"/>).</summary>
    public void OpenChat(SavedChat chat)
    {
        Chat = chat;
        Items = chat.Items;
    }

    /// <summary>세션이 지금 대화의 CLI 세션을 같은 작업 폴더에서 이어 가게 한다(세션 ID가 없으면 새 대화).</summary>
    public void ResumeChat(string? model)
    {
        if (Session is not { } s) return;
        s.Model = model;
        if (Chat?.SessionId is { } id) s.Resume(id, Chat.SessionDirectory);
        else s.Reset();
    }

    /// <summary>
    /// 마지막 차례를 저장할 줄에서 빼고 세션을 버린다(CLI 세션 기록에서는 차례를 뺄 수 없음 — 다음 메시지는 새 세션 + 남은 대화 정리).
    /// 차례가 남았으면 저장하고, 하나도 남지 않으면 저장한 대화 파일을 지운다(다음 메시지가 같은 대화로 다시 저장). 차례가 남았으면 true.
    /// </summary>
    public bool RemoveLastTurn()
    {
        ChatRecap.RemoveLastTurn(Items);
        Session?.Reset();
        bool hasTurns = ChatRecap.HasTurns(Items);
        if (Chat is { } chat)
        {
            chat.SessionId = null;
            chat.SessionDirectory = null;
            chat.NeedsRecap = hasTurns;
            if (hasTurns) Save();
            else
            {
                chat.Items = Items;
                Store.Delete(_provider().Id, chat.Id);
            }
        }
        return hasTurns;
    }

    /// <summary>이 AI에서 마지막으로 보던 대화를 설정에 적는다(null = 목록·새 대화).</summary>
    public void RememberOpen(string? id)
    {
        var map = _lastOpen();
        if (id is null) map.Remove(_provider().Id);
        else map[_provider().Id] = id;
        if (_saveLastOpen) _settings.Save();
    }

    /// <summary>이 AI에서 마지막으로 보던 대화(없거나 지워졌으면 null).</summary>
    public SavedChat? LoadLastOpen()
        => _lastOpen().GetValueOrDefault(_provider().Id) is { } id ? Load(id) : null;

    /// <summary>이 AI의 저장한 대화 하나(없거나 깨졌으면 null).</summary>
    public SavedChat? Load(string id) => Store.Load(_provider().Id, id);

    /// <summary>이 AI의 지난 대화 목록(즐겨찾기 먼저, 그다음 최근에 고친 순 — 읽지 못하면 빈 목록).</summary>
    public List<ChatSummary> ListChats()
    {
        try
        {
            return Store.List(_provider().Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>즐겨찾기를 켜고 끈다. 쓰지 못하면 알릴 글, 아니면 null.</summary>
    public string? ToggleFavorite(ChatSummary c)
    {
        try
        {
            Store.SetFavorite(_provider().Id, c.Id, !c.Favorite);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return UiStrings.FormatChat_History_SaveFailed(message: ex.Message);
        }
    }

    /// <summary>저장한 대화를 지운다.</summary>
    public void Delete(string id) => Store.Delete(_provider().Id, id);
}
