<p align="center"><img src="assets/banner.png" alt="XPerienceME: a modern, customisable shell for Windows XP"></p>

<p align="center">
  <img alt="Platform: Windows XP SP2+" src="https://img.shields.io/badge/platform-Windows%20XP%20SP2%2B-1D4FB4">
  <img alt=".NET Framework 2.0" src="https://img.shields.io/badge/.NET%20Framework-2.0-6F42C1">
  <img alt="C# 3" src="https://img.shields.io/badge/C%23-3.0-3F9B3A">
  <img alt="No dependencies" src="https://img.shields.io/badge/dependencies-none-2C8BC4">
  <img alt="Status: alpha" src="https://img.shields.io/badge/status-alpha-E8772E">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/license-MIT-FFC83D"></a>
</p>

XPerienceME replaces the Windows XP shell (`explorer.exe`) with a redesigned one written in C#: taskbar, Start menu, desktop, file explorer, Run dialog and Control Panel. It is a single program with no dependencies beyond .NET 2.0.

> **Alpha.** Tested on a clean Windows XP SP3 virtual machine: install, update, crash recovery, Shift rescue, logon and boot screens, and removal all work. Real hardware, several monitors and XP SP2 are untested, so try it in a virtual machine first.

## What you get

| | |
|---|---|
| **Taskbar** | Any screen edge, any size, auto-hide, opacity, grouping, Quick Launch, notification icons, calendar and volume pop-ups |
| **Start menu** | Pinned and frequent programs, All Programs, instant search, your choice of links |
| **Desktop** | Wallpaper in BMP, JPG, PNG or GIF, resizable icons, drag and drop, rename in place |
| **File explorer** | Icons, tiles, list, details and thumbnails, task pane, folder tree, search |
| **Control Panel** | Rebuilt pages for common settings, plus every original control panel |
| **Dialogs** | Run (shares XP's history), Turn Off, Log Off, notifications instead of balloons |
| **Logon screen** | Centred account tiles over your blurred wallpaper, in your accent colour |
| **Boot screen** | New picture and progress bar |
| **Themes** | Seven built in, dark mode, any accent colour, fonts, corner roundness, custom icon packs |

<p align="center"><img src="docs/xp-start.png" width="80%" alt="Start menu and file explorer on Windows XP"></p>

<p align="center"><img src="docs/boot.png" width="49%" alt="Boot screen"> <img src="docs/logon.png" width="49%" alt="Logon screen"></p>

<p align="center"><img src="docs/control-panel.png" width="49%" alt="Control Panel"> <img src="docs/dark.png" width="49%" alt="Dark theme settings"></p>

### Keeping XP's own features

Where Windows already does something well, XPerienceME uses it instead of imitating it. Recycle Bin, Network Places, Printers, Fonts and zip folders use Windows' own folder views. **All Windows options** in right-click menus opens the full menu with every installed extension. Shift + right-click goes straight there.

### Not included yet

- Address, Links and custom folder toolbars on the taskbar
- AutoPlay choices: new drives show a notification, and `autorun.inf` is never run
- CD burning and Active Desktop
- New title bars for other programs: those come from the XP visual style

## Install

1. Install [.NET Framework 2.0 SP2 or 3.5 SP1](https://dotnet.microsoft.com/download/dotnet-framework) on Windows XP.
2. Run `install.cmd` from an administrator account and choose **Install**.
3. Log off and on.

To update, run the new `install.cmd` and choose **Update**.

Setup changes the shell for your account only. Windows Explorer stays installed and no system file is modified.

### Logon and boot screens

These apply to every account, and you can turn each one on or off in Control Panel > Logon and Boot. XPerienceME copies `logonui.exe` and the kernel on your own PC, changes only the copies' pictures and layout, and points Windows at them with the `UIHost` value and an extra `boot.ini` entry. The original entry stays in the boot menu, which shows for 3 seconds.

The classic logon box (used on domains) and the Turn Off dialog on the logon screen keep their XP look. If a Windows update replaces the kernel, turn the boot screen off and on again to rebuild its copy.

### If something goes wrong

- Hold **Shift** from the moment you log on until Explorer appears, to start Windows Explorer instead.
- Three crashes within a minute start Windows Explorer automatically.
- Press **Ctrl+Alt+Del**, choose File > New Task and run `C:\WINDOWS\XPerienceME\XPerienceME.exe /disable`.
- If Windows doesn't start, choose the original entry in the boot menu.
- `C:\WINDOWS\XPerienceME\XPerienceME.exe /screens off` puts both original screens back.
- The log is in `%APPDATA%\XPerienceME\log.txt`.

## Customise

Everything is in **Control Panel**, and also in `%APPDATA%\XPerienceME\settings.ini` if you prefer a text file. To make an icon pack, choose Personalise > Export built-in icons, edit the PNGs and put them in the `Icons` folder there.

| Keys | Action | Keys | Action |
|---|---|---|---|
| Win | Start menu | Win+D | Show desktop |
| Win+E | My Computer | Win+M | Minimise all |
| Win+R | Run | Win+F | Search |
| Win+I | Control Panel | Win+Pause | System |

## Build

On Windows 10 or 11 with the .NET Framework 3.5 feature enabled:

```powershell
.\build.ps1     # dist\XPerienceME.exe
.\package.ps1   # dist\XPerienceME.iso, for a virtual machine
```

XPerienceME is an independent project and is not affiliated with Microsoft. Windows is a trademark of Microsoft Corporation.
