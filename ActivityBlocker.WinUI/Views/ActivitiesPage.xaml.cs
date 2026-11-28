using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class ActivitiesPage : Page
{
    private bool _isLoaded;

    public ActivitiesViewModel ViewModel { get; }

    public ActivitiesPage(ActivitiesViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        Loaded += (_, _) => _isLoaded = true;
        Unloaded += (_, _) => _isLoaded = false;

        ViewModel.ScrollToTopRequested += (_, _) =>
        {
            if (!_isLoaded) return;
            try
            {
                if (ViewModel.Rows.Count > 0)
                {
                    LogsListView.ScrollIntoView(ViewModel.Rows[0]);
                }
            }
            catch (Exception ex)
            {
                AppDiagnosticLogService.LogWarning("Activities.Scroll", "Failed scrolling logs list to top", ex);
            }
        };
    }

    private async void ExportLogButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (App.MainAppWindow is null) return;
            var picker = new FileSavePicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainAppWindow));
            picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            picker.FileTypeChoices.Add("Text Document", new List<string> { ".txt" });
            picker.SuggestedFileName = $"TimeFence_Log_{DateTime.Now:yyyyMMdd_HHmm}";

            var file = await picker.PickSaveFileAsync();
            if (file is not null)
            {
                await FileIO.WriteTextAsync(file, ViewModel.BuildExportText());
            }
        }
        catch (Exception ex)
        {
            AppDiagnosticLogService.LogError("Activities.ExportLog", "Failed exporting activity logs", ex);
        }
    }
}
