using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PackItPro.Localization;
using PackItPro.ViewModels;
using PackItPro.Views;

namespace PackItPro.Tests;

/// <summary>PackItPro without a mouse, and what a screen reader says.</summary>
public class AccessibilityTests
{
    private static void Press(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, PhysicalKey.None, null);
        window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static string Name(Control control) => ControlAutomationPeer.CreatePeerForElement(control).GetName();

    public static TheoryData<string> Windows() => [.. ViewTests.Names];

    [Theory]
    [MemberData(nameof(Windows))]
    public async Task Tab_goes_through_the_whole_window_from_top_to_bottom(string name) => Assert.Empty(await Ui.Run(Ui.App, async () =>
    {
        var owner = new Window();
        owner.Show();
        var window = await ViewTests.Open(name, owner, "en");
        if (window.DataContext is MainViewModel main) main.Status.SetStatusReady();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        if (owner.OwnedWindows.Count > 0) Assert.NotNull(window.FocusManager!.GetFocusedElement()); // shown as a dialog, as in the app

        List<Control> reached = [];
        window.FocusManager!.Focus(null);
        for (Press(window, Key.Tab); window.FocusManager.GetFocusedElement() is Control now && !reached.Contains(now); Press(window, Key.Tab)) reached.Add(now);

        // In a list and in the menu the arrow keys go on; the parts of a file row have keys of their own.
        var missed = window.GetVisualDescendants().OfType<Control>()
            .Where(c => c.Focusable && c.TemplatedParent == null && c.IsEffectivelyVisible && c.IsEffectivelyEnabled && !reached.Contains(c))
            .Where(c => c is not (Window or MenuItem) && c.FindAncestorOfType<ListBoxItem>(includeSelf: true) == null);
        Assert.Empty(missed.Select(c => $"{c.GetType().Name} {Name(c)}"));

        if (window is not MainWindow)
        {
            var bottom = reached.Select(c => c.GetVisualAncestors().OfType<Border>().Any(b => b.Classes.Contains("band") && b.Classes.Contains("bottom"))).ToList();
            Assert.Equal(bottom.Order(), bottom); // the buttons at the bottom come last
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); // closed before the key is up
            Assert.False(window.IsVisible);
        }
        window.Close();
        owner.Close();
    }));

    [Fact]
    public Task Rows_say_what_they_are() => Ui.Run(Ui.App, async () =>
    {
        var main = await ViewTests.Open("MainWindow", new Window(), "en");
        main.UpdateLayout();
        Assert.Equal("Pending.bat, Pending", Name(main.GetVisualDescendants().OfType<ListBoxItem>().First()));
        main.Close();
        var winget = await ViewTests.Open("WingetWindow", new Window(), "en");
        winget.UpdateLayout();
        Assert.Equal("7-Zip", Name(winget.GetVisualDescendants().OfType<ListBoxItem>().First()));
        winget.Close();
    });

    [Fact]
    public Task The_file_list_works_with_the_keyboard() => ProjectTests.InWindow((window, vm) =>
    {
        L.Use("en");
        var dir = TestHome.NewDir();
        vm.FileList.AddFilesWithValidation([.. new[] { "a.bat", "b.bat", "c.bat" }.Select(n => TestHome.File(dir, n))]);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var list = window.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "FileListBox");
        string Order() => string.Concat(vm.FileList.Items.Select(i => i.FileName[0]));
        string? Focused() => window.FocusManager!.GetFocusedElement() is ListBoxItem { DataContext: FileItemViewModel row } ? row.FileName : null;

        list.ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
        list.SelectedIndex = 0;
        Press(window, Key.Up, RawInputModifiers.Alt); // the first one stays
        Assert.Equal(("abc", "a.bat"), (Order(), Focused()));
        Press(window, Key.Down, RawInputModifiers.Alt);
        Press(window, Key.Down, RawInputModifiers.Alt);
        Press(window, Key.Down, RawInputModifiers.Alt); // the last one too
        Assert.Equal(("bca", "a.bat"), (Order(), Focused()));
        Assert.Equal([0, 1, 2], vm.FileList.Items.Select(i => i.InstallOrder));
        Press(window, Key.Up, RawInputModifiers.Alt);
        Assert.Equal(("bac", "a.bat"), (Order(), Focused()));

        Press(window, Key.F2);
        window.KeyTextInput("/S");
        Press(window, Key.Delete); // edits the text, not the list
        Press(window, Key.Enter);
        Assert.Equal("/S", vm.FileList.Items[1].CustomArgs);
        Assert.Equal(("bac", "a.bat"), (Order(), Focused()));

        Press(window, Key.Delete);
        Assert.Equal(("bc", "c.bat"), (Order(), Focused()));
        Press(window, Key.Delete);
        Assert.Equal(("b", "b.bat"), (Order(), Focused()));
        Press(window, Key.Delete);
        Assert.Equal("", Order());
        return Task.CompletedTask;
    });
}
