using Island.Core.Settings;

namespace Island.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "island-tests-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _store;

    public SettingsStoreTests() => _store = new SettingsStore(_directory);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private string SettingsFile => Path.Combine(_directory, "settings.json");
    private string BadFile => SettingsFile + ".bad";

    private void WriteFile(string content)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(SettingsFile, content);
    }

    [Fact]
    public void Saved_settings_load_again()
    {
        var saved = new IslandSettings(Mode: IslandMode.Notch, Theme: IslandTheme.Graphite, HorizontalOffset: -40,
            VerticalOffset: 12, MonitorId: @"\\?\DISPLAY#A", HideInFullscreen: false, ReduceMotion: true);
        _store.Save(saved);
        _store.Save(saved); // second save replaces an existing file
        Assert.Equal(saved, new SettingsStore(_directory).Load());
        Assert.Equal([SettingsFile], Directory.GetFiles(_directory));
    }

    [Fact]
    public void Choices_are_stored_as_readable_names()
    {
        _store.Save(new IslandSettings(Mode: IslandMode.Notch));
        Assert.Contains("\"Notch\"", File.ReadAllText(SettingsFile));
    }

    [Fact]
    public void Missing_file_gives_defaults_without_creating_anything()
    {
        Assert.Equal(new IslandSettings(), _store.Load());
        Assert.False(Directory.Exists(_directory));
    }

    [Fact]
    public void Settings_left_out_of_the_file_keep_their_defaults()
    {
        WriteFile("""{ "mode": "Notch" }""");
        Assert.Equal(new IslandSettings(Mode: IslandMode.Notch), _store.Load());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{ "Version": 99, "Mode": "Notch" }""")]
    [InlineData("""{ "Mode": "Triangle" }""")]
    [InlineData("""{ "Theme": 7 }""")]
    public void Unusable_file_gives_defaults_and_is_kept_aside(string content)
    {
        WriteFile(content);
        Assert.Equal(new IslandSettings(), _store.Load());
        Assert.Equal(content, File.ReadAllText(BadFile));
        Assert.False(File.Exists(SettingsFile));
    }

    [Theory]
    [InlineData(-9999, -5, -2000, 0)]
    [InlineData(9999, 9999, 2000, 200)]
    public void Offsets_are_clamped_on_load_and_save(int x, int y, int expectedX, int expectedY)
    {
        var expected = new IslandSettings(HorizontalOffset: expectedX, VerticalOffset: expectedY);
        WriteFile($$"""{ "HorizontalOffset": {{x}}, "VerticalOffset": {{y}} }""");
        Assert.Equal(expected, _store.Load());

        IslandSettings? announced = null;
        _store.Changed += s => announced = s;
        _store.Save(new IslandSettings(HorizontalOffset: x, VerticalOffset: y));
        Assert.Equal(expected, announced);
        Assert.Equal(expected, _store.Load());
    }

    [Fact]
    public void Failed_write_reports_the_error_and_keeps_the_old_file()
    {
        var original = new IslandSettings(Mode: IslandMode.Notch);
        _store.Save(original);
        int changes = 0;
        _store.Changed += _ => changes++;

        using (new FileStream(SettingsFile + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
            Assert.ThrowsAny<IOException>(() => _store.Save(new IslandSettings(Theme: IslandTheme.Graphite)));

        Assert.Equal(original, _store.Load());
        Assert.Equal(0, changes);
    }

    [Fact]
    public void Locked_file_gives_defaults_and_is_left_alone()
    {
        _store.Save(new IslandSettings(Mode: IslandMode.Notch));
        using (new FileStream(SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(new IslandSettings(), _store.Load());
        Assert.False(File.Exists(BadFile));
    }
}

public sealed class Phase3SettingsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "island-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private IslandSettings Load(string json)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "settings.json"), json);
        return new SettingsStore(_directory).Load();
    }

    [Fact]
    public void A_phase_2_file_loads_with_clipboard_off_and_controls_shown()
    {
        var loaded = Load("""{ "Version": 1, "Mode": "Notch", "NotificationSeconds": 7 }""");
        Assert.False(loaded.ClipboardEnabled);
        Assert.True(loaded.ShelfPersist && loaded.ShowVolume && loaded.ShowBrightness);
        Assert.Null(loaded.HiddenShortcuts);
    }

    [Theory]
    [InlineData(-4, 10)]
    [InlineData(100000, 200)]
    public void Clipboard_limit_is_clamped(int stored, int expected) =>
        Assert.Equal(expected, Load($$"""{ "ClipboardLimit": {{stored}} }""").ClipboardLimit);

    [Fact]
    public void Hidden_shortcuts_survive_a_save()
    {
        var store = new SettingsStore(_directory);
        store.Save(new IslandSettings(HiddenShortcuts: ["wifi"]));
        Assert.Equal(["wifi"], store.Load().HiddenShortcuts!);
    }
}
