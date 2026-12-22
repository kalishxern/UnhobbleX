#!/usr/bin/env bash
# Makes the unofficial release ZIP and fills the package files with its address and checksum.
# Usage: packaging/make-package.sh <official release ZIP> <UnhobbleX.exe from this source> <version> <output folder>
# Needs: unzip, zip and sha256sum. On NixOS, run nix-shell -p zip unzip.
# Set UNHOBBLEX_FORK to the GitHub repository that holds the release (default: kalishxern/UnhobbleX).
set -euo pipefail

fail() { echo "$1" >&2; exit 1; }

[ "$#" -eq 4 ] || fail "Usage: $0 <official release ZIP> <UnhobbleX.exe> <version> <output folder>"
[ -f "$1" ] || fail "The official release ZIP does not exist: $1"
[ -f "$2" ] || fail "The exe does not exist: $2"
version=$3
case "$version" in ""|*[!0-9.]*) fail "The version must have digits and points only, for example 0.0.1.1." ;; esac
for tool in unzip zip sha256sum; do
    command -v "$tool" >/dev/null || fail "$tool is missing. On NixOS, run nix-shell -p zip unzip."
done

official=$(realpath "$1")
exe=$(realpath "$2")
mkdir -p "$4"
out=$(realpath "$4")
here=$(cd "$(dirname "$0")" && pwd)
repo="${UNHOBBLEX_FORK:-kalishxern/UnhobbleX}"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
unzip -q "$official" -d "$work"
package=$(find "$work" -mindepth 1 -maxdepth 1 -type d)
[ -f "$package/UnhobbleX.exe" ] && [ -d "$package/UnhobbleX-files" ] || fail "This ZIP is not an UnhobbleX release: $official"
if cmp -s "$exe" "$package/UnhobbleX.exe"; then
    fail "This exe is the official one. Build UnhobbleX.exe from this source first."
fi

cp "$exe" "$package/UnhobbleX.exe"
# The metadata of the official release does not describe this build.
rm -f "$package/release.json" "$package/SHA256SUMS.txt"
commit=$(git -C "$here" rev-parse --short HEAD 2>/dev/null || echo unknown)
cat > "$package/UNOFFICIAL.txt" <<NOTE
This is an unofficial build of UnhobbleX. The UnhobbleX authors did not build it and do not support it.
UnhobbleX.exe comes from https://github.com/$repo (commit $commit). The other files come from the official release.
Report problems at https://github.com/$repo/issues
NOTE
(cd "$package" && find . -type f ! -name SHA256SUMS.txt -print0 | LC_ALL=C sort -z | xargs -0 sha256sum | sed 's|  \./|  |') > "$work/SHA256SUMS.txt"
mv "$work/SHA256SUMS.txt" "$package/SHA256SUMS.txt"

zip_name="UnhobbleX-$version-unofficial-windows.zip"
rm -f "$out/$zip_name"
(cd "$package" && zip -q -X -r "$out/$zip_name" .)
sum=$(sha256sum "$out/$zip_name" | cut -d ' ' -f 1)
url="https://github.com/$repo/releases/download/unofficial-$version/$zip_name"

fill() { sed -e "s|@VERSION@|$version|g" -e "s|@URL@|$url|g" -e "s|@SHA256@|$sum|g" "$1" > "$2"; }
mkdir -p "$out/chocolatey/tools" "$out/scoop"
fill "$here/chocolatey/unhobblex-unofficial.nuspec" "$out/chocolatey/unhobblex-unofficial.nuspec"
fill "$here/chocolatey/tools/chocolateyInstall.ps1" "$out/chocolatey/tools/chocolateyInstall.ps1"
cp "$here/chocolatey/tools/chocolateyUninstall.ps1" "$out/chocolatey/tools/"
fill "$here/scoop/unhobblex-unofficial.json" "$out/scoop/unhobblex-unofficial.json"
if grep -r -q '@[A-Z][A-Z0-9]*@' "$out/chocolatey" "$out/scoop"; then fail "A placeholder is left in the package files."; fi

echo "ZIP:     $out/$zip_name"
echo "SHA-256: $sum"
echo "Address: $url"
