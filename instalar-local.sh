#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-3.0-only
set -euo pipefail
umask 077
cd -- "$(dirname -- "$0")"
fail() { printf '%s\n' "$*" >&2; exit 1; }
(( EUID != 0 )) || fail 'Ejecuta este script sin sudo.'
[[ $(uname -s) == Linux && "$HOME" == /* && "$HOME" != / ]] || fail 'Se requiere Linux y un HOME absoluto.'
data=${XDG_DATA_HOME:-"$HOME/.local/share"}
base="$HOME/.local/opt/tuf-control"
bin="$HOME/.local/bin/tuf-control"
entry="$data/applications/tuf-control-local.desktop"
auto="$HOME/.config/autostart/tuf-control-rust.desktop"
target="$base/current/TufControl"
marker='X-TufControl-Local=true'
[[ "$data" == /* && ! -L "$base" ]] || fail 'Directorio de instalación no válido.'
[[ "$base" != *['"$`%\']* && ! "$base" =~ [[:cntrl:]] ]] || fail 'La ruta no se puede usar de forma segura en el lanzador.'
owned() { [[ -f "$base/.tuf-local" && ! -L "$base/.tuf-local" ]] && grep -Fxq "$marker" "$base/.tuf-local"; }
if [[ -e "$base" ]] && ! owned; then fail "La carpeta $base pertenece a otra instalación."; fi
case "${1:-}" in
    --desinstalar)
        owned || fail 'No hay una instalación local administrada por este script.'
        if [[ $(readlink "$bin" || :) == "$target" ]]; then rm -- "$bin"; fi
        if [[ -f "$entry" ]] && grep -Fxq "$marker" "$entry"; then rm -- "$entry"; fi
        if [[ -f "$auto" ]] && grep -Fq "Exec=\"$base/" "$auto"; then rm -- "$auto"; fi
        rm -rf -- "$base"
        echo 'Aplicación local retirada. Tus preferencias y respaldos se conservan.'
        exit 0 ;;
    '') ;;
    *) fail 'Uso: bash instalar-local.sh [--desinstalar]' ;;
esac
if [[ -e "$bin" || -L "$bin" ]]; then
    [[ $(readlink "$bin" || :) == "$target" ]] || fail "Ya existe otro lanzador en $bin."
fi
if [[ -e "$entry" || -L "$entry" ]]; then
    [[ ! -L "$entry" ]] && grep -Fxq "$marker" "$entry" || fail "Ya existe otro acceso en $entry."
fi
for tool in dotnet cargo rustc cc; do
    command -v "$tool" >/dev/null || fail "Falta $tool. Instala el SDK .NET 10, Rust, Cargo y el compilador de C."
done
dotnet --list-sdks | grep -q '^10\.' || fail 'Se requiere el SDK de .NET 10.'
mkdir -p "$base" "$(dirname "$bin")" "$(dirname "$entry")"
printf '%s\n' "$marker" > "$base/.tuf-local"
stage=$(mktemp -d "$base/build.XXXXXXXX")
trap 'rm -rf -- "$stage"' EXIT
cargo test --locked --offline
cargo build --locked --offline --release
dotnet publish src/TufControl -c Release --no-self-contained -o "$stage/app" -p:DebugType=None
install -m755 "${CARGO_TARGET_DIR:-target}/release/tuf-control-rs" "$stage/app/"
install -m644 tuf-control.png "$stage/app/"
"$stage/app/TufControl" --diagnostico
{
    printf '[Desktop Entry]\nType=Application\nName=TUF Control\n'
    printf 'Exec="%s"\nIcon=%s/current/tuf-control.png\n' "$target" "$base"
    printf 'StartupWMClass=tuf-control\nTerminal=false\nCategories=Settings;\n%s\n' "$marker"
} > "$stage/launcher"
if [[ -e "$base/current" ]]; then mv -T "$base/current" "$stage/prev"; fi
if ! mv -T "$stage/app" "$base/current"; then
    if [[ -d "$stage/prev" ]]; then mv -T "$stage/prev" "$base/current" || trap - EXIT; fi
    exit 1
fi
if [[ ! -L "$bin" ]]; then ln -s "$target" "$bin"; fi
install -m644 "$stage/launcher" "$entry"
echo "Abre TUF Control en el menú de aplicaciones o ejecuta $bin"
