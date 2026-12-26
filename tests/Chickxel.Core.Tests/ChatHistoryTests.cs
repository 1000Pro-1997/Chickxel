using Chickxel.Core.IO;

namespace Chickxel.Core.Tests;

public class ChatHistoryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "chickxel-chat-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private static readonly DateTime T0 = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static ChatSummary S(string id, int minutes, bool favorite = false) => new(id, id, "claude", null, T0.AddMinutes(minutes), favorite);

    private static SavedChat Chat(string id, int minutes, bool favorite = false, string provider = "claude") => new()
    {
        Id = id,
        Provider = provider,
        Title = "t-" + id,
        CreatedUtc = T0,
        UpdatedUtc = T0.AddMinutes(minutes),
        Favorite = favorite,
        Items = [new ChatItem { Kind = ChatItemKind.User, Text = "hi " + id }],
    };

    [Fact]
    public void Order_puts_favorites_first_then_newest()
    {
        var order = ChatHistoryStore.Order([S("a", 1), S("b", 5), S("c", 2, favorite: true), S("d", 9), S("e", 0, favorite: true)]);
        Assert.Equal(["c", "e", "d", "b", "a"], order.Select(c => c.Id));
    }

    [Fact]
    public void Evict_removes_oldest_non_favorites_down_to_the_limit()
    {
        var chats = new List<ChatSummary> { S("old-fav", 0, favorite: true), S("a", 1), S("b", 2), S("c", 3), S("new", 4) };
        Assert.Equal(["a", "b"], ChatHistoryStore.SelectEvict(chats, 3, "new").Select(c => c.Id));
        Assert.Empty(ChatHistoryStore.SelectEvict(chats, 5, "new"));
    }

    [Fact]
    public void Evict_never_removes_favorites_or_the_kept_chat()
    {
        var chats = new List<ChatSummary> { S("f1", 0, true), S("f2", 1, true), S("new", 2) };
        Assert.Empty(ChatHistoryStore.SelectEvict(chats, 2, "new"));
    }

    [Fact]
    public void Title_collapses_whitespace_and_trims_to_length()
    {
        Assert.Equal("Draw a slime", ChatHistoryStore.MakeTitle("  Draw\n a   slime \r\n"));
        var title = ChatHistoryStore.MakeTitle(new string('x', 60));
        Assert.Equal(ChatHistoryStore.TitleLength + 1, title.Length);
        Assert.EndsWith("…", title);
    }

    [Fact]
    public void Save_and_load_round_trip()
    {
        var store = new ChatHistoryStore(_root);
        var chat = Chat("abc", 3);
        chat.Model = "opus";
        chat.Sessions = new() { ["claude"] = new("session-1", @"C:\work", 1), ["codex"] = new("thread-2", null, 0) };
        chat.Items.Add(new ChatItem { Kind = ChatItemKind.Tool, Text = "draw_pixels", Error = true });
        chat.Items.Add(new ChatItem { Kind = ChatItemKind.AiDrawPrompt, Text = "full generation prompt\nwith original pose", PromptSummary = "character pose" });
        chat.Items.Add(new ChatItem { Kind = ChatItemKind.Snapshot, Images = ["iVBORw0KGgo="] });
        store.Save(chat);

        var back = store.Load("abc");
        Assert.NotNull(back);
        Assert.Equal("t-abc", back.Title);
        Assert.Equal("opus", back.Model);
        Assert.Equal("claude", back.Provider);
        Assert.Equal(new ChatProviderSession("session-1", @"C:\work", 1), back.Sessions!["claude"]);
        Assert.Equal(new ChatProviderSession("thread-2", null, 0), back.Sessions["codex"]);
        Assert.Equal(chat.UpdatedUtc, back.UpdatedUtc);
        Assert.Equal([ChatItemKind.User, ChatItemKind.Tool, ChatItemKind.AiDrawPrompt, ChatItemKind.Snapshot], back.Items.Select(i => i.Kind));
        Assert.True(back.Items[1].Error);
        Assert.Equal("full generation prompt\nwith original pose", back.Items[2].Text);
        Assert.Equal("character pose", back.Items[2].PromptSummary);
        Assert.Equal(["iVBORw0KGgo="], back.Items[3].Images!);
        Assert.Equal(["abc"], store.List().Select(c => c.Id));
    }

    [Fact]
    public void Saving_past_the_limit_deletes_oldest_non_favorite_and_keeps_favorites()
    {
        var store = new ChatHistoryStore(_root);
        store.Save(Chat("fav", 0, favorite: true));
        for (int i = 1; i < ChatHistoryStore.MaxChats; i++) store.Save(Chat($"c{i:00}", i));
        Assert.Equal(ChatHistoryStore.MaxChats, store.List().Count);

        var evicted = store.Save(Chat("newest", 100));
        Assert.Equal(["c01"], evicted);
        var list = store.List();
        Assert.Equal(ChatHistoryStore.MaxChats, list.Count);
        Assert.Equal("fav", list[0].Id);
        Assert.Equal("newest", list[1].Id);
        Assert.Null(store.Load("c01"));
        Assert.NotNull(store.Load("fav"));
    }

    [Fact]
    public void Favorites_beyond_the_limit_are_kept()
    {
        var store = new ChatHistoryStore(_root);
        for (int i = 0; i < ChatHistoryStore.MaxChats; i++) store.Save(Chat($"f{i:00}", i, favorite: true));
        Assert.Empty(store.Save(Chat("plain", 50)));
        Assert.Equal(ChatHistoryStore.MaxChats + 1, store.List().Count);
    }

    [Fact]
    public void Favorite_toggle_moves_chat_to_top_and_persists()
    {
        var store = new ChatHistoryStore(_root);
        store.Save(Chat("a", 1));
        store.Save(Chat("b", 2));
        Assert.Equal(["b", "a"], store.List().Select(c => c.Id));
        Assert.True(store.SetFavorite("a", true));
        Assert.Equal(["a", "b"], store.List().Select(c => c.Id));
        Assert.True(store.Load("a")!.Favorite);
        Assert.True(store.List()[0].Favorite);
        Assert.False(store.SetFavorite("missing", true));
    }

    [Fact]
    public void Delete_removes_chat_and_index_is_rebuilt_when_broken()
    {
        var store = new ChatHistoryStore(_root);
        store.Save(Chat("a", 1));
        store.Save(Chat("b", 2, favorite: true));
        Assert.True(store.Delete("a"));
        Assert.Equal(["b"], store.List().Select(c => c.Id));

        File.WriteAllText(Path.Combine(_root, ChatHistoryStore.IndexName), "{ broken");
        var rebuilt = store.List();
        Assert.Equal(["b"], rebuilt.Select(c => c.Id));
        Assert.True(rebuilt[0].Favorite);
    }

    [Fact]
    public void Chats_of_all_providers_share_one_list_and_invalid_ids_are_rejected()
    {
        var store = new ChatHistoryStore(_root);
        store.Save(Chat("a", 1, provider: "claude"));
        store.Save(Chat("b", 2, provider: "codex"));
        var list = store.List();
        Assert.Equal(["b", "a"], list.Select(c => c.Id));
        Assert.Equal(["codex", "claude"], list.Select(c => c.Provider));
        Assert.Equal("codex", store.Load("b")?.Provider);
        Assert.Null(store.Load("../b"));
        Assert.Null(store.Load("Not Valid"));
        Assert.False(ChatHistoryStore.IsValidName("../x"));
        Assert.Throws<ArgumentException>(() => store.Save(Chat("Not Valid", 1)));
        Assert.Throws<ArgumentException>(() => store.Save(Chat("../x", 1)));
    }

    private void WriteLegacy(string provider, string id, string json)
    {
        var dir = Path.Combine(_root, provider);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, id + ".json"), json);
        File.WriteAllText(Path.Combine(dir, ChatHistoryStore.IndexName),
            $$"""[{ "Id": "{{id}}", "Title": "t-{{id}}", "UpdatedUtc": "2026-01-01T00:00:00Z", "Favorite": false }]""");
    }

    [Fact]
    public void Legacy_provider_folders_are_merged_into_one_list()
    {
        WriteLegacy("claude", "a", """
            {
              "Id": "a", "Provider": "claude", "Title": "t-a", "Model": "opus",
              "CreatedUtc": "2026-01-01T00:00:00Z", "UpdatedUtc": "2026-01-01T00:01:00Z",
              "SessionId": "session-a", "SessionDirectory": "C:\\work",
              "Items": [ { "Kind": "User", "Text": "hi" }, { "Kind": "Assistant", "Text": "hello" } ]
            }
            """);
        // 예전 판에서 AI 이름을 비워 둔 대화: 폴더 이름으로 채우고, 세션을 버린 대화(NeedsRecap)라 세션을 옮기지 않는다
        WriteLegacy("codex", "b", """
            {
              "Id": "b", "Title": "t-b",
              "CreatedUtc": "2026-01-01T00:00:00Z", "UpdatedUtc": "2026-01-01T00:02:00Z",
              "SessionId": "thread-b", "NeedsRecap": true,
              "Items": [ { "Kind": "User", "Text": "yo" } ]
            }
            """);

        var store = new ChatHistoryStore(_root);
        var list = store.List();
        Assert.Equal(["b", "a"], list.Select(c => c.Id));
        Assert.Equal(["codex", "claude"], list.Select(c => c.Provider));

        var a = store.Load("a");
        Assert.NotNull(a);
        Assert.Equal("claude", a.Provider);
        Assert.Equal("opus", a.Model);
        Assert.Equal(new ChatProviderSession("session-a", @"C:\work", 2), Assert.Single(a.Sessions!).Value);
        Assert.Equal("claude", a.Sessions!.Keys.Single());

        var b = store.Load("b");
        Assert.NotNull(b);
        Assert.Equal("codex", b.Provider);
        Assert.Null(b.Sessions);
        Assert.Equal(["yo"], b.Items.Select(i => i.Text));

        Assert.False(Directory.Exists(Path.Combine(_root, "claude")));
        Assert.False(Directory.Exists(Path.Combine(_root, "codex")));
        Assert.True(File.Exists(Path.Combine(_root, "a.json")));
        Assert.True(File.Exists(Path.Combine(_root, ChatHistoryStore.IndexName)));
    }

    [Fact]
    public void Legacy_merge_keeps_an_existing_root_chat_with_the_same_id()
    {
        new ChatHistoryStore(_root).Save(Chat("a", 5, provider: "codex"));
        var rootFile = Path.Combine(_root, "a.json");
        var before = File.ReadAllBytes(rootFile);
        WriteLegacy("claude", "a", """
            {
              "Id": "a", "Provider": "claude", "Title": "legacy", "UpdatedUtc": "2026-01-01T00:09:00Z",
              "SessionId": "old", "Items": [ { "Kind": "User", "Text": "old" } ]
            }
            """);

        var store = new ChatHistoryStore(_root);
        var list = store.List();
        Assert.Equal(["a"], list.Select(c => c.Id));
        Assert.Equal(before, File.ReadAllBytes(rootFile));
        var chat = store.Load("a");
        Assert.Equal("t-a", chat?.Title);
        Assert.Equal("codex", chat?.Provider);
        // 합치지 못한 예전 파일은 그대로 남는다(목록 파일만 지움)
        Assert.True(File.Exists(Path.Combine(_root, "claude", "a.json")));
        Assert.False(File.Exists(Path.Combine(_root, "claude", ChatHistoryStore.IndexName)));
    }
}
