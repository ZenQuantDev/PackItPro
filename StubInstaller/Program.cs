// StubInstaller/Program.cs
// Entry point and logging setup only.
// All other logic is split into Program.*.cs partial class files.
using StubInstaller.Localization;
using StubInstaller.Core;
using StubInstaller.Infrastrucure;
using StubInstaller.ViewModels;
using StubInstaller.Views;
using System;
using System.IO;

namespace StubInstaller
{
    internal partial class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            string? resumeTempDir = ArgParser.GetValue(args, Constants.ArgTempDir);
            string? resumeLogPath = ArgParser.GetValue(args, Constants.ArgLogPath);
            bool isElevatedResume = resumeTempDir != null && resumeLogPath != null;

            L.Use(null); // the language of Windows: the person installing is not the one who packed
            NativeDialogs.Quiet = StubOptions.WantsQuiet(args);
            if (StubOptions.Parse(args) is not { } options || !PrepareLogFile(ref options, isElevatedResume))
            {
                NativeDialogs.ShowInfo(L.T("This package can be started with:\n\n/quiet    install without a window\n/log <file>    write the log to this file"), "PackItPro");
                return StubOptions.ExitWrongSwitch;
            }
            _options = options;
            StubLogger.DetectConsoleMode();

            if (isElevatedResume)
            {
                StubLogger.LogPath = resumeLogPath!;
                StubLogger.AppendElevationSeparator();
            }
            else
            {
                StubLogger.LogPath = Path.Combine(
                    Path.GetTempPath(),
                    $"PackItPro_Stub_{DateTime.Now:yyyyMMdd_HHmmss_fff}.log");
                StubLogger.WriteLogHeader(Constants.StubVersion, Constants.StubBuildDate);
            }

            try
            {
                LogBanner(isElevatedResume, resumeTempDir, resumeLogPath);

                var preResult = RunPreInstallSteps(isElevatedResume, resumeTempDir, ArgParser.GetValue(args, Constants.ArgManifestHash));
                if (preResult.ExitCode.HasValue)
                {
                    // 0: the copy started as administrator goes on with the files.
                    if (preResult.ExitCode != 0) CleanUp(_extractedDir);
                    return preResult.ExitCode.Value;
                }

                return _options.Quiet
                    ? RunQuiet(preResult.TempDir!, preResult.Manifest!)
                    : RunInstallerWindow(preResult.TempDir!, preResult.Manifest!);
            }
            catch (Exception ex)
            {
                StubLogger.LogError("UNHANDLED EXCEPTION IN MAIN", ex);
                ShowError(
                    L.T("An unexpected error occurred.\n\nError: {0}\n\nLog: {1}", ex.Message, StubLogger.LogPath),
                    L.T("Fatal Error"));
                CleanUp(_extractedDir);
                return 1;
            }
        }

        // ── Pre-install result ────────────────────────────────────────────────

        private sealed class PreInstallResult
        {
            /// <summary>Non-null means return this exit code immediately.</summary>
            public int? ExitCode { get; init; }
            public string? TempDir { get; init; }
            public PackageManifest? Manifest { get; init; }

            public static PreInstallResult Early(int code) => new() { ExitCode = code };
            public static PreInstallResult Ready(string tempDir, PackageManifest manifest)
                => new() { TempDir = tempDir, Manifest = manifest };
        }
    }
}