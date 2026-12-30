#if !MOBILE
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Chickxel.App.Localization;
using Chickxel.Core.Cli;
using Chickxel.Core.Pixelate;

namespace Chickxel.App;

/// <summary>
/// 창 없이 도는 명령(<c>export</c>·<c>pixelate</c>·<c>--help</c>·<c>--version</c> — 해석과 실행은 Core의 <see cref="CliRunner"/>).
/// 여기서는 앱만 아는 것을 넘긴다: 이 설치의 경로 암호(<see cref="App.PathCipher"/>), 픽셀로 정리 프리셋(설정 파일·기본 프리셋·프리셋 파일),
/// 그림 풀기(<see cref="ImageUtil"/>), ffmpeg로 MP4 쓰기. Avalonia를 시작하지 않고, 켜져 있는 Chickxel 창에 넘기지도 않으며, 설정 파일을 고치지 않는다.
/// </summary>
internal static class CommandLine
{
    /// <summary>프리셋 파일로 받는 가장 큰 크기(설정 JSON 하나 — 기존 팔레트 색을 담아도 한참 작다).</summary>
    private const long MaxPresetFileBytes = 4 * 1024 * 1024;

    public static bool IsCommand(string[] args) => args is [TerminalHome.Name, ..] || HeadlessCommands.IsCommand(args) || CliArguments.IsCommand(args);

    /// <summary>명령을 돌리고 종료 코드를 돌려준다(0 성공, 1 실패·건너뜀, 2 쓰는 법 오류).</summary>
    public static int Run(string[] args)
    {
        // 표준 출력을 처음 쓰기 전에: 창 프로그램이라 터미널에서 띄워도 콘솔이 붙어 있지 않다.
        if (OperatingSystem.IsWindows()) AttachParentConsole();
        Program.ApplyLanguage();
        var host = new CliHost
        {
            Program = Path.GetFileName(Environment.ProcessPath) ?? "Chickxel",
            Version = AppInfo.VersionText,
            Export = BatchExportHosts.Create(),
            Pixelate = new BatchPixelateHost(DecodeSource, Presets().Options.FrameDurationMs, App.PathCipher),
            Presets = () => [.. Presets().List.Select(PresetInfo)],
            FindPreset = name => FindPreset(name) is { } p ? new PixelatePresetSpec(p.Name, p.StartSettings(), p.Options()) : null,
            SavePreset = SavePreset,
        };
        // 콘솔 창(cmd·PowerShell)은 한국어면 코드 페이지 949라 블록·선 문자(병아리·워드마크·그림 보기)가 ?로 나온다 — 도는 동안만 UTF-8로.
        var restoreEncoding = UseUtf8Console();
        TextWriter output = Writer(StdOutput, Console.Out, Console.OpenStandardOutput), error = Writer(StdError, Console.Error, Console.OpenStandardError);
        try
        {
            return args is [TerminalHome.Name, ..]
                ? TerminalHome.Run(args, host, Console.In, output, error, RunCommand)
                : RunCommand(args);
        }
        finally
        {
            output.Flush();
            error.Flush();
            restoreEncoding();
            Chickxel.Core.Edit.RenderDiskCache.Shared.DeleteFolder();
        }

        int RunCommand(string[] command)
        {
            using var cancel = new CancellationTokenSource();
            void Cancel(object? sender, ConsoleCancelEventArgs e)
            {
                // Ctrl+C: 하던 파일까지만 멈추고 결과를 알린 뒤 끝낸다.
                e.Cancel = true;
                cancel.Cancel();
            }
            Console.CancelKeyPress += Cancel;
            try
            {
                if (HeadlessCommands.IsCommand(command)) return HeadlessCommands.Run(command, host.Program, output, error);
                int code = CliRunner.Run(command, host, output, error, cancel.Token);
                if (command is ["--help" or "-h" or "help"])
                {
                    output.WriteLine();
                    output.WriteLine(HeadlessCommands.Usage(host.Program));
                    output.WriteLine();
                    output.WriteLine(UiStrings.FormatTerminal_Usage(program: host.Program));
                }
                return code;
            }
            finally { Console.CancelKeyPress -= Cancel; }
        }
    }

