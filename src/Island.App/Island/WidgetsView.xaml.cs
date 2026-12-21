using System.Globalization;
using Island.Core.Weather;
using Island.Core.Widgets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Island;

/// <summary>The widget cards. Compact ones sit two to a row, expanded ones take a row each.</summary>
public sealed partial class WidgetsView : UserControl
{
    private readonly WidgetCard _weather = new();
    private readonly BatteryCard _battery = new();
    private readonly CalendarCard _calendar = new();
    private readonly SystemCard _system = new();
    private WidgetsFeature? _feature;
    private string _layout = "";
    private bool _live;

    public WidgetsView() => InitializeComponent();

    public Control DefaultFocus => Scroller;

    internal void Attach(WidgetsFeature feature)
    {
        _feature = feature;
        feature.Updated += () =>
        {
            if (_live)
                Refresh();
        };
    }

    public void SetLive(bool live)
    {
        _live = live;
        _feature?.SetLive(live);
        if (live)
            Refresh();
    }

    private void Refresh()
    {
        if (_feature is not { } feature)
            return;
        var items = feature.Settings.Visible();
        var shown = new List<(FrameworkElement Tile, bool Expanded)>();
        var lines = new List<string>();
        int systemAt = -1;
        bool wide = false;
        var now = DateTime.Now;
        var clock = items.FirstOrDefault(i => i.Kind == WidgetKind.Clock);
        var date = items.FirstOrDefault(i => i.Kind == WidgetKind.Date);
        bool timeShown = false;
        foreach (var item in items)
        {
            // The machine's readings share one tile, where the first of them sits.
            if (item.Kind is WidgetKind.Cpu or WidgetKind.Memory or WidgetKind.Gpu or WidgetKind.Network)
            {
                if (systemAt < 0)
                {
                    systemAt = shown.Count;
                    shown.Add((_system.Root, false));
                }
                FillLines(item, feature, lines);
                wide |= item.Expanded;
            }
            else if (item.Kind is WidgetKind.Date or WidgetKind.Clock)
            {
                if (timeShown)
                    continue;
                timeShown = true;
                _calendar.Show(now,
                    clock is null ? null : ClockText.Time(now, feature.Settings.ClockFormat, feature.Settings.Seconds),
                    date is not null);
                shown.Add((_calendar.Root, date is { Expanded: true } || clock is { Expanded: true }));
            }
            else if (item.Kind == WidgetKind.Battery)
            {
                _battery.Show(feature.Battery);
                shown.Add((_battery.Root, item.Expanded));
            }
            else
                shown.Add((FillWeather(feature).Root, item.Expanded));
        }
        if (systemAt >= 0)
        {
            _system.Arrange(lines);
            shown[systemAt] = (_system.Root, wide);
        }
        Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Arrange(shown);
    }

    private void FillLines(WidgetItem item, WidgetsFeature feature, List<string> lines)
    {
        var settings = feature.Settings;
        switch (item.Kind)
        {
            case WidgetKind.Cpu:
                lines.Add("cpu");
                _system.Show("cpu", "CPU", "CPU",
                    feature.WarmingUp ? "Measuring…" : Format.Percent(feature.Cpu),
                    history: settings.Graphs ? feature.CpuHistory : null);
                break;
            case WidgetKind.Memory:
                var memory = feature.Memory;
                lines.Add("ram");
                _system.Show("ram", "RAM", "Memory", Format.Percent(memory?.Percent),
                    memory is null || !item.Expanded ? ""
                        : $"{Format.Gigabytes(memory.Used)} used · {Format.Gigabytes(memory.Available)} free · {Format.Gigabytes(memory.Total)} total",
                    settings.Graphs ? feature.MemoryHistory : null, SystemCard.Ram);
                break;
            case WidgetKind.Gpu:
                FillGpus(item, feature, lines);
                break;
            default:
                var connection = feature.Connection;
                var speed = feature.Speed;
                lines.Add("net");
                _system.Show("net", "NET", "Network",
                    !feature.HasSample ? "Measuring…"
                        : connection is null ? "Not connected"
                        : speed is null ? "Measuring…"
                        : $"↓ {Format.Speed(speed.Down, settings.SpeedUnit)}  ↑ {Format.Speed(speed.Up, settings.SpeedUnit)}",
                    connection is null || !item.Expanded ? ""
                        : $"Connected · {connection.Name}" + (connection.Name == connection.Kind ? "" : $" · {connection.Kind}"));
                break;
        }
    }

