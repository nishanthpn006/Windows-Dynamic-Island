using System.Security.Cryptography;
using Island.Core.Shelf;

namespace Island.Core.Tests;

public sealed class FileShelfTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "island-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FileShelf _shelf = new(TimeProvider.System);

    public FileShelfTests() => Directory.CreateDirectory(_directory);

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string Make(string name, string content = "x")
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, content);
        return path;
    }

    private ShelfStore Store => new(Path.Combine(_directory, "data"));

    [Fact]
    public void Adds_several_and_ignores_duplicates_by_case_and_folders()
    {
        var a = Make("a.txt");
        var b = Make("b.zip");
        Assert.Equal(2, _shelf.Add([a, b, a.ToUpperInvariant(), _directory, ""]));
        Assert.Equal([a, b], _shelf.Items.Select(i => i.Path));
    }

    [Fact]
    public void Limit_is_respected()
    {
        Assert.Equal(FileShelf.MaxItems,
            _shelf.Add(Enumerable.Range(0, FileShelf.MaxItems + 5).Select(i => $@"C:\none\{i}.txt")));
        Assert.Equal(FileShelf.MaxItems, _shelf.Items.Count);
    }

    [Fact]
    public void Remove_and_clear_leave_original_files_unchanged()
    {
        var a = Make("a.txt", "original");
        var b = Make("b.txt");
        var hash = SHA256.HashData(File.ReadAllBytes(a));
        var written = File.GetLastWriteTimeUtc(a);

        _shelf.Add([a, b]);
        _shelf.Remove(a.ToUpperInvariant());
        Assert.Equal([b], _shelf.Items.Select(i => i.Path));
        _shelf.Clear();

        Assert.Empty(_shelf.Items);
        Assert.Equal(hash, SHA256.HashData(File.ReadAllBytes(a)));
        Assert.Equal(written, File.GetLastWriteTimeUtc(a));
        Assert.True(File.Exists(b));
    }

    [Fact]
    public async Task Present_and_missing_files_are_reported()
    {
        var a = Make("a.txt", "12345");
        var found = await ShelfFiles.InspectAsync(a);
        Assert.Equal((ShelfStatus.Available, 5L), (found.Status, found.Size));
        File.Delete(a);
        Assert.Equal(ShelfStatus.Missing, (await ShelfFiles.InspectAsync(a)).Status);
        Assert.Equal(ShelfStatus.Missing, (await ShelfFiles.InspectAsync(Path.Combine(_directory, "no", "b"))).Status);
    }

    [Fact]
    public void Store_round_trips()
    {
        _shelf.Add([Make("a.txt"), Make("b.txt")]);
        Store.Save(_shelf.Items);
        Assert.Equal(_shelf.Items, Store.Load());
    }

    [Fact]
    public void Corrupt_store_is_set_aside()
    {
        var data = Path.Combine(_directory, "data");
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "shelf.json"), "[{ half");
        Assert.Empty(Store.Load());
        Assert.True(File.Exists(Path.Combine(data, "shelf.json.bad")));
    }

    [Fact]
    public void Erase_removes_the_saved_shelf()
    {
        _shelf.Add([Make("a.txt")]);
        Store.Save(_shelf.Items);
        Store.Erase();
        Assert.Empty(Store.Load());
    }
}
