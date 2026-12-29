#!/usr/bin/env bash
# Exercise the packaged operator executable against the packaged game on loopback.
set -euo pipefail
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
cd "${1:-$root/artifacts/release-v16}"
sha256sum --check SHA256SUMS
game="$PWD/linux-x64/BossOfTheDungeons"
relay="$PWD/relay-linux-x64/BossOfTheDungeons.RelayHost"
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
"$game" --licenses | cmp - "$work/notices"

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
timeout 30 "$game" --check-relay "$address" --key-file "$work/identity/host.key"
kill -TERM "$pid"
wait "$pid"
pid=
