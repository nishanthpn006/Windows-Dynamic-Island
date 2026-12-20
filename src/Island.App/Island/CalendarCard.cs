using System.Globalization;
using Island.Core.Widgets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Island.App.Island;

/// <summary>Today in large figures, over the week it falls in.</summary>
internal sealed class CalendarCard
{
    private readonly TextBlock _day = new() { FontSize = 26, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private readonly TextBlock _weekday = Small(11, 1);
    private readonly TextBlock _month = Small(11, 0.65);
    private readonly TextBlock _number = Small(10, 0.55);
    private readonly Grid _week = new();
    private DateTime _shown;

    public CalendarCard()
    {
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(_weekday);
        names.Children.Add(_month);
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        head.Children.Add(_day);
        head.Children.Add(names);
        _number.HorizontalAlignment = HorizontalAlignment.Right;
        _number.VerticalAlignment = VerticalAlignment.Top;
        var top = new Grid();
        top.Children.Add(head);
        top.Children.Add(_number);
        for (int i = 0; i < 7; i++)
            _week.ColumnDefinitions.Add(new ColumnDefinition());

        var stack = new StackPanel { Spacing = 4 };
        stack.Children.Add(top);
        stack.Children.Add(_week);
        Root = WidgetCard.Tile(stack);
    }

    public Border Root { get; }

    public void Show(DateTime now)
    {
        if (now.Date == _shown)
            return;
        _shown = now.Date;
        var culture = CultureInfo.CurrentCulture;
        _day.Text = now.Day.ToString(culture);
        _weekday.Text = now.ToString("ddd", culture).ToUpper(culture);
        _month.Text = now.ToString("MMM", culture).ToUpper(culture);
        _number.Text = $"Week {CalendarStrip.Number(now, culture)}";
        ToolTipService.SetToolTip(Root, now.ToString("D", culture));

        _week.Children.Clear();
        int column = 0;
        foreach (var day in CalendarStrip.Week(now, culture))
        {
            var cell = new StackPanel();
            cell.Children.Add(Centered(culture.DateTimeFormat.GetShortestDayName(day.DayOfWeek), 9, 0.55));
            cell.Children.Add(Centered(day.Day.ToString(culture), 11, 1));
            var box = new Border { Child = cell, CornerRadius = new CornerRadius(6), Padding = new Thickness(0, 1, 0, 2) };
            if (day == now.Date)
                box.Background = (Brush)Application.Current.Resources["IslandTilePressedBrush"];
            Grid.SetColumn(box, column++);
            _week.Children.Add(box);
        }
    }

    private static TextBlock Small(double size, double opacity) => new() { FontSize = size, Opacity = opacity };

    private static TextBlock Centered(string text, double size, double opacity) =>
        new() { Text = text, FontSize = size, Opacity = opacity, HorizontalAlignment = HorizontalAlignment.Center };
}
