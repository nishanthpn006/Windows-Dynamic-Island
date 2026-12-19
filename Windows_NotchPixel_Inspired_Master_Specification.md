# Windows Dynamic Island / NotchPixel-Inspired Desktop Suite

## Master Specification and Claude Code Instructions

**Target OS:** Windows 11 x64\
**Target device:** ASUS TUF Gaming A15 --- AMD Ryzen 7 170, NVIDIA RTX
3050 4 GB, 16 GB DDR5 RAM, 512 GB NVMe SSD, 144 Hz display.\
**Goal:** Build an original Windows desktop customization suite that
recreates the publicly observable feature set, interaction patterns, and
visual quality of NotchPixel as closely as practical.

> **Scope and honesty:** This specification is based on public product
> pages, feature pages, press material, support information, and release
> notes. It is not NotchPixel's source code or an internal developer
> specification. Do not claim access to proprietary internals or
> undocumented APIs. Recreate observable behaviour with original code
> and assets. Do not copy NotchPixel branding, logos, proprietary
> assets, or source code. Use a distinct product name and identity.

------------------------------------------------------------------------

# 1. Instructions to Claude Code

Act as lead Windows desktop architect, senior C# engineer, UI/UX
designer, test engineer, and release engineer. Build a reliable,
modular, polished Windows application---not a static mock-up or
disconnected demos.

## Non-negotiable rules

1.  Inspect the repository, Windows version/build, SDKs, installed
    tools, Git status, and remotes before changing anything.
2.  Verify `dotnet`, .NET SDKs/runtimes, WinUI templates, Windows App
    SDK, Git, and GitHub CLI (`gh`). Never assume a tool exists.
3.  Implement in phases. Build and test each milestone before
    proceeding.
4.  Do not fabricate functionality. Explain API limitations and
    implement a documented fallback.
5.  Every visible control must work or be clearly identified as
    unfinished during development.
6.  Do not regress working features. Add tests and manual verification.
7.  Never replace, hide or modify the Windows taskbar or Start menu.
8.  No DLL injection, game-process injection, undocumented shell
    patching, kernel drivers, credential collection, or disabling
    Windows security.
9.  Local-first by default. No telemetry or analytics unless the user
    explicitly opts in.
10. Keep idle CPU, memory, and GPU usage low. Prefer event-driven
    updates over polling. Do not render continuously at 144 Hz when
    nothing changes.
11. Keep context efficient. Read only relevant files, maintain concise
    documentation, and use `/compact` when context becomes high. Before
    compaction, record phase, completed work, modified files, tests,
    unresolved issues, and next steps.
12. Consult current Microsoft Learn and official library documentation
    for Windows APIs. Verify API signatures and deprecations.
13. No destructive Git operations. Never force-push, reset user work,
    delete branches, or overwrite releases without explicit permission.
14. Never commit signing keys, certificates, passwords, tokens, `.env`
    files, or private configuration.
15. Report actual build/test/package results. Never claim success
    without evidence.

## Initial inspection report

Before coding, report: - Windows edition, version, and build. - CPU,
GPU, RAM, display resolution, refresh rate, and scaling/DPI if
detectable. - Installed .NET SDKs and runtimes. - WinUI 3 template and
Windows App SDK availability. - Git status, current branch, and
remotes. - Whether the working directory is empty or contains existing
work. - Prerequisites that must be installed.

Do not ask the user to repeat hardware details already in this document.

------------------------------------------------------------------------

# 2. Product Vision

Build a Windows 11 desktop companion with an interactive top-edge
notch/island, desktop widgets, system
utilities, productivity tools, media controls, and gaming overlay.

Reproduce these publicly observable interaction patterns: - A compact
island/notch rests at the top centre of a selected display. -
Hovering/resting the pointer opens a larger interactive card. - Moving
away closes or collapses the card after a configurable delay. - The card
contains feature tabs and panels. - The collapsed island can show
contextual live information. - Users can choose a top-edge notch or
floating island. - Features can be enabled/disabled individually. -
Desktop widgets can be pulled out of the island and pinned to the
desktop. - In fullscreen games, the island can hide or reduce to a slim
performance strip according to settings.

