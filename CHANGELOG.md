# Changelog

Todos los cambios relevantes de **Winmarchy** se documentan en este archivo.

El formato está basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y este proyecto sigue [Semantic Versioning](https://semver.org/lang/es/).

## [1.0.0] - 2026-12-14

### Añadido
- **Barra nativa minimalista (`26px`) para Windows 11** inspirada en Omarchy (C# / WPF sobre `.NET Framework 4.8`, sin Electron ni dependencias externas).
- **Soporte multimonitor y Per-Monitor V2 DPI** con reserva real de espacio en pantalla (`SHAppBarMessage`), ocultación automática en pantalla completa y posición configurable (**Arriba** o **Abajo**).
- **Menú Inicio propio** (`StartMenuPopup`) con búsqueda instantánea por teclado, apps instaladas del sistema, accesos rápidos y controles de energía (sin desplegar la barra inferior de Windows).
- **Espacios de trabajo nativos de Windows 11 (`Win+Tab`)**: indicador de escritorio activo/ocupado/vacío, cambio con clic o rueda del ratón, creación (`+`) y vista de tareas (`󰕮`).
- **Apps en primer plano agrupadas por aplicación**: tira comprimida por defecto con expansión opcional y menú acordeón agrupado (por ejemplo `Excel [3] ▸`) con foco rápido y cierre individual (`×`), manteniendo orden estable por apertura.
- **Reloj central con fecha y año** + **Calendario oscuro interactivo**.
- **Apps en segundo plano / bandeja** (tira comprimida por defecto + popover completo con acceso a `Win+B`).
- **Centro de notificaciones nativo**: captura destellos de barra inferior (`HSHELL_FLASH`) y contadores sin leer `(N)` de Microsoft Teams, Outlook, Slack, Discord, WhatsApp y Telegram, manteniendo oculta la barra inferior de Windows sin atascos.
- **Popups propios en 1 clic** (sin abrir flyouts inferiores de Windows):
  - **Audio**: volumen de salida y micrófono + cambio instantáneo de dispositivos predeterminados de salida y entrada (`IPolicyConfig`).
  - **Red / Wi-Fi**: estado, IP, escaneo, conexión directa (incluyendo contraseña en línea) y desconexión vía `wlanapi.dll`.
  - **Bluetooth**: estado del adaptador y dispositivos emparejados/conectados vía `BluetoothAPIs.dll`.
  - **Recursos (`󰍛`)**: métricas CPU/RAM en vivo y apertura directa del Administrador de tareas en la pestaña **Rendimiento**.
- **Borde activo estilo Hyprland (`2px`)** renderizado por Winmarchy (`SetWinEventHook` + `DWMWA_EXTENDED_FRAME_BOUNDS`) sin alterar encabezados de apps clásicas ni márgenes de Zen Browser.
- **9 temas oficiales de Omarchy sincronizables**: One Dark Pro, Tokyo Night, Matte Black, Catppuccin Mocha, Gruvbox Dark, Nord, Kanagawa, **Everforest** y Rosé Pine — sincronizados con Windows, Windows Terminal, Alacritty, `oh-my-posh`, `winmarchy-fetch`, wallpaper 4K opcional y presets de Windhawk/Obsidian/VS Code.
- **Instalador único (`WinmarchySetup.exe`) y desinstalador nativo (`UninstallWinmarchy.exe`)** en espacio de usuario (`%LOCALAPPDATA%\Winmarchy`), registrados en *Aplicaciones instaladas* de Windows con respaldo y restauración completa.
