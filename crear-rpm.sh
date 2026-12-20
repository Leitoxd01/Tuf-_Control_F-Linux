#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
test -x bin/tuf-control-rs
mkdir -p rpm/tmp
flags=()
if [[ -f bin/libcoreclr.so ]]; then flags=(--define "portable 1"); fi
rpmbuild -bb "${flags[@]}" --define "_tmppath $PWD/rpm/tmp" --define "_topdir $PWD/rpm" --define "appdir $PWD" --define '_build_id_links none' tuf-control.spec
cp rpm/RPMS/x86_64/tuf-control-0.8.0-1.x86_64.rpm .
sha256sum tuf-control-0.8.0-1.x86_64.rpm > SHA256SUMS-0.8.0
