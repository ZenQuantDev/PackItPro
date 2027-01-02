#!/usr/bin/env bash
# Are the files ready for a release? Run from the top folder: bash tools/check-release.sh [last-released-version]
# Prints every problem and ends with 1, or prints the version and ends with 0. Used by .github/workflows/release.yml.
set -uo pipefail

last="${1:-}"
v=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' PackItPro/PackItPro.csproj | head -1)
[[ "$v" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]] || { echo "PackItPro.csproj has no usable <Version> ('$v')"; exit 1; }

bad=0
problem() { echo "$1"; bad=1; }

# "~" sorts before the end of the text, so 0.9.2-beta.1 comes before 0.9.2.
if [ -n "$last" ] && { [ "$v" = "$last" ] || [ "$(printf '%s\n' "${v/-/\~}" "${last/-/\~}" | sort -V | tail -1)" != "${v/-/\~}" ]; }; then
    problem "$v is not higher than the last release $last"
fi

# The newest section of the changelog: its heading, and the first line with text below it, which starts with the date.
top=$(tr -d '\r' < CHANGELOG.md | grep -m1 '^## ')
below=$(tr -d '\r' < CHANGELOG.md | awk '/^## /{ if (on) exit; on=1; next } on && NF { print; exit }')
[ "$top" = "## v$v" ] || problem "The newest heading in CHANGELOG.md has to be: ## v$v (now: $top)"
day='(0[1-9]|[12][0-9]|3[01])-(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec)-20[0-9][0-9]'
[[ "$below" =~ ^$day([^0-9]|$) ]] || problem "Below '$top' CHANGELOG.md has to start with the date, DD-Mon-YYYY (now: $below)"

# A version that only got its number must not go out by itself.
tr -d '\r' < CHANGELOG.md | awk '/^## /{ if (on) exit; on=1; next } on && /^- /{ found=1 } END { exit !found }' \
    || problem "'$top' in CHANGELOG.md has no entry yet (a line with \"- \")"

[ "$bad" = 0 ] && echo "$v"
exit "$bad"
