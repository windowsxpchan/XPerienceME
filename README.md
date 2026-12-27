<p align="center"><img src="assets/banner.jpg" alt="XPerienceME: Windows XP, as if it never stopped evolving"></p>

<p align="center">
  <a href="https://github.com/windowsxpchan/XPerienceME/releases"><img alt="Download the latest release" src="docs/badges/download.svg"></a>
  <a href="LICENSE"><img alt="License: MIT" src="docs/badges/license.svg"></a>
  <img alt="Status: alpha" src="docs/badges/status.svg">
</p>
<p align="center">
  <img alt="Windows XP SP3" src="docs/badges/windows-xp.svg">
  <img alt=".NET Framework 2.0" src="docs/badges/dotnet.svg">
  <img alt="C# 3" src="docs/badges/csharp.svg">
  <img alt="System files changed: only if you choose" src="docs/badges/system-files.svg">
</p>

<p align="center">
  <b><a href="https://github.com/windowsxpchan/XPerienceME/releases">Download</a></b> ·
  <a href="#-highlights">Highlights</a> ·
  <a href="#-install">Install</a> ·
  <a href="#-shortcuts">Shortcuts</a> ·
  <a href="#-how-it-works">How it works</a> ·
  <a href="#-build-it-yourself">Build</a>
</p>

**XPerienceME gives Windows XP a new shell.** It replaces the taskbar, Start menu, desktop, file explorer, Run dialog and Control Panel with modern ones written in C#, and keeps the XP features underneath. It is one small program that needs only .NET 2.0.

> [!WARNING]
> **This is an alpha.** It is tested on a Windows XP SP3 virtual machine. Two monitors have only been tried in the virtual machine. Real hardware and XP SP2 are untested, so try it in a virtual machine first.

<p align="center"><img src="docs/start-menu.jpg" width="90%" alt="The Start menu over a file explorer window on Windows XP"></p>

## ✨ Highlights

<table>
<tr>
<td width="50%" valign="top"><img src="docs/aero-peek.jpg" alt="Aero Peek showing one window, the rest as glass"><br><b>👀 Aero Peek</b><br>Rest on a taskbar button to preview its windows, on a preview to see that window alone, or on the end of the taskbar to see the desktop.</td>
<td width="50%" valign="top"><img src="docs/sticky-notes.jpg" alt="Sticky notes and their settings"><br><b>📝 Sticky notes</b><br>Right-click the desktop to add one. Choose its colour, tint, size, font and text colour.</td>
</tr>
<tr>
<td valign="top"><img src="docs/dark-theme.jpg" alt="Start menu in a dark theme"><br><b>🌙 Themes</b><br>13 built in, dark mode, any hex colour, and your own saved themes.</td>
<td valign="top"><img src="docs/logon-screen.jpg" alt="Logon screen"><br><b>🔑 Logon and boot screens</b><br>Four styles of each, which you can turn on or off.</td>
</tr>
<tr>
<td valign="top"><img src="docs/widgets-panel.jpg" alt="The widgets panel with weather, news, computer, calendar and photo cards"><br><b>🌦️ Widgets</b><br>Weather on the taskbar. Click it for news with pictures, calendar, photos and how busy your PC is.</td>
<td valign="top"><img src="docs/taskbar-toolbars.jpg" alt="Taskbar toolbars, a file explorer with path buttons and the AutoPlay window"><br><b>🧰 Toolbars and AutoPlay</b><br>Address, Links and your own folders on the taskbar, and a choice of what to do with new discs and drives.</td>
</tr>
<tr>
<td valign="top"><img src="docs/weather-forecast.jpg" alt="The forecast window with hourly temperature, chance of rain and ten days"><br><b>⛅ Full forecast</b><br>Click the weather for ten days, hour by hour. Point at the chart for the details.</td>
<td valign="top"><img src="docs/personalise.jpg" alt="The Personalise page in Control Panel, with themes and colours"><br><b>🎛️ One Control Panel</b><br>Themes, colours, taskbar, widgets and XP's own settings in one window.</td>
</tr>
<tr>
<td valign="top"><img src="docs/web-browser.jpg" alt="GitHub open in the XPerienceME browser on Windows XP"><br><b>🌐 A browser for today's web</b><br>Opens in place of Internet Explorer, with tabs, private windows, downloads and your existing Favorites. Pages are shown by <a href="https://github.com/win32ss/supermium">Supermium</a>, and Setup <a href="#-the-browser">installs it for you</a>.</td>
<td valign="top"><img src="docs/task-manager.jpg" alt="Graphs in Task Manager, in a dark theme"><br><b>🛠️ Rebuilt Windows programs</b><br>Task Manager, Notepad, Sound, System Information and User Accounts. The originals stay one click away.</td>
</tr>
</table>

