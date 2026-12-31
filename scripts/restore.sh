#!/usr/bin/env bash
# Brings back a backup. Everything that happened in the store since then is lost.
# Usage: bash scripts/restore.sh backups/20270101-030000
set -euo pipefail
backup=$(realpath "${1:?Which backup? For example: bash scripts/restore.sh backups/20270101-030000}")
cd "$(dirname "$0")/.."

test -s "$backup/database.bak"
gzip --test "$backup/files.tar.gz"
read -rp "This replaces the whole store with the backup. Type 'restore' to go on: " answer
[ "$answer" = restore ] || { echo "Nothing was changed."; exit 1; }

# Nothing runs yet on a new server.
docker compose stop web api || true
docker compose up --detach --wait db

docker compose exec -T db mkdir -p /var/opt/mssql/backup
docker compose cp "$backup/database.bak" db:/var/opt/mssql/backup/store.bak
# The copy belongs to root, and only its owner may read a backup.
docker compose exec -T --user root db chown mssql /var/opt/mssql/backup/store.bak
docker compose exec -T db bash -c '
  set -e
  SQLCMDPASSWORD=$MSSQL_SA_PASSWORD /opt/mssql-tools18/bin/sqlcmd -C -b -S localhost -U sa \
    -Q "RESTORE DATABASE NexaCartDb FROM DISK = '\''/var/opt/mssql/backup/store.bak'\'' WITH REPLACE, CHECKSUM"
  rm /var/opt/mssql/backup/store.bak'

docker compose run --rm --no-deps -T --entrypoint bash api \
  -c 'rm -rf /data/images /data/keys && tar -C /data -xzf -' < "$backup/files.tar.gz"

# Also runs the migrations that are newer than the backup.
docker compose up --detach
echo "The store is back."
