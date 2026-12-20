namespace Island.Core.State;

public enum HoldReason { Typing, Dragging, Picking }

/// <summary>Why the island must stay open. It is released only when the last reason ends.</summary>
public sealed class HoldSet
{
    private readonly HashSet<HoldReason> _reasons = [];

    public void Add(HoldReason reason) => _reasons.Add(reason);

    /// <summary>True when this ended the last reason.</summary>
    public bool Remove(HoldReason reason) => _reasons.Remove(reason) && _reasons.Count == 0;

    public void Clear() => _reasons.Clear();
}
