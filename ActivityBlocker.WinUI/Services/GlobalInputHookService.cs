using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ActivityBlocker.WinUI.Services;

/// <summary>
/// Runs a dedicated low-overhead Win32 message-pump thread for global hotkeys (Ctrl+Shift+A)
/// and low-level keyboard activity timestamps without blocking the WinUI 3 UI thread.
/// </summary>
public sealed class GlobalInputHookService : IDisposable
{
    private const int RestoreHotkeyId = 0x4142;
    private const uint VkA = 0x41;

    private Thread? _hookThread;
    private uint _hookThreadId;
    private HHOOK _keyboardHook;
    private HOOKPROC? _hookProcDelegate;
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

    private unsafe void RunMessageLoop()
    {
        _hookThreadId = PInvoke.GetCurrentThreadId();

        // Register global restore hotkey: Ctrl + Shift + A
        _ = PInvoke.RegisterHotKey(
            HWND.Null,
            RestoreHotkeyId,
            HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_SHIFT,
            VkA);

        _hookProcDelegate = KeyboardHookCallback;
        var moduleHandle = PInvoke.GetModuleHandle((PCWSTR)null);
        _keyboardHook = PInvoke.SetWindowsHookEx(
            WINDOWS_HOOK_ID.WH_KEYBOARD_LL,
            _hookProcDelegate,
            new HINSTANCE(moduleHandle.DangerousGetHandle()),
            0);

        while (PInvoke.GetMessage(out var msg, HWND.Null, 0, 0) > 0)
        {
            if (msg.message == PInvoke.WM_HOTKEY && (int)msg.wParam.Value == RestoreHotkeyId)
            {
                RestoreShortcutPressed?.Invoke(this, EventArgs.Empty);
            }

            PInvoke.TranslateMessage(in msg);
            PInvoke.DispatchMessage(in msg);
        }

        if (_keyboardHook != HHOOK.Null)
        {
            PInvoke.UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = HHOOK.Null;
        }

        PInvoke.UnregisterHotKey(HWND.Null, RestoreHotkeyId);
    }

    private LRESULT KeyboardHookCallback(int nCode, WPARAM wParam, LPARAM lParam)
    {
        if (nCode >= 0 && (wParam.Value == PInvoke.WM_KEYDOWN || wParam.Value == PInvoke.WM_SYSKEYDOWN))
        {
            Interlocked.Exchange(ref _lastKeyboardActivityTicks, DateTimeOffset.UtcNow.Ticks);
        }

        return PInvoke.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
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
            PInvoke.PostThreadMessage(_hookThreadId, PInvoke.WM_QUIT, 0, 0);
        }

        _hookThread?.Join(500);
        _hookThread = null;
        _hookProcDelegate = null;
    }
}
