using System.Collections.ObjectModel;
using TimeFence.Core.Models;
using TimeFence.Core.Services;
using TimeFence.WinUI.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;

namespace TimeFence.WinUI.Dialogs;

public enum GroupDialogOutcome
{
    Cancelled,
    Saved,
    Deleted
}

public sealed class GroupKeywordChipViewModel
{
    public string Keyword { get; }
    public GroupMemberItemViewModel Owner { get; }

    public GroupKeywordChipViewModel(string keyword, GroupMemberItemViewModel owner)
    {
        Keyword = keyword;
        Owner = owner;
    }
}

public sealed partial class GroupMemberItemViewModel : ObservableObject
{
    private readonly LocalizationService _localization;

    public string AppName { get; }
    public string BlockModeGroupName { get; }
    public ObservableCollection<GroupKeywordChipViewModel> Keywords { get; } = new();
    public ObservableCollection<GroupKeywordChipViewModel> ExcludeKeywords { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveKeywordRule))]
    [NotifyPropertyChangedFor(nameof(SummaryCountText))]
    private bool _enableKeywordFiltering;

    [ObservableProperty] private bool _reverseMatching;
    [ObservableProperty] private bool _caseSensitive;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BlockKeywordsOnly))]
    private bool _blockEntireApp = true;

    [ObservableProperty] private bool _isExpanded;
    [ObservableProperty] private string _keywordInput = string.Empty;
    [ObservableProperty] private string _excludeKeywordInput = string.Empty;
    [ObservableProperty] private string? _duplicateNotice;

    public string KeywordsButtonText { get; }
    public string EnableFilteringText { get; }
    public string KeywordPlaceholderText { get; }
    public string AddKeywordButtonText { get; }
    public string ExcludeLabelText { get; }
    public string ExcludePlaceholderText { get; }
    public string AddExcludeButtonText { get; }
    public string ExcludeTooltipText { get; }
    public string ReverseMatchingText { get; }
    public string CaseSensitiveText { get; }
    public string BlockEntireAppText { get; }
    public string BlockKeywordsOnlyText { get; }
    public string EnableFilteringTooltipText { get; }
    public string ReverseMatchingTooltipText { get; }
    public string BlockEntireAppTooltipText { get; }
    public string BlockKeywordsOnlyTooltipText { get; }

    public bool BlockKeywordsOnly
    {
        get => !BlockEntireApp;
        set
        {
            if (BlockEntireApp == value)
            {
                BlockEntireApp = !value;
            }
        }
    }

    public bool HasActiveKeywordRule => EnableKeywordFiltering && (Keywords.Count > 0 || ExcludeKeywords.Count > 0);

    public string SummaryCountText
    {
        get
        {
            var kwPart = Keywords.Count > 0
                ? _localization.FormatClean("group_member_rule_summary", "{count} kw", ("count", Keywords.Count))
                : string.Empty;
            var excPart = ExcludeKeywords.Count > 0 ? $"{ExcludeKeywords.Count} exc" : string.Empty;
            if (!string.IsNullOrEmpty(kwPart) && !string.IsNullOrEmpty(excPart))
            {
                return $"{kwPart} · {excPart}";
            }
            return !string.IsNullOrEmpty(kwPart) ? kwPart : excPart;
        }
    }

    public GroupMemberItemViewModel(
        string appName,
        KeywordRuleConfig? initialRule,
        LocalizationService localization)
    {
        AppName = appName;
        BlockModeGroupName = $"GroupMemberMode_{appName.ToLowerInvariant()}";
        _localization = localization;

        KeywordsButtonText = localization.GetClean("group_member_keywords_btn", "Keywords");
        EnableFilteringText = localization.GetClean("keyword_modal_enable", "Enable keyword filtering");
        KeywordPlaceholderText = localization.GetClean("keyword_modal_placeholder", "Add keyword or website...");
        AddKeywordButtonText = localization.GetClean("keyword_modal_add", "Add");
        ExcludeLabelText = localization.GetClean("keyword_modal_exclude_label", "Exception keywords (always ignore)");
        ExcludePlaceholderText = localization.GetClean("keyword_modal_exclude_placeholder", "Add excluded keyword or URL…");
        AddExcludeButtonText = localization.GetClean("keyword_modal_exclude_add", "Add exception");
        ExcludeTooltipText = localization.GetClean("tooltip_rule_exclude_keywords", "Any window, tab, or URL matching an exception keyword is always ignored—it will never count toward the timer or be blocked, even if it also matches your main keywords.");
        ReverseMatchingText = localization.GetClean("keyword_modal_reverse", "Reverse matching (allow only listed keywords)");
        CaseSensitiveText = localization.GetClean("keyword_modal_case_sensitive", "Case-sensitive matching");
        BlockEntireAppText = localization.GetClean("keyword_modal_block_all", "Block entire app");
        BlockKeywordsOnlyText = localization.GetClean("keyword_modal_block_kw", "Block only when keyword matches");
        EnableFilteringTooltipText = localization.GetClean("tooltip_rule_keyword_filtering", "Only counts time and applies limits when a window or browser tab title contains one of your keywords—great for blocking a specific website or Discord channel without limiting the whole app.");
        ReverseMatchingTooltipText = localization.GetClean("tooltip_rule_reverse_matching", "Flips the rule around: the timer counts up as long as NONE of your listed keywords appear on screen. Great for allowing only study or work sites.");
        BlockEntireAppTooltipText = localization.GetClean("tooltip_rule_block_entire_app", "Once the timer runs out, the entire app will be closed and blocked from reopening until the limit resets.");
        BlockKeywordsOnlyTooltipText = localization.GetClean("tooltip_rule_block_keywords_only", "Once the timer runs out, the app only gets blocked when one of your keywords shows up again—as long as you stay off those pages or tabs, you can keep using it normally.");

        if (initialRule is not null)
        {
            _enableKeywordFiltering = initialRule.Enabled;
            _reverseMatching = initialRule.ReverseMatching;
            _caseSensitive = initialRule.CaseSensitive;
            _blockEntireApp = initialRule.BlockMode == KeywordBlockMode.FullApp;
            if (initialRule.Keywords is not null)
            {
                foreach (var kw in initialRule.Keywords)
                {
                    if (!string.IsNullOrWhiteSpace(kw))
                    {
                        Keywords.Add(new GroupKeywordChipViewModel(kw.Trim(), this));
                    }
                }
            }
            if (initialRule.ExcludeKeywords is not null)
            {
                foreach (var kw in initialRule.ExcludeKeywords)
                {
                    if (!string.IsNullOrWhiteSpace(kw))
                    {
                        ExcludeKeywords.Add(new GroupKeywordChipViewModel(kw.Trim(), this));
                    }
                }
            }
        }
    }

    public void AddKeyword(string raw)
    {
        DuplicateNotice = null;
        var trimmed = raw.Trim();
        if (string.IsNullOrEmpty(trimmed)) return;

        var comparison = CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (Keywords.Any(k => string.Equals(k.Keyword, trimmed, comparison)))
        {
            DuplicateNotice = _localization.FormatClean(
                "keyword_dialog_duplicate_keyword_message",
                "The keyword '{keyword}' is already in the list.",
                ("keyword", trimmed));
            return;
        }

        Keywords.Add(new GroupKeywordChipViewModel(trimmed, this));
        KeywordInput = string.Empty;
        EnableKeywordFiltering = true;
        RefreshSummary();
    }

    public void RemoveKeyword(GroupKeywordChipViewModel chip)
    {
        Keywords.Remove(chip);
        DuplicateNotice = null;
        RefreshSummary();
    }

    public void AddExcludeKeyword(string raw)
    {
        DuplicateNotice = null;
        var trimmed = raw.Trim();
        if (string.IsNullOrEmpty(trimmed)) return;

        var comparison = CaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        if (ExcludeKeywords.Any(k => string.Equals(k.Keyword, trimmed, comparison)))
        {
            DuplicateNotice = _localization.FormatClean(
                "keyword_dialog_duplicate_keyword_message",
                "The keyword '{keyword}' is already in the list.",
                ("keyword", trimmed));
            return;
        }

        ExcludeKeywords.Add(new GroupKeywordChipViewModel(trimmed, this));
        ExcludeKeywordInput = string.Empty;
        EnableKeywordFiltering = true;
        RefreshSummary();
    }

    public void RemoveExcludeKeyword(GroupKeywordChipViewModel chip)
    {
        ExcludeKeywords.Remove(chip);
        DuplicateNotice = null;
        RefreshSummary();
    }

    public void RefreshSummary()
    {
        OnPropertyChanged(nameof(HasActiveKeywordRule));
        OnPropertyChanged(nameof(SummaryCountText));
    }

    public KeywordRuleConfig ToKeywordRuleConfig() => new()
    {
        Enabled = EnableKeywordFiltering,
        ReverseMatching = ReverseMatching,
        CaseSensitive = CaseSensitive,
        BlockMode = BlockEntireApp ? KeywordBlockMode.FullApp : KeywordBlockMode.KeywordOnly,
        Keywords = Keywords.Select(k => k.Keyword).ToList(),
        ExcludeKeywords = ExcludeKeywords.Select(k => k.Keyword).ToList()
    };
}

