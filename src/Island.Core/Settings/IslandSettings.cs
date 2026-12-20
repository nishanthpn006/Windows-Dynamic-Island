namespace Island.Core.Settings;

public enum IslandMode { Pill, Notch }

public enum IslandTheme { Black, Graphite, Glass }

public enum MediaDisplay { PlayingAndPaused, PlayingOnly }

public enum NotificationDisplay { ExpandIsland, StayCompact }

public enum LyricsTextSize { Small, Medium, Large }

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

    // Island behaviour and appearance. Percentages are of the built-in size or speed.
    public bool HoverToOpen { get; init; } = true;
    public int HoverPercent { get; init; } = 100;
    public int SizePercent { get; init; } = 100;
    public int CornerRadius { get; init; } = 28;
    public int AnimationSpeedPercent { get; init; } = 100;
    public int OpacityPercent { get; init; } = 100;

    // Music.
    public bool ShowArtwork { get; init; } = true;
    public bool ShowPlaybackControls { get; init; } = true;
    public bool ShowProgress { get; init; } = true;
    public bool LyricsEnabled { get; init; } = true;
    public bool LyricsPreferSynced { get; init; } = true;
    public LyricsTextSize LyricsTextSize { get; init; } = LyricsTextSize.Medium;
    public bool LyricsAutoScroll { get; init; } = true;

    // Notifications and clipboard.
    public IReadOnlyList<string>? NotificationExcludedApps { get; init; }
    public bool CommunicationEnabled { get; init; } = true;
    public IReadOnlyList<string>? ClipboardExcludedApps { get; init; }

    // Controls, shortcuts and websites.
    public IReadOnlyList<string>? ControlOrder { get; init; }
    public bool ShowPowerModes { get; init; } = true;
    public string HotkeyLetter { get; init; } = "I";
    public int MaxPinnedSites { get; init; } = 8;
}
