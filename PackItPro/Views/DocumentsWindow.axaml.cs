// PackItPro/Views/DocumentsWindow.axaml.cs
using PackItPro.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.Services;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace PackItPro.Views
{
    /// <param name="File">The name AboutWindow opens it by.</param>
    /// <param name="Path">The place in the repository, for links and "View on GitHub".</param>
    internal sealed record Document(string File, string Path, string Resource, string Name)
    {
        public string Url => $"https://github.com/{AppConstants.GitHubOwner}/{AppConstants.GitHubRepo}/blob/master/{Path}";

        public string Read()
        {
            using var stream = typeof(Document).Assembly.GetManifestResourceStream(Resource)
                ?? throw new FileNotFoundException(Resource);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }

    public partial class DocumentsWindow : Window
    {
        internal static Document[] All() =>
        [
            new("CHANGELOG.md", "CHANGELOG.md", "Documents/CHANGELOG.md", L.T("What's new")),
            new("GUIDE.md", "docs/GUIDE.md", "Documents/GUIDE.md", L.T("User guide")),
            new("SILENT.md", "docs/SILENT.md", "Documents/SILENT.md", L.T("Silent runs")),
            new("PRIVACY.md", "PRIVACY.md", "Documents/PRIVACY.md", L.T("Privacy")),
            new("LICENSE", "LICENSE", "PackItPro.Licenses.LICENSE", L.T("License")),
            new("THIRD-PARTY-NOTICES.md", "THIRD-PARTY-NOTICES.md", "PackItPro.Licenses.THIRD-PARTY-NOTICES.md", L.T("Third-party")),
        ];

        public DocumentsWindow(string file)
        {
            InitializeComponent();
            var all = All();
            DocumentList.ItemsSource = all;
            DocumentList.SelectedItem = all.First(d => d.File == file);
        }

        private void DocumentList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (DocumentList.SelectedItem is not Document document) return;
            Header.Title = document.Name;
            Body.Show(Markdown.Parse(document.Read()), document.Url);
            Scroll.Offset = default;
        }

        private void GitHub_Click(object? sender, RoutedEventArgs e)
        {
            if (DocumentList.SelectedItem is not Document document) return;
            try { Process.Start(new ProcessStartInfo(document.Url) { UseShellExecute = true }); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "Could not open the browser"); }
        }

        private void Close_Click(object? sender, RoutedEventArgs e) => Close();
    }
}
