using ActivityBlocker.Core.Models;
using ActivityBlocker.Core.Services;
using ActivityBlocker.WinUI.Converters;
using ActivityBlocker.WinUI.Services;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace ActivityBlocker.WinUI.Controls;

public sealed record TimeSlotClickedArgs(DateOnly Date, TimeOnly StartTime);

public sealed partial class WeeklyScheduleGrid : UserControl
{
    private const double HourRowHeight = 40.0;
    private static readonly (string Key, string Fallback)[] DayHeaderKeys =
    {
        ("day_mon_upper", "MON"),
        ("day_tue_upper", "TUE"),
        ("day_wed_upper", "WED"),
        ("day_thu_upper", "THU"),
        ("day_fri_upper", "FRI"),
        ("day_sat_upper", "SAT"),
        ("day_sun_upper", "SUN")
    };

    private LocalizationService? _localization;
    private ThemeService? _themeService;
    private DateOnly _weekStartMonday;
    private IReadOnlyList<ScheduleBlock> _blocks = Array.Empty<ScheduleBlock>();
    private DispatcherTimer? _nowLineTimer;
    private bool _initialScrollApplied;
    private bool _eventsSubscribed;

    public event EventHandler<TimeSlotClickedArgs>? SlotClicked;
    public event EventHandler<ScheduleBlock>? BlockClicked;

    public WeeklyScheduleGrid()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (!_initialScrollApplied)
            {
                _initialScrollApplied = true;
                GridScrollViewer.ChangeView(null, 8 * HourRowHeight, null, disableAnimation: true);
            }

