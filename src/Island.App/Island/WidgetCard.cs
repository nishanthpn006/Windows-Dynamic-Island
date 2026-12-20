using Island.Core.Widgets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Island.App.Island;

/// <summary>One widget: a name, a value, a line of detail, and optionally a bar and a graph.</summary>
internal sealed class WidgetCard
{
    private const double GraphHeight = 28;

    private readonly TextBlock _title = new() { FontSize = 11, Opacity = 0.6 };
    private readonly TextBlock _value = new() { FontSize = 18, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _detail = new()
    {
        FontSize = 11, Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap,
    };
    private readonly FontIcon _icon = new() { FontSize = 14, HorizontalAlignment = HorizontalAlignment.Right, Visibility = Visibility.Collapsed };
    private readonly TextBlock _footer = new() { FontSize = 10, Opacity = 0.5, Visibility = Visibility.Collapsed };
    // Two rectangles rather than a ProgressBar, which animates every change for as long as it takes.
    private readonly Rectangle _fill = new() { RadiusX = 1.5, RadiusY = 1.5, RenderTransform = new ScaleTransform() };
    private readonly Grid _bar = new() { Height = 3, Visibility = Visibility.Collapsed };
    private readonly Polyline _line = new() { StrokeThickness = 1.5, Stroke = new SolidColorBrush(Microsoft.UI.Colors.White), Opacity = 0.6 };
    private readonly Canvas _graph = new() { Height = GraphHeight, Visibility = Visibility.Collapsed };

    public WidgetCard()
    {
        _graph.Children.Add(_line);
        _fill.Fill = (Brush)Application.Current.Resources["AccentFillColorDefaultBrush"];
        _bar.Children.Add(new Rectangle { RadiusX = 1.5, RadiusY = 1.5, Fill = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0x33, 0xFF, 0xFF, 0xFF)) });
        _bar.Children.Add(_fill);
        var stack = new StackPanel { Spacing = 2 };
        foreach (var part in new FrameworkElement[] { _icon, _title, _value, _detail, _bar, _graph, _footer })
            stack.Children.Add(part);
        Root = new Border
        {
            Child = stack, Padding = new Thickness(10, 8, 10, 8), CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Microsoft.UI.ColorHelper.FromArgb(0x1C, 0xFF, 0xFF, 0xFF)),
            IsTabStop = true, UseSystemFocusVisuals = true,
        };
    }

    public Border Root { get; }

    public void Show(string title, string value, string detail = "", double? fraction = null,
        IReadOnlyCollection<double>? history = null, bool warning = false, string footer = "", string? glyph = null)
    {
        _title.Text = title;
        _value.Text = value;
        _value.Foreground = warning ? new SolidColorBrush(Microsoft.UI.Colors.OrangeRed) : new SolidColorBrush(Microsoft.UI.Colors.White);
        _value.FontSize = value.Length > 8 ? 13 : 18;
        _detail.Text = detail;
        _detail.Visibility = detail.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _bar.Visibility = fraction is null ? Visibility.Collapsed : Visibility.Visible;
        ((ScaleTransform)_fill.RenderTransform).ScaleX = Math.Clamp(fraction ?? 0, 0, 100) / 100;
        _footer.Text = footer;
        _footer.Visibility = footer.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _icon.Glyph = glyph ?? "";
        _icon.Visibility = glyph is null ? Visibility.Collapsed : Visibility.Visible;
        Draw(history);
        AutomationProperties.SetName(Root, $"{title}: {value}. {detail}".Trim());
    }

    /// <summary>Percentages over time, newest at the right.</summary>
    private void Draw(IReadOnlyCollection<double>? history)
    {
        _graph.Visibility = history is { Count: > 1 } ? Visibility.Visible : Visibility.Collapsed;
        if (_graph.Visibility == Visibility.Collapsed)
            return;
        double width = _graph.ActualWidth > 0 ? _graph.ActualWidth : 168;
        var points = new PointCollection();
        int i = 60 - history!.Count;
        foreach (double value in history)
            points.Add(new Point(width * i++ / 59, GraphHeight - GraphHeight * Math.Clamp(value, 0, 100) / 100));
        _line.Points = points;
    }
}
