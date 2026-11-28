using System.Diagnostics;
using System.Runtime.InteropServices;
using ActivityBlocker.Core.Services;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace ActivityBlocker.WinUI.Services;

public sealed record ActiveWindowSnapshot(
    string ProcessName,
    int ProcessId,
    string WindowTitle,
    nint Hwnd,
    string? ProcessPath = null);

public sealed record RunningWindowInfo(
    string ProcessName,
    int ProcessId,
    string WindowTitle,
    nint Hwnd,
    string? ProcessPath = null);

public sealed class ProcessMonitorService
{
    private const int DwmwaCloaked = 14;
    private const uint ProcessQueryLimitedInformation = 0x1000;

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(
        nint hwnd,
        int dwAttribute,
        out int pvAttribute,
        int cbAttribute);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageNameW(nint hProcess, uint dwFlags, [Out] char[] lpExeName, ref uint lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(nint hObject);

    private static readonly WNDENUMPROC EnumVisibleWindowsProc = EnumVisibleWindowCallback;

    private readonly KeywordMatcherService _keywordMatcher;
    private readonly Dictionary<int, (string ExeName, string? ProcessPath)> _processPathCache = new();

    public ProcessMonitorService(KeywordMatcherService keywordMatcher)
    {
        _keywordMatcher = keywordMatcher;
    }

    public unsafe TimeSpan GetUserIdleDuration()
    {
        var info = new LASTINPUTINFO
        {
            cbSize = (uint)sizeof(LASTINPUTINFO)
        };

        if (!PInvoke.GetLastInputInfo(ref info))
        {
            return TimeSpan.Zero;
        }

        var tickCount = (uint)Environment.TickCount;
        var idleMs = unchecked(tickCount - info.dwTime);
        return TimeSpan.FromMilliseconds(idleMs);
    }

    public unsafe ActiveWindowSnapshot? GetForegroundWindowSnapshot()
    {
        var hwnd = PInvoke.GetForegroundWindow();
        if (hwnd == HWND.Null)
        {
            return null;
        }

        uint pid = 0;
        _ = PInvoke.GetWindowThreadProcessId(hwnd, &pid);
        if (pid == 0)
        {
            return null;
        }

        try
        {
            using var process = Process.GetProcessById((int)pid);
            var exeName = $"{process.ProcessName}.exe";
            var title = ReadWindowTitle(hwnd);
            var exePath = GetCachedProcessPath((int)pid, exeName);
            return new ActiveWindowSnapshot(exeName, (int)pid, title, hwnd.Value, exePath);
        }
        catch
        {
            return null;
        }
    }

    public IReadOnlyList<RunningWindowInfo> EnumerateVisibleWindowsAndProcesses()
    {
        var windowsByPid = new Dictionary<int, List<(nint Hwnd, string Title)>>();
        var handle = GCHandle.Alloc(windowsByPid);
        try
        {
            _ = PInvoke.EnumWindows(EnumVisibleWindowsProc, new LPARAM(GCHandle.ToIntPtr(handle)));
        }
        finally
        {
            if (handle.IsAllocated)
            {
                handle.Free();
            }
        }

        var results = new List<RunningWindowInfo>();
        var processes = Process.GetProcesses();
        var livePids = new HashSet<int>(processes.Length);
        foreach (var process in processes)
        {
            using (process)
            {
                try
                {
                    var pid = process.Id;
                    livePids.Add(pid);
                    var exeName = $"{process.ProcessName}.exe";
                    var exePath = GetCachedProcessPath(pid, exeName);
                    if (windowsByPid.TryGetValue(pid, out var wins) && wins.Count > 0)
                    {
                        foreach (var (hwnd, title) in wins)
                        {
                            results.Add(new RunningWindowInfo(exeName, pid, title, hwnd, exePath));
                        }
                    }
                    else if (!string.IsNullOrWhiteSpace(process.MainWindowTitle))
                    {
                        results.Add(new RunningWindowInfo(
                            exeName,
                            pid,
                            process.MainWindowTitle,
                            process.MainWindowHandle,
                            exePath));
                    }
                    else
                    {
                        results.Add(new RunningWindowInfo(exeName, pid, string.Empty, nint.Zero, exePath));
                    }
                }
                catch
                {
                    // Access denied or exited process
                }
            }
        }

        lock (_processPathCache)
        {
            if (_processPathCache.Count > livePids.Count)
            {
                foreach (var stalePid in _processPathCache.Keys.Where(id => !livePids.Contains(id)).ToList())
                {
                    _processPathCache.Remove(stalePid);
                }
            }
        }

        return results;
    }

    private static unsafe BOOL EnumVisibleWindowCallback(HWND hwnd, LPARAM lParam)
    {
        if (lParam.Value == nint.Zero ||
            !PInvoke.IsWindowVisible(hwnd) ||
            IsWindowCloaked(hwnd.Value))
        {
            return true;
        }

        uint pid = 0;
        _ = PInvoke.GetWindowThreadProcessId(hwnd, &pid);
        if (pid == 0)
        {
            return true;
        }

        var handle = GCHandle.FromIntPtr(lParam.Value);
        if (handle.Target is not Dictionary<int, List<(nint Hwnd, string Title)>> windowsByPid)
        {
            return false;
        }

        var title = ReadWindowTitle(hwnd);
        if (!windowsByPid.TryGetValue((int)pid, out var list))
        {
            list = new List<(nint, string)>();
            windowsByPid[(int)pid] = list;
        }

        list.Add((hwnd.Value, title));
        return true;
    }

    private static bool IsWindowCloaked(nint hwnd)
    {
        try
        {
            return DwmGetWindowAttribute(hwnd, DwmwaCloaked, out var cloaked, sizeof(int)) == 0 && cloaked != 0;
        }
        catch
        {
            return false;
        }
    }

    private string? GetCachedProcessPath(int pid, string exeName)
    {
        if (pid <= 4)
        {
            return null;
        }

        lock (_processPathCache)
        {
            if (_processPathCache.TryGetValue(pid, out var cached) &&
                string.Equals(cached.ExeName, exeName, StringComparison.OrdinalIgnoreCase))
            {
                return cached.ProcessPath;
            }
        }

        var queriedPath = TryQueryProcessPathLimited(pid);
        lock (_processPathCache)
        {
            _processPathCache[pid] = (exeName, queriedPath);
        }

        return queriedPath;
    }

    private static string? TryQueryProcessPathLimited(int pid)
    {
        var handle = OpenProcess(ProcessQueryLimitedInformation, bInheritHandle: false, pid);
        if (handle == nint.Zero)
        {
            return null;
        }

        try
        {
            var buffer = new char[512];
            var size = (uint)buffer.Length;
            return QueryFullProcessImageNameW(handle, 0, buffer, ref size) && size > 0
                ? new string(buffer, 0, (int)size)
                : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            _ = CloseHandle(handle);
        }
    }

    public IReadOnlyList<string> GetRunningAppNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    var name = $"{process.ProcessName}.exe";
                    if (!_keywordMatcher.IsProtectedSelfProgram(name))
                    {
                        names.Add(name);
                    }
                }
                catch
                {
                    // Skip inaccessible system processes
                }
            }
        }

        return names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<bool> CloseProcessGracefullyOrKillAsync(int processId, string exeName, CancellationToken ct = default)
    {
        if (_keywordMatcher.IsProtectedSelfProgram(exeName))
        {
            return false;
        }

        try
        {
            using var proc = Process.GetProcessById(processId);
            if (proc.HasExited)
            {
                return true;
            }

            if (proc.MainWindowHandle != nint.Zero)
            {
                PInvoke.PostMessage(new HWND(proc.MainWindowHandle), PInvoke.WM_CLOSE, 0, 0);
                await Task.Delay(350, ct);
            }

            if (!proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool CloseSpecificWindow(nint hwnd, string exeName)
    {
        if (hwnd == nint.Zero || _keywordMatcher.IsProtectedSelfProgram(exeName))
        {
            return false;
        }

        return PInvoke.PostMessage(new HWND(hwnd), PInvoke.WM_CLOSE, 0, 0);
    }

    private static unsafe string ReadWindowTitle(HWND hwnd)
    {
        var length = PInvoke.GetWindowTextLength(hwnd);
        if (length <= 0)
        {
            return string.Empty;
        }

        var buffer = new char[length + 1];
        fixed (char* ptr = buffer)
        {
            var copied = PInvoke.GetWindowText(hwnd, new PWSTR(ptr), buffer.Length);
            return copied > 0 ? new string(ptr, 0, copied) : string.Empty;
        }
    }
}
