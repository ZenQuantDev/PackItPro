// PackItPro/AppConstants.cs
using System;
using System.Collections.Generic;
namespace PackItPro
{
    internal static class AppConstants
    {
        // ── App identity ──────────────────────────────────────────────────────
        public const string AppName = "PackItPro";
        public const string CompanyName = "ZenQuant";

        // ── AppData file names ────────────────────────────────────────────────
        // All resolved at runtime as: Path.Combine(_appDataDir, XxxFileName)
        public const string CacheFileName = "virusscancache.json";
        public const string TrustStoreFileName = "trusted_hashes.json";

        // ── AppData sub-directories ───────────────────────────────────────────
        public const string LogsSubDir = "Logs";
        public const string CacheSubDir = "Cache";

        // ── GitHub repository ─────────────────────────────────────────────────
        public const string GitHubOwner = "ZenQuantDev";
        public const string GitHubRepo = "PackItPro";

        // ── Packaging limits ──────────────────────────────────────────────────
        public const int MinFilesInList = 1;
        public const int MaxFilesInList = 50;

        // ── VirusTotal ────────────────────────────────────────────────────────
        public const int MaxDetectionsToFlag = 72;

        /// <summary>One detection by these is enough, whatever "Min detections to flag" says. Names as VirusTotal writes them.</summary>
        public static readonly IReadOnlyList<string> TrustedEngines =
        [
            "Microsoft", "Google", "Kaspersky", "DrWeb", "BitDefender", "ESET-NOD32", "Sophos", "Symantec",
            "CrowdStrike", "Malwarebytes", "Avast", "AVG", "WithSecure", "TrendMicro",
        ];

        // ── Extensions the file list accepts and VirusTotal scans ─────────────
        // Shared between VirusTotalClient and MainViewModel so both sides
        // stay in sync. Add new extensions here only.
        public static readonly IReadOnlyCollection<string> ExecutableExtensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                ".exe", ".dll", ".bat", ".cmd", ".ps1", ".vbs", ".js",
                ".jar", ".msi", ".msp", ".msix", ".msixbundle", ".appx", ".appxbundle", ".com", ".scr", ".pif", ".gadget",
                ".application", ".msc", ".cpl", ".hta", ".reg",
                ".vb", ".vbe", ".jse", ".ws", ".wsf", ".wsc", ".wsh",
                ".lnk", ".inf", ".scf",
            };
    }
}