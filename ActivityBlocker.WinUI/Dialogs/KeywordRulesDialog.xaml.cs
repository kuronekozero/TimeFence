using ActivityBlocker.Core.Models;
using ActivityBlocker.WinUI.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace ActivityBlocker.WinUI.Dialogs;

public sealed partial class KeywordRulesDialog : ContentDialog
{
    public KeywordRulesViewModel ViewModel { get; }
    public bool Saved { get; private set; }

    public KeywordRulesDialog(KeywordRulesViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    public void Prepare(string appName, KeywordRuleConfig? keywordConfig, BackgroundDetectionConfig? backgroundConfig)
    {
        Saved = false;
        ViewModel.Load(appName, keywordConfig, backgroundConfig);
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

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Saved = false;
        Hide();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        Saved = true;
        Hide();
    }
}
