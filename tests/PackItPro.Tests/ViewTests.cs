using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.ViewModels;
using PackItPro.Views;

namespace PackItPro.Tests;

/// <summary>Opens every window of PackItPro in both themes and languages: no broken binding, no text left in English, and a name for each control a screen reader stops at.</summary>
public class ViewTests
{
    internal static readonly string[] Names =
    [
        "AboutWindow", "AlertDialog", "AppOptionsWindow", "CacheViewWindow", "ConfirmDialog", "DisclaimerWindow", "DocumentsWindow", "FileAddResultWindow", "MainWindow",
        "PackItProSettingsWindow", "ProjectReviewWindow", "ScanResultsWindow", "ShortcutsManagerWindow", "UpdateAvailableWindow", "VirusApiKeyWindow", "WingetWindow",
    ];

    public static TheoryData<string, string, string> Windows()
    {
        var data = new TheoryData<string, string, string>();
        foreach (var name in Names)
            { data.Add(name, "Dark", "en"); data.Add(name, "Light", "ru"); }
        return data;
    }

    [Fact]
    public void Every_window_file_is_covered() =>
        Assert.Equal(Names, RepoFiles.Find("PackItPro", "*.axaml")
            .Where(f => File.ReadAllText(f).Contains("<Window ")).Select(f => Path.GetFileNameWithoutExtension(f)).Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(Windows))]
    public async Task Windows_open_without_broken_bindings_and_name_their_controls(string name, string theme, string language)
    {
        List<string> unnamed = [], english = [];
        var problems = await Ui.Run(Ui.App, async () =>
        {
            Assert.True(ThemeService.Apply(theme));
            var owner = new Window();
            owner.Show();
            L.Use(language);
            var window = await Open(name, owner, language);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs(); // the compression box follows the language a step later
            window.UpdateLayout();
            Assert.True(window.IsVisible);
            unnamed = Unnamed(window);
            if (!window.CanResize && window.Bounds.Height < Math.Min(window.MaxHeight, 1080) - 1) // nobody can make it taller, so below its limit it shows everything; 1080 is the limit of the test platform
                Assert.All(window.GetVisualDescendants().OfType<ScrollViewer>().Where(s => s.IsEffectivelyVisible && s.TemplatedParent is not TextBox),
                    s => Assert.True(s.Extent.Height <= s.Viewport.Height + 1, $"{s.Extent.Height} in {s.Viewport.Height}"));
            if (language == "ru") english = English(window);
            window.Close();
            owner.Close();
            L.Use("en");
        });
        Assert.Empty(problems);
        Assert.Empty(english);
        Assert.Empty(unnamed);
    }

    public static TheoryData<string> AllNames() => [.. Names];

    [Theory]
    [MemberData(nameof(AllNames))]
    public Task No_text_is_cut_off_at_the_largest_text_size_of_Windows(string name) => Ui.Run(Ui.App, async () =>
    {
        var app = Avalonia.Application.Current!;
        PackItPro.Shared.SystemLook.UseTextSize(app, 2.25);
        L.Use("ru"); // the longer texts
        try
        {
            var owner = new Window();
            owner.Show();
            var window = await Open(name, owner, "ru");
            if (window.DataContext is MainViewModel { Settings: var s }) s.ShowWindowSection = s.ShowSecuritySection = s.ShowOptionsSection = s.ShowSummarySection = true;
            if (window is AboutWindow or CacheViewWindow or DocumentsWindow or PackItProSettingsWindow or ShortcutsManagerWindow or VirusApiKeyWindow or WingetWindow)
                PackItPro.Shared.ScreenFit.FitToScreen(window); // as Dialogs does in the app
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Empty(CutOff(window));
            window.Close();
            owner.Close();
        }
        finally
        {
            L.Use("en");
            PackItPro.Shared.SystemLook.UseTextSize(app, 1);
        }
    });

    /// <summary>Texts that need more room than they have. One that ends in "…" is meant to.</summary>
    internal static List<string> CutOff(Window window) => window.GetVisualDescendants().OfType<TextBlock>()
        .Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text) && t.TextTrimming == Avalonia.Media.TextTrimming.None)
        .Where(t => t.TextLayout.Height > t.Bounds.Height + 1 || t.TextLayout.Width > t.Bounds.Width + 1)
        .Select(t => $"{t.Text}: {t.TextLayout.Width:F0} x {t.TextLayout.Height:F0} in {t.Bounds.Width:F0} x {t.Bounds.Height:F0}").ToList();

    [Fact]
    public Task Finished_shortcuts_start_as_one_line() => Ui.Run(Ui.App, () =>
    {
        var list = Shortcuts();
        list.AddBlank();
        list.Items[2].Name = "Done";
        list.Items[2].TargetPath = @"C:\a.exe";
        var window = new ShortcutsManagerWindow(list);
        Assert.Equal([true, true, false], list.Items.Select(i => i.IsEditing)); // nameless, without a target, finished
        list.Items[2].ToggleEditCommand.Execute(null);
        Assert.True(list.Items[2].IsEditing);
        list.AddBlank();
        Assert.True(list.Items[3].IsEditing);
        window.Close();
        return Task.CompletedTask;
    });

    internal static async Task<Window> Open(string name, Window owner, string language)
    {
        Window? window = name switch
        {
            "AboutWindow" => new AboutWindow(),
            "CacheViewWindow" => new CacheViewWindow(3, 2048, DateTime.UtcNow, @"C:\cache.json"),
            "DocumentsWindow" => new DocumentsWindow("GUIDE.md"),
            "MainWindow" => new MainWindow(),
            "PackItProSettingsWindow" => new PackItProSettingsWindow(new AppSettings(), @"C:\settings.json", await Trusted()),
            "ShortcutsManagerWindow" => new ShortcutsManagerWindow(Shortcuts()),
            "VirusApiKeyWindow" => new VirusApiKeyWindow(""),
            "WingetWindow" => await Winget(),
            _ => null,
        };
        if (window != null)
        {
            window.Show();
            if (window is MainWindow)
            {
                await Fill((MainViewModel)window.DataContext!, language);
            }
            return window;
        }
        _ = name switch // these are opened by their own Show method, as in the app
        {
            "AlertDialog" => AlertDialog.ShowAsync(owner, "Title", "Message", detail: "Detail", kind: AlertDialog.Kind.Error),
            "AppOptionsWindow" => AppOptionsWindow.ShowAsync("setup.exe", new AppOptions { Optional = true, Note = "x" }, owner, ["Internet", "Photo"]),
            "ProjectReviewWindow" => ProjectReviewWindow.ShowAsync("p.packitpro", ["a.exe: /S"], owner),
            "ConfirmDialog" => ConfirmDialog.ShowAsync(owner, "Title", "Message", "Go", "Halt"),
            "DisclaimerWindow" => DisclaimerWindow.ShowAsync(owner, requiresAdmin: true, hasInfectedFiles: true, hasUnscannedFiles: true),
            "FileAddResultWindow" => FileAddResultWindow.ShowAsync(owner, 1, 1, ["a.zip: not supported"]),
            "ScanResultsWindow" => ScanResultsWindow.ShowInfectedAsync(owner, 1, 2, 3, autoRemoved: false),
            "UpdateAvailableWindow" => UpdateAvailableWindow.ShowAsync(owner, new UpdateService(new HttpClient()),
                new UpdateCheckResult { LatestVersion = "v99.0.0", CurrentVersion = "v0.9.0", DownloadUrl = "https://example.invalid/a", PublishedAt = DateTimeOffset.UtcNow,
                    ReleaseNotes = RepoFiles.Read("docs/RELEASE-NOTES-0.9.0.md") }),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "No way to open it is written here."),
        };
        return owner.OwnedWindows.Single();
    }

    // One file in each state, so that every colour and label of the list is on the screen.
    private static async Task Fill(MainViewModel vm, string language)
    {
        await Ui.WaitFor(() => vm.IsInitialized, "PackItPro did not finish starting");
        L.Use(language); // the start chose the one in the settings
        var dir = TestHome.NewDir();
        var states = Enum.GetValues<FileStatusEnum>();
        vm.FileList.AddFilesWithValidation([.. states.Select(s => TestHome.File(dir, s + ".bat"))]);
        Assert.Equal(states.Length, vm.FileList.Count);
        for (int i = 0; i < states.Length; i++) vm.FileList.Items[i].Status = states[i];
        vm.Status.SetStatusScanning(); // shows the progress bar
    }

    private static async Task<WingetWindow> Winget()
    {
        var vm = new WingetViewModel(WingetTests.Client(0, WingetTests.EnglishTable), new FileListViewModel(new AppSettings(), [])) { Query = "zip" };
        await vm.SearchAsync();
        return new WingetWindow(vm);
    }

    private static ShortcutListViewModel Shortcuts()
    {
        var list = new ShortcutListViewModel();
        list.AddBlank();
        list.AddBlank();
        list.Items[1].Name = "App"; // no target: shows the message about it
        return list;
    }

    private static async Task<TrustStore> Trusted()
    {
        var store = new TrustStore(Path.Combine(TestHome.NewDir(), "trust.json"));
        await store.TrustAsync(new string('f', 64), "tool.exe");
        return store;
    }

    /// <summary>Texts and tooltips on the screen that have a translation but do not show it. The documents exist only in English.</summary>
    internal static List<string> English(Window window, Func<string, string>? translate = null) =>
        window.GetVisualDescendants().OfType<Control>().Where(c => c.FindAncestorOfType<MarkdownView>() == null)
            .SelectMany(c => new[] { (c as TextBlock)?.Text, ToolTip.GetTip(c) as string, AutomationProperties.GetName(c) }).Append(window.Title)
            .Where(t => t != null && (translate?.Invoke(t) ?? L.T(t)) != t).Select(t => t!).ToList();

    /// <summary>Controls a screen reader stops at without anything to say. Parts of a control's own template do not count.</summary>
    internal static List<string> Unnamed(Window window) =>
        window.GetVisualDescendants().OfType<Control>().Union(window.GetLogicalDescendants().OfType<Control>())
            .Where(c => c.TemplatedParent == null && c is Button or ToggleButton or TextBox or ComboBox or ListBox or ProgressBar)
            .Where(c => string.IsNullOrWhiteSpace(ControlAutomationPeer.CreatePeerForElement(c).GetName())
                && string.IsNullOrWhiteSpace((c as TextBox)?.PlaceholderText)
                && !c.GetVisualDescendants().OfType<TextBlock>().Any(t => c is Button && !string.IsNullOrWhiteSpace(t.Text)))
            .Select(c => $"{c.GetType().Name} {c.Name}").ToList();
}
