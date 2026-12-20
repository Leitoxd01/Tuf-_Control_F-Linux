<p align="center">
  <img src="tuf-control.png" width="112" height="112" alt="Logo de TUF Control">
</p>

<h1 align="center">TUF Control para Linux</h1>

<p align="center">
  Controla el rendimiento, la carga de la batería y la iluminación de tu portátil ASUS TUF o ROG desde KDE Plasma.
</p>

<p align="center">
  <img alt="Versión 0.7.0-4" src="https://img.shields.io/badge/versi%C3%B3n-0.7.0--4-F5B82E?style=flat-square">
  <img alt="Nobara Linux x86_64" src="https://img.shields.io/badge/Nobara_Linux-x86__64-303640?style=flat-square">
  <img alt="KDE Plasma" src="https://img.shields.io/badge/KDE-Plasma-1D75B9?style=flat-square">
  <a href="LICENSE"><img alt="Licencia GPL-3.0-only" src="https://img.shields.io/badge/licencia-GPL_3.0-48515F?style=flat-square"></a>
</p>

<p align="center">
  <strong><a href="https://github.com/Leitoxd01/Tuf-_Control_F-Linux/raw/refs/heads/main/installer/Instalar-TUF-Control">Descargar instalador gráfico</a></strong>
  &nbsp; · &nbsp;
  <a href="https://github.com/Leitoxd01/Tuf-_Control_F-Linux/raw/refs/heads/main/tuf-control-0.7.0-4.x86_64.rpm">Descargar RPM</a>
  &nbsp; · &nbsp;
  <a href="SHA256SUMS">SHA-256 del RPM</a>
</p>

## Instalación rápida

El paquete está preparado para **Nobara Linux x86_64 con KDE Plasma**. Necesitas .NET Runtime 10, `asusctl` con el servicio `asusd` activo y `polkit`. El instalador gráfico también requiere Qt 6 Widgets.

1. Descarga el **instalador gráfico**. Si ya tienes TUF Control abierto, elige **Salir** en el icono junto al reloj.
2. En Dolphin, haz clic derecho en `Instalar-TUF-Control`, abre **Propiedades → Permisos** y permite ejecutar el archivo.
3. Abre el instalador con doble clic y selecciona **Instalar** o **Actualizar**. Autoriza el cambio cuando KDE lo solicite.
4. Busca **TUF Control** en el menú de aplicaciones. También puedes abrirlo con `tuf-control` desde Konsole.

> [!IMPORTANT]
> Ejecuta la aplicación y el instalador gráfico como usuario normal. El RPM se distribuye sin firma digital. Si vienes de la versión antigua instalada en tu carpeta personal, utiliza el instalador gráfico o el script de migración para evitar accesos duplicados.

<details>
<summary><strong>Instalar o actualizar desde la terminal</strong></summary>

Con Git instalado, descarga el repositorio y ejecuta el script desde su carpeta raíz.

```bash
git clone https://github.com/Leitoxd01/Tuf-_Control_F-Linux.git
cd Tuf-_Control_F-Linux
bash instalar.sh
```

El script comprueba la suma SHA-256 del RPM, respalda la configuración existente y verifica la lectura de sensores antes de retirar el lanzador antiguo. Guarda la copia de migración en `~/.local/state/tuf-migracion.*`.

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

La disponibilidad de cada control depende del modelo, el firmware y los controladores de Linux. Por ejemplo, si tu equipo admite el ajuste automático, puedes usar **Silencio** con batería y **Turbo** al conectar el cargador.

## Diagnóstico y copias de seguridad

Si falta una lectura en el panel, empieza por comprobar qué sensores detecta el equipo.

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

Cierra la aplicación desde la bandeja y ejecuta el siguiente comando desde la raíz del repositorio.

```bash
bash desinstalar.sh
```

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

**RPM e instalador gráfico**

```bash
./crear-rpm.sh
./probar-paquete.sh
./installer/compilar.sh
QT_QPA_PLATFORM=offscreen ./installer/Instalar-TUF-Control --verificar
```

La prueba del RPM usa una base de datos temporal y omite la resolución de dependencias. Comprueba la integración visual con KDE y los cambios de hardware en el equipo de destino.

</details>

---

Proyecto independiente para Linux · [Licencia GPL-3.0-only](LICENSE) · [Informar de un problema](https://github.com/Leitoxd01/Tuf-_Control_F-Linux/issues)
