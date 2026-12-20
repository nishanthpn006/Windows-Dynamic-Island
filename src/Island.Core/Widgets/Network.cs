using System.Globalization;

namespace Island.Core.Widgets;

/// <summary>Byte counters of the interface that reaches the internet, at one moment.</summary>
public sealed record NetworkSample(string Id, string Name, string Kind, long Received, long Sent, TimeSpan At);

/// <summary>Bytes per second.</summary>
public sealed record NetworkSpeed(double Down, double Up);

public enum SpeedUnit { Auto, Kilobytes, Megabytes }

public static class Network
{
    private static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(30);

    /// <summary>Null when there is nothing to compare: no earlier sample, another interface, reset counters or a long gap.</summary>
    public static NetworkSpeed? Speed(NetworkSample? previous, NetworkSample? current)
    {
        if (previous is null || current is null || previous.Id != current.Id
            || current.Received < previous.Received || current.Sent < previous.Sent)
            return null;
        var elapsed = current.At - previous.At;
        if (elapsed <= TimeSpan.Zero || elapsed > LongestGap)
            return null;
        double seconds = elapsed.TotalSeconds;
        return new((current.Received - previous.Received) / seconds, (current.Sent - previous.Sent) / seconds);
    }
}

public static partial class Format
{
    public static string Speed(double bytesPerSecond, SpeedUnit unit, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        double kilobytes = bytesPerSecond / 1024;
        bool large = unit == SpeedUnit.Megabytes || (unit == SpeedUnit.Auto && Math.Round(kilobytes) >= 1024);
        return large
            ? (kilobytes / 1024).ToString("0.0", culture) + " MB/s"
            : kilobytes.ToString("0", culture) + " KB/s";
    }
}
