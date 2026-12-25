// PackItPro/Program.cs
using Avalonia;
using PackItPro.Services;
using PackItPro.Services.DevControl;
using PackItPro.Services.Logging;
using Serilog;
using System;

namespace PackItPro
{
    internal static class Program
    {
        // STA is needed for the file pickers, the clipboard and drag and drop.
        [STAThread]
        public static int Main(string[] args)
        {
            // Before anything asks AppPaths for a folder.
            int home = Array.IndexOf(args, "--home");
            if (home >= 0 && home + 1 < args.Length)
                Environment.SetEnvironmentVariable(AppPaths.HomeVariable, args[home + 1]);

            LogConfig.Initialize();
            try
            {
                var app = BuildAvaloniaApp();
                if (DevControlHost.IsEnabled) Avalonia.Logging.Logger.Sink = new AvaloniaLogSink();
                return app.StartWithClassicDesktopLifetime(args);
            }
            catch (Exception ex)
            {
                // Errors during the start, before the handlers of App are there.
                CrashHandler.HandleFatalCrash(ex);
                return 1;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        // Also used by the Avalonia previewer.
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .WithInterFont()
                .LogToTrace();
    }
}
