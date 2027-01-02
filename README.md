<p align="center"><img src="docs/logo/packitpro.svg" alt="" width="128" height="128"></p>
<h1 align="center">PackItPro</h1>

<p align="center">
  Bundles several Windows installers into one .exe that installs them one after another.<br>
  For a new PC, for friends and family, or for a script.
</p>

<p align="center">
  <a href="https://github.com/ZenQuantDev/PackItPro/releases"><img alt="release" src="https://img.shields.io/github/v/release/ZenQuantDev/PackItPro?label=release&color=blue&style=flat-square"></a>
  <a href="https://github.com/ZenQuantDev/PackItPro/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/ZenQuantDev/PackItPro/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="license" src="https://img.shields.io/badge/license-MIT-green?style=flat-square"></a>
  <img alt="Windows" src="https://img.shields.io/badge/Windows-0078D4?logo=windows&logoColor=white&style=flat-square">
</p>

<p align="center">
  <a href="#download">Download</a> ·
  <a href="#features">Features</a> ·
  <a href="#keyboard-shortcuts">Shortcuts</a> ·
  <a href="docs/GUIDE.md">Guide</a> ·
  <a href="#building-from-source">Build</a> ·
  <a href="ROADMAP.md">Roadmap</a> ·
  <a href="https://github.com/ZenQuantDev/PackItPro/discussions">Discussions</a>
</p>

> [!IMPORTANT]
> A package runs the installers inside it. Only pack files you trust and may redistribute. Read [DISCLAIMER.md](DISCLAIMER.md) before use, and [PRIVACY.md](PRIVACY.md) to see every address the app contacts.

<p align="center"><img src="docs/screenshots/demo.gif" alt="Four installers are added, packed into one .exe, and the package installs them" width="100%"></p>
<p align="center"><img src="docs/screenshots/main-dark.webp" alt="PackItPro with four installers in the list, dark theme" width="100%"></p>
<p align="center">
  <img src="docs/screenshots/package.webp" alt="The window of a finished package: apps to choose, one update, one already installed" width="49%">
  <img src="docs/screenshots/winget.webp" alt="Searching winget for an app" width="49%">
</p>
<p align="center"><img src="docs/screenshots/main-light.webp" alt="PackItPro, light theme" width="100%"></p>
<p align="center"><sub>The pictures show free apps as an example. PackItPro is not affiliated with their makers.</sub></p>

## What it is

You add installers, PackItPro makes one .exe out of them. The other person starts it, picks the apps and waits; the package installs them
one after another, silently where the installer allows it. It needs no internet, unless one of the installers does.

**What it is not:** no app store, no account, no server of ours, no updater for the other PC. PackItPro does not change the installers and does not make them safe.

New in v0.9.2: groups of apps and a picture in the window of a package, apps only for certain PCs, your settings as a file, and the contrast
themes and text size of Windows. The full list: [CHANGELOG.md](CHANGELOG.md).

## Download

