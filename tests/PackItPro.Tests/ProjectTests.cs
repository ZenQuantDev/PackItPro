using Avalonia.Headless;
using Avalonia.VisualTree;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.ViewModels;
using PackItPro.Views;

namespace PackItPro.Tests;

/// <summary>Project files: what is written, what is refused, and what the window does with them.</summary>
public class ProjectTests
{
    private static PackageProject Example(string folder) => new()
    {
        Name = "Для друга",
        Title = "Alex's apps",
        WelcomeText = "Hi!\nHave fun",
        RequiresAdmin = true,
        CompressionLevel = 3,
        Files =
        [
            new() { Path = TestHome.File(folder, "второй.bat"), CustomArgs = "/S /D=\"C:\\My App\"", Options = new() { Optional = true, Note = "good" } },
            new() { Path = TestHome.File(folder, "a.bat"), Source = new("Some.App", "1.2", "{CODE}") },
        ],
        Shortcuts = [new() { Name = "App", TargetPath = @"%WINDIR%\notepad.exe", Location = ShortcutLocation.StartMenu }],
    };

    [Fact]
    public void A_project_survives_saving_moving_and_opening()
    {
        string folder = TestHome.NewDir(), elsewhere = TestHome.NewDir(), file = Path.Combine(folder, "p.packitpro");
        var saved = Example(folder);
        saved.Files.Add(new() { Path = TestHome.File(elsewhere, "far.bat") });
        ProjectStore.Save(file, saved);
        Assert.DoesNotContain(Path.GetFileName(folder), File.ReadAllText(file)); // files next to it are stored without the folder
        Assert.Contains("второй", File.ReadAllText(file));

        string moved = Path.Combine(TestHome.NewDir(), "new place");
        Directory.Move(folder, moved);
        var opened = ProjectStore.Load(Path.Combine(moved, "p.packitpro"));
        Assert.Equal([Path.Combine(moved, "второй.bat"), Path.Combine(moved, "a.bat"), Path.Combine(elsewhere, "far.bat")], opened.Files.Select(f => f.Path));
        Assert.Equal(saved.Files.Select(f => (f.CustomArgs, f.Options, f.Source)), opened.Files.Select(f => (f.CustomArgs, f.Options, f.Source)));
        Assert.Equal((saved.Name, saved.Title, saved.WelcomeText, true, 3), (opened.Name, opened.Title, opened.WelcomeText, opened.RequiresAdmin, opened.CompressionLevel));
        Assert.Equal(ShortcutLocation.StartMenu, Assert.Single(opened.Shortcuts).Location);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}{}")]
    [InlineData("""{"Format":0,"Files":[]}""")]
    [InlineData("""{"Format":1,"Files":null}""")]
    [InlineData("""{"Format":1,"Files":[null]}""")]
    [InlineData("""{"Format":1,"Files":[{"Path":" "}]}""")]
    [InlineData("""{"Format":1,"Files":[{"Path":"a\u0000b"}]}""")]
    [InlineData("""{"Format":2,"Files":[]}""", "newer")]
    public void A_damaged_or_newer_project_is_refused_with_a_message(string content, string word = "not a PackItPro project")
    {
        var file = TestHome.File(TestHome.NewDir(), "x.packitpro", content);
        Assert.Contains(word, Assert.Throws<InvalidDataException>(() => ProjectStore.Load(file)).Message);
    }

    /// <summary>Ctrl+Shift+S does not take the focus out of the box, a click on a button does.</summary>
    [Fact]
    public Task A_shortcut_key_saves_what_is_still_being_typed() => InWindow(async (window, vm) =>
    {
        var folder = TestHome.NewDir();
        TestHome.File(folder, "a.bat");
        var file = TestHome.File(folder, "x.packitpro", """{"Format":1,"Name":"n","Files":[{"Path":"a.bat"}]}""");
        await vm.Project.OpenAsync(file);
        window.UpdateLayout();
        foreach (var (name, text) in new[] { ("Custom Args", "/S"), ("Output File Name", "New name") })
        {
            var box = window.GetVisualDescendants().OfType<Avalonia.Controls.TextBox>().First(b => Avalonia.Automation.AutomationProperties.GetName(b) == name);
            Assert.True(box.Focus());
            box.SelectAll();
            window.KeyTextInput(text);
            Assert.Equal(text, box.Text);
            var before = File.GetLastWriteTimeUtc(file);
            window.KeyPress(Avalonia.Input.Key.S, Avalonia.Input.RawInputModifiers.Control | Avalonia.Input.RawInputModifiers.Shift, Avalonia.Input.PhysicalKey.S, null);
            await Ui.WaitFor(() => File.GetLastWriteTimeUtc(file) != before, "not saved");
        }
        var saved = ProjectStore.Load(file);
        Assert.Equal(("/S", "New name"), (saved.Files[0].CustomArgs, saved.Name));
    });

