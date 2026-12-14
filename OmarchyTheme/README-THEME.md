# Omarchy Theme Suite para Windows 11 (Modo Portable / Pruebas)

Paquete visual completo inspirado en **Omarchy** (**One Dark Pro** por defecto + sincronización con los 8 temas de `OmarchyBar`), 100% en espacio de usuario (`HKCU` / `%APPDATA%`), sin parches invasivos a DLLs y con respaldo automático para revertir en 1 clic.

## 1. Aplicar todo en 1 clic

Abre PowerShell dentro de la carpeta `OmarchyTheme` y ejecuta:

```powershell
powershell -ExecutionPolicy Bypass -File .\apply-omarchy-theme.ps1
```

Esto hace automáticamente:
1. **Respaldo automático** de colores de Windows, wallpaper, `settings.json` de Windows Terminal y tu perfil de PowerShell en `%APPDATA%\OmarchyBar\backup\`.
2. **Windows 11**: activa modo oscuro, color de acento **One Dark Pro (`#61afef`)**, borde fino de ventana activa estilo Hyprland (`ColorPrevalence = 1`), vista compacta y extensiones visibles en el Explorador.
3. **Windows Terminal**: agrega el esquema `Omarchy - One Dark Pro`, fuente `FiraCode Nerd Font`, márgenes limpios (`14, 12`) y barra minimalista.
4. **Alacritty** *(la terminal oficial de Omarchy)*: genera `%APPDATA%\alacritty\alacritty.toml` listo con `PowerShell 7` (`pwsh`) y One Dark Pro.
   - Si deseas instalar Alacritty en Windows: `winget install Alacritty.Alacritty`
5. **Shell PowerShell + `oh-my-posh`**: conecta `omarchy-profile.ps1` (prompt limpio estilo Omarchy, resaltado One Dark Pro en `PSReadLine`, comando `omarchy-fetch` / `ofetch`).
6. **Wallpaper 4K (opcional)**: te pregunta si quieres generar y aplicar un wallpaper minimalista 4K (`3840x2160`) mate en One Dark Pro.

## 2. Explorador de archivos y Notificaciones con Windhawk

Como ya tienes **Windhawk** instalado:
1. Instala en Windhawk los mods **Windows 11 File Explorer Styler** y/o **Windows 11 Notification Center Styler**.
2. En el mod entra a la pestaña **Advanced** → **Mod settings** y pega el contenido de:
   - `windhawk-file-explorer-styler.json` (Explorador en `#282c34` / `#21252b` exacto)
   - `windhawk-notification-styler.json` (Notificaciones planas estilo Mako/Omarchy)
3. Cuando cambies de tema desde **OmarchyBar** (con *"Sincronizar con Windows y Terminal"* activo), los archivos actualizados para el tema elegido se guardan automáticamente en `%APPDATA%\OmarchyBar\presets\`.

## 3. Obsidian y VS Code

- **Obsidian**: copia `obsidian-omarchy-onedark.css` a `<tu-vault>\.obsidian\snippets\` y actívalo en *Ajustes → Apariencia → Fragmentos CSS*.
- **VS Code**: pega el bloque `workbench.colorCustomizations` de `vscode-onedark-settings.json` en tu `settings.json` de VS Code.

## 4. Cambiar de tema en vivo desde OmarchyBar

En tu barra superior haz **clic derecho → Tema de Omarchy**:
- Marca **Sincronizar con Windows y Terminal** para que al elegir cualquiera de los 8 temas (One Dark Pro, Tokyo Night, Matte Black, Catppuccin Mocha, Gruvbox Dark, Nord, Kanagawa, Rosé Pine) se actualicen juntos la barra, Windows, Windows Terminal, Alacritty, `oh-my-posh` y los presets.
- También puedes generar el **Wallpaper 4K del tema** o **Restaurar tema original de Windows** directo desde ahí.

## 5. Revertir todo por completo

```powershell
powershell -ExecutionPolicy Bypass -File .\restore-windows-theme.ps1
```
