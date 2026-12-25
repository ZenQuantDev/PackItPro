// PackItPro/Services/CredentialStore.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Serilog;

namespace PackItPro.Services
{
    /// <summary>
    /// The VirusTotal key, encrypted for this Windows account (DPAPI). Works like NullWave's KeyStoreService.
    /// File layout: "PIPK", format version, protector id, encrypted JSON of names and keys. Before 0.9.0: only the encrypted key.
    /// </summary>
    internal static class CredentialStore
    {
        private const string KeyName = "VirusTotal";
        private const byte FormatVersion = 1;
        private const byte DpapiId = 2; // the number NullWave uses

        private static readonly string StorePath = Path.Combine(AppPaths.DataDir, "credentials.dat");

        // Adds a per-application part to the per-user encryption. Another value makes every stored key unreadable.
        private static readonly byte[] _entropy = Encoding.UTF8.GetBytes("PackItPro.VT.v1");

        /// <summary>Saves the key; an empty one deletes the file and everything set aside. Throws when the key could not be saved.</summary>
        internal static void SaveVirusTotalKey(string apiKey)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                if (!Directory.Exists(AppPaths.DataDir)) return;
                foreach (var file in Directory.GetFiles(AppPaths.DataDir, Path.GetFileName(StorePath) + "*"))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                    File.Delete(file);
                }
                return;
            }

            Directory.CreateDirectory(AppPaths.DataDir);
            bool unreadable = false;
            try
            {
                if (File.Exists(StorePath)) ReadKey();
            }
            catch (Exception ex) when (ex is CryptographicException or JsonException)
            {
                unreadable = true;
            }

            byte[] plain = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string> { [KeyName] = apiKey.Trim() });
            byte[] blob = [.. "PIPK"u8, FormatVersion, DpapiId, .. ProtectedData.Protect(plain, _entropy, DataProtectionScope.CurrentUser)];
            Array.Clear(plain);

            // Written next to the old file and flushed first: a power cut must not leave an empty key file.
            var temp = StorePath + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(blob);
                stream.Flush(flushToDisk: true);
            }

            if (unreadable) // it may be the key of another PC (portable version)
                Retry(() => { File.Move(StorePath, $"{StorePath}.bad-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}"); return true; });
            else if (File.Exists(StorePath))
                File.SetAttributes(StorePath, FileAttributes.Normal); // a read-only file cannot be replaced
            Retry(() => { File.Move(temp, StorePath, overwrite: true); return true; });
        }

        /// <summary>The key, or null if there is none or it cannot be read here. The file is never changed by reading.</summary>
        internal static string? LoadVirusTotalKey()
        {
            if (!File.Exists(StorePath))
                return null;

            try
            {
                return ReadKey();
            }
            catch (Exception ex) when (ex is CryptographicException or JsonException or IOException or UnauthorizedAccessException)
            {
                Log.Warning(ex, "The saved VirusTotal key cannot be read (damaged, in use, or saved by another account, PC or newer version). The file is left as it is.");
                return null;
            }
        }

        internal static bool HasStoredKey() => File.Exists(StorePath);

        /// <summary>True when a key is saved but cannot be read here.</summary>
        internal static bool IsUnreadable() => HasStoredKey() && LoadVirusTotalKey() == null;

        private static string? ReadKey()
        {
            byte[] blob = Retry(() => File.ReadAllBytes(StorePath));
            bool old = blob.Length < 6 || !blob.AsSpan(0, 4).SequenceEqual("PIPK"u8);
            if (!old && (blob[4] != FormatVersion || blob[5] != DpapiId))
                throw new IOException("The key file was written by a newer PackItPro.");

            byte[] plain = ProtectedData.Unprotect(old ? blob : blob[6..], _entropy, DataProtectionScope.CurrentUser);
            try
            {
                return old ? Encoding.UTF8.GetString(plain) : JsonSerializer.Deserialize<Dictionary<string, string>>(plain)?.GetValueOrDefault(KeyName);
            }
            finally
            {
                Array.Clear(plain);
            }
        }

        // An antivirus or a sync program holds a file for a moment.
        private static T Retry<T>(Func<T> action)
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    return action();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 5)
                {
                    Thread.Sleep(10 << attempt);
                }
            }
        }
    }
}
