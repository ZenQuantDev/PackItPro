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

## Planned, in this order

The maintainer decided on 25-Dec-2026 that all of these get built; only the order differs. No dates yet, and each one gets a short design first.
Background: [docs/RESEARCH.md](docs/RESEARCH.md).

| # | Feature | To know before starting |
| --- | --- | --- |
| 1 | Short GIF of the app in the README | - |
| 2 | WinGet entry | the workflow is ready; the own updater has to keep quiet there first ([packaging/winget](packaging/winget/README.md)) |
| 2b | PortableApps.com entry | the package can be built; posting it is a step for the maintainer ([packaging/portableapps](packaging/portableapps/README.md)) |
| 3 | Own Scoop bucket | needs the same change of the updater |
| 4 | Accessibility pass: keyboard, screen reader, contrast | - |
| 5 | Code signing | costs money, or a free program that wants a known project; does not sign the packages |
| 6 | "Also offer test versions" switch | useful once there are testers |
| 7 | Website from the texts of the repository | - |
| 8 | Portable apps from a `.zip` | needs its own place, updates and removal |
| 9 | App groups, and a picture in the package window | the rest of both ideas is in v0.9.0 |
| 10 | Export and import of settings | never with the VirusTotal key |
| 11 | Limits per app (x64, ARM64, Windows 11) | - |
| 12 | Going on after a restart | antivirus programs sometimes block it |
| 13 | Packages over 4 GB, in several files | Windows cannot start a bigger `.exe` |
| 14 | Recording clicks for installers without silent arguments | breaks easily when an installer changes |
| 15 | Undoing installations after a failure | must never remove an app that was there before |
| 16 | Own app catalog | a server costs money and changes "no server of ours"; a file in the repository may be enough |
| 17 | Keeping apps updated on the other PC | something stays on that PC; it has to agree first |

## Design ideas, for later

The logo is done (`docs/logo/packitpro.svg`, made by `tools/logo/make-logo.mjs`): an open box, one arrow, three installers, a faint strip of tape, dark.
Artwork uses the same colors as the app, headlines in the Anton font, and rows of small app tiles that end at the box.

| # | Item | Idea |
| --- | --- | --- |
| 1 | GitHub preview picture (1280 x 640) | "New PC? One file.", tiles running into the logo, one line that says what it is |
| 2 | Release banner for 0.9.0 (3000 x 1000) | "Many installers. One file.", the version, one line of features |
| 3 | GIF for the README | add installers, pack, run the package |
| 4 | Animated logo | three installers drop into the box, the box closes, they light up one by one |
| 5 | Posts: square, wide, story | "All your apps, in one file", with the address |
| 6 | Logo inside the app | in About or in the empty file list; today it is only the window icon |
| 7 | Website | after the texts are final |

Not chosen, kept as an option: a closed, taped box with a play sign as a separate icon for finished packages. They use the PackItPro logo now.
