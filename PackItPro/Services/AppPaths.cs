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

        /// <summary>True when the app runs on a throwaway folder: no toasts, no update check, deleting is allowed for dev tools.</summary>
        public static bool IsScratch => IsScratchPath(Home);

        public static bool IsScratchPath(string? home) =>
            !string.IsNullOrWhiteSpace(home) && !RealDataDirs.Any(real => IsSameOrUnder(home, real));

        public static bool IsSameOrUnder(string path, string dir)
        {
            static string Full(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p)) + Path.DirectorySeparatorChar;
            return Full(path).StartsWith(Full(dir), StringComparison.OrdinalIgnoreCase);
        }
    }
}
