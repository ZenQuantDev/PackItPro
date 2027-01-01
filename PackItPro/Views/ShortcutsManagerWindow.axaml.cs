// PackItPro/Views/ShortcutsManagerWindow.axaml.cs
using PackItPro.Localization;
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.Services;
using PackItPro.ViewModels;

namespace PackItPro.Views
{
    /// <summary>
    /// Modal window for managing shortcuts.
    /// Displayed via Tools > Shortcuts > Manage Shortcuts.
    /// </summary>
    public partial class ShortcutsManagerWindow : Window
    {
        public ShortcutsManagerWindow(ShortcutListViewModel shortcuts)
        {
            InitializeComponent();
            // Set before DataContext: the property has no change notification.
            shortcuts.CloseCommand = new RelayCommand(_ => Close());
            // Finished ones start as one line.
            foreach (var item in shortcuts.Items) item.IsEditing = item.Name.Length == 0 || item.ValidationError.Length > 0;
            DataContext = shortcuts;
        }

        /// <summary>Lets the user pick the executable the shortcut points to.</summary>
        private async void BrowseTargetPath_Click(object? sender, RoutedEventArgs e)
        {
            if ((sender as Control)?.DataContext is not ShortcutViewModel vm) return;

            var files = await Dialogs.OpenFilesAsync(L.T("Select target executable"), multiple: false, startFolder: null,
                Dialogs.FileType(L.T("Executables"), "*.exe"),
                Dialogs.FileType(L.T("All files"), "*.*"));
            if (files.Length > 0)
                vm.TargetPath = files[0];
        }
    }
}
