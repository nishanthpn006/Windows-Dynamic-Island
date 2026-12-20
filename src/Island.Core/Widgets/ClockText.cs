using System.Globalization;

namespace Island.Core.Widgets;

public enum ClockFormat { System, Hours12, Hours24 }

public static class ClockText
{
    public static string Time(DateTime now, ClockFormat format, bool seconds, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        string pattern = format switch
        {
            ClockFormat.Hours12 => seconds ? "h:mm:ss tt" : "h:mm tt",
            ClockFormat.Hours24 => seconds ? "HH:mm:ss" : "HH:mm",
            _ => seconds ? culture.DateTimeFormat.LongTimePattern : culture.DateTimeFormat.ShortTimePattern,
        };
        return now.ToString(pattern, culture);
    }

    public static string Date(DateTime now, CultureInfo? culture = null) =>
        now.ToString("d", culture ?? CultureInfo.CurrentCulture);

    public static string Weekday(DateTime now, CultureInfo? culture = null) =>
        now.ToString("dddd", culture ?? CultureInfo.CurrentCulture);

    /// <summary>How long until what a clock shows changes. A little late, so the timer cannot fire early.</summary>
    public static TimeSpan UntilNextTick(DateTime now, bool seconds)
    {
        long unit = seconds ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMinute;
        return TimeSpan.FromTicks(unit - now.Ticks % unit) + TimeSpan.FromMilliseconds(20);
    }
}
