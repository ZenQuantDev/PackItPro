# Releases and publishing

## What runs on GitHub

| Workflow | When | What |
| --- | --- | --- |
| `ci.yml` | every push and pull request | secret scan, vulnerable packages, build without warnings, tests, smoke test, the same for ARM64 on an ARM64 PC |
| `release.yml` | every push to `master`; started by `release-timer.yml` or by hand; pull requests that change the release scripts | on `master` with a new version: checks version and changelog, tests, x64, ARM64 and portable build, smoke test of both files, checksums, draft, and then makes it public. With a version that is already public it ends at once. Anywhere else it only builds |
| `release-timer.yml` | five times a day; by hand it only looks, unless `dry-run` is off | merges the pull request of a version on the day in its changelog and starts `release.yml` |
| `winget.yml` | started by `release.yml` after a stable release, or by hand | opens the update at microsoft/winget-pkgs. Does nothing without the `WINGET_TOKEN` secret |

`master` takes only pull requests with green `build` and `secret-scan` checks. It also wants a straight line, so use **Squash and merge**. Since 26-Dec-2026 it no longer asks for signed commits: that blocked every normal merge. `v*` tags cannot be moved or deleted.

Nobody is asked before a release: **merging a new version into `master` publishes it.** When a check or a test is red, nothing becomes public. The environment `release` is no longer used.

## Release steps

1. The hand checks in [TESTING.md](TESTING.md) are done, or the notes say what is open.
2. The version in `PackItPro/PackItPro.csproj` is new, the newest section of `CHANGELOG.md` is `## v<version>`, and the line below it starts with the date (DD-Mon-YYYY). `bash tools/check-release.sh 0.9.0` (the last released version) checks that; `release.yml` runs the same check.
3. Optional: `docs/RELEASE-NOTES-<version>.md`, a short text for readers. Its first line is the title of the release (`## PackItPro v0.9.0 - "Fresh Start"`). Without it the release shows the section of the changelog.
4. Open the pull request from `dev/v<version>` into `master`, not as a draft. It must not be behind `master`.
5. Merge it, or leave that to the timer: on the day in the changelog it merges the pull request if its checks are green and the changelog has entries. Without a date nothing happens. A pull request that changes files in `.github/workflows/` has to be merged by hand; GitHub allows no workflow to do that.
   The release then sets the tag `v<version>` and starts `winget.yml`. Do not push a tag by hand: `release.yml` stops when the tag is there without a public release.
   If a run failed for a reason outside the code: Actions > Release > Run workflow on `master`.
6. Update an older version with **Help > Check for Updates** and see that it works.

A release that is out is never changed. A mistake is fixed in the next version.

## Stores

| Store | State |
| --- | --- |
| GitHub Releases | in use |
| WinGet | prepared, nothing sent: [packaging/winget/README.md](../packaging/winget/README.md) |
| PortableApps.com | the package can be built, nothing sent: [packaging/portableapps/README.md](../packaging/portableapps/README.md) |
| Scoop | from v0.9.1 on by itself, a file in each release: [packaging/scoop/README.md](../packaging/scoop/README.md) |

Nothing is code-signed.
