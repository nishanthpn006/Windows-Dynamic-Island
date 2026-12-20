using System.Globalization;
using Island.Core.Widgets;

namespace Island.Core.Tests;

public class CalendarStripTests
{
    [Theory]
    [InlineData("en-US", "2026-12-20")] // a Sunday, where the week starts on Sunday
    [InlineData("en-GB", "2026-12-14")] // and on Monday
    public void The_week_holding_today_starts_on_the_cultures_first_day(string culture, string first)
    {
        var week = CalendarStrip.Week(new DateTime(2026, 12, 20, 23, 0, 0), new CultureInfo(culture));

        Assert.Equal(7, week.Count);
        Assert.Equal(DateTime.Parse(first, CultureInfo.InvariantCulture), week[0]);
        Assert.Equal(week[0].AddDays(6), week[6]);
    }

    [Fact]
    public void Week_numbers_follow_the_culture() =>
        Assert.Equal(51, CalendarStrip.Number(new DateTime(2026, 12, 20), new CultureInfo("en-GB")));
}
