# Contributing to PackItPro

Thanks for your interest! Here's how to contribute:

## Rules
- Credit the original author: ZenQuant
- No malicious features (see DISCLAIMER.md)
- Follow the existing code style (.editorconfig)
- Write clean, readable C#

## How to contribute
1. Fork the repo
2. Create a branch: `git checkout -b feature/your-feature`
3. Commit clearly: `git commit -m "feat: add your feature"`
4. Push and open a Pull Request

## Commit style
- `feat:` new feature
- `fix:` bug fix
- `chore:` maintenance
- `docs:` documentation
- `refactor:` code cleanup

## Issues, discussions and pull requests
- **Issues** are for bugs and accepted tasks. Use the forms; one problem per issue. Add your PackItPro and Windows version.
- **Discussions** are for questions, ideas and show-and-tell. A good idea can become an issue once it is clear what to build.
- **Pull requests**: one topic each, branch from `dev/v<next version>` if there is one, otherwise from `master`, keep the change small, and fill in the checklist. `master` only takes pull requests with green checks.
- Before you open a pull request run `dotnet build PackItPro/PackItPro.sln` and `dotnet test tests/PackItPro.Tests`. For interface changes also run the smoke test ([docs/DEV-CONTROL.md](docs/DEV-CONTROL.md)). After a change in `StubInstaller/` also run `.\build.ps1 -SkipPackItPro -NoPause`.
- A new or updated package needs its row in `THIRD-PARTY-NOTICES.md`; the tests check it.
- Every text on the screen goes through `L.T("English text {0}", value)` in code or `{loc:Loc 'English text'}` in `.axaml`, and gets a line in
  `PackItPro/Localization/Russian.cs`; the tests check it. Logs stay English. A new language is a table like `Russian.cs`, a line in
  `L.Languages` and one in the Language menu of `MainWindow.axaml`.
- Use `DateTime.UtcNow` in new code and write docs dates as `DD-Mon-YYYY`.
- Commits should be signed off as yourself; no AI attribution lines are needed.
- Security problems: use the private report on the Security tab (see `SECURITY.md`), not a public issue.

## Labels
`bug`, `enhancement`, `question`, `documentation` for the type; `ui`, `windows`, `security` for the area; `needs-info` and `blocked` for status.
