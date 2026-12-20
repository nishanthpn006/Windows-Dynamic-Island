# Phase 3: Clipboard, File Shelf and Quick Controls

> **For agentic workers:** use superpowers:executing-plans (or
> subagent-driven-development) task by task, with test-driven-development.

**Goal:** add a clipboard history, a file reference shelf and quick controls to
the island without changing how Phase 1 and 2 behave.

**Architecture:** rules and stores in `Island.Core` (no Windows types), Windows
calls in `Island.Platform.Windows` behind interfaces declared in Core, views in
`Island.App`. Everything is event-driven; nothing new runs while collapsed except
the clipboard listener.

**Spec:** [Phase 3 specification](../specs/2026-12-20-phase-3-spec.md)

**Branch:** `feature/phase-3-clipboard-shelf-controls`. No push or merge without
the owner's approval.

## Decisions that need approval

| # | Decision | Proposed | Why |
|---|---|---|---|
| D1 | Expanded size | A tab row (Home, Clipboard, Files, Controls, Notifications). Home is 420x192 (today's 160 plus tabs); the other tabs are 420x336. The window grows to fit; click-through still follows the pill | Lists do not fit in 160 |
| D2 | Clipboard monitoring default | **Off**, with a "Turn on" button in the empty Clipboard tab | It records what you copy |
| D3 | History on disk | Encrypted for the Windows user with DPAPI (`CryptProtectData`, no package) | History can hold private text |
| D4 | Brightness | DDC/CI (`dxva2`) for external monitors, the `\\.\LCD` control codes for a laptop panel; no package. If the panel route fails on this PC, stop and ask about `System.Management` | Avoids a dependency |
| D5 | Notifications tab | Shows only what is queued now; no history is stored | The Phase 2 privacy rule |
| D6 | Keyboard focus | Clicking the search box or the file picker button lets the island take focus; it gives it back on close | The window is otherwise non-activating, so typing would go elsewhere |

No new NuGet packages.

## Global Constraints

- The taskbar and Start menu are never modified. No appbar.
- Clipboard text, images and file paths are never logged. No network code.
- Original files are never moved, renamed, deleted or written.
- A shortcut that only opens a Settings page is drawn as a link with an
  "opens Settings" icon, never as a switch or an on/off state.
- `TreatWarningsAsErrors`; central package versions; Core stays `net10.0`.
- Anything on a timer, thread or subscription stops when its window closes.
- `IslandSettings.Version` stays 1; new fields have defaults, so existing
  settings files load unchanged.
- Each task ends with `dotnet build Island.slnx -c Release` (0 warnings),
  `dotnet test --solution Island.slnx -c Release`, a diff review and a commit.

## Review Focus

1. A password manager or another app marks a copy as private: it is not recorded
   (Task 1).
2. Copying a huge image or megabytes of text: the island stays responsive and
   skips what is over the limit (Task 1).
3. A store file that is half written, corrupt or from another Windows user: it is
   set aside, the app starts, nothing is overwritten (Tasks 1, 2).
4. A shelf path on an unplugged drive or a dead network share: opening the tab
   does not freeze (Task 2).
5. A file dragged over the collapsed island, or a picker open: the island does
   not close underneath the user (Task 2).

---

### Task 1 (M1): Clipboard manager, with the tab shell

**Files**
- Create: `src/Island.Core/Clipboard/{ClipboardHistory,ClipboardRules,ClipboardStore}.cs`,
  `src/Island.Core/Storage/{SafeFile,IDataProtector}.cs`,
  `src/Island.Platform.Windows/Clipboard/WindowsClipboard.cs`,
  `src/Island.Platform.Windows/Storage/DpapiProtector.cs`,
  `src/Island.App/Island/ClipboardView.xaml(.cs)`
- Modify: `IslandLayout.cs`, `IslandContentView.xaml(.cs)`, `IslandWindow.xaml.cs`,
  `IslandSettings.cs`, `SettingsStore.cs` (use `SafeFile`), `SettingsWindow.xaml(.cs)`,
  `App.xaml.cs`
- Test: `tests/Island.Core.Tests/{ClipboardHistoryTests,ClipboardRulesTests,ClipboardStoreTests}.cs`,
  `IslandLayoutTests.cs`

**Interfaces produced**
- `enum ClipboardKind { Text, Image }`;
  `record ClipboardEntry(Guid Id, ClipboardKind Kind, string? Text, byte[]? Png, DateTimeOffset CopiedAt, bool Pinned)`
- `ClipboardHistory(int limit, TimeProvider time)`: `Add(ClipboardCapture)`,
  `Pin(Guid, bool)`, `Remove(Guid)`, `Clear()`, `Find(string query, ClipboardKind?)`,
  `Entries` (pinned first, then newest), `event Changed`
- `record ClipboardCapture(string? Text, byte[]? Png, IReadOnlySet<string> Formats, string? DwordFlag)`
- `ClipboardRules.Accept(ClipboardCapture, IslandSettings) : bool`
- `interface IClipboardSource : IDisposable { event Action<ClipboardCapture>? Copied; void SetEnabled(bool); Task<bool> SetAsync(ClipboardEntry); }`
- `interface IDataProtector { byte[] Protect(byte[]); byte[] Unprotect(byte[]); }`
- `SafeFile.Write(string path, byte[])` (temporary file, then swap) and `SafeFile.SetAside(string path)`
- `enum IslandTab { Home, Clipboard, Files, Controls, Notifications }`;
  `IslandLayout.Shape(IslandMode, double progress, double expandedHeight)`
- Settings: `ClipboardEnabled=false`, `ClipboardText=true`, `ClipboardImages=true`,
  `ClipboardLimit=50` (10 to 200), `ClipboardExcludeSensitive=true`

**Rules**
- Listener: `AddClipboardFormatListener` on the island window; no polling.
- Busy clipboard: retry `OpenClipboard` 5 times, 40 ms apart, then give up quietly.
- Skipped when the copy carries `ExcludeClipboardContentFromMonitorProcessing`,
  `Clipboard Viewer Ignore` or `CanIncludeInClipboardHistory`=0; with exclusions
  on, also PEM private keys and Luhn-valid 13 to 19 digit numbers.
- Text over 100,000 characters and images over 32 MB raw or 8192 px are skipped.
- Images: `PNG` format if present, else `CF_DIB` converted to PNG with the
  Windows imaging APIs.
- Content already in the history moves to the top instead of being added twice.
- The limit counts unpinned entries; at most 50 can be pinned. Total images on
  disk stay under 100 MB, oldest unpinned dropped first.
- "Clear all" asks to confirm and removes pinned entries too.

**Tests (written first)**
- [ ] `Same_text_copied_twice_is_one_entry`, `Recopy_moves_to_top`
- [ ] `Limit_drops_oldest_unpinned`, `Pinned_survive_the_limit`, `Remove_and_clear`
- [ ] `Find_filters_by_text_and_kind`
- [ ] `Private_formats_are_rejected`, `Cannot_include_flag_zero_is_rejected`,
  `Private_key_and_card_number_are_rejected`, `Oversize_text_is_rejected`,
  `Disabled_kind_is_rejected`
- [ ] `Store_round_trips_pins_and_images`, `Corrupt_store_is_set_aside`,
  `File_is_not_readable_as_plain_text` (with a fake protector), `Clear_erases_the_file`
- [ ] `Region_covers_the_taller_tabs`

**Verify on the desktop:** copy text and an image in another app, click an entry
and paste it, search, filter, pin, restart. Back up and restore the clipboard
text around scripted checks. Commit: `Add clipboard history and island tabs`.

### Task 2 (M2): File shelf

**Files**
- Create: `src/Island.Core/Shelf/{FileShelf,ShelfStore}.cs`,
  `src/Island.Platform.Windows/Shelf/WindowsShelfFiles.cs`,
  `src/Island.App/Island/ShelfView.xaml(.cs)`
- Modify: `IslandStateMachine.cs`, `IslandController.cs`, `IslandWindow.xaml(.cs)`,
  `IslandContentView.xaml(.cs)`, settings files
- Test: `FileShelfTests.cs`, `ShelfStoreTests.cs`, `IslandStateMachineTests.cs`

**Interfaces**
- Consumes: `SafeFile`, `IslandTab`
- `record ShelfItem(string Path, DateTimeOffset AddedAt)`;
  `enum ShelfStatus { Available, Missing, Inaccessible }`
- `FileShelf.Add(IEnumerable<string>) : int` (number added), `Remove(string)`,
  `Clear()`, `Items`, `event Changed`
- `interface IShelfFiles { Task<ShelfFileInfo> InspectAsync(string path, CancellationToken); bool Open(string path); Task<byte[]?> ThumbnailAsync(string path); }`
- `IslandInput.Hold` / `Release`: a held island stays open until released; then
  the pointer position decides
- Settings: `ShelfPersist=true`, `ShelfThumbnails=true`

**Rules**
- Stores full paths only; duplicates compare case-insensitively; limit 100;
  folders are ignored.
- Inspected when the Files tab opens, off the UI thread, 2 s timeout per item,
  no file watchers. A moved or renamed file shows as Missing, with Remove.
- Open uses the shell's default verb, so Windows' own warnings still apply.
- Picker: `Microsoft.Windows.Storage.Pickers.FileOpenPicker`, multiple selection.
- Drag over the closed island opens it on Files and holds it until drop or leave.
  Drop offers "link" only, never "move".
- **First step is a probe:** confirm a drop from Explorer reaches the
  non-activating, region-clipped window. If it does not, stop and report.

**Tests**
- [ ] `Adds_several_and_ignores_duplicates_by_case`, `Limit_is_respected`,
  `Remove_and_clear`
- [ ] `Store_round_trips`, `Not_persisted_when_off`, `Corrupt_store_is_set_aside`
- [ ] `Missing_and_inaccessible_are_reported` (fake `IShelfFiles`)
- [ ] `Original_files_are_unchanged` (hash and timestamps before and after add,
  remove, clear)
- [ ] `Held_island_ignores_pointer_exit_and_close_delay`, `Release_closes_when_pointer_is_away`

Commit: `Add the file shelf`.

### Task 3 (M3): Quick controls

**Files**
- Create: `src/Island.Core/Controls/{Controls,Shortcuts}.cs`,
  `src/Island.Platform.Windows/Controls/{AudioService,BrightnessService,ShortcutLauncher}.cs`,
  `src/Island.App/Island/ControlsView.xaml(.cs)`
- Test: `ControlsTests.cs`, `ShortcutsTests.cs`

**Interfaces**
- `interface IAudioService : IDisposable { AudioState? Current { get; } event Action? Changed; void SetLive(bool); void SetVolume(double); void SetMuted(bool); }`,
  `record AudioState(double Volume, bool Muted)`; `null` means no output device
- `interface IBrightnessService { Task<int?> GetAsync(string monitorId); Task<bool> SetAsync(string monitorId, int percent); }`;
  `null` means unsupported
- `record Shortcut(string Id, string Label, string Target)` and `Shortcuts.All`:
  `ms-settings:network-wifi`, `ms-settings:bluetooth`,
  `ms-settings:network-airplanemode`, `ms-settings:nightlight`,
  `ms-settings:notifications` (Do Not Disturb), `ms-settings:`, `taskmgr.exe`
- Settings: `ShowVolume=true`, `ShowBrightness=true`, `HiddenShortcuts=[]`

**Rules**
- Core Audio endpoint volume and its change callback, subscribed only while the
  tab is visible; a changed default device is picked up.
- Brightness applies to the island's monitor, on a background thread, sending
  only the latest slider value. Unsupported shows a disabled slider and why.
- Only volume, mute and brightness are controls; the rest are shortcuts.

**Tests**
- [ ] `Volume_is_clamped_to_0_100`, `Only_the_latest_value_is_sent`,
  `No_device_and_unsupported_display_are_reported`
- [ ] `Shortcut_targets_are_the_fixed_list`, `Hidden_shortcuts_are_left_out`

**Verify on the desktop:** volume and mute against the Windows flyout (restore
the starting level), brightness, each shortcut. Commit: `Add quick controls`.

### Task 4 (M4): Unified interface

**Files:** `IslandContentView`, `IslandWindow.xaml.cs`, `Coordinator.cs`,
`Presentation.cs`, `CoordinatorTests.cs`

**Rules**
- A new notification still covers any tab and returns to the previous one when
  the queue empties; a pinned, hovered or held island is never taken over.
- A media peek shows Home. Opening by hover returns to the last tab used.
- Keyboard: Ctrl+Tab and arrows move between tabs, Tab moves within one, Escape
  closes. Every control has an automation name.
- Tab changes animate height and fade; reduced motion switches at once.

**Tests:** [ ] `Notification_covers_a_tab_and_returns_to_it`,
`Peek_does_not_change_a_held_island`, `Media_peek_shows_home`

Commit: `Unify the island's tabs`.

### Task 5 (M5): Settings, storage and reliability

- [ ] Group the new settings in the settings window, with Clear history and
  Clear shelf; clamp every number and ignore unknown shortcut ids
  (`SettingsStoreTests`: old file loads with new defaults, bad values are clamped)
- [ ] Save failures show in the island or settings instead of being swallowed
- [ ] Audit disposal and unsubscription; open and close each tab 200 times and
  compare handles and private memory
- [ ] Commit: `Harden Phase 3 settings and storage`

### Task 6 (M6): Testing and regression

- [ ] `scripts/verify-phase3.ps1`: tabs, clipboard, shelf and controls, using a
  temporary `--data-dir`
- [ ] Run `verify-island.ps1` (both modes) and `verify-media.ps1`; tray menu,
  notification queue, dismissal and privacy with test toasts
- [ ] Measure idle CPU and memory with monitoring on, and while media plays
- [ ] Update README, ARCHITECTURE, ROADMAP; whole-branch review; report

## Not verified before this phase

WhatsApp and Edge notification reception are deferred by the owner and still
open.
