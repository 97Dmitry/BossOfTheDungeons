#!/usr/bin/env bash
# Verify the actual FDD operator archive on a new, loopback-only Compose stack.
set -euo pipefail
set +x
umask 077
root=$(cd "$(dirname "$0")/.." && pwd)
cd "${1:-$root/artifacts/release}"
archive=botd-expeditions.tar.gz
sha256sum --check "$archive.sha256"
# Use the Docker Compose v2 plugin interface instead of the legacy binary.
docker compose version
for tool in jq curl openssl; do command -v "$tool" >/dev/null; done
work=$(mktemp -d)
project="botd-smoke-$(openssl rand -hex 12)"
active=false
watch_compose() {
    docker compose --project-name "$project" --project-directory "$work/botd-expeditions" \
        --env-file "$work/empty.env" --file "$work/botd-expeditions/compose.yaml" "$@"
}
cleanup() {
    local status=$?
    if [[ $active == true ]]; then
        if ((status != 0)); then watch_compose ps --all >&2 || true; fi
        watch_compose down --timeout 15 --volumes --rmi local || status=1
    fi
    rm -rf -- "$work"
    exit "$status"
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM
tar --no-same-owner -xzf "$archive" -C "$work"
app="$work/botd-expeditions/app"
test -s "$app/BossOfTheDungeons.ExpeditionHost.runtimeconfig.json"
# Only shared rules and contracts belong alongside the API.
diff -u - <(find "$app" -name 'BossOfTheDungeons*.dll' -printf '%f\n' | LC_ALL=C sort) <<'MODULES'
BossOfTheDungeons.Application.dll
BossOfTheDungeons.Contracts.dll
BossOfTheDungeons.Domain.dll
BossOfTheDungeons.ExpeditionHost.dll
MODULES
for component in Dapper Npgsql FluentValidation OpenTelemetry; do
    test -s "$app/$component.dll"
    grep -Fxq "$component" "$app/ThirdPartyNotices.txt"
done
for excluded in libcoreclr.so Microsoft.AspNetCore.SignalR.Client.dll Polly.Core.dll; do
    test ! -e "$app/$excluded"
done
test -z "$(find "$app" \( -iname '*sqlite*' -o -name 'Microsoft.EntityFrameworkCore*.dll' \) -print -quit)"
: > "$work/empty.env"
# Do not inherit operator secrets or export test telemetry.
POSTGRES_PASSWORD=$(openssl rand -hex 32)
WATCH_PASSWORD=$(openssl rand -hex 32)
export POSTGRES_PASSWORD WATCH_PASSWORD WATCH_PORT=0 WATCH_TRUSTED_PROXY= OTEL_EXPORTER_OTLP_ENDPOINT=
# Check labels as well as generating a fresh name. Never adopt another project.
for kind in container volume network image; do
    flags=()
    if [[ $kind == container ]]; then flags+=(--all); fi
    existing=$(docker "$kind" ls -q "${flags[@]}" --filter "label=com.docker.compose.project=$project")
    test -z "$existing"
done
watch_compose config --quiet
active=true
watch_compose up --build --detach --wait --wait-timeout 90
endpoint=$(watch_compose port api 8080)
[[ $endpoint =~ ^127\.0\.0\.1:[1-9][0-9]{0,4}$ ]]
url="http://$endpoint"
watch_curl() {
    curl -q --noproxy '*' --connect-timeout 2 --max-time 10 --silent --show-error "$@"
}
if ! watch_curl --fail --retry 30 --retry-delay 1 --retry-all-errors --retry-max-time 60 \
    "$url/health/ready" > "$work/ready" 2> "$work/probe.log"; then
    tail -1 "$work/probe.log" >&2
    exit 1
fi
grep -Fxq Healthy "$work/ready"
watch_curl --fail "$url/health/live" | grep -Fxq Healthy
watch_curl --fail "$url/api/watch/today" | jq -e '.day and .heroClass and (.order | length > 0)' >/dev/null
watch_curl --fail "$url/api/watch/leaders" | jq -e '.participants == 0' >/dev/null

# Validate the actual SQL login, privileges and schema created by the service.
role=$(watch_compose exec -T database sh -ec '
    export PGPASSWORD="$WATCH_PASSWORD"
    exec psql -X -qAt -v ON_ERROR_STOP=1 -h 127.0.0.1 -U watch -d watch
' <<'SQL'
SELECT current_user = 'watch' AND NOT (rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls)
    AND NOT pg_has_role(current_user, 'postgres', 'MEMBER')
    AND NOT has_database_privilege('watch', 'CREATE')
    AND NOT has_database_privilege('postgres', 'CONNECT')
    AND NOT has_schema_privilege('public', 'CREATE')
    AND has_schema_privilege('watch', 'CREATE')
    AND has_table_privilege('watch.players', 'INSERT,SELECT,UPDATE')
FROM pg_roles WHERE rolname = current_user;
SQL
)
test "$role" = t
watch_operator() {
    watch_compose exec -T api dotnet BossOfTheDungeons.ExpeditionHost.dll "$@"
}
profile() {
    local expected=$1
    shift
    local actual
    actual=$(watch_curl -o "$work/body" -w '%{http_code}' "$@" "$url/api/watch/me")
    if [[ $actual != "$expected" ]]; then
        echo "Profile returned HTTP $actual, expected $expected." >&2
        return 1
    fi
}
profile 401
watch_operator --issue Scout --key-file /tmp/smoke.key
# Docker's archive API cannot see a running container's tmpfs on some hosts.
watch_compose exec -T api cat /tmp/smoke.key > "$work/player.key"
test "$(wc -c < "$work/player.key")" -eq 64
key=$(< "$work/player.key")
[[ $key =~ ^[0-9A-Fa-f]{64}$ ]]
watch_compose exec -T api rm /tmp/smoke.key
# Never put a bearer token in a command line, terminal output or build logs.
printf 'Authorization: Bearer %s\n' "$key" > "$work/authorization"
unset key
profile 200 --header "@$work/authorization"
jq -e '.player == "Scout"' "$work/body" >/dev/null
# When both archives are built together, exercise the actual game binary
# against the container, including consent before uploading a journal.
game="$PWD/linux-x64/BossOfTheDungeons"
if [[ -x "$game" ]]; then
    export DOTNET_BUNDLE_EXTRACT_BASE_DIR="$work/bundles"
    printf '1\nq\n' | timeout 90 "$game" --expedition "$url" --key-file "$work/player.key" \
        --plain --save "$work/solo.sqlite" > "$work/assignment"
    grep -Fq 'Начать Дозор' "$work/assignment"
    timeout 90 "$game" --check-save "$work/solo.sqlite" > "$work/inspection"
    grep -Fq 'Героев 1, решений 0, попыток 1' "$work/inspection"
    timeout 30 "$game" --standings "$url" > "$work/standings"
    grep -Fq 'участников 0' "$work/standings"
fi
watch_operator --revoke Scout
profile 401 --header "@$work/authorization"
echo "ExpeditionHost ready, restricted SQL login and HTTP issue/revoke checks passed."
