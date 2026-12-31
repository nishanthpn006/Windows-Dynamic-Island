using Island.Core.Notes;

namespace Island.Core.Tests;

public sealed class NoteStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void NoNoteYetIsEmpty() => Assert.Equal("", new NoteStore(_directory).Load());

    [Fact]
    public void WhatIsSavedComesBack()
    {
        new NoteStore(_directory).Save("call the bank\rfriday – 5pm");
        new NoteStore(_directory).Save("second\rversion 📝");

        Assert.Equal("second\rversion 📝", new NoteStore(_directory).Load());
    }

    [Fact]
    public void AFileThatCannotBeReadIsNotReportedAsEmpty()
    {
        var store = new NoteStore(_directory);
        store.Save("keep me");
        using var locked = File.Open(Path.Combine(_directory, "notes.txt"), FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Null(store.Load());
    }
}
