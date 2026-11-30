using TimeFence.WinUI.Services;
using TimeFence.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace TimeFence.WinUI.Views;

public sealed partial class FaqPage : Page
{
    private static readonly SolidColorBrush ActiveFilterBgBrush = new(Color.FromArgb(255, 37, 99, 235));
    private static readonly SolidColorBrush ActiveFilterFgBrush = new(Color.FromArgb(255, 255, 255, 255));
    private static readonly SolidColorBrush LightInactiveBgBrush = new(Color.FromArgb(255, 242, 244, 247));
    private static readonly SolidColorBrush LightInactiveFgBrush = new(Color.FromArgb(255, 52, 64, 84));
    private static readonly SolidColorBrush DarkInactiveBgBrush = new(Color.FromArgb(255, 15, 23, 42));
    private static readonly SolidColorBrush DarkInactiveFgBrush = new(Color.FromArgb(255, 203, 213, 225));

    private readonly ThemeService _themeService;

    public FaqViewModel ViewModel { get; }

    public FaqPage(FaqViewModel viewModel, ThemeService themeService)
    {
        ViewModel = viewModel;
        _themeService = themeService;
        InitializeComponent();

        _themeService.ThemeChanged += (_, _) => UpdateCategoryButtonVisuals();
        UpdateCategoryButtonVisuals();
    }

    private void CategoryFilterButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tag && Enum.TryParse<FaqCategoryFilter>(tag, out var cat))
        {
            ViewModel.SelectedCategory = cat;
            UpdateCategoryButtonVisuals();
        }
    }

    private void FaqItemToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is FaqItemViewModel item)
        {
            item.IsExpanded = !item.IsExpanded;
        }
    }

    private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SearchQuery = string.Empty;
    }

    private void ExpandAllButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ExpandAllVisible();
    }

    private void CollapseAllButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.CollapseAllVisible();
    }

    private void ResetSearchButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ResetFilters();
        UpdateCategoryButtonVisuals();
    }

    private void UpdateCategoryButtonVisuals()
    {
        var isDark = _themeService.IsDarkMode;
        var inactiveBg = isDark ? DarkInactiveBgBrush : LightInactiveBgBrush;
        var inactiveFg = isDark ? DarkInactiveFgBrush : LightInactiveFgBrush;

        void Apply(FaqCategoryFilter cat, Button button)
        {
            var isSelected = ViewModel.SelectedCategory == cat;
            button.Background = isSelected ? ActiveFilterBgBrush : inactiveBg;
            button.Foreground = isSelected ? ActiveFilterFgBrush : inactiveFg;
        }

        Apply(FaqCategoryFilter.All, CatAllButton);
        Apply(FaqCategoryFilter.Websites, CatWebsitesButton);
        Apply(FaqCategoryFilter.Rules, CatRulesButton);
        Apply(FaqCategoryFilter.Settings, CatSettingsButton);
    }
}
