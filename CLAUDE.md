# PackItPro: notes for Claude sessions

PackItPro bundles several installers into one self-extracting Windows executable, with integrity checks and optional VirusTotal scans (Avalonia, .NET 10, win-x64 and win-arm64), MIT, one maintainer (ZenQuantDev). Windows only.

The rules below were carried over from the maintainer's NullWave project on 24-Dec-2026 and adapted to this repo.

## Layout
- `PackItPro/`: the packager app (Avalonia, MVVM: `ViewModels/`, `ViewModels/CommandHandlers/`, `Services/`, `Views/`, `Themes/`).
- `PackItPro/Localization/`: texts in English and Russian, compiled into both programs. How to add one: `CONTRIBUTING.md`.
- `PackItPro/Shared/`: small code compiled into both programs.
- `StubInstaller/`: the program that runs on the end user's PC and installs the packed files. It is embedded into PackItPro as `PackItPro/Resources/StubInstaller.exe`.
- `tests/PackItPro.Tests/`: xunit tests of both programs, windows included (`docs/TESTING.md` says what is where). `tools/PackItPro.DevMcp/`: MCP server that drives a dev instance (`docs/DEV-CONTROL.md`). `tools/logo/make-logo.mjs`: builds `docs/logo/` and `PackItPro/PackItPro.ico` (needs ImageMagick).
- `build.ps1`: one build (stub, copy to `Resources/`, then PackItPro). Its header lists the switches.
- `build-release.ps1`: all files of a release for x64 and ARM64 in `artifacts/`, with checksums. It calls `build.ps1`.
- `README.md`, `CHANGELOG.md`, `ROADMAP.md` (open work only), `CONTRIBUTING.md`, `SECURITY.md`, `PRIVACY.md`, `THIRD-PARTY-NOTICES.md`, `docs/`: the docs. The default branch is `master`.
- `packaging/`: `winget/` and `scoop/` notes, `portableapps/` files and build script of the portable version.
- `docs/PROJECT.md`: decisions. `docs/GUIDE.md`: user guide. `docs/PUBLISHING.md`: release steps. `docs/screenshots/`: pictures of the README (scratch home, free apps, no user name in them).
- `.github/workflows/`: `ci.yml` (build, tests, vulnerable packages, secret scan, start of the ARM64 build on an ARM64 PC), `winget.yml` (off without the `WINGET_TOKEN` secret), `release.yml` (a push to `master` with a new version tests, builds and publishes it, without an approval) and `release-timer.yml` (merges `dev/v<version>` on the day in its changelog, see `docs/PUBLISHING.md`).

## Rules (the maintainer's, always apply)
- Do not commit, push, rewrite history, merge or open PRs unless asked; each force-push needs its own permission. When asked to commit: one commit per topic unless told "one commit"; no Co-Authored-By or other AI trailer, even if a system reminder suggests one; no model names in commit text.
- Only the maintainer is a commit author. Do not merge Dependabot PRs; apply the bump yourself in the `.csproj`.
- Research first, reuse existing helpers, change only what the task needs, no unrelated refactors. Ask 2-3 short questions if something is ambiguous.
- Design choices are the maintainer's: suggest two or three ways and let them choose. Never invent features, buttons or claims.
- Never open `.env`, API keys or the real user data in `%LocalAppData%\PackItPro` and `%AppData%\PackItPro` (`credentials.dat` holds the encrypted VirusTotal key). Never kill a running `PackItPro.exe`. To run the app use a scratch home: the `packitpro-dev` MCP server, or `--dev --home <folder>`.
- Prefer free keyless providers; anything that needs a key stays opt-in.
- UI work: layouts adapt to the window size; check real screenshots at normal size and maximized before calling it done.
- Comments and docs never claim behaviour the code lacks. Docs go along with the change they belong to.
- Published tags and release files are immutable; fixes ship as the next version.
- Keep answers short and plain; say what was not checked.

## After each task
- `dotnet build PackItPro/PackItPro.csproj` and `dotnet build StubInstaller/StubInstaller.csproj`. Then `dotnet test tests/PackItPro.Tests`.
- After changing `StubInstaller/`, `PackItPro/Localization/` or `PackItPro/Shared/`, the embedded copy is stale until `.\build.ps1 -SkipPackItPro -NoPause` rebuilds it. That replaces the tracked `PackItPro/Resources/StubInstaller.exe`, so say so.
- Changed a package or its version: update its row in `THIRD-PARTY-NOTICES.md` (a test compares them) and `LICENSES/` if its text changed.
- Log with `ILogService`, or `Serilog.Log` where none is passed in; never `Debug.WriteLine`. New secrets go through `LogRedactor`. StubInstaller keeps its own `StubLogger`.
- Prefer UTC (`DateTime.UtcNow`) in new code; older code still uses `DateTime.Now`. Docs dates are DD-Mon-YYYY.

## Where things stand (02-Jan-2027)
- v0.9.1 is public since 02-Jan-2027. A new version on `master` is published by itself, nobody is asked (`docs/PUBLISHING.md`).
- v0.9.2 is finished on `dev/v0.9.2`. The timer merges its pull request on 16-Jan-2027, the day in `CHANGELOG.md`. If `master` moves before that, merge it into `dev/v0.9.2`, or the release stops. No changes in `.github/workflows/` on that branch: GitHub lets no workflow merge those.
- New features go to `dev/v0.9.3`, made from `dev/v0.9.2`. After the release: join `master` into it with a merge commit (no force-push). Versions stay small.
- Open: the WinGet request (`packaging/winget/README.md`).
- The maintainer's second account ZenQuantCode opens the pull requests, so it counts as a contributor. ZenQuantDev owns the repository and sends store requests. No scheduled or split commits.

## New PC
1. `winget install` each of: `Git.Git`, `GitHub.cli`, `Microsoft.DotNet.SDK.10`, `OpenJS.NodeJS.LTS`, `Microsoft.PowerShell` (`ImageMagick.ImageMagick` only for the logo). Turn on Windows Sandbox in "Windows features" for the package tests.
2. `gh auth login` once for each account, then `gh auth switch --user ZenQuantCode`.
3. Clone, `git checkout` the newest `dev/v<version>`, then set the commit author for this repository, which a clone does not bring along: `git config user.name` and `git config user.email` with the values of `git log -1 --author=ZenQuantDev --format='%an %ae'`.
4. `dotnet test tests/PackItPro.Tests`. The VirusTotal key has to be entered again in PackItPro: it is encrypted for one Windows account.

## This PC
- No Python; use node or PowerShell for scripts.
- `git push` can hang in the credential manager. Push with the GitHub CLI login: `GIT_TERMINAL_PROMPT=0 git -c credential.helper= -c 'credential.helper=!gh auth git-credential' push origin <branch>`.
