# Phase 4: Widgets and System Monitoring

> **For agentic workers:** use superpowers:executing-plans task by task, with
> test-driven-development.

**Goal:** show system, network, clock and weather widgets in the island without
changing how Phases 1–3 behave.

**Architecture:** calculations and formatting in `Island.Core` (no Windows
types), Windows readings in `Island.Platform.Windows` behind Core interfaces,
one `WidgetsView` in `Island.App`. One sampling timer, running only while the
widgets are on screen.

**Spec:** [Phase 4 specification](../specs/2026-12-20-phase-4-spec.md)

**Branch:** `feature/phase-4-widgets-monitoring`. No push or merge without the
owner's approval.

## Decisions that need approval

| # | Decision | Proposed | Why |
|---|---|---|---|
| D1 | Where widgets live | A sixth tab, **Widgets**, 420x336 like the list tabs, scrolling. Compact widgets sit two per row, expanded ones take a row. Tab padding shrinks so six fit | Home stays for media; the island stays compact |
| D2 | Collapsed pill | When idle (today blank) it shows the time, and a battery warning at 20% or less on battery. Both can be turned off. Media and notifications keep priority | The only always-visible part |
| D3 | When anything is measured | Only while the Widgets tab is open and visible; default every 2 s (1–10 s). Graphs hold the last 60 samples and start empty on each opening. Collapsed: only the clock's once-a-minute timer and Windows battery events | Idle cost stays near zero |
| D4 | Sources, no new packages | CPU `GetSystemTimes`; RAM `GlobalMemoryStatusEx`; GPU names from DXGI, load and memory from the `GPU Engine` / `GPU Adapter Memory` counters through `pdh.dll`; battery `PowerManager`; network `System.Net.NetworkInformation` | All work without administrator rights |
| D5 | Weather | **Open-Meteo**, **off by default**, you type a city (its geocoding API), fetched only while the widget is shown and the cache is older than 30 min (15–180). Shows "Weather data by Open-Meteo.com" | No key, no account, no device location |
| D6 | Settings file | A nested `Widgets` object inside `settings.json`, format version unchanged, so existing files load with widget defaults | No migration |

**D5 consequences.** This is the first time the app sends anything off the PC:
the city name you type, then its coordinates, plus your IP address as with any
web request. Open-Meteo's free tier is for **non-commercial use only** (10,000
calls a day, data under CC BY 4.0). If you ever sell the app, weather needs a
paid plan or must be removed. MET Norway was the alternative; it requires contact
details in every request, so it is not proposed.

**Known accuracy limits.** CPU is busy time, which can differ from Task
Manager's frequency-weighted "utility". GPU load is the busiest engine type per
adapter; where Windows has no counter the widget says "Unavailable".

## Global Constraints

- The taskbar and Start menu are never modified. No appbar.
- No new NuGet packages. Core stays `net10.0`. `TreatWarningsAsErrors`.
- A value that cannot be read is shown as unavailable, never as 0 or a guess.
- No packet capture. City names, coordinates and network names are not logged.
- Only weather makes network requests, and only when turned on.
- Anything on a timer, thread, handle or subscription stops when its window closes.

## Review Focus

- Waking from sleep: the first CPU and network sample spans hours; expect one
  discarded sample, not a spike.
- The discrete GPU powering down or its counter instances vanishing mid-read.
- A VPN or second adapter taking the default route while the widget is open.
- A hand-edited `settings.json` with unknown, duplicate or missing widgets.
- Closing the island while a weather request is in flight.

## Tasks

Each task: write the tests, watch them fail, implement, run
`dotnet test --solution Island.slnx -c Release`, build Release with no
warnings, commit.

### M1: CPU, RAM, GPU

Files: `Core/Widgets/{Metrics,SampleHistory}.cs`,
`Platform/Widgets/{CpuMemoryReader,GpuReader}.cs`,
`App/Island/{WidgetsView.xaml(.cs),WidgetCard.cs,WidgetsFeature.cs}`, the tab in
`IslandTabs.cs`, `IslandContentView`, `IslandWindow`.

Interfaces:
- `record CpuTimes(ulong Idle, ulong Kernel, ulong User)`;
  `static double? Metrics.Cpu(CpuTimes? previous, CpuTimes current)` (kernel includes idle)
- `record MemoryReading(ulong Total, ulong Available)` with `Used`, `Percent`
- `record GpuEngineSample(long Luid, string Engine, double Percent)`;
  `static double? Metrics.Gpu(long luid, IEnumerable<GpuEngineSample>)` (sum per
  engine type, take the largest, cap 100; no samples is null)
