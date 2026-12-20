using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace Island.App.Island;

/// <summary>One widget: a name, a value, a line of detail, and optionally a bar.</summary>
internal sealed class WidgetCard
{
    private readonly TextBlock _title = new() { FontSize = 11, Opacity = 0.6, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _value = new() { FontSize = 22, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _detail = new()
    {
        FontSize = 11, Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap,
    };
    private readonly FontIcon _icon = new()
    {
        FontSize = 18, Margin = new Thickness(0, 14, 0, 0), HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed,
    };
    private readonly TextBlock _footer = new() { FontSize = 9.5, Opacity = 0.5, Visibility = Visibility.Collapsed };
    // Two rectangles rather than a ProgressBar, which animates every change for as long as it takes.
    private readonly Rectangle _fill = new() { RadiusX = 2, RadiusY = 2, RenderTransform = new ScaleTransform() };
    private readonly Grid _bar = new() { Height = 4, Margin = new Thickness(0, 4, 0, 0), Visibility = Visibility.Collapsed };

    public WidgetCard()
    {
        _fill.Fill = (Brush)Application.Current.Resources["IslandBarBrush"];
        _bar.Children.Add(new Rectangle { RadiusX = 2, RadiusY = 2, Fill = (Brush)Application.Current.Resources["IslandTileHoverBrush"] });
        _bar.Children.Add(_fill);
        var stack = new StackPanel();
        foreach (var part in new FrameworkElement[] { _title, _value, _detail, _bar, _footer })
            stack.Children.Add(part);
        var content = new Grid();
        content.Children.Add(stack);
        content.Children.Add(_icon);
        Root = Tile(content);
    }

    public Border Root { get; }

    /// <summary>The surface every widget is drawn on.</summary>
    public static Border Tile(UIElement child) => new()
    {
        Child = child, Padding = new Thickness(10, 7, 10, 7), MinHeight = 88, CornerRadius = new CornerRadius(14),
        Background = (Brush)Application.Current.Resources["IslandTileBrush"],
        BorderBrush = (Brush)Application.Current.Resources["IslandStrokeBrush"], BorderThickness = new Thickness(1),
    };

    public void Show(string title, string value, string detail = "", double? fraction = null,
        bool warning = false, string footer = "", string? glyph = null)
    {
        _title.Text = title;
        _value.Text = value;
        _value.Foreground = new SolidColorBrush(warning ? Microsoft.UI.Colors.OrangeRed : Microsoft.UI.Colors.White);
        _value.FontSize = value.Length > 9 ? 15 : 22;
        _detail.Text = detail;
        _detail.Visibility = detail.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _bar.Visibility = fraction is null ? Visibility.Collapsed : Visibility.Visible;
        ((ScaleTransform)_fill.RenderTransform).ScaleX = Math.Clamp(fraction ?? 0, 0, 100) / 100;
        _footer.Text = footer;
        _footer.Visibility = footer.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _icon.Glyph = glyph ?? "";
        _icon.Visibility = glyph is null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(Root, $"{title}: {value}. {detail}".Trim());
    }
}
