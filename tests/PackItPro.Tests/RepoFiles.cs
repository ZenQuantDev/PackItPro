namespace PackItPro.Tests;

/// <summary>The checked-out repository, for tests that compare files with the code.</summary>
internal static class RepoFiles
{
    public static readonly string Root = FindRoot();

    public static string Read(string path) => File.ReadAllText(Path.Combine(Root, path));

    /// <summary>Files below a folder, without build output.</summary>
    public static IEnumerable<string> Find(string folder, string pattern) =>
        Directory.EnumerateFiles(Path.Combine(Root, folder), pattern, SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(Root, f).Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj" or "publish"));

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "THIRD-PARTY-NOTICES.md"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("The repository folder was not found.");
    }
}
