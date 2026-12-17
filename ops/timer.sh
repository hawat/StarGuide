#!/bin/bash
set -eu
cd "$(dirname "$0")/.."
mkdir -p "$HOME/.config/systemd/user"
cat > "$HOME/.config/systemd/user/starguide-backup.service" <<EOF
[Unit]
Description=StarGuide encrypted database backup
[Service]
Type=oneshot
ExecStart=/bin/bash "$PWD/ops/backup.sh"
EOF
cat > "$HOME/.config/systemd/user/starguide-backup.timer" <<EOF
[Unit]
Description=Daily StarGuide backup
[Timer]
OnCalendar=*-*-* 02:15:00
Persistent=true
[Install]
WantedBy=timers.target
EOF
systemctl --user daemon-reload
systemctl --user enable --now starguide-backup.timer
