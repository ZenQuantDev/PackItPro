// StubInstaller/ExitCodeClassifier.cs
// Maps installer exit codes to well-known outcomes.
// MSI reference: https://learn.microsoft.com/en-us/windows/win32/msi/error-codes
using StubInstaller.Localization;

namespace StubInstaller.Core
{
    internal enum ExitCodeResult
    {
        Success,
        SuccessRebootRequired,
        SuccessRebootInitiated,
        AlreadyInstalled,  // exit 8 (VCRedist AIO) or 1638 (WiX bundles, such as Microsoft's VCRedist)
        UserCancelled,
        AnotherInstallRunning,
        WrongArguments,    // exit 2: Inno/NSIS received wrong silent flag
        AccessDenied,      // exit 5: Win32 ERROR_ACCESS_DENIED
        Failure,
    }

    internal static class ExitCodeClassifier
    {
        /// <summary>
        /// Exit code 8 means "already installed" only for the VCRedist all-in-one packs. Inno Setup uses it for
        /// "cannot install before a restart" and Windows for "not enough memory", so other types count it as a failure.
        /// </summary>
        internal static ExitCodeResult Classify(int code, string installType) => code switch
        {
            0 => ExitCodeResult.Success,
            3010 => ExitCodeResult.SuccessRebootRequired,
            1641 => ExitCodeResult.SuccessRebootInitiated,
            8 when installType is "vcredist" or "exe" => ExitCodeResult.AlreadyInstalled,   // VCRedist AIO: all components already installed
            1638 when installType is "burn" or "vcredist" or "vcredist-ms" => ExitCodeResult.AlreadyInstalled, // the same or a newer version is there
            1602 => ExitCodeResult.UserCancelled,
            1618 => ExitCodeResult.AnotherInstallRunning,
            2 => ExitCodeResult.WrongArguments,     // Inno: setup cancelled (wrong silent flag)
            5 => ExitCodeResult.AccessDenied,       // Win32: ERROR_ACCESS_DENIED
            1603 => ExitCodeResult.Failure,            // MSI: fatal error (usually needs admin)
            _ => ExitCodeResult.Failure,
        };

        internal static bool IsSuccess(ExitCodeResult r) =>
            r is ExitCodeResult.Success
              or ExitCodeResult.SuccessRebootRequired
              or ExitCodeResult.SuccessRebootInitiated
              or ExitCodeResult.AlreadyInstalled;

        internal static string Describe(int code, string installType) => Classify(code, installType) switch
        {
            ExitCodeResult.Success => L.T("Success ({0})", code),
            ExitCodeResult.SuccessRebootRequired => L.T("Success, reboot required ({0})", code),
            ExitCodeResult.SuccessRebootInitiated => L.T("Success, reboot initiated ({0})", code),
            ExitCodeResult.AlreadyInstalled => L.T("Already installed — skipped ({0})", code),
            ExitCodeResult.UserCancelled => L.T("Cancelled by user ({0})", code),
            ExitCodeResult.AnotherInstallRunning => L.T("Another install running ({0})", code),
            ExitCodeResult.WrongArguments => L.T("Wrong silent arguments — repackage with correct args ({0})", code),
            ExitCodeResult.AccessDenied => L.T("Access denied — may need admin rights or file is locked ({0})", code),
            _ => L.T("Failed ({0})", code),
        };
    }
}