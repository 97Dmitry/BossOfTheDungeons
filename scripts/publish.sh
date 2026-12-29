#!/usr/bin/env bash
# Build the Windows and Linux distributions from a Linux host with .NET 11.
set -euo pipefail
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
out=$(realpath -m "${1:-$root/BossOfTheDungeons/bin/release-v16}")
version=2026.12.2
cache=$(realpath -m "${CLOUDFLARED_CACHE:-$root/BossOfTheDungeons/obj/cloudflared/$version}")
mkdir -p "$cache" "$out"
cd "$root"

fetch_agent() {
    local asset=$1 hash=$2
    if [[ ! -f "$cache/$asset" ]]; then
        local dest
        dest=$(mktemp "$cache/download.XXXXXXXX")
        curl --fail --silent --show-error --location --proto '=https' --proto-redir '=https' \
            --retry 2 --max-time 180 "https://github.com/cloudflare/cloudflared/releases/download/$version/$asset" \
            --output "$dest"
        printf '%s  %s\n' "$hash" "$dest" | sha256sum --check
        mv -- "$dest" "$cache/$asset"
    fi
    printf '%s  %s\n' "$hash" "$cache/$asset" | sha256sum --check
}

fetch_agent cloudflared-windows-amd64.exe 6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264
fetch_agent cloudflared-linux-amd64 758796d8fdea3c095a6899865e50a7a80b99d12d63a6e0e881ac14dcb1da51c2

for rid in win-x64 linux-x64; do
    dotnet publish BossOfTheDungeons/BossOfTheDungeons.csproj -c Release -r "$rid" --self-contained true \
        -p:QuickTunnelDirectory="$cache" -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
        -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false \
        --artifacts-path "$cache/build" -o "$out/$rid"
done
(
    cd "$out"
    sha256sum win-x64/BossOfTheDungeons.exe linux-x64/BossOfTheDungeons > SHA256SUMS
    sha256sum --check SHA256SUMS
)
