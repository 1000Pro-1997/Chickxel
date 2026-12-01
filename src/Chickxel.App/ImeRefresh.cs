using System.Runtime.InteropServices;
using Avalonia.Input.TextInput;

namespace Chickxel.App;

/// <summary>
/// 모든 창 공통(Windows): 입력란에 포커스가 있는데 그 창에 입력기(IME) 문맥이 없으면 포커스를 다시 주어 입력기를 다시 붙인다.
/// Avalonia(11.3)는 포커스를 받은 컨트롤이 GotFocus 안에서 포커스를 안쪽 입력란으로 넘기면(AutoCompleteBox 등) 입력기 관리자에
/// 바깥 컨트롤을 늦게 덮어써 넣는다. 바깥 컨트롤은 입력기 연결을 내주지 않으니 입력기가 꺼지고 창의 입력기 문맥도 떼어진다.
/// 그러면 그 칸에서 한/영 전환도 한글 조합도 안 되고, 포커스가 그대로라 다른 일(붙여넣기·다른 창 거쳐 오기)이 있을 때까지 그대로다.
/// 창이 활성화될 때와 입력란이 포커스를 얻을 때 입력기 문맥이 비었는지 보고, 비었으면 포커스를 비웠다 다시 준다(입력기 관리자가
/// 입력란을 다시 알게 됨). 문맥이 있으면 건드리지 않는다(한/영 상태 유지).
/// 앱 시작 때 <see cref="Install"/> 한 번으로 이후 열리는 모든 창에 적용된다.
/// </summary>
public static class ImeRefresh
{
    [DllImport("imm32.dll")] private static extern IntPtr ImmGetContext(IntPtr hwnd);
    [DllImport("imm32.dll")] private static extern bool ImmReleaseContext(IntPtr hwnd, IntPtr himc);

    /// <summary>앱 시작 때 한 번.</summary>
    public static void Install()
    {
        if (!OperatingSystem.IsWindows()) return;
        // 창 활성화·포커스 처리(Avalonia가 입력기 연결을 미뤄서 하는 일)가 끝난 뒤에 본다
        WindowBase.IsActiveProperty.Changed.AddClassHandler<Window, bool>((window, e) =>
        {
            if (e.NewValue.Value) Dispatcher.UIThread.Post(() => Refresh(window), DispatcherPriority.Background);
        });
        InputElement.GotFocusEvent.AddClassHandler<InputElement>((element, e) =>
        {
            // 입력란만 본다(단추 등도 입력기 사용이 기본으로 켜져 있어, 보면 누르는 중인 단추의 포커스를 뺏어 눌림이 풀림).
            if (element is not TextBox || !ReferenceEquals(element, e.Source) || TopLevel.GetTopLevel(element) is not Window window) return;
            // 다른 칸으로 옮겨 가면 다시 붙여 볼 수 있다(같은 칸이 다시 받은 포커스는 아래에서 되살리며 준 것)
            if (_tried is not null && (!_tried.TryGetTarget(out var tried) || !ReferenceEquals(tried, element))) _tried = null;
            Dispatcher.UIThread.Post(() => Refresh(window), DispatcherPriority.Background);
        });
    }

    /// <summary>포커스를 다시 줘 본 입력란(한 번만 — 되살려도 문맥이 안 생기는 환경에서 포커스를 끝없이 다시 주지 않게).</summary>
    private static WeakReference<InputElement>? _tried;

    /// <summary>
    /// 포커스가 입력란(<see cref="TextBox"/>)인데 창에 입력기 문맥이 없으면 포커스를 비웠다 다시 준다. 입력란이 아닌 컨트롤은 건드리지 않는다:
    /// 입력란이 포커스를 잃으면 Avalonia가 문맥을 떼어 두므로, 단추에 포커스가 가도 문맥이 비어 있고, 그 단추의 포커스를 비우면
    /// 단추가 눌림을 풀어(<c>Button.OnLostFocus</c>) 첫 클릭이 사라진다.
    /// </summary>
    private static void Refresh(Window window)
    {
        if (!window.IsActive || window.FocusManager is not { } focus || focus.GetFocusedElement() is not TextBox focused
            || !InputMethod.GetIsInputMethodEnabled(focused) || window.TryGetPlatformHandle() is not { HandleDescriptor: "HWND" } handle)
            return;
        var himc = ImmGetContext(handle.Handle);
        if (himc != IntPtr.Zero)
        {
            ImmReleaseContext(handle.Handle, himc);
            _tried = null;
            return;
        }
        if (_tried is not null && _tried.TryGetTarget(out var tried) && ReferenceEquals(tried, focused)) return;
        _tried = new WeakReference<InputElement>(focused);
        focus.ClearFocus();
        focused.Focus();
    }
}
