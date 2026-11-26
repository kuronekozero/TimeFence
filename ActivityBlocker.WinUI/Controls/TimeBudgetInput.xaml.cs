using ActivityBlocker.Core.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ActivityBlocker.WinUI.Controls;

public sealed partial class TimeBudgetInput : UserControl
{
    public static readonly DependencyProperty HoursProperty = DependencyProperty.Register(
        nameof(Hours),
        typeof(int),
        typeof(TimeBudgetInput),
        new PropertyMetadata(2, OnNumericDependencyChanged));

    public static readonly DependencyProperty MinutesProperty = DependencyProperty.Register(
        nameof(Minutes),
        typeof(int),
        typeof(TimeBudgetInput),
        new PropertyMetadata(0, OnNumericDependencyChanged));

    public static readonly DependencyProperty SecondsProperty = DependencyProperty.Register(
        nameof(Seconds),
        typeof(int),
        typeof(TimeBudgetInput),
        new PropertyMetadata(0, OnNumericDependencyChanged));

    private bool _updatingInternal;
    private LocalizationService? _localization;

    public TimeBudgetInput()
    {
        InitializeComponent();
        SyncTextFromProperties();
        Unloaded += (_, _) =>
        {
            if (_localization is not null)
            {
                _localization.LanguageChanged -= OnLanguageChanged;
            }
        };
    }

    public void ConfigureLocalization(LocalizationService localization)
    {
        if (_localization is not null)
        {
            _localization.LanguageChanged -= OnLanguageChanged;
        }
        _localization = localization;
        _localization.LanguageChanged += OnLanguageChanged;
        ApplyLocalizedLabels();
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => ApplyLocalizedLabels();

    private void ApplyLocalizedLabels()
    {
        if (_localization is null) return;
        HoursUnitLabel.Text = _localization.GetClean("time_hours_upper", "HOURS");
        MinutesUnitLabel.Text = _localization.GetClean("time_minutes_upper", "MINUTES");
        SecondsUnitLabel.Text = _localization.GetClean("time_seconds_upper", "SECONDS");
    }

    public int Hours
    {
        get => (int)GetValue(HoursProperty);
        set => SetValue(HoursProperty, Math.Clamp(value, 0, 99));
    }

    public int Minutes
    {
        get => (int)GetValue(MinutesProperty);
        set => SetValue(MinutesProperty, Math.Clamp(value, 0, 59));
    }

    public int Seconds
    {
        get => (int)GetValue(SecondsProperty);
        set => SetValue(SecondsProperty, Math.Clamp(value, 0, 59));
    }

    private string _hoursText = "02";
    public string HoursText
    {
        get => _hoursText;
        set
        {
            _hoursText = value;
            if (!_updatingInternal && int.TryParse(value, out var parsed))
            {
                Hours = Math.Clamp(parsed, 0, 99);
            }
            else if (!_updatingInternal && string.IsNullOrEmpty(value))
            {
                Hours = 0;
            }
        }
    }

    private string _minutesText = "00";
    public string MinutesText
    {
        get => _minutesText;
        set
        {
            _minutesText = value;
            if (!_updatingInternal && int.TryParse(value, out var parsed))
            {
                Minutes = Math.Clamp(parsed, 0, 59);
            }
            else if (!_updatingInternal && string.IsNullOrEmpty(value))
            {
                Minutes = 0;
            }
        }
    }

    private string _secondsText = "00";
    public string SecondsText
    {
        get => _secondsText;
        set
        {
            _secondsText = value;
            if (!_updatingInternal && int.TryParse(value, out var parsed))
            {
                Seconds = Math.Clamp(parsed, 0, 59);
            }
            else if (!_updatingInternal && string.IsNullOrEmpty(value))
            {
                Seconds = 0;
            }
        }
    }

    private static void OnNumericDependencyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TimeBudgetInput control)
        {
            control.SyncTextFromProperties();
        }
    }

    private void SyncTextFromProperties()
    {
        _updatingInternal = true;
        _hoursText = Hours.ToString("D2");
        _minutesText = Minutes.ToString("D2");
        _secondsText = Seconds.ToString("D2");
        if (HoursBox is not null && HoursBox.FocusState == FocusState.Unfocused) HoursBox.Text = _hoursText;
        if (MinutesBox is not null && MinutesBox.FocusState == FocusState.Unfocused) MinutesBox.Text = _minutesText;
        if (SecondsBox is not null && SecondsBox.FocusState == FocusState.Unfocused) SecondsBox.Text = _secondsText;
        _updatingInternal = false;
    }

    private void NumericBox_BeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
    {
        args.Cancel = args.NewText.Any(c => !char.IsDigit(c));
    }
}
