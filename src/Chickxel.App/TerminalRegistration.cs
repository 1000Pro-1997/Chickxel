using Chickxel.Core.IO;

namespace Chickxel.App;

/// <summary>배포판의 현재 위치를 사용자 터미널에 연결한다. 같은 시작 작업을 다시 해도 등록을 덧붙이지 않는다.</summary>
internal static class TerminalRegistration
{
    private const string Marker = "Managed by the Chickxel app";
    private const string ExeVariable = "CHICKXEL_COMMAND_EXE";
    private const string PosixPathLine = """case ":$PATH:" in *":$HOME/.local/bin:"*) ;; *) export PATH="$HOME/.local/bin:$PATH" ;; esac""";
    private const UnixFileMode ExecutableMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    public static void Register()
    {
        if (AppInfo.IsDevBuild || Environment.GetEnvironmentVariable(Platform.DataDirVariable) is { Length: > 0 }
            || Environment.ProcessPath is not { } executable)
            return;

        // 격리된 다운로드가 임시 위치에서 실행되면, 앱을 옮겨 실행했을 때 실제 경로를 쓴다.
        if (OperatingSystem.IsMacOS() && executable.Contains("/AppTranslocation/", StringComparison.Ordinal)) return;

        try
        {
            if (OperatingSystem.IsWindows())
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (local.Length > 0) RegisterWindows(local, executable);
            }
            else if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (home.Length > 0) RegisterUnix(home, executable);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // 홈 폴더나 환경 설정에 쓰기 권한이 없어도 편집기는 사용할 수 있다.
        }
    }

    private static void RegisterWindows(string local, string executable)
    {
        // 별도 폴더에 두어 편집기 등록 위치나 같은 이름의 개발 명령과 섞이지 않게 한다.
        var bin = Path.Combine(local, "Chickxel", "cli");
        var launcher = Path.Combine(bin, "chickxel.cmd");
        if (!WriteLauncher(launcher, WindowsLauncher(), "rem ")) return;

        const EnvironmentVariableTarget user = EnvironmentVariableTarget.User;
        // cmd 파일은 ASCII로 유지하고, 유니코드가 들어갈 수 있는 실행 경로는 사용자 환경에 보관한다.
        if (Environment.GetEnvironmentVariable(ExeVariable, user) != executable)
            Environment.SetEnvironmentVariable(ExeVariable, executable, user);

        string path = Environment.GetEnvironmentVariable("PATH", user) ?? "";
        var entries = path.Split(';', StringSplitOptions.RemoveEmptyEntries);
        if (!entries.Any(entry => string.Equals(Path.TrimEndingDirectorySeparator(Environment.ExpandEnvironmentVariables(entry.Trim().Trim('"'))),
            bin, StringComparison.OrdinalIgnoreCase)))
            Environment.SetEnvironmentVariable("PATH", string.Join(';', entries.Append(bin)), user);
    }

    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    private static void RegisterUnix(string home, string executable)
    {
        var bin = Path.Combine(home, ".local", "bin");
        var launcher = Path.Combine(bin, "chickxel");
        if (!WriteLauncher(launcher, UnixLauncher(executable), "# ")) return;
        if (File.GetUnixFileMode(launcher) != ExecutableMode) File.SetUnixFileMode(launcher, ExecutableMode);

        string shell = Path.GetFileName(Environment.GetEnvironmentVariable("SHELL")) ?? "";
        switch (shell)
        {
            case "fish":
                string config = DirectoryOverride("XDG_CONFIG_HOME", Path.Combine(home, ".config"));
                AppendOnce(Path.Combine(config, "fish", "conf.d", "chickxel.fish"),
                    """if not contains -- "$HOME/.local/bin" $PATH; set -gx PATH "$HOME/.local/bin" $PATH; end""");
                break;
            case "zsh":
                AppendOnce(Path.Combine(DirectoryOverride("ZDOTDIR", home), ".zshenv"), PosixPathLine);
                break;
            case "bash":
                AppendOnce(Path.Combine(home, ".bashrc"), PosixPathLine);
                string login = new[] { ".bash_profile", ".bash_login", ".profile" }
                    .Select(file => Path.Combine(home, file)).FirstOrDefault(File.Exists) ?? Path.Combine(home, ".profile");
                AppendOnce(login, PosixPathLine);
                break;
            default:
                string profile = OperatingSystem.IsMacOS() && shell.Length == 0 ? ".zshenv" : ".profile";
                AppendOnce(Path.Combine(home, profile), PosixPathLine);
                break;
        }
    }

    private static string DirectoryOverride(string variable, string fallback)
        => Environment.GetEnvironmentVariable(variable) is { Length: > 0 } directory && Path.IsPathFullyQualified(directory)
            ? directory : fallback;

    private static string WindowsLauncher() => ($$"""
        @echo off
        rem {{Marker}}
        if not defined {{ExeVariable}} exit /b 1
        if not "%~1"=="" goto arguments
        "%{{ExeVariable}}%" tui
        exit /b %errorlevel%
        :arguments
        "%{{ExeVariable}}%" %*
        exit /b %errorlevel%
        """ + "\n").ReplaceLineEndings("\r\n");

    private static string UnixLauncher(string executable)
    {
        string quoted = "'" + executable.Replace("'", "'\"'\"'") + "'";
        return $$"""
            #!/bin/sh
            # {{Marker}}
            if [ "$#" -eq 0 ]; then set -- tui; fi
            exec {{quoted}} "$@"
            """ + "\n";
    }

    private static bool WriteLauncher(string path, string content, string markerPrefix)
    {
        if (new FileInfo(path).LinkTarget is not null || Directory.Exists(path)) return false;
        if (File.Exists(path))
        {
            string existing = File.ReadAllText(path);
            if (!existing.Split('\n').Any(line => line.TrimEnd('\r') == markerPrefix + Marker)) return false;
            if (existing == content) return true;
        }
        AtomicFile.WriteText(path, content);
        return true;
    }

    private static void AppendOnce(string path, string line)
    {
        if (File.Exists(path) && File.ReadLines(path).Contains(line, StringComparer.Ordinal)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllText(path, "\n" + line + "\n");
    }
}
