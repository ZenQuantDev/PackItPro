// PackItPro/Views/ProjectReviewWindow.axaml.cs
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.Services;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PackItPro.Views
{
    /// <summary>Shown before a project from somebody else opens: what in it could do harm.</summary>
    public partial class ProjectReviewWindow : Window
    {
        private ProjectReviewWindow() => InitializeComponent();

        public static Task<bool> ShowAsync(string fileName, IReadOnlyList<string> remarks, Window? owner = null)
        {
            var w = new ProjectReviewWindow();
            w.NameText.Text = fileName;
            w.RemarkList.ItemsSource = remarks;
            return w.ShowModalAsync<bool>(owner);
        }

        private void Open_Click(object? sender, RoutedEventArgs e) => Close(true);

        private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);
    }
}
