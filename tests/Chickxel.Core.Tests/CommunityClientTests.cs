using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Web;
using Chickxel.Core.Community;

namespace Chickxel.Core.Tests;

/// <summary>
/// 커뮤니티 서비스 client: PKCE(RFC 7636 시험 값), 127.0.0.1 되돌아오기(state 다름 거절·시간 초과·취소·거절 오류),
/// 가짜 HTTP handler로 요청 모양(경로·메서드·Bearer·JSON·multipart)과 오류 응답 읽기, 토큰 저장.
/// </summary>
public class CommunityClientTests
{
    private static readonly Uri Site = new("https://chickxel.com/");

    private sealed record Sent(HttpMethod Method, string Url, string? Authorization, string? ContentType, byte[] Body);

    /// <summary>"메서드 경로" → 응답 함수. 보낸 요청은 본문까지 남긴다. 없는 경로는 404 JSON.</summary>
    private sealed class FakeHandler : HttpMessageHandler
    {
        public readonly Dictionary<string, Func<Sent, HttpResponseMessage>> Routes = new(StringComparer.Ordinal);
        public readonly List<Sent> Requests = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            byte[] body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            var sent = new Sent(request.Method, request.RequestUri!.AbsoluteUri, request.Headers.Authorization?.ToString(),
                request.Content?.Headers.ContentType?.ToString(), body);
            Requests.Add(sent);
            return Routes.TryGetValue($"{request.Method} {request.RequestUri.AbsolutePath}", out var route)
                ? route(sent)
                : Json(HttpStatusCode.NotFound, """{ "error": "not_found", "message": "Not found" }""");
        }
    }

    private sealed class MemoryAccounts : ICommunityAccountStore
    {
        public CommunityAccounts Saved = CommunityAccounts.Empty;
        /// <summary>저장한 지금 계정의 토큰.</summary>
        public string? Token => Saved.Current?.Token;
        public CommunityAccounts Load() => Saved;
        public void Save(CommunityAccounts accounts) => Saved = accounts;

        /// <summary>토큰 하나를 지금 계정으로 저장한 곳.</summary>
        public static MemoryAccounts With(string token) => new() { Saved = new([new CommunityAccount(token, null)], 0) };
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json)
        => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private const string UserJson = """{ "id": "abcdefghijklmnop", "handle": "pixel-cat", "name": "Pixel Cat", "avatarUrl": "https://cdn.example/a.png", "createdAt": "2026-11-01T00:00:00Z", "isAdmin": false }""";

    private static (CommunityClient Client, FakeHandler Handler, MemoryAccounts Tokens) Make(string? token = "secret-token")
    {
        var handler = new FakeHandler();
        var tokens = token is null ? new MemoryAccounts() : MemoryAccounts.With(token);
        return (new CommunityClient(new HttpClient(handler), Site, "Chickxel-test/1.0", tokens), handler, tokens);
    }

    /// <summary>multipart 본문을 이름 → (파일 이름, 형식, 바이트)로 나눈다.</summary>
    private static Dictionary<string, (string? FileName, string? Type, byte[] Data)> Parts(Sent sent)
    {
        var parts = new Dictionary<string, (string?, string?, byte[])>(StringComparer.Ordinal);
        foreach (var (name, file, type, data) in PartList(sent)) parts[name] = (file, type, data);
        return parts;
    }

    /// <summary>multipart 칸들을 보낸 순서대로(같은 이름이 여러 번 와도 모두).</summary>
    private static List<(string Name, string? FileName, string? Type, byte[] Data)> PartList(Sent sent)
    {
        string boundary = sent.ContentType!.Split("boundary=")[1].Trim('"');
        string text = Encoding.Latin1.GetString(sent.Body);
        var parts = new List<(string, string?, string?, byte[])>();
        foreach (string raw in text.Split("--" + boundary).Skip(1))
        {
            if (raw.StartsWith("--", StringComparison.Ordinal)) break;
            int split = raw.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            string head = raw[..split];
            string data = raw[(split + 4)..^2];
            string Header(string key) => head.Split("\r\n").FirstOrDefault(line => line.StartsWith(key, StringComparison.OrdinalIgnoreCase)) ?? "";
            string disposition = Header("Content-Disposition:");
            string name = disposition.Split("name=\"")[1].Split('"')[0];
            string? file = disposition.Contains("filename=\"", StringComparison.Ordinal) ? disposition.Split("filename=\"")[1].Split('"')[0] : null;
            Assert.DoesNotContain("filename*", disposition);
            string type = Header("Content-Type:");
            parts.Add((name, file, type.Length > 0 ? type["Content-Type:".Length..].Trim() : null, Encoding.Latin1.GetBytes(data)));
        }
        return parts;
    }

    // ───────────── PKCE ─────────────

    [Fact]
    public void Pkce_MatchesTheRfc7636AppendixBVector()
    {
        byte[] octets = [116, 24, 223, 180, 151, 153, 224, 37, 79, 250, 96, 125, 216, 173, 187, 186, 22, 212, 37, 77, 105, 214, 191, 240, 91, 88, 5, 88, 83, 132, 141, 121];
        const string verifier = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
        Assert.Equal(verifier, Pkce.Base64Url(octets));
        Assert.Equal("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM", Pkce.Challenge(verifier));
    }

    [Fact]
    public void Pkce_NewValuesAreUrlSafeAndUnique()
    {
        string a = Pkce.CreateVerifier(), b = Pkce.CreateVerifier();
        Assert.Matches("^[A-Za-z0-9_-]{43}$", a);
        Assert.NotEqual(a, b);
        Assert.Matches("^[A-Za-z0-9_-]{43}$", Pkce.Challenge(a));
        Assert.Matches("^[A-Za-z0-9_-]{1,128}$", Pkce.CreateState());
    }

    // ───────────── 되돌아오기 ─────────────

    private static readonly HttpClient Browser = new();

    [Fact]
    public async Task Loopback_RejectsOtherStatesAndPaths_ThenReturnsTheMatchingCode()
    {
        using var receiver = LoopbackReceiver.Start();
        Assert.InRange(receiver.Port, 1024, 65535);
        var wait = receiver.WaitForCodeAsync("good-state", TimeSpan.FromSeconds(20));
        string root = $"http://127.0.0.1:{receiver.Port}";

        using (var wrong = await Browser.GetAsync($"{root}/callback?code=stolen&state=other"))
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        using (var other = await Browser.GetAsync($"{root}/favicon.ico"))
            Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        Assert.False(wait.IsCompleted);

        using var ok = await Browser.GetAsync($"{root}/callback?code=the-code&state=good-state");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        string page = await ok.Content.ReadAsStringAsync();
        // 화면 언어(테스트는 한국어) 한 줄만
        Assert.Contains(System.Net.WebUtility.HtmlEncode(Chickxel.Core.Localization.CoreStrings.Login_BrowserDone), page);
        Assert.DoesNotContain("You can close this window", page);
        Assert.Equal("the-code", await wait);

        // 끝나면 더 받지 않는다(연결이 거절되거나 성공이 아닌 답).
        try
        {
            using var again = await Browser.GetAsync($"{root}/callback?code=again&state=good-state");
            Assert.NotEqual(HttpStatusCode.OK, again.StatusCode);
        }
        catch (HttpRequestException)
        {
        }
    }

    [Fact]
    public async Task Loopback_TimesOut_IsCancellable_AndReportsDeniedSignIn()
    {
        using (var receiver = LoopbackReceiver.Start())
        {
            var ex = await Assert.ThrowsAsync<CommunityException>(() => receiver.WaitForCodeAsync("s", TimeSpan.FromMilliseconds(200)));
            Assert.Equal(CommunityErrorCode.LoginTimeout, ex.Code);
        }
        using (var receiver = LoopbackReceiver.Start())
        {
            using var cancel = new CancellationTokenSource();
            var wait = receiver.WaitForCodeAsync("s", TimeSpan.FromMinutes(1), cancel.Token);
            cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        }
        using (var receiver = LoopbackReceiver.Start())
        {
            var wait = receiver.WaitForCodeAsync("s", TimeSpan.FromSeconds(20));
            using var denied = await Browser.GetAsync($"http://127.0.0.1:{receiver.Port}/callback?error=access_denied&state=s");
            Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
            var ex = await Assert.ThrowsAsync<CommunityException>(() => wait);
            Assert.Equal((CommunityErrorCode.LoginFailed, "access_denied"), (ex.Code, ex.ServerMessage));
        }
    }

    [Fact]
    public async Task SignIn_OpensTheLoginPage_ReceivesTheCode_AndExchangesItWithTheVerifier()
    {
        var (client, handler, tokens) = Make(token: null);
        string? challenge = null;
        handler.Routes["POST /api/auth/app/token"] = sent =>
        {
            var body = JsonNode.Parse(sent.Body)!;
            Assert.Equal("one-time-code", body["code"]!.GetValue<string>());
            // 서버처럼 verifier의 S256이 로그인 쪽에 보낸 challenge와 같은지 본다.
            Assert.Equal(challenge, Pkce.Challenge(body["verifier"]!.GetValue<string>()));
            Assert.Null(sent.Authorization);
            return Json(HttpStatusCode.OK, $$"""{ "token": "new-session", "user": {{UserJson.Replace("false", "true")}} }""");
        };
        Uri? opened = null;
        var user = await client.SignInAsync("github", url =>
        {
            opened = url;
            var query = HttpUtility.ParseQueryString(url.Query);
            challenge = query["challenge"];
            // 브라우저 대신: 서버가 로그인 뒤 보내는 되돌아오기.
            _ = Task.Run(() => Browser.GetAsync($"http://127.0.0.1:{query["port"]}/callback?code=one-time-code&state={query["state"]}"));
        });
        Assert.NotNull(opened);
        Assert.Equal("https://chickxel.com/login", opened!.GetLeftPart(UriPartial.Path));
        var q = HttpUtility.ParseQueryString(opened.Query);
        Assert.Equal(("1", "github"), (q["app"], q["provider"]));
        Assert.Matches("^[A-Za-z0-9_-]{43}$", q["challenge"]!);
        Assert.InRange(int.Parse(q["port"]!, System.Globalization.CultureInfo.InvariantCulture), 1024, 65535);
        Assert.Equal(("pixel-cat", true), (user.Handle, user.IsAdmin));
        Assert.Equal("new-session", tokens.Token);
        Assert.Same(user, client.User);
    }

    // ───────────── 요청 모양 ─────────────

    [Fact]
    public async Task Me_SendsTheBearerToken_AndUnauthorizedForgetsIt()
    {
        var (client, handler, tokens) = Make();
        handler.Routes["GET /api/me"] = _ => Json(HttpStatusCode.OK, UserJson.Replace("\"isAdmin\": false", "\"isAdmin\": false, \"handleLocked\": true"));
        var me = await client.GetMeAsync();
        Assert.Equal(new CommunityUser("abcdefghijklmnop", "pixel-cat", "Pixel Cat", "https://cdn.example/a.png", "2026-11-01T00:00:00Z", false, HandleLocked: true), me);
        var sent = Assert.Single(handler.Requests);
        Assert.Equal((HttpMethod.Get, "https://chickxel.com/api/me", "Bearer secret-token"), (sent.Method, sent.Url, sent.Authorization));

        handler.Routes["GET /api/me"] = _ => Json(HttpStatusCode.Unauthorized, """{ "error": "unauthorized", "message": "Sign in" }""");
        Assert.Null(await client.GetMeAsync());
        Assert.Null(tokens.Token);
        Assert.False(client.IsSignedIn);
        Assert.Null(client.User);

        // 로그인하지 않았으면 보내지 않는다.
        Assert.Null(await client.GetMeAsync());
        var upload = await Assert.ThrowsAsync<CommunityException>(() => client.UploadArtAsync(new ArtUpload([new ArtUploadImage([1], CommunityArtType.Png)], "t", "", [])));
        Assert.Equal(CommunityErrorCode.Unauthorized, upload.Code);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task UpdateMe_PatchesOnlyTheGivenFields()
    {
        var (client, handler, _) = Make();
        handler.Routes["PATCH /api/me"] = _ => Json(HttpStatusCode.OK, UserJson.Replace("pixel-cat", "new-cat"));
        var user = await client.UpdateMeAsync(null, " new-cat ");
        Assert.Equal("new-cat", user.Handle);
        var sent = Assert.Single(handler.Requests);
        Assert.StartsWith("application/json", sent.ContentType);
        Assert.Equal("""{"handle":"new-cat"}""", Encoding.UTF8.GetString(sent.Body));
        Assert.Equal("Bearer secret-token", sent.Authorization);
    }

    [Fact]
    public async Task Uptime_PostsWithTheToken_UpdatesTheSavedLevel_AndOldServersAreNotFound()
    {
        var (client, handler, tokens) = Make();
        handler.Routes["GET /api/me"] = _ => Json(HttpStatusCode.OK, UserJson.Replace("\"isAdmin\": false", "\"isAdmin\": false, \"level\": 3, \"xp\": 35, \"levelStartXp\": 22, \"nextLevelXp\": 36"));
        await client.GetMeAsync();
        int changes = 0;
        client.AccountsChanged += () => changes++;
        handler.Routes["POST /api/me/uptime"] = _ => Json(HttpStatusCode.OK,
            """{ "granted": true, "nextInMs": 3600000, "xp": 36, "level": 4, "levelStartXp": 36, "nextLevelXp": 52 }""");
        var uptime = await client.ReportUptimeAsync();
        Assert.Equal(new CommunityUptime(true, 3_600_000, 4, 36, 36, 52), uptime);
        var sent = handler.Requests[^1];
        Assert.Equal((HttpMethod.Post, "https://chickxel.com/api/me/uptime", "Bearer secret-token"), (sent.Method, sent.Url, sent.Authorization));
        Assert.Empty(sent.Body);
        Assert.Equal((4, 36, 36, (int?)52), (client.User!.Level, client.User.Xp, client.User.LevelStartXp, client.User.NextLevelXp));
        Assert.Equal("Pixel Cat", client.User.Name);
        Assert.Equal(client.User, tokens.Saved.Current!.User);
        Assert.True(changes > 0);

        handler.Routes.Remove("POST /api/me/uptime");
        var old = await Assert.ThrowsAsync<CommunityException>(() => client.ReportUptimeAsync());
        Assert.Equal(CommunityErrorCode.NotFound, old.Code);
        Assert.Equal(4, client.User!.Level);
    }

    [Fact]
    public async Task CheckIn_PostsWithTheToken_UpdatesTheSavedLevel_AndRepeatsAreNotGranted()
    {
        var (client, handler, tokens) = Make();
        handler.Routes["GET /api/me"] = _ => Json(HttpStatusCode.OK, UserJson.Replace("\"isAdmin\": false", "\"isAdmin\": false, \"level\": 2, \"xp\": 15, \"levelStartXp\": 10, \"nextLevelXp\": 22"));
        await client.GetMeAsync();
        handler.Routes["POST /api/me/checkin"] = _ => Json(HttpStatusCode.OK,
            """{ "granted": true, "nextInMs": 50000000, "xp": 25, "level": 3, "levelStartXp": 22, "nextLevelXp": 36 }""");
        Assert.Equal(new CommunityCheckIn(true, 3, 25), await client.CheckInAsync());
        var sent = handler.Requests[^1];
        Assert.Equal((HttpMethod.Post, "https://chickxel.com/api/me/checkin", "Bearer secret-token"), (sent.Method, sent.Url, sent.Authorization));
        Assert.Equal((3, 25, 22, (int?)36), (client.User!.Level, client.User.Xp, client.User.LevelStartXp, client.User.NextLevelXp));
        Assert.Equal(client.User, tokens.Saved.Current!.User);

        handler.Routes["POST /api/me/checkin"] = _ => Json(HttpStatusCode.OK,
            """{ "granted": false, "nextInMs": 49000000, "xp": 25, "level": 3, "levelStartXp": 22, "nextLevelXp": 36 }""");
        Assert.False((await client.CheckInAsync()).Granted);
    }

    [Fact]
    public void Uptime_Json_ReadsTheGrantAndLevel_AndToleratesMissingFields()
    {
        var refused = CommunityUptime.Read(JsonNode.Parse("""{ "granted": false, "nextInMs": 120000.0, "xp": 9, "level": 1, "levelStartXp": 0, "nextLevelXp": 10 }"""));
        Assert.Equal(new CommunityUptime(false, 120_000, 1, 9, 0, 10), refused);
        var bare = CommunityUptime.Read(JsonNode.Parse("""{ "granted": true }"""));
        Assert.Equal(new CommunityUptime(true, 0, 0, 0, 0, null), bare);
        var odd = CommunityUptime.Read(JsonNode.Parse("""{ "granted": "yes", "nextInMs": -5, "level": 0, "xp": 40 }"""));
        Assert.Equal(new CommunityUptime(false, 0, 0, 0, 0, null), odd);
        Assert.Throws<CommunityException>(() => CommunityUptime.Read(JsonNode.Parse("[]")));
    }

    [Fact]
    public async Task UploadArt_SendsMultipartFileTitleDescriptionAndTags_WithProgress()
    {
        var (client, handler, _) = Make();
        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.Created,
            $$"""
            { "id": "art2345art2345ab", "title": "Idle", "description": "", "tags": ["idle"], "user": {{UserJson}},
              "image": { "url": "/files/art/art2345art2345ab.gif", "width": 32, "height": 16, "frames": 4, "bytes": 300, "type": "gif" },
              "likes": 0, "myVote": 0, "createdAt": "2026-11-01T00:00:00Z" }
            """);
        byte[] gif = Enumerable.Range(0, 200_000).Select(i => (byte)i).ToArray();
        var reports = new List<double>();
        var art = await client.UploadArtAsync(new ArtUpload([new ArtUploadImage(gif, CommunityArtType.Gif)], " Idle ", "첫 줄\n둘째 줄", ["idle", "cat"]), new SyncProgress(reports.Add));

        Assert.Equal(("art2345art2345ab", "Idle", "/files/art/art2345art2345ab.gif", 32, 16, 4, "gif"), (art.Id, art.Title, art.ImageUrl, art.Width, art.Height, art.Frames, art.Type));
        // 예전 서버: images 칸이 없으면 대표 그림 하나
        Assert.Equal(new CommunityArtImage("/files/art/art2345art2345ab.gif", "gif", 32, 16, 4, 300, 0), Assert.Single(art.Images));
        Assert.Null(art.Project); // 예전 서버: project 칸 없음
        Assert.Equal("https://chickxel.com/gallery/art2345art2345ab", client.ArtPageUrl(art.Id).AbsoluteUri);
        var sent = Assert.Single(handler.Requests);
        Assert.Equal((HttpMethod.Post, "Bearer secret-token"), (sent.Method, sent.Authorization));
        Assert.Matches("^multipart/form-data; boundary=[A-Za-z0-9]+$", sent.ContentType);
        var parts = Parts(sent);
        Assert.Equal(("art.gif", "image/gif"), (parts["file"].FileName, parts["file"].Type));
        Assert.Equal(gif, parts["file"].Data);
        Assert.Equal("Idle", Encoding.UTF8.GetString(parts["title"].Data));
        Assert.Equal("첫 줄\n둘째 줄", Encoding.UTF8.GetString(parts["description"].Data));
        Assert.Equal("idle,cat", Encoding.UTF8.GetString(parts["tags"].Data));
        Assert.Equal("1", Encoding.UTF8.GetString(parts["allowDownload"].Data)); // 기본: 그림 받기 허용
        Assert.False(parts.ContainsKey("project"));
        Assert.True(reports.Count > 2, reports.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(1.0, reports[^1]);
    }

    [Fact]
    public async Task UploadArt_WithProject_SendsTheProjectPart_AndReadsTheProjectInfo()
    {
        var (client, handler, _) = Make();
        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.Created,
            $$"""
            { "id": "art2345art2345ab", "title": "Idle", "user": {{UserJson}},
              "image": { "url": "/files/art/art2345art2345ab.png", "width": 8, "height": 8, "frames": 1, "bytes": 90, "type": "png" },
              "project": { "url": "/files/projects/art2345art2345ab.chickxel", "bytes": 300000 } }
            """);
        byte[] png = [1, 2, 3];
        byte[] project = Enumerable.Range(0, 300_000).Select(i => (byte)(i * 7)).ToArray();
        var reports = new List<double>();
        var art = await client.UploadArtAsync(new ArtUpload([new ArtUploadImage(png, CommunityArtType.Png)], "Idle", "", [], project), new SyncProgress(reports.Add));

        Assert.Equal(new CommunityArtFile("/files/projects/art2345art2345ab.chickxel", 300_000), art.Project);
        Assert.Null(art.Animation);
        var parts = Parts(Assert.Single(handler.Requests));
        Assert.False(parts.ContainsKey("animation"));
        Assert.Equal(("art.png", "image/png"), (parts["file"].FileName, parts["file"].Type));
        Assert.Equal(png, parts["file"].Data);
        Assert.Equal(("project.chickxel", "application/zip"), (parts["project"].FileName, parts["project"].Type));
        Assert.Equal(project, parts["project"].Data);
        Assert.Equal("1", Encoding.UTF8.GetString(parts["allowDownload"].Data));
        Assert.True(reports.Count > 2, reports.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(1.0, reports[^1]);

        // project가 null이거나 주소가 없으면 없음
        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.Created,
            """{ "id": "art2345art2345ab", "title": "Idle", "image": { "url": "/a.png" }, "project": null }""");
        Assert.Null((await client.UploadArtAsync(new ArtUpload([new ArtUploadImage(png, CommunityArtType.Png)], "Idle", "", []))).Project);
        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.Created,
            """{ "id": "art2345art2345ab", "title": "Idle", "image": { "url": "/a.png" }, "project": { "bytes": 5 } }""");
        Assert.Null((await client.UploadArtAsync(new ArtUpload([new ArtUploadImage(png, CommunityArtType.Png)], "Idle", "", []))).Project);
    }

    [Fact]
    public async Task UploadArt_WithAnimation_SendsTheAnimationPart_AndReadsTheAnimationInfo()
    {
        var (client, handler, _) = Make();
        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.Created,
            $$"""
            { "id": "art2345art2345ab", "title": "Walk", "user": {{UserJson}},
              "image": { "url": "/files/art/art2345art2345ab.gif", "width": 16, "height": 16, "frames": 40, "bytes": 900, "type": "gif" },
              "project": null,
              "animation": { "url": "/files/animations/art2345art2345ab.chickxel-anim", "bytes": 1234 } }
            """);
        byte[] gif = [7, 8, 9];
        byte[] animation = Encoding.UTF8.GetBytes("""{"format":"chickxel-animation","version":1,"objects":[]}""");
        var art = await client.UploadArtAsync(new ArtUpload([new ArtUploadImage(gif, CommunityArtType.Gif)], "Walk", "", [], Animation: animation));

        Assert.Equal(new CommunityArtFile("/files/animations/art2345art2345ab.chickxel-anim", 1234), art.Animation);
        Assert.Null(art.Project);
        var parts = Parts(Assert.Single(handler.Requests));
        Assert.Equal(("art.gif", "image/gif"), (parts["file"].FileName, parts["file"].Type));
        Assert.Equal(("animation.chickxel-anim", "application/json"), (parts["animation"].FileName, parts["animation"].Type));
        Assert.Equal(animation, parts["animation"].Data);
        Assert.False(parts.ContainsKey("project"));

        // 예전 서버(animation 칸 없음)나 주소가 없으면 없음
        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.Created,
            """{ "id": "art2345art2345ab", "title": "Walk", "image": { "url": "/a.gif" }, "animation": { "bytes": 5 } }""");
        Assert.Null((await client.UploadArtAsync(new ArtUpload([new ArtUploadImage(gif, CommunityArtType.Gif)], "Walk", "", [], Animation: animation))).Animation);
    }

    [Fact]
    public async Task UploadArt_WithDownloadOff_SendsAllowDownloadZero()
    {
        var (client, handler, _) = Make();
        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.Created,
            """{ "id": "art2345art2345ab", "title": "Idle", "image": { "url": "/a.png" } }""");
        await client.UploadArtAsync(new ArtUpload([new ArtUploadImage([1, 2, 3], CommunityArtType.Png)], "Idle", "", [], AllowDownload: false));

        var parts = Parts(Assert.Single(handler.Requests));
        Assert.Equal("0", Encoding.UTF8.GetString(parts["allowDownload"].Data));
        Assert.False(parts.ContainsKey("project"));
    }

    [Fact]
    public async Task UploadArt_SeveralImages_SendsOneFilePartEachInOrder_AndReadsTheImagesList()
    {
        var (client, handler, _) = Make();
        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.Created,
            """
            { "id": "art2345art2345ab", "title": "Walk",
              "image": { "url": "/files/art/art2345art2345ab.png", "width": 8, "height": 8, "frames": 1, "bytes": 3, "type": "png" },
              "images": [
                { "url": "/files/art/art2345art2345ab.png", "type": "png", "width": 8, "height": 8, "frames": 1, "bytes": 3, "durationMs": 0 },
                { "url": "/files/art/art2345art2345ab-1.gif", "type": "gif", "width": 8, "height": 8, "frames": 4, "bytes": 5, "durationMs": 400 },
                { "url": "/files/art/art2345art2345ab-2.png", "type": "png", "width": 8, "height": 8, "frames": 1, "bytes": 2, "durationMs": 0 } ] }
            """);
        byte[] first = [1, 2, 3], second = [4, 5, 6, 7, 8], third = [9, 10];
        var art = await client.UploadArtAsync(new ArtUpload(
            [new ArtUploadImage(first, CommunityArtType.Png), new ArtUploadImage(second, CommunityArtType.Gif), new ArtUploadImage(third, CommunityArtType.Png)],
            "Walk", "", []));

        var files = PartList(Assert.Single(handler.Requests)).Where(p => p.Name == "file").ToList();
        Assert.Equal([("art.png", "image/png"), ("art-1.gif", "image/gif"), ("art-2.png", "image/png")], files.Select(f => (f.FileName, f.Type)));
        Assert.Equal([first, second, third], files.Select(f => f.Data));
        Assert.Equal("/files/art/art2345art2345ab.png", art.ImageUrl);
        Assert.Equal(
            [
                new CommunityArtImage("/files/art/art2345art2345ab.png", "png", 8, 8, 1, 3, 0),
                new CommunityArtImage("/files/art/art2345art2345ab-1.gif", "gif", 8, 8, 4, 5, 400),
                new CommunityArtImage("/files/art/art2345art2345ab-2.png", "png", 8, 8, 1, 2, 0),
            ], art.Images);
        await Assert.ThrowsAsync<ArgumentException>(() => client.UploadArtAsync(new ArtUpload([], "Walk", "", [])));
    }

    [Fact]
    public async Task UploadPackage_SendsThePackageSummaryAndTags()
    {
        var (client, handler, _) = Make();
        handler.Routes["POST /api/assets"] = _ => Json(HttpStatusCode.Created,
            """{ "id": "pixel-cat.neon", "version": "1.0.0", "name": "Neon Set", "summary": "s", "review": "community" }""");
        byte[] package = [0x50, 0x4B, 3, 4, 9, 9];
        var result = await client.UploadPackageAsync(package, "pixel-cat.neon-1.0.0.chickxel-asset", "네온 효과", ["neon", "effect"]);
        Assert.Equal(new CommunityPackage("pixel-cat.neon", "1.0.0", "Neon Set", "community"), result);
        Assert.Equal("https://chickxel.com/packages/pixel-cat.neon", client.PackagePageUrl(result.Id).AbsoluteUri);
        var parts = Parts(Assert.Single(handler.Requests));
        Assert.Equal(("pixel-cat.neon-1.0.0.chickxel-asset", "application/zip"), (parts["package"].FileName, parts["package"].Type));
        Assert.Equal(package, parts["package"].Data);
        Assert.Equal("네온 효과", Encoding.UTF8.GetString(parts["summary"].Data));
        Assert.Equal("neon,effect", Encoding.UTF8.GetString(parts["tags"].Data));
    }

    [Fact]
    public async Task GetPackage_ReturnsTheLatestVersion_NullWhenNotFound_AndSendsNoToken()
    {
        var (client, handler, tokens) = Make();
        handler.Routes["GET /api/assets/pixel-cat.neon"] = _ => Json(HttpStatusCode.OK,
            """{ "id": "pixel-cat.neon", "version": "1.0.2", "name": "Neon", "summary": "s", "review": "community", "translations": {} }""");
        Assert.Equal(new CommunityPackage("pixel-cat.neon", "1.0.2", "Neon", "community"), await client.GetPackageAsync("pixel-cat.neon"));
        Assert.Null(await client.GetPackageAsync("pixel-cat.missing"));
        Assert.All(handler.Requests, sent => Assert.Null(sent.Authorization));
        Assert.Equal("https://chickxel.com/api/assets/pixel-cat.missing", handler.Requests[^1].Url);
        Assert.Equal("secret-token", tokens.Token);

        var broken = new CommunityClient(new HttpClient(new ThrowingHandler()), Site, "Chickxel-test/1.0", new MemoryAccounts());
        var error = await Assert.ThrowsAsync<CommunityException>(() => broken.GetPackageAsync("pixel-cat.neon"));
        Assert.Equal(CommunityErrorCode.Network, error.Code);
    }

    [Fact]
    public async Task SignOut_DeletesTheServerSession_AndForgetsTheTokenEvenIfTheServerFails()
    {
        var (client, handler, tokens) = Make();
        handler.Routes["POST /api/auth/logout"] = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);
        await client.SignOutAsync();
        var sent = Assert.Single(handler.Requests);
        Assert.Equal(("https://chickxel.com/api/auth/logout", "Bearer secret-token"), (sent.Url, sent.Authorization));
        Assert.Null(tokens.Token);
        Assert.False(client.IsSignedIn);
    }

    [Fact]
    public async Task Accounts_SwitchSendsTheChosenToken_ExpiredSessionDoesNotFallBackToAnother_AndSigningInAgainReplacesTheSameUser()
    {
        var cat = new CommunityUser("abcdefghijklmnop", "pixel-cat", "Pixel Cat", null, "", false);
        var (client, handler, store) = Make();
        store.Saved = new([new CommunityAccount("token-a", cat), new CommunityAccount("token-b", null)], 0);
        int changes = 0;
        client.AccountsChanged += () => changes++;

        // 내 정보를 받으면 저장한 계정의 정보도 새것으로.
        handler.Routes["GET /api/me"] = _ => Json(HttpStatusCode.OK, UserJson.Replace("Pixel Cat", "Renamed Cat"));
        Assert.Equal("Renamed Cat", (await client.GetMeAsync())!.Name);
        Assert.Equal("Renamed Cat", store.Saved.List[0].User!.Name);

        // 바꾸면 확인 전까지 User는 모름, 요청은 고른 계정의 토큰.
        client.SwitchAccount(client.Saved.List[1]);
        Assert.Equal((1, true), (client.Saved.Active, client.IsSignedIn));
        Assert.Null(client.User);
        Assert.Equal(1, store.Saved.Active);
        handler.Routes["GET /api/me"] = _ => Json(HttpStatusCode.Unauthorized, """{ "error": "unauthorized" }""");
        Assert.Null(await client.GetMeAsync());
        Assert.Equal("Bearer token-b", handler.Requests[^1].Authorization);

        // 끝난 세션의 계정만 빠지고, 남은 계정으로 저절로 바꾸지 않는다.
        Assert.Equal("token-a", Assert.Single(client.Saved.List).Token);
        Assert.Equal(-1, client.Saved.Active);
        Assert.False(client.IsSignedIn);
        var upload = await Assert.ThrowsAsync<CommunityException>(() => client.UploadArtAsync(new ArtUpload([new ArtUploadImage([1], CommunityArtType.Png)], "t", "", [])));
        Assert.Equal(CommunityErrorCode.Unauthorized, upload.Code);
        Assert.Equal(3, changes);

        // 같은 사용자로 다시 로그인하면 그 칸의 토큰만 바꾸고 예전 세션은 서버에서 지운다.
        var revoked = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        handler.Routes["POST /api/auth/logout"] = sent =>
        {
            revoked.TrySetResult(sent.Authorization);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        };
        handler.Routes["POST /api/auth/app/token"] = _ => Json(HttpStatusCode.OK, $$"""{ "token": "token-a2", "user": {{UserJson}} }""");
        await client.ExchangeCodeAsync("code", "verifier");
        Assert.Equal("Bearer token-a", await revoked.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(("token-a2", 0), (Assert.Single(store.Saved.List).Token, store.Saved.Active));
        Assert.Equal("pixel-cat", client.User!.Handle);

        // 다른 사용자는 목록 끝에 더해 지금 계정으로. 지금 계정이 아닌 계정에서도 로그아웃할 수 있다.
        handler.Routes["POST /api/auth/app/token"] = _ => Json(HttpStatusCode.OK,
            $$"""{ "token": "token-c", "user": {{UserJson.Replace("abcdefghijklmnop", "qrstuvwxyz012345").Replace("pixel-cat", "dot-dog")}} }""");
        await client.ExchangeCodeAsync("code", "verifier");
        Assert.Equal((2, 1), (client.Saved.List.Count, client.Saved.Active));
        await client.SignOutAsync(client.Saved.List[0]);
        Assert.Equal("Bearer token-a2", handler.Requests[^1].Authorization);
        Assert.Equal(("token-c", 0), (Assert.Single(client.Saved.List).Token, client.Saved.Active));
        Assert.Equal("dot-dog", client.User!.Handle);
    }

    // ───────────── 오류 ─────────────

    [Fact]
    public async Task Errors_MapCodeMessageDetailAndRetryAfter()
    {
        var (client, handler, tokens) = Make();
        var upload = new ArtUpload([new ArtUploadImage([1, 2, 3], CommunityArtType.Png)], "t", "", []);

        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.BadRequest,
            """{ "error": "invalid", "message": "Invalid input", "detail": [{ "field": "title", "code": "too_long" }, { "path": "previews/a.png", "message": "bad PNG" }, "plain issue"] }""");
        var invalid = await Assert.ThrowsAsync<CommunityException>(() => client.UploadArtAsync(upload));
        Assert.Equal((CommunityErrorCode.Invalid, 400, "invalid", "Invalid input"), (invalid.Code, invalid.Status, invalid.Error, invalid.ServerMessage));
        Assert.Equal(["title: too_long", "previews/a.png: bad PNG", "plain issue"], invalid.Issues);
        Assert.Contains("Invalid input", invalid.DisplayText);
        Assert.Contains("- title: too_long", invalid.DisplayText);

        handler.Routes["POST /api/art"] = _ =>
        {
            var response = Json((HttpStatusCode)429, """{ "error": "rate_limited", "message": "Slow down" }""");
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(150));
            return response;
        };
        var limited = await Assert.ThrowsAsync<CommunityException>(() => client.UploadArtAsync(upload));
        Assert.Equal((CommunityErrorCode.RateLimited, TimeSpan.FromSeconds(150)), (limited.Code, limited.RetryAfter));
        Assert.Contains("3", limited.Message);

        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.Forbidden, """{ "error": "banned", "message": "Banned" }""");
        Assert.Equal(CommunityErrorCode.Banned, (await Assert.ThrowsAsync<CommunityException>(() => client.UploadArtAsync(upload))).Code);

        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.RequestEntityTooLarge, """{ "error": "too_large", "message": "Too large" }""");
        Assert.Equal(CommunityErrorCode.TooLarge, (await Assert.ThrowsAsync<CommunityException>(() => client.UploadArtAsync(upload))).Code);

        handler.Routes["POST /api/art"] = _ => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>bad gateway</html>") };
        var server = await Assert.ThrowsAsync<CommunityException>(() => client.UploadArtAsync(upload));
        Assert.Equal((CommunityErrorCode.Server, 502, (string?)null), (server.Code, server.Status, server.Error));

        handler.Routes["PATCH /api/me"] = _ => Json(HttpStatusCode.Conflict, """{ "error": "conflict", "message": "Handle taken" }""");
        Assert.Equal(CommunityErrorCode.Conflict, (await Assert.ThrowsAsync<CommunityException>(() => client.UpdateMeAsync(null, "taken"))).Code);

        handler.Routes["POST /api/art"] = _ => Json(HttpStatusCode.Created, "[1, 2]");
        Assert.Equal(CommunityErrorCode.BadResponse, (await Assert.ThrowsAsync<CommunityException>(() => client.UploadArtAsync(upload))).Code);

        // 오류 응답에도 토큰은 401일 때만 지운다.
        Assert.Equal("secret-token", tokens.Token);
    }

    [Fact]
    public async Task NetworkFailureAndTimeout_AreMapped_AndCallerCancelStaysCancel()
    {
        var failing = new CommunityClient(new HttpClient(new ThrowingHandler()), Site, "t", MemoryAccounts.With("x"));
        Assert.Equal(CommunityErrorCode.Network, (await Assert.ThrowsAsync<CommunityException>(() => failing.GetMeAsync())).Code);

        var slow = new CommunityClient(new HttpClient(new HangingHandler()), Site, "t", MemoryAccounts.With("x"),
            new CommunityOptions { RequestTimeout = TimeSpan.FromMilliseconds(100) });
        Assert.Equal(CommunityErrorCode.Timeout, (await Assert.ThrowsAsync<CommunityException>(() => slow.GetMeAsync())).Code);

        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var patient = new CommunityClient(new HttpClient(new HangingHandler()), Site, "t", MemoryAccounts.With("x"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => patient.GetMeAsync(cancel.Token));
    }

    [Fact]
    public void BaseUrl_MustBeHttpsExceptLocalDevelopment_AndLoginUrlCarriesTheAppFields()
    {
        Assert.Throws<ArgumentException>(() => new CommunityClient(new HttpClient(), new Uri("http://chickxel.com/"), "t", new MemoryAccounts()));
        var local = new CommunityClient(new HttpClient(), new Uri("http://localhost:8787"), "t", new MemoryAccounts());
        Assert.Equal("http://localhost:8787/packages/a.b", local.PackagePageUrl("a.b").AbsoluteUri);

        var (client, _, _) = Make();
        Assert.Equal("https://chickxel.com/login?app=1&port=50123&challenge=abc_-&state=st", client.LoginUrl(50123, "abc_-", "st").AbsoluteUri);
        Assert.EndsWith("&provider=discord", client.LoginUrl(50123, "c", "s", "discord").AbsoluteUri);
        Assert.Equal("https://chickxel.com/gallery/u/pixel-cat", client.UserPageUrl("pixel-cat").AbsoluteUri);
        Assert.Equal("https://chickxel.com/packages", client.PackagesPageUrl().AbsoluteUri);
        Assert.Equal("https://chickxel.com/packages?kind=gradient", client.PackagesPageUrl("gradient").AbsoluteUri);
        Assert.Equal("https://chickxel.com/files/avatars/a.png", client.Resolve("/files/avatars/a.png")!.AbsoluteUri);
        Assert.Null(client.Resolve("http://elsewhere.example/a.png"));
    }

    [Fact]
    public void Rules_MatchTheServer()
    {
        Assert.True(CommunityRules.IsValidHandle("pixel-cat"));
        Assert.False(CommunityRules.IsValidHandle("ab"));
        Assert.False(CommunityRules.IsValidHandle("Pixel"));
        Assert.False(CommunityRules.IsValidHandle("-cat"));
        Assert.False(CommunityRules.IsValidHandle(new string('a', 33)));
        Assert.True(CommunityRules.IsValidTitle("Idle"));
        Assert.False(CommunityRules.IsValidTitle("  "));
        Assert.True(CommunityRules.IsValidDescription("a\nb"));
        Assert.False(CommunityRules.IsValidDescription("a\u0001"));
        Assert.False(CommunityRules.IsValidTags(["a", "a"]));
    }

    [Fact]
    public void AccountStore_RoundTrips_ReadsTheOldSingleTokenFile_AndDoesNotWriteThePlainTokenOnWindows()
    {
        using var dir = new TempDir();
        var store = new CommunityAccountStore(dir.File(Path.Combine("sub", "session.bin")));
        Assert.Same(CommunityAccounts.Empty, store.Load());
        var cat = new CommunityUser("abcdefghijklmnop", "pixel-cat", "Pixel Cat", "/files/a.png", "2026-11-01T00:00:00Z", true, HandleLocked: true);
        store.Save(new([new CommunityAccount("token-value-123", cat), new CommunityAccount("token-value-456", null)], 1));
        var loaded = store.Load();
        Assert.Equal(1, loaded.Active);
        Assert.Equal(new[] { new CommunityAccount("token-value-123", cat), new CommunityAccount("token-value-456", null) }, loaded.List);
        byte[] raw = File.ReadAllBytes(store.Path);
        if (OperatingSystem.IsWindows()) Assert.DoesNotContain("token-value-123", Encoding.Latin1.GetString(raw));
        else Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(store.Path));
        store.Save(CommunityAccounts.Empty);
        Assert.Same(CommunityAccounts.Empty, store.Load());
        Assert.False(File.Exists(store.Path));

        // 손상된 파일은 로그인하지 않은 것으로 본다.
        File.WriteAllBytes(store.Path, [1, 2, 3]);
        Assert.Empty(store.Load().List);

        // 예전 파일(토큰 글자만)은 그 토큰 하나를 쓰는 목록. 잘못된 칸을 버려도 지금 계정 번호는 같은 계정을 가리킨다.
        Assert.Equal(new CommunityAccount("old-token", null), CommunityAccounts.Parse("old-token\n").Current);
        var skipped = CommunityAccounts.Parse("""{ "active": 2, "accounts": [{ "token": "bad token" }, { "token": "a" }, { "token": "b" }] }""");
        Assert.Equal(("b", 1), (skipped.Current!.Token, skipped.Active));
    }

    /// <summary>알림을 바로(같은 스레드에서) 받는 진행 표시(<see cref="Progress{T}"/>는 나중에 알림).</summary>
    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("connection refused");
    }

    private sealed class HangingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException();
        }
    }
}
