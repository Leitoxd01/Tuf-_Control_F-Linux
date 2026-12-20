#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
test -x bin/tuf-control-rs
mkdir -p rpm/tmp
rpmbuild -bb --define "_tmppath $PWD/rpm/tmp" --define "_topdir $PWD/rpm" --define "appdir $PWD" --define '_build_id_links none' tuf-control.spec
cp rpm/RPMS/x86_64/tuf-control-0.7.0-4.x86_64.rpm .
sha256sum tuf-control-0.7.0-4.x86_64.rpm > SHA256SUMS
