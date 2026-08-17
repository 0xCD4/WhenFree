# Builds WhenFree and installs it for the current user (no admin rights needed).
#   .\install.ps1            install + context menu
#   .\install.ps1 -Startup   also start with Windows
param([switch]$Startup)

$ErrorActionPreference = "Stop"
$target = Join-Path $env:LOCALAPPDATA "Programs\WhenFree"
$exe = Join-Path $target "WhenFree.exe"

# WhenFree is framework-dependent (keeps it ~1 MB) and needs the .NET 8 runtime.
# If dotnet is only installed per-user (e.g. via dotnet-install.ps1), make sure
# this script and Explorer-launched processes can find it.
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    $userDotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet"
    if (Test-Path (Join-Path $userDotnet "dotnet.exe")) {
        $env:PATH = "$userDotnet;$env:PATH"
    } else {
        throw "The .NET 8 SDK is required to build. Install it from https://dotnet.microsoft.com/download/dotnet/8.0"
    }
}
if (-not (Test-Path "C:\Program Files\dotnet\dotnet.exe")) {
    $userDotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet"
    if (Test-Path (Join-Path $userDotnet "dotnet.exe")) {
        # Explorer picks this up via the WM_SETTINGCHANGE broadcast, so
        # context-menu launches find the user-local runtime.
        [Environment]::SetEnvironmentVariable("DOTNET_ROOT", $userDotnet, "User")
        $env:DOTNET_ROOT = $userDotnet
        Write-Host "Set user-level DOTNET_ROOT to $userDotnet"
    }
}

# Stop a running instance so the exe can be replaced.
Get-Process WhenFree -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 500

Write-Host "Building WhenFree..."
dotnet publish (Join-Path $PSScriptRoot "..\src\WhenFree.App\WhenFree.App.csproj") `
    -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o $target
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed" }

& $exe install-menu
if ($Startup) { & $exe enable-startup }

Start-Process $exe
Write-Host ""
Write-Host "WhenFree installed to $target"
Write-Host "Right-click a file or folder -> WhenFree (on Windows 11: 'Show more options')."
