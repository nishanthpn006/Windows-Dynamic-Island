namespace Island.Core;

/// <summary>In the order of the icons along the top of the island.</summary>
public enum IslandTab { Home, Websites, Notifications, Communication, Files, Clipboard, Notes, Widgets, Controls, Shortcuts, Audio }

/// <summary>Which tab is showing. An island that opened by itself shows Home, without forgetting the user's.</summary>
public sealed class TabSelection
{
    private static readonly int Count = Enum.GetValues<IslandTab>().Length;

    public IslandTab Selected { get; set; }
    public bool Peeking { get; set; }
    public IslandTab Shown => Peeking ? IslandTab.Home : Selected;

    public void Move(int step) => Selected = (IslandTab)((((int)Selected + step) % Count + Count) % Count);
}
