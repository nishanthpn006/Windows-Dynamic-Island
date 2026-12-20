using Island.Core.Weather;
using Island.Core.Widgets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Island.App.Settings;

/// <summary>The widget part of the settings window. It edits a copy and says when that changed.</summary>
public sealed partial class WidgetSettingsPanel : UserControl
{
    private const string AllCards = "All graphics cards";

    private WidgetSettings _value = new();
    private Func<string, Task<IReadOnlyList<Place>?>> _search = _ => Task.FromResult<IReadOnlyList<Place>?>(null);
    private IReadOnlyList<string> _adapters = [];
    private IReadOnlyList<Place> _found = [];
    private bool _loading;

    public WidgetSettingsPanel() => InitializeComponent();

    public event Action? Changed;

    public WidgetSettings Value => _value;

    public void Attach(IReadOnlyList<string> adapters, Func<string, Task<IReadOnlyList<Place>?>> search) =>
        (_adapters, _search) = (adapters, search);

    public void Show(WidgetSettings settings)
    {
        _loading = true;
        _value = settings;
        Monitoring.IsOn = settings.MonitoringEnabled;
        Seconds.Value = settings.RefreshSeconds;
        Graphs.IsOn = settings.Graphs;
        List<string> cards = [AllCards, .. _adapters];
        if (settings.GpuName is { } saved && !cards.Contains(saved))
            cards.Add(saved);
        Gpu.ItemsSource = cards;
        Gpu.SelectedIndex = settings.GpuName is null ? 0 : cards.IndexOf(settings.GpuName);
        Units.ItemsSource = new[] { "Automatic", "KB/s", "MB/s" };
        Units.SelectedIndex = (int)settings.SpeedUnit;
        TimeFormat.ItemsSource = new[] { "As Windows", "12-hour", "24-hour" };
        TimeFormat.SelectedIndex = (int)settings.ClockFormat;
        ShowSeconds.IsOn = settings.Seconds;
        ClockInPill.IsOn = settings.ClockInPill;
        BatteryWarning.IsOn = settings.BatteryWarning;
        WeatherMinutes.Value = settings.WeatherMinutes;
        Chosen.Text = settings.Place is { } place ? $"City: {place.Name}, {place.Country}" : "No city chosen.";
        ShowList();
        _loading = false;
    }

    private void ShowList()
    {
        List.Children.Clear();
        var items = WidgetList.Normalize(_value.Items);
        for (int i = 0; i < items.Count; i++)
            List.Children.Add(Row(items[i], i, items.Count));
    }

    private Grid Row(WidgetItem item, int index, int count)
    {
        string name = item.Kind switch { WidgetKind.Cpu => "CPU", WidgetKind.Gpu => "GPU", WidgetKind.Clock => "Time", _ => item.Kind.ToString() };
        var row = new Grid { ColumnSpacing = 8 };
        foreach (var width in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto })
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });

        var enabled = new CheckBox { Content = name, IsChecked = item.Enabled, Tag = $"on:{item.Kind}" };
        enabled.Click += (_, _) => Replace(item with { Enabled = enabled.IsChecked == true });
        var large = new CheckBox { Content = "Large", IsChecked = item.Expanded, MinWidth = 80, Tag = $"large:{item.Kind}" };
        AutomationProperties.SetName(large, $"Large {name}");
        large.Click += (_, _) => Replace(item with { Expanded = large.IsChecked == true });
        Button Arrow(string glyph, string label, int step, bool possible)
        {
            var button = new Button
            {
                Content = new FontIcon { Glyph = glyph, FontSize = 12 }, IsEnabled = possible, Tag = $"{step}:{item.Kind}",
            };
            AutomationProperties.SetName(button, $"{label} {name}");
            button.Click += (_, _) => Change(_value with { Items = WidgetList.Move(WidgetList.Normalize(_value.Items), item.Kind, step) });
            return button;
        }

        var parts = new FrameworkElement[]
        {
            enabled, large, Arrow("\uE70E", "Move up", -1, index > 0), Arrow("\uE70D", "Move down", 1, index < count - 1),
        };
        for (int c = 0; c < parts.Length; c++)
        {
            Grid.SetColumn(parts[c], c);
            row.Children.Add(parts[c]);
        }
        return row;
    }

    private void Replace(WidgetItem item) =>
        Change(_value with { Items = [.. WidgetList.Normalize(_value.Items).Select(i => i.Kind == item.Kind ? item : i)] });

    private void Change(WidgetSettings value)
    {
        var focused = XamlRoot is null ? null : FocusManager.GetFocusedElement(XamlRoot) as DependencyObject;
        string? name = focused is null ? null : AutomationName(focused);
        Show(value);
        if (name is not null)
            FocusByName(name);
        Changed?.Invoke();
    }

    private static string? AutomationName(DependencyObject element) =>
        element is FrameworkElement { Tag: string tag } ? tag : null;

    // Rows are rebuilt after a change; without this a keyboard user would start again from the top.
    private void FocusByName(string tag)
    {
        List.UpdateLayout();
        var match = List.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<Control>())
            .FirstOrDefault(c => (string?)c.Tag == tag);
        if (match is { IsEnabled: false }) // an arrow that reached the end
            match = List.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<Control>())
                .FirstOrDefault(c => c.Tag is string other && other.Split(':')[1] == tag.Split(':')[1]);
        match?.Focus(FocusState.Keyboard);
    }

    private void OnRestore(object sender, RoutedEventArgs e) => Change(_value with { Items = null });

    private void OnChanged(object sender, RoutedEventArgs e) => Read();

    private void OnNumberChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => Read();

    private void Read()
    {
        if (_loading)
            return;

        // An emptied number box reads as NaN.
        static int Number(NumberBox box, int empty) => double.IsNaN(box.Value) ? empty : (int)Math.Round(box.Value);

        _value = _value with
        {
            MonitoringEnabled = Monitoring.IsOn,
            RefreshSeconds = Number(Seconds, 2),
            Graphs = Graphs.IsOn,
            GpuName = Gpu.SelectedIndex > 0 ? (string)Gpu.SelectedItem : null,
            SpeedUnit = (SpeedUnit)Units.SelectedIndex,
            ClockFormat = (ClockFormat)TimeFormat.SelectedIndex,
            Seconds = ShowSeconds.IsOn,
            ClockInPill = ClockInPill.IsOn,
            BatteryWarning = BatteryWarning.IsOn,
            WeatherMinutes = Number(WeatherMinutes, 30),
        };
        Changed?.Invoke();
    }

    private async void OnFind(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(City.Text))
            return;
        Find.IsEnabled = false;
        var found = await _search(City.Text);
        Find.IsEnabled = true;
        _found = found ?? [];
        Chosen.Text = found is null ? "The search did not reach Open-Meteo. Check the connection."
            : found.Count == 0 ? "No place by that name." : "Pick one of the matches.";
        _loading = true;
        Places.ItemsSource = _found.Select(p => $"{p.Name}, {p.Country} ({p.Latitude:0.00}, {p.Longitude:0.00})").ToList();
        _loading = false;
        Places.Visibility = _found.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnPlaceChosen(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || Places.SelectedIndex < 0 || Places.SelectedIndex >= _found.Count)
            return;
        var place = _found[Places.SelectedIndex];
        Places.Visibility = Visibility.Collapsed;
        Change(_value with { Place = place });
    }
}
