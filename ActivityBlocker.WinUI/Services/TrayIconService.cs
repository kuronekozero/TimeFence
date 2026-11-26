using System.Drawing;
using ActivityBlocker.Core.Services;
using CommunityToolkit.Mvvm.Input;
using H.NotifyIcon;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ActivityBlocker.WinUI.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly LocalizationService _localization;
    private DispatcherQueue? _dispatcherQueue;
    private TaskbarIcon? _taskbarIcon;
    private Icon? _nativeIcon;
    private MenuFlyoutItem? _showItem;
    private MenuFlyoutItem? _settingsItem;
    private MenuFlyoutItem? _exitItem;

    public event EventHandler? ShowRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? ExitRequested;

    public TrayIconService(LocalizationService localization)
    {
        _localization = localization;
        _localization.LanguageChanged += (_, _) => DispatchToUi(UpdateLocalizedLabels);
    }

    public void Initialize(Window hostWindow)
    {
        _dispatcherQueue = hostWindow.DispatcherQueue;

        if (_taskbarIcon is not null)
        {
            return;
        }

        var iconPath = Path.Combine(AppContext.BaseDirectory, "logo", "logo_icon.ico");
        if (File.Exists(iconPath))
        {
            _nativeIcon = new Icon(iconPath);
        }

        // Use Command + ContextMenuMode.PopupMenu so H.NotifyIcon dispatches clicks reliably
        // even when the WinUI host window is hidden in the background.
        _showItem = new MenuFlyoutItem
        {
            Text = _localization.GetClean("tray_menu_show", "Show Activity Blocker"),
            Command = new RelayCommand(() => DispatchToUi(() => ShowRequested?.Invoke(this, EventArgs.Empty)))
        };

        _settingsItem = new MenuFlyoutItem
        {
            Text = _localization.GetClean("tray_menu_settings", "Settings"),
            Command = new RelayCommand(() => DispatchToUi(() => SettingsRequested?.Invoke(this, EventArgs.Empty)))
        };

        _exitItem = new MenuFlyoutItem
        {
            Text = _localization.GetClean("tray_menu_exit", "Exit"),
            Command = new RelayCommand(() => DispatchToUi(() => ExitRequested?.Invoke(this, EventArgs.Empty)))
        };

        var flyout = new MenuFlyout();
        flyout.Items.Add(_showItem);
        flyout.Items.Add(_settingsItem);
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(_exitItem);

        _taskbarIcon = new TaskbarIcon
        {
            Icon = _nativeIcon,
            ToolTipText = _localization.GetClean("tray_tooltip", "Activity Blocker - Running in background"),
            ContextFlyout = flyout,
            ContextMenuMode = ContextMenuMode.PopupMenu,
            NoLeftClickDelay = true
        };

        _taskbarIcon.LeftClickCommand = new RelayCommand(() =>
            DispatchToUi(() => ShowRequested?.Invoke(this, EventArgs.Empty)));
        _taskbarIcon.DoubleClickCommand = new RelayCommand(() =>
            DispatchToUi(() => ShowRequested?.Invoke(this, EventArgs.Empty)));

        _taskbarIcon.ForceCreate(enablesEfficiencyMode: false);
    }

    public void UpdateLocalizedLabels()
    {
        if (_taskbarIcon is null) return;
        _taskbarIcon.ToolTipText = _localization.GetClean("tray_tooltip", "Activity Blocker - Running in background");
        if (_showItem is not null) _showItem.Text = _localization.GetClean("tray_menu_show", "Show Activity Blocker");
        if (_settingsItem is not null) _settingsItem.Text = _localization.GetClean("tray_menu_settings", "Settings");
        if (_exitItem is not null) _exitItem.Text = _localization.GetClean("tray_menu_exit", "Exit");
    }

    private void DispatchToUi(Action action)
    {
        if (_dispatcherQueue is null || _dispatcherQueue.HasThreadAccess)
        {
            action();
        }
        else
        {
            _dispatcherQueue.TryEnqueue(() => action());
        }
    }

    public void Dispose()
    {
        _taskbarIcon?.Dispose();
        _taskbarIcon = null;
        _nativeIcon?.Dispose();
        _nativeIcon = null;
    }
}
