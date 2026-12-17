#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
source "$HOME/.config/starguide/config"
name=sgtest_$$
psql(){ bash deploy.sh exec -T db psql -v ON_ERROR_STOP=1 -U starguide "$@"; }
psql -c "create database $name"
cleanup(){
 docker rm -f "$name" >/dev/null || true
 psql -c "drop database $name with (force)"
}
trap cleanup EXIT
export SG_DB="Host=127.0.0.1;Port=55438;Database=$name;Username=starguide;Password=$DB_PASSWORD;GSS Encryption Mode=Disable"
docker run -d --name "$name" --network host --user "$SG_UID:$SG_GID" -v "$SG_HOME/keys:/keys:ro" -e SG_DB -e ASPNETCORE_URLS=http://127.0.0.1:5189 -e SG_EMBED=http://127.0.0.1:11434/api/embed starguide-server
curl -fsS --retry 12 --retry-connrefused --retry-delay 1 http://127.0.0.1:5189/health
python3 -B "tests/${SUITE:-api}.py" || { docker logs --tail 35 "$name"; exit 1; }
if [ -n "${CHROMIUM:-}" ]; then node tests/browser.cjs; fi
for i in {1..30}; do
 if [ "$(psql -d "$name" -Atc 'select count(*) from chunk where embedding is not null')" -gt 0 ]; then echo "Embedding OK"; exit 0; fi
 sleep 2
done
exit 1
