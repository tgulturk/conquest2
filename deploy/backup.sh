#!/bin/sh
# Dumps the database into BACKUP_DIR and removes dumps older than 14 days.
set -eu
cd "$(dirname "$0")"

dir=${BACKUP_DIR:-./backups}
mkdir -p "$dir"
umask 077
file="$dir/conquest-$(date -u +%Y%m%dT%H%M%SZ).dump"

docker compose exec -T postgres pg_dump -U conquest -Fc conquest > "$file.part"
mv "$file.part" "$file"
find "$dir" -name 'conquest-*.dump' -mtime +14 -delete

echo "$file"
