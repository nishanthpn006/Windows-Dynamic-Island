using System.Globalization;
using Island.Core.Widgets;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Island.App.Island;

/// <summary>Date and clock share a header. Only the clock changes between midnights.</summary>
internal sealed class CalendarCard
{
    private readonly TextBlock _day = new() { FontSize = 33, FontWeight = FontWeights.Bold };
    private readonly TextBlock _weekday = new() { FontSize = 12, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _month = new() { FontSize = 11, FontWeight = FontWeights.SemiBold, Opacity = 0.72 };
    private readonly TextBlock _number = new() { FontSize = 11, Opacity = 0.68, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly TextBlock _time = new() { FontWeight = FontWeights.SemiBold };
    private readonly Grid _week = new();
    private DateTime _shown;

    public CalendarCard()
    {
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 55 };
        names.Children.Add(_weekday);
        names.Children.Add(_month);
        var heading = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        heading.Children.Add(_day);
        heading.Children.Add(names);
        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        info.Children.Add(_time);
        info.Children.Add(_number);
        var top = new Grid { ColumnSpacing = 6 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition());
        top.Children.Add(heading);
        Grid.SetColumn(info, 1);
        top.Children.Add(info);
        for (int i = 0; i < 7; i++)
            _week.ColumnDefinitions.Add(new ColumnDefinition());

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 3 };
        stack.Children.Add(top);
        stack.Children.Add(_week);
        Root = WidgetCard.Tile(stack);
    }

    public Border Root { get; }

    public void Show(DateTime now, string? time, bool date)
    {
        var culture = CultureInfo.CurrentCulture;
        _time.Text = time ?? "";
        _time.Visibility = time is null ? Visibility.Collapsed : Visibility.Visible;
        _time.FontSize = date ? 13 : time is { Length: > 8 } ? 22 : 28;
        _week.Visibility = _day.Visibility = _number.Visibility = _month.Visibility =
            date ? Visibility.Visible : Visibility.Collapsed;
        string full = now.ToString("D", culture);
        AutomationProperties.SetName(Root, time is null ? $"Date: {full}" : $"Time: {time}. {(date ? full : now.ToString("ddd", culture))}");
        if (now.Date == _shown)
            return;
        _shown = now.Date;
        _day.Text = now.Day.ToString(culture);
        _weekday.Text = now.ToString("ddd", culture).ToUpper(culture);
        _month.Text = now.ToString("MMM", culture).ToUpper(culture);
        _number.Text = $"Week {CalendarStrip.Number(now, culture)}";
        ToolTipService.SetToolTip(Root, full);

        _week.Children.Clear();
        int column = 0;
        foreach (var day in CalendarStrip.Week(now, culture))
        {
            var cell = new StackPanel();
            bool today = day == now.Date;
            cell.Children.Add(Centered(culture.DateTimeFormat.GetShortestDayName(day.DayOfWeek), 10, today ? 1 : 0.64));
            var dayText = Centered(day.Day.ToString(culture), 12, 1);
            cell.Children.Add(dayText);
            var box = new Border { Child = cell, CornerRadius = new CornerRadius(9), Padding = new Thickness(0, 1, 0, 2) };
            if (today)
            {
                dayText.FontWeight = FontWeights.Bold;
                box.Background = (Brush)Application.Current.Resources["IslandTilePressedBrush"];
                box.BorderBrush = (Brush)Application.Current.Resources["IslandStrokeBrush"];
                box.BorderThickness = new Thickness(1);
                box.Padding = new Thickness(0, 0, 0, 1);
                AutomationProperties.SetName(box, $"Today, {full}");
            }
            Grid.SetColumn(box, column++);
            _week.Children.Add(box);
        }
    }

    private static TextBlock Centered(string text, double size, double opacity) =>
        new() { Text = text, FontSize = size, Opacity = opacity, HorizontalAlignment = HorizontalAlignment.Center };
}
