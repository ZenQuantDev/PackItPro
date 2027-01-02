# WinGet

Goal: `winget install ZenQuantDev.PackItPro`. Nothing has been sent yet, and no version was tried.

## Before the first version

1. v0.9.1 is public on GitHub. It has to be this one or newer: the updater of v0.9.0 would replace the file behind winget's back.
2. PackItPro's own updater keeps quiet when winget installed it (`AppPaths.UpdateCommand`), so nothing is left to build.
3. The files are in [manifest](manifest). Put the two checksums from `SHA256SUMS.txt` of the release in place of the zeros, and the release date if you like.
4. `winget validate --manifest packaging\winget\manifest`, then install from that folder in Windows Sandbox.
5. `winget install Microsoft.WingetCreate`, then `wingetcreate submit packaging\winget\manifest` with the account ZenQuantDev (it sent NullWave) opens the pull request. A moderator looks at it.

## Later versions

Add a classic GitHub token with `public_repo` as the secret `WINGET_TOKEN`. From then on `.github/workflows/winget.yml` sends each stable release by itself.
Without the secret it does nothing.
