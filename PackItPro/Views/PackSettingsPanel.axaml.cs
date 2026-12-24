// PackItPro/Views/PackSettingsPanel.axaml.cs
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using PackItPro.Localization;
using System.ComponentModel;

namespace PackItPro.Views
{
    public partial class PackSettingsPanel : UserControl
    {
        public PackSettingsPanel() => InitializeComponent();

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            L.Live.PropertyChanged += OnLanguageChanged;
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            L.Live.PropertyChanged -= OnLanguageChanged;
            base.OnDetachedFromVisualTree(e);
        }

        // A closed ComboBox keeps the text it had when the item was chosen, so choose it again once the items have changed.
        private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e) => Dispatcher.UIThread.Post(() =>
        {
            int chosen = CompressionBox.SelectedIndex;
            CompressionBox.SetCurrentValue(ComboBox.SelectedIndexProperty, -1);
            CompressionBox.SetCurrentValue(ComboBox.SelectedIndexProperty, chosen);
        });
    }
}
