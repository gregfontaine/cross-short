using System.Runtime.InteropServices;

namespace CrossShort;

/// <summary>
/// Sends backspaces and replacement text to the focused window via SendInput.
/// Text goes out as KEYEVENTF_UNICODE events so it works regardless of layout;
/// newlines are sent as real Enter presses.
/// </summary>
public static class TextInjector
{
    private const int VK_BACK = 0x08;
    private const int VK_RETURN = 0x0D;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;
    private const int INPUT_KEYBOARD = 1;

    public static void ReplaceText(int backspaces, string text)
    {
        var inputs = new List<INPUT>();
        for (int i = 0; i < backspaces; i++)
        {
            inputs.Add(KeyDown(VK_BACK));
            inputs.Add(KeyUp(VK_BACK));
        }
        Send(inputs);
        inputs.Clear();

        // Small pause so slower apps (browsers, Electron) process the backspaces
        // before the replacement text arrives.
        Thread.Sleep(50);

        foreach (char c in text.Replace("\r\n", "\n"))
        {
            if (c == '\n')
            {
                inputs.Add(KeyDown(VK_RETURN));
                inputs.Add(KeyUp(VK_RETURN));
            }
            else
            {
                inputs.Add(UnicodeDown(c));
                inputs.Add(UnicodeUp(c));
            }
        }
        Send(inputs);
    }

    private static void Send(List<INPUT> inputs)
    {
        if (inputs.Count == 0) return;
        SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
    }

    private static INPUT KeyDown(ushort vk) => Key(vk, 0, 0);
    private static INPUT KeyUp(ushort vk) => Key(vk, 0, KEYEVENTF_KEYUP);
    private static INPUT UnicodeDown(char c) => Key(0, c, KEYEVENTF_UNICODE);
    private static INPUT UnicodeUp(char c) => Key(0, c, KEYEVENTF_UNICODE | KEYEVENTF_KEYUP);

    private static INPUT Key(ushort vk, ushort scan, uint flags) => new()
    {
        type = INPUT_KEYBOARD,
        u = new InputUnion
        {
            ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags, time = 0, dwExtraInfo = IntPtr.Zero }
        }
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public int type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx, dy;
        public uint mouseData, dwFlags, time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL, wParamH;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
}
