using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Color = global::Windows.UI.Color;

namespace Island.App.Island;

/// <summary>One widget: a name, a value, a line of detail, and optionally a bar or a picture of the weather.</summary>
internal sealed class WidgetCard
{
    private readonly TextBlock _title = new() { FontSize = 11.5, Opacity = 0.65, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _value = new()
    {
        FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
    };
    private readonly TextBlock _detail = new()
    {
        FontSize = 11, Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap,
    };
    private readonly FontIcon _icon = new() { FontSize = 26, Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _footer = new() { FontSize = 9, Opacity = 0.45, Visibility = Visibility.Collapsed };
    // Two rectangles rather than a ProgressBar, which animates every change for as long as it takes.
    private readonly Rectangle _fill = new() { RadiusX = 3, RadiusY = 3, RenderTransform = new ScaleTransform() };
    private readonly Grid _bar = new() { Height = 6, Margin = new Thickness(0, 4, 0, 4), Visibility = Visibility.Collapsed };

    public WidgetCard()
    {
        _bar.Children.Add(new Rectangle { RadiusX = 3, RadiusY = 3, Fill = (Brush)Application.Current.Resources["IslandTileHoverBrush"] });
        _bar.Children.Add(_fill);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        row.Children.Add(_icon);
        row.Children.Add(_value);
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var part in new FrameworkElement[] { _title, row, _bar, _detail, _footer })
            stack.Children.Add(part);
        Root = Tile(stack);
    }

    public Border Root { get; }

    /// <summary>The surface every widget is drawn on.</summary>
    public static Border Tile(UIElement child) => new()
    {
        Child = child, Padding = new Thickness(12, 5, 12, 5), MinHeight = 96,
        CornerRadius = (CornerRadius)Application.Current.Resources["IslandCardRadius"],
        Background = (Brush)Application.Current.Resources["IslandTileBrush"],
    };

    public void Show(string title, string value, string detail = "", double? fraction = null,
        bool warning = false, string footer = "", string? glyph = null)
    {
        var resources = Application.Current.Resources;
        _title.Text = title;
        _value.Text = value;
        _value.Foreground = new SolidColorBrush(warning ? Microsoft.UI.Colors.OrangeRed : Microsoft.UI.Colors.White);
        _value.FontSize = value.Length > 9 ? 16 : 28;
        _detail.Text = detail;
        _detail.Visibility = detail.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _bar.Visibility = fraction is null ? Visibility.Collapsed : Visibility.Visible;
        ((ScaleTransform)_fill.RenderTransform).ScaleX = Math.Clamp(fraction ?? 0, 0, 100) / 100;
        _fill.Fill = warning ? new SolidColorBrush(Microsoft.UI.Colors.OrangeRed) : (Brush)resources["IslandGoodBrush"];
        _footer.Text = footer;
        _footer.Visibility = footer.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _icon.Glyph = glyph ?? "";
        _icon.Visibility = glyph is null ? Visibility.Collapsed : Visibility.Visible;
        _icon.Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0xFF, 0xC8, 0x3D));
        // A weather card with a reading is warmed from the left, as the sky in it.
        Root.Background = glyph is null ? (Brush)resources["IslandTileBrush"] : Warm();
        AutomationProperties.SetName(Root, $"{title}: {value}. {detail}".Trim());
    }

    private static LinearGradientBrush Warm()
    {
        var brush = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) };
        brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0x4A, 0x34, 0x0C), Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0x17, 0x20, 0x2B), Offset = 1 });
        return brush;
    }
}
