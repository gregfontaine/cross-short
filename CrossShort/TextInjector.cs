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
    private const int VK_CONTROL = 0x11;
    private const int VK_V = 0x56;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;
    private const int INPUT_KEYBOARD = 1;

    private static int _busy;

    public static void ReplaceText(int backspaces, string text)
    {
        // Ignore triggers that fire while a previous expansion is still being
        // injected — overlapping backspaces/pastes garble both.
        if (Interlocked.Exchange(ref _busy, 1) == 1)
            return;
        try { ReplaceTextCore(backspaces, text); }
        finally { Interlocked.Exchange(ref _busy, 0); }
    }

    private static void ReplaceTextCore(int backspaces, string text)
    {
        // Pace the backspaces out one by one: slow input pipelines (WinUI
        // Notepad) coalesce rapid bursts of identical key events and drop some.
        for (int i = 0; i < backspaces; i++)
        {
            Send(new List<INPUT> { KeyDown(VK_BACK), KeyUp(VK_BACK) });
            Thread.Sleep(20);
        }

        // Let the last backspace settle before the replacement arrives.
        Thread.Sleep(100);

        // Always paste rather than type the replacement: rapid synthetic
        // keystrokes get dropped/repeated by slow input pipelines (e.g. the
        // Windows 11 Notepad), and Enter presses would submit in chat apps.
        PasteViaClipboard(text.Replace("\r\n", "\n").Replace("\n", "\r\n"));
    }

    private static void PasteViaClipboard(string text)
    {
        // Signals once Ctrl+V has been sent, so the caller can return (and
        // accept the next expansion) while the delayed clipboard restore
        // continues in the background.
        var pasteSent = new ManualResetEventSlim(false); // not disposed: the thread may Set() after we return
        var t = new Thread(() =>
        {
            string? saved = null;
            try { if (Clipboard.ContainsText()) saved = Clipboard.GetText(); }
            catch { }

            Clipboard.SetText(text);

            var inputs = new List<INPUT> { KeyDown(VK_CONTROL), KeyDown(VK_V), KeyUp(VK_V), KeyUp(VK_CONTROL) };
            Send(inputs);
            pasteSent.Set();

            // Give even slow apps ample time to read the clipboard before
            // restoring it — restoring too early makes them paste the OLD
            // clipboard content instead.
            Thread.Sleep(1500);
            try
            {
                // Only restore if the clipboard still holds our pasted text;
                // if the user copied something in the meantime, leave it alone.
                if (Clipboard.ContainsText() && Clipboard.GetText() == text)
                {
                    if (saved != null) Clipboard.SetText(saved);
                    else Clipboard.Clear();
                }
            }
            catch { }
        });
        t.SetApartmentState(ApartmentState.STA); // Clipboard requires STA
        t.Start();
        pasteSent.Wait(3000);
        Thread.Sleep(150); // let the paste land before allowing the next expansion
    }

    private static void Send(List<INPUT> inputs)
    {
        if (inputs.Count == 0) return;
        SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
    }

    private static INPUT KeyDown(ushort vk) => Key(vk, 0, 0);
    private static INPUT KeyUp(ushort vk) => Key(vk, 0, KEYEVENTF_KEYUP);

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
