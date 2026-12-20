using Island.Core.Controls;

namespace Island.Core.Tests;

public class ControlsTests
{
    [Theory]
    [InlineData(-5, 0)]
    [InlineData(42.4, 42)]
    [InlineData(250, 100)]
    [InlineData(double.NaN, 0)]
    public void Percent_is_clamped(double value, int expected) => Assert.Equal(expected, Percent.From(value));

    [Fact]
    public async Task Only_the_latest_value_is_sent_while_one_is_in_flight()
    {
        var gate = new TaskCompletionSource();
        List<int> sent = [];
        var sender = new LatestSender(async v =>
        {
            sent.Add(v);
            await gate.Task;
        });

        var first = sender.Send(10);
        var second = sender.Send(20);
        var third = sender.Send(30);
        gate.SetResult();
        await Task.WhenAll(first, second, third);

        Assert.Equal([10, 30], sent);
    }

    [Fact]
    public void Shortcut_targets_are_the_fixed_list() => Assert.Equal(
        ["ms-settings:network-wifi", "ms-settings:bluetooth", "ms-settings:network-airplanemode",
            "ms-settings:nightlight", "ms-settings:notifications", "ms-settings:", "taskmgr.exe"],
        Shortcuts.All.Select(s => s.Target));

    [Fact]
    public void Hidden_and_unknown_shortcut_ids_are_handled()
    {
        var shown = Shortcuts.Visible(["wifi", "nonsense"]);
        Assert.Equal(Shortcuts.All.Count - 1, shown.Count);
        Assert.DoesNotContain(shown, s => s.Id == "wifi");
        Assert.Equal(Shortcuts.All, Shortcuts.Visible(null));
    }
}
