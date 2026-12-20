using Island.Core.Animation;

namespace Island.Core.Tests;

public class SpringSettleTests
{
    [Theory]
    [InlineData(192, 336)]
    [InlineData(336, 192)]
    public void A_height_in_pixels_settles_as_quickly_as_the_transition(double from, double to)
    {
        var spring = new Spring(unit: 200);
        spring.Snap(from);
        spring.Target = to;
        for (int frame = 0; frame < 75; frame++) // 0.52 s at 144 Hz
            spring.Advance(1.0 / 144);

        Assert.True(spring.IsSettled, $"still at {spring.Value}");
        Assert.Equal(to, spring.Value);
    }
}