This is a desktop suite, not a small floating-widget project. Prioritise
correctness, reliability, privacy, accessibility, and performance.

------------------------------------------------------------------------

# 3. Target Environment and Compatibility

Primary target: Windows 11 x64 on the ASUS TUF Gaming A15 described
above.

Requirements: - Support standard Windows DPI scaling and high-DPI
displays. - Support one or multiple monitors. - Handle
monitor/resolution/orientation/DPI changes, docking/undocking, sleep,
and resume. - Do not assume the laptop panel is always the primary
display. - Keep OS-specific code behind interfaces so Windows 10 support
can be considered later. - Detect unsupported APIs and degrade
gracefully.

------------------------------------------------------------------------

# 4. Architecture and Technology

## Preferred stack

Validate versions before locking them: - **Language:** C#. -
**Runtime:** Current supported .NET LTS compatible with the Windows App
SDK. Prefer .NET 10 if the installed tooling and SDK combination is
stable; otherwise choose the latest compatible supported LTS and
document why. - **Desktop UI:** WinUI 3 + Windows App SDK for settings
and conventional application surfaces. - **Window/shell integration:**
Win32 interop and documented Windows APIs. - **Rendering:** Evaluate
DirectComposition/Direct3D and SkiaSharp for the island. Use supported
WinUI composition if it meets performance and visual needs. Do not add a
complex renderer without measurable benefit. - **Animation:** Central
spring/tween engine with frame pacing and cancellation. - **Database:**
SQLite. - **Serialization:** System.Text.Json. - **Logging:** Structured
local logs with rotation and privacy-conscious redaction. -
**Packaging:** MSIX where practical; provide a clearly documented
development installer/package for local testing. - **Tests:** xUnit or
NUnit; UI/integration tests where feasible. - **Version control:** Git
and GitHub.

## Architectural principles

Separate: 1. Core domain models and interfaces. 2. Windows platform
adapters. 3. Feature services. 4. UI and view models. 5. Persistence. 6.
Background workers. 7. Diagnostics and logging. 8. Packaging and
updates.

Avoid a monolithic window or giant service class. Use dependency
injection, async APIs, cancellation tokens, and no blocking disk/network
operations on the UI thread.

## Suggested solution structure

``` text
ProductName/
  src/
    ProductName.App/
      App.xaml
      App.xaml.cs
      Views/
      ViewModels/
      Controls/
      Assets/
      Styles/
    ProductName.Core/
      Models/
      Interfaces/
      Events/
      Configuration/
    ProductName.Platform.Windows/
      Windows/
      Display/
      Media/
      Notifications/
      Audio/
      Power/
      Performance/
      Input/
      Capture/
    ProductName.Features/
      Island/
      Music/
      Clipboard/
      FileShelf/
      Notifications/
      Reminders/
      Widgets/
      Gaming/
      QuickControls/
      WebDrawer/
      AgentMonitor/
      Streaming/
      PhoneDeck/
    ProductName.Infrastructure/
      Persistence/
      Logging/
      Networking/
  tests/
    ProductName.Core.Tests/
    ProductName.Features.Tests/
    ProductName.Integration.Tests/
  docs/
    PRODUCT_SPEC.md
    ARCHITECTURE.md
    WINDOWS_API_NOTES.md
    TEST_PLAN.md
    PRIVACY.md
    ROADMAP.md
  scripts/
  .gitignore
  README.md
  CLAUDE.md
```

Adapt the structure to the actual codebase; do not create empty folders
just to match it.

Design stable interfaces such as `IDisplayService`,
`IIslandWindowService`, `IAnimationService`, `ISettingsService`,
`IProfileService`, `IMediaSessionService`, `INotificationService`,
`IClipboardHistoryService`, `IFileShelfService`, `IWidgetService`,
`ISystemMetricsService`, `IGameDetectionService`,
`IQuickControlsService`, `IReminderService`, `IPhoneTransferService`,
`IAgentActivityService`, and `IUpdateService`.

