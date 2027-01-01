#!/usr/bin/env bash
# Exercise the packaged operator executable against the packaged game on loopback.
set -euo pipefail
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
cd "${1:-$root/artifacts/release}"
sha256sum --check SHA256SUMS
"$root/scripts/verify-desktop.sh" "$PWD"
game="$PWD/linux-x64/BossOfTheDungeons"
relay="$PWD/relay-linux-x64/BossOfTheDungeons.RelayHost"
# .NET single-file bundles retain assembly names in their manifests even
# with compression enabled. Check both player targets and the operator build.
bundle_modules() {
    LC_ALL=C grep -aoE 'BossOfTheDungeons(\.[A-Za-z0-9_.-]+)?\.dll' "$1" | LC_ALL=C sort -u
}
for binary in "$game" "$PWD/win-x64/BossOfTheDungeons.exe" "$relay"; do
    test -s "$binary"
    test -z "$(find "$(dirname "$binary")" -mindepth 1 -maxdepth 1 ! -name "$(basename "$binary")" -print -quit)"
    if LC_ALL=C grep -aqE 'Npgsql\.dll|Dapper\.dll' "$binary"; then
        echo "Unexpected server driver in $binary" >&2
        exit 1
    fi
done
for player in "$game" "$PWD/win-x64/BossOfTheDungeons.exe"; do
    LC_ALL=C grep -aqF 'Microsoft.EntityFrameworkCore.Sqlite.dll' "$player"
    LC_ALL=C grep -aqF 'Microsoft.Data.Sqlite.dll' "$player"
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
LC_ALL=C grep -aqF 'libe_sqlite3.so' "$game"
# Exclude the managed provider name SQLitePCLRaw.provider.e_sqlite3.dll.
LC_ALL=C grep -aqE '[^.]e_sqlite3\.dll' "$PWD/win-x64/BossOfTheDungeons.exe"
if LC_ALL=C grep -aqE 'Microsoft\.(EntityFrameworkCore|Data\.Sqlite)|SQLitePCLRaw|e_sqlite3' "$relay"; then
    echo "Unexpected game persistence dependency in the relay" >&2
    exit 1
fi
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
export DOTNET_BUNDLE_EXTRACT_BASE_DIR="$work/bundles #1%"
unset BOTD_RELAY_ADDRESS BOTD_RELAY_KEY_FILE
./BossOfTheDungeons.RelayHost --licenses > "$work/notices"
test -s "$work/notices"
"$game" --licenses > "$work/game-notices"
cmp -n "$(wc -c < "$work/notices")" "$work/game-notices" "$work/notices"
for component in Microsoft.EntityFrameworkCore.Sqlite Microsoft.Data.Sqlite SQLitePCLRaw SQLite Polly.Core; do
    grep -Fxq "$component" "$work/game-notices"
done

# Check the actual standalone game without a system SDK or SQLite CLI.
save="$work/Сохранение героя.sqlite"
printf '1\n1\nИва\nq\n' | timeout 60 env PATH=/nonexistent \
    "$game" --plain --save "$save" --seed 37 > "$work/first-game"
test -f "$save"
printf 'SQLite format 3\0' | cmp -n 16 - "$save"
test -z "$(find "$work" -name '*.sqlite-*' -print -quit)"
# A closed save must also work when only its main file is copied.
cp "$save" "$work/copy.sqlite"
timeout 60 env PATH=/nonexistent "$game" --check-save "$work/copy.sqlite" > "$work/inspection"
grep -Fq 'Героев 1, решений 0, попыток 1' "$work/inspection"
if grep -Fq 'Ива' "$work/inspection"; then exit 1; fi
cmp "$save" "$work/copy.sqlite"
printf 'q\n' | timeout 60 env PATH=/nonexistent \
    "$game" --plain --save "$work/copy.sqlite" > "$work/resumed-game"
grep -Fq 'Продолжить' "$work/resumed-game"

# Return the plate to Anna, then open the same page from a fresh process.
# Reading the answer must neither ask again nor record another decision.
printf '1\nn\n\n1\n2\n0\nq\n' | timeout 60 env PATH=/nonexistent \
    "$game" --plain --save "$work/copy.sqlite" > "$work/answer"
grep -Fq 'Анна получила табличку сына.' "$work/answer"
printf '1\nn\nq\n' | timeout 60 env PATH=/nonexistent \
    "$game" --plain --save "$work/copy.sqlite" > "$work/reread"
grep -Fq 'Фёдор · два гвоздя рядом' "$work/reread"
timeout 60 env PATH=/nonexistent "$game" --check-save "$work/copy.sqlite" > "$work/after-story"
grep -Fq 'Героев 1, решений 1, попыток 1' "$work/after-story"

