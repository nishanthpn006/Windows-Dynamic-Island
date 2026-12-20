using Island.Core.Clipboard;
using Island.Core.Controls;
using Island.Core.Layout;
using Island.Core.Notifications;
using Island.Core.State;

namespace Island.Core.Tests;

public class RedesignTests
{
    private sealed class Timer : IDelayScheduler
    {
        private Action? _elapsed;
        public void Start(TimeSpan delay, Action elapsed) => _elapsed = elapsed;
        public void Cancel() => _elapsed = null;
        public void Fire() => _elapsed!();
    }

    private static NotificationItem Item(uint id, string title = "t") => new(id, "app", title, "body");

    [Fact]
    public void A_shown_notification_stays_in_the_recent_list_newest_first()
    {
        var timer = new Timer();
        var queue = new NotificationQueue(timer);
        queue.Add(Item(1));
        queue.Add(Item(2));
        queue.Add(Item(1, "edited"));
        timer.Fire();
        Assert.Equal([(2u, "t"), (1u, "edited")], queue.Recent.Select(r => (r.Item.Id, r.Item.Title)));
    }

    [Fact]
    public void Removing_and_clearing_empty_the_recent_list()
    {
        var queue = new NotificationQueue(new Timer());
        int changes = 0;
        queue.Add(Item(1));
        queue.Add(Item(2));
        queue.Dismiss(); // 1 times out or is closed; 2 shows
        queue.Changed += () => changes++;
        queue.Remove(1); // gone in Windows after it left the card
        Assert.Equal([2u], queue.Recent.Select(r => r.Item.Id));
        Assert.Equal(1, changes);
        queue.Clear();
        Assert.Empty(queue.Recent);
    }

    [Fact]
    public void The_recent_list_is_bounded()
    {
        var queue = new NotificationQueue(new Timer());
        for (uint id = 1; id <= 30; id++)
            queue.Add(Item(id));
        Assert.Equal(NotificationQueue.MaxRecent, queue.Recent.Count);
        Assert.Equal(30u, queue.Recent[0].Item.Id);
    }

    [Theory]
    [InlineData("https://example.com/a?b=1", true)]
    [InlineData("  http://localhost:8080  ", true)]
    [InlineData("www.example.com", true)]
    [InlineData("see https://example.com", false)]
    [InlineData("example", false)]
    [InlineData("C:\\temp\\a.txt", false)]
    [InlineData("", false)]
    public void Only_a_lone_web_address_is_a_link(string text, bool expected) =>
        Assert.Equal(expected, ClipboardRules.IsLink(text));

    [Theory]
    [InlineData("961cc777-2547-4f9d-8174-7d86181b8a7a", false, PowerMode.Saver)]
    [InlineData("00000000-0000-0000-0000-000000000000", false, PowerMode.Balanced)]
    [InlineData("ded574b5-45a0-4f42-8737-46345c09c238", false, PowerMode.Performance)]
    [InlineData("ded574b5-45a0-4f42-8737-46345c09c238", true, PowerMode.Saver)]
    [InlineData("11111111-1111-1111-1111-111111111111", false, null)]
    public void Windows_power_modes_fall_into_three(string chosen, bool saverOn, PowerMode? expected) =>
        Assert.Equal(expected, PowerModes.From(Guid.Parse(chosen), saverOn));

    [Theory]
    [InlineData(IslandTab.Home, IslandLayout.MediaHeight)]
    [InlineData(IslandTab.Notifications, IslandLayout.TallHeight)]
    [InlineData(IslandTab.Controls, IslandLayout.HomeHeight)]
    [InlineData(IslandTab.Widgets, IslandLayout.HomeHeight)]
    public void Each_section_has_its_height(IslandTab tab, double height) =>
        Assert.Equal(height, IslandLayout.TabHeight(tab));
}
