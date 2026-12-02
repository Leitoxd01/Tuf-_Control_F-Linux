#!/usr/bin/env bash
# TUF Control - Script de diagnóstico de hardware ASUS TUF / ROG
set -uo pipefail

section() { printf '\n=== %s ===\n' "$1"; }

section "Sistema"
uname -r 2>&1 || true
cat /sys/class/dmi/id/product_name 2>/dev/null || echo "modelo desconocido"
cat /sys/class/dmi/id/board_name 2>/dev/null || true

section "CPU"
grep -m1 "model name" /proc/cpuinfo 2>/dev/null || true
cat /sys/devices/system/cpu/cpu0/cpufreq/scaling_driver 2>/dev/null || true

section "Turbo Boost"
cat /sys/devices/system/cpu/intel_pstate/no_turbo 2>/dev/null && echo "(intel_pstate/no_turbo: 0=on, 1=off)" || true
cat /sys/devices/system/cpu/cpufreq/boost 2>/dev/null && echo "(cpufreq/boost: 1=on, 0=off)" || true
cat /etc/tuf-control/boost.state 2>/dev/null | xargs echo "Preferencia guardada:" || echo "Sin preferencia guardada"

section "Batería"
for bat in /sys/class/power_supply/BAT*; do
  [[ -d "$bat" ]] || continue
  printf "  %s: %s%% [%s]\n" "$(basename "$bat")" \
    "$(cat "$bat/capacity" 2>/dev/null || echo "?")" \
    "$(cat "$bat/status" 2>/dev/null || echo "?")"
  if [[ -f "$bat/charge_control_end_threshold" ]]; then
    printf "  Límite de carga: %s%%\n" "$(cat "$bat/charge_control_end_threshold")"
  else
    printf "  charge_control_end_threshold: no disponible\n"
  fi
done
cat /etc/tuf-control/battery.state 2>/dev/null | xargs echo "Límite guardado:" || echo "Sin límite de batería guardado"

section "GPU"
for dev in /sys/bus/pci/devices/*; do
  cls=$(cat "$dev/class" 2>/dev/null || true)
  [[ "$cls" == 0x0300* || "$cls" == 0x0302* ]] || continue
  vendor=$(cat "$dev/vendor" 2>/dev/null || true)
  case "$vendor" in
    0x10de) label="NVIDIA" ;;
    0x1002) label="AMD" ;;
    0x8086) label="Intel iGPU" ;;
    *) label="GPU ($vendor)" ;;
  esac
  boot=$(cat "$dev/boot_vga" 2>/dev/null || echo "?")
  runtime=$(cat "$dev/power/runtime_status" 2>/dev/null || echo "n/a")
  printf "  %s — boot_vga=%s runtime=%s (%s)\n" "$label" "$boot" "$runtime" "$(basename "$dev")"
done
nvidia-smi --query-gpu=name,temperature.gpu,power.draw --format=csv,noheader 2>/dev/null | xargs echo "  nvidia-smi:" || true

section "Pantalla / Modos"
kscreen-doctor -o 2>/dev/null | grep -E "Output:|mode" | head -30 || true
xrandr --query 2>/dev/null | grep -E "connected|[0-9]+x[0-9]+" | head -20 || true
hyprctl monitors 2>/dev/null | head -20 || true

section "ASUS (asusctl)"
asusctl info --show-supported 2>/dev/null || echo "asusctl no disponible"
asusctl profile get 2>/dev/null || true
asusctl profile list 2>/dev/null || true

section "Sensores"
sensors 2>/dev/null || echo "lm_sensors no disponible"

section "Helper y servicios"
ls -l /usr/local/libexec/tuf-control-helper 2>/dev/null || echo "Helper no instalado"
ls -l /usr/local/bin/tuf-control-boost 2>/dev/null || echo "Boost script no instalado"
systemctl status tuf-control-boost.service 2>/dev/null | head -10 || echo "Servicio no encontrado"

section ".NET"
dotnet --version 2>&1 || echo ".NET no encontrado"
