// PackItPro/ViewModels/StatusViewModel.cs
using PackItPro.Localization;
using System;
using System.ComponentModel;

namespace PackItPro.ViewModels
{
    public record FinishedPackage(string Path, string Details);

    public class StatusViewModel : INotifyPropertyChanged
    {
        private string _message = L.T("Ready to pack files. Add files to continue.");
        private double _progressPercentage = 0.0;
        private bool _isPacking = false;
        private bool _isScanning = false;
        private bool _isSuccess = false;
        private string _operationName = "Idle";

        // ── Properties ────────────────────────────────────────────────

        public string Message
        {
            get => _message;
            set { _message = value; OnPropertyChanged(); }
        }

        public double ProgressPercentage
        {
            get => _progressPercentage;
            set
            {
                // Clamp 0–100
                _progressPercentage = Math.Clamp(value, 0.0, 100.0);
                OnPropertyChanged();
            }
        }

        public bool IsPacking
        {
            get => _isPacking;
            set { _isPacking = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsBusy)); }
        }

        public bool IsScanning
        {
            get => _isScanning;
            set { _isScanning = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsBusy)); }
        }

        /// <summary>True while any background operation is running.</summary>
        public bool IsBusy => IsPacking || IsScanning;

        /// <summary>
        /// True after a successful completion — lets the UI show a "done" state
        /// until the user starts a new operation.
        /// </summary>
        public bool IsSuccess
        {
            get => _isSuccess;
            set { _isSuccess = value; OnPropertyChanged(); }
        }

        /// <summary>True from a finished package until the next status.</summary>
        public bool IsPackageReady => Package != null;

        /// <summary>The package of the "ready" card: its path and a line about it.</summary>
        public FinishedPackage? Package
        {
            get => _package;
            private set { _package = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsPackageReady)); OnPropertyChanged(nameof(PackageTitle)); }
        }
        private FinishedPackage? _package;

        public string PackageTitle => Package == null ? "" : L.T("{0} is ready", System.IO.Path.GetFileName(Package.Path));

        public System.Windows.Input.ICommand ClosePackageCommand => field ??= new RelayCommand(_ => Package = null);

        public string OperationName
        {
            get => _operationName;
            set { _operationName = value; OnPropertyChanged(); }
        }

        // ── Status setters ────────────────────────────────────────────

        /// <summary>
        /// Resets to idle state and clears the progress bar.
        /// Call this when the user starts a NEW operation (e.g. adds files),
        /// NOT after a successful completion — use SetStatusSuccess() for that.
        /// </summary>
        public void SetStatusReady(string? message = null)
        {
            Package = null;
            OperationName = "Idle";
            Message = message ?? L.T("Ready to create .exe package");
            // FIX: Do NOT reset ProgressPercentage here.
            // Resetting in the finally block caused the bar to flash 100% → 0%.
            // Progress resets when SetStatusPacking/Scanning begins a new run.
            IsPacking = false;
            IsScanning = false;
            IsSuccess = false;
        }

        /// <summary>
        /// Call this after a successful operation to hold the bar at 100%
        /// and show a "done" indicator in the UI.
        /// </summary>
        public void SetStatusSuccess(string? message = null, FinishedPackage? package = null)
        {
            Package = package;
            IsPacking = false;
            IsScanning = false;
            IsSuccess = true;
            OperationName = "Done";
            ProgressPercentage = 100;
            Message = message ?? L.T("Completed successfully!");
        }

        public void SetStatusScanning()
        {
            Package = null;
            OperationName = "Scanning";
            Message = L.T("Scanning files with VirusTotal...");
            ProgressPercentage = 0;        // FIX: reset at START of operation
            IsScanning = true;
            IsPacking = false;
            IsSuccess = false;
        }

        public void SetStatusPacking()
        {
            Package = null;
            OperationName = "Packing";
            Message = L.T("Creating .exe package...");
            ProgressPercentage = 0;        // FIX: reset at START of operation
            IsPacking = true;
            IsScanning = false;
            IsSuccess = false;
        }

        // ── INotifyPropertyChanged ────────────────────────────────────

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged(
            [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}