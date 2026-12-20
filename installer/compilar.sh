#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
cp ../tuf-control.png ../SHA256SUMS ../tuf-control-0.7.0-4.x86_64.rpm .
sha256sum -c SHA256SUMS
/usr/lib64/qt6/libexec/rcc -no-compress --binary payload.qrc -o payload.rcc
ld -r -b binary payload.rcc -o payload.o
objcopy --rename-section .data=.rodata,alloc,load,readonly,data,contents payload.o
g++ -std=c++20 -O2 -fstack-protector-strong -Wl,-z,relro,-z,now,-z,noexecstack installer.cpp payload.o -o Instalar-TUF-Control $(pkg-config --cflags --libs Qt6Widgets)
