// PackItPro/Views/VirusApiKeyWindow.axaml.cs
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.Services;
using System;
using System.Diagnostics;

namespace PackItPro.Views
{
    /// <summary>Closes with true when the user saves.</summary>
    public partial class VirusApiKeyWindow : Window
    {
        public string? ApiKey => ApiKeyBox.Text;

        public VirusApiKeyWindow(string currentKey)
        {
            InitializeComponent();
            ApiKeyBox.Text = currentKey;
            UnreadableText.IsVisible = CredentialStore.IsUnreadable();
            Opened += (_, _) => ApiKeyBox.Focus();
        }

        internal const string KeyPage = "https://www.virustotal.com/gui/user-settings/apikey";

        private void GetKey_Click(object? sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo(KeyPage) { UseShellExecute = true }); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "Could not open the browser"); }
        }

        private void Save_Click(object? sender, RoutedEventArgs e) => Close(true);

        private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);
    }
}
