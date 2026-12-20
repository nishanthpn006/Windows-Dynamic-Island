using System.Globalization;

namespace Island.Core.Widgets;

public static partial class Format
{
    public const string Unavailable = "Unavailable";

    public static string Percent(double? percent) =>
        percent is { } known ? $"{Math.Round(known, MidpointRounding.AwayFromZero):0}%" : Unavailable;

    public static string Gigabytes(ulong bytes, CultureInfo? culture = null) =>
        (bytes / (1024.0 * 1024 * 1024)).ToString("0.0", culture ?? CultureInfo.CurrentCulture) + " GB";
}
