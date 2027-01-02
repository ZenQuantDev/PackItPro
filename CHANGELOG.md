# PackItPro — Changelog

## v0.9.2

16-Jan-2027. StubInstaller: v1.5.1 → v1.6.0

### New

- **Contrast themes of Windows**: while one is on, PackItPro and the window of a package use its colors.
- **Text size of Windows** (Settings > Accessibility > Text size): all texts grow with it, and the windows open wider. A change counts from the next start on.
- **Limits for one app** (App options): only for PCs with an x64 or an ARM64 processor, and only for Windows 11. On other PCs the package shows the app with the reason, and it cannot be chosen.
- **Groups** (App options): the window of a package shows the apps under headings such as "Internet" or "Photo", and a box next to a heading ticks the whole group. The order of installation stays the same.
- **A picture** above your welcome text (Package Settings > Package Window). PackItPro draws it anew, so the place and date that a camera saves in a photo do not get into the package.
- **Settings > Export Settings** and **Import Settings** carry your settings to another PC. The VirusTotal key, the trusted files and the known projects stay out of the file.

### Fixed

- The log of a package no longer contains the Windows user name of the person who ran it.

## v0.9.1

02-Jan-2027. StubInstaller: v1.5.0 → v1.5.1

### New

- **+ Add** above the file list. The empty list also offers **Add from winget** and **Open Project**.
- **The file list shows the real icon and name of each app**, with its version and maker below. They come from the installer itself, and nothing in it runs for that.
- **A bar under the list** shows what takes the space in the package.
- **A small preview** in Package Settings shows the window of the package while you type its title and welcome text.
- **Progress for each app** while packing, with a check mark when it is in.
- **A card for the finished package** with **Copy Path** and **Open Folder**, in place of the "Package Created" window.
- Files dragged over the window get a clear drop area with their number.
- **Undo Remove** in the status line after a file was removed.
- **Not scanned** next to **Pack Now**, in place of the yellow dot: a click scans the files, or asks for the VirusTotal key when there is none.
- **Cancel** while a scan or a pack runs. A cancelled pack leaves nothing behind and keeps an older package of the same name.
- **Offer updates with winget** (was "Include Winget Updater"): when all apps are installed, the package offers to update the apps on that PC. It opens a
  window that lists the updates and asks first. Until now the script was in the package, but nothing started it.
- The menus mark the theme and the language in use.
- **The file list works with the keyboard:** Alt+Up and Alt+Down change the order, F2 edits the arguments. Both are in the menu of a row as well.
- **Scoop** can install and update PackItPro from a file in the release ([packaging/scoop](packaging/scoop/README.md)).

### Changed

- **The menu is in the title bar**, which leaves more room for the list.
- On Windows 11 the background takes on a light tint of the wallpaper (Mica).
- **The sections of Package Settings and the Package Summary fold.** A closed one shows in one line what is set, and PackItPro remembers which are open.
- Rows have a handle for dragging, and the empty list has three app tiles above its icon.
- Text boxes have a clearer border, and the hints in them are easier to read.
- A package shows the product name of an `.msi` instead of its file name.
- **Package Settings:** a line under each option says what it does, in place of the (i) icons.
- The selected file has a rose line and background.
- Buttons give a little when pressed. Buttons, progress bars, the list and the pulsing icon of the empty list keep still when animations are turned off in Windows.
- **All windows except the main one have one look:** a strip with icon and title on top, the content, and a strip with the buttons at the bottom.
- **Update window:** the release notes are shown with headings, lists and links instead of raw Markdown.
- **About** opens the changelog, user guide, privacy page, license and third-party notices inside PackItPro. They are part of the program, so they
  also open without internet, and they exist in English only.
- **Shortcuts:** each one is a single line; **Edit** opens its fields.
- **PackItPro Settings** can change the output folder.
- PackItPro Settings, the notice before packing and the update window are as tall as their content, so they only scroll on a small screen or with long release notes.
- On a wide screen the file list gets the extra space; **Package Settings** stays at most 640 wide.
- **VirusTotal API Key** links to the page where the key is.
- **The window of a package** ends with the list of apps and the result of each one. A needed restart is announced above it.

### Fixed

