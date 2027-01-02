using System.Globalization;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.Services.Logging;
using PackItPro.ViewModels;

namespace PackItPro.Tests;

/// <summary>Rules of PackItPro and of the code both programs share, checked for whole ranges of input. The reasons are in docs/TESTING.md.</summary>
public class LawTests
{
    /// <summary>A total order: x = x, a swap turns the sign, and x ≤ y ≤ z gives x ≤ z.</summary>
    [Fact]
    public void Versions_have_one_order()
    {
        string?[] all = ["0", "0.9", "0.9.0", "0.10", "1", "1.0", "01.0.0.0", "1.0.0.0.1", "1.2", "1.10", "26.06", "26.6.0", "18446744073709551615", null, "", ".", "1.", "1..2", "x", "1.0-beta", "-1", "+1", "18446744073709551616"];
        static int? Compare(string? a, string? b)
        {
            int? result = PackItPro.Shared.VersionText.Compare(a, b);
            Assert.Equal(result, StubInstaller.Shared.VersionText.Compare(a, b));
            return result;
        }

        var numbers = all.Where(v => Compare(v, v) != null).ToList();
        Assert.Equal(13, numbers.Count);
        foreach (var a in all)
            foreach (var b in all)
            {
                if (!numbers.Contains(a) || !numbers.Contains(b)) { Assert.Null(Compare(a, b)); continue; }
                Assert.Equal(-Compare(b, a), Compare(a, b));
                Assert.Equal(Compare(a, b), Compare(a + ".0", b)); // a zero at the end changes nothing
                foreach (var c in numbers)
                    if (Compare(a, b) <= 0 && Compare(b, c) <= 0) Assert.True(Compare(a, c) <= 0, $"{a} ≤ {b} ≤ {c}");
            }
        Assert.All(numbers, v => Assert.Equal(0, Compare(v, v)));
    }

    /// <summary>The text is at most half of its last digit away from the size, never shows 1024 of a unit that has a bigger one, and never shrinks when the file grows.</summary>
    [Fact]
    public void Sizes_are_rounded_and_not_wrong()
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var sizes = new SortedSet<long> { 0, long.MaxValue };
        for (int n = 0; n <= 4; n++)
            foreach (long count in new long[] { 1, 2, 10, 1000, 1023, 1024 })
                for (long near = -6; near <= 6; near++)
                    sizes.Add(Math.Max(0, count * (1L << 10 * n) + near));
        var random = new Random(1);
        for (int i = 0; i < 2000; i++) sizes.Add(random.NextInt64(1L << random.Next(1, 63)));

