#!/usr/bin/env bash
# Saves the database, the images and the keys behind the links in emails, while the store keeps running.
# Usage: bash scripts/backup.sh [folder]. Every backup gets a folder of its own, and the last 14 are kept.
set -euo pipefail
umask 077
cd "$(dirname "$0")/.."

backups=${1:-backups}
name=$(date -u +%Y%m%d-%H%M%S)
unfinished="$backups/.unfinished"
rm -rf "$unfinished"
mkdir -p "$unfinished"

# The database first: an image that arrives in between is saved too much, but never too little.
docker compose exec -T db bash -c '
  mkdir -p /var/opt/mssql/backup
  SQLCMDPASSWORD=$MSSQL_SA_PASSWORD /opt/mssql-tools18/bin/sqlcmd -C -b -S localhost -U sa \
    -Q "BACKUP DATABASE NexaCartDb TO DISK = '\''/var/opt/mssql/backup/store.bak'\'' WITH INIT, FORMAT, COPY_ONLY, CHECKSUM"'
docker compose cp db:/var/opt/mssql/backup/store.bak "$unfinished/database.bak"
docker compose exec -T db rm /var/opt/mssql/backup/store.bak
docker compose exec -T api tar -C /data --exclude=./emails -czf - . > "$unfinished/files.tar.gz"

mv "$unfinished" "$backups/$name"
echo "Saved $backups/$name"

find "$backups" -mindepth 1 -maxdepth 1 -type d -name '[0-9]*-[0-9]*' | sort | head -n -14 | xargs -r rm -rf
