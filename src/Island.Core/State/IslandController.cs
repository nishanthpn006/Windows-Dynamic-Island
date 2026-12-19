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
    public static readonly TimeSpan CloseDelay = TimeSpan.FromMilliseconds(300);

    private readonly IslandStateMachine _machine = new();

    public bool Expanded { get; private set; }
    public event Action<bool>? ExpandedChanged;

    public void Send(IslandInput input)
    {
        Transition transition = _machine.Handle(input);
        switch (transition.Delay)
        {
            case DelayRequest.StartOpen:
                scheduler.Start(OpenDelay, () => Send(IslandInput.OpenDelayElapsed));
                break;
            case DelayRequest.StartClose:
                scheduler.Start(CloseDelay, () => Send(IslandInput.CloseDelayElapsed));
                break;
            case DelayRequest.Cancel:
                scheduler.Cancel();
                break;
        }

        if (transition.Expanded == Expanded)
            return;

        Expanded = transition.Expanded;
        ExpandedChanged?.Invoke(Expanded);
    }

    /// <summary>Reports where the pointer really is, in case the UI missed an enter or exit event.</summary>
    public void ReportPointer(bool inside) =>
        Send(inside ? IslandInput.PointerEntered : IslandInput.PointerExited);
}
