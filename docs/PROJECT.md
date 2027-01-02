# Decisions and rules

> Decisions of the maintainer that still apply, with the reason where it matters. Open work: [ROADMAP.md](../ROADMAP.md). Written 25-Dec-2026.

## The idea

One offline .exe out of your own installers, free and open source, with a window where the other person picks the apps. No account, no server, no app list of our own.
How it compares: [RESEARCH.md](RESEARCH.md).

## Standing rules

- No commit, push, merge or release until the maintainer says so. `master` changes only by pull request.
- Only the maintainer is a commit author. Dependabot pull requests are not merged: the bump is made as a normal commit.
- Design choices are the maintainer's.
- Free services without a key come first; anything with a key is opt-in.
- Comments and docs never claim what the code does not do. Docs go along with the change they belong to.
- Tests and development copies use a scratch data folder, never the real one.
- Published tags and release files are not changed; a fix is the next version.
- Docs dates are DD-Mon-YYYY; new code uses UTC.

## Product decisions

| Topic | Decision |
| --- | --- |
| Platform | Windows, x64 and ARM64. No Linux |
| Packages | Always x64, also when made on an ARM64 PC: Windows 11 on ARM runs x64 programs, but no x64 PC runs ARM64 ones |
| Installers | Never changed. PackItPro only picks arguments |
| Administrator prompt | Never bypassed, not even by a silent run |
| Projects from other people | Their arguments are shown before anything is touched |
| Terms | The other person accepts them in the window; `/quiet` counts as accepting |
| Antivirus on the other PC | A detection stops everything and cannot be skipped. A PC without an antivirus installs as before |
| VirusTotal | One detection by a well-known scanner is enough, and such a file cannot be trusted by hand |
| Researched ideas | All get built, only the order differs (25-Dec-2026): [ROADMAP.md](../ROADMAP.md) |
| Motion | Only as an answer to an action or to show progress, and the slow pulse of the icon in the empty list, which stays. Styles that move stand under `Window.motion`, which `Shared/SystemMotion.cs` sets unless animations are off in Windows |
| Look | Every window except the main one: strip with icon and title, content, strip with buttons. `DialogHeader` and the `band`, `strip` and `row` styles in `Themes/Controls.axaml` |
| Main window | The menu is in the title bar. Avalonia draws minimize, maximize and close over its right end, so 140 units stay free there. `Window.tinted` is set only when Windows really draws Mica; panels stay opaque |
| Name, version and icon of an app | Read from the file by `Services/AppInfo.cs`, only for showing. The name also goes into the package |
| Installed by winget or Scoop | Those two update PackItPro then: no check at the start, and the update window shows their command. Seen from the folder the program runs in |
| Updates with winget | The package only offers them, after all apps are installed. `Core/WingetUpdate.cs` of StubInstaller writes the script and starts it through Explorer, so it runs as the person at the PC, not as administrator. It covers all apps of that PC, because most packed files have no winget id |
| Contrast themes and text size | Come from Windows, without settings of ours. Colors go through `Shared/SystemLook.cs`; text sizes are the resources `Text9` to `Text44`, never a number in a view |
| Limits per app | The person sees the app and the reason, it cannot be ticked. It never counts as failed |
| Groups | Only change what is shown, never the order of installation |
| Picture in a package | Drawn anew as PNG, so no data of a camera gets into the package |
| Exported settings | Never contain the VirusTotal key, trusted files, recent packages or known projects, and an import ignores them |
| AI | PackItPro is described openly as AI assisted, as NullWave is |

## Portable version

Built with the official tools of PortableApps.com ([packaging/portableapps](../packaging/portableapps/README.md)). `PACKITPRO_PORTABLE=1` together
with `PACKITPRO_HOME` turns it on; the flag alone does nothing, so it can never use the data of an installed PackItPro. In that mode:

- Settings, logs, color packs, the crash report and winget downloads stay in the data folder.
- No Windows notifications, because Windows registers every app that shows one.
- No update check at the start, and the update window cannot install: the launcher waits for the running program, which must not be replaced under it.
- An output folder that does not exist on this PC becomes the Desktop.
- The VirusTotal key stays encrypted for one Windows account (DPAPI), so it has to be entered again on another PC. Reading never changes the key file; a new
  key sets an unreadable file aside instead of overwriting it.

## Key file

`credentials.dat` follows NullWave's key store: marker `PIPK`, format version, number of the encryption (2 = DPAPI), encrypted JSON with named
keys. Older files hold only the encrypted key and get this layout with the next save. A file of a newer version is never overwritten.
Not taken over from NullWave: the Linux keyring, its old format and its settings tab, because PackItPro has one key and runs only on Windows.
PackItPro 0.8.0 cannot read the new layout; after going back the key has to be entered again.

## Must stay the same

- The release has files named exactly `PackItPro.exe`, `PackItPro-arm64.exe`, `StubInstaller.exe` and `SHA256SUMS.txt`: updaters look for them. Scoop looks for `packitpro.json`.
- `PackItPro/Resources/StubInstaller.exe` is built from `StubInstaller/`; after a change there it must be rebuilt (`build.ps1 -SkipPackItPro`).
- A package that runs as administrator unpacks into a folder that only administrators can write to.

## Branches

`master` is what was released or is about to be. Work happens on `dev/v<version>`.
`newly-updated-stubinstaller` (March 2026, old interface) was merged on 25-Dec-2026 without its code; its antivirus check and its well-known scanners were written anew.
