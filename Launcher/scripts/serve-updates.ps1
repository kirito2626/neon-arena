#Requires -Version 5.1
<#
.SYNOPSIS
  Локальный сервер обновлений для проверки лаунчера: раздаёт папку Release по HTTP.
  Запустите в отдельном окне, затем проверьте http://127.0.0.1:8765/manifest.json в браузере.
#>
param(
    [int]$Port = 8765,
    [string]$Dir = ""
)

$ErrorActionPreference = "Stop"
if (-not $Dir) { $Dir = Join-Path (Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))) "Release" }
if (-not (Test-Path $Dir)) { throw "Папка $Dir не найдена. Сначала упакуйте релиз (pack-release.ps1)." }

$Prefix = "http://127.0.0.1:$Port/"
Write-Host "Сервер обновлений: $Prefix  (папка $Dir)"
Write-Host "Остановить: Ctrl+C"
$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add($Prefix)
$listener.Start()
try {
    while ($listener.IsListening) {
        $ctx = $listener.GetContext()
        try {
            $rel = [Uri]::UnescapeDataString($ctx.Request.Url.AbsolutePath.TrimStart('/'))
            if ([string]::IsNullOrEmpty($rel)) { $rel = "manifest.json" }
            $file = Join-Path $Dir $rel
            $full = [System.IO.Path]::GetFullPath($file)
            $dirFull = [System.IO.Path]::GetFullPath($Dir)
            if (-not $full.StartsWith($dirFull, [System.StringComparison]::OrdinalIgnoreCase) -or -not (Test-Path $full -PathType Leaf)) {
                $ctx.Response.StatusCode = 404
                $bytes = [Text.Encoding]::UTF8.GetBytes("not found")
                $ctx.Response.OutputStream.Write($bytes, 0, $bytes.Length)
                Write-Host "404 $rel"
            }
            else {
                $ctx.Response.ContentType = if ($full.EndsWith(".json")) { "application/json; charset=utf-8" } else { "application/zip" }
                $ctx.Response.ContentLength64 = (Get-Item $full).Length
                $fs = [System.IO.File]::OpenRead($full)
                try { $fs.CopyTo($ctx.Response.OutputStream) } finally { $fs.Close() }
                Write-Host "200 $rel ($([math]::Round((Get-Item $full).Length / 1MB, 1)) МБ)"
            }
        }
        catch { Write-Host "ERROR $($_.Exception.Message)" }
        finally { try { $ctx.Response.OutputStream.Close() } catch { } }
    }
}
finally { $listener.Stop(); $listener.Close() }
