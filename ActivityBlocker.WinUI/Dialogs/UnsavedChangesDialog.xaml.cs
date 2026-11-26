using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ActivityBlocker.WinUI.Dialogs;

public enum UnsavedChangesOutcome
{
    KeepEditing,
    Discard,
    SaveAndLeave
}

public sealed partial class UnsavedChangesDialog : ContentDialog
{
    public UnsavedChangesOutcome Outcome { get; private set; } = UnsavedChangesOutcome.KeepEditing;

    public UnsavedChangesDialog()
    {
        InitializeComponent();
    }

    private void KeepEditing_Click(object sender, RoutedEventArgs e)
    {
        Outcome = UnsavedChangesOutcome.KeepEditing;
        Hide();
    }

    private void Discard_Click(object sender, RoutedEventArgs e)
    {
        Outcome = UnsavedChangesOutcome.Discard;
        Hide();
    }

    private void SaveAndLeave_Click(object sender, RoutedEventArgs e)
    {
        Outcome = UnsavedChangesOutcome.SaveAndLeave;
        Hide();
    }
}
