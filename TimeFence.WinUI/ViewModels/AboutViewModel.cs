using System.Collections.ObjectModel;
using System.Reflection;
using TimeFence.Core.Services;
using TimeFence.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace TimeFence.WinUI.ViewModels;

public sealed partial class AboutViewModel : ObservableObject
{
    private readonly LocalizationService _localization;

    public string BrandNameText => "TimeFence";
    public string BrandSubtitleText => "APP & WEBSITE CONTROL";
    public string BrandSloganText => "Monitor. Schedule. Control.";
    [ObservableProperty] private string _pageTitleText = "About TimeFence";
    [ObservableProperty] private string _pageSubtitleText = "Application information, capabilities and technical details.";
    [ObservableProperty] private string _aboutCardEyebrowText = "ABOUT THE APP";
    [ObservableProperty] private string _headlineText = "Stay in control of your screen time.";
    [ObservableProperty] private string _bodyText = "TimeFence helps you set smart limits for selected Windows applications, plan blocking schedules and reduce distractions with transparent monitoring and configurable protection.";
    [ObservableProperty] private string _techEyebrowText = "TECHNICAL INFORMATION";
    [ObservableProperty] private string _versionLabelText = "Version";
    [ObservableProperty] private string _platformLabelText = "Platform";
    [ObservableProperty] private string _platformText = "Windows desktop (.NET 8)";
    [ObservableProperty] private string _uiFrameworkLabelText = "UI framework";
    [ObservableProperty] private string _uiFrameworkText = "WinUI 3 (Windows App SDK)";
    [ObservableProperty] private string _editionLabelText = "Edition";
    [ObservableProperty] private string _editionValueText = "Windows Standalone Edition";
    [ObservableProperty] private string _featuresHeadingText = "FEATURES";
    [ObservableProperty] private string _devHeadingText = "DEVELOPER & SUPPORT";
    [ObservableProperty] private string _devSublabelText = "Application details";
    [ObservableProperty] private string _devBodyText = "TimeFence is open-source software, distributed under the MIT License.";
    [ObservableProperty] private string _distributionLabelText = "License";
    [ObservableProperty] private string _distributionValueText = "Open Source (MIT License)";
    [ObservableProperty] private string _gitHubLabelText = "GitHub repository";
    [ObservableProperty] private string _contactLabelText = "Bug reports & feedback";
    [ObservableProperty] private string _openLogsButtonText = "Open logs folder";
    [ObservableProperty] private string _reportBugButtonText = "Report a bug";
    [ObservableProperty] private string _footerNoteText = "All monitoring data stays locally on your device.";
    [ObservableProperty] private string _privacyEyebrowText = "PRIVACY & LOCAL DATA";
    [ObservableProperty] private string _privacyBodyText = "TimeFence runs 100% locally on your PC. Zero telemetry, zero analytics tracking, and no cloud uploads—your limits, schedules, and history stay in your local AppData folder and survive app updates.";
    [ObservableProperty] private string _legalEyebrowText = "OPEN SOURCE & MIT LICENSE";
    [ObservableProperty] private string _copyrightNoticeText = "© 2026 Timofei Popov — Open source, distributed under the MIT License.";
    [ObservableProperty] private string _openSourceNoticesText = "TimeFence is open-source software distributed under the MIT License. Built on Windows (.NET 8 & WinUI 3) using third-party runtime components provided under their respective authors' terms.";
    [ObservableProperty] private string _contributorsEyebrowText = "CONTRIBUTORS";
    [ObservableProperty] private string _contributorsIntroText = "Special thanks to the contributors who helped translate and improve TimeFence:";
    [ObservableProperty] private string _contributorOlekxiiyRoleText = "Helped translate TimeFence into Japanese, Simplified Chinese, and Traditional Chinese (Taiwan & Hong Kong).";
    [ObservableProperty] private string _contributorTranslationBadgeText = "Translation";

    public string ContributorOlekxiiyNameText => "Olekxiiy";
    public string VersionText { get; }
    public string GitHubUrl => BugReportService.GitHubRepoUrl;
    public string GitHubIssuesUrl => BugReportService.GitHubIssuesUrl;

    public ObservableCollection<string> Features { get; } = new();

    public AboutViewModel(LocalizationService localization)
    {
        _localization = localization;
        VersionText = ResolveAppVersion();
        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();
        RefreshLocalizedLabels();
    }

    private static string ResolveAppVersion()
    {
        var asm = Assembly.GetExecutingAssembly();
        var infoVer = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        string raw;
        if (!string.IsNullOrWhiteSpace(infoVer))
        {
            var plusIdx = infoVer.IndexOf('+');
            raw = (plusIdx > 0 ? infoVer[..plusIdx] : infoVer).Trim();
        }
        else
        {
            var v = asm.GetName().Version;
            raw = v is not null ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" : "1.0.1";
        }

        raw = raw.TrimStart('v', 'V');
        return $"v{raw}";
    }

