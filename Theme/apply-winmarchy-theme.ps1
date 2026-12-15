<#
.SYNOPSIS
    Aplica el paquete visual Winmarchy Theme (One Dark Pro por defecto) en Windows 11 de forma
    100% portable y reversible (con respaldo automático previo).
.EXAMPLE
    .\apply-winmarchy-theme.ps1
    .\apply-winmarchy-theme.ps1 -Theme "tokyo-night" -ApplyWallpaper
#>
param(
    [string]$Theme = "one-dark-pro",
    [switch]$ApplyWallpaper,
    [switch]$NonInteractive
)

$ErrorActionPreference = "Stop"

Write-Host ""
Write-Host "  =============================================" -ForegroundColor Cyan
Write-Host "    Winmarchy Theme Suite para Windows 11 (v1)" -ForegroundColor White
Write-Host "  =============================================" -ForegroundColor Cyan
Write-Host ""

$barExe = Join-Path (Split-Path $PSScriptRoot -Parent) "bin\Release\Winmarchy.exe"
if (-not (Test-Path $barExe)) {
    throw "No se encontró Winmarchy.exe en $barExe. Ejecuta primero ..\build.ps1"
}

# Cargar ThemePalette y ThemeSyncService directamente desde Winmarchy.exe
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Web.Extensions
[System.Reflection.Assembly]::LoadFrom($barExe) | Out-Null

$palette = [Winmarchy.Models.ThemePalette]::GetById($Theme)
$sync = New-Object Winmarchy.Services.ThemeSyncService

Write-Host "[1/5] Creando respaldo automático en %APPDATA%\Winmarchy\backup..." -ForegroundColor Yellow
$sync.EnsureOriginalBackup()

Write-Host "[2/5] Aplicando tema '$($palette.Name)' a Windows 11, Windows Terminal, Alacritty y Oh-My-Posh..." -ForegroundColor Yellow
$sync.SyncAll($palette)

Write-Host "[3/5] Ajustando detalles limpios del Explorador de archivos (extensiones visibles + vista compacta)..." -ForegroundColor Yellow
try {
    $expAdv = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"
    Set-ItemProperty -Path $expAdv -Name "HideFileExt" -Value 0 -Type DWord -ErrorAction SilentlyContinue
    Set-ItemProperty -Path $expAdv -Name "UseCompactMode" -Value 1 -Type DWord -ErrorAction SilentlyContinue
} catch { }

Write-Host "[4/5] Conectando perfil de PowerShell (prompt Omarchy + PSReadLine One Dark Pro + winmarchy-fetch)..." -ForegroundColor Yellow
$profileSource = Join-Path $PSScriptRoot "winmarchy-profile.ps1"
$markerStart = "# >>> OMARCHY-THEME-START >>>"
$markerEnd   = "# <<< OMARCHY-THEME-END <<<"
$snippet = @"
$markerStart
if (Test-Path "$profileSource") { . "$profileSource" }
$markerEnd
"@

$docsDir = [Environment]::GetFolderPath("MyDocuments")
$profileTargets = @(
    (Join-Path $docsDir "PowerShell\Microsoft.PowerShell_profile.ps1"),
    (Join-Path $docsDir "WindowsPowerShell\Microsoft.PowerShell_profile.ps1")
)

foreach ($target in $profileTargets) {
    try {
        $dir = Split-Path $target -Parent
        if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }

        $content = if (Test-Path $target) { Get-Content $target -Raw -ErrorAction SilentlyContinue } else { "" }
        if ($null -eq $content) { $content = "" }

        # Backup del perfil original la primera vez
        $bakName = (Split-Path $dir -Leaf) + "-profile.backup.ps1"
        $bakPath = Join-Path ([Winmarchy.Services.ThemeSyncService]::BackupDir) $bakName
        if ((Test-Path $target) -and -not (Test-Path $bakPath)) {
            Copy-Item $target $bakPath -Force
        }

        if ($content -match [regex]::Escape($markerStart)) {
            $pattern = "(?s)" + [regex]::Escape($markerStart) + ".*?" + [regex]::Escape($markerEnd)
            $content = [regex]::Replace($content, $pattern, $snippet)
        } else {
            $content = $content.TrimEnd() + "`r`n`r`n" + $snippet + "`r`n"
        }

        Set-Content -Path $target -Value $content -Encoding UTF8
    } catch {
        Write-Host "  (Aviso) No se pudo actualizar $target : $_" -ForegroundColor DarkYellow
    }
}

# Preguntar por Wallpaper 4K si es interactivo
$doWallpaper = $ApplyWallpaper.IsPresent
if (-not $NonInteractive -and -not $doWallpaper) {
    $ans = Read-Host "¿Deseas generar y aplicar también el wallpaper minimalista 4K de '$($palette.Name)'? (s/N)"
    if ($ans -match '^[sSyY]') { $doWallpaper = $true }
}

if ($doWallpaper) {
    Write-Host "[5/5] Generando y aplicando wallpaper 4K minimalista..." -ForegroundColor Yellow
    $sync.GenerateAndApplyWallpaper($palette)
} else {
    Write-Host "[5/5] Conservando tu wallpaper actual (puedes aplicarlo luego desde el menú de Winmarchy)." -ForegroundColor DarkGray
}

# Guardar SyncSystemTheme = true en config.json de Winmarchy
try {
    $cfg = [Winmarchy.Models.BarConfig]::Load()
    $cfg.Theme = $palette.Id
    $cfg.SyncSystemTheme = $true
    $cfg.Save()
} catch { }

Write-Host ""
Write-Host "  ¡Listo! Winmarchy Theme ('$($palette.Name)') aplicado correctamente." -ForegroundColor Green
Write-Host ""
Write-Host "  - Windows 11: modo oscuro + borde activo estilo Hyprland ($($palette.Accent))" -ForegroundColor Gray
Write-Host "  - Windows Terminal: esquema 'Omarchy - $($palette.Name)' + FiraCode Nerd Font" -ForegroundColor Gray
Write-Host "  - Alacritty: %APPDATA%\alacritty\alacritty.toml listo (instálala con: winget install Alacritty.Alacritty)" -ForegroundColor Gray
Write-Host "  - PowerShell 7/5.1: abre una terminal nueva y prueba 'winmarchy-fetch' (o 'wfetch')" -ForegroundColor Gray
Write-Host "  - Presets Windhawk / VS Code / Obsidian: %APPDATA%\Winmarchy\presets\" -ForegroundColor Gray
Write-Host "  - Para revertir todo en cualquier momento: .\restore-windows-theme.ps1" -ForegroundColor DarkCyan
Write-Host ""
