// StubInstaller/Core/AmsiScanner.cs
using StubInstaller.Infrastrucure;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace StubInstaller.Core
{
    /// <summary>
    /// Asks the antivirus of this PC about a file through AMSI, the scan interface of Windows. A PC without an antivirus
    /// that answers there is no reason to stop: only a clear "this is malware" is.
    /// </summary>
    internal sealed class AmsiScanner : IDisposable
    {
        private const int Malware = 32768;               // AMSI_RESULT_DETECTED; this and everything above
        private const int ChunkSize = 8 * 1024 * 1024;   // a big installer is not read into memory at once

        private readonly nint _context;

        private AmsiScanner(nint context) => _context = context;

        /// <summary>Null when Windows cannot scan.</summary>
        public static AmsiScanner? Open()
        {
            try
            {
                int error = AmsiInitialize("PackItPro", out nint context);
                if (error == 0) return new(context);
                StubLogger.Log($"[AMSI] Not available (0x{error:X8})");
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                StubLogger.Log($"[AMSI] Not available: {ex.Message}");
            }
            return null;
        }

        /// <summary>True only when the antivirus calls the file malware. A file that cannot be read or scanned is logged and passes.</summary>
        public bool IsMalware(string path, CancellationToken ct)
        {
            string name = Path.GetFileName(path);
            if (AmsiOpenSession(_context, out nint session) != 0) return false;
            try
            {
                using var file = File.OpenRead(path);
                var buffer = new byte[(int)Math.Min(ChunkSize, Math.Max(file.Length, 1))];
                int highest = 0;
                for (int read; (read = file.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false)) > 0;)
                {
                    ct.ThrowIfCancellationRequested();
                    int error = AmsiScanBuffer(_context, buffer, (uint)read, name, session, out int result);
                    if (error != 0)
                    {
                        StubLogger.Log($"[AMSI] {name}: not scanned (0x{error:X8})");
                        return false;
                    }
                    if (result >= Malware)
                    {
                        StubLogger.LogError($"[AMSI] {name}: the antivirus calls it malware ({result})", null);
                        return true;
                    }
                    highest = Math.Max(highest, result);
                }
                StubLogger.Log($"[AMSI] {name}: nothing found ({highest})");
                return false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                StubLogger.LogError($"[AMSI] {name} could not be read", ex);
                return false;
            }
            finally { AmsiCloseSession(_context, session); }
        }

        public void Dispose() => AmsiUninitialize(_context);

        [DllImport("amsi.dll", CharSet = CharSet.Unicode)] private static extern int AmsiInitialize(string appName, out nint context);
        [DllImport("amsi.dll")] private static extern void AmsiUninitialize(nint context);
        [DllImport("amsi.dll")] private static extern int AmsiOpenSession(nint context, out nint session);
        [DllImport("amsi.dll")] private static extern void AmsiCloseSession(nint context, nint session);
        [DllImport("amsi.dll", CharSet = CharSet.Unicode)]
        private static extern int AmsiScanBuffer(nint context, byte[] buffer, uint length, string contentName, nint session, out int result);
    }
}
