using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform.Storage;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.Views;

namespace PackItPro.Tests;

/// <summary>The buttons that come and go in the status line, and the marks in the menus.</summary>
public class MainWindowTests
{
    [Fact]
    public Task The_status_line_offers_what_fits_the_moment() => ProjectTests.InWindow(async (window, vm) =>
    {
        string[] Shown()
        {
            Dispatcher.UIThread.RunJobs();
            return [.. window.GetVisualDescendants().OfType<StatusPanel>().Single().GetVisualDescendants().OfType<Button>()
                .Where(b => b.IsVisible).Select(b => (string)b.Content!)];
        }
        vm.Settings.ScanWithVirusTotal = true;
        vm.Settings.VirusTotalApiKey = "";
        Assert.Equal(["Pack Now"], Shown());

        var dir = TestHome.NewDir();
        vm.FileList.AddFilesWithValidation([TestHome.File(dir, "a.bat"), TestHome.File(dir, "b.bat")]);
        Assert.Equal(["Not scanned", "Pack Now"], Shown());

        // Without a key the hint asks for it.
        vm.ScanHintCommand.Execute(null);
        await Ui.WaitFor(() => window.OwnedWindows.Count == 1, "no key window");
        Assert.IsType<VirusApiKeyWindow>(window.OwnedWindows[0]).Close();

        foreach (var item in vm.FileList.Items) item.Status = FileStatusEnum.Clean;
        Assert.Equal(["Pack Now"], Shown());
        vm.FileList.RemoveFileCommand.Execute(vm.FileList.Items[0]);
        Assert.Equal(["Undo Remove", "Pack Now"], Shown());
        vm.FileList.UndoRemoveCommand.Execute(null);
        Assert.Equal(["Pack Now"], Shown());
        Assert.Equal(2, vm.FileList.Count);

        vm.Status.SetStatusScanning();
        Assert.Equal(["Cancel", "Pack Now"], Shown());
        vm.Status.SetStatusSuccess("scanned");
        Assert.Equal(["Pack Now"], Shown());
    });

    [Fact]
    public Task A_finished_package_shows_a_card_until_something_else_happens() => ProjectTests.InWindow((window, vm) =>
    {
        var card = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "ReadyCard");
        void Finish() => vm.Status.SetStatusSuccess("packed", new(@"C:\Out\For Anna.exe", "2 apps · 5 MB"));
        Assert.False(card.IsVisible);
        Finish();
        Dispatcher.UIThread.RunJobs();
        Assert.True(card.IsVisible);
        Assert.Contains("For Anna.exe is ready", card.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
        vm.Status.ClosePackageCommand.Execute(null);
        Assert.False(card.IsVisible);
        foreach (Action next in new Action[] { () => vm.Status.SetStatusReady(), vm.Status.SetStatusScanning, vm.Status.SetStatusPacking })
        {
            Finish();
            Assert.True(card.IsVisible);
            next();
            Assert.False(card.IsVisible);
        }
        return Task.CompletedTask;
    });

