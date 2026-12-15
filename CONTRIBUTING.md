# Contribuir a Winmarchy

¡Gracias por tu interés en mejorar **Winmarchy**!

## Requisitos de desarrollo

Winmarchy está diseñado para compilarse **sin instalar Visual Studio ni SDKs externos**, usando únicamente las herramientas `.NET Framework 4.8` que ya trae Windows 11:

- Windows 11 (x64)
- `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe` y `csc.exe` (incluidos en Windows)
- Fuente recomendada para iconos: [FiraCode Nerd Font](https://www.nerdfonts.com/) (o cualquier Nerd Font Propo)

> **Importante sobre sintaxis C#:** debido a que `csc.exe` integrado en Windows corresponde a **C# 5.0**, evita características de C# 6+ (como `?.`, miembros `=>` o interpolación `$"..."`) para que cualquier usuario pueda compilar con `.\build.ps1` sin instalar herramientas extra.

## Compilar localmente

```powershell
# Compilar solo Winmarchy.exe (bin\Release\Winmarchy.exe)
powershell -ExecutionPolicy Bypass -File .\build.ps1

# Compilar todo el paquete instalable (dist\WinmarchySetup.exe y dist\UninstallWinmarchy.exe)
powershell -ExecutionPolicy Bypass -File .\build-installer.ps1
```

## Cómo agregar un nuevo tema de Omarchy

1. Añade una nueva entrada `ThemePalette` en `Models/ThemePalette.cs` con su `Id`, `Name` y paleta hexadecimal completa (`Background`, `Surface`, `SurfaceHover`, `Border`, `Foreground`, `Muted`, `Accent`, `Green`, `Yellow`, `Red`, `Purple`, `Cyan`).
2. Agrega el mismo `(id, nombre)` al arreglo `Themes` en `Installer/WinmarchySetup.cs`.
3. Recompila con `.\build-installer.ps1` y verifica que sincronice correctamente barra, borde activo, Windows Terminal, Alacritty y `oh-my-posh`.

## Reglas para Pull Requests

- Mantén el proyecto **100% en espacio de usuario** (sin requerir permisos de administrador ni parchar DLLs de `System32`).
- Todo cambio que modifique ajustes del sistema (`HKCU`, `settings.json`, perfiles) debe respaldarse en `ThemeSyncService.EnsureOriginalBackup()` y revertirse limpiamente en `Installer/UninstallWinmarchy.cs`.
- No subas binarios compilados (`bin/`, `obj/`, `dist/`) ni archivos multimedia personales.
