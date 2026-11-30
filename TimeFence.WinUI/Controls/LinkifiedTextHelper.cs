using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace TimeFence.WinUI.Controls;

public static class LinkifiedTextHelper
{
    private static readonly Regex UrlRegex = new(@"https?://[^\s<>\""')]+", RegexOptions.Compiled);

    public static readonly DependencyProperty FormattedTextProperty =
        DependencyProperty.RegisterAttached(
            "FormattedText",
            typeof(string),
            typeof(LinkifiedTextHelper),
            new PropertyMetadata(string.Empty, OnFormattedTextChanged));

    public static string GetFormattedText(DependencyObject obj) => (string)obj.GetValue(FormattedTextProperty);

    public static void SetFormattedText(DependencyObject obj, string value) => obj.SetValue(FormattedTextProperty, value);

    private static void OnFormattedTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not RichTextBlock rtb)
        {
            return;
        }

        rtb.Blocks.Clear();
        var raw = e.NewValue as string ?? string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        var paragraphs = raw.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < paragraphs.Length; i++)
        {
            var lines = paragraphs[i].Split('\n');
            var paragraph = new Paragraph
            {
                Margin = i < paragraphs.Length - 1 ? new Thickness(0, 0, 0, 10) : new Thickness(0)
            };

            for (var lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                if (lineIdx > 0)
                {
                    paragraph.Inlines.Add(new LineBreak());
                }

                AppendLineWithLinks(paragraph, lines[lineIdx]);
            }

            rtb.Blocks.Add(paragraph);
        }
    }

    private static void AppendLineWithLinks(Paragraph paragraph, string line)
    {
        var lastIdx = 0;
        foreach (Match match in UrlRegex.Matches(line))
        {
            var url = match.Value;
            while (url.Length > 0 && url[^1] is '.' or ',' or ';' or ':' or '!' or '?')
            {
                url = url[..^1];
            }

            if (match.Index > lastIdx)
            {
                paragraph.Inlines.Add(new Run { Text = line[lastIdx..match.Index] });
            }

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                var hyperlink = new Hyperlink { NavigateUri = uri };
                hyperlink.Inlines.Add(new Run { Text = url });
                paragraph.Inlines.Add(hyperlink);
            }
            else
            {
                paragraph.Inlines.Add(new Run { Text = url });
            }

            lastIdx = match.Index + url.Length;
        }

        if (lastIdx < line.Length)
        {
            paragraph.Inlines.Add(new Run { Text = line[lastIdx..] });
        }
    }
}