    // ───────────── 픽셀로 정리 ─────────────

    /// <summary>픽셀로 정리 창이 쓰는 프리셋 목록(설정 파일의 것을 지금 판으로 옮겨 — 메모리에서만, 설정 파일은 쓰지 않음)과 창의 화면 설정.</summary>
    private static (List<OptimizePreset> List, PixelateOptions Options) Presets()
    {
        var options = App.Settings.Pixelate ??= new PixelateOptions();
        options.Migrate(App.Settings);
        return (options.OptimizePresets, options);
    }

    /// <summary>목록에 보일 프리셋: 자동 최적화하는지와 그 제한 시간(최적화하지 않으면 시간을 쓰지 않으므로 0).</summary>
    private static CliPresetInfo PresetInfo(OptimizePreset p)
    {
        bool optimizes = p.OptimizeParams != OptimizeParam.None;
        return new CliPresetInfo(p.Name, optimizes, p.BuiltIn, optimizes ? (int)p.Options().MaxTime.TotalSeconds : 0);
    }

    /// <summary>이름(대소문자 무시) → 기본 프리셋의 고정 id(언어와 무관 — <c>plain</c>·<c>quick</c> 등) → 프리셋 파일 차례로 찾는다.</summary>
    private static OptimizePreset? FindPreset(string name)
    {
        var list = Presets().List;
        return list.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
               ?? list.FirstOrDefault(p => string.Equals(p.BuiltIn, name, StringComparison.OrdinalIgnoreCase))
               ?? (File.Exists(name) ? ReadPresetFile(name) : null);
    }

