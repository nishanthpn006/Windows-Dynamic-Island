# Phase 1: Dynamic Island Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Turn the prototype into a maintainable, configurable island with pill and notch modes, correct display behaviour, fullscreen hiding and persisted settings.

**Architecture:** Decisions live in a Windows-free `Island.Core` (state machine, geometry, spring, settings) and are unit tested. `Island.Platform.Windows` turns Windows events into Core inputs. `Island.App` draws what Core says.

**Tech Stack:** C#, .NET 10 (SDK 10.0.405), WinUI 3 / Windows App SDK 2.7.2 unpackaged, xunit.v3 4.0.4 on Microsoft.Testing.Platform (no VSTest packages), Microsoft.Extensions.DependencyInjection and Logging (latest 10.0.x).

**Spec:** `Windows_NotchPixel_Inspired_Master_Specification.md` sections 5, 19, 20, 21, 24; `docs/ARCHITECTURE.md`.

## Global Constraints

- The Windows taskbar and Start menu are never replaced, hidden or modified. No appbar, no work-area changes, no Explorer restart.
- No polling while idle. Idle CPU stays unmeasurable over 30 s.
- No admin rights, injection, telemetry or network access.
- `Island.Core` targets `net10.0` and references no Windows or UI package.
- x64, Windows 11. Sizes are DIPs: collapsed 200x36, expanded 420x160, top gap 8 (pill), 0 (notch).
- Open delay 80 ms, close delay 300 ms. Spring stiffness 420, damping ratio 0.82.
- Settings live in `%LOCALAPPDATA%\WindowsDynamicIsland\settings.json`, written atomically. `--data-dir <path>` overrides the folder for tests.
- No new third-party UI libraries. The tray icon uses `Shell_NotifyIcon` directly.
- `prototype/` stays unchanged until milestone 8 is accepted.

## Review Focus

1. A maximised window, especially with an auto-hide taskbar, must **not** count as fullscreen (M7).
2. A pointer that leaves very fast, with no exit event, must still collapse the island (M2).
3. A corrupt, empty or newer-version settings file must give defaults and keep the original file (M3).
4. A saved monitor that is disconnected must fall back to primary without losing the preference (M6).
5. Launching a second copy must not create a second island (M2).

## Structure

```text
Island.slnx  global.json  Directory.Build.props  Directory.Packages.props
src/Island.Core/              State/  Layout/  Animation/  Settings/  Display/
src/Island.Platform.Windows/  Windowing/  Display/  Fullscreen/  Input/  Tray/
src/Island.App/               Island/  Settings/  Themes/
tests/Island.Core.Tests/
scripts/verify-island.ps1
```

Every milestone ends with: `dotnet build -c Release` (0 errors, 0 warnings), `dotnet test` (all pass), its manual check, a `docs/ROADMAP.md` update and a commit. Each is a stopping point you can try.

---

### M1: Solution and core behaviour (no UI)

**Files:** the four root files; `src/Island.Core/State/IslandStateMachine.cs`, `Animation/Spring.cs`; `tests/Island.Core.Tests/{IslandStateMachineTests,SpringTests}.cs`.

**Produces:**
```csharp
enum IslandState { Collapsed, OpenPending, Expanded, ClosePending, Pinned, Hidden }
enum IslandInput { PointerEntered, PointerExited, OpenDelayElapsed, CloseDelayElapsed, TogglePin, Dismiss, Suppress, Restore }
enum DelayRequest { None, StartOpen, StartClose, Cancel }
record Transition(IslandState State, bool Expanded, DelayRequest Delay);
class IslandStateMachine { IslandState State { get; } Transition Handle(IslandInput input); }
class Spring { double Value { get; } double Target { get; set; } bool IsSettled { get; } void Advance(double seconds); }
```

- [ ] Write failing tests:
  - `Entering_and_waiting_expands`: Enter then OpenDelayElapsed gives `Expanded`.
  - `Leaving_before_open_delay_stays_collapsed`
  - `Reentering_during_close_delay_stays_expanded`, with `Delay == Cancel`
  - `Pinned_ignores_pointer_exit`; `Dismiss_collapses_pinned`
  - `Suppress_hides_and_cancels_delays`; `Restore_returns_collapsed`
  - `Spring_settles_at_target_within_one_second`
  - `Spring_survives_a_five_second_stall` (`Advance(5)` stays within 0..1.1)
  - `Spring_retargets_mid_flight`
- [ ] Run `dotnet test`; expect failure. Implement; expect pass. Commit.

### M2: Island app at prototype parity

**Files:** `src/Island.App/`, `src/Island.Platform.Windows/Windowing/{IslandWindowInterop,TransparentBackdrop,SingleInstance}.cs`, a local rolling file logger, `scripts/verify-island.ps1`.

**Consumes:** M1. **Produces:** `IIslandWindow { void Show(); void Hide(); void SetBounds(PixelRect bounds); void SetInteractiveRegion(PixelRect region); }`, `record PixelRect(int X, int Y, int Width, int Height)` in Core.

- [ ] Port the window technique from the prototype; drive it from the state machine.
- [ ] Add dependency injection, logging (1 MB, 3 files, no window titles or user content) and a named-mutex single instance.
- [ ] While expanded only, check the cursor every 250 ms and send `PointerExited` if it is outside the region.
- [ ] Move the pixel, hit-test, hover and CPU checks used on the prototype into `scripts/verify-island.ps1`.
- [ ] Manual: script passes; move the pointer away fast ten times, it always collapses; start twice, one island.

### M3: Settings store (no settings window yet)

**Files:** `src/Island.Core/Settings/{IslandSettings,SettingsStore}.cs`, matching tests.

