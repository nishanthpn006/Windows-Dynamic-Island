using Island.Core.Clipboard;
using Island.Core.Settings;

namespace Island.Core.Tests;

public class ClipboardRulesTests
{
    private static ClipboardKind? Accept(string? text = null, byte[]? png = null, string? format = null,
        int? canInclude = null, IslandSettings? settings = null) =>
        ClipboardRules.Accept(new ClipboardCapture(text, png, format is null ? [] : [format], canInclude),
            settings ?? new IslandSettings());

    [Fact]
    public void Ordinary_copies_are_accepted_text_first()
    {
        Assert.Equal(ClipboardKind.Text, Accept("hello", [1]));
        Assert.Equal(ClipboardKind.Image, Accept(png: [1]));
    }

    [Theory]
    [InlineData("ExcludeClipboardContentFromMonitorProcessing")]
    [InlineData("Clipboard Viewer Ignore")]
    public void Private_formats_are_rejected(string format) => Assert.Null(Accept("secret", format: format));

    [Fact]
    public void Cannot_include_flag_zero_is_rejected()
    {
        Assert.Null(Accept("secret", canInclude: 0));
        Assert.NotNull(Accept("fine", canInclude: 1));
    }

    [Theory]
    [InlineData("-----BEGIN RSA PRIVATE KEY-----\nabc")]
    [InlineData("4111 1111 1111 1111")]
    [InlineData("4111-1111-1111-1111")]
    public void Private_key_and_card_number_are_rejected(string text)
    {
        Assert.Null(Accept(text));
        Assert.NotNull(Accept(text, settings: new IslandSettings(ClipboardExcludeSensitive: false)));
    }

    [Theory]
    [InlineData("4111 1111 1111 1112")]
    [InlineData("call 4111111111111111 now")]
    [InlineData("12345")]
    public void Other_numbers_are_kept(string text) => Assert.NotNull(Accept(text));

    [Fact]
    public void Oversize_and_empty_content_is_rejected()
    {
        Assert.Null(Accept(new string('a', ClipboardRules.MaxTextLength + 1)));
        Assert.Null(Accept(png: new byte[ClipboardRules.MaxImageBytes + 1]));
        Assert.Null(Accept(""));
        Assert.Null(Accept());
    }

    [Fact]
    public void Disabled_kind_is_rejected()
    {
        Assert.Null(Accept("a", settings: new IslandSettings(ClipboardText: false)));
        Assert.Null(Accept(png: [1], settings: new IslandSettings(ClipboardImages: false)));
        Assert.Equal(ClipboardKind.Image, Accept("a", [1], settings: new IslandSettings(ClipboardText: false)));
    }
}
