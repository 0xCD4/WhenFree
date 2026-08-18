param([Parameter(Mandatory)][string]$Path)
$stream = [IO.File]::Open($Path, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
try {
    while ($true) { Start-Sleep -Seconds 1 }
}
finally {
    $stream.Dispose()
}
