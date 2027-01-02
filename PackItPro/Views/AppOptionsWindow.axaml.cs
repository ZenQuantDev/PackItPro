// PackItPro/Views/AppOptionsWindow.axaml.cs
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.Models;
using PackItPro.Services;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    public partial class AppOptionsWindow : Window
    {
        private AppOptionsWindow() => InitializeComponent();

        /// <summary>The new options, or null when the user cancels.</summary>
        public static Task<AppOptions?> ShowAsync(string fileName, AppOptions options, Window? owner = null, IReadOnlyCollection<string>? usedGroups = null)
        {
            var w = new AppOptionsWindow();
            w.Header.Title = fileName;
            w.OptionalBox.IsChecked = options.Optional;
            w.MustWorkBox.IsChecked = options.MustWork;
            w.NoteBox.Text = options.Note;
            w.Windows11Box.IsChecked = options.NeedsWindows11;
            w.ProcessorBox.SelectedIndex = options.OnlyFor is { } processor ? (int)processor + 1 : 0;
            w.GroupBox.Text = options.Group;
            w.UsedGroups.ItemsSource = usedGroups;
            w.UsedGroups.IsVisible = usedGroups is { Count: > 0 };
            return w.ShowModalAsync<AppOptions>(owner);
        }

        private void Save_Click(object? sender, RoutedEventArgs e) => Close(new AppOptions
        {
            Optional = OptionalBox.IsChecked == true,
            MustWork = MustWorkBox.IsChecked == true,
            Note = string.IsNullOrWhiteSpace(NoteBox.Text) ? null : NoteBox.Text.Trim(),
            Group = string.IsNullOrWhiteSpace(GroupBox.Text) ? null : GroupBox.Text.Trim(),
            NeedsWindows11 = Windows11Box.IsChecked == true,
            OnlyFor = ProcessorBox.SelectedIndex > 0 ? (Processor)(ProcessorBox.SelectedIndex - 1) : null,
        });

        private void UsedGroup_Click(object? sender, RoutedEventArgs e) => GroupBox.Text = (sender as Button)?.Content as string;

        private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(null);
    }
}
