using Island.Core.State;

namespace Island.Core.Tests;

public class IslandControllerTests
{
    private sealed class FakeScheduler : IDelayScheduler
    {
        private Action? _pending;
        public TimeSpan? Delay { get; private set; }

        public void Start(TimeSpan delay, Action elapsed) => (Delay, _pending) = (delay, elapsed);
        public void Cancel() => (Delay, _pending) = (null, null);

        public void Elapse()
        {
            var action = _pending ?? throw new InvalidOperationException("no delay pending");
            Cancel();
            action();
        }
    }

    private readonly FakeScheduler _scheduler = new();
    private readonly IslandController _controller;
    private readonly List<bool> _changes = [];

    public IslandControllerTests()
    {
        _controller = new IslandController(_scheduler);
        _controller.ExpandedChanged += _changes.Add;
    }

    private void Expand() => _controller.Send(IslandInput.PointerEntered);

    [Fact]
    public void Hover_opens_at_once_without_waiting_for_a_timer()
    {
        _controller.Send(IslandInput.PointerEntered);

        Assert.Equal([true], _changes);
        Assert.Equal(IslandState.Expanded, _controller.State);
        Assert.Null(_scheduler.Delay);
    }

    [Fact]
    public void A_dismissed_island_stays_closed_while_the_pointer_has_not_left()
    {
        _controller.ReportPointer(inside: true);
        _controller.Send(IslandInput.Dismiss);
        _controller.ReportPointer(inside: true);

        Assert.False(_controller.Expanded);
    }

    [Fact]
    public void Leaving_and_returning_opens_it_every_time()
    {
        for (int i = 0; i < 20; i++)
        {
            _controller.ReportPointer(inside: true);
            Assert.True(_controller.Expanded);
            _controller.ReportPointer(inside: false);
            _scheduler.Elapse();
            Assert.False(_controller.Expanded);
        }
    }

    [Fact]
    public void The_leave_grace_period_can_be_configured()
    {
        _controller.LeaveDelay = TimeSpan.FromMilliseconds(120);
        Expand();
        _controller.Send(IslandInput.PointerExited);

        Assert.Equal(TimeSpan.FromMilliseconds(120), _scheduler.Delay);
    }

    [Fact]
    public void Leaving_collapses_after_300_ms()
    {
        Expand();
        _controller.Send(IslandInput.PointerExited);
        Assert.Equal(TimeSpan.FromMilliseconds(300), _scheduler.Delay);

        _scheduler.Elapse();
        Assert.Equal([true, false], _changes);
    }

    [Fact]
    public void Missed_exit_event_still_collapses()
    {
        Expand();
        _controller.ReportPointer(inside: false);
        _scheduler.Elapse();
        Assert.False(_controller.Expanded);
    }

    [Fact]
    public void Repeated_outside_reports_do_not_postpone_the_close()
    {
        Expand();
        _controller.ReportPointer(inside: false);
        _controller.ReportPointer(inside: false);
        _scheduler.Elapse(); // one delay only
        Assert.False(_controller.Expanded);
    }

    [Fact]
    public void Returning_without_an_enter_event_keeps_it_open()
    {
        Expand();
        _controller.ReportPointer(inside: false);
        _controller.ReportPointer(inside: true);
        Assert.Null(_scheduler.Delay);
        Assert.True(_controller.Expanded);
    }

    [Fact]
    public void Change_is_raised_only_when_the_value_changes()
    {
        Expand();
        _controller.Send(IslandInput.TogglePin);
        Assert.Equal([true], _changes);
    }

    [Fact]
    public void Toggle_pins_a_closed_island_and_dismisses_an_open_one()
    {
        _controller.Toggle();
        Assert.Equal((IslandState.Pinned, true), (_controller.State, _controller.Expanded));
        _controller.Toggle();
        Assert.Equal((IslandState.Collapsed, false), (_controller.State, _controller.Expanded));
    }

    [Fact]
    public void State_changes_are_announced_even_when_it_stays_open()
    {
        List<IslandState> states = [];
        _controller.StateChanged += states.Add;
        _controller.Send(IslandInput.TogglePin);
        _controller.Send(IslandInput.TogglePin);
        Assert.Equal([IslandState.Pinned, IslandState.Expanded], states);
    }

    [Fact]
    public void Releasing_a_hold_after_the_pointer_left_closes_the_island()
    {
        _controller.ReportPointer(inside: true);
        _controller.Send(IslandInput.Hold);
        _controller.ReportPointer(inside: false); // swallowed while held
        Assert.Equal(IslandState.Expanded, _controller.State);

        _controller.Send(IslandInput.Release);
        Assert.Equal(IslandState.ClosePending, _controller.State);
        _scheduler.Elapse();

        Assert.Equal((IslandState.Collapsed, false), (_controller.State, _controller.Expanded));
    }

    [Fact]
    public void Releasing_a_hold_with_the_pointer_still_inside_keeps_the_island_open()
    {
        _controller.ReportPointer(inside: true);
        _controller.Send(IslandInput.Hold);
        _controller.Send(IslandInput.Release);

        Assert.Equal(IslandState.Expanded, _controller.State);
    }
}
