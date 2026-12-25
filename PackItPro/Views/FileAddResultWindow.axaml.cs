// PackItPro/Views/FileAddResultWindow.axaml.cs
using PackItPro.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Material.Icons;
using PackItPro.Services;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    public partial class FileAddResultWindow : Window
    {
        private FileAddResultWindow() => InitializeComponent();

        /// <summary>
        /// Shows the file-add result dialog. At least one of successCount / skipReasons must be non-zero/non-empty.
        /// </summary>
        public static Task ShowAsync(Window? owner, int successCount, int skippedCount, IReadOnlyList<string> skipReasons)
        {
            var w = new FileAddResultWindow();

            if (successCount == 0 && skippedCount > 0)
            {
                w.Header.Title = L.T("No Files Added");
                w.Header.Icon = MaterialIconKind.Close;
                w.Header.Kind = "error";
            }
            else if (skippedCount > 0)
            {
                w.Header.Title = L.T("Files Added (with warnings)");
                w.Header.Icon = MaterialIconKind.AlertOutline;
                w.Header.Kind = "warning";
            }
            else
            {
                w.Header.Kind = "success";
            }

            if (successCount > 0)
            {
                w.SuccessCountText.Text = L.T("{0} file(s)", successCount);
                w.SuccessBox.IsVisible = true;
            }

            if (skippedCount > 0)
            {
                w.SkippedCountText.Text = L.T("{0} file(s)", skippedCount);
                w.SkippedBox.IsVisible = true;

                const int maxShown = 6;
                w.SkipReasonsList.ItemsSource = skipReasons.Take(maxShown).ToList();

                if (skipReasons.Count > maxShown)
                {
                    w.MoreSkippedText.Text = L.T("…and {0} more", skipReasons.Count - maxShown);
                    w.MoreSkippedText.IsVisible = true;
                }
            }

            return w.ShowModalAsync<object>(owner);
        }

        private void OkButton_Click(object? sender, RoutedEventArgs e) => Close();
    }
}
