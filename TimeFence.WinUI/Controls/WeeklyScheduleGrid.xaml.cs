using TimeFence.Core.Models;
using TimeFence.Core.Services;
using TimeFence.WinUI.Converters;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace TimeFence.WinUI.Controls;

public sealed record TimeSlotClickedArgs(DateOnly Date, TimeOnly StartTime);

public sealed partial class WeeklyScheduleGrid : UserControl
{
    private const double HourRowHeight = 40.0;
    private static readonly string[] DefaultDayCodes = { "MON", "TUE", "WED", "THU", "FRI", "SAT", "SUN" };

    private DateOnly _weekStartMonday;
    private IReadOnlyList<ScheduleBlock> _blocks = Array.Empty<ScheduleBlock>();
    private IReadOnlyDictionary<string, AppGroup>? _groups;
    private IReadOnlyList<string> _dayCodes = DefaultDayCodes;
    private string _limitBadgeLabel = "Limit";
    private bool _isDarkMode;
    private DispatcherTimer? _nowLineTimer;
    private bool _initialScrollApplied;
    private string? _lastRenderSignature;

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

            StartNowLineTimer();
            UpdateCurrentTimeIndicator();
        };

        Unloaded += (_, _) => _nowLineTimer?.Stop();
    }

    public void RenderWeek(
        DateOnly weekStartMonday,
        IReadOnlyList<ScheduleBlock> blocks,
        IReadOnlyList<string>? dayCodes = null,
        bool isDarkMode = false,
        string? limitBadgeLabel = null,
        IReadOnlyDictionary<string, AppGroup>? groups = null)
    {
        var resolvedDayCodes = dayCodes is { Count: 7 } ? dayCodes : DefaultDayCodes;
        var resolvedBadge = string.IsNullOrWhiteSpace(limitBadgeLabel) ? "Limit" : limitBadgeLabel;
        var signature = BuildRenderSignature(weekStartMonday, blocks, resolvedDayCodes, isDarkMode, resolvedBadge, groups);
        if (string.Equals(signature, _lastRenderSignature, StringComparison.Ordinal))
        {
            UpdateCurrentTimeIndicator();
            return;
        }

        _lastRenderSignature = signature;
        _weekStartMonday = weekStartMonday;
        _blocks = blocks;
        _groups = groups;
        _dayCodes = resolvedDayCodes;
        _isDarkMode = isDarkMode;
        _limitBadgeLabel = resolvedBadge;

        BuildHeader();
        BuildHourLabels();
        BuildColumnsAndBlocks();
        UpdateCurrentTimeIndicator();
    }

    private static string BuildRenderSignature(
        DateOnly weekStartMonday,
        IReadOnlyList<ScheduleBlock> blocks,
        IReadOnlyList<string> dayCodes,
        bool isDarkMode,
        string limitBadgeLabel,
        IReadOnlyDictionary<string, AppGroup>? groups)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var groupNames = groups is null
            ? string.Empty
            : string.Join(";", groups.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key}={k.Value.Name}:{k.Value.MemberKeywordRules.Count(r => ScheduleEvaluatorService.HasActiveKeywords(r.Value))}"));
        var blockSig = string.Join(";", blocks.Select(b =>
            $"{b.Id}|{b.Date:yyyy-MM-dd}|{b.StartTime:HH:mm}|{b.EndTime:HH:mm}|{b.ColorHex}|{(int)b.RuleMode}|{b.TimeLimitSeconds}|{string.Join(",", b.GroupIds)}|{string.Join(",", b.AppNames)}|{string.Join(",", (b.AppKeywordRules ?? new()).OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).Select(kv => $"{kv.Key}:{kv.Value.Enabled}:{kv.Value.ReverseMatching}:{kv.Value.Keywords.Count}:{kv.Value.ExcludeKeywords.Count}"))}"));
        return $"{weekStartMonday:yyyy-MM-dd}|{today:yyyy-MM-dd}|{isDarkMode}|{limitBadgeLabel}|{string.Join(",", dayCodes)}|{groupNames}|{blockSig}";
    }

    private void BuildHeader()
    {
        HeaderGrid.Children.Clear();
        var today = DateOnly.FromDateTime(DateTime.Now);
        var borderBrush = new SolidColorBrush(_isDarkMode ? Color.FromArgb(255, 40, 53, 72) : Color.FromArgb(255, 228, 231, 236));
        var mutedBrush = new SolidColorBrush(_isDarkMode ? Color.FromArgb(255, 148, 163, 184) : Color.FromArgb(255, 102, 112, 133));
        var primaryTextBrush = new SolidColorBrush(_isDarkMode ? Color.FromArgb(255, 248, 250, 252) : Color.FromArgb(255, 24, 34, 48));
        var brandBlueBrush = new SolidColorBrush(_isDarkMode ? Color.FromArgb(255, 59, 130, 246) : Color.FromArgb(255, 37, 99, 235));

        for (var i = 0; i < 7; i++)
        {
            var date = _weekStartMonday.AddDays(i);
            var isToday = date == today;

            var cellBorder = new Border
            {
                BorderBrush = borderBrush,
                BorderThickness = i == 0 ? new Thickness(0) : new Thickness(1, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Stretch
            };

            var stack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 1
            };

            stack.Children.Add(new TextBlock
            {
                Text = _dayCodes[i],
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                CharacterSpacing = 70,
                Foreground = mutedBrush,
                HorizontalAlignment = HorizontalAlignment.Center
            });

            stack.Children.Add(new TextBlock
            {
                Text = date.Day.ToString(),
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = isToday ? brandBlueBrush : primaryTextBrush,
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
        var mutedBrush = new SolidColorBrush(_isDarkMode ? Color.FromArgb(255, 148, 163, 184) : Color.FromArgb(255, 102, 112, 133));

        for (var hour = 0; hour < 24; hour++)
        {
            var label = new TextBlock
            {
                Text = $"{hour:D2}:00",
                FontSize = 10,
                FontWeight = FontWeights.Medium,
                Foreground = mutedBrush,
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
        var gridLineBrush = new SolidColorBrush(_isDarkMode ? Color.FromArgb(255, 30, 41, 59) : Color.FromArgb(255, 238, 241, 245));
        var verticalBorderBrush = new SolidColorBrush(_isDarkMode ? Color.FromArgb(255, 40, 53, 72) : Color.FromArgb(255, 228, 231, 236));
        var blockStyle = (Style)Resources["ScheduleBlockButtonStyle"];
        var slotStyle = (Style)Resources["SchedulerSlotButtonStyle"];

        for (var dayIdx = 0; dayIdx < 7; dayIdx++)
        {
            var dayDate = _weekStartMonday.AddDays(dayIdx);
            var dayContainer = new Grid
            {
                BorderBrush = verticalBorderBrush,
                BorderThickness = dayIdx == 0 ? new Thickness(0) : new Thickness(1, 0, 0, 0)
            };

            var slotsStack = new StackPanel();
            for (var hour = 0; hour < 24; hour++)
            {
                var capturedDate = dayDate;
                var capturedHour = hour;
                var slotButton = new Button
                {
                    Style = slotStyle,
                    Height = HourRowHeight,
                    BorderBrush = gridLineBrush,
                    BorderThickness = new Thickness(0, 1, 0, 0)
                };

                slotButton.Click += (_, _) =>
                    SlotClicked?.Invoke(this, new TimeSlotClickedArgs(capturedDate, new TimeOnly(capturedHour, 0)));

                slotsStack.Children.Add(slotButton);
            }

            dayContainer.Children.Add(slotsStack);

            var dayBlocks = _blocks.Where(b => b.Date == dayDate).ToList();
            if (dayBlocks.Count > 0)
            {
                var blocksOverlay = new Canvas();
                foreach (var block in dayBlocks)
                {
                    var startHours = block.StartTime.Hour + (block.StartTime.Minute / 60.0);
                    var endHours = block.EndTime.Hour + (block.EndTime.Minute / 60.0);
                    var top = startHours * HourRowHeight;
                    var height = Math.Max(24.0, (endHours - startHours) * HourRowHeight - 3);

                    var bgColor = HexStringToBrushConverter.TryParseHex(block.ColorHex, out var c)
                        ? c
                        : Color.FromArgb(255, 53, 111, 227);

                    var labelParts = new List<string>();
                    foreach (var gid in block.GroupIds)
                    {
                        if (_groups is not null && _groups.TryGetValue(gid, out var g))
                        {
                            labelParts.Add($"[{g.Name}]");
                        }
                    }
                    foreach (var app in block.AppNames)
                    {
                        labelParts.Add(TrimExe(app));
                    }

                    var hasKeywordRules = (block.AppKeywordRules?.Values.Any(ScheduleEvaluatorService.HasActiveKeywords) ?? false) ||
                        (block.GroupIds.Any(gid => _groups is not null && _groups.TryGetValue(gid, out var grp) && grp.MemberKeywordRules.Values.Any(ScheduleEvaluatorService.HasActiveKeywords)));

                    var appSummary = labelParts.Count switch
                    {
                        0 => "Blocked",
                        1 => labelParts[0],
                        _ => $"{labelParts[0]} +{labelParts.Count - 1}"
                    };
                    if (hasKeywordRules)
                    {
                        appSummary = $"{appSummary} · kw";
                    }

                    var blockBtn = new Button
                    {
                        Style = blockStyle,
                        Height = height,
                        Width = 136,
                        Background = new SolidColorBrush(bgColor),
                        BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
                        BorderThickness = new Thickness(1)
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
                        var detailText = block.RuleMode == ScheduleRuleMode.TimeLimit && block.TimeLimitSeconds > 0
                            ? $"{block.StartTime:HH:mm} – {block.EndTime:HH:mm}  ·  {_limitBadgeLabel}: {KeywordMatcherService.FormatBudgetDuration(block.TimeLimitSeconds)}"
                            : $"{block.StartTime:HH:mm} – {block.EndTime:HH:mm}";
                        textStack.Children.Add(new TextBlock
                        {
                            Text = detailText,
                            FontSize = 9.5,
                            FontWeight = FontWeights.Medium,
                            Foreground = new SolidColorBrush(Color.FromArgb(235, 255, 255, 255)),
                            TextTrimming = TextTrimming.CharacterEllipsis
                        });
                    }

                    blockBtn.Content = textStack;
                    var capturedBlock = block;
                    blockBtn.Click += (_, _) => BlockClicked?.Invoke(this, capturedBlock);

                    Canvas.SetTop(blockBtn, top + 1.5);
                    Canvas.SetLeft(blockBtn, 5);
                    blocksOverlay.Children.Add(blockBtn);
                }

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
        if (_nowLineTimer is not null)
        {
            if (!_nowLineTimer.IsEnabled)
            {
                _nowLineTimer.Start();
            }
            return;
        }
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
