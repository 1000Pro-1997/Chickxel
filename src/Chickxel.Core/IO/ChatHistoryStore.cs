using System.Text.Json;
using System.Text.Json.Serialization;

namespace Chickxel.Core.IO;

/// <summary>저장한 대화의 한 줄 종류(화면에 보인 대로 다시 그리는 데 씀).</summary>
public enum ChatItemKind
{
    /// <summary>사용자 메시지(글 + 첨부 미리보기).</summary>
    User,
    /// <summary>AI 답 글.</summary>
    Assistant,
    /// <summary>AI가 부른 도구 한 줄(<see cref="ChatItem.Error"/> = 실패).</summary>
    Tool,
    /// <summary>안내 한 줄(흐린 글).</summary>
    Notice,
    /// <summary>오류 한 줄.</summary>
    Error,
    /// <summary>차례가 끝난 뒤의 캔버스 모습(작은 그림 하나).</summary>
    Snapshot,
    /// <summary>차례 끝 비용·시간 줄.</summary>
    Footer,
    /// <summary>AI 그리기(그림 생성 → 픽셀 변환) 결과: 결과 그림, 결과 글, 다시 열 기록(<see cref="ChatItem.Job"/>).</summary>
    AiDraw,
    /// <summary>그림 생성에 실제로 보낸 프롬프트(접힌 요약과 펼친 본문).</summary>
    AiDrawPrompt,
}

/// <summary>저장한 대화의 한 줄.</summary>
public sealed class ChatItem
{
    public ChatItemKind Kind { get; set; }
    public string Text { get; set; } = "";
    /// <summary>작은 PNG 그림(base64): 사용자 첨부의 미리보기, <see cref="ChatItemKind.Snapshot"/>의 캔버스 모습. 없으면 null.</summary>
    public List<string>? Images { get; set; }
    /// <summary>사용자가 붙인 그림 수(미리보기를 남기지 못한 것 포함).</summary>
    public int ImageCount { get; set; }
    /// <summary><see cref="ChatItemKind.Tool"/>: 도구가 실패함.</summary>
    public bool Error { get; set; }
    /// <summary><see cref="ChatItemKind.AiDraw"/>: 생성 기록 id(<c>Chickxel.Core.AiDraw.AiDrawJobStore</c> — "변환하기"로 정리 창을 엶). 없으면 null.</summary>
    public string? Job { get; set; }
    /// <summary><see cref="ChatItemKind.AiDrawPrompt"/>: 접힌 줄에 보일 사용자 질문 요약.</summary>
    public string? PromptSummary { get; set; }
}

/// <summary>대화 하나에서 AI 하나가 쓰던 CLI 세션: 세션 ID, 세션을 시작한 작업 폴더(Claude만 — 이어 갈 때 같은 폴더여야 함), 그 AI가 마지막으로 본 대화 줄 수.</summary>
public sealed record ChatProviderSession(string Id, string? Directory, int Seen);

