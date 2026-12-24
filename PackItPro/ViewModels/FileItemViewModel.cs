// PackItPro/ViewModels/FileItemViewModel.cs
// CHANGE: Notes -> CustomArgs
// The "Notes" field was informational only. CustomArgs lets the user override
// the auto-detected silent arguments per file. The stub uses these in preference
// to the auto-detected ones when present.
using PackItPro.Localization;
using Material.Icons;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using PackItPro.Models;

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
        private bool _flaggedByTrustedEngine;
        private string? _trustedEngineName;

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
            set { _fileName = value; OnPropertyChanged(); }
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

        public FileStatusEnum Status
        {
            get => _status;
            set
            {
                _status = value;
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

        public bool FlaggedByTrustedEngine
        {
            get => _flaggedByTrustedEngine;
            set { _flaggedByTrustedEngine = value; OnPropertyChanged(); }
        }

        public string? TrustedEngineName
        {
            get => _trustedEngineName;
            set { _trustedEngineName = value; OnPropertyChanged(); OnPropertyChanged(nameof(TrustTooltip)); }
        }

        // ── Computed display ──────────────────────────────────────────────────

        public string StatusDisplay
        {
            get
            {
                if (FlaggedByTrustedEngine) return L.T("MALWARE ({0})", TrustedEngineName);
                if (IsTrustedFalsePositive) return L.T("Trusted (FP)");
                return L.T(Status.ToString());
            }
        }

        public string TrustTooltip
        {
            get
            {
                if (FlaggedByTrustedEngine)
                    return L.T("Flagged by {0} — considered real malware. Cannot be overridden.", TrustedEngineName);
                if (IsTrustedFalsePositive)
                    return L.T("Marked as trusted false positive. Will be included in package.");
                return "";
            }
        }

        /// <summary>After a change of the language.</summary>
        public void RefreshTexts()
        {
            OnPropertyChanged(nameof(StatusDisplay));
            OnPropertyChanged(nameof(TrustTooltip));
        }

        public MaterialIconKind FileTypeIcon =>
            Icons.GetValueOrDefault(Path.GetExtension(FilePath ?? "") ?? "", MaterialIconKind.FileOutline);

        public ICommand? RemoveCommand { get; set; }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
