#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
version=0.8.0
test -x bin/tuf-control-rs
test -x bin/TufControl
test -f bin/libcoreclr.so || { echo 'Primero ejecuta bash packaging/build.sh.' >&2; exit 1; }
temp=$(mktemp -d)
trap 'rm -rf "$temp"' EXIT
out=$PWD/dist
mkdir -p "$out"
app=$temp/TUF-Control
mkdir -p "$app"
cp -a bin/. "$app/"
ln -s TufControl "$app/tuf-control"
cp LICENSE tuf-control.png tuf-control.desktop "$app/"
cp packaging/instalar-linux.sh "$app/"
tar -C "$temp" -czf "$out/TUF-Control-$version-linux-x86_64.tar.gz" TUF-Control

root=$temp/deb
mkdir -p "$root"/{DEBIAN,usr/bin,usr/lib/tuf-control,usr/share/applications,usr/share/doc/tuf-control}
cp -a "$app/." "$root/usr/lib/tuf-control/"
ln -s ../lib/tuf-control/TufControl "$root/usr/bin/tuf-control"
install -m644 tuf-control.desktop "$root/usr/share/applications/"
install -m644 LICENSE "$root/usr/share/doc/tuf-control/copyright"
for n in 16 22 24 32 48 64 128 256 512; do
    src=icons/$n.png
    if [[ $n == 512 ]]; then src=tuf-control.png; fi
    install -Dm644 "$src" "$root/usr/share/icons/hicolor/${n}x${n}/apps/tuf-control.png"
done
cat >"$root/DEBIAN/control" <<META
Package: tuf-control
Version: $version-1
Architecture: amd64
Maintainer: Leitoxd01 <Leitoxd01@users.noreply.github.com>
Section: utils
Priority: optional
Depends: libc6 (>= 2.35), libgcc-s1, libstdc++6, zlib1g, libicu72 | libicu74 | libicu70 | libicu76 | libicu-dev, libssl3 | libssl3t64, libfontconfig1, libx11-6, libxext6, libxrender1, libxrandr2, libxi6, libxcursor1, libice6, libsm6
Recommends: pkexec, dbus-x11
Homepage: https://github.com/Leitoxd01/Tuf-_Control_F-Linux
Description: Monitor and power controls for ASUS TUF laptops
 Desktop panel with an embedded .NET runtime and a Rust sensor engine.
META
dpkg-deb --root-owner-group -Zgzip --build "$root" "$out/tuf-control_${version}-1_amd64.deb"
if [[ -n ${1:-} ]]; then
    runtime=$1
    [[ $(od -An -tx1 -j8 -N3 "$runtime" | tr -d ' ') == 414902 ]] || { echo 'Runtime AppImage no válido' >&2; exit 1; }
    ln -s tuf-control.png "$app/.DirIcon"
    cat >"$app/AppRun" <<'RUN'
#!/bin/sh
set -eu
export TUF_APPIMAGE="${APPIMAGE:-}"
exec "$APPDIR/TufControl" "$@"
RUN
    chmod 755 "$app/AppRun"
    image=$out/TUF-Control-$version-x86_64.AppImage
    mksquashfs "$app" "$temp/root.sqfs" -noappend -all-root -comp gzip -no-progress
    cat "$runtime" "$temp/root.sqfs" >"$image"
    chmod 755 "$image"
fi
cp packaging/instalar-linux.sh "$out/"
(cd "$out"; sha256sum *.tar.gz *.deb >SHA256SUMS; if [[ -f TUF-Control-$version-x86_64.AppImage ]]; then sha256sum *.AppImage >>SHA256SUMS; fi)
