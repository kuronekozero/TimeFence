using System.Collections.ObjectModel;
using System.Reflection;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class AboutViewModel : ObservableObject
{
    private readonly LocalizationService _localization;
    private readonly SteamworksService _steamworks;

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
    [ObservableProperty] private string _devBodyText = "TimeFence is privately developed and maintained as a dedicated Windows productivity utility.";
    [ObservableProperty] private string _distributionLabelText = "Distribution";
    [ObservableProperty] private string _distributionValueText = "Windows Desktop Software (Steam & Standalone)";
    [ObservableProperty] private string _contactLabelText = "Contact & feedback";
    [ObservableProperty] private string _copyEmailButtonText = "Copy email";
    [ObservableProperty] private string _copiedEmailButtonText = "Copied!";
    [ObservableProperty] private string _openLogsButtonText = "Open logs folder";
    [ObservableProperty] private string _footerNoteText = "All monitoring data stays locally on your device.";
    [ObservableProperty] private string _privacyEyebrowText = "PRIVACY & LOCAL DATA";
    [ObservableProperty] private string _privacyBodyText = "TimeFence runs 100% locally on your PC. Zero telemetry, zero analytics tracking, and no cloud uploads—your limits, schedules, and history stay in your local AppData folder and survive app updates.";
    [ObservableProperty] private string _legalEyebrowText = "COPYRIGHT & OPEN-SOURCE NOTICES";
    [ObservableProperty] private string _copyrightNoticeText = "© 2026 TimeFence · Created by kuronekozero. Original software and assets belong to the author.";
    [ObservableProperty] private string _openSourceNoticesText = "Built with open-source components: .NET 8, Windows App SDK / WinUI 3, CommunityToolkit.Mvvm, CommunityToolkit.WinUI, Microsoft.Extensions.DependencyInjection, H.NotifyIcon.WinUI, and System.Drawing.Common (MIT License). Steamworks integration activates only when launched via Steam.";

    public string VersionText { get; }
    public string ContactEmail => "prometheus.tim123@gmail.com";

    public ObservableCollection<string> Features { get; } = new();

    public AboutViewModel(LocalizationService localization, SteamworksService steamworks)
    {
        _localization = localization;
        _steamworks = steamworks;
        VersionText = ResolveAppVersion();
        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();
        RefreshLocalizedLabels();
    }

    private static string ResolveAppVersion()
    {
        var asm = Assembly.GetExecutingAssembly();
        var infoVer = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(infoVer))
        {
            var plusIdx = infoVer.IndexOf('+');
            return plusIdx > 0 ? infoVer[..plusIdx] : infoVer;
        }

        var v = asm.GetName().Version;
        return v is not null ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" : "1.0.0";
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
        EditionValueText = _steamworks.IsSteamEnvironmentDetected
            ? _localization.GetClean("about_edition_steam", "Steam Software Edition")
            : _localization.GetClean("about_edition_standalone", "Windows Standalone Edition");
        FeaturesHeadingText = _localization.GetClean("about_features_heading", "FEATURES");
        DevHeadingText = _localization.GetClean("about_dev_heading", "DEVELOPER & SUPPORT");
        DevSublabelText = _localization.GetClean("about_dev_sublabel", "Application details");
        DevBodyText = _localization.GetClean("about_dev_body", "TimeFence is privately developed and maintained as a dedicated Windows productivity utility.");
        DistributionLabelText = _localization.GetClean("about_license_label", "Distribution");
        DistributionValueText = _localization.GetClean("about_license_value", "Windows Desktop Software (Steam & Standalone)");
        ContactLabelText = _localization.GetClean("about_contact_label", "Contact & feedback");
        CopyEmailButtonText = _localization.GetClean("about_copy_email_btn", "Copy email");
        CopiedEmailButtonText = _localization.GetClean("about_copied_email_btn", "Copied!");
        OpenLogsButtonText = _localization.GetClean("about_open_logs_btn", "Open logs folder");
        FooterNoteText = _localization.GetClean("about_footer_note", "All monitoring data stays locally on your device.");
        PrivacyEyebrowText = _localization.GetClean("about_privacy_title", "PRIVACY & LOCAL DATA");
        PrivacyBodyText = _localization.GetClean("about_privacy_body", "TimeFence runs 100% locally on your PC. Zero telemetry, zero analytics tracking, and no cloud uploads—your limits, schedules, and history stay in your local AppData folder and survive app updates.");
        LegalEyebrowText = _localization.GetClean("about_legal_heading", "COPYRIGHT & OPEN-SOURCE NOTICES");
        CopyrightNoticeText = _localization.GetClean("about_copyright_notice", "© 2026 TimeFence · Created by kuronekozero. Original software and assets belong to the author.");
        OpenSourceNoticesText = _localization.GetClean("about_oss_notices", "Built with open-source components: .NET 8, Windows App SDK / WinUI 3, CommunityToolkit.Mvvm, CommunityToolkit.WinUI, Microsoft.Extensions.DependencyInjection, H.NotifyIcon.WinUI, and System.Drawing.Common (MIT License). Steamworks integration activates only when launched via Steam.");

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
