using System.Globalization;

namespace Island.Core.Weather;

public sealed record Place(string Name, string Country, double Latitude, double Longitude);

public sealed record WeatherReport(double Celsius, int Code, DateTimeOffset FetchedAt);

public static class WeatherCodes
{
    /// <summary>WMO weather codes, with a Segoe Fluent glyph.</summary>
    public static (string Text, string Glyph) Describe(int code) => code switch
    {
        0 => ("Clear", "\uE706"),
        1 or 2 => ("Partly cloudy", "\uE706"),
        3 => ("Overcast", "\uE753"),
        45 or 48 => ("Fog", "\uE753"),
        >= 51 and <= 57 => ("Drizzle", "\uE753"),
        >= 61 and <= 67 or >= 80 and <= 82 => ("Rain", "\uE753"),
        >= 71 and <= 77 or 85 or 86 => ("Snow", "\uE9C8"),
        >= 95 and <= 99 => ("Thunderstorm", "\uE945"),
        _ => ("Unknown", "\uE9CE"),
    };

    public static string Temperature(double celsius, bool metric) =>
        Math.Round(metric ? celsius : celsius * 9 / 5 + 32).ToString("0", CultureInfo.CurrentCulture)
        + (metric ? "°C" : "°F");
}
