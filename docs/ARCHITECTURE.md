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

Another window can leave the island without its topmost flag (seen once, cause
unknown). It takes the place back when the foreground window changes or it
opens, and logs a warning so that the next occurrence can be traced.

## Solution layout
- `src/Island.Core`: state machine, controller, layout, spring, log file,
  clipboard, shelf, control, widget and weather rules. No
  Windows or UI dependencies; covered by `tests/Island.Core.Tests`.
- `src/Island.Platform.Windows`: window interop, backdrop, single instance,
  clipboard, DPAPI, shell files, volume, brightness and system readings.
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

## Media
`MediaSessionService` (Platform) follows
`GlobalSystemMediaTransportControlsSessionManager` through its events; there is
no polling. It reads on the UI thread, one read at a time, resubscribes from
scratch when the session list changes, and takes one delayed second look when
artwork is missing. Titles and artists are never logged.

`MediaRules.Choose` (Core) prefers playing over paused, then the session already
shown, then the one Windows calls current.

### Lyrics
The Lyrics view (`LyricsPanel`) asks LRCLIB (`lrclib.net`, no key) through
`LyricsService` in Core, only while the view can be seen and after a track has
stayed for 0.6 s. The request carries title, artist, album and length, and
nothing about the user. `/api/get` is tried first, then `/api/search`; a result
is used only if the title, an artist and the length (within 3 s) match, and a
synced one is preferred. Answers are kept in `lyrics.json` in the data folder
(200 tracks; "nothing found" for one day). Failures are not kept, and a 429 is
obeyed. The current line comes from the position Windows reports, with one timer
set for the next line, so there is no separate clock to drift.

## Content and priority
`IslandContentView` lays out exactly one of idle or media on Home, so cards
cannot overlap. `Coordinator` (Core) opens the island by itself only for a new
track, if asked to, using the `Peeking` state. A pinned or hovered island is
never taken over. Notifications are not the island's business at all (see
"Floating notification" below).

Continuous XAML animations cost about a third of a core on a 144 Hz display, so
the playback bars step on a 150 ms timer, and only while visible.

XAML can report the pointer at a position it left long ago when new content
appears there, so hover is checked against the real cursor.

A closed island is not there to be pointed at: the window stays shown but its
region is empty, so nothing is drawn or blocks clicks. Raw mouse input
(`RIDEV_INPUTSINK`) reports movement over other windows without polling or a
system-wide hook, and the cursor is compared with the collapsed footprint from
the screen edge down. Only arriving there opens it, so a dismissed island does not
reopen under a still pointer. A button held elsewhere never opens it (that would
cover snap layouts); the footprint takes input unseen so a file drag can.

## Tabs
The open island has a row of icons: Home (music), Websites, Notifications,
Communication, File shelf, Clipboard, Widgets, Controls, Shortcuts and Audio,
then a button that opens Settings. Websites and the app slots of Shortcuts are
kept in `pins.json` (`Links/Pins.cs`): only http and https addresses and `.exe`
or `.lnk` paths are accepted, on input and again on load. Communication lists the
notifications whose app name is a messaging app's. Audio reuses `AudioService`,
once for the output and once for the microphone. Its device list is drawn
inside the tab. Colours and
styles shared by the sections are in `Themes/IslandStyles.xaml`. Tooltips and
lists stay inside the window region, so nothing opens in a popup that would be
cut off. Do not put an `OpacityTransition` in a control template there: it crashed
WinUI with an access violation a few seconds after launch.
`TabSelection` (Core) remembers the user's tab; an island that opened by itself
shows Home. The
Notifications section lists up to 20 notifications of this session from
`NotificationQueue.Recent`, held in memory only. Typing, dragging or picking files
`Hold` the state machine, so the island does not close under them; releasing the
hold with the pointer outside closes it. Views follow their data only while they
can be seen.

### Floating notification
`NotificationWindow` is a second, small window made by `IslandWindowInterop`
(borderless, topmost, tool window, `WS_EX_NOACTIVATE`: it never takes the
keyboard). It is created when the first notification arrives and only hidden
afterwards, so an idle session pays nothing for it. It reads the one
`NotificationQueue`, which stays the only source, timer and history: it asks
nothing of `Coordinator`: a notification cannot open, hold or resize the island,
and dismissing one cannot change which section is selected. A new one does close an
open island (one `Dismiss`), so the pill has the top centre to itself. The pill sits at the top centre (`NotificationPlacement`, Core)
of the island's display, clear of the centred island, the taskbar and Start.
It fades and scales in and out, shows a countdown line over the queue's
`Duration`, pauses (via `NotificationQueue.Hold`) while the pointer is on it,
and shows up to two thinner layers behind it for notifications still waiting.
It is hidden with the island in fullscreen or when the island is hidden from
the tray.

## Site icons
`SiteIcons` (Core) asks a pinned site for `/apple-touch-icon.png`, then
`/favicon.ico`, without cookies and without the pinned page's path. Only PNG, ICO,
JPEG or GIF up to 256 KB is kept, in `icons/`. No third-party icon service is
used; a site without either file shows a letter. Icons declared only in the
page's HTML are not read.

## Capture
`Screenshot` copies one monitor with GDI and writes a PNG; the island leaves
itself out with `SetWindowDisplayAffinity`. `ScreenRecorder` uses
`Windows.Graphics.Capture` and `MediaTranscoder` to write H.264 MP4 at 30 frames a
second, without sound. Windows draws its border around the screen while it runs,
the closed island shows a red dot and the time, and the tray menu can stop it.
Quitting waits for the file to be finished; a killed process or a shutdown leaves
a file that will not play. Each changed frame is copied to main memory, which
costs processor time on large screens.