public sealed partial class GroupEditorDialog : ContentDialog
{
    private readonly KeywordMatcherService _keywordMatcher;
    private readonly LocalizationService _localization;
    private readonly ObservableCollection<GroupMemberItemViewModel> _members = new();
    private nint _hostHwnd;

    public string? EditingGroupId { get; private set; }
    public string GroupNameResult { get; private set; } = string.Empty;
    public IReadOnlyList<string> GroupMembersResult => _members.Select(m => m.AppName).ToList();
    public IReadOnlyDictionary<string, KeywordRuleConfig> GroupMemberRulesResult
    {
        get
        {
            var map = new Dictionary<string, KeywordRuleConfig>(StringComparer.OrdinalIgnoreCase);
            foreach (var member in _members)
            {
                if (member.EnableKeywordFiltering || member.Keywords.Count > 0 || member.ExcludeKeywords.Count > 0)
                {
                    map[member.AppName] = member.ToKeywordRuleConfig();
                }
            }
            return map;
        }
    }
    public GroupDialogOutcome Outcome { get; private set; } = GroupDialogOutcome.Cancelled;

    public GroupEditorDialog(
        KeywordMatcherService keywordMatcher,
        LocalizationService localization)
    {
        _keywordMatcher = keywordMatcher;
        _localization = localization;
        InitializeComponent();
        FocusDismissHelper.Attach(this, DialogFocusSink);
        MembersRepeater.ItemsSource = _members;
    }

