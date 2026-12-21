using Island.Core.Widgets;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Color = global::Windows.UI.Color;

namespace Island.App.Island;

/// <summary>The machine's readings in one tile, a line each: a name, its recent history and the value now.</summary>
internal sealed class SystemCard
{
    private const double GraphHeight = 12;

    public static readonly Color Processor = Color.FromArgb(0xFF, 0xE8, 0xE8, 0xEC);
    public static readonly Color Graphics = Color.FromArgb(0xFF, 0xB4, 0x8C, 0xFF);
    public static readonly Color Ram = Color.FromArgb(0xFF, 0xFF, 0x9F, 0x6B);

    private readonly StackPanel _lines = new() { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
    private readonly Dictionary<string, Line> _byKey = [];

    public SystemCard() => Root = WidgetCard.Tile(_lines);

    public Border Root { get; }

    /// <summary>Lines are kept and updated; the tile is refilled only when which lines it has changes.</summary>
    public void Arrange(IReadOnlyList<string> keys)
    {
        if (_lines.Children.Count == keys.Count && keys.Select((k, i) => ReferenceEquals(_lines.Children[i], Get(k).Root)).All(same => same))
            return;
        _lines.Children.Clear();
        foreach (string key in keys)
            _lines.Children.Add(Get(key).Root);
    }

    /// <param name="key">Which line; <paramref name="name"/> is what a screen reader and the tooltip call it.</param>
    public void Show(string key, string label, string name, string value, string detail = "",
        SampleHistory? history = null, Color? color = null, string temperature = "") =>
        Get(key).Show(label, name, value, detail, history, color ?? Processor, temperature);

    private Line Get(string key)
    {
        if (!_byKey.TryGetValue(key, out var line))
            _byKey[key] = line = new Line(key == "net");
        return line;
    }

    private sealed class Line
    {
        private readonly TextBlock _label = new() { FontSize = 11, FontWeight = FontWeights.SemiBold, Opacity = 0.82, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _temperature = new() { FontSize = 10, Opacity = 0.73, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _value = new() { FontSize = 11.5, FontWeight = FontWeights.SemiBold, MinWidth = 33, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _detail = new() { FontSize = 10, Opacity = 0.68, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly Microsoft.UI.Xaml.Shapes.Polyline _line = new()
        {
            StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
        private readonly Canvas _graph = new() { Height = GraphHeight, VerticalAlignment = VerticalAlignment.Center };
        private readonly Grid _row = new() { MinHeight = 16, ColumnSpacing = 4 };
        private SampleHistory? _history;
        private int _revision;

        public Line(bool network)
        {
            _row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            _row.Children.Add(_label);
            if (network)
            {
                _row.ColumnDefinitions.Add(new ColumnDefinition());
                _value.FontSize = 11;
                _value.FontWeight = FontWeights.Normal;
                var speeds = new Viewbox { Child = _value, Height = 15, HorizontalAlignment = HorizontalAlignment.Right };
                Grid.SetColumn(speeds, 1);
                _row.Children.Add(speeds);
            }
            else
            {
                _row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                _row.ColumnDefinitions.Add(new ColumnDefinition());
                _row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                _graph.Children.Add(_line);
                _graph.SizeChanged += (_, _) => Draw();
                Grid.SetColumn(_temperature, 1);
                Grid.SetColumn(_graph, 2);
                Grid.SetColumn(_value, 3);
                _row.Children.Add(_temperature);
                _row.Children.Add(_graph);
                _row.Children.Add(_value);
            }
            var stack = new StackPanel();
            stack.Children.Add(_row);
            stack.Children.Add(_detail);
            Root = stack;
        }

        public StackPanel Root { get; }

        public void Show(string label, string name, string value, string detail, SampleHistory? history, Color color, string temperature)
        {
            _label.Text = label;
            _temperature.Text = temperature;
            _temperature.Visibility = temperature.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            _value.Text = value;
            _detail.Text = detail;
            _detail.Visibility = detail.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            string spoken = $"{name}: {value}. {detail}".Trim();
            AutomationProperties.SetName(Root, spoken);
            ToolTipService.SetToolTip(Root, detail.Length == 0 ? name : spoken);
            if (ReferenceEquals(history, _history) && (history is null || _revision == history.Revision))
                return;
            _history = history;
            _revision = history?.Revision ?? 0;
            _line.Stroke ??= new SolidColorBrush(color);
            Draw();
        }

        /// <summary>Percentages over time, newest at the right.</summary>
        private void Draw()
        {
            if (_history is not { Values.Count: > 1 } || _graph.ActualWidth <= 0)
            {
                _line.Visibility = Visibility.Collapsed;
                return;
            }
            var points = new PointCollection();
            foreach (var (x, y) in _history.Plot(_graph.ActualWidth, GraphHeight))
                points.Add(new Point(x, y));
            _line.Points = points;
            _line.Visibility = Visibility.Visible;
        }
    }
}
