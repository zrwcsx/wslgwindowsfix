# WSLg Cursor Fix
While using it one day, I noticed that moving the window could probably fixes this WSLg high-DPI cursor misalignment issue —though it isn't elegant and can still trigger false positives from antivirus and anticheat.

Run at **High** integrity level — Windows UIPI blocks keyboard/mouse input injection from Medium-integrity processes.

Matching: the window's process is `msrdc` and its parent process is `wslhost`; no install path or title matching.

## Contents
- `WslgCursorFix.cs` — Main source
- `WslgCursorFix.manifest` — UAC elevation manifest
- `build.ps1` — .NET Framework 4.x build script
- `WslgCursorFix.exe` — Console build
  - `--once` — Fix all matching WSLg windows once
  - `--list` — List matching windows
- `WslgCursorFixMonitor.exe` — Windowless build (defaults to `--monitor`), watching new windows and unmaximize/restore events
- Log: `%LOCALAPPDATA%\WslgCursorFix.log`

## Build

Requires .NET Framework 4.x:

```powershell
pwsh -File .\build.ps1
```

## Usage

Fix current windows:

```powershell
WslgCursorFix.exe --once
```

List matching windows:

```powershell
WslgCursorFix.exe --list
```

Run continuously:

```powershell
WslgCursorFixMonitor.exe
```
You might notice the window or mouse flicker briefly, and then it is complete.

## Autostart

**(1) Task Scheduler GUI**
1. Task Scheduler → Create Task.
2. General: Run only when user is logged on; check **Run with highest privileges**.
3. Triggers: At log on (optional delay).
4. Actions: Start `WslgCursorFixMonitor.exe` with argument `--monitor`.
5. Settings: Uncheck **Stop the task if it runs longer than**.

**(2) PowerShell**

```powershell
$exe = '<YOURPATH>\WslgCursorFixMonitor.exe'
$user = "$env:USERDOMAIN\$env:USERNAME"
$action = New-ScheduledTaskAction -Execute $exe -Argument '--monitor'
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $user
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero)
Register-ScheduledTask -TaskName 'WSLg Cursor Fix' -Action $action -Trigger $trigger -Principal $principal -Settings $settings -Force
```

## Tested Environment

- Windows 11 (10.0.26200)
- WSL 3.1.0.0, WSLg 1.0.79, MSRDC 1.2.7391
- WSL: Arch Linux
