using BatteryRules = Island.Core.Widgets.Battery;
using Island.Core.Widgets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Island.App.Island;

/// <summary>The widget cards. Compact ones sit two to a row, expanded ones take a row each.</summary>
public sealed partial class WidgetsView : UserControl
{
    private readonly Dictionary<(WidgetKind, long), WidgetCard> _cards = [];
    private WidgetsFeature? _feature;
    private List<WidgetItem> _items = [new(WidgetKind.Cpu), new(WidgetKind.Memory), new(WidgetKind.Gpu, Expanded: true), new(WidgetKind.Battery), new(WidgetKind.Network), new(WidgetKind.Clock), new(WidgetKind.Date)];
    private string _layout = "";

    public WidgetsView() => InitializeComponent();

    public Control DefaultFocus => Scroller;

    internal void Attach(WidgetsFeature feature)
    {
        _feature = feature;
        feature.Updated += Refresh;
        Refresh();
    }

    public void SetLive(bool live)
    {
        _feature?.SetLive(live);
        if (live)
            Refresh();
    }

    private void Refresh()
    {
        if (_feature is not { } feature)
            return;
        var shown = new List<(WidgetCard Card, bool Expanded)>();
        foreach (var item in _items.Where(i => i.Enabled))
            Fill(item, feature, shown);
        Arrange(shown);
    }

    private void Fill(WidgetItem item, WidgetsFeature feature, List<(WidgetCard, bool)> shown)
    {
        switch (item.Kind)
        {
            case WidgetKind.Cpu:
                Card(item.Kind, "CPU").Show("CPU",
                    feature.Cpu is null && feature.CpuHistory.Values.Count == 0 ? "Measuring…" : Format.Percent(feature.Cpu), fraction: feature.Cpu,
                    history: item.Expanded ? feature.CpuHistory.Values : null);
                break;
            case WidgetKind.Memory:
                var memory = feature.Memory;
                string detail = memory is null ? "" : item.Expanded
                    ? $"{Format.Gigabytes(memory.Used)} used · {Format.Gigabytes(memory.Available)} free · {Format.Gigabytes(memory.Total)} total"
                    : $"{Format.Gigabytes(memory.Used)} of {Format.Gigabytes(memory.Total)}";
                Card(item.Kind, "Memory").Show("Memory", Format.Percent(memory?.Percent), detail, memory?.Percent,
                    item.Expanded ? feature.MemoryHistory.Values : null);
                break;
            case WidgetKind.Battery:
                var battery = feature.Battery;
                Card(item.Kind, "Battery").Show("Battery",
                    battery is null ? Format.Unavailable : battery.Present ? Format.Percent(battery.Percent) : "None",
                    battery is null ? "" : BatteryRules.Describe(battery), battery?.Percent,
                    warning: BatteryRules.IsLow(battery));
                break;
            case WidgetKind.Network:
                var connection = feature.Connection;
                var speed = feature.Speed;
                Card(item.Kind, "Network").Show("Network",
                    connection is null ? "Not connected"
                        : speed is null ? "Measuring…"
                        : $"↓ {Format.Speed(speed.Down, SpeedUnit.Auto)}  ↑ {Format.Speed(speed.Up, SpeedUnit.Auto)}",
                    connection is null ? "" : item.Expanded ? $"Connected · {connection.Name} · {connection.Kind}" : connection.Name);
                break;
            case WidgetKind.Clock:
                Card(item.Kind, "Time").Show("Time", ClockText.Time(DateTime.Now, feature.ClockFormat, feature.ShowSeconds));
                break;
            case WidgetKind.Date:
                Card(item.Kind, "Date").Show("Date", ClockText.Weekday(DateTime.Now), ClockText.Date(DateTime.Now));
                break;
            case WidgetKind.Gpu:
                if (feature.Gpus.Count == 0)
                {
                    Card(item.Kind, "GPU").Show("GPU", Format.Unavailable);
                    break;
                }
                foreach (var gpu in feature.Gpus)
                {
                    string used = gpu.DedicatedUsed is { } bytes
                        ? Format.Gigabytes(bytes) + (gpu.DedicatedTotal is { } total ? " of " + Format.Gigabytes(total) : "")
                            + " dedicated"
                        : "Dedicated memory unavailable";
                    var card = Card(item.Kind, "GPU", gpu.Luid);
                    card.Show(gpu.Name, Format.Percent(gpu.Percent), used, gpu.Percent,
                        item.Expanded ? feature.GpuHistory(gpu.Luid) : null);
                    shown.Add((card, item.Expanded));
                }
                return;
        }
        if (_cards.TryGetValue((item.Kind, 0), out var single))
            shown.Add((single, item.Expanded));
    }

    private WidgetCard Card(WidgetKind kind, string title, long instance = 0)
    {
        if (!_cards.TryGetValue((kind, instance), out var card))
            _cards[(kind, instance)] = card = new WidgetCard(title);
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
            Grid.SetColumnSpan(card.Root, expanded ? 2 : 1);
            row.Children.Add(card.Root);
            Cards.Children.Add(row);
            half = expanded ? null : row;
        }
    }
}
