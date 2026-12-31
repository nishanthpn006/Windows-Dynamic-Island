using Island.Core.Widgets;

namespace Island.Core.Tests;

public sealed class BatteryAlertTests
{
    private static BatteryReading On(int percent, bool plugged, bool charging = false) => new(true, percent, charging, plugged);

    [Fact]
    public void PluggingInSaysSoOnce()
    {
        Assert.Equal("Charging · 45%", Battery.Alert(On(45, false), On(45, true, charging: true)));
        Assert.Equal("Plugged in · 100%", Battery.Alert(On(100, false), On(100, true)));
        Assert.Null(Battery.Alert(On(45, true, charging: true), On(46, true, charging: true)));
    }

    [Fact]
    public void RunningLowSaysSoOnce()
    {
        Assert.Equal("Low battery · 20%", Battery.Alert(On(21, false), On(20, false)));
        Assert.Equal("Low battery · 12%", Battery.Alert(On(12, true), On(12, false))); // unplugged while low
        Assert.Equal("Low battery · 8%", Battery.Alert(null, On(8, false)));           // started low
        Assert.Null(Battery.Alert(On(20, false), On(19, false)));
    }

    [Fact]
    public void NothingWithoutABatteryOrAtAnOrdinaryStart()
    {
        Assert.Null(Battery.Alert(null, On(80, true)));
        Assert.Null(Battery.Alert(On(50, false), null));
        Assert.Null(Battery.Alert(On(50, false), new(false, null, false, true)));
        Assert.Null(Battery.Alert(new(true, 50, false, false, PowerSourceKnown: false), On(50, true)));
    }
}
