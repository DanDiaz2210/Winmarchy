<#
.SYNOPSIS
    Revierte por completo el tema aplicado con Winmarchy y restaura la configuración original de Windows 11,
    Windows Terminal y los perfiles de PowerShell desde el respaldo automático.
#>
$ErrorActionPreference = "Stop"

Write-Host ""
Write-Host "  Restaurando configuración original de Windows..." -ForegroundColor Cyan

$barExe = Join-Path (Split-Path $PSScriptRoot -Parent) "bin\Release\Winmarchy.exe"
if (Test-Path $barExe) {
    Add-Type -AssemblyName PresentationFramework
    Add-Type -AssemblyName System.Drawing
    Add-Type -AssemblyName System.Web.Extensions
    [System.Reflection.Assembly]::LoadFrom($barExe) | Out-Null

    $sync = New-Object Winmarchy.Services.ThemeSyncService
    $ok = $sync.RestoreOriginalTheme()
    if ($ok) {
        Write-Host "  [OK] Colores de Windows, wallpaper y Windows Terminal restaurados." -ForegroundColor Green
    } else {
        Write-Host "  [INFO] No se encontró respaldo previo de Windows/Terminal." -ForegroundColor DarkYellow
    }

    try {
        $cfg = [Winmarchy.Models.BarConfig]::Load()
        $cfg.SyncSystemTheme = $false
        $cfg.Save()
    } catch { }
}

# Quitar bloque de Winmarchy de los perfiles de PowerShell
$markerStart = "# >>> OMARCHY-THEME-START >>>"
$markerEnd   = "# <<< OMARCHY-THEME-END <<<"
$docsDir = [Environment]::GetFolderPath("MyDocuments")
$profileTargets = @(
    (Join-Path $docsDir "PowerShell\Microsoft.PowerShell_profile.ps1"),
    (Join-Path $docsDir "WindowsPowerShell\Microsoft.PowerShell_profile.ps1")
)

foreach ($target in $profileTargets) {
    if (Test-Path $target) {
        try {
            $content = Get-Content $target -Raw -ErrorAction SilentlyContinue
            if ($content -and $content -match [regex]::Escape($markerStart)) {
                $pattern = "(?s)\r?\n*" + [regex]::Escape($markerStart) + ".*?" + [regex]::Escape($markerEnd) + "\r?\n*"
                $cleaned = [regex]::Replace($content, $pattern, "`r`n").Trim()
                Set-Content -Path $target -Value $cleaned -Encoding UTF8
                Write-Host "  [OK] Perfil limpiado: $target" -ForegroundColor Green
            }
        } catch { }
    }
}

Write-Host ""
Write-Host "  Restauración completada." -ForegroundColor Green
Write-Host ""
