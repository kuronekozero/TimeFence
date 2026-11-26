using System.Collections.ObjectModel;
using ActivityBlocker.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class KeywordRulesViewModel : ObservableObject
{
    [ObservableProperty] private string _appName = string.Empty;
    [ObservableProperty] private string _appBadgeLabel = string.Empty;
    [ObservableProperty] private bool _enabled;
    [ObservableProperty] private bool _reverseMatching;
    [ObservableProperty] private bool _caseSensitive;
    [ObservableProperty] private bool _blockEntireApp = true;
    [ObservableProperty] private bool _backgroundDetectionEnabled;
    [ObservableProperty] private string _keywordInput = string.Empty;
    [ObservableProperty] private string? _duplicateNotice;

    public ObservableCollection<string> Keywords { get; } = new();

    public string PreviewText
    {
        get
        {
            if (!Enabled && !BackgroundDetectionEnabled)
            {
                return "Filtering is disabled. Timer runs whenever this application is focused.";
            }

            if (Enabled && Keywords.Count == 0)
            {
                return BackgroundDetectionEnabled
                    ? "No keywords configured  ·  Timer counts in background"
                    : "No keywords configured  ·  Timer always runs when focused";
            }

            if (Enabled)
            {
                var modeDesc = BlockEntireApp ? "blocks entire app" : "blocks matching windows only";
                var dirDesc = ReverseMatching ? "reversed matching" : "keyword match";
                var bgDesc = BackgroundDetectionEnabled ? "  ·  BG enabled" : string.Empty;
                return $"Filtering is enabled  ·  {Keywords.Count} keyword(s) configured ({dirDesc}, {modeDesc}){bgDesc}";
            }

            return "Background activity detection is enabled.";
        }
    }

    public void Load(string appName, KeywordRuleConfig? keywordConfig, BackgroundDetectionConfig? backgroundConfig)
    {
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
            DuplicateNotice = $"'{trimmed}' is already in the keyword list.";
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
