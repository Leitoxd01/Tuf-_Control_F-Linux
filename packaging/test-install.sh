#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
export HOME=$(mktemp -d)
trap 'rm -rf -- "$HOME"' EXIT
unset XDG_DATA_HOME
export XDG_RUNTIME_DIR=$HOME/run
mkdir -m 700 "$XDG_RUNTIME_DIR"
cd dist
bash instalar-linux.sh --portable
desktop-file-validate "$HOME/.local/share/applications/tuf-control-portable.desktop"
"$HOME/.local/opt/tuf-control-portable/current/TufControl" --diagnostico
bash instalar-linux.sh --desinstalar
test ! -e "$HOME/.local/share/applications/tuf-control-portable.desktop"
test ! -e "$HOME/.local/opt/tuf-control-portable/current"
