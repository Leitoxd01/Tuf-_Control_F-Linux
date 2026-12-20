#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
temp=$(mktemp -d)
trap 'rm -rf -- "$temp"' EXIT
export HOME="$temp" XDG_RUNTIME_DIR="$temp/session"
mkdir -m700 "$XDG_RUNTIME_DIR"
rpmfile=tuf-control-0.7.0-4.x86_64.rpm
rpm -K "$rpmfile"
rpm --dbpath "$temp/db" --initdb
rpm --dbpath "$temp/db" -i --nodeps --noscripts --notriggers --relocate "/usr=$temp/usr" "$rpmfile"
app="$temp/usr/bin/tuf-control"
"$app" --diagnostico
root="$HOME/.config/tuf-control-rust"
mkdir -p "$root"
for i in {1..12}; do
    echo '{"Balanced":{},"Gaming":{},"LastKeyboardColor":"0000'$(printf %02d "$i")'"}' >"$root/settings.json"
    name=$("$app" --respaldo)
done
test "$("$app" --copias | wc -l)" = 10
test "$(stat -c %a "$root/backups/$name")" = 600
echo 'incompleto' >"$root/settings.json"
"$app" --restaurar "$name"
grep -q 000012 "$root/settings.json"
if "$app" --restaurar '../settings.json'; then exit 1; fi
test -s "$("$app" --registro)"
test "$(stat -c %a "$("$app" --registro)")" = 600
rpm --dbpath "$temp/db" -e --nodeps --noscripts --notriggers tuf-control
test ! -e "$app"
test -s "$root/settings.json"
test -s "$root/backups/$name"
echo 'Instalación, registro, rotación de copias, restauración y desinstalación correctos.'
