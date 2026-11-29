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

    public static readonly DependencyProperty HoursLabelProperty = DependencyProperty.Register(
        nameof(HoursLabel),
        typeof(string),
        typeof(TimeBudgetInput),
        new PropertyMetadata("HOURS"));

    public static readonly DependencyProperty MinutesLabelProperty = DependencyProperty.Register(
        nameof(MinutesLabel),
        typeof(string),
        typeof(TimeBudgetInput),
        new PropertyMetadata("MINUTES"));

    public static readonly DependencyProperty SecondsLabelProperty = DependencyProperty.Register(
        nameof(SecondsLabel),
        typeof(string),
        typeof(TimeBudgetInput),
        new PropertyMetadata("SECONDS"));

    private bool _updatingInternal;

    public string HoursLabel
    {
        get => (string)GetValue(HoursLabelProperty);
        set => SetValue(HoursLabelProperty, value);
    }

    public string MinutesLabel
    {
        get => (string)GetValue(MinutesLabelProperty);
        set => SetValue(MinutesLabelProperty, value);
    }

    public string SecondsLabel
    {
        get => (string)GetValue(SecondsLabelProperty);
        set => SetValue(SecondsLabelProperty, value);
    }

    public TimeBudgetInput()
    {
        InitializeComponent();
        SyncTextFromProperties();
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

    private void NumericBox_LostFocus(object sender, RoutedEventArgs e)
    {
        SyncTextFromProperties();
    }
}
