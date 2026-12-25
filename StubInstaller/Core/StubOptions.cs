// StubInstaller/Core/StubOptions.cs
using System;

namespace StubInstaller.Core
{
    /// <summary>What the person or script that starts a package can ask for. See docs/SILENT.md.</summary>
    internal record StubOptions(bool Quiet, string? LogFile)
    {
        internal const int ExitFailed = 1, ExitWrongSwitch = 87, ExitDeclined = 1602, ExitRestart = 3010;

        /// <summary>Null for a switch that does not exist, or /log without a file.</summary>
        public static StubOptions? Parse(string[] args)
        {
            var options = new StubOptions(false, null);
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (arg.StartsWith("--"))
                {
                    // Our own, passed to the copy started as administrator; each has a value after it.
                    if (arg is not (Constants.ArgTempDir or Constants.ArgLogPath or Constants.ArgManifestHash) || ++i >= args.Length) return null;
                }
                else if (Is(arg, "quiet")) options = options with { Quiet = true };
                else if (Is(arg, "log") && i + 1 < args.Length && args[i + 1].Trim() is { Length: > 0 } file && file[0] is not ('/' or '-'))
                {
                    options = options with { LogFile = file };
                    i++;
                }
                else return null;
            }
            return options;
        }

        /// <summary>For a command line with a mistake in it: a script must still not be stopped by a message.</summary>
        public static bool WantsQuiet(string[] args) => Array.Exists(args, a => Is(a, "quiet"));

        private static bool Is(string arg, string name) =>
            arg.Length == name.Length + 1 && arg[0] is ('/' or '-') && arg.EndsWith(name, StringComparison.OrdinalIgnoreCase);
    }
}