    [Fact]
    public Task Missing_values_are_filled_in() => InWindow(async (window, vm) =>
    {
        var folder = TestHome.NewDir();
        TestHome.File(folder, "a.bat");
        await vm.Project.OpenAsync(TestHome.File(folder, "x.packitpro",
            """{"Format":1,"Name":null,"CompressionLevel":99,"Files":[{"Path":"a.bat","CustomArgs":null,"Options":null,"Source":{}}]}"""));
        var row = Assert.Single(vm.FileList.Items);
        Assert.Equal(("", AppOptions.None, null), (row.CustomArgs, row.Options, row.Source));
        Assert.Equal(3, vm.Settings.CompressionLevel);

        var project = ProjectStore.Load(TestHome.File(folder, "y.packitpro", """{"Format":1,"Files":[],"Shortcuts":[{"Name":null,"TargetPath":null}]}"""));
        Assert.Equal(("", ""), (project.Shortcuts[0].Name, project.Shortcuts[0].TargetPath));
    });

    [Fact]
    public void Reading_a_project_does_not_contact_the_computer_it_names()
    {
        var file = TestHome.File(TestHome.NewDir(), "x.packitpro", """{"Format":1,"Files":[{"Path":"//no-such-server/share/a.exe"}]}""");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var project = ProjectStore.Load(file);
        Assert.Contains(@"\\no-such-server\share\a.exe", Assert.Single(ViewModels.CommandHandlers.ProjectHandler.Remarkable(project)));
        Assert.True(watch.ElapsedMilliseconds < 1000, $"{watch.ElapsedMilliseconds} ms");
    }

    [Fact]
    public Task A_strange_project_is_shown_first_and_fills_the_window_after_a_yes() => InWindow(async (window, vm) =>
    {
        var folder = TestHome.NewDir();
        var file = Path.Combine(folder, "p.packitpro");
        ProjectStore.Save(file, Example(folder));

        var opening = vm.Project.OpenAsync(file);
        (await Question<ProjectReviewWindow>(window)).Close(false);
        await opening;
        Assert.False(vm.FileList.HasFiles);
        Assert.Null(vm.Project.CurrentPath);

        opening = vm.Project.OpenAsync(file);
        (await Question<ProjectReviewWindow>(window)).Close(true);
        await opening;
        Assert.Equal(["второй.bat", "a.bat"], vm.FileList.Items.Select(i => i.FileName));
        Assert.Equal("/S /D=\"C:\\My App\"", vm.FileList.Items[0].CustomArgs);
        Assert.True(vm.FileList.Items[0].Options.Optional);
        Assert.Equal("Some.App", vm.FileList.Items[1].Source!.WingetId);
        Assert.Equal(("Для друга", "Alex's apps", true), (vm.Settings.OutputFileName, vm.Settings.PackageTitle, vm.Settings.RequiresAdmin));
        Assert.Equal("App", Assert.Single(vm.Shortcuts.Items).Name);
        Assert.Equal("p - PackItPro", window.Title);

        // Saved again, and known now: it opens without a question about its content, only about the list.
        vm.FileList.Items[1].CustomArgs = "/x";
        await vm.Project.SaveAsync(askForPath: false);
        Assert.Equal("/x", ProjectStore.Load(file).Files[1].CustomArgs);
        opening = vm.Project.OpenAsync(file);
        (await Question<ConfirmDialog>(window)).Close(true);
        await opening;
        Assert.Equal("/x", vm.FileList.Items[1].CustomArgs);
    });

    [Fact]
    public Task Installers_that_are_gone_are_named_and_cannot_be_saved_away() => InWindow(async (window, vm) =>
    {
        var folder = TestHome.NewDir();
        var file = Path.Combine(folder, "p.packitpro");
        ProjectStore.Save(file, new() { Name = "p", Files = Example(folder).Files.Select(f => new ProjectFile { Path = f.Path }).ToList() });
        File.Delete(Path.Combine(folder, "a.bat"));

        var opening = vm.Project.OpenAsync(file);
        (await Question<FileAddResultWindow>(window)).Close();
        await opening;
        Assert.Single(vm.FileList.Items);
        Assert.Null(vm.Project.CurrentPath); // Save asks for a name now instead of overwriting the project
        Assert.Equal(2, ProjectStore.Load(file).Files.Count);
    });

