// PackItPro/MainWindow.axaml.cs
using PackItPro.Localization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using PackItPro.Services;
using PackItPro.Shared;
using PackItPro.ViewModels;
using PackItPro.Views;
using StubInstaller.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PackItPro
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel = new();
        private bool _themeTransitionRunning;
        private bool _errorDialogOpen;
        private bool _closeQuestionOpen;

        // ── Konami code Easter egg ────────────────────────────────────────────
        // Pressing this while the main window is focused shows a brief
        // Miku-themed celebration overlay. A small gift for curious users.
        private static readonly Key[] KonamiSequence =
        {
            Key.Up, Key.Up, Key.Down, Key.Down,
            Key.Left, Key.Right, Key.Left, Key.Right,
            Key.B, Key.A
        };
        private readonly Queue<Key> _konamiBuffer = new();
        private bool _easterEggShown;

        public MainWindow()
        {
            InitializeComponent();
            this.FitToScreen();
            DataContext = _viewModel;
            ShowTint();
            PropertyChanged += (_, e) =>
            {
                if (e.Property == ActualTransparencyLevelProperty) ShowTint();
            };
            Loaded += Window_Loaded;
            Closing += Window_Closing;
            ThemeService.ThemeChanged += OnThemeChanged;
            _viewModel.Error.ErrorShown += OnErrorShown;

            // Tunnel: see the keys before menus and lists use them.
            AddHandler(KeyDownEvent, OnPreviewKeyDownKonami, RoutingStrategies.Tunnel);

            // Not a KeyBinding: in a text box Ctrl+Z undoes the typing.
            KeyDown += (_, e) =>
            {
                if (e.Handled || e.Key != Key.Z || e.KeyModifiers != KeyModifiers.Control || e.Source is TextBox) return;
                var undo = _viewModel.FileList.UndoRemoveCommand;
                if (undo.CanExecute(null)) undo.Execute(null);
                e.Handled = true;
            };
        }

        private void ShowTint() => Classes.Set("tinted",
            ActualTransparencyLevel == WindowTransparencyLevel.Mica && !SystemLook.IsContrast(Avalonia.Application.Current!));

        private async void Window_Loaded(object? sender, RoutedEventArgs e)
        {
            if (!SystemMotion.IsOn) RootGrid.Transitions = null;
            RootGrid.Opacity = 1;
            try
            {
                await _viewModel.InitializeAsync();
            }
            catch (Exception ex)
            {
                await AlertDialog.ShowAsync(this, L.T("Initialization Error"),
                    L.T("Failed to initialize application. The application will now close."),
                    detail: ex.Message, kind: AlertDialog.Kind.Error);
                Dialogs.Shutdown(1);
            }
        }

        private async void Window_Closing(object? sender, WindowClosingEventArgs e)
        {
            // Windows itself does not wait for an answer when it shuts down.
            if (_viewModel.Status.IsPacking && e.CloseReason != WindowCloseReason.OSShutdown)
            {
                e.Cancel = true;
                if (_closeQuestionOpen) return;
                _closeQuestionOpen = true;
                bool stop = await ConfirmDialog.ShowAsync(this, L.T("Packing is not finished"),
                    L.T("Stop packing and close PackItPro? The unfinished package will be deleted."),
                    confirmLabel: L.T("Stop and close"), cancelLabel: L.T("Continue packing"), kind: ConfirmDialog.Kind.Warning);
                _closeQuestionOpen = false;
                if (!stop) return;
                await _viewModel.StopPackingAsync();
                Close();
                return;
            }

            ThemeService.ThemeChanged -= OnThemeChanged;

            _viewModel.Settings.SaveSettings();
            _viewModel.Dispose();
        }

        // ── Errors ────────────────────────────────────────────────────────────

        private async void OnErrorShown(object? sender, EventArgs e)
        {
            if (_errorDialogOpen) return; // one dialog at a time, every error is in the log
            _errorDialogOpen = true;
            var error = _viewModel.Error;
            bool retry = false;
            try
            {
                if (error.CanRetry)
                    retry = await ConfirmDialog.ShowAsync(null, L.T("Something went wrong"), error.ErrorMessage,
                        confirmLabel: L.T("Retry"), cancelLabel: L.T("Close"), kind: ConfirmDialog.Kind.Warning);
                else
                    await AlertDialog.ShowAsync(null, L.T("Something went wrong"), error.ErrorMessage, kind: AlertDialog.Kind.Error);
            }
            finally { _errorDialogOpen = false; }
            (retry ? error.RetryCommand : error.DismissErrorCommand).Execute(null);
        }

        // ── Theme crossfade ───────────────────────────────────────────────────

        private async void OnThemeChanged(object? sender, string themeName)
        {
            ShowTint();
            if (_themeTransitionRunning || RootGrid.Transitions == null) return;
            _themeTransitionRunning = true;
            RootGrid.Opacity = 0.82;
            await Task.Delay(60);
            RootGrid.Opacity = 1;
            _themeTransitionRunning = false;
        }

        /// <summary>
        /// Checks whether the last keys match the Konami sequence.
        /// Only fires once per session so it doesn't get annoying.
        /// </summary>
        private void OnPreviewKeyDownKonami(object? sender, KeyEventArgs e)
        {
            // Don't track while the user types in a text box.
            if (e.Source is TextBox)
            {
                _konamiBuffer.Clear();
                return;
            }

            _konamiBuffer.Enqueue(e.Key);
            while (_konamiBuffer.Count > KonamiSequence.Length)
                _konamiBuffer.Dequeue();

            if (!_easterEggShown && _konamiBuffer.SequenceEqual(KonamiSequence))
            {
                _easterEggShown = true;
                EasterEgg.Play();
            }
        }
    }
}
