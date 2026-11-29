using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using TimeFence.Core.Services;
using Interop.UIAutomationClient;

namespace TimeFence.WinUI.Services;

public sealed record BrowserInspectionResult(
    string? ActiveUrl,
    IReadOnlyList<string> OpenTabTitles);

/// <summary>
/// Inspects live browser address bars and open tabs natively on Windows using UI Automation
/// on a dedicated MTA worker thread with deterministic COM cleanup and bounded timeouts.
/// </summary>
public sealed class BrowserInspectorService : IDisposable
{
    private const int UiaControlTypePropertyId = 30003;
    private const int UiaAutomationIdPropertyId = 30011;
    private const int UiaClassNamePropertyId = 30012;
    private const int UiaEditControlTypeId = 50004;
    private const int UiaTabItemControlTypeId = 50019;
    private const int UiaDocumentControlTypeId = 50030;
    private const int UiaValuePatternId = 10002;
    private const TreeScope DescendantsScope = (TreeScope)4;
    private const int MaxTabsToRead = 40;
    private const int MaxTabScanDepth = 12;
    private const int MaxTabScanNodes = 400;
    private const int UiaCallTimeoutMs = 500;
    private const long NegativeHwndCooldownMs = 15_000;

    private readonly record struct AddressBarReadResult(bool FoundElement, string? Url);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint hWnd);

    private abstract class WorkerRequest { }

    private sealed class InspectRequest : WorkerRequest
    {
        public string ExeName { get; init; } = string.Empty;
        public nint Hwnd { get; init; }
        public bool IncludeOpenTabs { get; init; }
        public ManualResetEventSlim Done { get; } = new(false);
        public BrowserInspectionResult Result { get; set; } = EmptyResult;
    }

    private sealed class PruneRequest : WorkerRequest
    {
        public HashSet<nint> LiveHwnds { get; init; } = new();
    }

    private static readonly BrowserInspectionResult EmptyResult = new(null, Array.Empty<string>());

    private readonly BlockingCollection<WorkerRequest> _queue = new(boundedCapacity: 16);
    private readonly Dictionary<nint, IUIAutomationElement> _addressBarCache = new();
    private readonly Dictionary<nint, long> _negativeHwndCooldownUntilMs = new();
    private readonly Thread _workerThread;
    private IUIAutomation? _automation;
    private IUIAutomationTreeWalker? _controlWalker;
    private volatile bool _disposed;
    private volatile int _isWorkerBusy;
    private long _lastTimeoutLogMs;

    public BrowserInspectorService()
    {
        _workerThread = new Thread(RunWorkerLoop)
        {
            IsBackground = true,
            Name = "TimeFence.UiaWorker"
        };
        if (OperatingSystem.IsWindows())
        {
            _workerThread.SetApartmentState(ApartmentState.MTA);
        }
        _workerThread.Start();
    }

    public BrowserInspectionResult InspectBrowserWindow(
        string? processName,
        nint hwnd,
        bool includeOpenTabs)
    {
        if (_disposed || hwnd == nint.Zero || !UsageStatisticsService.IsBrowserProcess(processName))
        {
            return EmptyResult;
        }

        if (_isWorkerBusy != 0 || !IsWindow(hwnd))
        {
            return EmptyResult;
        }

        var req = new InspectRequest
        {
            ExeName = Path.GetFileName(processName!.Trim()).ToLowerInvariant(),
            Hwnd = hwnd,
            IncludeOpenTabs = includeOpenTabs
        };

        try
        {
            if (!_queue.TryAdd(req))
            {
                req.Done.Dispose();
                return EmptyResult;
            }
        }
        catch (InvalidOperationException)
        {
            req.Done.Dispose();
            return EmptyResult;
        }

        if (req.Done.Wait(UiaCallTimeoutMs))
        {
            var res = req.Result;
            req.Done.Dispose();
            return res;
        }

        var nowMs = Environment.TickCount64;
        if (nowMs - Interlocked.Read(ref _lastTimeoutLogMs) > 30_000)
        {
            Interlocked.Exchange(ref _lastTimeoutLogMs, nowMs);
            AppDiagnosticLogService.LogWarning("BrowserInspector", $"UIA inspection timed out for '{req.ExeName}' (hwnd=0x{hwnd:X}); skipping tick cleanly.");
        }

        // Note: req.Done is intentionally not disposed on timeout because the worker may still call Set() when it finishes;
        // GC finalizes the lightweight ManualResetEventSlim once the worker drops its reference.
        return EmptyResult;
    }

    public void PruneStaleHandles(IEnumerable<nint> activeHwnds)
    {
        if (_disposed)
        {
            return;
        }

        var live = activeHwnds as HashSet<nint> ?? new HashSet<nint>(activeHwnds);
        try
        {
            _queue.TryAdd(new PruneRequest { LiveHwnds = live });
        }
        catch (InvalidOperationException)
        {
            // Shutting down
        }
    }

    private void RunWorkerLoop()
    {
        try
        {
            foreach (var request in _queue.GetConsumingEnumerable())
            {
                if (_disposed)
                {
                    if (request is InspectRequest pending)
                    {
                        pending.Done.Set();
                    }
                    break;
                }

                _isWorkerBusy = 1;
                try
                {
                    switch (request)
                    {
                        case InspectRequest inspect:
                            inspect.Result = ExecuteInspectOnWorker(inspect);
                            inspect.Done.Set();
                            break;
                        case PruneRequest prune:
                            ExecutePruneOnWorker(prune.LiveHwnds);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    if (request is InspectRequest failedInspect)
                    {
                        failedInspect.Result = EmptyResult;
                        failedInspect.Done.Set();
                    }
                    AppDiagnosticLogService.LogWarning("BrowserInspector", "Unexpected UIA worker error", ex);
                }
                finally
                {
                    _isWorkerBusy = 0;
                }
            }
        }
        finally
        {
            ReleaseAllCachedComOnWorker();
        }
    }

    private BrowserInspectionResult ExecuteInspectOnWorker(InspectRequest req)
    {
        if (!IsWindow(req.Hwnd))
        {
            RemoveCachedElementOnWorker(req.Hwnd);
            _negativeHwndCooldownUntilMs.Remove(req.Hwnd);
            return EmptyResult;
        }

        IUIAutomationElement? root = null;
        try
        {
            var uia = GetOrCreateAutomation();
            if (uia is null)
            {
                return EmptyResult;
            }

            var cachedRead = TryReadCachedAddressBar(req.Hwnd);
            var activeUrl = cachedRead.Url;
            if (cachedRead.FoundElement)
            {
                _negativeHwndCooldownUntilMs.Remove(req.Hwnd);
            }

            var nowMs = Environment.TickCount64;
            var inNegativeCooldown = _negativeHwndCooldownUntilMs.TryGetValue(req.Hwnd, out var untilMs) && nowMs < untilMs;

            if (!cachedRead.FoundElement && !inNegativeCooldown)
            {
                root = uia.ElementFromHandle((IntPtr)req.Hwnd);
                if (root is null)
                {
                    _negativeHwndCooldownUntilMs[req.Hwnd] = nowMs + NegativeHwndCooldownMs;
                    return EmptyResult;
                }

                var foundRead = FindAndReadAddressBar(uia, root, req.Hwnd, req.ExeName);
                activeUrl = foundRead.Url;
                if (foundRead.FoundElement)
                {
                    _negativeHwndCooldownUntilMs.Remove(req.Hwnd);
                }
                else
                {
                    _negativeHwndCooldownUntilMs[req.Hwnd] = nowMs + NegativeHwndCooldownMs;
                }
            }

            IReadOnlyList<string> openTabTitles = Array.Empty<string>();
            if (req.IncludeOpenTabs)
            {
                root ??= uia.ElementFromHandle((IntPtr)req.Hwnd);
                if (root is not null)
                {
                    openTabTitles = ReadOpenTabTitles(uia, root);
                }
            }

            return new BrowserInspectionResult(activeUrl, openTabTitles);
        }
        catch (COMException comEx)
        {
            RemoveCachedElementOnWorker(req.Hwnd);
            // RpcServerUnavailable / InvalidComObject / ChangedMode -> recycle automation proxy cleanly
            if (unchecked((uint)comEx.HResult) is 0x800706BA or 0x8001010E or 0x800401F0)
            {
                ReleaseComSafe(_controlWalker);
                _controlWalker = null;
                ReleaseComSafe(_automation);
                _automation = null;
            }
            return EmptyResult;
        }
        catch
        {
            RemoveCachedElementOnWorker(req.Hwnd);
            return EmptyResult;
        }
        finally
        {
            ReleaseComSafe(root);
        }
    }

    private void ExecutePruneOnWorker(HashSet<nint> live)
    {
        if (_addressBarCache.Count > 0)
        {
            var staleKeys = _addressBarCache.Keys.Where(k => !live.Contains(k)).ToList();
            foreach (var key in staleKeys)
            {
                RemoveCachedElementOnWorker(key);
            }
        }

        if (_negativeHwndCooldownUntilMs.Count > 0)
        {
            var nowMs = Environment.TickCount64;
            var staleNegative = _negativeHwndCooldownUntilMs
                .Where(kvp => !live.Contains(kvp.Key) || nowMs >= kvp.Value)
                .Select(kvp => kvp.Key)
                .ToList();
            foreach (var key in staleNegative)
            {
                _negativeHwndCooldownUntilMs.Remove(key);
            }
        }
    }

    private IUIAutomation? GetOrCreateAutomation()
    {
        if (_automation is not null)
        {
            return _automation;
        }

        try
        {
            _automation = new CUIAutomation8();
            return _automation;
        }
        catch
        {
            return null;
        }
    }

    private AddressBarReadResult TryReadCachedAddressBar(nint hwnd)
    {
        if (!_addressBarCache.TryGetValue(hwnd, out var cachedElement))
        {
            return default;
        }

        try
        {
            if (cachedElement.CurrentIsOffscreen != 0)
            {
                RemoveCachedElementOnWorker(hwnd);
                return default;
            }

            var value = ReadElementValueOrName(cachedElement);
            return new AddressBarReadResult(true, NormalizeCandidateUrl(value, trustedOmnibox: true));
        }
        catch
        {
            RemoveCachedElementOnWorker(hwnd);
            return default;
        }
    }

    private AddressBarReadResult FindAndReadAddressBar(
        IUIAutomation uia,
        IUIAutomationElement root,
        nint hwnd,
        string exeName)
    {
        var isGecko = exeName is "firefox.exe" or "waterfox.exe";

        if (isGecko)
        {
            IUIAutomationCondition? urlBarCond = null;
            IUIAutomationElement? urlBar = null;
            try
            {
                urlBarCond = uia.CreatePropertyCondition(UiaAutomationIdPropertyId, "urlbar-input");
                urlBar = root.FindFirst(DescendantsScope, urlBarCond);
                if (urlBar is not null)
                {
                    var val = ReadElementValueOrName(urlBar);
                    CacheElementOnWorker(hwnd, urlBar);
                    urlBar = null; // Ownership transferred to cache
                    return new AddressBarReadResult(true, NormalizeCandidateUrl(val, trustedOmnibox: true));
                }
            }
            finally
            {
                ReleaseComSafe(urlBar);
                ReleaseComSafe(urlBarCond);
            }
        }
        else
        {
            IUIAutomationCondition? omniboxCond = null;
            IUIAutomationElement? omnibox = null;
            try
            {
                omniboxCond = uia.CreatePropertyCondition(UiaClassNamePropertyId, "OmniboxViewViews");
                omnibox = root.FindFirst(DescendantsScope, omniboxCond);
                if (omnibox is not null)
                {
                    var val = ReadElementValueOrName(omnibox);
                    CacheElementOnWorker(hwnd, omnibox);
                    omnibox = null; // Ownership transferred to cache
                    return new AddressBarReadResult(true, NormalizeCandidateUrl(val, trustedOmnibox: true));
                }
            }
            finally
            {
                ReleaseComSafe(omnibox);
                ReleaseComSafe(omniboxCond);
            }

            IUIAutomationCondition? editCond = null;
            IUIAutomationCondition? idCond = null;
            IUIAutomationCondition? addrBarCond = null;
            IUIAutomationElement? addrBar = null;
            try
            {
                editCond = uia.CreatePropertyCondition(UiaControlTypePropertyId, UiaEditControlTypeId);
                idCond = uia.CreatePropertyCondition(UiaAutomationIdPropertyId, "address_bar");
                addrBarCond = uia.CreateAndCondition(editCond, idCond);
                addrBar = root.FindFirst(DescendantsScope, addrBarCond);
                if (addrBar is not null)
                {
                    var val = ReadElementValueOrName(addrBar);
                    CacheElementOnWorker(hwnd, addrBar);
                    addrBar = null; // Ownership transferred to cache
                    return new AddressBarReadResult(true, NormalizeCandidateUrl(val, trustedOmnibox: true));
                }
            }
            finally
            {
                ReleaseComSafe(addrBar);
                ReleaseComSafe(addrBarCond);
                ReleaseComSafe(idCond);
                ReleaseComSafe(editCond);
            }
        }

        return default;
    }

    private void CacheElementOnWorker(nint hwnd, IUIAutomationElement element)
    {
        if (_addressBarCache.TryGetValue(hwnd, out var existing) && !ReferenceEquals(existing, element))
        {
            ReleaseComSafe(existing);
        }

        if (_addressBarCache.Count >= 48 && !_addressBarCache.ContainsKey(hwnd))
        {
            var oldestKey = _addressBarCache.Keys.First();
            RemoveCachedElementOnWorker(oldestKey);
        }

        _addressBarCache[hwnd] = element;
    }

    private void RemoveCachedElementOnWorker(nint hwnd)
    {
        if (_addressBarCache.Remove(hwnd, out var oldElement))
        {
            ReleaseComSafe(oldElement);
        }
    }

    private void ReleaseAllCachedComOnWorker()
    {
        foreach (var el in _addressBarCache.Values)
        {
            ReleaseComSafe(el);
        }
        _addressBarCache.Clear();
        _negativeHwndCooldownUntilMs.Clear();
        ReleaseComSafe(_controlWalker);
        _controlWalker = null;
        ReleaseComSafe(_automation);
        _automation = null;
    }

    private IUIAutomationTreeWalker? GetOrCreateControlWalker(IUIAutomation uia)
    {
        if (_controlWalker is not null)
        {
            return _controlWalker;
        }

        try
        {
            _controlWalker = uia.ControlViewWalker;
            return _controlWalker;
        }
        catch
        {
            return null;
        }
    }

    private IReadOnlyList<string> ReadOpenTabTitles(IUIAutomation uia, IUIAutomationElement root)
    {
        var walker = GetOrCreateControlWalker(uia);
        if (walker is null)
        {
            return Array.Empty<string>();
        }

        var titles = new List<string>();
        var queue = new Queue<(IUIAutomationElement Element, int Depth, bool ReleaseSelf)>();
        queue.Enqueue((root, 0, false));
        var visited = 0;

        try
        {
            while (queue.Count > 0 && titles.Count < MaxTabsToRead && visited < MaxTabScanNodes)
            {
                var (current, depth, releaseSelf) = queue.Dequeue();
                visited++;
                try
                {
                    int controlType;
                    try
                    {
                        controlType = current.CurrentControlType;
                    }
                    catch
                    {
                        continue;
                    }

                    // Never descend into rendered web page DOM (which can expose web ARIA role="tab" elements).
                    if (depth > 0 && controlType == UiaDocumentControlTypeId)
                    {
                        continue;
                    }

                    if (controlType == UiaTabItemControlTypeId)
                    {
                        try
                        {
                            var name = current.CurrentName;
                            if (!string.IsNullOrWhiteSpace(name))
                            {
                                titles.Add(name.Trim());
                            }
                        }
                        catch
                        {
                            // Ignore transient tab closures while iterating
                        }
                        continue;
                    }

                    if (depth >= MaxTabScanDepth)
                    {
                        continue;
                    }

                    IUIAutomationElement? child = null;
                    try
                    {
                        child = walker.GetFirstChildElement(current);
                        while (child is not null)
                        {
                            queue.Enqueue((child, depth + 1, true));
                            var next = walker.GetNextSiblingElement(child);
                            child = next;
                        }
                    }
                    catch
                    {
                        // Ignore transient UIA tree mutation errors; remaining queued items are still tracked for release
                    }
                }
                finally
                {
                    if (releaseSelf)
                    {
                        ReleaseComSafe(current);
                    }
                }
            }
        }
        finally
        {
            while (queue.Count > 0)
            {
                var (remaining, _, releaseSelf) = queue.Dequeue();
                if (releaseSelf)
                {
                    ReleaseComSafe(remaining);
                }
            }
        }

        return titles;
    }

    private static string? ReadElementValueOrName(IUIAutomationElement element)
    {
        object? patternObj = null;
        try
        {
            patternObj = element.GetCurrentPattern(UiaValuePatternId);
            if (patternObj is IUIAutomationValuePattern valuePattern)
            {
                var val = valuePattern.CurrentValue;
                if (!string.IsNullOrWhiteSpace(val))
                {
                    return val.Trim();
                }
            }
        }
        catch
        {
            // Fallback to CurrentName
        }
        finally
        {
            ReleaseComSafe(patternObj);
        }

        try
        {
            var name = element.CurrentName;
            return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }
        catch
        {
            return null;
        }
    }

    private static string? NormalizeCandidateUrl(string? candidate, bool trustedOmnibox)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return null;
        }

        var trimmed = candidate.Trim();
        if (trimmed.Contains(' '))
        {
            return null;
        }

        var domain = UsageStatisticsService.NormalizeDomainFromUrl(trimmed);
        if (!string.IsNullOrWhiteSpace(domain))
        {
            return trimmed;
        }

        if (trustedOmnibox &&
            (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
             trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
        {
            return trimmed;
        }

        return null;
    }

    private static void ReleaseComSafe(object? comObj)
    {
        if (comObj is null) return;
        try
        {
            if (Marshal.IsComObject(comObj))
            {
                Marshal.ReleaseComObject(comObj);
            }
        }
        catch
        {
            // Ignore disconnected RCW release failures
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _queue.CompleteAdding();
            _workerThread.Join(750);
        }
        catch
        {
            // Ignore shutdown join errors
        }
    }
}
