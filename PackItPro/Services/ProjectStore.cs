// PackItPro/Services/ProjectStore.cs
using PackItPro.Localization;
using PackItPro.Models;
using System;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PackItPro.Services
{
    /// <summary>Reads and writes project files. A project can come from somebody else, so reading never touches the files it names.</summary>
    public static class ProjectStore
    {
        public const string Extension = "packitpro";
        private const long MaxBytes = 1 << 20;

        private static readonly JsonSerializerOptions Json = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // names stay readable; the file is never shown in a browser
            Converters = { new JsonStringEnumConverter() },
        };

        public static void Save(string path, PackageProject project)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
            string Stored(string file) => AppPaths.IsSameOrUnder(file, folder) ? Path.GetRelativePath(folder, file) : file;
            var copy = new PackageProject
            {
                Name = project.Name,
                Title = project.Title,
                WelcomeText = project.WelcomeText,
                Picture = project.Picture == null ? null : Stored(project.Picture),
                RequiresAdmin = project.RequiresAdmin,
                IncludeWingetUpdateScript = project.IncludeWingetUpdateScript,
                CompressionLevel = project.CompressionLevel,
                Shortcuts = project.Shortcuts,
                Files = project.Files.Select(f => new ProjectFile
                {
                    Path = Stored(f.Path),
                    CustomArgs = f.CustomArgs,
                    Options = f.Options,
                    Source = f.Source,
                }).ToList(),
            };
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(copy, Json));
            File.Move(temp, path, overwrite: true); // a crash never leaves half a project
        }

        /// <exception cref="InvalidDataException">Not a project, a damaged one, or one from a newer PackItPro. The message is for the user.</exception>
        public static PackageProject Load(string path)
        {
            if (new FileInfo(path).Length > MaxBytes) throw new InvalidDataException(L.T("This is not a PackItPro project."));
            PackageProject? project;
            try { project = JsonSerializer.Deserialize<PackageProject>(File.ReadAllText(path), Json); }
            catch (JsonException ex) { throw new InvalidDataException(L.T("This is not a PackItPro project."), ex); }

            if (project is { Format: > PackageProject.CurrentFormat })
                throw new InvalidDataException(L.T("This project was saved by a newer PackItPro. Update PackItPro to open it."));
            if (project is not { Format: PackageProject.CurrentFormat, Files: not null, Shortcuts: not null }
                || project.Files.Any(f => string.IsNullOrWhiteSpace(f?.Path)) || project.Shortcuts.Contains(null!))
                throw new InvalidDataException(L.T("This is not a PackItPro project."));

            string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
            try
            {
                foreach (var file in project.Files) file.Path = Path.GetFullPath(Path.Combine(folder, file.Path));
                project.Picture = string.IsNullOrWhiteSpace(project.Picture) ? null : Path.GetFullPath(Path.Combine(folder, project.Picture));
            }
            catch (ArgumentException ex) { throw new InvalidDataException(L.T("This is not a PackItPro project."), ex); }
            // A file edited by hand can say null where the program never does.
            project.Name ??= "";
            foreach (var file in project.Files.Where(f => f.Source is { WingetId: null } or { Version: null })) file.Source = null;
            project.Shortcuts.ForEach(s => (s.Name, s.TargetPath) = (s.Name ?? "", s.TargetPath ?? ""));
            project.CompressionLevel = Math.Clamp(project.CompressionLevel, 0, 3);
            return project;
        }
    }
}
