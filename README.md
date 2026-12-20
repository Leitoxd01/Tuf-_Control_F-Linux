<p align="center"><img src="tuf-control.png" width="128" alt="TUF Control"></p>

# TUF Control para Linux

**Versión 0.7.0-4 · Nobara Linux x86_64 · KDE Plasma**

Panel de escritorio para portátiles ASUS TUF y ROG. La interfaz usa C# y Avalonia. El motor de Rust lee los sensores, gestiona las copias de configuración y valida las solicitudes de cambios de hardware. Las funciones disponibles dependen del modelo y de sus controladores.

## Instalación

Cierra TUF Control desde la bandeja antes de actualizar. Necesitas .NET Runtime 10, asusctl con su servicio disponible y polkit. El instalador gráfico requiere Qt 6 Widgets. Se distribuye un RPM local sin firma. El archivo SHA256SUMS permite comprobar la integridad del RPM.

Desde la carpeta del repositorio, elige una opción.

- **Instalador gráfico** · Ejecuta `./installer/Instalar-TUF-Control` como usuario normal y confirma la autorización de KDE cuando aparezca.
- **Terminal** · Ejecuta `bash instalar.sh`. El script comprueba el paquete y gestiona la migración de las versiones anteriores.
- **RPM directo** · [tuf-control-0.7.0-4.x86_64.rpm](tuf-control-0.7.0-4.x86_64.rpm). Para migrar la instalación de usuario antigua usa uno de los instaladores anteriores.

El control de Turbo y del límite de carga requiere los auxiliares del sistema. Si no los tienes, revisa [scripts/install-system.sh](scripts/install-system.sh) y ejecuta `sudo bash scripts/install-system.sh` desde la raíz del repositorio. Este paso instala los auxiliares y configura su servicio de persistencia. Abre la aplicación sin sudo desde KDE o con `tuf-control`.

Para desinstalar el RPM usa `bash desinstalar.sh`. Se conservan los ajustes personales, las copias y los auxiliares compartidos.

## Funciones

- Temperaturas de CPU, GPU y SSD, revoluciones de los ventiladores y gráficos de telemetría.
- Perfiles de energía y automatización al conectar o desconectar el cargador.
- Control de Turbo, límite de carga, frecuencia de pantalla y efectos Aura RGB en equipos compatibles.
- Logo integrado en ventanas y bandeja. El RPM instala nueve tamaños de icono para KDE.
- Recuperación del lector de sensores y detección de pausas largas entre muestras.

## Diagnóstico y configuración

| Comando | Acción |
| --- | --- |
| `tuf-control --diagnostico` | Muestra los sensores sin abrir la ventana. |
| `tuf-control --medir` | Mide 30 lecturas después de tres muestras iniciales. |
| `tuf-control --registro` | Muestra la ubicación del registro de errores. |
| `tuf-control --respaldo` | Guarda una copia de los ajustes existentes. |
| `tuf-control --copias` | Lista las últimas diez copias. |
| `tuf-control --restaurar NOMBRE` | Restaura la copia indicada con la aplicación cerrada. |

Los ajustes están en `~/.config/tuf-control-rust/`. Las copias guardan las preferencias de la aplicación. Los valores del firmware y los archivos de configuración del sistema quedan fuera del respaldo.

## Compilar y verificar

Se necesitan Rust con Cargo, SDK .NET 10 y las dependencias de Avalonia. Para generar el RPM y el instalador gráfico hacen falta rpm-build, Qt 6 de desarrollo, pkg-config, binutils y g++.

```bash
./build.sh
./iniciar.sh --diagnostico
./pruebas.sh
./crear-rpm.sh
./probar-paquete.sh
./installer/compilar.sh
QT_QPA_PLATFORM=offscreen ./installer/Instalar-TUF-Control --verificar
```

El código Rust se encuentra en `src/*.rs`, la interfaz en `src/TufControl/` y el instalador gráfico en `installer/`. Las pruebas del paquete usan una base RPM temporal sin resolver dependencias. La comprobación visual de KDE y los cambios de hardware requieren pruebas en el equipo de destino.

## Licencia

[GPL-3.0-only](LICENSE)
