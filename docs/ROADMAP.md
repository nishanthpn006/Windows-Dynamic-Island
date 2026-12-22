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
Status as of 2026-12-22. Nothing here is a measured result unless it says so.

| Milestone | Status | Open items |
|---|---|---|
| M1 Performance baseline | Done | Measured 2026-12-22 with `scripts/measure-performance.ps1` (results below). Music, lyrics and Widgets in use measured with `scripts/measure-activity.ps1`. A 1-hour soak is done; nothing longer has been run. |
| M2 Visual redesign | Done | Quick Controls Sound and Brightness sliders (radius 16) checked on screen at 125% on 2026-12-22: track, filled part and tiles share one rounded shape. Lyrics button aligned with the status text (checked 2026-12-21). |
| M3 Media and notifications | Mostly done | Spotify and reduced motion untested. |
| M4 Widgets, Quick Controls, Clipboard, File Shelf | Done | Clipboard and File Shelf inspected on 2026-12-22: filter chips, rounded cards and empty state match the other tabs and nothing was hard to use, so no redesign. Only two clipboard items were on screen; long lists were not checked. |
| M5 Settings | Done | Manually verified. |
| M6 Optimisation | Done, no fix needed | Open/close cycles, track changes, notifications and shutdown showed no leak (results below). Artwork, lyrics fetching, Widgets in use and a long soak not covered. |
| M7 Testing | Partly done | All five desktop scripts and 395 unit tests passed on 2026-12-22 except two registry checks that the tool session cannot see. Other scales, sleep, lock, Explorer restart, multiple monitors, fullscreen games and Spotify are pending: see `docs/VALIDATION.md`. |
| M8 Packaging and release | Prepared, blocked | Version, CI workflow, changelog, zip and checksum script, placeholder logo added. Blocked by a startup crash of the self-contained build on this PC, no signing certificate and no release-ready MSIX manifest: see `docs/RELEASE.md`. |

Order: slider confirmation and docs, then M1, M6, M7, M8. Unit tests: 395
passing at the last run.

### Phase 5 measurements (2026-12-22)
Release build from commit `70b93bd`, 1920x1080 at 125%, 144 Hz, measured with
`scripts/measure-performance.ps1` (5 runs, 30 s samples; raw rows kept locally).
Nothing here is estimated except startup, which is the time until CPU use settles.

| Scenario | Mean | Std dev | Min-max |
|---|---|---|---|
| Startup to settled | 2.53 s | 0.16 s | 2.44-2.82 s |
| Idle CPU, 30 s | 634 ms | 1401 ms | 0-3141 ms (run 1 only; runs 2-5 used 0-31 ms) |
| Idle private / working set | 95.4 / 173 MB | 5.2 / 3.6 MB | 93-105 / 172-180 MB |
| Expanded (Home) private / working set | 103 / 177 MB | 0.7 / 2.0 MB | 102-104 / 176-180 MB |
| Handles / threads, idle | about 1,965 / 52 | | |

Compared with 2026-12-19/20 (52-59 MB private, 0 ms idle CPU): idle memory is
higher after the widgets, GPU counters, floating notification window and lyrics
were added; which one is not measured. Startup time was not measured before.

Stability (same build, test player and made-up notifications only):
- 400 open and close cycles: private memory rose once (93 to 109 MB in the first
  50) then stayed 108-110 MB; handles flat at about 2,025.
- 650 track changes with the island open: private memory 108-111 MB throughout,
  handles +10; 200 notifications: +0.6 MB; 20 of 20 exits while expanded were clean.
- No leak found, so no code was changed. Not covered: artwork from a real player,
  lyrics fetching, Widgets in use, and a multi-hour soak.

Activity runs (Release build of commit `57770a1` plus the uncommitted LRCLIB
User-Agent change, `scripts/measure-activity.ps1`, one 5-minute run each, a sample
every 10 s, test music player, island expanded; CPU is a share of the whole machine):

| Scenario | CPU mean / max | Private MB first / last / max | Working set MB, last | Handles first / last | Threads first / last |
|---|---|---|---|---|---|
| Music (Home tab) | 0.08 / 0.15 % | 115.8 / 113.1 / 115.8 | 199 | 2123 / 2073 | 59 / 49 |
| Lyrics view | 0.07 / 1.47 % | 117.6 / 115.6 / 119.1 | 214 | 2297 / 2290 | 66 / 54 |
| Widgets tab | 0.16 / 0.47 % | 125.3 / 127.8 / 132.2 | 220 | 2166 / 2126 | 60 / 50 |
| Widgets tab, music in background | 0.10 / 1.30 % | 125.4 / 126.5 / 132.4 | 184 | 2167 / 2141 | 61 / 49 |

No crash, and no sustained growth within 5 minutes; this is too short to rule out a
slow leak. What was on screen was not captured, so loaded lyrics and weather are
not confirmed. One run each, so there is no variation figure.

One-hour soak (island collapsed, test music, a track change every 5 minutes,
a sample every 60 s): CPU mean 0.17 %, max 0.87 %. Private memory 97.7 MB at the
start, 106.9 MB at the end, peak 112.2; the fitted trend is +5.7 MB/h over the
whole hour and -6.9 MB/h over the second half, so the rise came early. Handles
1980 to 2081, threads 49 to 46. No crash. The island log had one handled error
while the test player was starting (media session not ready, `0x80070015`), and
the next read succeeded. Runs longer than 1 hour were not done.
