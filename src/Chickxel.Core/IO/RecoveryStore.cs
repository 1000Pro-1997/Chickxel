using System.IO.Compression;
using System.Text.Json;
using Chickxel.Core.Model;

namespace Chickxel.Core.IO;

/// <summary>복구 저장 한 건의 정보(<c>&lt;id&gt;.json</c> — 프로젝트 사본 <c>&lt;id&gt;.chickxel</c> 옆에 둔다).</summary>
/// <param name="Title">보일 이름(탭 제목). 모르면 빈 문자열.</param>
/// <param name="TempTitle">저장한 적 없는 문서에 붙였던 임시 제목(없었으면 null).</param>
/// <param name="OriginalPath">그 문서가 가리키던 파일: 열어 온 그림·영상, 비상 저장이면 프로젝트 파일. 없으면 null.</param>
/// <param name="SavedUtc">사본을 쓴 때.</param>
/// <param name="KeptUtc">보관함에 들어온 때(열린 문서의 사본이면 null).</param>
/// <param name="Crashed">앱이 갑자기 꺼져 남은 사본인지(저장하지 않고 닫은 것이 아니라).</param>
public sealed record RecoveryInfo(string Title, string? TempTitle, string? OriginalPath, DateTime SavedUtc, int Width, int Height, int Frames, int Layers,
    DateTime? KeptUtc = null, bool Crashed = false);

/// <summary>복구 저장 한 건: id, 프로젝트 사본 파일, 정보, 사본 크기(바이트).</summary>
public sealed record RecoveryEntry(string Id, string FilePath, RecoveryInfo Info, long Bytes);

/// <summary>
/// 저장한 적 없는 문서의 복구 저장 보관소(<c>&lt;앱 설정 폴더&gt;/Chickxel/Recovery</c>). 사본은 보통 <c>.chickxel</c> 파일 + 정보 JSON 한 쌍이다.
/// <list type="bullet">
/// <item><c>Sessions/&lt;실행&gt;/</c>: 실행 중인 앱이 열어 둔 문서의 사본. 실행마다 <c>Sessions/&lt;실행&gt;.lock</c>을 연 채로 쥐고 있어(다른 실행이 열 수 없음)
/// 살아 있는 실행의 사본은 아무도 가져가지 않는다. 깨끗이 끝나면 폴더째 지운다(<see cref="EndSession"/>).</item>
/// <item><c>Kept/</c>: 보관함 — 저장하지 않고 닫은 문서의 사본(<see cref="Keep"/>)과 갑자기 꺼진 실행이 남긴 사본(<see cref="ClaimCrashed"/>).
/// 되살리면 이 실행의 사본으로 옮기고(<see cref="Adopt"/>), 보관 기간이 지나면 지운다(<see cref="Purge"/>).</item>
/// </list>
/// 옮기기는 같은 볼륨 안의 이름 바꾸기라 두 실행이 같은 사본을 함께 가져가지 못한다.
/// </summary>
public sealed class RecoveryStore(string root) : IDisposable
{
    /// <summary>보관함 사본의 기본 보관 기간(일).</summary>
    public const int DefaultKeepDays = 7;

    private const string InfoExtension = ".json", LockExtension = ".lock", TempExtension = ".tmp";
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private readonly object _gate = new();
    private FileStream? _lock;
    private string? _session;
    private bool _ended;
    private long _tickets;
    /// <summary>사본마다 마지막으로 바꿔치기한 쓰기의 차례(<see cref="Write"/>).</summary>
    private readonly Dictionary<string, long> _committed = new();

    public string Root { get; } = root;

    private string Sessions => Path.Combine(Root, "Sessions");
    private string KeptFolder => Path.Combine(Root, "Kept");

    /// <summary>새 사본 id.</summary>
    public static string NewId() => Guid.NewGuid().ToString("N");

    private static FileStream OpenLock(string path, FileMode mode)
        => new(path, mode, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);

