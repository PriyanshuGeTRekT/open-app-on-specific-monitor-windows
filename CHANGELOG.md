# Changelog

All notable changes to MonitorPin are listed here.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Added
- README overhaul: banner, badges, video guide, screenshots table, FAQ and more free tools.
- CONTRIBUTING.md, SECURITY.md, issue forms, pull request template.
- GitHub Actions build (`.github/workflows/build.yml`) that builds the exe on every push and pull request.

## [1.0.0] - 2026-12-21

### Added
- First release.
- App → monitor rules that move a program's new windows to the monitor you choose, however the app was started.
- Four placements: Maximize, Fill screen, Center and Same spot, with mixed-DPI handling.
- Real monitor names from EDID; rules follow the physical monitor when Windows renumbers displays.
- Per-rule options: only the first window, wait before moving, title contains.
- Pick a window, Running apps and Browse for .exe to choose the app.
- Tray menu with per-rule switches, Move pinned apps now, Pause pinning and Start with Windows.
- Activity log of the last 50 moves; portable `settings.json` next to the exe.

[Unreleased]: https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/PriyanshuGeTRekT/open-app-on-specific-monitor-windows/releases/tag/v1.0.0
