using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using TimeFence.Core.Services;

namespace TimeFence.WinUI.ViewModels;

public enum FaqCategoryFilter
{
    All,
    Websites,
    Rules,
    Settings
}

public sealed partial class FaqItemViewModel : ObservableObject
{
    public string Id { get; }
    public FaqCategoryFilter Category { get; }
    public string QuestionKey { get; }
    public string AnswerKey { get; }
    public string CategoryKey { get; }

    [ObservableProperty] private string _categoryLabel = string.Empty;
    [ObservableProperty] private string _question = string.Empty;
    [ObservableProperty] private string _answer = string.Empty;
    [ObservableProperty] private bool _isExpanded;

    public Visibility ExpandedVisibility => IsExpanded ? Visibility.Visible : Visibility.Collapsed;
    public string ChevronGlyph => IsExpanded ? "\uE70E" : "\uE70D";

    public FaqItemViewModel(
        string id,
        FaqCategoryFilter category,
        string categoryKey,
        string questionKey,
        string answerKey,
        bool defaultExpanded = false)
    {
        Id = id;
        Category = category;
        CategoryKey = categoryKey;
        QuestionKey = questionKey;
        AnswerKey = answerKey;
        _isExpanded = defaultExpanded;
    }

    partial void OnIsExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(ExpandedVisibility));
        OnPropertyChanged(nameof(ChevronGlyph));
    }
}

public sealed partial class FaqViewModel : ObservableObject
{
    private readonly LocalizationService _localization;
    private readonly List<FaqItemViewModel> _allItems;

    [ObservableProperty] private string _pageTitleText = "FAQ & Tips";
    [ObservableProperty] private string _pageSubtitleText = "Practical answers, browser setup tricks, and how TimeFence rules work under the hood.";
    [ObservableProperty] private string _searchPlaceholderText = "Search questions, settings, or tips...";
    [ObservableProperty] private string _clearSearchText = "Clear";
    [ObservableProperty] private string _expandAllText = "Expand all";
    [ObservableProperty] private string _collapseAllText = "Collapse all";
    [ObservableProperty] private string _catAllText = "All topics";
    [ObservableProperty] private string _catWebsitesText = "Websites & URLs";
    [ObservableProperty] private string _catRulesText = "Limits & Schedules";
    [ObservableProperty] private string _catSettingsText = "Settings & Support";
    [ObservableProperty] private string _emptyTitleText = "No matching questions found.";
    [ObservableProperty] private string _emptyResetText = "Reset search";

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private FaqCategoryFilter _selectedCategory = FaqCategoryFilter.All;

    public Visibility ClearSearchVisibility =>
        string.IsNullOrWhiteSpace(SearchQuery) ? Visibility.Collapsed : Visibility.Visible;

    public Visibility EmptyStateVisibility =>
        FilteredItems.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public ObservableCollection<FaqItemViewModel> FilteredItems { get; } = new();

    public FaqViewModel(LocalizationService localization)
    {
        _localization = localization;
        _allItems = BuildFaqItems();
        _localization.LanguageChanged += (_, _) => RefreshLocalizedContent();
        RefreshLocalizedContent();
    }

    partial void OnSearchQueryChanged(string value)
    {
        OnPropertyChanged(nameof(ClearSearchVisibility));
        ApplyFilter();
    }

    partial void OnSelectedCategoryChanged(FaqCategoryFilter value)
    {
        ApplyFilter();
    }

