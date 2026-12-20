using System.Security.Cryptography;
using System.Text;
using Island.Core.Clipboard;
using Island.Core.Storage;

namespace Island.Core.Tests;

public sealed class ClipboardStoreTests : IDisposable
{
    /// <summary>Stands in for DPAPI: unreadable as text, and refuses what it did not write.</summary>
    private sealed class Flip : IDataProtector
    {
        public byte[] Protect(byte[] data) => [0x42, .. data.Select(b => (byte)~b)];
        public byte[] Unprotect(byte[] data) => data is [0x42, .. var rest]
            ? [.. rest.Select(b => (byte)~b)]
            : throw new CryptographicException();
    }

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "island-tests-" + Guid.NewGuid().ToString("N"));
    private readonly ClipboardStore _store;

    public ClipboardStoreTests() => _store = new ClipboardStore(_directory, new Flip());

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private static ClipboardEntry Text(string text, bool pinned = false) =>
        new(Guid.NewGuid(), ClipboardKind.Text, text, null, DateTimeOffset.UnixEpoch, pinned);

    private ClipboardStore Reopened() => new(_directory, new Flip());

    [Fact]
    public void Round_trips_pins_and_images()
    {
        var image = new ClipboardEntry(Guid.NewGuid(), ClipboardKind.Image, null, [1, 2, 3], DateTimeOffset.UnixEpoch, false);
        _store.Save([Text("a", pinned: true), image]);

        var loaded = Reopened().Load();

        Assert.Equal(2, loaded.Count);
        Assert.True(loaded.Single(e => e.Text == "a").Pinned);
        Assert.Equal([1, 2, 3], loaded.Single(e => e.Kind == ClipboardKind.Image).Png);
    }

    [Fact]
    public void Removed_entries_leave_the_disk()
    {
        var a = Text("a");
        _store.Save([a, Text("b")]);
        _store.Save([a]);
        Assert.Equal("a", Assert.Single(Reopened().Load()).Text);
    }

    [Fact]
    public void File_is_not_readable_as_plain_text()
    {
        _store.Save([Text("very-private")]);
        var bytes = File.ReadAllBytes(Assert.Single(Directory.GetFiles(_directory)));
        Assert.DoesNotContain("very-private", Encoding.UTF8.GetString(bytes));
    }

    [Fact]
    public void Corrupt_file_is_set_aside_and_the_rest_load()
    {
        _store.Save([Text("good")]);
        var bad = Path.Combine(_directory, Guid.NewGuid().ToString("N") + ".clip");
        File.WriteAllText(bad, "half written");

        Assert.Equal("good", Assert.Single(Reopened().Load()).Text);
        Assert.True(File.Exists(bad + ".bad"));
    }

    [Fact]
    public void Clear_erases_the_files_including_set_aside_ones()
    {
        _store.Save([Text("a")]);
        File.WriteAllText(Path.Combine(_directory, "old.clip.bad"), "x");
        _store.Erase();
        Assert.Empty(Directory.GetFiles(_directory));
    }
}
