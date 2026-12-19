# Roadmap

## Phase 0: environment and prototype
- [x] .NET 10.0.405 installed; NuGet caches on D:
- [x] Windows App SDK 2.7.2 builds and runs
- [x] Taskbar and Start replacement removed from scope
- [x] Transparent, borderless, topmost island prototype

### Measured (2026-12-19, Release, 1920x1080 at 125%, 144 Hz)
| Check | Result |
|---|---|
| Build | 0 errors |
| Transparency (pixel sampling over a magenta window) | pass |
| Collapsed pill size | 200x36 DIP |
| Clicks outside the pill | pass through |
| Focus stolen on launch | no |
| Work area (taskbar) | unchanged |
| Hover expand, leave collapse, Quit button | pass |
| Animation | about 440 ms, typically 137-147 fps |
| Idle CPU (two 30 s samples) | 0 ms |
| Memory | 44 MB private working set, 125 MB working set |

One first expansion after a cold launch had a 112 ms frame gap. The first
launch after a build also took longer than 3.5 s to appear.

### Not yet verified
Multiple monitors, DPI or resolution changes, sleep/resume, fullscreen apps,
Explorer restart, battery saver.

## Phase 1: island foundation (next)
Plan: [Phase 1 milestones](superpowers/plans/2026-12-19-phase-1-island.md)

- [x] M1: solution, island state machine and spring (23 unit tests pass)
- [ ] App and Platform.Windows projects, prototype parity (M2)
- [ ] Layout geometry with unit tests (M4)
- [ ] Notch and floating modes; black and graphite themes
- [ ] Multi-monitor and DPI handling; hide on fullscreen
- [ ] Settings window, tray icon, persisted settings
- [ ] Keyboard access and reduced-motion support
