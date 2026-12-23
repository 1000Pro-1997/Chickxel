using System.Runtime.InteropServices;
using Chickxel.Core.Model;

namespace Chickxel.Core.Edit;

/// <summary>
/// 메모리 예산에서 밀려난 계산 결과 그림을 임시 폴더에 두었다가 다시 꺼낸다(<see cref="RenderTuning.DiskCache"/>). 무거운 효과 프레임은 다시 계산하는 데
/// 수백 ms가 들지만 이 파일(픽셀 그대로, 442²에서 약 760KB)은 1ms 안팎에 읽힌다. 꺼낸 그림은 넣은 그림과 픽셀까지 같다.
/// 폴더는 프로세스마다 따로이고(<c>%TEMP%/Chickxel/render-cache/&lt;프로세스 번호&gt;</c>), 시작할 때 끝난 프로세스의 폴더를 지운다(<see cref="DeleteStale"/>).
/// 용량이 <see cref="RenderTuning.DiskCacheMegabytes"/>를 넘으면 오래 넣은 것부터 지운다 — 지워진 토큰은 <see cref="Take"/>가 null을 돌려준다(다시 계산).
/// 여러 스레드에서 같이 쓴다.
/// </summary>
public sealed class RenderDiskCache
{
    private const int HeaderBytes = 8;

    private readonly object _lock = new();
    private readonly string _folder;
    // 넣은 차례(오래된 것 먼저)와 크기
    private readonly LinkedList<(string Token, long Bytes)> _order = new();
    private readonly Dictionary<string, LinkedListNode<(string Token, long Bytes)>> _map = new();
    private long _bytes;
    private long _next;

    public RenderDiskCache(string folder) => _folder = folder;

    /// <summary>이 앱(프로세스)이 쓰는 캐시.</summary>
    public static RenderDiskCache Shared { get; } = new(Path.Combine(Root, Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    private static string Root => Path.Combine(Path.GetTempPath(), "Chickxel", "render-cache");

    /// <summary>지금 디스크에 둔 바이트.</summary>
    public long Bytes
    {
        get { lock (_lock) return _bytes; }
    }

    /// <summary>
    /// <paramref name="image"/>를 파일로 쓰고 토큰을 돌려준다. 쓰지 못했으면(디스크 가득·권한) null — 부르는 쪽은 예전처럼 결과를 버린다.
    /// </summary>
    public string? Put(PixelImage image)
    {
        string token;
        lock (_lock) token = (++_next).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var path = PathOf(token);
        long bytes = HeaderBytes + (long)image.Pixels.Length * 4;
        try
        {
            Directory.CreateDirectory(_folder);
            using (var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
            {
                Span<byte> header = stackalloc byte[HeaderBytes];
                BitConverter.TryWriteBytes(header, image.Width);
                BitConverter.TryWriteBytes(header[4..], image.Height);
                file.Write(header);
                file.Write(MemoryMarshal.AsBytes(image.Pixels.AsSpan()));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            TryDelete(path);
            return null;
        }
        List<string>? evicted = null;
        lock (_lock)
        {
            _map[token] = _order.AddLast((token, bytes));
            _bytes += bytes;
            long cap = (long)RenderTuning.DiskCacheMegabytes << 20;
            while (_bytes > cap && _order.First is { } oldest && oldest.Value.Token != token)
            {
                RemoveNode(oldest);
                (evicted ??= []).Add(oldest.Value.Token);
            }
        }
        if (evicted is not null)
            foreach (var old in evicted) TryDelete(PathOf(old));
        return token;
    }

    /// <summary>토큰의 그림을 읽고 파일을 지운다(한 번만 꺼냄). 지워졌거나 읽지 못하면 null.</summary>
    public PixelImage? Take(string token)
    {
        lock (_lock)
        {
            if (!_map.TryGetValue(token, out var node)) return null;
            RemoveNode(node);
        }
        var path = PathOf(token);
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None, 1 << 16);
            Span<byte> header = stackalloc byte[HeaderBytes];
            file.ReadExactly(header);
            int width = BitConverter.ToInt32(header), height = BitConverter.ToInt32(header[4..]);
            if (width < 1 || height < 1 || width > PixelImage.MaxSize || height > PixelImage.MaxSize || file.Length != HeaderBytes + (long)width * height * 4)
                return null;
            var image = new PixelImage(width, height);
            file.ReadExactly(MemoryMarshal.AsBytes(image.Pixels.AsSpan()));
            return image;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            TryDelete(path);
        }
    }

    /// <summary>토큰의 파일을 지운다(결과가 낡음).</summary>
    public void Remove(string token)
    {
        lock (_lock)
        {
            if (!_map.TryGetValue(token, out var node)) return;
            RemoveNode(node);
        }
        TryDelete(PathOf(token));
    }

    /// <summary>모두 지운다(설정을 끔, 캐시 비우기).</summary>
    public void Clear()
    {
        List<string> tokens;
        lock (_lock)
        {
            tokens = [.. _map.Keys];
            _map.Clear();
            _order.Clear();
            _bytes = 0;
        }
        foreach (var token in tokens) TryDelete(PathOf(token));
    }

    /// <summary>모두 지우고 폴더도 지운다(앱을 끝낼 때).</summary>
    public void DeleteFolder()
    {
        Clear();
        try
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 다음 시작의 DeleteStale이 지운다
        }
    }

    /// <summary>끝난 프로세스가 남긴 캐시 폴더를 지운다(앱이 시작할 때 한 번 — 갑자기 꺼진 앱의 파일이 남지 않게).</summary>
    public static void DeleteStale()
    {
        try
        {
            if (!Directory.Exists(Root)) return;
            foreach (var dir in Directory.GetDirectories(Root))
            {
                if (int.TryParse(Path.GetFileName(dir), out int pid) && (pid == Environment.ProcessId || IsRunning(pid))) continue;
                try
                {
                    Directory.Delete(dir, recursive: true);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // 다른 앱이 쓰는 중이면 다음에
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static bool IsRunning(int pid)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private string PathOf(string token) => Path.Combine(_folder, token + ".px");

    // _lock 안에서
    private void RemoveNode(LinkedListNode<(string Token, long Bytes)> node)
    {
        _order.Remove(node);
        _map.Remove(node.Value.Token);
        _bytes -= node.Value.Bytes;
    }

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
}
