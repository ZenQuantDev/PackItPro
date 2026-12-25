// PackItPro/Views/DisclaimerWindow.axaml.cs
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.Services;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    public partial class DisclaimerWindow : Window
    {
        private DisclaimerWindow() => InitializeComponent();

        /// <summary>
        /// Shows the packaging disclaimer and returns whether the user accepted.
        /// It shows on every pack; the warning cards appear only when relevant.
        /// </summary>
        public static Task<bool> ShowAsync(
            Window? owner,
            bool requiresAdmin,
            bool hasInfectedFiles,
            bool hasUnscannedFiles)
        {
            var win = new DisclaimerWindow();
            win.UnscannedWarningBorder.IsVisible = hasUnscannedFiles;
            win.AdminWarningBorder.IsVisible = requiresAdmin;
            win.InfectedWarningBorder.IsVisible = hasInfectedFiles;
            return win.ShowModalAsync<bool>(owner);
        }

        private void Accept_Click(object? sender, RoutedEventArgs e) => Close(true);

        private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);
    }
}
