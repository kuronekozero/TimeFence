using ActivityBlocker.Core.Models;
using ActivityBlocker.WinUI.Controls;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Dialogs;

public enum ScheduleDialogOutcome
{
    Cancelled,
    Saved,
    DeletedSingle,
    DeletedSeries
}

public sealed partial class ScheduleEditorDialog : ContentDialog
{
    private nint _hostHwnd;

    public ScheduleEditorViewModel ViewModel { get; }
    public ScheduleDialogOutcome Outcome { get; private set; } = ScheduleDialogOutcome.Cancelled;
    public IReadOnlyList<ScheduleBlock> CreatedBlocks { get; private set; } = Array.Empty<ScheduleBlock>();
    public ScheduleBlock? UpdatedBlock { get; private set; }

    public ScheduleEditorDialog(ScheduleEditorViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        FocusDismissHelper.Attach(this, DialogFocusSink);
    }

    public void AttachHostWindow(nint hwnd) => _hostHwnd = hwnd;

    public void PrepareCreate(
        DateOnly date,
        TimeOnly startTime,
        IReadOnlyList<string> knownApps,
        IReadOnlyList<AppGroup>? knownGroups = null)
    {
        Outcome = ScheduleDialogOutcome.Cancelled;
        ViewModel.InitializeForCreate(date, startTime, knownApps, knownGroups);
    }

    public void PrepareEdit(
        ScheduleBlock block,
        IReadOnlyList<string> knownApps,
        IReadOnlyList<AppGroup>? knownGroups = null)
    {
        Outcome = ScheduleDialogOutcome.Cancelled;
        ViewModel.InitializeForEdit(block, knownApps, knownGroups);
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
            ViewModel.AddBrowsedExecutable(file.Path);
        }
    }

    private void RemoveAppChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string app)
        {
            ViewModel.RemoveApp(app);
        }
    }

    private void RemoveGroupChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string groupId)
        {
            ViewModel.RemoveGroup(groupId);
        }
    }

    private void DeleteSingleButton_Click(object sender, RoutedEventArgs e)
    {
        Outcome = ScheduleDialogOutcome.DeletedSingle;
        Hide();
    }

    private void DeleteSeriesButton_Click(object sender, RoutedEventArgs e)
    {
        Outcome = ScheduleDialogOutcome.DeletedSeries;
        Hide();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Outcome = ScheduleDialogOutcome.Cancelled;
        Hide();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.TryBuildBlocks(out var created, out var updated))
        {
            CreatedBlocks = created;
            UpdatedBlock = updated;
            Outcome = ScheduleDialogOutcome.Saved;
            Hide();
        }
    }
}
