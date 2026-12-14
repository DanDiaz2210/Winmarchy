$ErrorActionPreference = "Stop"

$msbuild = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
if (-not (Test-Path $msbuild)) {
    throw "No se encontró MSBuild de .NET Framework en $msbuild"
}

$binDir = Join-Path $PSScriptRoot "bin\Release"
$exe = Join-Path $binDir "Winmarchy.exe"
$oldExe = Join-Path $binDir "Winmarchy.old.exe"

if (Test-Path $oldExe) {
    Remove-Item $oldExe -Force -ErrorAction SilentlyContinue
}
if (Test-Path $exe) {
    try {
        Move-Item $exe $oldExe -Force -ErrorAction Stop
    } catch { }
}

$project = Join-Path $PSScriptRoot "OmarchyBar.csproj"
Write-Host "Compilando Winmarchy (Release)..." -ForegroundColor Cyan

& $msbuild $project /p:Configuration=Release /t:Build /v:minimal /nologo

if ($LASTEXITCODE -ne 0) {
    throw "Error al compilar Winmarchy (código $LASTEXITCODE)"
}

Remove-Item $oldExe -Force -ErrorAction SilentlyContinue
Write-Host ""
Write-Host "Compilación exitosa: $exe" -ForegroundColor Green
