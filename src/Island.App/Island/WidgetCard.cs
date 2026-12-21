using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Color = global::Windows.UI.Color;

namespace Island.App.Island;

/// <summary>Weather and the shared surface for dashboard cards.</summary>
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
    private readonly FontIcon _icon = new()
    {
        FontSize = 23, Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center,
        Foreground = new SolidColorBrush(Color.FromArgb(255, 255, 206, 109)),
    };
    private readonly TextBlock _footer = new() { FontSize = 9, Opacity = 0.55, Visibility = Visibility.Collapsed };

    public WidgetCard()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        row.Children.Add(_icon);
        row.Children.Add(_value);
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var part in new FrameworkElement[] { _title, row, _detail, _footer })
            stack.Children.Add(part);
        Root = Tile(stack);
    }

    public Border Root { get; }

    /// <summary>The surface every widget is drawn on.</summary>
    public static Border Tile(UIElement child) => new()
    {
        Child = child, Padding = new Thickness(11, 4, 11, 4), MinHeight = 96,
        BorderBrush = (Brush)Application.Current.Resources["IslandStrokeBrush"], BorderThickness = new Thickness(1),
        CornerRadius = (CornerRadius)Application.Current.Resources["IslandCardRadius"],
        Background = (Brush)Application.Current.Resources["IslandTileBrush"],
    };

    public void Show(string title, string value, string detail = "", string footer = "", string? glyph = null)
    {
        _title.Text = title;
        _value.Text = value;
        _value.FontSize = value.Length > 9 ? 16 : 28;
        _detail.Text = detail;
        _detail.Visibility = detail.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ToolTipService.SetToolTip(_detail, detail);
        _footer.Text = footer;
        _footer.Visibility = footer.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        _icon.Glyph = glyph ?? "";
        _icon.Visibility = glyph is null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(Root, $"{title}: {value}. {detail}".Trim());
    }
}
