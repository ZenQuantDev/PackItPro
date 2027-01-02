// StubInstaller/Views/MainInstallWindow.axaml.cs
using Avalonia.Controls;
using Avalonia.Interactivity;
using StubInstaller.ViewModels;

namespace StubInstaller.Views
{
    public partial class MainInstallWindow : Window
    {
        public MainInstallViewModel ViewModel { get; }

        public MainInstallWindow(MainInstallViewModel viewModel)
        {
            InitializeComponent();
            Shared.ScreenFit.FitToScreen(this);
            ViewModel = viewModel;
            DataContext = viewModel;

            // The X button while an installer runs: stop after it, as Cancel does. Closing now would delete its files.
            Closing += (_, e) =>
            {
                if (!ViewModel.IsInstallingPhase || e.CloseReason == WindowCloseReason.OSShutdown) return;
                e.Cancel = true;
                ViewModel.CancelCommand.Execute(null);
            };
        }

        private void CancelClose_Click(object? sender, RoutedEventArgs e)
        {
            if (ViewModel.IsInstallingPhase)
                ViewModel.CancelCommand.Execute(null);
            else
                Close();
        }
    }
}
