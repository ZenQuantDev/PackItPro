// StubInstaller/Program.Startup.cs
using StubInstaller.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using StubInstaller.Core;
using StubInstaller.Infrastrucure;
using StubInstaller.ViewModels;
using StubInstaller.Views;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace StubInstaller
{
    internal partial class Program
    {
        /// <summary>
        /// Runs Steps 1-4 synchronously before the window opens:
        /// extraction → manifest load → prerequisites → elevation check.
        /// Returns Early(code) on any failure or elevation re-launch.
        /// Returns Ready(tempDir, manifest) when the window should open.
        /// </summary>
        private static PreInstallResult RunPreInstallSteps(
            bool isElevatedResume, string? resumeTempDir, string? manifestHash)
        {
            if (isElevatedResume)
            {
                var manifest = LoadManifestSync(resumeTempDir!);
                if (manifest == null) return PreInstallResult.Early(1);

                // Other programs could write to the folder while the UAC prompt was open.
                string? tampering = IntegrityChecker.FindTampering(resumeTempDir!, manifestHash, manifest.SHA256Checksum);
                if (tampering != null)
                {
                    StubLogger.LogError($"FATAL: {tampering}", null);
                    ShowError(L.T("Package integrity check failed!\n\n{0}\n\nInstallation cannot proceed.", tampering),
                        L.T("Integrity Verification Failed"));
                    return PreInstallResult.Early(1);
                }
                StubLogger.Log("✅ Files verified again after the restart.");
                _extractedDir = resumeTempDir;
                return PreInstallResult.Ready(resumeTempDir!, manifest);
            }

            // STEPS 1+2 — Extract payload
            StubLogger.Log("");
            StubLogger.Log("STEP 1+2: Extracting and decompressing payload...");
            string tempDir;
            try
            {
                tempDir = PayloadExtractor.ExtractAndDecompressPayload();
                _extractedDir = tempDir;
                MigrateLogToTempDir(tempDir);
                StubLogger.Log($"✅ Extracted to: {tempDir}");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("PAYLOAD INTEGRITY CHECK FAILED"))
            {
                StubLogger.LogError("FATAL: Payload integrity verification failed", ex);
                ShowError(
                    L.T("Package integrity check failed!\n\nThe payload may have been corrupted or tampered with.\n\n" +
                    "Error: {0}\n\nInstallation cannot proceed.", ex.Message),
                    L.T("Integrity Verification Failed"));
                return PreInstallResult.Early(1);
            }
            catch (Exception ex)
            {
                StubLogger.LogError("FATAL: Failed to extract payload", ex);
                ShowError(L.T("Failed to extract the package payload.\n\nError: {0}", ex.Message), L.T("Extraction Failed"));
                return PreInstallResult.Early(1);
            }

            // STEP 3 — Load manifest
            StubLogger.Log("");
            StubLogger.Log("STEP 3: Loading package manifest...");
            var mf = LoadManifestSync(tempDir);
            if (mf == null) return PreInstallResult.Early(1);

            // STEP 3.5 — Prerequisites
            StubLogger.Log("");
            StubLogger.Log("STEP 3.5: Checking prerequisites...");
            var prereq = PrerequisiteChecker.Check(mf, tempDir, StubLogger.Log);
            if (!prereq.Passed)
            {
                StubLogger.LogError("PREREQUISITES FAILED", null);
                foreach (var f in prereq.Failures) StubLogger.Log($"  ✗ {f}");
                ShowError(prereq.UserMessage, L.T("Requirements Not Met"));
                return PreInstallResult.Early(1);
            }
            StubLogger.Log("✅ Prerequisites met.");

            // STEP 4 — Elevation
            // Trigger a global elevation restart if EITHER:
            //   (a) the package-level RequiresAdmin flag is set, OR
            //   (b) at least one individual installer needs admin rights.
            //
            // Running the stub itself as admin means every child process it spawns
            // with UseShellExecute=false inherits the elevated token — no per-installer
            // UAC prompts are needed. Per-file runas was the old approach; it required
            // a separate UAC click per installer which is unacceptable for silent install.
            StubLogger.Log("");
            StubLogger.Log("STEP 4: Checking administrator rights...");
            bool anyFileNeedsAdmin = mf.Files.Any(f => f.RequiresAdmin);
            bool needsGlobalElevation = (mf.RequiresAdmin || anyFileNeedsAdmin)
                                        && !ElevationHelper.IsRunningAsAdmin();
            if (needsGlobalElevation)
            {
                string reason = mf.RequiresAdmin
                    ? "package-level RequiresAdmin flag"
                    : $"{mf.Files.Count(f => f.RequiresAdmin)} installer(s) require admin rights";
                StubLogger.Log($"Admin rights required ({reason}) — relaunching elevated...");
                return PreInstallResult.Early(ElevationHelper.RestartElevated(tempDir, StubLogger.LogPath) ? 0 : 1);
            }
            StubLogger.Log($"✅ Running as admin: {ElevationHelper.IsRunningAsAdmin()}");

            return PreInstallResult.Ready(tempDir, mf);
        }

        /// <summary>The folder this run may delete at the end: created or verified by it.</summary>
        private static string? _extractedDir;

        /// <summary>Deletes the extracted files, the log among them. Waits, or the exit would cut it short.</summary>
        private static void CleanUp(string? tempDir)
        {
            if (tempDir == null) return;

            // Task.Run: the UI thread's dispatcher has ended and would never run what follows an await.
            Task.Run(() => Cleanup.CleanupTempDirectoryAsync(tempDir, true,
                StubLogger.Log, msg => StubLogger.LogError(msg, null))).Wait();
        }

        /// <summary>
        /// Starts Avalonia and shows MainInstallWindow.
        /// Blocks until the window closes and returns the exit code.
        /// </summary>
        private static int RunInstallerWindow(string tempDir, PackageManifest manifest)
        {
            StubLogger.Log("");
            StubLogger.Log("STEP 5+: Launching installer window...");

            int exitCode = 0;

            App.CreateMainWindow = () =>
            {
                var vm = new MainInstallViewModel(manifest, tempDir, Dispatcher.UIThread);
                var window = new MainInstallWindow(vm);

                window.Closed += (_, _) =>
                {
                    exitCode = vm.InstallSucceeded ? 0 : 1;
                    StubLogger.Log($"Window closed. Success={vm.InstallSucceeded}");
                };

                return window;
            };

            AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .WithInterFont()
                .LogToTrace()
                .StartWithClassicDesktopLifetime([], ShutdownMode.OnMainWindowClose);

            // Always: needed for a bug report after a failure, a confirmation after a success.
            StubLogger.TryCopyLogToDesktop(Constants.DesktopLogPrefix);
            if (manifest.Cleanup) CleanUp(tempDir);
            return exitCode;
        }
    }
}
