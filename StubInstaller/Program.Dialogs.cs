// StubInstaller/Program.Dialogs.cs
using StubInstaller.Localization;
using StubInstaller.Core;
using StubInstaller.Infrastrucure;
using System.IO;

namespace StubInstaller
{
    internal partial class Program
    {
        /// <summary>
        /// Shows a native error dialog and copies the log to the Desktop so
        /// users can find it without knowing where %TEMP% is.
        /// </summary>
        private static void ShowError(string message, string title)
        {
            try
            {
                string? desktopPath = StubLogger.TryCopyLogToDesktop(Constants.DesktopLogPrefix);
                if (desktopPath != null)
                {
                    message += L.T("\n\nLog saved to Desktop:\n{0}", Path.GetFileName(desktopPath));
                    NativeDialogs.SetClipboardText(desktopPath);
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
