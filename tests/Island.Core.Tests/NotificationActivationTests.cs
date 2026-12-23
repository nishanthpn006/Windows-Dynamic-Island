using Island.Core.Notifications;
using Xunit;

namespace Island.Core.Tests;

public sealed class NotificationActivationTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly List<string> _opened = [];
    private readonly Clock _clock = new();

    private NotificationActivation Make(bool succeeds = true) => new(id => { _opened.Add(id); return succeeds; }, _clock);

    private static NotificationItem Item(uint id, string? appId) => new(id, "App", "Title", "Body", AppId: appId);

    [Fact]
    public void Each_notification_opens_its_own_app()
    {
        var activation = Make();
        Assert.True(activation.Open(Item(1, "first!App")));
        _clock.Now += NotificationActivation.RepeatGuard;
        Assert.True(activation.Open(Item(2, "second!App")));
        Assert.Equal(["first!App", "second!App"], _opened);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(@"..\evil.exe")]
    [InlineData("https://example.org")]
    [InlineData("a\"b")]
    public void Nothing_is_opened_without_a_usable_app_id(string? appId)
    {
        Assert.False(Make().Open(Item(1, appId)));
        Assert.Empty(_opened);
    }

    [Fact]
    public void A_second_click_straight_away_opens_nothing_more()
    {
        var activation = Make();
        activation.Open(Item(1, "first!App"));
        _clock.Now += TimeSpan.FromMilliseconds(300);
        Assert.False(activation.Open(Item(2, "second!App")));
        Assert.Equal(["first!App"], _opened);
    }

    [Fact]
    public void A_failed_start_is_reported_and_may_be_tried_again()
    {
        var activation = Make(succeeds: false);
        Assert.False(activation.Open(Item(1, "gone!App")));
        Assert.False(activation.Open(Item(1, "gone!App")));
        Assert.Equal(2, _opened.Count);
    }
}
