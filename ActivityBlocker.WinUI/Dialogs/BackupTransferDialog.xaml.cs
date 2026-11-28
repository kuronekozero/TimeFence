using ActivityBlocker.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ActivityBlocker.WinUI.Dialogs;

public sealed partial class BackupTransferDialog : ContentDialog
{
    private readonly LocalizationService _localization;

    public bool Confirmed { get; private set; }
    public BackupSelection Selection { get; private set; } = new();
    public BackupImportMode ImportMode { get; private set; } = BackupImportMode.Merge;

    public BackupTransferDialog(LocalizationService localization)
    {
        _localization = localization;
        InitializeComponent();
    }

    public void PrepareForExport()
    {
        Confirmed = false;
        DialogTitleText.Text = _localization.GetClean("backup_export_title", "Select data to export");
        SubtitleText.Text = _localization.GetClean("backup_export_subtitle", "Choose which categories to include in your backup file.");

        SettingsCheck.Content = _localization.GetClean("backup_cat_settings", "Settings");
        TimersCheck.Content = _localization.GetClean("backup_cat_timers", "Active limits & timers");
        GroupsCheck.Content = _localization.GetClean("backup_cat_groups", "Application groups");
        RulesCheck.Content = _localization.GetClean("backup_cat_rules", "Keyword & background detection rules");
        SchedulesCheck.Content = _localization.GetClean("backup_cat_schedules", "Schedules");
        HistoryCheck.Content = _localization.GetClean("backup_cat_history", "Full historical usage statistics");

        foreach (var cb in new[] { SettingsCheck, TimersCheck, GroupsCheck, RulesCheck, SchedulesCheck, HistoryCheck })
        {
            cb.IsEnabled = true;
            cb.IsChecked = true;
        }

        ImportModeCard.Visibility = Visibility.Collapsed;
        DependencyNoticeBox.Visibility = Visibility.Collapsed;
        ErrorText.Visibility = Visibility.Collapsed;

        CancelButton.Content = _localization.GetClean("scheduler_cancel", "Cancel");
        ConfirmButton.Content = _localization.GetClean("settings_export_config", "Export configuration");
    }

    public void PrepareForImport(BackupInspectionResult inspection)
    {
        Confirmed = false;
        DialogTitleText.Text = _localization.GetClean("backup_import_title", "Import backup data");
        SubtitleText.Text = _localization.GetClean("backup_import_subtitle", "Review backup contents, select categories to import, and choose Merge or Replace.");

        SettingsCheck.Content = _localization.GetClean("backup_cat_settings", "Settings") +
            (inspection.HasSettings ? string.Empty : $" ({_localization.GetClean("backup_empty_tag", "not included")})");
        SettingsCheck.IsEnabled = inspection.HasSettings;
        SettingsCheck.IsChecked = inspection.HasSettings;

        TimersCheck.Content = $"{_localization.GetClean("backup_cat_timers", "Active limits & timers")} ({inspection.TimersCount})";
        TimersCheck.IsEnabled = inspection.TimersCount > 0;
        TimersCheck.IsChecked = inspection.TimersCount > 0;

        GroupsCheck.Content = $"{_localization.GetClean("backup_cat_groups", "Application groups")} ({inspection.GroupsCount})";
        GroupsCheck.IsEnabled = inspection.GroupsCount > 0;
        GroupsCheck.IsChecked = inspection.GroupsCount > 0;

        RulesCheck.Content = $"{_localization.GetClean("backup_cat_rules", "Keyword & background detection rules")} ({inspection.RulesCount})";
        RulesCheck.IsEnabled = inspection.RulesCount > 0;
        RulesCheck.IsChecked = inspection.RulesCount > 0;

        SchedulesCheck.Content = $"{_localization.GetClean("backup_cat_schedules", "Schedules")} ({inspection.SchedulesCount})";
        SchedulesCheck.IsEnabled = inspection.SchedulesCount > 0;
        SchedulesCheck.IsChecked = inspection.SchedulesCount > 0;

        var historyRange = string.IsNullOrWhiteSpace(inspection.HistoryDateRange)
            ? $"{inspection.HistoryDaysCount}"
            : $"{inspection.HistoryDaysCount} · {inspection.HistoryDateRange}";
        HistoryCheck.Content = $"{_localization.GetClean("backup_cat_history", "Full historical usage statistics")} ({historyRange})";
        HistoryCheck.IsEnabled = inspection.HistoryDaysCount > 0;
        HistoryCheck.IsChecked = inspection.HistoryDaysCount > 0;

        if (inspection.TimersOrSchedulesReferenceGroups)
        {
            DependencyNoticeText.Text = _localization.GetClean(
                "backup_group_dependency_note",
                "Note: Referenced application groups will be included automatically if you import group-based limits or schedules.");
            DependencyNoticeBox.Visibility = Visibility.Visible;
        }
        else
        {
            DependencyNoticeBox.Visibility = Visibility.Collapsed;
        }

        ImportModeCard.Visibility = Visibility.Visible;
        ImportModeLabelText.Text = _localization.GetClean("backup_import_mode_label", "IMPORT MODE");
        MergeRadio.Content = _localization.GetClean("backup_mode_merge", "Merge with existing data (recommended)");
        ReplaceRadio.Content = _localization.GetClean("backup_mode_replace", "Replace selected categories");
        MergeRadio.IsChecked = true;
        ErrorText.Visibility = Visibility.Collapsed;

        CancelButton.Content = _localization.GetClean("scheduler_cancel", "Cancel");
        ConfirmButton.Content = _localization.GetClean("settings_import_config", "Import configuration");
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Confirmed = false;
        Hide();
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        var sel = new BackupSelection
        {
            IncludeSettings = SettingsCheck.IsChecked == true && SettingsCheck.IsEnabled,
            IncludeTimers = TimersCheck.IsChecked == true && TimersCheck.IsEnabled,
            IncludeGroups = GroupsCheck.IsChecked == true && GroupsCheck.IsEnabled,
            IncludeKeywordAndBackgroundRules = RulesCheck.IsChecked == true && RulesCheck.IsEnabled,
            IncludeSchedules = SchedulesCheck.IsChecked == true && SchedulesCheck.IsEnabled,
            IncludeDailyHistory = HistoryCheck.IsChecked == true && HistoryCheck.IsEnabled
        };

        if (!sel.IncludeSettings && !sel.IncludeTimers && !sel.IncludeGroups &&
            !sel.IncludeKeywordAndBackgroundRules && !sel.IncludeSchedules && !sel.IncludeDailyHistory)
        {
            ErrorText.Text = _localization.GetClean("backup_select_one_error", "Select at least one category.");
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        Selection = sel;
        ImportMode = ReplaceRadio.IsChecked == true ? BackupImportMode.Replace : BackupImportMode.Merge;
        Confirmed = true;
        Hide();
    }
}
