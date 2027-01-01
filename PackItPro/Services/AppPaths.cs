// PackItPro/Services/AppPaths.cs
using System;
using System.IO;
using System.Linq;

namespace PackItPro.Services
{
    /// <summary>Where the app keeps its data. PACKITPRO_HOME (or --home) moves all of it to one other folder.</summary>
    internal static class AppPaths
    {
        public const string HomeVariable = "PACKITPRO_HOME";

        /// <summary>Set to 1 by the PortableApps.com launcher (packaging/portableapps), together with <see cref="HomeVariable"/>.</summary>
        public const string PortableVariable = "PACKITPRO_PORTABLE";

        /// <summary>The folders with the user's real settings, key and themes.</summary>
        public static readonly string[] RealDataDirs =
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PackItPro"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PackItPro"),
        ];

        private static readonly string? Home =
            Environment.GetEnvironmentVariable(HomeVariable) is { } home && !string.IsNullOrWhiteSpace(home)
                ? Path.GetFullPath(home) : null;

        public static string DataDir => Home ?? RealDataDirs[0];
        public static string ThemesDir => Path.Combine(Home ?? RealDataDirs[1], "Themes");

        /// <summary>True when the app runs from a USB stick or a synced folder: its data is real and moves between PCs.</summary>
        public static bool IsPortable { get; } = IsPortableHome(Home, Environment.GetEnvironmentVariable(PortableVariable));

        /// <summary>True when the app runs on a throwaway folder: deleting is allowed for dev tools.</summary>
        public static bool IsScratch => !IsPortable && IsScratchPath(Home);

        /// <summary>Portable or scratch: no toasts (Windows registers them), no update check at the start, nothing outside the data folder.</summary>
        public static bool KeepsToDataDir => IsPortable || IsScratch;

        /// <summary>The command that updates PackItPro when winget or Scoop installed it, otherwise null. Its own updater keeps quiet then.</summary>
        public static string? UpdateCommand { get; } = UpdateCommandFor(Environment.ProcessPath);

        internal static string? UpdateCommandFor(string? exe)
        {
            if (Path.GetDirectoryName(exe) is not { } dir) return null;
            // winget starts it from Packages\<id>_<source>, or through a link in Links
            if (new[] { @"\WinGet\Packages\", @"\WinGet\Links\" }.Any(part => exe!.Contains(part, StringComparison.OrdinalIgnoreCase)))
                return "winget upgrade ZenQuantDev.PackItPro";
            // Scoop leaves these next to every app; older versions of it without "scoop-" in the names
            bool scoop = new[] { "scoop-", "" }.Any(p => File.Exists(Path.Combine(dir, p + "install.json")) && File.Exists(Path.Combine(dir, p + "manifest.json")));
            return scoop ? "scoop update packitpro" : null;
        }

        internal static bool IsPortableHome(string? home, string? flag) => flag == "1" && !string.IsNullOrWhiteSpace(home);

        public static bool IsScratchPath(string? home) =>
            !string.IsNullOrWhiteSpace(home) && !RealDataDirs.Any(real => IsSameOrUnder(home, real));

        public static bool IsSameOrUnder(string path, string dir)
        {
            static string Full(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p)) + Path.DirectorySeparatorChar;
            return Full(path).StartsWith(Full(dir), StringComparison.OrdinalIgnoreCase);
        }
    }
}
