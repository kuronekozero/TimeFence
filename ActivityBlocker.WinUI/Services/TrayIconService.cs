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
    private MenuFlyoutItem? _pauseReverseItem;
    private MenuFlyoutItem? _exitItem;
    private bool _isReversePaused;

    public event EventHandler? ShowRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? ToggleReversePauseRequested;
    public event EventHandler? ExitRequested;

    public TrayIconService(LocalizationService localization)
    {
        _localization = localization;
        _localization.LanguageChanged += (_, _) =>
        {
            if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
            {
                _dispatcherQueue.TryEnqueue(UpdateLocalizedLabels);
            }
            else
            {
                UpdateLocalizedLabels();
            }
        };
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

        var showCmd = new RelayCommand(() => ShowRequested?.Invoke(this, EventArgs.Empty));
        var settingsCmd = new RelayCommand(() => SettingsRequested?.Invoke(this, EventArgs.Empty));
        var pauseReverseCmd = new RelayCommand(() => ToggleReversePauseRequested?.Invoke(this, EventArgs.Empty));
        var exitCmd = new RelayCommand(() => ExitRequested?.Invoke(this, EventArgs.Empty));

        // Bind Command directly — H.NotifyIcon native PopupMenu invokes Command, not MenuFlyoutItem.Click
        _showItem = new MenuFlyoutItem
        {
            Text = _localization.GetClean("tray_menu_show", "Show TimeFence"),
            Command = showCmd
        };

        _settingsItem = new MenuFlyoutItem
        {
            Text = _localization.GetClean("tray_menu_settings", "Settings"),
            Command = settingsCmd
        };

        _pauseReverseItem = new MenuFlyoutItem
        {
            Text = GetPauseReverseLabel(),
            Command = pauseReverseCmd
        };

        _exitItem = new MenuFlyoutItem
        {
            Text = _localization.GetClean("tray_menu_exit", "Exit"),
            Command = exitCmd
        };

        var flyout = new MenuFlyout();
        flyout.Items.Add(_showItem);
        flyout.Items.Add(_settingsItem);
        flyout.Items.Add(_pauseReverseItem);
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(_exitItem);

        _taskbarIcon = new TaskbarIcon
        {
            Icon = _nativeIcon,
            ToolTipText = _localization.GetClean("tray_tooltip", "TimeFence - Running in background"),
            ContextFlyout = flyout
        };

        _taskbarIcon.LeftClickCommand = showCmd;
        _taskbarIcon.DoubleClickCommand = showCmd;
        _taskbarIcon.ForceCreate(enablesEfficiencyMode: false);
    }

    public void SetReversePausedState(bool isPaused)
    {
        _isReversePaused = isPaused;
        if (_pauseReverseItem is null) return;
        if (_dispatcherQueue is not null && !_dispatcherQueue.HasThreadAccess)
        {
            _dispatcherQueue.TryEnqueue(() =>
            {
                if (_pauseReverseItem is not null) _pauseReverseItem.Text = GetPauseReverseLabel();
            });
        }
        else
        {
            _pauseReverseItem.Text = GetPauseReverseLabel();
        }
    }

    private string GetPauseReverseLabel() => _isReversePaused
        ? _localization.GetClean("reverse_emergency_resume", "Resume reverse blocking")
        : _localization.GetClean("reverse_emergency_pause", "Emergency pause reverse blocking");

    public void UpdateLocalizedLabels()
    {
        if (_taskbarIcon is null) return;
        _taskbarIcon.ToolTipText = _localization.GetClean("tray_tooltip", "TimeFence - Running in background");
        if (_showItem is not null) _showItem.Text = _localization.GetClean("tray_menu_show", "Show TimeFence");
        if (_settingsItem is not null) _settingsItem.Text = _localization.GetClean("tray_menu_settings", "Settings");
        if (_pauseReverseItem is not null) _pauseReverseItem.Text = GetPauseReverseLabel();
        if (_exitItem is not null) _exitItem.Text = _localization.GetClean("tray_menu_exit", "Exit");
    }

    public void Dispose()
    {
        _taskbarIcon?.Dispose();
        _taskbarIcon = null;
        _nativeIcon?.Dispose();
        _nativeIcon = null;
    }
}
