#!/usr/bin/env bash
# Builds UnhobbleX.exe on Linux with Mono. It uses the same sources and the same switches as build.bat.
# Use it for development and for the setup program (installer/build.sh). Release builds stay on Visual Studio.
#
# Usage: build.sh [output file]
#   The default output file is UnhobbleX.exe next to this script.
# Needs: mcs and the reference assemblies of Mono. On NixOS, run nix-shell -p mono. On Debian or Ubuntu, install mono-devel.
# Set CSC to use another compiler.
# Like build.bat, the script uses the UNHOBBLEX_RELEASE_INFO environment variable (a source file with version attributes).
#
# The reference assemblies are the files in a folder such as lib/mono/4.8-api. They describe the class library of .NET Framework.
# mcs compiles against them, so the exe binds to the same String methods as the exe of csc. It also finds the same types in the same assemblies.
#
# The default class library of Mono does not do that. For example, s.TrimEnd('\\') then binds to String.TrimEnd(char),
# which .NET Framework does not have. Queue<T> is in mscorlib.dll, not in System.dll. Such an exe fails on Windows.
# Set UNHOBBLEX_REFERENCES to use another reference folder.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
root="$(cd "$here/../.." && pwd)"
out="${1:-$here/UnhobbleX.exe}"
case "$out" in /*) ;; *) out="$PWD/$out" ;; esac
compiler="${CSC:-mcs}"
command -v "$compiler" >/dev/null || { echo "$compiler is missing. Install Mono first (NixOS: nix-shell -p mono)." >&2; exit 1; }

# The folder is lib/mono/<version>-api in the Mono that runs. The newest version is the first choice.
refs="${UNHOBBLEX_REFERENCES:-}"
if [ -z "$refs" ] && command -v mono >/dev/null; then
    mono_root="$(dirname "$(dirname "$(readlink -f "$(command -v mono)")")")"
    for version in 4.8 4.7.2 4.7.1 4.7 4.6.2 4.6.1 4.6 4.5.2 4.5.1 4.5; do
        if [ -f "$mono_root/lib/mono/$version-api/mscorlib.dll" ]; then refs="$mono_root/lib/mono/$version-api"; break; fi
    done
fi
if [ -z "$refs" ]; then
    echo "The reference assemblies of Mono are missing (a folder such as lib/mono/4.8-api)." >&2
    echo "NixOS: nix-shell -p mono. Debian or Ubuntu: install mono-devel. Or set UNHOBBLEX_REFERENCES to the folder." >&2
    exit 1
fi
[ -f "$refs/mscorlib.dll" ] || { echo "There is no mscorlib.dll in the reference folder $refs." >&2; exit 1; }

sources=(UnhobbleX.cs LaunchGuard.cs Benchmarks.cs BenchmarkVideo.cs RunExplanation.cs Games.cs InstallerFiles.cs Cli.cs Runtime283.cs Mafia2Profile.cs Cores.cs Scenes.cs Overlay.cs OverlayPicker.cs Modes.cs Shortcuts.cs MiniGame.cs DataFolder.cs)
extra=()
[ -z "${UNHOBBLEX_RELEASE_INFO:-}" ] || extra=("$UNHOBBLEX_RELEASE_INFO")

# The panel embeds only its own icon and sounds. The loader, the scene scripts and the mini-game stay plain files (see build.bat).
cd "$here"
"$compiler" -nologo -target:winexe -optimize+ -platform:anycpu \
    -nostdlib "-lib:$refs" -r:mscorlib.dll \
    "-win32icon:$root/assets/branding/unhobblex.ico" \
    "-resource:$root/assets/branding/unhobblex.ico,UnhobbleX.Icon" \
    "-out:$out" \
    "-resource:$root/assets/audio/deep-glide-off.wav,UnhobbleX.Sound.off" \
    "-resource:$root/assets/audio/deep-glide-exact.wav,UnhobbleX.Sound.exact" \
    "-resource:$root/assets/audio/deep-glide-enhanced.wav,UnhobbleX.Sound.enhanced" \
    -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Web.Extensions.dll \
    ${extra[@]+"${extra[@]}"} "${sources[@]}"
echo "Built $out"
