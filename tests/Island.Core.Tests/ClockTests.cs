using System.Globalization;
using Island.Core.Widgets;

namespace Island.Core.Tests;

public class ClockTests
{
    private static readonly CultureInfo British = CultureInfo.GetCultureInfo("en-GB");
    private static readonly CultureInfo American = CultureInfo.GetCultureInfo("en-US");
    private static readonly DateTime Afternoon = new(2026, 12, 20, 15, 4, 9);

    [Theory]
    [InlineData(ClockFormat.Hours24, false, "15:04")]
    [InlineData(ClockFormat.Hours24, true, "15:04:09")]
    [InlineData(ClockFormat.Hours12, false, "3:04 PM")]
    [InlineData(ClockFormat.Hours12, true, "3:04:09 PM")]
    public void Time_follows_the_chosen_format(ClockFormat format, bool seconds, string text) =>
        Assert.Equal(text, ClockText.Time(Afternoon, format, seconds, American));

    [Fact]
    public void The_system_format_follows_the_region()
    {
        Assert.Equal("15:04", ClockText.Time(Afternoon, ClockFormat.System, false, British));
        Assert.Equal("15:04:09", ClockText.Time(Afternoon, ClockFormat.System, true, British));
    }

    [Theory]
    [InlineData(0, "12:00 AM")]
    [InlineData(12, "12:00 PM")]
    public void Midnight_and_noon_read_as_twelve(int hour, string text) =>
        Assert.Equal(text, ClockText.Time(new(2026, 1, 1, hour, 0, 0), ClockFormat.Hours12, false, American));

    [Fact]
    public void Date_and_weekday_follow_the_region()
    {
        Assert.Equal("20/12/2026", ClockText.Date(Afternoon, British));
        Assert.Equal("12/20/2026", ClockText.Date(Afternoon, American));
        Assert.Equal("Sunday", ClockText.Weekday(Afternoon, British));
    }

    [Fact]
    public void The_next_tick_is_at_the_next_whole_minute_or_second()
    {
        var now = new DateTime(2026, 1, 1, 10, 0, 59, 500);
        Assert.Equal(TimeSpan.FromMilliseconds(520), ClockText.UntilNextTick(now, seconds: false));
        Assert.Equal(TimeSpan.FromMilliseconds(520), ClockText.UntilNextTick(now, seconds: true));
        Assert.Equal(TimeSpan.FromMilliseconds(60_020), ClockText.UntilNextTick(new(2026, 1, 1, 10, 0, 0), seconds: false));
    }
}
