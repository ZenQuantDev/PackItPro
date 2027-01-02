// PackItPro/ViewModels/CommandHandlers/ProjectHandler.cs
using PackItPro.Localization;
using PackItPro.Models;
using PackItPro.Services;
using PackItPro.Views;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace PackItPro.ViewModels.CommandHandlers
{
    /// <summary>Saves the list and the options of a package as a project file, and opens one again.</summary>
    public class ProjectHandler : CommandHandlerBase
    {
        private readonly FileListViewModel _files;
        private readonly SettingsViewModel _settings;
        private readonly ShortcutListViewModel _shortcuts;
        private readonly StatusViewModel _status;
        private readonly ErrorViewModel _error;
        private readonly ILogService _log;

        public ICommand OpenCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand SaveAsCommand { get; }

        /// <summary>The open project. Null too after opening one that lost installers: saving then asks for a name and cannot drop them for good.</summary>
        public string? CurrentPath { get; private set; }
        public event EventHandler? CurrentPathChanged;

        public ProjectHandler(FileListViewModel files, SettingsViewModel settings, ShortcutListViewModel shortcuts,
            StatusViewModel status, ErrorViewModel error, ILogService log)
        {
            (_files, _settings, _shortcuts, _status, _error, _log) = (files, settings, shortcuts, status, error, log);
            OpenCommand = new AsyncRelayCommand(_ => PickAndOpenAsync(), _ => !_status.IsBusy);
            SaveCommand = new AsyncRelayCommand(_ => SaveAsync(askForPath: false));
            SaveAsCommand = new AsyncRelayCommand(_ => SaveAsync(askForPath: true));
        }

        // ── Open ──────────────────────────────────────────────────────────────

        private async Task PickAndOpenAsync()
        {
            var picked = await Dialogs.OpenFilesAsync(L.T("Open Project"), multiple: false, startFolder: null, ProjectType);
            if (picked.Length > 0) await OpenAsync(picked[0]);
        }

        internal async Task OpenAsync(string path)
        {
            PackageProject project;
            string hash;
            try
            {
                project = ProjectStore.Load(path);
                hash = FileHasher.ComputeFileHashString(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                _log.Warning($"Project not opened: {ex.Message}");
                _error.ShowError(L.T("Could not open the project.\n\n{0}", ex.Message));
                return;
            }

            // Before anything looks at the files: a path like \\server\share already contacts that server.
            if (!_settings.SettingsModel.KnownProjects.Contains(hash) && Remarkable(project) is { Count: > 0 } remarks
                && !await ProjectReviewWindow.ShowAsync(Path.GetFileName(path), remarks)) return;

            if (_files.HasFiles && !await ConfirmDialog.ShowAsync(Dialogs.Owner, L.T("Open Project"),
                    L.T("The files in the list now are replaced by those of the project."),
                    confirmLabel: L.T("Open"), cancelLabel: L.T("Cancel"))) return;

            _files.ClearAll();
            _files.ForgetRemoved();
            _files.AddFilesWithValidation(project.Files.Select(f => f.Path).ToArray(), out var result);
            foreach (var item in _files.Items)
            {
                var saved = project.Files.First(f => string.Equals(f.Path, item.FilePath, StringComparison.OrdinalIgnoreCase));
                item.CustomArgs = saved.CustomArgs ?? "";
                item.Options = saved.Options ?? AppOptions.None;
                item.Source = saved.Source;
            }
            _shortcuts.Load(project.Shortcuts);
            _settings.OutputFileName = project.Name;
            _settings.PackageTitle = project.Title ?? "";
            _settings.WelcomeText = project.WelcomeText ?? "";
            string? lost = UsePicture(project.Picture);
            _settings.RequiresAdmin = project.RequiresAdmin;
            _settings.IncludeWingetUpdateScript = project.IncludeWingetUpdateScript;
            _settings.CompressionLevel = project.CompressionLevel;

            Remember(hash);
            SetCurrent(result.SkippedCount == 0 && lost == null ? path : null);
            _status.SetStatusReady(); // no longer about the package made before
            _log.Info($"Project opened: {path}, {result.SuccessCount} file(s), {result.SkippedCount} left out");
            if (result.SkippedCount > 0 || lost != null)
                await FileAddResultWindow.ShowAsync(Dialogs.Owner, result.SuccessCount, result.SkippedCount + (lost == null ? 0 : 1), lost == null ? result.SkipReasons : [.. result.SkipReasons, lost]);
        }

        /// <summary>Returns the message when the picture cannot be read any more.</summary>
        private string? UsePicture(string? path)
        {
            _settings.UsePicture(null); // not the one of the package before
            try { _settings.UsePicture(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                _log.Warning($"Picture of the project not used: {ex.Message}");
                return L.T("The picture {0} cannot be read.", Path.GetFileName(path));
            }
            return null;
        }

        /// <summary>What a stranger could use to do harm: own arguments, shortcuts and files on other computers.</summary>
        internal static List<string> Remarkable(PackageProject project) =>
        [
            .. project.Files.Select(f => f.Path).Append(project.Picture ?? "").Where(p => p.StartsWith(@"\\")).Select(p => L.T("File on another computer: {0}", p)),
            .. project.Files.Where(f => !string.IsNullOrWhiteSpace(f.CustomArgs)).Select(f => L.T("{0} runs with: {1}", Path.GetFileName(f.Path), f.CustomArgs)),
            .. project.Shortcuts.Select(s => L.T("Shortcut '{0}' starts: {1}", s.Name, $"{s.TargetPath} {s.Arguments}".Trim())),
        ];

        // ── Save ──────────────────────────────────────────────────────────────

        internal async Task SaveAsync(bool askForPath)
        {
            string? path = CurrentPath;
            if (askForPath || path == null)
                path = await Dialogs.SaveFileAsync(L.T("Save Project"),
                    path == null ? _settings.OutputFileName : Path.GetFileNameWithoutExtension(path), ProjectStore.Extension,
                    path == null ? _settings.OutputLocation : Path.GetDirectoryName(path), ProjectType);
            if (path == null) return;

            try
            {
                ProjectStore.Save(path, new PackageProject
                {
                    Name = _settings.OutputFileName,
                    Title = NullIfEmpty(_settings.PackageTitle),
                    WelcomeText = NullIfEmpty(_settings.WelcomeText),
                    Picture = _settings.PicturePath,
                    RequiresAdmin = _settings.RequiresAdmin,
                    IncludeWingetUpdateScript = _settings.IncludeWingetUpdateScript,
                    CompressionLevel = _settings.CompressionLevel,
                    Shortcuts = _shortcuts.ToModelList(),
                    Files = _files.Items.Select(f => new ProjectFile
                    {
                        Path = f.FilePath,
                        CustomArgs = NullIfEmpty(f.CustomArgs),
                        Options = f.HasOptions ? f.Options : null,
                        Source = f.Source,
                    }).ToList(),
                });
                Remember(FileHasher.ComputeFileHashString(path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log.Error("The project could not be saved", ex);
                _error.ShowError(L.T("Could not save the project.\n\n{0}", ex.Message));
                return;
            }
            SetCurrent(path);
            _log.Info($"Project saved: {path}");
            if (!_status.IsBusy) _status.SetStatusSuccess(L.T("Project saved — {0}", Path.GetFileName(path)));
        }

        private static Avalonia.Platform.Storage.FilePickerFileType ProjectType =>
            Dialogs.FileType(L.T("PackItPro Project"), "*." + ProjectStore.Extension);

        private static string? NullIfEmpty(string text) => string.IsNullOrWhiteSpace(text) ? null : text;

        private void Remember(string hash)
        {
            _settings.SettingsModel.AddKnownProject(hash);
            _settings.SaveSettings();
        }

        private void SetCurrent(string? path)
        {
            CurrentPath = path;
            CurrentPathChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
