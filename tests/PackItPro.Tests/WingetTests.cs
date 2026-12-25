using PackItPro.Models;
using PackItPro.Services;
using PackItPro.ViewModels;
using PackItPro.ViewModels.CommandHandlers;
using PackItPro.Views;

namespace PackItPro.Tests;

/// <summary>Reads what winget 1.30 really printed and wrote. No test starts winget or goes online.</summary>
public class WingetTests
{
    internal const string EnglishTable =
        "\r   - \r   \\ \r                                        \r" +
        "Name                               Id                        Version         Match\r\n" +
        "--------------------------------------------------------------------------------------\r\n" +
        "7-Zip                              7zip.7zip                 26.06           Moniker: 7zip\r\n" +
        "Advanced Archive Password Recovery Elcomsoft.ArchivePassword 4.66.266.6965   Tag: 7zip\r\n" +
        "7-Zip ZS                           mcmilk.7zip-zstd          26.02-v1.5.7-R2 Tag: 7zip\r\n" +
        "<additional entries truncated due to result limit>\r\n";

    internal static WingetClient Client(int code, string output, List<string>? seen = null) =>
        new((args, _) => { seen?.Add(string.Join('|', args)); return Task.FromResult((code, output)); });

    [Fact]
    public void The_table_is_read_in_any_language()
    {
        WingetApp[] expected = [new("7zip.7zip", "7-Zip", "26.06"), new("Elcomsoft.ArchivePassword", "Advanced Archive Password Recovery", "4.66.266.6965"), new("mcmilk.7zip-zstd", "7-Zip ZS", "26.02-v1.5.7-R2")];
        Assert.Equal(expected, WingetClient.ParseSearch(EnglishTable));
        Assert.Equal(expected, WingetClient.ParseSearch(EnglishTable.Replace("Name  ", "Имя   ").Replace("Id  ", "ИД  ").Replace("Version", "Версия ")));
        Assert.Equal([new("7zip.7zip", "7-Zip", "26.06")], WingetClient.ParseSearch("Name  Id        Version\n-----------------------\n7-Zip 7zip.7zip 26.06\n"));
        Assert.Empty(WingetClient.ParseSearch("No package found matching input criteria."));
    }

    [Fact]
    public void Chinese_names_never_lead_to_a_wrong_id()
    {
        var table = "Name       Id            Version Match\n-------------------------------------\n" +
            "网易云音乐 NetEase.Music 3.1.0   Tag: x\n" + // each sign is two columns wide
            "wrong place here  a.b 1.2.3   Tag: x\n" +
            "Plain      Some.App      2.0     Tag: x\n";
        Assert.Equal([new("NetEase.Music", "网易云音乐", "3.1.0"), new("Some.App", "Plain", "2.0")], WingetClient.ParseSearch(table));
    }

