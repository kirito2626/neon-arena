#Requires -Version 5.1
<#
.SYNOPSIS
  Упаковывает сборку игры в zip и создаёт manifest.json с версией, описанием и SHA-256.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Launcher\scripts\pack-release.ps1 -Version 1.1.0 -Notes "Добавлен босс, исправлен баланс"
  powershell -ExecutionPolicy Bypass -File Launcher\scripts\pack-release.ps1 -Version 1.0.0 -NotesFile notes.md -BaseUrl "https://github.com/USER/REPO/releases/download/v1.0.0/"
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Notes = "",
    [string]$NotesFile = "",
    [string]$BuildDir = "",
    [string]$OutDir = "",
    [string]$BaseUrl = "",
    [string]$Executable = "NeonArena.exe"
)

$ErrorActionPreference = "Stop"

if ($Version -notmatch '^\d+\.\d+(\.\d+)?$') {
    throw "Версия должна быть в формате X.Y или X.Y.Z, например 1.1.0"
}
if (-not $BuildDir) { $BuildDir = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) "Build" }
if (-not $OutDir) { $OutDir = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) "Release" }

if (-not (Test-Path (Join-Path $BuildDir $Executable))) {
    throw "Не найден $Executable в $BuildDir. Сначала соберите игру (BuildGame.SetupAndBuild)."
}
if ($NotesFile -and (Test-Path $NotesFile)) { $Notes = Get-Content -Raw -Encoding UTF8 $NotesFile }

# Служебные файлы не кладём в архив игрокам.
$Exclude = @("Shots", "*.rar", "*.pdb", "*.log", "Build", "__pycache__")

$ZipName = "NeonArena-$Version.zip"
$ZipPath = Join-Path $OutDir $ZipName
$ManifestPath = Join-Path $OutDir "manifest.json"
$Stage = Join-Path $env:TEMP ("neon-stage-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $Stage -Force | Out-Null
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null

try {
    $ErrorActionPreference = "Stop"
    Get-ChildItem -Path $BuildDir -Force | Where-Object {
        $n = $_.Name
        $skip = $false
        foreach ($p in $Exclude) { if ($n -like $p) { $skip = $true } }
        -not $skip
    } | ForEach-Object { Copy-Item -Path $_.FullName -Destination (Join-Path $Stage $_.Name) -Recurse -Force }

    if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($Stage, $ZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

    $Hash = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash.ToLower()
    $Size = (Get-Item $ZipPath).Length
    $RelUrl = if ($BaseUrl) { $BaseUrl.TrimEnd('/') + "/" + $ZipName } else { $ZipName }

    $Manifest = [ordered]@{
        version     = $Version
        releasedAt  = (Get-Date).ToString("yyyy-MM-dd")
        notes       = $Notes
        url         = $RelUrl
        sha256      = $Hash
        size        = $Size
        executable  = $Executable
    }
    # Без BOM: строгие JSON-парсеры не любят BOM в начале файла.
    $ManifestJson = $Manifest | ConvertTo-Json -Depth 4
    [System.IO.File]::WriteAllText($ManifestPath, $ManifestJson, (New-Object System.Text.UTF8Encoding($false)))

    Write-Host ""
    Write-Host "Архив:    $ZipPath"
    Write-Host ("Размер:   {0:N1} МБ" -f ($Size / 1MB))
    Write-Host "SHA-256:  $Hash"
    Write-Host "Манифест: $ManifestPath"
    if (-not $BaseUrl) {
        Write-Host ""
        Write-Host "Внимание: BaseUrl не указан, url в манифесте относительный. Для публикации задайте -BaseUrl."
    }
}
finally {
    if (Test-Path $Stage) { Remove-Item $Stage -Recurse -Force -ErrorAction SilentlyContinue }
}
