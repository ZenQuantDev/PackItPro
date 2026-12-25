# Testing

## Automatic

```powershell
dotnet test tests/PackItPro.Tests                                            # also runs in CI
dotnet run --project tools/PackItPro.DevMcp -- --home .dev-scratch --smoke   # walks through the windows, packs two files
```

The tests build real packages and open them with StubInstaller's code. VirusTotal, GitHub and winget are replaced by made-up answers; nothing goes to the network.

| Tests | What they catch |
| --- | --- |
| `ViewTests`, `InstallFlowTests` | broken bindings and controls without a name for screen readers, in every window; install, cancel and retry in StubInstaller. The windows are opened without a screen |
| `LocalizationTests` | texts without a translation, lost placeholders, plain text left in a window, a switch that misses something or changes another setting |
| `ThemeTests` | text with too little contrast, missing colors, custom color files |
| `ManifestTests`, `PackageTests`, `StubTests` | installer detection, arguments, package content, installed apps, running and exit codes; a finished package is started with `/quiet` |
| `ProjectTests`, `WingetTests` | damaged or strange project files, lost installers; what winget prints and writes, without starting it |
| `StorageTests`, `UpdateServiceTests`, `VirusTotalClientTests` | damaged or hostile files, updates, scans |
| `DocsTruthTests`, `NoticesTests` | documents and workflows that no longer match the code: versions, servers in PRIVACY.md, links, licenses |

A new window needs a line in `ViewTests`; a test fails until it has one.

### On GitHub

- `ci.yml`, on every push and pull request: secret scan, known-vulnerable packages, build without warnings, tests, smoke test. The run keeps the test results and the screenshots.
- `release.yml`, on a `v*` tag: tests, full build, then the smoke test with the finished `PackItPro.exe`. Only after that does it create the draft.
- What else runs, and the steps of a release: [PUBLISHING.md](PUBLISHING.md).

Never test on your real data folders: use `--dev --home <folder>` ([DEV-CONTROL.md](DEV-CONTROL.md)).
Packages that install something, ask for administrator rights or create shortcuts belong in Windows Sandbox.

## By hand before v0.9.0

- [x] Package with "Require administrator rights": it goes on after the prompt and finishes; the extracted folders in `%TEMP%\PackItPro` and
  `C:\Windows\Temp` are gone. (Sandbox with UAC on, 25-Dec-2026; Windows accepted the prompt by itself, nobody clicked it.)
- [ ] The same, but decline the prompt: a message, then nothing is left behind.
- [x] Desktop, Start Menu and Startup shortcuts point to an app from the package (Windows Sandbox, 25-Dec-2026).
- [x] A real `.msi`, the Visual C++ runtime next to a newer one, and the WebView2 setup (Windows Sandbox, 25-Dec-2026).
- [ ] A real `.msp` and `.msix`.
- [ ] VirusTotal with a real key: a known file, a new file, one above 32 MB.
- [ ] Update from an older version (needs a published release with `SHA256SUMS.txt`).
- [ ] A package on a Russian Windows: the installer window and the messages before it are in Russian.
- [ ] Antivirus check with a file that is really flagged. (In Windows Sandbox, 25-Dec-2026, there is no antivirus: the package says so in the log.)
- [ ] Windows notifications after a pack and a scan.
- [ ] Drag files in, and drag rows to another place, with the mouse.
- [x] Silent run in Windows Sandbox, 25-Dec-2026, with UAC off and on: install, update, "nothing to do", failure, unknown switch, and an
  administrator prompt that was closed by ending its process. Exit codes as in [SILENT.md](SILENT.md), nothing left behind.
- [x] 7-Zip 25.01 and 26.06 as `.msi`: "Update" and "Installed" in the package window (Windows Sandbox, 25-Dec-2026).
- [x] Search, download and update check with the real winget (25-Dec-2026, 7-Zip).
- [ ] "Installed" for an app from winget that is not an `.msi`.
- [ ] Click **No** at the administrator prompt of a silent run: exit code 1602.
- [ ] **Report Issue** up to the end: the log on the Desktop and the filled-in form in the browser.
- [ ] winget on a PC where it was never used, and on a PC without it.
