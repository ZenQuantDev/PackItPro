# PortableApps.com

`PackItProPortable_<version>.paf.exe` installs PackItPro on a USB stick or into a synced folder, with or without the
[PortableApps.com](https://portableapps.com) platform. Nothing has been sent to PortableApps.com yet.

## Build it

`release.yml` does this for every release. By hand:

1. `.\build.ps1` in the top folder.
2. `.\packaging\portableapps\get-tools.ps1 -Out X:\PortableApps` downloads the PortableApps.com Launcher and Installer from
   [SourceForge](https://sourceforge.net/projects/portableapps/files/) and checks them. PortableApps.com wants each release built with the newest
   Installer: when there is a newer one, change its version and hash in that script (25-Dec-2026: Launcher 2.2.9, Installer 3.9.26).
3. `.\packaging\portableapps\build.ps1 -Tools X:\PortableApps`

The result is in `packaging/portableapps/publish/`, which git ignores. The version comes from `PackItPro.exe`.
`.\build-release.ps1 -PortableTools X:\PortableApps` does all of it together with the other release files. The portable version is the x64 program.

## What is here

| Path in `PackItProPortable/` | What |
| --- | --- |
| `App/AppInfo/appinfo.ini` | name, category and license for the platform; `build.ps1` adds the version |
| `App/AppInfo/Launcher/PackItProPortable.ini` | what the launcher sets before it starts PackItPro |
| `App/AppInfo/appicon_*.png` | made by `tools/logo/make-logo.mjs` |
| `help.html` | the help page the format asks for |

The launcher sets `PACKITPRO_HOME` to `Data\settings` and `PACKITPRO_PORTABLE` to `1`. It also corrects the drive letter in `settings.json`, and
gives PackItPro its own TEMP folder that it deletes at the end. What PackItPro does differently then: [PROJECT.md](../../docs/PROJECT.md#portable-version).

## Getting it listed

These steps are the maintainer's, with an account on portableapps.com:

1. Post the `.paf.exe` as a development test in their forum. They name such files `PackItProPortable_0.9.0_Dev_Test_1.paf.exe`.
2. Answer what the testers find. The PortableApps.com team decides about the listing.

Their site refuses automated reading, so the current rules were read from search results and their GitHub projects: check
[the format](https://portableapps.com/development/portableapps.com_format) by hand before posting. An old page of the manual says that apps
needing .NET are not accepted; PackItPro brings .NET along, as paint.net does, which they list.
