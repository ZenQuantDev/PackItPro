// PackItPro/ViewModels/RelayCommand.cs
using Avalonia.Threading;
using System;
using System.Windows.Input;

namespace PackItPro.ViewModels
{
    public class RelayCommand : ICommand
    {
        private readonly Action<object?> _execute;
        private readonly Func<object?, bool>? _canExecute;

        public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        /// <summary>One event for all commands. Controls unsubscribe when they leave the window.</summary>
        internal static event EventHandler? RequerySuggested;

        /// <summary>Makes every bound control ask CanExecute again. Safe from any thread.</summary>
        internal static void RequeryAll() =>
            Dispatcher.UIThread.Post(() => RequerySuggested?.Invoke(null, EventArgs.Empty));

        public event EventHandler? CanExecuteChanged
        {
            add => RequerySuggested += value;
            remove => RequerySuggested -= value;
        }

        public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
        public void Execute(object? parameter) => _execute(parameter);

        public void RaiseCanExecuteChanged() => RequeryAll();
    }
}
