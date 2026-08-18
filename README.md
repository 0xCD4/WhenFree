# WhenFree

WhenFree is a small, fully local Windows utility that finishes a file operation after Windows naturally releases the file or folder.

![WhenFree live demo](docs/demo.gif)

![WhenFree application screenshot](docs/whenfree-linkedin-screenshot.jpg)

## Download

The current public release is [WhenFree v2.0.0](https://github.com/0xCD4/WhenFree/releases/tag/v2.0.0):

- [Windows installer](https://github.com/0xCD4/WhenFree/releases/download/v2.0.0/WhenFree-2.0.0-Setup.msi)
- [Portable self-contained ZIP](https://github.com/0xCD4/WhenFree/releases/download/v2.0.0/WhenFree-2.0.0-win-x64.zip)

I built this because Windows refuses an otherwise valid delete, move, or rename when another process briefly owns a handle. WhenFree keeps the user's original intent locally, waits without force-unlocking anything, and finishes the operation after the resource becomes available. There is no account, cloud service, telemetry, or AI dependency.

```text
Right-click → WhenFree → Delete when free

Do it once. We'll finish it later.
```

It never closes handles, kills processes, uploads data, creates an account, or uses telemetry.

## Included in this release

- Delete to the Windows Recycle Bin when free
- Move when free, without overwriting an existing destination
- Rename when free, without overwriting an existing destination
- Persistent JSON queue under `%LOCALAPPDATA%\WhenFree\queue`
- Explicit retryable/permanent error classification
- Low-frequency background worker with exponential backoff
- Windows 11 dark WinUI 3 interface with All, Waiting, Completed, and Failed filters
- Retry, cancel, remove-history, and open-folder actions
- Native Win32 system tray menu
- Windows App SDK local notifications
- Classic Explorer context menu for files and folders
- Start-with-Windows, notification, tray, interval, and retry-time settings
- Bounded local log (256 KB plus one rollover file)
- Single-instance activation: Explorer commands are handed to the existing tray process

## Requirements

- Windows 10 version 1809 or newer, or Windows 11
- x64 processor
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) only when building from source

The published app is self-contained. End users do not need a separate .NET or Windows App SDK runtime.

## Quick install

The ready-to-install artifacts are in `artifacts\packages`:

```powershell
msiexec /i .\artifacts\packages\WhenFree-Setup.msi
```

The MSI installs to `%ProgramFiles%\WhenFree`, registers the Explorer commands for the machine, and adds the current user's startup entry. Administrator approval is required because Explorer integration is registered machine-wide.

For a no-admin, current-user install instead:

```powershell
.\install\install.ps1
```

That installer uses `%LOCALAPPDATA%\Programs\WhenFree` and HKCU registry keys. Pass `-NoStartup` to omit the startup entry.

On Windows 11, classic commands are under **Show more options** (or Shift+F10):

```text
WhenFree
├── Delete when free
├── Move when free...
└── Rename when free...
```

## Uninstall

Uninstall the MSI from Windows Settings, or run:

```powershell
msiexec /x .\artifacts\packages\WhenFree-Setup.msi
```

For the current-user PowerShell install:

```powershell
.\install\uninstall.ps1
.\install\uninstall.ps1 -RemoveData  # also removes queue, settings, and logs
```

Uninstall keeps `%LOCALAPPDATA%\WhenFree` data by default so history is not silently destroyed.

## Build and package

```powershell
dotnet build .\WhenFree.sln -c Release
dotnet test .\WhenFree.sln -c Release
.\build\package.ps1
.\build\make-demo-gif.ps1
```

`package.ps1` runs tests, publishes the self-contained x64 app, copies the WinUI application PRI required at runtime, creates a portable ZIP, and builds the WiX MSI.

Outputs:

```text
artifacts\publish\WhenFree.App.exe
artifacts\packages\WhenFree-win-x64.zip
artifacts\packages\WhenFree-Setup.msi
artifacts\packages\WhenFree-2.0.0-win-x64.zip
artifacts\packages\WhenFree-2.0.0-Setup.msi
```

## Testing

Unit/integration tests cover queue persistence and restart, delete/move/rename, deterministic exclusive locking, source disappearance, destination conflicts, cancellation, retry policy, and permanent/retryable error codes.

```powershell
dotnet test .\WhenFree.sln -c Release
```

The reproducible end-to-end lock test requires a running published WhenFree instance:

```powershell
.\artifacts\publish\WhenFree.App.exe --background
.\tests\acceptance-lock.ps1 -Exe (Resolve-Path .\artifacts\publish\WhenFree.App.exe)
```

It holds each source with `FileShare.None`, verifies the persisted `Waiting` state, releases the lock, then verifies `Completed` and the real filesystem result for delete, move, and rename. The script prints its isolated temporary root; clean it with:

```powershell
.\tests\acceptance-lock.ps1 -CleanupRoot '<printed TestRoot>'
```

## Architecture

```text
WhenFree.App
  WinUI UI, tray, notifications, settings, startup, Explorer command activation

WhenFree.Core
  Models, atomic JSON persistence, filesystem operations, classifier,
  retry policy, processor, bounded logging

WhenFree.Core.Tests
  Unit and real-filesystem tests with reproducible locks

installer
  WiX 5 machine-wide MSI
```

Each queued operation is one atomically replaced JSON file. This avoids a database dependency while keeping crash recovery simple. The worker wakes at the configured interval or immediately for an in-process queue change. Repeated temporary failures back off up to five minutes; permanent errors fail once and notify the user.

Deletes use silent `SHFileOperation` with `FOF_ALLOWUNDO`, so successful V1 deletes go to the Recycle Bin. Move and rename use Windows filesystem primitives and never overwrite.

## Local data

| Data | Location |
| --- | --- |
| Queue/history | `%LOCALAPPDATA%\WhenFree\queue\*.json` |
| Settings | `%LOCALAPPDATA%\WhenFree\settings.json` |
| Log | `%LOCALAPPDATA%\WhenFree\logs\whenfree.log` |
| Activation handoff | `%LOCALAPPDATA%\WhenFree\activation-inbox` |

Logs contain operation ID, type, timestamp, attempt, result, and error code. File contents are never logged.

## Known limitations

- Windows 11 shows the reliable classic Explorer integration under **Show more options**, not the compact modern menu.
- Cross-volume directory moves are not emulated as copy-and-delete; Windows reports them as a permanent failure.
- V1 has no automatic destination conflict resolution and never overwrites.
- The unsigned MSI may show a Windows publisher warning until it is code-signed for distribution.
- Notification click opens WhenFree, but V1 does not scroll to or highlight the exact operation.
- The generated yellow-folder/clock icon is a replaceable placeholder in `src\WhenFree.App\Assets`.
