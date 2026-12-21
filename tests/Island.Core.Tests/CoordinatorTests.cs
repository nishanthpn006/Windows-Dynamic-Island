using Island.Core.Media;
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

    private readonly Timer _peekTimer = new();
    private readonly IslandController _controller = new(new Timer());
    private readonly Coordinator _coordinator;
    private IslandSettings _settings = new(MediaAutoExpand: true);
    private bool _inside;

    public CoordinatorTests()
    {
        _coordinator = new(_controller, _peekTimer, () => _inside);
    }

    private static MediaSnapshot Track(string title) => new(
        "app", "App", title, "", "", PlaybackState.Playing, MediaControls.None, default, default, default);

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
    public void A_resting_pointer_takes_over_when_the_peek_ends()
    {
        _coordinator.MediaChanged(Track("one"), _settings);
        _inside = true;
        _peekTimer.Fire();
        Assert.Equal(IslandState.Expanded, _controller.State);
    }

    [Fact]
    public void A_peek_never_takes_a_pinned_island_over()
    {
        _controller.Send(IslandInput.TogglePin);
        _coordinator.MediaChanged(Track("one"), _settings);
        _peekTimer.Fire();
        Assert.Equal(IslandState.Pinned, _controller.State);
    }
}
