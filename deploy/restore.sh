#!/bin/sh
# Replaces the live database with a dump: ./restore.sh backups/conquest-....dump
# The dump is loaded into a scratch database first, so a broken file changes nothing.
set -eu
[ $# -eq 1 ] && [ -f "$1" ] || { echo "usage: $0 <dump file>" >&2; exit 1; }
file=$(cd "$(dirname "$1")" && pwd)/$(basename "$1")
cd "$(dirname "$0")"

pg() { docker compose exec -T postgres "$@"; }

pg dropdb -U conquest --if-exists --force conquest_restore
pg createdb -U conquest conquest_restore
pg pg_restore -U conquest -d conquest_restore --exit-on-error < "$file"

docker compose stop api
pg dropdb -U conquest --force conquest
pg psql -U conquest -d postgres -v ON_ERROR_STOP=1 -c 'ALTER DATABASE conquest_restore RENAME TO conquest'
# Also applies migrations added after the dump was taken.
docker compose up -d api
