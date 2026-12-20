#!/usr/bin/env bash
set -euo pipefail
export XDG_RUNTIME_DIR=$(mktemp -d)
export XDG_SESSION_TYPE=x11
export XDG_CURRENT_DESKTOP=XFCE
export HOME="$XDG_RUNTIME_DIR"
./bin/TufControl >"$HOME/panel.log" 2>&1 &
pid=$!
trap 'kill "$pid" 2>/dev/null || true; cat "$HOME/panel.log"' EXIT
for i in {1..40}; do
    if xwininfo -root -tree | grep 'TUF Control'; then
        sleep 2
        kill -0 "$pid"
        exit 0
    fi
    sleep 0.5
done
exit 1
