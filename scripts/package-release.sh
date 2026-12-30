#!/usr/bin/env bash
# Package the exact distributions tested by verify-release.sh and verify-expeditions.sh.
set -euo pipefail
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
input=$(realpath -e "${1:-$root/artifacts/release}")
output=$(realpath -m "${2:-$root/artifacts/github-release}")
if [[ -e "$output" && ( ! -d "$output" || -n "$(find "$output" -mindepth 1 -printf 1 -quit)" ) ]]; then
    echo "Expected a new or empty release directory: $output" >&2
    exit 1
fi

cd "$input"
game=BossOfTheDungeons
windows=$game-win-x64.zip
linux=$game-linux-x64.tar.gz
desktop=("$game.Desktop-win-x64.zip" "$game.Desktop-linux-x64.tar.gz")
relay=botd-relay-linux-x64.tar.gz
expeditions=botd-expeditions.tar.gz

# Recompute the full manifests so an omitted entry cannot bypass verification.
sources=("win-x64/$game.exe" "linux-x64/$game" "relay-linux-x64/$game.RelayHost" "$relay")
for file in "${sources[@]}" "${desktop[@]}" "$expeditions"; do
    if [[ ! -f "$file" || ! -s "$file" || -L "$file" ]]; then
        echo "Missing or invalid release input: $file" >&2
        exit 1
    fi
done
sha256sum "${sources[@]}" | diff -u SHA256SUMS -
sha256sum "$expeditions" | diff -u "$expeditions.sha256" -
sha256sum "${desktop[@]}" | diff -u desktop.sha256 -

# Stage on the destination filesystem. Never add to an existing ZIP or mix releases.
mkdir -p "$(dirname "$output")"
stage=$(mktemp -d "$output.tmp.XXXXXXXX")
trap 'rm -rf -- "$stage"' EXIT
zip -q -0 -j "$stage/$windows" "win-x64/$game.exe"
tar --owner=0 --group=0 --numeric-owner --mode=0755 -czf "$stage/$linux" -C linux-x64 "$game"
cp "$relay" "$expeditions" "$stage/"
cp "${desktop[@]}" "$stage/"

cd "$stage"
unzip -Z1 "$windows" | diff -u <(echo "$game.exe") -
unzip -p "$windows" | cmp - "$input/win-x64/$game.exe"
tar -tzf "$linux" | diff -u <(echo "$game") -
tar -xOzf "$linux" | cmp - "$input/linux-x64/$game"
cmp "$relay" "$input/$relay"
cmp "$expeditions" "$input/$expeditions"
for file in "${desktop[@]}"; do cmp "$file" "$input/$file"; done

assets=("$windows" "$linux" "${desktop[@]}" "$relay" "$expeditions")
sha256sum "${assets[@]}" > SHA256SUMS
sha256sum --check SHA256SUMS
shopt -s dotglob
files=(*)
if (( ${#files[@]} != ${#assets[@]} + 1 )); then
    echo "Unexpected files in the release directory" >&2
    exit 1
fi
mv -T "$stage" "$output"
trap - EXIT