    public void RefreshLocalizedContent()
    {
        PageTitleText = _localization.GetClean("faq_page_title", "FAQ & Tips");
        PageSubtitleText = _localization.GetClean(
            "faq_page_subtitle",
            "Practical answers, browser setup tricks, and how TimeFence rules work under the hood.");
        SearchPlaceholderText = _localization.GetClean("faq_search_placeholder", "Search questions, settings, or tips...");
        ClearSearchText = _localization.GetClean("faq_clear_search", "Clear");
        ExpandAllText = _localization.GetClean("faq_expand_all", "Expand all");
        CollapseAllText = _localization.GetClean("faq_collapse_all", "Collapse all");
        CatAllText = _localization.GetClean("faq_cat_all", "All topics");
        CatWebsitesText = _localization.GetClean("faq_cat_websites", "Websites & URLs");
        CatRulesText = _localization.GetClean("faq_cat_rules", "Limits & Schedules");
        CatSettingsText = _localization.GetClean("faq_cat_settings", "Settings & Support");
        EmptyTitleText = _localization.GetClean("faq_empty_title", "No matching questions found.");
        EmptyResetText = _localization.GetClean("faq_empty_reset", "Reset search");

        foreach (var item in _allItems)
        {
            item.CategoryLabel = _localization.GetClean(item.CategoryKey, item.Category.ToString());
            item.Question = _localization.GetClean(item.QuestionKey, item.QuestionKey);
            item.Answer = _localization.GetClean(item.AnswerKey, item.AnswerKey);
        }

        ApplyFilter();
    }

    public void ApplyFilter()
    {
        var query = (SearchQuery ?? string.Empty).Trim();
        var matches = _allItems.Where(item =>
        {
            if (SelectedCategory != FaqCategoryFilter.All && item.Category != SelectedCategory)
            {
                return false;
            }

            if (string.IsNullOrEmpty(query))
            {
                return true;
            }

            return item.Question.Contains(query, StringComparison.OrdinalIgnoreCase)
                || item.Answer.Contains(query, StringComparison.OrdinalIgnoreCase)
                || item.CategoryLabel.Contains(query, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        FilteredItems.Clear();
        foreach (var item in matches)
        {
            FilteredItems.Add(item);
        }

        OnPropertyChanged(nameof(EmptyStateVisibility));
    }

    public void ExpandAllVisible()
    {
        foreach (var item in FilteredItems)
        {
            item.IsExpanded = true;
        }
    }

    public void CollapseAllVisible()
    {
        foreach (var item in FilteredItems)
        {
            item.IsExpanded = false;
        }
    }

    public void ResetFilters()
    {
        SelectedCategory = FaqCategoryFilter.All;
        SearchQuery = string.Empty;
    }

    private static List<FaqItemViewModel> BuildFaqItems() =>
    [
        new("1", FaqCategoryFilter.Websites, "faq_cat_websites", "faq_q_1", "faq_a_1", defaultExpanded: true),
        new("2", FaqCategoryFilter.Websites, "faq_cat_websites", "faq_q_2", "faq_a_2", defaultExpanded: true),
        new("3", FaqCategoryFilter.Websites, "faq_cat_websites", "faq_q_3", "faq_a_3"),
        new("4", FaqCategoryFilter.Websites, "faq_cat_websites", "faq_q_4", "faq_a_4"),
        new("5", FaqCategoryFilter.Rules, "faq_cat_rules", "faq_q_5", "faq_a_5"),
        new("6", FaqCategoryFilter.Rules, "faq_cat_rules", "faq_q_6", "faq_a_6"),
        new("7", FaqCategoryFilter.Rules, "faq_cat_rules", "faq_q_7", "faq_a_7"),
        new("8", FaqCategoryFilter.Settings, "faq_cat_settings", "faq_q_8", "faq_a_8"),
        new("9", FaqCategoryFilter.Rules, "faq_cat_rules", "faq_q_9", "faq_a_9"),
        new("10", FaqCategoryFilter.Settings, "faq_cat_settings", "faq_q_10", "faq_a_10"),
        new("11", FaqCategoryFilter.Settings, "faq_cat_settings", "faq_q_11", "faq_a_11"),
        new("12", FaqCategoryFilter.Settings, "faq_cat_settings", "faq_q_12", "faq_a_12"),
        new("13", FaqCategoryFilter.Settings, "faq_cat_settings", "faq_q_13", "faq_a_13"),
        new("14", FaqCategoryFilter.Settings, "faq_cat_settings", "faq_q_14", "faq_a_14"),
    ];
}
