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
    public static readonly TimeSpan OpenDelay = TimeSpan.FromMilliseconds(80);
    /// <summary>Used while the closed island has a clock to show, which opening at once would cover.</summary>
    public static readonly TimeSpan ClockDelay = TimeSpan.FromMilliseconds(600);
    public static readonly TimeSpan CloseDelay = TimeSpan.FromMilliseconds(300);

    private readonly IslandStateMachine _machine = new();

    public bool Expanded { get; private set; }
    public event Action<bool>? ExpandedChanged;

    public IslandState State => _machine.State;

    /// <summary>How long the pointer rests on a closed island before it opens.</summary>
    public TimeSpan HoverDelay { get; set; } = OpenDelay;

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
            case DelayRequest.StartOpen:
                scheduler.Start(HoverDelay, () => Send(IslandInput.OpenDelayElapsed));
                break;
            case DelayRequest.StartClose:
                scheduler.Start(CloseDelay, () => Send(IslandInput.CloseDelayElapsed));
                break;
            case DelayRequest.Cancel:
                scheduler.Cancel();
                break;
        }

        if (State != before)
            StateChanged?.Invoke(State);

        if (transition.Expanded == Expanded)
            return;

        Expanded = transition.Expanded;
        ExpandedChanged?.Invoke(Expanded);
    }

    /// <summary>Reports where the pointer really is, in case the UI missed an enter or exit event.</summary>
    public void ReportPointer(bool inside) =>
        Send(inside ? IslandInput.PointerEntered : IslandInput.PointerExited);
}
