%global debug_package %{nil}
%global __os_install_post %{nil}
Name: tuf-control
Version: 0.8.0
Release: 1
Obsoletes: tuf-control-classic < 0.7.0-2
Summary: Panel de control ASUS TUF con Avalonia y Rust
License: GPL-3.0-only
ExclusiveArch: x86_64
Prefix: /usr
%if %{defined portable}
Requires: libicu
Requires: openssl-libs
Requires: glibc >= 2.35
%else
Requires: dotnet-runtime-10.0
%endif
Suggests: asusctl
Requires: polkit
Requires: libX11
Requires: libICE
Requires: libSM
Requires: fontconfig
Requires: libXrandr
Requires: libXi
Requires: libXcursor
Requires: libXext
Requires: libXrender
AutoReqProv: no
%description
Aplicación de escritorio ASUS TUF para Nobara con motor de sensores en Rust.
Usa los auxiliares existentes de TUF Control para Turbo y límite de carga.
%install
app=%{buildroot}/usr/libexec/%{name}
mkdir -p "$app/runtimes" %{buildroot}/usr/bin
cd "%{appdir}"
%if %{defined portable}
cp -a bin/. "$app/"
%else
cp -a bin/*.* bin/TufControl bin/tuf-control-rs "$app/"
cp -a bin/runtimes/linux-x64 "$app/runtimes/"
%endif
ln -s ../libexec/%{name}/TufControl %{buildroot}/usr/bin/%{name}
install -Dm644 tuf-control.desktop %{buildroot}/usr/share/applications/%{name}.desktop
for n in 16 22 24 32 48 64 128 256; do
    install -Dm644 icons/$n.png %{buildroot}/usr/share/icons/hicolor/${n}x${n}/apps/%{name}.png
done
install -Dm644 tuf-control.png %{buildroot}/usr/share/icons/hicolor/512x512/apps/%{name}.png
install -Dm644 LICENSE %{buildroot}/usr/share/licenses/%{name}/LICENSE
%files
/usr/libexec/%{name}
/usr/bin/%{name}
/usr/share/applications/%{name}.desktop
/usr/share/icons/hicolor/*/apps/%{name}.png
/usr/share/licenses/%{name}
