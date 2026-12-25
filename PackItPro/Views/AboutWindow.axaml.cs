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
            Header.Subtitle = UpdateService.CurrentVersion;
        }

        private async void GitHubButton_Click(object? sender, RoutedEventArgs e) => await OpenGitHubAsync();

        private async void Document_Click(object? sender, RoutedEventArgs e) =>
            await new DocumentsWindow((string)((Button)sender!).Tag!).ShowModalAsync<object>(this);

        private async Task OpenGitHubAsync()
        {
            try
            {
                Process.Start(new ProcessStartInfo(
                    $"https://github.com/{AppConstants.GitHubOwner}/{AppConstants.GitHubRepo}")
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
