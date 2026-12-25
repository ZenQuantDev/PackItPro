// StubInstaller/Core/NativeDialogs.cs
// Win32 message box and clipboard. The stub reports extraction, prerequisite and
// UAC errors before Avalonia starts, so these must not depend on it.
using System;
using System.Runtime.InteropServices;

namespace StubInstaller.Core
{
    internal static class NativeDialogs
    {
        private const uint MB_ICONERROR = 0x10, MB_ICONWARNING = 0x30, MB_ICONINFORMATION = 0x40;
        private const uint CF_UNICODETEXT = 13, GMEM_MOVEABLE = 0x0002;

        /// <summary>A silent run: nobody is there to close a message, so none is shown.</summary>
        internal static bool Quiet { get; set; }

        internal static void ShowError(string message, string title) => Show(message, title, MB_ICONERROR);
        internal static void ShowWarning(string message, string title) => Show(message, title, MB_ICONWARNING);
        internal static void ShowInfo(string message, string title) => Show(message, title, MB_ICONINFORMATION);

        private static void Show(string message, string title, uint icon)
        {
            if (!Quiet) _ = MessageBoxW(0, message, title, icon);
        }

        /// <summary>Puts text on the clipboard. Returns false when the clipboard is not available.</summary>
        internal static bool SetClipboardText(string text)
        {
            if (!OpenClipboard(0)) return false;
            try
            {
                EmptyClipboard();
                char[] chars = (text + '\0').ToCharArray();
                nint memory = GlobalAlloc(GMEM_MOVEABLE, (nuint)(chars.Length * sizeof(char)));
                if (memory == 0) return false;

                nint target = GlobalLock(memory);
                if (target == 0) { GlobalFree(memory); return false; }
                Marshal.Copy(chars, 0, target, chars.Length);
                GlobalUnlock(memory);

                // On success the system owns the memory.
                if (SetClipboardData(CF_UNICODETEXT, memory) != 0) return true;
                GlobalFree(memory);
                return false;
            }
            finally { CloseClipboard(); }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(nint owner, string text, string caption, uint type);
        [DllImport("user32.dll")] private static extern bool OpenClipboard(nint owner);
        [DllImport("user32.dll")] private static extern bool EmptyClipboard();
        [DllImport("user32.dll")] private static extern bool CloseClipboard();
        [DllImport("user32.dll")] private static extern nint SetClipboardData(uint format, nint memory);
        [DllImport("kernel32.dll")] private static extern nint GlobalAlloc(uint flags, nuint bytes);
        [DllImport("kernel32.dll")] private static extern nint GlobalLock(nint memory);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(nint memory);
        [DllImport("kernel32.dll")] private static extern nint GlobalFree(nint memory);
    }
}
