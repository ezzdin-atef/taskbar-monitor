<div align="center">

<img src="assets/logo.png" width="96" alt="">

# Taskbar Monitor

**Live CPU and RAM usage inside your Windows 11 taskbar.**

[![Latest release](https://img.shields.io/github/v/release/ezzdin-atef/taskbar-monitor?color=0d6b4f)](https://github.com/ezzdin-atef/taskbar-monitor/releases/latest)
[![Build](https://github.com/ezzdin-atef/taskbar-monitor/actions/workflows/build.yml/badge.svg)](https://github.com/ezzdin-atef/taskbar-monitor/actions/workflows/build.yml)
[![Downloads](https://img.shields.io/github/downloads/ezzdin-atef/taskbar-monitor/total?color=0d6b4f)](https://github.com/ezzdin-atef/taskbar-monitor/releases)
![Windows 11, 64-bit](https://img.shields.io/badge/Windows%2011-64--bit-0067c0)

[**⬇️ Download for Windows**](https://github.com/ezzdin-atef/taskbar-monitor/releases/download/v1.1.0/TaskbarMonitor-Setup-1.1.0.exe) &nbsp;|&nbsp; [🌐 Website and live demo](https://ezzdin-atef.github.io/taskbar-monitor/) &nbsp;|&nbsp; [📝 Changelog](CHANGELOG.md)

<img src="docs/img/social.png" width="800" alt="Taskbar Monitor showing CPU and memory in the Windows 11 taskbar, with its panel open above">

</div>

## ✨ Features

- 📊 **Always in view.** CPU and memory sit in the taskbar as graphs, two short lines or two small bars, and turn red at 90%.
- 🧠 **Every core.** Left-click for CPU history, each logical processor, and memory in GB.
- 🔍 **Usage per app.** See which apps use the most memory or CPU, with all processes of an app added together.
- 🎚️ **App limits.** Put an app in efficiency mode, or hold it to a share of the CPU.
- 🔔 **Low memory alert.** Names the app using the most when memory stays above 90% for 10 seconds.
- 🎨 **Fits Windows 11.** Follows the light or dark theme and your accent color.
- 🔄 **Updates itself.** New versions are installed automatically. You can turn this off.
- 🔒 **Private.** It only goes online to get updates from GitHub, and sends nothing about your PC.

| Performance | Apps | App limits | Settings |
| :---: | :---: | :---: | :---: |
| <picture><source media="(prefers-color-scheme: dark)" srcset="docs/img/performance-dark.webp"><img src="docs/img/performance-light.webp" width="200" alt="Performance page"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="docs/img/apps-dark.webp"><img src="docs/img/apps-light.webp" width="200" alt="Apps page"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="docs/img/appdetails-dark.webp"><img src="docs/img/appdetails-light.webp" width="200" alt="Limits for one app"></picture> | <picture><source media="(prefers-color-scheme: dark)" srcset="docs/img/settings-dark.webp"><img src="docs/img/settings-light.webp" width="200" alt="Settings page"></picture> |

Screenshots show sample data.

## 🪶 Light on your PC

| Resource | Measured |
| --- | --- |
| CPU | **0.03%** on average, of all 12 logical processors |
| Memory | **11 MB** on average, 12 MB at most, as counted by Task Manager |
| Disk activity | None seen |
| Installer size | Under 400 KB |

Measured with version 1.0.0 over seven minutes in its heaviest setup: Full layout, updating every second,
panel closed, no app limits. Your numbers will vary.

- Compact and Mini only redraw when a displayed number changes.
- All work stops while the PC is locked. Limits already applied stay on.
- Per-app usage is only read while the Apps page is open, a limit is on, or a low memory alert is due.
- Runs in Windows efficiency mode, so it does not compete with other apps.

## 📦 Install

1. Download [the installer](https://github.com/ezzdin-atef/taskbar-monitor/releases/download/v1.1.0/TaskbarMonitor-Setup-1.1.0.exe)
   and run it. It installs for you only, without administrator rights.
2. The files are not code-signed, so Windows may warn you the first time. Choose **More info**, then **Run anyway**.
   Each release lists SHA-256 checksums if you want to verify the download.
3. The readings appear next to the system tray.

Prefer not to install? The portable exe in the [latest release](https://github.com/ezzdin-atef/taskbar-monitor/releases/latest)
runs on its own.

To uninstall, open Windows Settings > Apps > Installed apps.

## 🖱️ Use

- **Left-click** the readings to open the panel.
- **Right-click** for Apps, Settings, Task Manager and Exit.

### App limits

Open the panel, click the list icon and pick an app:

- **Efficiency mode** gives other apps priority while this one is in the background. It is off
  while you are using the app.
- **CPU limit** holds the whole app to about 10, 25 or 50% of the CPU, even while you use it.
  Windows enforces this loosely, so expect a few percent either way.

Limits are remembered per exe name and removed when Taskbar Monitor exits. If it is ended from
Task Manager instead, they stay until the limited app restarts.

There is no memory limit on purpose: Windows can only enforce one by moving the app's memory to
disk or refusing it more, which makes apps slow or crash. The low memory alert tells you which app to close instead.

### Settings

Open the panel and click the gear.

| Option | Choices |
| --- | --- |
| Layout | Full (numbers and graphs), Compact (two short lines), Mini (two small bars) |
| Show CPU / Show memory | Either or both |
| Update every | 1, 2 or 5 seconds |
| Position | Left side of the taskbar, or right, next to the system tray |
| Low memory alert | On or off |
| Start with Windows | On or off |
| Automatic updates | On or off |
| Version | Check for a new version now |

Graphs show the last 60 updates: one minute at 1 s, five minutes at 5 s.

### Updates

Taskbar Monitor looks for a new release every 6 hours. It downloads it from GitHub, checks its signature
and SHA-256 checksum, installs it and restarts, which takes a few seconds. It waits while its panel or menu is open.
Your settings and app limits are kept, and a notification tells you when it is done. The portable exe replaces itself
in the same folder and keeps its file name, so shortcuts still work. Settings shows the version you have.

With **Automatic updates** off, it never goes online unless you click **Check for updates**.

Versions 1.0.0 and 1.0.1 cannot update themselves. Install a newer version once by hand.

## ⚠️ Known limits

- Apps running as administrator and parts of Windows cannot be limited.
- Shown on the primary monitor's taskbar only.
- Horizontal taskbar only.
- If many windows are open, taskbar icons can run underneath the widget.

## 🛠️ Development

| Folder | Contents |
| --- | --- |
| [src](src) | The app |
| [setup](setup) | The installer |
| [scripts](scripts) | Build, release, icon and test scripts |
| [assets](assets) | Icons, logo and promotional images |
| [docs](docs) | The website |

### Build

    .\scripts\build.ps1            # TaskbarMonitor.exe in this folder
    .\scripts\build.ps1 -Setup     # the app and its installer in dist\

Uses the C# compiler included with Windows, so there is nothing to install. That compiler
only supports C# 5 (no `$"..."` strings, `?.`, and so on).

To change the icon, pick a design from [icon-options.png](assets/icon-options.png) and rebuild:

    .\scripts\make-icons.ps1 -Design chip

### Release

    .\scripts\release.ps1 -DryRun  # preview the version and notes
    .\scripts\release.ps1          # 1.0.0 to 1.0.1; add minor or major for a bigger step

Needs PowerShell 7, `gh` and `claude`. Claude writes the notes from the commits, you approve them, and the
GitHub pipeline builds, tests and publishes the release. Running copies find it within about 6 hours.
The download links here and on the website are then pointed at the new version.
The updater relies on the `v1.2.3` tag and on file names like `TaskbarMonitor-Setup-1.2.3.exe`, so keep those as they are.

### Update signing

Running copies only install releases signed with the update key. The public half is
[update-key.xml](assets/update-key.xml), built into the app. The private half is made once with
`.\scripts\new-update-key.ps1`, which saves it in your user folder, outside the repository. Give it to the pipeline with:

    Get-Content -Raw "$HOME\.taskbar-monitor\update-key.pem" | gh secret set UPDATE_SIGNING_KEY

Keep a backup of the private key. GitHub does not show secrets again, and without it running copies can no longer
update themselves. This is separate from Windows code signing, so it does not affect the SmartScreen warning.

### Website

The [website](https://ezzdin-atef.github.io/taskbar-monitor/) is plain HTML in [docs](docs) and is published from `main`.

## 💬 Feedback

Found a bug or have an idea? [Open an issue](https://github.com/ezzdin-atef/taskbar-monitor/issues).
