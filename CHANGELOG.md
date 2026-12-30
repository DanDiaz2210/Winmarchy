# Changelog

Todos los cambios relevantes de **Winmarchy** se documentan en este archivo.

El formato está basado en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y este proyecto sigue [Semantic Versioning](https://semver.org/lang/es/).

## [1.3.9] - 2026-12-30

### Añadido
- **Responder mensajes citando en WhatsApp (`Modules/WhatsAppWidget`)**: botón `↩` al pasar el cursor sobre cada burbuja, barra de vista previa encima del compositor (`Esc` o `✕` para cancelar) y soporte de `quotedId` / `contextInfo` en el daemon (`daemon/store.js`, `daemon/index.js`, `daemon/http.js`).
- **Calendario con fines de semana y festivos de Colombia (`Views/CalendarPopup.xaml.cs`)**: sábados en azul, domingos en amarillo y festivos colombianos en rojo con tooltip descriptivo (fijos, Ley Emiliani, Pascua y **Virgen de Chiquinquirá** el 9 de julio trasladado al lunes siguiente según Ley 2578 de 2026).
- **Reloj configurable en formato 12h / 24h (`Models/BarConfig.cs`, `Views/CalendarPopup.xaml`, `Views/MainWindow.xaml.cs`)**: botón `24h` / `12h` directo en el pie del calendario y opción en el menú contextual de la barra.

### Corregido
- **Sincronización de mensajes leídos en WhatsApp (`Modules/WhatsAppWidget/daemon`)**: escucha `messages.update` (`status >= 4`) y `message-receipt.update` (`read-self`), propaga `unreadCount` entre JIDs vinculados (`lidMap`) y limpia no leídos al responder desde otro dispositivo (`fromMe: true`).
- **Auto-cierre de WhatsApp en arranque en frío (`Services/WhatsAppService.cs`)**: ampliado el tiempo de espera inicial de `OnFocusWatchTick` de 3s a 12s para no perder la detección de clics externos cuando WebView2 tarda en aparecer.
- **Visibilidad de la barra en capturas de pantalla (`Views/MainWindow.xaml.cs`)**: `OnFullscreenChanged` omite ocultar la barra cuando la ventana en primer plano pertenece a herramientas de captura (`Lightshot`, `ShareX`, `Greenshot`, `Flameshot`, `ScreenClippingHost`, `SnippingTool`).
- **Apps en segundo plano / bandeja del sistema (`Services/BackgroundAppsService.cs`)**: consulta `HKCU\Control Panel\NotifyIconSettings` además de `KnownTrayApps` para listar todas las apps activas en la bandeja (como GlobalProtect, Lightshot, Windhawk, WhatsApp Widget, SAP Logon, etc.).
- **Reproductor de música SMTC (`Services/MusicService.cs`)**: ya incluido en `187361e`, seguimiento multi-sesión para cambiar correctamente de audios de WhatsApp a YouTube Music.

## [1.3.8] - 2026-12-24

### Corregido
- **Burbujas de mensaje compactas (`ui/styles.css`)**: movido `white-space: pre-wrap` de `.bubble` a `.bubble-text` para evitar que los saltos de línea del HTML estiraran las burbujas verticalmente.

## [1.3.7] - 2026-12-24

### Añadido
- **Vista previa y descarga bajo demanda de imágenes, videos, audios y documentos**:
  - Guarda la vista previa (`jpegThumbnail`) y los metadatos ligeros (`mediaRef`) de mensajes del historial sin descargar archivos pesados automáticamente.
  - En la UI muestra la vista previa difuminada con un botón **"⬇ Cargar imagen / video / audio"** para descargar el recurso al hacer clic (`POST /api/chats/:jid/messages/:msgId/download`).

## [1.3.6] - 2026-12-24

### Corregido
- **Auto-cierre por clic fuera del widget (`WhatsAppService.cs`)**: reemplazado el cierre por tiempo de foco por detección real de clic fuera del rectángulo de la ventana (`GetAsyncKeyState` + `GetCursorPos` + `GetWindowRect`), evitando que el widget se cierre solo a los 2 segundos.
- **Avatares y mapeo `@lid` (`daemon/store.js`, `install.ps1`)**: limpia sufijos de dispositivo (`:0`) al enlazar `@lid` con números reales y reinicia cualquier daemon `node.exe` previo al actualizar para que las fotos de perfil se carguen de inmediato.

## [1.3.5] - 2026-12-24

### Cambiado
- **Widget de WhatsApp integrado en el repositorio (`Modules/WhatsAppWidget`)**:
  - Se incorporó el código completo del widget dentro de `DanDiaz2210/Winmarchy` (sin depender de repositorios externos de terceros); `WinmarchySetup.exe` ahora descarga e instala desde `DanDiaz2210/Winmarchy`.
  - **Resolución de nombres reales (`@lid` y grupos)**: sincroniza nombres de grupos (`groupFetchAllParticipating` / `groups.upsert` / `groups.update`) y enlaza identificadores `@lid` con contactos/teléfonos reales (`lidMap`, `remoteJidAlt`, `signalRepository.lidMapping`) para evitar mostrar códigos numéricos internos.
  - **Imágenes de perfil en cada chat**: el daemon obtiene y cachea las fotos de perfil (`profilePictureUrl`) en `avatars/` y las sirve en `/api/avatars/:filename` para mostrarlas en la lista de chats (con iniciales como respaldo).

## [1.3.4] - 2026-12-24

### Añadido
- **Auto-cierre del widget de WhatsApp al hacer clic fuera (`WhatsAppService.cs`)**:
  - Al abrir el panel de `WhatsAppTray`, Winmarchy monitorea el foco y oculta automáticamente la ventana del widget en cuanto haces clic fuera de ella (igual que los popups nativos de la barra).

## [1.3.3] - 2026-12-24

### Cambiado
- **Node.js 22 portátil sin permisos de administrador (`WinmarchySetup.exe`)**:
  - Reemplazado `winget install` (que pedía UAC / contraseña de administrador) por la descarga oficial del paquete portátil `node-v22.x-win-x64.zip` desde `nodejs.org` hacia `%LOCALAPPDATA%\Winmarchy\node` y registro en el `PATH` de usuario (`HKCU`), manteniendo la instalación 100% libre de permisos de administrador.

## [1.3.2] - 2026-12-24

### Cambiado
- **Widget minimalista de WhatsApp (`gonzi19887/whatsapp-widget-win`)**:
  - Restaurada la integración con el widget minimalista *frameless* (WebView2 + Baileys + SQLite) en `WhatsAppService.cs`.
  - El icono de WhatsApp en la barra **se oculta automáticamente** si el widget no está instalado, evitando iconos inactivos en equipos que no lo usen.
  - El instalador (`WinmarchySetup.exe`) ofrece la casilla opcional para instalarlo y verifica/instala automáticamente **Node.js 22+ (LTS)** vía `winget` si no está presente en el equipo.

## [1.3.1] - 2026-12-24

### Corregido
- **Instalador (`WinmarchySetup.exe`)**: eliminada la descarga externa de `whatsapp-widget-win` y el aviso obsoleto de `(requiere Node.js 22+)`; la casilla del módulo de WhatsApp ahora activa directamente la integración nativa incluida en Winmarchy.

## [1.3.0] - 2026-12-24

### Añadido
- **10 temas nuevos y soporte real de modo claro (PR #1 por @gonzi19887)**:
  - Oscuros: **Gentleman Cute**, **Gentleman Sexy**.
  - Claros (`IsLight = true`): **Gentleman Cute Light**, **Gentleman Sexy Light**, **Catppuccin Latte**, **Tokyo Night Day**, **Everforest Light**, **Rosé Pine Dawn**, **Gruvbox Light**, **One Light**.
  - Sincronización de modo claro en Windows 11 y Obsidian manteniendo Windows Terminal, Alacritty, `oh-my-posh` y `PSReadLine` siempre legibles en modo oscuro.
- **Módulo nativo de WhatsApp en la barra (`WhatsAppService`)**:
  - Integración 100% autocontenida (sin depender de binarios externos): abre WhatsApp Web en una ventana tipo widget (`--app=https://web.whatsapp.com` con perfil persistente en `%LOCALAPPDATA%\Winmarchy\WhatsAppWebProfile`) o controla la ventana de WhatsApp Desktop si ya está abierta.
  - Clic izquierdo para mostrar/ocultar la ventana, lectura en vivo de mensajes no leídos desde el título y toggle en *Módulos visibles*.

## [1.2.1] - 2026-12-22

### Añadido
- **Instalación automática de `FiraCode Nerd Font` en el instalador (`WinmarchySetup.exe`)**:
  - Verifica si `FiraCode Nerd Font` y `FiraCode Nerd Font Propo` están instaladas; si faltan, descarga automáticamente el paquete oficial desde Nerd Fonts, instala las variantes `Regular`, `Medium`, `SemiBold` y `Bold` en `%LocalAppData%\Microsoft\Windows\Fonts`, las registra por usuario (`HKCU`) y notifica a Windows (`AddFontResourceW` + `WM_FONTCHANGE`) para que tanto Winmarchy como Windows Terminal y Alacritty las reconozcan de inmediato sin reiniciar ni requerir permisos de administrador.
  - Nueva casilla en el instalador (*Instalar FiraCode Nerd Font*, activada por defecto) con manejo seguro si el equipo no tiene conexión a internet.

## [1.2.0] - 2026-12-15

### Añadido
- **Indicador de batería de audífonos y dispositivos Bluetooth**:
  - Lectura nativa del porcentaje de batería de dispositivos Bluetooth clásicos (HFP) y BLE mediante `DEVPKEY_Bluetooth_Battery` (`setupapi.dll`), vinculando por dirección MAC y `ContainerId` únicamente para dispositivos conectados actualmente.
  - **Indicador en la barra superior**: muestra automáticamente el icono de los audífonos/dispositivo y el porcentaje restante (ej. `󰋋 60%`) con colores de alerta (`≤30%` amarillo, `≤15%` rojo) y tooltip detallado con todos los dispositivos conectados.
  - **Popup de Bluetooth (`BluetoothPopup`)**: muestra el icono de batería y porcentaje exacto con código de color en cada dispositivo conectado que lo reporte.
  - **Toggle en *Módulos visibles***: nueva opción **«Mostrar % de batería Bluetooth»** (`ShowBluetoothBatteryPercent` en `config.json`) junto a volumen, CPU y batería del equipo.

## [1.1.1] - 2026-12-15

### Corregido
- **Espectro de audio en tiempo real (`AudioSpectrumService`)**: corregido el desequilibrio que dejaba inmóviles las barras medias-altas y agudas tanto en el popup (`MusicPopup`, 20 barras) como en la miniatura de la barra (5 barras):
  - Reemplazado el promedio por bin (`sumSq / bins`) por integración de potencia total por banda (Parseval) con pesos fraccionales por bin.
  - Escalado logarítmico en decibelios (dB) con rango dinámico de `34 dB`, techo adaptativo suave y compensación perceptual de pendiente musical (`+2.3 dB/oct` centrada en 250 Hz) en el rango `50 Hz – 10 kHz`.
  - FFT ampliada de `1024` a `4096` puntos (~40 FPS) eliminando bins duplicados en las barras graves.
  - Mejorada la proyección `CollapseTo5Bars` (mezcla promedio + pico) para que la miniatura en barra reaccione con fidelidad a voces, cajas y platillos.
  - Soporte adicional para PCM de 24 y 32 bits, umbral de detección más sensible y decaimiento natural en silencios cuando WASAPI Loopback está activo.

## [1.1.0] - 2026-12-15

### Añadido
- **Módulo seleccionable de Música estilo `omarchy-bar-music`**:
  - Detección y control universal multimedia mediante **SMTC nativo de Windows 11** (`GlobalSystemMediaTransportControlsSessionManager`) compatible con Spotify, Zen Browser, Firefox, Chrome, Edge, Brave, VLC, Apple Music y más.
  - **Espectro de audio en tiempo real** vía captura nativa **WASAPI Loopback + FFT de 1024 puntos** (20 bandas logarítmicas a ~30 FPS, auto-sensibilidad, 0% CPU en pausa/inactivo y animación suave de respaldo).
  - **Widget compacto en la barra** (oculto automáticamente sin reproducción activa): visualizador de **5 barras**, transición en hover a controles clicables (`󰒮`, `󰏤`/`󰐊`, `󰒭`) y **marquee desplazable (`116px`)** con título y artista.
  - **Popup minimalista (`MusicPopup`)**: título/artista/estado completos, **VU meter de 20 barras** con degradado vertical de 5 colores (verde → azul → amarillo → naranja → rojo), barra de progreso clicable, controles de transporte + salto `±5s` y volumen en vivo sincronizado con Core Audio.
- **Módulo seleccionable de Pomodoro estilo `omarchy-bar-pomodoro`**:
  - Temporizador compacto sincronizado en todos los monitores con icono de fase (`󰔟` Enfoque / `󰅶` Descanso), clic izquierdo (iniciar/pausar), clic derecho (reiniciar) y botón `󰒓` o clic medio (abrir configuración).
  - **Popup de configuración (`PomodoroPopup`)**: acciones rápidas, presets (`25/5`, `30/5`, `45/10`, `50/10`), duraciones personalizadas de Enfoque (`1–180 min`) y Descanso (`1–60 min`) con botones o rueda del mouse, auto-inicio de siguiente fase, persistencia en `config.json` y notificaciones nativas de escritorio.
- **Toggles dedicados** en clic derecho → *Módulos visibles* y casillas seleccionables en **`WinmarchySetup.exe`** (`ShowMusicModule`, `ShowPomodoroModule`).

### Cambiado
- **Reorganización integral del repositorio y nombres**: `Winmarchy.csproj`, `Views/`, `Theme/`, `Installer/WinmarchySetup.cs`, `Installer/UninstallWinmarchy.cs` y unificación de namespaces `Winmarchy.*` preservando 100% de compatibilidad con instalaciones previas (`OmarchyBar`).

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
