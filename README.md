<p align="center">
  <img src="tuf-control.png" width="112" height="112" alt="Logo de TUF Control">
</p>

<h1 align="center">TUF Control para Linux</h1>

<p align="center">
  Rendimiento, batería, temperaturas e iluminación de tu portátil ASUS TUF o ROG en Linux.
</p>

<p align="center">
  <img alt="Preliminar 0.8.0" src="https://img.shields.io/badge/preliminar-0.8.0-F5B82E?style=flat-square">
  <img alt="Linux x86_64" src="https://img.shields.io/badge/Linux-x86__64-303640?style=flat-square">
  <a href="https://github.com/Leitoxd01/Tuf-_Control_F-Linux/actions/workflows/linux.yml"><img alt="Pruebas Linux" src="https://github.com/Leitoxd01/Tuf-_Control_F-Linux/actions/workflows/linux.yml/badge.svg?branch=main"></a>
  <a href="LICENSE"><img alt="Licencia GPL-3.0-only" src="https://img.shields.io/badge/licencia-GPL_3.0-48515F?style=flat-square"></a>
</p>

<p align="center">
  <strong><a href="https://github.com/Leitoxd01/Tuf-_Control_F-Linux/releases/tag/v0.8.0">Descargar TUF Control 0.8.0 para Linux</a></strong>
</p>

## Elige tu descarga

Los paquetes de la versión preliminar incluyen .NET 10 y el motor Rust. No necesitas compilar. Cierra TUF Control desde la bandeja antes de actualizar y elige un solo método de instalación.

