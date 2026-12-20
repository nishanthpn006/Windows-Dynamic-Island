namespace Island.Core.Controls;

/// <summary>A button that opens part of Windows. It changes nothing itself.</summary>
public sealed record Shortcut(string Id, string Label, string Target, string Glyph);

public static class Shortcuts
{
    public static IReadOnlyList<Shortcut> All { get; } =
    [
        new("wifi", "Wi-Fi", "ms-settings:network-wifi", "\uE701"),
        new("bluetooth", "Bluetooth", "ms-settings:bluetooth", "\uE702"),
        new("airplane", "Airplane", "ms-settings:network-airplanemode", "\uE709"),
        new("nightlight", "Night light", "ms-settings:nightlight", "\uE708"),
        new("dnd", "Do not disturb", "ms-settings:notifications", "\uE7ED"),
        new("settings", "Settings", "ms-settings:", "\uE713"),
        new("taskmanager", "Task Manager", "taskmgr.exe", "\uE9D9"),
    ];

    public static IReadOnlyList<Shortcut> Visible(IReadOnlyCollection<string>? hidden) =>
        hidden is null ? All : [.. All.Where(s => !hidden.Contains(s.Id))];
}