    [Fact]
    public Task Cancel_stops_a_pack() => ProjectTests.InWindow(async (window, vm) =>
    {
        var dir = TestHome.NewDir();
        vm.FileList.AddFilesWithValidation([TestHome.File(dir, "a.bat", new string('x', 50_000_000))]);
        Services.DevControl.DevPicker.Enqueue([Path.Combine(dir, "p.exe")]);
        vm.PackCommand.Execute(null);
        await Ui.WaitFor(() => window.OwnedWindows.Count == 1, "no notice");
        var notice = window.OwnedWindows[0];
        foreach (var box in notice.GetVisualDescendants().OfType<CheckBox>()) box.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
        notice.GetVisualDescendants().OfType<Button>().Single(b => b.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Ui.WaitFor(() => vm.Status.IsPacking, "not packing");

        var cancel = window.GetVisualDescendants().OfType<StatusPanel>().Single().GetVisualDescendants().OfType<Button>().Single(b => b.IsVisible && b.Content is "Cancel");
        await Ui.WaitFor(() => cancel.IsEffectivelyEnabled, "Cancel stays off");
        cancel.Command!.Execute(null);
        Assert.Equal("Cancelling...", vm.Status.Message);
        Assert.False(cancel.Command.CanExecute(null));
        await Ui.WaitFor(() => !vm.Status.IsPacking, "still packing");
        Assert.Equal("Packaging cancelled.", vm.Status.Message);
        Assert.False(vm.Status.IsPackageReady);
        Assert.Equal(["a.bat"], Directory.GetFiles(dir).Select(Path.GetFileName));
        Assert.All(vm.FileList.Items, i => Assert.Null(i.PackProgress));
        Assert.True(vm.PackCommand.CanExecute(null));
    });

    [Fact]
    public Task The_sections_fold_and_the_preview_follows_the_settings() => ProjectTests.InWindow(async (window, vm) =>
    {
        L.Use("en");
        // Other tests leave their own state in the shared settings.
        (vm.Settings.ShowWindowSection, vm.Settings.ShowSecuritySection, vm.Settings.ShowOptionsSection, vm.Settings.ShowSummarySection) = (true, false, false, false);
        Dispatcher.UIThread.RunJobs();
        var sections = window.GetVisualDescendants().OfType<Expander>().ToList();
        Assert.Equal(["Package Window", "Security Options", "Package Options", "Package Summary"], sections.Select(Avalonia.Automation.AutomationProperties.GetName));
        foreach (var section in sections)
        {
            bool open = section.IsExpanded;
            section.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ToggleButton>().First().IsChecked = !open;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(!open, section.IsExpanded);
            Assert.Equal(open, section.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("state")).IsVisible);
        }
        var saved = vm.Settings.SettingsModel;
        Assert.Equal((false, true, true, true), (saved.ShowWindowSection, saved.ShowSecuritySection, saved.ShowOptionsSection, saved.ShowSummarySection));

        var preview = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "Preview");
        string?[] Texts() { Dispatcher.UIThread.RunJobs(); return [.. preview.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text)]; }
        (vm.Settings.OutputFileName, vm.Settings.PackageTitle, vm.Settings.WelcomeText, vm.Settings.RequiresAdmin) = ("Office", "", "", false);
        Assert.Equal("Office", Texts()[0]);
        Assert.DoesNotContain("Requires Admin", Texts());
        (vm.Settings.PackageTitle, vm.Settings.WelcomeText, vm.Settings.RequiresAdmin) = ("For Anna", "Hi!", true);
        var dir = TestHome.NewDir();
        vm.FileList.AddFilesWithValidation([TestHome.File(dir, "a.bat", "12345"), TestHome.File(dir, "b.bat", "12345")]);
        await Ui.WaitFor(() => Texts().Contains("2 apps · 10 B"), "no size in the preview");
        Assert.Equal(["For Anna", "Requires Admin", "Hi!"], Texts().Intersect(["For Anna", "Hi!", "Requires Admin"]));

