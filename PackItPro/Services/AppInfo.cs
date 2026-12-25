// PackItPro/Services/AppInfo.cs
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace PackItPro.Services
{
    /// <summary>What an installer says about itself. Only for showing: anybody can write any name into a file.</summary>
    public sealed record AppInfo(string? Name, string? Version, string? Publisher, byte[]? IconPng)
    {
        public static readonly AppInfo None = new(null, null, null, null);
        private const int IconSize = 48;

        /// <summary>Reads .exe and .msi files; nothing in them runs. Takes a moment, so not on the UI thread.</summary>
        public static AppInfo Read(string path)
        {
            try
            {
                if (MsiInfo.Read(path) is { } msi) return new(Clean(msi.ProductName), Clean(msi.ProductVersion), Clean(msi.Manufacturer), MsiIcon(path));
                if (!Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase)) return None;
                var file = FileVersionInfo.GetVersionInfo(path);
                return new(Clean(ManifestGenerator.ProductName(file)), Clean((file.ProductVersion ?? file.FileVersion)?.Split('+')[0].Replace(", ", ".").Replace(',', '.')), Clean(file.CompanyName), Icon(path));
            }
            catch (Exception ex)
            {
                Serilog.Log.Debug(ex, "Nothing could be read about {File}.", Path.GetFileName(path));
                return None;
            }
        }

        /// <summary>Only the name, of any file with a version resource. The package shows it to the other person.</summary>
        public static string? ReadName(string path)
        {
            try { return Clean(MsiInfo.Read(path)?.ProductName) ?? Clean(ManifestGenerator.ProductName(FileVersionInfo.GetVersionInfo(path))); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        }

        private static string? Clean(string? text)
        {
            text = string.Concat((text ?? "").Where(c => !char.IsControl(c))).Trim();
            return text.Length == 0 ? null : text;
        }

        private static byte[]? Icon(string path)
        {
            try
            {
                using var icon = System.Drawing.Icon.ExtractIcon(path, 0, IconSize);
                if (icon == null) return null;
                using var bitmap = icon.ToBitmap();
                using var png = new MemoryStream();
                bitmap.Save(png, ImageFormat.Png);
                return png.ToArray();
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException)
            {
                return null; // no icon, or a damaged one: the name still shows
            }
        }

        // An .msi keeps its icon as an .ico file or as a program with one; Windows reads both from disk only.
        private static byte[]? MsiIcon(string path)
        {
            if (MsiInfo.ReadIcon(path) is not { } data) return null;
            string temp = Path.Combine(Path.GetTempPath(), $"PackItPro_{Guid.NewGuid():N}.ico");
            try
            {
                File.WriteAllBytes(temp, data);
                return Icon(temp);
            }
            finally { File.Delete(temp); }
        }
    }
}
