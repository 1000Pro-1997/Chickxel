using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Avalonia;
using Avalonia.Android;
using Chickxel.App;

namespace Chickxel.Android;

/// <summary>
/// 앱 화면 하나. 입력(터치·키·펜 움직임)은 받은 즉시 처리했다고 돌려주고 한 박자 뒤에 앱으로 넘긴다:
/// 앱이 입력 처리 안에서 모달 대화상자를 띄워 기다리는 동안(중첩 고리) 시스템이 그 입력의 처리 완료를 기다리다 응답 없음(ANR)으로 보지 않게.
/// </summary>
[Activity(
    Label = "Chickxel",
    Theme = "@style/ChickxelTheme",
    Icon = "@drawable/icon",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTask,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.UiMode | ConfigChanges.ScreenLayout
        | ConfigChanges.SmallestScreenSize | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation | ConfigChanges.Density)]
public sealed class MainActivity : AvaloniaMainActivity<App.App>
{
    private readonly Handler _handler = new(Looper.MainLooper!);

    /// <summary>Avalonia를 띄우기 전에(프로세스에서 한 번) 설정·화면 언어를 읽고 모달 대기용 중첩 고리를 넣는다.</summary>
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        // 앱 문서 폴더: 기기의 앱 전용 바깥 저장소(USB로 PC에서 볼 수 있음), 없으면 앱 안 폴더
        if (GetExternalFilesDir(global::Android.OS.Environment.DirectoryDocuments)?.AbsolutePath is { } documents)
            MobileFiles.DocumentsFolder = Path.Combine(documents, "Chickxel");
        App.App.PrepareMobile();
        MobileShell.RunNestedLoop = NestedLoopRunner.Run;
        // 화면은 CPU로 그린다: GPU(EGL)로 그리면 앱이 만든 비트맵(캔버스 그림·썸네일·움짤 — BGRA WriteableBitmap)이 GL 텍스처로
        // 올라가지 못해 빈칸으로 보였다(에뮬레이터에서 확인, glTexImage2D 형식 오류). 다른 GPU 경로를 확인하기 전까지 CPU 그리기만 쓴다.
        return base.CustomizeAppBuilder(builder).LogToTrace()
            .With(new AndroidPlatformOptions { RenderingMode = [AndroidRenderingMode.Software] });
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        // 시스템 막대·화면 구멍 자리를 배치가 바뀔 때마다 다시 읽어 앱 화면을 그 안쪽에 둔다.
        if (Window?.DecorView is { } decor) decor.ViewTreeObserver!.GlobalLayout += (_, _) => UpdateSafeArea(decor);
        OnBackPressedDispatcher.AddCallback(this, new BackCallback(this));
    }

    /// <summary>
    /// 뒤로 단추·뒤로 몸짓: 맨 위 창을 닫고(닫을 때 묻는 상자가 뜰 수 있어 한 박자 뒤에), 떠 있는 창이 없으면 앱을 뒤로 보낸다(끄지 않음 — 그리던 것이 남음).
    /// </summary>
    private sealed class BackCallback(MainActivity activity) : AndroidX.Activity.OnBackPressedCallback(true)
    {
        public override void HandleOnBackPressed() => activity._handler.Post(() =>
        {
            if (!MobileShell.HandleBack()) activity.MoveTaskToBack(true);
        });
    }

    private static void UpdateSafeArea(View decor)
    {
        if (decor.RootWindowInsets is not { } insets) return;
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            var i = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout());
            MobileShell.SetSafeArea(new Thickness(i.Left, i.Top, i.Right, i.Bottom));
        }
        else
        {
#pragma warning disable CA1422 // API 30 미만에서만 씀
            MobileShell.SetSafeArea(new Thickness(insets.SystemWindowInsetLeft, insets.SystemWindowInsetTop, insets.SystemWindowInsetRight, insets.SystemWindowInsetBottom));
#pragma warning restore CA1422
        }
    }

    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        if (e is null) return base.DispatchTouchEvent(e);
        var copy = MotionEvent.Obtain(e);
        _handler.Post(() =>
        {
            Window?.SuperDispatchTouchEvent(copy);
            copy.Recycle();
        });
        return true;
    }

    public override bool DispatchGenericMotionEvent(MotionEvent? e)
    {
        if (e is null) return base.DispatchGenericMotionEvent(e);
        var copy = MotionEvent.Obtain(e);
        _handler.Post(() =>
        {
            Window?.SuperDispatchGenericMotionEvent(copy);
            copy.Recycle();
        });
        return true;
    }

    public override bool DispatchKeyEvent(KeyEvent? e)
    {
        if (e is null) return base.DispatchKeyEvent(e);
        // 뒤로 단추는 앱(Avalonia)에 넘기지 않고(Esc로 받아 창을 먼저 닫아 버림) 뒤로 처리(BackCallback) 하나로 보낸다.
        if (e.KeyCode == Keycode.Back)
        {
            if (e.Action == KeyEventActions.Up && !e.IsCanceled) OnBackPressedDispatcher.OnBackPressed();
            return true;
        }
        var copy = new KeyEvent(e);
        _handler.Post(() => Window?.SuperDispatchKeyEvent(copy));
        return true;
    }
}
