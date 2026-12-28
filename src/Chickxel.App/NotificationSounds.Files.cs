using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Chickxel.Core.Animation;

namespace Chickxel.App;

// 소리 파일 미리 듣기(애니메이션 탭의 소리 마커): 알림 소리와 같은 수단으로 튼다 — Windows는 winmm PlaySound(WAV만, 한 번에 하나: 새 소리가 앞 소리를 끊음),
// macOS는 afplay(WAV·MP3), Linux는 paplay·aplay(WAV·OGG). 그 밖의 형식·기기에서는 틀지 않는다(CanPlayFile).
internal static partial class NotificationSounds
{
    /// <summary>macOS·Linux에서 띄워 둔 재생기(멈출 때 끝냄).</summary>
    private static readonly List<Process> FilePlayers = [];

    /// <summary>이 컴퓨터에서 그 소리 파일을 미리 들을 수 있는 형식인지(확장자로 봄).</summary>
    public static bool CanPlayFile(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        if (OperatingSystem.IsWindows()) return extension == ".wav";
        if (OperatingSystem.IsMacOS()) return extension is ".wav" or ".mp3";
        return OperatingSystem.IsLinux() && extension is ".wav" or ".ogg";
    }

    /// <summary>소리 파일을 튼다(기다리지 않음). 못 트는 형식이거나 파일이 없거나 너무 크면(<see cref="AnimEvent.CheckSoundFile"/>) 아무것도 안 함. UI 스레드.</summary>
    public static void PlayFile(string path)
    {
        if (!CanPlayFile(path) || AnimEvent.CheckSoundFile(path) != AnimSoundFile.Ok) return;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                PlaySoundFile(path, IntPtr.Zero, SndAsync | SndNoDefault | SndFileName);
                return;
            }
            FilePlayers.RemoveAll(p =>
            {
                if (!p.HasExited) return false;
                p.Dispose();
                return true;
            });
            if (StartPlayer(path) is { } player) FilePlayers.Add(player);
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
        {
            // 소리를 못 내도 재생은 이어진다.
        }
    }

    /// <summary>틀던 소리 파일을 멈춘다(재생을 멈췄을 때).</summary>
    public static void StopFiles()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                PlaySoundFile(null, IntPtr.Zero, 0);
                return;
            }
            foreach (var p in FilePlayers)
            {
                if (!p.HasExited) p.Kill();
                p.Dispose();
            }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException)
        {
            // 이미 끝난 재생기.
        }
        finally
        {
            FilePlayers.Clear();
        }
    }

    private const uint SndFileName = 0x20000;

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySoundFile(string? sound, IntPtr module, uint flags);
}
