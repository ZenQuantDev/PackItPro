// PackItPro/Views/ScanResultsWindow.axaml.cs
using PackItPro.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Material.Icons;
using PackItPro.Services;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    public partial class ScanResultsWindow : Window
    {
        private ScanResultsWindow() => InitializeComponent();

        public static Task ShowInfectedAsync(Window? owner, int infected, int clean, int total, bool autoRemoved) =>
            ShowAsync(owner, "error",
                L.T("Threats Detected"),
                autoRemoved ? L.T("Infected files were automatically removed") : L.T("Review files marked as Infected"),
                total, clean, issues: infected, issueLabel: L.T("Infected"),
                detail: autoRemoved
                    ? L.T("{0} file(s) flagged by VirusTotal were automatically removed from the package list.", infected)
                    : L.T("Files marked as Infected are still in the list. Remove them manually before packaging."));

        public static Task ShowErrorsAsync(Window? owner, int failed, int clean, int total) =>
            ShowAsync(owner, "warning",
                L.T("Scan Completed with Errors"),
                L.T("Some files could not be scanned"),
                total, clean, issues: failed, issueLabel: L.T("Errors"),
                detail: L.T("Check the application log for details on which files failed and why."));

        public static Task ShowCleanAsync(Window? owner, int clean, int total, int skipped, int trusted) =>
            ShowAsync(owner, "success",
                L.T("All Files Clean"),
                skipped > 0 ? L.T("{0} file(s) skipped (non-executable)", skipped)
                    : trusted > 0 ? L.T("{0} trusted (skipped)", trusted) : L.T("No threats found"),
                total, clean, issues: 0, issueLabel: L.T("Threats"));

        // kind: the style class for the icon and the issue count
        private static Task ShowAsync(Window? owner, string kind, string title, string subtitle,
            int total, int clean, int issues, string issueLabel, string? detail = null)
        {
            var w = new ScanResultsWindow();
            w.TitleText.Text = title;
            w.SubtitleText.Text = subtitle;
            w.TotalText.Text = total.ToString();
            w.CleanText.Text = clean.ToString();
            w.IssueText.Text = issues.ToString();
            w.IssueText.Classes.Add(kind == "warning" ? "warning" : "error");
            w.IssueLabel.Text = issueLabel;
            w.DetailText.Text = detail;
            w.DetailBox.IsVisible = detail != null;
            w.IconBorder.Classes.Add(kind);
            if (kind == "success") w.HeaderIcon.Kind = MaterialIconKind.ShieldCheckOutline;
            return w.ShowModalAsync<object>(owner);
        }

        private void OkButton_Click(object? sender, RoutedEventArgs e) => Close();
    }
}
