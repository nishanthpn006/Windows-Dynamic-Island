namespace Island.Core.Animation;

/// <summary>Damped spring driving a 0..1 expansion value. Retargetable mid-flight.</summary>
public sealed class Spring
{
    private const double Stiffness = 420;
    private const double DampingRatio = 0.82;
    private const double Step = 1.0 / 1000;
    private static readonly double Damping = 2 * DampingRatio * Math.Sqrt(Stiffness);

    private double _velocity;

    public double Value { get; private set; }
    public double Target { get; set; }
    public bool IsSettled => Value == Target && _velocity == 0;

    /// <summary>Jumps to a value and rests there.</summary>
    public void Snap(double value) => (Value, Target, _velocity) = (value, value, 0);

    public void Advance(double seconds)
    {
        // Clamp so a stalled frame cannot make the spring jump or diverge.
        for (double t = Math.Min(seconds, 0.05); t > 0; t -= Step)
        {
            double h = Math.Min(t, Step);
            _velocity += (Stiffness * (Target - Value) - Damping * _velocity) * h;
            Value += _velocity * h;
        }

        if (Math.Abs(Target - Value) < 0.001 && Math.Abs(_velocity) < 0.02)
        {
            Value = Target;
            _velocity = 0;
        }
    }
}
