# Taskbar Monitor

Live CPU and RAM usage inside the Windows 11 taskbar. Follows the Windows light/dark theme
and accent color.

- **Left-click**: panel with CPU history, every logical processor, and memory in GB.
- **Right-click**: Apps, Settings, Task Manager, Exit.
- Readings turn red at 90%.

## App limits

Open the panel and click the list icon to see the apps using the most memory or CPU, with all
processes of an app added together. Click an app to limit it:

- **Efficiency mode** gives other apps priority while this one is in the background. It is off
  while you are using the app.
- **CPU limit** holds the whole app to about 10, 25 or 50% of the CPU, even while you use it.
  Windows enforces this loosely, so expect a few percent either way.

Limits are remembered per exe name and removed when Taskbar Monitor exits. If it is ended from
Task Manager instead, they stay until the limited app restarts.

There is no memory limit on purpose: Windows can only enforce one by moving the app's memory to
disk or refusing it more, which makes apps slow or crash. **Low memory alert** instead names the
app using the most when memory stays above 90% for 10 seconds.

## Settings

Open the panel and click the gear.

| Option | Choices |
| --- | --- |
| Layout | Full (numbers and graphs), Compact (two short lines), Mini (two small bars) |
| Show CPU / Show memory | Either or both |
| Update every | 1, 2 or 5 seconds |
| Position | Left side of the taskbar, or right, next to the system tray |
| Low memory alert | On or off |
| Start with Windows | On or off |

Graphs show the last 60 updates: one minute at 1 s, five minutes at 5 s.

## Resource use

- Compact and Mini only redraw when a displayed number changes.
- All work stops while the PC is locked. Limits already applied stay on.
- Per-app usage is only read while the Apps page is open or a limit is on.
- Runs in Windows efficiency mode, so it does not compete with other apps.

## Install

Download `TaskbarMonitor-Setup.exe` from the
[latest release](https://github.com/ezzdin-atef/taskbar-monitor/releases/latest) and run it. It installs
for you only, without administrator rights. Remove it from Windows Settings > Apps > Installed apps.

The files are not code-signed, so Windows may warn you the first time. `TaskbarMonitor.exe` in the same
release runs without installing.

## Build

    .\build.ps1            # TaskbarMonitor.exe in this folder
    .\build.ps1 -Setup     # the app and its installer in dist\

Uses the C# compiler included with Windows, so there is nothing to install. That compiler
only supports C# 5 (no `$"..."` strings, `?.`, and so on).

To change the icon, pick a design from [icon-options.png](assets/icon-options.png) and rebuild:

    .\tools\make-icons.ps1 -Design chip

## Release

    .\release.ps1 -DryRun  # preview the version and notes
    .\release.ps1          # 1.0.0 to 1.0.1; add minor or major for a bigger step

Needs PowerShell 7, `gh` and `claude`. Claude writes the notes from the commits, you approve them, and the
GitHub pipeline builds, tests and publishes the release.

## Limits

- Apps running as administrator and parts of Windows cannot be limited.
- Shown on the primary monitor's taskbar only.
- Horizontal taskbar only.
- If many windows are open, taskbar icons can run underneath the widget.
