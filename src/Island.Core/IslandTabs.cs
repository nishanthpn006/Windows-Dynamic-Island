namespace Island.Core;

public enum IslandTab { Home, Clipboard, Files, Controls, Widgets, Notifications }

/// <summary>Which tab is showing. An island that opened by itself shows Home, without forgetting the user's.</summary>
public sealed class TabSelection
{
    private static readonly int Count = Enum.GetValues<IslandTab>().Length;

    public IslandTab Selected { get; set; }
    public bool Peeking { get; set; }
    public IslandTab Shown => Peeking ? IslandTab.Home : Selected;

    public void Move(int step) => Selected = (IslandTab)((((int)Selected + step) % Count + Count) % Count);
}
