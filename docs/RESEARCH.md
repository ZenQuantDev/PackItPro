# Research: ideas for PackItPro

> Collected on 25-Dec-2026. Ideas 1-5, 7, 9 and 11 were built for v0.9.0 the same day; the last column says what happened to each.
> "Tried" means done on a real PC; everything else comes from search summaries of the linked pages, which were not opened. Check a page again before building on it.

## Where PackItPro stands

One offline `.exe` out of your own installers, free, open source, with a window where the person picks the apps, a check of the contents and VirusTotal.
What it could not do when this was written (checked in the code):

- **A package cannot be saved and opened again.** Files, order, arguments and shortcuts are gone after closing. **Export List** writes a list that cannot be loaded.
- **A package always shows its window.** It has no command line switch for a silent run.
- It does not look whether an app is already installed. Only the installer's own answer (exit code 1638) is understood.
- A restart that an installer asks for is only reported; nothing goes on after it.
- Every installer has to be found and downloaded by hand.

## Similar projects

| Project | What it is | Worth learning from | Not for us |
| --- | --- | --- | --- |
| [Ninite](https://ninite.com/help/how-ninite-works/) | Pick apps on a website, get one installer. Pro costs money | Skips apps that are up to date ("Skipped (up to date)"); [`/silent` with a report file](https://ninite.com/help/features/silent.html); [frozen offline installers](https://ninite.com/help/features/offline.html); [audit](https://ninite.com/help/features/audit.html); a [switch](https://ninite.com/help/features/switches.html) that turns off the apps' own auto-update | Its own servers and app list |
| [Silent Install Builder](https://www.componentsource.com/product/silentinstallbuilder/features) | The closest one: several installers in one package. Windows, from about $293 | Finds the silent arguments; [records clicks](https://www.softpedia.com/get/Authoring-tools/Setup-creators/Silent-Install-Builder.shtml) for installers that have none; disk spanning | Click recording: fragile |
| [WiX Burn](https://wixtoolset.org/docs/tools/burn) | Engine for developers, written in XML | "Is it installed" condition per package; "vital" packages that stop the rest; [`-quiet`, `-passive`, `-norestart`, `-log`](https://docs.firegiant.com/wix/tools/burn/wixstdba/); goes on after a restart | [Rollback](https://wixtoolset.org/docs/tools/burn) of foreign installers |
| [UniGetUI](https://docs.devolutions.net/unigetui/guides/new-computer/create-a-bundle) | Window for winget, Scoop and others | A bundle is a file (`.ubundle`, JSON) to save, share and open. **Opening one leaves out custom arguments by default and shows a security report** | Needs internet and the package managers on the other PC |
| [winstall](https://pureinfotech.com/winget-bulk-install-apps-windows-11/) | Website that makes a winget script | Choosing apps by name instead of hunting for files | Online only |
| [Patch My PC Home Updater](https://patchmypc.com/home-updater) | Updates 500+ apps, free for private use | Holds back restarts; skips chosen apps | Being an updater |
| [WPI](https://www.majorgeeks.com/files/details/windows_post_install_wizard_(wpi).html) (ended 2017), [PostInstallWizard](https://sourceforge.net/projects/postinstallwizzard-piw/) (alpha, MIT, PowerShell) | Setting up a fresh Windows | Preselected apps, a timer that starts by itself, limits by Windows version and x64/x86, portable apps from a ZIP, builder and installer apart | - |

No free project found here offers all of this together: an offline single file, own installers, a window for the end user, and a virus check. That is PackItPro's place.

## Ideas

Size: S about a day of work for a session, M a few, L more. Value is an estimate.

| # | Idea | Why | Size | Value | Outcome |
| --- | --- | --- | --- | --- | --- |
| 1 | **Save and open a package project** | Rebuild a package with newer installers without typing everything again; UniGetUI bundles show the idea | M | High | v0.9.0 |
| 2 | **Get installers from winget** by name | No hunting for downloads; the checksum is checked, and the silent arguments come from the app's own entry instead of our guess | M | High | v0.9.0 |
| 3 | **"Already installed" in the package window**, with the version | Nobody reinstalls what they have. Builds on 2 (product code) or on data read from the `.msi` | M | High | v0.9.0 |
| 4 | **Silent run**: `package.exe /quiet /log <file>` with a useful exit code | IT use, scripts, automatic tests of our own packages | S-M | High for IT | v0.9.0 |
| 5 | **App groups and preselection**, for example "optional", off by default | The packager knows what is needed, the other person decides the rest | S-M | Medium | v0.9.0 as "Optional", without groups |
| 6 | **Portable apps**: unpack a ZIP to a folder and make a shortcut | Many small tools have no installer | M | Medium | Planned, later: needs its own place, updates and removal |
| 7 | **Your own title, picture and welcome text** in the package window | It says who made it and why; helps friends trust it | S-M | Medium | v0.9.0, without the picture |
| 8 | **Go on after a restart** | Drivers and .NET sometimes need it. [Antivirus sometimes blocks this in Burn](https://www.firegiant.com/blog/2021/9/23/wix-online-meeting-220-highlights/) | M-L | Medium | Planned, later: antivirus programs sometimes block it, and it is rare |
| 9 | **"Must work" apps**: stop if one fails | An app that needs a runtime before it | S | Medium | v0.9.0 |
| 10 | **Limits per app** (x64, ARM64, Windows 11) | One package for different PCs | S-M | Low-medium | Planned, later: installers refuse a wrong PC themselves |
| 11 | **Check for updates of a project**: which installers in it are old | Works only with 1 and 2 | S after 1 and 2 | Medium | v0.9.0 |
| 12 | **Splitting packages above 4 GB** | Windows cannot start a bigger `.exe` | M | Low | Planned, later: rare, and one file is the point |

Advised against here, but planned as the last ones since 25-Dec-2026: click recording, rollback of foreign installers, an own app catalog or server, keeping apps updated
on the other PC. The order of everything that is left: [ROADMAP.md](../ROADMAP.md).

### What was tried: winget (idea 2)

25-Dec-2026, winget 1.30.320, `winget download --exact --id <app> --architecture x64 --download-directory <folder>` for 7-Zip and ShareX. It worked for both:

- winget compares the file with the published SHA-256 and says "Successfully verified installer hash".
- Next to the installer it writes a `.yaml` file with installer type, scope (user or machine), **silent arguments**, **product code** (for idea 3), checksum and **license** (packages are passed on, so the license matters).
- It needs no key. winget contacts Microsoft's index and the app's own download address, so `PRIVACY.md` would need a line.
- An app that needs others lists them in the `.yaml` file (Windows Terminal, for example). PackItPro names them and does not download them.
- Some apps come only as a `.zip` (ripgrep). PackItPro refuses those.
- Not tried: Store apps, a PC without winget.

### Safety notes

- **Project files (1) and arguments:** a project from somebody else can carry harmful arguments. Do what UniGetUI does: show them before use.
- **Silent run (4)** skips the terms and the choice of apps. The administrator prompt must stay.
- **Detecting apps (3):** read the Uninstall keys in the registry, 64-bit, 32-bit and per user. Do not use `Win32_Product`: it [starts a slow repair check](https://devblogs.microsoft.com/scripting/use-powershell-to-find-installed-software/). For `.msi` the [upgrade code](https://www.hanselman.com/blog/batch-file-voodoo-determine-if-multiple-and-which-versions-of-an-msiinstalled-product-are-installed-using-upgradecode) stays the same between versions, the product code does not. Some apps cannot be found.

## Ideas from NullWave

Read on 25-Dec-2026 (roadmap, decisions, designs, publishing notes). Already taken over: docs layout, logs, licenses, Russian, tests, CI, dev MCP server.

| Idea in NullWave | For PackItPro |
| --- | --- |
| Undo for destructive steps, hold to confirm | Undo for **Remove** and **Clear All** in the list: built for v0.9.0 |
| Export and import of settings, never with API keys | Planned, later: a project file (idea 1) covers what matters most |
| WinGet entry (`docs/PUBLISHING.md`) | Fits: one portable `.exe`. The own updater must then stay quiet (`install-source` file). Its first entry still waits for a moderator |
| Own Scoop bucket | Fits, no review and no star limit |
| "Also offer test versions" switch | Later, when there are testers |
| Website from the repository's own texts, GIF of the app | A GIF in the README is the cheap part |
| "Report a problem" with the cleaned log | Built for v0.9.0 in **Report Issue** |
| Tests from edge cases, mutation testing | Good for `ManifestGenerator` and `ExitCodeClassifier` |
| Toasts: errors stay, repeats are counted | Not needed: PackItPro shows errors in dialogs |
| Plugins, pairing, wallpapers, seasons, badges | Not for this app |

## PortableApps.com

Read on 25-Dec-2026 from their GitHub projects, their two tools and search results; their site refuses automated reading.

- Current: format 3.9, Installer 3.9.26, Launcher 2.2.9. Both tools take the app's folder as argument and then run without questions.
- One folder per app: `App` and `Other` are replaced by an update, `Data` stays. The launcher sets variables, corrects paths and cleans TEMP.
- The host PC must look as before afterwards, and the app must survive a new drive letter.
- [paint.net's settings](https://github.com/PortableApps/AppConfigs/tree/master/P/PaintDotNet) show that a program with its own .NET is accepted.
- The value `UsesDotNetVersion=7bundle` there is explained nowhere we could read, so PackItPro does not use it.

## Signing and SmartScreen

- PackItPro and every package are unsigned, so Windows may warn. **Signing PackItPro does not sign the packages it makes:** each one is a new file on the user's PC.
- [Microsoft's signing service](https://learn.microsoft.com/windows/apps/package-and-deploy/code-signing-options): about $10 a month, individuals only from the USA and Canada, and new files still warn until enough people downloaded them. Other certificates: $150-300 a year.
- [SignPath Foundation](https://signpath.org/terms) is free for open source, but NullWave's notes say it may refuse projects without independent reviews. NullWave put it off on 23-Dec-2026, and pays for no signing.
- What could help the packages: let people who own a certificate sign the finished file. **Open question:** a signature is added at the end of the file, and our installer looks for its data exactly there. A signed package would probably not start today; not tried.
- False alarms of antivirus programs: [send the file to the maker](https://learn.microsoft.com/defender-xdr/developer-faq). There is no list to get on in advance.

## Not found out

- What users ask for: no useful forum threads turned up, and the repository has no issues.
- Licenses of the apps people would pack. Many do not allow passing them on.
- Silent Install Builder and Ninite Pro were not tried, only read about.
