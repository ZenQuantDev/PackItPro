// StubInstaller/Constants.cs
namespace StubInstaller.Core
{
    internal static class Constants
    {
        // ── Stub version — update with every release ──────────────────────────
        internal const string StubVersion = "1.6.0";
        internal const string StubBuildDate = "02-01-2027";

        // ── Command-line arguments ────────────────────────────────────────────
        internal const string ArgTempDir = "--temp-dir";
        internal const string ArgLogPath = "--log-path";
        internal const string ArgManifestHash = "--manifest-hash";

        // ── Well-known file names ─────────────────────────────────────────────
        internal const string ManifestFileName = "packitmeta.json";
        internal const string LogFileName = "install.log";
        internal const string DesktopLogPrefix = "PackItPro_install_log_";
    }
}