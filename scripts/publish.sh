#!/usr/bin/env bash
# Build the Windows and Linux distributions from a Linux host with .NET 11.
set -euo pipefail
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
out=$(realpath -m "${1:-$root/BossOfTheDungeons/bin/release-v16}")
cache="$root/BossOfTheDungeons/obj/publish"
mkdir -p "$cache" "$out"
cd "$root"

for rid in win-x64 linux-x64; do
    dotnet publish BossOfTheDungeons/BossOfTheDungeons.csproj -c Release -r "$rid" --self-contained true \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false \
        --artifacts-path "$cache/build" -o "$out/$rid"
done
(
    cd "$out"
    # Only distribute the operator files listed here. In particular never
    # include a local configuration, host key, certificate or game journal.
    archive=botd-relay-linux-x64.tar.gz
    tar --owner=0 --group=0 --numeric-owner --transform='s,^,botd-relay/,' -czf "$archive" \
        -C "$out/linux-x64" BossOfTheDungeons \
        -C "$root/deploy" README.md botd-relay.service botd-relay.conf.example
    sha256sum win-x64/BossOfTheDungeons.exe linux-x64/BossOfTheDungeons "$archive" > SHA256SUMS
    sha256sum --check SHA256SUMS
)
