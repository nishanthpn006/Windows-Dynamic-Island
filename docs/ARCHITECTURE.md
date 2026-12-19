# Architecture

## Stack
C# on .NET 10 (SDK 10.0.405), WinUI 3 / Windows App SDK 2.7.2, unpackaged and
framework-dependent (uses the installed Windows App Runtime). x64, Windows 11.

## Hard constraint
The native Windows taskbar and Start menu are never replaced, hidden or
modified, and Explorer is never restarted. The app registers no appbar.

## Island window (validated by `prototype/IslandPrototype`)
- One fixed-size borderless, topmost, non-activating tool window at the top
  centre of the chosen (default primary) display. Only the pill inside it animates.
- Placement: `DisplayPlacement` (Core) picks the monitor and applies offsets;
  `DisplayService` lists monitors and coalesces change and resume messages.
- Fullscreen: `FullscreenMonitor` uses window events (no timer) and
  `FullscreenRule` (Core) decides.
- Transparency: `DwmEnableBlurBehindWindow` with an off-screen region, plus a
  transparent `SystemBackdrop`. `WM_NCCALCSIZE` returns 0 to remove the frame.
- Click-through: `SetWindowRgn` limits the window to the pill plus 8 DIP, and to
  the expanded size for the whole of a transition.
- Animation: `IslandAnimator` sequences a damped spring and the content fade on
  `CompositionTarget.Rendering`, subscribed only while moving.
- The window is non-activating except while opened with Ctrl+Alt+I; focus goes
  back to the previous window when it closes.

The Win32 / Windows Composition fallback was not needed.

## Solution layout
- `src/Island.Core`: state machine, controller, layout, spring, log file. No
  Windows or UI dependencies; covered by `tests/Island.Core.Tests`.
- `src/Island.Platform.Windows`: window interop, backdrop, single instance.
- `src/Island.App`: draws what Core decides, and the settings window.
  `TrayIcon` (platform) owns a hidden window, so it hears `TaskbarCreated`.

Anything that runs on a timer or per frame must stop when its window closes;
a late tick crashes the process on exit.

`scripts/verify-island.ps1 -Mode Notch -Theme Graphite` checks a combination.
The real mouse must be left alone while it runs.

While the island is open, the pointer position is checked every 250 ms because
XAML can miss the exit event. Nothing runs while it is collapsed.

Settings are in `settings.json` with choices stored by name. Writes go to a
temporary file and are swapped in. A file that cannot be understood is renamed
to `settings.json.bad` and defaults apply.

Data is written under `%LOCALAPPDATA%\WindowsDynamicIsland`; `--data-dir`
overrides it.

## Build
NuGet caches live in `D:\DevCache\nuget` (user environment variables
`NUGET_PACKAGES`, `NUGET_HTTP_CACHE_PATH`, `NUGET_SCRATCH`,
`NUGET_PLUGINS_CACHE_PATH`).

```powershell
dotnet build prototype/IslandPrototype -c Release
```

App: `dotnet build Island.slnx -c Release`. Tests:
`dotnet test --solution Island.slnx`. Desktop checks:
`scripts/verify-island.ps1`. The prototype opts out of the root build settings.
