# Windows Dynamic Island

An interactive island at the top centre of the screen for Windows 11. It rests
as a small black pill and expands when you point at it.

> **Status: Phase 2.** The island, its settings and media controls work. Windows
> notifications need a one-time registration (see [below](#notifications)); there is
> no installer or release.

## What works today

- Borderless, always-on-top, transparent island window
- Clicks outside the pill reach the windows behind it
- Hover to expand, move away to collapse, with spring animation
- Does not take focus on launch or on hover
- Click to pin, keyboard toggle, and reduced motion
- Repositions when the display arrangement or scaling changes, or on resume
- Hides while another program is fullscreen on its monitor
- Tray icon (Settings, Hide/Show, Quit) and a settings window
- Now Playing for apps that use Windows media controls: artwork, title, artist,
  progress, play, pause, previous, next and seek
- A notification card with queueing and dismissal

Measured on one machine (1920x1080, 125% scaling, 144 Hz): about 440 ms per
transition, typically 137-147 fps, no measurable idle CPU, and 44 MB private
working set. Details and limits are in the [roadmap](docs/ROADMAP.md).

**Not yet verified:** multiple monitors, real scaling or resolution changes,
real sleep/resume, fullscreen apps and Explorer restarts.

## Notifications

Windows only tells an app that a notification arrived if the app has package
identity. To give the built app one:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\register-identity.ps1
```

This adds a self-signed certificate to this PC's Trusted People store, which
Windows asks you to approve as administrator (its private key is deleted after
signing), and registers a package, for your account, pointing at the build folder.
Run it with `-Remove` to undo both. See
[Architecture](docs/ARCHITECTURE.md#notifications).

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
while it has the keyboard. **Quit** is in the tray menu, and in the expanded
view when nothing is playing.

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
| `scripts/verify-media.ps1` | Checks media and notification behaviour with `scripts/media-test-player` |
| `tests/Island.Core.Tests` | Unit tests: `dotnet test --solution Island.slnx` |
| `docs/ARCHITECTURE.md` | Design and window technique |
| `docs/ROADMAP.md` | Progress and measurements |

`main` holds the stable baseline. Phase 2 work happens on
`feature/phase-2-media-notifications`.

## Licence

Proprietary. Copyright (c) 2026. All rights reserved. No licence is granted to
use, copy, modify or distribute this code.

This is an independent project, not affiliated with or endorsed by Apple,
Microsoft or NotchPixel.
