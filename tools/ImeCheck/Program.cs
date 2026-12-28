using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;

// 한/영 입력 검사(Windows 전용): 실제 Chickxel을 임시 설정 폴더로 띄워 작업 화면 탭마다 보이는 글 입력란에 포커스를 주고,
// 한/영 키를 누른 뒤 r·k를 쳐서 "가"가 들어가는지 본다. 키보드·마우스를 실제로 보내므로 도는 동안(1분쯤) 다른 일을 하지 않는다.
// 사용: dotnet run --project tools/ImeCheck -- [Chickxel.App.exe 경로] [탭 이름 …]  (README.md 참고)
static class Program
{
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, uint data, IntPtr extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int cmd);

    const byte VkHangul = 0x15, VkEnd = 0x23, VkEscape = 0x1B, VkSpace = 0x20, VkR = 0x52, VkK = 0x4B, VkBack = 0x08;

    /// <summary>기본으로 돌아볼 탭(한국어·영어 화면 이름 — 없는 것은 건너뜀).</summary>
    static readonly string[] DefaultTabs = ["그리기", "Draw", "애니메이션", "Animation", "픽셀로 정리", "Pixelate", "기능 제작", "Maker", "VFX"];

    static int Main(string[] args)
    {
        string exe = args.Length > 0 && args[0].EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? Path.GetFullPath(args[0])
            : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/Chickxel.App/bin/Release/net10.0/Chickxel.App.exe"));
        var tabs = args.Where(a => !a.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (tabs.Length == 0) tabs = DefaultTabs;
        if (!File.Exists(exe))
        {
            Console.Error.WriteLine("Chickxel.App.exe not found: " + exe + " (build src/Chickxel.App -c Release first)");
            return 2;
        }
        var data = Path.Combine(Path.GetTempPath(), "chickxel-imecheck");
        if (Directory.Exists(data)) Directory.Delete(data, true);
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false };
        psi.Environment["CHICKXEL_DATA_DIR"] = data;
        var proc = Process.Start(psi)!;
        int failed = 0, passed = 0;
        try
        {
            IntPtr hwnd = IntPtr.Zero;
            for (int i = 0; i < 120 && hwnd == IntPtr.Zero; i++)
            {
                Thread.Sleep(500);
                proc.Refresh();
                hwnd = proc.MainWindowHandle;
            }
            if (hwnd == IntPtr.Zero) throw new InvalidOperationException("main window did not appear");
            Thread.Sleep(4000);
            proc.Refresh();
            hwnd = proc.MainWindowHandle;
            ShowWindow(hwnd, 3);
            SetForegroundWindow(hwnd);
            Thread.Sleep(800);
            Key(VkEscape);
            Key(VkEscape);
            var window = AutomationElement.FromHandle(hwnd);
            foreach (var tab in tabs)
            {
                if (Find(window, tab) is not { } tabElement) continue;
                Click(tabElement);
                Thread.Sleep(2500);
                var edits = window.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
                int tried = 0;
                foreach (AutomationElement edit in edits)
                {
                    if (tried >= 4) break;
                    var r = edit.Current.BoundingRectangle;
                    if (r.IsEmpty || r.Width < 50 || edit.Current.IsOffscreen || !edit.Current.IsEnabled) continue;
                    if (!edit.TryGetCurrentPattern(ValuePattern.Pattern, out var vp) || ((ValuePattern)vp).Current.IsReadOnly) continue;
                    string before = Value(edit);
                    if (double.TryParse(before, out _)) continue;
                    tried++;
                    bool ok = TypeHangul(hwnd, edit, out string after);
                    if (ok) passed++;
                    else failed++;
                    Console.WriteLine($"{(ok ? "OK  " : "FAIL")} [{tab}] '{before}' -> '{after}' @{(int)r.X},{(int)r.Y}");
                }
                if (tried == 0) Console.WriteLine($"--   [{tab}] no text box on screen");
            }
        }
        finally
        {
            try { proc.Kill(true); } catch (InvalidOperationException) { }
            try { Directory.Delete(data, true); } catch (IOException) { }
        }
        Console.WriteLine($"{passed} ok, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>입력란에 포커스를 주고 한/영 → r k → 띄어쓰기. "가"가 들어갔으면 참. 친 글은 지우고 한/영을 되돌린다.</summary>
    static bool TypeHangul(IntPtr hwnd, AutomationElement edit, out string after)
    {
        SetForegroundWindow(hwnd);
        try { edit.SetFocus(); } catch (InvalidOperationException) { Click(edit); }
        Thread.Sleep(400);
        Key(VkEnd);
        Key(VkHangul);
        Thread.Sleep(200);
        Key(VkR);
        Key(VkK);
        Key(VkSpace);
        Thread.Sleep(300);
        after = Value(edit);
        bool ok = after.Contains('가');
        Key(VkBack);
        Key(VkBack);
        Key(VkHangul);
        Thread.Sleep(150);
        return ok;
    }

    static AutomationElement? Find(AutomationElement root, string name)
        => root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, name));

    static string Value(AutomationElement e) => e.TryGetCurrentPattern(ValuePattern.Pattern, out var p) ? ((ValuePattern)p).Current.Value : "";

    static void Click(AutomationElement e)
    {
        var r = e.Current.BoundingRectangle;
        SetCursorPos((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2));
        Thread.Sleep(80);
        mouse_event(2, 0, 0, 0, IntPtr.Zero);
        Thread.Sleep(40);
        mouse_event(4, 0, 0, 0, IntPtr.Zero);
        Thread.Sleep(300);
    }

    static void Key(byte vk)
    {
        keybd_event(vk, 0, 0, IntPtr.Zero);
        Thread.Sleep(30);
        keybd_event(vk, 0, 2, IntPtr.Zero);
        Thread.Sleep(60);
    }
}
