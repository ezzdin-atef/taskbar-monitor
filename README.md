# Taskbar Monitor

Live CPU and RAM usage inside the Windows 11 taskbar. Follows the Windows light/dark theme
and accent color.

- **Left-click**: panel with CPU history, every logical processor, and memory in GB.
- **Right-click**: Settings, Task Manager, Exit.
- Readings turn red at 90%.

## Settings

Open the panel and click the gear.

| Option | Choices |
| --- | --- |
| Layout | Full (numbers and graphs), Compact (two short lines), Mini (two small bars) |
| Show CPU / Show memory | Either or both |
| Update every | 1, 2 or 5 seconds |
| Position | Left side of the taskbar, or right, next to the system tray |
| Start with Windows | On or off |

Graphs show the last 60 updates: one minute at 1 s, five minutes at 5 s.

## Resource use

- Compact and Mini only redraw when a displayed number changes.
- All work stops while the PC is locked.
- Runs in Windows efficiency mode, so it does not compete with other apps.

## Run

Double-click `TaskbarMonitor.exe`. If you move the exe after turning on Start with Windows,
turn that option on again.

## Build

    powershell -ExecutionPolicy Bypass -File build.ps1

Uses the C# compiler included with Windows, so there is nothing to install. That compiler
only supports C# 5 (no `$"..."` strings, `?.`, and so on).

## Limits

- Shown on the primary monitor's taskbar only.
- Horizontal taskbar only.
- If many windows are open, taskbar icons can run underneath the widget.
