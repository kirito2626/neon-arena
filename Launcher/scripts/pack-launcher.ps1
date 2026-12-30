#Requires -Version 5.1
<#
.SYNOPSIS
  Упаковывает дистрибутив лаунчера (NeonLauncher.exe, консольный CLI и конфиг) в zip.
  В launcher.config.json записывается адрес манифеста обновлений -ManifestUrl.
#>
param(
    [string]$ManifestUrl = "https://github.com/kirito2626/neon-arena/releases/latest/download/manifest.json",
    [string]$OutFile = ""
)

$ErrorActionPreference = "Stop"
$LauncherDir = Split-Path -Parent $PSScriptRoot
$Root = Split-Path -Parent $LauncherDir
$BinDir = Join-Path $LauncherDir "bin"
if (-not $OutFile) { $OutFile = Join-Path $Root "Release\NeonLauncher.zip" }

if (-not (Test-Path (Join-Path $BinDir "NeonLauncher.exe"))) {
    throw "Не найден NeonLauncher.exe. Сначала выполните build-launcher.ps1"
}
if (-not (Test-Path $OutFile)) { New-Item -ItemType Directory -Path (Split-Path -Parent $OutFile) -Force | Out-Null }

# Конфиг с адресом манифеста - в отдельную папку, чтобы не менять локальный bin.
$Stage = Join-Path $env:TEMP ("neon-launcher-pack-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $Stage -Force | Out-Null
try {
    Copy-Item (Join-Path $BinDir "NeonLauncher.exe") $Stage
    Copy-Item (Join-Path $BinDir "neon-launcher-cli.exe") $Stage
    $cfg = [ordered]@{ manifestUrl = $ManifestUrl; gameArgs = "" }
    ($cfg | ConvertTo-Json) | Set-Content -Path (Join-Path $Stage "launcher.config.json") -Encoding UTF8
    Copy-Item (Join-Path $LauncherDir "README.md") $Stage -ErrorAction SilentlyContinue

    if (Test-Path $OutFile) { Remove-Item $OutFile -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($Stage, $OutFile, [System.IO.Compression.CompressionLevel]::Optimal, $false)
    $hash = (Get-FileHash $OutFile -Algorithm SHA256).Hash.ToLower()
    Write-Host ""
    Write-Host "Дистрибутив лаунчера: $OutFile"
    $mb = (Get-Item $OutFile).Length / 1MB
    if ($mb -ge 1) { Write-Host ("Размер: {0:N1} МБ" -f $mb) } else { Write-Host ("Размер: {0:N0} КБ" -f ((Get-Item $OutFile).Length / 1KB)) }
    Write-Host "SHA-256: $hash"
    Write-Host "Адрес манифеста: $ManifestUrl"
}
finally {
    if (Test-Path $Stage) { Remove-Item $Stage -Recurse -Force -ErrorAction SilentlyContinue }
}
