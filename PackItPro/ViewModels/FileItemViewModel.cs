// PackItPro/ViewModels/FileItemViewModel.cs
// CHANGE: Notes -> CustomArgs
// The "Notes" field was informational only. CustomArgs lets the user override
// the auto-detected silent arguments per file. The stub uses these in preference
// to the auto-detected ones when present.
using PackItPro.Localization;
using Avalonia.Media.Imaging;
using Material.Icons;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using PackItPro.Models;
using PackItPro.Services;
using System.Threading.Tasks;

namespace PackItPro.ViewModels
{
    public class FileItemViewModel : INotifyPropertyChanged
    {
        private static readonly Dictionary<string, MaterialIconKind> Icons =
            new(System.StringComparer.OrdinalIgnoreCase)
            {
                [".exe"] = MaterialIconKind.ApplicationCogOutline,
                [".msi"] = MaterialIconKind.PackageVariantClosed,
                [".msp"] = MaterialIconKind.PackageUp,
                [".dll"] = MaterialIconKind.PuzzleOutline,
                [".bat"] = MaterialIconKind.ScriptTextOutline,
                [".cmd"] = MaterialIconKind.ScriptTextOutline,
                [".ps1"] = MaterialIconKind.Powershell,
                [".vbs"] = MaterialIconKind.ScriptTextOutline,
                [".jar"] = MaterialIconKind.LanguageJava,
                [".zip"] = MaterialIconKind.ZipBoxOutline,
                [".7z"] = MaterialIconKind.ZipBoxOutline,
                [".rar"] = MaterialIconKind.ZipBoxOutline,
                [".msix"] = MaterialIconKind.PackageVariantClosed,
                [".appx"] = MaterialIconKind.PackageVariantClosed,
            };

        // ── Backing fields ────────────────────────────────────────────────────

        private string _fileName = "";
        private string _filePath = "";
        private string _size = "";
        private FileStatusEnum _status = FileStatusEnum.Pending;
        private int _positives;
        private int _totalScans;
        private int _installOrder;
        private bool _isTrustedFalsePositive;

        /// <summary>
        /// Optional custom silent install arguments entered by the user.
        /// When non-empty, these are passed to the stub instead of the
        /// auto-detected defaults (e.g. "/S /D=C:\MyApp" for NSIS).
        /// Stored in the manifest's <c>customArgs</c> field.
        /// </summary>
        private string _customArgs = "";

        // ── Core properties ───────────────────────────────────────────────────

        public string FileName
        {
            get => _fileName;
            set { _fileName = value; OnPropertyChanged(); OnPropertyChanged(nameof(DisplayName)); }
        }