------------------------------------------------------------------------

# 5. Island and Notch Experience

This is the central experience and must be implemented first.

## Display modes

-   **Notch:** visually attached to the top edge.
-   **Floating island:** pill-shaped surface separated from the top
    edge.
-   Top-centre by default.
-   Configurable horizontal/vertical offsets.
-   Per-monitor placement.
-   Optional hide-on-fullscreen behaviour.
-   Optional compact status while collapsed.

## Collapsed state

-   Compact and unobtrusive.
-   Configurable indicators: time/date, weather, battery,
    CPU/temperature (only if available), next calendar event, or small
    pixel pet.
-   Media artwork or playback indicator when relevant.
-   Short-lived pop-ups for volume, brightness, battery, headphone
    connection, microphone state, downloads, recording, and export
    progress.
-   User chooses which indicators appear.

## Expanded state

-   Opens on pointer hover/rest with configurable activation delay.
-   Closes when pointer leaves with configurable delay.
-   Remains open while pointer interacts with its content.
-   Optional click-to-pin/lock open.
-   Keyboard access and correct focus handling.
-   Spring-like dimension/content transitions.
-   Preserve selected tab across collapse/reopen and restart.
-   Avoid flicker when pointer crosses between island and panel.
-   Respect screen bounds and DPI scaling.

## Animation

-   Centralise hover/leave state transitions.
-   Cancel stale animations when state changes.
-   Avoid competing animation loops.
-   Frame-rate-aware rendering.
-   Pause/reduce animation when idle, occluded, or on battery saver.
-   Respect reduced-motion preferences.
-   Do not make hover the only way to access important functions.

## Themes

Implement: - Black. - Graphite. - Liquid-glass-inspired translucent
material. - Acrylic-like material on Windows 11 where supported. -
Candy-glass-inspired style. - Soft themes such as Rosé, Lavender, Peach,
and Sakura. - Custom accent colour. - Light/dark variants where
appropriate. - Adjustable transparency, blur, borders, shadows, corner
radius, and density.

Provide fallback materials when blur is unsupported or expensive. Use
precise typography, restrained highlights, consistent spacing, subtle
borders, and polished motion.

------------------------------------------------------------------------

# 6. Music and Now Playing

-   Detect active Windows media sessions using supported media-session
    APIs.
-   Support apps that publish Windows media metadata, including Spotify,
    browsers, Apple Music, YouTube Music, VLC, and compatible players.
-   Display title, artist, album, artwork, and playback status when
    available.
-   Play/pause, previous/next, seek/scrub where supported.
-   Show progress and duration.
-   Compact now-playing state in collapsed island.
-   Expanded music panel with artwork and controls.
-   Optional lyrics panel and synchronized lyrics.
-   A legitimate lyrics provider such as LRCLIB may be evaluated,
    subject to its terms and rate limits.
-   Handle missing artwork/metadata, unsupported controls, session
    changes, and disconnect/reconnect.
-   Never assume every player exposes every capability.

Lyrics must be optional. Distinguish synced from plain lyrics, handle
unavailable/mismatched lyrics, and cache only what is permitted.

Test Spotify, browser playback, and at least one local media player.
Verify controls, seek support, session switching, artwork fallback, and
reconnect.

------------------------------------------------------------------------

# 7. Clipboard Manager

Capture clipboard changes through supported Windows mechanisms: -
Text. - URLs/links. - Images. - File lists. - Other safe formats where
appropriate.

UI: - Category tabs, search, recent history, pins/favourites. - Copy
item back to clipboard. - Delete individual items and clear history. -
Safe previews. - Local persistence. - Configurable history size and
retention. - Pause/resume monitoring.

Privacy: - Do not capture while paused. - Provide exclusions for
password managers and user-selected apps where technically possible. -
Do not intentionally store credentials or sensitive content. - Allow
persistence to be disabled. - Protect local data using appropriate
Windows user-scoped protection if encryption is implemented. - Explain
what is stored and where. - Never transmit clipboard contents to a
server.

