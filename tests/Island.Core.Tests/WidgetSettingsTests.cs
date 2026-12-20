using Island.Core.Settings;
using Island.Core.Weather;
using Island.Core.Widgets;

namespace Island.Core.Tests;

public sealed class WidgetSettingsTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("island-widgets").FullName;

    public void Dispose() => Directory.Delete(_directory, true);

    private static WidgetKind[] Kinds(IEnumerable<WidgetItem> items) => [.. items.Select(i => i.Kind)];

    private IslandSettings Load(string json)
    {
        File.WriteAllText(Path.Combine(_directory, "settings.json"), json);
        return new SettingsStore(_directory).Load();
    }

    [Fact]
    public void By_default_every_widget_but_weather_is_on()
    {
        var shown = new WidgetSettings().Visible();
        Assert.Equal(
            [WidgetKind.Date, WidgetKind.Clock, WidgetKind.Battery, WidgetKind.Cpu, WidgetKind.Memory, WidgetKind.Gpu,
             WidgetKind.Network], Kinds(shown));
    }

    [Fact]
    public void Turning_monitoring_off_hides_processor_memory_and_graphics()
    {
        var shown = new WidgetSettings(MonitoringEnabled: false).Visible();
        Assert.DoesNotContain(shown, i => i.Kind is WidgetKind.Cpu or WidgetKind.Memory or WidgetKind.Gpu);
        Assert.Contains(shown, i => i.Kind == WidgetKind.Clock);
    }

    [Fact]
    public void A_list_is_completed_and_cleaned()
    {
        var items = WidgetList.Normalize(
            [new(WidgetKind.Date, Enabled: false), new(WidgetKind.Cpu, Expanded: true), new(WidgetKind.Date), new((WidgetKind)99)]);
        Assert.Equal([WidgetKind.Date, WidgetKind.Cpu], Kinds(items.Take(2)));
        Assert.False(items[0].Enabled);
        Assert.True(items[1].Expanded);
        Assert.Equal(Enum.GetValues<WidgetKind>().Length, items.Count);
        Assert.False(items.Single(i => i.Kind == WidgetKind.Weather).Enabled);
    }

    [Theory]
    [InlineData(WidgetKind.Memory, -1, 3)]
    [InlineData(WidgetKind.Memory, 1, 5)]
    [InlineData(WidgetKind.Date, -1, 0)] // already first
    [InlineData(WidgetKind.Weather, 1, 7)] // already last
    public void Widgets_move_one_place_and_stop_at_the_ends(WidgetKind kind, int step, int index)
    {
        var moved = WidgetList.Move(WidgetList.Defaults, kind, step);
        Assert.Equal(kind, moved[index].Kind);
        Assert.Equal(8, moved.Count);
    }

    [Fact]
    public void Widget_settings_survive_a_restart()
    {
        var store = new SettingsStore(_directory);
        var widgets = new WidgetSettings(
            Items: WidgetList.Move(WidgetList.Defaults, WidgetKind.Clock, -5), RefreshSeconds: 5, Graphs: false,
            GpuName: "Adapter", SpeedUnit: SpeedUnit.Megabytes, ClockFormat: ClockFormat.Hours12, Seconds: true,
            ClockInPill: false, BatteryWarning: false, Place: new Place("Chennai", "India", 13.08, 80.27), WeatherMinutes: 60);
        store.Save(new IslandSettings { Widgets = widgets });

        var loaded = store.Load().Widgets;
        Assert.Equal(widgets.Items, loaded.Items);
        Assert.Equal(widgets with { Items = null }, loaded with { Items = null });
    }

    [Fact]
    public void An_older_file_gets_the_defaults() =>
        Assert.Equal(new WidgetSettings(), Load("""{"Version":1,"Mode":"Notch"}""").Widgets);

    [Theory]
    [InlineData("""{"Version":1,"Widgets":null}""", 2, 30)]
    [InlineData("""{"Version":1,"Widgets":{"RefreshSeconds":0,"WeatherMinutes":1}}""", 1, 15)]
    [InlineData("""{"Version":1,"Widgets":{"RefreshSeconds":999,"WeatherMinutes":999}}""", 10, 180)]
    public void Out_of_range_values_are_brought_back(string json, int seconds, int minutes)
    {
        var widgets = Load(json).Widgets;
        Assert.Equal((seconds, minutes), (widgets.RefreshSeconds, widgets.WeatherMinutes));
    }

    [Fact]
    public void An_unknown_widget_does_not_lose_the_other_settings()
    {
        var settings = Load("""{"Version":1,"Mode":"Notch","Widgets":{"Items":[{"Kind":"Stocks"},{"Kind":"Date"}]}}""");
        Assert.Equal(IslandMode.Notch, settings.Mode);
        Assert.Equal(WidgetKind.Date, settings.Widgets.Items![0].Kind);
        Assert.Equal(8, settings.Widgets.Items.Count);
    }
}

public sealed class WidgetSettingsDamageTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("island-damage").FullName;

    public void Dispose() => Directory.Delete(_directory, true);

    [Theory]
    [InlineData("""{"Items":[{"Kind":{"x":1}},{"Kind":"Date"}]}""")]
    [InlineData("""{"Items":[{"Kind":["Cpu"]}]}""")]
    [InlineData("""{"Items":[{"Kind":"Cpu","Enabled":"yes"}]}""")]
    [InlineData("""{"Place":"Paris"}""")]
    [InlineData("""{"ClockFormat":7.5}""")]
    [InlineData("\"nonsense\"")]
    public void Damaged_widget_settings_do_not_cost_the_rest(string widgets)
    {
        File.WriteAllText(Path.Combine(_directory, "settings.json"),
            """{"Version":1,"Mode":"Notch","Widgets":""" + widgets + "}");
        var settings = new SettingsStore(_directory).Load();
        Assert.Equal(IslandMode.Notch, settings.Mode);
        Assert.NotNull(settings.Widgets);
    }
}
