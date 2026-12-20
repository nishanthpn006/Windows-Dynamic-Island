namespace Island.Core.Widgets;

public sealed record BatteryReading(bool Present, int? Percent, bool Charging, bool OnExternalPower);

public static class Battery
{
    public const int LowPercent = 20;

    public static bool IsLow(BatteryReading? reading) =>
        reading is { Present: true, OnExternalPower: false, Percent: <= LowPercent };

    public static string Describe(BatteryReading reading) =>
        !reading.Present ? "No battery"
        : reading.Charging ? "Charging"
        : reading.OnExternalPower ? "Plugged in, not charging"
        : "On battery";
}