------------------------------------------------------------------------

# 8. File Shelf and Phone Transfer

## File shelf

-   Accept files dragged onto island.
-   Show temporary shelf with multiple files.
-   Show filename, type, size, and thumbnail when appropriate.
-   Preview safely.
-   Drag files back out to File Explorer or other apps through supported
    drag/drop APIs.
-   Remove, clear, and pin/keep actions.
-   Persist only according to user settings.
-   Handle missing, moved, or deleted source files.
-   Avoid silently duplicating large files.

## Phone transfer

-   Explicitly enabled by user.
-   Temporary QR pairing code.
-   Same local network.
-   Random, short-lived pairing token.
-   Explicit approval for every new device.
-   Send and receive files.
-   Transfer progress, cancellation, and completion.
-   Validate file size/type and available storage.
-   Use secure authenticated local transport where feasible.
-   Bind only to required interfaces.
-   Disable service when switched off.
-   Do not expose unauthenticated public upload endpoints.
-   Do not run on networks Windows identifies as Public by default.
-   Expire pairing tokens and transfer links.
-   No cloud account required.

------------------------------------------------------------------------

# 9. Notifications

-   Read/display Windows notifications only through supported,
    permission-compliant mechanisms.
-   Do not claim unrestricted access if Windows does not expose it.
-   Unified in-app list where supported.
-   Group by application.
-   Show icon, title, message preview, timestamp where available.
-   Open source app/notification where supported.
-   Per-app inclusion/exclusion where possible.
-   Respect Windows notification privacy and settings.
-   Avoid duplicate notifications.
-   Dismiss/clear only when APIs permit.
-   Keep content local.

------------------------------------------------------------------------

# 10. Reminders, Focus and Calls

## Reminders

-   One-time and recurring reminders.
-   Snooze and Done.
-   Configurable display over normal desktop work and fullscreen games.
-   Persist reminders and completion state.
-   Handle sleep/wake and missed reminders.
-   Local scheduling; no cloud account.

## Focus timer

-   Start, pause, resume, reset.
-   Configurable work/break durations.
-   Optional notification and sound.
-   Display in island and widget.
-   Persist sensibly across restart.

## Microphone and call awareness

-   Global microphone mute shortcut (proposed default Ctrl+Alt+M, user
    configurable).
-   Supported Windows audio device APIs.
-   Accurate mute-state indicator.
-   Detect microphone activity/call-like use only to the extent
    supported.
-   Call timer only when a reliable active capture/session signal
    exists.
-   Handle USB headset disconnect/reconnect.
-   Never silently unmute.
-   Clearly display active microphone device and mute state.
-   Do not claim every app can be globally muted if the API only mutes a
    device/endpoint.

------------------------------------------------------------------------

# 11. Widgets and Desktop Widget Engine

Each widget needs a model, view, settings schema, refresh policy, and
lifecycle.

## Widget catalogue

**Clock/time:** digital clock, analog clock, day clock with spaced
typography, world clocks, 12/24-hour preference, date, day/year
progress.

**Weather/environment:** weather, minimal weather, air quality, sun and
moon.

**Productivity:** to-do, quick note, countdown, focus timer, calculator.

**System/device:** CPU, GPU, RAM, battery/device battery where
accessible, screen time, play time today, PC stats.

**Network/information:** ping, website availability, currency rates.

**Media/personal:** photos, album artwork, spinning record/music widget.

## Desktop behaviour

-   Add through Settings or drag out of island.
-   Remain on desktop layer behind normal application windows.
-   Drag to position and resize supported widgets.
-   Lock/unlock position.
-   Change colour/theme.
-   Glass tile or text/transparent presentation where appropriate.
-   Multiple monitors.
-   Persist position, size, monitor association, and settings.
-   Recover if monitor disconnects.
-   Do not steal focus.
-   Context menu: configure, refresh, lock, hide, remove.

## Widget engineering

-   Do not create one heavy active process per widget.
-   Share data services and caches.
-   Use appropriate refresh intervals and event-driven updates.
-   Provide empty/error/offline states.
-   Make network-backed widgets optional and disclose providers.

