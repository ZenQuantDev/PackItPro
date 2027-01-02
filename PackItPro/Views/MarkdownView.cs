// PackItPro/Views/MarkdownView.cs
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.VisualTree;
using PackItPro.Services;
using PackItPro.Shared;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace PackItPro.Views
{
    /// <summary>Shows Markdown: headings, lists, tables, code, bold, italic and links. Colors follow the theme.</summary>
    public class MarkdownView : UserControl
    {
        private readonly StackPanel _panel = new() { Spacing = 12 };
        private readonly Dictionary<string, Control> _anchors = [];
        private Uri? _base;

        public MarkdownView() => Content = _panel;

        /// <param name="baseUrl">Links like GUIDE.md start here; null leaves them as plain text.</param>
        internal void Show(IEnumerable<Markdown.Block> blocks, string? baseUrl = null)
        {
            _base = baseUrl == null ? null : new Uri(baseUrl);
            _panel.Children.Clear();
            _anchors.Clear();
            foreach (var block in blocks)
            {
                var control = Render(block);
                if (block.Kind == Markdown.Kind.Heading) _anchors.TryAdd(Markdown.Anchor(block.Text), control);
                _panel.Children.Add(control);
            }
        }

        private Control Render(Markdown.Block block)
        {
            switch (block.Kind)
            {
                case Markdown.Kind.Heading:
                    var heading = Line(block.Text, block.Level switch { 1 => 22, 2 => 17, _ => 14 }, "AppTextColor");
                    heading.FontWeight = FontWeight.SemiBold;
                    heading.Margin = new Thickness(0, _panel.Children.Count == 0 ? 0 : 8, 0, 0);
                    AutomationProperties.SetHeadingLevel(heading, block.Level);
                    return heading;
                case Markdown.Kind.Item:
                    var marker = Line(block.Marker, 14, "AppTextTertiaryColor");
                    marker.Margin = new Thickness(0, 0, 8, 0);
                    marker.MinWidth = 12;
                    var text = Line(block.Text, 14);
                    Grid.SetColumn(text, 1);
                    // A list is one thing, so its lines stand closer together than paragraphs.
                    return new Grid { ColumnDefinitions = new("Auto,*"), Margin = new Thickness(4 + block.Level * 18, -4, 0, 0), Children = { marker, text } };
                case Markdown.Kind.Code:
                    double scale = SystemLook.TextScale;
                    var code = new SelectableTextBlock { Text = block.Text, FontSize = 12 * scale, LineHeight = 19 * scale, TextWrapping = TextWrapping.Wrap, Classes = { "mono" } };
                    return new Border { Classes = { "card" }, Child = code };
                case Markdown.Kind.Quote:
                    return new Border { Classes = { "card" }, Child = Line(block.Text, 13) };
                case Markdown.Kind.Rule:
                    return new Border { Classes = { "divider" }, Margin = new Thickness(0, 4) };
                case Markdown.Kind.Table:
                    return Table(block.Rows!);
                default:
                    return Line(block.Text, 14);
            }
        }

        private Control Table(IReadOnlyList<string[]> rows)
        {
            int columns = rows.Max(r => r.Length);
            // Wide tables scroll sideways; the last column of a small one takes the rest of the width.
            bool wide = columns > 4;
            var grid = new Grid
            {
                ColumnDefinitions = new(string.Join(",", Enumerable.Repeat("Auto", columns - 1).Append(wide ? "Auto" : "*"))),
                RowDefinitions = new(string.Join(",", rows.Select(_ => "Auto"))),
            };
            for (int r = 0; r < rows.Count; r++)
                for (int c = 0; c < columns; c++)
                {
                    var text = Line(c < rows[r].Length ? rows[r][c] : "", 13, r == 0 ? "AppTextColor" : "AppTextSecondaryColor");
                    if (r == 0) text.FontWeight = FontWeight.SemiBold;
                    if (wide || c < columns - 1) text.MaxWidth = 220 * SystemLook.TextScale;
                    text.HorizontalAlignment = HorizontalAlignment.Left;
                    var cell = new Border { Child = text, Padding = new Thickness(12, 7), BorderThickness = new Thickness(0, 0, 0, 1) };
                    cell[!Border.BorderBrushProperty] = new DynamicResourceExtension("AppDividerColor");
                    if (r == 0) cell[!Border.BackgroundProperty] = new DynamicResourceExtension("AppCardColor");
                    Grid.SetRow(cell, r);
                    Grid.SetColumn(cell, c);
                    grid.Children.Add(cell);
                }
            return wide ? new ScrollViewer { Content = grid, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled } : grid;
        }

        private TextBlock Line(string text, double size, string color = "AppTextSecondaryColor")
        {
            size *= SystemLook.TextScale;
            var line = new TextBlock { FontSize = size, LineHeight = Math.Round(size * 1.5), TextWrapping = TextWrapping.Wrap };
            line[!TextBlock.ForegroundProperty] = new DynamicResourceExtension(color);
            foreach (var span in Markdown.Inline(text))
            {
                if (span.Link != null && Target(span.Link) is { } open) { line.Inlines!.Add(Link(span, size, open)); continue; }
                var run = new Run(span.Text);
                if (span.Bold)
                {
                    run.FontWeight = FontWeight.SemiBold;
                    run[!TextElement.ForegroundProperty] = new DynamicResourceExtension("AppTextColor");
                }
                if (span.Italic) run.FontStyle = FontStyle.Italic;
                if (span.Code)
                {
                    run.FontSize = size - 1;
                    run[!TextElement.FontFamilyProperty] = new DynamicResourceExtension("FontFamilyMono");
                    run[!TextElement.ForegroundProperty] = new DynamicResourceExtension("AppPrimaryTextColor");
                }
                line.Inlines!.Add(run);
            }
            return line;
        }

        // A button inside the text, so that the keyboard and screen readers reach the link.
        private static InlineUIContainer Link(Markdown.Span span, double size, Action open)
        {
            var label = new TextBlock { Text = span.Text, FontSize = size, TextWrapping = TextWrapping.Wrap, TextDecorations = TextDecorations.Underline };
            if (span.Bold) label.FontWeight = FontWeight.SemiBold;
            var button = new Button { Classes = { "link", "inline" }, Padding = default, MinHeight = 0, Content = label };
            if (span.Link!.StartsWith("http")) ToolTip.SetTip(button, span.Link);
            button.Click += (_, _) => open();
            // Stands on the line of the text around it: Inter is 0.97 high above that line and 1.21 in all, centered in the line height.
            TextBlock.SetBaselineOffset(button, size * 0.97 + (Math.Round(size * 1.5) - size * 1.21) / 2);
            return new InlineUIContainer(button) { BaselineAlignment = BaselineAlignment.Baseline };
        }

        /// <summary>What a link does; null when it leads nowhere. Only web addresses are opened: the notes come from the network.</summary>
        private Action? Target(string link)
        {
            if (link.StartsWith('#')) return () =>
            {
                // To the top: BringIntoView stops as soon as the heading shows at the bottom.
                if (_anchors.TryGetValue(link[1..], out var heading) && this.FindAncestorOfType<ScrollViewer>() is { } scroll)
                    scroll.Offset = new Vector(0, heading.TranslatePoint(default, this)?.Y ?? 0);
            };
            bool ok = _base == null ? Uri.TryCreate(link, UriKind.Absolute, out var uri) : Uri.TryCreate(_base, link, out uri);
            if (!ok || uri!.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) return null;
            return () =>
            {
                try { Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true }); }
                catch (Exception ex) { Serilog.Log.Warning(ex, "Could not open the browser"); }
            };
        }
    }
}
