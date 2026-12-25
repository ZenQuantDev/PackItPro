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
| Platform | Windows x64 only |
| Installers | Never changed. PackItPro only picks arguments |
| Administrator prompt | Never bypassed, not even by a silent run |
| Projects from other people | Their arguments are shown before anything is touched |
| Terms | The other person accepts them in the window; `/quiet` counts as accepting |
| Antivirus on the other PC | A detection stops everything and cannot be skipped. A PC without an antivirus installs as before |
| VirusTotal | One detection by a well-known scanner is enough, and such a file cannot be trusted by hand |
| Not built on purpose | portable apps from a `.zip`, going on after a restart, limits per app, packages over 4 GB, click recording, rollback of installers ([why](RESEARCH.md)) |

## Must stay the same

- The release has files named exactly `PackItPro.exe`, `StubInstaller.exe` and `SHA256SUMS.txt`: updaters of released versions look for them.
- `PackItPro/Resources/StubInstaller.exe` is built from `StubInstaller/`; after a change there it must be rebuilt (`build.ps1 -SkipPackItPro`).
- A package that runs as administrator unpacks into a folder that only administrators can write to.

## Branches

`master` is what was released or is about to be. Work happens on `dev/v<version>`.
`newly-updated-stubinstaller` (March 2026, old interface) was merged on 25-Dec-2026 without its code; its antivirus check and its well-known scanners were written anew.
