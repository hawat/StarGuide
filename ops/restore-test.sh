#!/bin/bash
set -euo pipefail
file="$(realpath "$1")"
cd "$(dirname "$0")/.."
name="sg_restore_$$"
sql(){ bash deploy.sh exec -T db psql -v ON_ERROR_STOP=1 -U starguide "$@"; }
sql -c "create database $name"
trap 'sql -c "drop database $name"' EXIT
openssl cms -decrypt -binary -inform DER -in "$file" -inkey "$HOME/.config/starguide/recovery.key" |
 bash deploy.sh exec -T db pg_restore -U starguide -d "$name" --exit-on-error
sql -d "$name" -c 'select count(*) from entry; select count(*) from secret;'
