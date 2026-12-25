# PackItPro - Roadmap

> Last updated: 25-Dec-2026. This file lists open work only. What is finished is in [CHANGELOG.md](CHANGELOG.md).

## Before v0.9.0

| Item | Left |
| --- | --- |
| Hand checks | the open boxes in [docs/TESTING.md](docs/TESTING.md) |
| Release | the steps in [docs/PUBLISHING.md](docs/PUBLISHING.md) |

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
| StubInstaller | An installer that does not say in its file that it needs administrator rights still shows its own prompt |
| StubInstaller | With another account at the administrator prompt, shortcuts go to that account's Desktop and Start Menu |
| StubInstaller | Its log, copied to the Desktop, contains full paths with the Windows user name |
| StubInstaller | `.dll`, `.inf` and `.lnk` files can be packed but not installed |
| Packager | `RecentPackages` is saved but shown nowhere |

## Ideas

Not decided and not designed. Similar projects and twelve ideas with size and value: [docs/RESEARCH.md](docs/RESEARCH.md). From NullWave:

- WinGet entry: the workflow is ready; the own updater has to keep quiet there first ([packaging/winget](packaging/winget/README.md))
- Code signing and a Scoop bucket (after v0.9.0 is public)
- A short GIF of the app in the README
- Accessibility pass: keyboard, screen reader, contrast
