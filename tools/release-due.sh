#!/usr/bin/env bash
# Merges the pull request of a version whose day has come, and starts release.yml. Used by .github/workflows/release-timer.yml.
# The day is the date in the newest section of CHANGELOG.md on the branch dev/v<version>. Without a date nothing happens.
# To look only: GITHUB_REPOSITORY=ZenQuantDev/PackItPro DRY_RUN=true bash tools/release-due.sh
set -euo pipefail

repo="repos/$GITHUB_REPOSITORY"
today="${TODAY:-$(date -u +%F)}"
check="$PWD/tools/check-release.sh"
version_of() { sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$1" | head -1; }
file() { mkdir -p "$(dirname "$2/$1")"; gh api -H "Accept: application/vnd.github.raw" "$repo/contents/$1?ref=$3" > "$2/$1"; }
start() {
    if [ "${DRY_RUN:-}" = true ]; then echo "Dry run: would start release.yml"; return; fi
    gh api -X POST "$repo/actions/workflows/release.yml/dispatches" -f ref=master
    echo "Started release.yml"
}

last=$(gh api "$repo/releases/latest" --jq .tag_name)

# Only branches of this repository: a fork can name its branch the same.
prs=$(gh api "$repo/pulls?state=open&base=master&per_page=100" --jq '.[]
    | select((.draft | not) and .head.repo.full_name == .base.repo.full_name and (.head.ref | test("^dev/v[0-9]+[.][0-9]+[.][0-9]+$")))
    | "\(.number) \(.head.ref) \(.head.sha)"')
while read -r number branch sha; do
    [ -n "$number" ] || continue
    dir=$(mktemp -d)
    file CHANGELOG.md "$dir" "$sha"
    file PackItPro/PackItPro.csproj "$dir" "$sha"
    day=$(tr -d '\r' < "$dir/CHANGELOG.md" | awk '/^## /{ if (on) exit; on=1; next } on && NF { print; exit }' | grep -oE '^[0-9]{2}-[A-Z][a-z]{2}-20[0-9]{2}' || true)
    [ -n "$day" ] || { echo "$branch: no date in its changelog, not scheduled"; continue; }
    day=$(date -u -d "$day" +%F)
    [[ ! "$day" > "$today" ]] || { echo "$branch: its day is $day, today is $today"; continue; }

    version=$(cd "$dir" && bash "$check" "${last#v}") || { echo "::error::$branch is due, but not ready: $version"; exit 1; }
    [ "$branch" = "dev/v$version" ] || { echo "::error::$branch holds the version $version"; exit 1; }
    # GitHub lets no workflow merge a change of workflows.
    [ -z "$(gh api --paginate "$repo/pulls/$number/files?per_page=100" --jq '.[].filename | select(startswith(".github/workflows/"))')" ] \
        || { echo "::error::Pull request $number changes workflows. It has to be merged by hand"; exit 1; }
    for _ in 1 2 3 4 5; do
        state=$(gh api "$repo/pulls/$number" --jq .mergeable_state)
        [ "$state" = unknown ] || break
        sleep 5
    done
    [ "$state" = clean ] || { echo "::error::Pull request $number cannot be merged ($state). Checks red, or master is ahead?"; exit 1; }
    if [ "${DRY_RUN:-}" = true ]; then echo "Dry run: would merge pull request $number ($branch)"; start; exit 0; fi
    gh api -X PUT "$repo/pulls/$number/merge" -f merge_method=squash -f sha="$sha" --jq .message
    start
    exit 0
done <<< "$prs"

# A merge whose release never started (the step above was cut off) is caught up. A release that failed is not repeated.
head=$(gh api "$repo/commits/master" --jq .sha)
dir=$(mktemp -d)
file PackItPro/PackItPro.csproj "$dir" "$head"
version=$(version_of "$dir/PackItPro/PackItPro.csproj")
if [ "v$version" != "$last" ] && [ "$(gh api "$repo/actions/workflows/release.yml/runs?head_sha=$head&branch=master" --jq .total_count)" = 0 ]; then
    echo "master holds v$version, the last release is $last"
    start
else
    echo "Nothing to release"
fi
