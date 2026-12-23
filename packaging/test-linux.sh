#!/usr/bin/env bash
# Tests the package steps of an unofficial ZIP on Linux under Wine, with a fake Borderlands 2 and a fake Mafia II.
# It makes a new Wine prefix in a temporary folder and deletes it at the end. It does not use your prefixes.
#
# Usage: packaging/test-linux.sh <unofficial ZIP>
#   The chocolatey and scoop folders from make-package.sh must be next to the ZIP.
# Needs: wine with Wine Mono, python3, unzip and sha256sum.
#   On NixOS: nix-shell -p wineWow64Packages.stableFull python3 unzip
# Set UHX_KEEP=1 to keep the temporary folder.
# Set UHX_WINE_MONO to a Wine Mono MSI file if your Wine does not have Wine Mono.
# Exit code: 0 all checks passed, 1 a check failed, 2 the test did not run.
#
# It does not run the PowerShell files. Chocolatey and Scoop run on Windows only.
set -euo pipefail

out=""
stop() { echo "NOT RUN: $1" >&2; exit 2; }
ok() { echo "OK: $1"; }
fail() {
    echo "FAIL: $1" >&2
    [ -z "$out" ] || printf '%s\n' "$out" | tail -n 15 >&2
    exit 1
}
sha() { sha256sum "$1" | cut -d ' ' -f 1; }

[ "$#" -eq 1 ] || stop "Usage: $0 <unofficial ZIP>"
[ -f "$1" ] || stop "The ZIP does not exist: $1"
for tool in wine wineserver python3 unzip sha256sum; do
    command -v "$tool" >/dev/null || stop "$tool is missing. On NixOS, run nix-shell -p wineWow64Packages.stableFull python3 unzip."
done
mono_msi="${UHX_WINE_MONO:-}"
[ -z "$mono_msi" ] || [ -f "$mono_msi" ] || stop "UHX_WINE_MONO does not name a file: $mono_msi"
zip=$(realpath "$1")
name=$(basename "$zip")
choco="$(dirname "$zip")/chocolatey/tools/chocolateyInstall.ps1"
scoop="$(dirname "$zip")/scoop/unhobblex-unofficial.json"
[ -f "$choco" ] && [ -f "$scoop" ] || stop "The package files are not next to the ZIP. Run packaging/make-package.sh first."

work=$(mktemp -d "${TMPDIR:-/tmp}/uhx-test.XXXXXX")
cleanup() {
    wineserver -k >/dev/null 2>&1 || true
    if [ "${UHX_KEEP:-}" = 1 ]; then echo "Kept: $work"; else rm -rf "$work"; fi
}

# A new prefix and an empty home folder. Wine links user folders to HOME, so HOME must not be your own.
mkdir -p "$work/home"
export HOME="$work/home" WINEPREFIX="$work/prefix" WINEDEBUG=-all WINEDLLOVERRIDES=winemenubuilder.exe=d
export DBUS_SYSTEM_BUS_ADDRESS="unix:path=$work/no-bus" DBUS_SESSION_BUS_ADDRESS="unix:path=$work/no-bus"
unset WINEARCH UNHOBBLEX_DATA XDG_CONFIG_HOME XDG_DATA_HOME
trap cleanup EXIT

echo "Making a new Wine prefix."
timeout 600 wine wineboot --init >"$work/boot.log" 2>&1 || { tail -n 5 "$work/boot.log" >&2; stop "Wine could not make a new prefix."; }
wineserver -w
if [ -n "$mono_msi" ]; then
    cp "$mono_msi" "$work/prefix/drive_c/wine-mono.msi"
    timeout 600 wine msiexec /i 'C:\wine-mono.msi' /qn >"$work/mono.log" 2>&1 || stop "Wine Mono did not install."
    wineserver -w
    rm -f "$work/prefix/drive_c/wine-mono.msi"
fi
[ -d "$work/prefix/drive_c/windows/mono/mono-2.0" ] || stop "Wine Mono is not in the prefix. Use a Wine build with Wine Mono."

