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

## Phase 1: island foundation
Plan: [Phase 1 milestones](superpowers/plans/2026-12-19-phase-1-island.md)

- [x] M1: solution, island state machine and spring (23 unit tests pass)
- [x] M2: the app at prototype parity, with single instance, file log and
  pointer check (40 unit tests; `scripts/verify-island.ps1` passes all checks)
- [x] M3: settings store (54 unit tests); the app does not read it until M4
- [x] M4: pill and notch modes, black and graphite themes (59 unit tests; all
  four combinations checked on screen)
- [x] M5: content fades around the shape change, reduced motion, click to pin,
  Esc, Ctrl+Alt+I (66 unit tests; first opening's longest frame gap 8-10 ms).
  Not checked by hand: turning Windows' animation setting off
- [x] M6: monitor choice, offsets, scaling and resume (76 unit tests; display
  and resume messages simulated). Untested on real hardware: a second monitor,
  changing scale or resolution, sleep and resume

M2 measurements: idle CPU 0 ms over 30 s; 53-78 MB private working set
(prototype: 44 MB); about 440 ms per transition. The first expansion after a
cold launch can still stall (91 ms seen), which M5 addresses.

Fixed during M2: quitting while expanded crashed in `CoreMessagingXP.dll`
(0xC000027B) or hung in 5 of 8 tries. Stopping timers and animation when the
window closes gave 0 bad exits in 16.
- [x] M7: hides over fullscreen windows (82 unit tests; checked with a test
  window). Not checked by hand: browser F11, video, games, auto-hide taskbar,
  Win+D, exclusive fullscreen
- [x] M8: tray icon and settings window (82 unit tests; the desktop script
  drives the settings window and Explorer-restart message; 64.5 MB private
  working set, idle CPU 0 ms). Not checked by hand: a real Explorer restart,
  using every control by keyboard
- [x] Keyboard access and reduced-motion support

## Phase 2: media controls and notifications
Plan: [Phase 2](superpowers/plans/2026-12-19-phase-2-media-notifications.md)

- [x] M1: media session detection
- [x] M2: Now Playing, collapsed and expanded
- [x] M3: play, pause, previous, next, seek
- [x] M4: Windows notifications, through an identity package
  ([details](ARCHITECTURE.md#notifications)). Seen with a test toast on the
  author's PC
- [x] M5: media and notification priority (checked with made-up notifications)
- [x] Settings for media and notifications

Measured: about 200 ms of CPU per 10 s while collapsed and playing, none when
idle, 88 MB private memory with media (68 MB private working set without).

Verified on one PC (1920x1080, 125%, one monitor): the two verify scripts, the
tray menu, and test toasts for queueing, dismissal, removal and the privacy
settings.

Not verified: toasts from WhatsApp, Microsoft Edge and other apps (a throwaway
Edge profile reported one shown, but Windows never listed it), Telegram (not
installed), browsers and Spotify as players (WhatsApp Desktop was seen being
detected and accepting a seek), live streams, a second monitor or other scaling,
dragging the seek bar with a real pointer, holding a card by hovering it, and
`register-identity.ps1 -Remove`.

## Phase 3: clipboard, file shelf and quick controls
Plan: [Phase 3](superpowers/plans/2026-12-20-phase-3-clipboard-shelf-controls.md)

- [x] M1: encrypted clipboard history with search, pin and exclusions
- [x] M2: file shelf with drag and drop and a file picker
- [x] M3: volume, mute, brightness and shortcuts into Windows
- [x] M4: five tabs, keyboard navigation and notification cards over tabs
- [x] M5: save failures shown, settings kept in step, shelf clear in settings
- [x] M6: desktop checks in `scripts/verify-phase3.ps1`

Measured (2026-12-20, same PC): 0 ms CPU over 10 s while closed; 51.9 MB private
working set before first opening and 58.8 MB after visiting every tab; handles
and private memory flat over 225 open and close cycles; about 440 ms per
transition and per tab size change.

Known limits: files cannot be dragged back out of the shelf; brightness on a
laptop panel only works when the island is on the primary display; an already
open settings window reflects only the clipboard switch if settings change
elsewhere.

Not verified: dragging from File Explorer (a test window stood in for it), an
external monitor's brightness, changing the output device while the Controls tab
is open, a second monitor, high contrast, and a screen reader by hand. One drag
test run had its drop refused; three later runs passed and the cause is unknown.

## Phase 4: widgets and system monitoring
Plan: [Phase 4](superpowers/plans/2026-12-20-phase-4-widgets-monitoring.md)

- [x] M1: CPU, memory and every graphics card
- [x] M2: battery
- [x] M3: network speed
- [x] M4: time and date, the time on the closed island
- [x] M5: weather from Open-Meteo, off by default
- [x] M6: Widgets tab; turn widgets on, off, larger or elsewhere in the order
- [x] M7: widget settings and recovery from a damaged widget section
- [x] M8: desktop checks in `scripts/verify-phase4.ps1`

Measured (2026-12-20, same PC, default widgets): closed, 0-16 ms CPU over 10 s and
52.4 MB private working set before the first opening; Widgets tab open, 156 ms
CPU over 10 s (about 1.6% of one core) and 67.3 MB; handles and private bytes
flat over 200 open and close cycles.

Known limits: CPU is busy time, not Task Manager's "utility"; graphs start empty
each time the tab opens; the time on the closed island has no seconds; a changed
system time shows within a minute; the weather card says when its data is from
but Open-Meteo's free service is for non-commercial use only.

Not verified: unplugging the charger and a low battery, sleep and resume, a time
zone change, a VPN, losing the network connection, a PC without a battery or with
no readable graphics counters, high contrast, and a screen reader by hand.

### Widgets dashboard refinement (2026-12-21)

- [x] Compact shared dock, regional week strip, battery estimate, and live
  CPU, RAM and per-adapter graphs. Weather retains its opt-in setting.
- [x] At 1920×1080 and 125%, checked all ten tabs and the Settings button's
  placement, keyboard navigation, the current date, discharge estimate, and
  both Radeon and GeForce readings. `scripts/verify-phase4.ps1` passed,
  including widget order, disabling, weather and sampling on close.

To repeat: quit the running island, build Release, run `dotnet test --solution
Island.slnx -c Release` and `scripts/verify-phase4.ps1`. For the compact layout,
enable Weather, leave the cards small and wait for two valid readings. Check
the highlighted day against Windows and compare each graph with its value.
Charging and low-level transitions still need a physical battery check.

## Phase 5: polish and release
Status as of 2026-12-21. Nothing here is a measured result unless it says so.

| Milestone | Status | Open items |
|---|---|---|
| M1 Performance baseline | Partly done | The 2026-12-19 and 2026-12-20 figures predate the icon dock, floating notification window, new lyrics view and widgets redesign. No startup time, no repeats, no long run. |
| M2 Visual redesign | Mostly done | Quick Controls slider look (corner radius 16) not yet confirmed on screen. |
| M3 Media and notifications | Mostly done | Spotify and reduced motion untested. |
| M4 Widgets, Quick Controls, Clipboard, File Shelf | Mostly done | Widgets manually verified. Clipboard and File Shelf have had no Phase 5 redesign pass; decide whether they need one. |
| M5 Settings | Done | Manually verified. |
| M6 Optimisation | Partly done | No leak or soak test. Subscriptions, timers and disposal not audited with a heap diff. |
| M7 Testing | Partly done | Only 1920x1080 at 125% on one monitor has been exercised. Multiple monitors, other scales, fullscreen, sleep and resume, Explorer restart and Spotify are untested. |
| M8 Packaging and release | Not started | No installer, version, release notes, assets or CI. Notifications need a signed identity package. Open-Meteo's free service is non-commercial. No distribution licence chosen. |

Order: slider confirmation and docs, then M1, M6, M7, M8. Unit tests: 395
passing at the last run.
