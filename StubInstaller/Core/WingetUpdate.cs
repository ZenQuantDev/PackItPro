// StubInstaller/Core/WingetUpdate.cs
using StubInstaller.Localization;
using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace StubInstaller.Core
{
    /// <summary>Updates the apps of this PC with winget, in a window of its own that shows the list and asks first.</summary>
    internal static class WingetUpdate
    {
        /// <summary>
        /// Through Explorer, so it runs as the person at the PC even when the package runs as administrator: winget then
        /// finds the apps of that person, and asks for administrator rights itself where an app needs them.
        /// </summary>
        public static void Start(string folder)
        {
            string script = Path.Combine(folder, "update_all.bat");
            File.WriteAllText(script, Script());
            using var _ = Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"\"{script}\"");
        }

        /// <summary>
        /// Everything after the first lines is one block: cmd reads it at once, so the package may delete the file while it runs.
        /// For the same reason the script leaves its folder.
        /// </summary>
        internal static string Script()
        {
            const string winget = "\"%LOCALAPPDATA%\\Microsoft\\WindowsApps\\winget.exe\"";
            return new StringBuilder()
                .AppendLine("@echo off")
                .AppendLine("chcp 65001 >nul")
                .AppendLine("cd /d \"%SystemRoot%\\System32\"")
                .AppendLine("(")
                .AppendLine("title PackItPro")
                .AppendLine($"if not exist {winget} (")
                .AppendLine(Echo(L.T("winget is not on this PC. Install \"App Installer\" from the Microsoft Store.")))
                .AppendLine("pause")
                .AppendLine("exit 1")
                .AppendLine(")")
                .AppendLine(Echo(L.T("Looking for updates...")))
                .AppendLine("echo.")
                .AppendLine($"{winget} upgrade --source winget --accept-source-agreements --disable-interactivity || (")
                .AppendLine("echo.")
                .AppendLine("pause")
                .AppendLine("exit 1")
                .AppendLine(")")
                .AppendLine("echo.")
                .AppendLine(Echo(L.T("Press a key to update these apps and accept their licenses. To leave them as they are, close this window.")))
                .AppendLine("pause >nul")
                .AppendLine("echo.")
                .AppendLine($"{winget} upgrade --all --silent --source winget --accept-source-agreements --accept-package-agreements")
                .AppendLine("echo.")
                .AppendLine("pause")
                .AppendLine("exit")
                .AppendLine(")")
                .ToString();
        }

        /// <summary>A bracket would end the block, and the other characters mean something to cmd.</summary>
        private static string Echo(string text)
        {
            foreach (char c in "^()&|<>") text = text.Replace(c.ToString(), "^" + c);
            return "echo " + text.Replace("%", "%%");
        }
    }
}
