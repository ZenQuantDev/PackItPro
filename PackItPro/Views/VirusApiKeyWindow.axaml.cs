// PackItPro/Views/VirusApiKeyWindow.axaml.cs
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.Services;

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
        }

        private void Save_Click(object? sender, RoutedEventArgs e) => Close(true);

        private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);
    }
}