    public void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("about_page_title", "About TimeFence");
        PageSubtitleText = _localization.GetClean("about_page_subtitle", "Application information, capabilities and technical details.");
        AboutCardEyebrowText = _localization.GetClean("about_card_eyebrow", "ABOUT THE APP");
        HeadlineText = _localization.GetClean("about_headline", "Stay in control of your screen time.");
        BodyText = _localization.GetClean("about_body", "TimeFence helps you set smart limits for selected Windows applications, plan blocking schedules and reduce distractions with transparent monitoring and configurable protection.");
        TechEyebrowText = _localization.GetClean("about_tech_eyebrow", "TECHNICAL INFORMATION");
        VersionLabelText = _localization.GetClean("about_version_label", "Version");
        PlatformLabelText = _localization.GetClean("about_platform_label", "Platform");
        PlatformText = _localization.GetClean("about_platform_value", "Windows desktop (.NET 8)");
        UiFrameworkLabelText = _localization.GetClean("about_ui_label", "UI framework");
        UiFrameworkText = _localization.GetClean("about_ui_value", "WinUI 3 (Windows App SDK)");
        EditionLabelText = _localization.GetClean("about_edition_label", "Edition");
        EditionValueText = _localization.GetClean("about_edition_standalone", "Windows Standalone Edition");
        FeaturesHeadingText = _localization.GetClean("about_features_heading", "FEATURES");
        DevHeadingText = _localization.GetClean("about_dev_heading", "DEVELOPER & SUPPORT");
        DevSublabelText = _localization.GetClean("about_dev_sublabel", "Application details");
        DevBodyText = _localization.GetClean("about_dev_body", "TimeFence is open-source software, distributed under the MIT License.");
        DistributionLabelText = _localization.GetClean("about_license_label", "License");
        DistributionValueText = _localization.GetClean("about_license_value", "Open Source (MIT License)");
        GitHubLabelText = _localization.GetClean("about_github_label", "GitHub repository");
        ContactLabelText = _localization.GetClean("about_contact_label", "Bug reports & feedback");
        OpenLogsButtonText = _localization.GetClean("about_open_logs_btn", "Open logs folder");
        ReportBugButtonText = _localization.GetClean("about_report_bug_btn", "Report a bug");
        FooterNoteText = _localization.GetClean("about_footer_note", "All monitoring data stays locally on your device.");
        PrivacyEyebrowText = _localization.GetClean("about_privacy_title", "PRIVACY & LOCAL DATA");
        PrivacyBodyText = _localization.GetClean("about_privacy_body", "TimeFence runs 100% locally on your PC. Zero telemetry, zero analytics tracking, and no cloud uploads—your limits, schedules, and history stay in your local AppData folder and survive app updates.");
        LegalEyebrowText = _localization.GetClean("about_legal_heading", "OPEN SOURCE & MIT LICENSE");
        CopyrightNoticeText = _localization.GetClean("about_copyright_notice", "© 2026 Timofei Popov — Open source, distributed under the MIT License.");
        OpenSourceNoticesText = _localization.GetClean("about_oss_notices", "TimeFence is open-source software distributed under the MIT License. Built on Windows (.NET 8 & WinUI 3) using third-party runtime components provided under their respective authors' terms.");
        ContributorsEyebrowText = _localization.GetClean("about_contributors_heading", "CONTRIBUTORS");
        ContributorsIntroText = _localization.GetClean("about_contributors_intro", "Special thanks to the contributors who helped translate and improve TimeFence:");
        ContributorOlekxiiyRoleText = _localization.GetClean("about_contributor_olekxiiy_role", "Helped translate TimeFence into Japanese, Simplified Chinese, and Traditional Chinese (Taiwan & Hong Kong).");
        ContributorTranslationBadgeText = _localization.GetClean("about_contributor_translation_badge", "Translation");

        Features.Clear();
        Features.Add(_localization.GetClean("about_feature_item_1", "Flexible daily, weekday, or single-date app limits"));
        Features.Add(_localization.GetClean("about_feature_item_2", "Weekly schedules with full-block & timed-budget rules"));
        Features.Add(_localization.GetClean("about_feature_item_3", "Keyword-aware blocking rules & background detection"));
        Features.Add(_localization.GetClean("about_feature_item_8", "Daily, weekly & monthly screen-time and website analytics"));
        Features.Add(_localization.GetClean("about_feature_item_4", "One-click configuration export and import across devices"));
        Features.Add(_localization.GetClean("about_feature_item_5", "Customizable warning widget & sound notifications"));
        Features.Add(_localization.GetClean("about_feature_item_6", "Idle-time detection, dark mode and daily reset"));
        Features.Add(_localization.GetClean("about_feature_item_7", "Password lock and anti-bypass watchdog protection"));
    }
}
