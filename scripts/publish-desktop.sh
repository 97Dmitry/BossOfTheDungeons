#!/usr/bin/env bash
# Keep native SDL and the replaceable OpenAL library beside the executable.
set -euo pipefail
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
out=$(realpath -m "${1:-$root/artifacts/release}")
mkdir -p "$out"
cd "$root"
name=BossOfTheDungeons.Desktop
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
for rid in win-x64 linux-x64; do
    target="$work/$rid/$name"
    dotnet publish "src/$name" -c Release -r "$rid" --self-contained true \
        --artifacts-path "$root/artifacts/publish/desktop" -o "$target" \
        -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false
    chmod -R u=rwX,go=rX "$target"
done
chmod +x "$work/linux-x64/$name/$name"
windows=$name-win-x64.zip
linux=$name-linux-x64.tar.gz
(cd "$work/win-x64" && zip -q -r "$work/$windows" "$name")
tar --owner=0 --group=0 --numeric-owner -C "$work/linux-x64" -czf "$work/$linux" "$name"
mv "$work/$windows" "$work/$linux" "$out/"
cd "$out"
sha256sum "$windows" "$linux" > desktop.sha256
sha256sum --check desktop.sha256