Get `PackItPro.exe` from the [Releases page](https://github.com/ZenQuantDev/PackItPro/releases), or `PackItPro-arm64.exe` for a PC with an ARM processor. No installation, .NET is included.
With [Scoop](packaging/scoop/README.md), from v0.9.1 on: `scoop install https://github.com/ZenQuantDev/PackItPro/releases/latest/download/packitpro.json`

It is not code-signed, so Windows SmartScreen may warn.

`StubInstaller.exe` on the same page is only needed by the updater of versions before 0.9.0.

## Features

**Packing**

- One .exe out of up to 50 installers (20 by default), added by button or drag and drop, shown with their real icon, version and maker. They install in the order of the list.
- Silent install arguments picked by installer type (MSI, Inno Setup, NSIS and others), or your own per file.
- Installers by name from winget, Microsoft's app list, and a check for newer versions of them.
- Save a package as a project and open it again later. Undo for removed files.
- Per app: optional, must work before the rest is installed, only for x64 or ARM64 PCs or Windows 11, a group and a note.
- Your own title, picture and welcome text; Desktop, Start Menu and Startup shortcuts.
- One administrator request for the whole package, if you want it.

**The finished package**

- The person who runs it accepts the terms, picks the apps or whole groups, sees the result of each one and can retry the failed ones.
- Apps that are installed already start unticked, older versions show "Update" (`.msi` files and installers from winget).
- Silent run for scripts: `MyPackage.exe /quiet` ([docs/SILENT.md](docs/SILENT.md)).
- In the language of the Windows it runs on: English or Russian.

**Safety**

- SHA-256 check of the contents, then a check by the antivirus of that PC, before anything is installed.
- Optional VirusTotal scan while packing, with your own free API key.
- More in [SECURITY.md](SECURITY.md), also about what it does not protect from.

**Looks**

- Dark and light theme, and your own color packs. English and Russian, switchable without a restart.
- Contrast themes and text size of Windows, in PackItPro and in the finished package.

## Keyboard shortcuts

| Keys                       | Action                                   |
| -------------------------- | ---------------------------------------- |
| Ctrl+O                     | Add files                                |
| Ctrl+Shift+O, Ctrl+Shift+S | Open project, save project               |
| Ctrl+S                     | Scan the files with VirusTotal           |
| Ctrl+K                     | Pack now                                 |
| Delete                     | Remove the selected file                 |
| Alt+Up, Alt+Down           | Move the selected file up or down        |
| F2                         | Edit the arguments of the selected file  |
| Ctrl+Z                     | Undo Remove (in a text box: undo typing) |
| Ctrl+T                     | Dark or light theme                      |

## Known limits

- **Offer updates with winget** only offers: a package never updates anything by itself, and a silent run leaves it out.
- `.dll`, `.inf` and `.lnk` files can be packed but not installed by the package.
- A file named like another one in the list cannot be added, and neither can a folder.
- A package must stay below 4 GB; Windows cannot start a bigger .exe.
- Apps that winget offers only as a `.zip` cannot be added.
- Only `.msi` files and installers from winget can be recognized as already installed.

## Network access

- **GitHub:** checks for a new version 8 seconds after the start, and downloads it only when you agree.
- **VirusTotal:** only when you scan, with your own API key. It sends the SHA-256 of a file, and uploads the file itself when VirusTotal does not know it.
- **winget:** only when you search, download or check installers there. winget contacts Microsoft and the download address of the app.

More in [PRIVACY.md](PRIVACY.md).

## Tech stack

| Layer             | Technology                                                                             |
| ----------------- | -------------------------------------------------------------------------------------- |
| Language, runtime | C#, .NET 10, self-contained win-x64 and win-arm64                                      |
| Interface         | Avalonia 12 (MVVM), Inter, Material Icons                                              |
| Package           | a ZIP appended to `StubInstaller.exe`, with a manifest and SHA-256 hashes; SharpZipLib |
| Logs              | Serilog                                                                                |
| Tests             | xUnit, Avalonia.Headless                                                               |

All components and their licenses: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Building from source

Needs Windows and the .NET 10 SDK.

```powershell
.\build.ps1                          # both programs: PackItPro\publish\PackItPro.exe
.\build.ps1 -Verify                  # shows the last build
dotnet test tests/PackItPro.Tests    # the tests
```

How a release is made: [docs/PUBLISHING.md](docs/PUBLISHING.md).

<details>
<summary>Project structure</summary>

```text
PackItPro/          the packager
StubInstaller/      the program that runs on the other person's PC; every package starts with it
tests/              tests of both programs
tools/              MCP server that drives a development copy, logo script
docs/               guide, decisions, testing, research
packaging/          notes for WinGet
build.ps1           the full build
```

</details>

<details>
<summary>Data folder</summary>

Settings, logs, the scan cache and the encrypted VirusTotal key are in `%LocalAppData%\PackItPro`, your own color packs in
`%AppData%\PackItPro\Themes`. What is in there: [PRIVACY.md](PRIVACY.md).

</details>

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) and the [documentation](docs/README.md). Security problems: [SECURITY.md](SECURITY.md).
What comes next: [ROADMAP.md](ROADMAP.md).

## How AI is used

I build PackItPro on my own and I'm still learning, so I use AI tools to move faster: mostly Claude and Qwen. A good share of the code, tests and documentation was written or edited with them. It isn't vibe-coding, though: I decide what gets built and how it should behave.

You will still run into odd code structure and bugs here and there. That is what a solo project by a beginner looks like, and bug reports and pull requests are very welcome.

PackItPro itself has no AI features.

## License

[MIT](LICENSE), © 2026 ZenQuant.
