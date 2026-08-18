param([switch]$NoStartup)

$ErrorActionPreference = "Stop"
$source = Join-Path (Split-Path -Parent $PSScriptRoot) "artifacts\publish"
if (-not (Test-Path (Join-Path $source "WhenFree.App.exe"))) {
    throw "Published build not found. Run .\build\package.ps1 first."
}

$target = Join-Path $env:LOCALAPPDATA "Programs\WhenFree"
New-Item -ItemType Directory -Path $target -Force | Out-Null
Copy-Item -Path (Join-Path $source "*") -Destination $target -Recurse -Force
$exe = Join-Path $target "WhenFree.App.exe"

$commandStore = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell"
$commands = @(
    @{ Id = "WhenFree.Delete"; Label = "Delete when free"; Args = '--enqueue delete "%1"' },
    @{ Id = "WhenFree.Move"; Label = "Move when free..."; Args = '--pick-move "%1"' },
    @{ Id = "WhenFree.Rename"; Label = "Rename when free..."; Args = '--pick-rename "%1"' }
)
foreach ($entry in $commands) {
    $key = Join-Path $commandStore $entry.Id
    New-Item -Path (Join-Path $key "command") -Force | Out-Null
    Set-ItemProperty -Path $key -Name "MUIVerb" -Value $entry.Label
    Set-ItemProperty -Path $key -Name "Icon" -Value $exe
    Set-Item -Path (Join-Path $key "command") -Value ('"{0}" {1}' -f $exe, $entry.Args)
}

foreach ($class in @("*", "Directory")) {
    $menu = "HKCU:\Software\Classes\$class\shell\WhenFree"
    New-Item -Path $menu -Force | Out-Null
    Set-ItemProperty -Path $menu -Name "MUIVerb" -Value "WhenFree"
    Set-ItemProperty -Path $menu -Name "Icon" -Value $exe
    Set-ItemProperty -Path $menu -Name "SubCommands" -Value "WhenFree.Delete;WhenFree.Move;WhenFree.Rename"
}

if (-not $NoStartup) {
    $run = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
    Set-ItemProperty -Path $run -Name "WhenFree" -Value ('"{0}" --background' -f $exe)
}

Start-Process -FilePath $exe
Write-Host "WhenFree installed to $target"
