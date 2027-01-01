using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using PackItPro.Services;
using PackItPro.Views;
using static PackItPro.Services.Markdown;

namespace PackItPro.Tests;

public class MarkdownTests
{
    [Fact]
    public void Splits_the_text_into_blocks()
    {
        var blocks = Parse("# Top\nOne\ntwo\n\n- a\n  goes on\n  - b\n2. c\n---\n> said\n> more\n```bat\nx  *y*\n```\n<!-- gone -->\n| A | B |\n| --- | :-: |\n| `1` | x \\| y |\n");
        Assert.Equal(["Heading:Top", "Paragraph:One two", "Item:a goes on", "Item:b", "Item:c", "Rule:", "Quote:said more", "Code:x  *y*", "Table:"],
            blocks.Select(b => $"{b.Kind}:{b.Text}"));
        Assert.Equal([(0, "•"), (1, "•"), (0, "2.")], blocks.Where(b => b.Kind == Kind.Item).Select(b => (b.Level, b.Marker)));
        Assert.Equal([["A", "B"], ["`1`", "x | y"]], blocks[^1].Rows!);
    }

    [Fact]
    public void Splits_a_line_into_spans()
    {
        Assert.Equal([new("a "), new("b", Bold: true), new(" "), new("c", Code: true), new(" "), new("d", Link: "e.md"), new(" 2 * 3 * 4")],
            Inline("a **b** `c` [d](e.md) 2 * 3 * 4"));
        Assert.Equal([new("x.exe", Bold: true, Code: true), new(": see "), new("https://a.b/c", Link: "https://a.b/c"), new(".")], Inline("**`x.exe`**: see https://a.b/c."));
        Assert.Equal([new("(Click ", Italic: true), new("Run", Bold: true, Italic: true), new(")", Italic: true)], Inline("*(Click **Run**)*"));
        Assert.Equal([new("**not closed `either")], Inline("**not closed `either"));
    }

    [Fact]
    public void Odd_text_from_the_network_ends_quickly()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var part in new[] { "**", "*a", "[", "`", "|", "[a](", "> ", "- " }) foreach (var b in Parse(string.Concat(Enumerable.Repeat(part, 20_000)))) Inline(b.Text);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), clock.Elapsed.ToString());
    }

    [Fact]
    public void The_update_window_leaves_out_the_name_and_the_choice_of_a_file()
    {
        var blocks = ForUpdate(RepoFiles.Read("docs/RELEASE-NOTES-0.9.0.md"));
        Assert.StartsWith("A big rebuild", blocks[0].Text);
        Assert.Equal("Highlights", blocks[1].Text);
        Assert.DoesNotContain(blocks, b => b.Text.Contains("SmartScreen"));
        Assert.Contains(blocks, b => b.Text.StartsWith("**Full changelog**"));
        Assert.Empty(ForUpdate(null));
    }

    [Fact]
    public async Task Every_document_opens_without_marks_on_the_screen()
    {
        List<string> marks = [];
        var problems = await Ui.Run(Ui.App, () =>
        {
            foreach (var document in DocumentsWindow.All())
            {
                var window = new DocumentsWindow(document.File);
                window.Show();
                window.UpdateLayout();
                var texts = window.GetVisualDescendants().OfType<MarkdownView>().Single().GetVisualDescendants().OfType<TextBlock>()
                    .Select(t => t.Inlines?.Text ?? t.Text ?? "").ToList();
                Assert.True(texts.Count > 3, document.File);
                marks.AddRange(texts.Where(t => t.Contains("**") || t.Contains("](") || t.StartsWith('#') || t.StartsWith('|')).Select(t => $"{document.File}: {t}"));
                window.Close();
            }
            return Task.CompletedTask;
        });
        Assert.Empty(problems);
        Assert.Empty(marks);
    }

    [Fact]
    public Task A_link_in_the_contents_puts_its_heading_on_top() => Ui.Run(Ui.App, () =>
    {
        var window = new DocumentsWindow("GUIDE.md");
        window.Show();
        window.UpdateLayout();
        var texts = window.GetVisualDescendants().OfType<TextBlock>().ToList();
        var button = texts.First(t => t.Text == "VirusTotal").FindAncestorOfType<Button>()!;
        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        window.UpdateLayout();
        var heading = texts.First(t => t.Inlines?.Text == "VirusTotal");
        Assert.InRange(heading.TranslatePoint(default, window.FindControl<ScrollViewer>("Scroll")!)!.Value.Y, 0, 40);
        window.Close();
        return Task.CompletedTask;
    });

    /// <summary>A link to a part of the same document needs a heading of that name.</summary>
    [Fact]
    public void The_contents_of_the_guide_lead_to_headings()
    {
        var blocks = Parse(DocumentsWindow.All().Single(d => d.File == "GUIDE.md").Read());
        var headings = blocks.Where(b => b.Kind == Kind.Heading).Select(b => Anchor(b.Text)).ToHashSet();
        var links = blocks.SelectMany(b => Inline(b.Text)).Select(s => s.Link).OfType<string>().Where(l => l.StartsWith('#')).ToList();
        Assert.True(links.Count > 5);
        Assert.All(links, l => Assert.Contains(l[1..], headings));
    }
}
