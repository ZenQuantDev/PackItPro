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
        /// Windows version → extraction → manifest load → elevation check.
        /// Returns Early(code) on any failure or elevation re-launch.
        /// Returns Ready(tempDir, manifest) when the window should open.
        /// </summary>
        private static PreInstallResult RunPreInstallSteps(
            bool isElevatedResume, string? resumeTempDir, string? manifestHash)
        {
            string? tooOld = PrerequisiteChecker.CheckWindowsVersion(StubLogger.Log);
            if (tooOld != null)
            {
                ShowError(tooOld, L.T("Requirements Not Met"));
                return PreInstallResult.Early(1);
            }

            if (isElevatedResume) DropFirstCopy(resumeTempDir!, manifestHash);

            // STEPS 1+2 — Extract payload
            StubLogger.Log("");
            StubLogger.Log("STEP 1+2: Extracting and decompressing payload...");
            string tempDir;
            try
            {
                tempDir = PayloadExtractor.ExtractAndDecompressPayload();
                _extractedDir = tempDir;
                MoveLog(Path.Combine(tempDir, Constants.LogFileName));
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

            if (isElevatedResume)
            {
                // The package on the disk must still be the one that asked for administrator rights.
                string? tampering = IntegrityChecker.FindTampering(tempDir, manifestHash, mf.SHA256Checksum);
                if (tampering != null)
                {
                    StubLogger.LogError($"FATAL: {tampering}", null);
                    ShowError(L.T("Package integrity check failed!\n\n{0}\n\nInstallation cannot proceed.", tampering),
                        L.T("Integrity Verification Failed"));
                    return PreInstallResult.Early(1);
                }
                StubLogger.Log("✅ Files verified again after the restart.");
            }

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
            // Only once: with UAC switched off the restarted copy has no more rights than this one.
            bool needsGlobalElevation = (mf.RequiresAdmin || anyFileNeedsAdmin)
                                        && !isElevatedResume && !ElevationHelper.IsRunningAsAdmin();
            if (needsGlobalElevation)
            {
                string reason = mf.RequiresAdmin
                    ? "package-level RequiresAdmin flag"
                    : $"{mf.Files.Count(f => f.RequiresAdmin)} installer(s) require admin rights";
                StubLogger.Log($"Admin rights required ({reason}) — relaunching elevated...");
                int? code = ElevationHelper.RestartElevated(tempDir, StubLogger.LogPath, _options);
                if (code == null) SaveLog(failed: true);
                return PreInstallResult.Early(code ?? StubOptions.ExitDeclined);
            }
            StubLogger.Log($"✅ Running as admin: {ElevationHelper.IsRunningAsAdmin()}");

            return PreInstallResult.Ready(tempDir, mf);
        }

        /// <summary>
        /// After the restart as administrator: the first copy lies where other programs of the user can write to, so
        /// it is deleted and the package unpacks itself again. Only a folder of this very package is deleted.
        /// </summary>
        private static void DropFirstCopy(string folder, string? manifestHash)
        {
            MoveLog(Path.Combine(Path.GetTempPath(), $"PackItPro_Stub_{Guid.NewGuid():N}.log"));
            try
            {
                if (string.Equals(IntegrityChecker.HashManifest(folder), manifestHash, StringComparison.OrdinalIgnoreCase))
                    CleanUp(folder);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                StubLogger.LogError("The first copy of the files could not be deleted", ex);
            }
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

        /// <summary>Installs what the window would have ticked, without a window. Starting a package with /quiet accepts the terms.</summary>
        private static int RunQuiet(string tempDir, PackageManifest manifest)
        {
            StubLogger.Log("");
            StubLogger.Log("STEP 5+: Silent run...");
            int code = InstallRun.QuietAsync(manifest, tempDir, InstalledApps.Checker()).GetAwaiter().GetResult();
            SaveLog(failed: code == StubOptions.ExitFailed);
            if (manifest.Cleanup) CleanUp(tempDir);
            return code;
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
            SaveLog(failed: exitCode != 0);
            if (manifest.Cleanup) CleanUp(tempDir);
            return exitCode;
        }
    }
}