            SubscribeServices();
            StartNowLineTimer();
            UpdateCurrentTimeIndicator();
        };

        Unloaded += (_, _) =>
        {
            _nowLineTimer?.Stop();
            UnsubscribeServices();
        };
    }

    public void ConfigureServices(LocalizationService localization, ThemeService themeService)
    {
        UnsubscribeServices();
        _localization = localization;
        _themeService = themeService;
        if (IsLoaded)
        {
            SubscribeServices();
        }
    }

    private void SubscribeServices()
    {
        if (_eventsSubscribed) return;
        if (_localization is not null) _localization.LanguageChanged += OnExternalChanged;
        if (_themeService is not null) _themeService.ThemeChanged += OnThemeChanged;
        _eventsSubscribed = true;
    }

    private void UnsubscribeServices()
    {
        if (!_eventsSubscribed) return;
        if (_localization is not null) _localization.LanguageChanged -= OnExternalChanged;
        if (_themeService is not null) _themeService.ThemeChanged -= OnThemeChanged;
        _eventsSubscribed = false;
    }

    private void OnExternalChanged(object? sender, EventArgs e)
    {
        if (_weekStartMonday != default)
        {
            RenderWeek(_weekStartMonday, _blocks);
        }
    }

    private void OnThemeChanged(object? sender, bool isDark)
    {
        if (_weekStartMonday != default)
        {
            RenderWeek(_weekStartMonday, _blocks);
        }
    }

    public void RenderWeek(DateOnly weekStartMonday, IReadOnlyList<ScheduleBlock> blocks)
    {
        _weekStartMonday = weekStartMonday;
        _blocks = blocks;
        BuildHeader();
        BuildHourLabels();
        BuildColumnsAndBlocks();
        UpdateCurrentTimeIndicator();
    }

    private void BuildHeader()
    {
        HeaderGrid.Children.Clear();
        var today = DateOnly.FromDateTime(DateTime.Now);

        for (var i = 0; i < 7; i++)
        {
            var date = _weekStartMonday.AddDays(i);
            var isToday = date == today;

            var cellBorder = new Border
            {
                BorderBrush = (Brush)Application.Current.Resources["BorderHairlineBrush"],
                BorderThickness = i == 0 ? new Thickness(0) : new Thickness(1, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Stretch
            };

            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 1
            };

            var (dayKey, dayFallback) = DayHeaderKeys[i];
            stack.Children.Add(new TextBlock
            {
                Text = _localization?.GetClean(dayKey, dayFallback) ?? dayFallback,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                CharacterSpacing = 70,
                Foreground = (Brush)Application.Current.Resources["TextMutedBrush"],
                HorizontalAlignment = HorizontalAlignment.Center
            });

            stack.Children.Add(new TextBlock
            {
                Text = date.Day.ToString(),
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = isToday
                    ? (Brush)Application.Current.Resources["BrandPrimaryBrush"]
                    : (Brush)Application.Current.Resources["TextPrimaryBrush"],
                HorizontalAlignment = HorizontalAlignment.Center
            });

            cellBorder.Child = stack;
            Grid.SetColumn(cellBorder, i + 1);
            HeaderGrid.Children.Add(cellBorder);
        }
    }

    private void BuildHourLabels()
    {
        HourLabelsCanvas.Children.Clear();

        for (var hour = 0; hour < 24; hour++)
        {
            var label = new TextBlock
            {
                Text = $"{hour:D2}:00",
                FontSize = 10,
                FontWeight = FontWeights.Medium,
                Foreground = (Brush)Application.Current.Resources["TextMutedBrush"],
                Width = 68,
                TextAlignment = TextAlignment.Center
            };

            Canvas.SetTop(label, (hour * HourRowHeight) + 4);
            HourLabelsCanvas.Children.Add(label);
        }
    }

    private void BuildColumnsAndBlocks()
    {
        DayColumnsHost.Children.Clear();
        var gridLineBrush = (Brush)Application.Current.Resources["GridLineSubtleBrush"];
        var verticalBorderBrush = (Brush)Application.Current.Resources["BorderHairlineBrush"];
        var blockStyle = Resources.TryGetValue("ScheduleBlockButtonStyle", out var bs) ? bs as Style : null;
        var slotStyle = Resources.TryGetValue("ScheduleSlotButtonStyle", out var ss) ? ss as Style : null;
        var blockedFallback = _localization?.GetClean("blocked_fallback_label", "Blocked") ?? "Blocked";

        for (var dayIdx = 0; dayIdx < 7; dayIdx++)
        {
            var dayDate = _weekStartMonday.AddDays(dayIdx);
            var dayContainer = new Grid
            {
                BorderBrush = verticalBorderBrush,
                BorderThickness = dayIdx == 0 ? new Thickness(0) : new Thickness(1, 0, 0, 0)
            };

            // 24 clickable hour slots
            var slotsStack = new StackPanel();
            for (var hour = 0; hour < 24; hour++)
            {
                var capturedDate = dayDate;
                var capturedHour = hour;
                var slotButton = new Button
                {
                    Style = slotStyle,
                    Height = HourRowHeight,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderBrush = gridLineBrush,
                    BorderThickness = new Thickness(0, 1, 0, 0),
                    CornerRadius = new CornerRadius(0),
                    Padding = new Thickness(0)
                };

                slotButton.Click += (_, _) =>
                    SlotClicked?.Invoke(this, new TimeSlotClickedArgs(capturedDate, new TimeOnly(capturedHour, 0)));

                slotsStack.Children.Add(slotButton);
            }

            dayContainer.Children.Add(slotsStack);

            // Overlay blocks for this day
            var dayBlocks = _blocks.Where(b => b.Date == dayDate).ToList();
            if (dayBlocks.Count > 0)
            {
                var blocksOverlay = new Canvas();
                foreach (var block in dayBlocks)
                {
                    var startHours = block.StartTime.Hour + (block.StartTime.Minute / 60.0);
                    var endHours = block.EndTime.Hour + (block.EndTime.Minute / 60.0);
                    var top = startHours * HourRowHeight;
                    var height = Math.Max(22.0, (endHours - startHours) * HourRowHeight - 3);

                    var bgColor = HexStringToBrushConverter.TryParseHex(block.ColorHex, out var c)
                        ? c
                        : Color.FromArgb(255, 53, 111, 227);

                    var appSummary = block.AppNames.Count switch
                    {
                        0 => blockedFallback,
                        1 => TrimExe(block.AppNames[0]),
                        _ => $"{TrimExe(block.AppNames[0])} +{block.AppNames.Count - 1}"
                    };

                    var blockBtn = new Button
                    {
                        Style = blockStyle,
                        Height = height,
                        Width = 136,
                        Background = new SolidColorBrush(bgColor),
                        BorderBrush = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(8, 4, 8, 4),
                        HorizontalContentAlignment = HorizontalAlignment.Left,
                        VerticalContentAlignment = VerticalAlignment.Top
                    };

                    var textStack = new StackPanel { Spacing = 1 };
                    textStack.Children.Add(new TextBlock
                    {
                        Text = appSummary,
                        FontSize = 11,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = new SolidColorBrush(Colors.White),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });

                    if (height >= 36)
                    {
                        textStack.Children.Add(new TextBlock
                        {
                            Text = $"{block.StartTime:HH:mm} – {block.EndTime:HH:mm}",
                            FontSize = 9.5,
                            FontWeight = FontWeights.Medium,
                            Foreground = new SolidColorBrush(Color.FromArgb(230, 255, 255, 255))
                        });
                    }

                    blockBtn.Content = textStack;
                    var capturedBlock = block;
                    blockBtn.Click += (_, _) => BlockClicked?.Invoke(this, capturedBlock);

                    Canvas.SetTop(blockBtn, top + 1.5);
                    Canvas.SetLeft(blockBtn, 5);
                    blocksOverlay.Children.Add(blockBtn);
                }

                // Keep block widths responsive to column width
                dayContainer.SizeChanged += (_, args) =>
                {
                    var w = Math.Max(40, args.NewSize.Width - 10);
                    foreach (var child in blocksOverlay.Children)
                    {
                        if (child is FrameworkElement fe)
                        {
                            fe.Width = w;
                        }
                    }
                };

                dayContainer.Children.Add(blocksOverlay);
            }

            Grid.SetColumn(dayContainer, dayIdx);
            DayColumnsHost.Children.Add(dayContainer);
        }
    }

    private void StartNowLineTimer()
    {
        if (_nowLineTimer is not null) return;
        _nowLineTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _nowLineTimer.Tick += (_, _) => UpdateCurrentTimeIndicator();
        _nowLineTimer.Start();
    }

    private void UpdateCurrentTimeIndicator()
    {
        var now = DateTime.Now;
        var hours = now.Hour + (now.Minute / 60.0);
        CurrentTimeLineHost.Margin = new Thickness(0, hours * HourRowHeight, 0, 0);
    }

    private static string TrimExe(string name) =>
        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
}
