#Requires -Version 5.1
<#
.SYNOPSIS
  Собирает NeonLauncher.exe (WinForms) и neon-launcher-cli.exe (консоль) из исходников Launcher\src.
#>
param(
    [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"

$LauncherDir = Split-Path -Parent $PSScriptRoot
$SrcDir = Join-Path $LauncherDir "src"
if (-not $OutDir) { $OutDir = Join-Path $LauncherDir "bin" }

$Csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $Csc)) { throw "Не найден компилятор C#: $Csc" }

New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$OutFull = (Resolve-Path $OutDir).Path

$Core = @(
    ('"' + (Join-Path $SrcDir "LauncherCore.cs") + '"'),
    ('"' + (Join-Path $SrcDir "CliRunner.cs") + '"')
) -join " "

$GuiOut = Join-Path $OutFull "NeonLauncher.exe"
$Gui = @(
    ('"' + (Join-Path $SrcDir "Program.cs") + '"'),
    ('"' + (Join-Path $SrcDir "LauncherForm.cs") + '"')
) -join " "
$Icon = Join-Path $LauncherDir "neon.ico"

$GuiCmd = "`"$Csc`" /nologo /optimize+ /target:winexe /platform:anycpu /out:`"$GuiOut`" /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /win32icon:`"$Icon`" $Core $Gui"
Write-Host "Компиляция GUI-лаунчера…"
cmd /c $GuiCmd
if ($LASTEXITCODE -ne 0) { throw "Ошибка компиляции GUI-лаунчера (код $LASTEXITCODE)" }

$CliOut = Join-Path $OutFull "neon-launcher-cli.exe"
$CliCmd = "`"$Csc`" /nologo /optimize+ /target:exe /platform:anycpu /define:CONSOLE /out:`"$CliOut`" /reference:System.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll $Core `"$(Join-Path $SrcDir 'Program.cs')`""
Write-Host "Компиляция консольного лаунчера…"
cmd /c $CliCmd
if ($LASTEXITCODE -ne 0) { throw "Ошибка компиляции консольного лаунчера (код $LASTEXITCODE)" }

$ConfigPath = Join-Path $OutFull "launcher.config.json"
$DefaultManifest = "https://github.com/kirito2626/neon-arena/releases/latest/download/manifest.json"
[ordered]@{ manifestUrl = $DefaultManifest; gameArgs = "" } | ConvertTo-Json | Set-Content -Path $ConfigPath -Encoding UTF8

Write-Host ""
Write-Host "Собрано в $OutFull"
Get-ChildItem $OutFull -File | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
