using System.Globalization;
using Island.Core.Widgets;

namespace Island.Core.Tests;

public class NetworkTests
{
    private static NetworkSample Sample(long down, long up, double seconds, string id = "a") =>
        new(id, "Wi-Fi", "Wi-Fi", down, up, TimeSpan.FromSeconds(seconds));

    [Fact]
    public void Speed_is_the_counter_difference_over_time()
    {
        var speed = Network.Speed(Sample(1000, 500, 10), Sample(5000, 1500, 12));
        Assert.Equal(new NetworkSpeed(2000, 500), speed);
    }

    [Fact]
    public void Speed_is_unknown_without_an_earlier_sample_or_connection()
    {
        Assert.Null(Network.Speed(null, Sample(1, 1, 1)));
        Assert.Null(Network.Speed(Sample(1, 1, 1), null));
    }

    [Theory]
    [InlineData("b", 2000, 2000, 2)] // another interface took over
    [InlineData("a", 10, 2000, 2)] // received went backwards
    [InlineData("a", 2000, 10, 2)] // sent went backwards
    [InlineData("a", 2000, 2000, 1)] // no time passed
    [InlineData("a", 2000, 2000, 40)] // the PC slept
    public void Speed_is_unknown_when_the_samples_cannot_be_compared(string id, long down, long up, double at) =>
        Assert.Null(Network.Speed(Sample(1000, 1000, 1), Sample(down, up, at, id)));

    [Theory]
    [InlineData(0, SpeedUnit.Auto, "0 KB/s")]
    [InlineData(2048, SpeedUnit.Auto, "2 KB/s")]
    [InlineData(1048576, SpeedUnit.Auto, "1.0 MB/s")]
    [InlineData(1048575, SpeedUnit.Auto, "1.0 MB/s")] // not "1024 KB/s"
    [InlineData(3145728, SpeedUnit.Kilobytes, "3072 KB/s")]
    [InlineData(524288, SpeedUnit.Megabytes, "0.5 MB/s")]
    public void Speeds_are_written_in_kilobytes_or_megabytes(double bytes, SpeedUnit unit, string text) =>
        Assert.Equal(text, Format.Speed(bytes, unit, CultureInfo.InvariantCulture));
}