- `record GpuReading(long Luid, string Name, double? Percent, ulong? DedicatedUsed, ulong? DedicatedTotal)`
- `class SampleHistory(int capacity = 60)`: `Add(double?)`, `Values`, `Clear()`

Tests (`MetricsTests`): normal, first sample, counters going backwards, zero
interval; memory sums with zero total; two adapters, missing counters, over 100.

### M2: Battery

`Core/Widgets/Battery.cs`, `Platform/Widgets/BatteryReader.cs`.
`record BatteryReading(bool Present, int? Percent, bool Charging, bool OnExternalPower)`;
`Battery.Describe(reading)`; `Battery.IsLow(reading)` (present, not on external
power, ≤ 20). Event `Changed` from `PowerManager`; unsubscribed on dispose.
Tests: charging, discharging, full, no battery, unknown percentage.

### M3: Network

`Core/Widgets/Network.cs`, `Platform/Widgets/NetworkReader.cs`.
`record NetworkSample(string? Id, string Name, string Kind, long Received, long Sent, TimeSpan At)`;
`record NetworkSpeed(double Down, double Up)`;
`static NetworkSpeed? Network.Speed(NetworkSample? previous, NetworkSample current)`
(null on first sample, changed interface, backwards counters, gap over 30 s);
`Format.Speed(double bytesPerSecond, SpeedUnit unit)` with `Auto | Kilobytes | Megabytes`.
The active interface is the up, non-loopback one with a default gateway; re-chosen
on `NetworkChange.NetworkAddressChanged`.
Tests: speeds, disconnect, interface change, invalid counters, unit boundaries.

### M4: Clock and date

`Core/Widgets/ClockText.cs`; `CompactView`, `WidgetsFeature`.
`ClockText.Time(DateTime, ClockFormat, bool seconds, CultureInfo)` with
`ClockFormat.System | Hours12 | Hours24`; `ClockText.Date(DateTime, CultureInfo)`;
`ClockText.UntilNextTick(DateTime, bool seconds)`. One-shot timer aligned to the
next minute (second only when seconds show and it is visible); time zone cache
cleared on `WM_TIMECHANGE`.
Tests: 12/24/system, midnight and noon, date in two cultures, tick delay.

### M5: Weather (skipped if D5 is refused)

`Core/Weather/{Weather,WeatherService,WeatherCache}.cs`, `HttpClient` injected.
`record Place(string Name, string Country, double Latitude, double Longitude)`;
`record WeatherReport(double Celsius, int Code, DateTimeOffset FetchedAt)`;
`Task<IReadOnlyList<Place>> Search(string city, CancellationToken)`;
`Task<WeatherReport?> Get(Place, CancellationToken)`; stale after twice the
interval; `Retry-After` / HTTP 429 backs off; 10 s timeout. Cache written with
`SafeFile`. Tests use a fake handler: success, offline, 429, bad JSON, cache,
stale, corrupt cache.

### M6: Widget management

`Core/Widgets/WidgetConfig.cs`.
`enum WidgetKind { Cpu, Memory, Gpu, Battery, Network, Clock, Date, Weather }`;
`record WidgetItem(WidgetKind Kind, bool Enabled, bool Expanded)`;
`WidgetList.Normalize(IReadOnlyList<WidgetItem>?)` (defaults for missing,
duplicates dropped), `Move(list, kind, step)`, `Defaults`. Cards in chosen order,
compact or expanded, keyboard reachable, empty state when all are off.
Tests: enable, reorder ends, normalize, visible set drives which readers sample.

### M7: Settings and reliability

`IslandSettings.Widgets`: items, monitoring on, refresh seconds (clamp 1–10),
graphs, GPU LUID filter (by adapter name; "All" default), network on and unit,
clock format, seconds, date, clock in pill, battery warning, weather on, place,
interval (15–180). A "Widgets" section in `SettingsWindow` with per-widget
toggle, size, up/down and "Restore widget defaults".
Tests: round trip, old file without `Widgets`, corrupt values clamped, restore.

### M8: Performance, regression, delivery

`scripts/verify-phase4.ps1` (tab, cards, values compared with
`Get-CimInstance`/counters, settings, hidden means no sampling). Run it and
`verify-island`, `verify-media`, `verify-phase3`. Measure private working set and
CPU time collapsed and open; 200 open/close cycles for handle and memory growth.
Fresh-context branch review, README, ARCHITECTURE, ROADMAP, pull request.

Manual only: unplugging the charger, a real time change, sleep and resume.
