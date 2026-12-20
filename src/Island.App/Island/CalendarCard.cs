using System.Globalization;
using Island.Core.Widgets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Island.App.Island;

/// <summary>Time and date in one card: large figures, the weekday beside them, and the date or the week below.</summary>
internal sealed class CalendarCard
{
    private readonly TextBlock _figures = new() { FontSize = 34, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
    private readonly TextBlock _weekday = new()
    {
        FontSize = 11.5, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 8, 0, 0),
    };
    private readonly TextBlock _date = new() { FontSize = 11.5, Opacity = 0.7 };
    private readonly Grid _week = new();
    private DateTime _shown;

    public CalendarCard()
    {
        var top = new Grid();
        top.Children.Add(_figures);
        top.Children.Add(_weekday);
        for (int i = 0; i < 7; i++)
            _week.ColumnDefinitions.Add(new ColumnDefinition());

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(top);
        stack.Children.Add(_date);
        stack.Children.Add(_week);
        Root = WidgetCard.Tile(stack);
    }

    public Border Root { get; }

    /// <param name="time">The clock, or null to lead with the day of the month.</param>
    /// <param name="date">Whether the date is wanted below; <paramref name="week"/> shows the whole week there.</param>
    public void Show(DateTime now, string? time, bool date, bool week)
    {
        var culture = CultureInfo.CurrentCulture;
        _figures.Text = time ?? now.Day.ToString(culture);
        _figures.FontSize = time is { Length: > 5 } ? 27 : 34;
        _weekday.Text = now.ToString("ddd", culture).ToUpper(culture);
        _date.Visibility = date && !week ? Visibility.Visible : Visibility.Collapsed;
        _week.Visibility = week ? Visibility.Visible : Visibility.Collapsed;
        string full = now.ToString("D", culture);
        AutomationProperties.SetName(Root, time is null ? $"Date: {full}" : $"Time: {time}. {(date ? full : _weekday.Text)}");
        if (now.Date == _shown)
            return;
        _shown = now.Date;
        _date.Text = $"{now.ToString("d MMMM", culture)} · Week {CalendarStrip.Number(now, culture)}";
        ToolTipService.SetToolTip(Root, full);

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

    private static TextBlock Centered(string text, double size, double opacity) =>
        new() { Text = text, FontSize = size, Opacity = opacity, HorizontalAlignment = HorizontalAlignment.Center };
}