    /// <summary>
    /// 프리셋 파일(JSON 객체)을 읽는다. 두 모양을 받는다: 프리셋(<see cref="OptimizePreset"/>의 값들 + 단계 설정 <c>Settings</c> — 객체나 JSON 글, <see cref="SavePreset"/>이
    /// 쓰는 모양)과 단계 설정만(<see cref="PixelateSettings"/> — 최적화 없이 그 설정 그대로). 읽을 수 없으면 <see cref="InvalidDataException"/>.
    /// </summary>
    private static OptimizePreset ReadPresetFile(string path)
    {
        if (new FileInfo(path).Length > MaxPresetFileBytes) throw new InvalidDataException(UiStrings.FormatCli_PresetFileTooLarge(mb: MaxPresetFileBytes >> 20));
        JsonObject root;
        try
        {
            root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? throw new InvalidDataException(UiStrings.Cli_PresetFileNotObject);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
        var name = Path.GetFileNameWithoutExtension(path);
        if (!root.ContainsKey(nameof(OptimizePreset.Settings)))
        {
            // 단계 설정만 든 파일: 최적화하는 칸 없이 그대로
            var plain = PixelatePresets.ParseSettings(root.ToJsonString()) ?? throw new InvalidDataException(UiStrings.Cli_PresetFileNotObject);
            return new OptimizePreset { Name = name, Sections = (int)OptimizeSection.None, Settings = OptimizePreset.Serialize(plain) };
        }
        var settings = root[nameof(OptimizePreset.Settings)] switch
        {
            JsonObject o => PixelatePresets.ParseSettings(o.ToJsonString()),
            JsonValue v when v.TryGetValue<string>(out var text) => PixelatePresets.ParseSettings(text),
            _ => null,
        } ?? throw new InvalidDataException(UiStrings.Cli_PresetFileNotObject);
        root.Remove(nameof(OptimizePreset.Settings));
        OptimizePreset preset;
        try
        {
            preset = root.Deserialize<OptimizePreset>() ?? throw new InvalidDataException(UiStrings.Cli_PresetFileNotObject);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(ex.Message, ex);
        }
        preset.Settings = OptimizePreset.Serialize(settings);
        preset.BuiltIn = null;
        if (string.IsNullOrWhiteSpace(preset.Name)) preset.Name = name;
        return preset;
    }

    /// <summary>프리셋을 <see cref="ReadPresetFile"/>이 읽는 모양으로 쓴다(단계 설정은 읽기 쉽게 객체로). 그런 프리셋이 없으면 false.</summary>
    private static bool SavePreset(string name, string file)
    {
        if (FindPreset(name) is not { } preset) return false;
        var root = JsonSerializer.SerializeToNode(preset)!.AsObject();
        foreach (var key in new[] { nameof(OptimizePreset.BuiltIn), nameof(OptimizePreset.Enabled), nameof(OptimizePreset.Favorite) }) root.Remove(key);
        root[nameof(OptimizePreset.Settings)] = JsonNode.Parse(PixelatePresets.SerializeSettings(preset.StartSettings()));
        var full = Path.GetFullPath(file);
        if (Path.GetDirectoryName(full) is { Length: > 0 } dir) Directory.CreateDirectory(dir);
        File.WriteAllText(full, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        return true;
    }

    /// <summary>
    /// 그림 파일을 정리할 원본으로 푼다: 움직이는 그림은 프레임마다 한 칸으로 이어 붙인다(픽셀로 정리 창과 같음 — <see cref="PixelateInput.FromFrames"/>).
    /// 이어 붙이는 격자에 들어가는 프레임까지만 푼다(프레임이 아주 많은 파일 하나가 메모리를 다 쓰지 않게 — 크기를 모르면 첫 장만).
    /// </summary>
    private static PixelateBatchSource? DecodeSource(string path)
    {
        int max = ImageUtil.ReadImageSize(path) is { Width: > 0, Height: > 0 } size ? PixelateInput.MaxFrames(size.Width, size.Height) : 1;
        if (ImageUtil.DecodeAnimation(path, max) is not { } animation) return null;
        var input = PixelateInput.FromFrames(animation.Images, Path.GetFileNameWithoutExtension(path), path);
        // 다 풀지 않았으면 원본의 프레임 수는 따로 센다(앞쪽만 썼다는 알림용)
        int total = animation.FrameCount < max ? animation.FrameCount : Math.Max(animation.FrameCount, ImageUtil.CountFrames(path));
        return new PixelateBatchSource(input.Image, input.Frames, input.Columns, input.Rows, total);
    }

    // ───────────── Windows 콘솔 ─────────────

    private const int AttachParent = -1, StdOutput = -11, StdError = -12;
    /// <summary>GetFileType: 콘솔 같은 글자 장치.</summary>
    private const uint FileTypeChar = 2;
    private const uint GenericRead = 0x80000000, GenericWrite = 0x40000000, ShareReadWrite = 0x3, OpenExisting = 3;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int processId);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int which);

    [DllImport("kernel32.dll")]
    private static extern bool SetStdHandle(int which, IntPtr handle);

    [DllImport("kernel32.dll")]
    private static extern uint GetFileType(IntPtr handle);

    [DllImport("kernel32.dll")]
    private static extern bool GetConsoleMode(IntPtr handle, out uint mode);

    [DllImport("kernel32.dll")]
    private static extern bool SetConsoleMode(IntPtr handle, uint mode);

    /// <summary>표준 출력이 Windows 콘솔이면 출력 인코딩을 UTF-8로 바꾸고, 되돌리는 일을 돌려준다(파이프·파일·다른 OS는 그대로).</summary>
    private static Action UseUtf8Console()
    {
        if (!OperatingSystem.IsWindows() || GetFileType(GetStdHandle(StdOutput)) != FileTypeChar) return static () => { };
        try
        {
            var previous = Console.OutputEncoding;
            if (previous.CodePage == 65001) return static () => { };
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            return () =>
            {
                try { Console.OutputEncoding = previous; }
                catch (IOException) { }
            };
        }
        catch (IOException) { return static () => { }; }
    }

