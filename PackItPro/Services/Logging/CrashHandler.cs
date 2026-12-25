// PackItPro/Services/Logging/CrashHandler.cs
using Serilog;
using System;
using System.Diagnostics;
using System.IO;

namespace PackItPro.Services.Logging;

internal static class CrashHandler
{
    public const string FileName = "PackItPro-Crash-Report.md";

    /// <summary>
    /// For an error that ends the app: logs it, writes a report without keys and user name to the Desktop and opens it.
    /// Portable and scratch homes keep the report; a scratch one is not opened. Never throws.
    /// </summary>
    public static void HandleFatalCrash(Exception ex)
    {
        try
        {
            Log.Fatal(ex, "The app has to close because of an error nobody caught.");

            var folder = AppPaths.KeepsToDataDir ? AppPaths.DataDir : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            var file = Path.Combine(folder, FileName);
            File.AppendAllText(file, BuildReport(ex));
            if (!AppPaths.IsScratch) Process.Start(new ProcessStartInfo(file) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception reportError)
        {
            Log.Error(reportError, "Could not write the crash report.");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    internal static string BuildReport(Exception ex) => $"""
        # PackItPro crash report

        **Time (UTC):** {DateTime.UtcNow:dd-MMM-yyyy HH:mm:ss}
        **Version:** {UpdateService.CurrentVersion}
        **Windows:** {Environment.OSVersion.Version}

        PackItPro had an error it could not recover from. To report it, open an issue and paste this text:
        https://github.com/{AppConstants.GitHubOwner}/{AppConstants.GitHubRepo}/issues

        ```text
        {LogRedactor.Redact(ex.ToString())}
        ```


        """;
}
