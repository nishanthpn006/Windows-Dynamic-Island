# Windows Dynamic Island

An interactive island at the top centre of the screen for Windows 11. It rests
as a small black pill and expands when you point at it.

> **Status: Phase 5 (polish and release preparation).** Phases 1 to 4 are
> merged: the island, media and lyrics, notifications, clipboard history, file
> shelf, quick controls and widgets work. Windows notifications need a one-time
> registration (see [below](#notifications)); there is no installer or release
> yet. See the [roadmap](docs/ROADMAP.md#phase-5-polish-and-release).

## What works today

- Borderless, always-on-top, transparent island window
- Clicks outside the pill reach the windows behind it
- Hover to expand, move away to collapse, with spring animation
- Invisible while idle: nothing is drawn and clicks pass through. Moving the
  pointer to the top centre of the screen opens it at once. The only thing shown
  while closed is a recording in progress
- The pause before closing, the size of the area to point at, and hover itself
  can be changed in Settings
- Does not take focus on launch or on hover
- Click to pin, keyboard toggle, and reduced motion
- Repositions when the display arrangement or scaling changes, or on resume
- Hides while another program is fullscreen on its monitor
- Tray icon (Settings, Hide/Show, Quit)
- A settings window with a page per subject and a search box: island size,
  corners, opacity and animation speed; hover behaviour; lyrics and player
  parts; apps left out of notifications and clipboard history; which quick
  controls show and in what order; pinned websites and programs; audio devices;
  starting with Windows; clearing stored data
- Lyrics for the playing track from LRCLIB, following playback when synced
  (opening the view sends the title, artist, album and length to lrclib.net)
- Now Playing for apps that use Windows media controls: artwork, title, artist,
  progress, play, pause, previous, next and seek
- Notifications float as a compact pill at the top centre (below the island when it is open), in a window of
  their own: they never open, resize or fill the island, and an idle island stays
  invisible. They queue, dismiss on a timer or with the close button, and pause
  while the pointer is on them
- Black, Graphite and Glass themes
- Clipboard history with search and pinning, encrypted on this PC, off until you
  turn it on
- A file shelf: drop or pick files, open them later; originals are never touched
- Volume, mute and brightness, and buttons that open parts of Windows Settings
- Widgets: CPU, memory, each graphics card, battery, network speed, time and
  date, arranged and sized as you like; a low-battery warning on the closed
  island
- Screenshot, snip and screen recording (picture only, no sound), and six slots
  for your own apps. Pictures go to `Pictures\Screenshots`, recordings to
  `Videos\Recordings`; if Windows' Controlled folder access refuses those, both
  go to `Island Captures` in your user profile
- Pinned websites as cards, with each site's own icon
- Choosing the output device and microphone, and muting them
- Two things go online. Pinning a site asks that site, and only it, for its icon.
  A weather widget, off until you turn it on, sends your chosen city's coordinates to
  [Open-Meteo](https://open-meteo.com/) (weather data by Open-Meteo.com, CC BY 4.0),
  whose free service is for non-commercial use
- A black island with a row of icons along the top (music, websites, notifications, communication, file shelf, clipboard, widgets, quick controls, shortcuts, audio, settings), also reachable with Ctrl+Tab and the arrow keys, and each section laid out as compact cards

Clipboard history is best effort about secrets: copies that apps mark as private,
private keys and card numbers are skipped, but not every password can be
recognised. See [Architecture](docs/ARCHITECTURE.md#clipboard).

Measured on one machine (1920x1080, 125% scaling, 144 Hz): about 440 ms per
transition, typically 137-147 fps, no measurable idle CPU, and 52-59 MB private
working set (67 MB with the Widgets section open; measured on 2026-12-19 and 2026-12-20, before the icon dock redesign and the floating notification window, so they need re-measuring). Details and limits are in the
[roadmap](docs/ROADMAP.md).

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
| `scripts/verify-phase3.ps1` | Checks clipboard, shelf, controls and tabs |
| `scripts/verify-phase4.ps1` | Checks widgets and system monitoring |
| `scripts/verify-settings.ps1` | Checks the settings window and persistence |
| `tests/Island.Core.Tests` | Unit tests: `dotnet test --solution Island.slnx` |
| `docs/ARCHITECTURE.md` | Design and window technique |
| `docs/ROADMAP.md` | Progress and measurements |

`main` holds the stable baseline. Work happens on short-lived feature branches
that are merged through pull requests.

## Licence

Proprietary. Copyright (c) 2026. All rights reserved. No licence is granted to
use, copy, modify or distribute this code.

This is an independent project, not affiliated with or endorsed by Apple,
Microsoft or NotchPixel.