    internal static bool TryEnableTerminalColor(out Action restore)
    {
        restore = static () => { };
        // FORCE_COLOR: 파이프로 받아도 색을 쓴다(다른 터미널 도구와 같은 관례). 콘솔이면 색 처리도 켠다.
        bool forced = Environment.GetEnvironmentVariable("FORCE_COLOR") is { Length: > 0 } force && force != "0";
        if (!forced && (Console.IsOutputRedirected || Environment.GetEnvironmentVariable("NO_COLOR") is not null
            || Environment.GetEnvironmentVariable("TERM") == "dumb"))
            return false;
        if (!OperatingSystem.IsWindows()) return true;

        const uint virtualTerminalProcessing = 0x0004;
        var output = GetStdHandle(StdOutput);
        if (!GetConsoleMode(output, out uint mode)) return forced;
        if ((mode & virtualTerminalProcessing) != 0) return true;
        if (!SetConsoleMode(output, mode | virtualTerminalProcessing)) return forced;
        restore = () => SetConsoleMode(output, mode);
        return true;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    /// <summary>
    /// Windows: 이 실행 파일은 창 프로그램(콘솔 없음)이라, 터미널에서 띄워도 글이 보이지 않는다. 띄운 터미널의 콘솔에 붙어 표준 출력·오류가 거기에 보이게 한다.
    /// 파일·파이프로 돌린 출력(<c>&gt; out.txt</c>, <c>| more</c>, 다른 프로그램이 받는 경우)은 이미 쓸 수 있는 핸들이므로 그대로 둔다.
    /// 붙을 콘솔이 없으면(탐색기·바로 가기에서 띄움) 아무것도 보이지 않는다 — 그때는 <c>--log</c>.
    /// </summary>
    private static void AttachParentConsole()
    {
        IntPtr output = GetStdHandle(StdOutput), error = GetStdHandle(StdError);
        bool outReady = IsUsable(output), errorReady = IsUsable(error);
        if (outReady && errorReady) return;
        if (!AttachConsole(AttachParent)) return;
        // 콘솔에 붙으면 표준 핸들이 콘솔 것으로 바뀔 수 있다: 파일·파이프로 돌려 둔 쪽은 되돌리고, 비어 있던 쪽만 콘솔로 연다.
        SetStdHandle(StdOutput, outReady ? output : UsableOrConsole(StdOutput));
        SetStdHandle(StdError, errorReady ? error : UsableOrConsole(StdError));
    }

    private static IntPtr UsableOrConsole(int which) => GetStdHandle(which) is var handle && IsUsable(handle) ? handle : OpenConsoleOutput();

    /// <summary>
    /// 표준 출력·오류에 쓸 글쓰개. 보통은 .NET 것 그대로(콘솔의 코드 페이지 — 콘솔 화면, cmd·PowerShell의 파이프가 읽는 인코딩).
    /// Git Bash·MSYS2·Cygwin(환경 변수로 알아봄)에서 파이프·파일로 받는 쪽은 UTF-8을 기대하므로 그때만 UTF-8로 쓴다 — 그 터미널 창(mintty)도 파이프다.
    /// 콘솔의 코드 페이지는 바꾸지 않는다(끝난 뒤 셸에 남으므로).
    /// </summary>
    private static TextWriter Writer(int which, TextWriter normal, Func<Stream> open)
    {
        if (!OperatingSystem.IsWindows() || !UnixLikeShell() || GetFileType(GetStdHandle(which)) is 0 or FileTypeChar) return normal;
        return new StreamWriter(open(), new System.Text.UTF8Encoding(false)) { AutoFlush = true };
    }

    private static bool UnixLikeShell()
        => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MSYSTEM"))
           || new[] { "LC_ALL", "LC_CTYPE", "LANG" }.Select(Environment.GetEnvironmentVariable).FirstOrDefault(v => !string.IsNullOrEmpty(v)) is { } locale
           && (locale.Contains("UTF-8", StringComparison.OrdinalIgnoreCase) || locale.Contains("utf8", StringComparison.OrdinalIgnoreCase));

    private static IntPtr OpenConsoleOutput() => CreateFileW("CONOUT$", GenericRead | GenericWrite, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);

    /// <summary>쓸 수 있는 핸들인지(없음·잘못됨·종류를 알 수 없음이 아님).</summary>
    private static bool IsUsable(IntPtr handle) => handle != IntPtr.Zero && handle != new IntPtr(-1) && GetFileType(handle) != 0;
}
#endif
