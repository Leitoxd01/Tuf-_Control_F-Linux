#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
test -x bin/tuf-control-rs
temp=$(mktemp -d)
trap 'rm -rf -- "$temp"' EXIT
cp -r bin "$temp/"
mv "$temp/bin/tuf-control-rs" "$temp/bin/real"
cat > "$temp/bin/tuf-control-rs" <<'WRAPPER'
#!/bin/bash
cd "$(dirname "$0")"
if [[ ! -e retry ]]; then
    touch retry
    case "$TEST_MODE" in
        close) exit 1;;
        corrupt) read -r request; echo broken; exit 0;;
        timeout) exec sleep 8;;
    esac
fi
exec ./real "$@"
WRAPPER
chmod 700 "$temp/bin/tuf-control-rs"
for mode in close corrupt timeout; do
    rm -f "$temp/bin/retry"
    TEST_MODE="$mode" timeout 20 "$temp/bin/TufControl" --diagnostico | grep 'CPU'
    test -e "$temp/bin/retry"
    echo "Recuperación correcta ($mode)"
done
mkdir -m 700 "$temp/session"
ln -s "$temp/missing" "$temp/session/tuf-control-$(id -un).lock"
if XDG_RUNTIME_DIR="$temp/session" "$temp/bin/TufControl" 2>"$temp/error"; then exit 1; fi
grep 'Bloqueo no válido' "$temp/error"
./iniciar.sh --probar-reanudacion
