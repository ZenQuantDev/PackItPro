# Scoop

```powershell
scoop install https://github.com/ZenQuantDev/PackItPro/releases/latest/download/packitpro.json
scoop update packitpro
```

`build-release.ps1` writes `packitpro.json` with the version, the addresses and the checksums, and `release.yml` attaches it to the release. The address
above always leads to the newest stable release, so there is nothing to do after a release. The first one with this file is v0.9.1.

There is no bucket (a repository Scoop clones): for one app the file is enough, and cloning this repository would download over 200 MB.
PackItPro's own updater keeps quiet when Scoop installed it: `AppPaths.UpdateCommand`.
