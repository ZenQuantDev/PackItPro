using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using PackItPro.Services;

namespace PackItPro.Tests;

/// <summary>Things the documents and workflows say about the code, compared with the code.</summary>
public class DocsTruthTests
{
    private static string Property(string project, string name) => XDocument.Load(Path.Combine(RepoFiles.Root, project)).Descendants(name).First().Value;

    [Fact]
    public void The_changelog_starts_with_the_versions_of_the_projects()
    {
        var newest = Regex.Match(RepoFiles.Read("CHANGELOG.md").ReplaceLineEndings("\n"), @"^## .*?(?=^## )", RegexOptions.Multiline | RegexOptions.Singleline).Value;
        Assert.StartsWith("## v" + Property("PackItPro/PackItPro.csproj", "Version"), newest); // release.yml takes the notes from here
        Assert.Contains("v" + Property("StubInstaller/StubInstaller.csproj", "Version"), newest);
    }

    /// <summary>A forgotten build.ps1: the packages would carry an old installer.</summary>
    [Fact]
    public void The_embedded_installer_has_the_version_of_its_project() =>
        Assert.StartsWith(Property("StubInstaller/StubInstaller.csproj", "Version"),
            FileVersionInfo.GetVersionInfo(Path.Combine(RepoFiles.Root, "PackItPro", "Resources", "StubInstaller.exe")).ProductVersion);

    [Fact]
    public void The_privacy_page_names_every_server_in_the_code()
    {
        var code = RepoFiles.Find("PackItPro", "*.cs").Concat(RepoFiles.Find("StubInstaller", "*.cs"))
            .SelectMany(File.ReadLines).Where(line => !line.TrimStart().StartsWith("//"));
        var hosts = code.SelectMany(line => Regex.Matches(line, @"https://([\w.-]+)").Select(m => m.Groups[1].Value)).Distinct().ToList();
        Assert.Contains("api.github.com", hosts);
        var page = RepoFiles.Read("PRIVACY.md");
        Assert.All(hosts, host => Assert.Contains($"`{host}`", page));
    }

    [Fact]
    public void Links_between_the_documents_work()
    {
        var pages = Directory.GetFiles(RepoFiles.Root, "*.md").Concat(RepoFiles.Find("docs", "*.md")).Concat(RepoFiles.Find(".github", "*.md"));
        var broken = pages.SelectMany(page => Regex.Matches(File.ReadAllText(page), @"\]\(([^)#\s]+)[^)]*\)|(?:src|href)=""([^""#]+)")
            .Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Where(link => !Regex.IsMatch(link, "^[a-z]+:"))
            .Where(link => !Path.Exists(Path.Combine(Path.GetDirectoryName(page)!, Uri.UnescapeDataString(link))))
            .Select(link => $"{Path.GetFileName(page)}: {link}"));
        Assert.Empty(broken);
    }

    [Fact]
    public void Dependabot_and_the_solution_know_every_project()
    {
        var projects = RepoFiles.Find("", "*.csproj").Select(p => Path.GetRelativePath(RepoFiles.Root, p)).ToList();
        Assert.True(projects.Count >= 4);
        string dependabot = RepoFiles.Read(".github/dependabot.yml"), solution = RepoFiles.Read("PackItPro/PackItPro.sln");
        Assert.All(projects, p => Assert.Contains($"\"/{Path.GetDirectoryName(p)!.Replace('\\', '/')}\"", dependabot));
        Assert.All(projects, p => Assert.Contains(Path.GetFileName(p), solution));
    }

    /// <summary>Misspelled there, the portable version would write into the user profile of every PC it visits.</summary>
    [Fact]
    public void The_portable_launcher_sets_what_the_app_reads()
    {
        const string app = "packaging/portableapps/PackItProPortable/App/AppInfo/";
        string launcher = RepoFiles.Read(app + "Launcher/PackItProPortable.ini"), info = RepoFiles.Read(app + "appinfo.ini");
        Assert.Contains(AppPaths.HomeVariable + @"=%PAL:DataDir%\settings", launcher);
        Assert.Contains(AppPaths.PortableVariable + "=1", launcher);
        Assert.Contains("AppID=PackItProPortable", info);      // the launcher looks for <AppID>.ini
        Assert.DoesNotContain("[Version]", info);              // build.ps1 there takes it from the .exe
    }

    [Fact]
    public void The_release_has_the_files_the_updater_looks_for()
    {
        var names = Regex.Matches(RepoFiles.Read("PackItPro/Services/UpdateService.cs"), @"const string \w+Name = ""([^""]+\.\w+)""").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(3, names.Count);
        Assert.All(names, name => Assert.Contains(name, RepoFiles.Read("build-release.ps1")));
        Assert.Contains("./build-release.ps1", RepoFiles.Read(".github/workflows/release.yml"));
    }
}