### 🎨 Pick a colour and everything follows

The logo, boot screen, logon screen and XPerienceME wallpaper recolour themselves to match your theme. Your own wallpaper is never replaced.

<p align="center"><img src="docs/boot-screens.png" alt="The four boot screen styles, in Daylight blue, Forest green, a custom purple and Ember orange"></p>

### 🧱 Other programs match too

Turn on one option and buttons, scroll bars, tabs, lists and folder icons follow your theme everywhere, dark mode included.

<p align="center"><img src="docs/matching-programs.jpg" width="80%" alt="WordPad and XP's own Display Properties in a dark theme"></p>

### And the rest

| | |
|---|---|
| 📰 **News** | Click a headline to read the whole story and its pictures in its own window. Change the text size, enlarge or save pictures, and move to the next story with the arrow keys. |
| 📅 **Calendar** | Click the clock or the calendar widget to add events, with repeats and reminders. A pop-up tells you when one is due, on the lock screen too if you like |
| 🗂️ **Fences** | Group desktop icons in glass boxes. Drag with the right button to draw one, roll it up, show a folder in it, or let icons sort themselves. Double-click the desktop to hide everything |
| 🌍 **Active Desktop** | It is back: live web pages on the desktop or as your wallpaper. Needs the browser |
| 🔊 **Sound and Display** | Full pages in Control Panel: volume, balance, playback and recording devices, sounds, monitors, resolution and screen savers. A resolution you don't keep changes back after 15 seconds |
| 🌊 **Screen saver** | Waves or a soft glow in your theme colours, with a clock. XP's own screen savers stay in the list |
| 🪟 **Glass** | The taskbar, windows, menus and pop-ups show a blur of what is behind them, as strong as you like |
| 🧲 **Snap** | Drag a window to an edge or corner, or press Win + arrow keys |
| 🚀 **Start menu** | Pinned programs, recent files, instant search and your choice of places, or a classic two-column layout |
| 📌 **Taskbar** | Any screen edge and size, auto-hide, grouping, pinned programs (right-click to pin or unpin), notification icons, calendar and volume |
| 📁 **File explorer** | A path you can click through, icons, tiles, list, details and thumbnails, task pane, folder tree and search |
| 💿 **CD writing** | Copy files to a CD drive that can write, then burn them with XP's own wizard. Not tested with a real CD writer yet |
| ⚙️ **Control Panel** | Rebuilt pages for common settings, plus every original control panel |
| 🖼️ **Other programs** | Matching title bars and colours, and, if you turn it on, buttons, scroll bars, tabs, lists and folder icons in every program, dark mode included |
| ✨ **Icons** | Every icon redrawn in one style, including folders, file types and the ones by the clock |
| 🧩 **Icon packs** | Export the built-in icons, edit the PNGs, use your own |

## 📥 Install

