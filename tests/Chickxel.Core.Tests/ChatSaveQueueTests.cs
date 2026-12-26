using Chickxel.Core.IO;

namespace Chickxel.Core.Tests;

public class ChatSaveQueueTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "chickxel-chat-queue-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private static SavedChat Chat(string id, string title, string provider = "claude") => new()
    {
        Id = id,
        Provider = provider,
        Title = title,
        Items = [new ChatItem { Kind = ChatItemKind.User, Text = "hi" }],
    };

    private static void NoFailure(Exception ex) => Assert.Fail("unexpected save failure: " + ex.Message);

    [Fact]
    public void Store_waits_for_queued_saves_and_last_save_wins()
    {
        var queue = new ChatSaveQueue(new ChatHistoryStore(_root));
        var chat = Chat("a1", "first");
        queue.Save(chat, NoFailure);
        chat.Title = "second";
        queue.Save(chat, NoFailure);
        chat.Title = "third";
        queue.Save(chat, NoFailure);

        var loaded = queue.Store.Load("a1");
        Assert.Equal("third", loaded?.Title);
        Assert.Single(queue.Store.List());
    }

    [Fact]
    public void Save_writes_the_chat_as_it_was_when_queued()
    {
        var queue = new ChatSaveQueue(new ChatHistoryStore(_root));
        var chat = Chat("b1", "title");
        queue.Save(chat, NoFailure);
        chat.Items.Add(new ChatItem { Kind = ChatItemKind.Assistant, Text = "later" });
        chat.Title = "changed";
        queue.Flush();

        var loaded = queue.Store.Load("b1");
        Assert.Equal("title", loaded?.Title);
        Assert.Equal(["hi"], loaded!.Items.Select(i => i.Text));
    }

    [Fact]
    public void Failed_save_reports_the_error_and_later_saves_still_run()
    {
        var queue = new ChatSaveQueue(new ChatHistoryStore(_root));
        Exception? error = null;
        queue.Save(Chat("Not Valid", "bad"), ex => error = ex);
        queue.Save(Chat("c2", "good"), NoFailure);
        queue.Flush();

        Assert.IsType<ArgumentException>(error);
        Assert.Equal("good", queue.Store.Load("c2")?.Title);
    }

    [Fact]
    public void FlushAll_waits_for_pending_saves_of_live_queues_up_to_the_timeout()
    {
        var queue = new ChatSaveQueue(new ChatHistoryStore(_root));
        using var gate = new ManualResetEventSlim();
        // 실패 알림에서 붙잡아 저장 줄이 끝나지 않게 한다(느린 쓰기 대신)
        queue.Save(Chat("Not Valid", "stuck"), _ => gate.Wait(TimeSpan.FromSeconds(30)));
        queue.Save(Chat("e1", "after"), NoFailure);

        Assert.False(ChatSaveQueue.FlushAll(TimeSpan.FromMilliseconds(50)));
        gate.Set();
        Assert.True(ChatSaveQueue.FlushAll(TimeSpan.FromSeconds(10)));
        // 보관소를 따로 열어 읽는다(queue.Store는 스스로 기다리므로)
        Assert.Equal("after", new ChatHistoryStore(_root).Load("e1")?.Title);
        Assert.True(ChatSaveQueue.FlushAll(TimeSpan.Zero));
    }

    [Fact]
    public void Snapshot_copies_values_item_list_and_sessions()
    {
        var chat = new SavedChat
        {
            Id = "d1", Provider = "codex", Title = "t", Model = "m", CreatedUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            UpdatedUtc = new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc), Favorite = true,
            Sessions = new() { ["claude"] = new("s", "dir", 1), ["codex"] = new("t", null, 0) },
            Items = [new ChatItem { Kind = ChatItemKind.User, Text = "x" }],
        };
        var copy = ChatSaveQueue.Snapshot(chat);
        var claude = chat.Sessions["claude"];
        chat.Items.Add(new ChatItem());
        chat.Sessions["gemini"] = new("g", null, 2);

        Assert.Equal((chat.Id, chat.Provider, chat.Title, chat.Model, chat.CreatedUtc, chat.UpdatedUtc, chat.Favorite),
            (copy.Id, copy.Provider, copy.Title, copy.Model, copy.CreatedUtc, copy.UpdatedUtc, copy.Favorite));
        Assert.Single(copy.Items);
        Assert.Same(chat.Items[0], copy.Items[0]);
        Assert.NotSame(chat.Sessions, copy.Sessions);
        Assert.Equal(["claude", "codex"], copy.Sessions!.Keys.Order());
        Assert.Same(claude, copy.Sessions["claude"]);
    }
}
