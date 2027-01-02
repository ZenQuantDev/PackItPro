# Running a package without a window

```bat
MyPackage.exe /quiet /log C:\Logs\apps.log
```

| Switch | What it does |
| --- | --- |
| `/quiet` | Installs without a window or a message. **Using it accepts the terms** that the window shows otherwise |
| `/log <file>` | Writes the log to this file instead of the Desktop, and replaces an older one. Works with and without `/quiet` |

`-quiet` and `-log` work too. Any other switch stops the package before it unpacks anything.

## What gets installed

The apps that the window would have ticked: all except those marked **Optional** in PackItPro, those that are not for this PC (processor or
Windows 11), and those that are installed already in the same or a newer version. The log names the ones left out.

The winget update that a package can offer at the end is not part of a silent run.

Without `/log` a silent run leaves a log on the Desktop only when something failed.

## Exit codes

| Code | Meaning |
| --- | --- |
| 0 | Everything worked, or there was nothing to install |
| 3010 | Everything worked, Windows needs a restart. The package does not restart it |
| 1 | An app failed, the antivirus of the PC flagged a file, or the package is damaged. See the log |
| 87 | Unknown switch, or the log file cannot be written |
| 1602 | Administrator rights were declined or could not be asked for |

The package is a window program, so the command prompt does not wait for it by itself:

```bat
start /wait "" MyPackage.exe /quiet
echo %errorlevel%
```

```powershell
(Start-Process .\MyPackage.exe '/quiet' -Wait -PassThru).ExitCode
```

## Administrator rights

`/quiet` does not go around the administrator prompt. A package that needs these rights still shows it, unless it is started from a program
that already has them, for example a command prompt opened as administrator.
