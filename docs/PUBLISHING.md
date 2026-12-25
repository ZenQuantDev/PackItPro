# Releases and publishing

## What runs on GitHub

| Workflow | When | What |
| --- | --- | --- |
| `ci.yml` | every push and pull request | secret scan, vulnerable packages, build without warnings, tests, smoke test, the same for ARM64 on an ARM64 PC |
| `release.yml` | a `v*` tag; by hand, and in pull requests that change the release scripts, it only builds | tests, x64, ARM64 and portable build, smoke test of the x64 file, checksums, draft, then waits for the approval. A second job starts the ARM64 file on an ARM64 machine; it does not stop the release |
| `scheduled-release.yml` | on the day written in it, or by hand | merges the pull request of the version, sets the tag and starts `release.yml`, which waits for the approval. By hand it only checks, unless `dry-run` is off |
| `winget.yml` | started by `release.yml` after a stable release, or by hand | opens the update at microsoft/winget-pkgs. Does nothing without the `WINGET_TOKEN` secret |

`master` takes only pull requests with green `build` and `secret-scan` checks. It also wants a straight line, so use **Squash and merge**. Since 26-Dec-2026 it no longer asks for signed commits: that blocked every normal merge. `v*` tags cannot be moved or deleted.

## Release steps

1. The hand checks in [TESTING.md](TESTING.md) are done, or the notes say what is open.
2. The version is the same in `PackItPro/PackItPro.csproj`, `CHANGELOG.md` and the tag. Put the date into the changelog: with "Not released yet" there, a tag is refused.
3. Optional: `docs/RELEASE-NOTES-<version>.md`, a short text for readers. Without it the release shows the section of the changelog.
4. Merge the pull request into `master`. Then run `release.yml` by hand there (Actions > Release > Run workflow): it builds and tests everything and publishes nothing.
5. Push the tag `v<version>` on `master`.
6. Look at the draft. When the job `smoke-arm64` is red, the notes have to say that ARM64 is not tested. All files are there, the portable version too. Then approve: Actions > the run > Review deployments. **Reject** leaves the draft.
7. Update an older version with **Help > Check for Updates** and see that it works.

A release that is out is never changed. A mistake is fixed in the next version.

## Stores

| Store | State |
| --- | --- |
| GitHub Releases | in use |
| WinGet | prepared, nothing sent: [packaging/winget/README.md](../packaging/winget/README.md) |
| PortableApps.com | the package can be built, nothing sent: [packaging/portableapps/README.md](../packaging/portableapps/README.md) |
| Scoop | from v0.9.1 on by itself, a file in each release: [packaging/scoop/README.md](../packaging/scoop/README.md) |

Nothing is code-signed.
