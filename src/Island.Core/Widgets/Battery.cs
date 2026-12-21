namespace Island.Core.Widgets;

public sealed record BatteryReading(bool Present, int? Percent, bool Charging, bool OnExternalPower,
    uint? RemainingSeconds = null, bool PowerSourceKnown = true);

public static class Battery
{
    public const int LowPercent = 20;

    public static bool IsLow(BatteryReading? reading) =>
        reading is { Present: true, OnExternalPower: false, Percent: <= LowPercent };

    public static string Describe(BatteryReading reading) =>
        !reading.Present ? "No battery"
        : reading.Charging ? "Charging"
        : !reading.PowerSourceKnown ? Format.Unavailable
        : reading.OnExternalPower ? "Plugged in, not charging"
        : "On battery";

    public static string? Remaining(BatteryReading? reading)
    {
        if (reading is not { Present: true, Charging: false, PowerSourceKnown: true, OnExternalPower: false, RemainingSeconds: uint seconds }
            || seconds == uint.MaxValue)
            return null;
        uint minutes = seconds / 60;
        return minutes switch
        {
            0 => "<1m left",
            < 60 => $"{minutes}m left",
            _ => $"{minutes / 60}h {minutes % 60}m left",
        };
    }
}