/// <summary>
/// 저장한 대화 하나: 제목(첫 메시지), 마지막으로 답한 AI(<see cref="Provider"/>)와 모델(null = CLI 기본값), AI마다의 CLI 세션(<see cref="Sessions"/> — 이어 가기용),
/// 즐겨찾기, 다시 그릴 대화 줄. 한 대화를 여러 AI가 번갈아 이어 간다.
/// </summary>
public sealed class SavedChat
{
    public string Id { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Model { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    /// <summary>
    /// AI id → 그 AI의 CLI 세션. 세션이 없는 AI로 보내면 새 세션에 지금까지의 대화 정리(<see cref="ChatRecap"/>)를 붙이고, 세션이 본 뒤로 다른 AI가 답한 줄이 있으면
    /// 그 뒤 대화 정리를 붙인다. 마지막 차례를 지우거나 고치면(CLI 세션에서는 차례를 뺄 수 없음) 모두 버린다.
    /// </summary>
    public Dictionary<string, ChatProviderSession>? Sessions { get; set; }
    public bool Favorite { get; set; }
    public List<ChatItem> Items { get; set; } = new();

    public ChatSummary Summary() => new(Id, Title, Provider, Model, UpdatedUtc, Favorite);
}

/// <summary>대화 목록 한 칸(목록 파일 <c>index.json</c>에 담음): 마지막으로 답한 AI와 모델 포함.</summary>
public sealed record ChatSummary(string Id, string Title, string? Provider, string? Model, DateTime UpdatedUtc, bool Favorite);

/// <summary>
/// AI 채팅 대화 보관소(예: <c>&lt;앱 설정 폴더&gt;/Chickxel/Chats</c>). 모든 AI의 대화를 한 폴더에 둔다:
/// 대화마다 <c>&lt;id&gt;.json</c>(<see cref="SavedChat"/>) + 목록 <c>index.json</c>(<see cref="ChatSummary"/>, 깨지거나 없으면 대화 파일로 다시 만듦).
/// 예전 판의 AI별 폴더(<c>&lt;폴더&gt;/&lt;AI id&gt;/</c>)는 처음 쓸 때 이 폴더로 합친다(<see cref="MergeLegacyFolders"/>).
/// 파일은 임시 파일에 쓴 뒤 바꿔치기한다. <see cref="MaxChats"/>개까지 두고, 넘치면 즐겨찾기가 아닌 가장 오래된 대화부터 지운다
/// (즐겨찾기와 방금 저장한 대화는 지우지 않으므로 넘을 수 있음). 한 스레드에서만 쓴다(밀린 저장은 <see cref="ChatSaveQueue"/>가 잇는다).
/// </summary>
public sealed class ChatHistoryStore(string root)
{
    public const int MaxChats = 60;
    public const int TitleLength = 40;
    public const string IndexName = "index.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private bool _merged;

    public string Root { get; } = root;

    /// <summary>대화 id(와 예전 AI 폴더 이름)로 쓸 수 있는 이름(영문 소문자·숫자·'-'·'_'만, 경로가 밖으로 새지 않게).</summary>
    public static bool IsValidName(string? name)
        => name is { Length: > 0 and <= 64 } && name.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_');

    /// <summary>새 대화 id.</summary>
    public static string NewId() => Guid.NewGuid().ToString("N");

    private string FileOf(string id)
        => IsValidName(id) ? Path.Combine(Root, id + ".json") : throw new ArgumentException($"Invalid chat id: {id}", nameof(id));

    private string IndexFile => Path.Combine(Root, IndexName);

    /// <summary>첫 메시지로 만든 제목: 줄바꿈·겹친 공백을 한 칸으로, 앞뒤 공백을 떼고 <paramref name="max"/>자가 넘으면 자르고 "…".</summary>
    public static string MakeTitle(string text, int max = TitleLength)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var s = string.Join(' ', words);
        return s.Length <= max ? s : s[..max].TrimEnd() + "…";
    }

    /// <summary>목록 순서: 즐겨찾기 먼저, 그 안에서와 나머지는 최근에 고친 것부터.</summary>
    public static List<ChatSummary> Order(IEnumerable<ChatSummary> chats)
        => [.. chats.OrderByDescending(c => c.Favorite).ThenByDescending(c => c.UpdatedUtc).ThenBy(c => c.Id, StringComparer.Ordinal)];

    /// <summary>
    /// 지울 대화: 모두 <paramref name="max"/>개를 넘으면 즐겨찾기가 아닌 가장 오래된(마지막으로 고친 때) 것부터 넘지 않을 때까지.
    /// 즐겨찾기와 <paramref name="keepId"/>(방금 저장한 대화)는 지우지 않는다.
    /// </summary>
    public static List<ChatSummary> SelectEvict(IEnumerable<ChatSummary> chats, int max, string? keepId)
    {
        var list = chats.ToList();
        var evict = new List<ChatSummary>();
        int count = list.Count;
        foreach (var c in list.Where(c => !c.Favorite && c.Id != keepId).OrderBy(c => c.UpdatedUtc).ThenBy(c => c.Id, StringComparer.Ordinal))
        {
            if (count <= max) break;
            evict.Add(c);
            count--;
        }
        return evict;
    }

    /// <summary>대화 목록(<see cref="Order"/> 순서, 파일이 없는 항목은 뺌).</summary>
    public List<ChatSummary> List()
    {
        MergeLegacyFolders();
        if (!Directory.Exists(Root)) return [];
        var index = ReadIndex();
        if (index is null)
        {
            index = Rebuild();
            TryWriteIndex(index);
        }
        return Order(index.Where(c => IsValidName(c.Id) && File.Exists(FileOf(c.Id))));
    }

    /// <summary>대화 하나를 읽는다. 없거나 깨졌으면 null.</summary>
    public SavedChat? Load(string id)
    {
        if (!IsValidName(id)) return null;
        MergeLegacyFolders();
        return Read(FileOf(id), id);
    }

    /// <summary>
    /// 대화를 쓰고(새 것이면 목록에 더함) 넘친 대화를 지운다(<see cref="SelectEvict"/>). 지운 대화 id 목록.
    /// 쓰지 못하면 예외(IOException·잘못된 id면 ArgumentException 등).
    /// </summary>
    public List<string> Save(SavedChat chat)
    {
        var file = FileOf(chat.Id);
        MergeLegacyFolders();
        Directory.CreateDirectory(Root);
        AtomicFile.Write(file, JsonSerializer.SerializeToUtf8Bytes(chat, Options), flushToDisk: false);
        var list = List().Where(c => c.Id != chat.Id).ToList();
        list.Add(chat.Summary());
        var evicted = SelectEvict(list, MaxChats, chat.Id);
        foreach (var e in evicted)
        {
            TryDeleteFile(FileOf(e.Id));
            list.Remove(e);
        }
        WriteIndex(Order(list));
        return [.. evicted.Select(e => e.Id)];
    }

    /// <summary>즐겨찾기를 켜고 끈다. 대화가 없으면 false.</summary>
    public bool SetFavorite(string id, bool favorite)
    {
        if (Load(id) is not { } chat) return false;
        if (chat.Favorite == favorite) return true;
        chat.Favorite = favorite;
        AtomicFile.Write(FileOf(id), JsonSerializer.SerializeToUtf8Bytes(chat, Options), flushToDisk: false);
        var list = List().Select(c => c.Id == id ? c with { Favorite = favorite } : c);
        WriteIndex(Order(list));
        return true;
    }

    /// <summary>대화를 지운다. 지웠으면 true.</summary>
    public bool Delete(string id)
    {
        if (!IsValidName(id)) return false;
        MergeLegacyFolders();
        bool removed = TryDeleteFile(FileOf(id));
        if (Directory.Exists(Root)) TryWriteIndex(List());
        return removed;
    }

    /// <summary>
    /// 예전 판의 AI별 폴더(<c>&lt;폴더&gt;/&lt;AI id&gt;/&lt;id&gt;.json</c>)를 이 폴더로 합친다(보관소마다 처음 쓸 때 한 번): 대화마다 AI를 폴더 이름으로 채우고
    /// 예전 세션 칸(<c>SessionId</c>·<c>SessionDirectory</c> — 마지막 차례를 지워 세션을 버린 대화(<c>NeedsRecap</c>)는 빼고)을 그 AI의 세션으로 옮긴 뒤 옛 파일과 목록을 지운다.
    /// 합친 뒤 넘친 대화는 지운다. 읽지 못하는 파일은 그대로 둔다.
    /// </summary>
    private void MergeLegacyFolders()
    {
        if (_merged) return;
        _merged = true;
        if (!Directory.Exists(Root)) return;
        bool any = false;
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(Root))
            {
                var provider = Path.GetFileName(dir);
                if (!IsValidName(provider)) continue;
                foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
                {
                    var id = Path.GetFileNameWithoutExtension(file);
                    if (Path.GetFileName(file) == IndexName || !IsValidName(id)) continue;
                    if (File.Exists(FileOf(id)) || ReadLegacy(file, id, provider) is not { } chat) continue;
                    AtomicFile.Write(FileOf(id), JsonSerializer.SerializeToUtf8Bytes(chat, Options), flushToDisk: false);
                    TryDeleteFile(file);
                    any = true;
                }
                TryDeleteFile(Path.Combine(dir, IndexName));
                if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 합치지 못한 것은 다음에 앱을 켤 때 다시 합친다.
        }
        if (!any) return;
        var list = Rebuild();
        foreach (var e in SelectEvict(list, MaxChats, null))
        {
            TryDeleteFile(FileOf(e.Id));
            list.Remove(e);
        }
        TryWriteIndex(Order(list));
    }

