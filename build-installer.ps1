$ErrorActionPreference = "Stop"

$netDir  = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc     = Join-Path $netDir "csc.exe"
$wpfDir  = Join-Path $netDir "WPF"

if (-not (Test-Path $csc)) {
    throw "No se encontró csc.exe en $csc"
}

# 1. Compilar Winmarchy.exe (Release)
Write-Host "[1/3] Compilando Winmarchy.exe..." -ForegroundColor Cyan
& (Join-Path $PSScriptRoot "build.ps1")

$distDir = Join-Path $PSScriptRoot "dist"
if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir -Force | Out-Null }

# Limpiar binarios con el nombre antiguo OmarchySetup / UninstallOmarchy si existen
Remove-Item (Join-Path $distDir "OmarchySetup.exe") -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $distDir "UninstallOmarchy.exe") -Force -ErrorAction SilentlyContinue

$appExe    = Join-Path $PSScriptRoot "bin\Release\Winmarchy.exe"
$appCfg    = Join-Path $PSScriptRoot "bin\Release\Winmarchy.exe.config"
$manifest  = Join-Path $PSScriptRoot "app.manifest"
$uninstSrc = Join-Path $PSScriptRoot "Installer\UninstallWinmarchy.cs"
$setupSrc  = Join-Path $PSScriptRoot "Installer\WinmarchySetup.cs"
$uninstExe = Join-Path $distDir "UninstallWinmarchy.exe"
$setupExe  = Join-Path $distDir "WinmarchySetup.exe"

$refs = @(
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$netDir\System.Xaml.dll",
    "/r:$netDir\System.Web.Extensions.dll",
    "/r:$netDir\System.Drawing.dll",
    "/r:$netDir\System.IO.Compression.dll",
    "/r:$netDir\System.IO.Compression.FileSystem.dll"
)

# 2. Compilar UninstallWinmarchy.exe
Write-Host "[2/3] Compilando UninstallWinmarchy.exe..." -ForegroundColor Cyan
$uninstArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/win32manifest:$manifest",
    "/out:$uninstExe"
) + $refs + @($uninstSrc)

& $csc @uninstArgs
if ($LASTEXITCODE -ne 0) { throw "Error al compilar UninstallWinmarchy.exe" }

# 3. Compilar WinmarchySetup.exe con todos los binarios incrustados
Write-Host "[3/3] Empaquetando instalador único WinmarchySetup.exe..." -ForegroundColor Cyan
$setupArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/win32manifest:$manifest",
    "/resource:$appExe,Winmarchy.exe",
    "/resource:$appCfg,Winmarchy.exe.config",
    "/resource:$uninstExe,UninstallWinmarchy.exe",
    "/out:$setupExe"
) + $refs + @($setupSrc)

& $csc @setupArgs
if ($LASTEXITCODE -ne 0) { throw "Error al compilar WinmarchySetup.exe" }

Write-Host ""
Write-Host "Paquete Winmarchy listo en: $distDir" -ForegroundColor Green
Get-ChildItem $distDir | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