    public void AttachHostWindow(nint hwnd) => _hostHwnd = hwnd;

    public void Prepare(AppGroup? existingGroup, IReadOnlyList<string> knownApps)
    {
        Outcome = GroupDialogOutcome.Cancelled;
        ValidationErrorText.Visibility = Visibility.Collapsed;
        _members.Clear();

        EditingGroupId = existingGroup?.Id;
        var isEdit = existingGroup is not null;

        DialogTitleText.Text = isEdit
            ? _localization.GetClean("group_edit_title", "Edit application group")
            : _localization.GetClean("group_create_title", "Create application group");
        NameLabelText.Text = _localization.GetClean("group_name_label", "GROUP NAME");
        GroupNameInput.PlaceholderText = _localization.GetClean("group_name_placeholder", "e.g., Games, Social Media, Browsers");
        GroupNameInput.Text = existingGroup?.Name ?? string.Empty;
        MembersLabelText.Text = _localization.GetClean("group_members_label", "APPLICATIONS IN GROUP");
        AddMemberButton.Content = _localization.GetClean("scheduler_add_app", "+ Add app");
        BrowseExeButton.Content = _localization.GetClean("browse_button", "Browse for .exe");
        MembersEmptyHintText.Text = _localization.GetClean("group_error_members", "Please add at least one application to the group.");
        DeleteGroupButton.Content = _localization.GetClean("group_delete_btn", "Delete group");
        DeleteGroupButton.Visibility = isEdit ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.Content = _localization.GetClean("scheduler_cancel", "Cancel");
        SaveButton.Content = _localization.GetClean("group_save_btn", "Save group");

        var candidates = knownApps.ToList();
        if (existingGroup is not null)
        {
            foreach (var app in existingGroup.AppNames)
            {
                KeywordRuleConfig? memberRule = null;
                if (existingGroup.MemberKeywordRules is not null)
                {
                    existingGroup.MemberKeywordRules.TryGetValue(app, out memberRule);
                }

                _members.Add(new GroupMemberItemViewModel(app, memberRule, _localization));
                if (!candidates.Contains(app, StringComparer.OrdinalIgnoreCase))
                {
                    candidates.Add(app);
                }
            }
        }

        CandidateAppCombo.ItemsSource = candidates;
        if (candidates.Count > 0)
        {
            CandidateAppCombo.SelectedIndex = 0;
        }
        UpdateEmptyMembersHint();
    }

