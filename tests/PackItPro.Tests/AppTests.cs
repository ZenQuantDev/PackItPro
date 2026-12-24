using PackItPro.Models;
using PackItPro.Services;
using PackItPro.ViewModels;

namespace PackItPro.Tests;

public class AppTests
{
    private static FileListViewModel NewList(int max = 20) =>
        new(new AppSettings { MaxFilesInList = max }, new HashSet<string>(AppConstants.ExecutableExtensions, StringComparer.OrdinalIgnoreCase));

    [Fact]
    public void Every_file_that_is_left_out_has_a_reason()
    {
        string one = TestHome.NewDir(), two = TestHome.NewDir();
        var a = TestHome.File(one, "a.bat");
        var list = NewList(max: 2);
        list.AddFilesWithValidation(
            [a, a, TestHome.File(two, "A.BAT"), TestHome.File(one, "b.msix"), TestHome.File(one, "c.bat"), TestHome.File(one, "d.zip"), Path.Combine(one, "gone.exe")],
            out var result);

        Assert.Equal(["a.bat", "b.msix"], list.Items.Select(i => i.FileName));
        Assert.Equal((2, 5, 5), (result.SuccessCount, result.SkippedCount, result.SkipReasons.Count));
        Assert.Contains(result.SkipReasons, r => r.Contains("limit") && r.Contains("c.bat"));
    }

    [Fact]
    public void Order_numbers_and_counts_follow_the_list()
    {
        var dir = TestHome.NewDir();
        var list = NewList();
        list.AddFilesWithValidation([TestHome.File(dir, "a.bat"), TestHome.File(dir, "b.bat"), TestHome.File(dir, "c.bat")]);
        list.Items[0].RemoveCommand!.Execute(null);
        Assert.Equal([0, 1], list.Items.Select(i => i.InstallOrder));

        List<string?> changed = [];
        list.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        list.Items[0].Status = FileStatusEnum.Clean;
        Assert.Equal(1, list.CleanCount);
        Assert.Contains(nameof(list.CleanCount), changed);

        File.Delete(list.Items[1].FilePath);
        list.SortBy("Size"); // a deleted file must not break it
    }

    [Fact]
    public async Task Settings_survive_a_restart()
    {
        var path = Path.Combine(TestHome.NewDir(), "settings.json");
        var settings = new SettingsViewModel(path) { MaxFilesInList = 35, RequiresAdmin = true, CompressionLevel = 3 };
        settings.SaveSettings();

        var loaded = new SettingsViewModel(path);
        List<string?> changed = [];
        loaded.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        await loaded.LoadSettingsAsync();
        Assert.Equal((35, true, 3), (loaded.MaxFilesInList, loaded.RequiresAdmin, loaded.CompressionLevel));
        Assert.Contains("", changed); // the open window has to show them
    }

    [Fact]
    public void Checksums_are_found_by_exact_name()
    {
        const string sums = "aa11  PackItPro.exe\r\nbb22 *StubInstaller.exe\n";
        Assert.Equal("aa11", UpdateService.FindChecksum(sums, "PackItPro.exe"));
        Assert.Equal("bb22", UpdateService.FindChecksum(sums, "StubInstaller.exe"));
        Assert.Null(UpdateService.FindChecksum(sums, "Installer.exe"));
    }

    [Fact]
    public async Task A_new_error_from_a_retry_stays_visible()
    {
        var error = new ErrorViewModel();
        error.ShowErrorAsync("first", () => { error.ShowError("second"); return Task.CompletedTask; });
        error.RetryCommand.Execute(null);
        await Task.Yield();
        Assert.Equal((true, "second"), (error.IsErrorVisible, error.ErrorMessage));
    }
}
