using Island.Core.State;

namespace Island.Core.Tests;

public class PeekTests
{
    private static IslandStateMachine After(params IslandInput[] inputs)
    {
        var machine = new IslandStateMachine();
        foreach (var input in inputs)
            machine.Handle(input);
        return machine;
    }

    [Fact]
    public void Peek_opens_and_EndPeek_closes()
    {
        var machine = new IslandStateMachine();
        Assert.True(machine.Handle(IslandInput.Peek).Expanded);
        Assert.False(machine.Handle(IslandInput.EndPeek).Expanded);
        Assert.Equal(IslandState.Collapsed, machine.State);
    }

    [Fact]
    public void Pointing_at_a_peek_keeps_it_open()
    {
        var machine = After(IslandInput.Peek, IslandInput.PointerEntered, IslandInput.EndPeek);
        Assert.Equal(IslandState.Expanded, machine.State);
    }

    [Theory]
    [InlineData(IslandInput.TogglePin, IslandState.Pinned)]
    [InlineData(IslandInput.Suppress, IslandState.Hidden)]
    public void Peek_never_takes_over(IslandInput first, IslandState expected) =>
        Assert.Equal(expected, After(first, IslandInput.Peek, IslandInput.EndPeek).State);

    [Fact]
    public void A_peek_can_be_dismissed() =>
        Assert.Equal(IslandState.Collapsed, After(IslandInput.Peek, IslandInput.Dismiss).State);
}
