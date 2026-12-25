// PackItPro/Services/MsiInfo.cs
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PackItPro.Services
{
    /// <summary>How Windows will know the app of an .msi file once it is installed.</summary>
    public record MsiInfo(string? ProductCode, string? UpgradeCode, string? ProductVersion)
    {
        /// <summary>Null for anything that is not a readable .msi. The file is only read, nothing in it runs.</summary>
        public static MsiInfo? Read(string path)
        {
            if (!Path.GetExtension(path).Equals(".msi", StringComparison.OrdinalIgnoreCase) || MsiOpenDatabaseW(path, 0, out uint database) != 0) return null;
            try { return new(Property(database, "ProductCode"), Property(database, "UpgradeCode"), Property(database, "ProductVersion")); }
            finally { _ = MsiCloseHandle(database); }
        }

        private static string? Property(uint database, string name)
        {
            uint view = 0, record = 0;
            try
            {
                if (MsiDatabaseOpenViewW(database, $"SELECT `Value` FROM `Property` WHERE `Property` = '{name}'", out view) != 0
                    || MsiViewExecute(view, 0) != 0 || MsiViewFetch(view, out record) != 0) return null;
                uint length = 0;
                var text = new StringBuilder(1);
                if (MsiRecordGetStringW(record, 1, text, ref length) is not (0 or ErrorMoreData)) return null;
                text.EnsureCapacity((int)++length);
                return MsiRecordGetStringW(record, 1, text, ref length) == 0 ? text.ToString() : null;
            }
            finally
            {
                if (record != 0) _ = MsiCloseHandle(record);
                if (view != 0) _ = MsiCloseHandle(view);
            }
        }

        private const uint ErrorMoreData = 234;

        // Handles of msi.dll are 32-bit numbers in a 64-bit process too.
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiOpenDatabaseW(string path, nint readOnly, out uint database);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiDatabaseOpenViewW(uint database, string query, out uint view);
        [DllImport("msi.dll")] private static extern uint MsiViewExecute(uint view, uint record);
        [DllImport("msi.dll")] private static extern uint MsiViewFetch(uint view, out uint record);
        [DllImport("msi.dll", CharSet = CharSet.Unicode)] private static extern uint MsiRecordGetStringW(uint record, uint field, StringBuilder value, ref uint length);
        [DllImport("msi.dll")] private static extern uint MsiCloseHandle(uint handle);
    }
}
