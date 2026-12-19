using Avalonia.Platform.Storage;

namespace Chickxel.App;

/// <summary>
/// 모바일 파일 주고받기: OS 문서 고르기(Android SAF)가 주는 파일은 경로가 없어서, 연 파일은 앱 안으로 복사해 그 경로를 쓰고,
/// 저장할 파일은 앱 안 임시 경로에 쓰게 한 뒤 다 써지면(크기·시각이 멈추고 쓰는 곳이 없으면) 고른 곳으로 복사한다.
/// 저장 경로를 기억해 다시 저장하는 문서도 바뀔 때마다 다시 복사한다(앱이 켜져 있는 동안).
/// </summary>
public static class MobileFiles
{
    /// <summary>앱 문서 폴더(파일 탐색기의 처음 폴더·폴더 고르기 대신) — 실행 프로젝트가 기기의 앱 전용 폴더로 정한다.</summary>
    public static string DocumentsFolder { get; set; } = Path.Combine(Platform.AppFolder, "Documents");

    private static string ImportsFolder => Path.Combine(Platform.AppFolder, "Imports");
    private static string ExportsFolder => Path.Combine(Platform.AppFolder, "Exports");

    private sealed class PendingExport(string path, IStorageFile target)
    {
        public readonly string Path = path;
        public readonly IStorageFile Target = target;
        /// <summary>지난 확인 때 본 (크기, 고친 시각) — 두 번 같으면 다 쓴 것으로 본다.</summary>
        public (long, DateTime)? Seen;
        public (long, DateTime)? Copied;
        public bool Copying;
    }

    private static readonly List<PendingExport> Exports = [];
    private static DispatcherTimer? _timer;

    /// <summary>켤 때: 지난번에 복사해 온 파일과 임시 저장 파일을 지운다.</summary>
    internal static void CleanUp()
    {
        foreach (var dir in new[] { ImportsFolder, ExportsFolder })
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
            catch (IOException)
            {
                // 다음에 지운다.
            }
        }
        Directory.CreateDirectory(DocumentsFolder);
    }

    /// <summary>연 파일의 앱 안 경로(경로가 있는 파일이면 그대로, 아니면 복사). 읽지 못하면 null.</summary>
    internal static string? Import(IStorageFile file)
    {
        if (file.TryGetLocalPath() is { } local && File.Exists(local)) return local;
        var path = Path.Combine(NewFolder(ImportsFolder), SafeName(file.Name));
        try
        {
            using var src = Ui.Wait(file.OpenReadAsync());
            using var dst = File.Create(path);
            src.CopyTo(dst);
            return path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>저장할 앱 안 경로(확장자가 없으면 붙임). 그 파일이 다 써질 때마다 <paramref name="target"/>으로 복사한다.</summary>
    internal static string Export(IStorageFile target, string defaultExtension)
    {
        var name = SafeName(target.Name);
        if (Path.GetExtension(name).Length == 0 && defaultExtension.Length > 0) name += "." + defaultExtension.TrimStart('.');
        var path = Path.Combine(NewFolder(ExportsFolder), name);
        Exports.Add(new PendingExport(path, target));
        _timer ??= new DispatcherTimer(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Check());
        _timer.Start();
        return path;
    }

    /// <summary>고른 폴더의 경로: 경로가 없는 OS 문서 폴더면 앱 문서 폴더.</summary>
    internal static string FolderPath(IStorageFolder folder)
        => folder.TryGetLocalPath() is { } local && Directory.Exists(local) ? local : DocumentsFolder;

    private static void Check()
    {
        foreach (var e in Exports)
        {
            if (e.Copying) continue;
            var info = new FileInfo(e.Path);
            if (!info.Exists) continue;
            var now = (info.Length, info.LastWriteTimeUtc);
            if (now == e.Copied) continue;
            if (now != e.Seen)
            {
                e.Seen = now;
                continue;
            }
            _ = CopyAsync(e, now);
        }
    }

    private static async Task CopyAsync(PendingExport e, (long, DateTime) stamp)
    {
        e.Copying = true;
        try
        {
            // 아직 쓰는 중이면(다른 곳이 열어 둠) 다음 확인 때 다시
            await using var src = new FileStream(e.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using var dst = await e.Target.OpenWriteAsync();
            await src.CopyToAsync(dst);
            if (dst.CanSeek) dst.SetLength(dst.Position);
            e.Copied = stamp;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            e.Seen = null;
        }
        finally
        {
            e.Copying = false;
        }
    }

    private static string NewFolder(string root)
    {
        var dir = Path.Combine(root, Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>파일 이름으로 못 쓰는 글자를 바꾼다(문서 저장소 이름은 아무 글자나 올 수 있음).</summary>
    private static string SafeName(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var safe = new string([.. name.Select(c => Array.IndexOf(bad, c) >= 0 ? '_' : c)]).Trim();
        return safe.Length == 0 ? "file" : Chickxel.Core.IO.FileNames.Nfc(safe);
    }
}
