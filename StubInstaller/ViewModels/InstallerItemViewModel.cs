// StubInstaller/ViewModels/InstallerItemViewModel.cs
// One row in the app selection list.
// Constructed from a ManifestFile + the size of the extracted file on disk.
using StubInstaller.Core;
using StubInstaller.Localization;
using System.IO;

namespace StubInstaller.ViewModels
{
    public enum InstallItemStatus
    {
        Waiting,     // not yet started
        Installing,  // currently running
        Done,        // completed successfully
        Failed,      // non-zero exit code or exception
        Skipped,     // user unchecked, or skipped due to missing file
    }

    public class InstallerItemViewModel : ViewModelBase
    {
        // ── Identity ─────────────────────────────────────────────────────────

        /// <summary>Raw filename — used as the install path key.</summary>
        public string FileName { get; }

        /// <summary>
        /// Display name shown in the UI.
        /// Uses ManifestFile.ResolvedDisplayName (ProductName → FileDescription → filename).
        /// </summary>
        public string DisplayName { get; }

        /// <summary>Optional per-file note from PackItPro. Shown as italic subtitle.</summary>
        public string? Notes { get; }

        public string? Group { get; }

        /// <summary>Installer type string ("msi", "inno", "nsis", etc.).</summary>
        public string InstallType { get; }

        /// <summary>
        /// How the installer type was determined.
        /// "header" or "manifest" = reliable; "extension" = lower confidence.
        /// </summary>
        public string DetectionSource { get; }

        /// <summary>File size in bytes. -1 if the file wasn't found on disk.</summary>
        public long FileSizeBytes { get; }

        // ── Computed display helpers ──────────────────────────────────────────

        /// <summary>Formatted file size string, e.g. "47.3 MB".</summary>
        public string FileSizeDisplay => FileSizeBytes >= 0
            ? L.FormatBytes(FileSizeBytes)
            : L.T("unknown");

        /// <summary>
        /// Short badge label for the installer type, e.g. "MSI", "NSIS", "Inno".
        /// Shown in the row next to the checkbox.
        /// </summary>
        public string TypeBadge => InstallType.ToUpperInvariant() switch
        {
            "MSI" => "MSI",
            "MSP" => "MSP",
            "INNO" => "Inno",
            "NSIS" => "NSIS",
            "SQUIRREL" => "Squirrel",
            "BURN" => "WiX",
            "APPX" => "APPX",
            "MSIX" => "MSIX",
            "FILE" => L.T("File"),
            _ => "EXE",
        };

        /// <summary>
        /// True when the detection source is reliable (header scan or user-set).
        /// False = extension-only guess. Used to tint the type badge amber vs green.
        /// </summary>
        public bool IsDetectionReliable =>
            DetectionSource is "header" or "content" or "manifest";

        /// <summary>Human-readable detection source for the tooltip.</summary>
        public string DetectionSourceDisplay => DetectionSource switch
        {
            "header" => L.T("Header scan"),
            "content" => L.T("Content scan"),
            "manifest" => L.T("User-specified"),
            _ => L.T("Extension only"),
        };

        /// <summary>
        /// VirusTotal scan result from the manifest ("Clean", "Infected", "Unscanned").
        /// Shown as a badge on each row and in the tooltip.
        /// </summary>
        public string VtStatus { get; }

        /// <summary>Human-readable VT status for the tooltip.</summary>
        public string VtStatusDisplay => VtStatus switch
        {
            "Clean" => L.T("Clean (no detections)"),
            "Infected" => L.T("Detections found!"),
            _ => L.T("Not scanned"),
        };

        /// <summary>The tooltip under the name.</summary>
        public string Details => L.T("File: {0}\nType: {1}  Detection: {2}\nSize: {3}\nVT: {4}",
            FileName, TypeBadge, DetectionSourceDisplay, FileSizeDisplay, VtStatusDisplay);

        /// <summary>What is on this PC already, e.g. "Installed: 26.06" or "Update: 25.01 → 26.06". Null when nothing was found.</summary>
        public string? InstalledText { get; }

        internal InstallState InstallState { get; }

