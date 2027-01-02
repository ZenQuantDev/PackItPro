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
| `AccessibilityTests` | a control Tab does not reach, buttons before the content, a window Esc does not close, rows without a name, the keys of the file list |
| `LocalizationTests` | texts without a translation, lost placeholders, plain text left in a window, a switch that misses something or changes another setting |
| `ThemeTests` | text with too little contrast, missing colors, custom color files |
| `ManifestTests`, `PackageTests`, `StubTests` | installer detection, arguments, package content, installed apps, running and exit codes; a finished package is started with `/quiet` |
| `ProjectTests`, `WingetTests` | damaged or strange project files, lost installers; what winget prints and writes, without starting it |
| `LawTests`, `StubLawTests` | rules that must hold for every input, see [below](#rules-instead-of-examples) |
| `StorageTests`, `UpdateServiceTests`, `VirusTotalClientTests` | damaged or hostile files, updates, scans |
| `DocsTruthTests`, `NoticesTests` | documents and workflows that no longer match the code: versions, servers in PRIVACY.md, links, licenses |

A new window needs a line in `ViewTests`; a test fails until it has one.

### Rules instead of examples

An example says "for this file the answer is 3". A rule says "for every file, unpacking gives back what was packed". Rules find the cases nobody
thought of. `LawTests` (PackItPro and the shared code), `StubLawTests` (StubInstaller) and two tests in `ManifestTests` work like this.

How the inputs are chosen:

- **All of them**, when there are few: every order of up to five command line words, every byte of a small package, all 216 mixes of three apps.
- **At the edges**, for numbers: just below, at and just above each limit.
- **Random**, when there are too many: `Law.ForRandom(cases, random => ...)` uses the seeds 0, 1, 2..., so each run tests the same cases.
  A failure names its seed; `new Random(seed)` brings the case back.

| Kind of rule | In math | Where |
| --- | --- | --- |
| There and back | open(save(x)) = x | package and its files, project file, Undo after Remove |
| Order | x = x; a swap turns the sign; x ≤ y and y ≤ z give x ≤ z | versions |
| Bigger stays bigger | a ≤ b gives f(a) ≤ f(b), and the error is at most half of the last digit | sizes on the screen |
| One limit | enough space passes, less does not, nothing in between flips back | disk check |
| Always true | order numbers are 0..n-1, no name twice, count ≤ limit, total = sum of the files | file list after any clicks |
| Twice is once | f(f(x)) = f(x) | key removal in logs, splitting of arguments |
| Order does not matter | hash(any order) = the same; any change gives another hash | files in both programs |
| Same as a simple version | the code = a slow, obvious way to get the answer | the window on the payload, paths, command lines, exit codes, "must work" |
| Nothing gets through | one changed, missing or extra byte is refused | the end of a package |

A new rule: say in one sentence what must always hold, get the expected answer in another way than the code does (a copy of the code proves
nothing), then break the code once and see the test fail.

The bytes of the installer program at the start of a package have no check of their own; only the packed files and what follows them do.

### On GitHub

- `ci.yml`, on every push and pull request: secret scan, known-vulnerable packages, build without warnings, tests, smoke test, and the same smoke test of the ARM64 build on an ARM64 PC. The run keeps the test results and the screenshots.
- `release.yml`, on a push to `master` with a new version: tests, x64, ARM64 and portable build, then the smoke test with the finished `PackItPro.exe`. The ARM64 program gets the same smoke test on an ARM64 machine.
  Only when all of that is green does the release become public.
- What else runs, and the steps of a release: [PUBLISHING.md](PUBLISHING.md).

Never test on your real data folders: use `--dev --home <folder>` ([DEV-CONTROL.md](DEV-CONTROL.md)).
Packages that install something, ask for administrator rights or create shortcuts belong in Windows Sandbox.

## By hand for v0.9.2

The automatic tests set these values themselves; nobody has tried them on a real PC yet.

- [ ] Turn a Windows contrast theme on and off while PackItPro and the window of a package are open.
- [ ] Windows text size at 150 % and 225 %, then start PackItPro and a package.
- [ ] A package with an app only for ARM64, one only for x64 and one that needs Windows 11: on a normal PC, on Windows 10 and on Windows 11 for ARM.
- [ ] A package with groups and a photo of your own.
- [ ] Export the settings, and import them on another PC.

## By hand before v0.9.0

- [x] Package with "Require administrator rights": it goes on after the prompt and finishes; the extracted folders in `%TEMP%\PackItPro` and
  `C:\Windows\Temp` are gone. (Sandbox with UAC on, 25-Dec-2026; Windows accepted the prompt by itself, nobody clicked it.)
- [x] The same, but the prompt is declined: a message, then nothing is left behind. (Windows Sandbox with UAC on, 25-Dec-2026; the prompt was closed
  by ending its process, nobody clicked **No**.)
- [ ] The same with a click on **No**.
- [x] Desktop, Start Menu and Startup shortcuts point to an app from the package (Windows Sandbox, 25-Dec-2026).
- [x] A real `.msi`, the Visual C++ runtime next to a newer one, and the WebView2 setup (Windows Sandbox, 25-Dec-2026).
- [x] A real `.msp` (a small test patch), and `.appx` and `.msixbundle` files from Microsoft (Windows Sandbox, 25-Dec-2026).
- [x] VirusTotal with a real key, 25-Dec-2026: a known file, a new one, a new one of 33 MB with a Russian name, a detected one (only its checksum was
  sent), a wrong key, cancelling, and the saved results after a restart. The key was in no log.
- [x] Update from the released 0.8.0 to 0.9.0 against a stand-in for GitHub (Windows Sandbox, 25-Dec-2026); the old key file is still read.
- [x] The same from the real GitHub release (by hand, 25-Dec-2026).
- [ ] A package on a Russian Windows: the installer window and the messages before it are in Russian.
- [ ] Antivirus check with a file that is really flagged. (In Windows Sandbox, 25-Dec-2026, there is no antivirus: the package says so in the log.)
- [x] Windows notification after a pack (Windows Sandbox, 25-Dec-2026).
- [ ] Windows notification after a scan.
- [x] Drag files in from Explorer, and drag rows to another place, with the mouse (Windows Sandbox, 25-Dec-2026).
- [x] A weak PC: Windows Sandbox with 2 GB, no graphics card, two cores held to 35 % and a 1366x766 screen: start in 9 s, about 240 MB, all windows,
  packing, also on a 910x510 screen (25-Dec-2026). Sandbox turns animations off; turn them on (`SPI_SETCLIENTAREAANIMATION`) to measure them.
- [ ] Main window on a real Windows 10. (Only simulated on Windows 11, without the background tint, 25-Dec-2026.)
- [x] Silent run in Windows Sandbox, 25-Dec-2026, with UAC off and on: install, update, "nothing to do", failure, unknown switch, and an
  administrator prompt that was closed by ending its process. Exit codes as in [SILENT.md](SILENT.md), nothing left behind.
- [x] 7-Zip 25.01 and 26.06 as `.msi`: "Update" and "Installed" in the package window (Windows Sandbox, 25-Dec-2026).
- [x] Search, download and update check with the real winget (25-Dec-2026, 7-Zip).
- [x] "Installed" for an app from winget that is not an `.msi`: Inno Setup (Windows Sandbox, 25-Dec-2026).
- [x] **Look for Updates** in a package that runs as administrator, with UAC on and a stand-in for winget (Windows Sandbox, 25-Dec-2026): the update runs without
  administrator rights, and goes on after the package is closed and its folder deleted.
- [ ] **Look for Updates** with the real winget and a real update.
- [ ] Click **No** at the administrator prompt of a silent run: exit code 1602.
- [x] Portable version in Windows Sandbox, 25-Dec-2026: install, start, pack, new drive letter, install over it, locked update button. Nothing left in
  the user profile, TEMP or the notification list.
- [x] Portable version inside the PortableApps.com platform 30.6.2: it is in the menu and starts (Windows Sandbox, 25-Dec-2026).
- [ ] Portable version from a real USB stick and on a second PC.
- [x] `PackItPro-arm64.exe` on an ARM64 machine of GitHub, 25-Dec-2026: every window opens, and two files are packed.
- [ ] A package on Windows 11 for ARM.
- [x] Installed with the real Scoop and the real winget from a local address: PackItPro starts and does not look for updates; Scoop also installed a
  "newer" version over it (Windows Sandbox, 25-Dec-2026).
- [ ] The same from the public release.
- [ ] The main window and a package with Narrator.
- [x] **Report Issue**: the log is on the Desktop (Windows Sandbox, 25-Dec-2026).
- [ ] **Report Issue**: the filled-in form in the browser. (Windows Sandbox had no browser, and GitHub asks for a login.)
- [x] winget on a PC without it, and its first use (Windows Sandbox, 25-Dec-2026). The first search failed once with 0x8A15000F and worked once;
  PackItPro now fetches the list and searches again, which only an automatic test has tried.
- [x] An old setup without a manifest that Windows starts only as administrator: it runs in its own folder (Windows Sandbox with UAC on, 25-Dec-2026).
