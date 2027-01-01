// PackItPro/Services/Markdown.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PackItPro.Services
{
    /// <summary>Splits the Markdown of the release notes and documents into blocks and spans. Views/MarkdownView shows them.</summary>
    internal static partial class Markdown
    {
        public enum Kind { Heading, Paragraph, Item, Code, Quote, Rule, Table }

        /// <param name="Level">Of a heading 1 to 6, of a list item its depth from 0.</param>
        /// <param name="Marker">"•" or the number of a list item.</param>
        /// <param name="Rows">Of a table; the first one is the head.</param>
        public sealed record Block(Kind Kind, string Text = "", int Level = 0, string Marker = "", IReadOnlyList<string[]>? Rows = null);

        public sealed record Span(string Text, bool Bold = false, bool Italic = false, bool Code = false, string? Link = null);

        public static List<Block> Parse(string? markdown)
        {
            var blocks = new List<Block>();
            var lines = Comment().Replace(markdown ?? "", "").TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
            var open = new StringBuilder(); // the text of the last block, which following lines continue
            Block? block = null;

            void Close()
            {
                if (block != null) blocks.Add(block with { Text = open.ToString() });
                block = null;
                open.Clear();
            }
            void Begin(Block b, string text) { Close(); block = b; open.Append(text); }

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd(), text = line.TrimStart();
                Match m;
                if (text.StartsWith("```"))
                {
                    Close();
                    var code = new List<string>();
                    while (++i < lines.Length && !lines[i].TrimStart().StartsWith("```")) code.Add(lines[i].TrimEnd());
                    blocks.Add(new Block(Kind.Code, string.Join("\n", code)));
                }
                else if (text.Length == 0) Close();
                else if ((m = HeadingLine().Match(text)).Success)
                {
                    Close();
                    blocks.Add(new Block(Kind.Heading, m.Groups[2].Value, m.Groups[1].Length));
                }
                else if (RuleLine().IsMatch(text)) { Close(); blocks.Add(new Block(Kind.Rule)); }
                else if (text[0] == '|' && i + 1 < lines.Length && TableLine().IsMatch(lines[i + 1]))
                {
                    Close();
                    var rows = new List<string[]> { Cells(text) };
                    i++;
                    while (i + 1 < lines.Length && lines[i + 1].TrimStart().StartsWith('|')) rows.Add(Cells(lines[++i].Trim()));
                    blocks.Add(new Block(Kind.Table, Rows: rows));
                }
                else if ((m = ItemLine().Match(line)).Success)
                    Begin(new Block(Kind.Item, Level: Math.Min(m.Groups[1].Length / 2, 5), Marker: char.IsDigit(m.Groups[2].Value[0]) ? m.Groups[2].Value : "•"), m.Groups[3].Value);
                else if (text[0] == '>')
                {
                    text = text[1..].TrimStart();
                    if (block?.Kind == Kind.Quote) open.Append(' ').Append(text);
                    else Begin(new Block(Kind.Quote), text);
                }
                else if (block != null) open.Append(' ').Append(text);
                else Begin(new Block(Kind.Paragraph), text);
            }
            Close();
            return blocks;
        }

        /// <summary>The release notes without what the update window says itself (the name of the version) or does itself (choosing the file).</summary>
        public static List<Block> ForUpdate(string? releaseNotes)
        {
            var blocks = Parse(releaseNotes);
            if (blocks is [{ Kind: Kind.Heading } first, ..] && first.Text.StartsWith("PackItPro v", StringComparison.OrdinalIgnoreCase)) blocks.RemoveAt(0);

            int start = blocks.FindIndex(b => b.Kind == Kind.Heading && b.Text.Contains("Which file to download", StringComparison.OrdinalIgnoreCase));
            if (start >= 0)
            {
                int end = blocks.FindIndex(start + 1, b => b.Kind is Kind.Heading or Kind.Rule);
                blocks.RemoveRange(start, (end < 0 ? blocks.Count : end) - start);
                if (start < blocks.Count && blocks[start].Kind == Kind.Rule) blocks.RemoveAt(start);
            }
            return blocks;
        }

        public static List<Span> Inline(string text)
        {
            var spans = new List<Span>();
            try { Add(spans, text, new Span("")); }
            catch (RegexMatchTimeoutException) { return [new Span(text)]; } // the notes come from the network
            return spans;
        }

        private static void Add(List<Span> spans, string text, Span style)
        {
            int at = 0;
            foreach (Match m in InlineMark().Matches(text))
            {
                if (m.Index > at) spans.Add(style with { Text = text[at..m.Index] });
                at = m.Index + m.Length;
                if (m.Groups["code"].Success) spans.Add(style with { Text = m.Groups["code"].Value, Code = true });
                else if (m.Groups["bold"].Success) Add(spans, m.Groups["bold"].Value, style with { Bold = true });
                else if (m.Groups["italic"].Success) Add(spans, m.Groups["italic"].Value, style with { Italic = true });
                else if (m.Groups["image"].Success) spans.Add(style with { Text = m.Groups["image"].Value });
                else if (m.Groups["escaped"].Success) spans.Add(style with { Text = m.Groups["escaped"].Value });
                else if (m.Groups["url"].Success) spans.Add(style with { Text = m.Value, Link = m.Value });
                else spans.Add(style with { Text = m.Groups["label"].Value.Replace("`", "").Replace("**", ""), Link = m.Groups["target"].Value });
            }
            if (at < text.Length) spans.Add(style with { Text = text[at..] });
        }

        /// <summary>The name GitHub gives a heading in links: "Options for one app" is "options-for-one-app".</summary>
        public static string Anchor(string heading) =>
            string.Concat(string.Concat(Inline(heading).Select(s => s.Text)).ToLowerInvariant()
                .Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_')).Trim().Replace(' ', '-');

        private static string[] Cells(string row) =>
            [.. CellBorder().Split(row.Trim().TrimStart('|').TrimEnd('|')).Select(c => c.Trim().Replace("\\|", "|"))];

        [GeneratedRegex(@"<!--.*?-->", RegexOptions.Singleline)] private static partial Regex Comment();
        [GeneratedRegex(@"^(#{1,6})\s+(.+?)\s*#*$")] private static partial Regex HeadingLine();
        [GeneratedRegex(@"^(?:-\s*){3,}$|^(?:\*\s*){3,}$|^(?:_\s*){3,}$")] private static partial Regex RuleLine();
        [GeneratedRegex(@"^\s*\|?\s*:?-+:?\s*(?:\|\s*:?-+:?\s*)*\|?\s*$")] private static partial Regex TableLine();
        [GeneratedRegex(@"^(\s*)([-*+]|\d{1,4}\.)\s+(.+)$")] private static partial Regex ItemLine();
        [GeneratedRegex(@"(?<!\\)\|")] private static partial Regex CellBorder();
        [GeneratedRegex(@"`(?<code>[^`]+)`|\*\*(?<bold>.+?)\*\*|(?<!\w)\*(?![\s*])(?<italic>.+?)(?<!\*)\*(?!\*)|!\[(?<image>[^\]]*)\]\([^)]*\)|\[(?<label>[^\]]+)\]\((?<target>[^)\s]+)\)|\\(?<escaped>[\\`*_|\[\]#<>])|(?<url>https?://[^\s<>()\]]*[^\s<>()\].,;:!?])", RegexOptions.None, 500)]
        private static partial Regex InlineMark();
    }
}
