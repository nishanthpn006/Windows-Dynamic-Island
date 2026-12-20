using Island.Core.Widgets;

namespace Island.Core.Tests;

public class BatteryTests
{
    [Theory]
    [InlineData(55, true, true, "Charging")]
    [InlineData(100, false, true, "Plugged in, not charging")]
    [InlineData(55, false, false, "On battery")]
    public void Describes_the_power_state(int percent, bool charging, bool external, string text) =>
        Assert.Equal(text, Battery.Describe(new(true, percent, charging, external)));

    [Fact]
    public void A_machine_without_a_battery_says_so()
    {
        var none = new BatteryReading(false, null, false, true);
        Assert.Equal("No battery", Battery.Describe(none));
        Assert.False(Battery.IsLow(none));
    }

    [Theory]
    [InlineData(20, false, true)]
    [InlineData(21, false, false)]
    [InlineData(5, true, false)] // on the charger it is no longer urgent
    [InlineData(null, false, false)]
    public void Low_means_twenty_percent_or_less_on_battery(int? percent, bool external, bool low) =>
        Assert.Equal(low, Battery.IsLow(new(true, percent, false, external)));
}
