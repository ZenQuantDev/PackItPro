# PackItPro - Roadmap

> Last updated: 24-Dec-2026. This file lists open work only. What is finished is in [CHANGELOG.md](CHANGELOG.md).

## Before v0.9.0

| Item | Left |
| --- | --- |
| Hand checks | the open boxes in [docs/TESTING.md](docs/TESTING.md) |
| Release | date in the changelog, merge to `master`, tag `v0.9.0`, approve the draft |

## Decisions for the maintainer

| Topic | Question |
| --- | --- |
| App icon | `PackItPro.ico` looks like a stock icon and its license is unknown. It is now also in every package. Replace it before the release? |
| Winget script | The package carries it but never runs it. Run it after asking the user, or remove the option? |
| Cancel button | A scan or a pack cannot be stopped from the window. The command for scans (`CancelScanCommand`) exists. Where should the button go? |
| Build output in git | `StubInstaller/obj/` and `StubInstaller/publish/` are tracked and change with every build. Stop tracking them? |

## Known leftovers

| Area | Item |
| --- | --- |
| StubInstaller | Every installer that needs administrator rights asks on its own, unless the whole package asks once |
| StubInstaller | Free disk space is checked only after the files were extracted |
| StubInstaller | With another account at the administrator prompt, shortcuts go to that account's Desktop and Start Menu |
| StubInstaller | Its log, copied to the Desktop, contains full paths with the Windows user name |
| StubInstaller | `.dll`, `.inf` and `.lnk` files can be packed but not installed |
| Packager | Administrator detection reads only the first 512 KB of a file |
| Packager | `RecentPackages` is saved but shown nowhere; `PayloadHasher` and `ManifestValidator` look unused |

## Ideas

Seen in NullWave, not decided and not designed:

- Code signing and a WinGet entry
- Export and import of the settings
- Accessibility pass: keyboard, screen reader, contrast
