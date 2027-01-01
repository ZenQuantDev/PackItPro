# WinGet

Goal: `winget install ZenQuantDev.PackItPro`. Nothing has been sent yet, and no version was tried.

## Before the first version

1. v0.9.1 is public on GitHub. It has to be this one or newer: the updater of v0.9.0 would replace the file behind winget's back.
2. PackItPro's own updater keeps quiet when winget installed it (`AppPaths.UpdateCommand`), so nothing is left to build.
3. Make the files with Microsoft's tool, on the maintainer's PC and account. It asks for the texts and computes the checksum:

   ```powershell
   winget install Microsoft.WingetCreate
   wingetcreate new https://github.com/ZenQuantDev/PackItPro/releases/download/v0.9.1/PackItPro.exe https://github.com/ZenQuantDev/PackItPro/releases/download/v0.9.1/PackItPro-arm64.exe
   ```

   Identifier `ZenQuantDev.PackItPro`, installer type `portable`, command `packitpro`, license MIT.
4. `winget validate --manifest <folder>`, then install from that folder in Windows Sandbox.
5. `wingetcreate submit <folder>` opens the pull request. A moderator looks at it.

## Later versions

Add a classic GitHub token with `public_repo` as the secret `WINGET_TOKEN`. From then on `.github/workflows/winget.yml` sends each stable release by itself.
Without the secret it does nothing.
