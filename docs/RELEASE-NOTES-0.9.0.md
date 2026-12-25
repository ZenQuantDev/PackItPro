## PackItPro v0.9.0

A big rebuild: a new look on Avalonia and .NET 10, projects, installers straight from winget, silent installs, Russian, ARM64 and portable versions, and a long list of fixes.

### 📥 Which file to download?
**Windows**
* **`PackItPro.exe`** (recommended): one file, no installation, .NET is included.
* **`PackItPro-arm64.exe`**: the same for PCs with an ARM processor. This build is new; please report problems.
* **`PackItProPortable_0.9.0.paf.exe`**: portable version in the format of PortableApps.com, for a USB stick or a synced folder. Everything stays in its own `Data` folder.

You do not need `StubInstaller.exe`: it is inside PackItPro and is only here for the updater of older versions.

*(⚠️ Note: PackItPro is not signed yet, so Windows SmartScreen may warn you. Click **More info** → **Run anyway**. You can check every file against `SHA256SUMS.txt`.)*

---

### Highlights

* **New look**: the same panels and menus with new colors, fonts, icons and a new logo. Your color packs still load.
* **Projects**: save the list, arguments, shortcuts and options in a `.packitpro` file and open them again later.
* **Add from winget**: search Microsoft's app list, download an installer and add it with its silent arguments. PackItPro can also look for newer versions of those installers.
* **App options**: mark an app as optional or as "must work", and leave a note for the other person.
* **Your own title and welcome text** in the package window.
* **Smarter packages**: apps that are already installed start unticked, and the antivirus of that PC is asked before anything is installed.
* **Silent run for scripts**: `MyPackage.exe /quiet /log <file>`, with an exit code.
* **Safer VirusTotal scans**: results are read correctly now, and one detection by a well-known scanner is enough to mark a file.
* **Russian** next to English, **Undo Remove** (Ctrl+Z), and packages that are about 20 MB smaller.
* Many fixes for packing, scanning, the updater, shortcuts and scripts.

Packages are always x64. They run on normal PCs and on ARM PCs with Windows 11.

---

**Full changelog**: [CHANGELOG.md](https://github.com/ZenQuantDev/PackItPro/blob/v0.9.0/CHANGELOG.md) · [v0.8.0...v0.9.0](https://github.com/ZenQuantDev/PackItPro/compare/v0.8.0...v0.9.0)
