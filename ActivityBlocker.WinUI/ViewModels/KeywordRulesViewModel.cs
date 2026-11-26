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
    [ObservableProperty] private string _keywordPlaceholderText = "Add a keyword...";
    [ObservableProperty] private string _addKeywordButtonText = "Add keyword";
    [ObservableProperty] private string _backgroundDetectionText = "Enable background activity detection";
    [ObservableProperty] private string _ruleOptionsEyebrowText = "RULE OPTIONS";
    [ObservableProperty] private string _caseSensitiveText = "Case-sensitive matching";
    [ObservableProperty] private string _blockingBehaviourText = "Blocking behaviour";
    [ObservableProperty] private string _blockEntireAppText = "Block the entire application";
    [ObservableProperty] private string _blockKeywordOnlyText = "Block only when a keyword matches";
    [ObservableProperty] private string _previewEyebrowText = "PREVIEW";
    [ObservableProperty] private string _resetButtonText = "Reset";
    [ObservableProperty] private string _cancelButtonText = "Cancel";
    [ObservableProperty] private string _saveRulesButtonText = "Save rules";

    public ObservableCollection<string> Keywords { get; } = new();

    public KeywordRulesViewModel(LocalizationService localization)
    {
        _localization = localization;
        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();
        RefreshLocalizedLabels();
    }

    public void RefreshLocalizedLabels()
    {
        DialogTitleText = _localization.GetClean("keyword_rules_button", "Keyword rules");
        EnableFilteringText = _localization.GetClean("keyword_enable_short", "Enable keyword filtering");
        ReverseMatchingText = _localization.GetClean("keyword_reverse_short", "Reverse matching (allow only listed keywords)");
        KeywordsEyebrowText = _localization.GetClean("keyword_eyebrow", "KEYWORDS");
        KeywordPlaceholderText = _localization.GetClean("keyword_input_placeholder_short", "Add a keyword...");
        AddKeywordButtonText = _localization.GetClean("keyword_add_short", "Add keyword");
        BackgroundDetectionText = _localization.GetClean("keyword_background_short", "Enable background activity detection");
        RuleOptionsEyebrowText = _localization.GetClean("keyword_options_eyebrow", "RULE OPTIONS");
        CaseSensitiveText = _localization.GetClean("keyword_case_sensitive_checkbox", "Case-sensitive matching");
        BlockingBehaviourText = _localization.GetClean("keyword_block_mode_title", "Blocking behaviour");
        BlockEntireAppText = _localization.GetClean("keyword_block_mode_full_app", "Block the entire application");
        BlockKeywordOnlyText = _localization.GetClean("keyword_block_mode_keyword_only", "Block only when a keyword matches");
        PreviewEyebrowText = _localization.GetClean("keyword_preview_eyebrow", "PREVIEW");
        ResetButtonText = _localization.GetClean("keyword_dialog_reset_button", "Reset");
        CancelButtonText = _localization.GetClean("keyword_dialog_cancel_button", "Cancel");
        SaveRulesButtonText = _localization.GetClean("keyword_save_rules_button", "Save rules");
        OnPropertyChanged(nameof(PreviewText));
    }

    public string PreviewText
    {
        get
        {
            if (!Enabled && !BackgroundDetectionEnabled)
            {
                return _localization.GetClean(
                    "keyword_preview_disabled_focus",
                    "Filtering is disabled. Timer runs whenever this application is focused.");
            }

            if (Enabled && Keywords.Count == 0)
            {
                return BackgroundDetectionEnabled
                    ? _localization.GetClean("keyword_preview_no_kw_bg", "No keywords configured  ·  Timer counts in background")
                    : _localization.GetClean("keyword_preview_no_kw_focus", "No keywords configured  ·  Timer always runs when focused");
            }

            if (Enabled)
            {
                var modeDesc = BlockEntireApp
                    ? _localization.GetClean("keyword_preview_blocks_entire_app", "blocks entire app")
                    : _localization.GetClean("keyword_preview_blocks_keywords_only", "blocks matching windows only");
                var dirDesc = ReverseMatching
                    ? _localization.GetClean("keyword_preview_reversed_tag", "reversed matching")
                    : _localization.GetClean("keyword_preview_standard_tag", "keyword match");
                var bgDesc = BackgroundDetectionEnabled
                    ? _localization.GetClean("keyword_preview_bg_tag", "  ·  BG enabled")
                    : string.Empty;

                return _localization.FormatClean(
                    "keyword_preview_summary_fmt",
                    "Filtering is enabled  ·  {count} keyword(s) configured ({dir}, {mode}){bg}",
                    ("count", Keywords.Count),
                    ("dir", dirDesc),
                    ("mode", modeDesc),
                    ("bg", bgDesc));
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
                "keyword_duplicate_fmt",
                "'{keyword}' is already in the keyword list.",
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