    /// <summary>이 실행의 세션 폴더(처음 쓸 때 만든다). <see cref="_gate"/> 안에서 부른다.</summary>
    private string EnsureSession()
    {
        if (_session is null)
        {
            Directory.CreateDirectory(Sessions);
            var name = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}";
            // 잠금을 먼저 쥐고 폴더를 만든다 — 폴더가 보이는 살아 있는 실행은 늘 잠금을 쥐고 있다(ClaimCrashed가 가져가지 않게).
            _lock = OpenLock(Path.Combine(Sessions, name + LockExtension), FileMode.CreateNew);
            _session = Path.Combine(Sessions, name);
        }
        Directory.CreateDirectory(_session);
        return _session;
    }

    /// <summary>
    /// 열린 문서의 사본을 쓴다(임시 파일에 다 쓰고 디스크까지 내려 쓴 뒤, 정보를 쓰고 사본을 바꿔치기). 여러 스레드에서 불러도 되고, 먼저 시작한 쓰기가
    /// 나중에 끝나도 뒤에 시작한 쓰기를 덮지 않는다(비상 저장이 쓰는 중인 사본을 앞지를 때). 끝난 세션에는 쓰지 않는다. 썼으면 true.
    /// </summary>
    /// <param name="write">프로젝트 파일 내용을 스트림에 쓴다(<see cref="ProjectIO.Save(SpriteProject, Stream, LocalPathCipher?)"/>).</param>
    public bool Write(string id, RecoveryInfo info, Action<Stream> write)
    {
        long ticket;
        string dir;
        lock (_gate)
        {
            if (_ended) return false;
            dir = EnsureSession();
            ticket = ++_tickets;
        }
        var temp = Path.Combine(dir, $"{id}.{ticket}{TempExtension}");
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            lock (_gate)
            {
                if (_ended || _committed.TryGetValue(id, out var last) && last > ticket) return false;
                // 정보를 먼저 쓴다 — 그 사이에 꺼져도 사본이 정보 없이 남지 않는다(사본 없는 정보는 항목이 아니다).
                WriteInfo(dir, id, info with { KeptUtc = null, Crashed = false });
                FileReplace.Commit(temp, Path.Combine(dir, id + SpriteProject.FileExtension));
                _committed[id] = ticket;
                return true;
            }
        }
        finally
        {
            TryDelete(temp);
        }
    }

    /// <summary>열린 문서의 사본을 지운다(저장했거나 고친 것이 없어졌다).</summary>
    public void Remove(string id)
    {
        lock (_gate)
        {
            _committed.Remove(id);
            if (_session is null) return;
            // 정보를 먼저 지운다 — 사본만 남으면 항목이 아니다.
            TryDelete(Path.Combine(_session, id + InfoExtension));
            TryDelete(Path.Combine(_session, id + SpriteProject.FileExtension));
        }
    }

    /// <summary>열린 문서의 사본을 보관함으로 옮긴다(저장하지 않고 닫음, 되살리다 만 사본 돌려놓기). 사본이 없으면 false.</summary>
    /// <param name="keptUtc">보관 기간을 재기 시작하는 때.</param>
    public bool Keep(string id, DateTime keptUtc, bool crashed = false)
    {
        lock (_gate)
        {
            _committed.Remove(id);
            return _session is not null && MoveToKept(_session, id, keptUtc, crashed);
        }
    }

    /// <summary>
    /// 세션 폴더의 사본 한 쌍을 보관함으로 옮긴다: 보관함에 정보를 먼저 쓰고 사본을 옮긴 뒤 세션의 정보를 지운다 — 어느 순간에 꺼져도 사본은
    /// 정보와 함께 한쪽에 남는다. 세션에 정보가 없으면 사본 파일만으로 정보를 만든다. 사본이 없으면 false.
    /// </summary>
    private bool MoveToKept(string dir, string id, DateTime keptUtc, bool crashed)
    {
        string data = Path.Combine(dir, id + SpriteProject.FileExtension), infoPath = Path.Combine(dir, id + InfoExtension);
        if (!File.Exists(data)) return false;
        var info = ReadInfo(infoPath) ?? Unknown(File.GetLastWriteTimeUtc(data));
        Directory.CreateDirectory(KeptFolder);
        WriteInfo(KeptFolder, id, info with { KeptUtc = keptUtc, Crashed = crashed });
        File.Move(data, Path.Combine(KeptFolder, id + SpriteProject.FileExtension), overwrite: true);
        TryDelete(infoPath);
        return true;
    }

    /// <summary>
    /// 이 실행을 깨끗이 끝낸다: 세션 폴더(남은 사본 포함)를 지우고 잠금을 놓는다 — 다음 실행이 "갑자기 꺼짐"으로 보지 않는다.
    /// 그 뒤의 <see cref="Write"/>는 쓰지 않는다. 남길 사본은 먼저 <see cref="Keep"/>으로 옮겨 둔다.
    /// </summary>
    public void EndSession()
    {
        lock (_gate)
        {
            _ended = true;
            _committed.Clear();
            if (_session is { } dir) TryDeleteDirectory(dir);
            _session = null;
            _lock?.Dispose();
            _lock = null;
        }
    }

    /// <summary>잠금만 놓는다(사본은 그대로 — 갑자기 꺼진 것과 같은 모습). 깨끗이 끝낼 때는 <see cref="EndSession"/>.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _ended = true;
            _lock?.Dispose();
            _lock = null;
        }
    }

    /// <summary>
    /// 갑자기 꺼진 실행이 남긴 사본을 보관함으로 옮긴다(<see cref="RecoveryInfo.Crashed"/>). 살아 있는 다른 실행(잠금을 쥔 세션)의 것은 건드리지 않는다.
    /// 옮긴 사본들(없으면 빈 목록).
    /// </summary>
    public List<RecoveryEntry> ClaimCrashed(DateTime nowUtc)
    {
        var claimed = new List<RecoveryEntry>();
        string? own;
        lock (_gate) own = _session;
        foreach (var dir in Folders(Sessions))
        {
            // 이 실행의 세션은 잠금이 통하지 않는 파일 시스템에서도 건드리지 않는다.
            if (string.Equals(dir, own, StringComparison.OrdinalIgnoreCase)) continue;
            FileStream held;
            try
            {
                held = OpenLock(dir + LockExtension, FileMode.OpenOrCreate);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue; // 살아 있는 실행(이 실행 포함)
            }
            using (held)
            {
                foreach (var data in Files(dir, "*" + SpriteProject.FileExtension))
                {
                    var id = Path.GetFileNameWithoutExtension(data);
                    try
                    {
                        if (MoveToKept(dir, id, nowUtc, crashed: true) && ReadKept(id) is { } entry) claimed.Add(entry);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // 못 옮긴 사본은 그 폴더에 둔다(다음에 다시)
                    }
                }
                if (Files(dir, "*" + SpriteProject.FileExtension).Length == 0) TryDeleteDirectory(dir);
            }
        }
        // 폴더 없이 남은 잠금 파일(갑자기 꺼지면 운영체제에 따라 남는다): 열리면 주인이 없는 것이라 닫으면서 지운다.
        foreach (var lockPath in Files(Sessions, "*" + LockExtension))
        {
            if (Directory.Exists(lockPath[..^LockExtension.Length])) continue;
            try
            {
                OpenLock(lockPath, FileMode.Open).Dispose();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
        return claimed;
    }

    /// <summary>보관함의 사본(최근에 쓴 것부터). 정보가 깨진 사본은 이름 없이 보인다.</summary>
    public List<RecoveryEntry> Kept()
    {
        var list = new List<RecoveryEntry>();
        foreach (var infoPath in Files(KeptFolder, "*" + InfoExtension))
            if (ReadKept(Path.GetFileNameWithoutExtension(infoPath)) is { } entry) list.Add(entry);
        list.Sort((a, b) => b.Info.SavedUtc.CompareTo(a.Info.SavedUtc));
        return list;
    }

    /// <summary>정보 파일이 있는 보관함 사본. 정보를 읽지 못하면 사본 파일의 시각으로 만든다(이름 없음 — 보관 기간은 정보 파일을 쓴 때부터).</summary>
    private RecoveryEntry? ReadKept(string id)
    {
        var infoPath = Path.Combine(KeptFolder, id + InfoExtension);
        try
        {
            var file = new FileInfo(Path.Combine(KeptFolder, id + SpriteProject.FileExtension));
            if (!file.Exists || !File.Exists(infoPath)) return null;
            var info = ReadInfo(infoPath) ?? Unknown(file.LastWriteTimeUtc) with { KeptUtc = File.GetLastWriteTimeUtc(infoPath) };
            return new RecoveryEntry(id, file.FullName, info, file.Length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>정보 없이 사본만 남았을 때의 정보: 이름·크기를 모른다.</summary>
    private static RecoveryInfo Unknown(DateTime savedUtc) => new("", null, null, savedUtc, 0, 0, 0, 0);

    /// <summary>
    /// 보관함의 사본을 이 실행의 열린 문서 사본으로 가져온다(되살리기 — 돌려준 항목의 <see cref="RecoveryEntry.FilePath"/>를 읽는다).
    /// 다른 실행이 먼저 가져갔거나 지웠으면 null.
    /// </summary>
    public RecoveryEntry? Adopt(RecoveryEntry kept)
    {
        lock (_gate)
        {
            if (_ended) return null;
            var dir = EnsureSession();
            string data = Path.Combine(dir, kept.Id + SpriteProject.FileExtension), infoPath = Path.Combine(dir, kept.Id + InfoExtension);
            var info = kept.Info with { KeptUtc = null, Crashed = false };
            // 정보를 먼저 쓰고 사본을 옮긴다(옮기기 = 가져가기 — 두 실행 중 하나만 된다). 어느 순간에 꺼져도 사본은 정보와 함께 한쪽에 남는다.
            WriteInfo(dir, kept.Id, info);
            try
            {
                File.Move(kept.FilePath, data);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                TryDelete(infoPath);
                if (ex is FileNotFoundException or DirectoryNotFoundException) return null;
                throw;
            }
            TryDelete(Path.Combine(KeptFolder, kept.Id + InfoExtension));
            return new RecoveryEntry(kept.Id, data, info, kept.Bytes);
        }
    }

    /// <summary>보관함의 사본을 지운다. 지우지 못하면 예외.</summary>
    /// <exception cref="IOException">다른 프로그램이 파일을 쓰는 중.</exception>
    /// <exception cref="UnauthorizedAccessException">지울 권한이 없다.</exception>
    public void Delete(RecoveryEntry kept)
    {
        File.Delete(Path.Combine(KeptFolder, kept.Id + InfoExtension));
        File.Delete(Path.Combine(KeptFolder, kept.Id + SpriteProject.FileExtension));
    }

    /// <summary>
    /// 보관 기간(<paramref name="keepDays"/>일, 0 = 제한 없음)이 지난 보관함 사본과, 짝 없이 하루 넘게 남은 조각(옮기다 끊긴 것)을 지운다. 지운 사본 수.
    /// </summary>
    public int Purge(int keepDays, DateTime nowUtc)
    {
        // 보관 기간이 지난 사본
        int removed = 0;
        if (keepDays > 0)
        {
            foreach (var entry in Kept())
            {
                if ((entry.Info.KeptUtc ?? entry.Info.SavedUtc).AddDays(keepDays) > nowUtc) continue;
                try
                {
                    Delete(entry);
                    removed++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
        foreach (var file in Files(KeptFolder, "*"))
        {
            var pair = Path.GetExtension(file) switch
            {
                InfoExtension => Path.ChangeExtension(file, SpriteProject.FileExtension),
                SpriteProject.FileExtension => Path.ChangeExtension(file, InfoExtension),
                _ => null,
            };
            if (pair is not null && File.Exists(pair)) continue;
            try
            {
                if (File.GetLastWriteTimeUtc(file).AddDays(1) <= nowUtc) File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
        return removed;
    }

    /// <summary>폴더의 파일들. 폴더가 없거나 읽지 못하면 빈 목록(목록·정리는 되는 만큼만 한다).</summary>
    private static string[] Files(string dir, string pattern)
    {
        try
        {
            return Directory.Exists(dir) ? Directory.GetFiles(dir, pattern) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>폴더의 하위 폴더들. 폴더가 없거나 읽지 못하면 빈 목록.</summary>
    private static string[] Folders(string dir)
    {
        try
        {
            return Directory.Exists(dir) ? Directory.GetDirectories(dir) : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>사본에 든 썸네일(첫 프레임 합성 — <see cref="ProjectIO.ThumbnailEntryName"/>). 없거나 못 읽으면 null.</summary>
    public static PixelImage? ReadThumbnail(string file)
    {
        try
        {
            using var zip = ZipFile.OpenRead(file);
            if (zip.GetEntry(ProjectIO.ThumbnailEntryName) is not { } entry) return null;
            using var stream = entry.Open();
            return PngIO.Load(stream);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    private static RecoveryInfo? ReadInfo(string path)
    {
        try
        {
            if (!File.Exists(path) || JsonSerializer.Deserialize<RecoveryInfo>(File.ReadAllBytes(path), Options) is not { } info) return null;
            return info.Title is null ? info with { Title = "" } : info;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static void WriteInfo(string dir, string id, RecoveryInfo info)
        => AtomicFile.Write(Path.Combine(dir, id + InfoExtension), JsonSerializer.SerializeToUtf8Bytes(info, Options));

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void TryDeleteDirectory(string dir)
    {
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 못 지운 사본은 다음 실행이 복구 저장으로 보인다
        }
    }
}
