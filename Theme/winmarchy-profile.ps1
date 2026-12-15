# ==============================================================================
# Winmarchy Shell Profile for PowerShell 7 & Windows PowerShell (One Dark Pro)
# Se carga automáticamente desde tu $PROFILE al aplicar el tema de Winmarchy.
# ==============================================================================

$esc = [char]27

# 1. Prompt minimalista estilo Omarchy usando oh-my-posh (sincronizado con Winmarchy)
$ompConfig = Join-Path $env:APPDATA "Winmarchy\winmarchy.omp.json"
$ompCmd = Get-Command oh-my-posh -ErrorAction SilentlyContinue
if ($ompCmd -and (Test-Path $ompConfig)) {
    try {
        oh-my-posh init pwsh --config $ompConfig | Invoke-Expression
    } catch { }
} else {
    # Fallback limpio en One Dark Pro si oh-my-posh no está disponible
    function global:prompt {
        $ok = $?
        $dir = (Get-Location).Path.Replace($HOME, "~")
        $arrowColor = if ($ok) { "$esc[38;2;152;195;121m" } else { "$esc[38;2;224;108;117m" }
        "$esc[38;2;97;175;239m$dir $arrowColor❯$esc[0m "
    }
}

# 2. Resaltado de sintaxis One Dark Pro en PSReadLine
if (Get-Module -ListAvailable -Name PSReadLine) {
    try {
        Set-PSReadLineOption -Colors @{
            Command                = '#61afef'
            Parameter              = '#abb2bf'
            Operator               = '#56b6c2'
            Variable               = '#e5c07b'
            String                 = '#98c379'
            Number                 = '#d19a66'
            Type                   = '#e5c07b'
            Comment                = '#5c6370'
            Keyword                = '#c678dd'
            Error                  = '#e06c75'
            InlinePrediction       = '#5c6370'
            Selection              = '#353b45'
        }
        Set-PSReadLineOption -PredictionSource History -ErrorAction SilentlyContinue
        Set-PSReadLineOption -PredictionViewStyle InlineView -ErrorAction SilentlyContinue
    } catch { }
}

# 3. Comando winmarchy-fetch (resumen minimalista del sistema)
function global:winmarchy-fetch {
    $e = [char]27
    $accent = "$e[38;2;97;175;239m"
    $cyan   = "$e[38;2;86;182;194m"
    $green  = "$e[38;2;152;195;121m"
    $purple = "$e[38;2;198;120;221m"
    $yellow = "$e[38;2;229;192;123m"
    $muted  = "$e[38;2;92;99;112m"
    $fg     = "$e[38;2;171;178;191m"
    $reset  = "$e[0m"

    $os = (Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue)
    $cpu = (Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1).Name
    $memTotal = if ($os) { [math]::Round($os.TotalVisibleMemorySize / 1MB, 1) } else { 0 }
    $memFree  = if ($os) { [math]::Round($os.FreePhysicalMemory / 1MB, 1) } else { 0 }
    $memUsed  = [math]::Round($memTotal - $memFree, 1)
    $uptime   = if ($os) { (Get-Date) - $os.LastBootUpTime } else { [TimeSpan]::Zero }
    $upStr    = "{0}d {1}h {2}m" -f $uptime.Days, $uptime.Hours, $uptime.Minutes

    $themeName = "One Dark Pro"
    $cfgPath = Join-Path $env:APPDATA "Winmarchy\config.json"
    if (Test-Path $cfgPath) {
        try {
            $c = Get-Content $cfgPath -Raw | ConvertFrom-Json
            if ($c.Theme) { $themeName = $c.Theme }
        } catch { }
    }

    Write-Host ""
    Write-Host "  $accent      /\      $reset  $accent$env:USERNAME$muted@$purple$env:COMPUTERNAME$reset"
    Write-Host "  $accent     /  \     $reset  $muted------------------------$reset"
    Write-Host "  $accent    / /\ \    $reset  $cyan OS     $reset $fg Windows 11 ($($os.Version))$reset"
    Write-Host "  $accent   / /__\ \   $reset  $cyan Shell  $reset $fg PowerShell $($PSVersionTable.PSVersion)$reset"
    Write-Host "  $accent  /________\  $reset  $cyan Theme  $reset $green $themeName (Winmarchy)$reset"
    Write-Host "  $cyan  ‾‾‾‾‾‾‾‾‾‾  $reset  $cyan Uptime $reset $fg $upStr$reset"
    Write-Host "                $cyan RAM    $reset $fg $memUsed / $memTotal GB$reset"
    if ($cpu) {
        Write-Host "                $cyan CPU    $reset $fg $($cpu.Trim())$reset"
    }
    Write-Host ""
}

Set-Alias -Name wfetch -Value winmarchy-fetch -Scope Global -ErrorAction SilentlyContinue
Set-Alias -Name omarchy-fetch -Value winmarchy-fetch -Scope Global -ErrorAction SilentlyContinue
Set-Alias -Name ofetch -Value winmarchy-fetch -Scope Global -ErrorAction SilentlyContinue

# 4. Atajos prácticos estilo Linux
function global:ll { Get-ChildItem -Force @args }
function global:.. { Set-Location .. }
function global:... { Set-Location ..\.. }
function global:which($cmd) { (Get-Command $cmd -ErrorAction SilentlyContinue).Source }
function global:touch($file) { if (Test-Path $file) { (Get-Item $file).LastWriteTime = Get-Date } else { New-Item -ItemType File -Path $file | Out-Null } }
