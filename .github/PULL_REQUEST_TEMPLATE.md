## What and why


## Checklist

- [ ] One topic only, small enough to review
- [ ] `dotnet build PackItPro/PackItPro.csproj` and `dotnet build StubInstaller/StubInstaller.csproj` have no warnings; `dotnet test tests/PackItPro.Tests` passes
- [ ] Tests added or changed for new behavior
- [ ] `StubInstaller/` changed: `PackItPro/Resources/StubInstaller.exe` rebuilt with `.\build.ps1 -SkipPackItPro -NoPause`
- [ ] Docs updated (README, CHANGELOG) if behavior changed
- [ ] New texts have a line in `PackItPro/Localization/Russian.cs`
- [ ] New or changed network address is listed in `PRIVACY.md`; new or changed package is in `THIRD-PARTY-NOTICES.md` and `LICENSES/`
- [ ] No secrets, personal data or other generated binaries
- [ ] UI changes: checked at normal size and maximized (screenshots below)

## Screenshots (UI changes)

