using System.Runtime.InteropServices;

namespace ActivityBlocker.WinUI.Services;

/// <summary>
/// Runs a dedicated low-overhead Win32 message-pump thread for global hotkeys (Ctrl+Shift+A)
/// and low-level keyboard activity timestamps without blocking the WinUI 3 UI thread.
/// </summary>
public sealed class GlobalInputHookService : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int RestoreHotkeyId = 0x4142;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint VkA = 0x41;
    private const uint WmQuit = 0x0012;
    private const uint WmKeyDown = 0x0100;
    private const uint WmSysKeyDown = 0x0104;
    private const uint WmHotkey = 0x0312;

    private delegate nint HookProc(int nCode, nuint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMsg
    {
        public nint Hwnd;
        public uint Message;
        public nuint WParam;
        public nint LParam;
        public uint Time;
        public NativePoint Pt;
        public uint LPrivate;
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(nint hWnd, int id);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int idHook, HookProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll")]
    private static extern nint CallNextHookEx(nint hhk, int nCode, nuint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out NativeMsg lpMsg, nint hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(in NativeMsg lpMsg);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessage(in NativeMsg lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostThreadMessage(uint idThread, uint msg, nuint wParam, nint lParam);

    private Thread? _hookThread;
    private uint _hookThreadId;
    private nint _keyboardHook;
    private HookProc? _hookProcDelegate;
    private long _lastKeyboardActivityTicks = DateTimeOffset.UtcNow.Ticks;
    private volatile bool _disposed;

    public event EventHandler? RestoreShortcutPressed;

    public DateTimeOffset LastKeyboardActivityUtc =>
        new(Interlocked.Read(ref _lastKeyboardActivityTicks), TimeSpan.Zero);

    public void Start()
    {
        if (_hookThread is not null || _disposed)
        {
            return;
        }

        _hookThread = new Thread(RunMessageLoop)
        {
            IsBackground = true,
            Name = "ActivityBlocker.GlobalInputHook"
        };
        _hookThread.SetApartmentState(ApartmentState.STA);
        _hookThread.Start();
    }

    private void RunMessageLoop()
    {
        _hookThreadId = GetCurrentThreadId();

        // Register global restore hotkey: Ctrl + Shift + A
        _ = RegisterHotKey(
            nint.Zero,
            RestoreHotkeyId,
            ModControl | ModShift,
            VkA);

        _hookProcDelegate = KeyboardHookCallback;
        var moduleHandle = GetModuleHandle(null);
        _keyboardHook = SetWindowsHookEx(
            WhKeyboardLl,
            _hookProcDelegate,
            moduleHandle,
            0);

        while (GetMessage(out var msg, nint.Zero, 0, 0) > 0)
        {
            if (msg.Message == WmHotkey && (int)msg.WParam == RestoreHotkeyId)
            {
                RestoreShortcutPressed?.Invoke(this, EventArgs.Empty);
            }

            _ = TranslateMessage(in msg);
            _ = DispatchMessage(in msg);
        }

        if (_keyboardHook != nint.Zero)
        {
            _ = UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = nint.Zero;
        }

        _ = UnregisterHotKey(nint.Zero, RestoreHotkeyId);
    }

    private nint KeyboardHookCallback(int nCode, nuint wParam, nint lParam)
    {
        if (nCode >= 0 && (wParam == WmKeyDown || wParam == WmSysKeyDown))
        {
            Interlocked.Exchange(ref _lastKeyboardActivityTicks, DateTimeOffset.UtcNow.Ticks);
        }

        return CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_hookThreadId != 0)
        {
            _ = PostThreadMessage(_hookThreadId, WmQuit, 0, 0);
        }

        _hookThread?.Join(500);
        _hookThread = null;
        _hookProcDelegate = null;
    }
}
