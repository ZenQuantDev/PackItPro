# Security policy

## Supported version

Only the latest release gets fixes.

## What PackItPro does and does not protect

- A package runs the installers inside it with the rights of the person who starts it, or as administrator if the package asks for it. PackItPro does not make an installer safe.
- Packages and PackItPro itself are not code-signed. The SHA-256 checks find damaged or changed files, but they do not prove who made a package.
- After the restart as administrator, the package unpacks itself again into a folder only administrators can write to, and checks the files before it installs anything.
- Before the first app starts, the package lets the antivirus of the PC check the chosen files (Windows AMSI) and installs nothing if one is
  flagged. If no antivirus answers, or a file cannot be checked, the installation goes on and the log says so.
- The updater installs a new version only if it matches `SHA256SUMS.txt` of the same release. Both come from GitHub, so this finds damaged downloads, not a taken-over account.
- A VirusTotal scan lowers the risk. A clean result is not a guarantee.
- The VirusTotal API key is stored encrypted for your Windows account (DPAPI). Other programs that run under your account can still read it.

Only run packages from people you trust.

## Reporting security issues

If you find a security vulnerability in PackItPro:

1. **Do not** open a public GitHub issue
2. Use [GitHub's private vulnerability reporting](https://github.com/ZenQuantDev/PackItPro/security/advisories/new)
3. Include: affected version, description of the vulnerability, steps to reproduce
4. Reports are reviewed on a best-effort basis; no response-time guarantee is made
5. You will be credited in the security advisory (unless you ask to stay anonymous)

If the private form is not available, open an issue that only asks for a private channel, without details or exploit steps.
