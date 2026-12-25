using System.Runtime.CompilerServices;

namespace PackItPro.Tests;

/// <summary>Points the app at a throwaway data folder before any test can touch the real one.</summary>
internal static class TestHome
{
    public static readonly string Dir = Path.Combine(Path.GetTempPath(), "packitpro-tests-" + Guid.NewGuid().ToString("N"));

    [ModuleInitializer]
    internal static void Init()
    {
        Directory.CreateDirectory(Dir);
        Environment.SetEnvironmentVariable("PACKITPRO_HOME", Dir);
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(Dir, true); } catch (IOException) { }
        };
    }

    public static string NewDir()
    {
        var dir = Path.Combine(Dir, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static string File(string dir, string name, string content = "@exit /b 0")
    {
        var path = Path.Combine(dir, name);
        System.IO.File.WriteAllText(path, content);
        return path;
    }
}
