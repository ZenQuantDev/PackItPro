// StubInstaller/PrerequisiteChecker.cs
// Checks that stop a package with a clear message instead of a failure halfway.

using StubInstaller.Localization;

namespace StubInstaller.Core
{
    internal static class PrerequisiteChecker
    {
        private const int MinWindowsBuild = 18362; // Windows 10 version 1903

        // For the temporary files of the installers.
        private const long HeadroomMB = 512;

        /// <summary>
        /// Before anything is unpacked. Twice the size: one copy unpacked here, one installed. Only the drive of the
        /// folder is checked; where an installer puts its app is not known.
        /// </summary>
        internal static void CheckDiskSpace(string folder, long unpackedBytes, Action<string> log, long? freeBytes = null)
        {
            long neededMB = Math.Max(unpackedBytes * 2 >> 20, 100) + HeadroomMB;
            long availableMB;
            try { availableMB = (freeBytes ?? new DriveInfo(Path.GetPathRoot(folder)!).AvailableFreeSpace) >> 20; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return; } // unknown: do not block

            log($"   Disk: {availableMB} MB available, {neededMB} MB needed");
            if (availableMB < neededMB)
                throw new IOException(L.T("Not enough disk space: {0} MB available, {1} MB needed. " +
                    "Free at least {2} MB and try again.", availableMB, neededMB, neededMB - availableMB));
        }

        /// <summary>Null when Windows is new enough, else the message for the user.</summary>
        internal static string? CheckWindowsVersion(Action<string> log)
        {
            int build = Environment.OSVersion.Version.Build;
            log($"   Windows build: {build} (required: ≥ {MinWindowsBuild})");
            return build >= MinWindowsBuild ? null : L.T("Windows is too old: you have build {0}, " +
                "but {1} (build {2}) is required. " +
                "Please update Windows and try again.", build, "Windows 10 version 1903", MinWindowsBuild);
        }
    }
}
