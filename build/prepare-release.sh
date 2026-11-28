#!/usr/bin/env bash
# Called by semantic-release (@semantic-release/exec "prepareCmd") with the next version, e.g.
#   bash build/prepare-release.sh 1.28.0
# Writes the version into Directory.Build.props, the single place where the application version lives.
# The release assets are built afterwards by the "assets" jobs of .github/workflows/release.yml from the release tag
# (see build/package.sh). Needs only bash + sed, so it runs unchanged on Linux, macOS and Windows (git-bash).
set -euo pipefail

version="${1:-}"
if [[ -z "$version" ]]; then
  echo "usage: $0 <version>" >&2
  exit 1
fi
if [[ ! "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$ ]]; then
  echo "error: '$version' is not a valid semantic version" >&2
  exit 1
fi

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
props="$root/Directory.Build.props"

echo "Preparing release for version: $version"
if ! grep -q '<Version>[^<]*</Version>' "$props"; then
  echo "error: no <Version> element found in $props" >&2
  exit 1
fi
tmp="$props.tmp"
sed -E "s|<Version>[^<]*</Version>|<Version>$version</Version>|" "$props" > "$tmp"
mv "$tmp" "$props"
grep -q "<Version>$version</Version>" "$props" || { echo "error: failed to update $props" >&2; exit 1; }
echo "Updated $props"
