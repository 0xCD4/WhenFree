param([switch]$RemoveData)

$ErrorActionPreference = "Stop"
$target = Join-Path $env:LOCALAPPDATA "Programs\WhenFree"
Get-Process "WhenFree.App" -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path.StartsWith($target, [StringComparison]::OrdinalIgnoreCase) } |
    Stop-Process -Force

Remove-Item "HKCU:\Software\Classes\*\shell\WhenFree" -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item "HKCU:\Software\Classes\Directory\shell\WhenFree" -Recurse -Force -ErrorAction SilentlyContinue
foreach ($id in @("WhenFree.Delete", "WhenFree.Move", "WhenFree.Rename")) {
    Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\CommandStore\shell\$id" -Recurse -Force -ErrorAction SilentlyContinue
}
Remove-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" -Name "WhenFree" -ErrorAction SilentlyContinue

if (Test-Path -LiteralPath $target) {
    $resolved = (Resolve-Path -LiteralPath $target).Path
    $expected = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA "Programs\WhenFree"))
    if (-not $resolved.Equals($expected, [StringComparison]::OrdinalIgnoreCase)) { throw "Unexpected install path: $resolved" }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}

if ($RemoveData) {
    $data = Join-Path $env:LOCALAPPDATA "WhenFree"
    if (Test-Path -LiteralPath $data) {
        $resolvedData = (Resolve-Path -LiteralPath $data).Path
        $expectedData = [IO.Path]::GetFullPath($data)
        if (-not $resolvedData.Equals($expectedData, [StringComparison]::OrdinalIgnoreCase)) { throw "Unexpected data path: $resolvedData" }
        Remove-Item -LiteralPath $resolvedData -Recurse -Force
    }
}

Write-Host "WhenFree uninstalled. Local queue/logs were $($(if ($RemoveData) {'removed'} else {'kept'}))."