------------------------------------------------------------------------

# 12. System Monitoring and Gaming Overlay

## System metrics

-   CPU utilisation.
-   GPU utilisation.
-   RAM usage.
-   CPU/GPU temperature only from reliable supported sensor interfaces.
-   Network throughput.
-   Optional disk activity.

Never invent temperatures. If unavailable, show "Unavailable".

## Gaming mode

-   Detect fullscreen/borderless game contexts using supported
    window/process/display information.
-   User options: hide island, show compact strip, or remain visible.
-   FPS only when reliable supported source exists.
-   CPU/GPU/RAM metrics.
-   Optional frametime graph if legitimate data source exists.
-   User-selected hotkeys.
-   No game-process injection.
-   Do not interfere with anti-cheat.
-   Do not promise FPS support for every game.
-   Prefer borderless/windowed fullscreen.
-   Explain exclusive fullscreen may prevent external overlays.

Keep polling modest and shared across widgets and overlay.

------------------------------------------------------------------------

# 13. Native Windows Shell (Out of Scope)

The native Windows 11 taskbar and Start menu must remain untouched. The
application never replaces, hides, restyles or modifies them, and never
disables or restarts Explorer. The island coexists with the desktop.

------------------------------------------------------------------------

# 14. Quick Controls and System Pop-ups

Where supported by Windows APIs: - Volume slider/mute. - Brightness
slider for supported displays. - Wi-Fi and Bluetooth status/quick
actions. - Night light shortcut/status where supported. - Focus/Do Not
Disturb status or shortcut where permitted. - Power mode status/shortcut
where supported. - Battery/charging and headphone connection pop-ups. -
Microphone mute state. - Screenshot and region snipping. - Screen
recording to MP4 with audio options where supported. - Colour picker
with user consent.

Do not pretend every setting is publicly controllable. For unsupported
controls, open the relevant Windows Settings page or use a documented
system action.

------------------------------------------------------------------------

# 15. Web Drawer and Browser Panels

-   Pin websites.
-   Open rounded drawer near/below island.
-   Back/forward/reload/close.
-   Picture-in-picture only where supported.
-   Evaluate WebView2.
-   Isolate web content from privileged app services.
-   Do not expose local file access or privileged commands to arbitrary
    websites.
-   Show origin clearly.
-   Remove pinned sites and clear site data.
-   Handle authentication and external links safely.

------------------------------------------------------------------------

# 16. Coding Agent Activity Monitor

Optional local integrations for Claude Code, Codex, Antigravity, Hermes,
and user-configured agents.

-   Show agent name and project/workspace label.
-   Show activity state only from explicit integrations or observable
    local events.
-   Show user-input/approval-needed state only when reliable.
-   Do not read or transmit source code contents.
-   Prefer opt-in local integrations, documented hooks, CLI events, or
    configured status files.
-   Provide a documented local protocol for custom agents.
-   Do not scrape private interfaces or bypass authentication.

------------------------------------------------------------------------

# 17. Streaming, OBS and Download Indicators

## Streaming

-   Optional Twitch/YouTube chat drawer.
-   Official APIs or supported web embeds.
-   Respect authentication and rate limits.
-   Do not store credentials insecurely.
-   Disabled until configured.

## OBS

-   Detect recording/streaming through supported OBS integration, such
    as explicitly configured WebSocket.
-   Show REC pill and elapsed time.
-   Never connect to unauthenticated remote OBS endpoints.

## Downloads/exports

-   Show progress only through supported integrations or registered
    local event sources.
-   Show source, filename, progress, completion, and failure where
    available.
-   Do not claim to monitor every browser download without integration.

------------------------------------------------------------------------

# 18. PC Deck --- Phone as a PC Remote

Advanced optional module: - Trackpad/pointer. - Music controls. - App
launcher. - Game mode. - Presentation/slides mode. - Movie mode.