app="$work/prefix/drive_c/Program Files/UnhobbleX"
log="$app/UnhobbleX-data/setup.log"
mkdir -p "$app"
unzip -q "$zip" -d "$app"
(cd "$app" && sha256sum --quiet -c SHA256SUMS.txt) || fail "A file in the ZIP does not match SHA256SUMS.txt."
ok "Each file in the ZIP matches SHA256SUMS.txt."

sum=$(sha "$zip")
grep -q -i -e "-Checksum '$sum'" "$choco" && grep -q -e "/$name'" "$choco" || fail "chocolateyInstall.ps1 does not name this ZIP and its SHA-256."
grep -q -i -e "\"hash\": \"$sum\"" "$scoop" && grep -q -e "/$name\"" "$scoop" || fail "The Scoop manifest does not name this ZIP and its SHA-256."
ok "The Chocolatey and Scoop files name this ZIP and its SHA-256."

# The fake game is three folders deep, so only folders.txt leads to it. The files hold no game code and no NVIDIA code.
# PhysXCore.dll has random bytes, with the size and CRC32 of the Borderlands 2 build that UnhobbleX knows.
game_windows='C:\uhx-test\games\Borderlands 2\Binaries\Win32'
game="$work/prefix/drive_c/uhx-test/games/Borderlands 2/Binaries/Win32"
mkdir -p "$game" "$app/UnhobbleX-data"
python3 -I - "$game" <<'PY'
import os, sys, zlib

def last_four(body, target):
    """Returns 4 bytes that give body + bytes the CRC32 value target."""
    table = []
    for n in range(256):
        c = n
        for _ in range(8):
            c = (c >> 1) ^ 0xEDB88320 if c & 1 else c >> 1
        table.append(c)
    by_top = {table[n] >> 24: n for n in range(256)}
    want, steps = target ^ 0xFFFFFFFF, []
    for _ in range(4):
        n = by_top[want >> 24]
        steps.append(n)
        want = ((want ^ table[n]) << 8) & 0xFFFFFFFF
    state, tail = zlib.crc32(body) ^ 0xFFFFFFFF, bytearray()
    for n in reversed(steps):
        tail.append((state & 0xFF) ^ n)
        state = table[n] ^ (state >> 8)
    return bytes(tail)

size, crc = 4318208, 0x986310DD
body = os.urandom(size - 4)
core = body + last_four(body, crc)
assert len(core) == size and zlib.crc32(core) == crc
for name, data in (("PhysXCore.dll", core), ("PhysXLoader.dll", os.urandom(65536)), ("Borderlands2.exe", b"This is not a program.\n")):
    with open(os.path.join(sys.argv[1], name), "wb") as f:
        f.write(data)
PY
printf '%s\r\n' "$game_windows" >"$app/UnhobbleX-data/folders.txt"

# --setup-all searches each local drive. Only drive C can stay, or it can find your real games.
# Runs one command of UnhobbleX.exe. Its exit code goes to $code and its log to $out.
run() {
    find "$work/prefix/dosdevices" -mindepth 1 -maxdepth 1 ! -name 'c:' -delete
    rm -f "$log"
    code=0
    timeout 900 wine 'C:\Program Files\UnhobbleX\UnhobbleX.exe' "$@" >>"$work/wine.log" 2>&1 || code=$?
    wineserver -w
    out=""
    [ ! -f "$log" ] || out=$(tr -d '\r' <"$log")
}

# This check must fail first. Without it, an exit code of 0 proves nothing.
run --list --bogus
[ "$code" -eq 2 ] || fail "A rejected option gave exit code $code, not 2. This build does not send its exit code to Wine."
ok "A rejected option gives exit code 2, so exit codes reach Linux."

# --list changes no game. It shows which drives and games the next commands can reach.
run --list
[ "$code" -eq 0 ] || fail "--list gave exit code $code."
printf '%s\n' "$out" | grep -q -x 'Drives: C: fixed' || fail "Wine shows a drive other than C. The test stops before it changes a game."
[ "$(printf '%s\n' "$out" | grep '^  Folder: ')" = "  Folder: $game_windows" ] || fail "--list did not find the fake game only."
ok "Only drive C and the fake game are in reach."

