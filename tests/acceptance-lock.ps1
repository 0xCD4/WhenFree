param(
    [string]$Exe,
    [int]$TimeoutSeconds = 20,
    [string]$CleanupRoot
)

$ErrorActionPreference = "Stop"
$queue = Join-Path $env:LOCALAPPDATA "WhenFree\queue"
$allowedPrefix = Join-Path ([IO.Path]::GetTempPath()) "WhenFreeAcceptance-"

if ($CleanupRoot) {
    $resolvedCleanup = [IO.Path]::GetFullPath($CleanupRoot)
    if (-not $resolvedCleanup.StartsWith($allowedPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing unexpected cleanup path: $resolvedCleanup"
    }
    foreach ($file in Get-ChildItem $queue -Filter "*.json" -ErrorAction SilentlyContinue) {
        try {
            $job = Get-Content -Raw -LiteralPath $file.FullName | ConvertFrom-Json
            if ($job.source.StartsWith($resolvedCleanup, [StringComparison]::OrdinalIgnoreCase)) {
                [IO.File]::Delete($file.FullName)
            }
        } catch { }
    }
    foreach ($file in Get-ChildItem -LiteralPath $resolvedCleanup -File -ErrorAction SilentlyContinue) { [IO.File]::Delete($file.FullName) }
    [IO.Directory]::Delete($resolvedCleanup, $false)
    Write-Host "Removed acceptance artifacts from $resolvedCleanup"
    exit 0
}

if (-not $Exe) { throw "-Exe is required unless -CleanupRoot is used." }
$testRoot = Join-Path ([IO.Path]::GetTempPath()) ("WhenFreeAcceptance-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $testRoot | Out-Null

function Start-WhenFree([string[]]$Arguments) {
    $startInfo = [Diagnostics.ProcessStartInfo]::new($Exe)
    $startInfo.UseShellExecute = $false
    foreach ($argument in $Arguments) { $startInfo.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($startInfo)
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw "WhenFree command exited with $($process.ExitCode)." }
}

function Find-Job([string]$Source) {
    foreach ($file in Get-ChildItem $queue -Filter "*.json" -ErrorAction SilentlyContinue) {
        try {
            $job = Get-Content -Raw -LiteralPath $file.FullName | ConvertFrom-Json
            if ($job.source -eq $Source) { return [pscustomobject]@{ File = $file.FullName; Job = $job } }
        } catch { }
    }
}

function Wait-Until([scriptblock]$Condition, [string]$Label) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    do {
        $value = & $Condition
        if ($value) { return $value }
        Start-Sleep -Milliseconds 250
    } while ((Get-Date) -lt $deadline)
    throw "Timed out waiting for $Label."
}

function Test-LockedOperation([string]$Type, [string]$Source, [string]$Destination) {
    [IO.File]::WriteAllText($Source, $Type)
    $lock = [IO.File]::Open($Source, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
    try {
        $arguments = @("--enqueue", $Type, $Source)
        if ($Destination) { $arguments += $Destination }
        Start-WhenFree $arguments
        $waiting = Wait-Until {
            $found = Find-Job $Source
            if ($found.Job.status -eq "Waiting" -and $found.Job.attemptCount -ge 1) { $found }
        } "$Type waiting state"
    }
    finally { $lock.Dispose() }

    $completed = Wait-Until {
        $found = Find-Job $Source
        $destinationOkay = if ($Type -eq "delete") { -not (Test-Path -LiteralPath $Source) } else { Test-Path -LiteralPath $Destination }
        if ($destinationOkay -and $found.Job.status -eq "Completed") { $found }
    } "$Type completion"

    [pscustomobject]@{
        Operation = $Type
        WaitingAttempts = $waiting.Job.attemptCount
        FinalStatus = $completed.Job.status
        JobFile = $completed.File
    }
}

$deleteSource = Join-Path $testRoot "locked-delete.txt"
$moveSource = Join-Path $testRoot "locked-move.txt"
$moveDestination = Join-Path $testRoot "moved.txt"
$renameSource = Join-Path $testRoot "locked-rename.txt"
$renameDestination = Join-Path $testRoot "renamed.txt"

$results = @(
    Test-LockedOperation "delete" $deleteSource ""
    Test-LockedOperation "move" $moveSource $moveDestination
    Test-LockedOperation "rename" $renameSource $renameDestination
)

[pscustomobject]@{ TestRoot = $testRoot; Results = $results } | ConvertTo-Json -Depth 4