Security: - Disabled by default. - Same trusted local network. - QR
pairing and short-lived token. - Explicit approval for each phone. -
Show connected devices and allow revocation. - No Public network
listener by default. - Authenticate every command and rate-limit
requests. - No arbitrary shell execution. - Allowlist remote commands. -
Immediate disconnect and kill switch.

A phone client can be a later separate project. First implement and test
the secure PC-side protocol.

------------------------------------------------------------------------

# 19. Settings, Profiles and Backup

Settings sections: - General. - Island. - Appearance. - Music. -
Clipboard. - File shelf. - Notifications. - Widgets. - Gaming. -
Quick controls. - Reminders. - Web drawer. - Agent
integrations. - Streaming. - Phone Deck. - Privacy. - Shortcuts. -
About.

Requirements: - Search settings. - Per-feature enable/disable. -
Profiles for complete configuration. - Optional automatic profile
switching by foreground app, only with consent. - Export/import
backup. - Validate imports and confirm before overwriting. - Restore
defaults. - Persist last selected island tab. - Version settings schema
and migrate safely.

------------------------------------------------------------------------

# 20. Privacy, Security and Reliability

## Privacy defaults

-   Local-first.
-   No account required for core features.
-   No telemetry/analytics by default.
-   No ads.
-   Never upload clipboard, notifications, files, screenshots, or media
    metadata.
-   Network features opt-in and clearly disclosed.
-   Privacy page lists data each feature reads/stores.

## Security

-   Windows-protected storage for secrets where needed.
-   No plaintext passwords.
-   Validate file paths and inputs.
-   Prevent path traversal.
-   Restrict local network services.
-   Authenticate local endpoints.
-   Apply request size/rate limits.
-   Avoid unsafe deserialisation.
-   Isolate WebView2.
-   Least privilege; no admin unless specifically justified.
-   Never execute arbitrary remote scripts.

## Reliability

-   Exception handling at process and feature boundaries.
-   Rotating diagnostic logs without private content.
-   Recover from media service restart, device changes, network loss,
    monitor changes, sleep/resume.
-   Atomic settings writes and database migrations.
-   Avoid losing clipboard/shelf data on crash.
-   Safe mode or launch with optional modules disabled.
-   Clean uninstall.

------------------------------------------------------------------------

# 21. Performance Requirements

The app must remain lightweight while idle.

Set measurable budgets and record actual measurements. Initial targets
are goals to validate, not guaranteed results: - Low idle CPU. - Low
idle memory. - No unjustified high-frequency polling. - No continuous
full-frame rendering while static. - No noticeable input lag. - Smooth
active animation, targeting display refresh rate when needed. - Avoid
unnecessary GPU wake-ups. - Reduce background work on battery saver. -
Share services across widgets. - Dispose event handlers, timers,
windows, and native resources.

Add diagnostics showing: - App memory. - CPU usage. - Active background
services. - Rendering/animation state. - Polling intervals. - Enabled
modules.

Never claim a memory figure unless measured on the target machine under
documented conditions.

------------------------------------------------------------------------

# 22. Accessibility and Internationalisation

-   Keyboard navigation for primary controls.
-   Accessible names and automation properties.
-   High contrast support where practical.
-   Reduced-motion support.
-   Text scaling and DPI support.
-   Do not rely on colour alone for status.
-   Respect Windows theme/accessibility settings.
-   Use resource files for localisation.
-   Format dates, times, numbers, and currency by locale.

------------------------------------------------------------------------

# 23. Testing and Quality Gates

## Automated tests

-   Core model tests.
-   Settings serialization/migration.
-   Database tests.
-   Animation state transitions.
-   Feature services with mocked platform interfaces.
-   Clipboard classification/retention.
-   File shelf lifecycle.
-   Reminder scheduling.
-   Widget layout persistence.
-   Network protocol authentication/validation.

## Manual tests

-   Cold launch/restart.
-   Hover/open/close.
-   Multiple monitors.
-   DPI/scaling changes.
-   Resolution changes.
-   Sleep/resume.
-   Laptop lid close/open.
-   Battery saver.
-   Wi-Fi disconnect/reconnect.
-   Bluetooth/audio reconnect.
-   Media session changes.
-   Clipboard text/images/files.
-   Drag/drop.
-   Fullscreen and borderless games.
-   Explorer restart.
-   App crash/recovery.
-   Uninstall/reinstall.

