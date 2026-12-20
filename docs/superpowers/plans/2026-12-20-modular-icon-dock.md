# Modular Icon Dock (Dark Glass) plan

References: the NotchPixel screenshots the user attached on 2026-12-20. No new packages; Core/Platform services are reused.

1. Shell: icon dock (Home/music, Notifications, Clipboard, Files, Widgets, Controls; Settings gear), in-window tooltips,
   dot indicator, glass surface with 1px border, fade+slide swap (off with reduced motion). Heights 232 / 336.
2. Quick Controls: vertical brightness and volume bars, 3-column tiles; real state for mute, Wi-Fi, Bluetooth only.
3. Widgets: 2-column dashboard (week calendar, time, weather, battery, one system tile with sparklines). Order,
   enabled, large and graphs settings still apply.
4. Music: artwork, transport, progress, volume, artwork tint.
5. Clipboard, Files, Notifications: card styling, same actions.

Not included (no existing feature): browser shortcuts, headphones panel, battery section, focus timer, power modes, mic.
Blur is simulated: a real backdrop would not follow the window region.
