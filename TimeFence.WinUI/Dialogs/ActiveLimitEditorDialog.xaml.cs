using TimeFence.Core.Models;
using TimeFence.WinUI.Controls;
using TimeFence.WinUI.Services;
using TimeFence.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;

namespace TimeFence.WinUI.Dialogs;

public sealed partial class ActiveLimitEditorDialog : ContentDialog
{
    private nint _hostHwnd;

    public ActiveLimitEditorViewModel ViewModel { get; }
    public ActiveLimitSaveRequest? ResultRequest { get; private set; }
    public bool Saved { get; private set; }

    public ActiveLimitEditorDialog(ActiveLimitEditorViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        FocusDismissHelper.Attach(this, DialogFocusSink);
    }

    public void AttachHostWindow(nint hwnd) => _hostHwnd = hwnd;

    public void PrepareCreate(
        IReadOnlyList<string> apps,
        IReadOnlyList<AppGroup> groups,
        string? preselectedApp = null,
        string? preselectedGroupId = null,
        string? preselectedSite = null,
        bool includePreviousUsageDefault = true,
        bool lockTarget = false)
    {
        Saved = false;
        ResultRequest = null;
        ViewModel.InitializeForCreate(apps, groups, preselectedApp, preselectedGroupId, preselectedSite, includePreviousUsageDefault, lockTarget);
    }

    public void PrepareEdit(
        AppTimer timer,
        IReadOnlyList<string> apps,
        IReadOnlyList<AppGroup> groups,
        KeywordRuleConfig? kwRule,
        BackgroundDetectionConfig? bgRule)
    {
        Saved = false;
        ResultRequest = null;
        ViewModel.InitializeForEdit(timer, apps, groups, kwRule, bgRule);
    }

    private void AppTargetRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (ViewModel.TargetTypeIndex != 0)
        {
            ViewModel.TargetTypeIndex = 0;
        }
    }

    private void GroupTargetRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (ViewModel.TargetTypeIndex != 1)
        {
            ViewModel.TargetTypeIndex = 1;
        }
    }

    private async void BrowseExeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_hostHwnd == nint.Zero) return;
        var picker = new FileOpenPicker();
        InitializeWithWindow.Initialize(picker, _hostHwnd);
        picker.FileTypeFilter.Add(".exe");
        picker.FileTypeFilter.Add("*");

        var file = await picker.PickSingleFileAsync();
        if (file is not null)
        {
            ViewModel.SelectBrowsedExecutable(file.Path);
        }
    }

    private void KeywordBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            ViewModel.AddKeyword();
            e.Handled = true;
        }
    }

    private void RemoveKeywordChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string kw)
        {
            ViewModel.RemoveKeyword(kw);
        }
    }

    private void ExcludeKeywordBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            ViewModel.AddExcludeKeyword();
            e.Handled = true;
        }
    }

    private void RemoveExcludeKeywordChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string kw)
        {
            ViewModel.RemoveExcludeKeyword(kw);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Saved = false;
        Hide();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.TryBuildRequest(out var req) && req is not null)
        {
            ResultRequest = req;
            Saved = true;
            Hide();
        }
    }
}
