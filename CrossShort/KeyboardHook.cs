using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace CrossShort;

/// <summary>
/// Low-level keyboard hook. Translates keystrokes to characters (respecting the
/// active keyboard layout) and raises events the expansion engine consumes.
/// Injected keystrokes (our own SendInput output) are ignored.
/// </summary>
public sealed class KeyboardHook : IDisposable
{
    public event Action<char>? CharTyped;
    public event Action? BackspacePressed;
    public event Action? BufferResetKey;

    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const uint LLKHF_INJECTED = 0x10;

    private const int VK_BACK = 0x08;
    private const int VK_TAB = 0x09;
    private const int VK_RETURN = 0x0D;
    private const int VK_ESCAPE = 0x1B;
    private const int VK_END = 0x23;
    private const int VK_HOME = 0x24;
    private const int VK_LEFT = 0x25;
    private const int VK_UP = 0x26;
    private const int VK_RIGHT = 0x27;
    private const int VK_DOWN = 0x28;
    private const int VK_DELETE = 0x2E;

    private readonly LowLevelKeyboardProc _proc;
    private IntPtr _hookId = IntPtr.Zero;

    public KeyboardHook()
    {
        _proc = HookCallback;
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule!;
        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(curModule.ModuleName), 0);
        if (_hookId == IntPtr.Zero)
            throw new InvalidOperationException("Failed to install keyboard hook: " + Marshal.GetLastWin32Error());
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN))
        {
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if ((info.flags & LLKHF_INJECTED) == 0)
            {
                int vk = (int)info.vkCode;
                switch (vk)
                {
                    case VK_BACK:
                        BackspacePressed?.Invoke();
                        break;
                    case VK_TAB:
                    case VK_RETURN:
                    case VK_ESCAPE:
                    case VK_END:
                    case VK_HOME:
                    case VK_LEFT:
                    case VK_UP:
                    case VK_RIGHT:
                    case VK_DOWN:
                    case VK_DELETE:
                        BufferResetKey?.Invoke();
                        break;
                    default:
                        char? c = TranslateToChar(info);
                        if (c.HasValue)
                            CharTyped?.Invoke(c.Value);
                        break;
                }
            }
        }
        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private static char? TranslateToChar(KBDLLHOOKSTRUCT info)
    {
        var keyState = new byte[256];
        if (!GetKeyboardState(keyState))
            return null;

        // GetKeyboardState in a LL hook can lag for modifiers; query them directly.
        // VK_SHIFT=0x10, VK_CONTROL=0x11, VK_MENU=0x12, VK_CAPITAL=0x14
        keyState[0x10] = (byte)((GetKeyState(0x10) & 0x8000) != 0 ? 0x80 : 0);
        keyState[0x11] = (byte)((GetKeyState(0x11) & 0x8000) != 0 ? 0x80 : 0);
        keyState[0x12] = (byte)((GetKeyState(0x12) & 0x8000) != 0 ? 0x80 : 0);
        keyState[0x14] = (byte)((GetKeyState(0x14) & 0x0001) != 0 ? 0x01 : 0);

        // Don't translate Ctrl/Alt chords (shortcuts like Ctrl+C), but do allow
        // AltGr (Ctrl+Alt together), used for chars like @ on some layouts.
        bool ctrl = keyState[0x11] == 0x80;
        bool alt = keyState[0x12] == 0x80;
        if ((ctrl && !alt) || (alt && !ctrl))
            return null;

        return TranslateCore(info, keyState);
    }

    private static char? TranslateCore(KBDLLHOOKSTRUCT info, byte[] keyState)
    {
        IntPtr layout = GetForegroundKeyboardLayout();
        var sb = new StringBuilder(8);
        int rc = ToUnicodeEx(info.vkCode, info.scanCode, keyState, sb, sb.Capacity, 0, layout);
        if (rc < 0)
        {
            // Dead key (e.g. ^ on AZERTY). Calling ToUnicodeEx consumed the dead-key
            // state; call it again with the same key to restore it, and emit nothing.
            ToUnicodeEx(info.vkCode, info.scanCode, keyState, sb, sb.Capacity, 0, layout);
            return null;
        }
        if (rc >= 1)
        {
            char c = sb[0];
            if (!char.IsControl(c))
                return c;
        }
        return null;
    }

    private static IntPtr GetForegroundKeyboardLayout()
    {
        IntPtr hwnd = GetForegroundWindow();
        uint threadId = GetWindowThreadProcessId(hwnd, out _);
        return GetKeyboardLayout(threadId);
    }

    public void Dispose()
    {
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetModuleHandle(string lpModuleName);

    [DllImport("user32.dll")]
    private static extern bool GetKeyboardState(byte[] lpKeyState);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll")]
    private static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState, StringBuilder pwszBuff, int cchBuff, uint wFlags, IntPtr dwhkl);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint idThread);
}