    [Fact]
    public async Task A_search_text_is_never_an_option()
    {
        List<string> seen = [];
        await Client(0, EnglishTable, seen).SearchAsync(" --manifest x", exactId: false, default);
        Assert.StartsWith("search|--query|manifest x|", Assert.Single(seen));
        Assert.Empty(await Client(0, EnglishTable, seen).SearchAsync(" -- ", exactId: false, default));
        Assert.Single(seen);
        Assert.Empty(await Client(unchecked((int)0x8A150014), "").SearchAsync("zzz", exactId: false, default)); // nothing found
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Client(unchecked((int)0x8A15000F), "x\r\nThe source is broken\r\n").SearchAsync("zzz", false, default));
        Assert.Contains("8A15000F", ex.Message);
        Assert.Contains("The source is broken", ex.Message);
    }

    [Fact]
    public async Task The_first_use_of_winget_on_a_PC_fetches_its_app_list_and_searches_again()
    {
        List<string> asked = [];
        var client = new WingetClient((args, _) =>
        {
            asked.Add(string.Join(' ', args.Take(2)));
            return Task.FromResult((asked.Count == 1 ? unchecked((int)0x8A15000F) : asked.Count == 2 ? 0 : unchecked((int)0x8A150014), ""));
        });
        Assert.Empty(await client.SearchAsync("zzz", exactId: false, default));
        Assert.Equal(["search --query", "source update", "search --query"], asked);
    }

    private const string Yaml = """
        PackageIdentifier: Some.App
        PackageVersion: 26.06
        License: GNU LGPL
        Installers:
        - Architecture: x64
          InstallerType: wix
          ProductCode: '{23170F69-40C1-2702-2606-000001000000}'
          AppsAndFeaturesEntries:
          - UpgradeCode: '{23170F69-40C1-2702-0000-000004000000}'
          Dependencies:
            PackageDependencies:
            - PackageIdentifier: Microsoft.UI.Xaml.2.8
              MinimumVersion: 8.2306.22001.0
            - PackageIdentifier: Other.One
          ExpectedReturnCodes:
          - InstallerReturnCode: 3010
          InstallerSwitches:
            Silent: /quiet /norestart
            SilentWithProgress: /passive /norestart
            Custom: '/O''K'
        ManifestVersion: 1.28.0
        """;

    [Fact]
    public void The_description_gives_arguments_code_license_and_needs()
    {
        var info = WingetClient.ParseManifest(Yaml);
        Assert.Equal(("Some.App", "26.06", "/quiet /norestart /O'K", "{23170F69-40C1-2702-2606-000001000000}", "GNU LGPL"),
            (info.Id, info.Version, info.SilentArgs, info.ProductCode, info.License));
        Assert.Equal(["Microsoft.UI.Xaml.2.8", "Other.One"], info.Dependencies);
        info = WingetClient.ParseManifest(Yaml.Replace("Silent: /quiet /norestart", "Silent: >-\n      /quiet").Replace("Dependencies:", "X:"));
        Assert.Null(info.SilentArgs);
        Assert.Empty(info.Dependencies);
    }

    /// <summary>Plays winget: writes what a download would, for the wished file type.</summary>
    private static WingetClient Downloads(string extension, List<string>? seen = null, string? yaml = null, int first = 0) => new((args, _) =>
    {
        seen?.Add(string.Join('|', args));
        if (args[0] == "search") return Task.FromResult((0, "Name     Id       Version\n-------------------------\nSome App Some.App 27.0\n"));
        if (first != 0 && args.Contains("--architecture")) return Task.FromResult((first, "no"));
        var folder = args[args.ToList().IndexOf("--download-directory") + 1];
        TestHome.File(folder, "Some App_27.0" + extension, "@exit /b 0");
        TestHome.File(folder, "Some App_27.0.yaml", yaml ?? Yaml.Replace("26.06", "27.0"));
        return Task.FromResult((0, ""));
    });

    [Fact]
    public async Task A_download_leaves_only_the_installer()
    {
        var folder = TestHome.NewDir();
        List<string> seen = [];
        var got = await Downloads(".msi", seen, first: unchecked((int)0x8A150010)).DownloadAsync("Some.App", folder, default);
        Assert.Equal([got.File], Directory.GetFileSystemEntries(folder));
        Assert.Equal(2, seen.Count); // the second try without x64
        Assert.DoesNotContain("--architecture", seen[1]);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Downloads(".zip").DownloadAsync("Some.App", folder, default));
        Assert.Contains(".zip", ex.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Downloads(".msi", seen).DownloadAsync("--manifest", folder, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Client(5, "broken").DownloadAsync("Some.App", folder, default));
        Assert.Equal([got.File], Directory.GetFileSystemEntries(folder));
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public async Task Names_that_begin_with_the_text_come_first()
    {
        var vm = new WingetViewModel(Client(0, EnglishTable), new FileListViewModel(new AppSettings(), [])) { Query = " adv" };
        await vm.SearchAsync();
        Assert.Equal(["Elcomsoft.ArchivePassword", "7zip.7zip", "mcmilk.7zip-zstd"], vm.Results.Select(r => r.Id));
    }

    [Fact]
    public async Task A_downloaded_app_brings_its_arguments_and_origin()
    {
        var files = new FileListViewModel(new AppSettings(), [.. AppConstants.ExecutableExtensions]);
        string longArgs = "/x " + new string('y', 300);
        var vm = new WingetViewModel(Downloads(".bat", yaml: Yaml.Replace("/quiet /norestart", longArgs).Replace("Custom", "Other")), files) { Query = "some" };
        await vm.SearchAsync();
        vm.Selected = Assert.Single(vm.Results);
        await vm.AddAsync();
        var row = Assert.Single(files.Items);
        Assert.Equal(longArgs, row.CustomArgs);
        Assert.Equal(new AppSource("Some.App", "26.06", "{23170F69-40C1-2702-2606-000001000000}"), row.Source);
        Assert.Contains("GNU LGPL", vm.Message);
        Assert.Contains("Other.One", vm.Message);
        await vm.AddAsync();
        Assert.Contains("Already in list", vm.Message); // not twice
    }

    [Fact]
    public Task Newer_installers_replace_the_old_ones_and_keep_the_choices() => ProjectTests.InWindow(async (window, vm) =>
    {
        var dir = TestHome.NewDir();
        vm.FileList.AddFilesWithValidation([TestHome.File(dir, "own.bat"), TestHome.File(dir, "old.bat"), TestHome.File(dir, "last.bat")]);
        var row = vm.FileList.Items[1];
        (row.CustomArgs, row.Options, row.Status, row.Source) = ("/mine", new() { MustWork = true }, FileStatusEnum.Clean, new("Some.App", "26.06", null));
        var handler = new WingetHandler(Downloads(".bat"), vm.FileList, vm.Status, vm.Error, LogService.Instance);

        var check = handler.CheckInstallersAsync();
        var question = await ProjectTests.Question<ConfirmDialog>(window);
        Assert.Contains("26.06 → 27.0", question.MessageText.Text);
        Assert.Contains("2", question.MessageText.Text!.Split('\n')[^1]); // two files did not come from winget
        question.Close(true);
        (await ProjectTests.Question<AlertDialog>(window)).Close();
        await check;
        Assert.Equal(["own.bat", "Some App_27.0.bat", "last.bat"], vm.FileList.Items.Select(i => i.FileName));
        Assert.Equal(("/mine", true, FileStatusEnum.Pending, "27.0"), (row.CustomArgs, row.Options.MustWork, row.Status, row.Source.Version));

        row.Source = new("Some.App", "27.0-beta", null); // cannot be compared, but it is not the one winget has
        check = handler.CheckInstallersAsync();
        question = await ProjectTests.Question<ConfirmDialog>(window);
        Assert.Contains("27.0-beta → 27.0", question.MessageText.Text);
        question.Close(false);
        await check;

        row.Source = new("Some.App", "27.0", null);
        check = handler.CheckInstallersAsync(); // now the newest: only told so
        (await ProjectTests.Question<AlertDialog>(window)).Close();
        await check;
    });
}
