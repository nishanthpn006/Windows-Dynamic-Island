# Validation matrix (Phase 5, M7)

Status as of 2026-12-22, Release build from commit `70b93bd`, one PC: Windows 11, 1920x1080 at 125%,
144 Hz, one monitor. A row says **Passed** only when it was run and observed. **Pending** means not
run, with the reason.

## Run on this PC

| Area | Scenario | Status | Evidence |
|---|---|---|---|
| Island | Hover open and close, pin, Esc, hotkey, fullscreen hiding (test window), tray, pointer pass-through | Passed | `scripts/verify-island.ps1`, 0 failed |
| Clipboard, File Shelf, Quick Controls tab | Tabs, copy, shelf, controls UI | Passed | `scripts/verify-phase3.ps1`, 0 failed |
| Widgets | Order, disable, weather, sampling | Passed | `scripts/verify-phase4.ps1`, 0 failed |
| Media and notifications | Test player, track change, floating pill, burst, previews off | Passed | `scripts/verify-media.ps1`, 0 failed |
| Settings | Every page, persistence | 2 failed, environment | `scripts/verify-settings.ps1`; only "launch at startup is registered/unregistered" fail, because the tool session reads a private copy of the Windows registry. The real setting is **not verified**. |
| Stability | 400 open/close cycles, 650 track changes, 200 notifications, 20 exits while expanded | Passed | See the roadmap; memory flat, 20 of 20 clean exits |
| Display scaling | 125% | Passed | All scripts above run at 125% |
| Visual | Quick Controls sliders, Lyrics button | Passed | Checked by screenshot at 125% |

## Pending on this PC (needs your decision or access)

| Scenario | Why not run |
|---|---|
| 100%, 150%, 175% scaling | Changing the display scale alters your desktop; needs your go-ahead |
| Reduced motion, Windows animation setting | Not run this round (`verify-island.ps1 -ReduceMotion` exists) and the Windows setting is a system change |
| Sleep and resume | Would suspend your session |
| Lock and unlock | Needs your password |
| Explorer restart | Briefly removes your taskbar |
| Start with Windows | Registry is not visible from the tool session; check Settings by hand |
| Real Windows notifications | Needs the identity registration state on your account, not checked |
| Quick Controls changing real brightness and volume | UI checked only; effect on the hardware not measured |
| Lyrics synchronisation | Not re-run this round |
| Spotify | Not installed |

## Hardware-dependent (separate checklist)

Not run: no second monitor, no other resolutions, no games.

- [ ] Second monitor at a different resolution: island appears on the chosen monitor, correct size.
- [ ] Second monitor at a different scale (for example 100% and 150%): island size, pill position, slider thumbs.
- [ ] Unplug and reconnect the monitor holding the island: it moves and returns without a restart.
- [ ] Change resolution and scale while running.
- [ ] Fullscreen game (borderless and exclusive): island hides and returns, no taskbar interference.
- [ ] Browser F11 and fullscreen video.
- [ ] Spotify desktop: track, artwork, controls, seek, lyrics follow the real position.
- [ ] Charger unplugged and low battery in the Battery tile.

## Recording a failure

Number it and record: scenario, steps, expected, actual, severity, Windows build, scale and monitor
layout, app commit, and a screenshot or log excerpt (the log holds no notification or clipboard text).
Severity: **Blocker** (crash, stuck open, data loss, taskbar interference), **Major** (feature
broken), **Minor** (visual flaw), **Cosmetic**. No application defects were found in this round.
