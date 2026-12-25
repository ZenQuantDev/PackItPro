using System.Text.Json;
using System.Text.RegularExpressions;

namespace PackItPro.Tests;

public class NoticesTests
{
    private static readonly string Root = RepoFiles.Root;

    /// <summary>Every package that ends up in one of the programs has a row with its version, license text and source.</summary>
    [Theory]
    [InlineData("PackItPro")]
    [InlineData("StubInstaller")]
    public void Third_party_notices_match_the_shipped_packages(string project)
    {
        var rows = File.ReadAllLines(Path.Combine(Root, "THIRD-PARTY-NOTICES.md")).Where(l => l.StartsWith("| "))
            .Select(l => l.Split('|').Select(c => c.Trim()).ToArray()).ToLookup(c => c[1]);
        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, project, "obj", "project.assets.json")));
        var target = assets.RootElement.GetProperty("targets").EnumerateObject().Single(t => t.Name.EndsWith("/win-x64")).Value;
        var shipped = target.EnumerateObject()
            .Where(p => p.Value.GetProperty("type").GetString() == "package" && new[] { "runtime", "native" }.Any(kind =>
                p.Value.TryGetProperty(kind, out var files) && files.EnumerateObject().Any(f => !f.Name.EndsWith("_._"))))
            .Select(p => p.Name.Split('/')).ToList();

        List<string> problems = [];
        foreach (var package in shipped)
        {
            var row = rows[package[0]].FirstOrDefault();
            if (row == null) problems.Add($"{package[0]} {package[1]}: no row");
            else if (row[2] != package[1]) problems.Add($"{package[0]}: the notice says {row[2]}, used is {package[1]}");
            else if (project == "StubInstaller" && row[6] != "both") problems.Add($"{package[0]}: also used in StubInstaller");
        }
        Assert.True(shipped.Count > 15, $"Only {shipped.Count} packages were recognised.");
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void License_files_named_in_the_notices_exist_and_travel_inside_both_programs()
    {
        var files = Regex.Matches(File.ReadAllText(Path.Combine(Root, "THIRD-PARTY-NOTICES.md")), @"\((LICENSES/[^)]+\.txt)\)")
            .Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.NotEmpty(files);
        Assert.All(files, f => Assert.True(File.Exists(Path.Combine(Root, f)), f));

        foreach (var program in new[] { typeof(PackItPro.App).Assembly, typeof(StubInstaller.PackageManifest).Assembly })
        {
            var names = program.GetManifestResourceNames();
            Assert.All(files, f => Assert.Contains(names, n => n.EndsWith(Path.GetFileName(f))));
            Assert.Contains(names, n => n.EndsWith("THIRD-PARTY-NOTICES.md"));
        }
    }
}
