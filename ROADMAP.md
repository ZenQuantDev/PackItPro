# PackItPro - Roadmap

> Last updated: 26-Dec-2026. This file lists open work only. What is finished is in [CHANGELOG.md](CHANGELOG.md).

## v0.9.1

Comes out on 02-Jan-2027 by itself; the maintainer only approves it (`.github/workflows/scheduled-release.yml`). It takes no more changes.
Open hand checks: the open boxes in [docs/TESTING.md](docs/TESTING.md).

## Known leftovers

| Area | Item |
| --- | --- |
| StubInstaller | An installer that does not say in its file that it needs administrator rights still shows its own prompt |
| StubInstaller | With another account at the administrator prompt, shortcuts go to that account's Desktop and Start Menu |
| StubInstaller | Its log, copied to the Desktop, contains full paths with the Windows user name |
| StubInstaller | `.dll`, `.inf` and `.lnk` files can be packed but not installed |
| Packager | `RecentPackages` is saved but shown nowhere |

## Planned

The maintainer decided on 25-Dec-2026 that all of these get built, and on 26-Dec-2026 that versions stay small. The split below is a proposal.
Each feature gets a short design first. Background: [docs/RESEARCH.md](docs/RESEARCH.md).

### v0.9.2, with the leftovers above

| # | Feature | To know before starting |
| --- | --- | --- |
| 4 | Windows contrast themes and the text size of Windows | PackItPro follows neither yet; the rest of the accessibility work is in v0.9.1 |
| 10 | Export and import of settings | never with the VirusTotal key |
| 11 | Limits per app (x64, ARM64, Windows 11) | - |
| 9 | App groups, and a picture in the package window | the rest of both ideas is in v0.9.0 |

### v0.9.3

| # | Feature | To know before starting |
| --- | --- | --- |
| 8 | Portable apps from a `.zip` | needs its own place, updates and removal |
| 12 | Going on after a restart | antivirus programs sometimes block it |
| 6 | "Also offer test versions" switch | useful once there are testers |

### v0.10

| # | Feature | To know before starting |
| --- | --- | --- |
| 13 | Packages over 4 GB, in several files | Windows cannot start a bigger `.exe` |
| 14 | Recording clicks for installers without silent arguments | breaks easily when an installer changes |
| 15 | Undoing installations after a failure | must never remove an app that was there before |

### Last

| # | Feature | To know before starting |
| --- | --- | --- |
| 16 | Own app catalog | a server costs money and changes "no server of ours"; a file in the repository may be enough |
| 17 | Keeping apps updated on the other PC | something stays on that PC; it has to agree first |

### Any time, without changes to the app

| # | Feature | To know before starting |
| --- | --- | --- |
| 2 | WinGet entry | ready on our side; the first version is sent by the maintainer after v0.9.1 is out ([packaging/winget](packaging/winget/README.md)) |
| 2b | PortableApps.com entry | the package can be built; posting it is a step for the maintainer ([packaging/portableapps](packaging/portableapps/README.md)) |
| 5 | Code signing | costs money, or a free program that wants a known project; does not sign the packages |
| 7 | Website from the texts of the repository | - |

## Design ideas, for later

The logo is done (`docs/logo/packitpro.svg`, made by `tools/logo/make-logo.mjs`): an open box, one arrow, three installers, a faint strip of tape, dark.
Artwork uses the same colors as the app, headlines in the Anton font, and rows of small app tiles that end at the box.

| # | Item | Idea |
| --- | --- | --- |
| 1 | GitHub preview picture (1280 x 640) | "New PC? One file.", tiles running into the logo, one line that says what it is |
| 2 | Release banner for 0.9.0 (3000 x 1000) | "Many installers. One file.", the version, one line of features |
| 4 | Animated logo | three installers drop into the box, the box closes, they light up one by one |
| 5 | Posts: square, wide, story | "All your apps, in one file", with the address |
| 6 | Logo inside the app | in About; the title bar of the main window has it |
| 7 | Website | after the texts are final |

Not chosen, kept as an option: a closed, taped box with a play sign as a separate icon for finished packages. They use the PackItPro logo now.
