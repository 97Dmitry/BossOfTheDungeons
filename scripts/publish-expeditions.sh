#!/usr/bin/env bash
# Produce a portable ASP.NET Core deployment without the local game runtime.
set -euo pipefail
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
out=$(realpath -m "${1:-$root/artifacts/release}")
build=$(realpath -m "${EXPEDITIONS_ARTIFACTS_PATH:-$root/artifacts/expeditions-build}")
mkdir -p "$out"
cd "$root"
stage=$(mktemp -d)
trap 'rm -rf -- "$stage"' EXIT
directory="$stage/botd-expeditions"
dotnet publish src/BossOfTheDungeons.ExpeditionHost -c Release --self-contained false \
    -p:UseAppHost=false -p:DebugType=None -p:DebugSymbols=false \
    --artifacts-path "$build" -o "$directory/app"
cp deploy/expeditions/{Dockerfile,Dockerfile.database,compose.yaml,.dockerignore,init-watch.sh} "$directory/"
cp docs/development/expeditions.md "$directory/README.md"
# The runtime user inside the container must be able to read the application.
chmod -R a+rX "$directory/app"
archive=botd-expeditions.tar.gz
tar --owner=0 --group=0 --numeric-owner -C "$stage" -czf "$out/$archive" botd-expeditions
cd "$out"
sha256sum "$archive" > "$archive.sha256"
sha256sum -c "$archive.sha256"