A phase is not complete until it builds, tests pass, manual steps are
documented, limitations are recorded, no critical regression exists,
docs are updated, and the Git diff is reviewed.

------------------------------------------------------------------------

# 24. Development Phases and Deliverables

Maintain `docs/ROADMAP.md` with checkboxes and evidence. Do not attempt
the whole product in one execution.

## Phase 0 --- Environment and architecture

-   Inspect environment and tools.
-   Verify SDK/tooling.
-   Create solution/projects.
-   Configure dependency injection, logging, settings, tests.
-   Create architecture docs.
-   Create Git repository only if absent and authorised.
-   Deliverable: clean app shell that builds and launches.

## Phase 1 --- Island foundation

-   Notch/floating modes.
-   Top-centre positioning.
-   Multi-monitor and DPI handling.
-   Hover expand/collapse.
-   Animation engine.
-   Theme engine.
-   Settings window and tray icon.
-   Persist state.
-   Deliverable: polished functional island shell.

## Phase 2 --- Core daily utilities

-   Media sessions.
-   Clipboard history.
-   Reminders/focus timer.
-   Notifications where supported.
-   Quick status pop-ups.
-   Deliverable: reliable daily utilities.

## Phase 3 --- File workflows

-   File shelf.
-   Drag-in/drag-out.
-   QR local phone transfer.
-   Secure pairing and transfer.
-   Deliverable: complete file shelf flow.

## Phase 4 --- Desktop widgets

-   Widget host/lifecycle.
-   Clock, world clock, weather, notes, to-do, photos, battery, focus
    timer, system stats.
-   Desktop pinning, drag, resize, lock, multi-monitor persistence.
-   Calculator, countdown, currency, ping, website check, air quality,
    sun/moon, screen/play time, progress, album art, spinning record.
-   Deliverable: modular widget catalogue.

## Phase 5 --- Gaming and monitoring

-   CPU/GPU/RAM metrics.
-   Sensor availability.
-   Game detection.
-   Compact strip/hide mode.
-   FPS only through supported source.
-   Deliverable: stable gaming overlay.

## Phase 6 --- Advanced integrations

-   Web drawer.
-   Coding agent activity.
-   OBS/streaming.
-   Download/export progress.
-   PC Deck protocol and phone pairing.
-   Screenshot/snipping/recording/colour picker.
-   Deliverable: advanced productivity/creator tools.

## Phase 7 --- Polish and release

-   Accessibility and DPI pass.
-   Performance profiling.
-   Security review.
-   Profiles and backup.
-   Installer/uninstaller.
-   Versioning/release notes.
-   GitHub Releases with installer/package assets.
-   Deliverable: release candidate and reproducible build instructions.

------------------------------------------------------------------------

# 25. GitHub and Release Workflow

Use the existing repository if configured. If no repository exists, ask
before creating a public repository unless the user has already
explicitly authorised it.

For each milestone: - Check `git status`. - Review diff. - Run relevant
tests. - Exclude secrets and local build outputs. - Commit with
descriptive message. - Push only to confirmed remote/branch. - Never
force-push. - Never rewrite published history. - Do not create a release
before build/tests pass.

For releases: - Semantic versioning. - Clean Release build. - Attach
actual installable package/installer. - Include SHA-256 checksum. -
Include release notes, supported Windows version,
install/upgrade/uninstall instructions, known limitations. - Verify
downloadable asset. - Never upload debug builds as production
releases. - Never include private signing keys/certificates.

------------------------------------------------------------------------

# 26. Documentation Requirements

