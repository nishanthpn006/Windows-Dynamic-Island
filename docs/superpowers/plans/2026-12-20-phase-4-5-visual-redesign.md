# Phase 4.5: NotchPixel-inspired visual redesign

Branch `feature/notchpixel-inspired-ui-redesign`, on top of the unpushed icon dock commit (9d7731e).
References: the user's screenshots (primary), notchpixel.com (secondary). No NotchPixel assets or branding.

## Mapping

| Reference | Ours | Note |
|---|---|---|
| Icon row | Music, Notifications, File shelf, Clipboard, Widgets, Quick controls, Settings | Only implemented sections, in the reference's order |
| Controls | Two light vertical sliders, 3-column cards, power mode row | Power mode is read-only; a click opens Windows Settings |
| Music | Art, title, transport, progress, elapsed / volume / remaining | Backdrop is a 6 px decode of the art, so it is soft without a blur effect |
| Widgets | 2 x 2 grid: time, system, weather, battery | No to-do list: it does not exist |
| Notifications | Stacked cards, count, Clear all | Needs a memory-only list of this session's notifications (max 20) |
| Clipboard | All / Text / Links / Images chips, horizontal cards | Files and Snippets are not captured, so no chips for them |
| File shelf | Same cards | Drag and drop unchanged |

## Sizes (DIP)

Width 460. Heights: music 196, controls / widgets / clipboard / files 244, notifications 248. Radius 28, cards 14.

## Order

1. Core rules, test first: notification recent list, link detection, power mode mapping, tab order, layout.
2. Tokens, shell, icon row.
3. Quick Controls. 4. Music, Widgets. 5. Notifications, Clipboard, File shelf.
6. Screenshots against the references. 7. Unit tests, phase 1-4 scripts. 8. Review, commit, report.
