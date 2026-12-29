#!/bin/sh
# The official PostgreSQL entrypoint only runs this on an empty data volume.
set -eu
if [ "${WATCH_PASSWORD:?Set WATCH_PASSWORD}" = "${POSTGRES_PASSWORD:?Set POSTGRES_PASSWORD}" ]; then
    echo "Use different PostgreSQL administrator and watch passwords." >&2
    exit 1
fi

# psql quotes :'watch_password' as a literal. The password stays out of argv.
psql -X --set=ON_ERROR_STOP=1 --single-transaction --username="$POSTGRES_USER" --dbname="$POSTGRES_DB" -f - <<'SQL'
\getenv watch_password WATCH_PASSWORD
CREATE ROLE watch LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOREPLICATION NOBYPASSRLS
    PASSWORD :'watch_password';
REVOKE CONNECT ON DATABASE postgres, template1 FROM PUBLIC;
REVOKE ALL ON DATABASE watch FROM PUBLIC;
REVOKE ALL ON SCHEMA public FROM PUBLIC;
GRANT CONNECT ON DATABASE watch TO watch;
CREATE SCHEMA watch AUTHORIZATION watch;
SQL
