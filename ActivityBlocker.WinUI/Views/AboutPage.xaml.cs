using ActivityBlocker.WinUI.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace ActivityBlocker.WinUI.Views;

public sealed partial class AboutPage : Page
{
    public AboutViewModel ViewModel { get; }

    public AboutPage(AboutViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }
}