## Choosing audio devices
Windows has no documented call that changes the default device. `AudioService.Use`
calls `IPolicyConfig`, the undocumented interface Windows' own sound settings
use, for the console, multimedia and communications roles. A later Windows may
change it; the app then reports that the switch failed, and Sound settings still
works.

## Clipboard
`WindowsClipboard` (Platform) listens with `AddClipboardFormatListener` and reads
200 ms after a change, because reading at once makes other programs' copies fail.
`ClipboardRules` (Core) drops content that other apps mark as private, private
keys, card numbers and oversized items. These are best-effort checks, not a
guarantee. History is off until turned on. Each entry is one file encrypted with
DPAPI for the Windows user, so other users cannot read it; programs running as
the same user can. Nothing is sent anywhere or logged.

## File shelf
`FileShelf` (Core) holds paths only; original files are never moved, renamed,
changed or deleted. A drop is accepted as a link, or else a copy, never a move.
The paths are kept in `shelf.json`, which is not encrypted.

## Quick controls
Volume and mute use Core Audio and follow changes made elsewhere while the tab is
visible. Brightness uses DDC/CI, or the laptop panel driver (`\\.\LCD`) when the
island is on the primary display, and is re-read when Windows reports that the
panel's level changed.

| Control | How | Changes made elsewhere |
|---|---|---|
| Wi-Fi, Bluetooth | `Windows.Devices.Radios` | `Radio.StateChanged` |
| Power mode | `PowerSetUserConfigured{AC,DC}PowerMode` | re-read every 2 s while visible (Windows sends nothing) |
| Do not disturb | read only: `ToastNotificationManagerForUser.NotificationMode` | `NotificationModeChanged` |
| Energy saver | read only: `PowerManager.EnergySaverStatus` | its event |
| Night light, Airplane mode | no supported API, no state shown | none |

Controls that cannot be switched open the matching page of Settings.

## Widgets
Arithmetic and formatting are in Core (`Widgets/`, `Weather/`); Windows readings
are in `Island.Platform.Windows/Widgets`. `WidgetsFeature` measures only the
widgets that are shown, on a background thread, and only while the Widgets tab
can be seen (every 2 s by default). Closing the tab stops its clock and sampling;
Windows battery events remain subscribed.

| Reading | Source |
|---|---|
| CPU | `GetSystemTimes` (busy time; Task Manager's "utility" can differ) |
| Memory | `GlobalMemoryStatusEx` |
| GPU | DXGI for adapters; `GPU Engine` and `GPU Adapter Memory` counters through `pdh.dll`, busiest engine type per adapter. Optional temperature from WDDM `D3DKMT_ADAPTER_PERFDATA` on the same adapter LUID. |
| Battery | `GetSystemPowerStatus`, including `BatteryLifeTime` when discharging, refreshed by `PowerManager` events |
| Network | byte counters of the interface Windows routes through; no packets are read |
| Weather | Open-Meteo, at most once per interval while shown; cached in `weather.json`, marked out of date after two intervals |

The date and clock share one card; CPU, memory, GPUs and network share another.
Each group appears at its first enabled member. The week follows Windows regional
settings. Charts use up to 60 consecutive measurements on a 0–100% scale and
start with the second valid value. Missing battery estimates are omitted; an
unavailable GPU temperature is identified in the row's tooltip.

A value that cannot be read is shown as unavailable. Widget settings are the
`Widgets` object in `settings.json`; an unknown widget name is ignored. City and
network names are never logged.

## Notifications
Probed unpackaged on Windows 11 build 26300:
`UserNotificationListener.GetAccessStatus` returns `Allowed` and
`GetNotificationsAsync` returns notifications, but subscribing to
`NotificationChanged` throws `0x80070490`. Microsoft
[requires the listener capability in the package manifest](https://learn.microsoft.com/en-us/windows/apps/develop/notifications/app-notifications/notification-listener),
which needs package identity. Polling an undocumented path was rejected, so an
unpackaged run uses `UnavailableNotificationSource`.

The chosen route is a **package with external location**: `packaging/AppxManifest.xml`
declares identity and the listener capability, `app.manifest` links the exe to it,
and `scripts/register-identity.ps1` packs, signs and registers it for the current
user, then deletes the signing key. Windows rejects the certificate from the
per-user store (0x800B0109), so that one step is machine-wide and elevated.
`-Remove` undoes it. Without registration the
app runs as before. `WindowsNotificationSource` is used only when the process has
identity, and asks Windows for consent from the UI thread.

## Settings
`settings.json` is the one record of every choice, with one exception: starting
with Windows is the current user's `Run` registry entry, which is what Task
Manager shows, so the two cannot disagree. A missing field takes its default, so
older files load unchanged; out-of-range values are clamped on load.

The settings window saves by changing the stored record, never by building a new
one from its controls, so a value it has no control for is kept. The island
applies every save at once.

The island window is made big enough for the largest island size; the pill is
scaled inside it and the clipping region scaled to match. Deliberately not
offered, because they could not do anything: "start minimised" and "close to
tray" (there is no main window), turning off idle invisibility or adding an idle
clock (both settled behaviour), and hotkeys for screenshot and recording (there
are none).