    private WidgetCard FillWeather(WidgetsFeature feature)
    {
        var card = _weather;
        const string source = "Weather data by Open-Meteo.com";
        if (feature.Settings.Place is not { } place)
        {
            card.Show("Weather", "No city chosen", "Choose one in Settings.");
            return card;
        }
        if (feature.Weather is not { } report)
        {
            card.Show("Weather", feature.WeatherFailed ? Format.Unavailable : "Loading…", place.Name, footer: source);
            return card;
        }
        var (text, glyph) = WeatherCodes.Describe(report.Code);
        var fetched = report.FetchedAt.ToLocalTime();
        string age = (feature.IsStale(report) ? "Out of date, from " : "Updated ")
            + fetched.ToString(fetched.Date == DateTime.Today ? "t" : "g", CultureInfo.CurrentCulture);
        card.Show($"Weather · {place.Name}",
            WeatherCodes.Temperature(report.Celsius, RegionInfo.CurrentRegion.IsMetric), $"{text} · {age}",
            footer: source, glyph: glyph);
        return card;
    }

    private void FillGpus(WidgetItem item, WidgetsFeature feature, List<string> lines)
    {
        var gpus = feature.Gpus.Where(g => feature.Settings.GpuName is not { } name || g.Name == name).ToList();
        // A chosen card that is gone must not leave the widget empty.
        if (gpus.Count == 0)
            gpus = [.. feature.Gpus];
        if (gpus.Count == 0)
        {
            lines.Add("gpu");
            _system.Show("gpu", "GPU", "GPU", !feature.HasSample ? "Measuring…" : Format.Unavailable,
                color: SystemCard.Graphics);
            return;
        }
        int number = 1;
        foreach (var gpu in gpus)
        {
            string used = gpu.DedicatedUsed is { } bytes
                ? Format.Gigabytes(bytes) + (gpu.DedicatedTotal is { } total ? " of " + Format.Gigabytes(total) : "") + " dedicated"
                : "Dedicated memory unavailable";
            string key = "gpu" + gpu.Luid;
            lines.Add(key);
            string temperature = gpu.Celsius is { } c ? $"{c:0}°C" : Format.Unavailable;
            _system.Show(key, gpus.Count == 1 ? "GPU" : $"GPU{number++}", $"{gpu.Name} · Temperature: {temperature}",
                feature.WarmingUp ? "Measuring…" : Format.Percent(gpu.Percent),
                item.Expanded ? $"{gpu.Name} · {used}" : "",
                feature.Settings.Graphs ? feature.GpuHistory(gpu.Luid) : null, SystemCard.Graphics,
                gpu.Celsius is null ? "" : temperature);
        }
    }

    /// <summary>Rebuilds the rows only when which tiles are shown, or their sizes, change.</summary>
    private void Arrange(List<(FrameworkElement Tile, bool Expanded)> shown)
    {
        string layout = string.Join("|", shown.Select(s => $"{s.Tile.GetHashCode()}:{s.Expanded}"));
        if (layout == _layout)
            return;
        _layout = layout;

        foreach (var row in Cards.Children.OfType<Grid>())
            row.Children.Clear(); // a tile can only have one parent
        Cards.Children.Clear();

        Grid? half = null;
        foreach (var (tile, expanded) in shown)
        {
            if (!expanded && half is not null)
            {
                Grid.SetColumnSpan((FrameworkElement)half.Children[0], 1);
                Grid.SetColumnSpan(tile, 1);
                Grid.SetColumn(tile, 1);
                half.Children.Add(tile);
                half = null;
                continue;
            }

            // Use the full row until there is another compact card to share it.
            Grid.SetColumnSpan(tile, 2);
            var row = new Grid { ColumnSpacing = 6 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(tile, 0);
            row.Children.Add(tile);
            Cards.Children.Add(row);
            half = expanded ? null : row;
        }
    }
}
