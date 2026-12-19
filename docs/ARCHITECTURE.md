# Architecture

## Stack
C# on .NET 10 (SDK 10.0.405), WinUI 3 / Windows App SDK 2.7.2, unpackaged and
framework-dependent (uses the installed Windows App Runtime). x64, Windows 11.

## Hard constraint
The native Windows taskbar and Start menu are never replaced, hidden or
modified, and Explorer is never restarted. The app registers no appbar.

## Island window (validated by `prototype/IslandPrototype`)
- One fixed-size borderless, topmost, non-activating tool window at the top
  centre of the primary display. Only the pill inside it animates.
- Transparency: `DwmEnableBlurBehindWindow` with an off-screen region, plus a
  transparent `SystemBackdrop`. `WM_NCCALCSIZE` returns 0 to remove the frame.
- Click-through: `SetWindowRgn` limits the window to the pill plus 8 DIP, and to
  the expanded size for the whole of a transition.
- Animation: a damped spring on `CompositionTarget.Rendering`, subscribed only
  while moving.

The Win32 / Windows Composition fallback was not needed.

## Planned layout (not yet created)
`src/Island.App` (UI), `src/Island.Core` (state, layout, animation, settings; no
Windows dependencies), `src/Island.Platform.Windows` (window, display, input),
`tests/Island.Core.Tests`.

## Build
NuGet caches live in `D:\DevCache\nuget` (user environment variables
`NUGET_PACKAGES`, `NUGET_HTTP_CACHE_PATH`, `NUGET_SCRATCH`,
`NUGET_PLUGINS_CACHE_PATH`).

```powershell
dotnet build prototype/IslandPrototype -c Release
```

Solution tests: `dotnet test --solution Island.slnx`. So far `Island.slnx` holds
`Island.Core` and its tests; the prototype opts out of the root build settings.

Diagnostic switches: `--log <file>`, `--selftest`, `--noregion`.
