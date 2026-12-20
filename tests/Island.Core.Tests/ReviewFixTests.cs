using Island.Core.Shelf;
using Island.Core.State;
using Island.Core.Storage;

namespace Island.Core.Tests;

public sealed class ReviewFixTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "island-tests-" + Guid.NewGuid().ToString("N"));

    public ReviewFixTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void One_reason_ending_leaves_the_others_holding()
    {
        var holds = new HoldSet();
        holds.Add(HoldReason.Typing);
        holds.Add(HoldReason.Dragging);
        holds.Add(HoldReason.Dragging);

        Assert.False(holds.Remove(HoldReason.Dragging));
        Assert.True(holds.Remove(HoldReason.Typing));
    }

    [Fact]
    public void Releasing_what_was_never_held_does_nothing()
    {
        var holds = new HoldSet();
        Assert.False(holds.Remove(HoldReason.Dragging));
        holds.Add(HoldReason.Typing);
        holds.Clear();
        Assert.False(holds.Remove(HoldReason.Typing));
    }

    [Fact]
    public void A_shelf_file_that_was_locked_is_kept_when_saving_later()
    {
        string path = Path.Combine(_directory, "shelf.json");
        var store = new ShelfStore(_directory);
        store.Save([new ShelfItem(@"C:\old.txt", DateTimeOffset.UnixEpoch)]);
        byte[] original = File.ReadAllBytes(path);
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Empty(store.Load());

        store.Save([new ShelfItem(@"C:\new.txt", DateTimeOffset.UnixEpoch)]);

        Assert.Equal(original, File.ReadAllBytes(path + ".bad"));
        Assert.Equal(@"C:\new.txt", Assert.Single(store.Load()).Path);
    }

    [Fact]
    public void A_second_file_set_aside_does_not_replace_the_first()
    {
        string path = Path.Combine(_directory, "x.json");
        File.WriteAllText(path, "first");
        SafeFile.SetAside(path);
        File.WriteAllText(path, "second");
        SafeFile.SetAside(path);

        Assert.Equal("first", File.ReadAllText(path + ".bad"));
        Assert.Equal("second", File.ReadAllText(path + ".bad1"));
    }
}
