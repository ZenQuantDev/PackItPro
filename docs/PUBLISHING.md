# Releases and publishing

## What runs on GitHub

| Workflow | When | What |
| --- | --- | --- |
| `ci.yml` | every push and pull request | secret scan, vulnerable packages, build without warnings, tests, smoke test |
| `release.yml` | a `v*` tag; by hand it only builds | tests, full build, smoke test of the finished file, checksums, draft, then waits for the approval |
| `winget.yml` | started by `release.yml` after a stable release, or by hand | opens the update at microsoft/winget-pkgs. Does nothing without the `WINGET_TOKEN` secret |

`master` takes only pull requests with green `build` and `secret-scan` checks. It also wants signed commits in a straight line, so use **Squash and merge**: GitHub signs that commit itself.

## Release steps

1. The hand checks in [TESTING.md](TESTING.md) are done, or the notes say what is open.
2. The version is the same in `PackItPro/PackItPro.csproj`, `CHANGELOG.md` and the tag. Put the date into the changelog.
3. Optional: `docs/RELEASE-NOTES-<version>.md`, a short text for readers. Without it the release shows the section of the changelog.
4. Merge the pull request into `master`. Then run `release.yml` by hand there (Actions > Release > Run workflow): it builds and tests everything and publishes nothing.
5. Push the tag `v<version>` on `master`.
6. Look at the draft, then approve: Actions > the run > Review deployments. **Reject** leaves the draft.
7. Update an older version with **Help > Check for Updates** and see that it works.

A release that is out is never changed. A mistake is fixed in the next version.

## Stores

| Store | State |
| --- | --- |
| GitHub Releases | in use |
| WinGet | prepared, nothing sent: [packaging/winget/README.md](../packaging/winget/README.md) |
| PortableApps.com | the package can be built, nothing sent: [packaging/portableapps/README.md](../packaging/portableapps/README.md) |
| Scoop, own bucket | idea; no review and no star limit |

Nothing is code-signed.
