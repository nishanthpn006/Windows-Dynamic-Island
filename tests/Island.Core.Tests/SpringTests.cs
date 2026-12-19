using Island.Core.Animation;

namespace Island.Core.Tests;

public class SpringTests
{
    private const double Frame = 1.0 / 144;

    private static void Run(Spring spring, double seconds)
    {
        for (double t = 0; t < seconds; t += Frame)
            spring.Advance(Frame);
    }

    [Fact]
    public void Spring_starts_settled()
    {
        Assert.True(new Spring().IsSettled);
    }

    [Fact]
    public void Spring_settles_at_target_within_one_second()
    {
        var spring = new Spring { Target = 1 };
        Run(spring, 1);
        Assert.True(spring.IsSettled);
        Assert.Equal(1, spring.Value);
    }

    [Fact]
    public void Spring_survives_a_five_second_stall()
    {
        var spring = new Spring { Target = 1 };
        spring.Advance(5);
        Assert.InRange(spring.Value, 0, 1.1);
    }

    [Fact]
    public void Spring_retargets_mid_flight()
    {
        var spring = new Spring { Target = 1 };
        Run(spring, 0.1);
        double midway = spring.Value;
        spring.Target = 0;
        spring.Advance(Frame);
        Assert.InRange(midway, 0.2, 1);
        Assert.InRange(Math.Abs(spring.Value - midway), 0, 0.15); // no jump
        Run(spring, 1);
        Assert.Equal(0, spring.Value);
        Assert.True(spring.IsSettled);
    }
}