        /// <summary>Why the app is not for this PC, e.g. "Needs Windows 11". Null when it is.</summary>
        public string? NotForThisPc { get; }

        public bool CanSelect => NotForThisPc == null;

        // ── Mutable UI state ─────────────────────────────────────────────────

        private bool _isSelected = true;
        /// <summary>
        /// Whether this app is selected for installation.
        /// Starts unticked for optional apps and those that are installed already.
        /// Raises PropertyChanged so the parent VM can recalculate totals.
        /// </summary>
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (SetField(ref _isSelected, value && CanSelect))
                {
                    OnPropertyChanged(nameof(IsSelectedAndWaiting));
                    OnPropertyChanged(nameof(IsInRun));
                }
            }
        }

        private InstallItemStatus _status = InstallItemStatus.Waiting;
        public InstallItemStatus Status
        {
            get => _status;
            set
            {
                if (SetField(ref _status, value))
                {
                    OnPropertyChanged(nameof(StatusText));
                    OnPropertyChanged(nameof(IsRunning));
                    OnPropertyChanged(nameof(IsDone));
                    OnPropertyChanged(nameof(IsFailed));
                    OnPropertyChanged(nameof(IsInRun));
                    OnPropertyChanged(nameof(IsSelectedAndWaiting));
                }
            }
        }

        private string _statusDetail = string.Empty;
        /// <summary>Extra detail shown under the status badge, e.g. "Exit code: 1603".</summary>
        public string StatusDetail
        {
            get => _statusDetail;
            set => SetField(ref _statusDetail, value);
        }

        // ── Computed status helpers ───────────────────────────────────────────

        public string StatusText => Status switch
        {
            InstallItemStatus.Waiting => L.T("Waiting"),
            InstallItemStatus.Installing => L.T("Installing..."),
            InstallItemStatus.Done => L.T("Done"),
            InstallItemStatus.Failed => L.T("Failed"),
            InstallItemStatus.Skipped => L.T("Skipped"),
            _ => string.Empty,
        };

        public bool IsRunning => Status == InstallItemStatus.Installing;
        public bool IsDone => Status == InstallItemStatus.Done;
        public bool IsFailed => Status == InstallItemStatus.Failed;

        /// <summary>False for an app that nobody chose: the list of results leaves it out.</summary>
        public bool IsInRun => IsSelected || Status != InstallItemStatus.Waiting;

        /// <summary>
        /// True when the item is checked AND hasn't run yet.
        /// Used to compute the "X of Y selected" summary line.
        /// </summary>
        public bool IsSelectedAndWaiting => IsSelected && Status == InstallItemStatus.Waiting;

        // ── Constructor ───────────────────────────────────────────────────────

        internal InstallerItemViewModel(ManifestFile file, string tempDir, (InstallState State, string? Version) installed, ThisPc pc)
        {
            NotForThisPc = pc.WhyNot(file) is { } reason ? L.T(reason) : null;
            InstallState = installed.State;
            InstalledText = installed.State switch
            {
                InstallState.NotFound => null,
                InstallState.Older => L.T("Update: {0} → {1}", installed.Version, file.Detect?.Version),
                _ => string.IsNullOrWhiteSpace(installed.Version) ? L.T("Installed") : L.T("Installed: {0}", installed.Version),
            };
            _isSelected = InstallRun.IsWanted(file, installed.State, pc);
            FileName = file.Name;
            DisplayName = file.ResolvedDisplayName;
            Notes = string.IsNullOrWhiteSpace(file.Notes) ? null : L.T(file.Notes); // the packager writes some of them itself
            Group = string.IsNullOrWhiteSpace(file.Group) ? null : file.Group.Trim();
            InstallType = file.InstallType;
            DetectionSource = file.DetectionSource;

            string fullPath = Path.Combine(tempDir, file.Name);
            FileSizeBytes = File.Exists(fullPath)
                ? new FileInfo(fullPath).Length
                : -1;

            VtStatus = file.ScanResult switch
            {
                "clean" => "Clean",
                "infected" => "Infected",
                _ => "Unscanned",
            };
        }
    }
}
