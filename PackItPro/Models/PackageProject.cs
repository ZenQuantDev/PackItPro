// PackItPro/Models/PackageProject.cs
using System.Collections.Generic;

namespace PackItPro.Models
{
    /// <summary>What the packager decided for one app. Without any choice nothing is written into the package.</summary>
    public record AppOptions
    {
        /// <summary>Starts unticked in the package window.</summary>
        public bool Optional { get; init; }

        /// <summary>When it fails, the apps after it are not installed.</summary>
        public bool MustWork { get; init; }

        /// <summary>Shown under the name in the package window.</summary>
        public string? Note { get; init; }

        /// <summary>The app is only for PCs with this processor.</summary>
        public Processor? OnlyFor { get; init; }

        public bool NeedsWindows11 { get; init; }

        /// <summary>The heading above the app in the package window.</summary>
        public string? Group { get; init; }

        public static readonly AppOptions None = new();
    }

    public enum Processor { X64, Arm64 }

    /// <summary>Where an installer came from: winget's id of the app, its version, and how Windows lists it once installed.</summary>
    public record AppSource(string WingetId, string Version, string? ProductCode);

    /// <summary>A saved package (.packitpro): the list and the options, but not the installers themselves.</summary>
    public class PackageProject
    {
        public const int CurrentFormat = 1;

        public int Format { get; set; } = CurrentFormat;
        public string Name { get; set; } = "";
        public string? Title { get; set; }
        public string? WelcomeText { get; set; }
        /// <summary>The path of the picture; in the file relative like that of an installer.</summary>
        public string? Picture { get; set; }
        public bool RequiresAdmin { get; set; }
        public bool IncludeWingetUpdateScript { get; set; }
        public int CompressionLevel { get; set; } = 1;
        public List<ProjectFile> Files { get; set; } = [];
        public List<ShortcutEntry> Shortcuts { get; set; } = [];
    }

    public class ProjectFile
    {
        /// <summary>In the file: relative when the installer lies next to or below the project.</summary>
        public string Path { get; set; } = "";
        public string? CustomArgs { get; set; }
        public AppOptions? Options { get; set; }
        public AppSource? Source { get; set; }
    }
}
