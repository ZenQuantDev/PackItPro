# Privacy

PackItPro runs on your PC. There is no account, no server of ours and no usage statistics.

## What is stored on your PC

Everything lies in `%LocalAppData%\PackItPro`, except your own color themes in `%AppData%\PackItPro\Themes`.

| What | Why |
| --- | --- |
| Settings | your choices in the app |
| VirusTotal key | only if you enter one; encrypted for your Windows account (DPAPI) |
| Scan cache and trusted files | SHA-256 hashes of files with their scan result or your trust mark |
| Logs | 7 days, errors 14 days. Your VirusTotal key and the path of your user folder are taken out; file names stay in |

After a crash PackItPro writes `PackItPro-Crash-Report.md` to your Desktop, with the same things taken out. It is never sent; you decide.

A finished package writes a log to the Desktop of the person who runs it. That log contains full paths, including the Windows user name.

## What goes over the network

- **GitHub** (`api.github.com`, `github.com`): 8 seconds after the start PackItPro asks for the newest release. It downloads one only when you agree.
- **VirusTotal** (`www.virustotal.com`): only when you scan, with your own key. It sends the SHA-256 of a file. If VirusTotal does not know the
  file, **the file itself is uploaded**, and VirusTotal may share it with security companies. Do not scan files that must stay private.

A finished package contacts nobody. The installers inside it may.
