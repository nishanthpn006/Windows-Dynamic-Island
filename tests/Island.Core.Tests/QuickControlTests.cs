using Island.Core.Controls;

namespace Island.Core.Tests;

public class QuickControlTests
{
    [Theory]
    [InlineData(true, null, "On")]
    [InlineData(false, null, "Off")]
    [InlineData(false, true, "Turning on…")]
    [InlineData(true, false, "Turning off…")]
    [InlineData(null, null, "Unavailable")]
    public void A_switch_says_what_is_really_so_or_what_is_being_tried(bool? on, bool? turning, string text) =>
        Assert.Equal(text, SwitchText.For(on, turning));

    [Theory]
    [InlineData(PowerMode.Saver)]
    [InlineData(PowerMode.Balanced)]
    [InlineData(PowerMode.Performance)]
    public void Each_power_mode_can_be_asked_for_by_the_id_it_is_read_back_from(PowerMode mode) =>
        Assert.Equal(mode, PowerModes.From(PowerModes.IdOf(mode), saverOn: false));
}