    [Fact]
    public Task The_picture_belongs_to_the_project() => InWindow(async (window, vm) =>
    {
        string folder = TestHome.NewDir(), file = Path.Combine(folder, "p.packitpro"), logo = Path.Combine(folder, "logo.png");
        File.WriteAllBytes(logo, PictureTests.Draw(40, 20, SkiaSharp.SKEncodedImageFormat.Png));
        vm.Settings.UsePicture(logo);
        Assert.Equal(("logo.png", true), (vm.Settings.PictureName, vm.Settings.Picture != null));
        Assert.Throws<InvalidDataException>(() => vm.Settings.UsePicture(file = TestHome.File(folder, "x.png", "no")));
        Assert.Equal("logo.png", vm.Settings.PictureName); // the one before stays

        file = Path.Combine(folder, "p.packitpro");
        ProjectStore.Save(file, new() { Name = "with", Picture = logo });
        Assert.DoesNotContain(Path.GetFileName(folder), File.ReadAllText(file));
        ProjectStore.Save(Path.Combine(folder, "without.packitpro"), new() { Name = "without" });
        await vm.Project.OpenAsync(Path.Combine(folder, "without.packitpro"));
        Assert.Null(vm.Settings.PicturePng);
        await vm.Project.OpenAsync(file);
        Assert.NotNull(vm.Settings.PicturePng);

        File.Delete(logo);
        var opening = vm.Project.OpenAsync(file);
        (await Question<FileAddResultWindow>(window)).Close();
        await opening;
        Assert.Null(vm.Settings.PicturePng);
        Assert.Null(vm.Project.CurrentPath); // saving must not drop it for good
    });

    [Fact]
    public void A_picture_on_another_computer_is_shown_before_anything_contacts_it() =>
        Assert.Contains(@"\\server\share\logo.png", Assert.Single(PackItPro.ViewModels.CommandHandlers.ProjectHandler.Remarkable(new() { Picture = @"\\server\share\logo.png" })));

    [Fact]
    public Task The_options_of_an_app_change_only_with_Save() => Ui.Run(Ui.App, async () =>
    {
        var owner = new Avalonia.Controls.Window();
        owner.Show();
        var before = new AppOptions { Optional = true, Note = "n" };
        var answer = AppOptionsWindow.ShowAsync("a.exe", before, owner);
        owner.OwnedWindows.Single().Close();
        Assert.Null(await answer);

        answer = AppOptionsWindow.ShowAsync("a.exe", before, owner);
        var window = (AppOptionsWindow)owner.OwnedWindows.Single();
        window.MustWorkBox.IsChecked = true;
        window.NoteBox.Text = " ";
        window.ProcessorBox.SelectedIndex = 2;
        window.Windows11Box.IsChecked = true;
        window.GroupBox.Text = " Games ";
        window.SaveButton.RaiseEvent(new(Avalonia.Controls.Button.ClickEvent));
        var after = new AppOptions { Optional = true, MustWork = true, OnlyFor = Processor.Arm64, NeedsWindows11 = true, Group = "Games" };
        Assert.Equal(after, await answer);

        answer = AppOptionsWindow.ShowAsync("a.exe", after, owner); // nothing is lost by opening and saving again
        ((AppOptionsWindow)owner.OwnedWindows.Single()).SaveButton.RaiseEvent(new(Avalonia.Controls.Button.ClickEvent));
        Assert.Equal(after, await answer);
        owner.Close();
    });

    internal static async Task InWindow(Func<MainWindow, MainViewModel, Task> work) => await Ui.Run(Ui.App, async () =>
    {
        var window = new MainWindow();
        window.Show();
        var vm = (MainViewModel)window.DataContext!;
        await Ui.WaitFor(() => vm.IsInitialized, "PackItPro did not finish starting");
        Dialogs.MainWindow = window;
        try { await work(window, vm); }
        finally
        {
            Dialogs.MainWindow = null;
            window.Close();
        }
    });

    internal static async Task<T> Question<T>(MainWindow window) where T : Avalonia.Controls.Window
    {
        await Ui.WaitFor(() => window.OwnedWindows.OfType<T>().Any(), $"no {typeof(T).Name}");
        return window.OwnedWindows.OfType<T>().Single();
    }
}
