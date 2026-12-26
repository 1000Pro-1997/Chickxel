using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Chickxel.Core.Assets;
using Chickxel.Core.IO;

namespace Chickxel.Core.Tests;

/// <summary>
/// 원격 카탈로그(4단계): index 형식, 정적 카탈로그 만들기와 최신 확인, 가짜 HTTP handler로 client의 쪽 읽기·재시도·취소·
/// 해시 확인·오프라인 cache·미리보기 cache, 최소 앱 버전 까닭, 업데이트 찾기.
/// </summary>
public class RemoteCatalogTests
{
    private const string Site = "https://example.test/Chickxel/catalog/";
    private static readonly Uri IndexUrl = new(Site + RemoteCatalogFormat.FirstPageName);

    /// <summary>주소 → 응답 함수. 부른 주소를 차례로 남긴다. 응답이 없으면 404.</summary>
    private sealed class FakeHandler : HttpMessageHandler
    {
        public readonly Dictionary<string, Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> Routes = new(StringComparer.Ordinal);
        public readonly List<string> Calls = [];

        public void Serve(string url, byte[] data)
            => Routes[url] = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(data) });

        /// <summary>출력 폴더의 모든 파일을 <see cref="Site"/> 아래 주소로 낸다(GitHub Pages 흉내).</summary>
        public void ServeFolder(string folder)
        {
            foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                Serve(Site + Path.GetRelativePath(folder, file).Replace('\\', '/'), File.ReadAllBytes(file));
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string url = request.RequestUri!.AbsoluteUri;
            lock (Calls) Calls.Add(url);
            return Routes.TryGetValue(url, out var route)
                ? route(request, cancellationToken)
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    private sealed class Fixture : IDisposable
    {
        public readonly TempDir Dir = new();
        public readonly FakeHandler Handler = new();
        public readonly List<TimeSpan> Delays = [];

        public string CatalogSource => Path.Combine(Dir.Path, "catalog");
        public string Output => Path.Combine(Dir.Path, "docs-catalog");
        public string Cache => Path.Combine(Dir.Path, "cache");

        /// <summary>새 client(막 받은 목록을 다시 쓰지 않게 — 시험마다 실제로 받는지 본다. 설정을 주면 그대로).</summary>
        public RemoteAssetClient Client(RemoteClientOptions? options = null)
            => new(new HttpClient(Handler), IndexUrl, Cache, "Chickxel-test/1.0", (options ?? new RemoteClientOptions { CatalogReuse = TimeSpan.Zero }) with
            {
                Delay = (delay, token) =>
                {
                    Delays.Add(delay);
                    return Task.CompletedTask;
                },
            });

        /// <summary>제출 폴더 하나(패키지 + review.json)를 만든다.</summary>
        public string Submit(byte[] package, string folder = AssetSamples.PackageId, string? review = null)
        {
            string dir = Path.Combine(CatalogSource, folder);
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "pack.chickxel-asset"), package);
            File.WriteAllText(Path.Combine(dir, RemoteCatalogBuilder.ReviewFileName), review ?? Review());
            return dir;
        }

        /// <summary>카탈로그를 만들어 출력 폴더에 쓰고 가짜 사이트로 낸다.</summary>
        public RemoteCatalogBuild Publish(int pageSize = RemoteCatalogFormat.PageSize)
        {
            var build = RemoteCatalogBuilder.Build(CatalogSource, Output, pageSize);
            Assert.True(build.Ok, string.Join("\n", build.Issues));
            RemoteCatalogBuilder.Write(build, Output);
            Handler.ServeFolder(Output);
            return build;
        }

        public void Dispose() => Dir.Dispose();
    }

    private static string Review(string status = "reviewed", string summary = "네온 효과 묶음", string extra = "")
        => $$"""{ "schemaVersion": 1, "summary": "{{summary}}", "tags": ["neon", "effect"], "review": "{{status}}", "published": "2026-10-01", "updated": "2026-10-28"{{extra}} }""";

    private static byte[] Pack(string version = "1.0.0", string id = AssetSamples.PackageId, string name = "Neon Pack", string license = "CC0-1.0",
        string minApp = "0.1.0", string author = "author", bool licenseFile = true, string? avatarUrl = null)
    {
        var header = AssetSamples.Header(version, id) with { Name = name, License = license, MinAppVersion = minApp,
            Author = new AssetAuthor(author, "Author", AvatarUrl: avatarUrl) };
        var builder = new AssetPackageBuilder(header);
        var recipe = AssetSamples.Recipe(thickness: version == "1.0.0" ? 2 : 3);
        builder.Add(recipe, AssetPreview.Package(recipe));
        builder.Add(AssetSamples.Gradient());
        if (licenseFile) builder.AddDocument("LICENSE.txt", "CC0");
        using var stream = new MemoryStream();
        builder.Write(stream);
        return stream.ToArray();
    }

    private static RemoteCatalogEntry Entry(string minApp = "1.0.0", IReadOnlyDictionary<string, int>? kinds = null) => new()
    {
        Id = AssetSamples.PackageId, Version = "1.2.0", Name = "Neon Pack", Summary = "요약", Tags = ["neon"],
        Author = new AssetAuthor("author", "Author", "https://example.com"), License = "CC0-1.0",
        Kinds = kinds ?? new Dictionary<string, int> { [AssetKinds.EffectRecipe] = 1, [AssetKinds.Gradient] = 2 },
        MinAppVersion = minApp, Package = new RemoteFile("packages/a.chickxel-asset", 10, new string('a', 64)),
        Preview = new RemoteFile("previews/a.png", 5, new string('b', 64)),
        Published = new DateOnly(2026, 10, 1), Updated = new DateOnly(2026, 10, 28), Review = RemoteReview.Reviewed,
    };

    private static byte[] PageBytes(JsonObject page) => Encoding.UTF8.GetBytes(page.ToJsonString());

    private static JsonObject OnePage(params RemoteCatalogEntry[] entries)
        => RemoteCatalogFormat.Write(new RemoteCatalogPage(1, 1, entries.Length, null, entries));

    // ───────────── index 형식 ─────────────

    [Fact]
    public void Index_RoundTripsEveryField()
    {
        var entry = Entry();
        var page = RemoteCatalogFormat.Read(PageBytes(OnePage(entry)));
        Assert.Equal((1, 1, 1, (string?)null), (page.Page, page.PageCount, page.TotalCount, page.Next));
        var read = Assert.Single(page.Packages);
        Assert.Equal(RemoteCatalogFormat.WriteEntry(entry).ToJsonString(), RemoteCatalogFormat.WriteEntry(read).ToJsonString());
        Assert.Equal(entry.Kinds, read.Kinds);
        Assert.Equal(entry.Preview, read.Preview);
    }

    [Fact]
    public void Index_AuthorLevel_IsReadWhenPresent_AndUnknownOtherwise()
    {
        var page = OnePage(Entry() with { AuthorLevel = 12 });
        Assert.Equal(12, Assert.Single(RemoteCatalogFormat.Read(PageBytes(page)).Packages).AuthorLevel);
        page["packages"]![0]!["author"]!.AsObject().Remove("level");
        Assert.Equal(0, Assert.Single(RemoteCatalogFormat.Read(PageBytes(page)).Packages).AuthorLevel);
    }

    [Fact]
    public void Index_AuthorRewards_AreReadWhenPresent()
    {
        var page = OnePage(Entry() with { AuthorLevel = 21, AuthorRewards = new Chickxel.Core.Community.ProfileRewards(Badge: "badge.mint", Frame: "frame.wood") });
        var read = Assert.Single(RemoteCatalogFormat.Read(PageBytes(page)).Packages);
        Assert.Equal("badge.mint", read.AuthorRewards?.Badge);
        Assert.Equal("frame.wood", read.AuthorRewards?.Frame);
        page["packages"]![0]!["author"]!.AsObject().Remove("rewards");
        Assert.Null(Assert.Single(RemoteCatalogFormat.Read(PageBytes(page)).Packages).AuthorRewards);
    }

    [Theory]
    [InlineData("schemaVersion", null, "schemaVersion")]
    [InlineData("packages", "[{\"id\":\"x\"}]", "packages[0].id")]
    [InlineData("next", "\"index-2.json\"", "next")]
    public void Index_BadShape_IsRejectedWithField(string key, string? json, string field)
    {
        var page = OnePage(Entry());
        page[key] = json is null ? null : JsonNode.Parse(json);
        var ex = Assert.Throws<RemoteAssetException>(() => RemoteCatalogFormat.Read(PageBytes(page)));
        Assert.Equal((RemoteIssueCode.InvalidIndex, field), (ex.Code, ex.Detail));
    }

    [Theory]
    [InlineData("sha256", "\"ABC\"", "packages[0].package.sha256")]
    [InlineData("size", "0", "packages[0].package.size")]
    public void Index_BadPackageFile_IsRejected(string key, string json, string field)
    {
        var page = OnePage(Entry());
        page["packages"]![0]!["package"]![key] = JsonNode.Parse(json);
        var ex = Assert.Throws<RemoteAssetException>(() => RemoteCatalogFormat.Read(PageBytes(page)));
        Assert.Equal((RemoteIssueCode.InvalidIndex, field), (ex.Code, ex.Detail));
    }

    [Fact]
    public void Index_FutureSchema_IsRejectedWithoutReadingFields()
    {
        var page = new JsonObject { ["schemaVersion"] = RemoteCatalogFormat.SchemaVersion + 1, ["whatever"] = true };
        var ex = Assert.Throws<RemoteAssetException>(() => RemoteCatalogFormat.Read(PageBytes(page)));
        Assert.Equal((RemoteIssueCode.FutureSchema, "2"), (ex.Code, ex.Detail));
    }

    [Fact]
    public void IncompatibleReason_NamesRequiredAndCurrentVersion_UnknownKind_DevBuildSkipsVersion()
    {
        var entry = Entry(minApp: "1.20.0");
        string reason = Assert.IsType<string>(entry.IncompatibleReason(new SemVersion(1, 14, 55)));
        Assert.Contains("1.20.0", reason);
        Assert.Contains("1.14.55", reason);
        Assert.Null(entry.IncompatibleReason(new SemVersion(1, 20, 0)));
        Assert.Null(entry.IncompatibleReason(null));

        var future = Entry(kinds: new Dictionary<string, int> { ["future-kind"] = 1, [AssetKinds.Gradient] = 1 });
        Assert.Contains("future-kind", future.IncompatibleReason(null)!);
    }

    // ───────────── 정적 카탈로그 만들기 ─────────────

    [Fact]
    public void Builder_WritesPagesPackagesPreviews_AndCheckDetectsStaleness()
    {
        using var f = new Fixture();
        byte[] package = Pack();
        f.Submit(package);
        f.Submit(Pack(id: "author.second", name: "Second"), "author.second");

        var build = RemoteCatalogBuilder.Build(f.CatalogSource, f.Output, pageSize: 1);
        Assert.True(build.Ok, string.Join("\n", build.Issues));
        Assert.Equal(
            ["index-2.json", "index.json", "packages/author.neon-pack-1.0.0.chickxel-asset", "packages/author.second-1.0.0.chickxel-asset",
             "previews/author.neon-pack-1.0.0.png", "previews/author.second-1.0.0.png"],
            build.Files.Keys.Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(package, build.Files["packages/author.neon-pack-1.0.0.chickxel-asset"]);
        var first = RemoteCatalogFormat.Read(build.Files["index.json"]);
        Assert.Equal((1, 2, 2, "index-2.json"), (first.Page, first.PageCount, first.TotalCount, first.Next));
        var entry = Assert.Single(first.Packages);
        Assert.Equal((AssetPackageWriter.Hash(package), (long)package.Length), (entry.Package.Sha256, entry.Package.Size));
        Assert.Equal(new Dictionary<string, int> { [AssetKinds.EffectRecipe] = 1, [AssetKinds.Gradient] = 1 }, entry.Kinds);
        Assert.Equal(("네온 효과 묶음", "reviewed", new DateOnly(2026, 10, 1)), (entry.Summary, entry.Review, entry.Published));

        // 빈 출력 폴더 → 모두 stale, 쓰고 나면 최신, 같은 원본으로 다시 만들어도 같은 바이트.
        Assert.Equal(build.Files.Count, RemoteCatalogBuilder.Stale(build, f.Output).Count);
        RemoteCatalogBuilder.Write(build, f.Output);
        Assert.Empty(RemoteCatalogBuilder.Stale(build, f.Output));
        Assert.Empty(RemoteCatalogBuilder.Stale(RemoteCatalogBuilder.Build(f.CatalogSource, f.Output, pageSize: 1), f.Output));

        // 손으로 고친 파일, 남는 파일, 원본만 바뀐 경우를 모두 잡는다.
        File.AppendAllText(Path.Combine(f.Output, "index.json"), " ");
        File.WriteAllText(Path.Combine(f.Output, "previews", "old.png"), "x");
        Assert.Equal(["index.json", "previews/old.png"], RemoteCatalogBuilder.Stale(build, f.Output));
        RemoteCatalogBuilder.Write(build, f.Output);
        Assert.Empty(RemoteCatalogBuilder.Stale(build, f.Output));
        File.WriteAllText(Path.Combine(f.CatalogSource, "author.second", RemoteCatalogBuilder.ReviewFileName), Review(summary: "바뀐 요약"));
        Assert.Contains("index-2.json", RemoteCatalogBuilder.Stale(RemoteCatalogBuilder.Build(f.CatalogSource, f.Output, pageSize: 1), f.Output));
    }

    private static readonly Dictionary<string, Action<Fixture>> BadSetups = new()
    {
        ["corrupt"] = fx => fx.Submit(AssetSamples.Zip(AssetSamples.Unzip(Pack()).Select(e => e.Name == "LICENSE.txt" ? (e.Name, "tampered"u8.ToArray()) : e))),
        ["folder"] = fx => fx.Submit(Pack(), "author.other"),
        ["personal-license"] = fx => fx.Submit(Pack(license: "LicenseRef-Personal")),
        ["no-license-file"] = fx => fx.Submit(Pack(licenseFile: false)),
        ["personal-author"] = fx => fx.Submit(Pack(id: "personal.neon", author: "personal"), "personal.neon"),
        ["author-id"] = fx => fx.Submit(Pack(author: "someone")),
        ["official"] = fx => fx.Submit(Pack(), review: Review(status: "official")),
        ["review-key"] = fx => fx.Submit(Pack(), review: Review(extra: ", \"downloads\": 5")),
        ["no-review"] = fx => File.Delete(Path.Combine(fx.Submit(Pack()), RemoteCatalogBuilder.ReviewFileName)),
        ["two-packages"] = fx => File.WriteAllBytes(Path.Combine(fx.Submit(Pack()), "b.chickxel-asset"), Pack("1.1.0")),
        ["stray-file"] = fx => File.WriteAllText(Path.Combine(fx.Submit(Pack()), "notes.txt"), "x"),
        ["duplicate-name"] = fx => { fx.Submit(Pack()); fx.Submit(Pack(id: "author.copy"), "author.copy"); },
    };

    public static TheoryData<string, CatalogBuildIssueCode> BadSubmissions => new()
    {
        { "corrupt", CatalogBuildIssueCode.InvalidPackage },
        { "folder", CatalogBuildIssueCode.FolderMismatch },
        { "personal-license", CatalogBuildIssueCode.MissingLicense },
        { "no-license-file", CatalogBuildIssueCode.MissingLicense },
        { "personal-author", CatalogBuildIssueCode.MissingAuthor },
        { "author-id", CatalogBuildIssueCode.AuthorMismatch },
        { "official", CatalogBuildIssueCode.OfficialMismatch },
        { "review-key", CatalogBuildIssueCode.InvalidReview },
        { "no-review", CatalogBuildIssueCode.InvalidReview },
        { "two-packages", CatalogBuildIssueCode.PackageCount },
        { "stray-file", CatalogBuildIssueCode.UnexpectedFile },
        { "duplicate-name", CatalogBuildIssueCode.Duplicate },
    };

    [Theory]
    [MemberData(nameof(BadSubmissions))]
    public void Builder_RejectsBadSubmissions(string label, CatalogBuildIssueCode code)
    {
        using var f = new Fixture();
        BadSetups[label](f);
        var build = RemoteCatalogBuilder.Build(f.CatalogSource, f.Output);
        Assert.False(build.Ok, label);
        Assert.Contains(build.Issues, issue => issue.Code == code);
        Assert.Empty(build.Files);
        Assert.Throws<InvalidOperationException>(() => RemoteCatalogBuilder.Write(build, f.Output));
        Assert.False(Directory.Exists(f.Output));
    }

    [Fact]
    public void Builder_PublishedVersionIsImmutable_AndCannotGoBackwards()
    {
        using var f = new Fixture();
        string dir = f.Submit(Pack("1.1.0"));
        f.Publish();

        // 같은 버전, 다른 내용
        var changed = Pack("1.1.0", name: "Neon Pack Renamed");
        File.WriteAllBytes(Path.Combine(dir, "pack.chickxel-asset"), changed);
        Assert.Contains(RemoteCatalogBuilder.Build(f.CatalogSource, f.Output).Issues, i => i.Code == CatalogBuildIssueCode.PublishedChanged);
        // 낮은 버전
        File.WriteAllBytes(Path.Combine(dir, "pack.chickxel-asset"), Pack("1.0.0"));
        Assert.Contains(RemoteCatalogBuilder.Build(f.CatalogSource, f.Output).Issues, i => i.Code == CatalogBuildIssueCode.VersionDowngrade);
        // 올린 버전은 된다
        File.WriteAllBytes(Path.Combine(dir, "pack.chickxel-asset"), Pack("1.2.0"));
        Assert.True(RemoteCatalogBuilder.Build(f.CatalogSource, f.Output).Ok);
    }

    // ───────────── client: 목록 ─────────────

    [Fact]
    public async Task Fetch_FollowsPages_ResolvesSameSiteHttpsUrls_AndWritesCache()
    {
        using var f = new Fixture();
        f.Submit(Pack());
        f.Submit(Pack(id: "author.second", name: "Second"), "author.second");
        f.Publish(pageSize: 1);

        var snapshot = await f.Client().FetchCatalogAsync();
        Assert.Null(snapshot.Error);
        Assert.False(snapshot.FromCache);
        Assert.Equal(["author.neon-pack", "author.second"], snapshot.Packages.Select(p => p.Id).ToArray());
        Assert.Equal(Site + "packages/author.second-1.0.0.chickxel-asset", snapshot.Packages[1].Package.Url);
        Assert.Equal(Site + "previews/author.neon-pack-1.0.0.png", snapshot.Packages[0].Preview!.Url);
        Assert.Equal([Site + "index.json", Site + "index-2.json"], f.Handler.Calls);

        var cached = f.Client().LoadCache()!;
        Assert.True(cached.FromCache);
        Assert.Equal(snapshot.Packages.Select(RemoteCatalogFormat.WriteEntry).Select(j => j.ToJsonString()),
            cached.Packages.Select(RemoteCatalogFormat.WriteEntry).Select(j => j.ToJsonString()));
    }

    [Fact]
    public async Task PublishedAvatar_RemainsWithAuthorInOfflineCatalog()
    {
        const string avatar = "https://example.test/files/avatars/author.png";
        using var f = new Fixture();
        f.Submit(Pack(avatarUrl: avatar));
        var build = f.Publish();
        Assert.Equal(avatar, Assert.Single(build.Entries).Author.AvatarUrl);
        var online = await f.Client().FetchCatalogAsync();
        Assert.Equal(avatar, Assert.Single(online.Packages).Author.AvatarUrl);
        f.Handler.Routes.Clear();
        var offline = await f.Client().FetchCatalogAsync();
        Assert.True(offline.FromCache);
        Assert.Equal(("Author", avatar), (Assert.Single(offline.Packages).Author.Name, offline.Packages[0].Author.AvatarUrl));
    }

    [Theory]
    [InlineData("\"http://example.test/avatar.png\"")]
    [InlineData("\"not-a-url\"")]
    [InlineData("123")]
    public void Index_RejectsInvalidAvatarUrl(string value)
    {
        var page = OnePage(Entry());
        page["packages"]![0]!["author"]!["avatarUrl"] = JsonNode.Parse(value);
        var ex = Assert.Throws<RemoteAssetException>(() => RemoteCatalogFormat.Read(PageBytes(page)));
        Assert.Equal("packages[0].author.avatarUrl", ex.Detail);
    }

    [Fact]
    public async Task CommunityServiceCatalog_WithCommunityReview_ParsesAndDownloadsFromTheSameSite()
    {
        // 커뮤니티 서비스(chickxel.com)의 /api/catalog/index.json: 패키지·미리보기 주소는 ../../files/… (같은 사이트), review는 community.
        using var f = new Fixture();
        byte[] package = Pack(id: "pixel-cat.neon", author: "pixel-cat");
        string sha = AssetPackageWriter.Hash(package);
        var page = $$"""
            { "schemaVersion": 1, "page": 1, "pageCount": 1, "totalCount": 1, "next": null,
              "packages": [ { "id": "pixel-cat.neon", "version": "1.0.0", "name": "Neon Pack", "summary": "네온", "tags": ["neon"],
                "author": { "id": "pixel-cat", "name": "Author", "url": "https://chickxel.com/gallery/u/pixel-cat" }, "license": "CC0-1.0",
                "kinds": { "effect-recipe": 1, "gradient": 1 }, "minAppVersion": "0.1.0",
                "package": { "url": "../../files/packages/pixel-cat.neon-1.0.0.chickxel-asset", "size": {{package.Length}}, "sha256": "{{sha}}" },
                "published": "2026-11-01", "updated": "2026-11-01", "review": "community" } ] }
            """;
        var index = new Uri("https://chickxel.com/api/catalog/index.json");
        f.Handler.Serve(index.AbsoluteUri, Encoding.UTF8.GetBytes(page));
        f.Handler.Serve("https://chickxel.com/files/packages/pixel-cat.neon-1.0.0.chickxel-asset", package);
        var client = new RemoteAssetClient(new HttpClient(f.Handler), index, f.Cache, "Chickxel-test/1.0");

        var snapshot = await client.FetchCatalogAsync();
        Assert.Null(snapshot.Error);
        var entry = Assert.Single(snapshot.Packages);
        Assert.Equal((RemoteReview.Community, "https://chickxel.com/files/packages/pixel-cat.neon-1.0.0.chickxel-asset", (RemoteFile?)null),
            (entry.Review, entry.Package.Url, entry.Preview));
        string file = await client.DownloadPackageAsync(entry);
        Assert.Equal(package, File.ReadAllBytes(file));
        Assert.Equal(RemoteReview.Community, client.LoadCache()!.Packages[0].Review);
    }

    [Fact]
    public async Task Fetch_Offline_ReturnsLastCachedListWithError_OrEmptyWithoutCache()
    {
        using var f = new Fixture();
        f.Submit(Pack());
        f.Publish();
        using var empty = new Fixture(); // 다른 cache 폴더, 빈 handler
        var none = await empty.Client().FetchCatalogAsync();
        Assert.Empty(none.Packages);
        Assert.Equal(RemoteIssueCode.HttpStatus, none.Error!.Code);

        var online = await f.Client().FetchCatalogAsync();
        Assert.Null(online.Error);

        f.Handler.Routes.Clear();
        f.Handler.Routes[IndexUrl.AbsoluteUri] = (_, _) => throw new HttpRequestException("no route to host");
        var offline = await f.Client().FetchCatalogAsync();
        Assert.True(offline.FromCache);
        Assert.Equal(RemoteIssueCode.Network, offline.Error!.Code);
        Assert.Equal(online.Packages.Select(p => p.Id), offline.Packages.Select(p => p.Id));
        Assert.Equal(online.FetchedUtc, offline.FetchedUtc);
        Assert.Equal(3, f.Delays.Count + 1); // 연결 실패는 다시 시도한 뒤 cache로
    }

    [Fact]
    public async Task Fetch_FutureOrForeignIndex_KeepsCacheAndReportsReason()
    {
        using var f = new Fixture();
        f.Submit(Pack());
        f.Publish();
        await f.Client().FetchCatalogAsync();

        f.Handler.Serve(IndexUrl.AbsoluteUri, PageBytes(new JsonObject { ["schemaVersion"] = 99 }));
        var future = await f.Client().FetchCatalogAsync();
        Assert.Equal((RemoteIssueCode.FutureSchema, 1), (future.Error!.Code, future.Packages.Count));

        // 다른 사이트나 HTTP를 가리키는 패키지 주소는 받지 않는다.
        var foreign = Entry() with { Package = new RemoteFile("http://example.test/Chickxel/catalog/packages/a.chickxel-asset", 10, new string('a', 64)) };
        f.Handler.Serve(IndexUrl.AbsoluteUri, PageBytes(OnePage(foreign)));
        Assert.Equal(RemoteIssueCode.NotHttps, (await f.Client().FetchCatalogAsync()).Error!.Code);
        var otherHost = Entry() with { Preview = new RemoteFile("https://evil.test/a.png", 5, new string('b', 64)) };
        f.Handler.Serve(IndexUrl.AbsoluteUri, PageBytes(OnePage(otherHost)));
        Assert.Equal(RemoteIssueCode.NotHttps, (await f.Client().FetchCatalogAsync()).Error!.Code);

        Assert.Throws<ArgumentException>(() => new RemoteAssetClient(new HttpClient(f.Handler), new Uri("http://example.test/index.json"), f.Cache, "x"));
    }

    // ───────────── client: 내려받기 ─────────────

    [Fact]
    public async Task Download_VerifiedPackageInstalls_AndUpdateIsFound()
    {
        using var f = new Fixture();
        f.Submit(Pack());
        f.Publish();
        var store = AssetStore.Open(Path.Combine(f.Dir.Path, "Assets"));
        var client = f.Client();
        var entry = (await client.FetchCatalogAsync()).Packages[0];
        var reports = new List<double>();

        string file = await client.DownloadPackageAsync(entry, new SyncProgress(reports.Add));
        Assert.Equal(1.0, reports[^1]);
        var installed = store.InstallFile(file, AssetSources.Remote);
        File.Delete(file);
        Assert.Equal(2, installed.Count);
        Assert.All(installed, e => Assert.Equal((entry.Id, "1.0.0", AssetSources.Remote), (e.Store!.PackageId, e.Store.Version, e.Source)));
        Assert.Empty(RemoteAssetClient.FindUpdates(store.Catalog, [entry]));

        File.WriteAllBytes(Directory.GetFiles(Path.Combine(f.CatalogSource, AssetSamples.PackageId), "*.chickxel-asset")[0], Pack("1.1.0"));
        f.Publish();
        var newer = (await client.FetchCatalogAsync()).Packages[0];
        // 같은 상점 패키지에서 온 에셋이 둘이어도 업데이트는 하나(첫 에셋)
        var update = Assert.Single(RemoteAssetClient.FindUpdates(store.Catalog, [newer]));
        Assert.Equal((installed[0].Id, "1.0.0", "1.1.0"), (update.Installed.Id, update.Installed.Store!.Version, update.Remote.Version));
        // 확인만으로는 아무것도 바뀌지 않는다(자동 업데이트 없음).
        Assert.All(store.Catalog.All, e => Assert.Equal("1.0.0", e.Store!.Version));
    }

    /// <summary>업데이트는 상점 연결(패키지 ID·버전)로만 찾는다: 들어온 길과 무관하고, 연결 없는 에셋·같거나 낮은 원격 버전은 빠진다.</summary>
    [Fact]
    public void FindUpdates_UsesStoreLinks_OnePerStorePackage()
    {
        static AssetEntry Gradient(string id, string? packageId, string version = "1.0.0", string source = AssetSources.File)
        {
            var data = new GradientAsset(id, AssetSamples.Gradient(id));
            return new AssetEntry(id, AssetKinds.Gradient, data)
            {
                Source = source,
                Store = packageId is null ? null : new AssetStoreLink
                {
                    PackageId = packageId, AssetId = packageId + ".g", Version = version, ContentHash = AssetContent.Hash(AssetKinds.Gradient, data), Name = "G",
                },
            };
        }

        var remote = Entry(); // author.neon-pack 1.2.0
        var other = Entry() with { Id = "author.other", Version = "2.0.0" };
        var catalog = new AssetCatalog(
        [
            Gradient("local", null),
            Gradient("first", AssetSamples.PackageId, "1.0.0", AssetSources.Local),
            Gradient("second", AssetSamples.PackageId, "1.1.0"),
            Gradient("same", "author.other", "2.0.0"),
            Gradient("unlisted", "author.unlisted"),
        ]);
        var update = Assert.Single(RemoteAssetClient.FindUpdates(catalog, [remote, other]));
        Assert.Equal(("first", AssetSamples.PackageId, "1.2.0"), (update.Installed.Id, update.Remote.Id, update.Remote.Version));
        // 원격이 더 낮으면 없음
        Assert.Empty(RemoteAssetClient.FindUpdates(catalog, [remote with { Version = "0.9.0" }]));
    }

    [Fact]
    public async Task Download_HashOrSizeMismatch_IsRefused_NothingWrittenOrInstalled()
    {
        using var f = new Fixture();
        f.Submit(Pack());
        f.Publish();
        var store = AssetStore.Open(Path.Combine(f.Dir.Path, "Assets"));
        var client = f.Client();
        var entry = (await client.FetchCatalogAsync()).Packages[0];

        // 같은 크기, 다른 내용(한 바이트 바꿈)
        byte[] tampered = (byte[])File.ReadAllBytes(Path.Combine(f.Output, "packages", "author.neon-pack-1.0.0.chickxel-asset")).Clone();
        tampered[^10] ^= 0xFF;
        f.Handler.Serve(entry.Package.Url, tampered);
        var ex = await Assert.ThrowsAsync<RemoteAssetException>(() => client.DownloadPackageAsync(entry));
        Assert.Equal(RemoteIssueCode.HashMismatch, ex.Code);

        f.Handler.Serve(entry.Package.Url, tampered[..^1]);
        Assert.Equal(RemoteIssueCode.SizeMismatch, (await Assert.ThrowsAsync<RemoteAssetException>(() => client.DownloadPackageAsync(entry))).Code);

        Assert.False(Directory.Exists(client.DownloadDirectory) && Directory.EnumerateFileSystemEntries(client.DownloadDirectory).Any());
        Assert.Empty(store.Catalog.All);
        Assert.False(store.HasLibraryFile);
    }

    [Fact]
    public async Task Download_RetriesTransientFailuresWithBackoff_ButNotNotFound()
    {
        using var f = new Fixture();
        f.Submit(Pack());
        f.Publish();
        var client = f.Client();
        var entry = (await client.FetchCatalogAsync()).Packages[0];
        byte[] good = File.ReadAllBytes(Path.Combine(f.Output, "packages", "author.neon-pack-1.0.0.chickxel-asset"));
        int attempts = 0;
        f.Handler.Routes[entry.Package.Url] = (_, _) => ++attempts switch
        {
            1 => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)),
            2 => throw new HttpRequestException("reset"),
            _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(good) }),
        };
        f.Delays.Clear();

        string file = await client.DownloadPackageAsync(entry);
        Assert.Equal(good, File.ReadAllBytes(file));
        Assert.Equal(3, attempts);
        Assert.Equal([TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(1000)], f.Delays);

        // 다 실패하면 마지막 까닭으로 끝난다.
        attempts = 0;
        f.Handler.Routes[entry.Package.Url] = (_, _) => { attempts++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway)); };
        var ex = await Assert.ThrowsAsync<RemoteAssetException>(() => client.DownloadPackageAsync(entry));
        Assert.Equal((RemoteIssueCode.HttpStatus, "502", 3), (ex.Code, ex.Detail, attempts));

        attempts = 0;
        f.Handler.Routes[entry.Package.Url] = (_, _) => { attempts++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)); };
        Assert.Equal(RemoteIssueCode.HttpStatus, (await Assert.ThrowsAsync<RemoteAssetException>(() => client.DownloadPackageAsync(entry))).Code);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task Download_Cancel_StopsImmediatelyWithoutRetry_TimeoutIsRetried()
    {
        using var f = new Fixture();
        f.Submit(Pack());
        f.Publish();
        var client = f.Client(new RemoteClientOptions { PackageTimeout = TimeSpan.FromMilliseconds(50) });
        var entry = (await client.FetchCatalogAsync()).Packages[0];
        var started = new TaskCompletionSource();
        int attempts = 0;
        f.Handler.Routes[entry.Package.Url] = async (_, token) =>
        {
            Interlocked.Increment(ref attempts);
            started.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException();
        };
        f.Delays.Clear();

        var timeout = await Assert.ThrowsAsync<RemoteAssetException>(() => client.DownloadPackageAsync(entry));
        Assert.Equal((RemoteIssueCode.Timeout, 3, 2), (timeout.Code, attempts, f.Delays.Count));

        attempts = 0;
        started = new TaskCompletionSource();
        var slow = f.Client(new RemoteClientOptions { PackageTimeout = TimeSpan.FromMinutes(5) });
        using var cancel = new CancellationTokenSource();
        var download = slow.DownloadPackageAsync(entry, null, cancel.Token);
        await started.Task;
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => download);
        Assert.Equal(1, attempts);
        Assert.False(Directory.Exists(slow.DownloadDirectory) && Directory.EnumerateFileSystemEntries(slow.DownloadDirectory).Any());
    }

    [Fact]
    public async Task Download_OverSizeLimit_IsRefusedBeforeRequest()
    {
        using var f = new Fixture();
        var entry = Entry() with { Package = new RemoteFile(Site + "packages/a.chickxel-asset", AssetPackageLimits.Default.MaxPackageBytes + 1, new string('a', 64)) };
        var ex = await Assert.ThrowsAsync<RemoteAssetException>(() => f.Client().DownloadPackageAsync(entry));
        Assert.Equal(RemoteIssueCode.TooLarge, ex.Code);
        Assert.Empty(f.Handler.Calls);
    }

    // ───────────── client: 미리보기 cache ─────────────

    [Fact]
    public async Task Preview_IsVerifiedCachedAndTrimmedBySize()
    {
        using var f = new Fixture();
        f.Submit(Pack());
        f.Submit(Pack(id: "author.second", name: "Second", version: "1.1.0"), "author.second");
        f.Publish();
        var entries = (await f.Client().FetchCatalogAsync()).Packages;
        long one = entries[0].Preview!.Size;
        var client = f.Client(new RemoteClientOptions { PreviewCacheBytes = Math.Max(one, entries[1].Preview!.Size) });

        byte[] first = (await client.GetPreviewAsync(entries[0]))!;
        Assert.Equal(entries[0].Preview!.Sha256, AssetPackageWriter.Hash(first));
        int calls = f.Handler.Calls.Count;
        Assert.Equal(first, await client.GetPreviewAsync(entries[0]));
        Assert.Equal(calls, f.Handler.Calls.Count); // cache에서

        // 두 번째 미리보기를 넣으면 한도를 넘어 오래된 첫 미리보기가 빠진다.
        File.SetLastWriteTimeUtc(Path.Combine(client.PreviewDirectory, entries[0].Preview!.Sha256 + ".png"), DateTime.UtcNow.AddMinutes(-5));
        Assert.NotNull(await client.GetPreviewAsync(entries[1]));
        Assert.Equal([entries[1].Preview!.Sha256 + ".png"], Directory.GetFiles(client.PreviewDirectory).Select(p => Path.GetFileName(p)).ToArray());

        // 내용이 다른 미리보기는 버린다(null, cache에 남지 않음).
        f.Handler.Serve(entries[0].Preview!.Url, new byte[one]);
        Assert.Null(await client.GetPreviewAsync(entries[0]));
        Assert.False(File.Exists(Path.Combine(client.PreviewDirectory, entries[0].Preview!.Sha256 + ".png")));
    }

    // ───────────── client: 쪽마다 받기 · 새로 올라온 데까지만 받기 ─────────────

    private static RemoteCatalogEntry Listed(string id, string version = "1.0.0")
        => Entry() with { Id = id, Version = version, Package = new RemoteFile($"packages/{id}-{version}.chickxel-asset", 10, new string('a', 64)), Preview = null };

    /// <summary>목록(최근에 올린 차례)을 쪽마다 <paramref name="pageSize"/>개씩 가짜 사이트에 낸다(앞서 낸 쪽은 치움).</summary>
    private static void ServeList(Fixture f, int pageSize, params RemoteCatalogEntry[] entries)
    {
        f.Handler.Routes.Clear();
        int pages = Math.Max(1, (entries.Length + pageSize - 1) / pageSize);
        for (int p = 1; p <= pages; p++)
            f.Handler.Serve(Site + RemoteCatalogFormat.PageName(p), PageBytes(RemoteCatalogFormat.Write(new RemoteCatalogPage(p, pages, entries.Length,
                p < pages ? RemoteCatalogFormat.PageName(p + 1) : null, entries.Skip((p - 1) * pageSize).Take(pageSize).ToList()))));
    }

    private static string[] Versions(RemoteCatalogSnapshot snapshot) => [.. snapshot.Packages.Select(p => $"{p.Id}@{p.Version}")];

    [Fact]
    public async Task FetchCatalog_WithACachedList_ReadsOnlyUntilAKnownVersion_AndPutsNewOnesInFront()
    {
        using var f = new Fixture();
        ServeList(f, 2, Listed("a.one"), Listed("a.two"), Listed("a.three"));
        var first = await f.Client().FetchCatalogAsync();
        Assert.Equal(["a.one@1.0.0", "a.two@1.0.0", "a.three@1.0.0"], Versions(first));
        Assert.Equal([Site + "index.json", Site + "index-2.json"], f.Handler.Calls); // 받아 둔 것이 없으면 모든 쪽

        // 바뀐 것이 없으면 첫 쪽 하나만(맨 위가 이미 아는 버전)
        f.Handler.Calls.Clear();
        var same = await f.Client().FetchCatalogAsync();
        Assert.Equal([Site + "index.json"], f.Handler.Calls);
        Assert.Equal(Versions(first), Versions(same));
        Assert.False(same.FromCache);

        // 새 패키지와 새 버전은 목록 맨 위에 온다: 아는 버전을 만날 때까지만 받아 앞에 합친다
        ServeList(f, 2, Listed("a.new"), Listed("a.three", "1.1.0"), Listed("a.one"), Listed("a.two"));
        f.Handler.Calls.Clear();
        var changed = await f.Client().FetchCatalogAsync();
        Assert.Null(changed.Error);
        Assert.Equal([Site + "index.json", Site + "index-2.json"], f.Handler.Calls);
        Assert.Equal(["a.new@1.0.0", "a.three@1.1.0", "a.one@1.0.0", "a.two@1.0.0"], Versions(changed));
        Assert.Equal(Versions(changed), Versions(f.Client().LoadCache()!));

        // 지워진 패키지(a.two)는 새로 올라온 데까지만 받는 동안은 남고, 모든 쪽을 다시 받을 때(FullSyncEvery) 빠진다
        ServeList(f, 2, Listed("a.new"), Listed("a.three", "1.1.0"), Listed("a.one"));
        Assert.Contains("a.two@1.0.0", Versions(await f.Client().FetchCatalogAsync()));
        var full = await f.Client(new RemoteClientOptions { CatalogReuse = TimeSpan.Zero, FullSyncEvery = TimeSpan.Zero }).FetchCatalogAsync();
        Assert.Equal(["a.new@1.0.0", "a.three@1.1.0", "a.one@1.0.0"], Versions(full));
    }

    [Fact]
    public async Task FetchCatalog_ReusesAFreshList_SharesOneRequest_AndOnlyTheCallersCancelThrows()
    {
        using var f = new Fixture();
        ServeList(f, 2, Listed("a.one"));
        var client = f.Client(new RemoteClientOptions { CatalogReuse = TimeSpan.FromMinutes(5) });
        var both = await Task.WhenAll(client.FetchCatalogAsync(), client.FetchCatalogAsync());
        Assert.Same(both[0], both[1]);
        Assert.Same(both[0], await client.FetchCatalogAsync());
        Assert.Equal([Site + "index.json"], f.Handler.Calls); // 여러 화면이 잇달아 불러도 요청 한 번

        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => f.Client().FetchCatalogAsync(cancel.Token));

        // 받지 못한 결과는 기억하지 않는다(다음에 다시 받는다)
        var offline = f.Client(new RemoteClientOptions { CatalogReuse = TimeSpan.FromMinutes(5) });
        f.Handler.Routes.Clear();
        Assert.NotNull((await offline.FetchCatalogAsync()).Error);
        ServeList(f, 2, Listed("a.two"), Listed("a.one"));
        Assert.Equal(["a.two@1.0.0", "a.one@1.0.0"], Versions(await offline.FetchCatalogAsync()));
    }

    [Fact]
    public async Task FetchPage_AsksOnePageWithTheQuery_ResolvesUrls_AndReadsTheKindsTags()
    {
        using var f = new Fixture();
        var query = new RemoteCatalogQuery { Kinds = [AssetKinds.Brush, AssetKinds.BrushTip], Search = "  soft ink ", Tag = "ink" };
        Assert.Equal("?kind=brush%2Cbrush-tip&q=soft%20ink&tag=ink", query.ToQueryString());
        Assert.Equal("", RemoteCatalogQuery.All.ToQueryString());
        Assert.Equal("?q=" + new string('x', RemoteCatalogQuery.MaxSearchLength), new RemoteCatalogQuery { Search = new string('x', 300) }.ToQueryString());

        string second = Site + "index-2.json" + query.ToQueryString();
        var page = new RemoteCatalogPage(2, 3, 120, "index-3.json" + query.ToQueryString(), [Listed("a.one")]) { Tags = ["ink", "soft"] };
        f.Handler.Serve(second, PageBytes(RemoteCatalogFormat.Write(page)));
        var read = await f.Client().FetchPageAsync(query, 2);
        Assert.Equal((2, 3, 120), (read.Page, read.PageCount, read.TotalCount));
        Assert.Equal(Site + "index-3.json" + query.ToQueryString(), read.Next);
        Assert.Equal(["ink", "soft"], read.Tags);
        Assert.Equal(Site + "packages/a.one-1.0.0.chickxel-asset", Assert.Single(read.Packages).Package.Url);
        Assert.Equal([second], f.Handler.Calls);                 // 그 쪽 하나만 받는다
        Assert.False(File.Exists(f.Client().CachePath));         // 받아 둔 목록(cache)은 건드리지 않는다

        // 물은 쪽과 다른 쪽이 오면 틀린 목록, 끝을 넘은 쪽은 404
        f.Handler.Serve(Site + "index-3.json", PageBytes(RemoteCatalogFormat.Write(page)));
        Assert.Equal(RemoteIssueCode.InvalidIndex, (await Assert.ThrowsAsync<RemoteAssetException>(() => f.Client().FetchPageAsync(RemoteCatalogQuery.All, 3))).Code);
        Assert.Equal(RemoteIssueCode.HttpStatus, (await Assert.ThrowsAsync<RemoteAssetException>(() => f.Client().FetchPageAsync(RemoteCatalogQuery.All, 4))).Code);

        // 패키지 하나를 ID로: 있으면 그 줄, 목록에 없거나 틀린 ID면 null(틀린 ID는 묻지도 않음)
        f.Handler.Serve(Site + "index.json?ids=a.one", PageBytes(OnePage(Listed("a.one"))));
        f.Handler.Serve(Site + "index.json?ids=a.gone", PageBytes(OnePage()));
        Assert.Equal("a.one", (await f.Client().FindPackageAsync("a.one"))!.Id);
        Assert.Null(await f.Client().FindPackageAsync("a.gone"));
        int calls = f.Handler.Calls.Count;
        Assert.Null(await f.Client().FindPackageAsync("Not A Package Id"));
        Assert.Equal(calls, f.Handler.Calls.Count);
    }

    /// <summary>바로 부르는 IProgress(Progress&lt;T&gt;는 동기화 문맥으로 미뤄 순서를 볼 수 없음).</summary>
    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
