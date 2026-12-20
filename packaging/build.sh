#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
[[ $(uname -m) == x86_64 ]] || { echo 'Se requiere un sistema de compilación x86_64.' >&2; exit 1; }
cargo build --locked --release
stage=$(mktemp -d)
trap 'rm -rf "$stage"' EXIT
dotnet publish src/TufControl -c Release -r linux-x64 --self-contained true -p:DebugType=None -o "$stage/app"
install -m755 target/release/tuf-control-rs "$stage/app/"
if [[ -d bin && ! -f bin/TufControl.dll ]]; then echo "Carpeta bin ocupada" >&2; exit 1; fi
if [[ -e bin ]]; then mv bin "$stage/previous"; fi
mv "$stage/app" bin