- **Screen readers** read a file or a found app by its name instead of an internal one, find the headings, and speak when a window opens.
- **Tab** goes through every window from top to bottom. It used to start at the buttons at the bottom, and it did not get past the first link in a text.
- PackItPro does not look for updates by itself when winget or Scoop installed it. **Check for Updates** then shows the command to use.
- The update window says in plain sight why it cannot install, instead of only in a hint under the mouse.
- Without a graphics card (old PCs, virtual machines) the pulsing icon alone kept one to two processor cores busy. It needs about a tenth of that now, and the spinner redraws less often as well.
- Every window fits the screen. On a small or strongly scaled one (1920×1080 at 200 %), **Pack Now** and the buttons of taller windows were below its edge.
- The question after an unexpected error showed a trash can; it shows a warning now.

## v0.9.0

25-Dec-2026. StubInstaller: v1.4.0 → v1.5.0

### New

- **PackItPro and StubInstaller moved from WPF to Avalonia and from .NET 8 to .NET 10**, with all
  NuGet packages updated. Same panels, menus and dialogs, with new colors, fonts and icons.
  Custom theme packs (`.xaml` color files) still load.
- **StubInstaller is smaller:** 47 MB instead of 68 MB, so every package shrinks by the same amount.
- **Fixed on the way:** the shortcut Location list now changes the location; files from Explorer can
  be dropped on a list that already has files; a row dragged down lands where the line shows; startup
  no longer runs twice.
- The updater and the Help menu use the project's current GitHub address. **Documentation** opens the
  README; the wiki it used to open does not exist. **About** names the real license, MIT.
- README and changelog moved to the top folder of the repository. New: a [user guide](docs/GUIDE.md) and pictures in the README.
- **New log files:** one per day in `%LocalAppData%\PackItPro\Logs`, errors also in a file of their own; old ones are deleted. Your
  VirusTotal key and user folder are taken out. `packitpro.log` and `Logs\crash.log` are no longer used and can be deleted.
- **Russian**, next to English: **Settings > Language**, applied at once and saved. Without a choice PackItPro uses the language of Windows.
  The installer window of a package always uses the language of the Windows it runs on. Logs stay English.
- **Crash report on the Desktop** when PackItPro has to close because of an error. It is not sent anywhere.
- **Licenses of the bundled components** in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md), embedded in PackItPro and in every package, with links
  in **About**. New: [PRIVACY.md](PRIVACY.md).
- **New logo:** an open box with three installers in it. PackItPro and the installer window use it.
- **Finished packages have the PackItPro icon** instead of the empty Windows one.
- **ARM64:** `PackItPro-arm64.exe` for PCs with an ARM processor. Its packages stay x64, so they run on both kinds of PC. The updater takes only
  the file for its own processor.
- **Portable version** in the format of PortableApps.com: everything stays in its own `Data` folder, also when the drive letter changes
  ([packaging/portableapps](packaging/portableapps/README.md)).
- **Screen readers** get a name for the file list, the output name, the compression level and the progress bars.
- **For development:** tests that also run before every release, and an MCP server that drives a PackItPro started with `--dev` ([docs/DEV-CONTROL.md](docs/DEV-CONTROL.md)).

### New in the packager

- **Projects:** **File > Save Project** keeps the list, arguments, shortcuts and options in a `.packitpro` file, **Open Project** brings them back.
  Files in the folder of the project are found again when the folder moves. A project that was not saved on this PC shows its arguments,
  shortcut targets and files on other computers first, before anything is touched.
- **Add from winget:** search Microsoft's app list by name, download the installer and add it with its silent arguments. The window shows the
  license and names other apps it needs. It also works when winget was never used on that PC. Apps that come only as a `.zip` are refused.
- **Tools > Check Installers for Updates** looks for newer versions of the installers that came from winget and replaces them in the list.
- **App options** for each file: **Optional** (starts unticked), **Must work** (if it fails, the apps after it are not installed) and a note for
  the other person.
- **Your own title and welcome text** in the package window.
- **Well-known scanners count more:** one detection by Microsoft, Kaspersky, ESET or another of 14 well-known scanners on VirusTotal marks a file
  as infected, whatever **Min detections to flag** says. Such a file cannot be marked as trusted; point at its label to see which scanner it was.
- **Undo Remove** (Ctrl+Z) brings back removed files, also after **Clear All**.
- **Report Issue** puts a copy of the cleaned log on the Desktop and opens the bug form with both versions filled in. Nothing is sent by itself.

### New in the installer (StubInstaller)

- **Already installed:** apps that are there in the same or a newer version start unticked, older ones show "Update: 25.01 → 26.06". It works
  for `.msi` files and for installers from winget; other apps look as before.