1. Download **XPerienceME.iso** (easiest for a virtual machine) or the **zip** from [Releases](https://github.com/windowsxpchan/XPerienceME/releases). XP's own browser can't open GitHub, so use a newer PC.
2. Install [.NET Framework 2.0 SP2 or 3.5 SP1](https://dotnet.microsoft.com/download/dotnet-framework) on Windows XP.
3. Run `install.cmd` from an administrator account and choose **Install**.
4. Log off and on. That's it.

### 🌐 The browser

Leave **Modern web browser** switched on in Setup and it opens in place of Internet Explorer. XPerienceME supplies the window, tabs, favourites and settings, and [Supermium](https://github.com/win32ss/supermium), a version of Chromium for Windows XP, shows the pages. It ran in a virtual machine with 512 MB of memory, but 1 GB or more is better.

If your download has no `XPerienceME-browser_....zip` beside `XPerienceME.exe`, put one there, or put Supermium's own 32-bit zip (`supermium_..._32_nonsetup.zip`) there, and run Setup again. You can also choose the file in **Control Panel > Browser**.

To update, run the new `install.cmd` and choose **Update**. To remove it, use Add or Remove Programs.

<details>
<summary><b>🛟 If something goes wrong</b></summary>

- Hold **Shift** from the moment you log on until Explorer appears, to start Windows Explorer instead.
- Three crashes within a minute start Windows Explorer automatically.
- Press **Ctrl+Alt+Del**, choose File > New Task and run `C:\WINDOWS\XPerienceME\XPerienceME.exe /disable`.
- If Windows doesn't start, choose the original entry in the boot menu.
- `C:\WINDOWS\XPerienceME\XPerienceME.exe /style off` puts the original `uxtheme.dll` and icons back at the next restart. The original is also kept in `C:\WINDOWS\XPerienceME\Backup`.
- `C:\WINDOWS\XPerienceME\XPerienceME.exe /weblinks off` makes Internet Explorer the browser again, and `/programs off` brings back Windows' own Task Manager, Notepad and the others.
- `C:\WINDOWS\XPerienceME\XPerienceME.exe /screens off` puts both original screens back.
- The log is in `%APPDATA%\XPerienceME\log.txt`. Please attach it to [bug reports](https://github.com/windowsxpchan/XPerienceME/issues), after checking it for anything private.

</details>

## 🎹 Shortcuts

| Keys | Action | Keys | Action |
|---|---|---|---|
| <kbd>Win</kbd> | Start menu | <kbd>Win</kbd>+<kbd>D</kbd> | Show desktop |
| <kbd>Win</kbd>+<kbd>←</kbd> <kbd>→</kbd> <kbd>↑</kbd> <kbd>↓</kbd> | Snap window | <kbd>Win</kbd>+<kbd>M</kbd> | Minimise all |
| <kbd>Win</kbd>+<kbd>E</kbd> | My Computer | <kbd>Win</kbd>+<kbd>F</kbd> | Search |
| <kbd>Win</kbd>+<kbd>R</kbd> | Run | <kbd>Win</kbd>+<kbd>I</kbd> | Control Panel |
| <kbd>Win</kbd>+<kbd>Pause</kbd> | System | <kbd>Win</kbd>+<kbd>W</kbd> | Widgets |

Every setting is in **Control Panel**, and in `%APPDATA%\XPerienceME\settings.ini` if you prefer a text file.

## 🔍 How it works

By default no Windows system file is changed. One option changes a single file, `uxtheme.dll`, and only if you turn it on.

<details>
<summary><b>The shell</b></summary>

Setup changes the shell for your account only, and Windows Explorer stays installed. Where Windows already does something well, XPerienceME uses it: Recycle Bin, Network Places, Printers, Fonts and zip folders are Windows' own folder views. **All Windows options** in right-click menus opens the full menu with every installed extension, and Shift + right-click goes straight there.

</details>
<details>
<summary><b>Matching other programs</b></summary>

XPerienceME draws its own title bars over those of other programs and changes only settings Windows offers itself: system colours, title bar size and fonts. Your original values are saved first and put back when you turn this off or remove XPerienceME. You can list programs to leave alone in Control Panel > Personalise. Programs that draw their own title bars are left as they are.

</details>
<details>
<summary><b>Matching buttons and scroll bars (changes <code>uxtheme.dll</code>)</b></summary>

Turn it on in Setup, or in **Control Panel > Personalise > Other programs**, then restart.

- **The style:** XPerienceME copies the Luna style on your own PC, then redraws and recolours the copy to match your theme. It is rebuilt when you change the theme. No Microsoft files are included in the download.
- **The change:** Windows XP only loads styles signed by Microsoft. XPerienceME changes a few bytes of `uxtheme.dll` so that it skips that check, and so that labels in tabbed dialogs use the system's text colour. This lets any unsigned style load, not only this one.
- **The backup:** the original is copied to `C:\WINDOWS\XPerienceME\Backup` and compared before anything is changed. Windows swaps the file itself while it restarts. A version of the file XPerienceME doesn't recognise is left alone.
- **Going back:** turning the option off, or removing XPerienceME, puts the original file back at the next restart, along with your own style, colours and icons. Removing XPerienceME leaves the backup folder behind as a precaution.

While dark mode is on, Internet Explorer is set to keep web pages white, because many pages assume a white background. Some programs use fixed colours and can be hard to read in dark mode. For those, turn off **Dark buttons and windows too**.

Running `sfc /scannow` or installing a Windows update can put the original file back. XP's own look then returns, and you can turn the option on again.

</details>
<details>
<summary><b>Glass and previews on an OS without either</b></summary>

Windows XP can't blur what is behind a window, so XPerienceME does it. Menus, Start and pop-ups use a blurred picture of the screen taken as they open. Windows, the taskbar and title bars use your wallpaper. A preview of a minimised window shows how it last looked.

</details>
<details>
<summary><b>Weather, news and your privacy</b></summary>

Nothing is downloaded until you choose a town or a news source. The town you search for and the place you pick, rounded to about a kilometre, then go to [Open-Meteo](https://open-meteo.com/), which provides the weather data. News comes straight from the source you pick, and its pictures from wherever that source keeps them. Stories open as plain text and pictures: no scripts from the page ever run.

Windows XP can't open modern secure connections, so these requests are not encrypted. For the same reason only some news sites can show whole stories. All the built-in sources can. If you add your own feed and its site refuses, you see the summary instead. Videos and WebP pictures can't be shown.

</details>
<details>
<summary><b>Calendar events on the lock screen</b></summary>

Windows keeps the lock screen apart from your programs, so Setup adds a small service, `XPerienceMELock`, that shows the cards there. It reads one short file that exists only while you are locked, using your account's rights and not its own, and takes nothing but text from it. Notes are never shown.

Anyone near the computer can read the lock screen. **Control Panel > Date and Time** lets you show the title and time, only that something is due, or nothing. Removing XPerienceME removes the service.

</details>
<details>
<summary><b>The browser</b></summary>

XPerienceME runs Supermium in the background and places its pages inside its own window. The two talk over a private connection that other programs and web pages can't reach. History and cookies stay in your own profile folder, and private windows forget them when closed.

Internet Explorer's files aren't removed or changed, because parts of Windows and some programs need it. Its links and shortcuts open in the new browser instead, and **Open in Internet Explorer** in the menu shows a page the old way. While the browser is on, Internet Explorer runs its tabs in one process. Your own setting comes back when you turn it off.

**The engine holds only open source files.** Supermium's own download also has about 20 closed files that fill in for functions Windows XP lacks ("progwrp"), and a few Microsoft files. XPerienceME replaces them with [open-progwrp](https://github.com/windowsxpchan/open-progwrp) and with a `DWrite.dll` built from Wine and FreeType. The licences are in the `Licences` folder beside the engine, and [`engine/`](engine) has the source and the script that puts it together.

Pages are drawn without the graphics card, because that needs one of the Microsoft files. If you add Supermium's own zip instead, **Control Panel > Browser** has a switch for it. On a PC with one processor core, drawing gives way to everything else, so a heavy animation loses frames instead of holding up the page.

</details>
<details>
<summary><b>Rebuilt Windows programs</b></summary>

When you turn on matching programs, starting Task Manager, Notepad, Volume Control or System Information opens XPerienceME's version. This uses a setting Windows has for the purpose (`Image File Execution Options`), so the original files are not changed, and each new program has a menu item that opens the original.

</details>
<details>
<summary><b>Logon and boot screens</b></summary>

These apply to every account. XPerienceME copies `logonui.exe` and the kernel on your own PC, changes only the copies' pictures, colours and layout, and points Windows at them with the `UIHost` value and an extra `boot.ini` entry. The original entry stays in the boot menu, which shows for 3 seconds. No Microsoft files are included here. ClearType is turned on for the logon and lock screens, and your original setting comes back when you turn the logon screen off.

The classic logon box (used on domains) and the Turn Off dialog on the logon screen keep their XP look. If a Windows update replaces the kernel, turn the boot screen off and on again to rebuild its copy.

</details>

## 🚧 Not included yet

- Running `autorun.inf`, which is left out on purpose: programs on discs and drives never start by themselves
- Scroll bars in Command Prompt windows, which XP draws without styles

## 🔧 Build it yourself

On Windows 10 or 11 with the .NET Framework 3.5 feature enabled:

```powershell
.\build.ps1               # dist\XPerienceME.exe
.\package.ps1 -NoDotNet   # dist\XPerienceME.iso, for a virtual machine
```

The ISO includes the browser engine if you make it first. That needs [Zig](https://ziglang.org) 0.17.1 (`winget install zig.zig`):

```powershell
.\engine\build.ps1        # redist\XPerienceME-browser_150r4.zip
```

Ideas, bug reports and pull requests are welcome. If XPerienceME made you smile, leave a ⭐.

## 🙏 Credits

- **[Supermium](https://github.com/win32ss/supermium)** by win32ss shows the pages in the XPerienceME browser. Without it, there would be no modern web on Windows XP.
- **[Chromium](https://www.chromium.org/)** by The Chromium Authors is what Supermium is built on.
- **[open-progwrp](https://github.com/windowsxpchan/open-progwrp)** gives Supermium the Windows functions that XP lacks. It is by the maker of XPerienceME.
- **[Wine](https://www.winehq.org/)** (LGPL 2.1 or later) and **[FreeType](https://freetype.org/)** draw the browser's text.
- **[Open-Meteo](https://open-meteo.com/)** provides the weather data.

---

<sub>[MIT licensed](LICENSE), except the files from Wine in `engine/wine`, which are LGPL 2.1 or later. XPerienceME is an independent project and is not affiliated with Microsoft or Supermium. Windows is a trademark of Microsoft Corporation.</sub>
