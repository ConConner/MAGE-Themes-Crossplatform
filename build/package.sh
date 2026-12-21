#!/usr/bin/env bash
# Builds self-contained single-file MAGE X Themes releases and packs them into ./artifacts.
#
#   build/package.sh <version> [rid ...]
#   build/package.sh 1.28.0                    # all RIDs
#   build/package.sh 1.28.0 linux-x64 win-x64  # selected RIDs
#
# RIDs: win-x64 win-arm64 linux-x64 linux-arm64 osx-x64 osx-arm64
# Every RID can be built from any host OS (the .NET SDK cross-publishes). Only the ad-hoc code signature of the macOS
# bundle needs a Mac (the step is skipped with a warning elsewhere).
#
# Output (artifacts/):
#   MAGE-X-Themes-v<version>-win-*.zip           MAGE.exe + LICENSE
#   MAGE-X-Themes-v<version>-linux-*.tar.gz      MAGE (executable bit preserved) + LICENSE
#   MAGE-X-Themes-v<version>-osx-*.zip           MAGE + Skia/HarfBuzz/Avalonia dylibs (plain folder, no bundle)
#   MAGE-X-Themes-v<version>-osx-*-app.zip       "MAGE X Themes.app" bundle (Info.plist, MAGE.icns, LICENSE in Resources), ad-hoc
#                                                signed when codesign exists. The bundle is the zip's ONLY top-level entry and the
#                                                zip name must not end in ".app.zip": macOS Archive Utility wraps multi-entry zips in
#                                                a folder named after the zip, and a folder named "*.app" shows up as a broken app.
set -euo pipefail

if [[ $# -lt 1 ]]; then
  sed -n '2,16p' "$0" | sed 's/^# \{0,1\}//' >&2
  exit 1
fi
version="$1"
shift
if [[ ! "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$ ]]; then
  echo "error: '$version' is not a valid semantic version" >&2
  exit 1
fi
rids=("$@")
if [[ ${#rids[@]} -eq 0 ]]; then
  rids=(win-x64 win-arm64 linux-x64 linux-arm64 osx-x64 osx-arm64)
fi

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"
out="$root/artifacts"
mkdir -p "$out"
app_name="MAGE X Themes.app"   # Finder / Dock name; the executable inside stays Contents/MacOS/MAGE
numeric_version="${version%%-*}"   # CFBundleVersion must be numeric: 1.28.0-beta.1 -> 1.28.0

for tool in dotnet zip tar; do
  command -v "$tool" >/dev/null || { echo "error: '$tool' not found in PATH" >&2; exit 1; }
done

zip_dir() { # zip_dir <dir-to-zip> <zip-file>   (dir is stored as the top-level folder)
  local parent base
  parent="$(dirname "$1")"; base="$(basename "$1")"
  rm -f "$2"
  (cd "$parent" && zip -q -r -y -X "$2" "$base")
}

make_app() { # make_app <publish-dir> <staging-dir> : creates <staging-dir>/$app_name
  local pub="$1" app="$2/$app_name"
  rm -rf "$app"
  mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
  cp -R "$pub"/. "$app/Contents/MacOS/"
  rm -f "$app/Contents/MacOS/LICENSE"
  cp "$root/build/macos/MAGE.icns" "$app/Contents/Resources/MAGE.icns"
  cp "$root/LICENSE" "$app/Contents/Resources/LICENSE"   # before signing, so it is sealed
  sed "s|@SHORT_VERSION@|$numeric_version|g" "$root/build/macos/Info.plist.template" > "$app/Contents/Info.plist"
  chmod +x "$app/Contents/MacOS/MAGE"
  if command -v codesign >/dev/null; then
    # Apple Silicon refuses to run code without at least an ad-hoc signature. Sign inside-out.
    find "$app/Contents/MacOS" -name '*.dylib' -exec codesign --force --sign - {} \;
    codesign --force --sign - "$app/Contents/MacOS/MAGE"
    codesign --force --sign - "$app"
    codesign --verify --verbose=2 "$app"
  else
    echo "warning: codesign not available - $app is NOT signed (arm64 Macs will refuse to start it)" >&2
  fi
}

for rid in "${rids[@]}"; do
  case "$rid" in
    win-x64|win-arm64|linux-x64|linux-arm64|osx-x64|osx-arm64) ;;
    *) echo "error: unsupported RID '$rid'" >&2; exit 1 ;;
  esac
  echo "==== $rid ===="
  pub="$root/publish/$rid"
  rm -rf "$pub"
  dotnet publish src/Mage.Desktop -c Release -r "$rid" --self-contained \
    -p:PublishSingleFile=true -p:Version="$version" -o "$pub" --nologo -v:q
  rm -f "$pub"/*.pdb
  cp "$root/LICENSE" "$pub/LICENSE"

  name="MAGE-X-Themes-v${version}-${rid}"
  stage="$root/publish/stage-$rid"
  rm -rf "$stage"
  mkdir -p "$stage"
  case "$rid" in
    linux-*)
      cp -R "$pub" "$stage/$name"
      chmod +x "$stage/$name/MAGE"
      rm -f "$out/$name.tar.gz"
      tar -C "$stage" -czf "$out/$name.tar.gz" "$name"
      ;;
    win-*)
      cp -R "$pub" "$stage/$name"
      zip_dir "$stage/$name" "$out/$name.zip"
      ;;
    osx-*)
      cp -R "$pub" "$stage/$name"
      chmod +x "$stage/$name/MAGE"
      zip_dir "$stage/$name" "$out/$name.zip"
      mkdir -p "$stage/app"
      make_app "$pub" "$stage/app"
      rm -f "$out/$name-app.zip"
      (cd "$stage/app" && zip -q -r -y -X "$out/$name-app.zip" "$app_name")
      ;;
  esac
  rm -rf "$stage"
done

echo "Done. Artifacts in $out:"
ls -lh "$out"
