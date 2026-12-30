#Requires -Version 5.1
<#
.SYNOPSIS
  Публикует релиз на GitHub: упаковывает игру, создаёт release v<Version> и загружает в него
  NeonArena-<Version>.zip и manifest.json через GitHub REST API.

.DESCRIPTION
  Токен берётся из переменной окружения GITHUB_TOKEN, либо из gh CLI, либо из сохранённых
  git-кред (git credential fill). Ничего выводить в лог токен не пытается.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File Launcher\scripts\publish-release.ps1 -Version 1.2.0 -Notes "Что нового"
  powershell -ExecutionPolicy Bypass -File Launcher\scripts\publish-release.ps1 -Version 1.2.0 -NotesFile notes.md -ExtraAssets "Release\NeonLauncher.zip"
#>
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Notes = "",
    [string]$NotesFile = "",
    [string]$Repo = "kirito2626/neon-arena",
    [string[]]$ExtraAssets = @(),
    [switch]$NoPack,
    [switch]$Draft,
    [switch]$Prerelease
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

function Get-GitHubToken {
    if ($env:GITHUB_TOKEN -and $env:GITHUB_TOKEN.Trim()) { return $env:GITHUB_TOKEN.Trim() }
    $gh = Get-Command gh -ErrorAction SilentlyContinue
    if ($gh) {
        try { $t = (& gh auth token 2>$null); if ($LASTEXITCODE -eq 0 -and $t) { return $t.Trim() } } catch { }
    }
    $env:GIT_TERMINAL_PROMPT = "0"
    $out = "protocol=https`nhost=github.com`n`n" | git credential fill 2>$null
    foreach ($l in $out) {
        $s = "$l"
        if ($s -match '^password=(.+)$') { return $Matches[1].Trim() }
    }
    throw "Не удалось получить GitHub-токен. Задайте переменную окружения GITHUB_TOKEN (права repo)."
}

$Token = Get-GitHubToken
$Headers = @{
    Authorization = "Bearer $Token"
    "User-Agent"  = "NeonArenaPublisher"
    Accept        = "application/vnd.github+json"
}
$Api = "https://api.github.com/repos/$Repo"

$Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$OutDir = Join-Path $Root "Release"
$Pack = Join-Path $PSScriptRoot "pack-release.ps1"
$Tag = "v$Version"

# Проверяем репозиторий и токен.
try { $repoInfo = Invoke-RestMethod -Uri $Api -Headers $Headers -TimeoutSec 20 }
catch { throw "Репозиторий $Repo недоступен или токен недействителен: $($_.Exception.Message)" }
Write-Host "Репозиторий: $($repoInfo.full_name)  public=$(-not $repoInfo.private)"

if (-not $NoPack) {
    $packArgs = @{ Version = $Version; BaseUrl = "https://github.com/$Repo/releases/download/$Tag/" }
    if ($Notes) { $packArgs.Notes = $Notes }
    if ($NotesFile) { $packArgs.NotesFile = $NotesFile }
    & $Pack @packArgs
    if ($LASTEXITCODE -ne 0 -and $null -ne $LASTEXITCODE) { throw "Ошибка упаковки релиза" }
}
if ($NotesFile -and (Test-Path $NotesFile)) { $Notes = Get-Content -Raw -Encoding UTF8 $NotesFile }

$Zip = Join-Path $OutDir "NeonArena-$Version.zip"
$Manifest = Join-Path $OutDir "manifest.json"
if (-not (Test-Path $Zip)) { throw "Не найден архив $Zip" }
if (-not (Test-Path $Manifest)) { throw "Не найден манифест $Manifest" }

# Если релиз с этим тегом уже есть — удаляем его и создаём заново.
try {
    $existing = Invoke-RestMethod -Uri "$Api/releases/tags/$Tag" -Headers $Headers -TimeoutSec 20
    Write-Host "Релиз $Tag уже существует (id=$($existing.id)) — заменяю."
    Invoke-RestMethod -Uri "$Api/releases/$($existing.id)" -Method Delete -Headers $Headers -TimeoutSec 20 | Out-Null
} catch {
    $code = $null
    try { $code = $_.Exception.Response.StatusCode.value__ } catch { }
    if ($code -ne 404) { Write-Host "Проверка существующего релиза: $($_.Exception.Message)" }
}

$body = @{
    tag_name   = $Tag
    name       = "Неоновая Арена $Version"
    body       = $(if ($Notes) { $Notes } else { "Релиз $Version" })
    draft      = [bool]$Draft
    prerelease = [bool]$Prerelease
} | ConvertTo-Json -Compress
# Отправляем тело строго в UTF-8, иначе кириллица в описании релиза превращается в кракозябры.
$bodyBytes = [System.Text.Encoding]::UTF8.GetBytes($body)

$rel = Invoke-RestMethod -Uri "$Api/releases" -Method Post -Headers $Headers -Body $bodyBytes -ContentType "application/json; charset=utf-8" -TimeoutSec 30
Write-Host "Создан релиз: $($rel.html_url)  id=$($rel.id)"

function Upload-Asset($releaseId, $path) {
    $name = Split-Path -Leaf $path
    $size = (Get-Item $path).Length
    $uploadUrl = "https://uploads.github.com/repos/$Repo/releases/$releaseId/assets?name=" + [Uri]::EscapeDataString($name)
    $upHeaders = @{
        Authorization = "Bearer $Token"
        "User-Agent"  = "NeonArenaPublisher"
        Accept        = "application/vnd.github+json"
    }
    Write-Host ("  загрузка {0} ({1:N1} МБ)…" -f $name, ($size / 1MB))
    $res = Invoke-RestMethod -Uri $uploadUrl -Method Post -Headers $upHeaders -InFile $path -ContentType "application/octet-stream" -TimeoutSec 900
    Write-Host ("  загружено: {0} ({1} байт)" -f $res.name, $res.size)
}

$assets = @($Zip, $Manifest)
foreach ($a in $ExtraAssets) { if (Test-Path $a) { $assets += (Resolve-Path $a).Path } else { Write-Warning "Доп. файл не найден: $a" } }
foreach ($a in $assets) { Upload-Asset $rel.id $a }

# Финальная проверка: манифест должен быть доступен по постоянному адресу latest.
$LatestUrl = "https://github.com/$Repo/releases/latest/download/manifest.json"
Write-Host ""
Write-Host "Опубликовано: https://github.com/$Repo/releases/tag/$Tag"
Write-Host "Постоянный адрес манифеста: $LatestUrl"
try {
    $m = Invoke-RestMethod -Uri $LatestUrl -Headers @{ "User-Agent" = "NeonArenaPublisher" } -TimeoutSec 30
    Write-Host "Проверка: latest manifest version=$($m.version) url=$($m.url)"
}
catch { Write-Warning "Не удалось проверить latest-манифест сразу после публикации: $($_.Exception.Message)" }
Write-Host ""
Write-Host "Чтобы лаунчер у игроков подхватил обновление, пересоберите дистрибутив:"
Write-Host "  powershell -ExecutionPolicy Bypass -File Launcher\scripts\pack-launcher.ps1 -ManifestUrl `"$LatestUrl`""