        (vm.Settings.ScanWithVirusTotal, vm.Settings.CompressionLevel) = (false, 3);
        Assert.Equal(("VirusTotal off", "Maximum compression · Administrator"), (vm.Settings.SecurityText, vm.Settings.OptionsText));
        (vm.Settings.RequiresAdmin, vm.Settings.PackageTitle, vm.Settings.WelcomeText) = (false, "", "");
    });

    [Fact]
    public Task The_size_bar_names_the_four_biggest_files_and_adds_up_the_rest() => ProjectTests.InWindow((window, vm) =>
    {
        L.Use("en");
        Assert.Empty(vm.Summary.Parts);
        var dir = TestHome.NewDir();
        vm.FileList.AddFilesWithValidation([.. new[] { 5, 60, 7, 80, 0, 90, 70 }.Select((size, i) => TestHome.File(dir, $"{(char)('a' + i)}.bat", new string('x', size)))]);
        var parts = vm.Summary.Parts;
        Assert.Equal([("b.bat", 60L), ("d.bat", 80), ("f.bat", 90), ("g.bat", 70), ("Other files", 12)], parts.Take(5).Select(p => (p.Name, p.Bytes)));
        Assert.Equal("Installer window", parts[5].Name);
        Assert.Equal(6, parts.Select(p => p.ColorKey).Distinct().Count());
        Assert.All(parts, p => Assert.True(window.TryFindResource(p.ColorKey, window.ActualThemeVariant, out _), p.ColorKey));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Files_from_outside_show_where_to_drop_them() => ProjectTests.InWindow(async (window, vm) =>
    {
        L.Use("en");
        var overlay = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "DropOverlay");
        var data = new DataTransfer();
        foreach (var name in new[] { "a.bat", "b.bat" })
            data.Add(DataTransferItem.CreateFile((await window.StorageProvider.TryGetFileFromPathAsync(new Uri(TestHome.File(TestHome.NewDir(), name))))!));
        void Drag(RawDragEventType type) { window.DragDrop(new(200, 300), type, data, DragDropEffects.Copy); Dispatcher.UIThread.RunJobs(); }

        Drag(RawDragEventType.DragEnter);
        Drag(RawDragEventType.DragOver);
        Assert.True(overlay.IsVisible);
        Assert.Contains("Files: 2. They go to the end of the list.", overlay.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
        Drag(RawDragEventType.DragLeave);
        Assert.False(overlay.IsVisible);
        Assert.Empty(vm.FileList.Items);
    });

    [Fact]
    public Task The_menus_mark_the_theme_and_the_language_in_use() => ProjectTests.InWindow((window, vm) =>
    {
        string[] Marked()
        {
            Dispatcher.UIThread.RunJobs();
            return [.. window.GetLogicalDescendants().OfType<MenuItem>().Where(m => m.IsChecked).Select(m => (string)m.Header!)];
        }
        void Click(string header) => window.GetLogicalDescendants().OfType<MenuItem>().Single(m => (string?)m.Header == header)
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        vm.Settings.ThemeName = "Dark";
        vm.Settings.Language = "en";
        Assert.Equal(["Dark Theme", "English"], Marked());
        Click("Light Theme");
        Assert.Equal(["Light Theme", "English"], Marked());
        Click("Light Theme"); // the one in use stays marked
        Assert.Equal(["Light Theme", "English"], Marked());
        vm.ToggleThemeCommand.Execute(null); // not through the menu
        Assert.Equal(["Dark Theme", "English"], Marked());
        vm.Settings.Language = "ru";
        Assert.Equal([L.T("Dark Theme"), "Русский"], Marked());
        vm.Settings.Language = "";
        Assert.Contains(L.T("Same as Windows"), Marked());
        L.Use("en");
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_window_fits_a_small_screen_and_leaves_a_big_one_alone() => ProjectTests.InWindow((window, _) =>
    {
        var limit = typeof(MainWindow).Assembly.GetType("PackItPro.Shared.ScreenFit")!.GetMethod("Limit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        limit.Invoke(null, [window, 1920.0, 992.0]);
        Assert.Equal((1050, 650, 900, 600), (window.Width, window.Height, window.MinWidth, window.MinHeight));
        var sizeBar = window.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "SizeBarRow");
        Assert.True(sizeBar.IsVisible);
        limit.Invoke(null, [window, 853.0, 392.0]);
        Dispatcher.UIThread.RunJobs(); // the resize comes a step later
        window.UpdateLayout();
        Assert.Equal((853, 392), (window.Bounds.Width, window.Bounds.Height));
        Assert.False(sizeBar.IsVisible); // the list needs the room
        var pack = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PackButton");
        Assert.InRange(pack.TranslatePoint(new(0, pack.Bounds.Height), window)!.Value.Y, 40, 392);
        var browse = window.GetVisualDescendants().OfType<Button>().Single(b => b.Content is "Browse Files");
        browse.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        Assert.InRange(browse.TranslatePoint(new(0, browse.Bounds.Height), window)!.Value.Y, 40, pack.TranslatePoint(default, window)!.Value.Y);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Nothing_moves_when_animations_are_off_in_Windows() => ProjectTests.InWindow((window, _) =>
    {
        var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "PackButton");
        var icon = window.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("pulse"));
        window.Classes.Set("motion", false); // SystemMotion sets it from the switch of this PC, so start the same everywhere
        window.Classes.Set("motion", true);
        for (int i = 0; i < 3 && !icon.IsAnimating(Visual.OpacityProperty); i++) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); } // an animation needs a frame or two to start
        Assert.NotEmpty(button.Transitions!);
        Assert.True(icon.IsAnimating(Visual.OpacityProperty));
        // Without a graphics card each new value redraws the window with the processor: an endless animation has few of them.
        var ease = new SteppedEase { Of = new Avalonia.Animation.Easings.SineEaseInOut() };
        Assert.Equal(21, Enumerable.Range(0, 1001).Select(i => ease.Ease(i / 1000.0)).Distinct().Count());
        Assert.Equal((0, 1), (ease.Ease(0), ease.Ease(1)));
        foreach (var file in new[] { "FileListPanel", "StatusPanel" })
        {
            var xaml = RepoFiles.Read($"PackItPro/Views/{file}.axaml");
            Assert.Equal(xaml.Split("IterationCount=\"Infinite\"").Length, xaml.Split("<views:SteppedEase ").Length);
        }
        window.Classes.Set("motion", false);
        Assert.False(icon.IsAnimating(Visual.OpacityProperty));
        Assert.Equal(1, icon.Opacity);
        Assert.True(button.Transitions is null or { Count: 0 });
        return Task.CompletedTask;
    });
}