    private void UpdateEmptyMembersHint()
    {
        MembersEmptyHintText.Visibility = _members.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AddMemberInternal(string appName)
    {
        if (string.IsNullOrWhiteSpace(appName)) return;
        var clean = appName.Trim();
        if (_keywordMatcher.IsProtectedSelfProgram(clean))
        {
            ShowError(_localization.FormatClean("error_cannot_block_self", "Cannot include TimeFence itself ({app_name}).", ("app_name", clean)));
            return;
        }

        if (!_members.Any(m => string.Equals(m.AppName, clean, StringComparison.OrdinalIgnoreCase)))
        {
            _members.Add(new GroupMemberItemViewModel(clean, null, _localization));
            UpdateEmptyMembersHint();
        }
        ValidationErrorText.Visibility = Visibility.Collapsed;
    }

    private void AddMemberButton_Click(object sender, RoutedEventArgs e)
    {
        if (CandidateAppCombo.SelectedItem is string selected)
        {
            AddMemberInternal(selected);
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
        if (file is null) return;
        AddMemberInternal(Path.GetFileName(file.Path));
    }

    private void ToggleMemberKeywords_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: GroupMemberItemViewModel member })
        {
            member.IsExpanded = !member.IsExpanded;
        }
    }

    private void RemoveMemberChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: GroupMemberItemViewModel member })
        {
            _members.Remove(member);
            UpdateEmptyMembersHint();
        }
    }

    private void MemberKeywordBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && sender is TextBox { Tag: GroupMemberItemViewModel member })
        {
            member.AddKeyword(member.KeywordInput);
            e.Handled = true;
        }
    }

    private void AddMemberKeywordButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: GroupMemberItemViewModel member })
        {
            member.AddKeyword(member.KeywordInput);
        }
    }

    private void RemoveMemberKeywordChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: GroupKeywordChipViewModel chip })
        {
            chip.Owner.RemoveKeyword(chip);
        }
    }

    private void MemberExcludeKeywordBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && sender is TextBox { Tag: GroupMemberItemViewModel member })
        {
            member.AddExcludeKeyword(member.ExcludeKeywordInput);
            e.Handled = true;
        }
    }

    private void AddMemberExcludeKeywordButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: GroupMemberItemViewModel member })
        {
            member.AddExcludeKeyword(member.ExcludeKeywordInput);
        }
    }

    private void RemoveMemberExcludeKeywordChip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: GroupKeywordChipViewModel chip })
        {
            chip.Owner.RemoveExcludeKeyword(chip);
        }
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        Outcome = GroupDialogOutcome.Deleted;
        Hide();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Outcome = GroupDialogOutcome.Cancelled;
        Hide();
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var name = GroupNameInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            ShowError(_localization.GetClean("group_error_name", "Please enter a group name."));
            return;
        }

        if (_members.Count == 0)
        {
            ShowError(_localization.GetClean("group_error_members", "Please add at least one application to the group."));
            return;
        }

        GroupNameResult = name;
        Outcome = GroupDialogOutcome.Saved;
        Hide();
    }

    private void ShowError(string msg)
    {
        ValidationErrorText.Text = msg;
        ValidationErrorText.Visibility = Visibility.Visible;
    }
}
