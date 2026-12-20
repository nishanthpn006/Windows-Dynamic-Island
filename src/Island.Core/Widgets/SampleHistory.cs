namespace Island.Core.Widgets;

/// <summary>The newest readings, for a graph.</summary>
public sealed class SampleHistory(int capacity = 60)
{
    private readonly Queue<double> _values = new(capacity);

    public IReadOnlyCollection<double> Values => _values;

    public void Add(double? value)
    {
        if (value is not { } known)
            return;
        if (_values.Count == capacity)
            _values.Dequeue();
        _values.Enqueue(known);
    }

    public void Clear() => _values.Clear();
}
