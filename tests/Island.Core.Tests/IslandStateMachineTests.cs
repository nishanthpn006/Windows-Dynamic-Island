using Island.Core.State;
using static Island.Core.State.IslandInput;

namespace Island.Core.Tests;

public class IslandStateMachineTests
{
    private static IslandStateMachine After(params IslandInput[] inputs)
    {
        var machine = new IslandStateMachine();
        foreach (var input in inputs)
            machine.Handle(input);
        return machine;
    }

    [Fact]
    public void Entering_requests_the_open_delay_without_expanding()
    {
        var result = After().Handle(PointerEntered);
        Assert.Equal(new Transition(IslandState.OpenPending, false, DelayRequest.StartOpen), result);
    }

    [Fact]
    public void Entering_and_waiting_expands()
    {
        var result = After(PointerEntered).Handle(OpenDelayElapsed);
        Assert.Equal(new Transition(IslandState.Expanded, true, DelayRequest.None), result);
    }

    [Fact]
    public void Leaving_before_open_delay_stays_collapsed()
    {
        var result = After(PointerEntered).Handle(PointerExited);
        Assert.Equal(new Transition(IslandState.Collapsed, false, DelayRequest.Cancel), result);
    }

    [Fact]
    public void Leaving_an_expanded_island_stays_open_until_the_close_delay()
    {
        var machine = After(PointerEntered, OpenDelayElapsed);
        Assert.Equal(new Transition(IslandState.ClosePending, true, DelayRequest.StartClose), machine.Handle(PointerExited));
        Assert.Equal(new Transition(IslandState.Collapsed, false, DelayRequest.None), machine.Handle(CloseDelayElapsed));
    }

    [Fact]
    public void Reentering_during_close_delay_stays_expanded()
    {
        var result = After(PointerEntered, OpenDelayElapsed, PointerExited).Handle(PointerEntered);
        Assert.Equal(new Transition(IslandState.Expanded, true, DelayRequest.Cancel), result);
    }

    [Fact]
    public void Pinned_ignores_pointer_exit()
    {
        var result = After(PointerEntered, OpenDelayElapsed, TogglePin).Handle(PointerExited);
        Assert.Equal(new Transition(IslandState.Pinned, true, DelayRequest.None), result);
    }

    [Fact]
    public void Pinning_during_a_pending_delay_cancels_it()
    {
        var result = After(PointerEntered).Handle(TogglePin);
        Assert.Equal(new Transition(IslandState.Pinned, true, DelayRequest.Cancel), result);
    }

    [Fact]
    public void Unpinning_leaves_the_island_expanded_and_able_to_close()
    {
        var machine = After(TogglePin);
        Assert.Equal(IslandState.Expanded, machine.Handle(TogglePin).State);
        Assert.Equal(IslandState.ClosePending, machine.Handle(PointerExited).State);
    }

    [Fact]
    public void Dismiss_collapses_pinned()
    {
        var result = After(TogglePin).Handle(Dismiss);
        Assert.Equal(new Transition(IslandState.Collapsed, false, DelayRequest.Cancel), result);
    }

    [Fact]
    public void Suppress_hides_and_cancels_delays()
    {
        var result = After(PointerEntered, OpenDelayElapsed, PointerExited).Handle(Suppress);
        Assert.Equal(new Transition(IslandState.Hidden, false, DelayRequest.Cancel), result);
    }

    [Theory]
    [InlineData(PointerEntered)]
    [InlineData(PointerExited)]
    [InlineData(OpenDelayElapsed)]
    [InlineData(CloseDelayElapsed)]
    [InlineData(TogglePin)]
    [InlineData(Dismiss)]
    public void Hidden_island_ignores_everything_but_restore(IslandInput input)
    {
        Assert.Equal(IslandState.Hidden, After(Suppress).Handle(input).State);
    }

    [Fact]
    public void Restore_returns_collapsed()
    {
        var result = After(TogglePin, Suppress).Handle(Restore);
        Assert.Equal(new Transition(IslandState.Collapsed, false, DelayRequest.None), result);
    }

    [Fact]
    public void Restore_does_nothing_when_not_hidden()
    {
        Assert.Equal(IslandState.Pinned, After(TogglePin).Handle(Restore).State);
    }

    [Fact]
    public void Stale_timer_ticks_are_ignored()
    {
        Assert.Equal(IslandState.Collapsed, After().Handle(OpenDelayElapsed).State);
        Assert.Equal(IslandState.Expanded, After(PointerEntered, OpenDelayElapsed).Handle(CloseDelayElapsed).State);
    }
}

public class HeldIslandTests
{
    private static IslandStateMachine Held()
    {
        var machine = new IslandStateMachine();
        machine.Handle(IslandInput.Hold);
        return machine;
    }

    [Fact]
    public void Hold_opens_a_closed_island() => Assert.Equal(IslandState.Expanded, Held().State);

    [Theory]
    [InlineData(IslandInput.PointerExited)]
    [InlineData(IslandInput.EndPeek)]
    [InlineData(IslandInput.CloseDelayElapsed)]
    public void Held_island_stays_open(IslandInput input) => Assert.True(Held().Handle(input).Expanded);

    [Fact]
    public void After_release_leaving_closes_again()
    {
        var machine = Held();
        machine.Handle(IslandInput.Release);
        Assert.Equal(IslandState.ClosePending, machine.Handle(IslandInput.PointerExited).State);
    }

    [Theory]
    [InlineData(IslandInput.Dismiss)]
    [InlineData(IslandInput.Suppress)]
    public void Dismiss_and_suppress_end_the_hold(IslandInput input)
    {
        var machine = Held();
        Assert.False(machine.Handle(input).Expanded);
        machine.Handle(IslandInput.Restore);
        machine.Handle(IslandInput.TogglePin);
        machine.Handle(IslandInput.TogglePin);
        Assert.Equal(IslandState.ClosePending, machine.Handle(IslandInput.PointerExited).State);
    }

    [Fact]
    public void Hold_keeps_a_pinned_island_pinned()
    {
        var machine = new IslandStateMachine();
        machine.Handle(IslandInput.TogglePin);
        machine.Handle(IslandInput.Hold);
        Assert.Equal(IslandState.Pinned, machine.State);
    }
}
