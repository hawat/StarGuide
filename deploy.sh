#!/bin/bash
set -eu
cd "$(dirname "$0")"
umask 077
dir="$HOME/.config/starguide"
mkdir -p "$dir/keys"
if [ ! -f "$dir/config" ]; then
 printf 'DB_PASSWORD=%s\nSG_HOME=%s\nSG_UID=%s\nSG_GID=%s\n' "$(openssl rand -hex 32)" "$dir" "$(id -u)" "$(id -g)" > "$dir/config"
 openssl rand -hex 32 > "$dir/keys/owner"
 openssl rand -hex 32 > "$dir/keys/master"
fi
test -s "$dir/keys/master" && test -s "$dir/keys/owner" || exit 1
if [ "$#" -eq 0 ]; then
 (cd web && npm ci --no-audit && npm run build && cp index.html style.css ../server/wwwroot/)
 set -- up --build -d
fi
docker compose --env-file "$dir/config" "$@"
