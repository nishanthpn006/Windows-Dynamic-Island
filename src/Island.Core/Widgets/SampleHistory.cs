namespace Island.Core.Widgets;

/// <summary>The newest readings, for a graph.</summary>
public sealed class SampleHistory(int capacity = 60)
{
    private readonly Queue<double> _values = new(capacity);

    public IReadOnlyCollection<double> Values => _values;
    public int Revision { get; private set; }

    public void Add(double? value)
    {
        if (value is not { } known || !double.IsFinite(known))
        {
            Clear(); // never connect points across a gap in the measurements
            return;
        }
        if (_values.Count == capacity)
            _values.Dequeue();
        _values.Enqueue(known);
        Revision++;
    }

    public void Clear()
    {
        _values.Clear();
        Revision++;
    }

    /// <summary>Real samples only, spanning the available width on a fixed 0–100% scale.</summary>
    public IEnumerable<(double X, double Y)> Plot(double width, double height)
    {
        if (_values.Count < 2 || width <= 0 || height <= 0)
            yield break;
        int index = 0;
        foreach (double value in _values)
            yield return (width * index++ / (_values.Count - 1), height * (1 - Math.Clamp(value, 0, 100) / 100));
    }
}
