namespace Island.Core.State;

/// <summary>A single cancellable one-shot delay. Starting replaces any pending one.</summary>
public interface IDelayScheduler
{
    void Start(TimeSpan delay, Action elapsed);
    void Cancel();
}

/// <summary>Connects the state machine to a delay timer and announces when the island opens or closes.</summary>
public sealed class IslandController(IDelayScheduler scheduler)
{
    /// <summary>The usual grace period before an island the pointer has left closes.</summary>
    public static readonly TimeSpan CloseDelay = TimeSpan.FromMilliseconds(300);

    private readonly IslandStateMachine _machine = new();

    public bool Expanded { get; private set; }
    public event Action<bool>? ExpandedChanged;

    public IslandState State => _machine.State;

    /// <summary>How long after the pointer leaves before the island closes.</summary>
    public TimeSpan LeaveDelay { get; set; } = CloseDelay;

    private bool _pointerInside;

    /// <summary>Raised on every state change, including ones that leave the island open.</summary>
    public event Action<IslandState>? StateChanged;

    /// <summary>For the keyboard: opens and pins a closed island, closes an open one.</summary>
    public void Toggle() => Send(Expanded ? IslandInput.Dismiss : IslandInput.TogglePin);

    public void Send(IslandInput input)
    {
        IslandState before = State;
        Transition transition = _machine.Handle(input);
        switch (transition.Delay)
        {
            case DelayRequest.StartClose:
                scheduler.Start(LeaveDelay, () => Send(IslandInput.CloseDelayElapsed));
                break;
            case DelayRequest.Cancel:
                scheduler.Cancel();
                break;
        }

        if (State != before)
            StateChanged?.Invoke(State);

        if (transition.Expanded != Expanded)
        {
            Expanded = transition.Expanded;
            ExpandedChanged?.Invoke(Expanded);
        }

        // Hover opens at once: a timer, even a short one, would only be felt as lag.
        if (transition.Delay == DelayRequest.StartOpen)
            Send(IslandInput.OpenDelayElapsed);

        // The pointer left while something held the island open, and that has now ended: nothing else
        // would ever notice, so the island would stay open with no timer pending.
        if (input == IslandInput.Release && !_pointerInside && State == IslandState.Expanded)
            Send(IslandInput.PointerExited);
    }

    /// <summary>
    /// Where the pointer is now. Only arriving opens: a dismissed island does not reopen under a pointer
    /// that never left.
    /// </summary>
    public void ReportPointer(bool inside)
    {
        bool arrived = inside && !_pointerInside;
        _pointerInside = inside;
        if (arrived)
            Send(IslandInput.PointerEntered);
        else if (!inside)
            Send(IslandInput.PointerExited);
    }
}
