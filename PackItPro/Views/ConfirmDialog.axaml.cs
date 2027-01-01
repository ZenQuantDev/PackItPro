// PackItPro/Views/ConfirmDialog.axaml.cs
using Avalonia.Controls;
using Avalonia.Interactivity;
using Material.Icons;
using PackItPro.Services;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    public partial class ConfirmDialog : Window
    {
        public enum Kind { Warning, Danger, Info, Success }

        private ConfirmDialog() => InitializeComponent();

        /// <summary>
        /// Shows a modal confirm dialog. Returns true if user clicked Yes/Confirm.
        /// </summary>
        /// <param name="owner">Parent window. Null → the active window.</param>
        /// <param name="title">Bold title line.</param>
        /// <param name="message">Body text (wraps automatically).</param>
        /// <param name="confirmLabel">Label for the confirm button.</param>
        /// <param name="cancelLabel">Label for the cancel button.</param>
        /// <param name="kind">Controls the icon and the colours; Danger also colours the confirm button.</param>
        public static Task<bool> ShowAsync(
            Window? owner,
            string title,
            string message,
            string confirmLabel,
            string cancelLabel,
            Kind kind = Kind.Warning)
        {
            var dlg = new ConfirmDialog();
            dlg.Header.Title = title;
            dlg.MessageText.Text = message;
            dlg.YesButton.Content = confirmLabel;
            dlg.NoButton.Content = cancelLabel;

            (dlg.Header.Kind, dlg.Header.Icon) = kind switch
            {
                Kind.Danger => ("error", MaterialIconKind.TrashCanOutline),
                Kind.Info => ("info", MaterialIconKind.InformationOutline),
                Kind.Success => ("success", MaterialIconKind.Check),
                _ => ("warning", MaterialIconKind.AlertOutline),
            };
            dlg.YesButton.Classes.Set("danger", kind == Kind.Danger);

            return dlg.ShowModalAsync<bool>(owner);
        }

        private void YesButton_Click(object? sender, RoutedEventArgs e) => Close(true);

        private void NoButton_Click(object? sender, RoutedEventArgs e) => Close(false);
    }
}