- **Silent run:** `MyPackage.exe /quiet /log <file>` with an exit code for scripts ([docs/SILENT.md](docs/SILENT.md)).
- **Retry** after a failed "must work" app also runs the apps that were held back.
- **Antivirus check:** before the first app starts, the package asks the antivirus of that PC (Windows AMSI) about every chosen file. If it
  flags one, nothing is installed. A PC without an antivirus that answers installs as before.

### Changed

- Unknown command line switches stop a package. They were ignored before.
- Both programs load Windows files only from the Windows folder, never from the folder they were started in.

### Fixed in the packager

- **VirusTotal results are read correctly.** Before, every file counted as having no detections. A file is uploaded only when VirusTotal
  does not know it, no longer after a wrong key or a used-up quota. Files up to 650 MB work (tried with a real key and 33 MB), and a cancelled scan no longer blocks the next one.
- **The VirusTotal key is stored more safely:** a power cut while saving no longer destroys it, a locked key file no longer stops the start, and
  a key that cannot be read on this PC is reported. The key window shows dots, and a replaced key stays hidden in the logs too.
- **Apps install in the order of the list**, not in alphabetical order.
- Settings that could not be saved or loaded, and broken color themes, are written to the log. Before, nobody could see it.
- **Saved settings show up after the start**, and the file limit and the theme are saved.
- **Errors are shown in a dialog.** An error raised by **Retry** no longer disappears at once.
- The message about nothing to scan names an option that exists.
- Two files with the same name are refused; one used to replace the other. Every skipped file is listed with the reason.
- Overwriting a package that is in use keeps the old one. The output name is no longer cut at its end.
- Files marked as trusted are no longer written into the package as "clean".
- `.msp`, `.msix`, `.msixbundle`, `.appx` and `.appxbundle` can be added.
- **A package of 4 GB or more is refused with a clear message.** Windows cannot start such a file.
- **A file that changed after its scan is no longer called clean** in the package, and the warning before packing also counts failed scans.
- After a wrong VirusTotal key or a used-up quota the scan stops instead of trying every other file.
- A file removed from the list during a scan is no longer sent to VirusTotal.
- A file whose trust was removed in the settings no longer keeps the "Trusted" label after a new scan.
- Folders are refused with a clear reason, and the start screen no longer offers to drop them.
- The message after saving the VirusTotal key says that the key is sent to VirusTotal.
- The updater works in folders with `[` or `]` in their name, and starts the old version again if the update fails.
- **Closing the window while packing asks first** and deletes the unfinished files.
- Detecting the installer types no longer freezes the window while packing, nor loads a big file into memory.
- A package with `.msi` files, or with big installers that ask for administrator rights, asks once at the start instead of for
  each app.
- A file marked as trusted that changes afterwards is no longer trusted when packing.
- Packing works when the saved output folder is gone; the folder is chosen in the save dialog anyway.
- **"Default file name"** in the settings is kept, and each new package starts with it.
- The updater downloads only `PackItPro.exe`; the installer program is inside it.
- A file just below 1 MB is shown as "1 MB", not as "1024 KB"; the same in the installer window.
- **Installers cannot change while they are packed.** One that was replaced in the middle made a package that refused to install as administrator.
- A package can no longer replace one of its own installers when it gets the same name in the same folder.
- **Remove trust** also works when the file was changed or deleted since. Before, the old content stayed trusted.
- Saving the settings no longer changes the name of the package you are making, or of the open project.
- No update can start while a package is being made or a scan runs; it would close PackItPro in the middle.
- Trust that is removed in the settings window also ends for the files in the list. Before, they still counted as trusted.
- Ctrl+K and Ctrl+Shift+S use the name and arguments you are still typing. Before, the last box was only read after a click somewhere else.
- The scan result counts only clean files as "Clean", not failed and trusted ones. An exported list no longer shows the numbers of an earlier scan.
- With "Scan on add", files added while a scan runs are scanned after it. Before, they were never scanned.
- A detection limit of 0 in a `settings.json` edited by hand no longer marks every file as infected.
- The updater no longer offers 0.9.0.0 as an update for 0.9.0.
- When GitHub does not answer, the update window shows an error and can be used again. Before, it stayed locked at "Downloading".
- **Check Installers for Updates** also offers versions that are not made of numbers only, such as "26.02-v1.5.7". Before, it called the old one the newest.
- Adding the first file no longer unpacks the installer program just to know its size.
- The updater needs a matching `SHA256SUMS.txt` in the release and refuses a file that differs.

### Fixed in the installer (StubInstaller)

- **Shortcuts are created**, unless the program they point to is not there.
- **Cancel is reported as cancelled**, not as a success. Closing the window during an installation stops after the current app
  instead of deleting its files under it.
