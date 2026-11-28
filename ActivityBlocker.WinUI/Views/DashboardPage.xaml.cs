using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Dialogs;
using ActivityBlocker.WinUI.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class DashboardPage : Page
{
    private readonly MonitoringCoordinatorService _coordinator;
    private readonly IServiceProvider _services;
    private readonly ThemeService _themeService;
    private readonly LocalizationService _localization;

    public DashboardViewModel ViewModel { get; }

    public DashboardPage(
        DashboardViewModel viewModel,
        MonitoringCoordinatorService coordinator,
        IServiceProvider services,
        ThemeService themeService,
        LocalizationService localization)
    {
        ViewModel = viewModel;
        _coordinator = coordinator;
        _services = services;
        _themeService = themeService;
        _localization = localization;
        InitializeComponent();
    }

    private async Task<bool> ConfirmPasswordIfEnabledAsync(string promptMessage)
    {
        if (!_coordinator.Settings.PasswordEnabled || string.IsNullOrWhiteSpace(_coordinator.Settings.HashedPassword))
        {
            return true;
        }

        var unlock = new UnlockPromptDialog(_localization)
        {
            XamlRoot = XamlRoot,
            RequestedTheme = _themeService.CurrentTheme
        };
        unlock.Configure(
            _localization.GetClean("password_required_title", "Password Required"),
            promptMessage,
            _coordinator.Settings.HashedPassword);
        await unlock.ShowAsync();
        return unlock.IsAuthenticated;
    }

    private async void BrowseExeButton_Click(object sender, RoutedEventArgs e)
    {
        if (App.MainAppWindow is null) return;
        var hwnd = WindowNative.GetWindowHandle(App.MainAppWindow);
        var picker = new FileOpenPicker();
        InitializeWithWindow.Initialize(picker, hwnd);
        picker.FileTypeFilter.Add(".exe");
        picker.FileTypeFilter.Add("*");

        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            ViewModel.SelectBrowsedExecutable(file.Path);
        }
    }

    private async void ToggleReversePauseButton_Click(object sender, RoutedEventArgs e)
    {
        var nextPaused = !_coordinator.State.ReverseBlockingPaused;
        if (nextPaused && !await ConfirmPasswordIfEnabledAsync(
                _localization.GetClean("reverse_pause_password_prompt", "Enter your password to pause reverse blocking.")))
        {
            return;
        }

        _coordinator.SetReverseBlockingPaused(nextPaused);
    }

    private async void NewGroupButton_Click(object sender, RoutedEventArgs e)
    {
        await OpenGroupEditorAsync(existingGroup: null);
    }

    private void ToggleExpandGroup_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string groupId)
        {
            ViewModel.ToggleExpandGroup(groupId);
        }
    }

    private async void SetGroupLimitButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string groupId) return;

        var existingTimer = _coordinator.State.Timers.Values.FirstOrDefault(t =>
            t.TargetType == TimerTargetType.Group &&
            string.Equals(t.GroupId, groupId, StringComparison.OrdinalIgnoreCase));

        if (existingTimer is not null)
        {
            if (!await ConfirmPasswordIfEnabledAsync(
                    _localization.GetClean("password_edit_limit_prompt", "Enter your password to modify this active limit.")))
            {
                return;
            }
            await OpenLimitEditorForEditAsync(existingTimer);
        }
        else
        {
            await OpenLimitEditorForCreateAsync(preselectedApp: null, preselectedGroupId: groupId, lockTarget: true);
        }
    }

    private async void EditGroupButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string groupId) return;
        if (!_coordinator.State.Groups.TryGetValue(groupId, out var grp)) return;
        if (!await ConfirmPasswordIfEnabledAsync(
                _localization.GetClean("password_edit_group_prompt", "Enter your password to modify this application group.")))
        {
            return;
        }
        await OpenGroupEditorAsync(grp);
    }

    private async void DeleteGroupButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string groupId) return;
        if (!await ConfirmPasswordIfEnabledAsync(
                _localization.GetClean("password_remove_group_prompt", "Enter your password to delete this application group.")))
        {
            return;
        }
        _coordinator.DeleteGroup(groupId);
    }

    private async Task OpenGroupEditorAsync(AppGroup? existingGroup)
    {
        var dialog = _services.GetRequiredService<GroupEditorDialog>();
        dialog.XamlRoot = XamlRoot;
        dialog.RequestedTheme = _themeService.CurrentTheme;
        if (App.MainAppWindow is not null)
        {
            dialog.AttachHostWindow(WindowNative.GetWindowHandle(App.MainAppWindow));
        }

        dialog.Prepare(existingGroup, _coordinator.GetKnownTrackedAndRunningApps());
        await dialog.ShowAsync();

        if (dialog.Outcome == GroupDialogOutcome.Saved)
        {
            _coordinator.SaveGroup(
                dialog.EditingGroupId,
                dialog.GroupNameResult,
                dialog.GroupMembersResult,
                memberKeywordRules: dialog.GroupMemberRulesResult);
        }
        else if (dialog.Outcome == GroupDialogOutcome.Deleted && !string.IsNullOrWhiteSpace(dialog.EditingGroupId))
        {
            if (await ConfirmPasswordIfEnabledAsync(
                    _localization.GetClean("password_remove_group_prompt", "Enter your password to delete this application group.")))
            {
                _coordinator.DeleteGroup(dialog.EditingGroupId);
            }
        }
    }

    private async void EditTimerButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string timerId) return;
        if (!_coordinator.State.Timers.TryGetValue(timerId, out var timer)) return;
        if (!await ConfirmPasswordIfEnabledAsync(
                _localization.GetClean("password_edit_limit_prompt", "Enter your password to modify this active limit.")))
        {
            return;
        }
        await OpenLimitEditorForEditAsync(timer);
    }

    private async Task OpenLimitEditorForCreateAsync(string? preselectedApp, string? preselectedGroupId, bool lockTarget = false)
    {
        var dialog = _services.GetRequiredService<ActiveLimitEditorDialog>();
        dialog.XamlRoot = XamlRoot;
        dialog.RequestedTheme = _themeService.CurrentTheme;
        if (App.MainAppWindow is not null)
        {
            dialog.AttachHostWindow(WindowNative.GetWindowHandle(App.MainAppWindow));
        }

        dialog.PrepareCreate(
            apps: _coordinator.GetKnownTrackedAndRunningApps(),
            groups: _coordinator.GetGroupsSnapshot(),
            preselectedApp: preselectedApp,
            preselectedGroupId: preselectedGroupId,
            preselectedSite: null,
            includePreviousUsageDefault: _coordinator.Settings.IncludePreviousUsage,
            lockTarget: lockTarget);

        await dialog.ShowAsync();
        if (dialog.Saved && dialog.ResultRequest is not null)
        {
            _coordinator.SaveActiveLimit(dialog.ResultRequest);
        }
    }

    private async Task OpenLimitEditorForEditAsync(AppTimer timer)
    {
        _coordinator.State.KeywordRulesByTimer.TryGetValue(timer.Id, out var kwCfg);
        _coordinator.State.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bgCfg);

        var dialog = _services.GetRequiredService<ActiveLimitEditorDialog>();
        dialog.XamlRoot = XamlRoot;
        dialog.RequestedTheme = _themeService.CurrentTheme;
        if (App.MainAppWindow is not null)
        {
            dialog.AttachHostWindow(WindowNative.GetWindowHandle(App.MainAppWindow));
        }

        dialog.PrepareEdit(
            timer: timer,
            apps: _coordinator.GetKnownTrackedAndRunningApps(),
            groups: _coordinator.GetGroupsSnapshot(),
            kwRule: kwCfg,
            bgRule: bgCfg);

        await dialog.ShowAsync();
        if (dialog.Saved && dialog.ResultRequest is not null)
        {
            _coordinator.SaveActiveLimit(dialog.ResultRequest);
        }
    }


    private async void RemoveTimerButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string timerId) return;

        if (!await ConfirmPasswordIfEnabledAsync(
                _localization.GetClean("password_remove_limit_prompt", "Enter your password to remove this application limit.")))
        {
            return;
        }

        _coordinator.RemoveTimer(timerId);
    }
}
