namespace Island.Core.Animation;

/// <summary>
/// Sequences one transition: the shape moves on a spring, the content fades in once it is half open
/// and fades out before it shrinks. With reduced motion the shape snaps and only the content fades.
/// </summary>
public sealed class IslandAnimator
{
    public const double FadeSeconds = 0.08, ReducedFadeSeconds = 0.12;

    private readonly Spring _spring = new();
    private bool _expanded, _reduced;

    /// <summary>0 is collapsed, 1 is expanded; may overshoot slightly.</summary>
    public double Progress => _spring.Value;

    public double ContentOpacity { get; private set; }

    public bool IsSettled => _spring.IsSettled
        && (_expanded ? ContentOpacity == 1 : ContentOpacity == 0 && _spring.Target == 0);

    public void SetTarget(bool expanded, bool reducedMotion)
    {
        (_expanded, _reduced) = (expanded, reducedMotion);
        if (expanded)
        {
            _spring.Target = 1;
            if (reducedMotion)
                _spring.Snap(1);
        }
        else if (ContentOpacity == 0)
        {
            Shrink();
        }
    }

    public void Advance(double seconds)
    {
        _spring.Advance(seconds);

        double wanted = !_expanded ? 0 : _reduced ? 1 : Math.Clamp((Progress - 0.5) * 2, 0, 1);
        double step = seconds / (_reduced ? ReducedFadeSeconds : FadeSeconds);
        ContentOpacity += Math.Clamp(wanted - ContentOpacity, -step, step);
        if (Math.Abs(wanted - ContentOpacity) < 1e-9)
            ContentOpacity = wanted;

        if (!_expanded && ContentOpacity == 0)
            Shrink();
    }

    private void Shrink()
    {
        _spring.Target = 0;
        if (_reduced)
            _spring.Snap(0);
    }
}
