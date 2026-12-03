using System.Globalization;
using System.IO.Enumeration;
using System.Text.Json.Nodes;
using Chickxel.Core.IO;
using Chickxel.Core.Model;
using Chickxel.App.Localization;

namespace Chickxel.App.Ai;

/// <summary>
/// 열린 폴더 그림 도구: 파일 브라우저의 맨 위 폴더(<see cref="IAiHost.RootFolder"/>) 아래 프로젝트·그림을 찾아보고, 열지 않고 본다(사용자 그림과 그림체를 맞추려고).
/// 파일을 바꾸지 않으며 맨 위 폴더 밖의 경로는 읽지 않는다(링크로 밖을 가리켜도). 디스크 읽기는 작업 스레드에서 한다(<see cref="CallAsync"/>).
/// </summary>
public sealed partial class PixelTools
{
    private const string ListFolderTool = "list_folder_images";
    private const string GetFolderImageTool = "get_folder_image";
    /// <summary>폴더에서 살펴볼 파일 수 상한(아주 큰 폴더에서 오래 걸리지 않게).</summary>
    private const int MaxFolderScan = 20000;
    /// <summary>get_folder_image가 푸는 최대 프레임 수.</summary>
    private const int MaxFolderFrames = 64;
    /// <summary>링크(심볼릭 링크·정션)를 따라가는 횟수 상한(서로 가리키는 링크에서 멈추게).</summary>
    private const int MaxLinkHops = 40;

    private static IEnumerable<JsonObject> FolderToolDefinitions()
    {
        yield return Tool(ListFolderTool,
            "List the user's own drawings in the folder open in Chickxel's file browser (the top folder and all its subfolders): .chickxel projects and images " +
            "(PNG, GIF, WebP, JPG, ...). Use it to find existing art and keep new drawings consistent with it (scale, outline, palette, shading, proportions). " +
            "Returns JSON: root, files [{path (relative to root, use it with get_folder_image), kind (project/image), bytes, modified}], newest first, or best matches " +
            "first when `query` is given (words matched against folder and file names). Read-only.",
            new JsonObject
            {
                ["query"] = Str("Words to look for in folder and file names (any language, e.g. \"slime\", \"hero walk\", \"나무\"). Omit to list the newest drawings."),
                ["folder"] = Str("Only this subfolder (relative to the root)."),
                ["limit"] = Int("Maximum number of files (default 30).", 1, 200),
            });
        yield return Tool(GetFolderImageTool,
            "Look at one drawing from list_folder_images without opening it in the editor. as=\"image\" (default) returns it enlarged with nearest neighbor over a " +
            "light checkerboard that is NOT part of the image; with several frames and no `frame`, the frames are drawn side by side in one strip. as=\"pixels\" " +
            "returns the exact pixels of one frame in the get_pixels/draw_pixels text format (at most 128x128). Projects show the visible composite. Read-only.",
            new JsonObject
            {
                ["path"] = Str("File path relative to the root (from list_folder_images)."),
                ["frame"] = Int("Frame index (default: all frames as a strip for as=image, frame 0 for as=pixels).", 0),
                ["as"] = Enum("Output form (default image).", "image", "pixels"),
                ["scale"] = Int("Integer zoom for as=image. Default: the largest factor <= 16 that keeps the long side <= 512 px.", 1, 16),
            },
            "path");
    }

    /// <summary>맨 위 폴더(<see cref="IAiHost.RootFolder"/>를 UI 스레드에서 읽은 값)의 전체 경로. 없거나 사라졌으면 도구 오류.</summary>
    private static string FolderRoot(string? root)
        => root is not null && Directory.Exists(root) ? Path.GetFullPath(root) : throw new ToolError(UiStrings.AiFolder_NoRoot);

    /// <summary>
    /// 맨 위 폴더 기준 상대 경로를 전체 경로로(맨 위 폴더 밖이면 도구 오류). 글자로 본 경로와, 링크를 끝까지 따라간 실제 경로(<see cref="RealPath"/>)가
    /// 모두 맨 위 폴더(실제 경로는 맨 위 폴더의 실제 경로) 안이어야 한다 — 폴더 안의 링크로 밖을 읽지 않게.
    /// </summary>
    private static string InsideRoot(string root, string relative)
    {
        string full;
        try { full = Path.GetFullPath(Path.Combine(root, relative.Trim())); }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { throw new ToolError(UiStrings.FormatAiFolder_Outside(path: relative)); }
        if (!IsUnder(root, full) || RealPath(root) is not { } realRoot || RealPath(full) is not { } real || !IsUnder(realRoot, real))
            throw new ToolError(UiStrings.FormatAiFolder_Outside(path: relative));
        return full;
    }

