using System.Runtime.InteropServices;
using ActivityBlocker.Core.Services;

namespace ActivityBlocker.WinUI.Services;

/// <summary>
/// Runs a dedicated low-overhead Win32 message-pump thread for the global restore hotkey (Ctrl+Shift+A)
/// without blocking the WinUI 3 UI thread or installing process-wide low-level input hooks.
/// </summary>
public sealed class GlobalInputHookService : IDisposable
{
    private const int RestoreHotkeyId = 0x4142;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint VkA = 0x41;
    private const uint WmQuit = 0x0012;
    private const uint WmHotkey = 0x0312;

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

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(nint hWnd, int id);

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
    private volatile bool _disposed;

    public event EventHandler? RestoreShortcutPressed;

    public void Start()
    {
        if (_hookThread is not null || _disposed)
        {
            return;
        }

        _hookThread = new Thread(RunMessageLoop)
        {
            IsBackground = true,
            Name = "ActivityBlocker.GlobalHotkey"
        };
        if (OperatingSystem.IsWindows())
        {
            _hookThread.SetApartmentState(ApartmentState.STA);
        }
        _hookThread.Start();
    }

    private void RunMessageLoop()
    {
        _hookThreadId = GetCurrentThreadId();

        try
        {
            // Register global restore hotkey: Ctrl + Shift + A
            _ = RegisterHotKey(
                nint.Zero,
                RestoreHotkeyId,
                ModControl | ModShift,
                VkA);

            while (!_disposed && GetMessage(out var msg, nint.Zero, 0, 0) > 0)
            {
                if (msg.Message == WmHotkey && (int)msg.WParam == RestoreHotkeyId)
                {
                    RestoreShortcutPressed?.Invoke(this, EventArgs.Empty);
                }

                _ = TranslateMessage(in msg);
                _ = DispatchMessage(in msg);
            }
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("GlobalInputHook", "Hotkey message loop error", ex);
        }
        finally
        {
            try
            {
                _ = UnregisterHotKey(nint.Zero, RestoreHotkeyId);
            }
            catch
            {
                // Ignore unregister failure during teardown
            }
        }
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
    }
}
