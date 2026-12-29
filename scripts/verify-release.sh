#!/usr/bin/env bash
# Exercise the packaged operator executable against the packaged game on loopback.
set -euo pipefail
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
cd "${1:-$root/artifacts/release}"
sha256sum --check SHA256SUMS
game="$PWD/linux-x64/BossOfTheDungeons"
relay="$PWD/relay-linux-x64/BossOfTheDungeons.RelayHost"
# .NET single-file bundles retain assembly names in their manifests even
# with compression enabled. Check both player targets and the operator build.
bundle_modules() {
    LC_ALL=C grep -aoE 'BossOfTheDungeons(\.[A-Za-z0-9_.-]+)?\.dll' "$1" | LC_ALL=C sort -u
}
for player in "$game" "$PWD/win-x64/BossOfTheDungeons.exe"; do
    diff -u - <(bundle_modules "$player") <<'MODULES'
BossOfTheDungeons.Application.dll
BossOfTheDungeons.Contracts.dll
BossOfTheDungeons.Domain.dll
BossOfTheDungeons.Infrastructure.dll
BossOfTheDungeons.Presentation.dll
BossOfTheDungeons.Relay.dll
BossOfTheDungeons.dll
MODULES
done
diff -u - <(bundle_modules "$relay") <<'MODULES'
BossOfTheDungeons.Relay.dll
BossOfTheDungeons.RelayHost.dll
MODULES

archive=botd-relay-linux-x64.tar.gz
diff -u - <(tar -tzf "$archive") <<'CONTENTS'
botd-relay/BossOfTheDungeons.RelayHost
botd-relay/README.md
botd-relay/botd-relay.service
botd-relay/botd-relay.conf.example
CONTENTS

work=$(mktemp -d)
pid=
cleanup() {
    if [[ -n "$pid" ]]; then
        kill -TERM "$pid" 2>/dev/null || true
        wait "$pid" || true
    fi
    rm -rf -- "$work"
}
trap cleanup EXIT
tar -xzf "$archive" -C "$work"
cd "$work/botd-relay"
cmp BossOfTheDungeons.RelayHost "$relay"
grep -qF 'ExecStart=/opt/botd/BossOfTheDungeons.RelayHost --relay ' botd-relay.service
export DOTNET_BUNDLE_EXTRACT_BASE_DIR="$work/bundles"
unset BOTD_RELAY_ADDRESS BOTD_RELAY_KEY_FILE
./BossOfTheDungeons.RelayHost --licenses > "$work/notices"
test -s "$work/notices"
"$game" --licenses > "$work/game-notices"
cmp -n "$(wc -c < "$work/notices")" "$work/game-notices" "$work/notices"
for component in PGlite PostgreSQL Node.js Polly.Core; do
    grep -Fxq "$component" "$work/game-notices"
done

# No system Node, npm or .NET SDK on the player's PATH. Require a second
# process to reopen the PostgreSQL data written by the first one.
save="$work/Сохранение героя"
mkdir "$work/temp #1%"
printf '1\n1\nИва\nq\n' | timeout 60 env PATH=/nonexistent TMPDIR="$work/temp #1%" \
    "$game" --plain --save "$save" --seed 37 > "$work/first-game"
test -s "$save/PG_VERSION"
timeout 60 env PATH=/nonexistent TMPDIR="$work/temp #1%" "$game" --check-save "$save" > "$work/inspection"
grep -Fq 'Героев 1, решений 0, попыток 1' "$work/inspection"
if grep -Fq 'Ива' "$work/inspection"; then exit 1; fi
printf 'q\n' | timeout 60 env PATH=/nonexistent TMPDIR="$work/temp #1%" \
    "$game" --plain --save "$save" > "$work/resumed-game"
grep -Fq 'Продолжить' "$work/resumed-game"
test -z "$(find "$work/temp #1%" -name 'botd-pglite-*' -print -quit)"

./BossOfTheDungeons.RelayHost --relay 127.0.0.1:0 --public https://127.0.0.1 \
    --config "$work/identity" --service </dev/null > "$work/relay.log" &
pid=$!
for ((i = 0; i < 200; i++)); do
    kill -0 "$pid"
    if grep -q '^Адрес ретранслятора ' "$work/relay.log"; then break; fi
    sleep 0.1
done
address=$(sed -n 's/^Адрес ретранслятора //p' "$work/relay.log")
[[ "$address" =~ ^https://127\.0\.0\.1:[0-9]+/relay/[0-9A-F]{64}$ ]]
./BossOfTheDungeons.RelayHost --status --config "$work/identity" --json > "$work/status"
test -s "$work/status"
./BossOfTheDungeons.RelayHost --metrics --config "$work/identity" > "$work/relay.prom"
grep -Fxq 'botd_relay_ready 1' "$work/relay.prom"
timeout 30 "$game" --check-relay "$address" --key-file "$work/identity/host.key"
kill -TERM "$pid"
wait "$pid"
pid=
