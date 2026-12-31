#!/usr/bin/env bash
# Validate both packaged folders, then run the Linux build using offscreen Mesa.
set -euo pipefail
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
cd "${1:-$root/artifacts/release}"
name=BossOfTheDungeons.Desktop
sha256sum "$name-win-x64.zip" "$name-linux-x64.tar.gz" | diff -u desktop.sha256 -
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
unzip -q "$name-win-x64.zip" -d "$work/win"
mkdir "$work/linux"
tar -xzf "$name-linux-x64.tar.gz" -C "$work/linux"
for platform in win linux; do
    cd "$work/$platform/$name"
    files=("$name.dll" "$name.deps.json" "$name.runtimeconfig.json" Assets/DejaVu-LICENSE.txt
        Licenses/README.txt Licenses/MonoGame.txt Licenses/ThirdPartyNotices.txt
        Licenses/OpenAL-source/openal-soft.tar.gz Licenses/dotnet-NOTICES.txt
        MonoGame.Framework.dll FontStashSharp.MonoGame.dll System.Private.CoreLib.dll)
    if [[ $platform == win ]]; then
        files+=("$name.exe" coreclr.dll SDL2.dll openal.dll e_sqlite3.dll)
        file "$name.exe" | grep -F 'PE32+ executable (GUI) x86-64' || file "$name.exe" | grep -E 'PE32\+ executable .*GUI.*x86-64'
    else
        files+=("$name" libcoreclr.so libSDL2-2.0.so.0 libopenal.so libe_sqlite3.so)
    fi
    for f in "${files[@]}"; do
        [[ -s $f && ! -L $f ]] || { echo "Missing desktop file: $f" >&2; exit 1; }
    done
    test -z "$(find . \( -name '*.sqlite*' -o -name '*.key' -o -name '*.pfx' -o -name '*.pdb' \) -print -quit)"
done
export SDL_VIDEODRIVER=offscreen EGL_PLATFORM=surfaceless LIBGL_ALWAYS_SOFTWARE=1 ALSOFT_DRIVERS=null
timeout 90 env -u DOTNET_ROOT PATH=/nonexistent "./$name" --demo --still --capture "$work/gates.png"
file "$work/gates.png" | grep -F 'PNG image data, 1440 x 810'
timeout 90 env -u DOTNET_ROOT PATH=/nonexistent "./$name" --watch-battle "$root/examples/fireball.botd" \
    --still --mute --capture "$work/recording.png"
file "$work/recording.png" | grep -F 'PNG image data, 1440 x 810'
if cmp -s "$work/gates.png" "$work/recording.png"; then
    echo "Expected the turn list instead of the demo fight." >&2
    exit 1
fi
timeout 90 env -u DOTNET_ROOT PATH=/nonexistent "./$name" --mod "$root/examples/two-doors.json" \
    --seed 37 --still --mute --capture "$work/workshop.png"
file "$work/workshop.png" | grep -F 'PNG image data, 1440 x 810'
timeout 90 env -u DOTNET_ROOT PATH=/nonexistent "./$name" --edit "$root/examples/bear.json" \
    --seed 37 --still --mute --capture "$work/editor.png"
file "$work/editor.png" | grep -F 'PNG image data, 1440 x 810'
if cmp -s "$work/workshop.png" "$work/editor.png"; then
    echo "Expected the editor to open its inspector." >&2
    exit 1
fi
