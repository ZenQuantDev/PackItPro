// PackItPro/Views/AboutWindow.axaml.cs
using PackItPro.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.Services;
using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    public partial class AboutWindow : Window
    {
        public AboutWindow()
        {
            InitializeComponent();
            VersionText.Text = UpdateService.CurrentVersion;
        }

        private async void GitHubButton_Click(object? sender, RoutedEventArgs e) => await OpenAsync("");
        private async void LicenseButton_Click(object? sender, RoutedEventArgs e) => await OpenAsync("/blob/master/LICENSE");
        private async void NoticesButton_Click(object? sender, RoutedEventArgs e) => await OpenAsync("/blob/master/THIRD-PARTY-NOTICES.md");

        private async Task OpenAsync(string page)
        {
            try
            {
                Process.Start(new ProcessStartInfo(
                    $"https://github.com/{AppConstants.GitHubOwner}/{AppConstants.GitHubRepo}{page}")
                { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                await AlertDialog.ShowAsync(this, L.T("Cannot Open Browser"),
                    L.T("Could not open the GitHub page."),
                    detail: ex.Message, kind: AlertDialog.Kind.Error);
            }
        }

        private void CloseButton_Click(object? sender, RoutedEventArgs e) => Close();
    }
}
