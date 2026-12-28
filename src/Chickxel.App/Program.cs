using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;

namespace Chickxel.App;

/// <summary>
/// 명령줄 인수: <c>--open-folder &lt;폴더&gt;</c>, <c>--open &lt;파일&gt;</c>(.chickxel/.png). 경로만 주면 --open과 같다.
/// <c>chickxel://asset/…</c> 주소나 <c>.chickxel-asset</c> 파일, <c>.chickxel</c> 파일은 <see cref="Activation"/>으로 받는다.
/// <c>--mcp</c> 하나만 주면 창을 띄우지 않고 외부 AI 연결 다리(<see cref="Ai.McpBridge"/>)로 돈다.
/// 첫 인자가 <c>export</c>·<c>pixelate</c>·<c>--help</c>·<c>--version</c>이면 창 없이 그 명령을 돌린다(<see cref="CommandLine"/>).
/// </summary>
public sealed record StartupArgs(string? OpenFolder, string? OpenFile, Activation? Activation = null)
{
    public static StartupArgs Parse(string[] args)
    {
        string? folder = null, file = null;
        Activation? activation = null;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--open-folder" when i + 1 < args.Length:
                    folder = args[++i];
                    break;
                case "--open" when i + 1 < args.Length:
                    file = args[++i];
                    break;
                default:
                    // macOS는 Finder에서 실행할 때 -psn_… 인수를 붙일 수 있다.
                    if (args[i].StartsWith('-')) break;
                    if (Activation.Parse(args[i]) is { } parsed) activation ??= parsed;
                    // 모르는 chickxel:// 주소(새 홈페이지가 보낸 다른 종류 등)는 편집기에서 열려 하지 않는다.
                    else if (!args[i].StartsWith(Chickxel.Core.Assets.AssetLinks.Scheme + ":", StringComparison.OrdinalIgnoreCase)) file ??= args[i];
                    break;
            }
        }
        if (activation is null && Activation.Parse(file) is { } install)
        {
            activation = install;
            file = null;
        }
        return new StartupArgs(folder, file, activation);
    }
}

/// <summary>Avalonia 앱: 어두운 Fluent 테마(촘촘한 크기) 위에 Chickxel 색을 입힌다.</summary>
public sealed class App : Application
{
    public static StartupArgs Args { get; set; } = new(null, null);
    /// <summary>시작할 때 읽은 설정(화면 언어를 정하려고 창보다 먼저 읽음 — <see cref="LoadSettings"/>). 메인 창이 그대로 쓴다.</summary>
    public static AppSettings Settings { get; private set; } = new();

    /// <summary>
    /// 설정 파일을 읽어 <see cref="Settings"/>로 둔다. 창을 만들기 전 시작할 때만 부른다(앱·가이드 샷). 성능 설정을 계산 쪽에 넣고,
    /// 갑자기 꺼진 앞 실행이 남긴 디스크 캐시는 작업 스레드에서 지운다.
    /// </summary>
    public static void LoadSettings()
    {
        Settings = AppSettings.Load();
        Settings.ApplyRenderTuning();
        Task.Run(Chickxel.Core.Edit.RenderDiskCache.DeleteStale);
    }

    /// <summary>창이 닫힌 뒤 앱을 새로 띄울지(화면 언어를 바꾸고 "지금 다시 시작"). 닫기를 취소하면 다시 false.</summary>
    public static bool RestartOnExit { get; set; }
    /// <summary>프로젝트 파일의 내보내기 경로를 암호화할 이 설치의 열쇠(처음 쓸 때 만듦 — 설정 초기화와 관계없이 남음). 프로젝트 읽기·쓰기에 넘긴다.</summary>
    public static Chickxel.Core.IO.LocalPathCipher PathCipher { get; } = new(Path.Combine(Platform.AppFolder, "local-path-key.bin"));

    public override void Initialize()
    {
        Name = "Chickxel";
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(AppTheme.CreateFluentTheme());
        Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://Chickxel.App/"))
        {
            Source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml"),
        });
        // 효과 만들기의 코드 편집기(AvaloniaEdit) 기본 모양
        Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://Chickxel.App/"))
        {
            Source = new Uri("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml"),
        });
#if MOBILE
        MobileFonts.Install();
#endif
        AppTheme.Install(this);
        PopupMenus.Install();
        TextFocusRelease.Install();
        ImeRefresh.Install();
        HelpPicker.Install();
    }

#if !MOBILE
    /// <summary>SIGTERM을 창 닫기로 바꾸는 등록(살아 있는 동안만 유효해 필드에 둔다).</summary>
    private System.Runtime.InteropServices.PosixSignalRegistration? _sigterm;
#endif

    public override void OnFrameworkInitializationCompleted()
    {
#if MOBILE
        if (ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            AppAssets.Preload();
            var shell = new MobileShell();
            single.MainView = shell;
            shell.SetMain(new MainForm(Args, Settings));
            // 모바일 OS는 배경으로 간 앱을 묻지 않고 끌 수 있다: 배경으로 갈 때 밀린 설정·대화를 쓴다.
            if (TryGetFeature(typeof(IActivatableLifetime)) is IActivatableLifetime activatable)
                activatable.Deactivated += (_, _) => FlushPending();
        }
#else
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
            // 에셋 저장소는 창을 만드는 동안 백그라운드에서 연다(첫 화면을 늦추지 않게).
            AppAssets.Preload();
            var main = new MainForm(Args, Settings);
            // 창이 뜬 뒤에 넣어야 Avalonia의 앱 초기화가 덮어쓰지 않는다.
            if (OperatingSystem.IsMacOS()) main.Opened += (_, _) => Platform.SetMacDockIcon(Icons.AppIconPng());
            // macOS·Linux: SIGTERM(예: 개발용 chickxel stop·restart, kill)은 바로 끝내지 않고 창 닫기와 같이 처리한다
            // (저장하지 않은 문서는 저장할지 묻고, 취소하면 계속 돈다).
            if (!OperatingSystem.IsWindows())
                _sigterm = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, ctx =>
                {
                    ctx.Cancel = true;
                    Dispatcher.UIThread.Post(main.Close);
                });
            desktop.MainWindow = main;
            // 끝날 때(OS가 끌 때 포함) 백그라운드에서 쓰던 설정·대화를 마저 쓴다 — 끄기를 오래 붙잡지 않게 잠깐만 기다린다.
            desktop.ShutdownRequested += (_, _) => FlushPending();
            desktop.Exit += (_, _) => FlushPending();
            AppActivation.Start(this);
            if (Args.Activation is { } activation) AppActivation.Deliver(activation);
        }
