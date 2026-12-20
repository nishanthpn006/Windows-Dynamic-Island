using Island.Core.Animation;

namespace Island.Core.Tests;

public class IslandAnimatorTests
{
    private const double Frame = 1.0 / 144;
    private readonly IslandAnimator _animator = new();

    private void Run(double seconds)
    {
        for (double t = 0; t < seconds; t += Frame)
            _animator.Advance(Frame);
    }

    [Fact]
    public void Content_is_hidden_until_the_shape_is_half_open()
    {
        _animator.SetTarget(expanded: true, reducedMotion: false);
        while (_animator.Progress < 0.5)
        {
            Assert.Equal(0, _animator.ContentOpacity);
            _animator.Advance(Frame);
        }
        Run(1);
        Assert.Equal((1.0, 1.0), (_animator.Progress, _animator.ContentOpacity));
        Assert.True(_animator.IsSettled);
    }

    [Fact]
    public void Content_fades_out_before_the_shape_shrinks()
    {
        _animator.SetTarget(true, false);
        Run(1);
        _animator.SetTarget(false, false);
        Assert.False(_animator.IsSettled);
        while (_animator.ContentOpacity > 0)
        {
            Assert.Equal(1, _animator.Progress);
            _animator.Advance(Frame);
        }
        Run(1);
        Assert.Equal(0, _animator.Progress);
        Assert.True(_animator.IsSettled);
    }

    [Fact]
    public void Reopening_during_the_fade_out_does_not_jump()
    {
        _animator.SetTarget(true, false);
        Run(1);
        _animator.SetTarget(false, false);
        _animator.Advance(0.04);
        double before = _animator.ContentOpacity;
        _animator.SetTarget(true, false);
        _animator.Advance(Frame);
        Assert.InRange(_animator.ContentOpacity, before, before + 0.1);
    }

    [Fact]
    public void Reduced_motion_snaps_the_shape_and_crossfades_over_120_ms()
    {
        _animator.SetTarget(true, reducedMotion: true);
        Assert.Equal(1, _animator.Progress);
        _animator.Advance(0.06);
        Assert.Equal(0.5, _animator.ContentOpacity, 3);
        _animator.Advance(0.061);
        Assert.True(_animator.IsSettled);

        _animator.SetTarget(false, true);
        _animator.Advance(0.06);
        Assert.Equal(1, _animator.Progress);
        _animator.Advance(0.061);
        Assert.Equal((0.0, 0.0), (_animator.Progress, _animator.ContentOpacity));
        Assert.True(_animator.IsSettled);
    }

    [Fact]
    public void Closing_before_any_content_shows_shrinks_at_once()
    {
        _animator.SetTarget(true, false);
        _animator.Advance(Frame);
        double opened = _animator.Progress;
        _animator.SetTarget(false, false);
        Run(0.05);
        Assert.True(_animator.Progress < opened + 0.05);
        Run(1);
        Assert.True(_animator.IsSettled);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    public void Opening_finishes_in_250_to_350_ms(int refreshRate)
    {
        _animator.SetTarget(expanded: true, reducedMotion: false);
        int frames = 0;
        while (!_animator.IsSettled && frames < refreshRate)
        {
            _animator.Advance(1.0 / refreshRate);
            frames++;
        }
        Assert.InRange(frames * 1000.0 / refreshRate, 250, 350);
    }
}