Maintain: - `README.md`: overview, screenshots, features, prerequisites,
build/run. - `CLAUDE.md`: concise project rules and commands; do not
duplicate this entire specification. - `docs/PRODUCT_SPEC.md`: feature
scope and user-facing behaviour. - `docs/ARCHITECTURE.md`: modules,
dependencies, data flow, lifecycle. - `docs/WINDOWS_API_NOTES.md`: API
choices, OS support, limitations, official references. -
`docs/TEST_PLAN.md`: cases and results. - `docs/PRIVACY.md`: local data,
network features, permissions, retention. - `docs/ROADMAP.md`: phase
status and next steps. - `CHANGELOG.md`: user-visible changes per
release.

Document deferred, unavailable, partially implemented, and
external-provider-dependent features.

------------------------------------------------------------------------

# 27. Official Reference Sources

Use these as the initial reference set. Re-check current contents and
API versions when implementing.

## NotchPixel public product behaviour

-   Product: https://notchpixel.com/
-   Press kit/fact sheet: https://notchpixel.com/press
-   About/rendering description: https://notchpixel.com/about
-   Support/system requirements: https://notchpixel.com/support
-   Release history: https://notchpixel.com/updates
-   Desktop widgets:
    https://notchpixel.com/features/desktop-widgets-for-windows
-   Now Playing:
    https://notchpixel.com/features/now-playing-widget-for-windows
-   Clipboard:
    https://notchpixel.com/features/clipboard-manager-for-windows
-   FPS counter: https://notchpixel.com/features/fps-counter-for-windows
-   Dynamic Island guide:
    https://notchpixel.com/guides/dynamic-island-for-windows

## Microsoft Windows development

-   Windows app development: https://learn.microsoft.com/windows/apps/
-   WinUI 3: https://learn.microsoft.com/windows/apps/winui/
-   Windows App SDK:
    https://learn.microsoft.com/windows/apps/windows-app-sdk/
-   Windows App SDK requirements:
    https://learn.microsoft.com/windows/apps/windows-app-sdk/system-requirements
-   Win32 API: https://learn.microsoft.com/windows/win32/api/
-   Windows App SDK release notes:
    https://learn.microsoft.com/windows/apps/windows-app-sdk/release-notes/

## APIs and libraries

-   .NET: https://learn.microsoft.com/dotnet/
-   C#: https://learn.microsoft.com/dotnet/csharp/
-   Global media sessions:
    https://learn.microsoft.com/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessionmanager
-   Windows notifications:
    https://learn.microsoft.com/windows/apps/develop/notifications/
-   Windows Performance Toolkit:
    https://learn.microsoft.com/windows-hardware/test/wpt/
-   WebView2: https://learn.microsoft.com/microsoft-edge/webview2/
-   SQLite: https://www.sqlite.org/docs.html
-   SkiaSharp: https://learn.microsoft.com/dotnet/api/skiasharp

NotchPixel's public pages do not prove every feature is available
through public Windows APIs. Validate each integration independently.

------------------------------------------------------------------------

# 28. First Execution Prompt

Start now, but execute **only Phase 0 and the first vertical slice of
Phase 1**.

1.  Inspect machine and repository.
2.  Report environment and prerequisites.
3.  Confirm supported .NET/Windows App SDK combination using current
    Microsoft documentation.
4.  Propose architecture and explain any deviations from this
    specification.
5.  Create solution structure and concise `CLAUDE.md`.
6.  Build a minimal WinUI 3 app shell.
7.  Implement the first working island:
    -   Top-centre placement.
    -   Notch and floating modes.
    -   Rounded black/graphite appearance.
    -   Hover expansion/collapse.
    -   Smooth animation.
    -   Multi-monitor and DPI-aware positioning.
    -   Settings to change mode and theme.
8.  Add tests for core state and settings persistence.
9.  Build and launch on Windows 11.
10. Record actual test results and limitations.
11. Update `docs/ROADMAP.md` with completed work and exact next tasks.

Do not start the entire feature catalogue in this first execution.

## First milestone success criterion

A real Windows 11 desktop application launches and displays a polished,
responsive, animated island. It must not be a static mock-up.

At completion report: - What was created. - Files changed. - Build
result. - Tests run and results. - How to run the app. - Known
limitations. - Next phase.
