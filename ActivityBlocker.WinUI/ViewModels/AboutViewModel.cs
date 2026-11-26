using System.Collections.ObjectModel;
using ActivityBlocker.Core.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityBlocker.WinUI.ViewModels;

public sealed partial class AboutViewModel : ObservableObject
{
    private readonly LocalizationService _localization;

    [ObservableProperty] private string _pageTitleText = "About ActivityBlocker";
    [ObservableProperty] private string _pageSubtitleText = "Application information, capabilities and technical details.";
    [ObservableProperty] private string _aboutAppEyebrowText = "ABOUT THE APP";
    [ObservableProperty] private string _headlineText = "Stay in control of your screen time.";
    [ObservableProperty] private string _appDescriptionText = "ActivityBlocker helps you set limits for selected Windows applications, plan blocking schedules and reduce distractions with transparent monitoring and configurable protection.";
    [ObservableProperty] private string _technicalEyebrowText = "TECHNICAL INFORMATION";
    [ObservableProperty] private string _versionLabelText = "Version";
    [ObservableProperty] private string _platformLabelText = "Platform";
    [ObservableProperty] private string _platformText = "Windows desktop (.NET 8)";
    [ObservableProperty] private string _frameworkLabelText = "UI framework";
    [ObservableProperty] private string _uiFrameworkText = "WinUI 3 (Windows App SDK)";
    [ObservableProperty] private string _featuresEyebrowText = "FEATURES";
    [ObservableProperty] private string _developerEyebrowText = "DEVELOPER & SUPPORT";
    [ObservableProperty] private string _projectInfoLabelText = "Project information";
    [ObservableProperty] private string _developerDescriptionText = "ActivityBlocker is a private Windows desktop utility designed to help you manage digital habits and stay productive.";
    [ObservableProperty] private string _releaseLabelText = "Release";
    [ObservableProperty] private string _releaseValueText = "Standard Windows desktop edition";
    [ObservableProperty] private string _supportLabelText = "Contact & feedback";

    public string VersionText => "1.0.0";
    public string ContactEmail => "prometheus.tim123@gmail.com";

    public ObservableCollection<string> Features { get; } = new();

    public AboutViewModel(LocalizationService localization)
    {
        _localization = localization;
        _localization.LanguageChanged += (_, _) => RefreshLocalizedLabels();
        RefreshLocalizedLabels();
    }

    private void RefreshLocalizedLabels()
    {
        PageTitleText = _localization.GetClean("about_title", "About ActivityBlocker");
        PageSubtitleText = _localization.GetClean("about_subtitle_short", "Application information, capabilities and technical details.");
        AboutAppEyebrowText = _localization.GetClean("about_app_eyebrow", "ABOUT THE APP");
        HeadlineText = _localization.GetClean("about_headline", "Stay in control of your screen time.");
        AppDescriptionText = _localization.GetClean(
            "about_app_description",
            "ActivityBlocker helps you set limits for selected Windows applications, plan blocking schedules and reduce distractions with transparent monitoring and configurable protection.");
        TechnicalEyebrowText = _localization.GetClean("about_technical_eyebrow", "TECHNICAL INFORMATION");
        VersionLabelText = _localization.GetClean("about_version_label", "Version");
        PlatformLabelText = _localization.GetClean("about_platform_label", "Platform");
        PlatformText = _localization.GetClean("about_platform_value", "Windows desktop (.NET 8)");
        FrameworkLabelText = _localization.GetClean("about_framework_label", "UI framework");
        UiFrameworkText = _localization.GetClean("about_framework_value", "WinUI 3 (Windows App SDK)");
        FeaturesEyebrowText = _localization.GetClean("about_features_eyebrow", "FEATURES");
        DeveloperEyebrowText = _localization.GetClean("about_developer_header", "DEVELOPER & SUPPORT");
        ProjectInfoLabelText = _localization.GetClean("about_project_info_label", "Project information");
        DeveloperDescriptionText = _localization.GetClean(
            "about_developer_description",
            "ActivityBlocker is a private Windows desktop utility designed to help you manage digital habits and stay productive.");
        ReleaseLabelText = _localization.GetClean("about_license_label", "Release");
        ReleaseValueText = _localization.GetClean("about_license_value", "Standard Windows desktop edition");
        SupportLabelText = _localization.GetClean("about_support_label", "Contact & feedback");

        Features.Clear();
        Features.Add(_localization.GetClean("about_feature_1", "Per-application daily time limits"));
        Features.Add(_localization.GetClean("about_feature_2", "Weekly schedules with recurring days"));
        Features.Add(_localization.GetClean("about_feature_3", "Keyword-aware blocking rules"));
        Features.Add(_localization.GetClean("about_feature_4", "Background activity monitoring"));
        Features.Add(_localization.GetClean("about_feature_5", "Time-limit warning notifications"));
        Features.Add(_localization.GetClean("about_feature_6", "Idle-time detection and daily reset"));
        Features.Add(_localization.GetClean("about_feature_7", "Optional password and watchdog protection"));
    }
}
