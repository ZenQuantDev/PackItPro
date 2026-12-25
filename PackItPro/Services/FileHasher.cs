// PackItPro/Services/FileHasher.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace PackItPro.Services
{
    public static class FileHasher
    {
        public static byte[] ComputeFileHash(string filePath, CancellationToken ct = default)
        {
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using var stream = File.OpenRead(filePath);
            var buffer = new byte[1 << 20];
            int read;
            while ((read = stream.Read(buffer)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                sha.AppendData(buffer, 0, read);
            }
            return sha.GetHashAndReset();
        }

        public static string ComputeFileHashString(string filePath)
        {
            var bytes = ComputeFileHash(filePath);
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>
        /// Computes a deterministic SHA256 over an explicit list of source file paths.
        /// Used by Packager when source files are not copied to a temp directory —
        /// we hash by explicit list rather than directory scan.
        ///
        /// Algorithm matches IntegrityChecker.ComputeDirectoryHash of StubInstaller: per-file entry =
        /// SHA256(UTF8(filename) ++ rawFileHash), final = SHA256(sorted entries).
        ///
        /// The manifest file is always excluded — it cannot be part of its own hash.
        /// </summary>
        public static byte[] ComputeFileListHash(
            IEnumerable<string> sourceFilePaths,
            string manifestPath,
            CancellationToken ct = default)
        {
            if (sourceFilePaths == null) throw new ArgumentNullException(nameof(sourceFilePaths));

            using var sha256 = SHA256.Create();
            var perFile = new List<byte[]>();

            foreach (var filePath in sourceFilePaths)
            {
                string fileName = Path.GetFileName(filePath);

                // Exclude manifest and log — matches the exclusions of StubInstaller
                if (fileName.Equals("packitmeta.json", StringComparison.OrdinalIgnoreCase)) continue;
                if (fileName.Equals("install.log", StringComparison.OrdinalIgnoreCase)) continue;
                if (filePath.Equals(manifestPath, StringComparison.OrdinalIgnoreCase)) continue;

                byte[] fileHash;
                try { fileHash = ComputeFileHash(filePath, ct); }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    throw new IOException(
                        $"Cannot hash '{filePath}' — package cannot be built with an unreadable file. " +
                        "Ensure the file is not locked and you have read permissions.", ex);
                }

                // Key = bare filename — matches the ZIP entry name and post-extraction layout
                var pathBytes = System.Text.Encoding.UTF8.GetBytes(fileName);
                using var ms = new MemoryStream(pathBytes.Length + fileHash.Length);
                ms.Write(pathBytes, 0, pathBytes.Length);
                ms.Write(fileHash, 0, fileHash.Length);
                ms.Position = 0;
                perFile.Add(sha256.ComputeHash(ms));
            }

            if (perFile.Count == 0)
                throw new InvalidOperationException(
                    "No hashable files in list. Cannot compute integrity hash.");

            // Byte-level lexicographic sort — deterministic regardless of input order
            perFile.Sort((a, b) =>
            {
                int len = Math.Min(a.Length, b.Length);
                for (int i = 0; i < len; i++) { int d = a[i].CompareTo(b[i]); if (d != 0) return d; }
                return a.Length.CompareTo(b.Length);
            });

            using var final = new MemoryStream(perFile.Count * 32);
            foreach (var h in perFile) final.Write(h, 0, h.Length);
            final.Position = 0;
            return sha256.ComputeHash(final);
        }
    }
}