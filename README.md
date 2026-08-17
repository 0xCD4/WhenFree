# WhenFree

A tiny Windows utility that finishes file operations Windows can't complete right now.

When you try to delete, move, or rename a file that is locked by another process, Windows
just refuses. WhenFree remembers what you asked for and quietly completes it the moment
the lock disappears.

**You ask once. WhenFree finishes it later.**

```
Right click → WhenFree → Delete when free

Done.
```

## How it works

```
Explorer context menu ("WhenFree" submenu)
        ↓
Operation queue  (one JSON file per job)
        ↓
Persistent local storage  (%LOCALAPPDATA%\WhenFree\queue)
        ↓
Background retry worker  (tray app, sleeps until the next attempt is due)
        ↓
Windows filesystem
```

- The context-menu command writes a small job file and wakes the background tray app
  (starting it if needed), then exits.
- The worker retries with exponential backoff (2 s → 4 s → 8 s → … capped at 60 s).
  Between attempts it sleeps; with an empty queue it sleeps indefinitely. Idle CPU is
  effectively zero.
- Jobs are plain JSON files, so the queue survives reboots. Unfinished jobs resume the
  next time WhenFree starts.
- A native notification appears when an operation succeeds or permanently fails.
- WhenFree **never** kills processes or force-closes handles. It only waits.

A queued job looks like:

```json
{
  "id": "0b6cf6f5-…",
  "operation": "delete",
  "source": "C:\\Downloads\\test.zip",
  "destination": null,
  "createdAt": "2026-08-17T21:14:59+03:00",
  "attemptCount": 3,
  "nextAttemptAt": "2026-08-17T21:15:13+03:00",
  "status": "waiting",
  "lastError": "in use by another process"
}
```

## The window (optional)

WhenFree also has a small window — open it by double-clicking the tray icon, choosing
**Open WhenFree** from the tray menu, or just launching `WhenFree.exe` again:

- **Three drop zones** at the top: drag files or folders onto *Delete when free*,
  *Move when free…*, or *Rename when free…* — same effect as the context menu.
- **Pending operations list** below, live-updating: what is queued, why it is waiting,
  how many tries so far, and when the next attempt happens.
- **Cancel selected** removes a queued operation before it runs.

Closing the window just hides it; the tray app keeps working. Autostart and
context-menu launches use a `background` argument, so no window ever pops up on its own.

## Operations (V1)

| Menu entry            | What it does                                              |
| --------------------- | --------------------------------------------------------- |
| Delete when free      | Deletes the file/folder once nothing holds it             |
| Move when free...     | Asks for a target folder, moves once free                 |
| Rename when free...   | Asks for a new name, renames once free                    |

## Retryable vs. permanent errors

Only errors that are *likely temporary* are retried:

| Condition                                            | Decision            |
| ---------------------------------------------------- | ------------------- |
| Sharing violation / lock violation (file in use)     | retry with backoff  |
| `ERROR_USER_MAPPED_FILE` (memory-mapped file)        | retry with backoff  |
| Folder transiently "not empty" during recursive delete | retry with backoff |
| Access denied **while the file is exclusively locked** (e.g. a running .exe) | retry with backoff |
| Access denied by permissions / read-only attribute   | fail immediately    |
| Source no longer exists (delete)                     | job removed — goal already met |
| Source no longer exists (move/rename)                | fail immediately    |
| Destination already exists                           | fail immediately — never overwrites |
| Destination folder missing / invalid path            | fail immediately    |
| Folder move across drives                            | fail immediately (V1 limitation) |
| Still locked after 7 days                            | give up, notify     |

Access denied is ambiguous on Windows (a running program also reports it), so WhenFree
probes the file with a harmless exclusive-open attempt to tell "in use" apart from a
real permission problem.

## Project structure

```
whenfree/
├── src/
│   ├── WhenFree.Core/          Queue, retry policy, error classification, worker logic
│   │   ├── Models/             QueuedJob + enums
│   │   ├── Queue/              JsonQueueStore (one JSON file per job, atomic writes)
│   │   ├── Worker/             JobProcessor, RetryPolicy, ErrorClassifier
│   │   ├── FileSystem/         IFileOperations abstraction + real implementation
│   │   └── Logging/            MiniLog (256 KB cap, one rollover file)
│   └── WhenFree.App/           Tray app, MainForm (drop zones + queue view), worker host,
│                               Explorer/registry integration
├── tests/
│   └── WhenFree.Core.Tests/    xunit tests for queue, retry, and classification logic
├── install/
│   ├── install.ps1             Build + install for the current user
│   └── uninstall.ps1           Remove everything
└── WhenFree.sln
```

## Requirements

- Windows 10 or 11
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) to build
  (the installed app only needs the .NET 8 Desktop Runtime)

## Build

```powershell
dotnet build -c Release
dotnet test -c Release
```

## Install

From a PowerShell prompt in the repository root:

```powershell
.\install\install.ps1            # install + Explorer context menu
.\install\install.ps1 -Startup   # …and start with Windows
```

This publishes a single ~1 MB framework-dependent exe to
`%LOCALAPPDATA%\Programs\WhenFree`, registers the context menu under **HKCU** (no admin
rights needed), and starts the tray app. "Start with Windows" can also be toggled from
the tray icon's menu at any time.

> **Windows 11 note:** the entries appear under **Show more options** (Shift+F10 or
> right-click → Show more options), since classic context-menu entries are one level
> deep on Windows 11.

## Uninstall

```powershell
.\install\uninstall.ps1              # keep queue/logs
.\install\uninstall.ps1 -RemoveData  # remove everything
```

## Where things live

| What            | Where                                          |
| --------------- | ---------------------------------------------- |
| Program         | `%LOCALAPPDATA%\Programs\WhenFree`             |
| Queued jobs     | `%LOCALAPPDATA%\WhenFree\queue\*.json`         |
| Log (≤ 256 KB)  | `%LOCALAPPDATA%\WhenFree\logs\whenfree.log`    |
| Context menu    | `HKCU\Software\Classes\*\shell\WhenFree` and `…\Directory\shell\WhenFree` |
| Startup entry   | `HKCU\…\CurrentVersion\Run\WhenFree` (only if enabled) |

No account, no cloud, no telemetry. Everything is local.

## Design notes / V1 limitations

- Deletes are direct (not Recycle Bin) so errors classify cleanly; treat
  "Delete when free" as a real delete.
- Folder moves across drives are rejected rather than emulated with copy+delete.
- WhenFree receives operations through its own context-menu entries; it does not
  intercept the standard Explorer Delete command.
- Duplicate requests for the same operation on the same path are ignored.
