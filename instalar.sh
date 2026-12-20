#!/bin/bash
set -euo pipefail
cd -- "$(dirname -- "$0")"
export PATH=/usr/bin:/bin
umask 077
fail() { echo "$*" >&2; exit 1; }
(( EUID != 0 )) || fail 'Ejecuta bash instalar.sh como usuario normal.'
sha256sum -c SHA256SUMS
pkg=./tuf-control-0.7.0-4.x86_64.rpm
lock="${XDG_RUNTIME_DIR:?Abre una terminal en KDE}/tuf-control-$(id -un).lock"
[[ ! -L "$lock" ]] || fail 'Archivo de bloqueo no válido.'
exec 9>>"$lock"
flock -n 9 || fail 'Selecciona Salir en la bandeja de TUF Control y vuelve a ejecutar este script.'
old="$HOME/.local/share/tuf-control"
launcher="$HOME/.local/bin/tuf-control"
desktop="$HOME/.local/share/applications/tuf-control.desktop"
icon="$HOME/.local/share/icons/hicolor/512x512/apps/tuf-control.png"
auto="$HOME/.config/autostart/tuf-control-rust.desktop"
legacy="$HOME/.config/autostart/tuf-control.desktop"
if [[ -e "$old" ]]; then
    [[ -d "$old" && ! -L "$old" && -f "$old/TufControl.dll" ]] || fail "Instalación desconocida en $old"
fi
if [[ -e "$launcher" ]]; then
    grep -Fq '.local/share/tuf-control/TufControl.dll' "$launcher" || fail "Lanzador inesperado en $launcher"
fi
if [[ -e "$desktop" ]]; then
    grep -Fxq "Exec=$launcher" "$desktop" || fail "Acceso inesperado en $desktop"
fi
if [[ -e "$legacy" ]]; then
    grep -Fq '.local/bin/tuf-control' "$legacy" || fail "Inicio automático desconocido en $legacy"
fi
if rpm -q tuf-control-classic >/dev/null; then
    [[ $(rpm -q --qf '%{VERSION}-%{RELEASE}' tuf-control-classic) == 0.7.0-1 ]] || fail 'La versión instalada ha cambiado.'
fi
mkdir -p "$HOME/.local/state"
backup=$(mktemp -d "$HOME/.local/state/tuf-migracion.XXXXXXXX")
echo "Respaldo privado en $backup"
for name in tuf-control tuf-control-rust; do
    if [[ -d "$HOME/.config/$name" ]]; then cp -a "$HOME/.config/$name" "$backup/config-$name"; fi
done
if [[ -f "$auto" ]]; then cp -a "$auto" "$backup/inicio-nuevo.desktop"; fi
if [[ $(rpm -q --qf '%{VERSION}-%{RELEASE}' tuf-control 2>/dev/null || :) != 0.7.0-4 ]]; then
    sudo rpm -Uvh --test "$pkg"
    sudo rpm -Uvh "$pkg"
fi
rpm -q tuf-control
if rpm -q tuf-control-classic >/dev/null; then fail 'Classic sigue instalado. Se conserva la versión local.'; fi
/usr/bin/tuf-control --diagnostico
if [[ -f "$auto" ]]; then
    tmp=$(mktemp "$HOME/.config/autostart/.tuf.XXXXXXXX")
    sed 's|^Exec=.*|Exec="/usr/libexec/tuf-control/TufControl"|;s/^Name=.*/Name=TUF Control/' "$auto" >"$tmp"
    mv -T -- "$tmp" "$auto"
fi
archive() {
    if [[ -e "$1" || -L "$1" ]]; then mv -T -- "$1" "$backup/$2"; fi
}
archive "$legacy" inicio-antiguo.desktop
archive "$desktop" tuf-control.desktop
archive "$launcher" lanzador
archive "$icon" tuf-control.png
archive "$old" aplicacion
update-desktop-database "$HOME/.local/share/applications" 2>/dev/null || :
kbuildsycoca6 --noincremental >/dev/null 2>&1 || :
echo 'Listo. Abre TUF Control desde KDE o ejecuta tuf-control en una terminal nueva.'
