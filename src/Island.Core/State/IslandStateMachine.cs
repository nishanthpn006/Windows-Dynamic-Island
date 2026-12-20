namespace Island.Core.State;

public enum IslandState { Collapsed, OpenPending, Expanded, ClosePending, Pinned, Hidden, Peeking }

public enum IslandInput
{
    PointerEntered, PointerExited, OpenDelayElapsed, CloseDelayElapsed, TogglePin, Dismiss, Suppress, Restore,
    Peek, EndPeek,
    /// <summary>Something needs the island to stay open: typing, a drag, a picker.</summary>
    Hold, Release,
}

/// <summary>What the host should do with its single delay timer.</summary>
public enum DelayRequest { None, StartOpen, StartClose, Cancel }

public sealed record Transition(IslandState State, bool Expanded, DelayRequest Delay);

/// <summary>
/// Decides when the island is open. It owns no timers: it asks the host to start or cancel one,
/// and the host reports back with the matching "elapsed" input.
/// </summary>
public sealed class IslandStateMachine
{
    private bool _held;

    public IslandState State { get; private set; } = IslandState.Collapsed;

    public Transition Handle(IslandInput input)
    {
        if (input is IslandInput.Release or IslandInput.Dismiss or IslandInput.Suppress)
            _held = false;
        else if (input == IslandInput.Hold && State != IslandState.Hidden)
            _held = true;

        (IslandState next, DelayRequest delay) = (State, input) switch
        {
            (IslandState.Hidden, IslandInput.Restore) => (IslandState.Collapsed, DelayRequest.None),
            (IslandState.Hidden, _) => (IslandState.Hidden, DelayRequest.None),
            (IslandState.Pinned, IslandInput.Hold) => (IslandState.Pinned, DelayRequest.None),
            (_, IslandInput.Hold) => (IslandState.Expanded, DelayRequest.Cancel),
            _ when _held && input is IslandInput.PointerExited or IslandInput.EndPeek or IslandInput.CloseDelayElapsed
                => (State, DelayRequest.None),
            (_, IslandInput.Suppress) => (IslandState.Hidden, DelayRequest.Cancel),
            (_, IslandInput.Dismiss) => (IslandState.Collapsed, DelayRequest.Cancel),

            // Unpinning stays open: the user just clicked the island, so the pointer is over it.
            (IslandState.Pinned, IslandInput.TogglePin) => (IslandState.Expanded, DelayRequest.None),
            (_, IslandInput.TogglePin) => (IslandState.Pinned, DelayRequest.Cancel),

            (IslandState.Collapsed, IslandInput.PointerEntered) => (IslandState.OpenPending, DelayRequest.StartOpen),
            (IslandState.OpenPending, IslandInput.PointerExited) => (IslandState.Collapsed, DelayRequest.Cancel),
            (IslandState.OpenPending, IslandInput.OpenDelayElapsed) => (IslandState.Expanded, DelayRequest.None),
            (IslandState.Expanded, IslandInput.PointerExited) => (IslandState.ClosePending, DelayRequest.StartClose),
            (IslandState.ClosePending, IslandInput.PointerEntered) => (IslandState.Expanded, DelayRequest.Cancel),
            (IslandState.ClosePending, IslandInput.CloseDelayElapsed) => (IslandState.Collapsed, DelayRequest.None),

            // Peeking is the app opening the island by itself. It never takes over from the user.
            (IslandState.Collapsed, IslandInput.Peek) => (IslandState.Peeking, DelayRequest.None),
            (IslandState.OpenPending, IslandInput.Peek) => (IslandState.Peeking, DelayRequest.Cancel),
            (IslandState.Peeking, IslandInput.PointerEntered) => (IslandState.Expanded, DelayRequest.None),
            (IslandState.Peeking, IslandInput.EndPeek) => (IslandState.Collapsed, DelayRequest.None),

            _ => (State, DelayRequest.None),
        };

        State = next;
        bool expanded = next is IslandState.Expanded or IslandState.ClosePending or IslandState.Pinned
            or IslandState.Peeking;
        return new Transition(next, expanded, delay);
    }
}
