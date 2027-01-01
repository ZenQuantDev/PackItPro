# Privacy

PackItPro runs on your PC. There is no account, no server of ours and no usage statistics.

## What is stored on your PC

Everything lies in `%LocalAppData%\PackItPro`, except your own color themes in `%AppData%\PackItPro\Themes`.

| What | Why |
| --- | --- |
| Settings | your choices in the app |
| VirusTotal key | only if you enter one; encrypted for your Windows account (DPAPI). A key file that cannot be read is kept as `credentials.dat.bad-<date>` when you save a new key; **Delete VirusTotal API Key** removes both |
| Scan cache and trusted files | SHA-256 hashes of files with their scan result or your trust mark |
| Logs | 7 days, errors 14 days. Your VirusTotal key and the path of your user folder are taken out; file names stay in |

Installers from winget go to `PackItPro` in your Downloads folder and stay there. A project file is saved where you choose; it holds the paths of
files outside its folder, which may contain your Windows user name.

After a crash PackItPro writes `PackItPro-Crash-Report.md` to your Desktop, with the same things taken out. It is never sent; you decide.

The portable version keeps all of this in its own `Data` folder, also the crash report and the winget downloads, and does not look for updates by itself.

A finished package writes a log to the Desktop of the person who runs it. That log contains full paths, including the Windows user name.
A silent run writes it to the Desktop only after a failure, or to the file named with `/log`.

**Help > Report Issue** puts a copy of PackItPro's log on your Desktop and opens the bug form on GitHub with the versions of PackItPro and Windows
filled in. The log is not sent; you decide whether to attach it.

## What goes over the network

- **GitHub** (`api.github.com`, `github.com`): 8 seconds after the start PackItPro asks for the newest release (not when winget or Scoop installed it). It downloads one only when you agree.
- **VirusTotal** (`www.virustotal.com`): only when you scan, with your own key. It sends the SHA-256 of a file. If VirusTotal does not know the
  file, **the file itself is uploaded**, and VirusTotal may share it with security companies. Do not scan files that must stay private.
- **winget** (part of Windows, by Microsoft): only when you search, download or check installers. PackItPro starts it, and winget sends the search
  text or app name to Microsoft's app list (`cdn.winget.microsoft.com`) and downloads installers from the address of the app's maker.
  Microsoft may collect usage data through winget; that is a setting of winget, not of PackItPro.

A finished package contacts nobody by itself. When it was made with **Offer updates with winget** and the person at that PC clicks **Look for Updates**,
winget contacts Microsoft and the makers of the apps, as above. The installers inside a package may contact others too. It hands the chosen files to the antivirus of that PC, which may have its own
cloud check; that is a setting of the antivirus.
