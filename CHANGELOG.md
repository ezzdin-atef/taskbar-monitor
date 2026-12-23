# Changelog

## [1.1.0] - 2026-12-23

### New
- Taskbar Monitor now checks GitHub for a new version every 6 hours and installs it automatically, then restarts in a few seconds.
- Updates are only installed if they are signed with the app's update key and match their SHA-256 checksum.
- Settings has an "Automatic updates" switch, and with it off the app never goes online unless you ask.
- Settings shows the version you have, with a button to check for updates or install one that was found.
- A notification tells you when the app has been updated, and clicking it opens the release page.
- If an automatic update cannot be installed, a notification offers a link to download it yourself.

### Improved
- Updates wait while the panel or menu is open, so they never close it on you.
- Your settings and app limits are kept after an update.
- The portable version updates itself in the same folder and keeps its file name, so shortcuts and Start with Windows still work.
- Download files now include the version in their name, such as TaskbarMonitor-Setup-1.2.3.exe.
- The installer writes the new app before replacing the old one, so running out of disk space cannot leave a broken install.
- If an installer update fails, Taskbar Monitor starts again instead of staying closed.
- Versions 1.0.0 and 1.0.1 cannot update themselves, so install this version once by hand.

### Fixed
- App limits no longer apply to a renamed portable copy of Taskbar Monitor itself.

## [1.0.1] - 2026-12-23

### New
- Taskbar Monitor now has a [website](https://ezzdin-atef.github.io/taskbar-monitor/) with a live demo.

### Improved
- The portable version is now named `TaskbarMonitor-Portable.exe`, so it is easier to tell apart from the installer.

### Fixed
- The installer now closes a running portable copy before it installs, whatever its file is called.

## [1.0.0] - 2026-12-23

### New
- See live CPU and memory usage right in the Windows 11 taskbar, matching your light or dark theme and accent color.
- Choose a Full, Compact or Mini layout, and show CPU, memory or both.
- Left-click for a panel with CPU history, every logical processor and memory in GB.
- Readings turn red when usage reaches 90%.
- See which apps use the most CPU or memory, with all of each app's processes added together.
- Put an app in efficiency mode so other apps get priority while it is in the background.
- Hold an app to about 10, 25 or 50% of the CPU.
- Get an alert naming the app using the most memory when memory stays above 90% for 10 seconds. You can turn this off in Settings.
- Update every 1, 2 or 5 seconds, sit on the left or right of the taskbar, and start with Windows.
- Stays light: it runs in Windows efficiency mode and pauses its updates while your PC is locked.

### Install
- Run `TaskbarMonitor-Setup.exe` to install it just for you, without administrator rights, or use `TaskbarMonitor.exe` without installing.
- The files are not code-signed, so Windows may show a warning the first time.
