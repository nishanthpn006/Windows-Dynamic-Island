using System.Globalization;
using Island.Core.Widgets;

namespace Island.Core.Tests;

public class WidgetFormatTests
{
    [Theory]
    [InlineData(0, "0.0 GB")]
    [InlineData(536870912, "0.5 GB")]
    [InlineData(17179869184, "16.0 GB")]
    public void Sizes_are_in_gigabytes(long bytes, string text) =>
        Assert.Equal(text, Format.Gigabytes((ulong)bytes, CultureInfo.InvariantCulture));

    [Fact]
    public void An_unknown_percentage_says_so()
    {
        Assert.Equal("Unavailable", Format.Percent(null));
        Assert.Equal("43%", Format.Percent(42.6));
    }
}
