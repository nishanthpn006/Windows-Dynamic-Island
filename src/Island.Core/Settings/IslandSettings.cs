namespace Island.Core.Settings;

public enum IslandMode { Pill, Notch }

public enum IslandTheme { Black, Graphite }

/// <summary>Everything the user can configure. Offsets are in DIPs.</summary>
public sealed record IslandSettings(
    int Version = IslandSettings.CurrentVersion,
    IslandMode Mode = IslandMode.Pill,
    IslandTheme Theme = IslandTheme.Black,
    int HorizontalOffset = 0,
    int VerticalOffset = 0,
    string? MonitorId = null,
    bool HideInFullscreen = true,
    bool ReduceMotion = false)
{
    public const int CurrentVersion = 1;
}
