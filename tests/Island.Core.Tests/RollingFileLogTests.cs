using Island.Core.Diagnostics;

namespace Island.Core.Tests;

public sealed class RollingFileLogTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "island-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private string Current => Path.Combine(_directory, "island.log");

    [Fact]
    public void Creates_the_folder_and_appends_lines()
    {
        var log = new RollingFileLog(_directory);
        log.Write("one");
        log.Write("two");
        Assert.Equal(["one", "two"], File.ReadAllLines(Current));
    }

    [Fact]
    public void Keeps_at_most_three_files_and_the_newest_line_in_the_current_one()
    {
        var log = new RollingFileLog(_directory, maxBytes: 40);
        for (int i = 0; i < 30; i++)
            log.Write($"line number {i:00}");

        Assert.Equal(3, Directory.GetFiles(_directory).Length);
        Assert.Contains("line number 29", File.ReadAllText(Current));
        Assert.All(Directory.GetFiles(_directory), f => Assert.InRange(new FileInfo(f).Length, 1, 60));
    }

    [Fact]
    public void A_locked_log_file_does_not_throw()
    {
        var log = new RollingFileLog(_directory);
        log.Write("one");
        using var held = new FileStream(Current, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        log.Write("two");
    }
}