# Recreate the handbook's second fight, including the first turn before resuming.
printf '1\n3\nИскра\n3\n1\n1\n0\n4\ne\n1\n2\n2\n2\n1\n1\n\ns\n\nq\n' | timeout 60 env PATH=/nonexistent \
    "$game" --seed 37 --plain --save "$work/mage.sqlite" > "$work/first-turn"
printf '1\n2\nf\n2\n1\nq\n' | timeout 60 env PATH=/nonexistent \
    "$game" --plain --save "$work/mage.sqlite" > "$work/last-turn"
timeout 60 env PATH=/nonexistent "$game" --export-battle "$work/mage.sqlite" "$work/Тихий ход.botd"
cmp "$root/examples/fireball.botd" "$work/Тихий ход.botd"
printf 'q\n' | timeout 60 env PATH=/nonexistent \
    "$game" --watch-battle "$work/Тихий ход.botd" --plain --still > "$work/recording"
grep -Fq 'Тихий ход' "$work/recording"

# Replay the last spell without its charge, undo and repeat the original choice.
printf 'w\nt\nf\n\nu\nf\n\n0\nq\n' | timeout 60 env PATH=/nonexistent \
    "$game" --watch-battle "$work/Тихий ход.botd" --plain --still > "$work/practice"
grep -Fq 'Проба хода' "$work/practice"
grep -Fq 'В пробе · мана −4 · заряд +6' "$work/practice"
grep -Fq 'здоровье и запасы совпали' "$work/practice"
cmp "$root/examples/fireball.botd" "$work/Тихий ход.botd"

# Both votes must be fresh when a shared action is tried again.
for sample in brace spark; do
    cp "$root/examples/$sample.botd" "$work/$sample.botd"
done
printf 'w\nt\nf\n0\n\n\nu\n0\ng\nc\n0\n0\nq\n' | timeout 60 env PATH=/nonexistent \
    "$game" --watch-battle "$work/brace.botd" --plain --still > "$work/shields"
grep -Fq 'Ответ · Герой 2' "$work/shields"
grep -Fq 'Ход · Герой 2' "$work/shields"
grep -Fq 'Сравнение с записью' "$work/shields"
printf 'w\nt\nf\n0\n\n\n\ne\ns\n0\nu\n0\ng\nc\n0\n0\nq\n' | timeout 60 env PATH=/nonexistent \
    "$game" --watch-battle "$work/spark.botd" --plain --still > "$work/rescue"
grep -Fq 'Ответ · Герой 1' "$work/rescue"
grep -Fq 'Ответ · Герой 3' "$work/rescue"
grep -Fq 'Ход · Герой 3' "$work/rescue"
grep -Fq 'Потрачено искр 1' "$work/rescue"
for sample in brace spark; do
    cmp "$root/examples/$sample.botd" "$work/$sample.botd"
done

# The example is embedded in the single executable. Exercise both the
# deterministic route and the independent recording without touching SQLite.
(
    cd "$work"
    timeout 60 env PATH=/nonexistent "$game" --new-mod doors.json
    printf '4\n1\nУ старой заставы\nm\nf\nq\n' | timeout 60 env PATH=/nonexistent \
        "$game" --edit draft.json --plain > editor.log
    timeout 60 env PATH=/nonexistent "$game" --check-mod draft.json > edited.log
    grep -Fq 'У старой заставы' edited.log
    grep -Fq '[!] Часовой' edited.log
    grep -Fq '[$] Кошель сборщика' edited.log
    printf '1\n1\n1\n1\n1\n2\nq\n' | timeout 60 env PATH=/nonexistent \
        "$game" --mod doors.json --seed 37 --plain --record trial.botd > trial.log
    timeout 60 env PATH=/nonexistent "$game" --check-mod doors.json --replay trial.botd > replay.log
    grep -Fq 'Маршрут пройден' replay.log
    grep -Fq '[*] Осколки породы · +10 опыта · +3 оск.' replay.log
    # Same pack ID, different route. The previous trial must stop before playback.
    bear="$root/examples/bear.json"
    if timeout 60 env PATH=/nonexistent "$game" --check-mod "$bear" --replay trial.botd 2> mismatch.log; then
        exit 1
    fi
    grep -Fq 'Контрольная сумма набора не совпадает' mismatch.log
    printf '1\n1\n1\n1\n1\n2\n1\n1\n1\nq\n' | timeout 60 env PATH=/nonexistent \
        "$game" --mod "$bear" --seed 37 --plain --record bear.botd > bear.log
    timeout 60 env PATH=/nonexistent "$game" --check-mod "$bear" --replay bear.botd > second.log
    grep -Fq 'Медвежья штольня' second.log
    grep -Fq '[$] Кошель сборщика · +25 золота · +10 опыта' second.log
    grep -Fq 'Маршрут пройден' second.log
    test ! -e run.sqlite
)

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
