# Winmarchy

> **Entorno de escritorio minimalista estilo [Omarchy](https://omarchy.org) para Windows 11** — barra superior/inferior nativa de `26px`, bordes activos tipo Hyprland, menús propios acelerados por GPU y sincronización de temas con Windows Terminal, Alacritty y PowerShell.

![Platform](https://img.shields.io/badge/platform-Windows%2011%20x64-61afef?style=flat-square)
![Runtime](https://img.shields.io/badge/.NET%20Framework-4.8%20(nativo)-98c379?style=flat-square)
![Size](https://img.shields.io/badge/installer-~335%20KB-c678dd?style=flat-square)
![License](https://img.shields.io/badge/license-MIT-e5c07b?style=flat-square)

---

## Por qué Winmarchy

**Winmarchy** trae la estética limpia, rápida y sin distracciones de **Omarchy (Hyprland + Waybar)** a **Windows 11** en un único ejecutable nativo C#/WPF (~290 KB, **sin Electron** y con consumo mínimo de RAM y CPU):

- **100% en espacio de usuario**: no requiere permisos de administrador, no parcha DLLs de `System32` y es apto para equipos personales y corporativos.
- **Instalador único + desinstalador nativo**: despliega todo con doble clic (`WinmarchySetup.exe`) y desinstala con restauración completa desde *Configuración → Aplicaciones instaladas*.
- **Cero dependencias externas para compilar**: se construye con el compilador `.NET Framework 4.8` incluido en Windows 11.

---

## Características principales

### Barra minimalista (`26px`) — Arriba o Abajo
- **Multimonitor & Per-Monitor V2 DPI**: funciona con escalas mixtas (por ejemplo portátil 125%/150% + monitor externo 100%).
- **Reserva real de espacio (`SHAppBarMessage`)**: las ventanas maximizadas se ajustan al borde de la barra sin taparla.
- **Posición configurable**: cambia entre **Arriba** y **Abajo** con clic derecho; todos los popups se orientan automáticamente hacia abajo o hacia arriba.
- **Ocultación automática en pantalla completa**: desaparece al ver videos o juegos en pantalla completa.
- **Barra inferior de Windows oculta sin atascos**: mantiene oculta la barra de tareas de Windows 11 incluso cuando Microsoft Teams u otras apps disparan notificaciones.

### Distribución de módulos
| Zona | Módulos e interacciones |
| :--- | :--- |
| **Izquierda** | **Menú Inicio propio (`󰖳`)** con buscador instantáneo, apps instaladas, accesos rápidos y controles de energía (sin abrir la barra inferior de Windows). **Espacios de trabajo** nativos de Windows 11 (`Win+Tab`) con clic, rueda del ratón, `+` y `󰕮`. **Módulo de música opcional** estilo `omarchy-bar-music` (visualizador de 5 barras en tiempo real, controles en hover, marquee de título/artista y popup con VU meter de 20 barras, barra de progreso, salto `±5s` y volumen). **Apps en primer plano** agrupadas por aplicación (acordeón tipo `Excel [3] ▸` para elegir archivo exacto o cerrarlo con `×`, en orden fijo por apertura). |
| **Centro** | **Fecha con año y hora** (`Lun 14 Dic 2026  17:30`) + **Calendario oscuro interactivo** al hacer clic. |
| **Derecha** | **Temporizador Pomodoro opcional** estilo `omarchy-bar-pomodoro` (clic izq: iniciar/pausar, clic der: reiniciar, `󰒓`/medio: popup con presets `25/5`, `30/5`, `45/10`, `50/10`, duraciones ajustables y notificaciones). **Apps en segundo plano / bandeja** (comprimible + popover y acceso `Win+B`). **Notificaciones (`󰂚`)** capturadas de Teams, Outlook, Slack, Discord, WhatsApp y Telegram. **Bluetooth (`󰂯`)** con porcentaje de batería en vivo de audífonos y dispositivos conectados (configurable en *Módulos visibles*), **Red / Wi-Fi (`󰤨`)** con escaneo y conexión directa, **Audio (`󰕾`)** con volumen de salida/micrófono y selector de dispositivos, **CPU / RAM (`󰍛`)** (abre Administrador de tareas directo en **Rendimiento**), **Batería** y **Menú de temas (`󰏘`)**. |

### Borde activo estilo Hyprland y sincronización de temas
- **Borde activo de `2px`**: dibujado de forma nativa por Winmarchy (`SetWinEventHook` + `DWMWA_EXTENDED_FRAME_BOUNDS`) en el color acento del tema activo, sin alterar los encabezados de apps clásicas (`mRemoteNG`, `SAP`, `7-Zip`) ni los márgenes de navegadores sin marco (`Zen Browser`).
- **Sincronización en vivo** al cambiar de tema: actualiza **Winmarchy**, **Windows 11 Dark Mode**, **Windows Terminal**, **Alacritty** (`%APPDATA%\alacritty\alacritty.toml`), **`oh-my-posh`**, **PowerShell 7/5.1** (`PSReadLine` + `winmarchy-fetch` / `wfetch`), **Wallpaper 4K opcional** y presets para **Windhawk**, **Obsidian** y **VS Code**.

---

## Temas incluidos (9 temas de Omarchy)

| Tema | Fondo | Superficie | Texto | Acento |
| :--- | :---: | :---: | :---: | :---: |
| **One Dark Pro** *(por defecto)* | `#282c34` | `#21252b` | `#abb2bf` | `#61afef` |
| **Everforest** | `#2d353b` | `#232a2e` | `#d3c6aa` | `#a7c080` |
| **Tokyo Night** | `#1a1b26` | `#16161e` | `#c0caf5` | `#7aa2f7` |
| **Matte Black** | `#121212` | `#1a1a1a` | `#bebebe` | `#e68e0d` |
| **Catppuccin Mocha** | `#1e1e2e` | `#181825` | `#cdd6f4` | `#89b4fa` |
| **Gruvbox Dark** | `#282828` | `#1d2021` | `#ebdbb2` | `#83a598` |
| **Nord** | `#2e3440` | `#272c36` | `#d8dee9` | `#88c0d0` |
| **Kanagawa** | `#1f1f28` | `#16161d` | `#dcd7ba` | `#7e9cd8` |
| **Rosé Pine** | `#191724` | `#1f1d2e` | `#e0def4` | `#c4a7e7` |

---

## Instalación

### Opción 1 — Instalador único (recomendado)
1. Descarga **`WinmarchySetup.exe`** desde la sección **Releases** del repositorio (o compílalo con `.\build-installer.ps1`).
2. Ejecuta **`WinmarchySetup.exe`**, elige tu tema predeterminado y marca las opciones que prefieras (auto-inicio, multimonitor, ocultar barra inferior, borde Hyprland, módulo de música, temporizador Pomodoro, sincronización con Terminal/PowerShell, vista compacta del Explorador opcional o wallpaper 4K opcional).
3. Haz clic en **Instalar Winmarchy**.

> **Fuente recomendada:** instala [FiraCode Nerd Font](https://www.nerdfonts.com/font-downloads) (o cualquier Nerd Font Propo) para visualizar todos los iconos minimalistas con nitidez perfecta.
>
> **Terminal Alacritty (opcional):** si deseas usar la misma terminal que Omarchy en Linux, ejecuta `winget install Alacritty.Alacritty` — Winmarchy ya deja configurado `%APPDATA%\alacritty\alacritty.toml` automáticamente.

### Desinstalación limpia
- Desde **Configuración de Windows → Aplicaciones → Aplicaciones instaladas → Winmarchy → Desinstalar**, o
- Desde **Menú Inicio → Winmarchy → Desinstalar Winmarchy**.

El desinstalador cierra Winmarchy, restaura la barra inferior de Windows en todos los monitores, revierte el Explorador a vista normal, restaura `settings.json` de Windows Terminal, limpia los perfiles de PowerShell y elimina las carpetas y entradas de registro.

---

## Compilar desde el código fuente

No necesitas Visual Studio ni SDKs adicionales. En PowerShell dentro de la carpeta del proyecto:

```powershell
# Compilar solo Winmarchy.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# Compilar todo el paquete instalable (dist\WinmarchySetup.exe y dist\UninstallWinmarchy.exe)
powershell -ExecutionPolicy Bypass -File .\build-installer.ps1
```

---

## Presets opcionales incluidos (`Theme/`)

- **Windhawk**: presets para *Windows 11 File Explorer Styler* y *Windows 11 Notification Center Styler* (`Theme/windhawk-*.json` y actualizados dinámicamente en `%APPDATA%\Winmarchy\presets\`).
- **Obsidian**: fragmento CSS en `Theme/obsidian-omarchy-onedark.css`.
- **VS Code**: colores `workbench.colorCustomizations` en `Theme/vscode-onedark-settings.json`.
- **Scripts portables**: `Theme/apply-winmarchy-theme.ps1`, `Theme/restore-windows-theme.ps1` y `Theme/winmarchy-profile.ps1` (consulta [Theme/README-THEME.md](Theme/README-THEME.md)).

---

## Estructura del proyecto

```text
├── App.xaml / App.xaml.cs                  # Instancia única, gestión de popups, auto-inicio y ciclo de vida
├── Winmarchy.csproj                        # Archivo de proyecto MSBuild (.NET Framework 4.8)
├── Views/
│   ├── MainWindow.xaml / .cs               # Barra nativa de 26px (Arriba/Abajo) y coordinación de módulos
│   ├── ActiveBorderWindow.xaml / .cs       # Borde activo click-through estilo Hyprland
│   ├── StartMenuPopup.xaml / .cs           # Menú Inicio propio con buscador y controles de energía
│   ├── ForegroundAppsPopup.xaml / .cs      # Apps en primer plano agrupadas en acordeón
│   ├── TrayAppsPopup.xaml / .cs            # Apps en segundo plano y acceso a bandeja nativa
│   ├── CalendarPopup.xaml / .cs            # Calendario oscuro mensual
│   ├── AudioPopup.xaml / .cs               # Volumen salida/entrada y selector de dispositivos Core Audio
│   ├── NetworkPopup.xaml / .cs             # Estado de red y gestión Wi-Fi nativa (wlanapi.dll)
│   ├── BluetoothPopup.xaml / .cs           # Dispositivos Bluetooth emparejados/conectados
│   ├── NotificationsPopup.xaml / .cs       # Centro de notificaciones capturadas (Teams/Slack/Outlook)
│   ├── MusicPopup.xaml / .cs               # Reproductor minimalista con VU meter de 20 barras, seek ±5s y volumen
│   └── PomodoroPopup.xaml / .cs            # Temporizador Pomodoro con presets, steppers y auto-inicio
├── Models/
│   ├── BarConfig.cs                        # Configuración persistente (%APPDATA%\Winmarchy\config.json)
│   └── ThemePalette.cs                     # Los 9 temas oficiales de Omarchy
├── Services/
│   ├── AppBarManager.cs                    # Docking Win32 SHAppBarMessage (Top/Bottom) + ShellHook
│   ├── ActiveBorderService.cs              # Seguimiento por eventos Win32 SetWinEventHook
│   ├── VirtualDesktopService.cs            # Escritorios virtuales nativos de Windows 11 (23H2/24H2)
│   ├── BackgroundAppsService.cs            # Ventanas en primer plano (orden estable) y apps en segundo plano
│   ├── InstalledAppsService.cs             # Escáner cacheado de accesos directos del Menú Inicio
│   ├── AudioService.cs                     # Core Audio + IPolicyConfig para cambio de dispositivos
│   ├── AudioSpectrumService.cs             # Captura WASAPI Loopback + FFT 4096 pts (20 bandas en dB en vivo)
│   ├── MusicService.cs                     # Detección y control universal multimedia vía SMTC nativo de Windows 11
│   ├── PomodoroService.cs                  # Motor compartido de Pomodoro con persistencia y notificaciones nativas
│   ├── NetworkService.cs                   # Escaneo y conexión Wi-Fi vía wlanapi.dll
│   ├── BluetoothService.cs                 # BluetoothAPIs.dll + lectura de batería PnP (DEVPKEY_Bluetooth_Battery)
│   ├── NotificationService.cs              # Captura HSHELL_FLASH y contadores (N) de Teams/apps
│   ├── SystemMetricsService.cs             # CPU, RAM, Batería y Red
│   ├── SmoothScrollHelper.cs               # Scroll suave sincronizado con VSync
│   ├── ThemeSyncService.cs                 # Motor de sincronización de temas, Terminal, Alacritty y wallpaper 4K
│   └── NativeMethods.cs                    # Interop Win32 / DWM / Shell
├── Installer/
│   ├── WinmarchySetup.cs                   # Instalador único autocontenido (WinmarchySetup.exe)
│   └── UninstallWinmarchy.cs               # Desinstalador nativo con restauración completa
├── Theme/                                  # Scripts portables y presets para Windhawk, Obsidian y VS Code
├── build.ps1                               # Compila bin\Release\Winmarchy.exe
└── build-installer.ps1                     # Compila dist\WinmarchySetup.exe y dist\UninstallWinmarchy.exe
```

---

## Licencia

Distribuido bajo licencia **MIT**. Consulta [LICENSE](LICENSE) para más detalles.