before=$(sha "$game/PhysXLoader.dll")
ours=$(sha "$app/UnhobbleX-files/loader/PhysXLoader.dll")
run --setup-all
[ "$code" -eq 0 ] || fail "--setup-all gave exit code $code."
[ "$(sha "$game/PhysXLoader.dll")" = "$ours" ] || fail "--setup-all did not put the loader of the ZIP in the game."
[ "$(sha "$game/PhysXLoader.dll.orig")" = "$before" ] || fail "--setup-all did not keep a copy of the original loader."
ok "--setup-all gives exit code 0 and puts the loader of the ZIP in the game."

run --remove-all
[ "$code" -eq 0 ] || fail "--remove-all gave exit code $code."
[ "$(sha "$game/PhysXLoader.dll")" = "$before" ] || fail "--remove-all did not restore the original loader."
ok "--remove-all gives exit code 0 and restores the original loader."

# The command line must never run the PhysX installer that comes with a game (see Cli.cs). The fake Mafia II holds a file of the size of
# its PhysX installer. The file holds random bytes, not an installer. Only the search of the drive can find this game.
mafia="$work/prefix/drive_c/uhx-test/Mafia II"
mkdir -p "$mafia/pc" "$mafia/3rd"
head -c 26978304 /dev/urandom >"$mafia/3rd/PhysX_9.10.0513_SystemSoftware.msi"
printf 'This is not a program.\n' >"$mafia/pc/mafia2.exe"
head -c 65536 /dev/urandom >"$mafia/pc/PhysXLoader.dll"
mafia_before=$(sha "$mafia/pc/PhysXLoader.dll")
installer_left() {
    case "$out" in *"could not be unpacked"*) fail "--setup-all gave a file of the game to Windows Installer." ;; esac
    [ "$code" -eq 0 ] || fail "--setup-all gave exit code $code with the fake Mafia II."
    printf '%s\n' "$out" | grep -q -F "does not run the PhysX installer of this game" || fail "--setup-all did not say that it left the installer."
    [ ! -e "$mafia/pc/UnhobbleX_PhysX" ] || fail "--setup-all made a PhysX folder for Mafia II."
}

run --setup-all
installer_left
[ "$(sha "$mafia/pc/PhysXLoader.dll")" = "$mafia_before" ] || fail "--setup-all changed Mafia II without a PhysX that it can use."
grep -q -F 'Mafia II' "$app/UnhobbleX-data/folders.txt" && fail "--setup-all saved the found folder of Mafia II."
ok "--setup-all does not run the PhysX installer of a game and does not save its found folder."

# Now the system has a PhysX runtime. Setup uses it and leaves the installer alone. The core holds random bytes of the known size.
mkdir -p "$work/prefix/drive_c/uhx-test/physx/v2.8.3"
head -c 3032416 /dev/urandom >"$work/prefix/drive_c/uhx-test/physx/v2.8.3/PhysXCore.dll"
timeout 600 wine reg add 'HKLM\Software\NVIDIA Corporation\PhysX\Runtimes' /v 'PhysXCore Path' /d 'C:\uhx-test\physx' /f /reg:32 >>"$work/wine.log" 2>&1 ||
    stop "Wine could not write the registry."
wineserver -w
run --setup-all
installer_left
[ "$(sha "$mafia/pc/PhysXLoader.dll")" = "$ours" ] || fail "--setup-all did not set up Mafia II with the PhysX of the system."
ok "--setup-all sets up Mafia II with the PhysX of the system and leaves its PhysX installer alone."

run --remove-all
[ "$code" -eq 0 ] || fail "--remove-all gave exit code $code with the fake Mafia II."
[ "$(sha "$mafia/pc/PhysXLoader.dll")" = "$mafia_before" ] || fail "--remove-all did not restore the loader of Mafia II."
ok "--remove-all restores the original loader of Mafia II."

echo "All checks passed."
