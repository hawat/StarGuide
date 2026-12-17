#!/bin/bash
set -euo pipefail
umask 077
cd "$(dirname "$0")/.."
base="$HOME/.config/starguide"
dir="$HOME/.local/share/starguide/backups"
mkdir -p "$dir"
if [[ ! -s "$base/recovery.key" ]]; then
  test ! -f "$base/recovery.pub" || { echo "Missing recovery key"; exit 1; }
  openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out "$base/recovery.key" 2>/dev/null
  openssl req -new -x509 -key "$base/recovery.key" -out "$base/recovery.pub" -days 3650 -subj /CN=StarGuide
fi
file="$dir/$(date -u +%Y%m%dT%H%M%SZ).cms"
bash deploy.sh exec -T db pg_dump -U starguide -Fc starguide |
  openssl cms -encrypt -binary -stream -outform DER -aes-256-gcm -out "$file.partial" "$base/recovery.pub"
openssl cms -decrypt -binary -inform DER -in "$file.partial" -inkey "$base/recovery.key" |
  bash deploy.sh exec -T db pg_restore -l >/dev/null
mv "$file.partial" "$file"
echo "$file"
