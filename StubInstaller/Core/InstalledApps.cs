// StubInstaller/Core/InstalledApps.cs
using Microsoft.Win32;
using StubInstaller.Infrastrucure;
using StubInstaller.Shared;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;

namespace StubInstaller.Core
{
    internal enum InstallState
    {
        NotFound,       // not there, or the package does not say how to recognize it
        VersionUnknown, // there, but its version cannot be compared
        Older,
        SameOrNewer,
    }

    /// <param name="Key">Name of its key under "Uninstall" in the registry; for an .msi its product code.</param>
    internal record InstalledApp(string Key, string? Version);

    /// <summary>Looks for the apps of the package on this PC. Only by their codes: names could match the wrong app.</summary>
    internal static class InstalledApps
    {
        private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

        /// <summary>A check that reads the registry once.</summary>
        public static Func<DetectInfo?, (InstallState State, string? Version)> Checker()
        {
            var installed = new Lazy<IReadOnlyList<InstalledApp>>(ReadAll);
            return detect => detect == null ? (InstallState.NotFound, null) : Check(detect, installed.Value, RelatedProducts);
        }

        public static (InstallState State, string? Version) Check(
            DetectInfo detect, IReadOnlyList<InstalledApp> installed, Func<string, IEnumerable<string>> relatedProducts)
        {
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(detect.ProductCode)) keys.Add(detect.ProductCode);
            if (!string.IsNullOrWhiteSpace(detect.UpgradeCode)) keys.UnionWith(relatedProducts(detect.UpgradeCode));

            var found = installed.Where(a => keys.Contains(a.Key)).Select(a => (a.Version, Order: VersionText.Compare(a.Version, detect.Version))).ToList();
            if (found.Count == 0) return (InstallState.NotFound, null);
            if (found.FirstOrDefault(f => f.Order >= 0) is { Order: not null } same) return (InstallState.SameOrNewer, same.Version);
            var other = found.FirstOrDefault(f => f.Order != null);
            return other.Order != null ? (InstallState.Older, other.Version) : (InstallState.VersionUnknown, found[0].Version);
        }

        private static List<InstalledApp> ReadAll()
        {
            var apps = new List<InstalledApp>();
            foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32), (RegistryHive.CurrentUser, RegistryView.Default) })
            {
                try
                {
                    using var root = RegistryKey.OpenBaseKey(hive, view);
                    using var list = root.OpenSubKey(UninstallKey);
                    foreach (string name in list?.GetSubKeyNames() ?? [])
                    {
                        try
                        {
                            using var app = list!.OpenSubKey(name);
                            apps.Add(new(name, app?.GetValue("DisplayVersion")?.ToString()));
                        }
                        catch (Exception ex) when (ex is SecurityException or IOException or UnauthorizedAccessException)
                        {
                            StubLogger.Log($"[InstalledApps] '{name}' could not be read: {ex.Message}");
                        }
                    }
                }
                catch (Exception ex) when (ex is SecurityException or IOException or UnauthorizedAccessException)
                {
                    StubLogger.LogError($"The installed apps ({hive}, {view}) could not be read", ex);
                }
            }
            return apps;
        }

        /// <summary>Product codes of the installed versions of an .msi.</summary>
        private static List<string> RelatedProducts(string upgradeCode)
        {
            var codes = new List<string>();
            var code = new StringBuilder(39); // a GUID with braces and the final zero
            for (uint i = 0; MsiEnumRelatedProductsW(upgradeCode, 0, i, code) == 0; i++) codes.Add(code.ToString());
            return codes;
        }

        [DllImport("msi.dll", CharSet = CharSet.Unicode)]
        private static extern uint MsiEnumRelatedProductsW(string upgradeCode, uint reserved, uint index, StringBuilder productCode);
    }
}
