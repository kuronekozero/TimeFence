using System.Collections.ObjectModel;
using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class KeywordRulesViewModel : ObservableObject
{
    private readonly LocalizationService _localization;

    [ObservableProperty] private string _appName = string.Empty;
    [ObservableProperty] private string _appBadgeLabel = string.Empty;
    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private bool _reverseMatching;
    [ObservableProperty] private bool _caseSensitive;
    [ObservableProperty] private bool _blockEntireApp = true;
    [ObservableProperty] private bool _backgroundDetectionEnabled;
    [ObservableProperty] private string _keywordInput = string.Empty;
    [ObservableProperty] private string? _duplicateNotice;

    [ObservableProperty] private string _dialogTitleText = "Keyword rules";
    [ObservableProperty] private string _enableFilteringText = "Enable keyword filtering";
    [ObservableProperty] private string _reverseMatchingText = "Reverse matching (allow only listed keywords)";
    [ObservableProperty] private string _keywordsEyebrowText = "KEYWORDS";
    [ObservableProperty] private string _keywordPlaceholderText = "Add a keyword…";
    [ObservableProperty] private string _addKeywordButtonText = "Add keyword";
    [ObservableProperty] private string _backgroundDetectText = "Enable background activity detection";
    [ObservableProperty] private string _ruleOptionsEyebrowText = "RULE OPTIONS";
    [ObservableProperty] private string _caseSensitiveText = "Case-sensitive matching";
    [ObservableProperty] private string _blockingBehaviorText = "Blocking behaviour";
    [ObservableProperty] private string _blockEntireAppText = "Block the entire application";
    [ObservableProperty] private string _blockKeywordsOnlyText = "Block only when a keyword matches";
    [ObservableProperty] private string _previewEyebrowText = "PREVIEW";
    [ObservableProperty] private string _resetButtonText = "Reset";
    [ObservableProperty] private string _cancelButtonText = "Cancel";
    [ObservableProperty] private string _saveRulesButtonText = "Save rules";

    public ObservableCollection<string> Keywords { get; } = new();

    public KeywordRulesViewModel(LocalizationService localization)
    {
        _localization = localization;
        RefreshLocalizedLabels();
    }

    private void RefreshLocalizedLabels()
    {
        DialogTitleText = _localization.GetClean("keyword_modal_title", "Keyword rules");
        EnableFilteringText = _localization.GetClean("keyword_modal_enable", "Enable keyword filtering");
        ReverseMatchingText = _localization.GetClean("keyword_modal_reverse", "Reverse matching (allow only listed keywords)");
        KeywordsEyebrowText = _localization.GetClean("keyword_modal_keywords", "KEYWORDS");
        KeywordPlaceholderText = _localization.GetClean("keyword_modal_placeholder", "Add a keyword…");
        AddKeywordButtonText = _localization.GetClean("keyword_modal_add", "Add keyword");
        BackgroundDetectText = _localization.GetClean("keyword_modal_bg_detect", "Enable background activity detection");
        RuleOptionsEyebrowText = _localization.GetClean("keyword_modal_rule_options", "RULE OPTIONS");
        CaseSensitiveText = _localization.GetClean("keyword_modal_case_sensitive", "Case-sensitive matching");
        BlockingBehaviorText = _localization.GetClean("keyword_modal_behavior", "Blocking behaviour");
        BlockEntireAppText = _localization.GetClean("keyword_modal_block_all", "Block the entire application");
        BlockKeywordsOnlyText = _localization.GetClean("keyword_modal_block_kw", "Block only when a keyword matches");
        PreviewEyebrowText = _localization.GetClean("keyword_modal_preview", "PREVIEW");
        ResetButtonText = _localization.GetClean("keyword_modal_reset", "Reset");
        CancelButtonText = _localization.GetClean("keyword_modal_cancel", "Cancel");
        SaveRulesButtonText = _localization.GetClean("keyword_modal_save", "Save rules");
    }

    public string PreviewText
    {
        get
        {
            if (!Enabled && !BackgroundDetectionEnabled)
            {
                return _localization.GetClean("keyword_preview_disabled", "Filtering is disabled. Timer runs whenever this application is focused.");
            }

            if (Enabled && Keywords.Count == 0)
            {
                return BackgroundDetectionEnabled
                    ? _localization.GetClean("background_detection_preview_enabled", "No keywords configured  ·  Timer counts in background")
                    : _localization.GetClean("keyword_preview_no_keywords", "No keywords configured  ·  Timer always runs when focused");
            }

            if (Enabled)
            {
                var caseText = CaseSensitive
                    ? _localization.GetClean("keyword_preview_case_sensitive", "case-sensitive")
                    : _localization.GetClean("keyword_preview_case_insensitive", "case-insensitive");
                var blockText = BlockEntireApp
                    ? _localization.GetClean("keyword_preview_blocks_entire_app", "blocks entire app")
                    : _localization.GetClean("keyword_preview_blocks_keywords_only", "blocks only matching windows");
                return _localization.FormatClean(
                    "keyword_preview_active",
                    "Timer runs when {keyword_count} keyword(s) are detected ({case_text}). When timer expires, {block_text}.",
                    ("keyword_count", Keywords.Count),
                    ("case_text", caseText),
                    ("block_text", blockText));
            }

            return _localization.GetClean("background_detection_preview_enabled", "Background activity detection is enabled.");
        }
    }

    public void Load(string appName, KeywordRuleConfig? keywordConfig, BackgroundDetectionConfig? backgroundConfig)
    {
        RefreshLocalizedLabels();

        AppName = appName;
        var clean = appName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? appName[..^4]
            : appName;
        AppBadgeLabel = clean.ToUpperInvariant();

        Enabled = keywordConfig?.Enabled ?? false;
        ReverseMatching = keywordConfig?.ReverseMatching ?? false;
        CaseSensitive = keywordConfig?.CaseSensitive ?? false;
        BlockEntireApp = (keywordConfig?.BlockMode ?? KeywordBlockMode.FullApp) == KeywordBlockMode.FullApp;
        BackgroundDetectionEnabled = backgroundConfig?.Enabled ?? false;
        KeywordInput = string.Empty;
        DuplicateNotice = null;

        Keywords.Clear();
        if (keywordConfig?.Keywords is not null)
        {
            foreach (var kw in keywordConfig.Keywords)
            {
                if (!string.IsNullOrWhiteSpace(kw))
                {
                    Keywords.Add(kw);
                }
            }
        }

        OnPropertyChanged(nameof(PreviewText));
    }

    partial void OnEnabledChanged(bool value) => OnPropertyChanged(nameof(PreviewText));
    partial void OnReverseMatchingChanged(bool value) => OnPropertyChanged(nameof(PreviewText));
    partial void OnCaseSensitiveChanged(bool value) => OnPropertyChanged(nameof(PreviewText));
    partial void OnBlockEntireAppChanged(bool value) => OnPropertyChanged(nameof(PreviewText));
    partial void OnBackgroundDetectionEnabledChanged(bool value) => OnPropertyChanged(nameof(PreviewText));

    [RelayCommand]
    public void AddKeyword()
    {
        DuplicateNotice = null;
        var trimmed = KeywordInput.Trim();
        if (string.IsNullOrEmpty(trimmed)) return;

        if (Keywords.Any(k => string.Equals(k, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            DuplicateNotice = _localization.FormatClean(
                "keyword_dialog_duplicate_keyword_message",
                "The keyword '{keyword}' is already in the list.",
                ("keyword", trimmed));
            return;
        }

        Keywords.Add(trimmed);
        KeywordInput = string.Empty;
        OnPropertyChanged(nameof(PreviewText));
    }

    [RelayCommand]
    public void RemoveKeyword(string keyword)
    {
        Keywords.Remove(keyword);
        DuplicateNotice = null;
        OnPropertyChanged(nameof(PreviewText));
    }

    [RelayCommand]
    public void ResetAll()
    {
        Enabled = false;
        ReverseMatching = false;
        CaseSensitive = false;
        BlockEntireApp = true;
        BackgroundDetectionEnabled = false;
        KeywordInput = string.Empty;
        DuplicateNotice = null;
        Keywords.Clear();
        OnPropertyChanged(nameof(PreviewText));
    }

    public (KeywordRuleConfig KeywordConfig, bool BackgroundEnabled) BuildResult()
    {
        return (
            new KeywordRuleConfig
            {
                Enabled = Enabled,
                ReverseMatching = ReverseMatching,
                CaseSensitive = CaseSensitive,
                BlockMode = BlockEntireApp ? KeywordBlockMode.FullApp : KeywordBlockMode.KeywordOnly,
                Keywords = Keywords.ToList()
            },
            BackgroundDetectionEnabled
        );
    }
}
