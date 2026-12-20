namespace Island.Core.Clipboard;

/// <summary>Recent copies: pinned ones first, then newest. Content appears once.</summary>
public sealed class ClipboardHistory(TimeProvider time)
{
    public const int MaxPinned = 50;

    private List<ClipboardEntry> _entries = [];
    private int _limit = 50;

    /// <summary>How many unpinned entries are kept.</summary>
    public int Limit
    {
        get => _limit;
        set
        {
            _limit = value;
            if (Trim())
                Changed?.Invoke();
        }
    }

    public long ImageBudget { get; set; } = 100 * 1024 * 1024;

    public IReadOnlyList<ClipboardEntry> Entries => _entries;
    public event Action? Changed;

    /// <summary>Restores what was saved, without announcing it as a change.</summary>
    public void Load(IEnumerable<ClipboardEntry> entries)
    {
        _entries = [.. entries];
        Sort();
        Trim();
    }

    public void AddText(string text) =>
        Add(e => e.Text == text, () => New(ClipboardKind.Text, text, null));

    public void AddImage(byte[] png) =>
        Add(e => e.Png is not null && e.Png.AsSpan().SequenceEqual(png), () => New(ClipboardKind.Image, null, png));

    /// <summary>False if too many are pinned already.</summary>
    public bool Pin(Guid id, bool pinned)
    {
        int at = _entries.FindIndex(e => e.Id == id);
        if (at < 0 || _entries[at].Pinned == pinned || (pinned && _entries.Count(e => e.Pinned) >= MaxPinned))
            return false;
        _entries[at] = _entries[at] with { Pinned = pinned };
        Sort();
        Trim();
        Changed?.Invoke();
        return true;
    }

    public void Remove(Guid id)
    {
        if (_entries.RemoveAll(e => e.Id == id) > 0)
            Changed?.Invoke();
    }

    public void Clear()
    {
        _entries.Clear();
        Changed?.Invoke();
    }

    /// <summary>An empty query matches everything; a query can only match text.</summary>
    public IReadOnlyList<ClipboardEntry> Find(string query, ClipboardKind? kind) =>
        [.. _entries.Where(e => (kind is null || e.Kind == kind)
            && (query.Length == 0 || e.Text?.Contains(query, StringComparison.OrdinalIgnoreCase) == true))];

    private ClipboardEntry New(ClipboardKind kind, string? text, byte[]? png) =>
        new(Guid.NewGuid(), kind, text, png, time.GetUtcNow(), Pinned: false);

    private void Add(Predicate<ClipboardEntry> same, Func<ClipboardEntry> create)
    {
        int at = _entries.FindIndex(same);
        if (at >= 0)
            _entries[at] = _entries[at] with { CopiedAt = time.GetUtcNow() };
        else
            _entries.Add(create());
        Sort();
        Trim();
        Changed?.Invoke();
    }

    private void Sort() =>
        _entries = [.. _entries.OrderByDescending(e => e.Pinned).ThenByDescending(e => e.CopiedAt)];

    private bool Trim()
    {
        int unpinned = 0;
        long images = _entries.Where(e => e.Pinned).Sum(e => (long)(e.Png?.Length ?? 0));
        return _entries.RemoveAll(e =>
        {
            if (e.Pinned)
                return false;
            if (++unpinned > _limit)
                return true;
            if (e.Png is null)
                return false;
            images += e.Png.Length;
            return images > ImageBudget;
        }) > 0;
    }
}
