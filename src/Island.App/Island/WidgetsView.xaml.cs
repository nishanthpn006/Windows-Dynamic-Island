using System.Globalization;
using Island.Core.Weather;
using Island.Core.Widgets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BatteryRules = Island.Core.Widgets.Battery;

namespace Island.App.Island;

/// <summary>The widget cards. Compact ones sit two to a row, expanded ones take a row each.</summary>
public sealed partial class WidgetsView : UserControl
{
    private readonly Dictionary<(WidgetKind, long), WidgetCard> _cards = [];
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
        var shown = new List<(WidgetCard Card, bool Expanded)>();
        foreach (var item in items)
        {
            if (item.Kind == WidgetKind.Gpu)
                FillGpus(item, feature, shown);
            else
                shown.Add((Fill(item, feature), item.Expanded));
        }
        Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Arrange(shown);
    }

    private WidgetCard Fill(WidgetItem item, WidgetsFeature feature)
    {
        var settings = feature.Settings;
        bool graph = item.Expanded && settings.Graphs;
        var now = DateTime.Now;
        switch (item.Kind)
        {
            case WidgetKind.Cpu:
                var cpu = Card(item.Kind);
                cpu.Show("CPU",
                    feature.Cpu is null && feature.CpuHistory.Values.Count == 0 ? "Measuring…" : Format.Percent(feature.Cpu),
                    fraction: feature.Cpu, history: graph ? feature.CpuHistory.Values : null);
                return cpu;
            case WidgetKind.Memory:
                var memory = feature.Memory;
                string detail = memory is null ? "" : item.Expanded
                    ? $"{Format.Gigabytes(memory.Used)} used · {Format.Gigabytes(memory.Available)} free · {Format.Gigabytes(memory.Total)} total"
                    : $"{Format.Gigabytes(memory.Used)} of {Format.Gigabytes(memory.Total)}";
                var card = Card(item.Kind);
                card.Show("Memory", Format.Percent(memory?.Percent), detail, memory?.Percent,
                    graph ? feature.MemoryHistory.Values : null);
                return card;
            case WidgetKind.Battery:
                var battery = feature.Battery;
                var power = Card(item.Kind);
                power.Show("Battery",
                    battery is null ? Format.Unavailable : battery.Present ? Format.Percent(battery.Percent) : "None",
                    battery is null ? "" : BatteryRules.Describe(battery), battery?.Percent,
                    warning: BatteryRules.IsLow(battery));
                return power;
            case WidgetKind.Network:
                var connection = feature.Connection;
                var speed = feature.Speed;
                var network = Card(item.Kind);
                network.Show("Network",
                    connection is null ? "Not connected"
                        : speed is null ? "Measuring…"
                        : $"↓ {Format.Speed(speed.Down, settings.SpeedUnit)}  ↑ {Format.Speed(speed.Up, settings.SpeedUnit)}",
                    connection is null ? "" : item.Expanded
                        ? $"Connected · {connection.Name}" + (connection.Name == connection.Kind ? "" : $" · {connection.Kind}")
                        : connection.Name);
                return network;
            case WidgetKind.Clock:
                var clock = Card(item.Kind);
                clock.Show("Time", ClockText.Time(now, settings.ClockFormat, settings.Seconds));
                return clock;
            case WidgetKind.Date:
                var date = Card(item.Kind);
                date.Show("Date", ClockText.Weekday(now),
                    item.Expanded ? now.ToString("D", CultureInfo.CurrentCulture) : ClockText.Date(now));
                return date;
            default:
                return FillWeather(feature);
        }
    }

    private WidgetCard FillWeather(WidgetsFeature feature)
    {
        var card = Card(WidgetKind.Weather);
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
        string age = (feature.IsStale(report) ? "Out of date, from " : "Updated ")
            + report.FetchedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
        card.Show($"Weather · {place.Name}",
            WeatherCodes.Temperature(report.Celsius, RegionInfo.CurrentRegion.IsMetric), $"{text} · {age}",
            footer: source, glyph: glyph);
        return card;
    }

    private void FillGpus(WidgetItem item, WidgetsFeature feature, List<(WidgetCard, bool)> shown)
    {
        var gpus = feature.Gpus.Where(g => feature.Settings.GpuName is not { } name || g.Name == name).ToList();
        // A chosen card that is gone must not leave the widget empty.
        if (gpus.Count == 0)
            gpus = [.. feature.Gpus];
        if (gpus.Count == 0)
        {
            var none = Card(item.Kind);
            none.Show("GPU", feature.CpuHistory.Values.Count == 0 ? "Measuring…" : Format.Unavailable);
            shown.Add((none, item.Expanded));
            return;
        }
        foreach (var gpu in gpus)
        {
            string used = gpu.DedicatedUsed is { } bytes
                ? Format.Gigabytes(bytes) + (gpu.DedicatedTotal is { } total ? " of " + Format.Gigabytes(total) : "") + " dedicated"
                : "Dedicated memory unavailable";
            var card = Card(item.Kind, gpu.Luid);
            card.Show(gpu.Name, Format.Percent(gpu.Percent), used, gpu.Percent,
                item.Expanded && feature.Settings.Graphs ? feature.GpuHistory(gpu.Luid) : null);
            shown.Add((card, item.Expanded));
        }
    }

    private WidgetCard Card(WidgetKind kind, long instance = 0)
    {
        if (!_cards.TryGetValue((kind, instance), out var card))
            _cards[(kind, instance)] = card = new WidgetCard();
        return card;
    }

    /// <summary>Rebuilds the rows only when which cards are shown, or their sizes, change.</summary>
    private void Arrange(List<(WidgetCard Card, bool Expanded)> shown)
    {
        string layout = string.Join("|", shown.Select(s => $"{s.Card.GetHashCode()}:{s.Expanded}"));
        if (layout == _layout)
            return;
        _layout = layout;

        foreach (var row in Cards.Children.OfType<Grid>())
            row.Children.Clear(); // a card can only have one parent
        Cards.Children.Clear();

        Grid? half = null;
        foreach (var (card, expanded) in shown)
        {
            Grid.SetColumnSpan(card.Root, expanded ? 2 : 1);
            if (!expanded && half is not null)
            {
                Grid.SetColumn(card.Root, 1);
                half.Children.Add(card.Root);
                half = null;
                continue;
            }

            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(card.Root, 0);
            row.Children.Add(card.Root);
            Cards.Children.Add(row);
            half = expanded ? null : row;
        }
    }
}
