#!/usr/bin/env bash
# Build the Windows and Linux distributions with .NET 11 and Node 24 (npm 11).
set -euo pipefail
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
out=$(realpath -m "${1:-$root/artifacts/release-v16}")
cache="$root/artifacts/publish"
mkdir -p "$cache" "$out"
cd "$root"

publish_executable() {
    local project=$1 rid=$2 destination=$3
    local options=()
    if [[ "$project" == BossOfTheDungeons ]]; then
        options+=("-p:PGliteRuntime=$rid")
    fi
    dotnet publish "src/$project/$project.csproj" -c Release -r "$rid" --self-contained true \
        "${options[@]}" \
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false \
        --artifacts-path "$cache/build" -o "$out/$destination"
}

for rid in win-x64 linux-x64; do
    publish_executable BossOfTheDungeons "$rid" "$rid"
done
publish_executable BossOfTheDungeons.RelayHost linux-x64 relay-linux-x64
(
    cd "$out"
    # Only distribute the operator files listed here. In particular never
    # include a local configuration, host key, certificate or game journal.
    archive=botd-relay-linux-x64.tar.gz
    tar --owner=0 --group=0 --numeric-owner --transform='s,^,botd-relay/,' -czf "$archive" \
        -C "$out/relay-linux-x64" BossOfTheDungeons.RelayHost \
        -C "$root/deploy" README.md botd-relay.service botd-relay.conf.example
    sha256sum win-x64/BossOfTheDungeons.exe linux-x64/BossOfTheDungeons \
        relay-linux-x64/BossOfTheDungeons.RelayHost "$archive" > SHA256SUMS
    sha256sum --check SHA256SUMS
)