        double before = -1;
        foreach (long size in sizes)
        {
            string text = PackItPro.Localization.L.FormatBytes(size);
            Assert.Equal(text, StubInstaller.Localization.L.FormatBytes(size));
            var parts = text.Split(' ');
            double number = double.Parse(parts[0], CultureInfo.CurrentCulture), unit = Math.Pow(1024, Array.IndexOf(units, parts[1]));
            Assert.True(number < 1024 || parts[1] == "TB", $"{size} is shown as {text}");
            Assert.True(Math.Abs(number * unit - size) <= 0.00501 * unit, $"{size} is shown as {text}");
            Assert.True(number * unit >= before, $"{size} is shown as {text}, less than a smaller file");
            before = number * unit;
        }
        Assert.Equal(PackItPro.Localization.L.FormatBytes(0), PackItPro.Localization.L.FormatBytes(-1));
    }

    /// <summary>Whatever is clicked in whatever order: numbers 0..n-1, no name twice, never above the limit, the right total, and Undo is the reverse of Remove.</summary>
    [Fact]
    public void The_file_list_stays_whole_after_any_clicks()
    {
        var dir = TestHome.NewDir();
        var files = Enumerable.Range(1, 8).Select(i => TestHome.File(dir, $"{(char)('a' + i * 5 % 8)}.bat", new string('x', i * i))).ToArray();
        Law.ForRandom(150, random =>
        {
            const int max = 5;
            var list = new FileListViewModel(new AppSettings { MaxFilesInList = max }, new HashSet<string>(AppConstants.ExecutableExtensions));
            string[] Names() => [.. list.Items.Select(i => i.FileName)];
            for (int step = 0; step < 30; step++)
            {
                var before = Names();
                switch (random.Next(6))
                {
                    case 0 or 1:
                        list.AddFilesWithValidation([random.Pick(files), random.Pick(files)], out var result);
                        Assert.Equal(before.Length + result.SuccessCount, list.Count);
                        Assert.Equal(2, result.SuccessCount + result.SkippedCount);
                        break;
                    case 2 when before.Length > 0:
                        bool one = random.Next(3) > 0;
                        void Remove() { if (one) list.RemoveFileCommand.Execute(list.Items[^1]); else list.ClearAll(); }
                        Remove();
                        Assert.Equal(one ? before.Length - 1 : 0, list.Count);
                        list.UndoRemoveCommand.Execute(null);
                        Assert.Equal(before, Names());
                        Remove();
                        break;
                    case 3 when before.Length > 0:
                        list.Items.Move(random.Next(before.Length), random.Next(before.Length)); // a dragged row
                        Assert.Equal(before.Order(), Names().Order());
                        break;
                    case 4:
                        list.SortBy(random.Pick("FileName", "Size", "Status", "InstallOrder"));
                        Assert.Equal(before.Order(), Names().Order());
                        break;
                    case 5 when list.UndoRemoveCommand.CanExecute(null):
                        list.UndoRemoveCommand.Execute(null);
                        Assert.Subset(Names().ToHashSet(), before.ToHashSet());
                        break;
                }
                Assert.Equal(Enumerable.Range(0, list.Count), list.Items.Select(i => i.InstallOrder));
                Assert.Equal(list.Count, Names().Distinct().Count());
                Assert.InRange(list.Count, 0, max);
                Assert.Equal(list.Items.Sum(i => new FileInfo(i.FilePath).Length), list.TotalSize);
            }
        });
    }

    /// <summary>Open is the reverse of Save, for any text a person can type.</summary>
    [Fact]
    public void A_project_opens_as_it_was_saved() => Law.ForRandom(100, random =>
    {
        const string typed = "aZ 09\"'\\/<>&{}[]:,=%\n\t\u00FC\u0439\u5B57\u2028";
        string dir = TestHome.NewDir(), path = Path.Combine(dir, "p.packitpro"), again = Path.Combine(dir, "again.packitpro");
        string? Maybe(int length) => random.Next(3) == 0 ? null : random.Text(typed, length);
        var saved = new PackageProject
        {
            Name = random.Text(typed, 20),
            Title = Maybe(20),
            WelcomeText = Maybe(200),
            Picture = random.Next(3) switch { 0 => null, 1 => Path.Combine(dir, "logo.png"), _ => @"Q:\far\logo.png" },
            RequiresAdmin = random.Next(2) == 0,
            IncludeWingetUpdateScript = random.Next(2) == 0,
            CompressionLevel = random.Next(4),
            Files = [.. Enumerable.Range(0, random.Next(5)).Select(i => new ProjectFile
            {
                Path = Path.Combine(random.Pick(dir, Path.Combine(dir, "sub"), dir + "x", Path.GetDirectoryName(dir)!, @"Q:\far"), $"{random.Text("aй. '", 5)}{i}.exe"),
                CustomArgs = Maybe(30),
                Options = random.Next(2) == 0 ? null : new() { Optional = random.Next(2) == 0, MustWork = random.Next(2) == 0, Note = Maybe(30), OnlyFor = random.Next(3) switch { 0 => Processor.X64, 1 => Processor.Arm64, _ => null }, NeedsWindows11 = random.Next(2) == 0, Group = Maybe(9) },
                Source = random.Next(2) == 0 ? null : new(random.Text(typed, 9), random.Text(typed, 9), Maybe(9)),
            })],
            Shortcuts = [.. Enumerable.Range(0, random.Next(3)).Select(_ => new ShortcutEntry { Name = random.Text(typed, 9), TargetPath = random.Text(typed, 20), Location = random.Pick(Enum.GetValues<ShortcutLocation>()) })],
        };
        ProjectStore.Save(path, saved);
        var opened = ProjectStore.Load(path);
        Assert.Equal((saved.Name, saved.Title, saved.WelcomeText, saved.Picture), (opened.Name, opened.Title, opened.WelcomeText, opened.Picture));
        Assert.Equal(saved.Files.Select(f => (f.Path, f.CustomArgs, f.Options, f.Source)), opened.Files.Select(f => (f.Path, f.CustomArgs, f.Options, f.Source)));
        ProjectStore.Save(again, opened); // everything else
        Assert.Equal(File.ReadAllText(path), File.ReadAllText(again));
    });

    /// <summary>The key is gone wherever it stands and in any case, and cleaning a clean text changes nothing.</summary>
    [Fact]
    public void No_text_lets_the_key_through() => Law.ForRandom(300, random =>
    {
        string key = Convert.ToHexStringLower(new Random(1).Bytes(32)); // one key: a test must not leave a new one behind each time
        LogRedactor.HideApiKey(key);
        string Around() => random.Text("ab0 =&?'\"/\n", 12) + random.Pick("", "?key=", "&token=", "https://x/?a=1&apikey=");
        string text = Around() + (random.Next(2) == 0 ? key : key.ToUpperInvariant()) + Around() + key + Around();
        string clean = LogRedactor.Redact(text);
        Assert.DoesNotContain(key, clean, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(clean, LogRedactor.Redact(clean));
    });
}
