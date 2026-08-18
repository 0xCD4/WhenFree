param(
    [string]$Configuration = "Release",
    [string]$DotNet = "dotnet"
)

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$publish = Join-Path $repo "artifacts\publish"
$packages = Join-Path $repo "artifacts\packages"

& $DotNet test (Join-Path $repo "WhenFree.sln") -c $Configuration
if ($LASTEXITCODE -ne 0) { throw "Tests failed." }

& $DotNet publish (Join-Path $repo "src\WhenFree.App\WhenFree.App.csproj") -c $Configuration -r win-x64 --self-contained true -p:Platform=x64 -o $publish
if ($LASTEXITCODE -ne 0) { throw "Publish failed." }

# The WinUI custom output target does not copy the app PRI in Windows App SDK 2.3.
# XAML cannot load without it, so copy the newest generated PRI explicitly.
$appPri = Get-ChildItem (Join-Path $repo "src\WhenFree.App\bin\x64\$Configuration") -Filter "WhenFree.App.pri" -Recurse |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (-not $appPri) { throw "WhenFree.App.pri was not generated." }
Copy-Item -LiteralPath $appPri.FullName -Destination (Join-Path $publish "WhenFree.App.pri") -Force

New-Item -ItemType Directory -Path $packages -Force | Out-Null
$zip = Join-Path $packages "WhenFree-win-x64.zip"
Compress-Archive -Path (Join-Path $publish "*") -DestinationPath $zip -Force

& $DotNet build (Join-Path $repo "installer\WhenFree.Installer.wixproj") -c $Configuration -p:PublishDir="$publish\"
if ($LASTEXITCODE -ne 0) { throw "MSI build failed." }
Copy-Item -LiteralPath (Join-Path $repo "installer\bin\x64\$Configuration\WhenFree.Installer.msi") -Destination (Join-Path $packages "WhenFree-Setup.msi") -Force

Write-Host "Created:"
Write-Host "  $zip"
Write-Host "  $(Join-Path $packages 'WhenFree-Setup.msi')"
