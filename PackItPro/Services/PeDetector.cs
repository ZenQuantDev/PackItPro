// PackItPro/Services/PeDetector.cs
using System;
using System.IO;
using System.Linq;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;

namespace PackItPro.Services
{
    /// <summary>What the headers and resources of a program say about it. Reads only those, however big the file is.</summary>
    internal static class PeDetector
    {
        /// <summary>The installer type by the name of a section, or null.</summary>
        public static (string Type, string Source)? TryDetect(string filePath)
        {
            try
            {
                using var pe = new PEReader(File.OpenRead(filePath));
                var sections = pe.PEHeaders.SectionHeaders.Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (sections.Contains(".wixburn")) return ("burn", "header");
                if (sections.Contains(".nsis")) return ("nsis", "header");
                if (sections.Contains(".msi")) return ("msi", "header");
                return null;
            }
            catch (Exception ex) when (ex is BadImageFormatException or IOException or UnauthorizedAccessException)
            {
                return null; // not a program, or a damaged one
            }
        }

        /// <summary>The application manifest, where a program asks for administrator rights; null when it has none.</summary>
        public static string? ReadManifest(string filePath)
        {
            nint module = LoadLibraryExW(filePath, 0, LoadAsDataFile); // nothing in the file is run
            if (module == 0) return null;
            try
            {
                nint resource = FindResourceW(module, 1, ManifestType);
                nint data = resource == 0 ? 0 : LockResource(LoadResource(module, resource));
                return data == 0 ? null : Marshal.PtrToStringUTF8(data, (int)SizeofResource(module, resource));
            }
            finally { FreeLibrary(module); }
        }

        private const uint LoadAsDataFile = 0x2 | 0x20; // LOAD_LIBRARY_AS_DATAFILE, ..._AS_IMAGE_RESOURCE
        private const nint ManifestType = 24;           // RT_MANIFEST

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint LoadLibraryExW(string path, nint file, uint flags);
        [DllImport("kernel32.dll")] private static extern nint FindResourceW(nint module, nint name, nint type);
        [DllImport("kernel32.dll")] private static extern nint LoadResource(nint module, nint resource);
        [DllImport("kernel32.dll")] private static extern nint LockResource(nint data);
        [DllImport("kernel32.dll")] private static extern uint SizeofResource(nint module, nint resource);
        [DllImport("kernel32.dll")] private static extern bool FreeLibrary(nint module);
    }
}
