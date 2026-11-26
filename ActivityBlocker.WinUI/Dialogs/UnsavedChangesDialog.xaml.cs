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
    private readonly LocalizationService? _localization;

    public UnsavedChangesOutcome Outcome { get; private set; } = UnsavedChangesOutcome.KeepEditing;

    public UnsavedChangesDialog(LocalizationService? localization = null)
    {
        _localization = localization;
        InitializeComponent();
        ApplyLocalization();
    }

    private void ApplyLocalization()
    {
        if (_localization is null) return;
        HeaderText.Text = _localization.GetClean("unsaved_changes_header", "Save your changes?");
        BodyText.Text = _localization.GetClean("unsaved_changes_body", "Settings have changed since the last save. Would you like to save them before leaving?");
        KeepEditingButton.Content = _localization.GetClean("unsaved_keep_editing", "Keep editing");
        DiscardButton.Content = _localization.GetClean("unsaved_discard", "Discard");
        SaveAndLeaveButton.Content = _localization.GetClean("unsaved_save_leave", "Save and leave");
        FooterNoteText.Text = _localization.GetClean("unsaved_footer_note", "Choose whether to keep editing, discard changes, or save before leaving.");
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
