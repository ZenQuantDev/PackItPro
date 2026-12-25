// PackItPro/Services/DevControl/DevControlHost.cs
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using PackItPro.ViewModels;
using Serilog;
using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace PackItPro.Services.DevControl;

/// <summary>Starts the dev control channel. Only with --dev or PACKITPRO_DEV=1; otherwise nothing listens.</summary>
internal static class DevControlHost
{
    private static string DiscoveryFile => Path.Combine(AppPaths.DataDir, "dev-control.json");

    public static bool IsEnabled =>
        Environment.GetEnvironmentVariable("PACKITPRO_DEV") == "1" ||
        Environment.GetCommandLineArgs().Skip(1).Contains("--dev");

    public static void Attach(IClassicDesktopStyleApplicationLifetime desktop, Window mainWindow)
    {
        if (!IsEnabled || mainWindow.DataContext is not MainViewModel vm) return;

        DevControlCommands.TrackPopups();
        DevControlServer? server = null;

        mainWindow.Opened += async (_, _) =>
        {
            if (server != null) return;
            server = new DevControlServer($"packitpro-dev-{Environment.ProcessId}", new DevControlCommands(vm).ExecuteAsync);
            // The commands exist only after the settings are loaded.
            for (int i = 0; i < 200 && !vm.IsInitialized; i++) await Task.Delay(50);
            try
            {
                server.Start();
                File.WriteAllText(DiscoveryFile, JsonSerializer.Serialize(new
                {
                    pipe = server.PipeName,
                    pid = Environment.ProcessId,
                    version = UpdateService.CurrentVersion,
                    startedUtc = DateTime.UtcNow,
                }, DevControlServer.Json));
            }
            catch (Exception ex) { Log.Warning(ex, "[DevControl] Could not start the control channel"); }
        };

        desktop.Exit += (_, _) =>
        {
            if (server == null) return;
            server.Dispose();
            try { File.Delete(DiscoveryFile); } catch { /* a stale file is ignored: its pid is dead */ }
        };
    }
}
