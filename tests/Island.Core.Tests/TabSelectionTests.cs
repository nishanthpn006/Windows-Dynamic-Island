namespace Island.Core.Tests;

public class TabSelectionTests
{
    [Fact]
    public void Peek_shows_home_and_the_last_tab_returns()
    {
        var tabs = new TabSelection { Selected = IslandTab.Files };
        tabs.Peeking = true;
        Assert.Equal(IslandTab.Home, tabs.Shown);
        tabs.Peeking = false;
        Assert.Equal(IslandTab.Files, tabs.Shown);
    }

    [Theory]
    [InlineData(IslandTab.Home, -1, IslandTab.Audio)]
    [InlineData(IslandTab.Audio, 1, IslandTab.Home)]
    [InlineData(IslandTab.Home, 1, IslandTab.Websites)]
    [InlineData(IslandTab.Notifications, 1, IslandTab.Communication)]
    [InlineData(IslandTab.Controls, 1, IslandTab.Shortcuts)]
    public void Moving_wraps_round(IslandTab from, int step, IslandTab to)
    {
        var tabs = new TabSelection { Selected = from };
        tabs.Move(step);
        Assert.Equal(to, tabs.Selected);
    }
}
