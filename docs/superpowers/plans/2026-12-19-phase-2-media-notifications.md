# Phase 2: media controls and notifications

Branch: `feature/phase-2-media-notifications`. Core stays free of Windows types;
Windows APIs live in `Island.Platform.Windows`; `Island.App` only draws and wires.

## Notification findings (probed on Windows 11 build 26300, unpackaged)
| Call | Result |
|---|---|
| `UserNotificationListener.GetAccessStatus` | `Allowed` |
| `GetNotificationsAsync` | returns notifications |
| `NotificationChanged +=` | throws `0x80070490` |

Microsoft requires the User Notification Listener capability in the package
manifest, which needs package identity. Reading without it is undocumented, and
with no change event it would mean polling. So: no Windows source is shipped
until the packaging decision is made. Queue, card, priority and settings are
built behind `INotificationSource`.

## Milestones
1. Media detection: `MediaSnapshot`, `IMediaSessionService`, session choice and
   progress maths (Core); `MediaSessionService` over
   `GlobalSystemMediaTransportControlsSessionManager` (Platform).
2. Now Playing: collapsed artwork and bars, expanded view, fallback art.
3. Controls: play, pause, next, previous, seek, sent to the shown session.
4. Notifications: `NotificationQueue` (Core), card, unavailable source.
5. Coordination: a `Peeking` island state; notification over media over idle.
6. Settings: media and notification options in the existing file.

Each milestone: Release build and `dotnet test`, then a commit. At the end:
`scripts/verify-island.ps1` plus a test player that publishes a real session.
