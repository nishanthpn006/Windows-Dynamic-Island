using Island.Core.State;
using Microsoft.UI.Dispatching;

namespace Island.App.Island;

internal sealed class DispatcherDelayScheduler : IDelayScheduler
{
    private readonly DispatcherQueueTimer _timer;
    private Action? _elapsed;

    public DispatcherDelayScheduler(DispatcherQueue queue)
    {
        _timer = queue.CreateTimer();
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => _elapsed?.Invoke();
    }

    public void Start(TimeSpan delay, Action elapsed)
    {
        _timer.Stop();
        _elapsed = elapsed;
        _timer.Interval = delay;
        _timer.Start();
    }

    public void Cancel()
    {
        _timer.Stop();
        _elapsed = null;
    }
}
