using Island.Core.Layout;
using Island.Core.Links;
using Island.Core.Notifications;

namespace Island.Core.Tests;

public sealed class NavigationTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void The_tabs_follow_the_order_of_the_icons() =>
        Assert.Equal(
            ["Home", "Websites", "Notifications", "Communication", "Files",
             "Clipboard", "Notes", "Widgets", "Controls", "Shortcuts", "Audio"],
            Enum.GetNames<IslandTab>());

    [Fact]
    public void Message_lists_are_as_tall_as_the_notification_list()
    {
        Assert.Equal(IslandLayout.TallHeight, IslandLayout.TabHeight(IslandTab.Communication));
        Assert.Equal(IslandLayout.HomeHeight, IslandLayout.TabHeight(IslandTab.Websites));
    }

    [Theory]
    [InlineData("youtube.com", "youtube.com", "https://youtube.com/")]
    [InlineData("  https://www.example.org/a?b=1 ", "example.org", "https://www.example.org/a?b=1")]
    [InlineData("http://localhost:3000", "localhost", "http://localhost:3000/")]
    public void A_web_address_can_be_pinned(string typed, string name, string url) =>
        Assert.Equal(new PinnedSite(name, url), PinnedSite.From(typed));

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("two words.com")]
    [InlineData("file:///C:/Windows/System32/cmd.exe")]
    [InlineData("ms-settings:network")]
    [InlineData("javascript:alert(1)")]
    [InlineData(@"C:\tools\run.exe")]
    [InlineData("https://user:secret@example.com")]
    public void Anything_else_cannot(string typed) => Assert.Null(PinnedSite.From(typed));

    [Theory]
    [InlineData(@"C:\Program Files\App\App.exe", "App")]
    [InlineData(@"C:\Menu\My tool.LNK", "My tool")]
    public void A_program_or_its_shortcut_can_take_a_slot(string path, string name) =>
        Assert.Equal(new AppSlot(name, path), AppSlot.From(path));

    [Theory]
    [InlineData(@"C:\notes.txt")]
    [InlineData(@"C:\script.ps1")]
    [InlineData("relative.exe")]
    [InlineData("")]
    public void Other_files_cannot(string path) => Assert.Null(AppSlot.From(path));

    [Fact]
    public void Pins_are_kept_and_read_back_without_repeats()
    {
        var pins = new Pins(_directory);
        Assert.True(pins.AddSite("example.com"));
        Assert.False(pins.AddSite("https://example.com/"));
        Assert.True(pins.AddApp(@"C:\a\One.exe"));
        var again = new Pins(_directory);
        Assert.Equal("example.com", Assert.Single(again.Sites).Name);
        Assert.Equal("One", Assert.Single(again.Apps).Name);
        again.RemoveSite(again.Sites[0].Url);
        again.RemoveApp(again.Apps[0].Path);
        Assert.Empty(new Pins(_directory).Sites);
        Assert.Empty(new Pins(_directory).Apps);
    }

    [Fact]
    public void The_slots_are_limited()
    {
        var pins = new Pins(_directory);
        for (int n = 0; n < Pins.MaxApps + 2; n++)
            pins.AddApp($@"C:\a\App{n}.exe");
        for (int n = 0; n < Pins.MaxSites + 2; n++)
            pins.AddSite($"site{n}.com");
        Assert.Equal(Pins.MaxApps, pins.Apps.Count);
        Assert.Equal(Pins.MaxSites, pins.Sites.Count);
    }

    [Fact]
    public void An_edited_file_cannot_smuggle_in_other_targets()
    {
        File.WriteAllText(Path.Combine(_directory, "pins.json"),
            """{"Sites":[{"Name":"x","Url":"file:///C:/x.exe"},{"Name":"ok","Url":"https://ok.com/"}],"Apps":[{"Name":"bad","Path":"C:\\x.bat"}]}""");
        var pins = new Pins(_directory);
        Assert.Equal("ok.com", Assert.Single(pins.Sites).Name);
        Assert.Empty(pins.Apps);
    }

    [Fact]
    public void A_damaged_file_is_set_aside()
    {
        File.WriteAllText(Path.Combine(_directory, "pins.json"), "not json");
        Assert.Empty(new Pins(_directory).Sites);
        Assert.True(File.Exists(Path.Combine(_directory, "pins.json.bad")));
    }

    [Theory]
    [InlineData("WhatsApp", true)]
    [InlineData("Microsoft Teams", true)]
    [InlineData("Outlook (new)", true)]
    [InlineData("Discord", true)]
    [InlineData("Windows Security", false)]
    [InlineData("Snipping Tool", false)]
    public void Messaging_apps_are_told_apart(string app, bool expected) => Assert.Equal(expected, MessagingApps.Includes(app));
}
