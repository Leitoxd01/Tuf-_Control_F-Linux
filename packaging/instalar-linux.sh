#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
family() {
    case " $* " in
        *' debian '*|*' ubuntu '*|*' linuxmint '*) echo apt;;
        *' fedora '*|*' rhel '*|*' centos '*|*' nobara '*) echo dnf;;
        *' arch '*|*' manjaro '*) echo pacman;;
        *' suse '*|*' opensuse '*|*' opensuse-tumbleweed '*) echo zypper;;
        *) echo portable;;
    esac
}
if [[ ${1:-} == --familia ]]; then shift; family "$@"; exit 0; fi
ID=linux; ID_LIKE=''
if [[ -r /etc/os-release ]]; then . /etc/os-release; fi
manager=$(family "$ID" ${ID_LIKE:-})
echo "Sistema: $ID · Arquitectura: $(uname -m) · Método: $manager"
[[ $(uname -m) == x86_64 ]] || { echo 'Solo hay binarios para x86_64.' >&2; exit 1; }
if [[ ${1:-} == --detectar ]]; then exit 0; fi
(( EUID != 0 )) || { echo 'Ejecuta el instalador sin sudo.' >&2; exit 1; }
rpmfile=tuf-control-0.8.0-1.x86_64.rpm
base="$HOME/.local/opt/tuf-control-portable"
data=${XDG_DATA_HOME:-"$HOME/.local/share"}
desktop="$data/applications/tuf-control-portable.desktop"
[[ "$base" != *['"$`%\']* && ! "$base" =~ [[:cntrl:]] && ! -L "$base" ]] || exit 1
if [[ ${1:-} == --desinstalar ]]; then
    [[ -f "$base/.managed" && ! -L "$base/.managed" && -x "$base/current/TufControl" ]] || { echo 'No hay instalación portátil administrada.'; exit 1; }
    if [[ -f "$desktop" ]] && grep -Fxq "Exec=\"$base/current/TufControl\"" "$desktop"; then rm -- "$desktop"; fi
    auto="$HOME/.config/autostart/tuf-control-rust.desktop"
    if [[ -f "$auto" ]] && grep -Fxq "Exec=\"$base/current/TufControl\"" "$auto"; then rm -- "$auto"; fi
    rm -rf -- "$base/current"
    rm -- "$base/.managed"
    rmdir "$base" 2>/dev/null || true
    echo 'Instalación portátil retirada. Ajustes conservados.'
    exit 0
fi
[[ -z ${1:-} || ${1:-} == --portable ]] || { echo 'Opción incorrecta'; exit 1; }
deb=tuf-control_0.8.0-1_amd64.deb
archive=TUF-Control-0.8.0-linux-x86_64.tar.gz
verify() {
    local hash
    hash=$(awk -v name="$1" '$2==name {print $1}' SHA256SUMS)
    [[ $hash =~ ^[0-9a-f]{64}$ ]] || { echo "Falta la suma de $1"; exit 1; }
    printf '%s  %s\n' "$hash" "$1" | sha256sum -c -
}
if [[ "$manager" == dnf && -f "$rpmfile" && ${1:-} != --portable ]]; then
    verify "$rpmfile"
    exec sudo dnf install "./$rpmfile"
fi
if [[ "$manager" == apt && -f "$deb" && ${1:-} != --portable ]]; then
    verify "$deb"
    exec sudo apt install "./$deb"
fi
case "$manager" in
    dnf) deps=(dnf install libicu openssl-libs fontconfig libX11 libXext libXrender libXrandr libXi libXcursor libICE libSM polkit);;
    pacman) deps=(pacman -S --needed icu openssl fontconfig libx11 libxext libxrender libxrandr libxi libxcursor libice libsm polkit);;
    zypper) deps=(zypper install libicu-devel libopenssl3 fontconfig libX11-6 libXext6 libXrender1 libXrandr2 libXi6 libXcursor1 libICE6 libSM6 polkit);;
    *) deps=();;
esac
if [[ ! -x ./TufControl ]]; then
    [[ -f "$archive" ]] || { echo "Descarga $archive y SHA256SUMS en esta carpeta."; exit 1; }
    verify "$archive"
fi
if [[ ${#deps[@]} -gt 0 && ${1:-} != --portable ]]; then
    printf 'Instalar dependencias con sudo %s [s/N] ' "${deps[*]}"
    read -r answer
    if [[ $answer == s || $answer == S ]]; then sudo "${deps[@]}"; fi
fi
[[ ! -e "$base" || -f "$base/.managed" ]] || { echo "Directorio ocupado: $base"; exit 1; }
mkdir -p "$base" "$data/applications"
touch "$base/.managed"
stage=$(mktemp -d "$base/stage.XXXXXXXX")
trap 'rm -rf -- "$stage"' EXIT
if [[ -x ./TufControl ]]; then
    if [[ "$PWD" == "$base/current" ]]; then echo 'Ya instalado'; exit 0; fi
    cp -a . "$stage/TUF-Control"
else
    tar -xzf "$archive" -C "$stage"
fi
"$stage/TUF-Control/TufControl" --diagnostico
if [[ -e "$base/current" ]]; then mv -T "$base/current" "$stage/old"; fi
if ! mv -T "$stage/TUF-Control" "$base/current"; then
    if [[ -d "$stage/old" ]]; then mv -T "$stage/old" "$base/current" || trap - EXIT; fi
    exit 1
fi
{
  printf '[Desktop Entry]\nType=Application\nName=TUF Control\nExec="%s/current/TufControl"\n' "$base"
  printf 'Icon=%s/current/tuf-control.png\nCategories=Settings;\nStartupWMClass=tuf-control\n' "$base"
} >"$desktop"
echo "Instalado en $base/current. Busca TUF Control en el menú."
