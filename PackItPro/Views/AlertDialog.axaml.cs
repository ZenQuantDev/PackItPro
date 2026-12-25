// PackItPro/Views/AlertDialog.axaml.cs
using Avalonia.Controls;
using Avalonia.Interactivity;
using Material.Icons;
using PackItPro.Services;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    public partial class AlertDialog : Window
    {
        public enum Kind { Success, Info, Warning, Error }

        private AlertDialog() => InitializeComponent();

        /// <summary>
        /// Shows a modal alert dialog with a single OK button.
        /// </summary>
        /// <param name="owner">Parent window. Null → the active window.</param>
        /// <param name="title">Bold title.</param>
        /// <param name="message">Body text (wraps automatically).</param>
        /// <param name="detail">Optional monospace detail block (e.g. file path, error text).</param>
        /// <param name="kind">Controls icon and accent colour.</param>
        public static Task ShowAsync(
            Window? owner,
            string title,
            string message,
            string? detail = null,
            Kind kind = Kind.Info)
        {
            var dlg = new AlertDialog();
            dlg.TitleText.Text = title;
            dlg.MessageText.Text = message;

            if (!string.IsNullOrWhiteSpace(detail))
            {
                dlg.DetailText.Text = detail;
                dlg.DetailBox.IsVisible = true;
            }

            dlg.IconBorder.Classes.Add(kind.ToString().ToLowerInvariant());
            dlg.HeaderIcon.Kind = kind switch
            {
                Kind.Success => MaterialIconKind.Check,
                Kind.Warning => MaterialIconKind.AlertOutline,
                Kind.Error => MaterialIconKind.Close,
                _ => MaterialIconKind.InformationOutline,
            };

            return dlg.ShowModalAsync<object>(owner);
        }

        private void OkButton_Click(object? sender, RoutedEventArgs e) => Close();
    }
}