#endif
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>백그라운드에서 쓰던 설정과 밀린 AI 대화 저장을 마저 쓴다(각각 잠깐만 기다림).</summary>
    private static void FlushPending()
    {
        AppSettings.Flush(TimeSpan.FromSeconds(3));
        Chickxel.Core.IO.ChatSaveQueue.FlushAll(TimeSpan.FromSeconds(3));
    }

#if MOBILE
    /// <summary>
    /// 모바일 시작 준비(데스크톱 Main이 창을 띄우기 전에 하는 일): 예전 폴더 옮기기, 설정·화면 언어 읽기, 지난번 임시 파일 지우기.
    /// 처음 켜면(지난번 폴더가 없으면) 파일 탐색기를 앱 문서 폴더로 연다. 실행 프로젝트가 앱을 만들기 전에 부른다.
    /// </summary>
    public static void PrepareMobile()
    {
        Platform.MigrateLegacyFolders();
        Program.ApplyLanguage();
        MobileFiles.CleanUp();
        if (Settings.LastFolder is not { } folder || !Directory.Exists(folder))
            Args = Args with { OpenFolder = MobileFiles.DocumentsFolder };
    }
#endif
}

static class Program
{
#if !MOBILE
    /// <summary>앱 진입점. 처리하지 못한 예외는 <see cref="CrashGuard"/>가 로그를 남기고 알린 뒤 앱을 계속 돌린다.</summary>
    [STAThread]
    static int Main(string[] args)
    {
        // 창 없이 도는 명령(export·pixelate·--help·--version): 켜져 있는 창에 넘기지 않고 여기서 끝낸다.
        if (CommandLine.IsCommand(args)) return CommandLine.Run(args);
        // 다른 AI 앱이 띄우는 외부 AI 연결 다리: 창·폴더 정리 없이 화면 언어만 맞추고 stdio를 켜져 있는 Chickxel로 넘긴다.
        if (args is ["--mcp"])
        {
            ApplyLanguage();
            return Ai.McpBridge.Run();
        }
        App.Args = StartupArgs.Parse(args);
        // OS가 연결한 주소·파일로 띄워졌는데 이미 켜진 Chickxel이 있으면 그 창에 넘기고 끝낸다(Windows).
        if (App.Args.Activation is { } activation && AppActivation.TryForward(activation)) return 0;
        Platform.MigrateLegacyFolders();
        ApplyLanguage();
        Platform.SetMacSystemLanguage(Localization.UiLanguage.Current);
        int exitCode = CrashGuard.Run(BuildAvaloniaApp(), args);
        // 백그라운드에서 쓰던 설정이 끝나기를 기다린다(다시 띄울 새 앱이 마지막 설정을 읽게).
        AppSettings.Flush();
        Chickxel.Core.Edit.RenderDiskCache.Shared.DeleteFolder();
        if (App.RestartOnExit) Relaunch();
        return exitCode;
    }
#endif

    /// <summary>
    /// 문구를 읽기 전에(창·정적 필드보다 먼저) 설정을 읽고 화면 언어를 정한다. 처음 켤 때(또는 고른 언어의 CSV를 지웠으면) 컴퓨터 언어로 고른다.
    /// 설정을 읽는 동안 만드는 문구(예전 형식을 옮길 때의 이름)도 한국어 기본 리소스로 떨어지지 않게, 읽기 전에 컴퓨터 언어로 먼저 정해 둔다.
    /// </summary>
    internal static void ApplyLanguage()
    {
        var languages = Localization.UiLanguage.Available();
        var detected = Localization.UiLanguage.Detect(Localization.UiLanguage.SystemCulture, languages);
        Localization.UiLanguage.Apply(detected);
        App.LoadSettings();
        if (App.Settings.Language is not { } language || !languages.Any(l => string.Equals(l.Code, language, StringComparison.OrdinalIgnoreCase)))
            App.Settings.Language = detected;
        if (!string.Equals(App.Settings.Language, Localization.UiLanguage.Current, StringComparison.OrdinalIgnoreCase))
            Localization.UiLanguage.Apply(App.Settings.Language);
    }

#if !MOBILE
    /// <summary>같은 실행 파일로 새로 띄운다(빌드 출력을 <c>dotnet Chickxel.App.dll</c>로 돌렸으면 dll을 인수로).</summary>
    private static void Relaunch()
    {
        if (Environment.ProcessPath is not { } exe) return;
        var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false };
        if (string.Equals(Path.GetFileNameWithoutExtension(exe), "dotnet", StringComparison.OrdinalIgnoreCase))
            psi.ArgumentList.Add(typeof(Program).Assembly.Location);
        try
        {
            System.Diagnostics.Process.Start(psi)?.Dispose();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // 새로 띄우지 못하면 그냥 끝난다(설정은 이미 저장돼 다음 실행에 적용됨).
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
#endif
}