| Sistema | Descarga | Cómo empezar |
| --- | --- | --- |
| Nobara y Fedora | [RPM](https://github.com/Leitoxd01/Tuf-_Control_F-Linux/releases/download/v0.8.0/tuf-control-0.8.0-1.x86_64.rpm) | `sudo dnf install ./tuf-control-0.8.0-1.x86_64.rpm` |
| Debian, Ubuntu y derivados | [DEB](https://github.com/Leitoxd01/Tuf-_Control_F-Linux/releases/download/v0.8.0/tuf-control_0.8.0-1_amd64.deb) | `sudo apt install ./tuf-control_0.8.0-1_amd64.deb` |
| Arch, Manjaro y otras distribuciones con glibc | [AppImage](https://github.com/Leitoxd01/Tuf-_Control_F-Linux/releases/download/v0.8.0/TUF-Control-0.8.0-x86_64.AppImage) | Dale permiso de ejecución y ábrelo desde tu gestor de archivos. |
| Sesiones sin FUSE o instalación de usuario | [Archivo portátil](https://github.com/Leitoxd01/Tuf-_Control_F-Linux/releases/download/v0.8.0/TUF-Control-0.8.0-linux-x86_64.tar.gz) | Extrae el archivo y ejecuta `./TUF-Control/tuf-control`. |

Si usas AppImage sin FUSE, ejecuta `./TUF-Control-0.8.0-x86_64.AppImage --appimage-extract-and-run`. Si tu equipo ya tiene la versión RPM 0.7.0, actualiza con DNF para mantener una sola entrada en el menú.

### Instalación asistida

Descarga [instalar-linux.sh](https://github.com/Leitoxd01/Tuf-_Control_F-Linux/releases/download/v0.8.0/instalar-linux.sh), [SHA256SUMS](https://github.com/Leitoxd01/Tuf-_Control_F-Linux/releases/download/v0.8.0/SHA256SUMS) y el paquete DEB, RPM o tar.gz de la tabla en la misma carpeta. Abre una terminal en esa carpeta y ejecuta los dos comandos siguientes.

```bash
bash instalar-linux.sh --detectar
bash instalar-linux.sh
```

El script identifica la distribución y comprueba la suma del paquete seleccionado. APT y DNF resuelven las dependencias de los paquetes nativos. Para el tar.gz, el script ofrece instalar bibliotecas con DNF, Pacman o Zypper cuando reconoce el sistema. Con `bash instalar-linux.sh --portable` omites ese paso y usas solo el tar.gz. El panel se instala en `~/.local/opt/tuf-control-portable/current/`.

> [!IMPORTANT]
> Los archivos se publican sin firma digital. Ejecuta la aplicación y el script como usuario normal. Solo el gestor de paquetes y los ajustes privilegiados requieren autorización.

## Compatibilidad

- **Arquitectura** · Linux x86_64 con glibc 2.35 o posterior, bibliotecas X11, ICU, OpenSSL y fontconfig. ARM y sistemas basados en musl quedan fuera de los binarios actuales.
- **Escritorio** · X11 o Wayland con XWayland y una sesión con `XDG_RUNTIME_DIR`. Si la aplicación no detecta una bandeja compatible mediante `gdbus`, cerrar la ventana sale de la aplicación. Para la frecuencia de pantalla se usan KScreen, XRandR en X11 o Hyprland. En GNOME con Wayland el control de Hz queda desactivado.
- **Hardware ASUS** · Los perfiles y Aura RGB requieren `/usr/bin/asusctl` y el servicio `asusd`. La disponibilidad depende del modelo, del firmware y de los controladores del kernel. El control de Boost y de carga requiere `pkexec` y los auxiliares de TUF Control.
- **Pruebas** · El diagnóstico se ejecuta en Debian 12, Ubuntu 24.04, Fedora y Arch mediante contenedores. La prueba gráfica usa Xvfb. El equipo físico de referencia es un ASUS TUF Gaming F15 FX506HC con Nobara y KDE Plasma. Las pruebas en contenedores no comprueban los ventiladores, la batería ni la iluminación del portátil.

<details>
<summary><strong>Instalación local desde el código</strong></summary>

Necesitas Git, Bash, un compilador de C, Rust, Cargo y el SDK de .NET 10.

```bash
git clone https://github.com/Leitoxd01/Tuf-_Control_F-Linux.git
cd Tuf-_Control_F-Linux
bash instalar-local.sh
```

Busca TUF Control en el menú o ejecuta `~/.local/bin/tuf-control`. Para actualizar, cierra la aplicación, ejecuta `git pull --ff-only` y repite la instalación.

</details>

<details>
<summary><strong>Habilitar CPU Boost y el límite de carga</strong></summary>

Estos controles requieren compatibilidad del equipo y dos auxiliares del sistema. Si todavía no están instalados, revisa [el script de instalación](scripts/install-system.sh) y ejecútalo desde la raíz del repositorio.

```bash
sudo bash scripts/install-system.sh
```

El script instala los auxiliares y configura un [servicio de systemd](systemd/tuf-control-boost.service) para recuperar los ajustes guardados al arrancar.

</details>

## Funciones

| Área | Qué puedes hacer |
| --- | --- |
| **Rendimiento** | Cambiar entre Silencio, Equilibrado y Turbo. Activar o desactivar CPU Boost por separado. |
| **Telemetría** | Consultar temperaturas de CPU, GPU y SSD, revisar las RPM de los ventiladores y seguir su evolución en gráficos. |
| **Energía** | Elegir un perfil para batería y otro para cuando conectes el cargador. Ajustar el límite de carga. |
| **Pantalla** | Cambiar la frecuencia de actualización o ajustarla automáticamente según la alimentación. |
| **Aura RGB** | Elegir el color, el efecto y el brillo del teclado. |
| **Bandeja de KDE** | Consultar las temperaturas y cambiar de perfil sin abrir la ventana principal. |

Si tu equipo admite el ajuste automático, puedes usar **Silencio** con batería y **Turbo** al conectar el cargador.

## Diagnóstico y copias de seguridad

Los ejemplos usan el comando de los paquetes DEB y RPM. Con AppImage o la versión portátil, sustituye `tuf-control` por la ruta del ejecutable.

```bash
tuf-control --diagnostico
```

| Comando | Resultado |
| --- | --- |
| `tuf-control --registro` | Muestra la ruta del registro de errores. |
| `tuf-control --medir` | Calcula la mediana de 30 lecturas tras tres muestras iniciales. |
| `tuf-control --respaldo` | Crea una copia de los ajustes actuales. |
| `tuf-control --copias` | Lista hasta diez copias, de la más reciente a la más antigua. |
| `tuf-control --restaurar NOMBRE` | Recupera la copia elegida. Cierra la aplicación y sustituye `NOMBRE` por el nombre completo de la lista. |

Las preferencias se guardan en `~/.config/tuf-control-rust/`. Las copias incluyen los ajustes de la aplicación. Los valores del firmware y la configuración del sistema quedan fuera del respaldo.

<details>
<summary><strong>Desinstalar TUF Control</strong></summary>

Cierra la aplicación y ejecuta el comando correspondiente desde la raíz del repositorio.

| Instalación | Comando |
| --- | --- |
| Local desde el código | `bash instalar-local.sh --desinstalar` |
| RPM | `sudo dnf remove tuf-control` |
| DEB | `sudo apt remove tuf-control` |
| Portátil instalado en el menú | `bash instalar-linux.sh --desinstalar` |
| AppImage | Desactiva el inicio automático y elimina el archivo. |

Se conservan las preferencias, las copias, los registros y los auxiliares compartidos del sistema.

</details>

## Desarrollo

| Componente | Tecnología | Código |
| --- | --- | --- |
| Interfaz de escritorio | C# · Avalonia · .NET 10 | [Ventanas y controles](src/TufControl/) |
| Motor de hardware | Rust | [Sensores y comandos](src/main.rs) · [Copias de seguridad](src/backups.rs) |
| Instalador gráfico | C++ · Qt 6 Widgets | [Instalador](installer/) |
| Integración con Linux | RPM · Bash · systemd | [Paquete](tuf-control.spec) · [Scripts](scripts/) · [Servicio](systemd/) |

<details>
<summary><strong>Compilar, probar y generar paquetes</strong></summary>

Para compilar necesitas Rust con Cargo, el SDK de .NET 10 y las dependencias de Avalonia. Para crear el RPM y el instalador también necesitas `rpm-build`, Qt 6 de desarrollo, `pkg-config`, `binutils` y `g++`.

**Aplicación y pruebas de recuperación**

```bash
./build.sh
./iniciar.sh --diagnostico
./pruebas.sh
```

**RPM e instalador gráfico de Nobara**

```bash
./crear-rpm.sh
./probar-paquete.sh
./installer/compilar.sh
QT_QPA_PLATFORM=offscreen ./installer/Instalar-TUF-Control --verificar
```

Para generar las descargas con .NET incluido, consulta [el flujo de compilación](.github/workflows/linux.yml) y [los scripts de empaquetado](packaging/). Los binarios 0.7.0 del repositorio corresponden a la versión anterior.

La prueba del RPM usa una base de datos temporal y omite la resolución de dependencias. Comprueba la integración visual con KDE y los cambios de hardware en el equipo de destino.

</details>

---

Proyecto independiente para Linux · [Licencia GPL-3.0-only](LICENSE) · [Informar de un problema](https://github.com/Leitoxd01/Tuf-_Control_F-Linux/issues)
