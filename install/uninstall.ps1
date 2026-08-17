# Removes WhenFree for the current user.
#   .\uninstall.ps1              keep queue/logs
#   .\uninstall.ps1 -RemoveData  also delete %LOCALAPPDATA%\WhenFree (queue + logs)
param([switch]$RemoveData)

$ErrorActionPreference = "Stop"
$target = Join-Path $env:LOCALAPPDATA "Programs\WhenFree"
$exe = Join-Path $target "WhenFree.exe"

if (Test-Path $exe) {
    & $exe uninstall-menu
    & $exe disable-startup
}

Get-Process WhenFree -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

if (Test-Path $target) { Remove-Item -Recurse -Force $target }
if ($RemoveData) {
    $data = Join-Path $env:LOCALAPPDATA "WhenFree"
    if (Test-Path $data) { Remove-Item -Recurse -Force $data }
}

Write-Host "WhenFree uninstalled."
