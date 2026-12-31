namespace Island.Core.Widgets;

public sealed record BatteryReading(bool Present, int? Percent, bool Charging, bool OnExternalPower,
    uint? RemainingSeconds = null, bool PowerSourceKnown = true);

public static class Battery
{
    public const int LowPercent = 20;

    public static bool IsLow(BatteryReading? reading) =>
        reading is { Present: true, OnExternalPower: false, Percent: <= LowPercent };

    /// <summary>What to pop up when the battery goes from one reading to the next, or nothing.</summary>
    public static string? Alert(BatteryReading? before, BatteryReading? now)
    {
        if (now is not { Present: true, PowerSourceKnown: true, Percent: { } percent })
            return null;
        if (now.OnExternalPower)
            return before is { Present: true, PowerSourceKnown: true, OnExternalPower: false }
                ? $"{(now.Charging ? "Charging" : "Plugged in")} · {percent}%"
                : null;
        return IsLow(now) && !IsLow(before) ? $"Low battery · {percent}%" : null;
    }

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
