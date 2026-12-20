#!/bin/bash
set -euo pipefail
sudo dnf remove tuf-control
file="$HOME/.config/autostart/tuf-control-rust.desktop"
if ! rpm -q tuf-control >/dev/null && [[ -f "$file" && ! -L "$file" ]] && grep -Fxq 'Exec="/usr/libexec/tuf-control/TufControl"' "$file"; then
    rm -- "$file"
fi
echo 'Se conservan tus ajustes, copias y registros.'
