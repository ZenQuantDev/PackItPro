// PackItPro/Views/WingetWindow.axaml.cs
using Avalonia.Controls;
using Avalonia.Interactivity;
using PackItPro.ViewModels;

namespace PackItPro.Views
{
    public partial class WingetWindow : Window
    {
        public WingetWindow(WingetViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
            Opened += (_, _) => QueryBox.Focus();
            Closed += (_, _) => { if (vm.StopCommand.CanExecute(null)) vm.StopCommand.Execute(null); };
        }

        private void Close_Click(object? sender, RoutedEventArgs e) => Close();
    }
}