**Produces:**
```csharp
enum IslandMode { Pill, Notch }
enum IslandTheme { Black, Graphite }
record IslandSettings(int Version = 1, IslandMode Mode = IslandMode.Pill, IslandTheme Theme = IslandTheme.Black,
    int HorizontalOffset = 0, int VerticalOffset = 0, string? MonitorId = null,
    bool HideInFullscreen = true, bool ReduceMotion = false);
class SettingsStore { SettingsStore(string directory); IslandSettings Load(); void Save(IslandSettings settings); event Action<IslandSettings>? Changed; }
```

- [ ] Failing tests: round trip; missing file gives defaults; corrupt, empty and `Version: 99` files give defaults and are preserved as `settings.json.bad`; offsets are clamped to -2000..2000 horizontal and 0..200 vertical; a failed write leaves the old file readable.
- [ ] Implement with `System.Text.Json`, temp file plus `File.Replace`. Commit.

### M4: Pill and notch modes, themes

**Files:** `src/Island.Core/Layout/IslandLayout.cs` and tests; `src/Island.App/Island/`, `Themes/`.

**Produces:** `record PillShape(double Width, double Height, double TopGap, double TopRadius, double BottomRadius)`; `PillShape IslandLayout.Shape(IslandMode mode, double progress)`; `PixelRect IslandLayout.Region(PillShape shape, PixelRect window, double scale)`.

- [ ] Failing tests: pill at 0 is 200x36, gap 8, radii 18/18; at 1 is 420x160, radii 32/32. Notch at 0 has gap 0, radii 0/18; at 1 radii 0/32. Region is centred and contains the shape at scales 1.0, 1.25, 1.5 and 2.0.
- [ ] Apply shape and theme (Black `#000000`, Graphite `#1C1C1E`); react to `SettingsStore.Changed` without restart.
- [ ] Manual: edit `settings.json` to each mode and theme, restarting each time (the store does not watch the file); notch touches the top edge with no seam.

### M5: Animation and interaction refinement

**Files:** `src/Island.App/Island/`, `Island.Platform.Windows/Input/{GlobalHotkey,MotionPreference}.cs`.

- [ ] Lay out expanded content once at startup, to remove the 112 ms first-expansion hitch.
- [ ] Fade content in after 50% progress and out before the shape shrinks.
- [ ] Reduced motion (setting, or Windows animations off): 120 ms crossfade, no spring.
- [ ] Click pins; Esc dismisses; `Ctrl+Alt+I` toggles from the keyboard and allows focus, returning it on collapse. A hotkey already in use is logged and skipped.
- [ ] Manual: first expansion after cold launch has no frame gap over 33 ms; Tab reaches every control; Windows animation setting is honoured.

### M6: Displays and scaling

**Files:** `src/Island.Core/Display/DisplayPlacement.cs` and tests; `Island.Platform.Windows/Display/DisplayService.cs`.

**Produces:** `record DisplayInfo(string Id, PixelRect Bounds, double Scale, bool IsPrimary)`; `PixelRect DisplayPlacement.Place(IReadOnlyList<DisplayInfo> displays, IslandSettings settings, double widthDip, double heightDip)`; `IDisplayService { IReadOnlyList<DisplayInfo> Displays { get; } event Action? Changed; }`.

- [ ] Failing tests: centred at 100/125/150/200%; secondary monitor with negative X; offsets applied and clamped inside the monitor; unknown `MonitorId` uses primary and leaves the setting unchanged; empty display list returns the last result without throwing.
- [ ] Reposition on display, DPI and resume events, coalesced over 200 ms.
- [ ] Manual: change scaling and resolution; sleep and resume; a second monitor if you have one (otherwise recorded as untested).

### M7: Fullscreen detection

**Files:** `src/Island.Core/Display/FullscreenRule.cs` and tests; `Island.Platform.Windows/Fullscreen/FullscreenMonitor.cs`.

**Produces:** `record WindowSnapshot(PixelRect Bounds, bool IsVisible, bool IsCloaked, bool IsShellWindow, bool IsOwnProcess, bool IsMaximizedWithCaption)`; `bool FullscreenRule.IsFullscreen(WindowSnapshot window, DisplayInfo islandDisplay)`; `event Action<bool> FullscreenChanged`.

- [ ] Failing tests: covering the whole monitor is true; covering the work area only is false; maximised with caption at monitor size is false; desktop or shell window is false; own, cloaked or hidden window is false; fullscreen on another monitor is false.
- [ ] Use `SetWinEventHook` for foreground and location changes (no timer). Send `Suppress` / `Restore` when `HideInFullscreen` is on.
- [ ] Manual: browser F11, fullscreen video, a borderless game, a maximised window with auto-hide taskbar, Win+D. Exclusive fullscreen games are recorded as observed.

### M8: Settings window and tray icon

**Files:** `src/Island.App/Settings/`, `Island.Platform.Windows/Tray/TrayIcon.cs`.

**Consumes:** `SettingsStore`, `IDisplayService`.

- [ ] Tray menu: Settings, Hide/Show island, Quit. Re-add the icon on `TaskbarCreated`.
- [ ] Settings window: mode, theme, monitor, offsets, hide in fullscreen, reduce motion, restore defaults. Changes apply at once and persist.
- [ ] One settings window at most; closing it leaves the island running.
- [ ] Manual: every control works by keyboard and survives restart; restart Explorer yourself from Task Manager and confirm island and tray icon remain; rerun `verify-island.ps1`; record CPU and memory.

## Not in Phase 1

Media, clipboard, notifications, widgets, monitoring, start with Windows, installer, translucent materials, more than one island at a time.