        public string FilePath
        {
            get => _filePath;
            set
            {
                _filePath = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FileTypeIcon));
            }
        }

        public string Size
        {
            get => _size;
            set { _size = value; OnPropertyChanged(); }
        }

        public long Bytes { get; set; }

        // ── What the installer says about itself ──────────────────────────────

        private AppInfo _info = AppInfo.None;

        /// <summary>The name of the app; the file name until it is read, or when the file has none.</summary>
        public string DisplayName => _info.Name ?? FileName;

        /// <summary>Version and maker.</summary>
        public string Details => string.Join(" · ", new[] { _info.Version, _info.Publisher }.Where(t => t != null));

        /// <summary>The icon of the app, or null.</summary>
        public Bitmap? Icon { get; private set; }

        public async Task LoadInfoAsync()
        {
            string path = FilePath;
            Show(AppInfo.None);
            var info = await Task.Run(() => AppInfo.Read(path));
            if (path == FilePath) Show(info); // not replaced meanwhile
        }

        private void Show(AppInfo info)
        {
            _info = info;
            Icon = info.IconPng == null ? null : new Bitmap(new MemoryStream(info.IconPng));
            OnPropertyChanged(nameof(DisplayName));
            OnPropertyChanged(nameof(Details));
            OnPropertyChanged(nameof(Icon));
        }

        private int? _packProgress;

        /// <summary>Percent of this file that is in the package; null when nothing is being packed.</summary>
        public int? PackProgress
        {
            get => _packProgress;
            set { _packProgress = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsPacked)); }
        }

        public bool IsPacked => PackProgress == 100;

        public FileStatusEnum Status
        {
            get => _status;
            set
            {
                _status = value;
                if (value is FileStatusEnum.Pending or FileStatusEnum.ScanFailed) Positives = TotalScans = 0; // those of an earlier scan
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusDisplay));
            }
        }

        public int Positives
        {
            get => _positives;
            set { _positives = value; OnPropertyChanged(); }
        }

        public int TotalScans
        {
            get => _totalScans;
            set { _totalScans = value; OnPropertyChanged(); }
        }

        /// <summary>SHA-256 of the content that VirusTotal checked.</summary>
        public string? ScannedHash { get; set; }

        public int InstallOrder
        {
            get => _installOrder;
            set { _installOrder = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// User-supplied custom silent arguments for this installer.
        /// Overrides auto-detected args when non-empty.
        /// Example: "/S /D=%ProgramFiles%\MyApp" for NSIS.
        /// Editable inline in the file list Args column.
        /// </summary>
        public string CustomArgs
        {
            get => _customArgs;
            set
            {
                _customArgs = value ?? "";
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasCustomArgs));
            }
        }

        private AppOptions _options = AppOptions.None;

        /// <summary>The choices of the "App options" window.</summary>
        public AppOptions Options
        {
            get => _options;
            set
            {
                _options = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasOptions));
                OnPropertyChanged(nameof(OptionsText));
            }
        }

        public bool HasOptions => Options != AppOptions.None;

        /// <summary>The tooltip of the options button.</summary>
        public string OptionsText => string.Join("\n", new[]
        {
            L.T("App options…"),
            Options.Optional ? L.T("Optional: starts unticked") : null,
            Options.MustWork ? L.T("Must work: if it fails, the rest is not installed") : null,
            Options.OnlyFor switch { Processor.X64 => L.T("Only for x64 PCs"), Processor.Arm64 => L.T("Only for ARM64 PCs"), _ => null },
            Options.NeedsWindows11 ? L.T("Needs Windows 11") : null,
            Options.Group == null ? null : L.T("Group: {0}", Options.Group),
            Options.Note,
        }.Where(t => !string.IsNullOrEmpty(t)));

        /// <summary>Set for installers that came from winget.</summary>
        public AppSource? Source { get; set; }

        /// <summary>True when the user has provided custom args for this file.</summary>
        public bool HasCustomArgs => !string.IsNullOrWhiteSpace(_customArgs);

        // ── Trust / false-positive properties ────────────────────────────────

        public bool IsTrustedFalsePositive
        {
            get => _isTrustedFalsePositive;
            set
            {
                _isTrustedFalsePositive = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusDisplay));
                OnPropertyChanged(nameof(TrustTooltip));
            }
        }

        private string? _flaggedBy;

        /// <summary>The well-known engine that found something. Such a file cannot be marked as trusted.</summary>
        public string? FlaggedBy
        {
            get => _flaggedBy;
            set { _flaggedBy = value; OnPropertyChanged(); OnPropertyChanged(nameof(TrustTooltip)); }
        }

        // ── Computed display ──────────────────────────────────────────────────

        public string StatusDisplay
        {
            get
            {
                if (IsTrustedFalsePositive) return L.T("Trusted (FP)");
                return L.T(Status.ToString());
            }
        }

        public string? TrustTooltip
        {
            get
            {
                if (IsTrustedFalsePositive)
                    return L.T("Marked as trusted false positive. Will be included in package.");
                if (FlaggedBy != null)
                    return L.T("Flagged by {0}, a well-known scanner. This file cannot be marked as trusted.", FlaggedBy);
                return null;
            }
        }

        /// <summary>After a change of the language.</summary>
        public void RefreshTexts()
        {
            OnPropertyChanged(nameof(StatusDisplay));
            OnPropertyChanged(nameof(TrustTooltip));
            OnPropertyChanged(nameof(OptionsText));
        }

        public MaterialIconKind FileTypeIcon =>
            Icons.GetValueOrDefault(Path.GetExtension(FilePath ?? "") ?? "", MaterialIconKind.FileOutline);

        public ICommand? RemoveCommand { get; set; }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
