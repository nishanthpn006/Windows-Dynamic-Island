using Island.Core.Notifications;
using Island.Core.State;

namespace Island.Core.Tests;

public class NotificationQueueTests
{
    private sealed class Timer : IDelayScheduler
    {
        private Action? _elapsed;
        public TimeSpan? Delay { get; private set; }
        public void Start(TimeSpan delay, Action elapsed) => (Delay, _elapsed) = (delay, elapsed);
        public void Cancel() => (Delay, _elapsed) = (null, null);
        public void Fire() => _elapsed!();
    }

    private readonly Timer _timer = new();
    private readonly NotificationQueue _queue;

    public NotificationQueueTests() => _queue = new(_timer);

    private static NotificationItem Item(uint id, string title = "t") => new(id, "app", title, "body");

    [Fact]
    public void One_shows_for_the_set_time_and_then_goes()
    {
        _queue.Duration = TimeSpan.FromSeconds(7);
        _queue.Add(Item(1));
        Assert.Equal(1u, _queue.Current!.Id);
        Assert.Equal(TimeSpan.FromSeconds(7), _timer.Delay);
        _timer.Fire();
        Assert.Null(_queue.Current);
    }

    [Fact]
    public void Several_show_one_after_another()
    {
        _queue.Add(Item(1));
        _queue.Add(Item(2));
        Assert.Equal(1u, _queue.Current!.Id);
        _queue.Dismiss();
        Assert.Equal(2u, _queue.Current!.Id);
        _queue.Dismiss();
        Assert.Null(_queue.Current);
        Assert.Null(_timer.Delay);
    }

    [Fact]
    public void A_burst_keeps_the_newest_waiting()
    {
        for (uint i = 1; i <= 20; i++)
            _queue.Add(Item(i));
        Assert.Equal(NotificationQueue.MaxWaiting, _queue.Waiting);
        _queue.Dismiss();
        Assert.Equal(16u, _queue.Current!.Id);
    }

    [Fact]
    public void A_repeat_updates_instead_of_queuing_twice()
    {
        _queue.Add(Item(1));
        _queue.Add(Item(2));
        _queue.Add(Item(2, "new"));
        _queue.Add(Item(1, "changed"));
        Assert.Equal("changed", _queue.Current!.Title);
        Assert.Equal(1, _queue.Waiting);
    }

    [Fact]
    public void Removal_elsewhere_drops_it_wherever_it_is()
    {
        _queue.Add(Item(1));
        _queue.Add(Item(2));
        _queue.Remove(2);
        Assert.Equal(0, _queue.Waiting);
        _queue.Remove(1);
        Assert.Null(_queue.Current);
    }

    [Fact]
    public void Holding_stops_the_clock_and_release_restarts_it()
    {
        _queue.Add(Item(1));
        _queue.Hold(true);
        Assert.Null(_timer.Delay);
        _queue.Hold(false);
        Assert.NotNull(_timer.Delay);
    }

    [Fact]
    public void Clear_empties_everything()
    {
        _queue.Add(Item(1));
        _queue.Add(Item(2));
        _queue.Clear();
        Assert.Null(_queue.Current);
        Assert.Equal(0, _queue.Waiting);
    }
}
