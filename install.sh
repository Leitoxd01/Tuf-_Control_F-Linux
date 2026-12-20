#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
if [[ ${1:-} == --system ]]; then
    sudo bash scripts/install-system.sh
fi
exec bash instalar.sh