    /// <summary><paramref name="path"/>가 <paramref name="root"/> 자신이거나 그 아래인지(글자로만 견줌).</summary>
    private static bool IsUnder(string root, string path)
    {
        var rel = Path.GetRelativePath(root, path);
        return rel != ".." && !rel.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathRooted(rel);
    }

    /// <summary>
    /// 링크(심볼릭 링크·정션)를 모두 따라간 실제 경로(OS가 여는 곳): 앞에서부터 한 단계씩 보며 링크면 그 대상으로 바꾼다
    /// (상대 대상은 링크가 든 폴더 기준, ".."는 그때까지 따라간 실제 폴더의 부모). 없는 단계는 글자 그대로 잇는다.
    /// 링크가 <see cref="MaxLinkHops"/>번 넘게 이어지면(순환) null.
    /// </summary>
    private static string? RealPath(string path)
    {
        var full = Path.GetFullPath(path);
        var real = Path.GetPathRoot(full)!;
        var rest = new Stack<string>();
        PushParts(rest, full[real.Length..]);
        int hops = 0;
        while (rest.TryPop(out var part))
        {
            if (part == ".") continue;
            if (part == "..")
            {
                real = Path.GetDirectoryName(real) ?? real;
                continue;
            }
            var next = Path.Combine(real, part);
            if (LinkTarget(next) is not { } target)
            {
                real = next;
                continue;
            }
            if (++hops > MaxLinkHops) return null;
            if (Path.IsPathRooted(target))
            {
                // 절대 대상: 그 뿌리부터 다시 따라간다.
                real = Path.GetPathRoot(Path.GetFullPath(target, real))!;
                target = target[Path.GetPathRoot(target)!.Length..];
            }
            PushParts(rest, target);
        }
        return real;
    }

    /// <summary>경로 조각을 앞 조각이 맨 위에 오게 쌓는다.</summary>
    private static void PushParts(Stack<string> rest, string path)
    {
        var parts = path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        for (int i = parts.Length - 1; i >= 0; i--) rest.Push(parts[i]);
    }

