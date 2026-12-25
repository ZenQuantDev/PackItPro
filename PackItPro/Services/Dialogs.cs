// PackItPro/Services/Dialogs.cs
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using PackItPro.Services.DevControl;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace PackItPro.Services
{
    /// <summary>Owner lookup, modal windows and file pickers for code without a window of its own.</summary>
    public static class Dialogs
    {
        private static IClassicDesktopStyleApplicationLifetime? Desktop =>
            Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;

        /// <summary>Tests, which have no desktop lifetime, set their own.</summary>
        public static Window? MainWindow { get => Desktop?.MainWindow ?? field; internal set; }

        /// <summary>The window a new dialog belongs to: the active one, else the main window.</summary>
        public static Window? Owner => Desktop?.Windows.FirstOrDefault(w => w.IsActive) ?? MainWindow;

        public static void Shutdown(int exitCode = 0) => Desktop?.Shutdown(exitCode);

        /// <summary>Shows a window modally. Returns what it passed to Close(result), or default.</summary>
        public static async Task<T?> ShowModalAsync<T>(this Window dialog, Window? owner)
        {
            owner ??= Owner;
            StubInstaller.Core.ScreenFit.FitToScreen(dialog, owner);
            // Something has to have the focus, or a screen reader stays silent: what Enter does anyway, else the way back.
            dialog.Opened += (_, _) =>
            {
                if (dialog.FocusManager?.GetFocusedElement() != null) return;
                var buttons = dialog.GetVisualDescendants().OfType<Button>().ToList();
                (buttons.Find(b => b.IsDefault) ?? buttons.Find(b => b.IsCancel))?.Focus();
            };
            if (owner is { IsVisible: true })
                return await dialog.ShowDialog<T?>(owner);

            // ShowDialog needs a visible owner.
            var closed = new TaskCompletionSource();
            dialog.Closed += (_, _) => closed.TrySetResult();
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            dialog.Show();
            await closed.Task;
            return default;
        }

        // ── File pickers ──────────────────────────────────────────────────────

        public static FilePickerFileType FileType(string name, params string[] patterns) =>
            new(name) { Patterns = patterns };

        /// <summary>Returns the chosen paths; empty when the user cancels.</summary>
        public static async Task<string[]> OpenFilesAsync(
            string title, bool multiple, string? startFolder, params FilePickerFileType[] types)
        {
            if (DevPicker.TryTake(out var picked)) return picked;
            if (Owner is not { } owner) return [];
            var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = title,
                AllowMultiple = multiple,
                FileTypeFilter = types,
                SuggestedStartLocation = await GetFolderAsync(owner, startFolder)
            });
            return files.Select(f => f.TryGetLocalPath()).OfType<string>().ToArray();
        }

        /// <summary>Returns the chosen path, or null when the user cancels.</summary>
        public static async Task<string?> SaveFileAsync(
            string title, string fileName, string extension, string? startFolder, params FilePickerFileType[] types)
        {
            if (DevPicker.TryTake(out var picked)) return picked.FirstOrDefault();
            if (Owner is not { } owner) return null;
            var file = await owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = title,
                SuggestedFileName = fileName,
                DefaultExtension = extension,
                FileTypeChoices = types,
                SuggestedStartLocation = await GetFolderAsync(owner, startFolder)
            });
            return file?.TryGetLocalPath();
        }

        /// <summary>Returns the chosen folder, or null when the user cancels.</summary>
        public static async Task<string?> PickFolderAsync(string title, string? startFolder)
        {
            if (DevPicker.TryTake(out var picked)) return picked.FirstOrDefault();
            if (Owner is not { } owner) return null;
            var folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                SuggestedStartLocation = await GetFolderAsync(owner, startFolder)
            });
            return folders.FirstOrDefault()?.TryGetLocalPath();
        }

        private static async Task<IStorageFolder?> GetFolderAsync(Window owner, string? path) =>
            string.IsNullOrWhiteSpace(path) ? null : await owner.StorageProvider.TryGetFolderFromPathAsync(path);
    }
}
