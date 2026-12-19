# Windows Dynamic Island

An interactive island at the top centre of the screen for Windows 11. It rests
as a small black pill and expands when you point at it.

> **Status: Phase 1.** The island and its settings work. There are no media,
> notification or widget features yet, and no installer or release.

## What works today

- Borderless, always-on-top, transparent island window
- Clicks outside the pill reach the windows behind it
- Hover to expand, move away to collapse, with spring animation
- Does not take focus on launch or on hover
- Click to pin, keyboard toggle, and reduced motion
- Repositions when the display arrangement or scaling changes, or on resume
- Hides while another program is fullscreen on its monitor
- Tray icon (Settings, Hide/Show, Quit) and a settings window

Measured on one machine (1920x1080, 125% scaling, 144 Hz): about 440 ms per
transition, typically 137-147 fps, no measurable idle CPU, and 44 MB private
working set. Details and limits are in the [roadmap](docs/ROADMAP.md).

**Not yet verified:** multiple monitors, real scaling or resolution changes,
real sleep/resume, fullscreen apps and Explorer restarts.

## Principles

- Coexists with the Windows desktop. The taskbar and Start menu are never
  replaced, hidden or modified.
- Local-first, with no telemetry.
- Event-driven, to keep idle resource use low.

## Requirements

- Windows 11, x64
- .NET 10 SDK
- Windows App Runtime 2.7

## Build and run

```powershell
dotnet build Island.slnx -c Release
```

```powershell
.\src\Island.App\bin\x64\Release\net10.0-windows10.0.26100.0\win-x64\Island.App.exe
```

Open **Settings** from the tray icon to change the mode, theme, monitor,
offsets, fullscreen hiding and motion. Changes apply at once and are kept in
`%LOCALAPPDATA%\WindowsDynamicIsland\settings.json`.

Point at the pill to expand it. Click it to pin it open, and click again to
unpin. **Ctrl+Alt+I** opens or closes it from the keyboard; **Esc** closes it
while it has the keyboard. The **Quit** button is inside the expanded view.

Animations are reduced to a short crossfade when Windows' *Animation effects*
setting is off, or when `ReduceMotion` is `true` in Settings.

## Repository layout

| Path | Contents |
|---|---|
| `prototype/IslandPrototype` | WinUI 3 proof of concept |
| `src/Island.App` | The application |
| `src/Island.Platform.Windows` | Windows integration |
| `src/Island.Core` | Platform-independent behaviour |
| `scripts/verify-island.ps1` | Checks the built app on the desktop |
| `tests/Island.Core.Tests` | Unit tests: `dotnet test --solution Island.slnx` |
| `docs/ARCHITECTURE.md` | Design and window technique |
| `docs/ROADMAP.md` | Progress and measurements |

`main` holds the stable prototype baseline. Phase 1 work happens on
`feature/phase-1-dynamic-island`.

## Licence

Proprietary. Copyright (c) 2026. All rights reserved. No licence is granted to
use, copy, modify or distribute this code.

This is an independent project, not affiliated with or endorsed by Apple,
Microsoft or NotchPixel.
