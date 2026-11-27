using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using ActivityBlocker.Core.Services;
using Interop.UIAutomationClient;

namespace ActivityBlocker.WinUI.Services;

public sealed record BrowserInspectionResult(
    string? ActiveUrl,
    IReadOnlyList<string> OpenTabTitles);

/// <summary>
/// Inspects live browser address bars and open tabs natively on Windows using UI Automation
/// without requiring any browser extension.
/// </summary>
public sealed class BrowserInspectorService
{
    private const int UiaControlTypePropertyId = 30003;
    private const int UiaAutomationIdPropertyId = 30011;
    private const int UiaClassNamePropertyId = 30012;
    private const int UiaEditControlTypeId = 50004;
    private const int UiaTabItemControlTypeId = 50019;
    private const int UiaValuePatternId = 10002;
    private const TreeScope DescendantsScope = (TreeScope)4;
    private const int MaxTabsToRead = 40;

    private readonly object _uiaLock = new();
    private readonly ConcurrentDictionary<nint, IUIAutomationElement> _addressBarCache = new();
    private IUIAutomation? _automation;

    public BrowserInspectionResult InspectBrowserWindow(
        string? processName,
        nint hwnd,
        bool includeOpenTabs)
    {
        if (hwnd == nint.Zero || !UsageStatisticsService.IsBrowserProcess(processName))
        {
            return new BrowserInspectionResult(null, Array.Empty<string>());
        }

        lock (_uiaLock)
        {
            try
            {
                var uia = GetOrCreateAutomation();
                if (uia is null)
                {
                    return new BrowserInspectionResult(null, Array.Empty<string>());
                }

                var exeName = Path.GetFileName(processName!.Trim()).ToLowerInvariant();
                IUIAutomationElement? root = null;

                var activeUrl = TryReadCachedAddressBar(hwnd);
                if (activeUrl is null)
                {
                    root = uia.ElementFromHandle((IntPtr)hwnd);
                    if (root is null)
                    {
                        return new BrowserInspectionResult(null, Array.Empty<string>());
                    }

                    activeUrl = FindAndReadAddressBar(uia, root, hwnd, exeName);
                }

                IReadOnlyList<string> openTabTitles = Array.Empty<string>();
                if (includeOpenTabs)
                {
                    root ??= uia.ElementFromHandle((IntPtr)hwnd);
                    if (root is not null)
                    {
                        openTabTitles = ReadOpenTabTitles(uia, root);
                    }
                }

                return new BrowserInspectionResult(activeUrl, openTabTitles);
            }
            catch (COMException)
            {
                _addressBarCache.TryRemove(hwnd, out _);
                return new BrowserInspectionResult(null, Array.Empty<string>());
            }
            catch
            {
                return new BrowserInspectionResult(null, Array.Empty<string>());
            }
        }
    }

    public void PruneStaleHandles(IEnumerable<nint> activeHwnds)
    {
        var live = activeHwnds as HashSet<nint> ?? new HashSet<nint>(activeHwnds);
        foreach (var cachedHwnd in _addressBarCache.Keys)
        {
            if (!live.Contains(cachedHwnd))
            {
                _addressBarCache.TryRemove(cachedHwnd, out _);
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

    private string? TryReadCachedAddressBar(nint hwnd)
    {
        if (!_addressBarCache.TryGetValue(hwnd, out var cachedElement))
        {
            return null;
        }

        try
        {
            var value = ReadElementValueOrName(cachedElement);
            return NormalizeCandidateUrl(value, trustedOmnibox: true);
        }
        catch
        {
            _addressBarCache.TryRemove(hwnd, out _);
            return null;
        }
    }

    private string? FindAndReadAddressBar(
        IUIAutomation uia,
        IUIAutomationElement root,
        nint hwnd,
        string exeName)
    {
        var isGecko = exeName is "firefox.exe" or "waterfox.exe";

        if (isGecko)
        {
            var urlBarCond = uia.CreatePropertyCondition(UiaAutomationIdPropertyId, "urlbar-input");
            var urlBar = root.FindFirst(DescendantsScope, urlBarCond);
            if (urlBar is not null)
            {
                CacheElement(hwnd, urlBar);
                var val = ReadElementValueOrName(urlBar);
                if (val is not null)
                {
                    return NormalizeCandidateUrl(val, trustedOmnibox: true);
                }
            }
        }
        else
        {
            var omniboxCond = uia.CreatePropertyCondition(UiaClassNamePropertyId, "OmniboxViewViews");
            var omnibox = root.FindFirst(DescendantsScope, omniboxCond);
            if (omnibox is not null)
            {
                CacheElement(hwnd, omnibox);
                var val = ReadElementValueOrName(omnibox);
                if (val is not null)
                {
                    return NormalizeCandidateUrl(val, trustedOmnibox: true);
                }
            }

            var addrBarCond = uia.CreateAndCondition(
                uia.CreatePropertyCondition(UiaControlTypePropertyId, UiaEditControlTypeId),
                uia.CreatePropertyCondition(UiaAutomationIdPropertyId, "address_bar"));
            var addrBar = root.FindFirst(DescendantsScope, addrBarCond);
            if (addrBar is not null)
            {
                CacheElement(hwnd, addrBar);
                var val = ReadElementValueOrName(addrBar);
                if (val is not null)
                {
                    return NormalizeCandidateUrl(val, trustedOmnibox: true);
                }
            }
        }

        // Fallback across localized or custom browser builds: inspect Edit controls whose value is a URL
        var editCond = uia.CreatePropertyCondition(UiaControlTypePropertyId, UiaEditControlTypeId);
        var edits = root.FindAll(DescendantsScope, editCond);
        if (edits is not null)
        {
            var limit = Math.Min(edits.Length, 12);
            for (var i = 0; i < limit; i++)
            {
                var edit = edits.GetElement(i);
                var val = ReadElementValueOrName(edit);
                var normalized = NormalizeCandidateUrl(val, trustedOmnibox: false);
                if (normalized is not null)
                {
                    CacheElement(hwnd, edit);
                    return normalized;
                }
            }
        }

        return null;
    }

    private void CacheElement(nint hwnd, IUIAutomationElement element)
    {
        if (_addressBarCache.Count > 64)
        {
            _addressBarCache.Clear();
        }
        _addressBarCache[hwnd] = element;
    }

    private static IReadOnlyList<string> ReadOpenTabTitles(IUIAutomation uia, IUIAutomationElement root)
    {
        var tabCond = uia.CreatePropertyCondition(UiaControlTypePropertyId, UiaTabItemControlTypeId);
        var tabs = root.FindAll(DescendantsScope, tabCond);
        if (tabs is null || tabs.Length <= 0)
        {
            return Array.Empty<string>();
        }

        var count = Math.Min(tabs.Length, MaxTabsToRead);
        var titles = new List<string>(count);
        for (var i = 0; i < count; i++)
        {
            try
            {
                var item = tabs.GetElement(i);
                var name = item?.CurrentName;
                if (!string.IsNullOrWhiteSpace(name))
                {
                    titles.Add(name.Trim());
                }
            }
            catch
            {
                // Ignore transient tab closures while iterating
            }
        }

        return titles;
    }

    private static string? ReadElementValueOrName(IUIAutomationElement element)
    {
        try
        {
            var patternObj = element.GetCurrentPattern(UiaValuePatternId);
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
}
