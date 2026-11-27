using ActivityBlocker.Core.Services;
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

    public UnsavedChangesDialog(LocalizationService? localization = null)
    {
        InitializeComponent();

        if (localization is not null)
        {
            TitleText.Text = localization.GetClean("unsaved_title", "Save your changes?");
            BodyText.Text = localization.GetClean("unsaved_body", "Settings have changed since the last save. Would you like to save them before leaving?");
            KeepEditingButton.Content = localization.GetClean("unsaved_keep", "Keep editing");
            DiscardButton.Content = localization.GetClean("unsaved_discard", "Discard");
            SaveAndLeaveButton.Content = localization.GetClean("unsaved_save", "Save and leave");
        }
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