- **`.ps1`, `.vbs`, `.js`, `.reg`, `.jar`, `.msix` and `.msp` files are started with the right program.**
- **Retry Failed** after a cancelled installation no longer reports "All apps installed" while others were skipped.
- After the restart as administrator the package unpacks itself again into a folder only administrators can write to, so no other
  program can swap a checked installer. A changed package stops the installation.
- The extracted files are deleted at the end, also after an error or a declined administrator prompt.
- The result after a failure points to the log; it used to promise details below that are not there.
- **The WebView2 setup is recognized** and gets the arguments it knows, `/silent /install`.
- A Visual C++ runtime or another WiX bundle that is already there in a newer version (exit code 1638) counts as "already installed".
- Shortcuts of the installed apps are created after a cancelled installation too.
- Exit code 8 counts as "already installed" only for the Visual C++ bundle; from an Inno Setup installer that needs a restart first, or an
  unknown `.exe`, it is now a failure.
- Free disk space is checked before anything is unpacked, not after.
- **`.bat` and `.cmd` files with `pause` in them no longer hang** until the time limit and then count as failed. Nobody could see the question.
  A script that uses `timeout` keeps its input, because that command needs one.
- **When Windows Installer is busy** with another installation (exit code 1618), the package tries again every 10 seconds, for two minutes.
- The log has the last lines a failed app printed; some could be missing.
- An old setup that Windows itself wants to run as administrator starts in the folder of its files too, so arguments can name a file next to it.
- The log is found on a Desktop moved by OneDrive.

## v0.8.0

09-Apr-2026

- **Light theme** next to the dark one, switchable in the app, and custom color packs from a themes folder.
- **Shortcuts manager:** define Desktop, Start Menu or Startup shortcuts for a package. They are saved in
  the package; StubInstaller does not create them yet.
- The updater also downloads `StubInstaller.exe` when the release has it.
- Better error handling and logging, smoother drag and drop in the file list, UI polish.

## v0.7.4

### StubInstaller: v1.3.5 → v1.4.0

#### New Features
- **Per-file VT scan results in stub UI:** `VT: ✓` / `VT: ✗` / `VT: —` badge shown on every
  row in the selection phase. `PackagingCommandHandler` now maps `FileStatusEnum` to
  `"clean"` / `"infected"` / `null` and passes it through `ManifestGenerator.FileEntry`.
  `ManifestGenerator.ManifestFile` gains a `ScanResult` field written to `packitmeta.json`.
- **Per-file `RequiresAdmin` detection:** `ManifestGenerator.DetectRequiresAdmin` scans the
  first 512 KB of every EXE for `requireAdministrator` / `highestAvailable` in the embedded
  PE application manifest XML. Files that need UAC are flagged in the manifest at packaging
  time. The stub `InstallerRunner` reads the flag and routes those installers through
  `UseShellExecute=true` + `Verb="runas"`.
