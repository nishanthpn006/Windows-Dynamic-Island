using Island.Core.Clipboard;

namespace Island.Core.Tests;

public class ClipboardHistoryTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now = Now.AddSeconds(1);
    }

    private readonly ClipboardHistory _history = new(new Clock()) { Limit = 3 };

    private void Copy(params string[] texts)
    {
        foreach (var text in texts)
            _history.AddText(text);
    }

    private IEnumerable<string?> Texts => _history.Entries.Select(e => e.Text);

    [Fact]
    public void Same_text_copied_twice_is_one_entry()
    {
        Copy("a", "a");
        Assert.Equal(["a"], Texts);
    }

    [Fact]
    public void Recopy_moves_to_top()
    {
        Copy("a", "b", "a");
        Assert.Equal(["a", "b"], Texts);
    }

    [Fact]
    public void Same_image_is_one_entry()
    {
        _history.AddImage([1, 2]);
        _history.AddImage([1, 2]);
        Assert.Single(_history.Entries);
    }

    [Fact]
    public void Limit_drops_oldest_unpinned()
    {
        Copy("a", "b", "c", "d");
        Assert.Equal(["d", "c", "b"], Texts);
    }

    [Fact]
    public void Pinned_survive_the_limit_and_come_first()
    {
        Copy("keep");
        _history.Pin(_history.Entries[0].Id, true);
        Copy("a", "b", "c", "d");
        Assert.Equal(["keep", "d", "c", "b"], Texts);
    }

    [Fact]
    public void Images_over_the_total_budget_drop_the_oldest()
    {
        _history.ImageBudget = 10;
        _history.AddImage(new byte[6]);
        _history.AddImage(new byte[7]);
        Assert.Equal(7, Assert.Single(_history.Entries).Png!.Length);
    }

    [Fact]
    public void Remove_and_clear_include_pinned()
    {
        Copy("a", "b");
        _history.Pin(_history.Entries[0].Id, true);
        _history.Remove(_history.Entries[1].Id);
        Assert.Equal(["b"], Texts);
        _history.Clear();
        Assert.Empty(_history.Entries);
    }

    [Fact]
    public void Find_filters_by_text_and_kind()
    {
        Copy("Hello world", "other");
        _history.AddImage([1]);
        Assert.Equal("Hello world", Assert.Single(_history.Find("WORLD", null)).Text);
        Assert.Equal(ClipboardKind.Image, Assert.Single(_history.Find("", ClipboardKind.Image)).Kind);
        Assert.Equal(2, _history.Find("", ClipboardKind.Text).Count);
    }
}
