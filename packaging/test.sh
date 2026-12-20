#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
for pair in ubuntu:apt debian:apt linuxmint:apt nobara:dnf fedora:dnf arch:pacman manjaro:pacman opensuse:zypper unknown:portable; do
    test "$(bash packaging/instalar-linux.sh --familia "${pair%:*}")" = "${pair#*:}"
done
bash packaging/instalar-linux.sh --detectar
desktop-file-validate tuf-control.desktop
./bin/TufControl --probar-pantalla

test "$(bash packaging/instalar-linux.sh --familia pop ubuntu debian)" = apt
test "$(bash packaging/instalar-linux.sh --familia endeavouros arch)" = pacman
