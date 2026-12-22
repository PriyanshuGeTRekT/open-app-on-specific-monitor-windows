# Contributing to MonitorPin

Thanks for helping! Bug reports, ideas and pull requests are all welcome.

## Build

You need Windows 10 or 11 and the [.NET SDK](https://dotnet.microsoft.com/download) (tested with .NET SDK 8).
MonitorPin targets .NET Framework 4.8, which Windows already includes.

```bat
git clone https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows.git
cd open-app-on-specific-monitor-windows
build.bat
```

The exe is written to `dist\MonitorPin.exe`. `MonitorPin.exe --selftest report.txt` checks the placement math and
runs a short live test with Notepad, File Explorer and Calculator; please run it before opening a pull request that
touches `Placement.cs`, `Watcher.cs` or `Monitors.cs`.

## Code style

- C# WinForms, owner-drawn UI, no NuGet runtime dependencies. Keep it a single small exe.
- Match the existing style: 4-space indentation, `PascalCase` for types and methods, `camelCase` for private fields (no `_` prefix), `readonly` where possible.
- Keep Win32 interop in `src/Native.cs` and window helpers in `src/WinUtil.cs`.
- Keep pull requests focused: one fix or feature per PR, with a short description of what you tested and on which setup
  (Windows version, number of monitors, scaling).

## Reporting bugs

Use the [bug report form](https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/issues/new?template=bug_report.yml).
Include your Windows version, MonitorPin version, your monitor layout (number of monitors, resolution, scaling),
the steps to reproduce, and what you expected versus what happened.

## Privacy reminder

Logs, settings files and screenshots can contain your Windows username (for example in paths like
`C:\Users\<name>\AppData\...`). Replace it with `USERNAME` before you paste anything into an issue or pull request.
