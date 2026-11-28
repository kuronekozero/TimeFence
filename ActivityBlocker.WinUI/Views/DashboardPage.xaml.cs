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

        if (XamlRoot is null || !App.TryEnterDialog())
        {
            return false;
        }

        try
        {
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
        finally
        {
            App.ExitDialog();
        }
    }

    private async void BrowseExeButton_Click(object sender, RoutedEventArgs e)
    {
        try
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
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Dashboard.BrowseExe", "Failed picking executable", ex);
        }
    }

    private async void ToggleReversePauseButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var nextPaused = !_coordinator.ReadState(s => s.ReverseBlockingPaused);
            if (nextPaused && !await ConfirmPasswordIfEnabledAsync(
                    _localization.GetClean("reverse_pause_password_prompt", "Enter your password to pause reverse blocking.")))
            {
                return;
            }

            _coordinator.SetReverseBlockingPaused(nextPaused);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Dashboard.ReversePause", "Failed toggling reverse pause", ex);
        }
    }

    private async void NewGroupButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await OpenGroupEditorAsync(existingGroup: null);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Dashboard.NewGroup", "Failed opening new group editor", ex);
        }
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
        try
        {
            if (sender is not Button btn || btn.Tag is not string groupId) return;

            var existingTimer = _coordinator.ReadState(s => s.Timers.Values.FirstOrDefault(t =>
                t.TargetType == TimerTargetType.Group &&
                string.Equals(t.GroupId, groupId, StringComparison.OrdinalIgnoreCase)));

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
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Dashboard.SetGroupLimit", "Failed configuring group limit", ex);
        }
    }

    private async void EditGroupButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not Button btn || btn.Tag is not string groupId) return;
            var grp = _coordinator.ReadState(s => s.Groups.TryGetValue(groupId, out var g) ? g : null);
            if (grp is null) return;

            if (!await ConfirmPasswordIfEnabledAsync(
                    _localization.GetClean("password_edit_group_prompt", "Enter your password to modify this application group.")))
            {
                return;
            }
            await OpenGroupEditorAsync(grp);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Dashboard.EditGroup", "Failed editing application group", ex);
        }
    }

    private async void DeleteGroupButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not Button btn || btn.Tag is not string groupId) return;
            if (!await ConfirmPasswordIfEnabledAsync(
                    _localization.GetClean("password_remove_group_prompt", "Enter your password to delete this application group.")))
            {
                return;
            }
            _coordinator.DeleteGroup(groupId);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Dashboard.DeleteGroup", "Failed deleting application group", ex);
        }
    }

    private async Task OpenGroupEditorAsync(AppGroup? existingGroup)
    {
        if (XamlRoot is null || !App.TryEnterDialog())
        {
            return;
        }

        GroupDialogOutcome outcome;
        string? editingGroupId;
        string groupNameResult;
        IReadOnlyList<string> groupMembersResult;
        IReadOnlyDictionary<string, KeywordRuleConfig> groupMemberRulesResult;

        try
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

            outcome = dialog.Outcome;
            editingGroupId = dialog.EditingGroupId;
            groupNameResult = dialog.GroupNameResult;
            groupMembersResult = dialog.GroupMembersResult;
            groupMemberRulesResult = dialog.GroupMemberRulesResult;
        }
        finally
        {
            App.ExitDialog();
        }

        if (outcome == GroupDialogOutcome.Saved)
        {
            _coordinator.SaveGroup(
                editingGroupId,
                groupNameResult,
                groupMembersResult,
                memberKeywordRules: groupMemberRulesResult);
        }
        else if (outcome == GroupDialogOutcome.Deleted && !string.IsNullOrWhiteSpace(editingGroupId))
        {
            if (await ConfirmPasswordIfEnabledAsync(
                    _localization.GetClean("password_remove_group_prompt", "Enter your password to delete this application group.")))
            {
                _coordinator.DeleteGroup(editingGroupId);
            }
        }
    }

    private async void EditTimerButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not Button btn || btn.Tag is not string timerId) return;
            var timer = _coordinator.ReadState(s => s.Timers.TryGetValue(timerId, out var t) ? t : null);
            if (timer is null) return;

            if (!await ConfirmPasswordIfEnabledAsync(
                    _localization.GetClean("password_edit_limit_prompt", "Enter your password to modify this active limit.")))
            {
                return;
            }
            await OpenLimitEditorForEditAsync(timer);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Dashboard.EditTimer", "Failed editing active limit", ex);
        }
    }

    private async Task OpenLimitEditorForCreateAsync(string? preselectedApp, string? preselectedGroupId, bool lockTarget = false)
    {
        if (XamlRoot is null || !App.TryEnterDialog())
        {
            return;
        }

        try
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
        finally
        {
            App.ExitDialog();
        }
    }

    private async Task OpenLimitEditorForEditAsync(AppTimer timer)
    {
        var (kwCfg, bgCfg) = _coordinator.ReadState(s => (
            s.KeywordRulesByTimer.TryGetValue(timer.Id, out var kw) ? kw : null,
            s.BackgroundConfigsByTimer.TryGetValue(timer.Id, out var bg) ? bg : null));

        if (XamlRoot is null || !App.TryEnterDialog())
        {
            return;
        }

        try
        {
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
        finally
        {
            App.ExitDialog();
        }
    }

    private async void RemoveTimerButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is not Button btn || btn.Tag is not string timerId) return;

            if (!await ConfirmPasswordIfEnabledAsync(
                    _localization.GetClean("password_remove_limit_prompt", "Enter your password to remove this application limit.")))
            {
                return;
            }

            _coordinator.RemoveTimer(timerId);
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Dashboard.RemoveTimer", "Failed removing active limit", ex);
        }
    }
}