- **Auto-elevation retry on `Win32Exception` (error 740):** If an installer throws
  `ERROR_ELEVATION_REQUIRED` at runtime (because the packager didn't detect the UAC manifest),
  `InstallerRunner` now catches `Win32Exception` with `NativeErrorCode == 740` and
  automatically retries via `RunExeElevatedAsync`. Fixes 7-Zip, dxwebsetup, JDK, Modrinth,
  NetFxRepairTool, OBS, Steam, VCRedist, VLC on non-admin accounts.
- **Inno Setup tail-scan detection:** Inno installers store their `"Inno Setup Setup Data"`
  signature at the *end* of the binary, not the beginning. `ManifestGenerator` now reads the
  last 512 KB as well as the first. Git, ShareX, VS Code Setup, and InnoSetup itself are now
  correctly detected as `inno` (silent args `/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART`)
  instead of falling through to the generic `/S` fallback. Detection source is `"content"`.
- **Custom checkboxes throughout stub UI:** All checkboxes (disclaimer acceptance and
  selection-list rows) now use the same `ControlTemplate` as PackItPro's
  `SettingCheckBoxStyle`: 16×16 rounded border, SVG checkmark, accent fill on check,
  hover highlight. Previously the row checkboxes used the default WPF chrome.
- **Stub disclaimer phase:** `MainInstallViewModel` gains a `Disclaimer` phase shown before
  the app list. Three clause cards (third-party software, silent installation, no warranty)
  with an accept checkbox. Install cannot proceed until the user ticks the box.
- **Reboot-required banner:** `InstallerRunner` sets `RebootRequired = true` on exit codes
  3010 / 1641. The stub complete screen shows an amber warning card.

#### Bug Fixes
- **`ProgressBar` `OneWay` binding:** `OverallPercent` and all tooltip `<Run>` bindings now
  use `Mode=OneWay`. Without this, WPF throws `InvalidOperationException` on window open
  (read-only property + TwoWay default) and on first tooltip hover (`FileName`, `TypeBadge`,
  etc.). Crash reproduced on every VM test; now fixed.
- **`IsDisclaimerPhase` missing declaration:** `OnPropertyChanged(nameof(IsDisclaimerPhase))`
  was called in the `Phase` setter but the computed property was never declared. Compile error.
- **`FileHasher.ComputeFileListHash` added:** `Packager` called this method but it didn't
  exist in `FileHasher`. Compile error. New method hashes an explicit file path list
  (instead of a directory scan) with the same algorithm as `ComputeDirectoryHash`.
- **`InstallerDetector` missing `using System`:** `Array.Empty<string>()` failed to compile
  because the file had no `using` statements.
- **`ManifestGenerator` local `ManifestFile` missing `ScanResult` and `JsonPropertyName`:**
  The local model class in `ManifestGenerator.cs` didn't have the `ScanResult` property, so
  VT results were never written to the manifest. All fields now have explicit
  `[JsonPropertyName("camelCase")]` attributes matching `Manifest.cs`, making the two
  independent of deserialisation case-sensitivity settings.
- **`ManifestValidator.cs` Windows-1252 encoding:** Bullet (`0x95`) and em-dash (`0x97`)
  bytes in string literals caused garbled error messages when compiled as UTF-8. File
  rewritten as UTF-8; redundant `using PackItPro.Services` self-reference removed.
- **`PackagingCommandHandler` discarded Notes and ScanResult:** Was still calling the
  `List<string>` Packager overload. Now builds `List<ManifestGenerator.FileEntry>` with
  `FilePath`, `Notes`, and `ScanResult` per file.
- **`level="requireAdministrator"` string literal compile error:** Unescaped quotes inside
  a string in `DetectRequiresAdmin` — `level="requireAdministrator"` was parsed as
  identifier `level` followed by string `requireAdministrator`. Fixed to
  `"level=\"requireAdministrator\""`.
- **Dead `_rebootRequired` field removed:** `Program.cs` had a `private static bool
  _rebootRequired` field and two dead methods (`LogCompletionBanner`, `BuildCompletionMessage`)
  that referenced it. All called only from `RunFromStep5Async` which was deleted when the
  WPF flow replaced the console install loop. Removed.
- **`packageName` sanitised in `Packager`:** Characters invalid in Windows filenames are
  replaced with `_` before the output path is constructed. Prevents `File.Move` throwing
  `ArgumentException` on unusual package names.

#### Integrity
- **Payload hash verified before extraction:** `PayloadExtractor` does a sequential
  forward-reading hash pass over the ZIP bytes before opening `ZipArchive`. The old approach
  hashed inside `ZipArchive` extraction which reads the Central Directory first (non-sequential)
  producing a different hash from what `ResourceInjector` wrote. Guaranteed mismatch on every
  machine. Fixed with two-pass approach.

### PackItPro

#### New Features
- **VirusTotal 429 / quota error handling:** `VirusTotalClient.GatedRequestAsync` now wraps
  every HTTP call in `ExecuteWithRetryAsync`. On `429 Too Many Requests` it backs off 60
  seconds and retries once. A second 429 throws a clear "daily quota may be exhausted" message.
  `401 Unauthorized` gives "check your API key"; `403 Forbidden` gives "daily quota exhausted".
  Previously all three produced a raw `HttpRequestException` with no actionable guidance.
  File upload now uses explicit status checking instead of `EnsureSuccessStatusCode` so the
  status code is always available to the retry wrapper.

#### Removed (dead settings)
- **`VerifyIntegrity` setting removed:** `AppSettings.VerifyIntegrity`, the corresponding
  `SettingsViewModel` property, `SettingsHandler` write-back, and the settings window checkbox
  are all removed. The setting was saved and displayed but never read by `Packager` or the stub.
  The real integrity check is the payload SHA-256 in the EXE footer, which is always verified.
- **`UseLZMACompression` alias removed:** `AppSettings.UseLZMACompression` was a backward-
  compatibility alias for `CompressionMethod == Maximum` added before `CompressionMethodEnum`
  existed. `Packager` uses `CompressionLevel` (int); this alias was never read. Removed from
  `AppSettings` and `SettingsViewModel`.

#### Validator
- **`TimeoutMinutes` cap raised from 120 → 240:** Large enterprise installers (Office, game
  engines) can legitimately exceed 2 hours. The old 120-minute hard cap was arbitrary; raised
  to 240 minutes (4 hours).



## v0.7.3

### Fixes
- **Disclaimer now shows on every pack:** `AppSettings.DisclaimerAccepted` defaulted to
  `true`, meaning the disclaimer never appeared — not even once. Default changed to `false`.
  The "Do not show again" suppress path has been removed entirely; the disclaimer is a
  lightweight acknowledgement and is now shown unconditionally before every pack.
- **`out _` discard compile error fixed:** `PackagingCommandHandler` used `out _` for the
  `suppressFuture` parameter of `DisclaimerWindow.Show`. The compiler could not resolve the
  type and emitted `CS1503: cannot convert from 'out object' to 'out bool'`. Changed to
  `out bool _`.
- **`PackagingCommandHandler` memory leak fixed:** Three anonymous `PropertyChanged` lambdas
  on `FileList`, `Status`, and `Settings` were replaced with named methods so `Dispose()` can
  properly unsubscribe. Mirrors the fix previously applied to `FileOperationsHandler`.
- **Notes now passed through to `packitmeta.json`:** `PackagingCommandHandler` was still
  passing `filePaths: Items.Select(f => f.FilePath)` — per-file Notes were silently dropped.
  Now builds `List<ManifestGenerator.FileEntry>` with `FilePath + Notes`. `Packager` gained a
  `List<FileEntry>` primary overload; the `List<string>` overload delegates to it.
- **`VirusTotalCommandHandler` scan success calls `SetStatusSuccess`:** On a clean scan the
  handler set `_status.Message` directly, leaving `IsSuccess = false` and the progress bar
  not green. Now calls `SetStatusSuccess(scanSummary)` to match the pack flow.
- **`AppConstants.ExecutableExtensions` used everywhere:** `MainViewModel._executableExtensions`
  private `HashSet` replaced with `new HashSet<string>(AppConstants.ExecutableExtensions)`.
  `VirusTotalCommandHandler._executableExtensions` field removed — both extension filter loops
  now call `AppConstants.ExecutableExtensions.Contains` directly.
- **`CommandHandlerBase.RaiseCanExecuteChanged` now works:** Previously fired a dead event
  nobody subscribed to. Now calls `CommandManager.InvalidateRequerySuggested()` via
  `Dispatcher.BeginInvoke`, correctly invalidating all bound `RelayCommand`/`AsyncRelayCommand`
  instances.
- **`SettingsViewModel.LoadSettingsAsync` no longer drops three fields:** `MaxFilesInList`,
  `CompressionMethod`, and `DisclaimerAccepted` were omitted from the restore block, resetting
  to defaults on every app restart.
- **`ApplicationHandler.ExitCommand` async void fixed:** `RelayCommand(async _ => ...)` created
  an unobserved `async void` delegate — exceptions from `SaveSettingsAsync` would crash the
  process on exit. Switched to `AsyncRelayCommand`.
- **`AppConstants.FormatBytes` added:** Six private `FormatBytes` copies across
  `FileListViewModel`, `SummaryViewModel`, `SettingsHandler`, `UpdateAvailableWindow`,
  `CacheViewWindow`, and `App.xaml.cs` consolidated into one static method.
- **`SummaryPanel` status badge colour fixed:** Background was hardcoded to green regardless
  of `Status`. Added `DataTrigger`s for "⚠️ Infected Files" (red), "⚠️ Scan Errors" (amber),
  and "No Files" (grey).
- **`SummaryViewModel.AllScanned` trusted-file bug fixed:** `ScannedFiles` formula excluded
  `Trusted` files, so `AllScanned` was `false` even when all files were either scanned or
  explicitly trusted. Formula now: `CleanFiles + InfectedFiles + FailedScans + TrustedFiles`.
  `FileListViewModel` gains a `TrustedCount` property notified via `NotifyListChanged`.
- **`AlertDialog` detail box can no longer grow off-screen:** Long stack traces or paths now
  scroll inside a `MaxHeight="150"` `ScrollViewer` instead of pushing the window off the
  display edge.
- **`IsCancel` added to all dialogs:** `ConfirmDialog`, `AlertDialog`, `AboutWindow`,
  `FileAddResultWindow`, `ScanResultsWindow`, `PackItProSettingsWindow`, and
  `UpdateAvailableWindow` all gain `IsCancel="True"` on their dismiss/cancel buttons. ESC now
  closes every dialog in the app.
- **`VirusApiKeyWindow` buttons unstyled:** Both buttons used raw system chrome. Cancel now
  has the app's standard secondary style; Save uses `Win11Button` with `IsDefault="True"`.
- **`PackSettingsPanel` duplicate `ComboBoxItem` setter removed:** The `IsMouseOver` trigger
  had two `Background` setters — the first (`AppPrimaryColor`) was silently ignored; only
  `#2d2d44` is kept.
- **`ErrorPanel` animation flash fixed:** `ErrorBorder` now starts at `Opacity="0"` so the
  slide-in animation begins from invisible rather than flashing at full opacity first.
- **`ErrorPanel` `DropShadowEffect` frozen** — `po:Freeze="True"` added.
- **`StatusPanel` Pack Now button `DropShadowEffect` frozen** — `po:Freeze="True"` added.
- **`App.xaml.cs` hardcoded path strings replaced** with `AppConstants.AppName`,
  `AppConstants.CacheSubDir`, `AppConstants.LogsSubDir`, `AppConstants.CrashLogFileName`.
- **`AboutWindow` GitHub URL uses `AppConstants`** instead of a hardcoded literal.
- **`CacheViewWindow` private `FormatBytes` removed** — now calls `AppConstants.FormatBytes`.
- **`FileListPanel` "Maximum 20 files" label bound** to `MaxFilesInList` via `MultiBinding`
  `StringFormat` so it reflects the actual configured limit.

## v0.7.2

### New Features
- **Auto-Update System:** PackItPro can now download and install its own updates directly.
  `UpdateService` resolves the direct `.exe` asset from GitHub Releases, streams it to a temp
  file with progress reporting, then hands off to `UpdaterLauncher` which writes a PowerShell
  swap script, launches it hidden, and exits. The script waits for the process to exit, renames
  the temp file over the running exe (atomic on same drive), and restarts. A silent background
  check fires 8 seconds after startup and shows the dialog only if a newer version is available.
- **Packaging Disclaimer:** A `DisclaimerWindow` now appears before the first pack (suppressed
  after the user ticks "I understand"). Shows three permanent clauses (responsibility, legal use,
  scanning limitations) plus three contextual warning cards shown only when relevant: unscanned
  files, admin privileges requested, and infected files detected. Includes a live file summary
  strip (Files / Scanned / Unscanned / Infected / Trusted) so the user has full context.
  Accept button is disabled until the checkbox is ticked. ESC cancels. Persisted to
  `AppSettings.DisclaimerAccepted`.
- **SummaryPanel — Scan Coverage:** Two new rows added: "Scanned X / Y" (turns green when all
  files have scan results) and "VirusTotal Active/Off". The Total Files card now shows "X / Y"
  with a capacity progress bar.
- **AppConstants.cs:** All magic strings (file names, directory names, GitHub owner/repo,
  numeric limits) centralized in one file to prevent path drift across callsites.


### Fixes
- **`Assembly.Location` warning eliminated:** `UpdateService.DownloadUpdateAsync` and
  `UpdaterLauncher.GetCurrentExePath` now use `Environment.ProcessPath` (correct API for
  .NET 6+ single-file publish). `Assembly.GetExecutingAssembly().Location` always returns
  an empty string in single-file apps and triggered compiler warning IL3000.
- **VirusTotal scan progress bar no longer resets to 0% on success:** `VirusTotalCommandHandler`
  now calls `SetStatusReady()` only on failure or cancellation. On a clean scan completion the
  progress bar stays at 100%, consistent with how the pack flow behaves.
- **Per-file Notes now written into `packitmeta.json`:** `ManifestGenerator` gains a
  `FileEntry` record and a primary `Generate(List<FileEntry>)` overload. `PackagingCommandHandler`
  now passes `FilePath + Notes` instead of just `FilePath`. Empty notes are omitted from the
  JSON (`WhenWritingNull`). The old `List<string>` overload is kept as a backward-compatible
  delegate.
- **`ScanOnAdd` setting now persists:** `PackItProSettingsWindow` had no checkbox for
  `ScanOnAdd` — the setting existed in `AppSettings` and `SettingsViewModel` but was never
  exposed in the UI or written back by `SettingsHandler`. Checkbox added to the SECURITY
  section; `SettingsHandler` now writes `window.ScanOnAdd` back after save.
- **`FileOperationsHandler` — all `MessageBox.Show` calls replaced:** Browse skip feedback
  now uses `FileAddResultWindow` (consistent with the drag-and-drop path), "Clear all?"
  uses `ConfirmDialog`, export success/failure uses `AlertDialog`. Memory leak from anonymous
  `PropertyChanged` subscription also fixed with named method + `Dispose()` unsubscription.
- **`SummaryPanel` Status badge fixed:** The tinted background `Border` and the `TextBlock`
  were siblings in the same Grid cell — the Border rendered nearly invisible (Opacity 0.15)
  and the text floated on top unstyled. `TextBlock` is now a child of `Border` so the
  background correctly tints behind the text.
- **Top menu bar decluttered:** File counter pill ("0 / 20 files") and VirusTotal badge
  removed from the menu bar. Both pieces of information are now in SummaryPanel where
  they have context alongside the rest of the package stats.

### Notes for this release
- Auto-update download requires a `PackItPro.exe` asset attached to the GitHub Release.

## v0.7.1
- **New Feature — Per-File Notes:** Each file in the list now has an inline editable Notes column. Notes are displayed as a transparent input that looks like a label at rest and shows a border on hover/focus. Notes are persisted into `packitmeta.json` so the stub can display them during installation.
- **New Feature — Scan on Add:** New `ScanOnAdd` setting (off by default) automatically triggers a VirusTotal scan as soon as files are added via the browse dialog or drag-and-drop. Requires a valid API key and `ScanWithVirusTotal = true` — both are checked at call-time so API quota is never burned silently.
- **Fix — File List Layout:** The Delete (✕) button is now always visible regardless of window width. The Notes column stretches dynamically to fill all available space between the Status column and the Delete button (`SizeChanged` in code-behind). Previously, fixed-width columns summed past the panel's available share at default window size, clipping the delete button off-screen.
- **New Feature — FileStatusEnum.Trusted:** Added `Trusted` enum value for files whose hash is in TrustStore. Both converters (`FileStatusToColorConverter`, `StatusToBackgroundConverter`) now render trusted files in cyan-500 — visually distinct from `Clean` (emerald) so users can tell "trusted false positive" from "scanned and passed" at a glance.
- **Fix — UpdateService pre-release filter:** Switched from `/releases/latest` (single object, GitHub-controlled) to `/releases?per_page=30` with explicit client-side filtering of drafts and pre-releases. Version selection now uses `OrderByDescending` on parsed semantic version rather than relying on publish-date order.
- **Fix — TrustStore passed to VirusTotalCommandHandler:** Trusted files are now skipped before any API call is made. Previously every scan would re-flag files the user had already marked as false positives.
- **Fix — Duplicate file detection:** `AddFilesWithValidation` now rejects files already in the list (OrdinalIgnoreCase path comparison) before the `File.Exists` check. Reported as "Already in list: filename" in the skip results dialog.

## v0.7.0
- **Critical UI Fix:** Resolved invisible text issue in the "Output File Name" textbox within the settings panel. Text is now clearly visible with correct foreground and caret colors.
- **Improved Error Handling:** Enhanced error reporting in the stub installer. If an installer fails to launch or execute properly, a clear error message is displayed instead of silent failure.
- **UI Enhancements:** Updated the settings panel layout for better clarity and usability, ensuring all options are easily accessible and understandable.
- Other bug fixes and performance improvements.

## v0.6.6
- **CRITICAL FIX:** Merge conflict between two branches was resolved properly, and now everything from both of them is working correctly.

## v0.6.5
- **CRITICAL FIX:** Errors now visible via MessageBox fallback (ErrorPanel was removed from UI but error calls remained)
- **HIGH FIX:** Scan completion shows proper success state (progress bar stays at 100%, status shows "Done" until next operation)
- **LOW FIX:** Status messages clean up automatically after 3 seconds (output location changes)
- Code files changed: 3 (ErrorViewModel, VirusTotalCommandHandler, SettingsHandler)
- Build: ✅ Clean, no errors or warnings

## v0.6.4
- **HIGH FIX:** Drag-to-reorder file list (users can control install order)
- **LOW FIX:** Compression Level Tooltips (explain speed/size tradeoffs)
- **LOW FIX:** Better UX clarity in Pack Settings panel
- **LOW FIX:** Deleted unused VirusTotalViewModel (dead code cleanup)
- Other bug fixes and improvements

## v0.6.3
- **HIGH FIX:** Stub installer refactor
- **LOW FIX:** Packaging reliability improvements
- **LOW FIX:** Stub execution pipeline stabilization
- Integrity verification improvements
- UI fixes
- Bug fixes