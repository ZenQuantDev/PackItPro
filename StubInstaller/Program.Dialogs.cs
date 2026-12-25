// StubInstaller/Program.Dialogs.cs
using StubInstaller.Localization;
using StubInstaller.Core;
using StubInstaller.Infrastrucure;
using System;
using System.IO;

namespace StubInstaller
{
    internal partial class Program
    {
        private static StubOptions _options = new(false, null);
        private static bool _logSaved;

        /// <summary>
        /// Makes the /log path complete and deletes the log of an earlier run. Done by the first copy, with the rights of
        /// the person: the one started as administrator only ever creates a new file. False when no log can be written there.
        /// </summary>
        private static bool PrepareLogFile(ref StubOptions options, bool isElevatedResume)
        {
            if (options.LogFile == null || isElevatedResume) return true;
            try
            {
                string path = Path.GetFullPath(options.LogFile);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.Delete(path);
                File.Create(path).Dispose(); // can a file be written there at all?
                File.Delete(path);
                options = options with { LogFile = path };
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return false; }
        }

        /// <summary>Copies the log to the /log file, else to the Desktop; a silent run without /log leaves one only after a failure.</summary>
        private static string? SaveLog(bool failed)
        {
            if (_options.LogFile == null)
                return _options.Quiet && !failed ? null : StubLogger.TryCopyLogToDesktop(Constants.DesktopLogPrefix);
            if (_logSaved || string.IsNullOrEmpty(StubLogger.LogPath)) return _options.LogFile;
            try
            {
                File.Copy(StubLogger.LogPath, _options.LogFile, overwrite: false);
                _logSaved = true;
                return _options.LogFile;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                StubLogger.LogError($"The log could not be written to {_options.LogFile}", ex);
                return null;
            }
        }

        /// <summary>
        /// Shows a native error dialog and copies the log to the Desktop so
        /// users can find it without knowing where %TEMP% is.
        /// </summary>
        private static void ShowError(string message, string title)
        {
            try
            {
                string? saved = SaveLog(failed: true);
                if (_options.Quiet) return;
                if (saved != null)
                {
                    message += _options.LogFile != null
                        ? L.T("\n\nLog: {0}", saved)
                        : L.T("\n\nLog saved to Desktop:\n{0}", Path.GetFileName(saved));
                    NativeDialogs.SetClipboardText(saved);
                }
                else if (!string.IsNullOrEmpty(StubLogger.LogPath))
                {
                    NativeDialogs.SetClipboardText(StubLogger.LogPath);
                    message += L.T("\n\n(Log path copied to clipboard)");
                }
            }
            catch { }

            NativeDialogs.ShowError(message, $"PackItPro — {title}");
        }
    }
}
