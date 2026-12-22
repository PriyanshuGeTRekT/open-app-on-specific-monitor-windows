<div align="center">

<img src="docs/icon.png" width="96" alt="MonitorPin icon">

# MonitorPin

**Open an app on a specific monitor in Windows, every time.**

A small, free tray app that makes any program always open on the monitor you choose, with no scripts and no paid window manager.

**[Download](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/releases/latest/download/MonitorPin.exe)** · [Video guide](https://youtu.be/37CUFOgl7Nc) · [FAQ](#faq) · [Report a bug](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/issues/new?template=bug_report.yml)

[![Latest release](https://img.shields.io/github/v/release/PriyanshuGeTRekT/open-app-on-specific-monitor-windows?style=flat-square&color=4CC2FF)](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/total?style=flat-square&color=4CC2FF)](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/releases)
[![Stars](https://img.shields.io/github/stars/PriyanshuGeTRekT/open-app-on-specific-monitor-windows?style=flat-square&color=4CC2FF)](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows)
[![Build](https://img.shields.io/github/actions/workflow/status/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/build.yml?branch=main&style=flat-square)](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/github/license/PriyanshuGeTRekT/open-app-on-specific-monitor-windows?style=flat-square&color=4CC2FF)](LICENSE)
<br>
![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-4CC2FF?style=flat-square&logo=windows&logoColor=white)
![Size 363 KB](https://img.shields.io/badge/size-363%20KB-4CC2FF?style=flat-square)
![No install](https://img.shields.io/badge/no-install-22D39A?style=flat-square)
![No admin](https://img.shields.io/badge/no-admin-22D39A?style=flat-square)

<a href="https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/releases/latest"><img src="docs/banner.png" width="100%" alt="MonitorPin: make any app always open on the monitor you choose"></a>

</div>

## Why

Is an app opening on the wrong monitor? Windows usually reopens a program where it was last closed, on the main monitor, or wherever the mouse happens to be. MonitorPin fixes that: you pick the app and the screen, and every time that app opens a new window, MonitorPin moves it to that monitor straight away, maximized or placed the way you want. It works no matter how you start the app: Start menu, taskbar, desktop shortcut or a launcher. Use it to make a window always open on your second monitor, or to keep a game launcher on your main monitor.

## What you get

- **App → monitor rules.** "When *Notepad* opens a window, put it on monitor 2, maximized." Make as many rules as you need.
- **Works for every launch.** A Windows event hook spots new top-level windows the moment they appear, however the app was started.
- **Real monitor names.** Monitors appear in their real layout, with the names from their EDID (e.g. *Odyssey G5*), resolution, refresh rate and scaling.
- **Rules follow the screen.** A rule targets the physical monitor rather than "DISPLAY2", so it keeps working when Windows renumbers your displays.
- **4 placements.** Maximize · Fill screen (covers the work area) · Center (keeps its size) · Same spot (same relative position and size).
- **Mixed DPI handled.** Moving between a 100% and a 150% monitor keeps the window the right size.
- **Move now.** Puts every open window of an app on its monitor with one click, or all pinned apps from the tray.
- **Tray app with per-rule switches.** Turn rules on and off, pause everything, *only the first window*, *wait before moving*, *title contains*, *Start with Windows*.

## Install

| Platform | Get it |
|---|---|
| Windows 10 / 11 (64-bit) | **[MonitorPin.exe](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/releases/latest/download/MonitorPin.exe)** (single ~363 KB file, no installer) |
| Build from source | See [Build from source](#build-from-source) |

It needs the .NET Framework 4.8, which Windows 10 and 11 already include. No admin rights needed.

> **Windows SmartScreen:** MonitorPin isn't code-signed, so the first time you run it Windows may say
> *"Windows protected your PC"*. Click **More info**, then **Run anyway**. All the source code is in this repo if you'd rather build it yourself.

## Watch the guide

<a href="https://youtu.be/37CUFOgl7Nc"><img src="https://img.youtube.com/vi/37CUFOgl7Nc/maxresdefault.jpg" width="560" alt="Watch the video guide"></a>

Quick Shorts: [Short #1](https://youtube.com/shorts/ZmeG5oG8xWw) · [Short #2](https://youtube.com/shorts/vUj7vDPd1R4)

## Screenshots

| | |
|---|---|
| <img src="docs/main.png" width="400" alt="MonitorPin main window with rules for Notepad, File Explorer, Calculator and Paint"> | <img src="docs/rule-editor.png" width="400" alt="MonitorPin rule editor: app, target monitor, placement and options"> |
| **Main window:** your monitors, your rules and recent activity | **Rule editor:** pick the app, the monitor and the placement |
| <img src="docs/tray-menu.png" width="300" alt="MonitorPin tray menu"> | <img src="docs/pick-window.png" width="400" alt="Pick a window banner"> |
| **Tray menu:** switch rules on and off, move pinned apps now | **Pick a window:** click any window on screen to make a rule for it |

## Quick start

1. Download `MonitorPin.exe` and put it anywhere, for example `C:\Tools\MonitorPin\`.
2. Run it. The window shows your monitors as they're arranged in Windows display settings.
3. Click **Add rule**, then pick the app in one of three ways:
   - **Running apps** lists every app that has a window open.
   - **Pick a window** lets you click any window on screen.
   - **Browse for .exe** finds programs that aren't running yet.
4. Click the monitor the app should open on, choose a placement (**Maximize** is a good default) and click **Save rule**.
5. Open the app the way you usually do. Its window appears on the chosen monitor.
6. Close the window and MonitorPin keeps running in the tray. To start it when you sign in, turn on **Start with Windows**.

## Features in detail

### Choosing the app

- Rules match the **process name** (`notepad.exe`, `chrome.exe`, `explorer.exe`, …), so every window of that program counts. This includes windows opened from the Start menu, the taskbar, shortcuts, file associations and launchers such as Steam.
- **Store apps** such as Calculator run inside `ApplicationFrameHost.exe`. MonitorPin looks inside that frame and matches the real app (`CalculatorApp.exe`).
- **Only windows whose title contains…** is optional. It limits a rule to certain windows, for example one document or one Teams window.
- **Pick a window** outlines the window under the mouse. Click to choose it, or press Esc or right-click to cancel. That click goes to MonitorPin only, so the app underneath doesn't react to it.

### Placement

- **Maximize**: the window is moved to the monitor and maximized there.
- **Fill screen**: the window's visible frame exactly covers the monitor's work area (the screen minus the taskbar) without being maximized.
- **Center**: the window keeps its size, adjusted for the target monitor's scaling, and is centered.
- **Same spot**: the window keeps its position and size relative to the work area. A window at the top-left of monitor 1 lands at the top-left of monitor 2. A window that's already on the target monitor is left alone, unless it hangs over the edge, in which case it's pulled fully onto the screen.
- If a window is maximized on the wrong screen, MonitorPin restores it, moves it and maximizes it again on the right one.
- Windows that can't be resized (fixed-size dialogs) are centered instead of stretched.

### When windows are moved

- MonitorPin uses `SetWinEventHook` (`EVENT_OBJECT_SHOW` and `EVENT_OBJECT_UNCLOAKED`) to watch for new real app windows. It ignores tooltips, menus, tool windows, owned dialogs and tiny popups.
- **Each window is moved once, when it first appears.** After that you can drag it wherever you like. Windows that were already open when MonitorPin started are left alone.
- Some apps (Electron apps, games, launchers) restore their own saved position right after they open. MonitorPin checks again after about 0.4 s and 1.4 s and puts such a window back once if it moved away.
- **Wait before moving** (250 ms to 2 s) helps apps that keep repositioning themselves for a while.
- **Only the app's first window** moves just the window the app opens on start-up. Extra windows it opens later stay where the app puts them.
- **Move now** on a rule, and **Move pinned apps now** in the tray, apply rules to windows that are already open.

### Monitors

- Monitor names, refresh rates and device paths come from `QueryDisplayConfig`. A rule remembers the monitor's device path and its name, so it still finds the monitor after Windows swaps `DISPLAY1` and `DISPLAY2`, or after you plug it into a different port.
- If a rule's monitor is unplugged, the rule waits and moves nothing. The rule list shows *monitor not connected*. It works again as soon as the monitor is back.
- MonitorPin re-reads the layout when you change display settings.

### Tray

- Left-click the tray icon to open the window. Right-click it for your rules (each with an on/off switch), *Move pinned apps now*, *Add rule…*, *Pause pinning*, *Start with Windows* and *Exit*.
- Running `MonitorPin.exe` a second time just brings up the open window. `MonitorPin.exe --quit` closes the copy that's running.

### Settings

- Settings live in `%APPDATA%\MonitorPin\settings.json`, a plain JSON file you can back up or edit.
- For portable use, put a `settings.json` next to `MonitorPin.exe` and MonitorPin uses that file instead.
- The last 50 moves are kept in `activity.log` in the same folder.

## Testing status

Version 1.0 was tested on Windows 11 with Notepad, File Explorer, Calculator and Paint, using every placement mode (maximize, fill, center, same spot). The development PC has one monitor, so moving windows *between two physical monitors* was tested on a simulated two-screen layout of that monitor; the same code path is used for real monitors. Monitors with different scaling (for example 100% and 150%) are handled in code and covered by math tests, not yet by a real mixed-DPI setup. If something doesn't land where you expect on your multi-monitor setup, please [open an issue](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/issues/new?template=bug_report.yml) with your monitor layout.

## FAQ

**Does it work with games?**
It works with games that open in a normal or borderless window, because they're moved like any other window. Use **Wait before moving** if the game puts itself back on another screen. *Exclusive fullscreen* games always draw on the main display, so no window mover can place them. For those, set the monitor you want as the main display in Windows display settings. MonitorPin v1 doesn't swap the main display for you.

**Why does Windows open apps on the wrong monitor in the first place?**
Most apps reopen where they were last closed, or on the main monitor. Some always use the monitor the mouse is on. The `-screen` style command-line switches you find online only work in a few programs. MonitorPin doesn't depend on the app at all: it moves the window after Windows creates it.

**Will it fight me if I move the window afterwards?**
No. Each window is placed once, when it first appears (plus the one quick correction described above). After that it's yours.

**Does it need admin rights?**
No. However, Windows doesn't let a normal app move windows that belong to an app running as administrator. If a rule targets an elevated app, the activity list shows *app runs as admin*. In that case, start MonitorPin as administrator too.

**Where are my settings?**
In `%APPDATA%\MonitorPin\settings.json`. See [Settings](#settings) for portable use and the activity log.

**Is it a free DisplayFusion alternative?**
For this one job (window rules that send an app to a monitor), yes. MonitorPin is free and open source. It doesn't do taskbars, wallpapers or hotkeys.

## Troubleshooting

- **The window flashes on the old monitor first.** That's normal. Windows shows a window before anything else can move it, and MonitorPin moves it straight afterwards.
- **An app still ends up on the wrong monitor.** Try **Wait before moving** set to 500 ms or 1 s. If the app opens several windows, such as a splash screen and then the main window, turn **Only the app's first window** off.
- **A rule never fires.** Check the process name on the rule card. Some launchers start a different exe than the one you clicked, so use **Pick a window** on the real window. Also make sure the rule's switch is on and pinning isn't paused.
- **"app runs as admin"** means the target app is elevated. Run MonitorPin as administrator.
- **"monitor not connected"** means the monitor saved in the rule isn't plugged in. Edit the rule and click a connected monitor.

## Privacy

- **What it touches:** it reads window positions, window classes, window titles (only to check a rule's "title contains") and process names. It moves windows that match your rules. It writes `settings.json` and `activity.log` in `%APPDATA%\MonitorPin`. If you turn on **Start with Windows**, it adds one value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
- **What it doesn't touch:** there's no network access, telemetry or update checks. Window titles are never saved: the activity log records only the app name, the monitor and the action. It doesn't change Windows display settings or which monitor is the main one.
- To uninstall, turn off *Start with Windows*, exit from the tray, delete the exe, and delete `%APPDATA%\MonitorPin`.

## Build from source

You need the .NET SDK (tested with .NET SDK 8). It builds a .NET Framework 4.8 exe, and no other tools are required.

```bat
git clone https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows.git
cd open-app-on-specific-monitor-windows
build.bat
```

The exe is written to `dist\MonitorPin.exe`. Other useful commands:

- `MonitorPin.exe --screenshot docs` renders the screenshots in this README from your own monitors and apps.
- `MonitorPin.exe --selftest report.txt` checks the placement math and runs a live test with Notepad, File Explorer and Calculator. It opens those windows, moves them and closes them again.

The code is C# WinForms, owner-drawn, per-monitor DPI aware, and has no NuGet runtime dependencies. Every push is built by [GitHub Actions](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/actions/workflows/build.yml).

## More free tools by PriyanshuGeTRekT

| Tool | What it does | Platform |
|---|---|---|
| [SoundFlip](https://github.com/PriyanshuGeTRekT/SoundFlip) | Switch audio output (headset ↔ speakers) with one hotkey | Windows |
| [PingPulse](https://github.com/PriyanshuGeTRekT/PingPulse) | Live ping, jitter & packet-loss monitor: is it your Wi-Fi or your ISP? | Windows |
| [ShortsCut](https://github.com/PriyanshuGeTRekT/ShortsCut) | Turn horizontal videos into 9:16 Shorts, TikToks & Reels | Windows |
| [DingDetective](https://github.com/PriyanshuGeTRekT/find-usb-device-disconnect-sound-windows) | Find the device behind the random USB disconnect sound | Windows |
| [SleepWhenDone](https://github.com/PriyanshuGeTRekT/shutdown-pc-when-download-finishes) | Shut down or sleep when a download or program finishes | Windows |
| [MicLock](https://github.com/PriyanshuGeTRekT/lock-microphone-volume-windows) | Lock your microphone volume so apps can't change it | Windows |
| [EarGuard](https://github.com/PriyanshuGeTRekT/windows-max-volume-limiter-headphones) | Set a max volume limit per headphone or speaker | Windows |
| [CursorCage](https://github.com/PriyanshuGeTRekT/lock-mouse-to-monitor-while-gaming) | Lock your mouse to one monitor while gaming | Windows |
| [SleepSleuth](https://github.com/PriyanshuGeTRekT/why-wont-my-pc-sleep-windows) | Find out why your PC won't sleep and what woke it | Windows |
| [WinClicker](https://github.com/PriyanshuGeTRekT/WinClicker) | Auto clicker that clicks in the background | Windows |
| [Brightness Tray](https://github.com/PriyanshuGeTRekT/Universal-Monitor-Brightness-control) | Brightness slider for every monitor | Windows |
| [Solstice](https://github.com/PriyanshuGeTRekT/solstice-pc-game-streaming-sunshine-moonlight) | One-click PC game streaming to a ROG Ally / handheld | Windows |
| [Claude Profile Switcher](https://github.com/PriyanshuGeTRekT/Claude-Code-Desktop-Switcher) | Several Claude desktop accounts at once (unofficial) | Win · Mac · Linux |
| [AgentDeck](https://github.com/PriyanshuGeTRekT/AI-harness-Character-creator) | One GUI to configure your AI coding agents | Win · Mac · Linux |
| [Clash Rekt Bot](https://github.com/PriyanshuGeTRekT/Clashofclans-REKTBOT) | Free Clash of Clans farming bot | Win · Mac · Linux |
| [Warden](https://github.com/PriyanshuGeTRekT/warden-mac-safety-check-scam-shield) | Safety check + tech-support scam shield | macOS |
| [Hearth](https://github.com/PriyanshuGeTRekT/hearth-simple-mac-for-seniors) | Simple big-button Mac for seniors | macOS |
| [Mulligan](https://github.com/PriyanshuGeTRekT/mulligan-undo-deleted-files-mac) | Undo deleted files on Mac | macOS |
| [MacMate](https://github.com/PriyanshuGeTRekT/macmate-macos-all-in-one-tool) | All-in-one menu bar app | macOS |

More videos on the [GET REKT YouTube channel](https://www.youtube.com/channel/UCMAALSgiUMjkYTxhzrQhMsg).

## Contributing

Bug reports, ideas and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md) for how to build and what to include, and [SECURITY.md](SECURITY.md) for reporting security issues privately.

## License

[MIT](LICENSE) © 2026 PriyanshuGeTRekT
