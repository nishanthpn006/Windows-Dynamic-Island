using Island.Core.Widgets;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Color = global::Windows.UI.Color;

namespace Island.App.Island;

internal sealed class BatteryCard
{
    private readonly TextBlock _level = new() { FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _status = new() { FontSize = 11.5, Opacity = 0.78 };
    private readonly TextBlock _remaining = new()
    {
        FontSize = 11, Opacity = 0.75,
        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly SolidColorBrush _accent = new();
    private readonly Grid _track = new() { Height = 6, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 3, 0, 5) };
    private readonly FontIcon _bolt = new() { Glyph = "\uE945", FontSize = 16, HorizontalAlignment = HorizontalAlignment.Right };
    private BatteryReading? _last;

    public BatteryCard()
    {
        var row = new Grid();
        row.Children.Add(_level);
        row.Children.Add(_remaining);
        _bolt.Foreground = _accent;
        row.Children.Add(_bolt);
        _track.Background = (Brush)Application.Current.Resources["IslandTilePressedBrush"];
        _track.ColumnDefinitions.Add(new ColumnDefinition());
        _track.ColumnDefinitions.Add(new ColumnDefinition());
        _track.Children.Add(new Border { Background = _accent, CornerRadius = new CornerRadius(3) });
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(new TextBlock { Text = "Battery", FontSize = 11.5, Opacity = 0.72 });
        stack.Children.Add(row);
        stack.Children.Add(_track);
        stack.Children.Add(_status);
        Root = WidgetCard.Tile(stack);
    }

    public Border Root { get; }

    public void Show(BatteryReading? reading)
    {
        if (_last == reading && _level.Text.Length > 0)
            return;
        _last = reading;
        int? level = reading is { Present: true } ? reading.Percent : null;
        _level.Text = reading is { Present: false } ? "No battery" : Format.Percent(level);
        _level.FontSize = level is null ? 18 : 28;
        _status.Text = reading is { Present: true } ? Battery.Describe(reading) : "";
        string? remaining = Battery.Remaining(reading);
        _remaining.Text = remaining ?? "";
        _remaining.Visibility = remaining is null ? Visibility.Collapsed : Visibility.Visible;
        _bolt.Visibility = reading?.Charging is true ? Visibility.Visible : Visibility.Collapsed;
        _track.Visibility = level is null ? Visibility.Collapsed : Visibility.Visible;
        if (level is int percent)
        {
            _track.ColumnDefinitions[0].Width = new GridLength(percent, GridUnitType.Star);
            _track.ColumnDefinitions[1].Width = new GridLength(100 - percent, GridUnitType.Star);
            _accent.Color = percent switch
            {
                <= Battery.LowPercent => Color.FromArgb(255, 255, 107, 99),
                <= 40 => Color.FromArgb(255, 246, 184, 83),
                _ => Color.FromArgb(255, 80, 210, 135),
            };
        }
        else
            _accent.Color = Microsoft.UI.Colors.White;
        AutomationProperties.SetName(Root, $"Battery: {_level.Text}. {_status.Text} {_remaining.Text}".Trim());
    }
}
