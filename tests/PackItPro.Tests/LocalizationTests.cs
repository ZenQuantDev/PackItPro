using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.ViewModels;

namespace PackItPro.Tests;

public class LocalizationTests
{
    // The other tests compare English texts, whatever Windows they run on.
    [ModuleInitializer]
    internal static void EnglishWindows() =>
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");

    private const string Literal = @"""(?:[^""\\]|\\.)*""";
    private static readonly IEnumerable<string> Sources = RepoFiles.Find("PackItPro", "*.cs").Concat(RepoFiles.Find("StubInstaller", "*.cs"));
    private static readonly IEnumerable<string> Views = RepoFiles.Find("PackItPro", "*.axaml").Concat(RepoFiles.Find("StubInstaller", "*.axaml"));

    /// <summary>Every text given to L.T or {loc:Loc} as a literal.</summary>
    private static IEnumerable<string> UsedTexts()
    {
        foreach (var file in Sources)
            foreach (Match call in Regex.Matches(File.ReadAllText(file), $@"\bL\.T\(\s*(?:\w+ == 1 \? (?<one>{Literal}) : )?(?<text>{Literal}(?:\s*\+\s*{Literal})*)"))
            {
                if (call.Groups["one"].Success) yield return Unescape(call.Groups["one"].Value);
                yield return string.Concat(Regex.Matches(call.Groups["text"].Value, Literal).Select(m => Unescape(m.Value)));
            }
        foreach (var file in Views)
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"\{loc:Loc '((?:[^'\\]|\\.)*)'\}"))
                yield return Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1").Replace("&amp;", "&");
    }

    private static string Unescape(string literal) => Regex.Replace(literal[1..^1], @"\\(.)", m => m.Value == @"\n" ? "\n" : m.Groups[1].Value);

    [Fact]
    public void Every_text_is_translated()
    {
        var used = UsedTexts().ToHashSet();
        Assert.True(used.Count > 400, $"only {used.Count} texts found");
        used.UnionWith(Enum.GetNames<FileStatusEnum>());
        foreach (var (code, _, texts) in L.Languages.Where(l => l.Code != "en"))
            Assert.True(used.All(texts.ContainsKey), $"{code} lacks: " + string.Join("\n", used.Where(t => !texts.ContainsKey(t))));
    }

    [Fact]
    public void No_translation_is_left_over_or_lost_a_placeholder()
    {
        // Texts picked at run time (quotes, notes of the packager) are literals too.
        var literals = Sources.Where(f => !f.EndsWith("Russian.cs")).SelectMany(f => Regex.Matches(File.ReadAllText(f), Literal).Select(m => Unescape(m.Value)))
            .Concat(UsedTexts()).Concat(Enum.GetNames<FileStatusEnum>()).ToHashSet();
        static string Holes(string s) => string.Join(",", Regex.Matches(s, @"\{\d").Select(m => m.Value).Distinct().Order());
        foreach (var (english, text) in L.Languages.SelectMany(l => l.Texts))
        {
            Assert.Contains(english, literals);
            Assert.False(string.IsNullOrWhiteSpace(text), english);
            Assert.Equal(Holes(english), Holes(text));
        }
    }

    [Fact]
    public void Windows_have_no_text_outside_the_translations()
    {
        // Names, symbols and languages, the same everywhere.
        var same = new Regex(@"^(PackItPro|StubInstaller|ZenQuant|VirusTotal|OK|VT: .|English|Русский|MIT, .*|\.NET 10 .*|↑.*|\P{IsBasicLatin}.*|\(ﾉ.*)$");
        var plain = Views.SelectMany(f => Regex.Matches(File.ReadAllText(f),
                @"\s(?:Text|Content|Header|Title|ToolTip\.Tip|PlaceholderText|AutomationProperties\.(?:Name|HelpText))=""([^""{]+)""|StringFormat=('[^']*[A-Za-z]{3}[^']*')")
            .Select(m => m.Groups[1].Value + m.Groups[2].Value).Where(t => t.Any(char.IsLetter) && !same.IsMatch(t)).Select(t => $"{Path.GetFileName(f)}: {t}"));
        Assert.Empty(plain);
    }

    [Fact]
    public async Task Switching_the_language_changes_the_open_window_and_is_saved()
    {
        await Ui.Run(Ui.App, async () =>
        {
            var window = new MainWindow();
            window.Show();
            var vm = (MainViewModel)window.DataContext!;
            await Ui.WaitFor(() => vm.IsInitialized, "PackItPro did not finish starting");
            vm.FileList.AddFilesWithValidation([TestHome.File(TestHome.NewDir(), "a.bat")]);
            string before = Settings(vm);

            vm.SetLanguageCommand.Execute("ru");
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Empty(ViewTests.English(window));
            Assert.Equal("Не проверен", vm.FileList.Items[0].StatusDisplay);
            Assert.Equal(("Готово", "Ready"), (vm.Summary.Status, vm.Summary.StatusKey)); // the key picks the color
            Assert.EndsWith(" Б", vm.FileList.Items[0].Size);
            Assert.Equal("Готово к созданию пакета .exe", vm.Status.Message);
            Assert.Equal(before, Settings(vm)); // nothing but the language

            var again = new SettingsViewModel(Path.Combine(PackItPro.Services.AppPaths.DataDir, "settings.json"));
            await again.LoadSettingsAsync();
            Assert.Equal("ru", again.Language);

            vm.SetLanguageCommand.Execute(""); // as in Windows, English here
            Assert.Equal("Pending", vm.FileList.Items[0].StatusDisplay);
            window.Close();
        });

        static string Settings(MainViewModel vm) => string.Join("|", typeof(AppSettings).GetProperties()
            .Where(p => p.Name != nameof(AppSettings.Language)).Select(p => p.GetValue(vm.Settings.SettingsModel)));
    }

    [Theory]
    [InlineData("ru", "en-US", "ru")]
    [InlineData("", "ru-RU", "ru")]
    [InlineData("", "de-DE", "en")]
    [InlineData("xx", "ru-RU", "ru")]
    public Task The_language_is_the_chosen_one_or_that_of_Windows(string chosen, string windows, string expected) => Ui.Run(Ui.App, () => // windows of other tests may still listen
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(windows);
            L.Use(chosen);
            Assert.Equal(expected, L.Code);
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
            L.Use("en");
        }
        return Task.CompletedTask;
    });
}
