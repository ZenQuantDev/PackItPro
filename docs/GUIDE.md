# User guide

- [Make a package](#make-a-package)
- [Installers from winget](#installers-from-winget)
- [Projects](#projects)
- [Options for one app](#options-for-one-app)
- [Silent arguments](#silent-arguments)
- [Shortcuts](#shortcuts)
- [VirusTotal](#virustotal)
- [What the other person sees](#what-the-other-person-sees)
- [Settings on another PC](#settings-on-another-pc)
- [Color packs](#color-packs)
- [Contrast themes and text size](#contrast-themes-and-text-size)
- [Windows on ARM](#windows-on-arm)
- [Portable version](#portable-version)
- [Updates](#updates)
- [Troubleshooting](#troubleshooting)

## Make a package

1. Add installers: **+ Add** above the list or **File > Add Files**, drag them onto the window, or **File > Add from winget**.
2. Put them in the right order by dragging the dots at the start of a row, or with Alt+Up and Alt+Down. They install from top to bottom, so a runtime goes above the app that needs it.
3. Set the output name, and if you like a title, a welcome text and a picture. The preview shows what the other person will see.
4. Press **Pack Now** (Ctrl+K) and choose where the .exe goes. **Cancel** stops it, and nothing unfinished stays behind.
   The card above the list then opens its folder or copies its path.
5. Try the package before you send it, best in Windows Sandbox: it really installs the apps.

The list shows the name, version and maker that an installer states about itself. Anybody can write any name into a file, so this proves nothing about its origin.

**Require administrator rights** (under **Package Options**) makes the package ask once at the start. A package with `.msi` files, or with big installers that need these
rights, does that by itself.

**Offer updates with winget** (in the same place) lets the package offer an update of the apps at the end; see [What the other person sees](#what-the-other-person-sees).

## Installers from winget

**File > Add from winget** searches Microsoft's app list by name. PackItPro downloads the installer to `Downloads\PackItPro` and adds it with its
silent arguments. winget checks its checksum. The window shows the license: you pass the installer on, so check that you may.

If an app needs others, PackItPro names them; add them yourself, above the app.

**Tools > Check Installers for Updates** looks for newer versions of the installers that came from winget, and replaces them if you agree.

## Projects

**File > Save Project** (Ctrl+Shift+S) keeps the list, arguments, options and shortcuts in a `.packitpro` file. The installers themselves are not in
it. If they lie in the folder of the project, you can move that folder as a whole.

A project that was not saved on this PC first shows its arguments, shortcut targets and files on other computers. Only open it if they make sense to you.

## Options for one app

The button with the sliders in a row:

| Option | What it does |
| --- | --- |
| **Optional** | Starts unticked in the package. A silent run leaves it out |
| **Must work** | If it fails, the apps after it are not installed. For a runtime that others need |
| **Needs Windows 11** | On Windows 10 the app is shown, but it cannot be chosen |
| **Only for** | PCs with an x64 processor (Intel, AMD) or with an ARM64 processor. Other PCs show the app, but it cannot be chosen |
| **Group** | A heading in the package window. Apps with the same group stand together under it, apps without one come first. The order of installation stays that of your list |
| **Note** | A line under the name of the app |

An app that is not for the PC never counts as failed, also not with **Must work**. A silent run leaves it out.

## Silent arguments

PackItPro looks into each installer and picks the arguments. The most common ones:

| Type | Arguments |
| --- | --- |
| `.msi`, `.msp` | `/quiet /norestart` |
| Inno Setup | `/SP- /VERYSILENT /SUPPRESSMSGBOXES /NORESTART` |
| NSIS | `/S` |
| WiX bundle | `/quiet /norestart` |
| Squirrel | `--silent` |

An `.exe` that it does not know gets none and shows its own window. Write your own arguments into **Custom Args**; they replace the picked ones.

An installer has 10 minutes, 30 if its file is over 100 MB, 60 over 500 MB; a few known ones have their own limit. After that it counts as failed.

## Shortcuts

**Tools > Shortcuts > Manage Shortcuts** adds shortcuts on the Desktop, in the Start Menu or in Startup. The target is a path on the
**other** PC, for example `%ProgramFiles%\7-Zip\7zFM.exe`. **Edit** opens the fields of a shortcut. A shortcut to a program that is not there after the installation is left out.

## VirusTotal

1. Make a free account at virustotal.com and copy the API key.
2. **Settings > VirusTotal API Key**.
3. **Tools > Scan Files** (Ctrl+S), or **Not scanned** next to **Pack Now**. **Cancel** stops the scan.

| Label | Meaning |
| --- | --- |
| Clean | fewer detections than **Min detections to flag** (3 by default), and none by a well-known scanner |
| Infected | that many detections, or one by a well-known scanner such as Microsoft or Kaspersky |
| Trusted | you marked it as a false alarm (right click). Not possible after a detection by a well-known scanner; point at the label to see which one it was |

A file that VirusTotal does not know is **uploaded** there. Do not scan files that must stay private ([PRIVACY.md](../PRIVACY.md)).

## What the other person sees

1. Your title, picture and welcome text, and the terms to accept.
2. The apps, under the names of their groups; the box next to a name ticks the whole group. Installed ones start unticked, older versions show "Update". Only `.msi` files and installers from winget can be recognized.
3. The antivirus of the PC checks the chosen files. If it flags one, nothing is installed.
4. The apps install one after another, and the list shows the result of each one. **Retry Failed** runs the failed ones again.
5. With **Offer updates with winget**, once all apps are installed: **Look for Updates** opens a window with a list of the updates for all apps on
   that PC, not only those of the package. A key press installs them and accepts their licenses, closing the window changes nothing.
6. A log on the Desktop.

Without a window, for scripts: [SILENT.md](SILENT.md).

## Settings on another PC

**Settings > Export Settings** writes them into one file, **Import Settings** reads it. The VirusTotal key, the trusted files and the list of known
projects stay on this PC. An output folder or a color pack that the other PC does not have is left as it is there.

## Color packs

A pack is a `.xaml` file with colors in `%AppData%\PackItPro\Themes` (**Settings > Appearance > Open Themes Folder**). PackItPro reads its
`SolidColorBrush` entries whose key starts with `App`; colors that are missing stay as they are. Packs of older versions still work.

## Contrast themes and text size

Both come from the accessibility settings of Windows, for PackItPro and for the window of a package. While a contrast theme is on, its colors replace
the theme or color pack. A new text size counts from the next start on; icons keep their size.

## Windows on ARM

`PackItPro-arm64.exe` is PackItPro for PCs with an ARM processor. The packages it makes are x64 like all others: they run on normal PCs, and on
ARM PCs with Windows 11, which can run x64 programs.

## Portable version

`PackItProPortable_<version>.paf.exe` puts PackItPro on a USB stick or into a synced folder, in the format of PortableApps.com. Start it with
`PackItProPortable.exe`; settings, logs and winget downloads stay in its `Data` folder. An update is installed over the old version.
On another PC you have to enter the VirusTotal key again. The apps in a package are installed normally, they do not become portable.

## Updates

Installed with winget or Scoop? Then PackItPro does not look for updates by itself: use `winget upgrade ZenQuantDev.PackItPro` or `scoop update packitpro`.

## Troubleshooting

| Problem | What helps |
| --- | --- |
| Windows says "unknown publisher" or SmartScreen warns | Packages and PackItPro are not signed. Tell the other person before you send it |
| An app shows its own window, or hangs | It does not know the silent arguments. Look on the maker's page and enter them in **Custom Args** |
| "Your antivirus flagged ..." | Take that installer out, get a fresh copy from the maker's page and scan it |
| An app failed | The log on the Desktop has the exit code. **Retry** often helps if another installation was running |
| A file is not added | The message names the reason: same name, a folder, a file type that cannot be packed, or the list is full |
| PackItPro itself fails | **Help > Report Issue** puts a cleaned log on the Desktop and opens the bug form |