    /// <summary>예전 판 대화 파일 하나를 읽어 지금 모양으로 바꾼다(없거나 깨졌으면 null).</summary>
    private static SavedChat? ReadLegacy(string file, string id, string provider)
    {
        try
        {
            var json = File.ReadAllText(file);
            var chat = JsonSerializer.Deserialize<SavedChat>(json, Options);
            if (chat is null || chat.Id != id) return null;
            if (chat.Provider.Length == 0) chat.Provider = provider;
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            bool needsRecap = root.TryGetProperty("NeedsRecap", out var nr) && nr.ValueKind == JsonValueKind.True;
            if (!needsRecap && root.TryGetProperty("SessionId", out var sid) && sid.ValueKind == JsonValueKind.String && sid.GetString() is { Length: > 0 } sessionId)
            {
                var directory = root.TryGetProperty("SessionDirectory", out var sd) && sd.ValueKind == JsonValueKind.String ? sd.GetString() : null;
                chat.Sessions = new() { [chat.Provider] = new ChatProviderSession(sessionId, directory, chat.Items.Count) };
            }
            return chat;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static SavedChat? Read(string file, string id)
    {
        try
        {
            if (!File.Exists(file)) return null;
            var chat = JsonSerializer.Deserialize<SavedChat>(File.ReadAllText(file), Options);
            return chat is null || chat.Id != id ? null : chat;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private List<ChatSummary>? ReadIndex()
    {
        try
        {
            return File.Exists(IndexFile) ? JsonSerializer.Deserialize<List<ChatSummary>>(File.ReadAllText(IndexFile), Options) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>목록 파일이 없거나 깨졌을 때: 대화 파일을 모두 읽어 목록을 다시 만든다.</summary>
    private List<ChatSummary> Rebuild()
    {
        var list = new List<ChatSummary>();
        foreach (var file in Directory.EnumerateFiles(Root, "*.json"))
        {
            var id = Path.GetFileNameWithoutExtension(file);
            if (Path.GetFileName(file) == IndexName || !IsValidName(id)) continue;
            if (Read(file, id) is { } chat) list.Add(chat.Summary());
        }
        return list;
    }

    private void WriteIndex(List<ChatSummary> list)
        => AtomicFile.Write(IndexFile, JsonSerializer.SerializeToUtf8Bytes(list, Options), flushToDisk: false);

    private void TryWriteIndex(List<ChatSummary> list)
    {
        try
        {
            WriteIndex(list);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 목록은 다음에 다시 만든다.
        }
    }

    private static bool TryDeleteFile(string file)
    {
        try
        {
            if (!File.Exists(file)) return false;
            File.Delete(file);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
