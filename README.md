<h1 align="center">PackItPro</h1>

<p align="center">
  Bundles several Windows installers into one .exe that installs them one after another.
</p>

<p align="center">
  <a href="https://github.com/ZenQuantDev/PackItPro/releases"><img alt="release" src="https://img.shields.io/github/v/release/ZenQuantDev/PackItPro?label=release&color=blue&style=flat-square"></a>
  <a href="https://github.com/ZenQuantDev/PackItPro/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/ZenQuantDev/PackItPro/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="license" src="https://img.shields.io/badge/license-MIT-green?style=flat-square"></a>
  <img alt="Windows" src="https://img.shields.io/badge/Windows-0078D4?logo=windows&logoColor=white&style=flat-square">
</p>

> [!IMPORTANT]
> A package runs the installers inside it. Only pack files you trust and may redistribute. Read [DISCLAIMER.md](DISCLAIMER.md) before use.

## Download

Get `PackItPro.exe` from the [Releases page](https://github.com/ZenQuantDev/PackItPro/releases). Windows x64, no installation, .NET is included.
`StubInstaller.exe` on the same page is only needed by the updater of versions before 0.9.0.

## Features

- One .exe out of up to 50 installers (20 by default), added by button or drag and drop. They install in the order of the list.
- Silent install arguments picked by installer type (MSI, Inno Setup, NSIS and others), or your own per file.
- SHA-256 check of the package contents before anything is installed.
- The person who runs the package accepts the terms and picks which apps to install, then sees the result of each one and can retry the failed ones.
- Optional VirusTotal scan with your own free API key.
- Desktop, Start Menu and Startup shortcuts, created after the installation.
- Optional administrator request for the whole package.
- Dark and light theme, and your own color packs.
- English and Russian. A finished package shows the language of the Windows it runs on.

## Usage

1. Add installers
2. Set the output name and options
3. **Pack Now** (Ctrl+K)
4. Share the finished .exe

PackItPro does not modify the installers.

## Known limits

- **Include Winget Updater** only puts the script into the package; the package does not run it.
- `.dll`, `.inf` and `.lnk` files can be packed but not installed by the package.
- A file named like another one in the list cannot be added, and neither can a folder.
- A package must stay below 4 GB; Windows cannot start a bigger .exe.
- Nothing is code-signed, so Windows SmartScreen may warn.

## Network access

- **GitHub:** checks for a new version 8 seconds after the start, and downloads it only when you agree.
- **VirusTotal:** only when you scan, with your own API key. It sends the SHA-256 of a file, and uploads the file itself when VirusTotal does not know it.

More in [PRIVACY.md](PRIVACY.md).

## Building from source

Needs Windows and the .NET 10 SDK.

```powershell
.\build.ps1             # both programs: PackItPro\publish\PackItPro.exe
.\build.ps1 -Verify     # shows the last build
```

Tests and the tools for development: [docs/](docs/README.md).

Built with C#, .NET 10 and Avalonia. `PackItPro/` is the packager; `StubInstaller/` is the program that runs on the other person's PC.

### Release

Set `<Version>` in `PackItPro/PackItPro.csproj`, add a `## v<version>` section to [CHANGELOG.md](CHANGELOG.md), then push the tag `v<version>`.
The Release workflow builds everything, makes a draft and publishes it once the maintainer approves.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Security problems: [SECURITY.md](SECURITY.md).

What comes next: [ROADMAP.md](ROADMAP.md).

## License

[MIT](LICENSE), © 2026 ZenQuant. Bundled components: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
