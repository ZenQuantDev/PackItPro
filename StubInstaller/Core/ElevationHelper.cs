// StubInstaller/Core/ElevationHelper.cs
// Admin detection and UAC elevation restart.
using StubInstaller.Localization;
using StubInstaller.Infrastrucure;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace StubInstaller.Core
{
    internal static class ElevationHelper
    {
        internal static bool IsRunningAsAdmin()
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        /// <summary>
        /// Starts this program again as administrator (UAC prompt), which goes on with the files in
        /// <paramref name="tempDir"/>. False when that failed or was declined; an error was shown then.
        /// </summary>
        internal static bool RestartElevated(string tempDir, string? logPath)
        {
            string args = $"{Constants.ArgTempDir} \"{tempDir}\" {Constants.ArgLogPath} \"{logPath}\" " +
                          $"{Constants.ArgManifestHash} {IntegrityChecker.HashManifest(tempDir)}";
            StubLogger.Log($"Launching elevated: {Environment.ProcessPath} {args}");
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Environment.ProcessPath,
                    Arguments = args,
                    UseShellExecute = true,
                    Verb = "runas",
                });
                return true;
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                StubLogger.LogError("Restart as administrator failed", ex);
                NativeDialogs.ShowError(
                    L.T("Administrator rights are required but were denied.\n\nInstallation cancelled."),
                    L.T("PackItPro — UAC Denied"));
                return false;
            }
        }
    }
}
