namespace Island.Core.Settings;

public enum IslandMode { Pill, Notch }

public enum IslandTheme { Black, Graphite }

public enum MediaDisplay { PlayingAndPaused, PlayingOnly }

public enum NotificationDisplay { ExpandIsland, StayCompact }

/// <summary>Everything the user can configure. Offsets are in DIPs.</summary>
public sealed record IslandSettings(
    int Version = IslandSettings.CurrentVersion,
    IslandMode Mode = IslandMode.Pill,
    IslandTheme Theme = IslandTheme.Black,
    int HorizontalOffset = 0,
    int VerticalOffset = 0,
    string? MonitorId = null,
    bool HideInFullscreen = true,
    bool ReduceMotion = false,
    bool MediaEnabled = true,
    bool MediaAutoExpand = false,
    MediaDisplay MediaDisplay = MediaDisplay.PlayingAndPaused,
    bool NotificationsEnabled = true,
    int NotificationSeconds = 5,
    bool NotificationPreviews = true,
    NotificationDisplay NotificationDisplay = NotificationDisplay.ExpandIsland,
    bool ClipboardEnabled = false,
    bool ClipboardText = true,
    bool ClipboardImages = true,
    int ClipboardLimit = 50,
    bool ClipboardExcludeSensitive = true,
    bool ShelfPersist = true,
    bool ShelfThumbnails = true,
    bool ShowVolume = true,
    bool ShowBrightness = true,
    IReadOnlyList<string>? HiddenShortcuts = null,
    int LeaveDelayMilliseconds = 300)
{
    public const int CurrentVersion = 1;

    [System.Text.Json.Serialization.JsonConverter(typeof(WidgetSectionConverter))]
    public Widgets.WidgetSettings Widgets { get; init; } = new();
}