    /// <summary>링크(심볼릭 링크·정션)면 적힌 대상, 아니거나 읽을 수 없으면 null.</summary>
    private static string? LinkTarget(string path)
    {
        try { return new FileInfo(path).LinkTarget; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>폴더 항목이 링크(심볼릭 링크·정션)인지. 클라우드 파일 같은 다른 재분석 지점은 링크가 아니다.</summary>
    private static bool IsLink(ref FileSystemEntry e)
        => (e.Attributes & FileAttributes.ReparsePoint) != 0 && LinkTarget(e.ToFullPath()) is not null;

    private static string RelativeId(string root, string full) => Path.GetRelativePath(root, full).Replace('\\', '/');

    /// <summary>폴더 그림으로 보는 파일: 프로젝트와 ffmpeg 없이 푸는 그림.</summary>
    private static string? FolderKind(string path)
        => SpriteProject.IsProjectFile(path) ? "project" : MediaFormats.IsRaster(path) ? "image" : null;

    /// <summary>list_folder_images: 맨 위 폴더 경로만 UI 스레드에서 읽고, 폴더 훑기는 작업 스레드에서.</summary>
    private Task<JsonObject> ListFolderImagesAsync(JsonObject? a)
    {
        var root = _host.RootFolder;
        return Task.Run(() => ListFolderImages(root, a));
    }

    /// <summary>
    /// 폴더 아래 그림 목록(작업 스레드). 링크 폴더(심볼릭 링크·정션)로는 내려가지 않고(안을 가리키면 제 경로로 이미 훑고, 밖은 읽지 않으며, 순환도 막음),
    /// 링크 파일은 실제 대상이 맨 위 폴더 안일 때만 넣는다. 점으로 시작하는 폴더(.git 등)는 결과에서 빠지므로 들어가지 않는다.
    /// </summary>
    private static JsonObject ListFolderImages(string? rootFolder, JsonObject? a)
    {
        var root = FolderRoot(rootFolder);
        var start = OptString(a, "folder") is { Length: > 0 } sub ? InsideRoot(root, sub) : root;
        if (!Directory.Exists(start)) throw new ToolError(UiStrings.FormatAiFolder_NotFound(path: OptString(a, "folder") ?? ""));
        int limit = OptInt(a, "limit", 1, 200) ?? 30;
        var words = (OptString(a, "query") ?? "").ToLowerInvariant()
            .Split([' ', ',', '_', '-', '/', '\\'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        };
        var realRoot = RealPath(root);
        var entries = new FileSystemEnumerable<string>(start, (ref FileSystemEntry e) => e.ToFullPath(), options)
        {
            ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory
                && (!IsLink(ref e) || realRoot is not null && File.Exists(e.ToFullPath()) && RealPath(e.ToFullPath()) is { } real && IsUnder(realRoot, real)),
            ShouldRecursePredicate = (ref FileSystemEntry e) => e.FileName is not ['.', ..] && !IsLink(ref e),
        };
        var found = new List<(string Path, string Kind, long Bytes, DateTime Modified, int Score)>();
        int scanned = 0;
        bool truncated = false;
        try
        {
            foreach (var path in entries)
            {
                if (++scanned > MaxFolderScan)
                {
                    truncated = true;
                    break;
                }
                if (FolderKind(path) is not { } kind) continue;
                var id = RelativeId(root, path);
                if (id.Split('/').Any(part => part.StartsWith('.'))) continue;
                int score = 0;
                if (words.Length > 0)
                {
                    var lower = id.ToLowerInvariant();
                    score = words.Count(w => lower.Contains(w, StringComparison.Ordinal));
                    if (score == 0) continue;
                }
                var info = new FileInfo(path);
                found.Add((id, kind, info.Length, info.LastWriteTimeUtc, score));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ToolError(UiStrings.FormatAiFolder_ReadFailed(path: RelativeId(root, start), message: e.Message));
        }
        var files = new JsonArray();
        foreach (var f in found.OrderByDescending(f => f.Score).ThenByDescending(f => f.Modified).Take(limit))
            files.Add(new JsonObject
            {
                ["path"] = f.Path, ["kind"] = f.Kind, ["bytes"] = f.Bytes,
                ["modified"] = f.Modified.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            });
        var result = new JsonObject { ["root"] = root, ["files"] = files, ["matched"] = found.Count };
        if (truncated) result["note"] = $"The folder is large; only the first {MaxFolderScan} files were searched. Narrow it with `folder`.";
        else if (found.Count == 0) result["note"] = words.Length > 0 ? "Nothing matched. Try other words or omit `query`." : "No drawings in this folder.";
        return TextResult(result.ToJsonString(JsonOptions));
    }

    /// <summary>get_folder_image: 맨 위 폴더 경로만 UI 스레드에서 읽고, 파일 읽기·합성·PNG 만들기는 작업 스레드에서.</summary>
    private Task<JsonObject> GetFolderImageAsync(JsonObject? a)
    {
        var root = _host.RootFolder;
        return Task.Run(() => GetFolderImage(root, a));
    }

    private static JsonObject GetFolderImage(string? rootFolder, JsonObject? a)
    {
        var root = FolderRoot(rootFolder);
        var relative = ReqString(a, "path");
        var path = InsideRoot(root, relative);
        if (!File.Exists(path) || FolderKind(path) is not { } kind) throw new ToolError(UiStrings.FormatAiFolder_NotFound(path: relative));
        try
        {
            IReadOnlyList<PixelImage> images;
            IReadOnlyList<int> durations;
            int width, height;
            if (kind == "project")
            {
                var p = ProjectIO.Load(path, App.PathCipher);
                int count = Math.Min(p.Frames.Count, MaxFolderFrames);
                // 프레임은 보일 때 합성한다(frame을 고르거나 as=pixels면 그 한 프레임만).
                images = new LazyFrames(count, i => p.Flatten(i));
                durations = [.. p.Frames.Take(count).Select(f => f.DurationMs)];
                (width, height) = (p.Width, p.Height);
            }
            else
            {
                var decoded = ImageUtil.DecodeFrames(path, MaxFolderFrames) ?? throw new InvalidDataException(Path.GetFileName(path));
                (images, durations) = decoded;
                (width, height) = images.Count > 0 ? (images[0].Width, images[0].Height) : (0, 0);
            }
            if (images.Count == 0) throw new ToolError(UiStrings.FormatAiFolder_Empty(path: relative));
            var info = new JsonObject { ["path"] = RelativeId(root, path), ["kind"] = kind, ["width"] = width, ["height"] = height };
            return FramesView(images, durations, info, a);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException
                                      or NotSupportedException or ArgumentException or InvalidOperationException or FormatException)
        {
            throw new ToolError(UiStrings.FormatAiFolder_ReadFailed(path: relative, message: e.Message));
        }
    }

    /// <summary>처음 볼 때 만들어 두는 프레임 목록(<see cref="FramesView"/>가 쓰는 프레임만 합성하게).</summary>
    private sealed class LazyFrames(int count, Func<int, PixelImage> make) : IReadOnlyList<PixelImage>
    {
        private readonly PixelImage?[] _frames = new PixelImage?[count];
        public int Count => count;
        public PixelImage this[int index] => _frames[index] ??= make(index);

        public IEnumerator<PixelImage> GetEnumerator()
        {
            for (int i = 0; i < count; i++) yield return this[i];
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
