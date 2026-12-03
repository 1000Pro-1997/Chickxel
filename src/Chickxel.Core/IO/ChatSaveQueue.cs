namespace Chickxel.Core.IO;

/// <summary>
/// 대화 보관소(<see cref="ChatHistoryStore"/>)와 밀린 저장 줄: 차례 끝 저장은 작업 스레드에서 앞 저장에 이어 차례대로 쓴다(겹치거나 순서가 바뀌지 않게).
/// 저장은 한 스레드(UI)에서만 잇는다. 목록·읽기·지우기 같은 다른 쓰임은 <see cref="Store"/>로.
/// 살아 있는 줄은 모두 기억해 두어, 앱이 끝날 때 <see cref="FlushAll"/>로 밀린 저장을 마저 쓴다(창·칸을 닫지 않고 끝나도 마지막 차례를 잃지 않게).
/// </summary>
public sealed class ChatSaveQueue
{
    /// <summary>살아 있는 줄(약한 참조 — 밀린 저장이 있는 줄은 그 작업이 붙잡아 둠).</summary>
    private static readonly List<WeakReference<ChatSaveQueue>> Live = new();

    private readonly ChatHistoryStore _store;
    private volatile Task _saves = Task.CompletedTask;

    public ChatSaveQueue(ChatHistoryStore store)
    {
        _store = store;
        lock (Live)
        {
            Live.RemoveAll(r => !r.TryGetTarget(out _));
            Live.Add(new WeakReference<ChatSaveQueue>(this));
        }
    }

    /// <summary>
    /// 살아 있는 모든 줄의 밀린 저장을 기다린다(앱이 끝날 때 — 끄기를 오래 붙잡지 않게 <paramref name="timeout"/>까지만). 다 썼으면 true.
    /// 어느 스레드에서 불러도 된다(저장은 작업 스레드에서 돌고 UI 스레드를 기다리지 않음).
    /// </summary>
    public static bool FlushAll(TimeSpan timeout)
    {
        var pending = new List<Task>();
        lock (Live)
            foreach (var r in Live)
                if (r.TryGetTarget(out var queue) && !queue._saves.IsCompleted) pending.Add(queue._saves);
        if (pending.Count == 0) return true;
        try
        {
            return Task.WaitAll([.. pending], timeout);
        }
        catch (AggregateException)
        {
            // 뜻밖의 저장 오류로 멈춘 줄: 그 줄은 끝났다(오류는 쓰는 쪽이 이미 알림).
            return pending.All(t => t.IsCompleted);
        }
    }

    /// <summary>
    /// 대화 보관소: 밀린 저장이 끝나기를 기다린 뒤 돌려준다(읽을 때 방금 저장이 빠지거나, 고친 것을 밀린 저장이 다시 덮지 않게 — 보통 이미 끝나 있음).
    /// 뜻밖의 저장 오류는 관찰하지 않은 작업 오류로 남긴다.
    /// </summary>
    public ChatHistoryStore Store
    {
        get
        {
            Flush();
            return _store;
        }
    }

    /// <summary>밀린 저장이 모두 끝나기를 기다린다.</summary>
    public void Flush() => Task.WaitAny(_saves);

    /// <summary>
    /// <paramref name="chat"/>을 지금 모습대로 떠서(<see cref="Snapshot"/>) 앞 저장 뒤에 쓴다 — 쓰는 동안 대화가 이어져도 지금 모습을 쓴다.
    /// 쓰지 못하면(입출력·권한·잘못된 이름) <paramref name="failed"/>를 작업 스레드에서 부른다.
    /// </summary>
    public void Save(SavedChat chat, Action<Exception> failed)
    {
        var snapshot = Snapshot(chat);
        _saves = _saves.ContinueWith(_ => Write(snapshot, failed), TaskScheduler.Default);
    }

    /// <summary>앞 저장에 이은 한 번 쓰기(인스턴스 메서드라 밀린 작업이 이 줄을 붙잡아 <see cref="FlushAll"/>이 찾는다).</summary>
    private void Write(SavedChat snapshot, Action<Exception> failed)
    {
        try
        {
            _store.Save(snapshot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            failed(ex);
        }
    }

    /// <summary>저장할 모습: 값은 그대로, 줄 목록만 복사(끝난 차례의 줄은 더 바뀌지 않음).</summary>
    public static SavedChat Snapshot(SavedChat chat) => new()
    {
        Id = chat.Id, Provider = chat.Provider, Title = chat.Title, Model = chat.Model, CreatedUtc = chat.CreatedUtc, UpdatedUtc = chat.UpdatedUtc,
        SessionId = chat.SessionId, SessionDirectory = chat.SessionDirectory, NeedsRecap = chat.NeedsRecap, Favorite = chat.Favorite, Items = [.. chat.Items],
    };
}
