// PackItPro/App.axaml.cs
//
// Resilient error handling strategy:
//   · Dispatcher.UnhandledException — UI-thread errors: report, stay open
//   · AppDomain.UnhandledException  — fatal background crashes: log and crash report, the runtime then ends the process
//   · TaskScheduler.UnobservedTaskException — fire-and-forget Task errors: log only
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using PackItPro.Services;
using PackItPro.Services.DevControl;
using PackItPro.Services.Logging;
using Serilog;
using StubInstaller.Core;
using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace PackItPro
{
    public partial class App : Application
    {
        // Prevents stacking message boxes if exceptions fire rapidly.
        private bool _errorDialogOpen;

        public override void Initialize() => AvaloniaXamlLoader.Load(this);

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var appDataDir = AppPaths.DataDir;
                Directory.CreateDirectory(Path.Combine(appDataDir, AppConstants.CacheSubDir));
                Directory.CreateDirectory(Path.Combine(appDataDir, AppConstants.LogsSubDir));

                ToastService.Initialize();
                RegisterErrorHandlers();

                desktop.Exit += (_, e) =>
                {
                    if (e.ApplicationExitCode != 0) Log.Error("The app closed with code {Code}.", e.ApplicationExitCode);
                };
                desktop.MainWindow = new MainWindow();
                DevControlHost.Attach(desktop, desktop.MainWindow);
            }

            base.OnFrameworkInitializationCompleted();
        }

        private void RegisterErrorHandlers()
        {
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex) CrashHandler.HandleFatalCrash(ex);
            };

            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                Log.Error(e.Exception, "Unhandled error on the UI thread; the app keeps running.");

                // Handled = true keeps the app running.
                e.Handled = true;

                if (_errorDialogOpen) return;
                _errorDialogOpen = true;
                try
                {
                    if (Dialogs.MainWindow?.DataContext is ViewModels.MainViewModel mainVm)
                    {
                        mainVm.Error.ShowError(
                            $"An unexpected error occurred: {e.Exception.Message}\n" +
                            $"The app is still running. Check the log for details.");
                    }
                    else
                    {
                        // Early startup: no main window yet.
                        NativeDialogs.ShowWarning(
                            $"An unexpected error occurred but the application is still running.\n\n" +
                            $"Error: {e.Exception.Message}\n\n" +
                            $"Log: {LogConfig.LogDir}",
                            "Unexpected Error");
                    }
                }
                catch { /* already logged and handled */ }
                finally { _errorDialogOpen = false; }
            };

            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                var ex = e.Exception.InnerException ?? e.Exception;
                // Lost connections and cancelled work are normal; anything else is a bug.
                if (ex is OperationCanceledException or HttpRequestException or TimeoutException)
                    Log.Warning(ex, "Network or cancellation error in a background task.");
                else
                    Log.Error(ex, "Unhandled error in a background task.");
                e.SetObserved();
            };
        }
    }
}
