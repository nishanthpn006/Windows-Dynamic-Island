using System.Globalization;

namespace Island.Core.Widgets;

/// <summary>The one week a small calendar shows.</summary>
public static class CalendarStrip
{
    public static IReadOnlyList<DateTime> Week(DateTime now, CultureInfo? culture = null)
    {
        int first = (int)(culture ?? CultureInfo.CurrentCulture).DateTimeFormat.FirstDayOfWeek;
        var start = now.Date.AddDays(-(((int)now.DayOfWeek - first + 7) % 7));
        return [.. Enumerable.Range(0, 7).Select(day => start.AddDays(day))];
    }

    public static int Number(DateTime now, CultureInfo? culture = null)
    {
        var format = (culture ?? CultureInfo.CurrentCulture).DateTimeFormat;
        return format.Calendar.GetWeekOfYear(now, format.CalendarWeekRule, format.FirstDayOfWeek);
    }
}
