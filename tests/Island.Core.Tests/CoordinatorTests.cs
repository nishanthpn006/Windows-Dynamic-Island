using Island.Core.Media;
using Island.Core.Notifications;
using Island.Core.Settings;
using Island.Core.State;

namespace Island.Core.Tests;

public class CoordinatorTests
{
    private sealed class Timer : IDelayScheduler
    {
        private Action? _elapsed;
        public void Start(TimeSpan delay, Action elapsed) => _elapsed = elapsed;
        public void Cancel() => _elapsed = null;
        public void Fire()
        {
            var action = _elapsed!;
            _elapsed = null;
            action();
        }
    }

    private readonly Timer _cardTimer = new(), _peekTimer = new();
    private readonly IslandController _controller = new(new Timer());
    private readonly NotificationQueue _queue;
    private readonly Coordinator _coordinator;
    private IslandSettings _settings = new(MediaAutoExpand: true);
    private bool _inside;

    public CoordinatorTests()
    {
        _queue = new(_cardTimer);
        _coordinator = new(_controller, _queue, _peekTimer, () => _inside);
        _queue.Changed += () => _coordinator.NotificationsChanged(_settings);
    }

    private static MediaSnapshot Track(string title) => new(
        "app", "App", title, "", "", PlaybackState.Playing, MediaControls.None, default, default, default);

    [Fact]
    public void A_burst_opens_once_and_closes_after_the_last()
    {
        int changes = 0;
        _controller.ExpandedChanged += _ => changes++;
        _queue.Add(new(1, "a", "t", "b"));
        _queue.Add(new(2, "a", "t", "b"));
        _cardTimer.Fire();
        Assert.True(_controller.Expanded);
        _cardTimer.Fire();
        Assert.False(_controller.Expanded);
        Assert.Equal(2, changes);
    }

    [Fact]
    public void Compact_display_never_opens()
    {
        _settings = _settings with { NotificationDisplay = NotificationDisplay.StayCompact };
        _queue.Add(new(1, "a", "t", "b"));
        Assert.False(_controller.Expanded);
    }

    [Fact]
    public void A_pinned_island_stays_pinned_through_a_notification()
    {
        _controller.Send(IslandInput.TogglePin);
        _queue.Add(new(1, "a", "t", "b"));
        _cardTimer.Fire();
        Assert.Equal(IslandState.Pinned, _controller.State);
    }

    [Fact]
    public void A_new_track_peeks_and_a_repeat_does_not()
    {
        _coordinator.MediaChanged(Track("one"), _settings);
        Assert.True(_controller.Expanded);
        _peekTimer.Fire();
        Assert.False(_controller.Expanded);
        _coordinator.MediaChanged(Track("one"), _settings);
        Assert.False(_controller.Expanded);
    }

    [Fact]
    public void Auto_expand_off_never_peeks()
    {
        _coordinator.MediaChanged(Track("one"), new IslandSettings());
        Assert.False(_controller.Expanded);
    }

    [Fact]
    public void A_track_peek_ending_leaves_a_notification_open()
    {
        _coordinator.MediaChanged(Track("one"), _settings);
        _queue.Add(new(1, "a", "t", "b"));
        _peekTimer.Fire();
        Assert.True(_controller.Expanded);
        _cardTimer.Fire();
        Assert.False(_controller.Expanded);
    }

    [Fact]
    public void A_resting_pointer_takes_over_when_the_peek_ends()
    {
        _queue.Add(new(1, "a", "t", "b"));
        _inside = true;
        _cardTimer.Fire();
        Assert.Equal(IslandState.Expanded, _controller.State);
    }
}
